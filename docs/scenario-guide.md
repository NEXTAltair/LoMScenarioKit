# シナリオ制作ガイド

このガイドでは、ゲームが読み込む `scenario/` の中身を説明します。[エディター](native-editor.md)で作業している場合は、先に「Addonを書き出す」で作ったフォルダを開いてください。制作中の章は JSON、ゲームで再生する章は Lua です。台詞を直すときは制作中の章に戻り、別のフォルダに書き出し直します。

## サンプルの台詞を変えてゲームで読む

1. [ゲーム用サンプル](../sample/scenario/) をフォルダごと作業場所にコピーします。
2. コピーの `story/lsa_test_meet.lua` を開き、最初の `say` を次のように書き換えます。

   ```lua
   say("ここが唐門か。ずいぶん静かだな。")
   ```

3. コピーしたフォルダを `LoMScenarioTool.exe` にドラッグします。エラーが出たら、[検査項目](#作る人向けの道具-lomscenariotool)を確認してください。
4. ゲームを終了し、[入れ替え手順](../README.md#更新シナリオの入れ替え)に従ってコピーを配置します。
5. まだ出会っていないセーブで裏山の「修練」を選びます。抽選を待たずに台詞を確認するには、[確認用のキー操作](#確認用のキー操作)で `lsa_test_meet` を呼び出します。イベントの発生条件は通常のプレイで別途確認してください。

## イベントの始め方を選ぶ

| いつ始めたいか | scenario.json の設定 | 確認すること |
|---|---|---|
| 修練などの行動中 | `events` | 抽選の候補に入っても毎回は発生しません |
| 場所を選んだとき | `visits` | 本編のイベントが始まる場合はそちらが優先されます |
| 特定の日付や条件を満たしたとき | `missions` | 日付と条件を両方確認します |
| 本編の台詞の前後 | `patches` | ゲーム更新後も目印の文字列が残っているか確認します |

たとえばサンプルでは、`scenario.json` の `events` にある `meet` が裏山の抽選と `story/lsa_test_meet.lua` を結び付けています。台詞だけを変える場合は、抽選の設定を変える必要はありません。

<details>
<summary>追加できる機能と制約を一覧で見る</summary>

| 分野 | 対応していること |
|---|---|
| キャラ | 複数キャラの追加、名前・肩書き・紹介カード・列伝、社交パネルへの表示 |
| 会話 | Lua シナリオ、立ち絵・表情差分・左右別の絵、公式キャラへの表情の追加、台詞の声、追加した台詞に付ける印、既読色・既読スキップ |
| 好感度・保存 | 好感度の増減、追加キャラ・フラグのセーブとロード、周回の好感度引き継ぎ |
| イベント・分岐 | 場所イベントの抽選への追加、場所を選んだときのシナリオ差し替え、日付と条件で始まる自動イベント、自前のフラグや好感度・持ち物・日付などによる条件分岐、サイコロ判定 |
| 公式シナリオ | 指定した行の前後への Lua の差し込みと置き換え、途中から自作シナリオへの移動、公式の分岐の結果の変更 |
| 持ち物・記録 | 雑物・貴重品の追加、風雲史の項目の追加 |
| 決闘 | 追加キャラか公式の敵との1対1の決闘、画像・背景・台詞・能力値・行動の重み・天賦の設定、勝敗での分岐、決闘の途中のイベント（ターン数や体力に応じた台詞・効果・体力の増減・決着など） |
| 天賦・秘笈 | 本編を元にした天賦・秘笈の追加、レベルごとの能力値・習得天賦・修練条件の設定、既存の効果部品を組み合わせた新しい決闘効果 |
| 開発・集団戦の技 | 鍛冶場の武器・暗器・罠・防具と、錬丹房の毒・薬の追加、上がる数値・費用・開発の条件の設定、本編を元にした集団戦の技の追加 |
| エンディング | 本編の分岐への独自ルート追加、エンディングカード・列伝・汗青書への記録、死亡エンディング・奪命譜への記録 |
| 画像・動画 | 背景・イベント CG・CG 画面・動画（mp4）の追加、結局CG の一覧への記録、地図への地点の追加 |
| 音声 | 曲・効果音・環境音の追加（WAV・OGG・MP3）、ループ再生、音量設定・フェードへの対応 |
| タイトル画面 | シナリオの名前と版の表示、新しい版の案内、主人公の隣に立つキャラの追加 |
| 翻訳・配布 | 言語別テキストと既定言語へのフォールバック、制作ツールでのシナリオ検査・配布用 zip 作成、公式シナリオの本文と名前の一覧の書き出し (手元の資料用) |

## できないこと・制約

| 項目 | 現在の制約 |
|---|---|
| 集団戦 | 追加キャラを集団戦（Battle）に登場させる機能は未対応 |
| 新しい戦闘動作 | 決闘と集団戦の技・音・動作の部品は本編を流用。決闘では独自画像への差し替えに対応 |
| 主人公の絶招 | 秘笈から新しい絶招を習得させることはできない。天賦の付与には対応 |
| 動画の音 | 動画に入っている音は鳴らない。同じ名前の音声ファイルを並べて置くと一緒に鳴る |
| 場所選択時のシナリオ差し替え | 通常の行動へ進む場合だけ差し替え可能。本編のイベントへ進む場合は差し替えない |
| 公式シナリオへの差し込み | 差し込む場所は公式の行に含まれる文字列で指定する。ゲームの更新でその行が変わると、その差し込みは働かない |

</details>

## パスの読み方

以下のパスは原則として `scenario/` からの相対パスです。`src/`、`sample/`、`tools/` はリポジトリ直下を指します。
`~/.cache/lom-mod-refs/` の TSV は開発時にゲームから書き出した手元の資料です。配布物には含まれず、サンプルの実行にも必要ありません。

## scenario フォルダの書き方

```
scenario/
  scenario.json
  text.ja.csv                     名前・肩書き・紹介文・列伝 (key,text)
  story/<シナリオ名>.lua           公式シナリオと同じ書き方の Lua
  characters/<キャラID>/
    icon.png                      小アイコン 101x100
    head.png                      社交パネルの縦長の顔 66x172
    avatar.png                    立ち絵 (約900x1700)。会話シーンの normal を兼ねる
    portraits/<表情>.png          会話シーンの表情差分 (左向きが基準)
    portraits/right/<表情>.png    左右非対称のデザイン用の右向きの絵 (任意)
  patches/<名前>.lua              公式シナリオの途中に入れる Lua (patches)
  lib/<名前>.lua                  複数のシナリオで使い回す Lua (--@include)
  pictures/<キー>.png             会話中に重ねる挿絵・全画面の絵
  items/<ID>.png                  雑物・貴重品の絵 312x300
  developments/<ID>.png           開発項目の絵 520x520
  battle_skills/<ID>.png          集団戦の技能の絵 66x172
  achievements/<キー>.png         風雲史の絵 256x256
```

曲・背景・CG などのフォルダは、下のそれぞれの節に書いてある。

`story/`・`patches/`・`lib/` の Lua と `text.<言語>.csv` は、シナリオを始めるたびに読み直す。ゲームを起動したまま書き換えて、同じシナリオをもう一度流せば反映される。`scenario.json` と画像・音は起動時に読むので、書き換えたらゲームを起動し直す。

```json
{
  "id": "altair.sample",
  "title": "試作シナリオ",
  "version": "0.1",
  "characters": [
    { "id": "lsa_test",  "affinity": { "default": 5 }, "social_panel": true },
    { "id": "lsa_test2", "affinity": { "default": 0 }, "social_panel": true }
  ],
  "flags": [
    { "id": "lsa_met", "default": 0 }
  ],
  "events": [
    {
      "id": "meet",
      "position": "Back_Free_001",
      "story": "lsa_test_meet",
      "rate": 60,
      "once": true,
      "when": {
        "logic": "AND",
        "items": [
          { "left": { "time": "now" },          "op": ">=", "right": { "time": [1, 4, 1] } },
          { "left": { "flag": "lsa_met" },      "op": "=",  "right": 0 },
          { "left": { "affinity": "brother4" }, "op": ">=", "right": 20 }
        ]
      },
      "boosts": [
        { "when": { "items": [ { "left": { "stat": "mental" }, "op": ">=", "right": 50 } ] }, "rate": 30 }
      ]
    }
  ]
}
```

(サンプルの `sample/scenario/scenario.json` は試験用に `rate` を 10000 にしている)

- キャラ ID は英小文字で始まり、英小文字・数字・`_` のみ。公式キャラの ID (`brother4` など) と同じものは使えない。
- テキストのキー: `Character/<ID>` 名前、`CharacterTitle/<ID>` 肩書き、`CharacterIntro0/<ID>` 紹介カード、`CharacterIntro1〜4/<ID>` 列伝。
- 立ち絵は左向きに描く。右向きの絵が無い表情は、右を向くときにゲームが自動で左右反転する。文字や紋章など反転すると困るものがあるなら `portraits/right/` に右向きの絵を置く。
- 好感度の増減は公式に合わせて ±1〜3 程度 (値は 0〜100、10 ごとに1レベル)。
- 台詞は `say("本文")` と直接書いてよい。読み込み時に `say(luamanager.GetStoryText("LSA_<シナリオ名>_<本文のハッシュ>"))` へ自動で置き換えるので、本編と同じく既読の一覧に載り、既読色・既読スキップが効く。キーは本文から作るので、行を足したり並べ替えたりしても既読はずれない (本文を変えた台詞だけ未読に戻る)。多言語にしたいときは、自分でキーを付けて `say(luamanager.GetStoryText("キー"))` と書き、`text.<言語>.csv` に `Story/<キー>,本文` を置く。

### 言語 (text.<言語>.csv)

- `scenario/text.<言語>.csv` をすべて読む。言語コードは `ja` `zh-TW` (繁体字) `zh-CN` (簡体字) `ko` (韓国語) など。
- 使う言語は設定 `[Text] Language` (既定 `auto`)。`auto` なら、日本語化 MOD (`LOM_JP_StringVault`) が読み込まれていれば `ja`、無ければゲームの言語 (ゲーム本体の言語は繁体字・簡体字・韓国語の3つ)。`ja` などを書けば固定。
- キーは 今の言語 → `scenario.json` の `default_language` (既定 `ja`) → 言語の区別がないテキスト (自動でキーを付けた台詞、決闘の台詞) の順に探す。訳していないキーは既定の言語で出る。
- ゲーム中に言語を切り替えても、テキストを取り出すたびに見直すので反映される。

### flags

自前のフラグ。本編のフラグ一覧に足されるので、Lua の `statmodifymanager.SetFlag("lsa_met", 1)` や条件から使え、セーブにも名前で残る。本編に同名のフラグがあれば本編のものを使う。

### events (場所イベント)

本編の場所ごとのイベント抽選 (`PositionResultData`) に候補を1つ足す。抽選・条件判定・重みの計算は本編の処理がそのまま行う。

| 項目 | 意味 |
|---|---|
| `id` | イベント ID (英小文字・数字・`_`) |
| `position` | 抽選表の名前。例: `Back_Free_001` (裏山の修練)、`Back_Work_001`、`Center_Free_001` など。一覧は Binarizer の F3 書き出し `LuaEquivalent/Position/` のファイル名 |
| `story` | 当たったときに流す `story/<名前>.lua` |
| `rate` | 基本の重み。本編の候補は 40〜100 程度 |
| `once` | 既定 true。一度起きたら候補から外れる (フラグ `lsa_done_<id>` を自動で作って管理) |
| `when` | 登場条件。`logic` は `AND` か `OR`、`items` は `{ "left": 値, "op": 比較, "right": 値 }` の並び。省略すると無条件。`{ }` 以外の形 (文字列など) で書くと、警告を出してそのイベントを読まない。`visits`・`patches`・`missions`・`battle_skills`・`developments` の `from` の `when` も同じ (`from` は書き間違えた要素だけ) |
| `boosts` | `{ "when": 条件, "rate": 加算 }` の並び。条件を満たすと重みを足す (負の値で減らす) |

比較 `op`: `=` `!=` `<` `<=` `>` `>=`

値の書き方:

| 書き方 | 意味 |
|---|---|
| `12` | 数値 |
| `{ "flag": "E10002" }` | フラグの値 (本編のフラグ、または `flags` で足したもの) |
| `{ "affinity": "brother4" }` | 好感度 (公式キャラ、または追加キャラ) |
| `{ "stat": "mental" }` | 主人公の能力値 (`mental` `money` `fame` `charisma` `literacy` など) |
| `{ "time": "now" }` / `{ "time": [年, 月, 旬] }` | ゲーム内の日付。旬は 1=上旬 2=中旬 3=下旬。ゲームは1年4月上旬から始まる |
| `{ "random": [最小, 最大] }` | 乱数 |
| `{ "misc": "雑物ID" }` / `{ "special": "貴重品ID" }` | 持っている数 (本編の品、または `items` で足したもの) |
| `{ "book": "秘笈ID" }` / `{ "book_level": "秘笈ID" }` | 秘笈を持っている数 / 修練した段階 |
| `{ "talent": "天賦ID" }` | 天賦のレベル (覚えていなければ 0) |
| `{ "development": "開発項目" }` / `{ "development_level": "開発項目" }` | 開発済みなら 1、まだなら 0 / 今の段階 |
| `{ "achievement": "風雲史のキー" }` | 風雲史に記録した回数 (まだなら 0) |
| `{ "condition": "条件名" }` | 名前付きの条件 (本編のもの、または `conditions`) が成り立てば 1、成り立たなければ 0 |

`items` の中には、同じ形の条件をそのまま入れられる。「A かつ (B または C)」はこう書く。

```json
"when": {
  "items": [
    { "left": { "flag": "lsa_met" }, "op": "=", "right": 1 },
    { "logic": "OR", "items": [
      { "left": { "affinity": "lsa_test" }, "op": ">=", "right": 17 },
      { "left": { "misc": "lsa_tea" }, "op": ">", "right": 0 }
    ] }
  ]
}
```

書き間違い (存在しないフラグ・キャラ・能力値・場所など) があると、そのイベントだけ無効になり、理由がログに出る。

### visits (場所選択時のシナリオ差し替え)

自由行動で場所をクリックしたとき、条件を満たしていれば、その場所の固定シナリオ (裏山なら薪割り・修練のメニュー) の代わりに指定したシナリオを流す。通常の行動へ進む場合だけ差し替え、本編のイベントへ進む場合は差し替えない。行動力の消費は通常の行動と同じ。

サンプルでは、この機能を追加キャラへの訪問・雑談メニューに使っている。差し替えるシナリオの内容は訪問に限らない。

```json
"visits": [
  { "id": "visit_test", "position": "BackMountain", "story": "lsa_test_visit",
    "when": { "items": [ { "left": { "flag": "lsa_met" }, "op": "=", "right": 1 } ] } }
]
```

| 項目 | 意味 |
|---|---|
| `id` | 差し替え定義の ID (events と共通の名前空間) |
| `position` | `Mall` (正心堂) `Center` (校場) `Alchemy` (煉丹房) `Forge` (鍛冶場) `BackMountain` (後山) `Room1` (弟子房) `Door` (大門) `Study` (講經堂) `Kitchen` (伙房) `Room2` (女弟子房) `Secret` |
| `story` | 流す `story/<名前>.lua` |
| `when` | 条件 (events と同じ書き方)。省略すると通常の行動へ進むたびに差し替える。本編の条件 (`{ "condition": "本編の条件名" }`) は会話の画面でしか読めないので、ここでは使えない。`conditions` で足した条件は使える |
| `once` | 既定 false。true なら一度きり |

差し替えたシナリオから本来の行動へ進むには `luamanager.SetNextScript("lsa_position_default")` → `luamanager.Init()`。

雑談メニューは本編と同じ書き方: `setmenudialog(menudialogs.Talk)`、選択肢は `"アイコン+文言+0+0"` (アイコン: `talk` `exit` など)、非表示は `"~x"`、`choose(talk)` の戻り値で分岐。例は `sample/scenario/story/lsa_test_visit.lua`。

### missions (日付で始まる自動イベント)

シナリオが終わって自由行動へ移るとき、日付と条件がそろっていれば、自由行動の画面の代わりに `story` を始める。場所をクリックする必要はない。一度だけ起きる。

```json
"missions": [
  { "id": "lsa_test_letter", "story": "lsa_test_letter", "from": [2, 1, 1],
    "when": { "items": [ { "left": { "flag": "lsa_met" }, "op": "=", "right": 1 } ] } }
]
```

| 項目 | 意味 |
|---|---|
| `id` | 自動イベントの ID (events・visits・patches と重ならないもの) |
| `story` | 始める `story/<名前>.lua`。終わりは本編と同じく `luamanager.ChangeScene("Free", "", "")` |
| `from` / `to` | `[年, 月, 旬]`。この日付から、この日付まで (両端を含む)。省略した側は制限なし |
| `when` | 条件 (events と同じ書き方)。省略すると日付だけで決まる |

- 本編の任務が同じ場面で始まるときは、本編を先に進める。自分の自動イベントは、次に自由行動へ移るときに改めて調べる。
- 決闘の戻り先や章の続きなど、次のシナリオが決まっている移動には割り込まない。
- 1回の移動で始まるのは1つだけ。複数がそろっていれば、`scenario.json` で上に書いたものから順に起きる。
- 起きたかどうかはフラグ `lsa_done_<id>` に残る。もう一度起きるようにするには、Lua で `statmodifymanager.SetFlag("lsa_done_<id>", 0)` とする。

### patches (公式シナリオへの差し込み)

公式シナリオの途中に、自作の Lua を入れる。選択肢を足す、台詞を変える、途中から自分のシナリオへ移る、といったことができる。ゲームのファイルは書き換えず、シナリオを始めるときに本文を組み立てる。

```json
"patches": [
  { "id": "lsa_tea_option", "script": "food_menu_001",
    "at": "local choice_talk = choose(talk)", "where": "before", "code": "lsa_tea_option" },
  { "id": "lsa_tea_choice", "script": "food_menu_001",
    "at": "if choice_talk == 1 then", "where": "before", "code": "lsa_tea_choice" }
]
```

| 項目 | 意味 |
|---|---|
| `id` | 差し込みの ID (events・visits・missions と重ならないもの) |
| `script` | 差し込む公式シナリオの名前 |
| `at` | 差し込む場所の目印。その行に含まれる文字列を書く。大文字・小文字と空白も区別する |
| `nth` | 目印を含む行がいくつもあるとき、上から何番目か。省略した場合は、1行だけに含まれる文字列でなければならない |
| `where` | `before` 目印の行の前 (既定) / `after` 後 / `replace` 目印の行と置き換える |
| `lines` | `replace` で置き換える行数。既定は 1 |
| `code` | 入れる Lua (`patches/<名前>.lua`) |
| `story` | `code` の代わりに書く。その場所で公式シナリオを終わりにして、`story/<名前>.lua` へ移る |
| `when` | 条件 (events と同じ書き方)。成り立たないときは公式のまま進む |
| `once` | 既定 false。true なら一度きり (フラグ `lsa_done_<id>` で管理) |

- 差し込んだ Lua からは、その行までに公式シナリオが `local` で作った変数をそのまま使える。サンプルの `patches/lsa_tea_option.lua` は、公式の `talk` に選択肢を1つ足している。
- `before` と `after` の Lua の中で作った `local` は、公式の行からは見えない。
- 条件も `once` も無い `replace` は、公式の行とそのままつながる。`if` の行だけを差し替えることもできる。`return` で終わらせたいときは `do return end` と書く。
- `local` で始まる行を `replace` するときは、`when` と `once` を使えない (後ろの公式の行がその変数を使えなくなるため)。
- 同じ場所にいくつも差し込むと、`scenario.json` に書いた順に並ぶ。
- 目印は、ゲームの更新で変わることがある。目印が見つからない差し込みと、入れると Lua の構文エラーになる差し込みは外して、残りで公式シナリオを流す。理由はログに出る。
- `story/<公式と同じ名前>.lua` を置くと、公式シナリオの全体を自分の Lua に置き換えられる。`patches` があれば、その Lua に差し込む。
- 公式シナリオの本文は、[公式データの書き出し](#公式データの書き出し-exportreference) で手元に用意できる。

### endings (エンディング)

本編のエンディング分岐 (シナリオ `ch8_6_3_2`) で、ヒロインごとの分岐 (`checkpointmanager.Switch("Ch_8_6_3_2_001")`) の直前に「`when` が成立すれば `story` へ進む」判定を差し込む。上から順に判定し、どれも成立しなければ本編のまま。共通部分 (列伝の `Ch_8_6_3_2_001/002` など) はそのまま残る。本編のルートフラグ (G11000〜) を立てないキャラなら、本編の判定とは衝突しない。公式の更新で差し込み先の文が見つからなければ、何もせず警告だけ出す。

```json
"endings": [
  { "id": "lsa_end_test", "story": "lsa_test_ending",
    "when": { "items": [ { "left": { "flag": "lsa_route" }, "op": "=", "right": 1 } ] } }
]
```

- `id` はエンディングカードの名前。汗青書の件数と列伝スロットの保存に、この名前で残る。
- 挿絵は `endings/<id>.png` (公式と同じ 480x700)。題名・本文は `text.ja.csv` の `Library/Title/<id>`・`Library/Desc/<id>`。
- `story` の中で本編と同じく締める: `statmodifymanager.AddStory("列伝キー")` (本文は `LegendInfo/列伝キー`) → `runwait(endgamepanel.Open("<id>"))` → `luamanager.ChangeScene("Title", "", "")`。例は `sample/scenario/story/lsa_test_ending.lua`。
- 汗青書の総数 (公式 54) が増え、到達件数に応じた周回特典にも数えられる。Steam の実績は増やせない。ゲーム内の記録だけなら [風雲史](#achievements-風雲史) に足せる。

確認は設定 `TestStoryName = ch8_6_3_2` にして、自由行動の画面で `TestStoryKey` を押す (本編のエンディング直前の場面が流れ、最後はタイトルに戻る)。

### duels (決闘)

1対1の決闘を足す。敵は、追加キャラか公式の敵。決闘の場面を読み込んだ直後に本編の決闘設定 (`CombatLevel`) と敵 (`CombatStat`) を複製し、`CL_<id>` として一覧に足す。敵の部品 (全キャラ共通)・技・音は借り物で、追加キャラなら4枚の絵と立ち絵・顔を差し替える。複製元のキャラ固有の台詞イベント・死亡エンディング・勝敗フラグは持ち込まない。決闘イベントも、`keep_events` を書かなければ持ち込まない。

```json
"duels": [
  {
    "id": "lsa_test_spar",
    "character": "lsa_test",
    "template": "3001_01",
    "enemy": "Enemy_南宮淺_001",
    "rates": { "attack": 0.5, "talk": 0.2, "block": 0.4 },
    "stats": { "Dexterity": 70 },
    "talk": { "normal": ["腕試しといこうか。"], "good": ["やるじゃないか！"], "bad": ["おいおい、その程度か？"], "attacked": ["っ……効いたぜ。"] }
  },
  { "id": "lsa_test_third", "template": "3001_01", "background": "lsa_camp", "health": 400 }
]
```

| 項目 | 意味 |
|---|---|
| `id` | 決闘キー。Lua: `luamanager.SetCurrentStoryScript("戻り先")` → `luamanager.ChangeScene("Combat", "<id>", "Story")` |
| `character` | 敵として出す追加キャラ (このシナリオの characters のどれか)。省略すると、公式の敵がそのままの見た目・名前・台詞で出る。省略するときは `template` か `enemy` を書く |
| `template` | 背景・曲・部品を借りる本編の決闘 (`CL_` を除いたキー)。省略すると三師兄との手合わせ (`3001_01`)。`character` も省略したときは、`enemy` が出る本編の決闘。開発用の `0000` 系は使わない |
| `enemy` | 能力値・行動の重み・絶招・才能を借りる本編の敵 (例: `Enemy_南宮淺_001`)。省略すると `template` の敵 |
| `background` | 背景。`backgrounds/<名前>.png` の名前か、本編の決闘の背景の名前 (例: `back_combat_forest_day`)。省略すると `template` の背景 |
| `music` | 決闘の曲。本編の曲名 (例: `戰鬥_001`) か、自前の `music/` の曲の名前。省略すると `template` の曲 |
| `health` | 体力。本編の敵は 100〜1000 程度 (三師兄の手合わせ 600、大師兄 850〜1000) |
| `rates` | 行動の重み (`attack` 攻撃 / `talk` 口撃 / `block` 防御 / `weapon` 暗器 / `ultimate` 絶招)。毎ターン、使える行動の中から重みで抽選する。本編の既定は口撃 0.9、攻撃・暗器・絶招 0.25、防御 0.5 |
| `stats` | 能力値の上書き (`CombatStat` の数値項目名: `Strength` `Stamina` `Dexterity` `Talking` `Defence` `Disposition` (行動の消費・気力回復) `Training` (怒りやすさ) など) |
| `talk` | 決闘中の台詞 (`normal` / `good` 善悪値が50より大きいときの追加候補 / `bad` 50より小さいときの追加候補 / `attacked` 口撃を受けた際の反応)。本文を直接書く。公式の敵では、書いた種類の台詞だけが置き換わる |
| `events` | 決闘の途中で起きること。[下に説明](#決闘の途中のイベント-duels-の-events) |
| `keep_events` | true にすると、`template` の決闘にあるイベント (台詞・増援など) も残す。既定 false |

- 勝敗はフラグ `<id>_won` (勝ち 1 / 負け 0)。戻り先で `luamanager.GetFlagData("<id>_won") == "1"` などで分岐する。本編の決闘が使うフラグ `C00000` にも同じ値が入るので、本編のシナリオに戻しても勝敗で分かれる。
- 絵は `characters/<キャラID>/combat/normal.png` `attack.png` `hurt.png` `defence.png` (左向き)。無ければ normal → 立ち絵 (`avatar.png`) で代用。縮尺と基準点は複製元の絵に自動で合わせる。
- 名前・肩書きは `CombatCharacter/Name|Title/<キャラID>`、無ければ社交パネルの名前・肩書き。
- 決闘の開始時に本編がオートセーブする。アドオンを外した状態でそのオートセーブを読むと、決闘設定が見つからず止まる恐れがある。
- 本編の決闘・敵・背景・効果の名前は、[公式データの書き出し](#公式データの書き出し-exportreference) で調べられる。

#### 決闘の途中のイベント (duels の events)

決闘の途中で、台詞を挟む、効果を付ける、体力を増減する、決闘を終わらせる、といったことができる。いつ起きるかを `at` と `when` で決め、することを `do` に並べる。

```json
"events": [
  {
    "at": "result",
    "when": { "items": [ { "left": { "health": "enemy" }, "op": "<=", "right": 50 } ] },
    "do": [
      { "say": "enemy", "text": "守りはやめだ。ここからは攻めるぞ。" },
      { "effect": "lsa_eff_guard", "to": "enemy", "remove": true },
      { "stamina": "enemy", "percent": 50 }
    ]
  }
]
```

| 項目 | 意味 |
|---|---|
| `at` | 起きる時点。`start` 決闘の開始 / `round` ターンの開始 (気力が回復したあと) / `action` 両者の行動が決まり、結果が出る前 / `result` 行動の結果が出たあと。どちらかが倒れたターンの `result` は起きない |
| `when` | 条件 (場所イベントの `when` と同じ書き方)。省略すると無条件。下の表の値も使える。本編の条件 (`{ "condition": "本編の条件名" }`) は会話の画面でしか読めないので、ここでは使えない |
| `once` | 既定 true。1回の決闘で一度だけ起きる。false にすると、条件が成り立つたびに起きる |
| `do` | すること。上から順に行う |

決闘のイベントの `when` でだけ使える値:

| 書き方 | 意味 |
|---|---|
| `{ "round": "now" }` | 今のターン数 (1 から数える) |
| `{ "health": "enemy" }` | 残りの体力の割合 (0〜100)。主人公なら `"player"`。下の4つも同じ |
| `{ "health_value": "enemy" }` / `{ "stamina": "enemy" }` / `{ "poison": "enemy" }` / `{ "paralysis": "enemy" }` | 体力 / 気力 / 毒 / 麻痺の今の値 |
| `{ "enemy_effect": "効果キー" }` / `{ "player_effect": "効果キー" }` | 付いているその効果の数 (無ければ 0) |
| `{ "enemy_action": "attack" }` / `{ "player_action": "attack" }` | このターンにその行動をすれば 1、しないか失敗すれば 0。行動は `talk` 口撃 / `attack` 攻撃 / `weapon` 暗器 / `block` 防御 / `ultimate` 絶招。`at` が `action` か `result` のときだけ使える |
| `{ "enemy_hit": "attack" }` / `{ "player_hit": "attack" }` | このターンにその行動が相手に当たれば 1。`block` は書けない。`at` が `result` のときだけ使える |

`do` に書けること:

| 書き方 | すること |
|---|---|
| `{ "say": "enemy", "text": "本文" }` | 台詞を出す。話し手は `enemy` 敵 / `player` 主人公 / `narrator` 地の文 / 決闘をしていないキャラの ID。`"think": true` を足すと心の声になる。決闘をしていないキャラは主人公の側に出る。`"side": "enemy"` を足すと敵の側に出る。言語ごとに本文を変えるなら、`text` の代わりに `"key": "<キー>"` と書き、`text.<言語>.csv` の `CombatTalking/<キー>` に本文を置く |
| `{ "effect": "効果キー", "to": "enemy" }` | 効果を付ける (本編の効果、または `effects` で足したもの)。`"remove": true` を足すと外す |
| `{ "health": "enemy", "add": -50 }` | 体力を増減する。`add` の代わりに `"percent": -20` と書くと、最大値に対する割合。`stamina` 気力・`poison` 毒・`paralysis` 麻痺も同じ書き方。体力が 0 になった側は倒れる |
| `{ "flag": "lsa_route", "set": 1 }` | フラグに値を入れる。`set` の代わりに `add` と書くと、今の値に足す |
| `{ "force": "enemy", "action": "attack" }` | このあとの行動を1つに固定する。`action` は上の表の行動のほか、`attack_or_weapon` 攻撃か暗器 / `none` 固定をやめる。主人公を固定すると、ほかの行動を選べなくなる |
| `{ "idle": 1 }` | 書いたターン数だけ、両者とも何もしない |
| `{ "image": "lsa_pic_fire" }` | `pictures/<名前>.png` を重ねて出し、消えるまで待つ。`seconds` 出しておく秒数 (既定 2)、`fade` 現れるときと消えるときにかける秒数 (既定 0.5) |
| `{ "sound": "lsa_chime" }` / `{ "music": "lsa_theme" }` | 効果音を鳴らす / 曲を切り替える。`sounds/`・`music/` の名前を書く。本編の音は、決闘の画面に読み込まれているものしか使えない |
| `{ "story": "lsa_test_third_after" }` | 決闘のあとに戻るシナリオを変える |
| `{ "wait": 1.5 }` | 書いた秒数だけ待つ |
| `{ "end": "lose" }` | 決闘を終わらせる。`win` 主人公の勝ち / `lose` 負け |

書き間違いのあるイベントは、そのイベントだけ無効になり、理由がログに出る。

### talents (天賦・技能)

本編の天賦を複製して、ID・名前・説明を差し替えた天賦を足す。取得・人物画面・セーブ・決闘での効果は本編の処理。

```json
"talents": [
  { "id": "lsa_tal_guard", "base": "0019", "effect": "lsa_eff_guard" }
]
```

| 項目 | 意味 |
|---|---|
| `id` | 天賦 ID。Lua: `statmodifymanager.AddTalent("<id>", 1)` (負の値で下げる) |
| `base` | 複製元の本編の天賦 ID (例: `0019` 肩甲)。一覧は `~/.cache/lom-mod-refs/talents.tsv` (ID・効果キー・最大レベル・日本語名) |
| `effect` | 戦闘の効果キー (省略すると `base` の効果)。`display_level` が true なら効果は `<キー>_<レベル>` で引かれる |
| `max_level` / `display_level` / `priority` | 省略すると `base` のまま |

- 名前・説明は `PlayerTalent/Name/<id>`・`PlayerTalent/Desc/<id>`。
- 集団戦用の技の印と、上位天賦を得たときに消える下位天賦は持ち込まない。
- 決闘の敵にも `duels[].talents: [ { "id": "0001", "level": 3 } ]` で持たせられる (本編・追加の天賦どちらも可。書くと借りた敵の技構成を置き換える)。
- 新しい効果は下の `effects` で作り、`effect` にそのキーを書く。

### effects (決闘の効果・新しい天賦の効果)

本編の効果 (状態) を複製し、中の部品 (Unit) を差し替えて新しい効果を作る。部品は数値パラメータ付きの汎用品
(能力値の増減・ダメージ軽減・追加攻撃・状態付与など約100種) なので、組み合わせと数値の書き換えだけで新しい効果になる。

```json
"effects": [
  {
    "key": "lsa_eff_guard",
    "base": "B0019",
    "units": [
      { "base": "B_Stat_003_自身_防禦_加20", "set": { "_rate": 0.25 } },
      { "base": "B_Stat_003_自身_輕功_減10", "set": { "_statType": ["迴避"], "_rate": 0.1 } }
    ]
  }
]
```

| 項目 | 意味 |
|---|---|
| `key` | 効果キー。天賦の `effect` と、決闘のイベントで使う。名前・説明は `CombatSkill/Name/<key>`・`CombatSkill/Desc/<key>` |
| `base` | 複製元の本編の効果キー (種類・アイコン・回合数などを引き継ぐ)。一覧は `~/.cache/lom-mod-refs/combat_effects.tsv` |
| `set` | 効果そのものの値の上書き (例: `{ "_rounds": 3 }`。-1 で無制限) |
| `units` | 部品の並び。省略すると `base` の部品のまま。`base` は本編の部品のアセット名 (一覧と引数は `combat_units.tsv`)、`set` はその部品の値の上書き |

- `set` の値はフィールドの型に合わせて変換する: 数値・真偽・文字列、列挙は名前 (`"迴避"`) か数値 (`203`)、配列は JSON の配列、入れ子の設定は `{}` で部分的に上書き。本編の画像・部品への参照は書き換えられない。
- 部品は本編と共有しないよう必ず複製するので、本編の効果は変わらない。
- 能力値の種類 (`CombatStatType`): 體力=1 內力=2 輕功=3 暗器=4 拳掌=5 刀劍=6 嘴力=100 抗毒=101 抗麻=102 毒藥=103 麻痺=104 心相=105 防禦=200 命中=201 暗器命中=202 迴避=203 捅人格檔=204 備揍格檔=205 暗器傷害=301 嘴功傷害=302 所有傷害=303 額外暗器骰=304 額外武器骰=305 捅人傷害=306 絕招傷害=307。
- 決闘の場面を読み込むたびに作り直す。フィールド名の誤り・見つからない部品はログにエラーを出し、その効果だけ無効になる。
- `display_level` の天賦に使うなら `<キー>_1`, `<キー>_2`, … をそれぞれ作る。

### 曲・効果音・環境音 (music/ sounds/ env/)

音源のファイルを置くと、Wwise の SoundBank をその場で組み立てて読み込む (Wwise のツールは不要)。
本編と同じ Wwise で鳴らすので、音量スライダー・フェード・曲の切替・`StopMusic` は本編どおり効く。

| 置き場所 | Lua | 扱い |
|---|---|---|
| `music/<名前>` | `luamanager.PlayMusic("<名前>")` | 無限ループ。鳴らすと今の曲 (本編・自前) を止めて切り替わる。`FadeOutMusic` 可 |
| `sounds/<名前>` | `luamanager.PlaySound("<名前>")` | 1回再生 |
| `env/<名前>` | `luamanager.PlayEnvSound("<名前>")` | 無限ループの環境音。`FadeOutEnvSound` 可 |

- 形式は wav・ogg (Vorbis)・mp3 で、モノラルかステレオ。どの形式でも Lua の書き方は同じ。同じ名前のファイルが複数あれば、wav・ogg・mp3 の順で先のものだけを使う。
- 名前は小文字の英字・数字・`_` (例: `lsa_theme`)。本編の曲名 (`普通_001` など) もそのまま使える。
- wav は PCM 8/16/24/32bit か 32bit float。
- どの形式も、鳴らすときは 16bit PCM に展開してメモリに置く。大きさはステレオ 44.1kHz で約 10MB/分。
- wav と、`sounds/` の音は起動時に読み込み、ゲームを終えるまでメモリに置く。`music/` と `env/` の ogg・mp3 は、その名前を書いたシナリオが始まったときに読み込み、合計が 128MB を超えたら、しばらく鳴らしていないものをメモリから外す。外した曲は、次に鳴らすときに読み込み直すので、少し遅れて鳴り始める。長い曲は ogg か mp3 にするとよい。
- 決闘の曲は `duels[].music` で指定する。

前奏の後だけを繰り返す曲も作れる。繰り返す範囲は、wav なら smpl チャンク、ogg ならタグの `LOOPSTART` と `LOOPLENGTH` (または `LOOPEND`) に、サンプル数で書く。44.1kHz の曲で、前奏が2秒、繰り返しが6秒なら、次のように作る。

```
ffmpeg -i theme.wav -c:a libvorbis -q:a 6 -metadata LOOPSTART=88200 -metadata LOOPLENGTH=264600 lsa_theme.ogg
```

mp3 には繰り返す範囲を書けず、作ったソフトによっては前後に短い無音が付く。切れ目なく繰り返す曲は ogg か wav にする。

### 台詞の声 (voices/)

`voices/<台詞のキー>` に音源 (wav・ogg・mp3) を置くと、その台詞を出すときに鳴り、次の台詞へ進むと止まる。本文を直接書いた台詞には、直前に `lsa.voice` で名前を渡す。

```lua
-- voices/lsa_hello.ogg が鳴る
say(luamanager.GetStoryText("lsa_hello"))

-- voices/lsa_laugh.mp3 が鳴る
lsa.voice("lsa_laugh")
say("はっはっは。")
```

- 本編の台詞のキーを名前にすると、公式シナリオの台詞にも声が付く。キーは [書き出した公式シナリオ](#公式データの書き出し-exportreference) の `GetStoryText("…")` で調べられる。
- 音量は、本編の効果音の音量に従う。会話スキップの間は鳴らさない。
- 会話の自動送りは8秒ごとに次の台詞へ進み、声の終わりは待たない。長い声は途中で切れるので、台詞を分ける。

### 動画 (videos/)

`videos/<名前>.mp4` を置くと、本編の動画と同じ書き方で流せる。2つ目の値は、前後のフェードの秒数。

```lua
luamanager.StopMusic()
runwait(cgvideopanel.Open("lsa_movie", 0.5))
```

- 映像の形式は H.264。画面の高さに合わせて表示するので、縦横の比は 16:9 にする。
- ゲームは Unity の音声出力を切っているので、動画に入っている音は鳴らない。音は、動画と同じ名前の wav・ogg・mp3 にして `videos/` に並べて置く。動画と一緒に鳴り、音量は本編の効果音の音量に従う。
- 再生できない動画は、理由をログに出して飛ばす (シナリオは止まらない)。
- 名前を間違えると本編の動画として扱われ、シナリオがそこで止まる。検査ツールで確かめておく。

動画ファイルから2つのファイルを作る例:

```
ffmpeg -i movie.mov -an -c:v libx264 -pix_fmt yuv420p lsa_movie.mp4
ffmpeg -i movie.mov -vn lsa_movie.wav
```

### 背景 (backgrounds/)

`scenario/backgrounds/<背景名>.png` を置けば、本編と同じ書き方で使える。

```lua
runwait(flowcharts.LoadView("lsa_camp"))
getvar(flowcharts.view, "ViewName").value = "lsa_camp"
runblock(flowcharts.view, "view")
```

- 本編の背景は 1920x1080 (PPU 100、中央基準)。自前の画像は解像度が違っても同じ高さで描くよう縮尺を合わせる。横幅は 16:9 を推奨。
- 本編の背景名 (`backmountain2`、`kitchen` など。一覧は `DataTable/AddressableData` の `_key`) と同じ名前にすると、本編の背景を差し替えることになる。追加する背景には固有の名前を付ける。

### イベント CG・CG 画面・死亡エンディング

| 種類 | 置き場所・定義 | Lua (本編と同じ書き方) |
|---|---|---|
| イベント CG (会話中の絵) | `pictures/<キー>.png` | `runwait(mainui.ShowPicture("<キー>"))` → `runwait(mainui.HidePicture())`。全画面は `ShowBigPicture("<キー>", 1)`/`HideBigPicture()` (2つ目の値は絵の後ろの色で、0 が白、1 が黒、2 が透明。省略すると話がそこで止まる)、アイテムの絵は `ShowItemPicture`/`HideItemPicture` |
| 画面・立ち絵の演出 | 公式の API をそのまま使う | `runblock(flowcharts.common, "shake")` / `"shock"` (`ShockPosition` に立ち絵の `State.holder.gameObject` を入れる)、`effects.SetupEffect`、`characters.MoveOffsetCoroutine`・`Rotate`・`Shake`。エディターの演出ノードが同じ Lua を書き出す ([エディターの使い方](native-editor.md)) |
| CG 画面 (本文付き・結局CG の一覧に記録) | `"cgs": ["<キー>"]`、絵は `cgs/<キー>.png`、本文は `Library/Desc/<キー>` | `runwait(cgpanel.Open("<キー>"))` |
| 死亡エンディング (奪命譜に記録) | `"deaths": ["<キー>"]`、題名・本文は `Library/Title/<キー>`・`Library/Desc/<キー>` | `luamanager.ChangeScene("GameOver", "<キー>", "")` |

- エディターの制作プロジェクトでは、章の `cg` ノードと `pictures/` を使って同じ Lua を書き出せる ([エディターの使い方](native-editor.md))。
- イベント CG は、縦横比を保って本編の枠に収まる大きさで表示される (実ゲームで確認した値。1920x1080 の画面で `ShowPicture` は 400x588、`ShowItemPicture` は 400x400、`ShowBigPicture` は全画面)。枠より小さい絵は拡大される。`ShowPicture` の枠より横長の絵は、枠の上に寄る。本編の絵の大きさは順に 480x700、312x300 / 520x520、1920x1080 で、自前の絵もこれに合わせて作ると画質と余白がそろう。16:10 の画面では 1920x1080 の全画面 CG の上下に帯が出る (本編の表示処理のまま)。
- CG 画面の絵は 1100x1080。ゲームの言語が中国語 (日本語化 MOD は簡体字の枠で遊ぶ) のときは、本文が改行ごとに1列の縦書きで絵の左側に重なって並ぶ。本編の CG と同じく、本文は1行15〜20文字程度で改行し、絵の左側を明るい余白にしておく (見本 `cgs/lsa_cg_test.png`)。

### 公式キャラの表情 (portraits/)

`portraits/<公式キャラの ID>/<表情>.png` を置くと、公式キャラに表情を足せる。使い方は本編の表情と同じ。

```lua
runwait(characters.LoadCharacterAsset("brother3"))
characters.LoadCharacterPortrait("brother3", "lsa_grin")
stage.show{character=characters.Get("brother3"), portrait=characters.GetPortrait("brother3", "lsa_grin"), fromPosition="L2", toPosition="L2", facing="right", fadeDuration=0.5, useDefaultSettings=false}
```

- 絵は左向きに、本編のそのキャラの立ち絵と同じ大きさで描く。高さは 1700 で、幅はキャラごとに違う (例: `brother3` 820、`brother4` 920)。
- 本編にある表情 (`normal` など) と同じ名前にすると、公式シナリオでもその絵に替わる。足すだけなら、`lsa_` のような固有の接頭辞を付ける。
- 追加キャラの表情は、これまでどおり `characters/<ID>/portraits/` に置く。

### タイトル画面 (title_screen)

タイトル画面に、シナリオの名前と版、新しい版の案内、主人公の隣に立つキャラを出せる。`title_screen` を書かなければ何も変えない。

```json
"title_screen": {
  "update": "your-name/your-scenario",
  "partners": [
    { "id": "lsa_test", "fps": 2 }
  ]
}
```

| 項目 | 意味 |
|---|---|
| `label` | 左下の、ゲームの版の右に `title` と `version` を出すか。既定 true |
| `update` | 新しい版を調べる GitHub のリポジトリ (`所有者/名前`)。省略すると調べない |
| `partners` | 主人公の隣に出せるキャラの並び |

`partners` の項目:

| 項目 | 意味 |
|---|---|
| `id` | キャラの名前 (英小文字・数字・`_`)。絵は `title/<id>.png`。動かすときは `title/<id>_0.png` から番号順に置く |
| `fps` | 絵が2枚以上のとき、1秒に何枚進めるか。既定 8 |
| `x` `y` `size` | 画面 (1920x1080) の中央からの位置と、絵の大きさ。既定 `600` `-157` `256` |
| `hide_player` | true なら主人公を隠す。主人公も描き込んだ絵に使う |

- キャラは、Lua で `lsa.set_title_partner("lsa_test")` を実行してから、タイトル画面へ戻ると出る。本編が結末ごとに隣のキャラを決めるのと同じ仕組みで、最後に決めた1人だけが出る。既読や講經堂の記録と同じ、全セーブ共通のデータに残る。
- 新しい版は、`version` と、GitHub の最新のリリースのタグを比べて見分ける。どちらも `1.2.0` か `v1.2.0` のように書く。タグの方が新しければ左下に案内が出て、押すとリリースのページをブラウザーで開く。ダウンロードや入れ替えはしない。
- GitHub への問い合わせは、`update` を書いたシナリオだけが、ゲームを起動するごとに1度行う。遊ぶ人は、設定 `[Title] CheckUpdate = false` で止められる。

### 台詞の印 (line_mark)

`scenario.json` に `"line_mark": "lsa_line_mark"` と書くと、このシナリオの台詞を出している間、台詞の枠の右上に `pictures/lsa_line_mark.png` を出す。公式シナリオに差し込んだ台詞にも付くので、遊ぶ人が、どこが足された話かを見分けられる。絵は元の大きさで出る (見本は 56x56)。

### 地図の地点 (map_points)

本編の地図に地点を足し、`mainui.ShowMap` の出発・到着の場所として使える。

```json
"map_points": [
  { "id": "lsa_inn", "x": -250, "y": 60, "image": "lsa_inn_mark" }
]
```

```lua
runwait(mainui.ShowMap("Home", "lsa_inn"))
wait(1)
runwait(mainui.HideMap())
```

- `x`・`y` は、地図の絵 (1920x1080) の中央からの位置。右と上が正の値になる。
- `image` は印の絵 (`pictures/<名前>.png`)。省略すると、本編の都市と同じ印になる。
- 地名は `Map/<id>` に書く。点の右側に出る。漢字やかなを含む地名は本編と同じ縦書き、英字だけの地名は横書きになる。書かなければ印だけが出る。
- 無い名前を `ShowMap` に書くと、シナリオがそこで止まる。検査ツールで確かめておく。

位置を決めるときの目安になる、本編のおもな地点:

| 名前 | 場所 | x | y |
|---|---|---|---|
| `Home` | 唐門 | -324 | 24 |
| `A` | 江陵 | 64 | 53 |
| `B` | 錦香宮 | 50 | -3 |
| `C` | 點蒼 | -499 | -239 |
| `D` | 青城 | -456 | 84 |
| `E` | 雪山 | -431 | 241 |
| `F` | 崆峒 | -315 | 305 |
| `H` | 六道峽 | 35 | 88 |
| `L` | 襄陽 | 115 | 90 |
| `K2` | 臥雲崗 | -204 | -101 |

すべての地点は、[書き出した名前の一覧](#公式データの書き出し-exportreference) の `map_point` にある。

### books (秘笈)

本編の秘笈を複製して、ID・アイコン・名前・レベルごとのデータを差し替えた秘笈を足す。所持品・修練の画面・レベルアップの表示・セーブは本編の処理。

```json
"books": [
  {
    "id": "lsa_book_test",
    "base": "2001",
    "tier": 1,
    "levels": [
      { "points": 1, "stats": { "m-sword": 3 } },
      { "points": 2, "stats": { "m-sword": 3, "dexterity": 2 } },
      { "points": 2, "stats": { "m-sword": 4 }, "talents": { "lsa_tal_sword": 1 } }
    ],
    "bonus": { "m-sword": [2, 5, 10], "dexterity": [0, 1, 3] }
  }
]
```

| 項目 | 意味 |
|---|---|
| `id` | 秘笈 ID。Lua: `statmodifymanager.AddBook("<id>", 1)` → 入手の表示は本編と同じく別の命令 `mainui.DisplayMessage("M_Add_Book_<id>")` |
| `base` | 複製元の本編の秘笈 ID (種類・修練画面の振り分けなどを借りる。例: `2001` 刀劍) |
| `tier` | 階級 1〜5。本編の決まりで、武功系の能力値は「能力値÷25＋1 ≧ 階級」のときだけ上がる |
| `levels` | レベルごとのデータ。`points` 必要な修練回数、`stats` 能力値の増減 (レベルアップ時に一度だけ)、`talents` 天賦のレベル増減、`affinity` 好感度の増減、`requires` この段階の修練に必要な条件 (下に説明) |
| `bonus` | 能力値加成 (今のレベルに応じて常にかかる上乗せ)。能力値ごとにレベル1〜最大の値を表で書く。秘笈の画面の「能力値加成」欄にも出る |

修練の条件は、段階ごとに `requires` で付ける。書き方は `when` と同じ。条件は本編の秘笈と同じく修練の画面に出て、満たすまでその段階の修練はできない。

```json
{ "points": 2, "stats": { "m-sword": 4 },
  "requires": { "items": [
    { "left": { "affinity": "lsa_test" }, "op": ">=", "right": 7 },
    { "logic": "OR", "items": [
      { "left": { "stat": "literacy" }, "op": ">=", "right": 30 },
      { "left": { "special": "lsa_letter" }, "op": ">", "right": 0 }
    ] }
  ] } }
```

修練の画面に出せる形に限られるので、`left` は `stat` `affinity` `talent` `book` `misc` `special` のどれか、`right` は数値にする。入れ子にできるのは、上の例のような「かつ」の中の「または」だけ。

- 名前などは `Book/Title|Name|Desc/<id>`、アイコンは `books/<id>.png` (公式 312x300)。入手の表示の文 `Story/M_Add_Book_<id>` を書かなければ、名前から「秘笈《…》を獲得した」を作る。
- 本編の能力値加成は曲線 (レベル÷最大 の割合で読む) なので、伸びが一定にならないことがある。アドオンは表の値が各レベルでちょうど出る折れ線に直して渡す。
- 加成を持てる能力値は、本編に「〜加成_秘笈」がある13種 (`m-sword` `m-fist` `m-projectile` `dexterity` `internal` `stamina` `life` `literacy` `talking` `poison-resistance` `paralysis-resistance`、防禦、攻撃爆撃)。
- 秘笈の画面の欄は最大8行 (加成の数 + レベルアップで上がる能力値の種類)。超える加成は切り捨てる。
- 複製元のレベルデータ・能力値加成・入手時の任務処理・分冊は持ち込まない。
- 主人公の絶招は秘笈と無関係 (本編の共通の仕組み) なので、秘笈で新しい絶招は覚えられない。技は最終レベルで天賦を付ける形で与える。

### 周回の引き継ぎ (繼承人際)

追加キャラは、周回の引き継ぎ画面「繼承人際」(天命点で好感度を上げる) に公式25人の後ろへ並ぶ。外すにはキャラの定義に `"inherit": false`。

### items (雑物・貴重品)

所持品を増やす。所持品の画面・入手の表示・セーブは本編の処理。

```json
"items": [
  { "id": "lsa_tea", "kind": "misc", "cost": 20 },
  { "id": "lsa_letter", "kind": "special" }
]
```

| 項目 | 意味 |
|---|---|
| `id` | 品の ID |
| `kind` | `misc` 雑物 (既定) / `special` 貴重品 |
| `base` | 絵と値段を借りる本編の品の ID (同じ種類のもの)。省略すると `items/<id>.png` だけを使う |
| `cost` | 値段。省略すると `base` の値段、`base` も無ければ 0 |

- 名前などは、雑物なら `Misc/Title|Name|Desc/<id>`、貴重品なら `Special/Title|Name|Desc/<id>`。絵は `items/<id>.png` (公式 312x300)。
- Lua: 増やすのは `statmodifymanager.AddMisc("<id>", 数)` と `AddSpecial("<id>", 数)`、1つ減らすのは `RemoveMisc("<id>")` と `RemoveSpecial("<id>")`。画面の表示は別の命令で、`mainui.DisplayItemMessage("misc", "add", "<id>")` と書く (貴重品なら `"special"`、手放したときは `"remove"`)。
- 持っている数は、条件の `{ "misc": "<id>" }` か Lua の `lsa.misc("<id>")` で読む。
- アドオンを外した状態でセーブを読むと、足した品は無視される。

### developments (鍛冶場・錬丹房の開発項目)

鍛冶場の武器・暗器・罠・防具と、錬丹房の毒・薬を足す。本編の項目を複製し、名前・絵・レベル・上がる数値を差し替える。開発と強化の画面・費用・セーブは本編の処理。

```json
"developments": [
  {
    "id": "lsa_blade",
    "base": "Melee_10",
    "points": [5, 10, 15, 20, 25],
    "cost": 40,
    "sect_level": 1,
    "effects": { "attack": 30, "attack_dice": 10, "battle_damage": [30, 35, 40, 50, 60], "battle_critical": 0.2 },
    "from": [
      { "id": "Melee_01", "level": 3, "when": { "items": [ { "left": { "flag": "lsa_met" }, "op": "=", "right": 1 } ] } }
    ]
  },
  {
    "id": "lsa_tea_roast",
    "base": "Medi_01",
    "points": [10],
    "from": [ { "id": "Medi_01" } ],
    "gives": [ { "id": "lsa_tea", "count": 3 } ]
  }
]
```

| 項目 | 意味 |
|---|---|
| `id` | 項目の ID |
| `base` | 複製元の本編の項目の ID。種類 (毒術 `Poison_…`、煉丹 `Medi_…`、平射 `Knife_…`、拋射 `Ball_…`、陷阱 `Trap_…`、武器 `Melee_…`、防具 `Cloth_…`) と、集団戦での武器の見た目と動きは `base` と同じになる |
| `points` | レベルごとに必要な点数の並び。並べた数がレベルの最大になる |
| `cost` | 1点あたりの費用。省略すると `base` のまま |
| `sect_level` | 必要な門派規模 (1〜5)。省略すると `base` のまま |
| `effects` | 上がる数値 (下の表)。省略すると `base` のまま。書くと、書いた数値だけが上がる |
| `from` | どの項目から開発できるか。`id` は本編の項目か `developments` で足した項目、`level` はその項目に必要なレベル (既定 0)、`when` は条件 |
| `gives` | レベルが最大になったときにもらえる雑物の `id` と数 `count` (既定 1)。省略すると `base` のまま |

`effects` に書ける数値と、本編の項目が最大のレベルで持つ値の範囲:

| 名前 | 上がるもの | 本編の範囲 |
|---|---|---|
| `attack` / `attack_dice` | 決闘の捅人のダメージ / 骰子 | 10〜100 / 5〜40 |
| `weapon` / `weapon_dice` / `weapon_hit` | 決闘の暗器のダメージ / 骰子 / 命中 | 10〜80 / 10〜20 / 8〜25 |
| `poison` / `paralysis` | 決闘の血毒 / 神経毒 | 20〜50 / 20〜40 |
| `poison_resist` / `paralysis_resist` | 決闘の抗毒 / 抗麻 | 15〜35 |
| `block` / `health` | 決闘の備揍で減らすダメージ / 体力 | 25〜70 / 300〜500 |
| `battle_damage` / `battle_critical` | 集団戦の武器のダメージ / 会心率 (1 で 100%) | 10〜120 / 0.1〜0.6 |
| `battle_range` | 集団戦の拋射の範囲 | 1.5〜1.7 |
| `battle_status` | 集団戦の平射・拋射で付く異常状態の種類の数 (2 まで) | 1〜2 |
| `battle_poison` / `battle_paralysis` | 集団戦で敵に付ける中毒 / 麻痺の強さ (6 まで) | 2〜3 |
| `battle_poison_resist` / `battle_paralysis_resist` | 集団戦の抗毒 / 抗麻 (5 まで) | 2〜3 |
| `battle_health` / `battle_regen` | 集団戦の体力 / 1秒ごとの回復 | 50〜200 / 3 |
| `battle_defence` / `battle_dodge` / `battle_reflect` | 集団戦の防御 (6 まで) / 回避 (5 まで) / 反射 (5 まで) | 2〜5 |
| `battle_speed` | 集団戦の移動の速さ (0.5 で 1.5倍) | 0.5〜0.6 |

- 数値を1つだけ書くと、最大レベルでその値になり、途中のレベルは一定の幅で増える。`[30, 35, 40, 50, 60]` のように `points` と同じ数だけ並べると、レベルごとの値を決められる。
- `battle_damage`・`battle_critical`・`battle_range`・`battle_status` は武器そのものの数値で、その武器を使っている間の攻撃にだけ使われる。`base` の項目が同じ数値を持っている場合だけ書ける。レベル0での値は `base` と同じ。
- それ以外の数値は、本編の項目で上がる分に足される。「まで」と書いた数値は、合計がそこで止まる。
- 名前と説明は `Equip/Name/<id>`・`Equip/Desc/<id>`、絵は `developments/<id>.png` (公式 520x520)。絵が無ければ `base` の絵を使う。

開発の画面では、`from` に書いた項目を使っているときに、次に進める項目として並ぶ。開発すると、本編と同じく前の項目はレベル0に戻り、使った点数と費用の9割が返る。足した項目から `from` の項目へは、いつでも戻れる。`when` が成り立たない間は、絵が黒い影になり、名前も隠れる。

煉丹の項目は、最大のレベルになると0に戻るので、何度でも作れて、そのたびに `gives` の雑物をもらえる。ほかの種類では、最大のレベルになったときにもらえる。

Lua から持たせることもできる。`from` を書かない項目は、この方法でだけ使える。

```lua
luamanager.SwapUpgradeItem("lsa_blade", 3)   -- 今の武器の代わりに、レベル3で持たせる (レベルは必ず書く)
luamanager.RestoreUpgradeItem("lsa_blade")   -- 前の武器に戻す
```

足した項目を使っているセーブを、アドオンやシナリオを外した状態で読むと、代わりに `base` の項目を使っている状態になる。

### battle_skills (集団戦の技能)

集団戦で使う技を足す。本編の技能を複製し、名前・絵・待ち時間・数値を差し替える。技の動きと、技を出すキャラの絵は複製元のもの。

```json
"battle_skills": [
  {
    "id": "lsa_skill_slash",
    "base": "player_1",
    "cooldown": 4,
    "when": { "items": [ { "left": { "development_level": "lsa_blade" }, "op": ">=", "right": 3 } ] }
  },
  { "id": "lsa_skill_shadow", "base": "sister1_1", "count": 5, "set": { "_damage": 30, "_castRadius": 3 } }
]
```

| 項目 | 意味 |
|---|---|
| `id` | 技能の ID。本編の技能と同じ ID は使えない |
| `base` | 複製元の本編の技能の ID (例: `player_1` 主人公がその場で二度攻撃する技、`sister1_1` 小師妹の分身が敵を攻撃する技) |
| `cooldown` | もう一度使えるまでの秒数。省略すると `base` のまま |
| `count` | 一度に続けて出す数 (1〜20)。省略すると `base` のまま |
| `when` | 技を覚える条件。省略した技は、Lua で覚えさせる |
| `set` | 技の数値の上書き。例の `_damage` はダメージ、`_castRadius` は攻撃が届く半径 |

- 名前と説明は `BattleSkill/Name/<id>`・`BattleSkill/Desc/<id>`、絵は `battle_skills/<id>.png` (公式 66x172)。絵が無ければ `base` の絵を使う。
- `set` で変えられる数値は技能ごとに違い、ダメージを変えられない技能もある。[公式データの書き出し](#公式データの書き出し-exportreference) で、技能ごとの項目と本編の値を調べられる。
- 大師兄の技 (`brother1`) を複製しても、画面いっぱいに出る本編の演出は付かない。
- `when` を書いた技は、集団戦の前に条件が成り立っていれば、4つある技の枠へ自動で入る。枠が埋まっていれば、準備の画面で入れ替えて使う。
- 足した技を選んでいるセーブを、アドオンやシナリオを外した状態で読むと、その枠は空きになる。

自分のシナリオから集団戦を始めるときは、本編と同じ順に書く。

```lua
luamanager.ResetBattleSkill()                             -- 枠を空にして、条件が成り立つ技だけを入れ直す
luamanager.SetPlayerBattleSkill("lsa_skill_shadow", 1)    -- when の無い技を覚えさせて、空いている枠に入れる
luamanager.SetCurrentStoryScript("lsa_test_battle_after") -- 終わった後に流すシナリオ
luamanager.ChangeScene("Battle", "5003_01", "Story")      -- 5003_01 は本編の集団戦 (茶館の前のけんか)
```

枠に入れずに、準備の画面で選べるようにするだけなら、`luamanager.SetBattleSkillActive("<id>", 1)` と書く。どちらも、`ResetBattleSkill` より前に書くと取り消される。

### achievements (風雲史)

講經堂の風雲史に項目を足す。

```json
"achievements": [ "lsa_ach_tea" ]
```

- 題名・本文は `Library/Title/<キー>`・`Library/Desc/<キー>`、絵は `achievements/<キー>.png` (公式 256x256)。
- Lua: `runwait(statmodifymanager.AddAchievementLib("<キー>"))`。画面の表示は初めてのときだけ出る。
- ゲーム内の記録だけで、Steam の実績には出ない。

### conditions (名前付きの条件)

条件に名前を付けると、Lua から `checkpointmanager.Condition("名前")` で判定できる。他の条件の中で `{ "condition": "名前" }` と書いて使うこともできる。本編と同名の条件があれば本編を優先する。

```json
"conditions": {
  "lsa_test_close": { "items": [ { "left": { "affinity": "lsa_test" }, "op": ">=", "right": 17 } ] }
}
```

### switches (番号を返す分岐)

条件を上から順に調べ、最初に成り立ったものの番号を返す。Lua から `checkpointmanager.Switch("名前")` で呼ぶ。

```json
"switches": {
  "lsa_test_greeting": {
    "cases": [
      { "when": { "items": [ { "left": { "condition": "lsa_test_close" }, "op": "=", "right": 1 } ] } },
      { "when": { "items": [ { "left": { "misc": "lsa_tea" }, "op": ">", "right": 0 } ] } }
    ]
  }
}
```

| 項目 | 意味 |
|---|---|
| `cases` | `{ "when": 条件, "result": 番号 }` の並び。`result` を省略すると、上から 1、2、3… |
| `else` | どれも成り立たないときの番号。省略すると `cases` の数 + 1 (上の例なら 3) |

本編の分岐と同じ名前を付けると、本編の分岐を変えられる。`cases` のどれかが成り立ったときだけ自分の番号を返し、成り立たなければ本編の結果になる (`else` を書いた場合は、本編の結果を使わない)。

### dice (サイコロ判定)

本編と同じサイコロの画面を出し、出目と加算の合計で結果を決める。

```json
"dice": [
  { "id": "lsa_tea_brew",
    "adds": [ { "stat": "cook" }, { "affinity": "lsa_test", "rate": 0.5 } ],
    "results": [ ">=60", "<60" ] }
]
```

```lua
local result = lsa.dice("lsa_tea_brew", { "香りよくいれられた", "渋くなってしまった" })
if result == 1 then
```

| 項目 | 意味 |
|---|---|
| `id` | 判定の ID。画面の見出しは `DiceHeader/<id>` |
| `sides` | 出目の最大。既定は 99 (0〜99 が出る) |
| `adds` | 出目に足すもの。`stat` `affinity` `talent` `flag` のどれかと、掛ける倍率 `rate` (既定 1。負の値で引く)。`"hide_zero": true` なら、0 のときは画面の内訳に出さない |
| `results` | 合計の範囲。上から順に調べて、最初に当てはまったものが結果になる。2〜4個。どれにも当てはまらなければ最後の結果 |

- `lsa.dice` の2番目には、結果ごとに画面へ出す文を `results` と同じ順・同じ数で書く。`Story/<文>` というキーが `text.<言語>.csv` にあれば、その訳が出る。
- 足す値は、好感度・天賦・フラグなら値 × `rate`。能力値は、画面に段階の名前が出るものだと、値の代わりに段階で決まる (中央の段階が 0、1段階ごとに 10 ずつ増減して、それに `rate` を掛ける)。
- 2周目以降は、遊ぶ人が画面のボタンで出目の範囲を -50〜50 か 50〜150 に変えられることがある (本編の特典)。加算でも範囲の外へ出るので、`results` は合計が 0 未満や 100 以上でもどれかに当てはまるように書く。
- フラグを足すときは、内訳に出す名前を `Flag/Name/<フラグ>` に書く。能力値のうち、`cook` のように公式の名前が無いものは `PlayerStat/<能力値>` に書く。

### Lua で使える追加の関数 (lsa)

どのシナリオの Lua からも、表 `lsa` の関数を使える。公式シナリオに差し込んだ Lua からも使える。

| 書き方 | 返すもの |
|---|---|
| `lsa.affinity("brother4")` | 好感度 |
| `lsa.<種類>("ID")` | 条件の値と同じもの。種類は `flag` `affinity` `stat` `misc` `special` `book` `book_level` `talent` `development` `development_level` `achievement` `condition` |
| `lsa.time()` | 年, 月, 旬 の3つ。`local year, month = lsa.time()` のように受け取る |
| `lsa.dice("判定ID", { "文", … })` | [サイコロ判定](#dice-サイコロ判定) の結果 (1〜) |
| `lsa.voice("名前")` | なし。次の台詞で [声](#台詞の声-voices) を鳴らす |
| `lsa.set_title_partner("ID")` | なし。[タイトル画面](#タイトル画面-title_screen) で主人公の隣に出すキャラを決める |

ID を間違えると 0 を返し、理由をログに出す (シナリオは止まらない)。

### 共通の Lua (lib/)

シナリオの中に `--@include 名前` とだけ書いた行を置くと、その行が `lib/<名前>.lua` の中身に置き換わる。よく使う関数を1か所にまとめられる。`story/`・`patches/`・`lib/` のどれからでも使える。

```lua
--@include lsa_common
lsa_talk("lsa_test", "smile")
say("うまい。")
```

台詞の `say("本文")` は、関数にまとめずにシナリオ側へ直接書く。`local function talk(text) say(text) end` のような関数から呼ぶと、既読の記録に使うキーが自動で付かない。

## 作る人向けの道具 (LoMScenarioTool)

ゲームのフォルダの `LoMScenarioTool/LoMScenarioTool.exe` (Windows 標準の .NET Framework 4.7.2 で動く)。

| 使い方 | すること |
|---|---|
| exe をダブルクリック | `BepInEx/plugins/LoMScenarioAddon/scenario` を探して検査 |
| scenario フォルダを exe にドラッグ＆ドロップ | そのフォルダを検査 |
| `LoMScenarioTool check <フォルダ> [--info] [--reference フォルダ]` | 検査。`--info` で念のための情報 (本編の名前とみなしたもの、音の大きさ、訳の抜けの件数) も出す。`--reference` は公式データの書き出し先が別の場所にあるときに指定する |
| `LoMScenarioTool pack <フォルダ> [--out 名前.zip] [--bepinex BepInEx フォルダ] [--force]` | 検査して、ゲームのフォルダに上書きで展開できる配布用 zip を作る。エラーがあれば作らない |

検査すること:

- `scenario.json` の読み取りと、定義から参照しているシナリオ (`story/*.lua`)・差し込む Lua (`patches/*.lua`)・共通の Lua (`lib/*.lua`) の有無
- 条件の書き方 (`logic`・`op`・値の種類・日付)、条件が自分自身を参照していないか
- 決闘のイベントで指定した絵・シナリオ・フラグ・効果・話し手の顔の絵の有無、`end` の後に書いた項目
- Lua の構文 (ゲームと同じ MoonSharp で読む)
- Lua から渡している名前: キャラ・表情の絵・背景・イベント CG・CG 画面・動画・声・地図の地点・エンディング・死亡・決闘・シナリオ・曲・効果音・天賦・秘笈・雑物・貴重品・開発項目・集団戦の技能・風雲史・フラグ・条件・分岐・サイコロ判定・テキストキー
- サイコロ判定の範囲の抜け、決して出ない結果、Lua に書いた文の数
- 開発項目と集団戦の技能の、`base` に無い数値、種類の違う項目や届かないレベルを書いた `from`、手に入れる方法・覚える方法の抜け
- 必要なテキスト (名前・肩書き・紹介・天賦・秘笈・効果・持ち物・開発項目・集団戦の技能・サイコロの見出し・図鑑) が既定の言語にあるか、CSV の重複・カンマの入れ忘れ
- 画像の大きさ (本編と違えば警告)、PNG として読めるか
- 音源 (wav・ogg・mp3) が読めるか、展開後の大きさ。動画の形式と、音が入ったままになっていないか
- 使われていないファイル

本編の名前 (本編のシナリオ・天賦・曲など) は、公式データの書き出しが無ければ確かめられない。その場合は、このシナリオの ID と同じ接頭辞 (例: `lsa_`) で見つからない名前だけ、打ち間違いの疑いとして警告する。

`pack` の zip には `BepInEx/patchers|plugins/LoMScenarioAddon/`（DLL・ライセンス一式・`Source/` は scenario の入っている導入先から取る）と `scenario/` の中身が入る。旧版でライセンスやソース ZIP がない場合は、新しい配布 ZIP から導入し直す。DLL を改変した場合は対応するソース ZIP も更新する。独自シナリオの利用条件は制作者が別途記載する。サンプルを流用する場合は [ライセンスの適用範囲](licensing.md) に従う。作業用のファイル (`.psd` `.clip` `.kra` `Thumbs.db` `.` で始まるものなど) は入れない。名前は `<id>-<version>.zip` (`scenario.json` の `"version"`、無ければ日付)。

### 公式データの書き出し (ExportReference)

公式シナリオの本文と、公式の名前の一覧を、自分のゲームから書き出せる。`patches` の目印を探すときや、天賦・持ち物・フラグなどの ID を調べるときに使う。

1. ゲームを終了して、`BepInEx/config/lom.scenarioaddon.cfg` の `[Debug]` で `ExportReference = true` にする。
2. ゲームを起動し、セーブを読んで会話の画面に入る。書き出しが終わると、設定は `false` に戻る。
3. `BepInEx/LoMScenarioAddon/reference/` に、`story/<シナリオ名>.lua` と `names.csv` (種類・ID・名前・開発者の覚え書き) ができる。公式キャラの表情・動画・地図の地点の名前も入る。開発項目 (`development`) と集団戦の技能 (`battle_skill`) の覚え書きには、本編の値が `developments`・`battle_skills` と同じ書き方で入る。

決闘の設定は決闘の画面にしかないので、別の設定で書き出す。`ExportDuelReference = true` にして決闘を始めると、同じフォルダに `names_duel.csv` ができる。入るのは、本編の決闘 (`duel`)・敵 (`enemy`)・決闘に顔の絵があるキャラ (`duel_character`)・決闘の背景 (`duel_background`)・効果 (`effect`)・効果の部品 (`effect_unit`) の名前。効果の部品の覚え書きには、`set` で書き換えられる項目と今の値が入る。

LoMScenarioTool は、ゲームのフォルダにある書き出しを自動で見つけて、検査に使う。差し込みの目印が公式シナリオにあるか、差し込んだ後の Lua の構文が正しいか、書いた ID が本編にあるかまで確かめる。見つからない公式の名前は警告になる。

書き出したものはゲームの著作物なので、自分のシナリオを作る資料としてだけ使い、配布物に入れたり公開したりしない。`scenario/` の外に置かれるので、`pack` の zip には入らない。ゲームが更新されたら書き出し直す。

## 確認用のキー操作

既定では無効。`BepInEx/config/lom.scenarioaddon.cfg` でキーを割り当てる。

| 設定 | 動作 |
|---|---|
| `TestStoryKey` (例: `Home`) | 自由行動の画面で、`TestStoryName` のシナリオ (既定 `lsa_test_meet`) を始める |
| `ToggleActiveKey` (例: `End`) | 追加キャラ全員の「出会い済み」(Active) を切り替える。ステータス画面を開き直すと反映 |

F キーは日本語化 MOD (ルビ F5〜F7、フォント F7〜F12) と Binarizer (F1〜F6)、Ctrl は会話スキップが使うので避ける。

LoMアシスタント併用時は、その画面や入力欄・キー割当を操作している間、上の確認用キーは反応しない。アシスタントと同じキーを割り当てた場合も、アシスタント側を優先する。設定値は自動変更しない。

結果は `BepInEx/LogOutput/LoMScenarioAddon/Addon.log` に出る。好感度・出会い状態の変化などの詳細を確認するときは、[ログ設定](../README.md#ログ設定)で `Mode = Debug` を選んでからゲームを起動する。既定では10秒ごとに未保存分をまとめて保存し、エラーと正常終了時には間隔を待たず保存する。
