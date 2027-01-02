// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the repository game-linking exception.
//! BGM preparation and playback are polled without blocking the UI thread.
use crate::{audio::Player, i18n::tr};
use anyhow::{ensure, Context, Result};
use lom_core::project::Project;
use serde_json::Value;
use std::{
    io::Read,
    path::{Path, PathBuf},
    process::{Child, Command, Stdio},
    time::Instant,
};

#[derive(Clone, Debug, PartialEq)]
pub struct Cue {
    pub name: String,
    pub origin: String,
    pub fade: Option<f64>,
}

pub(crate) struct Preparation {
    child: Child,
    log: tempfile::NamedTempFile,
    reference: Option<TrackReference>,
}

// The extractor owns the hashed OGG files. A small, song-named reference lets
// the editor reopen them without starting the extractor on every seek.
struct TrackReference {
    index: PathBuf,
    sources: serde_json::Value,
}

impl TrackReference {
    fn new(cache: &Path, game: &Path, helper: &Path, name: &str) -> Option<Self> {
        lom_core::package::canonical_archive_name(name).ok()?;
        if name.contains('/') || name.contains(['*', '?', '"', '<', '>', '|']) {
            return None;
        }
        let data = game.canonicalize().ok()?.join("Mortal_Data");
        let bank = data.join("StreamingAssets/Audio/GeneratedSoundBanks/Windows");
        let mut files = vec![
            bank.join("Music.bnk"),
            bank.join("SoundbanksInfo.xml"),
            helper.to_owned(),
            helper.with_file_name(if cfg!(windows) {
                "ww2ogg.exe"
            } else {
                "ww2ogg"
            }),
            helper.with_file_name("packed_codebooks_aoTuV_603.bin"),
        ];
        for entry in data.read_dir().ok()? {
            let path = entry.ok()?.path();
            let file = path.file_name()?.to_string_lossy();
            if file.starts_with("sharedassets") && file.ends_with(".assets") {
                files.push(path);
            }
        }
        files.sort();
        let mut stamps = Vec::new();
        for file in files {
            let metadata = file.metadata().ok()?;
            stamps.push((file, metadata.len(), metadata.modified().ok()?));
        }
        Some(Self {
            index: cache.join(format!("{name}.json")),
            sources: serde_json::to_value((name, stamps)).ok()?,
        })
    }

    fn lookup(&self) -> Option<PathBuf> {
        let entry = lom_core::load_json(&self.index).ok()?;
        if entry["sources"] != self.sources {
            return None;
        }
        let file = entry["file"].as_str()?;
        let key = file.strip_suffix(".ogg")?;
        if key.len() != 64 || !key.bytes().all(|c| c.is_ascii_hexdigit()) {
            return None;
        }
        let cache = self.index.parent()?;
        let path = lom_core::package::resolve_confined_file(cache, &cache.join(file)).ok()?;
        let mut ogg = std::fs::File::open(&path).ok()?;
        let mut header = [0; 4];
        ogg.read_exact(&mut header).ok()?;
        (header == *b"OggS" && ogg.metadata().ok()?.len() == entry["size"].as_u64()?)
            .then_some(path)
    }

    fn save(&self, path: &Path) -> Result<()> {
        let entry = serde_json::json!({
            "sources": self.sources,
            "file": path.file_name().and_then(|name| name.to_str()),
            "size": path.metadata()?.len(),
        });
        lom_core::project::atomic_write(&self.index, &serde_json::to_vec_pretty(&entry)?)
    }
}
impl Preparation {
    /// Run the extractor for one named piece of audio without blocking the UI.
    pub(crate) fn spawn(helper: &Path, game: &Path, cache: &Path, what: &[&str]) -> Result<Self> {
        std::fs::create_dir_all(cache)?;
        let log = tempfile::NamedTempFile::new_in(cache)?;
        let mut command = Command::new(helper);
        command
            .arg("--game-dir")
            .arg(game)
            .arg("--output-dir")
            .arg(cache)
            .args(what)
            .stdin(Stdio::null())
            .stdout(log.reopen()?)
            .stderr(Stdio::null());
        #[cfg(windows)]
        {
            use std::os::windows::process::CommandExt;
            command.creation_flags(0x08000000);
        }
        Ok(Self {
            child: command.spawn().context(tr("无法启动素材提取组件"))?,
            log,
            reference: None,
        })
    }

