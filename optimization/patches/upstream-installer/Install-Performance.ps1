param(
    [ValidateSet('Install','Restore')][string]$Action = 'Install',
    [Parameter(Mandatory=$true)][string]$GameRoot,
    [string]$BackupPath
)
$ErrorActionPreference = 'Stop'
$package = Split-Path -Parent $PSScriptRoot
$root = $null
$payload = Join-Path $package 'VaMPerformance/payload'
$state = $null
$folder = $null

function Digest([string]$Path) {
    if (Test-Path -LiteralPath $Path -PathType Leaf) {
        return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
    }
    return $null
}
function Child([string]$Base, [string]$Relative) {
    $prefix = [IO.Path]::GetFullPath($Base).TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar
    $path = [IO.Path]::GetFullPath((Join-Path $Base $Relative))
    if (-not $path.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "INVALID_RELATIVE_PATH $Relative"
    }
    return $path
}
function Stopped {
    foreach ($process in @(Get-Process -Name VaM -ErrorAction SilentlyContinue)) {
        $location = $process.Path
        if (-not $location) { throw 'PROCESS_PATH_UNAVAILABLE: exit VaM before installing' }
        if ([IO.Path]::GetFullPath($location) -eq (Join-Path $root 'VaM.exe')) {
            throw 'GAME_RUNNING: exit this VaM normally before installing'
        }
    }
}
function Save-State {
    $file = Join-Path $folder 'state.json'
    $state | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath ($file + '.tmp') -Encoding UTF8
    Move-Item -LiteralPath ($file + '.tmp') -Destination $file -Force
}
# Only the known BepInEx Performance .cfg may differ in UTF-8 BOM or CRLF/LF.
# Every candidate is SHA-256 compared against the journal's exact before/after hash.
function Test-ConfigFormatEquivalent([string]$Path,[string]$Expected) {
    if (-not $Expected -or -not (Test-Path -LiteralPath $Path -PathType Leaf)) { return $false }
    if ((Get-Item -LiteralPath $Path -Force).Length -gt 1MB) { return $false }
    $data = [IO.File]::ReadAllBytes($Path)
    $offset = 0
    if ($data.Length -ge 3 -and $data[0] -eq 239 -and $data[1] -eq 187 -and $data[2] -eq 191) { $offset = 3 }
    $utf8 = New-Object System.Text.UTF8Encoding($false,$true)
    try { $text = $utf8.GetString($data,$offset,$data.Length-$offset) } catch { return $false }
    $lf = $text.Replace("`r`n","`n")
    $variants = @($text, $lf, $lf.Replace("`n","`r`n"))
    $hash = [Security.Cryptography.SHA256]::Create()
    try {
        foreach ($v in $variants) {
            $raw=$utf8.GetBytes($v)
            foreach ($candidate in @([byte[]]$raw,[byte[]](@(239,187,191)+$raw))) {
                $hex=[BitConverter]::ToString($hash.ComputeHash([byte[]]$candidate)).Replace('-','').ToLowerInvariant()
                if($hex -eq $Expected){return $true}
            }
        }
        return $false
    } finally { $hash.Dispose() }
}
function Restore-State {
    if ([IO.Path]::GetFullPath($state.game) -ne $root) { throw 'BACKUP_GAME_ROOT_MISMATCH' }
    # Validate the whole transaction before restoring its first file.
    foreach ($row in @($state.entries)) {
        $path = Child $root $row.path
        $actual = Digest $path
        if ($actual -ne $row.before -and $actual -ne $row.after) {
            if ($row.path -ne 'BepInEx/config/vam.performance.unified.cfg' -or
                ((Get-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue).Attributes -band [IO.FileAttributes]::ReparsePoint) -or
                -not ((Test-ConfigFormatEquivalent $path $row.before) -or (Test-ConfigFormatEquivalent $path $row.after))) {
                throw "RESTORE_CONFLICT $($row.path)"
            }
            Write-Output "RESTORE_CONFIG_FORMAT_EQUIVALENT $($row.path)"
        }
        if ($null -ne $row.before -and (Digest (Child $folder $row.backup)) -ne $row.before) {
            throw "BACKUP_HASH_MISMATCH $($row.path)"
        }
    }
    $count = 0
    $rows = @($state.entries)
    [array]::Reverse($rows)
    foreach ($row in $rows) {
        $path = Child $root $row.path
        if ((Digest $path) -eq $row.before) { continue }
        Stopped
        if ($null -eq $row.before) { Remove-Item -LiteralPath $path }
        else { Copy-Item -LiteralPath (Child $folder $row.backup) -Destination $path -Force }
        if ((Digest $path) -ne $row.before) { throw "RESTORE_HASH_MISMATCH $($row.path)" }
        $count++
    }
    $state.status = 'restored'
    Save-State
    Write-Output "RESTORE_PASS restored=$count"
}

