[CmdletBinding()]
param([string]$Output=(Join-Path $PSScriptRoot 'dist'), [string]$Compiler, [switch]$Benchmark)
$ErrorActionPreference="Stop"
if (!$Compiler) {
    $csc=Get-Command csc.exe -ErrorAction SilentlyContinue
    if ($csc -and $csc.Source -like '*Roslyn*') { $Compiler=$csc.Source }
    else {
        $vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
        if (Test-Path $vswhere) { $Compiler= & $vswhere -latest -products '*' -find 'MSBuild\Current\Bin\Roslyn\csc.exe' | Select-Object -First 1 }
    }
}
if (!$Compiler -or !(Test-Path -LiteralPath $Compiler)) { throw 'Install Visual Studio MSBuild with Roslyn or pass -Compiler C:\...\Roslyn\csc.exe' }
[void][IO.Directory]::CreateDirectory($Output)
$fw=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$files=Get-ChildItem "$PSScriptRoot/app" -File -Filter '*.cs' | Sort-Object Name | ForEach-Object {$_.FullName}
$flags=@('/nologo','/utf8output','/codepage:65001','/platform:x64','/optimize+','/deterministic+','/langversion:latest',"/lib:$fw","/lib:$fw\WPF",'/r:System.Web.Extensions.dll','/r:WindowsBase.dll','/r:System.Xaml.dll','/r:PresentationCore.dll','/r:PresentationFramework.dll')
& $Compiler @flags '/target:winexe' "/win32icon:$PSScriptRoot/app/Muse.ico" "/out:$Output/MuseChat.exe" @files
if ($LASTEXITCODE -ne 0) { throw 'Client build failed' }
if ($Benchmark) {
    & $Compiler @flags '/target:exe' '/define:BENCHMARK' '/main:DenseChat.Benchmark' "/out:$Output/Benchmark.exe" @files "$PSScriptRoot/bench/Benchmark.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Benchmark build failed' }
    Copy-Item -LiteralPath "$PSScriptRoot/bench/questions.txt" -Destination $Output -Force
}
