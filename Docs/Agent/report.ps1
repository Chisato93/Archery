# Escape report input before inserting it into HTML text.
# Example: a literal <script> in test output is displayed as text.
function ConvertTo-ReportText([string] $text) {
    return [Net.WebUtility]::HtmlEncode($text)
}

# Build the expected/actual table and optional offline attachments.
# Example: a PNG supplied in images becomes a self-contained figure.
function Get-EvidenceBody($entry) {
    if (-not $entry.checks) { throw 'Expected at least one check.' }
    $body = '<table><thead><tr><th>확인 항목</th><th>기대 결과</th><th>실제 결과</th></tr></thead><tbody>'
    foreach ($check in $entry.checks) {
        $body += '<tr>'
        foreach ($key in 'name', 'expected', 'actual') {
            if ([string]::IsNullOrWhiteSpace($check.$key)) { throw "Missing check field: $key" }
            $body += '<td>' + (ConvertTo-ReportText $check.$key) + '</td>'
        }
        $body += '</tr>'
    }
    $body += '</tbody></table>'
    if ($entry.limitations) { $body += '<aside>' + (ConvertTo-ReportText $entry.limitations) + '</aside>' }
    foreach ($image in $entry.images) {
        $type = switch ([IO.Path]::GetExtension($image.path)) {
            '.png' { 'png' }
            '.jpg' { 'jpeg' }
            '.jpeg' { 'jpeg' }
            default { throw 'Use a local PNG or JPEG image.' }
        }
        $caption = ConvertTo-ReportText $image.caption
        $data = [Convert]::ToBase64String([IO.File]::ReadAllBytes($image.path))
        $body += "<figure><img alt=`"$caption`" src=`"data:image/$type;base64,$data`"><figcaption>$caption</figcaption></figure>"
    }
    if ($entry.details) {
        $text = ConvertTo-ReportText $entry.details
        $body += "<details><summary>실행 기록 보기</summary><pre>$text</pre></details>"
    }
    return $body
}

