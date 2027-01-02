# LoMScenarioKit

『活俠傳』（Legend of Mortal）に新しい人物や物語を追加できます。たとえば、裏山で出会った相手を訪ね、好感度によって会話を変えたり、決闘の勝敗で結末を分けたりできます。

| やりたいこと | 最初に開くもの |
|---|---|
| ゲームで追加シナリオを遊ぶ | [アドオンの導入手順](#導入) |
| 台詞を書いて画面で確認する | [エディターの操作ガイド](docs/native-editor.md) |
| キャラを追加する、イベントの発生条件を決める | [シナリオ制作ガイド](docs/scenario-guide.md) |
| ソースからビルドする | [開発手順](docs/development.md) |

## エディターで物語を作る

配布版のエディターは `lom-editor.exe`（Windows 以外は `lom-editor`）を起動します。Linux・macOS・WSL でソースから起動する場合は、[必要なツール](docs/native-editor.md#起動する)をそろえ、リポジトリ直下で `./editor` を実行します。

「ファイル」メニューから、試したいサンプルを選びます。どちらも編集用のコピーが開きます。

- **サンプルから始める**。「裏山でひと休み」で趙活と大師兄の台詞を変え、選択肢の先まで再生できます。
- **追加キャラのサンプルから始める**。「霍月英との出会い」で、紹介カードや9種類の表情、能力値による分岐を確認できます。

ゲームで試すには、[Addonへ書き出す](docs/native-editor.md#addonへ書き出す)手順で章を Lua に変換し、LoMScenarioTool で検査します。下の導入手順で使う ZIP には、ゲーム用に別の[サンプル](sample/scenario/)が入っています。

## 導入

対象は Windows 版の活俠傳（Unity Mono・64bit）です。BepInEx 6 の **Unity Mono / Windows x64** 版を使います。

[実機で確認した環境](docs/release-checks.md)はアドオン 2.5.04、BepInEx `6.0.0-be.789`、日本語化 MOD v2.5 です。日本語化 MOD なしでの動作は未確認です。アドオンはゲーム本体の DLL を書き換えません。

BepInEx 未導入の場合は、[公式ビルド配布ページ](https://builds.bepinex.dev/projects/bepinex_be) と [Unity Mono の導入手順](https://docs.bepinex.dev/v6.0.0-pre.1/articles/user_guide/installation/unity_mono.html) を参照し、ゲームフォルダに導入して一度起動します。すでに日本語化 MOD などで導入済みなら、その環境の版をログで確認してください。BepInEx 本体はこのアドオンの ZIP には含まれません。

1. ゲームを終了します。
2. 配布用の `LoMScenarioAddon-<版>.zip` を、`Mortal.exe` があるゲームフォルダに展開します。ソースから配布用 zip を作る場合は [ビルド手順](docs/development.md#ビルド) を参照してください。
3. 次の配置になっていることを確認して、ゲームを起動します。

```text
ゲームフォルダ/
  BepInEx/
    patchers/LoMScenarioAddon/LoMScenarioAddon.Patcher.dll
    plugins/LoMScenarioAddon/
      LoMScenarioAddon.dll
      scenario/
        scenario.json
        story/
        ...
  LoMScenarioTool/             シナリオ制作者用。遊ぶだけなら不要
  LoMScenarioAddon-docs/       説明書・ライセンス
```

## サンプルの遊び方

1. 自由行動で裏山の「修練」を選びます。イベント抽選で、試作キャラ2人の登場シナリオが発生します。登場イベントは一度きりです。
2. 出会った後に裏山をクリックすると、追加キャラとの訪問メニューが開きます。その場所で本編のイベントが始まる場合は、そちらへ進みます。
3. 訪問メニューから雑談や手合わせなどを試せます。

登場イベントは抽選です。同梱サンプルは確認しやすいよう重みを高く設定しています。
任意のシナリオを直接起動したい場合は、[確認用のキー操作](docs/scenario-guide.md#確認用のキー操作) を参照してください。

## 更新・シナリオの入れ替え

1. ゲームを終了します。
2. 現在の `BepInEx/plugins/LoMScenarioAddon/`（自作シナリオを含む）をゲームフォルダの外へコピーして退避します。
3. ゲーム内の `BepInEx/patchers/LoMScenarioAddon/`、`BepInEx/plugins/LoMScenarioAddon/`、`LoMScenarioTool/`、`LoMScenarioAddon-docs/` を削除してから、新しい ZIP を展開します。これで旧版の素材が残るのを防げます。`BepInEx/config/lom.scenarioaddon.cfg` はそのまま使えます。
4. 自作シナリオを使う場合は、同梱の `scenario/` を削除して、退避した自作の `scenario/` をフォルダごと戻します。

シナリオだけを入れ替える場合も、退避後に `scenario/` をフォルダごと交換してください。読み込むシナリオフォルダは1つです。複数パックを上書きしても自動で統合されません。

## 動かないとき

| 症状 | 最初に確認すること |
|---|---|
| アドオンが読み込まれない | [配置図](#導入)と照らし合わせ、両方の DLL と `scenario/scenario.json` の位置を確認します |
| 登場イベントが起きない | 対象の場所と行動、出会い済みかどうかを確認します。抽選に外れる場合もあります |
| 台詞や画像を変更しても反映されない | ゲームに配置したフォルダを [LoMScenarioTool](docs/scenario-guide.md#作る人向けの道具-lomscenariotool) で検査します |
| 専用ログが見つからない | `BepInEx/LogOutput.log` で読み込みエラーと `Dedicated log` を検索します |

## 言語設定

初回起動後に作られる `BepInEx/config/lom.scenarioaddon.cfg` の `[Text]` で設定できます。編集はゲームを終了してから行ってください。

```ini
[Text]
Language = auto
```

- `auto`（既定）: 日本語化 MOD (`LOM_JP_StringVault`) があれば日本語、なければゲームの言語を使います。
- `ja`・`zh-TW`・`zh-CN`・`ko` など: 指定した言語に固定します。
- シナリオに訳がない項目は、そのシナリオの既定言語（指定がなければ日本語）で表示します。

## 新しい版の案内

シナリオの作者が配布先の GitHub リポジトリを書いている場合だけ、タイトル画面へ入ったときに新しい版が出ているかを GitHub に問い合わせます。問い合わせは、ゲームを起動するごとに1度です。新しい版があれば画面の左下に案内が出て、押すと配布ページをブラウザーで開きます。ファイルのダウンロードや入れ替えはしません。

通信させたくないときは、`BepInEx/config/lom.scenarioaddon.cfg` で次のように設定します。

```ini
[Title]
CheckUpdate = false
```

## LoMアシスタントとの併用

2.5.03からLOMAssistant 2.6.1との任意連携に対応します。アシスタントがなくても動作します。

- 訪問イベントは通常行動の開始時に処理し、アシスタントが使う場所クリックの処理には割り込みません。
- アシスタントが候補一覧を作る前に追加イベントを登録し、追加シナリオのLua本文をプレビューへ渡します。公式シナリオはアシスタントの読み込みに任せます。
- アシスタントの画面・入力欄・キー設定を操作している間は、アドオンの確認用キーを抑えます。同じキーを両方に設定した場合もアシスタント側を優先します。キー設定自体は変更しません。

アシスタントのDLL・設定・ログ出力先は変更しません。連携先のAPIが変わった場合は専用ログに警告し、取得できない連携を見送ります。入力状態を読めない場合は、誤操作を避けるためアドオンの確認用キーを止めます。実ゲーム上の併用動作、アシスタントの随時セーブからの追加シナリオ復元は未検証です。

## ログ設定

起動時のキャラ登録は Patcher.log、ゲーム中の動作は Addon.log で確認できます。

- `BepInEx/LogOutput/LoMScenarioAddon/Addon.log`：プラグイン本体
- `BepInEx/LogOutput/LoMScenarioAddon/Patcher.log`：起動前のキャラID登録

初回起動後に作られる `BepInEx/config/lom.scenarioaddon.logging.cfg` を、ゲームを終了してから編集します。パッチャーとプラグインで同じ設定を使います。

```ini
[Logging]
Mode = Play
PlayFlushSeconds = 30
DebugFlushSeconds = 10
```

| モード | 記録する内容 | まとめて保存する間隔の既定値 |
|---|---|---|
| `Play` | 起動・登録・イベント開始などの通常情報、警告、エラー | 30秒 |
| `Debug` | Playの内容に加え、好感度・出会い状態の変化、訪問条件の不一致、既読用キーへの変換件数 | 10秒 |

間隔は1〜300秒の整数で設定できます。新しいログが無い間は書き込みません。エラー、正常終了、パッチャーの処理終了時は間隔を待たず保存します。待機中のログが約64Ki文字に達した場合も保存します。強制終了した場合、最後のまとめ保存からの記録が失われることがあります。

各ファイルは5MiBを超える前、または次の起動時に世代を切り替え、`.1`・`.2`の過去2世代を残します。極端に長い1件のメッセージは16Ki文字で省略し、`[truncated]`と記録します。

通常時、自作アドオンのメッセージは共通の`LogOutput.log`やUnityの`Player.log`には転送しません。専用ファイルへ保存できない場合は、理由を通知して、その起動中はBepInExのロガーへ切り替えます。BepInEx自身が出すプラグインの読み込み状況・例外などは、引き続き共通ログに出ます。

この設定は本体や日本語化MODのログには影響しません。`-nolog`はUnity全体のログ保存を止める別の設定で、アドオンの専用ログには影響しません。

## 外し方

**追加した決闘の開始時に作られたオートセーブは、アドオンを外すと決闘設定が見つからず進行が止まる恐れがあります**。外す前に、決闘以外の場面で保存したセーブを用意してください。
アドオンを外したままゲームを遊ぶと、追加したエンディング・死亡エンディング・CG・風雲史を見た記録は消えます。アドオンを入れ直しても戻りません。

自作シナリオを残す場合は、先に `scenario/` をゲームフォルダの外へコピーしてください。

ゲームを終了して、次のフォルダを削除します。

- `BepInEx/patchers/LoMScenarioAddon/`
- `BepInEx/plugins/LoMScenarioAddon/`
- `LoMScenarioTool/`（導入している場合）
- `LoMScenarioAddon-docs/`（導入している場合）

設定と記録も不要なら、`BepInEx/config/lom.scenarioaddon.logging.cfg`と`BepInEx/LogOutput/LoMScenarioAddon/`も削除できます。

追加キャラや追加した持ち物を含むセーブをアドオンなしで読むと、その ID は読み込み時に無視されます。
追加した武器などを使っていた場合は、元にした本編の項目を使っている状態になります。追加した集団戦の技を選んでいた枠は空きになります。
## 制作・開発の資料

- [シナリオ制作ガイド](docs/scenario-guide.md): キャラ・イベント・画像・音声などの定義、検査・配布、確認用のキー操作
- [コード・素材の由来の監査](docs/provenance-audit.md): 参考元・ライセンス・比較結果・公開する履歴の範囲
- [開発メモ](docs/development.md): 内部構成、ビルド、動作確認記録、未着手の機能
- [サンプルシナリオ](sample/scenario/): 定義ファイル・Lua・素材の実例

第三者ソフトウェアについては [同梱物の表記](THIRD-PARTY-NOTICES.md) を参照してください。

## ライセンス

コードは **GPLv3（バージョン3のみ）＋活俠傳との連携を認める追加許諾**、サンプルの素材・物語と説明文は **CC BY-NC-SA 4.0** です。Lua 内の台詞などのコンテンツと実行コードも区別します。コード自体には非商用制限を付けません。

適用範囲と再配布方法は [ライセンスの説明](docs/licensing.md)、正式な条件は [LICENSE](LICENSE) と [ゲーム連携の追加許諾](LICENSE-GAME-EXCEPTION.txt) を参照してください。第三者の権利と元のライセンスは維持します。
