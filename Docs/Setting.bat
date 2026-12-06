@echo off
setlocal
set "ARCHERY_SETUP_BATCH=%~f0"
powershell.exe -NoProfile -NonInteractive -Command "$file = $env:ARCHERY_SETUP_BATCH; $text = [IO.File]::ReadAllText($file); $marker = [regex]::Match($text, '(?m)^# POWERSHELL\r?$'); if (-not $marker.Success) { exit 1 }; & ([scriptblock]::Create($text.Substring($marker.Index + $marker.Length)))"
exit /b %errorlevel%

# POWERSHELL
$ErrorActionPreference = 'Stop'

function Test-Placeholder([string] $value) {
    return $value.Trim().Trim('"').Trim("'") -match '^(\*{3,}|<[^<>]+>|REPLACE_ME|CHANGE_ME|YOUR_[A-Z0-9_]+)$'
}

try {
    $root = Split-Path -Parent (Split-Path -Parent $env:ARCHERY_SETUP_BATCH)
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
                [IO.File]::Replace($temporary, $destination, $null)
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
} catch {
    [Console]::Error.WriteLine($_.Exception.Message)
    exit 1
}
