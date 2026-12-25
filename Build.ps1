$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /resource:Repair-CodexRuntime.ps1,runtime.ps1 /out:Codex-Repair.exe Repair.cs
if ($LASTEXITCODE) {throw 'Build failed'}
Get-FileHash .\Codex-Repair.exe
