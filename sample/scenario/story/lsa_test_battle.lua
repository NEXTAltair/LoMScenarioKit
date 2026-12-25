-- Copyright (C) 2026 NEXTAltair
-- Code: GPL-3.0-only with the project game-linking exception.
-- Dialogue/narrative: CC BY-NC-SA 4.0. See scenario/LICENSE.
-- 集団戦の技能の見本 (scenario.json の battle_skills)。訪問のメニュー (lsa_test_visit) の「集団戦で技を試す」から来る。
-- 戦う場所と敵は本編のもの (茶館の前のけんか)。始め方も本編のシナリオと同じ。
--@include lsa_common

runwait(flowcharts.LoadView("lsa_camp"))
getvar(flowcharts.view, "ViewName").value = "lsa_camp"
runblock(flowcharts.view, "view")

lsa_narrate()
say("茶館の前で、けんかが始まったらしい。覚えた技を試すにはちょうどいい。")

-- 集団戦の前に、選んである技能を空にして、条件 (when) が成り立つ技能だけを選び直す。
-- 「居合の一閃」は、「旅人の小太刀」をレベル 3 まで鍛えてあれば、ここで選ばれる
luamanager.ResetBattleSkill()
-- when の無い技能は、こうして覚えさせる。空いている枠に入り、準備の画面でも選べるようになる
luamanager.SetPlayerBattleSkill("lsa_skill_shadow", 1)

-- 終わったら lsa_test_battle_after へ戻る
luamanager.SetCurrentStoryScript("lsa_test_battle_after")
runwait(transitionblack.TransitionIn("lr"))
luamanager.ChangeScene("Battle", "5003_01", "Story")
