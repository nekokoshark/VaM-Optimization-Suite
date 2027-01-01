param([string]$CacheRoot=(Join-Path $env:LOCALAPPDATA 'VaM-Optimization-Suite\Installer\deps'))
$ErrorActionPreference='Stop'
$s=Join-Path $env:windir 'System32'
$required=@('vcruntime140.dll','vcruntime140_1.dll','msvcp140.dll')
$missing=@($required|Where-Object{!(Test-Path -LiteralPath (Join-Path $s $_) -PathType Leaf)})
if(!$missing.Count){Write-Host 'Microsoft VC++ x64 runtime detected. No download needed.';exit 0}
New-Item -ItemType Directory -Path $CacheRoot -Force|Out-Null
$dest=Join-Path $CacheRoot 'vc_redist.x64.exe'
if(!(Test-Path -LiteralPath $dest)){
 $tmp=$dest+'.'+[Guid]::NewGuid().ToString('N')+'.download'
 & curl.exe --fail --location --proto '=https' --proto-redir '=https' --connect-timeout 20 --max-time 300 --silent --show-error 'https://aka.ms/vs/17/release/vc_redist.x64.exe' -o $tmp
 if($LASTEXITCODE){throw 'Microsoft runtime download failed'}
 Move-Item -LiteralPath $tmp -Destination $dest
}
$sig=Get-AuthenticodeSignature -LiteralPath $dest
if($sig.Status -ne 'Valid' -or !$sig.SignerCertificate -or $sig.SignerCertificate.Subject -notmatch 'CN=Microsoft Corporation'){throw 'Microsoft runtime signature validation failed; not executed'}
Write-Host "Official Microsoft signed VC++ installer; SHA256: $((Get-FileHash -LiteralPath $dest -Algorithm SHA256).Hash)"
Write-Host 'Installing the required VC++ runtime. If Windows requests elevation, the user must approve it.'
$p=Start-Process -FilePath $dest -ArgumentList @('/install','/passive','/norestart') -Wait -PassThru
if($p.ExitCode -notin 0,1638,3010){throw "Microsoft runtime installer returned $($p.ExitCode)"}
if(@($required|Where-Object{!(Test-Path -LiteralPath (Join-Path $s $_) -PathType Leaf)}).Count){throw 'Microsoft runtime missing after install; restart or repair before retrying'}
Write-Host 'VC++ runtime dependency check passes.'
