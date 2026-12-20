# Attribution and scope

MuseChat Volta is an independent community project. Meta, the inference engine authors and LLM-jp do not sponsor or endorse this release.

* This distribution provides the modified Windows inference engine and client under [GNU GPL v3](LICENSE). Portions of the client draw on [DenseChat](https://github.com/lube8163-lab/DenseChat). The upstream MIT text is included in [LICENSE-DenseChat](LICENSE-DenseChat).
* The server is based on [1115714829/llama.cpp-v100](https://github.com/1115714829/llama.cpp-v100/tree/09cb5316baf21ca7f0e1bf6a27ff6aa8274ffb19), including code from [ggml-org/llama.cpp](https://github.com/ggml-org/llama.cpp). See the [third-party notices](licenses/README.md), [changes](engine/CHANGES.md) and [corresponding source and build information](docs/BUILD.md).
* [Meta Muse Glimmer 1.5](https://huggingface.co/meta-models/Muse-Glimmer-1.5-30B-GGUF/tree/916bf4e6737f6e99751310a7d4c569f21da516aa) and [LLM-jp Magpie SFT v1.0](https://huggingface.co/datasets/llm-jp/magpie-sft-v1.0/tree/4f949e18cfa01d99abe6f92e5629157d69737e6d) carry Apache-2.0 notices. The Japanese DFlash-2 derivative is distributed separately under Apache-2.0. See [modification notice](model-notices/NOTICE), [license](model-notices/LICENSE) and [Meta usage policy](model-notices/USAGE_POLICY.md). We do not bundle the 30B target or the training corpus.
* No NVIDIA CUDA toolkit or Microsoft runtime is redistributed here. Install prerequisites separately.

Changes to the engine, draft and application for this version were made on 2026-12-20.
