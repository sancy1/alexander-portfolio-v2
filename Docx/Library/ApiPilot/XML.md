$pkgs = @(
    @{ name = 'apipilot.core';       ver = '1.0.6' },
    @{ name = 'apipilot.aspnetcore'; ver = '1.0.6' },
    @{ name = 'apipilot.security';   ver = '1.0.6' }
)
foreach ($p in $pkgs) {
    $xmlPath = Join-Path $env:USERPROFILE ('.nuget\packages\' + $p.name + '\' + $p.ver + '\lib\net10.0\' + $p.name + '.xml')
    Write-Host ('=== PACKAGE: ' + $p.name + ' v' + $p.ver + ' ===')
    if (Test-Path -LiteralPath $xmlPath) {
        Write-Host ('XML: ' + $xmlPath)
        $doc = New-Object System.Xml.XmlDocument
        $doc.Load($xmlPath)
$members = $doc.SelectNodes('//member')
        Write-Host ('Total members: ' + $members.Count)
        foreach ($m in $members) {
            Write-Host ('  name: ' + $m.GetAttribute('name'))
            $summaryNode = $m.SelectSingleNode('summary')
            if ($summaryNode -ne $null) {
                Write-Host ('    summary: ' + ($summaryNode.InnerText -replace '\s+', ' ').Trim())
}
}
} else {
Write-Host (' XML NOT FOUND at ' + $xmlPath)
}
Write-Host ''
}
Write-Host ('SCRIPT COMPLETE: ' + (Get-Date).ToString('s'))
