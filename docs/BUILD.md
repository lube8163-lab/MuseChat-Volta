# Building MuseChat Volta 1.0

The tested runtime is Windows x64 on an AVX2 CPU and a Tesla V100 PCIe 32 GB. Use a short ASCII path for the source/build tree. The distributed binaries were built with the x64 MSVC 14.38 toolset, Windows SDK 10.0.26100.0, CUDA 12.9, CMake and Ninja. The WPF application uses a Roslyn C# compiler and the installed x64 .NET Framework libraries. Use .NET Framework 4.8 or later in the 4.x family.

## Source choices

* The [v1.0.0 release](https://github.com/lube8163-lab/MuseChat-Volta/releases/tag/v1.0.0) includes **MuseChat-Volta-1.0.0-source.zip** with the assembled source of the engine, build inputs, WPF client and benchmark. Extract it, open its top-level directory and use `source` as the engine source below. It does not contain model weights.
* The development repository stores just the changed and new engine files plus the client. To reconstruct the same tree from a checkout of this tag, start in the repository root. These commands create a fresh `source` folder and leave your other llama.cpp installations alone.

```powershell
$ErrorActionPreference='Stop'
if (Test-Path ./source) { throw 'Choose a fresh checkout' }
git init source
git -C source fetch --depth 1 https://github.com/1115714829/llama.cpp-v100.git 09cb5316baf21ca7f0e1bf6a27ff6aa8274ffb19
if ($LASTEXITCODE) {throw 'Fetch failed'}
git -C source checkout --detach FETCH_HEAD
if ($LASTEXITCODE) {throw 'Checkout failed'}
foreach ($name in @('common','ggml','src')) {
    Copy-Item -Path "./engine/$name/*" -Destination "./source/$name" -Recurse -Force
}
```

## Compile and assemble

Run from an x64 Visual Studio Developer PowerShell with the tools above on PATH. If Visual Studio has multiple toolsets, select one supported by CUDA 12.9. Start with empty build and output directories.

```powershell
$ErrorActionPreference='Stop'
./build-engine.ps1 -Source ./source -Build ./build-engine -Jobs 3
./build-client.ps1 -Output "$PWD/dist" -Benchmark
[void][IO.Directory]::CreateDirectory("$PWD/dist/runtime")
Copy-Item -Path ./build-engine/bin/*.dll,./build-engine/bin/llama-server.exe -Destination ./dist/runtime
Copy-Item -LiteralPath ./LICENSE,./LICENSE-DenseChat,./Get-Models.ps1,./Setup.cmd,./README.txt -Destination ./dist
Copy-Item -LiteralPath ./licenses,./model-notices -Destination ./dist -Recurse
```

If automatic compiler discovery fails, pass the full path to Roslyn's csc.exe with `-Compiler`. The engine build uses SM70, F16 K/V attention and CUDA graphs. Build number strings and compiler diagnostics may differ between local builds. No exact binary identity is implied. See [engine changes](../engine/CHANGES.md).

## Test

* Run `dist/Setup.cmd` to fetch and verify weights. For local files, set the absolute environment variables in the README. The scripts do not change global CUDA settings or the credential store.
* Run `MuseChat.exe --check-layout` to exercise the WPF layout and token limits without loading a model. Run `MuseChat.exe --check-live` to send built-in Japanese examples, switch inference modes in a live session, check prefix reuse and test manual/automatic limits. Wait for completion with `Start-Process -FilePath ./dist/MuseChat.exe -ArgumentList '--check-live' -WindowStyle Hidden -Wait -PassThru`. Exit 0 indicates success. These explicit test modes write diagnostic data under `test-results` in the app directory. The sample conversations in layout tests are fixtures.
* For the draft comparison see [BENCHMARK.md](BENCHMARK.md). Do not run GPU tests simultaneously.

The engine incorporates third-party code. Keep the [GPLv3 text](../LICENSE), [upstream licenses](../licenses), [DenseChat attribution](../LICENSE-DenseChat), [model notices](../model-notices) and access to the matching source when redistributing.
