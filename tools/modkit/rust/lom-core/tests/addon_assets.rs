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
