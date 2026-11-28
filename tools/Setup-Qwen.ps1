# Windows PowerShell 5.1+. Optional -Assets accepts the two official files for an offline install.
param([string]$Assets)
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
$base=Join-Path $env:LOCALAPPDATA 'WhaleChat'
$target=Join-Path $base 'qwen-0.6b-q8-b11404'
$downloads=Join-Path $base 'qwen-downloads'
$model='Qwen3-Embedding-0.6B-Q8_0.gguf'
$runtime='llama-b11404-bin-win-cpu-x64.zip'
$modelHash='06507c7b42688469c4e7298b0a1e16deff06caf291cf0a5b278c308249c3e439'
$runtimeHash='c583d6a9a34d21c9b9d5c4e30a36ebc390c72befb537ec6acc89caa2fd9d86bf'
function Fetch($name,$url,$hash) {
    $file=Join-Path $downloads $name
    if($Assets) { $file=Join-Path $Assets $name }
    elseif (!(Test-Path -LiteralPath $file)) {
        $part=$file+'.part'
        Write-Host "Downloading $name"
        & curl.exe --fail --location --retry 2 --connect-timeout 15 --continue-at - --output $part $url
        if($LASTEXITCODE -ne 0) { throw "Download failed: $name. Re-run to resume, or use -Assets for offline setup." }
        if((Get-FileHash -LiteralPath $part -Algorithm SHA256).Hash -ne $hash) {
            Remove-Item -LiteralPath $part
            throw "Downloaded checksum mismatch: $name"
        }
        Move-Item -LiteralPath $part -Destination $file
    }
    if((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $hash) {throw "Checksum mismatch: $name"}
    return $file
}
$null=New-Item -ItemType Directory -Path $downloads -Force
$lock=[IO.File]::Open((Join-Path $downloads 'install.lock'),'OpenOrCreate','ReadWrite','None')
try {
    if((Test-Path -LiteralPath (Join-Path $target 'llama-server.exe')) -and (Test-Path -LiteralPath (Join-Path $target $model))) {
        Write-Host 'Local Qwen is already installed.'
        return
    }
    $zip=Fetch $runtime "https://github.com/ggml-org/llama.cpp/releases/download/b11404/$runtime" $runtimeHash
    $gguf=Fetch $model "https://huggingface.co/Qwen/Qwen3-Embedding-0.6B-GGUF/resolve/main/$model" $modelHash
    $stage=Join-Path $downloads ([guid]::NewGuid().ToString('N'))
    Expand-Archive -LiteralPath $zip -DestinationPath $stage
    $servers=@(Get-ChildItem -LiteralPath $stage -File -Recurse -Filter 'llama-server.exe')
    if($servers.Count -ne 1) {throw 'Unexpected llama.cpp archive layout.'}
    $ready=$servers[0].Directory.FullName
    Copy-Item -LiteralPath $gguf -Destination (Join-Path $ready $model)
    [IO.Directory]::Move($ready,$target)
    Write-Host 'Installed. WhaleChat will start local Qwen on demand.'
} finally { $lock.Dispose() }
