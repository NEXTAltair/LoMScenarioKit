// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the repository game-linking exception.
//! Sound effects and ambience of the stage preview. Each runs in its own player,
//! so they never interrupt the BGM.
use crate::{audio::Player, i18n::tr, preview_music::Preparation};
use anyhow::{ensure, Context, Result};
use std::{
    collections::HashMap,
    hash::{BuildHasher, Hasher},
    path::{Path, PathBuf},
    time::Instant,
};

#[derive(Clone, Debug, Default, PartialEq)]
pub struct Cue {
    /// One-shot effects the current step starts.
    pub effects: Vec<String>,
    /// The ambience looping at the current step.
    pub ambience: Option<String>,
    /// Seconds of the ambience fadeout the current step performs.
    pub fade: Option<f64>,
}

type Key = (&'static str, String);

/// One of the files a play picks from, with the volume and pitch ranges of Wwise.
#[derive(Clone)]
struct Choice {
    file: PathBuf,
    rate: f64,
    weight: f64,
    volume: [f64; 2],
    pitch: [f64; 2],
}

impl Choice {
    /// FFmpeg filters for one play of this file.
    fn tone(&self) -> String {
        let draw = |[low, high]: [f64; 2]| low + (high - low) * random();
        let (volume, pitch) = (draw(self.volume), draw(self.pitch));
        let mut filters = Vec::new();
        if pitch != 0.0 {
            let shifted = (self.rate * 2f64.powf(pitch / 1200.0)).round();
            filters.push(format!("asetrate={shifted},aresample={}", self.rate));
        }
        if volume != 0.0 {
            filters.push(format!("volume={volume}dB"));
        }
        filters.join(",")
    }
}

/// A number in 0..1. Which take plays needs no better randomness than this.
fn random() -> f64 {
    let bits = std::collections::hash_map::RandomState::new()
        .build_hasher()
        .finish();
    (bits >> 11) as f64 / (1u64 << 53) as f64
}

fn pick(choices: &[Choice]) -> &Choice {
    let mut left = random() * choices.iter().map(|c| c.weight).sum::<f64>();
    choices
        .iter()
        .find(|c| {
            left -= c.weight;
            left < 0.0
        })
        .unwrap_or(&choices[choices.len() - 1])
}

fn load(manifest: &Path) -> Result<Vec<Choice>> {
    let listed = lom_core::load_json(manifest)?;
    let cache = manifest.parent().context(tr("音乐准备失败"))?;
    let pair = |value: &serde_json::Value| {
        [
            value[0].as_f64().unwrap_or(0.0),
            value[1].as_f64().unwrap_or(0.0),
        ]
    };
    let mut choices = Vec::new();
    for entry in listed["choices"].as_array().context(tr("音乐准备失败"))? {
        let name = entry["file"].as_str().context(tr("音乐准备失败"))?;
        let file = lom_core::package::resolve_confined_file(cache, &cache.join(name))?;
        choices.push(Choice {
            file,
            rate: entry["rate"].as_f64().context(tr("音乐准备失败"))?,
            weight: entry["weight"].as_f64().unwrap_or(1.0).max(0.0),
            volume: pair(&entry["volume"]),
            pitch: pair(&entry["pitch"]),
        });
    }
    ensure!(!choices.is_empty(), "{}", tr("音乐准备失败"));
    Ok(choices)
}

struct Ambience {
    name: String,
    fade: Option<f64>,
    player: Player,
    started: Option<Instant>,
    position: f64,
    /// Reported once; silent until a pause, a reset or another fade.
    failed: bool,
}

fn play_ambience(
    ambience: &mut Ambience,
    choices: Option<&[Choice]>,
    fade: Option<f64>,
) -> Result<()> {
    ambience.player.update()?;
    if let (Some(choices), false) = (choices, ambience.player.playing()) {
        let choice = &choices[0];
        ambience
            .player
            .play_cue(&choice.file, ambience.position, fade, true, &choice.tone())?;
        ambience.started = Some(Instant::now());
    }
    Ok(())
}

#[derive(Default)]
pub struct Sounds {
    game: PathBuf,
    /// Prepared sounds, and `None` for those that failed until the next reset.
    known: HashMap<Key, Option<Vec<Choice>>>,
    jobs: HashMap<Key, Preparation>,
    /// The step whose effects are still waiting for the extractor.
    step: Option<u64>,
    pending: Vec<String>,
    effects: Vec<Player>,
    ambience: Option<Ambience>,
    #[cfg(test)]
    test_program: Option<PathBuf>,
}

impl Sounds {
    /// Another chapter, step selection or project: nothing keeps sounding.
    pub fn reset(&mut self) {
        self.pause();
        self.ambience = None;
        self.step = None;
        self.known.retain(|_, choices| choices.is_some());
    }

    /// The pause button. Resuming continues the ambience; effects are not replayed.
    pub fn pause(&mut self) {
        self.effects.clear();
        self.pending.clear();
        self.jobs.clear();
        self.hold_ambience();
        if let Some(ambience) = &mut self.ambience {
            ambience.failed = false;
        }
    }

    pub fn preparing(&self) -> bool {
        !self.jobs.is_empty()
    }

    fn hold_ambience(&mut self) {
        if let Some(ambience) = &mut self.ambience {
            if let Some(started) = ambience.started.take() {
                ambience.position += started.elapsed().as_secs_f64();
            }
            ambience.player.stop();
        }
    }

    fn player(&self) -> Player {
        #[allow(unused_mut)]
        let mut player = Player::default();
        #[cfg(test)]
        {
            player.test_program = self.test_program.clone();
        }
        player
    }

    /// Returns true while the current step waits for a sound to be prepared.
    /// An inactive preview stops the ambience; effects already playing finish.
    pub fn sync(
        &mut self,
        cue: Cue,
        step: u64,
        active: bool,
        game: &Path,
        cache: &Path,
        elapsed: f64,
    ) -> Result<bool> {
        if self.game != game {
            self.reset();
            self.known.clear();
            self.game = game.into();
        }
        let mut failure = None;
        self.effects.retain_mut(|player| {
            if let Err(error) = player.update() {
                failure = Some(error);
            }
            player.playing()
        });
        if !active {
            self.pending.clear();
            self.hold_ambience();
            return failure.map_or(Ok(false), Err);
        }
        if self.step != Some(step) {
            self.step = Some(step);
            self.pending = cue.effects.clone();
        }
        // Moving on abandons the sounds nobody waits for any more.
        let wanted = &self.pending;
        self.jobs.retain(|(kind, name), _| match *kind {
            "env" => cue.ambience.as_ref() == Some(name),
            _ => wanted.contains(name),
        });
        let pending = std::mem::take(&mut self.pending);
        for name in pending {
            match self.choices(("sound", name.clone()), game, cache) {
                // Still preparing, unless it failed before and stays silent.
                Ok(None) => {
                    if self.jobs.contains_key(&("sound", name.clone())) {
                        self.pending.push(name);
                    }
                }
                Ok(Some(choices)) => {
                    let choice = pick(&choices);
                    let mut player = self.player();
                    match player.play_cue(&choice.file, 0.0, None, false, &choice.tone()) {
                        Ok(()) => self.effects.push(player),
                        Err(error) => failure = Some(error),
                    }
                }
                Err(error) => failure = Some(error),
            }
        }
        if let Err(error) = self.sync_ambience(&cue, game, cache, elapsed) {
            failure = Some(error);
        }
        let waiting = !self.pending.is_empty()
            || cue
                .ambience
                .as_ref()
                .is_some_and(|name| self.jobs.contains_key(&("env", name.clone())));
        failure.map_or(Ok(waiting), Err)
    }

    fn sync_ambience(&mut self, cue: &Cue, game: &Path, cache: &Path, elapsed: f64) -> Result<()> {
        let Some(name) = &cue.ambience else {
            self.ambience = None;
            return Ok(());
        };
        // The game does not restart an ambience that is already playing. A
        // finished fadeout ends it, so the same name starts over after one.
        if !self
            .ambience
            .as_ref()
            .is_some_and(|a| &a.name == name && (a.fade.is_none() || cue.fade.is_some()))
        {
            self.ambience = Some(Ambience {
                name: name.clone(),
                fade: None,
                player: self.player(),
                started: None,
                position: 0.0,
                failed: false,
            });
        }
        if self.ambience.as_ref().is_some_and(|a| a.fade != cue.fade) {
            self.hold_ambience();
            self.ambience.as_mut().unwrap().failed = false;
        }
        let choices = self.choices(("env", name.clone()), game, cache)?;
        let ambience = self.ambience.as_mut().unwrap();
        ambience.fade = cue.fade;
        if ambience.failed {
            return Ok(());
        }
        let fade = cue.fade.map(|seconds| (seconds - elapsed).max(0.0));
        if fade == Some(0.0) {
            ambience.player.stop();
            ambience.started = None;
            return Ok(());
        }
        let played = play_ambience(ambience, choices.as_deref(), fade);
        ambience.failed = played.is_err();
        played
    }

    /// The prepared files of a sound, or `None` while the extractor runs. A
    /// failure is reported once and the sound stays silent until the next reset.
    fn choices(&mut self, key: Key, game: &Path, cache: &Path) -> Result<Option<Vec<Choice>>> {
        if let Some(known) = self.known.get(&key) {
            return Ok(Some(known.clone().unwrap_or_default()).filter(|c| !c.is_empty()));
        }
        let result = self.prepare(&key, game, cache);
        match &result {
            Ok(Some(choices)) => {
                self.known.insert(key.clone(), Some(choices.clone()));
                self.jobs.remove(&key);
            }
            Ok(None) => {}
            Err(_) => {
                self.known.insert(key.clone(), None);
                self.jobs.remove(&key);
            }
        }
        result.with_context(|| key.1.clone())
    }

    fn prepare(&mut self, key: &Key, game: &Path, cache: &Path) -> Result<Option<Vec<Choice>>> {
        if !self.jobs.contains_key(key) {
            ensure!(
                !game.as_os_str().is_empty(),
                "{}",
                tr("请先在设置中选择游戏文件夹，再播放音乐")
            );
            let helper = crate::asset_extraction::helper_path()?;
            let job = Preparation::spawn(
                &helper,
                game,
                cache,
                &["--sound-kind", key.0, "--sound-name", &key.1],
            )?;
            self.jobs.insert(key.clone(), job);
        }
        let job = self.jobs.get_mut(key).unwrap();
        job.poll(cache)?.map(|manifest| load(&manifest)).transpose()
    }
}

#[cfg(all(test, unix))]
impl Sounds {
    /// Prepared effect `hit` and ambience `rain`, played by a stand-in for FFplay.
    pub(crate) fn stand_in(folder: &Path, program: PathBuf) -> Self {
        let mut sounds = Self {
            game: folder.into(),
            test_program: Some(program),
            ..Self::default()
        };
        for (kind, name) in [("sound", "hit"), ("env", "rain")] {
            let file = folder.join(format!("{name}.wav"));
            std::fs::write(&file, "fixture").unwrap();
            let choice = Choice {
                file,
                rate: 16000.0,
                weight: 1.0,
                volume: [-2.0, -2.0],
                pitch: [1200.0, 1200.0],
            };
            sounds.known.insert((kind, name.into()), Some(vec![choice]));
        }
        sounds
    }
}

#[cfg(all(test, unix))]
mod tests {
    use super::*;
    use std::{os::unix::fs::PermissionsExt, process::Command, time::Duration};

    struct Fixture {
        temp: tempfile::TempDir,
        sounds: Sounds,
    }

    /// A player that records its arguments and pid, then keeps running.
    fn fixture() -> Fixture {
        let temp = tempfile::tempdir().unwrap();
        let program = temp.path().join("player");
        std::fs::write(
            &program,
            "#!/bin/sh\nprintf '%s ' \"$$\" \"$@\" >> \"$0.log\"\necho >> \"$0.log\"\nexec sleep 60\n",
        )
        .unwrap();
        std::fs::set_permissions(&program, std::fs::Permissions::from_mode(0o755)).unwrap();
        let sounds = Sounds::stand_in(temp.path(), program);
        Fixture { temp, sounds }
    }

    impl Fixture {
        fn sync(&mut self, cue: &Cue, step: u64, active: bool, elapsed: f64) {
            let game = self.temp.path().to_owned();
            assert!(!self
                .sounds
                .sync(cue.clone(), step, active, &game, &game, elapsed)
                .unwrap());
            std::thread::sleep(Duration::from_millis(40));
        }
        /// (pid, arguments) of every player started so far.
        fn launches(&self) -> Vec<(String, String)> {
            std::fs::read_to_string(self.temp.path().join("player.log"))
                .unwrap_or_default()
                .lines()
                .map(|line| {
                    let (pid, args) = line.split_once(' ').unwrap();
                    (pid.into(), args.into())
                })
                .collect()
        }
    }

    fn alive(pid: &str) -> bool {
        Command::new("kill")
            .args(["-0", pid])
            .stderr(std::process::Stdio::null())
            .status()
            .unwrap()
            .success()
    }

    fn cue(effects: &[&str], ambience: Option<&str>, fade: Option<f64>) -> Cue {
        Cue {
            effects: effects.iter().map(|name| (*name).into()).collect(),
            ambience: ambience.map(Into::into),
            fade,
        }
    }

    #[test]
    fn an_effect_plays_once_per_step_entry_with_its_wwise_tone() {
        let mut f = fixture();
        let hit = cue(&["hit"], None, None);
        f.sync(&hit, 1, false, 0.0);
        assert!(f.launches().is_empty());
        f.sync(&hit, 1, true, 0.0);
        f.sync(&hit, 1, true, 0.1);
        assert_eq!(f.launches().len(), 1);
        let args = &f.launches()[0].1;
        assert!(args.contains("-loop 1 "), "{args}");
        assert!(
            args.contains("asetrate=32000,aresample=16000,volume=-2dB"),
            "{args}"
        );
        // The same effect on the next step overlaps the first one.
        f.sync(&hit, 2, true, 0.0);
        let launches = f.launches();
        assert_eq!(launches.len(), 2);
        assert!(launches.iter().all(|(pid, _)| alive(pid)));
        f.sounds.pause();
        assert!(launches.iter().all(|(pid, _)| !alive(pid)));
        f.sync(&hit, 2, true, 0.0);
        assert_eq!(f.launches().len(), 2);
    }

    #[test]
    fn ambience_loops_across_steps_and_resumes_after_a_pause() {
        let mut f = fixture();
        let rain = cue(&[], Some("rain"), None);
        f.sync(&rain, 1, true, 0.0);
        f.sync(&cue(&["hit"], Some("rain"), None), 2, true, 0.0);
        let launches = f.launches();
        assert_eq!(launches.len(), 2);
        assert!(launches[0].1.contains("-loop 0 "), "{}", launches[0].1);
        assert!(alive(&launches[0].0));
        // A preview that ran to its end stops the loop; the effect finishes.
        f.sync(&rain, 2, false, 0.0);
        assert!(!alive(&launches[0].0));
        assert!(alive(&launches[1].0));
        f.sync(&rain, 2, true, 0.0);
        let resumed = &f.launches()[2];
        assert!(!resumed.1.contains("atrim=start=0,"), "{}", resumed.1);
        f.sounds.reset();
        assert!(!alive(&resumed.0));
        assert!(!alive(&launches[1].0));
        assert!(f.sounds.ambience.is_none());
    }

    #[test]
    fn fadeout_ends_the_ambience_and_drop_reaps_every_player() {
        let mut f = fixture();
        let rain = cue(&[], Some("rain"), None);
        f.sync(&rain, 1, true, 0.0);
        let fading = cue(&[], Some("rain"), Some(2.0));
        f.sync(&fading, 2, true, 0.5);
        let launches = f.launches();
        assert!(!alive(&launches[0].0));
        assert!(
            launches[1].1.contains("afade=t=out:st=0:d=1.5"),
            "{}",
            launches[1].1
        );
        f.sync(&fading, 2, true, 2.0);
        assert!(!alive(&launches[1].0));
        assert_eq!(f.launches().len(), 2);
        // Playing the same name again after a fadeout starts it over.
        f.sync(&rain, 3, true, 0.0);
        f.sync(&cue(&["hit"], Some("rain"), None), 4, true, 0.0);
        let launches = f.launches();
        assert!(
            launches[2].1.contains("atrim=start=0,"),
            "{}",
            launches[2].1
        );
        drop(f.sounds);
        assert!(!alive(&launches[2].0));
        assert!(!alive(&launches[3].0));
    }

    #[test]
    fn a_sound_that_cannot_be_prepared_is_reported_once_without_holding_the_step() {
        let temp = tempfile::tempdir().unwrap();
        let mut sounds = Sounds::default();
        let missing = cue(&["hit"], None, None);
        let mut sync =
            |step| sounds.sync(missing.clone(), step, true, Path::new(""), temp.path(), 0.0);
        assert!(sync(1).is_err());
        assert!(!sync(1).unwrap());
        assert!(!sync(2).unwrap());
    }

    #[test]
    fn a_player_that_fails_is_not_restarted_every_frame() {
        let mut f = fixture();
        let program = f.temp.path().join("player");
        std::fs::write(
            &program,
            "#!/bin/sh\necho run >> \"$0.log\"\necho 'no audio device' >&2\nexit 1\n",
        )
        .unwrap();
        let rain = cue(&[], Some("rain"), None);
        let game = f.temp.path().to_owned();
        let mut errors = 0;
        for _ in 0..4 {
            errors += f
                .sounds
                .sync(rain.clone(), 1, true, &game, &game, 0.0)
                .is_err() as usize;
            std::thread::sleep(Duration::from_millis(40));
        }
        let runs = || {
            std::fs::read_to_string(program.with_extension("log"))
                .unwrap()
                .lines()
                .count()
        };
        assert_eq!((errors, runs()), (1, 1));
        // Pausing and resuming is a deliberate retry.
        f.sounds.pause();
        f.sounds.sync(rain, 1, true, &game, &game, 0.0).unwrap();
        std::thread::sleep(Duration::from_millis(40));
        assert_eq!(runs(), 2);
    }

    #[test]
    fn moving_on_abandons_the_extraction_of_the_previous_step() {
        let temp = tempfile::tempdir().unwrap();
        let mut sounds = Sounds {
            game: temp.path().into(),
            ..Sounds::default()
        };
        let slow =
            Preparation::spawn(Path::new("sleep"), temp.path(), temp.path(), &["60"]).unwrap();
        sounds.jobs.insert(("sound", "hit".into()), slow);
        sounds.step = Some(1);
        sounds.pending = vec!["hit".into()];
        assert!(!sounds
            .sync(cue(&[], None, None), 2, true, temp.path(), temp.path(), 0.0)
            .unwrap());
        assert!(!sounds.preparing());
    }

    #[test]
    fn weighted_takes_are_picked_and_read_from_the_manifest() {
        let temp = tempfile::tempdir().unwrap();
        std::fs::write(temp.path().join("a.wav"), "a").unwrap();
        std::fs::write(temp.path().join("b.wav"), "b").unwrap();
        let manifest = temp.path().join("hit.json");
        std::fs::write(
            &manifest,
            r#"{"choices":[{"file":"a.wav","rate":8000,"weight":0,"volume":[0,0],"pitch":[0,0]},
                {"file":"b.wav","rate":8000,"weight":3,"volume":[0,0],"pitch":[0,0]}]}"#,
        )
        .unwrap();
        let choices = load(&manifest).unwrap();
        assert!((0..20).all(|_| pick(&choices).file.ends_with("b.wav")));
        assert_eq!(pick(&choices).tone(), "");
        std::fs::write(
            &manifest,
            r#"{"choices":[{"file":"../outside.wav","rate":8000}]}"#,
        )
        .unwrap();
        assert!(load(&manifest).is_err());
    }
}