    /// The prepared file, once the extractor has finished.
    pub(crate) fn poll(&mut self, cache: &Path) -> Result<Option<PathBuf>> {
        let Some(status) = self.child.try_wait()? else {
            return Ok(None);
        };
        let output = std::fs::read_to_string(self.log.path())?;
        let event = output
            .lines()
            .filter_map(|line| serde_json::from_str::<Value>(line).ok())
            .filter(|v| v["event"] == "result" || v["event"] == "error")
            .last()
            .context(tr("音乐准备失败"))?;
        ensure!(
            status.success() && event["event"] == "result",
            "{}: {}",
            tr("音乐准备失败"),
            event["message"].as_str().unwrap_or("")
        );
        let path = PathBuf::from(event["path"].as_str().context(tr("音乐准备失败"))?);
        ensure!(
            path.is_file() && path.canonicalize()?.starts_with(cache.canonicalize()?),
            "{}",
            tr("音乐准备失败")
        );
        Ok(Some(path))
    }
}
impl Drop for Preparation {
    fn drop(&mut self) {
        let _ = self.child.kill();
        let _ = self.child.wait();
    }
}

#[derive(Default)]
pub struct Music {
    cue: Option<Cue>,
    game: PathBuf,
    player: Player,
    job: Option<Preparation>,
    ready: Option<PathBuf>,
    user_file: Option<tempfile::TempDir>,
    started: Option<Instant>,
    position: f64,
    failed: bool,
    finished: bool,
}
impl Music {
    pub fn reset(&mut self) {
        *self = Self::default();
    }

    fn pause(&mut self) {
        if let Some(start) = self.started.take() {
            self.position += start.elapsed().as_secs_f64();
        }
        self.player.stop();
        self.job = None;
    }

    pub fn preparing(&self) -> bool {
        self.job.is_some()
    }

    pub fn sync(
        &mut self,
        cue: Option<Cue>,
        active: bool,
        project: &Project,
        game: &Path,
        cache: &Path,
        elapsed: f64,
    ) -> Result<bool> {
        let result = self.sync_inner(cue, active, project, game, cache, elapsed);
        if result.is_err() {
            self.pause();
            self.failed = true;
        }
        result
    }

    fn sync_inner(
        &mut self,
        cue: Option<Cue>,
        active: bool,
        project: &Project,
        game: &Path,
        cache: &Path,
        elapsed: f64,
    ) -> Result<bool> {
        let Some(cue) = cue else {
            self.reset();
            return Ok(false);
        };
        let same_track = self
            .cue
            .as_ref()
            .is_some_and(|old| old.name == cue.name && old.origin == cue.origin)
            && self.game == game;
        if !same_track {
            self.reset();
            self.game = game.into();
        } else if self.cue != Some(cue.clone()) {
            self.pause();
            self.finished = false;
        }
        self.cue = Some(cue.clone());
        if !active {
            self.pause();
            self.failed = false;
            return Ok(false);
        }
        if self.failed || self.finished {
            return Ok(false);
        }
        let was_playing = self.player.playing();
        self.player.update()?;
        if was_playing && !self.player.playing() {
            self.started = None;
            self.position = 0.0;
            if cue.fade.is_some() {
                self.finished = true;
                return Ok(false);
            }
        }
        if self.ready.is_none() && self.job.is_none() {
            if cue.name.starts_with("user:") {
                let (folder, path) = user_audio(project, &cue.name)?;
                self.user_file = Some(folder);
                self.ready = Some(path);
            } else {
                ensure!(
                    !game.as_os_str().is_empty(),
                    "{}",
                    tr("请先在设置中选择游戏文件夹，再播放音乐")
                );
                let helper = crate::asset_extraction::helper_path()?;
                let reference = TrackReference::new(cache, game, &helper, &cue.name);
                self.ready = reference.as_ref().and_then(TrackReference::lookup);
                if self.ready.is_none() {
                    let mut job =
                        Preparation::spawn(&helper, game, cache, &["--music-name", &cue.name])?;
                    job.reference = reference;
                    self.job = Some(job);
                }
            }
        }
        if let Some(job) = self.job.as_mut() {
            let Some(path) = job.poll(cache)? else {
                return Ok(true);
            };
            if let Some(reference) = &job.reference {
                // A read-only cache must still allow playback.
                let _ = reference.save(&path);
            }
            self.ready = Some(path);
            self.job = None;
        }
        if !self.player.playing() {
            let fade = cue.fade.map(|seconds| (seconds - elapsed).max(0.0));
            if fade == Some(0.0) {
                self.finished = true;
                return Ok(false);
            }
            self.player
                .play_music(self.ready.as_ref().unwrap(), self.position, fade)?;
            self.started = Some(Instant::now());
        }
        Ok(false)
    }
}

