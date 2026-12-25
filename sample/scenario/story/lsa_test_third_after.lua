-- Copyright (C) 2026 NEXTAltair
-- Code: GPL-3.0-only with the project game-linking exception.
-- Dialogue/narrative: CC BY-NC-SA 4.0. See scenario/LICENSE.
-- 決闘 lsa_test_third (公式の敵) の後。引き分けは決闘のイベントが立てるフラグ lsa_test_draw で見分ける。
--@include lsa_common

runwait(flowcharts.LoadView("lsa_camp"))
getvar(flowcharts.view, "ViewName").value = "lsa_camp"
runblock(flowcharts.view, "view")

runwait(characters.LoadCharacterAsset("lsa_test"))
stage.show{character=characters.Get("lsa_test"), portrait=characters.GetPortrait("lsa_test", "normal"), fromPosition="R2", toPosition="R2", facing="left", fadeDuration=0.5, useDefaultSettings=false}
wait(0.5)

if lsa.flag("lsa_test_draw") == 1 then
	lsa_talk("lsa_test", "normal")
	say("五手で決着なし、引き分けだ。")
elseif lsa.flag("lsa_test_third_won") == 1 then
	lsa_talk("lsa_test", "smile")
	say("お見事。五手もいらなかったな。")
else
	lsa_talk("lsa_test", "normal")
	say("惜しかったな。次は分からんぞ。")
end

stage.hide{character=characters.Get("lsa_test"), fadeDuration=0.5, useDefaultSettings=false}
wait(0.5)
runblock(flowcharts.view, "out")
luamanager.ChangeScene("Free", "", "")
