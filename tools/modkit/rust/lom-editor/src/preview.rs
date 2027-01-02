// LoMScenarioKit modifications: Copyright (C) 2026 NEXTAltair, 2026-10-27.
// GPL-3.0-only with the repository game-linking exception; upstream portions retain MIT.
use crate::i18n::tr;
use eframe::egui::{self, Color32, FontId, Pos2, Rect, Stroke, TextureHandle, Vec2};
use lom_core::project::Project;
use serde_json::{json, Value};
use std::{
    collections::{BTreeMap, VecDeque},
    path::{Path, PathBuf},
};

#[path = "preview_game_ui.rs"]
mod game_ui;

#[path = "flow_graph.rs"]
mod flow_graph;

pub fn edges(story: &Value) -> Vec<(String, String, String)> {
    edges_with_labels(story, false)
}
fn localized_edges(story: &Value) -> Vec<(String, String, String)> {
    edges_with_labels(story, true)
}
fn edges_with_labels(story: &Value, localized: bool) -> Vec<(String, String, String)> {
    let translate = |source: &str| {
        if localized {
            tr(source)
        } else {
            source.to_owned()
        }
    };
    let mut out = Vec::new();
    for (index, node) in story["nodes"].as_array().into_iter().flatten().enumerate() {
        let id = text(node, "id");
        for target in lom_core::analysis::successors(story, index) {
            let mut labels = Vec::new();
            for (key, label) in [
                ("goto", "跳转"),
                ("win", "胜利"),
                ("lose", "失败"),
                ("success", "成功"),
                ("failure", "失败"),
            ] {
                if node[key].as_str() == Some(&target) {
                    labels.push(translate(label));
                }
            }
            for key in ["options", "cases", "bands", "results"] {
                for (i, row) in node[key].as_array().into_iter().flatten().enumerate() {
                    for jump in ["goto", "goto_大成功", "goto_成功", "goto_失败"] {
                        if row[jump].as_str() == Some(&target) {
                            let mut label = match key {
                                "cases" => {
                                    let source = node["source"].as_str().unwrap_or("mod");
                                    match (source, row["value"].as_i64()) {
                                        ("mod" | "condition", Some(1)) => {
                                            translate("条件成立（1）")
                                        }
                                        ("mod" | "condition", Some(2)) => {
                                            translate("条件不成立（2）")
                                        }
                                        _ => {
                                            let op = if source == "game" {
                                                "="
                                            } else {
                                                row["op"].as_str().unwrap_or(">=")
                                            };
                                            if localized {
                                                crate::i18n::text(
                                                    "条件 {arg0} {arg1}",
                                                    &[
                                                        ("arg0", op.into()),
                                                        ("arg1", row["value"].to_string()),
                                                    ],
                                                )
                                            } else {
                                                format!("条件 {op} {}", row["value"])
                                            }
                                        }
                                    }
                                }
                                _ => row["text"]
                                    .as_str()
                                    .filter(|s| !s.is_empty())
                                    .map(str::to_owned)
                                    .unwrap_or_else(|| {
                                        format!(
                                            "{} {}",
                                            translate(if key == "bands" || key == "results" {
                                                "区间"
                                            } else {
                                                "选项"
                                            }),
                                            i + 1
                                        )
                                    }),
                            };
                            if let Some(outcome) = jump.strip_prefix("goto_") {
                                label.push_str(&format!(" · {}", translate(outcome)));
                            }
                            if !labels.contains(&label) {
                                labels.push(label);
                            }
                        }
                    }
                }
            }
            out.push((
                id.to_owned(),
                target,
                if labels.is_empty() {
                    translate("下一步")
                } else {
                    labels.join(" / ")
                },
            ));
        }
    }
    out
}
pub fn route(story: &Value, target: &str) -> Option<Vec<String>> {
    let ns = story["nodes"].as_array()?;
    let start = story["start"]
        .as_str()
        .or_else(|| ns.first()?.get("id")?.as_str())?;
    let links = edges(story);
    let mut queue = VecDeque::from([start.to_owned()]);
    let mut prev: BTreeMap<String, Option<String>> = BTreeMap::from([(start.into(), None)]);
    while let Some(id) = queue.pop_front() {
        if id == target {
            let mut out = vec![id.clone()];
            let mut cur = id;
            while let Some(Some(p)) = prev.get(&cur) {
                out.push(p.clone());
                cur = p.clone();
            }
            out.reverse();
            return Some(out);
        }
        for (_, to, _) in links.iter().filter(|(from, _, _)| from == &id) {
            if !prev.contains_key(to) {
                prev.insert(to.clone(), Some(id.clone()));
                queue.push_back(to.clone());
            }
        }
    }
    None
}
pub fn simulate(story: &Value, target: &str) -> Value {
    simulate_until(story, target, true)
}
fn simulate_until(story: &Value, target: &str, include_target: bool) -> Value {
    let mut state = json!({"actors":{},"overlays":{},"background":null,"view":null,"custom_cg":null,"cg":{},"dialog":null,"choice":null,"blackout":{"amount":0.0,"dir":"lr"},"reached":false,"steps":0});
    let Some(ns) = story["nodes"].as_array() else {
        return state;
    };
    let path = route(story, target);
    state["reached"] = path.is_some().into();
    let walk = path.unwrap_or_else(|| vec![target.into()]);
    for id in &walk {
        if !include_target && id == target {
            break;
        }
        if let Some(n) = ns.iter().find(|n| n["id"].as_str() == Some(id)) {
            apply(&mut state, n);
        }
    }
    state["steps"] = walk.len().into();
    state
}
pub fn build_playtest_prelude(story: &Value, target: &str) -> Vec<Value> {
    let state = simulate_until(story, target, false);
    let mut nodes = Vec::new();
    if number(&state["blackout"], "amount", 0.0) >= 1.0 {
        nodes.push(json!({"type":"transition","phase":"in","dir":state["blackout"]["dir"]}));
    }
    if let Some(view) = state["view"]
        .as_str()
        .filter(|v| !v.is_empty() && *v != "out")
    {
        nodes.push(json!({"type":"scene","view":view}));
    }
    if let Some(background) = state["background"].as_str().filter(|v| !v.is_empty()) {
        nodes.push(json!({"type":"background","action":"set","image":background}));
    }
    for (slot, overlay) in state["overlays"].as_object().into_iter().flatten() {
        if !text(overlay, "image").is_empty() {
            nodes.push(json!({"type":"overlay","action":"show","slot":slot,"image":overlay["image"],"position":overlay.get("position").cloned().unwrap_or(json!("center")),"scale":number(overlay,"scale",100.0),"opacity":number(overlay,"opacity",100.0),"layer":overlay.get("layer").cloned().unwrap_or(json!("front")),"fade":0}));
        }
    }
    let positions: Value = serde_json::from_str(include_str!("../../../data/stage_positions.json"))
        .expect("embedded stage positions");
    let mut actors: Vec<_> = state["actors"].as_object().into_iter().flatten().collect();
    actors.sort_by(|(a, x), (b, y)| {
        let pos = |v: &Value| number(&positions["positions"][text(v, "position")], "x", 0.5);
        pos(x).total_cmp(&pos(y)).then(a.cmp(b))
    });
    for (id, actor) in actors {
        let mut node = json!({"type":"show","character":id,"position":actor["position"],"portrait":actor["portrait"],"facing":actor["facing"]});
        if let Some(appearance) = actor["appearance"].as_str().filter(|s| !s.is_empty()) {
            node["appearance"] = appearance.into();
        }
        nodes.push(node);
    }
    let cg = &state["custom_cg"];
    if !text(cg, "image").is_empty() {
        nodes.push(json!({"type":"custom_cg","action":"show","image":cg["image"],"fade":0,"scale":number(cg,"scale",100.0),"x":number(cg,"x",0.0),"y":number(cg,"y",0.0)}));
    }
    let mut used: std::collections::BTreeSet<String> = story["nodes"]
        .as_array()
        .into_iter()
        .flatten()
        .filter_map(|v| v["id"].as_str().map(str::to_owned))
        .collect();
    let mut seq = 0;
    for node in &mut nodes {
        while used.contains(&format!("zz_playtest_{seq}")) {
            seq += 1;
        }
        let id = format!("zz_playtest_{seq}");
        used.insert(id.clone());
        node["id"] = id.into();
        seq += 1;
    }
    for i in 0..nodes.len() {
        let next = nodes
            .get(i + 1)
            .map(|v| v["id"].clone())
            .unwrap_or(json!(target));
        nodes[i]["goto"] = next;
    }
    nodes
}
fn apply(s: &mut Value, n: &Value) {
    s["dialog"] = Value::Null;
    s["choice"] = Value::Null;
    let cid = text(n, "character");
    let kind = text(n, "type");
    match kind {
        "parallel" => {
            for action in lom_core::parallel::actions(n) {
                apply(s, action);
                if action["type"] == "music" && s["music"].is_object() {
                    s["music"]["origin"] = n["id"].clone();
                }
            }
        }
        "transition" => {
            s["blackout"] = json!({"amount":if n["phase"] == "in" {1.0} else {0.0},
                "dir":n["dir"].as_str().unwrap_or("lr")});
        }
        "scene" => {
            s["view"] = n["view"].clone();
            s["background"] = Value::Null;
        }
        // The fight is not reproduced; the author picks how it ended.
        "combat" if lom_core::scenario_addon::is_addon_node(n) => {
            let buttons: &[(&str, &str)] = if text(n, "mode") == "Battle" {
                &[("preview.combat.back", RETURN)]
            } else {
                &[("preview.combat.won", WON), ("preview.combat.lost", LOST)]
            };
            s["choice"] = buttons
                .iter()
                .map(|(label, goto)| json!({"text":crate::i18n::key(label),"goto":goto}))
                .collect();
        }
        "combat" => {
            s["view"] = n.get("background").cloned().unwrap_or(json!("center"));
            s["background"] = Value::Null;
        }
        "background" => {
            s["background"] = if matches!(text(n, "action"), "clear" | "fadeout") {
                Value::Null
            } else {
                n["image"].clone()
            };
        }
        "custom_cg" => {
            s["custom_cg"] = if text(n, "action") == "hide" {
                Value::Null
            } else {
                n.clone()
            };
        }
        "cg" => {
            let slot = n["kind"].as_str().unwrap_or("picture");
            if text(n, "action") == "hide" {
                if let Some(o) = s["cg"].as_object_mut() {
                    o.remove(slot);
                }
            } else {
                s["cg"][slot] = n.clone();
            }
        }
        "overlay" => {
            let slot = n["slot"].as_str().unwrap_or("main");
            if text(n, "action") == "hide" {
                if let Some(o) = s["overlays"].as_object_mut() {
                    o.remove(slot);
                }
            } else {
                s["overlays"][slot] = n.clone();
            }
        }
        "show" => {
            if !cid.is_empty() {
                s["actors"][cid] = json!({"position":n.get("position").cloned().unwrap_or(json!("M")),"portrait":n.get("portrait").cloned().unwrap_or(json!("normal")),"facing":n.get("facing").cloned().unwrap_or(json!("right")),"appearance":n["appearance"],"offset_x":0.0,"offset_y":0.0,"rotation":0.0,"dimmed":false});
            }
        }
        "hide" => {
            if let Some(o) = s["actors"].as_object_mut() {
                o.remove(cid);
            }
        }
        "move" | "face" | "rotate" | "dim" | "offset" => {
            if s["actors"].get(cid).is_some() {
                let a = &mut s["actors"][cid];
                match kind {
                    "move" => a["position"] = n["to"].clone(),
                    "face" => a["facing"] = n["facing"].clone(),
                    "rotate" => a["rotation"] = n["angle"].clone(),
                    "dim" => a["dimmed"] = n["dimmed"].clone(),
                    "offset" => {
                        a["offset_x"] = json!(number(a, "offset_x", 0.0) + number(n, "x", 0.0));
                        a["offset_y"] = json!(number(a, "offset_y", 0.0) + number(n, "y", 0.0));
                    }
                    _ => {}
                }
            }
        }
        "say" => {
            if !cid.is_empty() && !matches!(text(n, "mode"), "narrative" | "center") {
                if s["actors"].get(cid).is_none() {
                    s["actors"][cid] = json!({"position":"M","facing":"right","appearance":null,"offset_x":0.0,"offset_y":0.0,"rotation":0.0,"dimmed":false});
                }
                s["actors"][cid]["portrait"] =
                    n.get("portrait").cloned().unwrap_or(json!("normal"));
            }
            s["dialog"] = n.clone();
        }
        "choice" => s["choice"] = n["options"].clone(),
        // The dice screen is not reproduced; the author picks the result.
        "dice" if lom_core::scenario_addon::is_addon_node(n) => s["choice"] = n["results"].clone(),
        "music" => {
            s["music"] = if matches!(text(n, "op"), "stop" | "fadeout") {
                Value::Null
            } else {
                json!({"name":n["name"],"origin":n["id"]})
            };
        }
        // FadeOutEnvSound is the only stop for ambience; `end` leaves the story.
        "sound" if n["op"] == "fadeout" => s["env"] = Value::Null,
        "sound" if n["kind"] == "env" => s["env"] = n["name"].clone(),
        "end" => {
            s["music"] = Value::Null;
            s["env"] = Value::Null;
        }
        _ => {}
    }
}