fn user_audio(project: &Project, name: &str) -> Result<(tempfile::TempDir, PathBuf)> {
    let id = name.strip_prefix("user:").unwrap_or("");
    for (key, bytes) in &project.assets {
        if !key.ends_with("/content.json") {
            continue;
        }
        let Ok(meta) = serde_json::from_slice::<Value>(bytes) else {
            continue;
        };
        if meta["id"] != id || meta["type"] != "audio" {
            continue;
        }
        let file = meta["files"]["main"]
            .as_str()
            .context(tr("找不到音乐文件"))?;
        let relative = format!("{}{file}", key.strip_suffix("content.json").unwrap());
        lom_core::package::canonical_archive_name(&relative)?;
        let bytes = project
            .assets
            .get(&relative)
            .context(tr("找不到音乐文件"))?;
        let extension = Path::new(file)
            .extension()
            .and_then(|e| e.to_str())
            .unwrap_or("")
            .to_ascii_lowercase();
        ensure!(
            ["ogg", "wav"].contains(&extension.as_str()),
            "{}",
            tr("试听只支持 OGG/WAV")
        );
        let folder = tempfile::tempdir()?;
        let path = folder.path().join(format!("music.{extension}"));
        std::fs::write(&path, bytes)?;
        return Ok((folder, path));
    }
    anyhow::bail!("{}: {name}", tr("找不到音乐文件"))
}

#[cfg(all(test, unix))]
impl Music {
    /// A track that is already prepared, played by a stand-in for FFplay.
    pub(crate) fn stand_in(cue: Cue, ready: PathBuf, program: PathBuf) -> Self {
        let mut music = Self {
            cue: Some(cue),
            ready: Some(ready),
            ..Self::default()
        };
        music.player.test_program = Some(program);
        music
    }

