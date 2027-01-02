---
type: guide
title: 開発と動作確認
---
# 開発と動作確認

ゲームに組み込むアドオンと、章を編集するエディターは別々にビルドします。両者の受け渡しには [scenario フォルダ](scenario-guide.md) を使います。以下のコマンドはリポジトリ直下から実行します。

## エディターを変更したとき

`tools/modkit/rust/` の下に、画面を担当する `lom-editor`、CLI の `lomc`、共通処理の `lom-core` があります。

```sh
cargo test --locked --manifest-path tools/modkit/Cargo.toml --workspace
./editor
```

起動方法は [OS 別の手順](native-editor.md#起動する)を参照してください。書き出しを変更した場合は、追加キャラのサンプルを新しいフォルダに書き出し、下の検査コマンドの `sample/scenario` をその出力先に置き換えてください。

## ビルド

必要なもの:

- .NET SDK 11（`dotnet --version` で確認。手元では 11.0.101）
- Python 3.9 以降（配布スクリプトは標準ライブラリのみ）
- 活俠傳のインストール済みファイル（現行64bit版）と BepInEx 6 Unity Mono / Windows x64
- 初回ビルド時の NuGet 接続（参照アセンブリと MoonSharp の取得）

ゲーム DLL はリポジトリに含めません。各自の導入先を指定して参照します。配布版は .NET Framework 4.7.2 向け、制作ツールの検査用ビルドは .NET 11 向けです。

Windows（PowerShell）:

```powershell
$env:LOM_GAME_DIR = 'D:\SteamLibrary\steamapps\common\LegendOfMortal'
python tools/build_release.py
```

Linux / WSL（.NET SDK を PATH に設定済みの場合）:

```bash
export LOM_GAME_DIR='/path/to/LegendOfMortal'
python3 tools/build_release.py
```

`--game-dir <場所>` でも指定できます。既存の `tools/build_release.sh` は同じ処理への入口で、PATH に dotnet がなければ `~/.dotnet/dotnet` を探します。

ビルドとサンプル検査がすべて成功すると `dist/package/` と `dist/LoMScenarioAddon-<版>.zip` を更新します。版は `Plugin.cs` の `BepInPlugin` から取ります。ビルド・検査が失敗した場合、以前の配布物は残りますが新しい版として更新されません。配布時は必ずコマンドの成功を確認してください。

公開版は対応する日本語化 MOD の系列に合わせ、Git タグ・`BepInPlugin`・ZIP 名を `2.5.00` の形式に揃えます。先頭の `2.5` は対応する日本語化 MOD v2.5、末尾の `00` はアドオンの更新番号です。同じ系列向けの更新は `2.5.01`、`2.5.02` と増やし、v2.6 対応時は `2.6.00` に戻します。日本語化 MOD の runtime の末尾（確認環境の `2.5.52` の `52`）には連動させません。末尾は最低2桁で表記します。BepInEx のログでは数値に正規化されて `2.5.0` と表示される場合があります。

### 確認用フォルダ

普段遊ぶ環境に自作 MOD を入れずに試すため、ゲームフォルダ内に確認用の `LoMDev/` を作ります（Windows / WSL）。

```bash
python3 tools/dev_instance.py setup
```

- ゲーム本体と日本語化 MOD は普段用の実体を共有します（ジャンクション）。その他の MOD は確認用には入りません。設定は初回だけ普段用から複製します。
- ゲームフォルダの `確認用で起動.bat` を開くと、`LoMDev/BepInEx` を使って起動します。Steam から起動すれば普段用のままです。
- セーブは普段用と確認用で分かれます。確認用のセーブは `LoMDev/saves/`（1つ前の状態は `saves-previous/`）にあり、初回だけ普段のセーブの写しから始まります。ゲームの保存先は1つなので、起動時に入れ替え、終了後に普段のセーブへ戻します。途中で画面を閉じた場合は、もう一度開くと先に戻します。念のため、起動前の普段のセーブの写しも `LoMDev/save-backup/` に5回分残します。
- 消すときは `python3 tools/dev_instance.py remove` を使います（確認用のセーブも消す場合は `--delete-saves`）。エクスプローラーなどで `LoMDev` を直接消すと、リンク先の日本語化 MOD まで消える恐れがあります。

`tools/build_release.py` に `--install` を付けると、ゲーム終了を確認し、`LoMDev/` 内の既存のアドオン・制作ツール・文書を `LoMDev/LoMScenarioAddon-backups/<日時>/` へ退避して導入します。普段用の `BepInEx` は変更しません。プロセス一覧を取得できない環境では導入を中止します。サンプルが導入されるため、自作シナリオは必要に応じて退避先から戻してください。

配布用の並び（ゲームフォルダからの相対パス）:

```text
BepInEx/patchers/LoMScenarioAddon/LoMScenarioAddon.Patcher.dll
BepInEx/plugins/LoMScenarioAddon/LoMScenarioAddon.dll
BepInEx/plugins/LoMScenarioAddon/LICENSE
BepInEx/plugins/LoMScenarioAddon/LICENSE-GAME-EXCEPTION.txt
BepInEx/plugins/LoMScenarioAddon/THIRD-PARTY-NOTICES.md
BepInEx/plugins/LoMScenarioAddon/licenses/
BepInEx/plugins/LoMScenarioAddon/Source/
BepInEx/plugins/LoMScenarioAddon/scenario/
LoMScenarioTool/
LoMScenarioAddon-docs/             README・制作ガイド・ライセンス
```

制作ツールだけを検査する場合、ゲーム DLL は不要です。

```bash
dotnet run --project src/LoMScenarioTool -c Release -f net11.0 -- check sample/scenario --no-pause
python3 -m unittest discover -s tests -v
```

背景読み込みの回帰テストもゲーム DLL なしで実行できます。Unity の表示確認とは別に、キャッシュ消去とコルーチンの実行順を再現します。

```bash
dotnet run --project tests/BackgroundLoading -c Release
```

Lua 判定の共有は、ゲーム DLL なしで実行できる回帰テストで確認します。

```bash
dotnet run --project tests/StoryResolution -c Release
```

`scenario.json` の読み取り、公式シナリオへの差し込み、検査ツールの判定も、ゲーム DLL なしで検査できます。

```bash
dotnet run --project tests/StoryDefs -c Release
```

音源の展開・SoundBank の組み立て・mp4 の読み取りと、画面と音の定義の検査も、ゲームの DLL なしで確かめられます。

```bash
dotnet run --project tests/Media -c Release
```

プラグインは、本編の非公開のフィールドや割り込む先のメソッドを名前で指定しています。名前の間違いやゲームの更新による変更はビルドでは分からないので、導入済みのゲームの DLL と突き合わせます。プラグインを先にビルドしてください。ゲームは起動しません。

```bash
dotnet run --project tests/GameMembers -c Release -- src/LoMScenarioAddon/bin/Release/LoMScenarioAddon.dll "$LOM_GAME_DIR"
```

決闘のイベントの条件の判定と、行う順番・途中のエラーの扱いも、ゲームの DLL の型だけを使って、ゲームを起動せずに確かめられます。

```bash
dotnet run --project tests/DuelEvents -c Release -- "$LOM_GAME_DIR"
```

開発項目で上がる数値の合計と、開発項目・集団戦の技能を使っているときのセーブの書き換えも、同じように確かめられます。

```bash
dotnet run --project tests/Growth -c Release -- "$LOM_GAME_DIR"
```

HarmonyX による割り込みと `__state` の後片付けは、導入済みの BepInEx の DLL を参照する別のテストで確認できます。`LOM_GAME_DIR` を設定してビルドし、生成した exe を Windows の .NET Framework 4.7.2 以降で実行してください。ゲーム本体は起動しません。

```powershell
dotnet build tests/StoryResolution.Harmony -c Release
.\tests\StoryResolution.Harmony\bin\Release\StoryResolution.Harmony.exe
```

専用ログのフィルター・バッファ・タイマー・終了・同時出力・世代管理・保存障害は、ゲームDLLなしで検査できます。

```bash
dotnet run --project tests/Logging -c Release -f net11.0
```

実際のBepInExを使った設定読み込みと共通ログからの分離は、ゲームのパスを指定して検査します。Unityの起動は不要です。

```bash
dotnet run --project tests/Logging.BepInEx -c Release -f net11.0 -p:GameDir='/path/to/LegendOfMortal'
```

仮画像・仮音声は `sample/scenario/` に用意済みです。再生成はビルドには不要です。画像生成には Pillow と日本語フォントが必要で、`LOM_PLACEHOLDER_FONT` でフォントのファイルパスを指定できます。音声生成は Python 標準ライブラリのみを使います。

確認用のキー操作は [シナリオ制作ガイド](scenario-guide.md#確認用のキー操作) を参照してください。公開前の検証項目は [配布確認](release-checks.md) にまとめています。

## 構成

| パス | 役割 |
|---|---|
| `src/LoMScenarioAddon.Patcher/` | プリロードパッチャー。起動前に `Mortal.Core.RelationshipStatType` へ ID を足す（メモリ上のみ。DLL ファイルは変更しない） |
| `src/LoMScenarioAddon/` | プラグイン本体 |
| `src/Logging/` | パッチャーとプラグインだけで共有する専用ファイル出力と設定。制作ツールからは参照しない |
| `src/Shared/` | パッチャー・プラグイン・制作ツールが共有する `scenario.json` の読み取り (`ScenarioManifest.cs`・`StoryDefs.cs`・`ScreenDefs.cs` など)、公式シナリオへの差し込みと `--@include` の処理 (`ScriptPatcher.cs`)、依存ライブラリなしの JSON 読み取り (`MiniJson.cs`) |
| `src/LoMScenarioTool/` | 制作ツール。検査 (`Validator*.cs`)、書き出した公式データの読み取り (`Reference.cs`)、mp4 の形式と大きさの読み取り (`Mp4Info.cs`)、配布用 zip の作成 (`Packer.cs`) |
| `src/ThirdParty/` | mp3 を展開する NLayer と、ogg を展開する NVorbis のソース (無改変)。プラグインと制作ツールに組み込む。取得元とハッシュは各フォルダの `provenance.json` |
| `sample/scenario/` | 試作キャラ `lsa_test`・`lsa_test2` の定義・テキスト・仮画像・登場シナリオ |
| `tools/make_placeholders.py` など `tools/make_*_placeholder.py` | 仮画像の生成スクリプト (Pillow) |
| `tools/make_media_placeholders.py` | 画面と音の見本に使う仮の曲・声・動画・画像の生成スクリプト (Pillow と ffmpeg) |

### プラグインのファイル別の役割

| ファイル | 役割 |
|---|---|
| `CharacterRegistry.cs` | 好感度データ (`RelationshipStat`) を作って `RelationshipData` に登録し、画像を割り当てる |
| `Patches.cs` | シナリオ読み込み (`LuaManager.ExecuteLuaScript`)、会話シーンのキャラ定義 (`StoryCharacterConfig.Get`) と立ち絵 (`StoryCharacterController.LoadPortrait*`)、社交パネルへのボタン複製 (`SocialStatPanel.Awake`)、公式に訳が無いキーだけテキストを埋める (`LeanLocalization.GetTranslationText`) |
| `PositionEvents.cs` | `flags` を本編のフラグ一覧に足し、`events` から本編と同じクラス (`PositionEventData` / `ConditionResultItem` / `StatCompareItem` / `StatValueReference`) を組み立てて、場所の抽選 (`CheckPointManager.Position`) の候補一覧に追加する |
| `StoryTextKeys.cs` | 既読判定のため、シナリオの `say("本文")` を読み込み時にキー付き (`GetStoryText`) へ変換し、本文をテキスト表に登録する |
| `Books.cs` | 秘笈。本編の秘笈を複製して `ItemDatabase.Books` に登録し、レベルデータと能力値加成 (「〜加成_秘笈」への変換データ) を組み立てる |
| `Talents.cs` | 天賦。本編の天賦を複製して `PlayerStatManagerData.Talents` に登録する |
| `Developments.cs` | 鍛冶場・錬丹房の開発項目。本編の項目を複製して一覧に足す。上がる数値は、本編が合計を求めるところ (`StatConvertCollectionData.GetSummary`) で加える |
| `BattleSkills.cs` | 集団戦の技能。本編の技能を、動きの部品 (`BattleSkillController`) ごと複製して一覧に足す |
| `SocialInheritance.cs` | 周回の引き継ぎ「繼承人際」に追加キャラの行を足す (`FateBonusPanel.InitSocial`) |
| `Duels.cs` | 決闘。決闘の場面の読み込み直後に本編の決闘設定と敵を複製して足す。追加キャラなら敵の絵 (`CombatEnemyController.SetData`)・状態パネル (`CombatCharacterStatusUI.Setup`) を差し替える |
| `DuelEvents.cs` | 決闘の途中のイベント。本編の決闘イベント (`CombatEventData`) の動作として自前のクラスを渡すので、割り込みは使わない |
| `Endings.cs` | エンディング。本編の分岐シナリオ `ch8_6_3_2` の Switch 直前に入れる自前ルートの判定を作る (差し込みは `StoryPatches.cs`)。講經堂のカード (`LibraryItemData`) を汗青書・奪命譜・結局CG・風雲史に登録する |
| `StoryPictures.cs` | イベント CG。`StoryPicture.Show`/`Hide` で `pictures/*.png` を本編と同じ演出で出す |
| `StoryBackgrounds.cs` | 背景読み込みコルーチンの実行直前に自前画像をキャッシュへ補充する。言語変更でキャッシュが消えても再表示できる |
| `StoryResolutionScope.cs` | 1回の Lua 読み込みで行った自作シナリオの判定を Binarizer 互換処理と共有する。完了・例外時に破棄し、入れ子では親の判定に戻す |
| `ScenarioSprites.cs` | 追加キャラの社交パネル用立ち絵・イベント CG を本編の Addressables 読み込みへ供給する。画像は `ScenarioContent` が所有し、ハンドルの解放では破棄しない |
| `Visits.cs` | 通常行動の `PositionController.ExecuteActivityAction` を包み、行動回数の更新後、シーン遷移前に行き先を訪問シナリオへ差し替える |
| `AssistantCompatibility.cs` | LOMAssistantの候補一覧・Luaプレビュー・確認用キーを任意連携。DLLへの必須参照や他MODの設定変更は行わない |
| `ScenarioConditions.cs` | `conditions` を Lua の `checkpointmanager.Condition(名前)` で判定できるようにする |
| `StoryPatches.cs` | `patches`。シナリオを始めるときに公式の本文を読み、目印の行に差し込んで流す。構文が崩れる差し込みだけを外す |
| `Missions.cs` | `missions`。始まる任務が無く、本編が自由行動の画面へ移る直前 (`SceneController.LoadFree`) に、日付と条件がそろった自動イベントを始める |
| `Checkpoints.cs` | `switches` と `dice`。分岐は本編の `CheckPointManager.Switch` の前に調べ、サイコロは本編と同じデータを組み立てて一覧に足す |
| `Items.cs` | `items`。雑物・貴重品を `ItemDatabase` に登録する |
| `LuaApi.cs` | Lua の表 `lsa`。条件の値の読み取りと、サイコロ判定の画面の手順 |
| `ReferenceExport.cs` | 設定 `ExportReference`・`ExportDuelReference`。公式シナリオの本文と公式の名前の一覧を手元に書き出す |
| `StoryCharacters.cs` | 会話シーン用のキャラ定義 (`StoryCharacterData`) を作り、立ち絵を Addressables を通さずに渡す。逆向きの絵があれば向きに応じて差し替える (`PortraitController.Show` / `SetupPortrait`) |
| `ScenarioContent.cs` | `scenario/` の背景 (`backgrounds/*.png`、`StoryBackgrounds` から供給) ・テキスト (`text.ja.csv`)・画像 (PNG → Sprite)・シナリオ (`story/*.lua`、毎回読み直す) を読む |
| `ScenarioAudio.cs` | 曲・効果音・環境音。wav は起動時に1つの SoundBank にまとめる。圧縮音源は `SoundLoader.cs` に渡す |
| `SoundLoader.cs` | 圧縮音源・台詞の声・動画の音を別のスレッドで展開し、1つずつ SoundBank にして読み込む。使っていないものはメモリから外す |
| `Audio/` | 音源の形式ごとの読み取り (`AudioFile.cs`・`WavFile.cs`) と、SoundBank の組み立て (`BankBuilder.cs`) |
| `Voices.cs` | 台詞の声。`LuaManager.GetStoryText` が呼ばれた後に、その台詞の声を鳴らす |
| `LineMark.cs` | 台詞の印。同じ `GetStoryText` の後に、このシナリオの台詞かどうかで絵を出し入れする |
| `Videos.cs` | 動画。`CgVideoPanel.Open` に渡された名前が自前の動画のときだけ、本編の処理の代わりに再生する |
| `OfficialPortraits.cs` | 公式キャラの表情。会話の画面にキャラを出す直前 (`StoryCharacterController.Setup`) に、本編の表情の一覧へ足す |
| `TitleScreen.cs` | タイトル画面。本編や他の MOD の処理には割り込まず、セーブにある隣のキャラの番号を見て、自前の絵を出し入れする |
| `MapPoints.cs` | 地図の地点。会話の画面に入ったときに、本編の地点を複製して足す |
| `Plugin.cs` | 起動処理と試作用のキー操作 |

## LoMアシスタントとの連携（2.5.03）

LOMAssistant 2.6.1のソースと導入済みDLLを確認。旧版では同じ`PositionController.OnPositionClick`への登録だけで競合警告が出ていた。訪問は`ExecuteActivityAction`が返す最初の内側のコルーチン（`UpdateActionValue`）で行動回数を更新した後、シーン遷移前に差し替える。外側・内側の待機と終了処理を保ち、行動回数の消費前に条件を判定しない。シナリオ判別のためにクリック時の`_scriptName`を消す必要がなくなる。

`BepInDependency("LOMAssistant", SoftDependency)`で任意の読み込み順だけを指定し、型・メソッドを実行時に探す。アシスタントの`GetPositionEvents`直前に対象の追加イベントを登録し、コピー済みの一覧に追加分が欠けている場合のみ、その場所のキャッシュを取り除く。元のメソッドが一覧とシナリオ接頭辞の対応を再生成する。`DataHelper.LoadLuaScript`にはアドオンの既存のシナリオ解決を使い、見つからない場合は元の取得へ委譲する。

入力状態のgetterは初期化時に取得する。確認用キーが実際に押されたときだけ、入力中・画面操作中・キー設定中か、アシスタントの現在の割当と重なるかを確認する。設定への書き込みは行わない。必須の入力情報を取得できない版では確認用キーのみ停止する。

実際のHarmonyXでアドオンの`Visits`と`AssistantCompatibility`を小さな代替オブジェクトへ適用し、Windowsの.NET Frameworkで検証する。引数を2つ渡すと、導入済みDLLを実行せずメタデータから連携先の署名、soft dependency、パッチ対象の重複も検査する。

```powershell
dotnet build tests/AssistantCompatibility -c Release -p:GameDir="J:\path\to\LegendOfMortal"
.\tests\AssistantCompatibility\bin\Release\AssistantCompatibility.exe "J:\path\to\LegendOfMortal" ".\src\LoMScenarioAddon\bin\Release\LoMScenarioAddon.dll"
```

## 圧縮音源と動画の再生（2.5.04）

ゲームは Unity の音声出力を切っていて、音はすべて Wwise から出る。Wwise の圧縮形式 (Vorbis など) の SoundBank を作るには Wwise のツールが要るので、ogg と mp3 は 16bit PCM に展開してから、wav と同じ形の SoundBank にする。

展開には NVorbis と NLayer を使う。どちらも C# だけで書かれた MIT ライセンスのライブラリで、ソースのまま組み込むので、配布する DLL は増えず、他の MOD が持つ同じ名前の DLL とも衝突しない。3分のステレオ音源を ffmpeg の結果と比べると、長さは同じで、先頭20秒の値の差は最大でも 16bit PCM の1段だった。

ゲームに付属する Mono で3分のステレオ音源を展開すると、ogg は約1.0秒、mp3 は約2.2秒かかった。そのまま読むとゲームが止まるので、展開と SoundBank の組み立ては別のスレッドで行い、メインスレッドでは Wwise への読み込みだけをする。曲と環境音は、シナリオの Lua に名前が出てきた時点で読み込みを始める。本編が先に鳴らそうとした場合は、読み込みが終わったところで、まだその曲のままなら鳴らし直す。

動画は、本編の `CgVideoPanel` と同じ `VideoPlayer` にファイルを直接渡して再生する。本編の処理は、再生の終わりの合図が来るまで待ち続ける。再生できない動画でシナリオが止まらないように、自前の動画では、準備に15秒かかるか、再生が10秒進まなければ、理由をログに出して先へ進む。

## 開発項目と集団戦の技能（2.5.04）

本編は、開発項目で上がる数値を、数値の種類ごとの一覧 (`StatConvertCollectionData`) を合計して求める。集団戦の一覧は集団戦の画面と一緒に読み込まれ、その読み込みの途中で使われる。後から一覧に足しても間に合わないので、合計を求める処理の結果に、足した項目の分を加えている。どの種類の一覧かは、入っている本編の項目の部品で見分ける。

集団戦の数値の一部は、本編が持つ段階ごとの表を引くのに使われ、表に無い段階になるとエラーで止まる。そのため、合計が表の範囲を超えないように上限を設けた。

セーブには、使っている開発項目と、選んでいる技能の ID が書かれる。本編は知らない ID を読むとエラーで止まるので、保存するときに、元にした本編の項目を使っている形と、空いている技の枠に書き換える。何を使っていたかは、本編が読み飛ばす行に残し、読み込んだ後に戻す。本編が開発項目を読む `PlayerStatManagerData.Load` には LOMAssistant が割り込んでいるので、戻す処理は、そのすぐ後に呼ばれる `ItemDatabase.Load` の後に置いた。

## Lua 判定の共有（2.5.02）

従来は `ExecuteLuaScript` のアドオン側の処理と、Binarizer の二重実行を防ぐ処理が、それぞれ自作 Lua の存在を確認していた。2.5.02 では1回の `ExecuteLuaScript` 呼び出しの間だけ、その判定結果を共有する。通常の公式・追加シナリオでは存在確認が2回から1回になる。

実行順を保つため2か所の割り込みは維持し、対象の `LuaManager` とシナリオ名が一致する場合だけ結果を再利用する。訪問から本編への復帰など未判定の経路や、別のパッチで名前が変わった場合は、従来の判定に戻す。Harmony の finalizer で結果を破棄し、例外時や本編処理を省略した場合も次の読み込みへ持ち越さない。入れ子の呼び出しが終わると親の判定へ戻る。

Lua 本文は従来どおり開始時にファイルから読む。次の読み込みでは再判定するため、ファイルの追加・編集・削除の反映は変わらない。シナリオフォルダを削除した後の継続動作を保証する変更ではない。Binarizer が見つからない環境では共有用オブジェクトを作らない。実ゲームの読み込み時間は未測定であり、体感速度の改善量は未確認。

## 専用ログの構成

`BufferedFileLog`はBepInExのSources/Listenersへ登録せず、アドオン専用ファイルを所有します。既存の`Plugin.Log`の呼び出し先をこのロガーへ変更し、パッチャーも同じ実装を使います。Unity/BepInEx全体の出力設定や他MODのロガーは変更しません。PlayはInfo以上、Debugは全レベルです。好感度監視・訪問不一致・既読キー変換件数をDebugに分け、Playでは好感度のログ用監視も省きます。

通常はメッセージをロック下のバッファへ追加し、バックグラウンドのタイマーで未保存分だけを書き込みます。Playは30秒、Debugは10秒が既定です。エラーと64Ki文字のバッファ上限では、その呼び出し中に保存します。`StreamWriter.Flush`まで行いますが、OSのキャッシュを強制的に永続化する操作は行いません。

プラグインの`OnApplicationQuit`/`OnDestroy`、パッチャーの`Finalizer`で未保存分とファイルを閉じます。終了とタイマーの競合、繰り返しの終了処理に対応します。実行中のファイルはロックファイルで所有し、別インスタンスが世代を移動しないようにします。各コンポーネントは5MiB以内の現行ファイルと2世代の履歴を保持します。

ファイル作成・書き込みに失敗した場合はタイマーを停止し、保存が確認できなかったバッチと以後のメッセージを既存のBepInExロガーへ渡します。途中まで成功していた場合、バッチの一部が重複する可能性があります。設定ファイルの読み書きに失敗した場合はPlay/30秒を使い、その理由を記録します。保存先・設定・制約は[READMEのログ設定](../README.md#ログ設定)を参照してください。

## 日本語化 MOD v2.5 環境への対応 (2026-10-16)

導入済み環境はゲーム Steam Build ID `25957922`、Windows x64、Unity `2020.3.49f1`、BepInEx `6.0.0-be.692`（commit `851521c`）、日本語化 MOD runtime `2.5.52` / 翻訳 `2026.10.15.378`。`Mortal.exe` の形式と起動ログで64bit化を確認した。過去の32bit環境（Build ID `20337760`）とは区別する。

0.14.0 の起動ログでは `Language = auto` が `ja` と判定される一方、`RelationshipStat._avatar` が存在しないためキャラ登録が中断していた。後続のフラグ・天賦登録に進めず、登場・訪問イベントの無効化と登録の毎秒再試行が発生していた。日本語化 MOD の検出名 `LOM_JP_StringVault` は維持されており、この例外は現行ゲームの画像取得方式との不整合による。

0.14.1 ではキャラの立ち絵を `_avatarAsset`（`AssetReferenceCache<Sprite>`）へ登録する。画像がある場合は起動中だけの GUID を発行し、Addressables の locator / provider から `avatar.png` の共有 Sprite を返す。社交パネルは本編の `AvatarReference.LoadSync()` を使う。画像が無い場合は空のキャッシュを渡し、null 参照による中断を防ぐ。イベント CG と画像の供給処理を共通化し、解放・再読み込み時も共有画像は破棄しない。

0.14.1 の実機ログでキャラ2人・フラグ4件・天賦2件・秘笈1件の登録完了、社交パネルへの2ボタン追加、訪問シナリオ開始まで確認した。ただし Save60 から裏山へ進むと黒画面で停止し、`StoryViewImage.LoadAsset` が null の Addressables キーを渡す例外が発生した。

現行ゲームの背景キャッシュは言語変更時に消去される。Awake 後に自前画像を一度だけ入れる方式では、その後の読み込みに使えない。0.14.2 では `LoadAsset` のコルーチンを包み、最初の `MoveNext` の直前に要求された自前背景だけを補充する。本編のコルーチンをその場で進めるため、コルーチン取得から実行までの間にキャッシュが消えても対応できる。公式背景の読み込み・待機・例外は本編へ委ねる。

現行 DLL のフィールド型、社交パネルの呼び出し経路、`AssetReference` の GUID 検証、ロードと解放の処理を確認した。v2.4 の過去の動作確認は下記に残すが、現行アドオンを旧ゲームへ導入した場合の互換性は未検証。

検証・導入状況:

- 現行ゲーム DLL を参照したパッチャー・プラグイン・Windows 向け制作ツールと .NET 8 検査ツールの Release ビルド: 警告0・エラー0。
- サンプルシナリオの検査: 警告0・エラー0。配布スクリプトの既存テスト8件も成功。
- 背景の回帰テスト: コルーチン実行前のキャッシュ消去、再読み込み、公式画像・待機オブジェクトの維持、例外伝播・中断時の破棄、未設定時の委譲を確認。
- `LoMScenarioAddon-0.14.2.zip` の生成成功。
- ゲーム終了を確認して0.14.2のプラグイン DLL のみ差し替え、旧 DLL と修正前ログを `LoMScenarioAddon-backups/` に退避した。導入先とビルド済み DLL の SHA-256 一致、既存シナリオ・設定30ファイルの不変を確認。
- 0.14.2 導入後、利用者が Save60 から裏山の訪問シナリオの読み込み成功と BGM の切り替えを確認した。13:30:42 起動のログではキャラ2人・フラグ4件・天賦2件・秘笈1件、社交パネルの2ボタン、`lsa_test_visit`、背景 `lsa_camp` と立ち絵の読み込みを確認。BepInEx の警告・エラー、Player.log の例外はいずれも0件だった。
- 公開版2.5.00は、実機確認済み0.14.2からプラグインの版番号のみを変更したもの。公開版の再ビルド・配布確認は [配布確認](release-checks.md#2026-10-16-の確認状況2500) に記録する。

実機での追加確認項目（上記の確認範囲以外）:

- 社交パネルの立ち絵、公式キャラとの切り替え、パネルを閉じて開き直したときの画像表示。
- 裏山の登場イベント、好感度・フラグのセーブとロード。
- イベント CG の表示・非表示・繰り返し表示とシーン遷移。

## 確認済み (2026-09-28, 日本語化 MOD v2.4 環境)

- キャラ一覧の拡張 (`IsDefined` / `TryParseByStringValue` / `GetStringValue` がすべて通る)
- Lua からの好感度増減、セーブ・ロードの往復 (`RelationshipSave.Key = "lsa_test"`)
- 社交パネルの33個目のボタン、顔アイコン・立ち絵・名前・肩書き・列伝の表示
- 試作 ID の無い古いセーブの読み込み
- 2人のキャラの同時追加 (社交パネル34人、掛け合い、2人分の紹介カード)
- 左右非対称の立ち絵: 右向きの絵があれば差し替え、無ければ自動反転
- 場所イベント: 裏山の修練 (`Back_Free_001`) の抽選に追加 → 当選して試作シナリオ → 2回目は本編のイベント (1回きり)。セーブ・ロード後も保たれる
- 自前のフラグの Lua からの設定とセーブ
- 訪問: 出会い済みで裏山をクリック → 雑談メニュー。好感度による選択肢の出し分け (`conditions`)、本来の行動 (`back_001`) への移行
- 周回の引き継ぎ: 新規ゲームの「繼承人際」に試作キャラ2人が並び、天命点での加算が反映される
- 天賦: 決闘に勝って `AddTalent` → 取得表示・人物画面・説明、ロード後も保持。決闘の敵に本編の天賦 (防御強化 Lv3) を持たせる
- イベント CG: `ShowPicture` (訪問の「旅の話」) と `ShowBigPicture` (エンディング) で自前の絵、フェード・消去も本編どおり
- CG 画面: `cgpanel.Open` で絵と縦書きの本文 (左の余白に並ぶ)、結局CG の一覧に記録
- 死亡エンディング: `ChangeScene("GameOver", ...)` で題名・本文 → タイトル、奪命譜に記録
- 背景: 訪問シナリオの背景を自前の `lsa_camp` に → 画面いっぱいに表示、立ち絵・会話も問題なし
- 秘笈: 入手 → 所持品・修練の画面 → 3段のレベルアップ (能力値・天賦) → 能力値加成の欄と実際の能力値、ロード後も保持
- 言語: `Language = zh-CN` で社交パネルの名前・肩書きが簡体字に切り替わり、簡体字に無いキー (列伝) は既定の日本語で出る。`auto` では日本語化 MOD を検出して `ja`
- 決闘: 訪問から手合わせ → 敵の4枚の絵・状態パネル・台詞・名前の差し替え、勝敗フラグ、戻り先での分岐。`enemy` / `rates` の反映 (口撃だけの重みにすると口撃ばかりになり、怒り状態では攻撃に切り替わる)
- エンディング: ルートフラグを立てて `ch8_6_3_2` を流す → 共通部分の後で自前エンディングへ → エンディングカード (挿絵・題名・本文) → 列伝の保存と列伝本文の表示 → タイトル
- 曲・効果音: 訪問で自前の曲がループ再生、効果音、本編の曲への切替、音量スライダーの反映、決闘の曲の指定、自由行動に戻ると本編の曲
- 自由行動からの登場シナリオ: 背景、立ち絵、表情差分 (`portraits/smile.png`)、名前入りの台詞、初登場の紹介カード、好感度の増減表示、自由行動への復帰

## 未着手

- 集団戦 (Battle) への追加キャラの登場 (敵が門派単位のアニメーション部品で組まれているため見送り)
- 新しい動きを持つ武器・集団戦の技能

配布スクリプトは、そのビルドのプロジェクトソースと MoonSharp 2.0.0 のソースを ZIP に同梱する。MoonSharp ソースの取得にはネットワーク接続が必要。ライセンスの適用範囲は [ライセンスと再配布](licensing.md) を参照。