/// Reconstruct BGM at a selected step, including a fade currently in progress.
pub fn music_cue(story: &Value, target: &str) -> Option<crate::preview_music::Cue> {
    let node = story["nodes"]
        .as_array()?
        .iter()
        .find(|n| n["id"] == target)?;
    let fading = lom_core::parallel::actions(node)
        .iter()
        .find(|n| n["type"] == "music" && n["op"] == "fadeout");
    let state = simulate_until(story, target, fading.is_none());
    let music = &state["music"];
    Some(crate::preview_music::Cue {
        name: music["name"].as_str().filter(|s| !s.is_empty())?.into(),
        origin: music["origin"].as_str().unwrap_or(target).into(),
        fade: fading.map(|n| number(n, "seconds", 2.0).max(0.0)),
    })
}
/// The sounds of a selected step: its one-shot effects and the ambience looping
/// at that point, including a fade currently in progress.
pub fn sound_cue(story: &Value, target: &str) -> crate::preview_sound::Cue {
    let Some(node) = story["nodes"]
        .as_array()
        .and_then(|nodes| nodes.iter().find(|n| n["id"] == target))
    else {
        return Default::default();
    };
    let actions = lom_core::parallel::actions(node);
    let effects = actions
        .iter()
        .filter(|n| n["type"] == "sound" && n["op"] != "fadeout" && n["kind"] != "env")
        .map(|n| text(n, "name").to_owned())
        .filter(|name| official_audio(name))
        .collect();
    let fading = actions
        .iter()
        .find(|n| n["type"] == "sound" && n["op"] == "fadeout");
    let state = simulate_until(story, target, fading.is_none());
    let ambience = state["env"]
        .as_str()
        .filter(|name| official_audio(name))
        .map(str::to_owned);
    crate::preview_sound::Cue {
        effects,
        fade: fading.map(|n| number(n, "seconds", SOUND_FADE_SECONDS).max(0.0)),
        ambience,
    }
}
/// `user:` audio belongs to the Host format, which this preview does not play.
fn official_audio(name: &str) -> bool {
    !name.is_empty() && !name.starts_with("user:")
}
/// The export's default for `FadeOutEnvSound`.
const SOUND_FADE_SECONDS: f64 = 1.0;
fn text<'a>(v: &'a Value, key: &str) -> &'a str {
    v[key].as_str().unwrap_or("")
}
fn number(v: &Value, key: &str, default: f64) -> f64 {
    v[key].as_f64().unwrap_or(default)
}

// The game's transition duration is serialized on its scene component. This is
// a readable editor preview interval, not a claim about that installed value.
const PREVIEW_TRANSITION_SECONDS: f64 = 1.0;

#[derive(Debug, PartialEq)]
pub enum Action {
    Advance,
    Choose(String),
}

pub fn branching(node: &Value) -> bool {
    matches!(
        text(node, "type"),
        "choice"
            | "branch"
            | "dice"
            | "combat"
            | "battle"
            | "battle_result"
            | "stat_check"
            | "affinity_check"
            | "item_check"
            | "talent_check"
            | "flag_check"
            | "activity"
            | "quest_check"
            | "persistent_check"
    )
}

/// Button targets which leave the chapter. A node ID cannot contain `:`.
pub const WON: &str = "return:won";
pub const LOST: &str = "return:lost";
pub const RETURN: &str = "return:";

/// The buttons which playback waits for, each with the step it leads to.
pub fn offered(node: &Value) -> Option<&Vec<Value>> {
    match text(node, "type") {
        "choice" => node["options"].as_array(),
        "dice" if lom_core::scenario_addon::is_addon_node(node) => node["results"].as_array(),
        _ => None,
    }
}

pub fn waits_for_click(node: &Value) -> bool {
    matches!(text(node, "type"), "say" | "intro")
}

/// Only replay writes made along the route actually taken during playback.
#[derive(Default)]
pub struct PlaybackFlags {
    game: BTreeMap<String, f64>,
    local: std::collections::BTreeSet<String>,
}

impl PlaybackFlags {
    pub fn set_game(&mut self, flag: String, value: f64) {
        self.game.insert(flag, value);
    }

    pub fn record(&mut self, node: &Value) {
        // Raw Lua can change any flag, including flags absent from the node fields.
        if node["type"] == "raw" {
            *self = Self::default();
            return;
        }
        let flag = text(node, "flag");
        if flag.is_empty() {
            return;
        }
        match text(node, "type") {
            "flag" => {
                self.local.insert(flag.to_owned());
            }
            "game_flag" => match text(node, "op") {
                "add" => {
                    if let Some(current) = self.game.get_mut(flag) {
                        *current += number(node, "value", 0.0);
                    }
                }
                "" | "set" => {
                    self.game
                        .insert(flag.to_owned(), number(node, "value", 0.0));
                }
                _ => {}
            },
            _ => {}
        }
    }

    pub fn branch_index(&self, story: &Value, index: usize) -> Option<usize> {
        let nodes = story["nodes"].as_array()?;
        let node = nodes.get(index)?;
        let flag = text(node, "flag");
        let value = match text(node, "source") {
            "flag_value" => *self.game.get(flag)?,
            "" | "mod" if self.local.contains(flag) => 1.0,
            _ => return None,
        };
        match lom_core::analysis::branch_target(node, value).ok()? {
            Some(target) if !target.is_empty() => nodes.iter().position(|n| n["id"] == target),
            None if index + 1 < nodes.len() => Some(index + 1),
            _ => None,
        }
    }
}

#[test]
fn raw_lua_invalidates_preview_flags() {
    let mut flags = PlaybackFlags::default();
    flags.record(&json!({"type":"flag","flag":"x"}));
    flags.record(&json!({"type":"game_flag","flag":"y","value":1}));
    flags.record(&json!({"type":"raw","code":"modflags.x = nil"}));
    assert!(flags.local.is_empty());
    assert!(flags.game.is_empty());
}

/// Follow the story graph, never the next row in the editor's list. Even a
/// one-option choice needs its button, and conditions need a deliberate route.
pub fn next_index(story: &Value, index: usize) -> Option<usize> {
    let nodes = story["nodes"].as_array()?;
    let node = nodes.get(index)?;
    if branching(node) || matches!(text(node, "type"), "end" | "goto_scene" | "death") {
        return None;
    }
    let targets = lom_core::analysis::successors(story, index);
    if targets.len() != 1 {
        return None;
    }
    nodes.iter().position(|n| n["id"] == targets[0])
}

/// Editor timing only: game loading, filters and audio are not simulated here.
pub fn playback_duration(node: &Value) -> f64 {
    fn duration(action: &Value) -> f64 {
        match text(action, "type") {
            "show" => number(action, "fadeDuration", 0.0).max(number(action, "moveDuration", 0.0)),
            "hide" => number(action, "fadeDuration", 0.0),
            "move" => number(action, "duration", 1.0),
            "offset" | "rotate" => number(action, "duration", 0.0),
            "shock" => number(action, "duration", 0.5),
            "char_shake" => number(action, "duration", 1.0),
            "shake" => 1.0,
            "wait" => number(action, "seconds", 0.0),
            "transition" => PREVIEW_TRANSITION_SECONDS,
            "background" | "custom_cg" | "overlay" => number(action, "fade", 0.0),
            "music" if action["op"] == "fadeout" => number(action, "seconds", 2.0),
            "sound" if action["op"] == "fadeout" => number(action, "seconds", SOUND_FADE_SECONDS),
            _ => 0.0,
        }
        .max(0.0)
    }
    if node["type"] == "parallel" {
        lom_core::parallel::actions(node)
            .iter()
            .map(duration)
            .fold(0.0, f64::max)
            .max(0.1)
    } else {
        match text(node, "type") {
            "flag" | "game_flag" => 0.0,
            "sound" if node["op"] != "fadeout" => 0.0,
            "music" | "sound" if node["op"] == "fadeout" => duration(node).max(0.1),
            "show" | "hide" | "move" | "offset" | "rotate" | "wait" | "transition" | "shake"
            | "shock" | "char_shake" => duration(node).max(0.1),
            _ => 1.8,
        }
    }
}

#[cfg(test)]
mod playback_regression_tests {
    use super::*;

    #[test]
    fn a_normal_portrait_file_wins_over_the_avatar_like_in_the_game() {
        let mut project = Project::new();
        for (path, bytes) in [("avatar.png", "avatar"), ("portraits/normal.png", "normal")] {
            project
                .addon_files
                .insert(format!("characters/hero/{path}"), bytes.into());
        }
        let preview = Preview::new(Path::new("."));
        let image = preview.character_image(&project, "hero", "normal");
        assert_eq!(image.unwrap(), b"normal");
    }

    #[test]
    fn official_story_pictures_are_fitted_into_the_game_boxes() {
        let library = tempfile::tempdir().unwrap();
        std::fs::create_dir_all(library.path().join("assets/pictures")).unwrap();
        // kind, key, picture size, width it takes on the 1920 wide screen.
        let pictures = [
            ("picture", "tea_101", [480, 700], 400.0),
            ("item", "moneybag_001", [312, 300], 400.0),
            ("big", "big_001", [1920, 1080], 1920.0),
        ];
        let mut mapping = json!({"characters":{},"views":{},"pictures":{}});
        for (_, key, [width, height], _) in pictures {
            // The extractor stores a downscaled PNG next to the native size.
            let relative = format!("assets/pictures/{key}.png");
            image::RgbaImage::from_pixel(width / 4, height / 4, image::Rgba([9, 9, 9, 255]))
                .save(library.path().join(&relative))
                .unwrap();
            mapping["pictures"][key] = json!(relative);
        }
        std::fs::create_dir_all(library.path().join("assets/ui")).unwrap();
        for name in ["picture_frame", "item_frame"] {
            let relative = format!("assets/ui/{name}.png");
            image::RgbaImage::from_pixel(100, 90, image::Rgba([7, 7, 7, 255]))
                .save(library.path().join(&relative))
                .unwrap();
            mapping["frames"][name] = json!(relative);
        }
        std::fs::write(library.path().join("preview_map.json"), mapping.to_string()).unwrap();
        let mut preview = Preview::new(Path::new("/not-a-repository"));
        preview.set_library(library.path()).unwrap();
        let project = Project::new();
        let context = egui::Context::default();
        for (kind, key, [width, height], shown) in pictures {
            let story = json!({"start":"show","nodes":[
                {"id":"show","type":"cg","action":"show","kind":kind,"key":key}
            ]});
            let mut output = None;
            for _ in 0..3 {
                output = Some(context.run(
                    egui::RawInput {
                        screen_rect: Some(Rect::from_min_size(Pos2::ZERO, Vec2::new(960.0, 600.0))),
                        ..Default::default()
                    },
                    |ctx| {
                        egui::CentralPanel::default().show(ctx, |ui| {
                            preview.show(ui, &project, &story, 0, None);
                        });
                    },
                ));
            }
            let (mut images, mut texts, mut stage) = (Vec::new(), String::new(), 0.0_f32);
            for clipped in output.unwrap().shapes {
                match clipped.shape {
                    egui::Shape::Mesh(mesh) if mesh.texture_id != egui::TextureId::default() => {
                        images.push(mesh.calc_bounds().size())
                    }
                    egui::Shape::Text(text) => texts.push_str(text.galley.text()),
                    egui::Shape::Rect(shape) => stage = stage.max(shape.rect.width()),
                    _ => {}
                }
            }
            // The book and item pictures sit on their frame.
            assert_eq!(images.len(), if kind == "big" { 1 } else { 2 }, "{kind}");
            let images = vec![*images.last().unwrap()];
            assert!(!texts.contains(key), "{kind}: {texts}");
            let expected: f32 = shown / 1920.0;
            assert!(
                (images[0].x / stage - expected).abs() < 0.02,
                "{kind}: {} of {stage}",
                images[0].x
            );
            assert!((images[0].x / images[0].y - width as f32 / height as f32).abs() < 0.01);
        }
    }

    #[test]
    fn story_pictures_cover_the_stage_without_removing_portraits() {
        let png = |width, height| {
            let mut bytes = std::io::Cursor::new(Vec::new());
            image::RgbaImage::from_pixel(width, height, image::Rgba([9, 9, 9, 255]))
                .write_to(&mut bytes, image::ImageFormat::Png)
                .unwrap();
            bytes.into_inner()
        };
        let mut project = Project::new();
        project
            .addon_files
            .insert("characters/hero/portraits/normal.png".into(), png(10, 20));
        project
            .addon_files
            .insert("pictures/own.png".into(), png(480, 700));
        let story = json!({"start":"show","nodes":[
            {"id":"show","type":"show","character":"hero"},
            {"id":"own","type":"cg","action":"show","kind":"picture","key":"own"},
            {"id":"item","type":"cg","action":"show","kind":"item","key":"moneybag_001"},
            {"id":"hide","type":"cg","action":"hide","kind":"picture"},
            {"id":"unitem","type":"cg","action":"hide","kind":"item"}
        ]});
        let context = egui::Context::default();
        let mut preview = Preview::new(Path::new("/not-a-repository"));
        // Sizes of the textured images and every painted text of one frame.
        let mut frame = |index: usize| {
            let mut output = None;
            for _ in 0..3 {
                output = Some(context.run(
                    egui::RawInput {
                        screen_rect: Some(Rect::from_min_size(Pos2::ZERO, Vec2::new(960.0, 600.0))),
                        ..Default::default()
                    },
                    |ctx| {
                        egui::CentralPanel::default().show(ctx, |ui| {
                            preview.show(ui, &project, &story, index, None);
                        });
                    },
                ));
            }
            let (mut images, mut texts) = (Vec::new(), String::new());
            for clipped in output.unwrap().shapes {
                match clipped.shape {
                    egui::Shape::Mesh(mesh) if mesh.texture_id != egui::TextureId::default() => {
                        images.push(mesh.calc_bounds().size())
                    }
                    egui::Shape::Text(text) => texts.push_str(text.galley.text()),
                    _ => {}
                }
            }
            (images, texts)
        };
        let ratio = |size: &Vec2| (size.x / size.y * 100.0).round();
        let (images, _) = frame(1);
        assert_eq!(images.iter().map(ratio).collect::<Vec<_>>(), [50.0, 69.0]);
        let (images, texts) = frame(2);
        assert_eq!(images.len(), 2);
        assert!(texts.contains("moneybag_001"), "{texts}");
        let (images, texts) = frame(3);
        assert_eq!(images.iter().map(ratio).collect::<Vec<_>>(), [50.0]);
        assert!(texts.contains("moneybag_001"), "{texts}");
        let (images, texts) = frame(4);
        assert_eq!(images.len(), 1);
        assert!(!texts.contains("moneybag_001"), "{texts}");
    }

