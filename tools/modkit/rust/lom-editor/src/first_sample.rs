// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the repository game-linking exception.
//! An embedded, editable example also works in portable editor builds.
use anyhow::Result;
use lom_core::project::Project;
use serde_json::{json, Value};
use std::{collections::BTreeMap, path::Path};

fn project() -> Result<Project> {
    let mut project = Project::new();
    project.manifest =
        serde_json::from_str(include_str!("../../../samples/first-scene/manifest.json"))?;
    let story: Value = serde_json::from_str(include_str!(
        "../../../samples/first-scene/story/lsa_first_scene_main.json"
    ))?;
    project.stories = BTreeMap::from([("lsa_first_scene_main".into(), story)]);
    project.paths.clear();
    Ok(project)
}

macro_rules! yueying {
    ($file:literal) => {
        include_bytes!(concat!("../../../samples/yueying-first-meeting/", $file)).as_slice()
    };
}

/// A chapter with a character of its own: nine portraits, cards and branches.
fn character_project() -> Result<Project> {
    let mut project = Project::new();
    project.manifest = serde_json::from_slice(yueying!("manifest.json"))?;
    let story: Value = serde_json::from_slice(yueying!("story/ac_c_soc_01.json"))?;
    project.stories = BTreeMap::from([("ac_c_soc_01".into(), story)]);
    project.paths.clear();
    macro_rules! files {
        ($($name:literal),*) => {
            BTreeMap::from([$(($name.to_owned(), yueying!($name).to_vec())),*])
        };
    }
    project.addon_files = files![
        "text.ja.csv",
        "characters/ac_yueying/avatar.png",
        "characters/ac_yueying/head.png",
        "characters/ac_yueying/icon.png",
        "characters/ac_yueying/portraits/angry1.png",
        "characters/ac_yueying/portraits/laugh1.png",
        "characters/ac_yueying/portraits/laugh2.png",
        "characters/ac_yueying/portraits/nervous1.png",
        "characters/ac_yueying/portraits/quiet.png",
        "characters/ac_yueying/portraits/serious.png",
        "characters/ac_yueying/portraits/shock.png",
        "characters/ac_yueying/portraits/smile.png"
    ];
    Ok(project)
}

pub fn create(parent: &Path) -> Result<Project> {
    publish(
        parent,
        "first-scene-",
        project()?,
        &[
            (
                "README.md",
                include_str!("../../../samples/first-scene/README.md"),
            ),
            (
                "outline/guide.md",
                include_str!("../../../samples/first-scene/outline/guide.md"),
            ),
            (
                "LICENSE",
                include_str!("../../../samples/first-scene/LICENSE"),
            ),
        ],
    )
}

pub fn create_character(parent: &Path) -> Result<Project> {
    publish(
        parent,
        "yueying-",
        character_project()?,
        &[
            (
                "README.md",
                include_str!("../../../samples/yueying-first-meeting/README.md"),
            ),
            (
                "LICENSE",
                include_str!("../../../samples/yueying-first-meeting/LICENSE"),
            ),
        ],
    )
}

