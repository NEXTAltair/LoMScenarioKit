# エディターで台詞を書いて再生する

初めてなら「裏山でひと休み」を開き、台詞を1行変えてみましょう。手順1〜6で、選択肢の先まで再生し、保存した台詞を開き直すところまで試せます。エディターの **F1** でも画像付きの手順を読めます。

配布版は `lom-editor`（Windows は `lom-editor.exe`）を起動します。ソースから使う場合は[起動手順](#起動する)を参照してください。音楽を聴くには [FFplay の準備](#プレビューの立ち絵と音楽)も必要です。

すでに作品がある場合は、[画面の使い方](#guiで編集する)、[共同編集](#json-cliで編集する)、[ゲーム用の書き出し](#addonへ書き出す)に進めます。

画像は日本語UIです。画像をクリックすると拡大できます。黒い帯は個人のパスやフォルダー名を隠しています。

## 1. サンプルを開く

### 1-1. 「ファイル → サンプルから始める」を選ぶ

上部の「ファイル」を開き、上から2番目の「サンプルから始める」を押します。

[![「ファイル → サンプルから始める」を選ぶ](images/native-editor/01-open-sample.png)](images/native-editor/01-open-sample.png)

### 1-2. 「裏山でひと休み」が開いたことを確認する

左に01～17のステップが並びます。素材をまだ準備していない場合、右の背景は黒いままで正常です。元のサンプルとは別の編集用コピーが作られます。

[![「裏山でひと休み」が開いたことを確認する](images/native-editor/02-sample-open.png)](images/native-editor/02-sample-open.png)

## 2. 画像を準備する

### 2-1. 抽出メニューを開く

「ファイル → ゲームからプレビュー素材を抽出…」を選びます。すでに背景や立ち絵が表示される場合は、手順3へ進んでください。

[![抽出メニューを開く](images/native-editor/03-extract-menu.png)](images/native-editor/03-extract-menu.png)

### 2-2. Mortal_Dataがあるフォルダーを選ぶ

「フォルダーのパス」にゲームのインストール先を入力して「移動」を押します。一覧に「Mortal_Data」があることを確認し、「このフォルダーを使う」を押します。黒い帯の部分は自分の環境のパスになります。

[![Mortal_Dataがあるフォルダーを選ぶ](images/native-editor/04-game-folder.png)](images/native-editor/04-game-folder.png)

### 2-3. 抽出の完了を待つ

進捗が表示されます。「閉じて編集を続ける」でこの画面を閉じても処理は続きます。完了すると結果が表示され、画像が自動で読み込まれます。

[![抽出の完了を待つ](images/native-editor/05-extraction-progress.png)](images/native-editor/05-extraction-progress.png)

### 2-4. 背景が表示されたことを確認する

結果を閉じて左の「01 公式背景切替」を選びます。右が黒い画面から裏山の背景に変われば準備完了です。

[![背景が表示されたことを確認する](images/native-editor/06-assets-ready.png)](images/native-editor/06-assets-ready.png)

## 3. 台詞を書き換える

### 3-1. 左の「05 台詞」を選ぶ

中央の「テキスト」に「趙活、こんな所にいたのか。」が表示されます。左の一覧がスクロールしている場合は、05番まで戻してください。

[![左の「05 台詞」を選ぶ](images/native-editor/07-select-dialogue.png)](images/native-editor/07-select-dialogue.png)

### 3-2. 本文を「Hello!」に置き換える

中央の「テキスト」欄をクリックし、全文を選択して「Hello!」と入力します。右の会話文も「Hello!」になれば変更できています。

[![本文を「Hello!」に置き換える](images/native-editor/08-edited-dialogue.png)](images/native-editor/08-edited-dialogue.png)

## 4. 再生して台詞を進める

### 4-1. 右下の「先頭」を押す

再生位置が「1 / 17」に戻ります。この操作で編集した台詞は消えません。

[![右下の「先頭」を押す](images/native-editor/09-rewind.png)](images/native-editor/09-rewind.png)

### 4-2. 「再生」を押す

背景と人物の登場が進み、05番の「Hello!」で止まります。BGMにはFFplayが必要です。初回は曲の準備が終わるまで待ってください。

[![「再生」を押す](images/native-editor/10-playing.png)](images/native-editor/10-playing.png)

### 4-3. 右の画面プレビューを1回クリックする

06番の「少し風に当たりたくて。」に進みます。台詞は時間では進まず、クリックを待ちます。右下の「次へ」でも進められます。

[![右の画面プレビューを1回クリックする](images/native-editor/11-next-dialogue.png)](images/native-editor/11-next-dialogue.png)

## 5. 選択肢を試す

### 5-1. 選択肢まで進み、「一緒に稽古する」を押す

06番から画面を2回クリックすると、08番の選択肢が出ます。画面内の下のボタン「一緒に稽古する」を選びます。

[![選択肢まで進み、「一緒に稽古する」を押す](images/native-editor/12-choose-training.png)](images/native-editor/12-choose-training.png)

### 5-2. 選んだ先の台詞を確認する

11番の「大師兄、お手柔らかに。」が表示されます。別の分岐を試すときは、左の「08 選択肢分岐」を選び、「少し休む」を押します。

[![選んだ先の台詞を確認する](images/native-editor/13-branch-result.png)](images/native-editor/13-branch-result.png)

## 6. 保存して開き直す

### 6-1. 「ファイル → 全章を保存」を押す

編集したコピーへ保存します。Windows・LinuxはCtrl+S、macOSは⌘Sでも保存できます。

[![「ファイル → 全章を保存」を押す](images/native-editor/14-save-menu.png)](images/native-editor/14-save-menu.png)

### 6-2. 画面左下の「保存済み」を確認する

この表示になれば保存できています。保存するまで、変更は開いているエディター内だけにあります。

[![画面左下の「保存済み」を確認する](images/native-editor/15-saved.png)](images/native-editor/15-saved.png)

### 6-3. 「最近使ったファイル」から同じコピーを開く

「ファイル → 最近使ったファイル」を開き、いま保存したfirst-scene-…を選びます。「サンプルから始める」を選ぶと別のコピーができるので、続きを編集するときは最近使ったファイルを使います。

[![「最近使ったファイル」から同じコピーを開く](images/native-editor/16-recent-project.png)](images/native-editor/16-recent-project.png)

### 6-4. 05番を選び、「Hello!」が残っていることを確認する

中央のテキストと右の会話文を確認できれば、編集・再生・保存・開き直しを一通り完了です。次は好きな台詞に変えてみてください。F6で現在の章を検査できます。

[![05番を選び、「Hello!」が残っていることを確認する](images/native-editor/17-reopened.png)](images/native-editor/17-reopened.png)

ここからは起動環境や各機能の詳しい説明です。

## 次は追加キャラを登場させる

「ファイル → 追加キャラのサンプルから始める」を選ぶと、「霍月英との出会い」のコピーが開きます。

1. 紹介カードで名前と肩書きを確認します。文章は制作フォルダの `text.ja.csv` にあります。
2. 話者が霍月英の台詞を選び、表情を変えます。立ち絵は `characters/ac_yueying/` にあり、笑顔や驚きなど9種類を使えます。
3. **F7** でフロー図を開き、敏捷と乱数を比べる分岐、学問を35と比べる分岐を探します。実際の能力値でどちらに進むかは、書き出した後にゲームで確認してください。

## 起動する

ソースから起動する場合はRust 1.89以降、Cargo、Python 3.12以降、C++コンパイラーが必要です。確認環境はRust 1.93.1、Python 3.12、Linux/X11です。LinuxではOpenGLとウィンドウ環境も必要です。音楽変換ツールのビルドには通常`c++`を使い、`CXX`で変更できます。WindowsではVisual Studioの開発者コマンドプロンプトから`cl`を使います。表示用のNoto Sans CJKは同梱しているため、追加のフォント設定は不要です。Windows向けのゲーム導入作業はエディターの起動には不要です。

Linux・macOS・WSLでは、リポジトリのルートで実行します。

```sh
./editor
```

初回は素材抽出ツールの依存をダウンロードし、専用のPython環境で実行ファイルを作ります。処理中は準備メッセージが出ます。準備済みなら再ビルドせず起動します。環境と成果物はCargoの`target/`内に保存し、システムのPython環境にはインストールしません。Pythonの場所を指定する場合は `EXTRACTOR_PYTHON=/path/to/python3.12 ./editor` とします。失敗時の詳細は`target/asset-extractor-build/build.log`に残ります。

WSLではX11とCPU描画を自動で選びます。`WAYLAND_DISPLAY` / `WAYLAND_SOCKET` を外し、未指定なら `LIBGL_ALWAYS_SOFTWARE=true`、`GALLIUM_DRIVER=llvmpipe`、`XCURSOR_SIZE=24` を設定します。WSL以外の描画設定は変更しません。Rustのビルドは必要に応じて自動で行います。ポインターの大きさを変える場合は `XCURSOR_SIZE=32 ./editor` のように指定できます。

表示言語は設定（`Ctrl+,`、macOSは`⌘,`）で、日本語・簡体字・繁体字・韓国語・英語に切り替えられます。切り替えはその場で反映され、次回起動時にも保持されます。台詞・作品名・人物名・コメント本文は書き換えません。英語表示で訳が用意されていないゲーム固有名は原表記を使います。表示言語の追加によって、ゲーム側のシナリオ翻訳対応言語が増えるわけではありません。

章・選択肢・フラグ・条件分岐を含む既存のサンプルも開けます。編集するときはフォルダーのコピーを使ってください。

```sh
./editor tools/modkit/samples/scenario-addon
./editor "/path/to/自分の作品"
```

別のディレクトリからスクリプトのパスを指定して呼ぶ場合も、制作フォルダの相対パスは呼び出し元が基準です。WindowsのPowerShellなど、shを使わない環境では次のコマンドで起動します。

```sh
cargo run --locked --manifest-path tools/modkit/Cargo.toml -p lom-editor
```

`cargo run`を直接使う場合は、`python tools/build_editor.py --prepare-extractor --print-target`で抽出ツールを準備し、表示されたターゲットを`cargo run`の`--target`に指定してください。

エディターと抽出ツールを同じ環境で動かすため、起動・配布スクリプトはRustコンパイラーのホストターゲットを明示します。Cargoの`build.target`や`CARGO_BUILD_TARGET`より、この指定を優先します。両方を`target/<ホストターゲット>/<debugまたはrelease>/`へ配置します。`CARGO_TARGET_DIR`などの出力先設定は引き継ぎます。

既存のMortalModHost制作フォルダ・JSON・`.lommod` も読み込めます。新規プロジェクトはLoMScenarioAddon向けです。互換用のMortalModHostプロジェクトはファイルメニューから作成できます。両形式のランタイムや書き出し先は異なります。

## GUIで編集する

左側で章とノードを選び、中央のフォームで本文や分岐先を編集します。右側のプレビューとフロー図は元のエディターの機能です。ゲーム内の完全な動作再現ではありません。

| 場所 | ここで行う操作 |
|---|---|
| 左の一覧 | 編集する「台詞」「人物登場」「選択肢分岐」などを選ぶ |
| 中央のフォーム | 台詞の本文、話者、表情などを変える |
| 中央下の判定・コメント | 選択中のノードを判定し、コメントを追加・返信する |
| 右の画面プレビュー | 表示を確認する。再生中は画面クリックで次の台詞へ進む |
| 右下の再生・停止 | 再生を始める、または音楽と進行を止める |

たとえば、左で「05 台詞」を選び、中央の「テキスト」を書き換えると、右側の会話文も変わります。編集後は「ファイル → 全章を保存」で保存してください。立ち絵・背景・会話枠は、ゲームからプレビュー素材を抽出すると表示されます。

ノードを選ぶと、中央下に **判定・コメント** が表示されます。左の一覧でも、F7で開くフロー図でも同じです。「良い」「要修正」などのボタンを1回押すと、そのノードに判定が付きます。コメントは入力して「コメントを追加」を押してください。ノードの設定をスクロールしても、この欄は下に残ります。境界をドラッグして高さを変えられます。

[![フロー図で選んだノードに判定とコメントを付ける](images/native-editor/18-node-review.png)](images/native-editor/18-node-review.png)

入力途中で別のノードや章へ移っても、下書きは元の対象に残ります。「入力中のコメント」から戻るか、不要な下書きを破棄できます。下書きはエディターを開いている間だけ保持します。保存前に投稿するか破棄してください。

章全体の添削や資料の閲覧には、左側の **資料・添削・履歴** を使います。

| ページ | 操作 |
|---|---|
| 判定・コメント | 章または選択中のノードを、未判定・良い・要修正・保留・不採用に分類。指摘の追加、返信、解決状態の変更 |
| 資料 | 制作フォルダの `outline/` にあるMarkdownを、本文・見出しで検索。目次から該当箇所へ移動 |
| 保存履歴 | 編集者と変更前後を確認し、選択した履歴から現在の章を復元 |
| Addon設定 | 書き出す `scenario.json` のJSONを編集。イベントの `story` には章IDを指定 |

コメントは投稿時の引用を保持します。本文を変更・削除しても引用は残り、人間とエージェントの投稿を区別できます。返信は親の引用を引き継ぎます。「解決済み」は指摘を消す操作ではありません。

入力中のコメントは「コメントを追加」、設定は「設定を反映」を押した後、ファイルメニューから保存してください。履歴から復元した章も、保存するまでは未確定です。復元時には現在のコメント・判定と、ほかの章を保持します。

## ゲームの立ち絵・背景・会話UIをプレビューする

1. 「ファイル → ゲームからプレビュー素材を抽出…」を開きます。
2. 初回は`Mortal_Data`を含むゲームのインストールフォルダーを選びます。WSLではWindowsのドライブを`/mnt/c/`などから開きます。
3. 抽出の進捗が表示されます。ウィンドウを閉じて編集を続けることも、抽出をキャンセルすることもできます。
4. 完了すると素材が自動で読み込まれ、次回起動にも引き継がれます。「人物登場」で人物・表情、「公式背景切替」で背景を選ぶと、右側で表示を確認できます。

抽出メニューの場所は[画像](images/native-editor/03-extract-menu.png)を参照してください。「プレビュー素材フォルダーを選択…」は、すでに抽出済みの素材庫を読み込むときに使います。

ゲームフォルダーはエディター内の選択画面で指定します。フォルダー一覧をクリックして開くか、「フォルダーのパス」に場所を入力し、「このフォルダーを使う」で確定します。`Mortal_Data`自体を選んだ場合は、親のゲームフォルダーを使います。変更する場合は「素材管理」または「ゲームとMOD」の「ゲームフォルダーを変更」を押してください。キャンセルや入力エラーでは現在の設定を保持します。この選択画面は、OS側のファイル選択サービスがないWSL環境でも使えます。

画像の一括抽出は立ち絵・表情・背景・挿絵 (`cg` の公式キー)・挿絵の枠・会話枠・選択肢・送りマークが対象で、原則長辺1024pxに縮小します。音楽は再生時に曲ごとに取り出すため、画像を抽出し直す必要はありません。ゲーム内では素材IDを使って本体の素材を読み込みます。

2026-12-31 より前に抽出した素材では、一部の立ち絵がプレビューで実際より大きく表示されます。もう一度抽出してください。

画像はWindowsでは`%APPDATA%/LoMScenarioKit/game-previews/`、Linux・WSLでは`~/.local/share/LoMScenarioKit/game-previews/`、macOSでは`~/Library/Application Support/LoMScenarioKit/game-previews/`へ保存します。ゲーム本体は読み取り専用で扱い、抽出画像を作品や配布物へ自動で追加しません。以前の素材フォルダーも上書きしません。

会話枠・話者名・称号・選択肢・中央の語りは、ゲームの1920×1080の画面と同じ位置・大きさの比率で描きます。文字も抽出したゲームのフォントを使います（日本語化MODが入っていれば、MODのフォント）。画面を縮めて表示するため、文字が小さい場合はプレビュー欄の左端を広げてください。2026-12-31より前に抽出した素材庫にはフォントが無いので、もう一度抽出してください。画像がない場合は、同じ配置の簡易表示を使います。称号は中国語の原文のままです。

抽出済みの場合は「ファイル → プレビュー素材フォルダーを選択…」で、`preview_map.json`と`assets/`を含むフォルダーを指定できます。

## プレビューの立ち絵と音楽

人物の台詞では「人物登場」がなくても話者の立ち絵を表示します。登場済みなら位置・向きを保って表情を変えます。語り・中央表示の台詞では人物を追加しません。

### 選択肢の先を確認する

「裏山でひと休み」を先頭から再生し、選択肢が出たら「一緒に稽古する」を押します。11番の台詞が出たら、画面をクリックして続きを読みます。選択肢が出ている間はボタンの外をクリックしても進みません。

選択後に `game_flag` で変えた値は、その後の `flag_value` 分岐に反映されます。選択によって行き先が変わる場面は、選択肢の前から再生して各ルートを試してください。

### 音楽が鳴らないとき

1. FFplay を PATH に追加します。場所を直接指定する場合は `LOM_FFPLAY=/path/to/ffplay ./editor` で起動します。FFplay を起動できないと再生が止まり、エラーが表示されます。
2. 本編の曲を使う場合はゲームフォルダの設定を確認します。初回は「音楽」ノードで必要な曲を取り出し、OGG への変換が終わるまで待ちます。画像の再抽出は不要です。
3. 台詞や選択肢で待っている間も曲は繰り返し流れます。選択後に同じ曲が続く場合は、曲の準備を待たずに次の台詞へ進みます。

一時停止から再開すると、止めた位置の近くから曲が流れます。途中のノードを選んで再生すると、その経路の曲を先頭から再生します。「停止」、章やノードの切り替え、作品の開き直し、プレビューやエディターの終了で音楽も止まります。曲の停止とフェードアウトにも対応しています。

変換した曲は `LoMScenarioKit/rust/preview-music/` に保存します。次回は曲名に対応するファイル（例 `普通_001.json`）の `file` から OGG を直接参照します。ゲームや変換ツールの更新時は抽出ツールで再確認します。

プロジェクトに取り込んだ OGG・WAV も再生できます。

`sound` ノードの本編の効果音と環境音も、BGM を止めずに重ねて鳴らします。

- 効果音は、再生がそのステップに入るたびに1回鳴ります。複数の候補を持つ効果音は、Wwise の重みで1つを選び、音量と音程の指定を反映します。
- 環境音はループし、次のステップへ進んでも鳴り続けます。`op: "fadeout"` は指定した秒数 (省略時は1秒) で消します。鳴っている環境音と同じ名前を指定しても、最初からにはしません。
- 一時停止で両方が止まり、再開すると環境音は続きから鳴ります (効果音は鳴らし直しません)。別のステップや章を選んだとき、プレビューやエディターを閉じたときも止まります。再生が最後まで進んだときは、環境音を止め、鳴り始めた効果音は最後まで鳴らします。
- 初回は音源の準備が終わるまで、そのステップで待ちます。取り出した音源は、ゲームフォルダーの外のキャッシュに置きます。

`user:` の素材の効果音・環境音、台詞の音声、ゲーム内のミキサー設定と音量設定は再現していません。

## エディターの配布フォルダーを作る

配布先と同じOS・CPUで、Python 3.12以降を使って実行します。

```sh
python3.12 tools/build_editor.py --output-dir dist/LoMScenarioKit-editor
```

Windowsでは`py -3.12 tools/build_editor.py --output-dir dist/LoMScenarioKit-editor`です。Rustのreleaseビルドと抽出ツールの準備を行い、エディター、JSON CLI、抽出ツール、ライセンス、文書、再ビルド用ソースZIPを新しいフォルダーへまとめます。既存の出力先は上書きしません。ビルドしたOSと互換性のある環境で使用してください。

利用者はフォルダー内の`lom-editor`（Windowsでは`lom-editor.exe`）を起動します。`asset-extractor/`を含むフォルダー全体を渡してください。配布版の実行にはPython・Cargoのインストールは不要です。ゲーム本体や抽出済み画像は配布フォルダーに含めません。

## JSON CLIで編集する

```sh
cargo build --locked --manifest-path tools/modkit/Cargo.toml -p lomc
 tools/modkit/target/debug/lomc agent commands
 tools/modkit/target/debug/lomc agent init --project /tmp/my-story
 tools/modkit/target/debug/lomc agent checkout --project /tmp/my-story
```

Windowsでは実行ファイル名が `lomc.exe` になります。以降の例はビルド済みの `lomc` をPATHに置いた場合です。

応答は常にJSONです。成功時は終了コード0、入力・検査の失敗は1、revisionの競合は2を返します。

```json
{
  "schema_version": 1,
  "command": "checkout",
  "ok": true,
  "purpose": "編集用の全文と revision を取得する",
  "data": {"revision": "...", "document": {"manifest": {}, "scenario": null, "stories": {}}},
  "issues": [],
  "next_actions": [{"argv": ["lomc", "agent", "commands"], "reason": "利用可能な操作と入力を確認する", "mutates": false}]
}
```

`commands` は各操作の目的・入力・更新の有無を返します。`describe` はJSON入力の `command` で指定した操作を説明します。ほかの入力も、`--input request.json` または `--input -` で渡します。

本文を直す `request.json` の例です。revisionは `checkout` の実際の値に置き換えます。

```json
{
  "revision": "checkoutで取得した値",
  "story": "main",
  "name": "Codex",
  "message": "冒頭の表現を短くした",
  "operations": [{"op": "update_node", "node_id": "say1", "fields": {"text": "裏山に着いた。"}}]
}
```

```sh
lomc agent edit --project /tmp/my-story --input request.json
```

| コマンド | 入力の要点 |
|---|---|
| `init` / `checkout` / `show` | 新規作成 / 全文とrevisionを取得 / `story` の本文と添削を読む |
| `edit` | `revision`, `story`, `operations`。既存のノード編集APIを利用 |
| `save` | `revision`, `document`。checkoutで取得したmanifest・scenario・storiesを保存 |
| `verdict` | `revision`, `story`, 任意の `node`, `verdict`（`unreviewed/good/fix/hold/reject`） |
| `comments` / `comment` | 閲覧は `story`。追加は `revision`, `story`, `text`。`parent` に親コメントIDを指定すると返信 |
| `resolve` | `revision`, `id`, `resolved`（boolean） |
| `history` / `entry` | 履歴一覧 / `id` の変更前後。取得上限は直近1000件 |
| `restore` | `revision`, `id`, `story`。現在の添削を保持して1章を復元 |
| `outline` / `chart` | 資料検索の `query` / フロー図を取得する `story` |
| `check` / `export` | 章の構造・書き出し対応・章参照を検査 / `output` の新しいフォルダへ書き出す |

更新操作は `dry_run: true` を受け付けます。`save` でコメントや判定を書き換えることはできません。専用コマンドを使ってください。コメントは本文と別のデータなので、指摘を読んだだけで本文へ混ぜる必要はありません。

GUIが保存済みなら、CLIの更新を約2秒ごとに取り込みます。GUIに未保存の変更や入力中のコメントがある場合は、読み替えを止めて競合を表示します。古いrevisionでのCLI更新も拒否します。最新版を取得し、差分を確認してから編集し直してください。

## Addonへ書き出す

1. 「ファイル → 全章を保存」で制作データを保存します。章 ID は英小文字で始め、英小文字・数字・`_` の計64文字以内にします。本編と重ならないように `lsa_my_story_01` のような接頭辞を付けます。
2. 「Addon設定」でイベントの `story` に開始する章の ID を指定します。設定を変えたら「設定を反映」を押して保存します。
3. 「Addonを書き出す」または CLI の `export` で、まだ存在しないフォルダを指定します。既存のフォルダには上書きできません。
4. 出力を下表と照らし合わせ、追加の素材をそろえてから [LoMScenarioTool](scenario-guide.md#作る人向けの道具-lomscenariotool) で検査します。
5. ゲームを終了し、[シナリオの入れ替え手順](../README.md#更新シナリオの入れ替え)に従って出力先のフォルダを `scenario/` として配置します。

| 出力先 | 内容 |
|---|---|
| `scenario.json` | Addon設定 |
| `story/<章ID>.lua` | 章ごとに変換した台詞や演出 |
| `text.<言語>.csv` | 名前や紹介文。既定言語のファイルがなければ空のものを作成 |
| `characters/<キャラID>/`、`pictures/` | 制作フォルダに置いた立ち絵や挿絵の PNG |

コメントと履歴は制作フォルダに残ります。次に編集するときも、元の制作フォルダを開いてください。

### 書き出せるノードと制限

対応ノードは `scene`, `show`, `hide`, `move`, `face`, `focus`, `say`, `cg`, `choice`, `wait`, `game_flag`, `branch`, `music`, `sound`, `shake`, `shock`, `effect`, `offset`, `rotate`, `char_shake`, `intro`, `dice`, `combat`, `end` です。`say` はcharacter/narrative/center、`choice` はOptions、`branch` はflag_value/conditionに対応します。次の章への移動も変換します。

`dice` は、`manifest.json` の `_editor.scenario_addon.dice` に置いた定義 ([scenario-guide.md](scenario-guide.md#dice-サイコロ判定)) を ID で参照し、結果ごとの文と行き先を書きます。結果の数は定義の `results` と同じにします。

```json
{"id":"roll","type":"dice","dice":"my_roll","header":"運試し",
 "results":[{"text":"うまくいった","goto":"ok"},{"text":"しくじった","goto":"bad"}]}
```

`header` は画面の見出し (省略すると ID) です。書き出しは `text.<言語>.csv` に `DiceHeader/<ID>` と、加算に使う自作フラグの `Flag/Name/<フラグ>` を足します。制作プロジェクトの CSV に同じキーがあれば、その行を使います。プレビューはサイコロの演出を出さず、結果のボタンを選んで先へ進みます。

`combat` は決闘や集団戦に移り、終わったら別の章に戻ります。章はそこで終わるので、続きは戻り先の章に書きます。

```json
{"id":"fight","type":"combat","duel":"my_spar","return_story":"after"}
```

`duel` は `_editor.scenario_addon.duels` に置いた決闘 ([scenario-guide.md](scenario-guide.md#duels-決闘)) か本編の決闘の ID です。`"mode":"Battle"` を付けると集団戦になり、`duel` には集団戦の ID を書きます。戻り先の章では、`branch` の `flag_value` で勝敗 (勝ち 1 / 負け 0) を調べます。`_editor.scenario_addon.duels` の決闘は `<決闘ID>_won` と `C00000` に、本編の決闘は本編のフラグ (`C00000` など) にだけ記録されるので、本編の決闘を使うときは `<決闘ID>_won` を調べないでください。プレビューは戦闘を描かず、「勝ったとして」「負けたとして」のボタンで戻り先の章へ進みます。

`cg` (イベント挿絵) は `kind` が `picture`・`item`・`big` のものに対応し、`map`・`family`・`title` は拒否します。`action` は `show` / `hide` で、`hide` は同じ章の中で同じ `kind` の `show` の後に置きます。`key` には本編の挿絵のキー (`moneybag_001` など) か、制作フォルダの `pictures/<キー>.png` の名前を指定します。`big` の `color` は絵の後ろの色です (0 が白、1 が黒、2 が透明。省略時は 0)。Lua とサイズは[シナリオ制作ガイド](scenario-guide.md)のイベント CG を参照してください。

舞台プレビューは、立ち絵を残したまま挿絵を表示し、`hide` で消します。公式の挿絵も `pictures/<キー>.png` も、ゲームと同じように、縦横比を保って種類ごとの枠に収めます (1920x1080 の画面で、`picture` は本の左ページの 400x588、`item` は中央の 400x400、`big` は全画面)。`picture` と `item` は枠の絵の上に立ち絵より手前で重ね、`big` は立ち絵より奥に置きます。

公式の挿絵は、抽出した素材庫から読みます。挿絵の抽出に対応する前に作った素材庫や、素材庫に無いキーは、キー名を書いた枠を代わりに表示します。もう一度抽出してください。本の右ページの題字、アイテムの印章、フェードと移動は再現していません。

演出のノードは、本編の Lua API をそのまま呼びます。`character` には公式か追加キャラのIDを指定します。

| ノード | 項目 (省略時) | 本編の動き | プレビュー |
|---|---|---|---|
| `shake` 画面の揺れ | なし | 背景を映すカメラを約1秒揺らす。立ち絵と会話枠は動かず、次のステップは揺れを待たない | 背景を揺らす |
| `shock` 人物の震え | `character`、`duration` (0.5) | 指定した立ち絵を小刻みに揺らし、その秒数だけ待つ | 同じ |
| `char_shake` 立ち絵の振動 | `character`、`duration` (1)、`angle` (30)、`vibrato` (30) | 足元を中心に ±`angle` 度で振れる。`vibrato` は振動の細かさ。その秒数だけ待つ | 同じ |
| `offset` 相対移動 | `character`、`x`、`y`、`duration` | 今の位置から移動して待つ。1920x1080 基準の px で、`x` は右、`y` は上が正 | 同じ |
| `rotate` 回転 | `character`、`angle`、`duration` | 足元を中心に `angle` 度へ傾ける (正は反時計回り)。その秒数だけ待つ | 同じ |
| `effect` VFX | `name`、`x` (0)、`y` (0)、`a` (1)、`b` (1)、`c` (1)、`play` (true) | `x`・`y` は画面中央が 0 で上が正、1 が 100px。`a`・`b` は横と縦の拡大率、`c` は 1 で同じ名前の演出を使い回す。`play: false` は停止。次のステップは待たない | 撮影したコマがあれば絵で再生し、無ければ位置と名前の印を出す ([下に説明](#vfx-をプレビューで再生する)) |

揺れ方の乱数やゲーム側の補間はプレビューと一致しません。

MortalModHostの `user:` 素材、ボイス、専用ノードや未対応のフィールドがあると、章・ノードを示して書き出しを止めます。Addon向けの新規ノード一覧には対応する種別を表示します。フォームには互換形式の項目もあるため、詳細な対応は検査結果で確認してください。`characters/`・`pictures/` 以外の画像・音声などのAddon素材は、[シナリオ制作ガイド](scenario-guide.md)の形式で書き出し先に追加します。

章の多言語設定（`localization`）の変換は未対応です。設定のある章は検査・書き出しで拒否し、翻訳を制作データに保持します。多言語の画面にもこの制限を表示します。

配布前に、既存の検査ツールで設定・素材・Lua構文を確認します。

```sh
dotnet run --project src/LoMScenarioTool -f net11.0 -- check /tmp/my-scenario-export --no-pause
```

### VFX をプレビューで再生する

本編の VFX は静止画ではないので、ゲーム自身に描かせてコマ画像にします。撮ったコマはゲームの著作物なので、配布物に入れたり公開したりしないでください。

1. `BepInEx/config/lom.scenarioaddon.cfg` の `[Debug]` で `CaptureEffects = true` にします (確認用の `LoMDev` でも、普段の `BepInEx` でも撮れます)。
2. ゲームを起動して会話の画面に入り、**そのまま数分待ちます**。会話を進めて画面が変わると、撮影はそこで止まります。
3. `BepInEx/LogOutput/LoMScenarioAddon/Addon.log` に `effect capture: finished` と出たら終わりです。設定は自動で `false` に戻ります。

コマは `BepInEx/LoMScenarioAddon/reference/effects/` に保存され (全部で 150MB ほど)、エディターは「ゲームのフォルダ」の下と、その `LoMDev/` の下を順に探します。プレビューは位置 `x`・`y` と拡大率 `a`・`b` を反映します。背景に光を足すだけの演出は、加算で重ねます。

`lomc agent check` はゲーム側の全設定や素材の検査を置き換えません。ゲーム内でのイベント発生や演出は別途確認してください。

## 制作フォルダと保存の範囲

```text
my-story/
  manifest.json       作品情報、Addon設定、判定、コメント
  story/*.json        章とノード
  characters/<ID>/    追加キャラの画像（任意）
  pictures/<キー>.png 自前のイベント挿絵（任意）
  text.<言語>.csv     追加キャラの名前・紹介文（任意）
  outline/*.md        設定資料
  .authoring/
    workspace.lock    GUI・CLI共通の保存ロック
    history/*.json    保存ごとの変更前後
```

バックアップは `.authoring/` を含むフォルダ全体をコピーします。資料は閲覧専用で、コメント・章の復元履歴に資料や素材の内容は含めません。履歴はmanifestからつながる保存だけを表示します。保存ロックとrevisionは、このGUI・agent CLI同士の更新を調整します。複数ファイルを保存中の強制終了まで、フォルダ全体の原子的な更新を保証するものではありません。

Addon制作プロジェクトの `assets/` は、デザイン案・試作音源・動画などの資料置き場として使えます。作品から参照していないファイルは読み込まず、サイズの上限に数えず、書き出しにも含めません。保存しても変更しません。別名で保存した先にもコピーしないので、資料は元のフォルダに残ります。`user:` 素材を参照している場合は、そのファイルを読み込み、書き出し時にエラーにします。

章の保存ファイル名には、管理用の `manifest.json` と `scenario.json` を使えません。新規の章IDにも `manifest` と `scenario` を避けてください。既存の章が別のファイル名で保存されている場合は、その名前を保持します。

作者が操作する別の画面（ローカルのWeb画面など）から保存するときは、`lomc agent` の代わりに `lomc human` を使います。コマンドと入出力は同じで、履歴とコメントに `human`（既定の名前は「作者」）として記録されます。どちらになるかは入口で決まり、入力JSONでは変えられません。エージェントは `lomc agent` を使ってください。`save` に `comments` を付けると、章の変更と指摘を1回の保存にまとめられます。

従来の `lomc edit/pack` などは互換用に残っていますが、共同編集では `lomc agent ...` を使ってください。別のエディターから直接JSONを変更した場合もGUIは変更を検出しますが、共通のロックや保存履歴は使われません。

`revision` は制作データと読み込んだ素材の内容から計算する保存版の識別子、`node` は章内のノードID、`parent` は返信先の親コメントIDです。不具合は[Issue](https://github.com/NEXTAltair/LoMScenarioKit/issues)に、操作とJSONエラーを添えて報告してください。
