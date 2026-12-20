# 日本語の対話速度と測定条件

## 配布用ビルドでの比較

2026年12月20日。Windows、Tesla V100 PCIe 32 GB（TCC）を1枚、CUDA 12.9。Meta公式のMuse Glimmer 1.5 30B INT4 Q4_Kを固定し、草稿のファイルだけを切り替えた。すべて同じ専用エンジンで、両方ともDFlash-2の先読みが有効。公式草稿はこのエンジンの通常の短縮語彙経路、日本語版は追加したインデックス付き経路を使う。標準llama.cppとの比較や追加学習だけの効果を測る実験とは異なる。

このリリースの比較用に新しく作った[日本語の日常質問8件](../bench/questions.txt)で測定。独立した最初のターンで、キャッシュ使用は各回0。1問に1シード、各設定1回。同時1要求。モデル読み込み時の準備運転は除外。入力と履歴の枠は114,688、自動出力上限、temperature 1.0、top-k 64、top-p 0.95。時間は秒、速度はトークン毎秒。

| 設定 | 草稿 | 生成中 | 入力処理込み | 本文開始 中央値 | 完了 中央値 | 生成中100超 | 生成総数 |
|---|---|---:|---:|---:|---:|---:|---:|
| 標準・Low | 公式 | 70.41 | 68.26 | 1.60 | 12.02 | 0/8 | 6261 |
| 標準・Low | 日本語版 | 75.03 | 72.58 | 2.02 | 10.96 | 0/8 | 6307 |
| 標準・Off | 公式 | 67.56 | 64.81 | 0.31 | 9.71 | 0/8 | 4512 |
| 標準・Off | 日本語版 | 75.41 | 71.72 | 0.31 | 6.80 | 0/8 | 4259 |
| 高速・近似・Off | 公式 | 89.65 | 84.88 | 0.31 | 6.43 | 0/8 | 4555 |
| 高速・近似・Off | 日本語版 | 102.40 | 95.65 | 0.31 | 5.15 | 5/8 | 4196 |

[全48応答の計測値](../bench/results.csv) / [実行コード](../bench/Benchmark.cs)

- 生成中の値は、応答ごとの生成数から1を引いた合計を、各応答のサーバー生成時間の合計で割ったもの。CSVでは `sum(output-1) / sum((output-1)/speed)`。入力処理込みの値は `sum(output) / sum(elapsed)`。elapsedは、テンプレート適用と事前のトークン計数を終えてから推論要求を送り、応答が終わるまで。アプリの起動時間と画面描画は含まない。
- firstは回答本文が届き始めるまでの秒数。Lowの生成数には思考も含む。OffはLow用書式で思考の終端まで定型文を与え、回答から生成する。今回のOffでは生成された推論は0文字。高速・近似は意図的に出力分布が変わる。
- 生成された文や長さは条件ごとに異なる。全件で本文があり自然終了した。内容の正しさはこの速度試験では採点していない。乱数、課題、GPUの個体差等があり、速度は保証値ではない。

## 既存の品質試験と長文の制約

公開準備前の同構成で行った別のテストで、条件・計算・形式を含めた独自18問の正解は標準のOffで7、Lowで18、Mediumで18、Highで18、xHighで17。高速・近似ではOffで7、Lowで18。小規模な自作問題で、一般的な知能評価や上記8問の採点ではない。例として、サブスクリプション選択の質問では最安額の見落とし、整理の助言では重複した記述があった。

文脈114,688は割当量。開発時の合成履歴テストでは標準・Offで、実入力6,040／30,603／113,077トークンの順に生成68.54／59.75／42.78 tok/s、本文開始4.79／31.67／216.68秒だった。最後のケースは生成51トークンで、冒頭の2項目の復元に成功したが長さの指定を満たさなかった。

## Reproduce the speed test

Run these commands one at a time in the extracted application directory. Close the chat application or release its GPU first. Use PowerShell and a writable directory. The optional official drafter is approximately 1.88 GB. Set `MUSE_OFFICIAL_DRAFT` to its absolute filename to reuse a local copy.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File ./Get-Models.ps1 -IncludeOfficialDraft
./Benchmark.exe precise direct ja
./Benchmark.exe precise direct official
./Benchmark.exe bundle direct official
./Benchmark.exe bundle direct ja
./Benchmark.exe precise low ja
./Benchmark.exe precise low official
```

The benchmark reads questions.txt and writes per-answer JSONL files to bench-results, including the benchmark answers. It does not read the app's conversations. The CSV contains timings and token counts. Each command starts a new server and verifies that the prompts were uncached. The first answer of each run is included. The tests used the same ordered prompts and seeds 392600 through 392607.