fn publish(
    parent: &Path,
    prefix: &str,
    mut project: Project,
    documents: &[(&str, &str)],
) -> Result<Project> {
    std::fs::create_dir_all(parent)?;
    // Publish only a complete copy. A failed save removes this private directory
    // and the caller keeps the currently open project.
    let directory = tempfile::Builder::new().prefix(prefix).tempdir_in(parent)?;
    let id = directory
        .path()
        .file_name()
        .unwrap()
        .to_string_lossy()
        .to_ascii_lowercase()
        .replace('-', "_");
    project.manifest["id"] = json!(id);
    project.manifest["_editor"]["scenario_addon"]["id"] = json!(id);
    project.manifest["_editor"]["scenario_addon"]["events"][0]["id"] = json!(format!("{id}_meet"));
    project.save_to(directory.path())?;
    for (name, text) in documents {
        let path = directory.path().join(name);
        std::fs::create_dir_all(path.parent().unwrap())?;
        std::fs::write(path, text)?;
    }
    let _ = directory.keep();
    Ok(project)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn sample_exports_both_routes_and_uses_available_official_assets() {
        let sample = project().unwrap();
        let root = Path::new(env!("CARGO_MANIFEST_DIR")).join("../../samples/first-scene");
        let source = Project::open(&root).unwrap();
        assert_eq!(sample.manifest, source.manifest);
        assert_eq!(sample.stories, source.stories);
        let story = &sample.stories["lsa_first_scene_main"];
        lom_core::validate::validate_story(story).unwrap();
        assert!(lom_core::release::find_stage_issues(story).is_empty());
        let files = lom_core::scenario_addon::output(&sample).unwrap();
        let lua = String::from_utf8(files["story/lsa_first_scene_main.lua"].clone()).unwrap();
        assert!(lua.contains("PlayMusic"));
        assert!(lua.contains("FadeOutMusic"));
        for target in ["rest_reply", "train_reply"] {
            assert!(crate::preview::route(story, target).is_some());
            let mut cursor = target.to_owned();
            let nodes = story["nodes"].as_array().unwrap();
            let mut seen = std::collections::BTreeSet::new();
            while cursor != "end" {
                assert!(seen.insert(cursor.clone()), "sample route loops");
                let index = nodes.iter().position(|n| n["id"] == cursor).unwrap();
                let next = lom_core::analysis::successors(story, index);
                assert_eq!(next.len(), 1);
                cursor = next[0].clone();
            }
        }
        let catalog = crate::forms::Catalog::new();
        let positions: Value =
            serde_json::from_str(include_str!("../../../data/stage_positions.json")).unwrap();
        for node in story["nodes"].as_array().unwrap() {
            if let Some(position) = node["position"].as_str() {
                assert!(
                    positions["positions"].get(position).is_some(),
                    "unknown stage position: {position}"
                );
            }
            if let Some(character) = node["character"].as_str() {
                if let Some(portrait) = node["portrait"].as_str() {
                    assert!(
                        catalog
                            .options("portrait", node, &[], &[])
                            .iter()
                            .any(|(id, _)| id == portrait),
                        "{character}/{portrait}"
                    );
                }
            }
        }
    }

    #[test]
    fn sample_copies_have_distinct_save_locations_and_keep_the_guide_and_license() {
        let root = tempfile::tempdir().unwrap();
        let mut first = create(root.path()).unwrap();
        let second = create(root.path()).unwrap();
        assert_ne!(first.source, second.source);
        assert_ne!(first.manifest["id"], second.manifest["id"]);
        let path = first.source.clone().unwrap();
        assert!(path.join("outline/guide.md").is_file());
        assert!(path.join("LICENSE").is_file());
        assert_eq!(Project::open(&path).unwrap().stories, first.stories);
        first.stories.get_mut("lsa_first_scene_main").unwrap()["nodes"][4]["text"] =
            json!("自分の台詞");
        first.save_to(&path).unwrap();
        assert_eq!(
            Project::open(&path).unwrap().stories["lsa_first_scene_main"]["nodes"][4]["text"],
            "自分の台詞"
        );
        assert_ne!(
            second.stories["lsa_first_scene_main"]["nodes"][4]["text"],
            "自分の台詞"
        );
        assert_ne!(
            project().unwrap().stories["lsa_first_scene_main"]["nodes"][4]["text"],
            "自分の台詞"
        );
        assert!(lom_core::scenario_addon::output(&first).is_ok());
        let blocked = root.path().join("file");
        std::fs::write(&blocked, "keep").unwrap();
        assert!(create(&blocked).is_err());
        assert_eq!(std::fs::read_to_string(&blocked).unwrap(), "keep");
    }

    #[test]
    fn character_sample_matches_the_folder_and_shows_nine_distinct_expressions() {
        let root =
            Path::new(env!("CARGO_MANIFEST_DIR")).join("../../samples/yueying-first-meeting");
        let source = Project::open(&root).unwrap();
        let sample = character_project().unwrap();
        assert_eq!(sample.manifest, source.manifest);
        assert_eq!(sample.stories, source.stories);
        assert_eq!(sample.addon_files, source.addon_files);
        let story = &sample.stories["ac_c_soc_01"];
        assert_eq!(story["nodes"].as_array().unwrap().len(), 169);
        lom_core::validate::validate_story(story).unwrap();

        let directory = tempfile::tempdir().unwrap();
        let copy = create_character(directory.path()).unwrap();
        let reopened = Project::open(copy.source.as_deref().unwrap()).unwrap();
        assert_eq!(reopened.addon_files, sample.addon_files);

        let preview = crate::preview::Preview::new(&root);
        let mut catalog = crate::forms::Catalog::new();
        catalog.set_addon_characters(&reopened);
        let node = json!({"type":"say","character":"ac_yueying","portrait":"normal"});
        let offered = catalog.options("portrait", &node, &[], &[]);
        let expressions = [
            "normal", "smile", "laugh1", "laugh2", "angry1", "serious", "shock", "nervous1",
            "quiet",
        ];
        let images: std::collections::BTreeSet<_> = expressions
            .iter()
            .map(|portrait| {
                assert!(offered.iter().any(|(id, _)| id == portrait), "{portrait}");
                let bytes = preview
                    .character_image(&reopened, "ac_yueying", portrait)
                    .unwrap();
                image::load_from_memory(&bytes)
                    .unwrap()
                    .into_rgba8()
                    .into_raw()
            })
            .collect();
        assert_eq!(images.len(), expressions.len());
        for portrait in story["nodes"]
            .as_array()
            .unwrap()
            .iter()
            .filter(|node| node["character"] == "ac_yueying")
            .filter_map(|node| node["portrait"].as_str())
        {
            assert!(expressions.contains(&portrait), "{portrait}");
        }

        let tracks: std::collections::BTreeSet<_> = story["nodes"]
            .as_array()
            .unwrap()
            .iter()
            .filter_map(|node| crate::preview::music_cue(story, node["id"].as_str()?))
            .map(|cue| cue.name)
            .collect();
        assert_eq!(
            tracks.into_iter().collect::<Vec<_>>(),
            ["危險_001", "普通_001", "普通_002"]
        );

        let files = lom_core::scenario_addon::output(&reopened).unwrap();
        for (name, bytes) in &sample.addon_files {
            assert_eq!(&files[name], bytes, "{name}");
        }
    }
}
