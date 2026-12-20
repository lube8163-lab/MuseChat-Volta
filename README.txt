MuseChat Volta 1.0.0  |  Windows x64 / Tesla V100 32 GB
https://github.com/lube8163-lab/MuseChat-Volta

はじめに
1. ZIP全体を、書き込み可能なフォルダーに展開します。
2. NVIDIAドライバー、CUDA Toolkit 12.9、Visual C++ x64 ランタイム、.NET Framework 4.8 を確認します。
3. Setup.cmd を実行します。初回のみ、Meta公式本体と日本語版の先読みモデルをHugging Faceから計約17.9 GBダウンロードします。SHA-256を照合後、アプリが開きます。管理者権限は不要です。
4. 次回からは MuseChat.exe を直接起動できます。Ctrl + Enter で送信、Enter で改行。通常の会話は終了時に破棄されます。

モデルは models フォルダーに置きます。既存ファイルがある場合はコピーする代わりに環境変数 MUSE_BASE_FILE と MUSE_DRAFT_FILE に各ファイルの絶対パスを設定できます。CUDA の bin を個別に指定する場合は MUSE_CUDA_BIN を使用します。
初期設定は標準・Low。高速・近似は出力分布が変わります。Offは内部推論の生成を省く独自の方式です。
このベータ相当の研究版は1人用です。共有サーバー用途は検証していません。

English
Extract the entire ZIP. Install the NVIDIA driver, CUDA Toolkit 12.9, MSVC x64 runtime and .NET Framework 4.8. Run Setup.cmd once to download and verify the official INT4 target and the custom Japanese drafter (about 17.9 GB total). Then start MuseChat.exe directly. Ctrl+Enter sends. The interface is in Japanese. The default is standard verification with Low effort. Approximate mode can change answers.

Source / ソースコード
https://github.com/lube8163-lab/MuseChat-Volta/releases/tag/v1.0.0
MuseChat-Volta-1.0.0-source.zip includes corresponding source and build scripts.
GPL-3.0, see LICENSE and licenses/. For third-party notices see LICENSE-DenseChat and model-notices/.
Unofficial project. The original Meta weights and the modified Japanese draft are separate downloads.
