-- Copyright (C) 2026 NEXTAltair
-- Code: GPL-3.0-only with the project game-linking exception. See scenario/LICENSE.
-- 公式シナリオ food_menu_001 (食堂の品書き) に選択肢を 1 つ足す (scenario.json の patches.lsa_tea_option)。
-- 差し込む場所は、公式の「local choice_talk = choose(talk)」の直前。公式の変数 talk をそのまま使える。
-- 何番目に足したかを talk.lsa_tea に覚えておき、もう 1 つの差し込み (lsa_tea_choice) で使う。
talk.lsa_tea = #talk + 1
talk[talk.lsa_tea] = lsa.misc("lsa_tea") > 0 and "default+客人の茶をいれる+0+0" or "~x"
