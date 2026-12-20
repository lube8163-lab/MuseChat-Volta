# MuseChat Volta

**Tesla V100 32 GB 1枚で使う、Windows向けの日本語チャットアプリです。** MetaのMuse Glimmer 1.5 30Bを公式INT4のまま動かし、日本語向けに語彙を組み直して追加学習したDFlash-2で先読みします。

[**Windows版をダウンロード**](https://github.com/lube8163-lab/MuseChat-Volta/releases/download/v1.0.0/MuseChat-Volta-1.0.0-win-x64.zip)　｜　[リリースとソース](https://github.com/lube8163-lab/MuseChat-Volta/releases/tag/v1.0.0)　｜　[日本語版DFlash-2](https://huggingface.co/lube8163/Muse-Glimmer-1.5-30B-DFlash2-JA-Volta-GGUF)　｜　[計測結果](docs/BENCHMARK.md)

![MuseChat Volta の初期画面。標準・Low、会話全体の上限は114,688トークン](docs/home.png)

## はじめ方

1. Windows x64、AVX2に対応したCPU、Tesla V100 32 GB、対応するNVIDIAドライバー、CUDA Toolkit 12.9、Visual C++ x64 ランタイム、.NET Framework 4.8を用意します。実機テストはV100 PCIe 32 GBのTCCモードです。ほかのGPUにも対応する汎用版ではありません。
2. [Windows版ZIP](https://github.com/lube8163-lab/MuseChat-Volta/releases/download/v1.0.0/MuseChat-Volta-1.0.0-win-x64.zip)を、書き込みできるフォルダーに全て展開します。Windowsアプリはコード署名していません。リリースにSHA-256とビルド用ソースを添付しています。
3. 初回は **Setup.cmd** を実行します。[Meta公式の本体](https://huggingface.co/meta-models/Muse-Glimmer-1.5-30B-GGUF/tree/916bf4e6737f6e99751310a7d4c569f21da516aa)と[日本語版の草稿](https://huggingface.co/lube8163/Muse-Glimmer-1.5-30B-DFlash2-JA-Volta-GGUF)を計約17.9 GB取得し、SHA-256を照合してアプリを開きます。別途20 GB程度の空きを推奨します。中断した場合は同じコマンドで再開できます。
4. 次回からは **MuseChat.exe** を直接起動します。最初の送信時にモデルを読み込みます。Ctrl + Enter で送信、Enter で改行。通常の会話履歴はアプリを閉じると消えます。初回取得後の推論はローカルで完結します。

### 設定と実測

デフォルトは **標準・Low**。標準も先読みを使います。高速・近似では候補の受け入れ条件を緩め、回答が変わることがあります。OffはLow用のテンプレートに短い固定文を入れて回答から開始する独自モードで、考える量や回答の正確さに影響します。

| 設定 | 公式草稿 | 日本語版草稿 | 日本語版・入力処理込み |
|---|---:|---:|---:|
| 標準・Low | 70.41 | 75.03 | 72.58 |
| 標準・Off | 67.56 | 75.41 | 71.72 |
| 高速・近似・Off | 89.65 | **102.40** | 95.65 |

単位はtok/s。配布ビルドに日本語の[日常会話8問](bench/questions.txt)を1問ずつ入力し、生成数と時間を合算しました。高速・近似・Offで100 tok/sを超えたのは8問中5問。モデルの読込時間は含みません。長文・異なる依頼・別のPCでは結果が変わります。[速度と品質、比較の前提](docs/BENCHMARK.md)もご覧ください。

- 会話の枠は履歴・新規入力・思考・回答を合わせて114,688トークン。既定の「自動」では入力後に残った枠まで使えます。文脈を使い切るまで生成を続ける設定ではありません。
- 本体の出力語彙は維持し、草稿には40,960語のID対応表と専用の選択器を使用。通常のllama.cppでの互換性は保証していません。必ずこのリリースのエンジンと重みを組み合わせてください。
- 1台のPCで1人がテキストをやり取りする構成です。画像入力、複数ユーザー、公開API、複数GPUは対象外です。意図的な近似、繰り返し、計算の誤りを含むことがあるため、重要な出力は確認してください。

## 手動配置・既存ファイルの利用

アプリの隣の `models` に次の2ファイルを置く方法もあります。各ファイルは [Get-Models.ps1](Get-Models.ps1) で検証できます。

| ファイル | 入手先 |
|---|---|
| `Muse-Glimmer-1.5-30B-INT4-Q4_K.gguf` | [Meta公式GGUF](https://huggingface.co/meta-models/Muse-Glimmer-1.5-30B-GGUF/tree/916bf4e6737f6e99751310a7d4c569f21da516aa) |
| `ja-dflash2.gguf` | [Hugging Face](https://huggingface.co/lube8163/Muse-Glimmer-1.5-30B-DFlash2-JA-Volta-GGUF/tree/main) または [GitHubのZIP](https://github.com/lube8163-lab/MuseChat-Volta/releases/download/v1.0.0/ja-dflash2.zip) を展開 |

別フォルダーのファイルを使う場合は `MUSE_BASE_FILE` と `MUSE_DRAFT_FILE` に各ファイルの絶対パスを設定します。CUDAを自動検出できない場合は `MUSE_CUDA_BIN` にCUDA 12.9のbinディレクトリを指定できます。環境変数の変更は起動に使うターミナルだけで十分です。V100が複数ある場合は `MUSE_GPU_UUID` で1枚を指定できます。既定では空きが最大のV100を選び、空き31,300 MiB未満で読み込みを中止します。

## English

Windows desktop chat for one Tesla V100 32 GB, using Meta's original Muse Glimmer 1.5 INT4 model and a custom Japanese DFlash-2 drafter. The interface is Japanese. Extract the [Windows ZIP](https://github.com/lube8163-lab/MuseChat-Volta/releases/download/v1.0.0/MuseChat-Volta-1.0.0-win-x64.zip), install CUDA Toolkit 12.9, MSVC x64 runtime and .NET Framework 4.8, then run `Setup.cmd` to fetch and verify both weights. Subsequent sessions can start from `MuseChat.exe`. Use Ctrl+Enter to send. Normal chats are held in memory for the session. Opt-in approximate sampling changes the output distribution. The server listens on loopback only. Unofficial research release.

[Method](docs/METHOD.md) · [Benchmarks](docs/BENCHMARK.md) · [Build](docs/BUILD.md) · [Training reference](training/README.md) · [Changes](engine/CHANGES.md) · [Licenses and credits](NOTICE.md)