    #[test]
    fn speech_shows_its_speaker_without_show_and_keeps_existing_placement() {
        let story = json!({"start":"talk","nodes":[
            {"id":"talk","type":"say","character":"大媽2","portrait":"angry","text":"test"},
            {"id":"move","type":"move","character":"大媽2","to":"L"},
            {"id":"face","type":"face","character":"大媽2","facing":"left"},
            {"id":"next","type":"say","character":"大媽2","portrait":"normal"},
            {"id":"hide","type":"hide","character":"大媽2"},
            {"id":"return","type":"say","character":"大媽2","mode":"think"}
        ]});
        let original = story.clone();
        assert_eq!(
            simulate(&story, "talk")["actors"]["大媽2"]["portrait"],
            "angry"
        );
        let state = simulate(&story, "next");
        assert_eq!(state["actors"]["大媽2"]["position"], "L");
        assert_eq!(state["actors"]["大媽2"]["facing"], "left");
        assert_eq!(state["actors"]["大媽2"]["portrait"], "normal");
        assert_eq!(
            simulate(&story, "return")["actors"]["大媽2"]["position"],
            "M"
        );
        assert_eq!(story, original);
        for mode in ["narrative", "center"] {
            let story = json!({"nodes":[{"id":"n","type":"say","character":"player","mode":mode}]});
            assert_eq!(simulate(&story, "n")["actors"], json!({}));
        }
    }

    #[test]
    fn sound_cues_carry_effects_of_the_step_and_ambience_across_steps() {
        let story = json!({"start":"rain","nodes":[
            {"id":"rain","type":"sound","kind":"env","name":"雨天_001"},
            {"id":"hit","type":"sound","kind":"sound","name":"打火石_001"},
            {"id":"own","type":"sound","name":"user:own"},
            {"id":"talk","type":"say","text":"line"},
            {"id":"both","type":"parallel","actions":[
                {"type":"sound","name":"Cymbal_001"},{"type":"sound","name":"Press_001"}]},
            {"id":"fade","type":"sound","kind":"env","op":"fadeout","seconds":4.0},
            {"id":"after","type":"say","text":"line"},
            {"id":"bird","type":"sound","kind":"env","name":"鳥_001"},
            {"id":"end","type":"end"}
        ]});
        let cue = |target| sound_cue(&story, target);
        assert_eq!(cue("rain").ambience.as_deref(), Some("雨天_001"));
        assert!(cue("rain").effects.is_empty());
        assert_eq!(cue("hit").effects, ["打火石_001"]);
        assert_eq!(cue("hit").ambience.as_deref(), Some("雨天_001"));
        assert!(cue("own").effects.is_empty());
        assert!(cue("talk").effects.is_empty());
        assert_eq!(cue("both").effects, ["Cymbal_001", "Press_001"]);
        assert_eq!(cue("fade").fade, Some(4.0));
        assert_eq!(cue("fade").ambience.as_deref(), Some("雨天_001"));
        assert!(cue("after").ambience.is_none());
        assert_eq!(cue("bird").ambience.as_deref(), Some("鳥_001"));
        assert!(cue("end").ambience.is_none());
        assert_eq!(
            playback_duration(&json!({"type":"sound","op":"fadeout"})),
            1.0
        );
    }

    #[test]
    fn stage_effects_move_what_the_game_moves_while_they_play() {
        let story = json!({"start":"show","nodes":[
            {"id":"show","type":"show","character":"player"},
            {"id":"shake","type":"shake"},
            {"id":"shock","type":"shock","character":"player","duration":1.0},
            {"id":"offset","type":"offset","character":"player","x":100,"y":50,"duration":1.0},
            {"id":"rotate","type":"rotate","character":"player","angle":90,"duration":1.0},
            {"id":"jitter","type":"char_shake","character":"player","duration":1.0,"angle":30,"vibrato":30},
            {"id":"effect","type":"effect","name":"Hit_001"}
        ]});
        let positions = json!({});
        let frame = |target, elapsed| simulate_frame(&story, target, elapsed, &positions);
        let actor = |state: &Value, key| number(&state["actors"]["player"], key, 0.0);
        let shaking = frame("shake", 0.2);
        assert!(shaking["shake"][0].as_f64().unwrap().abs() <= 100.0);
        assert_ne!(shaking["shake"], json!([0.0, 0.0]));
        assert_eq!(actor(&shaking, "offset_x"), 0.0);
        assert_eq!(frame("shake", 1.0)["shake"], json!([0.0, 0.0]));

        let shock = frame("shock", 0.2);
        assert_ne!(actor(&shock, "offset_x"), 0.0);
        assert!(actor(&shock, "offset_x").abs() <= 20.0);
        assert_eq!(actor(&frame("shock", 1.0), "offset_x"), 0.0);

        assert_eq!(actor(&frame("offset", 0.5), "offset_x"), 50.0);
        assert_eq!(actor(&frame("rotate", 0.5), "rotation"), 45.0);

        let jitter = frame("jitter", 0.2);
        assert_ne!(actor(&jitter, "rotation"), 90.0);
        assert!((actor(&jitter, "rotation") - 90.0).abs() <= 30.0);
        assert_eq!(actor(&jitter, "offset_x"), 100.0);
        assert_eq!(actor(&frame("jitter", 1.0), "rotation"), 90.0);

        for (index, seconds) in [(1, 1.0), (2, 1.0), (5, 1.0)] {
            assert_eq!(playback_duration(&story["nodes"][index]), seconds);
        }

        // The effect is a labelled marker on the stage.
        let project = Project::new();
        let context = egui::Context::default();
        let mut preview = Preview::new(Path::new("/not-a-repository"));
        let mut painted = String::new();
        for (index, _) in story["nodes"].as_array().unwrap().iter().enumerate() {
            let output = context.run(Default::default(), |ctx| {
                egui::CentralPanel::default().show(ctx, |ui| {
                    preview.show(ui, &project, &story, index, Some(0.2));
                });
            });
            for clipped in output.shapes {
                if let egui::Shape::Text(text) = clipped.shape {
                    painted.push_str(text.galley.text());
                }
            }
        }
        assert_eq!(painted.matches("✦ Hit_001").count(), 1, "{painted}");
    }

    #[test]
    fn music_follows_reachable_steps_and_stops_after_fade_or_end() {
        let story = json!({"start":"music","nodes":[
            {"id":"music","type":"music","name":"主題_001"},
            {"id":"talk","type":"say","character":"player"},
            {"id":"fade","type":"music","op":"fadeout","seconds":4.0},
            {"id":"wait","type":"wait","seconds":2.0},
            {"id":"again","type":"music","name":"傳奇_001"},
            {"id":"end","type":"end"}
        ]});
        let cue = music_cue(&story, "talk").unwrap();
        assert_eq!(cue.name, "主題_001");
        assert_eq!(cue.origin, "music");
        assert_eq!(music_cue(&story, "fade").unwrap().fade, Some(4.0));
        assert_eq!(playback_duration(&story["nodes"][2]), 4.0);
        assert!(music_cue(&story, "wait").is_none());
        assert_eq!(music_cue(&story, "again").unwrap().name, "傳奇_001");
        assert!(music_cue(&story, "end").is_none());
    }

    #[test]
    fn portrait_without_normal_uses_the_extracted_first_portrait() {
        let dir = tempfile::tempdir().unwrap();
        std::fs::create_dir(dir.path().join("assets")).unwrap();
        std::fs::write(dir.path().join("assets/first.png"), b"first portrait").unwrap();
        let mut preview = Preview::new(dir.path());
        preview.library = dir.path().into();
        preview.mapping = json!({"characters":{"picture1":{"first":"picture","portraits":{"picture":"assets/first.png"}}},"views":{}});
        let project = lom_core::scenario_addon::new_project("test");
        assert_eq!(
            preview
                .asset_bytes(&project, "picture1", true, "normal")
                .unwrap(),
            b"first portrait"
        );
    }
}

/// 立ち位置の定義。名前の大文字小文字は区別しない (`Talk` だけが小文字を含む)。
fn position_entry<'a>(positions: &'a Value, name: &str) -> &'a Value {
    let key = if name.eq_ignore_ascii_case("c") {
        "M"
    } else {
        name
    };
    positions["positions"]
        .as_object()
        .and_then(|all| all.iter().find(|(name, _)| name.eq_ignore_ascii_case(key)))
        .map_or(&Value::Null, |(_, entry)| entry)
}

fn position(positions: &Value, name: &str) -> (f64, f64) {
    let entry = position_entry(positions, name);
    (number(entry, "x", 0.5), number(entry, "feet", 1.003))
}

/// All children read the same elapsed time. Each retains its own duration;
/// a short movement reaches its endpoint while its sibling keeps moving.
fn simulate_frame(story: &Value, target: &str, elapsed: f64, positions: &Value) -> Value {
    let mut state = simulate(story, target);
    let before = simulate_until(story, target, false);
    let Some(node) = story["nodes"]
        .as_array()
        .and_then(|nodes| nodes.iter().find(|node| node["id"] == target))
    else {
        return state;
    };
    for action in lom_core::parallel::actions(node) {
        if action["type"] == "transition" {
            let from = number(&before["blackout"], "amount", 0.0);
            let to = if action["phase"] == "in" { 1.0 } else { 0.0 };
            let progress = (elapsed / PREVIEW_TRANSITION_SECONDS).clamp(0.0, 1.0);
            state["blackout"]["amount"] = (from + (to - from) * progress).into();
            continue;
        }
        // Only the background camera moves: 1 world unit for 1 second.
        if action["type"] == "shake" {
            state["shake"] = json!([0, 1].map(|axis| shaking(elapsed, 1.0, 30.0, axis) * 100.0));
        }
        let cid = text(action, "character");
        if cid.is_empty() {
            continue;
        }
        let old = &before["actors"][cid];
        let progress = |duration: f64| {
            if duration <= 0.0 {
                1.0
            } else {
                (elapsed / duration).clamp(0.0, 1.0)
            }
        };
        match text(action, "type") {
            "hide" if old.is_object() => {
                let alpha = 1.0 - progress(number(action, "fadeDuration", 0.0));
                if alpha > 0.0 {
                    state["actors"][cid] = old.clone();
                    state["actors"][cid]["preview_opacity"] = alpha.into();
                }
            }
            "show" => {
                if state["actors"][cid].is_object() {
                    state["actors"][cid]["preview_opacity"] =
                        progress(number(action, "fadeDuration", 0.0)).into();
                }
            }
            "move" if old.is_object() => {
                let from = position(
                    positions,
                    action["from"].as_str().unwrap_or(text(old, "position")),
                );
                let to = position(positions, text(action, "to"));
                let p = progress(number(action, "duration", 1.0));
                state["actors"][cid]["preview_x"] = (from.0 + (to.0 - from.0) * p).into();
                state["actors"][cid]["preview_feet"] = (from.1 + (to.1 - from.1) * p).into();
            }
            "shock" | "char_shake" if old.is_object() => {
                let shock = action["type"] == "shock";
                let seconds = number(action, "duration", if shock { 0.5 } else { 1.0 });
                let actor = &mut state["actors"][cid];
                if shock {
                    // iTween ShakePosition: 0.2 world units, fading out.
                    for (axis, field) in ["offset_x", "offset_y"].into_iter().enumerate() {
                        let jitter = shaking(elapsed, seconds, 30.0, axis) * 20.0;
                        actor[field] = (number(actor, field, 0.0) + jitter).into();
                    }
                } else {
                    // DOShakeRotation around the feet.
                    let jitter = shaking(elapsed, seconds, number(action, "vibrato", 30.0), 0)
                        * number(action, "angle", 30.0);
                    actor["rotation"] = (number(actor, "rotation", 0.0) + jitter).into();
                }
            }
            "offset" | "rotate" if old.is_object() => {
                let p = progress(number(action, "duration", 0.0));
                let fields: &[&str] = if action["type"] == "rotate" {
                    &["rotation"]
                } else {
                    &["offset_x", "offset_y"]
                };
                for field in fields {
                    let start = number(old, field, 0.0);
                    let end = number(&state["actors"][cid], field, start);
                    state["actors"][cid][*field] = (start + (end - start) * p).into();
                }
            }
            _ => {}
        }
    }
    state
}

/// A repeatable jitter in -1..1 that changes `rate` times a second and fades
/// out over `seconds`.
fn shaking(elapsed: f64, seconds: f64, rate: f64, axis: usize) -> f64 {
    if seconds <= 0.0 || elapsed >= seconds {
        return 0.0;
    }
    let step = (elapsed.max(0.0) * rate).floor();
    let noise = ((step * 12.9898 + (axis as f64 + 1.0) * 78.233).sin() * 43758.5453).fract();
    noise * (1.0 - elapsed.max(0.0) / seconds)
}

/// ゲームは立ち位置の枠 (1920x1080 の Canvas 上、下辺中央が足元) に、立ち絵を縦横比を保って
/// 中央合わせで収める (PortraitController の preserveAspect)。`scale` は足元側の辺を動かさない。
fn portrait_rect(canvas: Rect, feet: Pos2, slot: Vec2, image: Vec2, scale: f32) -> Rect {
    let slot = Vec2::new(
        slot.x * canvas.width() / 1920.0,
        slot.y * canvas.height() / 1080.0,
    );
    let fit = image * (slot.x / image.x).min(slot.y / image.y);
    let size = fit * scale;
    let bottom = feet.y - (slot.y - fit.y) / 2.0;
    Rect::from_min_size(Pos2::new(feet.x - size.x / 2.0, bottom - size.y), size)
}

fn blackout_rect(rect: Rect, amount: f64, direction: &str) -> Rect {
    let width = rect.width() * amount.clamp(0.0, 1.0) as f32;
    // StoryTransitionBlack.SetFillOrigin: rl = Left, lr/default = Right.
    let left = if direction == "rl" {
        rect.left()
    } else {
        rect.right() - width
    };
    Rect::from_min_size(Pos2::new(left, rect.top()), Vec2::new(width, rect.height()))
}