    pub(crate) fn playing(&self) -> bool {
        self.player.playing()
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use serde_json::json;

    #[test]
    fn named_track_reference_reuses_the_ogg_only_while_sources_match() {
        let root = tempfile::tempdir().unwrap();
        let game = root.path().join("game");
        let bank = game.join("Mortal_Data/StreamingAssets/Audio/GeneratedSoundBanks/Windows");
        let helper = root.path().join("extractor");
        let cache = root.path().join("cache");
        std::fs::create_dir_all(&bank).unwrap();
        std::fs::create_dir_all(&cache).unwrap();
        for path in [
            bank.join("Music.bnk"),
            bank.join("SoundbanksInfo.xml"),
            helper.clone(),
            helper.with_file_name(if cfg!(windows) {
                "ww2ogg.exe"
            } else {
                "ww2ogg"
            }),
            helper.with_file_name("packed_codebooks_aoTuV_603.bin"),
            game.join("Mortal_Data/sharedassets2.assets"),
        ] {
            std::fs::write(path, b"fixture").unwrap();
        }
        let reference = || TrackReference::new(&cache, &game, &helper, "普通_001").unwrap();
        let ogg = cache.join(format!("{}.ogg", "a".repeat(64)));
        std::fs::write(&ogg, b"OggSfixture").unwrap();
        assert!(reference().lookup().is_none());
        reference().save(&ogg).unwrap();
        assert!(cache.join("普通_001.json").is_file());
        assert_eq!(reference().lookup(), Some(ogg.canonicalize().unwrap()));
        std::fs::write(&ogg, b"broken").unwrap();
        assert!(reference().lookup().is_none());
        std::fs::write(&ogg, b"OggSfixture").unwrap();
        std::fs::write(bank.join("Music.bnk"), b"updated game").unwrap();
        assert!(reference().lookup().is_none());
        assert!(TrackReference::new(&cache, &game, &helper, "../outside").is_none());
    }

    #[test]
    fn user_music_uses_its_own_bytes_and_rejects_missing_or_escaping_files() {
        let mut project = lom_core::scenario_addon::new_project("test");
        let key = "assets/user/music/test/content.json";
        project.assets.insert(
            key.into(),
            serde_json::to_vec(&json!({"id":"test","type":"audio","files":{"main":"song.ogg"}}))
                .unwrap(),
        );
        project.assets.insert(
            "assets/user/music/test/song.ogg".into(),
            b"OGG fixture".to_vec(),
        );
        let (folder, path) = user_audio(&project, "user:test").unwrap();
        assert_eq!(std::fs::read(&path).unwrap(), b"OGG fixture");
        drop(folder);
        assert!(!path.exists());
        assert!(user_audio(&project, "user:missing").is_err());
        project.assets.insert(
            key.into(),
            serde_json::to_vec(
                &json!({"id":"test","type":"audio","files":{"main":"../../outside.ogg"}}),
            )
            .unwrap(),
        );
        assert!(user_audio(&project, "user:test").is_err());
    }

    #[test]
    fn preparation_error_is_reported_once_and_pause_allows_retry() {
        let project = lom_core::scenario_addon::new_project("test");
        let mut music = Music::default();
        let cue = Some(Cue {
            name: "主題_001".into(),
            origin: "music".into(),
            fade: None,
        });
        let temp = tempfile::tempdir().unwrap();
        assert!(music
            .sync(cue.clone(), true, &project, Path::new(""), temp.path(), 0.0)
            .is_err());
        assert!(!music
            .sync(cue.clone(), true, &project, Path::new(""), temp.path(), 0.0)
            .unwrap());
        music
            .sync(
                cue.clone(),
                false,
                &project,
                Path::new(""),
                temp.path(),
                0.0,
            )
            .unwrap();
        assert!(music
            .sync(cue, true, &project, Path::new(""), temp.path(), 0.0)
            .is_err());
    }

    #[test]
    #[cfg(unix)]
    fn pause_resume_stop_and_drop_own_the_player_process() {
        use std::os::unix::fs::PermissionsExt;
        let temp = tempfile::tempdir().unwrap();
        let program = temp.path().join("player");
        std::fs::write(
            &program,
            "#!/bin/sh\nprintf '%s\\n' \"$@\" >> \"$0.log\"\nexec sleep 60\n",
        )
        .unwrap();
        std::fs::set_permissions(&program, std::fs::Permissions::from_mode(0o755)).unwrap();
        let audio = temp.path().join("song.ogg");
        std::fs::write(&audio, "fixture").unwrap();
        let cue = Cue {
            name: "主題_001".into(),
            origin: "music".into(),
            fade: None,
        };
        let mut music = Music {
            cue: Some(cue.clone()),
            ready: Some(audio),
            ..Music::default()
        };
        music.player.test_program = Some(program.clone());
        let project = lom_core::scenario_addon::new_project("test");
        music
            .sync(
                Some(cue.clone()),
                true,
                &project,
                Path::new(""),
                temp.path(),
                0.0,
            )
            .unwrap();
        std::thread::sleep(std::time::Duration::from_millis(30));
        music
            .sync(
                Some(cue.clone()),
                false,
                &project,
                Path::new(""),
                temp.path(),
                1.0,
            )
            .unwrap();
        assert!(!music.player.playing());
        assert!(music.position > 0.0);
        music
            .sync(
                Some(cue.clone()),
                true,
                &project,
                Path::new(""),
                temp.path(),
                1.0,
            )
            .unwrap();
        std::thread::sleep(std::time::Duration::from_millis(30));
        assert!(music.player.playing());
        let args = std::fs::read_to_string(program.with_extension("log")).unwrap();
        let offsets: Vec<f64> = args
            .lines()
            .collect::<Vec<_>>()
            .windows(2)
            .filter(|w| w[0] == "-af")
            .map(|w| {
                w[1].strip_prefix("atrim=start=")
                    .unwrap()
                    .split(',')
                    .next()
                    .unwrap()
                    .parse()
                    .unwrap()
            })
            .collect();
        assert_eq!(offsets.len(), 2);
        assert_eq!(offsets[0], 0.0);
        assert!(offsets[1] > 0.0);
        music
            .sync(None, true, &project, Path::new(""), temp.path(), 0.0)
            .unwrap();
        assert!(!music.player.playing());
        assert!(music.ready.is_none());
    }
}
