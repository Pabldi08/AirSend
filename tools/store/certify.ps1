<#
.SYNOPSIS
Runs the Windows App Certification Kit, the same checks the Store applies first.
#>
param(
    [Parameter(Mandatory)][string]$Package,
    [string]$Output = 'target/store-check'
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path "$PSScriptRoot/../.."
$destination = Join-Path $root $Output
New-Item $destination -ItemType Directory -Force | Out-Null
$report = Join-Path $destination 'certification.xml'
if (Test-Path $report) { Remove-Item $report }
$kit = "${env:ProgramFiles(x86)}\Windows Kits\10\App Certification Kit\appcert.exe"
if (-not (Test-Path $kit)) { throw 'The Windows App Certification Kit is not installed.' }

# Prefer the signed copy left by test.ps1.
$signed = if ($env:RUNNER_TEMP) { Join-Path $env:RUNNER_TEMP 'AirSend-test-signed.msix' }
$target = if ($signed -and (Test-Path $signed)) { $signed } else { (Resolve-Path $Package).Path }
& $kit reset
& $kit test -appxpackagepath $target -reportoutputpath $report
$xml = [xml](Get-Content $report -Raw)
"Overall result: $($xml.REPORT.OVERALL_RESULT)"
$failed = 0
foreach ($test in $xml.SelectNodes('//TEST')) {
    $result = $test.RESULT.InnerText.Trim()
    $optional = $test.OPTIONAL -eq 'TRUE'
    '{0,-8} {1}{2}' -f $result, $test.NAME, $(if ($optional) { ' (optional)' })
    if ($result -ne 'PASS') { $test.SelectNodes('.//MESSAGE') | ForEach-Object { "         $($_.TEXT)" } }
    if ($result -eq 'FAIL' -and -not $optional) { $failed++ }
}
if ($failed) { throw "$failed required tests failed." }
