# 霍月英との出会い（サンプル）

追加キャラを含む、1章・169ノードの Addon 制作サンプルです。エディターの「ファイル → 追加キャラのサンプルから始める」で、編集用のコピーを作れます。

## 入っているもの

- 追加キャラ `ac_yueying` の立ち絵9表情 (normal・smile・laugh1・laugh2・angry1・serious・shock・nervous1・quiet)、小アイコン、社交パネルの顔
- 名前・肩書き・紹介文 (`text.ja.csv`) と紹介カード
- 選択肢
- 条件分岐2つ。敏捷を乱数と比べる分岐 (`dexterity >= random(10,40)`) と、学問を固定値と比べる分岐 (`literacy >= 35`)
- BGM 3曲と効果音。公式の素材を名前で指定しているので、エディターで鳴らすにはゲームからプレビュー素材を抽出してください

ゲームでは、1年目の4月から6月に、正門 (`Door_Free_001`) の自由行動で始まります。

## 制作プロジェクトの形

```text
manifest.json              作品情報と Addon の設定
story/ac_c_soc_01.json     章
characters/ac_yueying/     追加キャラの画像 (書き出し先と同じ配置)
text.ja.csv                名前・肩書き・紹介文
```

## 書き出して検査する

リポジトリの直下で実行します。

```sh
cargo run --manifest-path tools/modkit/Cargo.toml -p lomc -- agent export \
  --project tools/modkit/samples/yueying-first-meeting --input - <<< '{"output":"/tmp/yueying"}'
dotnet run --project src/LoMScenarioTool -c Release -f net11.0 -- check /tmp/yueying --no-pause
```

書き出し先のフォルダーは、手で何も足さずに `BepInEx/plugins/LoMScenarioAddon/scenario/` へ配置できます。
