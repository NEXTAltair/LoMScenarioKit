-- Copyright (C) 2026 NEXTAltair
-- Code: GPL-3.0-only with the project game-linking exception.
-- Dialogue/narrative: CC BY-NC-SA 4.0. See scenario/LICENSE.
-- 自動イベント (scenario.json の missions.lsa_test_letter)。
-- 客人と出会った後、2 年目の 1 月上旬を過ぎて自由行動へ移るときに一度だけ起きる。場所をクリックする必要はない。
--@include lsa_common

runwait(flowcharts.LoadView("lsa_camp"))
getvar(flowcharts.view, "ViewName").value = "lsa_camp"
runblock(flowcharts.view, "view")

-- 本編のデータは lsa.<種類>("ID") で読める (種類は条件の値と同じ)。日付は lsa.time()
local year, month = lsa.time()

lsa_narrate()
say("客人から手紙が届いた。")
if lsa.misc("lsa_tea") > 0 then
	say("「茶はもう飲んだか？　湿気ると不味くなるぞ」とだけ書いてある。")
elseif month <= 3 then
	say("「寒いうちに一度顔を出せ」とだけ書いてある。")
else
	say("「たまには顔を出せ」とだけ書いてある。")
end

-- 貴重品 (scenario.json の items)。入手の表示は本編の命令がそのまま使える
statmodifymanager.AddSpecial("lsa_letter", 1)
mainui.DisplayItemMessage("special", "add", "lsa_letter")
wait(1)

runblock(flowcharts.view, "out")
luamanager.ChangeScene("Free", "", "")