fn character_display_name(project: &Project, id: &str) -> String {
    if let Some(content_id) = id.strip_prefix("user:") {
        for (path, bytes) in &project.assets {
            if !path.ends_with("/content.json") {
                continue;
            }
            let Ok(meta) = serde_json::from_slice::<Value>(bytes) else {
                continue;
            };
            if meta["type"] == "character" && meta["id"] == content_id {
                return meta["name"]
                    .as_str()
                    .filter(|name| !name.is_empty())
                    .unwrap_or(id)
                    .to_owned();
            }
        }
        return id.to_owned();
    }
    if let Some(name) = lom_core::scenario_addon::text(project, &format!("Character/{id}")) {
        return name;
    }
    let name = lom_core::validate::editor_data()["characters"]
        .as_array()
        .into_iter()
        .flatten()
        .find(|entry| entry["id"] == id)
        .and_then(|entry| entry["name"].as_str())
        .unwrap_or(id);
    crate::i18n::term("characters", id, name)
}

/// 名前の上に出る称号。
fn character_title(project: &Project, id: &str) -> String {
    if let Some(content_id) = id.strip_prefix("user:") {
        return project
            .assets
            .iter()
            .filter(|(path, _)| path.ends_with("/content.json"))
            .filter_map(|(_, bytes)| serde_json::from_slice::<Value>(bytes).ok())
            .find(|meta| meta["type"] == "character" && meta["id"] == content_id)
            .and_then(|meta| meta["title"].as_str().map(str::to_owned))
            .unwrap_or_default();
    }
    if let Some(title) = lom_core::scenario_addon::text(project, &format!("CharacterTitle/{id}")) {
        return title;
    }
    lom_core::validate::editor_data()["characters"]
        .as_array()
        .into_iter()
        .flatten()
        .find(|entry| entry["id"] == id)
        .and_then(|entry| entry["title"].as_str())
        .unwrap_or_default()
        .to_owned()
}

