<#
.SYNOPSIS
Makes a copy of the Store package that this computer can install, and returns its path.

.DESCRIPTION
The package itself stays unsigned, because the Store signs it. The copy uses a temporary
certificate that this computer trusts from now on, so run it only on a disposable computer.
Needs administrator rights.
#>
param([Parameter(Mandatory)][string]$Package)

$ErrorActionPreference = 'Stop'
$folder = Join-Path ([IO.Path]::GetTempPath()) "airsend-$([guid]::NewGuid())"
New-Item $folder -ItemType Directory | Out-Null
$copy = Join-Path $folder 'AirSend-test-signed.msix'
Copy-Item $Package $copy

Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead($copy)
$reader = [IO.StreamReader]::new($zip.GetEntry('AppxManifest.xml').Open())
$publisher = ([xml]$reader.ReadToEnd()).Package.Identity.Publisher
$reader.Dispose()
$zip.Dispose()

$certificate = New-SelfSignedCertificate -Type Custom -KeyUsage DigitalSignature -Subject $publisher `
    -CertStoreLocation 'Cert:\CurrentUser\My' -FriendlyName 'AirSend test' `
    -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')
$exported = Join-Path $folder 'airsend-test.cer'
Export-Certificate -Cert $certificate -FilePath $exported | Out-Null
Import-Certificate $exported -CertStoreLocation 'Cert:\LocalMachine\TrustedPeople' | Out-Null
$signtool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\signtool.exe" |
    Sort-Object { [version]$_.Directory.Parent.Name } | Select-Object -Last 1
& $signtool.FullName sign /fd SHA256 /sha1 $certificate.Thumbprint $copy | Out-Host
if ($LASTEXITCODE) { throw 'The test copy could not be signed.' }
$copy
