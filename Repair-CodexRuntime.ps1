$ErrorActionPreference = 'Stop'
$env:PSModulePath = "$PSHOME\Modules;" + $env:PSModulePath
$package = Get-AppxPackage -Name OpenAI.Codex | Where-Object PackageFamilyName -eq 'OpenAI.Codex_2p2nqsd0c76g0'
if (@($package).Count -ne 1 -or $package.Status -ne 'Ok') { throw 'Expected one healthy Codex installation.' }
$source = Join-Path $package.InstallLocation 'app\resources\cua_node'
$cache = Join-Path $env:LOCALAPPDATA 'OpenAI\Codex\runtimes\cua_node'
if (-not (Test-Path -LiteralPath "$source\bin\node_modules" -PathType Container)) { throw 'Unknown runtime layout.' }

# Match the desktop client's cache key, including the forward slashes and NULs.
function Get-CodexFileDigest([string]$filePath) {
    $stream = [IO.File]::OpenRead($filePath)
    try {
        $hasher = [Security.Cryptography.SHA256]::Create()
        try { return [BitConverter]::ToString($hasher.ComputeHash($stream)).Replace('-','').ToLowerInvariant() }
        finally { $hasher.Dispose() }
    } finally { $stream.Dispose() }
}
$material = ''
foreach ($name in 'manifest.json','bin/node.exe','bin/node_repl.exe') {
    $hex = Get-CodexFileDigest (Join-Path $source $name)
    $material += $name + [char]0 + $hex + [char]0
}
$sha = [Security.Cryptography.SHA256]::Create()
try {
    $key = [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($material))).Replace('-','').Substring(0,16).ToLowerInvariant()
} finally { $sha.Dispose() }
$target = Join-Path $cache $key
Write-Output "Codex $($package.Version)  Runtime $key"
function Confirm-CodexRuntimeFiles([string]$folder) {
    $count = 0
    foreach ($file in [IO.Directory]::EnumerateFiles($source, '*', [IO.SearchOption]::AllDirectories)) {
        $copy = Join-Path $folder $file.Substring($source.Length + 1)
        if ((Get-CodexFileDigest $file) -ne (Get-CodexFileDigest $copy)) {
            throw "Runtime file mismatch at $copy"
        }
        $count++
    }
    Write-Output "Verified $count files (SHA-256)."
}
if (Test-Path -LiteralPath $target) {
    Confirm-CodexRuntimeFiles $target
    Write-Output 'Runtime already present.'
    return
}
[void][IO.Directory]::CreateDirectory($cache)
$stage = Join-Path $cache ('.repair-' + [Guid]::NewGuid().ToString('N'))
# Publish a complete, verified tree in one rename. Allow transient locks to clear.
try {
    Copy-Item -LiteralPath $source -Destination $stage -Recurse -Force
    Confirm-CodexRuntimeFiles $stage
    for ($i = 0; $i -lt 40; $i++) {
        try {
            [IO.Directory]::Move($stage, $target)
            Write-Output "Ready at $target (attempt $($i+1))."
            break
        } catch {
            if (Test-Path -LiteralPath $target) { Confirm-CodexRuntimeFiles $target; break }
            if ($i -eq 39) { throw }
            Start-Sleep -Milliseconds 500
        }
    }
} finally {
    if ((Test-Path -LiteralPath $stage) -and ([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($stage)) -eq $cache) -and
        ([IO.Path]::GetFileName($stage) -match '^\.repair-[a-f0-9]{32}$')) {
        Remove-Item -LiteralPath $stage -Recurse -Force
    }
}