enum Source<'a> {
    Memory(&'a [u8]),
    File(PathBuf),
}
struct Cached {
    texture: TextureHandle,
    bytes: usize,
    touched: u64,
}
pub struct Preview {
    pub mapping: Value,
    pub library: PathBuf,
    positions: Value,
    cache: BTreeMap<String, Cached>,
    tick: u64,
    pub extract_requested: bool,
    pub effects: crate::preview_effects::Effects,
}
impl Preview {
    pub fn new(_repo: &Path) -> Self {
        // Embedded mappings keep a standalone app independent of its build machine.
        // Never touch the compilation-time Documents checkout during app startup.
        let library = if let Some(root) = std::env::var_os("LOM_MODKIT_ROOT") {
            PathBuf::from(root).join("data")
        } else {
            crate::workspace::user_root().join("game-previews")
        };
        let mapping: Value = serde_json::from_str(include_str!("../../../data/preview_map.json"))
            .expect("embedded preview mapping");
        let positions: Value =
            serde_json::from_str(include_str!("../../../data/stage_positions.json"))
                .unwrap_or(json!({}));
        Self {
            mapping,
            library,
            positions,
            cache: BTreeMap::new(),
            tick: 0,
            extract_requested: false,
            effects: Default::default(),
        }
    }
    pub fn set_library(&mut self, path: &Path) -> anyhow::Result<()> {
        let root = if path.join("preview_map.json").is_file() {
            path.to_path_buf()
        } else {
            path.join("data")
        };
        anyhow::ensure!(root.join("preview_map.json").is_file(),
            "这个文件夹不是已提取的预览素材库：缺少 preview_map.json。请选提取完成后的素材库文件夹；还没提取时，使用「文件 → 从游戏提取预览素材…」，选择包含 Mortal_Data 的游戏安装目录。普通图片文件夹不能直接作为游戏素材库。");
        let mapping = lom_core::load_json(root.join("preview_map.json"))
            .map_err(|error| anyhow::anyhow!("预览素材库目录文件损坏，请重新提取：{error}"))?;
        crate::asset_extraction::validate_mapping(&root, &mapping).map_err(|error| {
            anyhow::anyhow!("预览素材库不完整，请保留整个提取文件夹或重新提取：{error:#}")
        })?;
        self.mapping = mapping;
        self.library = root;
        self.cache.clear();
        Ok(())
    }
    fn asset<'p>(
        &self,
        p: &'p Project,
        name: &str,
        character: bool,
        portrait: &str,
    ) -> Option<(String, Source<'p>, Value)> {
        if name.is_empty() {
            return None;
        }
        if let Some(id) = name.strip_prefix("user:") {
            for (key, bytes) in &p.assets {
                if key.ends_with("/content.json") {
                    if let Ok(meta) = serde_json::from_slice::<Value>(bytes) {
                        if meta["id"].as_str() == Some(id) {
                            let file = if character {
                                meta["portraits"][portrait]
                                    .as_str()
                                    .or_else(|| meta["portraits"]["normal"].as_str())
                                    .or_else(|| meta["files"]["main"].as_str())
                            } else {
                                meta["files"]["main"].as_str()
                            }?;
                            let path = Path::new(key)
                                .parent()?
                                .join(file)
                                .to_string_lossy()
                                .replace('\\', "/");
                            return p.assets.get(&path).map(|b| (path, Source::Memory(b), meta));
                        }
                    }
                }
            }
            return None;
        }
        if character {
            let own = |file: String| {
                let path = format!("characters/{name}/{file}");
                p.addon_files
                    .get(&path)
                    .map(|b| (format!("project:{path}"), Source::Memory(b), json!({})))
            };
            // Same order as the plugin: portraits/ first, avatar.png stands in for normal.
            let found = own(format!("portraits/{portrait}.png"))
                .or_else(|| own("portraits/normal.png".into()))
                .or_else(|| own("avatar.png".into()));
            if found.is_some() {
                return found;
            }
        }
        if let Some(bytes) = p.addon_files.get(name).or_else(|| p.assets.get(name)) {
            return Some((format!("project:{name}"), Source::Memory(bytes), json!({})));
        }
        let rel = if character {
            self.mapping["characters"][name]["portraits"][portrait]
                .as_str()
                .or_else(|| self.mapping["characters"][name]["portraits"]["normal"].as_str())
                .or_else(|| {
                    let first = self.mapping["characters"][name]["first"].as_str()?;
                    self.mapping["characters"][name]["portraits"][first].as_str()
                })?
        } else if let Some(key) = name.strip_prefix("@picture:") {
            self.mapping["pictures"][key].as_str()?
        } else {
            self.mapping["views"][name].as_str().unwrap_or(name)
        };
        let rel = Path::new(rel);
        if rel.is_absolute()
            || rel.components().any(|c| {
                matches!(
                    c,
                    std::path::Component::ParentDir | std::path::Component::Prefix(_)
                )
            })
        {
            return None;
        }
        let canon = self.library.join(rel).canonicalize().ok()?;
        let root = self.library.canonicalize().ok()?;
        if !canon.starts_with(root) {
            return None;
        }
        Some((
            canon.to_string_lossy().into(),
            Source::File(canon),
            json!({}),
        ))
    }
    #[cfg(test)]
    fn asset_bytes(
        &self,
        p: &Project,
        name: &str,
        character: bool,
        portrait: &str,
    ) -> Option<Vec<u8>> {
        match self.asset(p, name, character, portrait)?.1 {
            Source::Memory(bytes) => Some(bytes.to_vec()),
            Source::File(path) => std::fs::read(path).ok(),
        }
    }
    #[cfg(test)]
    pub(crate) fn character_image(
        &self,
        p: &Project,
        name: &str,
        portrait: &str,
    ) -> Option<Vec<u8>> {
        self.asset_bytes(p, name, true, portrait)
    }
    fn texture(
        &mut self,
        ctx: &egui::Context,
        p: &Project,
        name: &str,
        character: bool,
        portrait: &str,
    ) -> Option<(TextureHandle, Value)> {
        let (key, source, meta) = self.asset(p, name, character, portrait)?;
        // 毎フレーム呼ばれるので、素材庫の画像は読まずに更新時刻と大きさで見分ける。
        let key = match &source {
            Source::Memory(bytes) => {
                use std::hash::{Hash, Hasher};
                let mut hash = std::collections::hash_map::DefaultHasher::new();
                bytes.hash(&mut hash);
                format!("{key}:{}", hash.finish())
            }
            Source::File(path) => {
                let file = std::fs::metadata(path).ok()?;
                format!("{key}:{}:{:?}", file.len(), file.modified().ok())
            }
        };
        self.tick += 1;
        if let Some(c) = self.cache.get_mut(&key) {
            c.touched = self.tick;
            return Some((c.texture.clone(), meta));
        }
        let bytes = match source {
            Source::Memory(bytes) => std::borrow::Cow::Borrowed(bytes),
            Source::File(path) => std::borrow::Cow::Owned(std::fs::read(path).ok()?),
        };
        if bytes.len() > 32 * 1024 * 1024 {
            return None;
        }
        let reader = image::ImageReader::new(std::io::Cursor::new(bytes))
            .with_guessed_format()
            .ok()?;
        let mut image = reader.decode().ok()?;
        // 縮小は展開より重いので、ゲームの画面より大きい画像だけにする。
        if image.width() > 2048 || image.height() > 2048 {
            image = image.thumbnail(2048, 2048);
        }
        let image = image.into_rgba8();
        let size = [image.width() as usize, image.height() as usize];
        let cost = size[0] * size[1] * 4;
        while !self.cache.is_empty()
            && (self.cache.len() >= 60
                || self.cache.values().map(|c| c.bytes).sum::<usize>() + cost > 256 * 1024 * 1024)
        {
            let oldest = self
                .cache
                .iter()
                .min_by_key(|(_, c)| c.touched)
                .map(|(k, _)| k.clone())
                .unwrap();
            self.cache.remove(&oldest);
        }
        let texture = ctx.load_texture(
            &key,
            egui::ColorImage::from_rgba_unmultiplied(size, image.as_raw()),
            egui::TextureOptions::LINEAR,
        );
        self.cache.insert(
            key,
            Cached {
                texture: texture.clone(),
                bytes: cost,
                touched: self.tick,
            },
        );
        Some((texture, meta))
    }
    fn anchor(&self, pos: &str) -> (f32, f32) {
        let (x, feet) = position(&self.positions, pos);
        (x as f32, feet as f32)
    }
    /// 立ち位置の枠の大きさ (1920x1080 基準)。ほとんどの位置は画面全体と同じ。
    fn slot_size(&self, pos: &str) -> Vec2 {
        let entry = position_entry(&self.positions, pos);
        Vec2::new(
            number(entry, "width", 1920.0) as f32,
            number(entry, "height", 1080.0) as f32,
        )
    }
    fn ui_texture(&mut self, ctx: &egui::Context, p: &Project, key: &str) -> Option<TextureHandle> {
        let path = self.mapping["ui"][key].as_str()?.to_owned();
        self.texture(ctx, p, &path, false, "")
            .map(|(texture, _)| texture)
    }
    pub fn show(
        &mut self,
        ui: &mut egui::Ui,
        p: &Project,
        story: &Value,
        index: usize,
        elapsed: Option<f64>,
    ) -> Option<Action> {
        let ctx = ui.ctx().clone();
        game_ui::load_fonts(&ctx, &self.library, &self.mapping);
        let node = &story["nodes"][index];
        let target = text(node, "id");
        let state = match elapsed {
            Some(elapsed) => simulate_frame(story, target, elapsed, &self.positions),
            None => simulate(story, target),
        };
        let size = Vec2::new(
            ui.available_width().max(160.0),
            ui.available_height().max(120.0),
        );
        let (outer, _) = ui.allocate_exact_size(size, egui::Sense::hover());
        ui.painter()
            .rect_filled(outer, 8.0, Color32::from_black_alpha(4));
        let width = size.x.min(size.y * 16.0 / 9.0);
        let rect = Rect::from_center_size(outer.center(), Vec2::new(width, width * 9.0 / 16.0));
        // Register the canvas before its choice buttons so the buttons are on
        // top. Choices and unresolved conditions never accept background clicks.
        let advance = ui.interact(
            rect,
            ui.id().with("stage-advance"),
            if next_index(story, index).is_some() {
                egui::Sense::click()
            } else {
                egui::Sense::hover()
            },
        );
        if advance.sense.senses_click() {
            advance
                .clone()
                .on_hover_cursor(egui::CursorIcon::PointingHand);
        }
        let painter = ui.painter().with_clip_rect(rect);
        painter.rect_filled(rect, 6.0, Color32::from_rgb(29, 35, 42));
        let bg = state["background"]
            .as_str()
            .or_else(|| state["view"].as_str())
            .unwrap_or("");
        if let Some((tex, _)) = self.texture(&ctx, p, bg, false, "") {
            let shake = &state["shake"];
            let moved = Vec2::new(
                shake[0].as_f64().unwrap_or(0.0) as f32,
                -shake[1].as_f64().unwrap_or(0.0) as f32,
            ) * (rect.width() / 1920.0);
            painter.image(tex.id(), rect.translate(moved), uv(), Color32::WHITE);
        } else {
            painter.text(
                rect.center(),
                egui::Align2::CENTER_CENTER,
                if bg.is_empty() { "" } else { bg },
                FontId::proportional(13.0),
                Color32::from_rgb(109, 118, 113),
            );
        }
        // ShowBigPicture sorts behind the portraits, the other two in front of them.
        if let Some(n) = state["cg"].get("big") {
            self.story_picture(&ctx, &painter, p, n, rect);
        }
        for layer in ["back", "actors", "front"] {
            if layer == "actors" {
                let mut actors: Vec<(&String, &Value)> = state["actors"]
                    .as_object()
                    .map(|o| o.iter().collect())
                    .unwrap_or_default();
                actors.sort_by(|a, b| {
                    self.anchor(text(a.1, "position"))
                        .0
                        .total_cmp(&self.anchor(text(b.1, "position")).0)
                });
                for (cid, a) in actors {
                    let lookup = if cid == "player" && a["appearance"] == "beautified" {
                        "player_beautified"
                    } else {
                        cid
                    };
                    let (x, feet) = self.anchor(text(a, "position"));
                    let x = number(a, "preview_x", x as f64) as f32;
                    let feet = number(a, "preview_feet", feet as f64) as f32;
                    let opacity = number(a, "preview_opacity", 1.0).clamp(0.0, 1.0) as f32;
                    let base = Pos2::new(
                        rect.left()
                            + rect.width() * x
                            + number(a, "offset_x", 0.0) as f32 * rect.width() / 1920.0,
                        rect.top() + rect.height() * feet
                            - number(a, "offset_y", 0.0) as f32 * rect.height() / 1080.0,
                    );
                    if let Some((tex, meta)) =
                        self.texture(&ctx, p, lookup, true, text(a, "portrait"))
                    {
                        let dest = portrait_rect(
                            rect,
                            base,
                            self.slot_size(text(a, "position")),
                            tex.size_vec2(),
                            number(&meta, "scale", 100.0) as f32 / 100.0,
                        );
                        let art_left = meta["art_facing"].as_str().unwrap_or("left") != "right";
                        let flipped = (text(a, "facing") == "left") != art_left;
                        let alpha = if a["dimmed"].as_bool().unwrap_or(false) {
                            130.0
                        } else {
                            255.0
                        };
                        let color = Color32::from_white_alpha((alpha * opacity).round() as u8);
                        sprite(
                            &painter,
                            tex.id(),
                            dest,
                            base,
                            // Unity の Z 回転は反時計回りが正。egui は時計回りが正。
                            -number(a, "rotation", 0.0) as f32,
                            flipped,
                            color,
                        );
                    } else {
                        let h = rect.height() * 0.70;
                        let actor = Rect::from_min_size(
                            Pos2::new(base.x - h * 0.19, base.y - h),
                            Vec2::new(h * 0.38, h),
                        );
                        painter.rect_filled(
                            actor,
                            20.0,
                            Color32::from_rgb(78, 88, 83).gamma_multiply(opacity),
                        );
                        painter.text(
                            actor.center(),
                            egui::Align2::CENTER_CENTER,
                            format!("{}\n{}", cid, text(a, "portrait")),
                            FontId::proportional(12.0),
                            Color32::LIGHT_GRAY.gamma_multiply(opacity),
                        );
                    }
                }
            } else if let Some(overlays) = state["overlays"].as_object() {
                for item in overlays
                    .values()
                    .filter(|n| n["layer"].as_str().unwrap_or("front") == layer)
                {
                    self.overlay(&ctx, &painter, p, item, rect);
                }
            }
        }
        if state["custom_cg"].is_object() {
            self.overlay(&ctx, &painter, p, &state["custom_cg"], rect);
        }
        for kind in ["picture", "item"] {
            if let Some(n) = state["cg"].get(kind) {
                self.story_picture(&ctx, &painter, p, n, rect);
            }
        }
        for action in lom_core::parallel::actions(node) {
            // Without captured frames, mark where and what plays.
            if action["type"] == "effect"
                && action["play"] != false
                && !self.effects.draw(&ctx, &painter, action, rect, elapsed)
            {
                effect_marker(&painter, action, rect);
            }
        }
        let stage = game_ui::Stage {
            painter: &painter,
            screen: rect,
        };
        if let Some(dialog) = state["dialog"].as_object() {
            let field = |key: &str| dialog.get(key).and_then(Value::as_str);
            let mode = field("mode").unwrap_or("character");
            let character = field("character").unwrap_or("");
            let frame = (mode != "center")
                .then(|| self.ui_texture(&ctx, p, "dialog_frame"))
                .flatten();
            let next = (mode != "center" && next_index(story, index).is_some())
                .then(|| self.ui_texture(&ctx, p, "dialog_next"))
                .flatten();
            game_ui::dialog(
                &stage,
                &game_ui::Dialog {
                    mode,
                    text: field("text").unwrap_or(""),
                    name: &character_display_name(p, character),
                    title: &character_title(p, character),
                },
                frame.as_ref(),
                next.as_ref(),
            );
        }
        if let Some(card) = card_data(p, node) {
            if card.kind == "ending" {
                painter.rect_filled(rect, 0.0, Color32::from_rgb(9, 12, 12));
                let band = relative(rect, 0.0, 0.22, 1.0, 0.57);
                painter.rect_filled(band, 0.0, Color32::from_rgb(229, 213, 177));
                let book = relative(rect, 0.15, 0.10, 0.38, 0.78);
                painter.rect_filled(book, 0.0, Color32::from_rgb(200, 166, 107));
                let cover = book.shrink2(Vec2::new(book.width() * 0.08, book.height() * 0.04));
                painter.rect_filled(cover, 0.0, Color32::from_rgb(224, 204, 163));
                painter.rect_stroke(
                    book,
                    0.0,
                    Stroke::new(1.0_f32, Color32::from_rgb(111, 77, 42)),
                    egui::StrokeKind::Inside,
                );
                let art = cover.shrink2(Vec2::new(cover.width() * 0.08, cover.height() * 0.10));
                if let Some((tex, _)) = self.texture(&ctx, p, &card.image, false, "") {
                    fit_image(&painter, &tex, art);
                } else {
                    paint_text(
                        &painter,
                        art,
                        &tr("原版结局插图占位\n游戏内由原版面板显示"),
                        rect.height() * 0.035,
                        Color32::from_rgb(80, 64, 45),
                    );
                }
                paint_text(
                    &painter,
                    relative(rect, 0.56, 0.31, 0.37, 0.14),
                    &card.title,
                    rect.height() * 0.075,
                    Color32::from_rgb(151, 48, 38),
                );
                paint_text(
                    &painter,
                    relative(rect, 0.56, 0.48, 0.37, 0.24),
                    &card.body,
                    rect.height() * 0.036,
                    Color32::from_rgb(37, 31, 24),
                );
            } else if card.kind == "intro" {
                painter.rect_filled(rect, 0.0, Color32::from_black_alpha(125));
                let panel = relative(rect, 0.35, 0.33, 0.50, 0.49);
                painter.rect_filled(panel, 4.0, Color32::from_rgba_unmultiplied(25, 25, 29, 239));
                painter.rect_stroke(
                    panel,
                    4.0,
                    Stroke::new(1.0_f32, Color32::from_rgb(164, 137, 91)),
                    egui::StrokeKind::Inside,
                );
                let scale = number(node, "image_scale", 100.0).clamp(40.0, 160.0) as f32 / 100.0;
                let x = number(node, "image_x", 0.0).clamp(-30.0, 30.0) as f32 / 100.0;
                let y = number(node, "image_y", 0.0).clamp(-30.0, 30.0) as f32 / 100.0;
                let avatar = Rect::from_center_size(
                    Pos2::new(
                        rect.left() + rect.width() * (0.31 + x),
                        rect.top() + rect.height() * (0.50 - y),
                    ),
                    Vec2::new(rect.width() * 0.30 * scale, rect.height() * 0.62 * scale),
                );
                if let Some((tex, _)) = self.texture(&ctx, p, &card.image, false, "") {
                    fit_image(&painter, &tex, avatar);
                } else {
                    painter.rect_filled(
                        avatar,
                        2.0,
                        Color32::from_rgba_unmultiplied(24, 27, 30, 170),
                    );
                    paint_text(
                        &painter,
                        avatar.shrink(12.0),
                        &card.placeholder,
                        rect.height() * 0.035,
                        Color32::from_rgb(220, 210, 187),
                    );
                }
                paint_text(
                    &painter,
                    relative(rect, 0.52, 0.40, 0.29, 0.075),
                    &card.title,
                    rect.height() * 0.033,
                    Color32::from_rgb(213, 184, 122),
                );
                paint_text(
                    &painter,
                    relative(rect, 0.52, 0.48, 0.29, 0.10),
                    &card.name,
                    rect.height() * 0.070,
                    Color32::from_rgb(235, 78, 56),
                );
                paint_text(
                    &painter,
                    relative(rect, 0.52, 0.61, 0.29, 0.17),
                    &card.body,
                    rect.height() * 0.031,
                    Color32::from_rgb(235, 229, 216),
                );
            } else {
                painter.rect_filled(rect, 0.0, Color32::from_rgba_unmultiplied(15, 12, 14, 247));
                paint_text(
                    &painter,
                    relative(rect, 0.15, 0.22, 0.70, 0.18),
                    &card.title,
                    rect.height() * 0.10,
                    Color32::from_rgb(197, 78, 67),
                );
                paint_text(
                    &painter,
                    relative(rect, 0.20, 0.48, 0.60, 0.28),
                    &card.body,
                    rect.height() * 0.045,
                    Color32::from_rgb(231, 221, 202),
                );
                paint_text(
                    &painter,
                    relative(rect, 0.28, 0.84, 0.6, 0.10),
                    &crate::i18n::text(
                        "死亡编号 {arg0} · 完成后 {arg1}",
                        &[
                            ("arg0", format!("{}", text(node, "death_id"))),
                            ("arg1", format!("{}", text(node, "next"))),
                        ],
                    ),
                    rect.height() * 0.028,
                    Color32::GRAY,
                );
            }
        }
        let mut choice = None;
        let covered = number(&state["blackout"], "amount", 0.0);
        if let Some(options) = state["choice"].as_array().filter(|_| covered == 0.0) {
            let normal = self.ui_texture(&ctx, p, "choice_normal");
            let hover = self.ui_texture(&ctx, p, "choice_hover");
            game_ui::choice_backdrop(&stage, &tr("你的抉择……"));
            // ゲームは 875x87 のボタンを 5 の間隔で (935.9, 471) を中心に積む。
            let scale = stage.scale();
            let spacing = (5.0 * scale).max(4.0);
            let total = options.len() as f32 * (87.0 * scale + spacing) - spacing;
            let top = (stage.pos(0.0, 471.0).y - total / 2.0).max(stage.pos(0.0, 170.0).y);
            let choices_rect = Rect::from_min_max(
                Pos2::new(stage.pos(935.9 - 437.5, 0.0).x, top),
                Pos2::new(stage.pos(935.9 + 437.5, 0.0).x, stage.pos(0.0, 1072.0).y),
            );
            // The scene already reserves its space. Use a child UI so wrapped
            // labels grow vertically without moving the editor's outer layout.
            let mut choices_ui = ui.new_child(
                egui::UiBuilder::new()
                    .id_salt(("stage-choices", target))
                    .max_rect(choices_rect)
                    .layout(egui::Layout::top_down(egui::Align::Min)),
            );
            choices_ui.set_clip_rect(choices_rect.intersect(ui.clip_rect()));
            choices_ui.spacing_mut().item_spacing.y = spacing;
            choices_ui.spacing_mut().interact_size.y = 0.0;
            egui::ScrollArea::vertical()
                .id_salt("choice-scroll")
                .max_height(choices_rect.height())
                .auto_shrink([false, true])
                .show(&mut choices_ui, |ui| {
                    for item in options {
                        let width = choices_rect.width();
                        let label = text(item, "text");
                        let galley = stage.galley(
                            label,
                            game_ui::Face::Text,
                            22.0,
                            1.0,
                            773.8,
                            egui::Align::LEFT,
                            Color32::from_rgb(27, 26, 24),
                        );
                        // 上下の透明な縁を避け、長い文はボタンを縦に伸ばす。
                        let height = (87.0 * scale).max(galley.size().y / 0.634);
                        let (button, response) =
                            ui.allocate_exact_size(Vec2::new(width, height), egui::Sense::click());
                        response.widget_info(|| {
                            egui::WidgetInfo::labeled(
                                egui::WidgetType::Button,
                                ui.is_enabled(),
                                label,
                            )
                        });
                        let active = response.hovered() || response.has_focus();
                        match if active {
                            hover.as_ref().or(normal.as_ref())
                        } else {
                            normal.as_ref()
                        } {
                            Some(texture) => {
                                ui.painter()
                                    .image(texture.id(), button, uv(), Color32::WHITE);
                            }
                            None => {
                                ui.painter().rect_filled(
                                    button,
                                    4.0,
                                    if active {
                                        Color32::from_rgb(229, 215, 196)
                                    } else {
                                        Color32::from_rgb(198, 188, 170)
                                    },
                                );
                            }
                        }
                        ui.painter().galley(
                            Pos2::new(
                                button.left() + 64.2 * scale,
                                button.center().y - galley.size().y / 2.0,
                            ),
                            galley,
                            Color32::WHITE,
                        );
                        if response.clicked() {
                            choice = Some(text(item, "goto").to_owned());
                        }
                    }
                });
        }
        if covered > 0.0 {
            painter.rect_filled(
                blackout_rect(rect, covered, text(&state["blackout"], "dir")),
                0.0,
                Color32::BLACK,
            );
        }
        painter.rect_stroke(
            rect,
            4.0,
            Stroke::new(1.0_f32, Color32::from_rgb(173, 161, 134)),
            egui::StrokeKind::Inside,
        );
        if !state["reached"].as_bool().unwrap_or(false) {
            ui.painter().text(
                outer.left_bottom() + Vec2::new(8.0, -6.0),
                egui::Align2::LEFT_BOTTOM,
                &tr("此步骤从入口不可达"),
                FontId::proportional(11.0),
                Color32::LIGHT_RED,
            );
        }
        choice
            .map(Action::Choose)
            .or_else(|| advance.clicked().then_some(Action::Advance))
    }
    pub fn show_portrait(&mut self, ui: &mut egui::Ui, project: &Project, node: &Value) {
        let cid = text(node, "character");
        if cid.is_empty() {
            ui.centered_and_justified(|ui| {
                ui.label(crate::i18n::key("portrait.choose_character"));
            });
            return;
        }
        let portrait = node["portrait"]
            .as_str()
            .filter(|v| !v.is_empty())
            .unwrap_or("normal");
        let lookup = if cid == "player" && node["appearance"] == "beautified" {
            "player_beautified"
        } else {
            cid
        };
        ui.label(egui::RichText::new(character_display_name(project, cid)).strong())
            .on_hover_text(cid);
        let portrait_name = if cid.starts_with("user:") {
            portrait.to_owned()
        } else {
            crate::i18n::term("portraits", portrait, portrait)
        };
        ui.label(
            egui::RichText::new(portrait_name)
                .small()
                .color(Color32::GRAY),
        )
        .on_hover_text(portrait);
        let texture = self.texture(ui.ctx(), project, lookup, true, portrait);
        if texture.is_none() {
            ui.add_space(12.0);
            ui.label(crate::i18n::tr(
                "尚未载入这个立绘的预览图片。试玩仍可直接使用游戏中的素材。",
            ));
            if ui.button(crate::i18n::tr("从游戏提取预览素材…")).clicked() {
                self.extract_requested = true;
                ui.ctx().request_repaint();
            }
            ui.small(crate::i18n::tr(
                "已有素材库：文件 → 选择预览素材库…，选择包含 preview_map.json 的文件夹。",
            ));
            return;
        }
        let (rect, _) = ui.allocate_exact_size(ui.available_size(), egui::Sense::hover());
        let painter = ui.painter().with_clip_rect(rect);
        painter.rect_filled(rect, 0.0, Color32::from_rgba_unmultiplied(18, 21, 31, 225));
        if let Some((texture, _)) = texture {
            fit_image(&painter, &texture, rect.shrink(20.0));
        } else {
            painter.text(
                rect.center(),
                egui::Align2::CENTER_CENTER,
                crate::i18n::key("portrait.no_assets"),
                FontId::proportional(14.0),
                Color32::GRAY,
            );
        }
    }
    /// ShowPicture and its siblings. The game fits every picture, official or
    /// the project's `pictures/<key>.png`, into the box of its kind.
    fn story_picture(
        &mut self,
        ctx: &egui::Context,
        painter: &egui::Painter,
        p: &Project,
        n: &Value,
        rect: Rect,
    ) {
        let key = text(n, "key");
        let own = format!("pictures/{key}.png");
        let lookup = if p.addon_files.contains_key(&own) {
            own
        } else {
            format!("@picture:{key}")
        };
        let tex = self.texture(ctx, p, &lookup, false, "");
        let scale = rect.width() / 1920.0;
        let native = |[x, y, width, height]: [f32; 4]| {
            Rect::from_min_size(
                rect.min + Vec2::new(x, y) * scale,
                Vec2::new(width, height) * scale,
            )
        };
        let (area, frame) = match text(n, "kind") {
            "big" => (rect, None),
            "item" => (
                native([760.0, 270.0, 400.0, 400.0]),
                Some(("item_frame", native([624.0, 154.0, 672.0, 632.0]))),
            ),
            _ => (
                native([547.0, 177.0, 400.0, 588.0]),
                Some(("picture_frame", native([460.0, 44.0, 1000.0, 861.0]))),
            ),
        };
        // The colour the game puts behind a full-screen picture: white, black or none.
        if text(n, "kind") == "big" {
            let behind = match number(n, "color", 0.0) as i32 {
                0 => Some(Color32::WHITE),
                1 => Some(Color32::BLACK),
                _ => None,
            };
            if let Some(color) = behind {
                painter.rect_filled(rect, 0.0, color);
            }
        }
        if let Some((name, frame)) = frame {
            let path = self.mapping["frames"][name].as_str().map(str::to_owned);
            if let Some((texture, _)) = path.and_then(|path| self.texture(ctx, p, &path, false, ""))
            {
                painter.image(
                    texture.id(),
                    fitted(texture.size_vec2(), frame),
                    uv(),
                    Color32::WHITE,
                );
            }
        }
        if let Some((tex, _)) = tex {
            painter.image(
                tex.id(),
                fitted(tex.size_vec2(), area),
                uv(),
                Color32::WHITE,
            );
        } else {
            painter.rect_filled(area, 4.0, Color32::from_rgb(70, 66, 92));
            painter.text(
                area.center(),
                egui::Align2::CENTER_CENTER,
                key,
                FontId::proportional(12.0),
                Color32::WHITE,
            );
        }
    }
    fn overlay(
        &mut self,
        ctx: &egui::Context,
        painter: &egui::Painter,
        p: &Project,
        n: &Value,
        rect: Rect,
    ) {
        if let Some((tex, _)) = self.texture(ctx, p, text(n, "image"), false, "") {
            let scale = number(n, "scale", 100.0) as f32 / 100.0;
            let aspect = tex.size_vec2();
            let fit = (rect.width() / aspect.x).min(rect.height() / aspect.y) * scale;
            let size = aspect * fit;
            let mut center = rect.center()
                + Vec2::new(
                    number(n, "x", 0.0) as f32 / 100.0 * rect.width(),
                    -number(n, "y", 0.0) as f32 / 100.0 * rect.height(),
                );
            let position = text(n, "position");
            if position.contains("left") {
                center.x = rect.left() + size.x / 2.0;
            }
            if position.contains("right") {
                center.x = rect.right() - size.x / 2.0;
            }
            if position.contains("top") {
                center.y = rect.top() + size.y / 2.0;
            }
            if position.contains("bottom") {
                center.y = rect.bottom() - size.y / 2.0;
            }
            painter.image(
                tex.id(),
                Rect::from_center_size(center, size),
                uv(),
                Color32::from_white_alpha(
                    (number(n, "opacity", 100.0) * 2.55).clamp(0.0, 255.0) as u8
                ),
            );
        }
    }
}
/// Unity's `preserveAspect`: the largest rectangle of this shape inside `area`.
fn fitted(size: Vec2, area: Rect) -> Rect {
    let scale = (area.width() / size.x).min(area.height() / size.y);
    Rect::from_center_size(area.center(), size * scale)
}
/// SetupEffect takes world coordinates: the screen centre is 0, y points up and
/// one unit is 100 px of the 1920x1080 screen.
fn effect_marker(painter: &egui::Painter, node: &Value, rect: Rect) {
    let scale = rect.width() / 1920.0;
    let centre = rect.center()
        + Vec2::new(
            number(node, "x", 0.0) as f32,
            -number(node, "y", 0.0) as f32,
        ) * 100.0
            * scale;
    let colour = Color32::from_rgb(255, 214, 90);
    painter.circle_stroke(centre, 60.0 * scale, egui::Stroke::new(2.0_f32, colour));
    painter.text(
        centre,
        egui::Align2::CENTER_CENTER,
        format!("✦ {}", text(node, "name")),
        FontId::proportional(13.0),
        colour,
    );
}
fn uv() -> Rect {
    Rect::from_min_max(Pos2::ZERO, Pos2::new(1.0, 1.0))
}
fn sprite(
    p: &egui::Painter,
    id: egui::TextureId,
    rect: Rect,
    pivot: Pos2,
    degrees: f32,
    flip: bool,
    color: Color32,
) {
    let rotation = egui::emath::Rot2::from_angle(degrees.to_radians());
    let mut mesh = egui::Mesh::with_texture(id);
    let positions = [
        rect.left_top(),
        rect.right_top(),
        rect.right_bottom(),
        rect.left_bottom(),
    ];
    let uvs = if flip {
        [
            Pos2::new(1.0, 0.0),
            Pos2::new(0.0, 0.0),
            Pos2::new(0.0, 1.0),
            Pos2::new(1.0, 1.0),
        ]
    } else {
        [
            Pos2::new(0.0, 0.0),
            Pos2::new(1.0, 0.0),
            Pos2::new(1.0, 1.0),
            Pos2::new(0.0, 1.0),
        ]
    };
    for i in 0..4 {
        mesh.vertices.push(egui::epaint::Vertex {
            pos: pivot + rotation * (positions[i] - pivot),
            uv: uvs[i],
            color,
        });
    }
    mesh.indices.extend_from_slice(&[0, 1, 2, 0, 2, 3]);
    p.add(egui::Shape::mesh(mesh));
}
#[derive(Debug)]
struct CardData {
    kind: &'static str,
    title: String,
    name: String,
    body: String,
    image: String,
    placeholder: String,
}
fn card_data(project: &Project, node: &Value) -> Option<CardData> {
    let kind = text(node, "type");
    let mut card = CardData {
        kind: "",
        title: String::new(),
        name: String::new(),
        body: String::new(),
        image: String::new(),
        placeholder: String::new(),
    };
    let official = lom_core::validate::editor_data();
    if kind == "goto_scene" && text(node, "scene") == "End" {
        card.kind = "ending";
        card.title = text(node, "title").into();
        if card.title.is_empty() {
            card.title = tr("自定义结局标题");
        }
        card.body = text(node, "desc").into();
        card.image = text(node, "image").into();
    } else if kind == "death" {
        card.kind = "death";
        card.title = text(node, "title").into();
        if card.title.is_empty() {
            card.title = official["death_ids"]
                .as_array()
                .into_iter()
                .flatten()
                .find(|v| v["id"] == node["death_id"])
                .and_then(|v| v["name"].as_str())
                .unwrap_or("命殒江湖")
                .into();
        }
        card.body = text(node, "text").into();
    } else if kind == "intro" {
        card.kind = "intro";
        match text(node, "intro_source") {
            "custom" => {
                card.title = text(node, "title").into();
                card.name = text(node, "name").into();
                card.body = text(node, "text").into();
                card.image = text(node, "image").into();
                card.placeholder = tr("自定义人物\n未选择人物图片");
            }
            "character" => {
                let id = text(node, "character").trim_start_matches("user:");
                card.name = text(node, "character").into();
                card.body = tr("还没有介绍卡。请在内容库填写角色介绍。");
                card.placeholder = tr("自定义角色\n未设置介绍图");
                for (path, bytes) in &project.assets {
                    if !path.ends_with("/content.json") {
                        continue;
                    }
                    let Ok(meta) = serde_json::from_slice::<Value>(bytes) else {
                        continue;
                    };
                    if meta["id"] != id {
                        continue;
                    }
                    let intro = &meta["intro"];
                    card.title = intro["title"]
                        .as_str()
                        .or_else(|| meta["title"].as_str())
                        .unwrap_or("")
                        .into();
                    card.name = intro["name"]
                        .as_str()
                        .or_else(|| meta["name"].as_str())
                        .unwrap_or(id)
                        .into();
                    if let Some(body) = intro["text"].as_str() {
                        card.body = body.into();
                    }
                    if let Some(image) = intro["image"].as_str() {
                        if let Some(parent) = Path::new(path).parent() {
                            card.image = parent.join(image).to_string_lossy().replace('\\', "/");
                        }
                    }
                    break;
                }
            }
            _ if lom_core::scenario_addon::text(
                project,
                &format!("Character/{}", text(node, "character")),
            )
            .is_some() =>
            {
                let id = text(node, "character");
                let own = |key: &str| {
                    lom_core::scenario_addon::text(project, &format!("{key}/{id}"))
                        .unwrap_or_default()
                };
                card.title = own("CharacterTitle");
                card.name = own("Character");
                card.body = own("CharacterIntro0");
                card.image = format!("characters/{id}/avatar.png");
            }
            _ => {
                let id = text(node, "character");
                let entry = official["characters"]
                    .as_array()
                    .into_iter()
                    .flatten()
                    .find(|v| v["id"] == id);
                card.title = entry
                    .and_then(|v| v["title"].as_str())
                    .filter(|s| !s.is_empty())
                    .map(str::to_owned)
                    .unwrap_or_else(|| tr("原版人物资料"));
                card.name = entry.and_then(|v| v["name"].as_str()).unwrap_or(id).into();
                card.body = entry
                    .and_then(|v| v["intro"].as_str())
                    .filter(|s| !s.is_empty())
                    .map(str::to_owned)
                    .unwrap_or_else(|| tr("未提取到该人物的原版介绍正文。"));
                card.placeholder = tr("游戏内显示\n原版关系头像");
            }
        }
    } else {
        return None;
    }
    Some(card)
}
fn relative(rect: Rect, x: f32, y: f32, w: f32, h: f32) -> Rect {
    Rect::from_min_size(
        Pos2::new(
            rect.left() + rect.width() * x,
            rect.top() + rect.height() * y,
        ),
        Vec2::new(rect.width() * w, rect.height() * h),
    )
}
fn paint_text(painter: &egui::Painter, rect: Rect, text: &str, size: f32, color: Color32) {
    let galley = painter.layout(
        text.into(),
        FontId::proportional(size.max(10.0)),
        color,
        rect.width(),
    );
    painter
        .with_clip_rect(rect)
        .galley(rect.left_top(), galley, color);
}
fn fit_image(painter: &egui::Painter, texture: &TextureHandle, rect: Rect) {
    let size = texture.size_vec2();
    let scale = (rect.width() / size.x).min(rect.height() / size.y);
    painter.image(
        texture.id(),
        Rect::from_center_size(rect.center(), size * scale),
        uv(),
        Color32::WHITE,
    );
}

