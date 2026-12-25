-- Copyright (C) 2026 NEXTAltair
-- Code: GPL-3.0-only with the project game-linking exception.
-- Dialogue/narrative: CC BY-NC-SA 4.0. See scenario/LICENSE.
-- 集団戦 (lsa_test_battle) の後。勝敗は本編の分岐 Battle_Result_001 で分かる (1: 勝ち、2: 負け)。
--@include lsa_common

runwait(flowcharts.LoadView("lsa_camp"))
getvar(flowcharts.view, "ViewName").value = "lsa_camp"
runblock(flowcharts.view, "view")

runwait(characters.LoadCharacterAsset("lsa_test"))
stage.show{character=characters.Get("lsa_test"), portrait=characters.GetPortrait("lsa_test", "normal"), fromPosition="R2", toPosition="R2", facing="left", fadeDuration=0.5, useDefaultSettings=false}
wait(0.5)

if checkpointmanager.Switch("Battle_Result_001") == 1 then
	lsa_talk("lsa_test", "smile")
	say("見てたぞ。新しい技、もう自分のものにしたな。")
else
	lsa_talk("lsa_test", "normal")
	say("数で押されたな。技の使いどころを変えてみろ。")
end

stage.hide{character=characters.Get("lsa_test"), fadeDuration=0.5, useDefaultSettings=false}
wait(0.5)
runblock(flowcharts.view, "out")
luamanager.ChangeScene("Free", "", "")
