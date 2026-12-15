@echo off
setlocal
set "ARCHERY_SETUP_BATCH=%~f0"
set "ARCHERY_MODE=%~1"
set "ARCHERY_ENTRY=%~f2"
powershell.exe -NoProfile -NonInteractive -Command ^
    "$text = [IO.File]::ReadAllText($env:ARCHERY_SETUP_BATCH);" ^
    "$marker = [regex]::Match($text, '(?m)^# POWERSHELL\r?$'); if (-not $marker.Success) { exit 1 };" ^
    "& ([scriptblock]::Create($text.Substring($marker.Index + $marker.Length)))"
exit /b %errorlevel%

# POWERSHELL
$ErrorActionPreference = 'Stop'

function Test-Placeholder([string] $value) {
    return $value.Trim().Trim('"').Trim("'") -match '^(\*{3,}|<[^<>]+>|REPLACE_ME|CHANGE_ME|YOUR_[A-Z0-9_]+)$'
}

# Read the local account from Info.Properties without changing the file.
# Example: UserAccount:{TestUser} selects TestUser for log and evidence filenames.
function Read-ArcheryUser([string] $path) {
    if (-not [IO.File]::Exists($path)) {
        [IO.File]::Copy("$path.example", $path)
        Write-Host 'Created Docs/Info.Properties from the shared template.'
    }

    $entries = @([IO.File]::ReadAllLines($path) | Where-Object { $_ -match '^\s*UserAccount\b' })
    if ($entries.Count -ne 1 -or $entries[0] -notmatch '^\s*UserAccount\s*:\s*\{([^{}]*)\}\s*$') {
        throw 'Set exactly one UserAccount:{name} in Docs/Info.Properties.'
    }
    $name = $Matches[1].Trim().Normalize()
    if (-not $name) {
        throw 'Fill in UserAccount:{name} in Docs/Info.Properties and run Setting.bat again.'
    }
    $pattern = '\A(?!(?:CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])\.)[\p{L}\p{Nd}][\p{L}\p{Nd}_.-]{0,39}\z'
    if ($name -notmatch $pattern) {
        throw 'Invalid UserAccount in Docs/Info.Properties. Use 1-40 letters, digits, dots, underscores or hyphens. Start with a letter or digit.'
    }
    return $name
}

# Create only missing JSON files so repeated setup keeps all pending changes.
# Example: kyumin_Test.json starts with [] and survives the next setup.
function Initialize-DocumentChanges([string] $root, [string] $name) {
    $folder = Join-Path $root 'Docs\JSON'
    [void][IO.Directory]::CreateDirectory($folder)
    foreach ($book in 'Project', 'Test', 'Error', 'Archive') {
        $path = Join-Path $folder "${name}_${book}.json"
        if (-not [IO.File]::Exists($path)) {
            [IO.File]::WriteAllText($path, '[]' + [Environment]::NewLine, [Text.UTF8Encoding]::new($false))
        }
    }
}

try {
    $root = Split-Path -Parent (Split-Path -Parent $env:ARCHERY_SETUP_BATCH)
    $docs = Join-Path $root 'Docs'
    . ([scriptblock]::Create([IO.File]::ReadAllText((Join-Path $docs 'Agent\report.ps1'))))
    $account = Join-Path $docs 'Info.Properties'
    if ($env:ARCHERY_MODE -eq '--evidence') {
        if (-not [IO.File]::Exists($account)) { throw 'Missing Docs/Info.Properties.' }
        $logUser = Read-ArcheryUser $account
        $entry = [IO.File]::ReadAllText($env:ARCHERY_ENTRY) | ConvertFrom-Json
        if ($entry.status -notin @('PASS', 'FAIL', 'PARTIAL')) { throw 'Expected PASS, FAIL or PARTIAL.' }
        Write-Output (Add-DailyEvidence $docs $logUser $entry)
        exit 0
    }
    if ($env:ARCHERY_MODE) { throw 'Usage: Setting.bat [--evidence entry.json]' }
    $logUser = Read-ArcheryUser $account
    $template = Join-Path $root '.env.example'
    $destination = Join-Path $root '.env'
    $assignment = '^\s*(?:export\s+)?(?<key>[A-Za-z_][A-Za-z0-9_]*)\s*=\s*(?<value>.*)$'
    $hasDestination = [IO.File]::Exists($destination)
    $templateLines = [IO.File]::ReadAllLines($template)
    $lines = [Collections.Generic.List[string]]::new()
    $positions = [Collections.Generic.Dictionary[string,int]]::new([StringComparer]::Ordinal)

    if ($hasDestination) {
        $lines.AddRange([IO.File]::ReadAllLines($destination))
        for ($i = 0; $i -lt $lines.Count; $i++) {
            if ($lines[$i] -match $assignment) {
                $positions[$Matches.key] = $i
            }
        }
    }

    $missing = [Collections.Generic.List[string]]::new()
    $changed = -not $hasDestination
    foreach ($line in $templateLines) {
        if ($line -notmatch $assignment) {
            if (-not $hasDestination) { $lines.Add($line) }
            continue
        }

        $key = $Matches.key
        $default = $Matches.value
        $index = 0
        $present = $positions.TryGetValue($key, [ref]$index)
        if ($present -and $lines[$index] -match $assignment -and
            -not (Test-Placeholder $Matches.value)) {
            continue
        }

        $value = [Environment]::GetEnvironmentVariable($key)
        if ($null -ne $value -and -not (Test-Placeholder $value)) {
            if ($value -match '[\r\n]') {
                throw "Environment variable $key must be a single line."
            }
            $entry = $key + "='" + $value.Replace("'", "\'") + "'"
        } elseif (Test-Placeholder $default) {
            $missing.Add($key)
            continue
        } else {
            $entry = $line
        }

        if ($present) {
            $lines[$index] = $entry
        } else {
            $lines.Add($entry)
        }
        $changed = $true
    }

    if ($missing.Count) {
        throw ('Set these Windows environment variables and run again: ' + ($missing -join ', '))
    }

    if ($changed) {
        $temporary = Join-Path $root ('.env.setup-' + [Guid]::NewGuid().ToString('N'))
        try {
            [IO.File]::WriteAllLines($temporary, $lines, [Text.UTF8Encoding]::new($false))
            if ($hasDestination) {
                [IO.File]::Replace($temporary, $destination, [System.Management.Automation.Language.NullString]::Value)
            } else {
                [IO.File]::Move($temporary, $destination)
            }
        } finally {
            if ([IO.File]::Exists($temporary)) { [IO.File]::Delete($temporary) }
        }
        Write-Host 'Local .env configured.'
    } else {
        Write-Host 'Local .env is already configured.'
    }
    Initialize-DocumentChanges $root $logUser
    Write-SetupRecord $docs $logUser $changed
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}