pub fn graph(
    ui: &mut egui::Ui,
    project: &Project,
    story: &Value,
    selected: usize,
) -> Option<usize> {
    flow_graph::show(ui, project, story, selected)
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn library_picker_explains_wrong_folders_and_preserves_the_active_library() {
        let root = tempfile::tempdir().unwrap();
        let mut preview = Preview::new(root.path());
        let original = preview.library.clone();
        let error = preview.set_library(root.path()).unwrap_err().to_string();
        assert!(error.contains("preview_map.json"));
        assert!(error.contains("从游戏提取预览素材"));
        assert_eq!(preview.library, original);
        let mapping = json!({"characters":{"girl5_9":{"first":"normal","portraits":{"normal":"assets/normal.png"}}},"views":{}});
        std::fs::write(root.path().join("preview_map.json"), mapping.to_string()).unwrap();
        assert!(preview
            .set_library(root.path())
            .unwrap_err()
            .to_string()
            .contains("不完整"));
        assert_eq!(preview.library, original);
        std::fs::create_dir(root.path().join("assets")).unwrap();
        std::fs::write(root.path().join("assets/normal.png"), b"fixture").unwrap();
        preview.set_library(root.path()).unwrap();
        assert_eq!(preview.library, root.path());
    }
    #[test]
    fn portraits_fill_the_position_slot_like_in_the_game() {
        let canvas = Rect::from_min_size(Pos2::new(10.0, 20.0), Vec2::new(960.0, 540.0));
        let feet = Pos2::new(490.0, 560.0);
        let screen = Vec2::new(1920.0, 1080.0);
        // 公式の立ち絵 (1300x1700) は画面の高さいっぱいになる。
        let tall = portrait_rect(canvas, feet, screen, Vec2::new(1300.0, 1700.0), 1.0);
        assert!((tall.height() - 540.0).abs() < 0.01);
        assert!((tall.bottom() - 560.0).abs() < 0.01);
        // 横長の絵は枠の幅で決まり、縦は枠の中央に来る。
        let wide = portrait_rect(canvas, feet, screen, Vec2::new(2000.0, 500.0), 1.0);
        assert!((wide.width() - 960.0).abs() < 0.01);
        assert!((wide.center().y - 290.0).abs() < 0.01);
        let preview = Preview::new(Path::new("."));
        assert_eq!(preview.slot_size("Talk"), Vec2::new(1920.0, 1245.0));
        assert!((preview.anchor("Talk").0 - 0.253646).abs() < 1e-5);
    }

    #[test]
    fn blackout_survives_background_change_and_parallel_placement_until_reveal() {
        let story = json!({"id":"main","start":"cover","nodes":[
            {"id":"cover","type":"transition","phase":"in","dir":"lr"},
            {"id":"background","type":"background","action":"show","image":"new.png"},
            {"id":"place","type":"parallel","actions":[
                {"type":"show","character":"a","position":"L1","fadeDuration":0},
                {"type":"show","character":"b","position":"R3","fadeDuration":0}]},
            {"id":"reveal","type":"transition","phase":"out","dir":"rl"},
            {"id":"talk","type":"say","text":"人物本就在此"}
        ]});
        let original = story.clone();
        for target in ["cover", "background", "place"] {
            assert_eq!(simulate(&story, target)["blackout"]["amount"], 1.0);
        }
        let staged = simulate_frame(&story, "place", 0.0, &json!({}));
        assert_eq!(staged["background"], "new.png");
        assert_eq!(staged["actors"].as_object().unwrap().len(), 2);
        assert_eq!(staged["blackout"]["amount"], 1.0);
        let opening = simulate_frame(
            &story,
            "reveal",
            PREVIEW_TRANSITION_SECONDS / 2.0,
            &json!({}),
        );
        assert_eq!(opening["blackout"]["amount"], 0.5);
        assert_eq!(opening["actors"].as_object().unwrap().len(), 2);
        assert_eq!(opening["background"], "new.png");
        assert!(opening["dialog"].is_null());
        assert_eq!(simulate(&story, "talk")["blackout"]["amount"], 0.0);
        let prelude = build_playtest_prelude(&story, "reveal");
        assert_eq!(prelude[0]["type"], "transition");
        assert_eq!(prelude[0]["phase"], "in");
        assert_eq!(prelude.iter().filter(|n| n["type"] == "show").count(), 2);
        assert_eq!(story, original);
    }
    #[test]
    fn parallel_transition_and_actor_motion_share_the_same_clock() {
        let story = json!({"id":"main","start":"show","nodes":[
            {"id":"show","type":"show","character":"a","position":"L1"},
            {"id":"cover","type":"parallel","actions":[
                {"type":"transition","phase":"in","dir":"lr"},
                {"type":"move","character":"a","from":"L1","to":"M","duration":2}]},
            {"id":"done","type":"end"}
        ]});
        let positions = json!({"positions":{"L1":{"x":0.0},"M":{"x":1.0}}});
        let frame = simulate_frame(&story, "cover", 0.5, &positions);
        assert_eq!(frame["blackout"]["amount"], 0.5);
        assert_eq!(frame["actors"]["a"]["preview_x"], 0.25);
        assert_eq!(playback_duration(&story["nodes"][1]), 2.0);
        let rect = Rect::from_min_size(Pos2::new(10.0, 20.0), Vec2::new(200.0, 100.0));
        assert_eq!(blackout_rect(rect, 1.0, "lr"), rect);
        assert_eq!(blackout_rect(rect, 0.5, "rl").left(), rect.left());
        assert_eq!(blackout_rect(rect, 0.5, "lr").right(), rect.right());
        for direction in ["lr", "rl", "tb", "bt"] {
            assert_eq!(blackout_rect(rect, 0.0, direction).width(), 0.0);
        }
    }
    #[test]
    fn parallel_playback_uses_each_duration_and_waits_for_the_slowest_action() {
        let positions: Value =
            serde_json::from_str(include_str!("../../../data/stage_positions.json")).unwrap();
        let story = json!({"id":"main","start":"enter","nodes":[
            {"id":"enter","type":"parallel","actions":[
                {"type":"show","character":"a","position":"L1"},
                {"type":"show","character":"b","position":"R3"}]},
            {"id":"move","type":"parallel","actions":[
                {"type":"move","character":"a","from":"L1","to":"L3","duration":1},
                {"type":"move","character":"b","from":"R3","to":"R1","duration":2}]},
            {"id":"say","type":"say","text":"两人都已到位"}
        ]});
        let original = story.clone();
        let halfway = simulate_frame(&story, "move", 0.5, &positions);
        let (a_start, _) = position(&positions, "L1");
        let (a_end, _) = position(&positions, "L3");
        let (b_start, _) = position(&positions, "R3");
        let (b_end, _) = position(&positions, "R1");
        assert!(
            (number(&halfway["actors"]["a"], "preview_x", 0.0) - (a_start + a_end) / 2.0).abs()
                < 1e-6
        );
        assert!(
            (number(&halfway["actors"]["b"], "preview_x", 0.0)
                - (b_start + (b_end - b_start) * 0.25))
                .abs()
                < 1e-6
        );
        let waiting = simulate_frame(&story, "move", 1.5, &positions);
        assert_eq!(waiting["actors"]["a"]["preview_x"], a_end);
        assert!(number(&waiting["actors"]["b"], "preview_x", 0.0) > b_end);
        assert!(waiting["dialog"].is_null());
        assert_eq!(playback_duration(&story["nodes"][1]), 2.0);
        assert_eq!(simulate(&story, "say")["dialog"]["text"], "两人都已到位");
        assert_eq!(story, original);
    }
    #[test]
    fn parallel_fades_keep_both_actors_until_their_own_fade_finishes() {
        let positions = json!({});
        let story = json!({"id":"main","start":"enter","nodes":[
            {"id":"enter","type":"parallel","actions":[
                {"type":"show","character":"a","position":"L1","fadeDuration":1},
                {"type":"show","character":"b","position":"R3","fadeDuration":1}]},
            {"id":"leave","type":"parallel","actions":[
                {"type":"hide","character":"a","fadeDuration":0.5},
                {"type":"hide","character":"b","fadeDuration":1}]}
        ]});
        let entering = simulate_frame(&story, "enter", 0.25, &positions);
        assert_eq!(entering["actors"]["a"]["preview_opacity"], 0.25);
        assert_eq!(entering["actors"]["b"]["preview_opacity"], 0.25);
        let leaving = simulate_frame(&story, "leave", 0.25, &positions);
        assert_eq!(leaving["actors"]["a"]["preview_opacity"], 0.5);
        assert_eq!(leaving["actors"]["b"]["preview_opacity"], 0.75);
        let later = simulate_frame(&story, "leave", 0.5, &positions);
        assert!(later["actors"].get("a").is_none());
        assert_eq!(later["actors"]["b"]["preview_opacity"], 0.5);
        assert!(simulate_frame(&story, "leave", 1.0, &positions)["actors"]
            .as_object()
            .unwrap()
            .is_empty());
        assert_eq!(playback_duration(&story["nodes"][1]), 1.0);
        assert_eq!(
            playback_duration(&json!({"type":"parallel","actions":[
            {"type":"sound"},{"type":"wait","seconds":3.5}]})),
            3.5
        );
    }
    #[test]
    fn parallel_preview_applies_all_actions_and_preserves_the_group_source() {
        let story = json!({"id":"main","start":"enter","nodes":[
            {"id":"enter","type":"parallel","actions":[
                {"type":"show","character":"player","position":"L"},
                {"type":"show","character":"brother1","position":"R"}]},
            {"id":"leave","type":"parallel","actions":[
                {"type":"hide","character":"player","fadeDuration":0.4},
                {"type":"hide","character":"brother1","fadeDuration":0.8}]},
            {"id":"done","type":"end"}
        ]});
        let before = story.clone();
        let entered = simulate(&story, "enter");
        assert_eq!(entered["actors"]["player"]["position"], "L");
        assert_eq!(entered["actors"]["brother1"]["position"], "R");
        let left = simulate(&story, "leave");
        assert!(left["actors"].as_object().unwrap().is_empty());
        assert_eq!(story, before);
    }
    #[test]
    fn branch_preview_follows_reachable_path() {
        let story = json!({"start":"s","nodes":[{"id":"s","type":"show","character":"player","position":"LM1"},{"id":"c","type":"choice","options":[{"text":"甲","goto":"a"},{"text":"乙","goto":"b"}]},{"id":"a","type":"end"},{"id":"b","type":"say","character":"player","text":"分支"}]});
        let state = simulate(&story, "b");
        assert_eq!(state["actors"]["player"]["position"], "LM1");
        assert_eq!(state["dialog"]["text"], "分支");
        assert_eq!(state["reached"], true);
    }
    #[test]
    fn combat_has_no_implicit_fallthrough() {
        let story = json!({"nodes":[{"id":"a","type":"combat","win":"w","lose":"l"},{"id":"b","type":"say"}]});
        let edges = edges(&story);
        assert_eq!(edges.len(), 2);
        assert!(!edges.iter().any(|(_, to, _)| to == "b"));
    }
}

