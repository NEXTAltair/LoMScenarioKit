// Copyright (C) 2026 NEXTAltair
// GPL-3.0-only with the additional permission in the repository LICENSE-GAME-EXCEPTION.txt.
//! Addon authoring projects keep design material in assets/ without loading it.
use lom_core::{
    project::Project, project_files::save_project, review::Actor, scenario_addon, workspace_store,
};
use serde_json::json;
use std::{fs, path::Path};

const MIB: u64 = 1024 * 1024;

/// A sparse file: large for the size limits without filling the disk.
fn large(path: &Path, size: u64) {
    fs::create_dir_all(path.parent().unwrap()).unwrap();
    fs::File::create(path).unwrap().set_len(size).unwrap();
}

fn addon(root: &Path) {
    scenario_addon::new_project("素材").save_to(root).unwrap();
    // Over 32 MiB each, over 128 MiB together.
    for index in 0..5 {
        large(&root.join(format!("assets/video/{index}.mp4")), 33 * MIB);
    }
    fs::write(root.join("assets/memo.txt"), b"design memo").unwrap();
}

#[test]
fn unreferenced_material_is_neither_loaded_nor_exported() {
    let directory = tempfile::tempdir().unwrap();
    let root = directory.path().join("project");
    addon(&root);
    let project = Project::open(&root).unwrap();
    assert!(project.assets.is_empty());
    let files = scenario_addon::output(&project).unwrap();
    assert!(files.keys().all(|name| !name.starts_with("assets/")));
}

#[test]
fn editing_and_saving_leaves_unreferenced_material_untouched() {
    let directory = tempfile::tempdir().unwrap();
    let root = directory.path().join("project");
    addon(&root);
    let mut project = Project::open(&root).unwrap();
    let revision = workspace_store::revision(&project).unwrap();
    project.stories.get_mut("main").unwrap()["nodes"][0]["text"] = json!("編集後");
    let saved = project.clone();
    workspace_store::save(
        &mut project,
        &root,
        Some(&revision),
        Actor::Human,
        "tester",
        "",
    )
    .unwrap();
    save_project(
        &mut project,
        &root,
        &saved.assets,
        &saved.stories,
        &saved.paths,
    )
    .unwrap();
    assert_eq!(
        fs::read(root.join("assets/memo.txt")).unwrap(),
        b"design memo"
    );
    for index in 0..5 {
        let path = root.join(format!("assets/video/{index}.mp4"));
        assert_eq!(fs::metadata(path).unwrap().len(), 33 * MIB);
    }
}

#[test]
fn saving_refuses_to_overwrite_material_that_was_not_loaded() {
    let directory = tempfile::tempdir().unwrap();
    let root = directory.path().join("project");
    addon(&root);
    let mut project = Project::open(&root).unwrap();
    project
        .assets
        .insert("assets/memo.txt".into(), b"replacement".to_vec());
    let error = project.save_to(&root).unwrap_err().to_string();
    assert!(error.contains("assets/memo.txt"), "{error}");
    assert_eq!(
        fs::read(root.join("assets/memo.txt")).unwrap(),
        b"design memo"
    );
}

#[test]
fn referenced_host_material_is_loaded_and_still_refused() {
    let directory = tempfile::tempdir().unwrap();
    let root = directory.path().join("project");
    let mut project = scenario_addon::new_project("素材");
    project.stories.get_mut("main").unwrap()["nodes"][0]["character"] = json!("user:my.hero");
    project.save_to(&root).unwrap();
    let content = root.join("assets/user/character/my.hero");
    fs::create_dir_all(&content).unwrap();
    fs::write(content.join("content.json"), b"{}").unwrap();
    fs::write(root.join("assets/memo.txt"), b"design memo").unwrap();
    let project = Project::open(&root).unwrap();
    assert_eq!(
        project.assets.keys().collect::<Vec<_>>(),
        ["assets/user/character/my.hero/content.json"]
    );
    let error = scenario_addon::output(&project).unwrap_err().to_string();
    assert!(error.contains("Host形式の assets/"), "{error}");
}

#[test]
fn host_projects_keep_the_asset_limits() {
    let directory = tempfile::tempdir().unwrap();
    let root = directory.path().join("project");
    Project::new().save_to(&root).unwrap();
    large(&root.join("assets/video.mp4"), 33 * MIB);
    let error = Project::open(&root).unwrap_err().to_string();
    assert!(error.contains("32 MiB"), "{error}");
}

#[test]
fn character_files_round_trip_and_reach_the_export() {
    let directory = tempfile::tempdir().unwrap();
    let root = directory.path().join("project");
    let mut project = scenario_addon::new_project("キャラ");
    let text = "# key,text\nCharacter/hero,\"名前, 続き\"\n"
        .as_bytes()
        .to_vec();
    project
        .addon_files
        .insert("text.ja.csv".into(), text.clone());
    project
        .addon_files
        .insert("characters/hero/avatar.png".into(), b"picture".to_vec());
    project.save_to(&root).unwrap();
    let opened = Project::open(&root).unwrap();
    assert_eq!(opened.addon_files, project.addon_files);
    assert_eq!(
        scenario_addon::text(&opened, "Character/hero").as_deref(),
        Some("名前, 続き")
    );
    let files = scenario_addon::output(&opened).unwrap();
    assert_eq!(files["text.ja.csv"], text);
    assert_eq!(files["characters/hero/avatar.png"], b"picture");

    // Save-as copies them; a changed picture changes the revision.
    let mut copy = opened.clone();
    let other = directory.path().join("copy");
    copy.source = None;
    copy.save_to(&other).unwrap();
    assert_eq!(
        Project::open(&other).unwrap().addon_files,
        project.addon_files
    );
    let before = workspace_store::revision(&opened).unwrap();
    fs::write(root.join("characters/hero/avatar.png"), b"redrawn").unwrap();
    let after = workspace_store::revision(&Project::open(&root).unwrap()).unwrap();
    assert_ne!(before, after);

    // A package cannot hold them, so nothing is silently dropped.
    assert!(opened.export(&directory.path().join("a.lommod")).is_err());
}

