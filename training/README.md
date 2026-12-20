# Training reference

These files document the final H100 NVL distillation stage. They are not required to use the app. They do **not** form a one-command reproduction from public data alone. Intermediate checkpoints and teacher caches from the earlier Japanese vocabulary and selector work are not included. See [method](../docs/METHOD.md), [weights](https://huggingface.co/lube8163/Muse-Glimmer-1.5-30B-DFlash2-JA-Volta-GGUF) and [notices](../NOTICE.md).

## Inspect the published model

Run `python check_draft.py /path/to/ja-dflash2.gguf` with Python 3.11+ for the SHA-256 check, draft index and selector dimensions. This works on CPU with the standard library. The GGUF reader is specific to the trusted reference files.

## What the reference code covers

* `teacher.py` and `tensors.py` implement the teacher pass on the original Q4_K weights. `reader.py` reads GGUF headers. `blocks.py` contains the five-layer drafter and learned low-rank changes.
* `fit.py` implements training and validation. `calibration.py` estimates relative branch priorities from predictions on the training split. The resulting numeric tables are built into the published engine.
* Original sequence of operations in a prepared training directory with CUDA-enabled PyTorch and NumPy was `python teacher.py`, `python fit.py --epochs 4 --bs 48`, then `python calibration.py`. The scripts write training files to their working directory. Use a dedicated directory and trusted inputs. They are supplied for inspection and adaptation.

## Expected inputs from earlier stages

| Input | Purpose |
|---|---|
| `GGUF_LOCATION` | Directory containing Meta's original INT4-Q4_K target and original dflash- prefixed GGUF, both pinned in Get-Models.ps1 |
| `tokens.npz` | Concatenated token IDs, lengths, answer offsets and validation flags under ids, lengths, start and valid |
| `check.npz` | Reference top token IDs and subsampled hidden features for two calibration examples from the V100 |
| `map.npz` | 40,960 vocabulary IDs and the earlier selector projection under ids and gate |
| `head.q8` | Earlier Q8_0 head with 40,960 rows, 6,656 columns |
| `init.pt` | State dictionary from the previous Japanese training stage |
| `examples/*.pt` | Teacher outputs from teacher.py, with hidden features, token IDs and top-64 distributions |

No private prompts, credentials, cloud images or chat histories are provided. Rerunning training with separately prepared inputs may yield a different model. Use the published GGUF to reproduce the inference measurements.
