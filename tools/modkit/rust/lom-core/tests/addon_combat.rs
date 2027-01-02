//! LoMScenarioAddon fights: authoring fields, generated Lua and refusals.
use lom_core::{project::Project, scenario_addon, workspace_store};
use serde_json::{json, Value};

fn project() -> Project {
    let mut p = scenario_addon::new_project("決闘");
    p.manifest["_editor"]["scenario_addon"]["duels"] = json!([{"id":"spar","template":"3001_01"}]);
    p.stories.get_mut("main").unwrap()["nodes"] = json!([
        {"id":"say1","type":"say","mode":"narrative","text":"勝負だ"},
        {"id":"fight","type":"combat","duel":"spar","return_story":"after"}
    ]);
    let mut after = p.stories["main"].clone();
    after["id"] = json!("after");
    after["start"] = json!("result");
    after["nodes"] = json!([
        {"id":"result","type":"branch","source":"flag_value","flag":"spar_won",
         "cases":[{"op":"==","value":1,"goto":"won"},{"op":"==","value":0,"goto":"lost"}]},
        {"id":"won","type":"end"},
        {"id":"lost","type":"end"}
    ]);
    p.stories.insert("after".into(), after);
    p
}
fn lua(p: &Project) -> String {
    String::from_utf8(scenario_addon::output(p).unwrap()["story/main.lua"].clone()).unwrap()
}
fn fight(p: &mut Project) -> &mut Value {
    &mut p.stories.get_mut("main").unwrap()["nodes"][1]
}

#[test]
fn a_duel_names_the_return_chapter_before_it_changes_the_scene() {
    let p = project();
    for story in p.stories.values() {
        assert_eq!(
            lom_core::validate::validate_story(story).unwrap(),
            Vec::<String>::new()
        );
    }
    let lua = lua(&p);
    assert!(
        lua.contains("luamanager.SetCurrentStoryScript(\"after\")\nluamanager.ChangeScene(\"Combat\", \"spar\", \"Story\")\nreturn nil\nend"),
        "{lua}"
    );
    let files = scenario_addon::output(&p).unwrap();
    let config: Value = serde_json::from_slice(&files["scenario.json"]).unwrap();
    assert_eq!(config["duels"][0]["id"], "spar");
}

#[test]
fn a_group_battle_covers_the_screen_first() {
    let mut p = project();
    fight(&mut p)["mode"] = json!("Battle");
    fight(&mut p)["duel"] = json!("5003_01");
    assert!(lua(&p).contains(
        "runwait(transitionblack.TransitionIn(\"lr\"))\nluamanager.ChangeScene(\"Battle\", \"5003_01\", \"Story\")"
    ));
}

#[test]
fn a_missing_return_chapter_or_an_unknown_mode_fails_the_check() {
    let mut p = project();
    fight(&mut p)["return_story"] = json!("nowhere");
    let error = format!("{:#}", scenario_addon::output(&p).unwrap_err());
    assert!(error.contains("nowhere"), "{error}");
    let mut p = project();
    fight(&mut p)["mode"] = json!("Free");
    assert!(scenario_addon::output(&p).is_err());
}

#[test]
fn the_return_chapter_leaves_every_node_reachable() {
    let chart = workspace_store::chart(&project(), "main").unwrap();
    for node in chart["nodes"].as_array().unwrap() {
        assert_eq!(node["reachable"], true, "{node}");
    }
}

#[test]
fn addon_fights_are_not_written_for_the_host_format() {
    let p = project();
    let error = lom_core::codegen::compile_story(&p.stories["main"], Some(&p.manifest), None, None)
        .unwrap_err();
    assert!(
        format!("{error:#}").contains("LoMScenarioAddon"),
        "{error:#}"
    );
}

#[test]
fn a_saved_project_can_be_opened_and_checked_again() {
    let temp = tempfile::tempdir().unwrap();
    let folder = temp.path().join("project");
    let mut p = project();
    workspace_store::save(
        &mut p,
        &folder,
        None,
        lom_core::review::Actor::Agent,
        "test",
        "save",
    )
    .unwrap();
    let (loaded, _) = workspace_store::read(&folder).unwrap();
    assert_eq!(loaded.stories["main"]["nodes"], p.stories["main"]["nodes"]);
    scenario_addon::output(&loaded).unwrap();
}
