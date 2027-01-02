//! VFX frames which the plugin captured from the installed game
//! (`src/LoMScenarioAddon/EffectCapture.cs`). They are game assets: read only.
use eframe::egui::{self, Color32, Pos2, Rect, Vec2};
use serde_json::Value;
use std::{
    collections::BTreeMap,
    path::{Path, PathBuf},
    time::SystemTime,
};

const INDEX: &str = "index.json";
/// About 120 MB of 640x360 frames: several effects of one step, each looping.
const KEPT_FRAMES: usize = 128;

/// Where a capture is written, in the order they are searched.
pub fn capture_folders(game: &Path) -> Vec<PathBuf> {
    if game.as_os_str().is_empty() {
        return Vec::new();
    }
    ["", "LoMDev"]
        .iter()
        .map(|sub| {
            game.join(sub)
                .join("BepInEx/LoMScenarioAddon/reference/effects")
        })
        .collect()
}

struct Clip {
    folder: PathBuf,
    frames: usize,
    looping: bool,
    still: usize,
    fps: f64,
    world: [f32; 2],
    camera: [f32; 2],
}

#[derive(Default)]
pub struct Effects {
    pub folders: Vec<PathBuf>,
    indexes: BTreeMap<PathBuf, (Option<SystemTime>, Value)>,
    /// Decoded frames with the draw which used each last.
    textures: BTreeMap<PathBuf, (u64, egui::TextureHandle)>,
    draws: u64,
}

impl Effects {
    fn clip(&mut self, name: &str) -> Option<Clip> {
        for folder in &self.folders {
            let path = folder.join(INDEX);
            let Ok(metadata) = std::fs::metadata(&path) else {
                continue;
            };
            let modified = metadata.modified().ok();
            if self.indexes.get(&path).is_none_or(|(m, _)| *m != modified) {
                let index = std::fs::read(&path)
                    .ok()
                    .and_then(|bytes| serde_json::from_slice(&bytes).ok())
                    .unwrap_or(Value::Null);
                self.textures.clear();
                self.indexes.insert(path.clone(), (modified, index));
            }
            let index = &self.indexes[&path].1;
            let effect = &index["effects"][name];
            let frames = effect["frames"].as_u64().unwrap_or(0) as usize;
            let sub = effect["folder"].as_str().unwrap_or("");
            let plain = !sub.is_empty()
                && sub
                    .chars()
                    .all(|c| c.is_alphanumeric() || c == '_' || c == '-');
            if frames == 0 || !plain {
                continue;
            }
            let number = |key: &str, default: f64| index[key].as_f64().unwrap_or(default) as f32;
            return Some(Clip {
                folder: folder.join(sub),
                frames: frames.min(600),
                looping: effect["looping"].as_bool().unwrap_or(false),
                still: effect["still"].as_u64().unwrap_or(0) as usize,
                fps: index["fps"].as_f64().filter(|v| *v > 0.0).unwrap_or(15.0),
                world: [number("world_width", 19.2), number("world_height", 10.8)],
                camera: [number("camera_x", 0.0), number("camera_y", 0.0)],
            });
        }
        None
    }

    /// How long one run of a captured effect takes. A looping one has no end.
    pub fn seconds(&mut self, name: &str) -> Option<f64> {
        let clip = self.clip(name)?;
        (!clip.looping).then(|| clip.frames as f64 / clip.fps)
    }