# Append one navigation link, overview row and panel, then count every run.
# Example: a successful retry of API-01 keeps the failed API-01 tab and creates API-01-2.
function Add-ReportPanel([string] $html, $entry, $now) {
    foreach ($marker in '<!--tabs-->', '<!--rows-->', '<!--reports-->', '<span id="summary">', '<b id="count">') {
        if ([regex]::Matches($html, [regex]::Escape($marker)).Count -ne 1) { throw 'Invalid daily report structure.' }
    }
    if (-not $html.TrimEnd().EndsWith('</html>') -or $html -notmatch '<article id="overview">') {
        throw 'Invalid daily report structure.'
    }
    $tabIds = [regex]::Matches($html, '<article id="([^"]+)">') | ForEach-Object { $_.Groups[1].Value }
    $rowIds = [regex]::Matches($html, '<a class="row" href="#([^"]+)">') | ForEach-Object { $_.Groups[1].Value }
    $navIds = [regex]::Matches($html, '<a href="#([^"]+)"><small>') | ForEach-Object { $_.Groups[1].Value }
    $expectedIds = (@('overview') + @($rowIds | Where-Object { $_ })) -join ','
    if (($tabIds -join ',') -cne $expectedIds -or ($rowIds -join ',') -cne ($navIds -join ',')) {
        throw 'Invalid daily report structure.'
    }
    if ($entry.id -isnot [string] -or $entry.id -cnotmatch '^[A-Za-z0-9][A-Za-z0-9_-]*\z' -or $entry.id -eq 'overview') {
        throw 'Invalid evidence ID.'
    }
    foreach ($key in 'title', 'summary', 'purpose') {
        if ([string]::IsNullOrWhiteSpace($entry.$key)) { throw "Missing evidence field: $key" }
    }
    $id = $entry.id
    $suffix = 1
    while ($html.Contains("id=`"$id`"")) {
        $suffix++
        $id = "$($entry.id)-$suffix"
    }
    $badge = switch ($entry.status) {
        'PASS' { '<b class="badge">통과</b>' }
        'FAIL' { '<b class="badge fail">실패</b>' }
        'PARTIAL' { '<b class="badge partial">부분 검증</b>' }
        'SETUP' { '<b class="badge neutral">설정 완료</b>' }
        default { throw 'Unknown evidence status.' }
    }
    $clock = $now.ToString('HH:mm:ss', [Globalization.CultureInfo]::InvariantCulture)
    $time = $clock.Substring(0, 5)
    $title = ConvertTo-ReportText $entry.title
    $summary = ConvertTo-ReportText $entry.summary
    $purpose = ConvertTo-ReportText $entry.purpose
    $body = Get-EvidenceBody $entry
    $tab = "<a href=`"#$id`"><small>$time</small>$title</a>"
    $row = "<a class=`"row`" href=`"#$id`"><time>$time</time><b>$title</b>$badge<span>$summary</span></a>"
    $panel = @"
<article id="$id"><div class="meta"><b>$id · $clock JST</b>$badge</div>
<h2>$summary</h2><p>$purpose</p>
$body
</article>
"@
    $html = $html.Replace('<!--tabs-->', "$tab`n<!--tabs-->").Replace('<!--rows-->', "$row`n<!--rows-->")
    $html = $html.Replace('<!--reports-->', "$panel`n<!--reports-->")
    $overview = $html.Substring(0, $html.IndexOf('<!--rows-->'))
    $totals = foreach ($label in '통과', '실패', '부분 검증', '설정 완료') {
        $n = [regex]::Matches($overview, "<b class=`"badge[^>]*>$label</b>").Count
        "$label ${n}건"
    }
    $count = [regex]::Matches($overview, '<a class="row"').Count
    $html = $html -replace '<span id="summary">[^<]*</span>', ('<span id="summary">' + ($totals -join '　·　') + '</span>')
    $html = $html -replace '<b id="count">[^<]*</b>', ('<b id="count">검증 기록 ' + $count + '건</b>')
    return @{ Html = $html; Id = $id }
}

# Serialize daily writes and replace only after building a complete report.
# Example: an invalid attachment leaves all existing tabs intact.
function Add-DailyEvidence($docs, $name, $entry, $now = (Get-ReportTime)) {
    $culture = [Globalization.CultureInfo]::InvariantCulture
    $day = $now.ToString('yyyyMMdd', $culture)
    $folder = Join-Path $docs 'Evidence'
    [void][IO.Directory]::CreateDirectory($folder)
    $file = "${day}_${name}.html"
    $path = Join-Path $folder $file
    $tmp = "$path.$([Guid]::NewGuid().ToString('N')).tmp"
    $utf8 = [Text.UTF8Encoding]::new($false, $true)
    $lock = [IO.FileStream]::new("$path.lock", [IO.FileMode]::OpenOrCreate, [IO.FileAccess]::ReadWrite,
        [IO.FileShare]::None, 4096, [IO.FileOptions]::DeleteOnClose)
    try {
        $exists = [IO.File]::Exists($path)
        if ($exists) {
            $html = [IO.File]::ReadAllText($path, $utf8)
        } else {
            $html = [IO.File]::ReadAllText((Join-Path $docs 'Agent\report.html'), $utf8)
            $html = $html.Replace('{{date}}', $now.ToString('yyyy.MM.dd', $culture)).Replace('{{user}}', $name)
        }
        $panel = Add-ReportPanel $html $entry $now
        [IO.File]::WriteAllText($tmp, $panel.Html, $utf8)
        if ($exists) {
            [IO.File]::Replace($tmp, $path, [System.Management.Automation.Language.NullString]::Value)
        } else {
            [IO.File]::Move($tmp, $path)
        }
    } finally {
        $lock.Dispose()
        if ([IO.File]::Exists($tmp)) { [IO.File]::Delete($tmp) }
    }
    return "Docs/Evidence/$file#$($panel.Id)"
}

# Use the same local day for the HTML report and setup log.
# Example: 15:00 UTC starts the next day's report in Tokyo.
function Get-ReportTime {
    return [TimeZoneInfo]::ConvertTimeBySystemTimeZoneId([DateTime]::UtcNow, 'Tokyo Standard Time')
}

# Record setup outcomes without copying configuration values.
# Example: a repeated run appends a new SETUP tab and logs its fragment.
function Write-SetupRecord($docs, $name, $changed) {
    $now = Get-ReportTime
    $day = $now.ToString('yyyyMMdd', [Globalization.CultureInfo]::InvariantCulture)
    $state = if ($changed) { '로컬 설정 갱신' } else { '기존 설정 유지' }
    $entry = @{
        id = 'SETUP-' + $now.ToString('HHmmss_fffffff')
        status = 'SETUP'
        title = '환경 설정'
        summary = "개발 환경 설정 완료 · $state"
        purpose = '개인 설정과 문서 작업 파일 준비 상태를 확인했습니다.'
        checks = @(
            @{name = '기록 사용자'; expected = 'Info.Properties 계정'; actual = $name}
            @{name = '.env'; expected = '로컬 설정 준비'; actual = $state}
            @{name = '문서 작업 파일'; expected = '기존 변경 보존'; actual = 'JSON 4종 준비 완료'}
        )
        details = 'Docs\Setting.bat'
    }
    $relative = Add-DailyEvidence $docs $name $entry $now
    $logDir = Join-Path $docs 'Log'
    [void][IO.Directory]::CreateDirectory($logDir)
    $log = Join-Path $logDir "${day}_${name}_Log.info"
    $stamp = $now.ToString('yyyy-MM-dd HH:mm:ss', [Globalization.CultureInfo]::InvariantCulture)
    $line = "[$stamp JST] Setting.bat completed. $relative" + [Environment]::NewLine
    [IO.File]::AppendAllText($log, $line, [Text.UTF8Encoding]::new($false))
    Write-Host "Log: $log"
    Write-Host "Evidence: $relative"
}
