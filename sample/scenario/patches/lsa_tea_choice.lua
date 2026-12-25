-- Copyright (C) 2026 NEXTAltair
-- Code: GPL-3.0-only with the project game-linking exception.
-- Dialogue/narrative: CC BY-NC-SA 4.0. See scenario/LICENSE.
-- 公式シナリオ food_menu_001 で、足した選択肢が選ばれたときの処理 (scenario.json の patches.lsa_tea_choice)。
-- 公式の「if choice_talk == 1 then」の直前に入る。終わると、そのまま公式の続きへ進む。
--@include lsa_common
if choice_talk == talk.lsa_tea then
	stage.hide{character=characters.Get("player"), fadeDuration=1, useDefaultSettings=false}
	wait(1)
	statmodifymanager.RemoveMisc("lsa_tea")
	statmodifymanager.Player("mental", 10, "", 1)
	wait(statmodifymanager.GetDisplayTime("mental"))
	lsa_narrate()
	say("客人にもらった茶葉で茶をいれた。遠い土地の香りがする。")
end