    /// Draw the effect of `node` over the stage. `false` when it has no frames.
    /// Without `elapsed` (not playing) its most visible frame is shown.
    pub fn draw(
        &mut self,
        ctx: &egui::Context,
        painter: &egui::Painter,
        node: &Value,
        stage: Rect,
        elapsed: Option<f64>,
    ) -> bool {
        let Some(clip) = self.clip(node["name"].as_str().unwrap_or("")) else {
            return false;
        };
        let frame = match elapsed {
            None => clip.still.min(clip.frames - 1),
            Some(seconds) => {
                let frame = (seconds.max(0.0) * clip.fps) as usize;
                if clip.looping {
                    frame % clip.frames
                } else if frame < clip.frames {
                    frame
                } else {
                    return true; // the run is over
                }
            }
        };
        let path = clip.folder.join(format!("{frame:04}.png"));
        self.draws += 1;
        if !self.textures.contains_key(&path) {
            let Some(image) = load(&path) else {
                return false;
            };
            if self.textures.len() >= KEPT_FRAMES {
                let oldest = self.textures.iter().min_by_key(|(_, (used, _))| *used);
                if let Some(oldest) = oldest.map(|(key, _)| key.clone()) {
                    self.textures.remove(&oldest);
                }
            }
            let texture =
                ctx.load_texture(path.to_string_lossy(), image, egui::TextureOptions::LINEAR);
            self.textures.insert(path.clone(), (0, texture));
        }
        let (used, texture) = self.textures.get_mut(&path).unwrap();
        *used = self.draws;
        let texture = texture.id();
        let number = |key: &str, default: f64| node[key].as_f64().unwrap_or(default) as f32;
        // The stage is 19.2x10.8 world units. The frame was taken with the
        // effect at (0, 0), and `a`/`b` scale it about that point.
        let unit = Vec2::new(stage.width() / 19.2, stage.height() / 10.8);
        let size = Vec2::new(clip.world[0], clip.world[1]) * unit;
        let origin = Vec2::new(
            0.5 - clip.camera[0] / clip.world[0],
            0.5 + clip.camera[1] / clip.world[1],
        );
        let at = stage.center() + Vec2::new(number("x", 0.0), -number("y", 0.0)) * unit;
        let scale = Vec2::new(number("a", 1.0), number("b", 1.0));
        let first = at - origin * size * scale;
        let second = at + (Vec2::splat(1.0) - origin) * size * scale;
        // A negative scale mirrors the picture.
        let mut uv = Rect::from_min_max(Pos2::ZERO, Pos2::new(1.0, 1.0));
        if scale.x < 0.0 {
            std::mem::swap(&mut uv.min.x, &mut uv.max.x);
        }
        if scale.y < 0.0 {
            std::mem::swap(&mut uv.min.y, &mut uv.max.y);
        }
        painter.with_clip_rect(stage).image(
            texture,
            Rect::from_two_pos(first, second),
            uv,
            Color32::WHITE,
        );
        true
    }
}

/// The colours are premultiplied: light which adds to the picture has no alpha.
fn load(path: &Path) -> Option<egui::ColorImage> {
    let image = image::open(path).ok()?.into_rgba8();
    (image.width() <= 2048 && image.height() <= 2048).then(|| {
        egui::ColorImage::from_rgba_premultiplied(
            [image.width() as usize, image.height() as usize],
            image.as_raw(),
        )
    })
}

#[cfg(test)]
mod tests {
    use super::*;
    use serde_json::json;

    fn capture() -> tempfile::TempDir {
        let temp = tempfile::tempdir().unwrap();
        std::fs::write(
            temp.path().join(INDEX),
            json!({"format":1,"fps":10,"world_width":19.2,"world_height":10.8,"effects":{
                "Once_001":{"folder":"Once_001","frames":3,"looping":false,"still":1},
                "Loop_001":{"folder":"Loop_001","frames":2,"looping":true,"still":0}}})
            .to_string(),
        )
        .unwrap();
        for (folder, frames) in [("Once_001", 3), ("Loop_001", 2)] {
            std::fs::create_dir(temp.path().join(folder)).unwrap();
            for i in 0..frames {
                image::RgbaImage::from_pixel(16, 9, image::Rgba([90, 0, 0, 90]))
                    .save(temp.path().join(folder).join(format!("{i:04}.png")))
                    .unwrap();
            }
        }
        temp
    }

