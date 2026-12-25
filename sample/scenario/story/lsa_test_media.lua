-- Copyright (C) 2026 NEXTAltair
-- Code: GPL-3.0-only with the project game-linking exception.
-- Dialogue/narrative: CC BY-NC-SA 4.0. See scenario/LICENSE.
-- 画面と音の見本。訪問のメニュー (lsa_test_visit) の「画面と音の見本を見る」から来る。
--@include lsa_common

runwait(flowcharts.LoadView("lsa_camp"))
getvar(flowcharts.view, "ViewName").value = "lsa_camp"
runblock(flowcharts.view, "view")

-- 圧縮音源の曲 (music/lsa_night.ogg)。書き方は wav のときと同じ。前奏の後は、ogg のタグに書いた範囲だけが繰り返す
luamanager.PlayMusic("lsa_night")

runwait(characters.LoadCharacterAsset("lsa_test"))
stage.show{character=characters.Get("lsa_test"), portrait=characters.GetPortrait("lsa_test", "normal"), fromPosition="R2", toPosition="R2", facing="left", fadeDuration=0.5, useDefaultSettings=false}
wait(0.5)

-- キーで書いた台詞の声は voices/<キー>。台詞を出すと鳴り、次の台詞へ進むと止まる
lsa_talk("lsa_test", "normal")
say(luamanager.GetStoryText("lsa_media_hello"))

-- 本文を直接書いた台詞の声は、直前に lsa.voice で名前を渡す (voices/lsa_media_smile.mp3)
lsa_talk("lsa_test", "smile")
lsa.voice("lsa_media_smile")
say("本文を直接書いた台詞にも、こうして声を付けられるぞ。")

-- 公式キャラに足した表情 (portraits/brother3/lsa_grin.png)。本編の表情と同じ書き方で使う
runwait(characters.LoadCharacterAsset("brother3"))
characters.LoadCharacterPortrait("brother3", "lsa_grin")
stage.show{character=characters.Get("brother3"), portrait=characters.GetPortrait("brother3", "lsa_grin"), fromPosition="L2", toPosition="L2", facing="right", fadeDuration=0.5, useDefaultSettings=false}
wait(0.5)
lsa_narrate()
say("三師兄が、本編には無い顔で笑っている。")
stage.hide{character=characters.Get("brother3"), fadeDuration=0.5, useDefaultSettings=false}
wait(0.5)

-- 動画 (videos/lsa_movie.mp4)。同じ名前の音源 (videos/lsa_movie.ogg) が一緒に鳴る。曲は止めておく
luamanager.StopMusic()
runwait(cgvideopanel.Open("lsa_movie", 0.5))
luamanager.PlayMusic("lsa_night")

-- 地図。scenario.json の map_points に足した宿まで動く
runwait(mainui.ShowMap("Home", "lsa_inn"))
wait(1)
runwait(mainui.HideMap())

-- 次にタイトル画面へ戻ると、主人公の隣に客人が出る (scenario.json の title_screen)
lsa.set_title_partner("lsa_test")
lsa_talk("lsa_test", "smile")
say("見本はこれで終わりだ。タイトル画面に戻ると、俺が隣にいるぞ。")

stage.hide{character=characters.Get("lsa_test"), fadeDuration=0.5, useDefaultSettings=false}
wait(0.5)
runblock(flowcharts.view, "out")
luamanager.ChangeScene("Free", "", "")
