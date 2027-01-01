[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$GameRoot,[Parameter(Mandatory=$true)][string]$Output,[string]$Python='python.exe')
$ErrorActionPreference='Stop'
& $Python (Join-Path $PSScriptRoot 'generator\generate_cloth03.py') --game-root $GameRoot --output $Output
if($LASTEXITCODE -ne 0){throw 'Cloth03 local-only generation failed. Verify the official 03 files, Python 3.9+, UnityPy 1.25.4 and a compatible Windows D3DCompiler_47.'}
$hash=(Get-FileHash -LiteralPath $Output).Hash.ToLowerInvariant()
if($hash -ne '3958ffd53cb65eb9b1ba8a152d2b93a0e266eea1e13f9c9f6cb2acd7279a65ea'){throw 'Generated local candidate hash differs'}
Write-Output "CLOTH03_LOCAL_GENERATOR_PASS SHA256=$hash"