    /// The textured rectangle and the texture name of one drawn frame.
    fn draw(
        effects: &mut Effects,
        node: Value,
        elapsed: Option<f64>,
    ) -> (bool, Option<(String, Rect)>) {
        let context = egui::Context::default();
        effects.textures.clear();
        let mut drawn = false;
        let output = context.run(Default::default(), |ctx| {
            egui::CentralPanel::default().show(ctx, |ui| {
                let stage = Rect::from_min_size(Pos2::ZERO, Vec2::new(192.0, 108.0));
                drawn = effects.draw(ctx, ui.painter(), &node, stage, elapsed);
            });
        });
        let mesh = output.shapes.into_iter().find_map(|s| match s.shape {
            egui::Shape::Mesh(mesh) if mesh.texture_id != egui::TextureId::default() => {
                Some(mesh.calc_bounds())
            }
            _ => None,
        });
        let name = effects.textures.keys().next().map(|p| {
            p.strip_prefix(&effects.folders[0])
                .unwrap()
                .display()
                .to_string()
                .replace('\\', "/")
        });
        (drawn, mesh.map(|rect| (name.unwrap(), rect)))
    }

    #[test]
    fn captured_effects_play_over_time_and_others_are_left_to_the_marker() {
        let temp = capture();
        let mut effects = Effects {
            folders: vec![temp.path().to_owned()],
            ..Default::default()
        };
        let once = || json!({"type":"effect","name":"Once_001"});
        let shown =
            |effects: &mut Effects, node, elapsed| draw(effects, node, elapsed).1.map(|d| d.0);
        assert_eq!(
            shown(&mut effects, once(), Some(0.0)).unwrap(),
            "Once_001/0000.png"
        );
        assert_eq!(
            shown(&mut effects, once(), Some(0.25)).unwrap(),
            "Once_001/0002.png"
        );
        assert_eq!(
            shown(&mut effects, once(), None).unwrap(),
            "Once_001/0001.png"
        );
        // Over: nothing is drawn, and the marker does not come back.
        assert_eq!(draw(&mut effects, once(), Some(0.35)), (true, None));
        let looping = json!({"type":"effect","name":"Loop_001"});
        assert_eq!(
            shown(&mut effects, looping, Some(0.35)).unwrap(),
            "Loop_001/0001.png"
        );
        assert_eq!(
            draw(&mut effects, json!({"name":"Unknown_001"}), Some(0.0)),
            (false, None)
        );
        assert_eq!(effects.seconds("Once_001"), Some(0.3));
        assert_eq!(effects.seconds("Loop_001"), None);
    }

    #[test]
    fn effects_drawn_together_keep_their_frames() {
        let temp = capture();
        let mut effects = Effects {
            folders: vec![temp.path().to_owned()],
            ..Default::default()
        };
        let context = egui::Context::default();
        let mut ids = Vec::new();
        for _ in 0..2 {
            let output = context.run(Default::default(), |ctx| {
                egui::CentralPanel::default().show(ctx, |ui| {
                    let stage = Rect::from_min_size(Pos2::ZERO, Vec2::new(192.0, 108.0));
                    for name in ["Once_001", "Loop_001"] {
                        effects.draw(ctx, ui.painter(), &json!({"name":name}), stage, None);
                    }
                });
            });
            ids.push(
                output
                    .shapes
                    .into_iter()
                    .filter_map(|s| match s.shape {
                        egui::Shape::Mesh(mesh) => Some(mesh.texture_id),
                        _ => None,
                    })
                    .collect::<Vec<_>>(),
            );
        }
        assert_eq!(effects.textures.len(), 2);
        assert_eq!(ids[0], ids[1]);
    }

    #[test]
    fn position_and_scale_move_and_stretch_the_picture() {
        let temp = capture();
        let mut effects = Effects {
            folders: vec![temp.path().to_owned()],
            ..Default::default()
        };
        let node = json!({"name":"Once_001","x":1.0,"y":2.0,"a":0.5,"b":0.5});
        let rect = draw(&mut effects, node, None).1.unwrap().1;
        // 10 points are one world unit here.
        assert!(
            (rect.center() - Pos2::new(106.0, 34.0)).length() < 0.5,
            "{rect:?}"
        );
        assert!(
            (rect.size() - Vec2::new(96.0, 54.0)).length() < 0.5,
            "{rect:?}"
        );
    }
}
