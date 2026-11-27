Script 1 — Primary API Surface
This one extracts the DI registration method, the policy builder, the executor, the log sinks, and the correlation context.

powershell
------------

$pkgRoot = Join-Path $env:USERPROFILE '.nuget\packages\portfolio.resilience'
if (-not (Test-Path -LiteralPath $pkgRoot)) {
    Write-Host 'Package not installed. Run: dotnet add package Portfolio.Resilience'
    return
}

$latest = Get-ChildItem -LiteralPath $pkgRoot -Directory |
          Sort-Object Name -Descending | Select-Object -First 1
Write-Host ('Latest version: ' + $latest.Name)
Write-Host ''

$xmlFile = Get-ChildItem -LiteralPath $latest.FullName -Recurse -Filter 'Portfolio.Resilience.xml' |
           Select-Object -First 1
if (-not $xmlFile) {
    Write-Host 'XML doc file not found in the package folder.'
    return
}
Write-Host ('XML: ' + $xmlFile.FullName)
Write-Host ''

[xml]$xml = Get-Content -LiteralPath $xmlFile.FullName -Raw
$members = $xml.doc.members.member

$needles = @(
    'AddPortfolioResilience',
    'AddPolicy',
    'IResilienceExecutor',
    'ExecuteAsync',
    'ConsoleLogSink',
    'NullLogSink',
    'FileLogSink',
    'CompositeLogSink',
    'CorrelationContext',
    'CorrelationAccessor'
)

foreach ($n in $needles) {
    Write-Host ('=== ' + $n + ' ===')
    $hits = $members | Where-Object { $_.name -like ('*' + $n + '*') }
    if (-not $hits) {
        Write-Host '  (no match)'
    } else {
        foreach ($h in $hits) {
            Write-Host ('  name: ' + $h.name)
            $summary = ($h.summary.'#text' -replace '\s+', ' ').Trim()
            if ($summary) { Write-Host ('  summary: ' + $summary) }
            if ($h.param) {
                foreach ($p in $h.param) {
                    Write-Host ('  param ' + $p.name + ': ' + ($p.'#text' -replace '\s+',' ').Trim())
                }
            }
            if ($h.returns) {
                Write-Host ('  returns: ' + ($h.returns.'#text' -replace '\s+',' ').Trim())
            }
        }
    }
    Write-Host ''
}


Write-Host ('SCRIPT COMPLETE: ' + (Get-Date).ToString('s'))
What it returns: every <member> entry matching those ten needles — the DI method, the policy builder, both ExecuteAsync overloads, all four log sink constructors, the static CorrelationContext, and the injectable ICorrelationAccessor.



Script 2 — Options & Configuration Types
This one extracts the PolicyDefinition and every sub-options object it exposes. This is what let me confirm p.Retry.MaxAttempts, p.Circuit.FailureThreshold, p.Timeout.TimeoutMs, and the rest, without guessing.

powershell
----------

$pkgRoot = Join-Path $env:USERPROFILE '.nuget\packages\portfolio.resilience'
$latest = Get-ChildItem -LiteralPath $pkgRoot -Directory |
          Sort-Object Name -Descending | Select-Object -First 1
$xmlFile = Get-ChildItem -LiteralPath $latest.FullName -Recurse -Filter 'Portfolio.Resilience.xml' |
           Select-Object -First 1

[xml]$xml = Get-Content -LiteralPath $xmlFile.FullName -Raw
$members = $xml.doc.members.member

$needles = @(
    'PolicyDefinition',
    'RetryOptions',
    'CircuitOptions',
    'TimeoutOptions',
    'RateLimiterOptions',
    'BulkheadOptions',
    'HedgingOptions'
)

foreach ($n in $needles) {
    Write-Host ('=== ' + $n + ' ===')
    $hits = $members | Where-Object { $_.name -like ('*' + $n + '*') }
    foreach ($h in $hits) {
        Write-Host ('  name: ' + $h.name)
        $summary = ($h.summary.'#text' -replace '\s+', ' ').Trim()
        if ($summary) { Write-Host ('    summary: ' + $summary) }
    }
    Write-Host ''
}


Write-Host ('SCRIPT COMPLETE: ' + (Get-Date).ToString('s'))
What it returns: every property, method, and constructor on PolicyDefinition, RetryOptions, CircuitOptions, TimeoutOptions, RateLimiterOptions, BulkheadOptions, and HedgingOptions.



-------------------------------------------------------------------------------------------------------------



$xmlPath = 'C:\Users\HP\.nuget\packages\portfolio.resilience\0.8.2\lib\net10.0\Portfolio.Resilience.xml'
$doc = New-Object System.Xml.XmlDocument
$doc.Load($xmlPath)
$nodes = $doc.SelectNodes('//member')
Write-Host ('Total members: ' + $nodes.Count)
Write-Host ''
foreach ($n in $nodes) {
    Write-Host ('  ' + $n.GetAttribute('name'))
    $sum = $n.SelectSingleNode('summary')
    if ($sum -ne $null) {
        Write-Host ('    summary: ' + ($sum.InnerText -replace '\s+', ' ').Trim())
    }
}
Write-Host ''
Write-Host ('SCRIPT COMPLETE: ' + (Get-Date).ToString('s'))