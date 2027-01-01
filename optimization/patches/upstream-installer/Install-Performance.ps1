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
# The mutable-config exception is restricted to the one exact path in a normal transaction.
$mutableConfig = 'BepInEx/config/vam.performance.unified.cfg'
function Assert-NoReparse([string]$Path) {
    $walk = [IO.Path]::GetFullPath($Path)
    while ($walk) {
        $item = Get-Item -LiteralPath $walk -Force -ErrorAction SilentlyContinue
        if ($item -and ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "TARGET_NOT_REGULAR_FILE $walk"
        }
        $parent = Split-Path -Parent $walk
        if (-not $parent -or $parent -eq $walk) { break }
        $walk = $parent
    }
}
function Assert-ConfigRow($row,[string]$path) {
    if ($row.after -notmatch '^[a-fA-F0-9]{64}$' -or
        ($null -ne $row.before -and $row.before -notmatch '^[a-fA-F0-9]{64}$') -or
        $row.backup -cne ('files/' + $mutableConfig)) { throw "RESTORE_CONFLICT $($row.path)" }
    Assert-NoReparse $path
    if (Test-Path -LiteralPath $path -PathType Container) { throw "TARGET_NOT_REGULAR_FILE $path" }
    Assert-NoReparse (Join-Path $folder 'state.json')
    if ($null -ne $row.before) { Assert-NoReparse (Child $folder $row.backup) }
}
function Preserve-ModifiedConfig([string]$Path,[string]$Expected) {
    Stopped
    Assert-NoReparse $Path
    if ((Digest $Path) -ne $Expected) { throw "RESTORE_CONFLICT $mutableConfig" }
    $saveDir = Child $folder 'user-config-backups'
    Assert-NoReparse $saveDir
    if (-not (Test-Path -LiteralPath $saveDir -PathType Container)) {
        New-Item -ItemType Directory -Path $saveDir | Out-Null
    }
    Assert-NoReparse $saveDir
    $name = 'vam.performance.unified.' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + $Expected + '-' + [guid]::NewGuid().ToString('N') + '.cfg'
    $copy = Child $saveDir $name
    # File.Copy(false) will never overwrite a previous recovery copy.
    [IO.File]::Copy($Path,$copy,$false)
    if ((Digest $copy) -ne $Expected -or (Digest $Path) -ne $Expected) {
        throw "USER_CONFIG_BACKUP_HASH_MISMATCH $copy"
    }
    Write-Output "RESTORE_USER_CONFIG_SAVED $copy"
    Write-Output "RESTORE_USER_CONFIG_SHA256 $Expected"
}
function Restore-State {
    if ([IO.Path]::GetFullPath($state.game) -ne $root) { throw 'BACKUP_GAME_ROOT_MISMATCH' }
    if ($state.status -notin @('installing','installed','restoring','restored')) { throw 'RESTORE_CONFLICT invalid transaction status' }
    $preserve = $null
    $missingConfig = $null
    $seen = @{}
    # Validate the whole transaction before creating any extra copy or restoring its first file.
    foreach ($row in @($state.entries)) {
        $path = Child $root $row.path
        if ($seen.ContainsKey($path)) { throw "RESTORE_CONFLICT duplicate $($row.path)" }
        $seen[$path] = $true
        Assert-NoReparse $path
        if (Test-Path -LiteralPath $path -PathType Container) { throw "TARGET_NOT_REGULAR_FILE $path" }
        if ($null -ne $row.before) { Assert-NoReparse (Child $folder $row.backup) }
        $config = $row.path -ceq $mutableConfig
        if ($config) { Assert-ConfigRow $row $path }
        $actual = Digest $path
        if ($state.status -eq 'restored' -and $actual -ne $row.before) { throw "RESTORE_CONFLICT $($row.path)" }
        if ($actual -ne $row.before -and $actual -ne $row.after) {
            if (-not $config) { throw "RESTORE_CONFLICT $($row.path)" }
            if ($null -eq $actual) {
                # The user may have renamed the cfg away. Restore the verified original, without touching the renamed file.
                $missingConfig = $path
            } else {
                $preserve = [pscustomobject]@{path=$path;hash=$actual}
                if ((Test-ConfigFormatEquivalent $path $row.before) -or (Test-ConfigFormatEquivalent $path $row.after)) {
                    Write-Output "RESTORE_CONFIG_FORMAT_EQUIVALENT $($row.path)"
                }
            }
        }
        if ($null -ne $row.before -and (Digest (Child $folder $row.backup)) -ne $row.before) {
            throw "BACKUP_HASH_MISMATCH $($row.path)"
        }
    }
    # Preserve current bytes before any removal/copy. An interrupted run may leave an extra unique
    # copy; retry remains safe, and the original journal and original backup are never overwritten.
    if ($preserve) { Preserve-ModifiedConfig $preserve.path $preserve.hash }
    $count = 0
    $rows = @($state.entries)
    [array]::Reverse($rows)
    foreach ($row in $rows) {
        $path = Child $root $row.path
        Assert-NoReparse $path
        if (Test-Path -LiteralPath $path -PathType Container) { throw "TARGET_NOT_REGULAR_FILE $path" }
        if ($row.path -ceq $mutableConfig) { Assert-ConfigRow $row $path }
        if ((Digest $path) -eq $row.before) { continue }
        Stopped
        $actual = Digest $path
        if ($actual -eq $row.before) { continue }
        # Recheck against the verified preflight/copy; do not overwrite a late change.
        if ($actual -ne $row.after -and
            (-not $preserve -or $path -ne $preserve.path -or $actual -ne $preserve.hash) -and
            ($path -ne $missingConfig -or $null -ne $actual)) { throw "RESTORE_CONFLICT $($row.path)" }
        if ($null -eq $row.before) { Remove-Item -LiteralPath $path }
        else {
            $backup = Child $folder $row.backup
            Assert-NoReparse $backup
            if ((Digest $backup) -ne $row.before) { throw "BACKUP_HASH_MISMATCH $($row.path)" }
            Copy-Item -LiteralPath $backup -Destination $path -Force
        }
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