#[cfg(test)]
mod content_tests {
    use super::*;
    fn click_preview(story: &Value, position: Pos2) -> Vec<Action> {
        let mut preview = Preview::new(Path::new("/not-a-repository"));
        click_with_preview(&mut preview, story, position)
    }
    fn click_with_preview(preview: &mut Preview, story: &Value, position: Pos2) -> Vec<Action> {
        let context = egui::Context::default();
        let project = Project::new();
        let mut actions = Vec::new();
        for events in [
            vec![],
            vec![],
            vec![
                egui::Event::PointerMoved(position),
                egui::Event::PointerButton {
                    pos: position,
                    button: egui::PointerButton::Primary,
                    pressed: true,
                    modifiers: Default::default(),
                },
            ],
            vec![egui::Event::PointerButton {
                pos: position,
                button: egui::PointerButton::Primary,
                pressed: false,
                modifiers: Default::default(),
            }],
            vec![],
        ] {
            let _ = context.run(
                egui::RawInput {
                    screen_rect: Some(Rect::from_min_size(Pos2::ZERO, Vec2::new(800.0, 500.0))),
                    events,
                    ..Default::default()
                },
                |ctx| {
                    egui::CentralPanel::default().show(ctx, |ui| {
                        if let Some(action) = preview.show(ui, &project, story, 0, None) {
                            actions.push(action);
                        }
                    });
                },
            );
        }
        actions
    }
    fn ui_library() -> (tempfile::TempDir, Preview) {
        let root = tempfile::tempdir().unwrap();
        std::fs::create_dir(root.path().join("assets")).unwrap();
        let mut mapping = json!({"characters":{}, "views":{}, "ui":{}});
        for (i, key) in [
            "dialog_frame",
            "dialog_next",
            "choice_normal",
            "choice_hover",
        ]
        .iter()
        .enumerate()
        {
            let relative = format!("assets/{key}.png");
            image::RgbaImage::from_pixel(16, 4, image::Rgba([i as u8 * 60, 50, 50, 128]))
                .save(root.path().join(&relative))
                .unwrap();
            mapping["ui"][key] = json!(relative);
        }
        std::fs::write(
            root.path().join("preview_map.json"),
            serde_json::to_vec(&mapping).unwrap(),
        )
        .unwrap();
        let mut preview = Preview::new(Path::new("/not-a-repository"));
        preview.set_library(root.path()).unwrap();
        (root, preview)
    }
    #[test]
    fn game_choice_images_preserve_click_targets_and_partial_library_fallback() {
        let (_root, mut preview) = ui_library();
        let story = json!({"start":"choice","nodes":[
            {"id":"choice","type":"choice","options":[
                {"text":"First","goto":"a"},{"text":"Second","goto":"b"}]},
            {"id":"a","type":"end"},{"id":"b","type":"end"}
        ]});
        assert_eq!(
            click_with_preview(&mut preview, &story, Pos2::new(400.0, 200.0)),
            vec![Action::Choose("a".into())]
        );
        assert!(click_with_preview(&mut preview, &story, Pos2::new(400.0, 450.0)).is_empty());
        assert_eq!(preview.cache.len(), 2); // both normal and hover images decoded
        preview.mapping["ui"]
            .as_object_mut()
            .unwrap()
            .remove("choice_hover");
        assert_eq!(
            click_with_preview(&mut preview, &story, Pos2::new(400.0, 240.0)),
            vec![Action::Choose("b".into())]
        );
    }
    fn draw_choice_test(
        ctx: &egui::Context,
        preview: &mut Preview,
        story: &Value,
        size: Vec2,
        events: Vec<egui::Event>,
    ) -> (egui::FullOutput, Option<Action>) {
        let mut action = None;
        let output = ctx.run(
            egui::RawInput {
                screen_rect: Some(Rect::from_min_size(Pos2::ZERO, size)),
                events,
                ..Default::default()
            },
            |ctx| {
                egui::CentralPanel::default().show(ctx, |ui| {
                    action = preview.show(ui, &Project::new(), story, 0, None);
                });
            },
        );
        (output, action)
    }
    fn choice_bounds(output: &egui::FullOutput, label: &str) -> Rect {
        let bounds = output
            .platform_output
            .accesskit_update
            .as_ref()
            .unwrap()
            .nodes
            .iter()
            .find_map(|(_, node)| {
                (node.role() == egui::accesskit::Role::Button && node.label() == Some(label))
                    .then(|| node.bounds())
                    .flatten()
            })
            .expect("choice button bounds");
        Rect::from_min_max(
            Pos2::new(bounds.x0 as f32, bounds.y0 as f32),
            Pos2::new(bounds.x1 as f32, bounds.y1 as f32),
        )
    }
    #[test]
    fn wrapped_game_choice_labels_fit_their_buttons_and_keep_following_choices_clickable() {
        let label =
            "Take the quiet path through the forest and return after speaking to the guard at the old gate.";
        let story = json!({"start":"choice","nodes":[
            {"id":"choice","type":"choice","options":[
                {"text":label,"goto":"a"},{"text":"Second route","goto":"b"}]},
            {"id":"a","type":"end"},{"id":"b","type":"end"}
        ]});
        for size in [Vec2::new(800.0, 500.0), Vec2::new(400.0, 350.0)] {
            let (_root, mut preview) = ui_library();
            let ctx = egui::Context::default();
            ctx.enable_accesskit();
            draw_choice_test(&ctx, &mut preview, &story, size, vec![]);
            let (output, _) = draw_choice_test(&ctx, &mut preview, &story, size, vec![]);
            let first = choice_bounds(&output, label);
            let second = choice_bounds(&output, "Second route");
            let shape = output
                .shapes
                .iter()
                .find_map(|shape| match &shape.shape {
                    egui::Shape::Text(text) if text.galley.job.text == label => Some((shape, text)),
                    _ => None,
                })
                .expect("painted full label");
            assert!(shape.1.galley.rows.len() > 1, "label must wrap at {size:?}");
            let text_bounds = Rect::from_min_size(shape.1.pos, shape.1.galley.size());
            assert!(
                shape.0.clip_rect.contains_rect(text_bounds),
                "{size:?}: {:?} clips {text_bounds:?}",
                shape.0.clip_rect
            );
            assert!(first.contains_rect(text_bounds));
            assert!(second.top() >= first.bottom() + 4.0, "choices overlap");
            let pos = second.center();
            let mut actions = Vec::new();
            for pressed in [true, false] {
                let (_, action) = draw_choice_test(
                    &ctx,
                    &mut preview,
                    &story,
                    size,
                    vec![
                        egui::Event::PointerMoved(pos),
                        egui::Event::PointerButton {
                            pos,
                            button: egui::PointerButton::Primary,
                            pressed,
                            modifiers: Default::default(),
                        },
                    ],
                );
                actions.extend(action);
            }
            assert_eq!(actions, vec![Action::Choose("b".into())]);
        }
    }
    #[test]
    fn oversized_choices_scroll_to_the_last_route_with_and_without_game_images() {
        let label =
            "A long description that must remain readable from its beginning to its ending. "
                .repeat(45);
        let story = json!({"start":"choice","nodes":[
            {"id":"choice","type":"choice","options":[
                {"text":label,"goto":"a"},{"text":"Last route","goto":"b"}]},
            {"id":"a","type":"end"},{"id":"b","type":"end"}
        ]});
        for game_images in [true, false] {
            let (_root, mut preview) = ui_library();
            if !game_images {
                preview.mapping["ui"] = json!({});
            }
            let ctx = egui::Context::default();
            ctx.enable_accesskit();
            let size = Vec2::new(800.0, 500.0);
            draw_choice_test(&ctx, &mut preview, &story, size, vec![]);
            let (output, _) = draw_choice_test(&ctx, &mut preview, &story, size, vec![]);
            assert!(choice_bounds(&output, "Last route").top() > size.y);
            let (_, action) = draw_choice_test(
                &ctx,
                &mut preview,
                &story,
                size,
                vec![
                    egui::Event::PointerMoved(Pos2::new(400.0, 220.0)),
                    egui::Event::MouseWheel {
                        unit: egui::MouseWheelUnit::Point,
                        delta: Vec2::new(0.0, -10000.0),
                        modifiers: Default::default(),
                    },
                ],
            );
            assert!(action.is_none(), "scrolling must not advance the story");
            for _ in 0..30 {
                draw_choice_test(&ctx, &mut preview, &story, size, vec![]);
            }
            let (output, _) = draw_choice_test(&ctx, &mut preview, &story, size, vec![]);
            let last = choice_bounds(&output, "Last route");
            assert!(
                last.top() >= 0.0 && last.bottom() <= size.y,
                "{game_images}: {last:?}"
            );
            let pos = last.center();
            let mut actions = Vec::new();
            for pressed in [true, false] {
                let (_, action) = draw_choice_test(
                    &ctx,
                    &mut preview,
                    &story,
                    size,
                    vec![
                        egui::Event::PointerMoved(pos),
                        egui::Event::PointerButton {
                            pos,
                            button: egui::PointerButton::Primary,
                            pressed,
                            modifiers: Default::default(),
                        },
                    ],
                );
                actions.extend(action);
            }
            assert_eq!(actions, vec![Action::Choose("b".into())], "{game_images}");
        }
    }

