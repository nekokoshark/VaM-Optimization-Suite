[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][Alias('Root')][string]$GameRoot,
    [ValidateSet('Check','Install','Restore')][string]$Action='Check'
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $GameRoot).ProviderPath.TrimEnd('\')
$profile = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'mono-profile.json') -Raw | ConvertFrom-Json
$base = '3c4bdfdee7f942d4f04f02f919e7e57d4d3a1bf966e317cd821742f35b775eda'
$target = '4829439127752424c4ee6d42c3e379337e125a470df51492ae2493455a336201'
$patchSha = '2739cd7946be982aa67117bf0f51c40c94a45503d628ecb700ad188f8c6041cc'
$expectedLength = 2884608
if ($profile.version -ne '1.22.0.3' -or $profile.base -ne $base -or $profile.target -ne $target -or $profile.patchSha256 -ne $patchSha -or $profile.length -ne $expectedLength -or $profile.patch -ne 'patches/mono03.xorz') {
    throw 'Unexpected 1.22.0.3 Mono profile.'
}
function Sha([string]$path) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing file: $path" }
    return (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
}
function RequireHash([string]$path,[string]$expected) {
    $actual=Sha $path
    if ($actual -ne $expected) { throw "Unexpected SHA256 for $path (actual $actual)" }
}
RequireHash (Join-Path $root 'VaM.exe') '9f5959a81214322c8246d4915308bceb06ad23f9675b20b9e88b39e028a93bfd'
RequireHash (Join-Path $root 'UnityPlayer.dll') '29a6b8bc7f71da08556d4f8a35d257f90d09d0d83b9f28b7df5bef3b5efb534b'
$mono = Join-Path $root 'Mono\EmbedRuntime\mono.dll'
$backupDir = Join-Path $root 'VaMOptimizationSuite\mono03'
$backup = Join-Path $backupDir 'mono.original.dll'
$patch = Join-Path $PSScriptRoot 'patches\mono03.xorz'
RequireHash $patch $patchSha
$current = Sha $mono
if ($current -notin @($base,$target)) { throw "Unknown Mono build; this installer will not overwrite it ($current)." }
$hasBackup = Test-Path -LiteralPath $backup -PathType Leaf
if ($hasBackup) { RequireHash $backup $base }
if ($current -eq $target -and -not $hasBackup) { throw 'Optimized Mono exists without its exact original backup. Refusing to adopt an untracked install.' }
if ($Action -eq 'Check') {
    $state = if($current -eq $base) {'Original'} else {'Optimized'}
    Write-Output "MONO03_CHECK_PASS state=$state sha=$current backup=$hasBackup"
    exit 0
}
if ($Action -eq 'Install') {
    RequireHash (Join-Path $root 'VaM_Data\Managed\Assembly-CSharp.dll') '6817470f0f82d668461fba2e58ce2a954ab5ae68f0f9da693330ab2cb50fe6bb'
}
if (($Action -eq 'Install' -and $current -eq $target) -or ($Action -eq 'Restore' -and $current -eq $base)) {
    Write-Output ('MONO03_'+$Action+'_PASS already-in-requested-state sha='+$current)
    exit 0
}
# Never modify Mono in a running target instance. Other VaM installations
# may remain open; only this exact directory is relevant.
foreach ($p in @(Get-Process -ErrorAction SilentlyContinue | Where-Object {$_.ProcessName -in @('VaM','VaMSteamVR')})) {
    $exePath = $p.Path
    if (-not $exePath) { throw "Cannot determine path of running VaM process $($p.Id); close before proceeding." }
    if ([string]::Equals([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($exePath)).TrimEnd('\'),$root,[StringComparison]::OrdinalIgnoreCase)) {
        throw 'Close this VaM instance before changing Mono.'
    }
}
$stage = Join-Path ([IO.Path]::GetDirectoryName($mono)) ('mono.'+[Guid]::NewGuid().ToString('N')+'.stage')
$displaced = $stage + '.displaced'
try {
    if ($Action -eq 'Install') {
        # The profile locks a zlib-wrapped binary XOR difference, never a
        # complete game DLL. DeflateStream accepts the raw deflate payload.
        $compressed=[IO.File]::ReadAllBytes($patch)
        if ($compressed.Length -lt 6) { throw 'Truncated Mono patch.' }
        $source=[IO.MemoryStream]::new($compressed,2,$compressed.Length-6)
        $inflated=[IO.MemoryStream]::new()
        try {
            $zs=[IO.Compression.DeflateStream]::new($source,[IO.Compression.CompressionMode]::Decompress)
            try {$zs.CopyTo($inflated)} finally {$zs.Dispose()}
            $xor=$inflated.ToArray()
        } finally {$inflated.Dispose();$source.Dispose()}
        if ($xor.Length -ne $expectedLength) { throw 'Unexpected Mono patch length.' }
        $before=[IO.File]::ReadAllBytes($mono)
        $after=[byte[]]::new($expectedLength)
        for ($i=0; $i -lt $expectedLength; $i++) {
            if ($i -lt $before.Length) { $after[$i]=[byte]($xor[$i] -bxor $before[$i]) }
            else { $after[$i]=$xor[$i] }
        }
        [IO.File]::WriteAllBytes($stage,$after)
        RequireHash $stage $target
        RequireHash $mono $base
        if (-not $hasBackup) {
            New-Item -ItemType Directory -Path $backupDir -Force | Out-Null
            [IO.File]::Replace($stage,$mono,$backup)
        } else {
            RequireHash $backup $base
            [IO.File]::Replace($stage,$mono,$displaced)
        }
        RequireHash $backup $base
        RequireHash $mono $target
        Write-Output "MONO03_Install_PASS sha=$target"
    } else {
        RequireHash $backup $base
        [IO.File]::Copy($backup,$stage)
        RequireHash $stage $base
        RequireHash $mono $target
        [IO.File]::Replace($stage,$mono,$displaced)
        RequireHash $mono $base
        Write-Output "MONO03_Restore_PASS sha=$base"
    }
} finally {
    if (Test-Path -LiteralPath $stage -PathType Leaf) { Remove-Item -LiteralPath $stage -Force }
    if (Test-Path -LiteralPath $displaced -PathType Leaf) { Remove-Item -LiteralPath $displaced -Force }
}

