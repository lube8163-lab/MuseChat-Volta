[CmdletBinding()]
param([switch]$IncludeOfficialDraft, [switch]$VerifyOnly)
$ErrorActionPreference='Stop'
$base='Muse-Glimmer-1.5-30B-INT4-Q4_K.gguf'
$official='dflash-Muse-Glimmer-1.5-30B-INT4-Q4_K.gguf'
$meta='https://huggingface.co/meta-models/Muse-Glimmer-1.5-30B-GGUF/resolve/916bf4e6737f6e99751310a7d4c569f21da516aa'
$ja='https://huggingface.co/lube8163/Muse-Glimmer-1.5-30B-DFlash2-JA-Volta-GGUF/resolve/8c5b14b53a7e5ec077f1c228572db15473f8306a/ja-dflash2.gguf'
$root=Join-Path $PSScriptRoot 'models'
function Test-MuseFile([string]$Path,[long]$Size,[string]$Hash) {
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)) { return $false }
    if ((Get-Item -LiteralPath $Path).Length -ne $Size) { return $false }
    Write-Host "Checking SHA-256 of $Path ..."
    return ((Get-FileHash -Algorithm SHA256 -LiteralPath $Path).Hash -eq $Hash)
}
function Get-MuseFile([string]$Name,[string]$Override,[string]$Url,[long]$Size,[string]$Hash) {
    $dest=Join-Path $root $Name
    if ($Override) { $dest=$Override }
    if (Test-MuseFile $dest $Size $Hash) { return }
    if ($Override -or $VerifyOnly -or (Test-Path -LiteralPath $dest)) {
        throw "Missing or mismatched: $dest. Your files have not been replaced."
    }
    [void][IO.Directory]::CreateDirectory($root)
    $part=$dest+'.part'
    if (!(Test-Path -LiteralPath $part) -or (Get-Item -LiteralPath $part).Length -lt $Size) {
        Write-Host "Downloading $Name ($Size bytes). Run again to resume."
        $curl=Join-Path $env:WINDIR 'System32\curl.exe'
        & $curl -q --proto '=https' --proto-redir '=https' --fail --location --retry 3 --progress-bar --continue-at - --output $part $Url
        if ($LASTEXITCODE -ne 0) {throw "Download failed ($LASTEXITCODE). Check your connection or supply $Name manually."}
    }
    if (!(Test-MuseFile $part $Size $Hash)) {throw "Integrity check failed. Inspect $part, move it aside and try again."}
    [IO.File]::Move($part,$dest)
}
Get-MuseFile $base $env:MUSE_BASE_FILE "$meta/$base" 15686273440 'ded20b3bb3e98b9872a53e6e4c59b4b2e4c77d793c9559ac5c534d415addeb91'
Get-MuseFile 'ja-dflash2.gguf' $env:MUSE_DRAFT_FILE $ja 2177221120 'c237e40eae555e6522dadb23eb07edc32e61aa281a648c778f1d63815a1667fa'
if ($IncludeOfficialDraft) {
    Get-MuseFile $official $env:MUSE_OFFICIAL_DRAFT "$meta/$official" 1883980192 'f60ab6dee1087d830cea161e8b9aa0190fe4e1dd857a78caa892aa2664f461d2'
}
Write-Host 'Verified.'
