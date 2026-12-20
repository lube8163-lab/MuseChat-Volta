[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Source,[string]$Build='build-engine',[int]$Jobs=3)
$ErrorActionPreference='Stop'
$Source=(Resolve-Path -LiteralPath $Source).Path
if (!(Test-Path -LiteralPath "$Source/common/values.inc")) {throw 'Apply the MuseChat Volta overlay first.'}
$cuda=(Get-Command nvcc.exe -ErrorAction Stop).Source
$cudaRoot=Split-Path -Parent (Split-Path -Parent $cuda)
$cl=(Get-Command cl.exe -ErrorAction Stop).Source
$opts=@('-S',$Source,'-B',$Build,'-G','Ninja',
'-DCMAKE_BUILD_TYPE=Release','-DCMAKE_TRY_COMPILE_CONFIGURATION=Release',
'-DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreadedDLL',"-DCUDAToolkit_ROOT=$cudaRoot",
"-DCMAKE_CUDA_COMPILER=$cuda","-DCMAKE_CUDA_HOST_COMPILER=$cl",
'-DCMAKE_CUDA_FLAGS=--threads 2','-DCMAKE_CXX_FLAGS=/utf-8 /EHsc /bigobj','-DCMAKE_CUDA_ARCHITECTURES=70-real',
'-DGGML_CUDA=ON','-DGGML_CUDA_GRAPHS=ON','-DGGML_CUDA_NCCL=OFF','-DGGML_NATIVE=OFF','-DGGML_OPENMP=OFF',
'-DGGML_CUDA_FA_QUANTS=f16-f16','-DLLAMA_BUILD_TESTS=OFF','-DLLAMA_BUILD_EXAMPLES=OFF',
'-DLLAMA_BUILD_SERVER=ON','-DLLAMA_BUILD_UI=OFF','-DLLAMA_USE_PREBUILT_UI=OFF','-DLLAMA_OPENSSL=OFF',
'-DFETCHCONTENT_FULLY_DISCONNECTED=ON','-DGGML_CCACHE=OFF')
& cmake.exe @opts
if ($LASTEXITCODE) { throw "CMake failed ($LASTEXITCODE)" }
& cmake.exe --build $Build --target llama-server --parallel $Jobs -- -k 8
if ($LASTEXITCODE) { throw "Compilation failed ($LASTEXITCODE)" }
