//! LoMScenarioAddon dice rolls: authoring fields, generated files and refusals.
use lom_core::{project::Project, scenario_addon, workspace_store};
use serde_json::{json, Value};

fn project() -> Project {
    let mut p = scenario_addon::new_project("サイコロ");
    let config = &mut p.manifest["_editor"]["scenario_addon"];
    config["flags"] = json!(["my_luck"]);
    config["dice"] =
        json!([{"id":"my_roll","adds":[{"flag":"my_luck"}],"results":[">=80",">=40","<40"]}]);
    p.stories.get_mut("main").unwrap()["nodes"] = json!([
        {"id":"say1","type":"say","mode":"narrative","text":"振る"},
        {"id":"roll","type":"dice","dice":"my_roll","header":"運試し, \"一回\"","results":[
            {"text":"大成功","goto":"great"},{"text":"成功","goto":"ok"},{"text":"失敗","goto":"bad"}]},
        {"id":"great","type":"end"},
        {"id":"ok","type":"end"},
        {"id":"bad","type":"end"}
    ]);
    p
}
fn file(p: &Project, name: &str) -> String {
    String::from_utf8(scenario_addon::output(p).unwrap()[name].clone()).unwrap()
}
fn error(p: &Project) -> String {
    format!("{:#}", scenario_addon::output(p).unwrap_err())
}
fn roll(p: &mut Project) -> &mut Value {
    &mut p.stories.get_mut("main").unwrap()["nodes"][1]
}

#[test]
fn dice_exports_the_call_every_branch_the_definition_and_the_screen_texts() {
    let p = project();
    lom_core::validate::validate_story(&p.stories["main"]).unwrap();
    let lua = file(&p, "story/main.lua");
    for expected in [
        "local result = lsa.dice(\"my_roll\", { \"大成功\", \"成功\", \"失敗\" })",
        "if result == 1 then return \"great\" end",
        "if result == 2 then return \"ok\" end",
        "if result == 3 then return \"bad\" end",
    ] {
        assert!(lua.contains(expected), "{expected}\n{lua}");
    }
    let config: Value = serde_json::from_str(&file(&p, "scenario.json")).unwrap();
    assert_eq!(config["dice"][0]["id"], "my_roll");
    let text = file(&p, "text.ja.csv");
    assert!(
        text.contains("DiceHeader/my_roll,\"運試し, \"\"一回\"\"\"\n"),
        "{text}"
    );
    assert!(text.contains("Flag/Name/my_luck,my_luck\n"), "{text}");
}

#[test]
fn the_authors_text_rows_are_kept_and_win_over_generated_ones() {
    let mut p = project();
    let own = "# key,text\nDiceHeader/my_roll,自分の見出し\nStory/大成功,でかした";
    p.addon_files
        .insert("text.ja.csv".into(), own.as_bytes().to_vec());
    assert_eq!(
        file(&p, "text.ja.csv"),
        format!("{own}\nFlag/Name/my_luck,my_luck\n")
    );
}

#[test]
fn every_result_is_reachable_in_the_chart() {
    let chart = workspace_store::chart(&project(), "main").unwrap();
    for node in chart["nodes"].as_array().unwrap() {
        assert_eq!(node["reachable"], true, "{node}");
    }
}

#[test]
fn dice_which_do_not_match_their_definition_are_refused() {
    let mut p = project();
    roll(&mut p)["results"].as_array_mut().unwrap().pop();
    assert!(error(&p).contains("結果は 3 個"), "{}", error(&p));
    let mut p = project();
    roll(&mut p)["dice"] = json!("unknown");
    assert!(error(&p).contains("unknown"), "{}", error(&p));
    let mut p = project();
    roll(&mut p)["results"][0]["goto"] = json!("missing");
    assert!(error(&p).contains("missing"), "{}", error(&p));
}

#[test]
fn addon_dice_are_not_written_for_the_host_format() {
    let p = project();
    let error = lom_core::codegen::compile_story(&p.stories["main"], Some(&p.manifest), None, None)
        .unwrap_err();
    assert!(
        format!("{error:#}").contains("LoMScenarioAddon"),
        "{error:#}"
    );
}
