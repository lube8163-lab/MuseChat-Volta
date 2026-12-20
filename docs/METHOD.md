# Japanese DFlash-2 for Muse Glimmer 1.5

## 動作の仕組み

- Metaの30B INT4 Q4_Kをターゲットとして使用。日本語向けに変更したのは、先のトークンを提案する5層のDFlash-2。候補の検証は30B本体が行う。
- 草稿用の語彙は40,960件。公式のトークンIDに戻すための対応表をGGUF内の `d2t` にI32で格納した。全IDが異なり、8,371件は従来の先頭131,072件の外側にある。30B本体の出力語彙202,048件を維持する。
- `selector_hidden.weight` は6,656 × 512。思考中と回答中で使う投影を切り替える。回答では日本語の候補を優先できるようにした。トークンの組み合わせや直近の生成結果に応じて、先読みの枝を選ぶ。検証の主経路は根と7候補をまとめる。サーバーの先読み指定値15は上限を示す。
- V100側では、Q4_Kの少数行列積、8行の検証時のグループ化したAttention、正規化と残差の処理、KVキャッシュに変更を加えた。標準でも先読みは有効。高速・近似では草稿を受け入れる基準を緩めるため、内容や反復の頻度が変わり得る。
- 1つのローカルサーバーと1スロットで推論する。会話の続きでは同じテンプレートで一致した先頭トークンを再利用する。新しい会話や方式の変更時は再利用を解除する。出力枠は入力と履歴をテンプレートにした後の残りで決める。

## 追加学習

初期の合成質問、先生モデルの応答、[LLM-jp Magpie SFT v1.0](https://huggingface.co/datasets/llm-jp/magpie-sft-v1.0/tree/4f949e18cfa01d99abe6f92e5629157d69737e6d)を使用した。既存372件に公開データ5,200件を足し、最終段階で訓練5,435件、検証137件に分けた。訓練本文は1,312,151トークン。公開例の回答をすべて先生が生成し直したわけではない。先生のQ4_Kから位置ごとの特徴と次トークン上位64件の確率を取り出した。学習にアプリ利用者のチャット履歴は使っていない。

H100 NVLで日本語向けの既存の学習状態から4周、22,660回更新。5層の動的畳み込み・正規化・語の選択器と出力行列のランク64補正など、28,726,016パラメータを更新した。4周目の値を使い、学習側の候補から枝の優先度を再推定した。配布するのは学習後のGGUF、推論実装と評価手順。教師の特徴量、元データ一式、クラウドの作業環境や学習チェックポイントは配布しない。

## Compatibility

The target is the unmodified official GGUF. The custom drafter includes an I32 row map, a second selector projection and a specialized output head. Use it with the matching MuseChat Volta engine. Its inherited GGUF name still resembles the original Meta draft. Match the file by SHA-256. The file is neither a standalone chat model nor a general-purpose LoRA. A stock llama.cpp build has different assumptions about reduced-vocabulary maps.

See [the benchmark protocol](BENCHMARK.md) for the evaluation scope. Single GPU refers to inference. Training used an H100 NVL.
