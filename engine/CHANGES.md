# Engine changes for MuseChat Volta 1.0

Modified 2026-12-20. This directory contains replacement and additional files for [1115714829/llama.cpp-v100 at 09cb5316](https://github.com/1115714829/llama.cpp-v100/tree/09cb5316baf21ca7f0e1bf6a27ff6aa8274ffb19). The combined engine is released under the GNU General Public License version 3. Retain the upstream notices in `licenses/`. Original llama.cpp code also carries its MIT notices. See [build instructions](../docs/BUILD.md) and the corresponding complete engine source archive on the [release page](https://github.com/lube8163-lab/MuseChat-Volta/releases/tag/v1.0.0).

* Windows/MSVC port for one resident dense target and a DFlash-2 assistant. Includes the inkling2 tokenizer registration, CUDA header compatibility, DLL exports and changes to unsupported host and NUMA paths.
* Volta Q4_K verification, grouped attention for verification, fused normalization and residual operations, and KV processing. This build targets SM 7.0 and F16 KV.
* A 40,960-row draft head and an I32 draft-to-target map. The hidden selector projection carries two 256-row configurations. Phase-aware selection uses the Japanese head for answers. The target still uses its full vocabulary.
* Sampling and speculative tree changes, phrase and prefix reuse, calibration tables and a repetition guard. A Windows event switches both sampling and proposal policies in a single running server. Approximate acceptance is opt-in and changes the output distribution. The standard mode does not enable that relaxation.
* The included numeric tables in `common/` are build inputs. The Japanese statistics and examples used to fit the draft include [LLM-jp Magpie](https://huggingface.co/datasets/llm-jp/magpie-sft-v1.0/tree/4f949e18cfa01d99abe6f92e5629157d69737e6d) under Apache-2.0. See `model-notices/` for attribution and license.

The server is intended for this client, on loopback, with one generation at a time. Other models, multi-user concurrency, multi-GPU execution, CPU offload and independent use of the upstream UI are outside the tested configuration.