#[test]
fn character_files_outside_the_layout_or_over_the_limit_are_refused() {
    let directory = tempfile::tempdir().unwrap();
    let root = directory.path().join("project");
    let mut project = scenario_addon::new_project("キャラ");
    project
        .addon_files
        .insert("characters/../escape.png".into(), b"x".to_vec());
    assert!(project.save_to(&root).is_err());
    project.addon_files.clear();
    project.save_to(&root).unwrap();
    large(&root.join("characters/hero/avatar.png"), 33 * MIB);
    let error = Project::open(&root).unwrap_err().to_string();
    assert!(error.contains("32 MiB"), "{error}");
}

fn cg_story(nodes: serde_json::Value) -> serde_json::Value {
    let mut nodes = nodes.as_array().unwrap().clone();
    nodes.push(json!({"id":"end","type":"end"}));
    for (index, node) in nodes.iter_mut().enumerate() {
        if node.get("id").is_none() {
            node["id"] = json!(format!("n{index}"));
        }
    }
    json!({"id":"main","title":"挿絵","schema":2,"start":nodes[0]["id"],"nodes":nodes})
}

#[test]
fn pictures_are_shown_and_hidden_with_the_official_calls() {
    let lua = scenario_addon::compile_story(&cg_story(json!([
        {"type":"cg","action":"show","kind":"picture","key":"own_picture"},
        {"type":"cg","action":"hide","kind":"picture"},
        {"type":"cg","action":"show","kind":"item","key":"moneybag_001"},
        {"type":"cg","action":"hide","kind":"item"},
        {"type":"cg","action":"show","kind":"big","key":"own_big","color":1},
        {"type":"cg","action":"hide","kind":"big"},
        {"type":"cg","action":"show","kind":"big","key":"own_big"},
    ])))
    .unwrap();
    for call in [
        "runwait(mainui.ShowPicture(\"own_picture\"))",
        "runwait(mainui.HidePicture())",
        "runwait(mainui.ShowItemPicture(\"moneybag_001\"))",
        "runwait(mainui.HideItemPicture())",
        "runwait(mainui.ShowBigPicture(\"own_big\", 1))",
        "runwait(mainui.HideBigPicture())",
        "runwait(mainui.ShowBigPicture(\"own_big\", 0))",
    ] {
        assert!(lua.contains(call), "{call}\n{lua}");
    }
}

#[test]
fn unpaired_hides_and_unsupported_pictures_are_refused() {
    let refused = |nodes: serde_json::Value| {
        format!(
            "{:#}",
            scenario_addon::compile_story(&cg_story(nodes)).unwrap_err()
        )
    };
    for kind in ["picture", "item", "big"] {
        refused(json!([{"type":"cg","action":"hide","kind":kind}]));
    }
    // A show of another kind does not pair with the hide.
    refused(json!([
        {"type":"cg","action":"show","kind":"item","key":"tea_101"},
        {"type":"cg","action":"hide","kind":"picture"},
    ]));
    for kind in ["map", "family", "title"] {
        let error = refused(json!([
            {"type":"cg","action":"show","kind":kind,"key":"a","key2":"b","n1":1,"n2":1},
        ]));
        assert!(error.contains("LoMScenarioAddon"), "{error}");
    }
    for key in ["", "user:my.picture"] {
        refused(json!([{"type":"cg","action":"show","kind":"picture","key":key}]));
    }
}

#[test]
fn pictures_round_trip_and_reach_the_export() {
    let directory = tempfile::tempdir().unwrap();
    let root = directory.path().join("project");
    let mut project = scenario_addon::new_project("挿絵");
    project
        .addon_files
        .insert("pictures/own.png".into(), b"picture".to_vec());
    project.save_to(&root).unwrap();
    let opened = Project::open(&root).unwrap();
    assert_eq!(opened.addon_files, project.addon_files);

    let mut copy = opened.clone();
    let other = directory.path().join("copy");
    copy.source = None;
    copy.save_to(&other).unwrap();
    assert_eq!(
        Project::open(&other).unwrap().addon_files,
        project.addon_files
    );
    let exported = directory.path().join("exported");
    scenario_addon::export(&opened, &exported).unwrap();
    assert_eq!(
        fs::read(exported.join("pictures/own.png")).unwrap(),
        b"picture"
    );

    let before = workspace_store::revision(&opened).unwrap();
    fs::write(root.join("pictures/own.png"), b"redrawn").unwrap();
    let after = workspace_store::revision(&Project::open(&root).unwrap()).unwrap();
    assert_ne!(before, after);
    assert!(opened.export(&directory.path().join("a.lommod")).is_err());

    large(&root.join("pictures/own.png"), 33 * MIB);
    let error = Project::open(&root).unwrap_err().to_string();
    assert!(error.contains("32 MiB"), "{error}");
}
