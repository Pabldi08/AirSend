<#
.SYNOPSIS
Installs a test-signed copy of the Store package and checks it. Needs administrator rights.
#>
param(
    [Parameter(Mandatory)][string]$Package,
    [string]$Output = 'target/store-check'
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path "$PSScriptRoot/../.."
$destination = Join-Path $root $Output
New-Item $destination -ItemType Directory -Force | Out-Null
$sdk = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\signtool.exe" | Sort-Object FullName | Select-Object -Last 1

# The package itself stays unsigned, because the Store signs it.
$copy = Join-Path $env:RUNNER_TEMP 'AirSend-test-signed.msix'
Copy-Item $Package $copy
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead($copy)
$reader = [IO.StreamReader]::new($zip.GetEntry('AppxManifest.xml').Open())
$manifest = [xml]$reader.ReadToEnd()
$reader.Dispose()
$zip.Dispose()
$identity = $manifest.Package.Identity
"Package: $($identity.Name) $($identity.Version) $($identity.ProcessorArchitecture)"
$manifest.Save((Join-Path $destination 'AppxManifest.xml'))

$certificate = New-SelfSignedCertificate -Type Custom -KeyUsage DigitalSignature -Subject $identity.Publisher `
    -CertStoreLocation 'Cert:\CurrentUser\My' -FriendlyName 'AirSend test' `
    -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')
$exported = Join-Path $env:RUNNER_TEMP 'airsend-test.cer'
Export-Certificate $certificate -FilePath $exported | Out-Null
Import-Certificate $exported -CertStoreLocation 'Cert:\LocalMachine\TrustedPeople' | Out-Null
& $sdk.FullName sign /fd SHA256 /sha1 $certificate.Thumbprint $copy
if ($LASTEXITCODE) { throw 'The test copy could not be signed.' }

Add-AppxPackage $copy
$installed = Get-AppxPackage $identity.Name
if (-not $installed) { throw 'The package was not installed.' }
$rules = @(Get-NetFirewallRule | Where-Object { $_.DisplayName -match 'AirSend' -or $_.Group -match 'AirSend' })
"Firewall rules: $($rules.Count)"
$rules | Format-List DisplayName, Direction, Profile, Action, Enabled

python -m pip install --quiet pywinauto psutil pillow zeroconf
try { Set-DisplayResolution -Width 1920 -Height 1080 -Force } catch { "Display resolution unchanged: $_" }
python (Join-Path $PSScriptRoot 'check_app.py') $installed.PackageFamilyName $destination
$checked = $LASTEXITCODE

$logs = @(Get-ChildItem "$env:LOCALAPPDATA\Packages\$($installed.PackageFamilyName)" -Recurse -File -ErrorAction SilentlyContinue)
'Files written inside the package data folder:'
$logs | ForEach-Object { $_.FullName.Substring($env:LOCALAPPDATA.Length) }
$logs | Where-Object Name -eq 'crash.log' | Copy-Item -Destination $destination
Get-WinEvent -FilterHashtable @{ LogName = 'Application'; Level = 2; StartTime = (Get-Date).AddMinutes(-15) } -ErrorAction SilentlyContinue |
    Where-Object Message -match 'AirSend' | Select-Object -First 3 | Format-List TimeCreated, ProviderName, Message

Remove-AppxPackage $installed.PackageFullName
if (Get-AppxPackage $identity.Name) { throw 'The package was not removed.' }
if (Test-Path "$env:LOCALAPPDATA\Packages\$($installed.PackageFamilyName)\LocalCache\Roaming") { throw 'Uninstalling left app data behind.' }
'ok: uninstalling removes the package and its data'
if ($checked) { throw 'The interface check failed.' }