    #[test]
    fn game_dialog_frame_is_drawn_for_bottom_dialogues_but_not_center_text() {
        for mode in ["character", "think", "narrative", "center"] {
            let (_root, mut preview) = ui_library();
            let story = json!({"start":"say","nodes":[
                {"id":"say","type":"say","mode":mode,"text":"Dialogue text"},
                {"id":"end","type":"end"}
            ]});
            assert_eq!(
                click_with_preview(&mut preview, &story, Pos2::new(400.0, 450.0)),
                vec![Action::Advance]
            );
            assert_eq!(
                preview.cache.len(),
                if mode == "center" { 0 } else { 2 },
                "{mode}"
            );
        }
    }
    #[test]
    fn preview_canvas_emits_one_advance_for_one_click_inside_the_scene() {
        let story = json!({"start":"a","nodes":[
            {"id":"a","type":"say","text":"Click to continue"},
            {"id":"b","type":"end"}
        ]});
        assert_eq!(
            click_preview(&story, Pos2::new(400.0, 450.0)),
            vec![Action::Advance]
        );
        // The letterbox area is outside the actual scene.
        assert!(click_preview(&story, Pos2::new(400.0, 15.0)).is_empty());
    }
    #[test]
    fn preview_choice_buttons_never_emit_a_background_advance() {
        let story = json!({"start":"choice","nodes":[
            {"id":"choice","type":"choice","options":[
                {"text":"First","goto":"a"},{"text":"Second","goto":"b"}
            ]},
            {"id":"a","type":"end"},{"id":"b","type":"end"}
        ]});
        assert!(click_preview(&story, Pos2::new(400.0, 450.0)).is_empty());
        assert_eq!(
            click_preview(&story, Pos2::new(400.0, 200.0)),
            vec![Action::Choose("a".into())]
        );
        assert_eq!(
            click_preview(&story, Pos2::new(400.0, 240.0)),
            vec![Action::Choose("b".into())]
        );
        for kind in ["end", "death", "goto_scene", "flag_check", "branch"] {
            let blocked = json!({"start":"a","nodes":[
                {"id":"a","type":kind,"goto":"b"}, {"id":"b","type":"end"}
            ]});
            assert!(
                click_preview(&blocked, Pos2::new(400.0, 450.0)).is_empty(),
                "{kind}"
            );
        }
    }
    #[test]
    fn omitted_dialogue_mode_renders_character_name_and_matching_text_position() {
        let mut project = Project::new();
        project.assets.insert(
            "assets/user/character/demo.actor/content.json".into(),
            serde_json::to_vec(&json!({"id":"demo.actor", "type":"character", "name":"林灯"}))
                .unwrap(),
        );
        let render = |mode: Option<&str>| {
            let mut node = json!({"id":"say", "type":"say", "character":"user:demo.actor", "text":"默认对白正文"});
            if let Some(mode) = mode {
                node["mode"] = mode.into();
            }
            let story = json!({"start":"say", "nodes":[node]});
            let context = egui::Context::default();
            let mut preview = Preview::new(Path::new("/not-a-repository"));
            let output = context.run(
                egui::RawInput {
                    screen_rect: Some(Rect::from_min_size(Pos2::ZERO, Vec2::new(800.0, 500.0))),
                    ..Default::default()
                },
                |ctx| {
                    egui::CentralPanel::default().show(ctx, |ui| {
                        preview.show(ui, &project, &story, 0, None);
                    });
                },
            );
            output
                .shapes
                .into_iter()
                .filter_map(|shape| match shape.shape {
                    egui::Shape::Text(text)
                        if ["林灯", "默认对白正文"].contains(&text.galley.job.text.as_str()) =>
                    {
                        Some((text.galley.job.text.clone(), text.pos))
                    }
                    _ => None,
                })
                .collect::<BTreeMap<_, _>>()
        };
        let explicit = render(Some("character"));
        assert!(explicit.contains_key("林灯"));
        assert!(explicit["林灯"].y < explicit["默认对白正文"].y);
        assert_eq!(render(None), explicit);
        for mode in ["narrative", "center"] {
            let rendered = render(Some(mode));
            assert!(
                !rendered.contains_key("林灯"),
                "{mode} must omit the speaker name"
            );
            assert!(rendered.contains_key("默认对白正文"));
        }
    }
    #[test]
    fn preview_names_use_character_metadata_without_selector_numbers() {
        let mut project = Project::new();
        for id in ["demo.first", "demo.second"] {
            project.assets.insert(
                format!("assets/user/character/{id}/content.json"),
                serde_json::to_vec(&json!({"id":id, "type":"character", "name":"林灯"})).unwrap(),
            );
            assert_eq!(
                character_display_name(&project, &format!("user:{id}")),
                "林灯"
            );
        }
        let original_assets = project.assets.clone();
        assert_eq!(
            character_display_name(&project, "player"),
            crate::i18n::term("characters", "player", "赵活")
        );
        for unknown in ["future_character", "user:future.actor"] {
            assert_eq!(character_display_name(&project, unknown), unknown);
        }
        assert_eq!(project.assets, original_assets);
    }
    #[test]
    fn user_image_and_character_follow_files_main_contract() {
        let mut project = Project::new();
        let image_meta = include_bytes!(
            "../../../samples/showcase3/assets/user/image/showcase.courier_station/content.json"
        );
        project.assets.insert(
            "assets/user/image/showcase.courier_station/content.json".into(),
            image_meta.to_vec(),
        );
        project.assets.insert(
            "assets/user/image/showcase.courier_station/courier_station.png".into(),
            vec![1, 2, 3],
        );
        let character_meta = include_bytes!(
            "../../../samples/showcase3/assets/user/character/showcase.lin_deng/content.json"
        );
        project.assets.insert(
            "assets/user/character/showcase.lin_deng/content.json".into(),
            character_meta.to_vec(),
        );
        project.assets.insert(
            "assets/user/character/showcase.lin_deng/normal.png".into(),
            vec![4, 5],
        );
        project.assets.insert(
            "assets/user/character/showcase.lin_deng/happy.png".into(),
            vec![6, 7],
        );
        let preview = Preview::new(Path::new("/not-a-repository"));
        assert_eq!(
            preview
                .asset_bytes(&project, "user:showcase.courier_station", false, "")
                .unwrap(),
            vec![1, 2, 3]
        );
        assert_eq!(
            preview
                .asset_bytes(&project, "user:showcase.lin_deng", true, "happy")
                .unwrap(),
            vec![6, 7]
        );
        assert_eq!(
            preview
                .asset_bytes(&project, "user:showcase.lin_deng", true, "missing")
                .unwrap(),
            vec![4, 5]
        );
        assert!(preview.mapping["characters"].is_object());
    }
    #[test]
    fn legacy_dice_keeps_all_three_outcome_edges() {
        let story = json!({"nodes":[{"id":"d","type":"dice","options":[{"goto_大成功":"a","goto_成功":"b","goto_失败":"c"}]}]});
        let targets: std::collections::BTreeSet<_> =
            edges(&story).into_iter().map(|(_, to, _)| to).collect();
        assert_eq!(
            targets,
            std::collections::BTreeSet::from(["a".into(), "b".into(), "c".into()])
        );
    }
}

#[cfg(test)]
mod card_tests {
    use super::*;
    #[test]
    fn ending_uses_description_and_project_image() {
        let p = Project::new();
        let c=card_data(&p,&json!({"type":"goto_scene","scene":"End","title":"终章","desc":"真正结局正文","text":"错误字段","image":"assets/end.png"})).unwrap();
        assert_eq!(c.body, "真正结局正文");
        assert_eq!(c.image, "assets/end.png");
    }
    #[test]
    fn character_intro_uses_own_metadata_and_embedded_official_text() {
        let mut p = Project::new();
        p.assets.insert("assets/characters/demo.hero/content.json".into(),serde_json::to_vec(&json!({"id":"demo.hero","name":"角色名","title":"默认称号","intro":{"name":"介绍名","title":"介绍称号","text":"自定义正文","image":"intro.png"}})).unwrap());
        let c = card_data(
            &p,
            &json!({"type":"intro","intro_source":"character","character":"user:demo.hero"}),
        )
        .unwrap();
        assert_eq!(
            (c.title.as_str(), c.name.as_str(), c.body.as_str()),
            ("介绍称号", "介绍名", "自定义正文")
        );
        assert_eq!(c.image, "assets/characters/demo.hero/intro.png");
        let data = lom_core::validate::editor_data();
        if let Some(official) = data["characters"]
            .as_array()
            .unwrap()
            .iter()
            .find(|v| v["intro"].as_str().is_some_and(|s| !s.is_empty()))
        {
            let c = card_data(
                &p,
                &json!({"type":"intro","intro_source":"official","character":official["id"]}),
            )
            .unwrap();
            assert_eq!(c.body, official["intro"].as_str().unwrap());
        }
    }
}

#[cfg(test)]
mod prelude_tests {
    use super::*;
    #[test]
    fn playtest_prelude_restores_only_visual_state_before_target_and_avoids_id_collisions() {
        let mut story = json!({"id":"main","start":"scene","nodes":[{"id":"scene","type":"scene","view":"black"},{"id":"zz_playtest_0","type":"show","character":"player","position":"L","portrait":"normal","facing":"right","appearance":"beautified"},{"id":"target","type":"hide","character":"player"},{"id":"end","type":"end"}]});
        let nodes = build_playtest_prelude(&story, "target");
        assert_eq!(nodes.len(), 2);
        assert_ne!(nodes[0]["id"], "zz_playtest_0");
        assert_eq!(nodes[1]["character"], "player");
        assert_eq!(nodes[1]["appearance"], "beautified");
        assert_eq!(nodes[1]["goto"], "target");
        story["start"] = nodes[0]["id"].clone();
        story["nodes"].as_array_mut().unwrap().extend(nodes);
        lom_core::validate::validate_story(&story).unwrap();
        assert!(build_playtest_prelude(&story, "scene").is_empty());
    }
}