try {
    $root = [IO.Path]::GetFullPath($GameRoot)
    if ($root.Length -gt [IO.Path]::GetPathRoot($root).Length) { $root = $root.TrimEnd('\','/') }
    if (-not (Test-Path -LiteralPath (Join-Path $root 'VaM.exe') -PathType Leaf)) { throw 'VAM_EXE_MISSING' }
    Stopped
    if ($Action -eq 'Restore') {
        if (-not $BackupPath) {
            $candidate = Get-ChildItem -LiteralPath (Join-Path $root 'VaMPerformance/backups') -Filter state.json -Recurse |
                Sort-Object LastWriteTime -Descending | Where-Object {
                    (Get-Content -LiteralPath $_.FullName -Raw | ConvertFrom-Json).status -eq 'installed'
                } | Select-Object -First 1
            if (-not $candidate) { throw 'INSTALLED_BACKUP_NOT_FOUND' }
            $BackupPath = $candidate.DirectoryName
        }
        $folder = [IO.Path]::GetFullPath($BackupPath)
        $state = Get-Content -LiteralPath (Join-Path $folder 'state.json') -Raw | ConvertFrom-Json
        Restore-State
        exit 0
    }
    $manifest = Get-Content -LiteralPath (Join-Path $package 'VaMPerformance/payload.json') -Raw | ConvertFrom-Json
    if ((Digest (Join-Path $root 'UnityPlayer.dll')) -ne $manifest.unityPlayerSha256) { throw 'UNITY_VERSION_MISMATCH: requires the supported VaM 1.22.0.13 UnityPlayer' }
    if (-not (Test-Path -LiteralPath (Join-Path $root 'VaM_Data/Managed/Assembly-CSharp.dll') -PathType Leaf)) { throw 'ASSEMBLY_CSHARP_MISSING' }
    $plans = @()
    foreach ($item in @($manifest.files)) {
        $source = Child $payload $item.path
        if ((Digest $source) -ne $item.sha256) { throw "PAYLOAD_HASH_MISMATCH $($item.path)" }
        $path = Child $root $item.path
        if (Test-Path -LiteralPath $path) {
            $info = Get-Item -LiteralPath $path -Force
            if ($info.PSIsContainer -or ($info.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw "TARGET_NOT_REGULAR_FILE $($item.path)" }
        }
        $before = Digest $path
        if ($item.preserveExisting -and $null -ne $before) {
            if ($item.path -eq 'doorstop_config.ini') {
                $text = Get-Content -LiteralPath $path -Raw
                if ($text -notmatch '(?im)^\s*targetAssembly\s*=\s*BepInEx[\\/]core[\\/]BepInEx.Preloader.dll\s*$' -or
                    $text -notmatch '(?im)^\s*enabled\s*=\s*true\s*$') { throw 'DOORSTOP_CONFIG_CONFLICT' }
            }
            continue
        }
        if ($before -ne $item.sha256) {
            $plans += [pscustomobject]@{ path=$item.path; source=$source; before=$before; after=$item.sha256; backup=('files/' + $item.path) }
        }
    }
    if ($plans.Count -eq 0) { Write-Output 'INSTALL_PASS changed=0 existingConfigPreserved=1'; exit 0 }
    $folder = Join-Path $root ('VaMPerformance/backups/' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $folder -Force | Out-Null
    $entries = @()
    foreach ($row in $plans) {
        if ($null -ne $row.before) {
            $backup = Child $folder $row.backup
            New-Item -ItemType Directory -Path (Split-Path -Parent $backup) -Force | Out-Null
            Copy-Item -LiteralPath (Child $root $row.path) -Destination $backup
            if ((Digest $backup) -ne $row.before) { throw "BACKUP_HASH_MISMATCH $($row.path)" }
        }
        $entries += [pscustomobject]@{ path=$row.path; before=$row.before; after=$row.after; backup=$row.backup }
    }
    $state = [pscustomobject]@{ game=$root; packageVersion=$manifest.packageVersion; status='installing'; entries=$entries }
    Save-State
    foreach ($row in $plans) {
        Stopped
        $path = Child $root $row.path
        if ((Digest $path) -ne $row.before) { throw "TARGET_CHANGED_BEFORE_WRITE $($row.path)" }
        New-Item -ItemType Directory -Path (Split-Path -Parent $path) -Force | Out-Null
        Copy-Item -LiteralPath $row.source -Destination $path -Force
        if ((Digest $path) -ne $row.after) { throw "INSTALL_HASH_MISMATCH $($row.path)" }
    }
    & (Join-Path $PSScriptRoot 'Test-Compatibility.ps1') -GameRoot $root
    if ($LASTEXITCODE -ne 0) { throw 'POST_INSTALL_COMPATIBILITY_FAILED' }
    $state.status = 'installed'
    Save-State
    Write-Output "BACKUP_PATH=$folder"
    Write-Output "INSTALL_PASS changed=$($plans.Count) existingConfigPreserved=1"
    exit 0
} catch {
    $message = $_.Exception.Message
    if ($Action -eq 'Install' -and $null -ne $state -and $state.status -eq 'installing') {
        try { Restore-State; Write-Output 'FAILURE_ROLLBACK_PASS' }
        catch { Write-Output ('FAILURE_ROLLBACK_ERROR ' + $_.Exception.Message) }
    }
    Write-Output "INSTALLER_ERROR $message"
    exit 1
}
