-- Copyright (C) 2026 NEXTAltair
-- Code: GPL-3.0-only with the project game-linking exception. See scenario/LICENSE.
-- 複数のシナリオで使い回す関数。使う側の先頭に「--@include lsa_common」と書くと、その行がこのファイルの中身に置き換わる。

-- 地の文にする
local function lsa_narrate()
	setsaydialog(saydialogs.narrative)
	setcharacter(narrative)
end

-- 立ち絵の表情を変えて、そのキャラの台詞にする
local function lsa_talk(id, mood)
	characters.LoadCharacterPortrait(id, mood)
	stage.showPortrait(characters.Get(id), characters.GetPortrait(id, mood))
	setsaydialog(saydialogs.character)
	characters.Focus(id)
	setcharacter(characters.Get(id), characters.GetPortrait(id, mood))
end
