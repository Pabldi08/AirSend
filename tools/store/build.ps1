<#
.SYNOPSIS
Builds the MSIX package for the Microsoft Store.

.DESCRIPTION
The identity values come from Partner Center, in Product management > Product identity. They are
case sensitive. Without them the package keeps its test identity, which the Store rejects.
The package is not signed: the Store signs it after certification.

.EXAMPLE
tools/store/build.ps1 -IdentityName 12345Name.AirSend -Publisher 'CN=...' -PublisherDisplayName 'Name'
#>
param(
    [string]$IdentityName,
    [string]$Publisher,
    [string]$PublisherDisplayName,
    [string]$DisplayName,
    [string]$Output = 'target/store'
)

$ErrorActionPreference = 'Stop'
$root = Resolve-Path "$PSScriptRoot/../.."
$manifest = Join-Path $root 'native/Package.appxmanifest'
$project = Join-Path $root 'native/AirSend.csproj'
$destination = Join-Path $root $Output

$identity = @($IdentityName, $Publisher, $PublisherDisplayName).Where({ $_ })
if ($identity.Count -notin 0, 3) {
    throw 'Set IdentityName, Publisher and PublisherDisplayName together. Copy them from Partner Center.'
}
if ($Publisher -and -not $Publisher.StartsWith('CN=')) { throw 'Publisher must start with CN=, as in Partner Center.' }

$version = ([xml](Get-Content $project -Raw)).SelectSingleNode('//Version').InnerText
# The Store reserves the last number and does not accept a leading zero.
if ($version -notmatch '^[1-9]\d*\.\d+\.\d+$') { throw "The Store does not accept version $version." }

$original = [IO.File]::ReadAllText($manifest)
try {
    $xml = [xml]::new()
    $xml.PreserveWhitespace = $true
    $xml.LoadXml($original)
    $package = $xml.DocumentElement
    $package.Identity.SetAttribute('Version', "$version.0")
    if ($identity.Count) {
        $package.Identity.SetAttribute('Name', $IdentityName)
        $package.Identity.SetAttribute('Publisher', $Publisher)
        $package.Properties.PublisherDisplayName = $PublisherDisplayName
    }
    if ($DisplayName) {
        $package.Properties.DisplayName = $DisplayName
        $package.Applications.Application.VisualElements.SetAttribute('DisplayName', $DisplayName)
    }
    $xml.Save($manifest)

    if (Test-Path $destination) { Remove-Item $destination -Recurse -Force }
    dotnet build $project -c Release -p:Platform=x64 -p:AirSendStore=true "-p:AppxPackageDir=$destination/" | Out-Host
    if ($LASTEXITCODE) { throw "The build failed with code $LASTEXITCODE." }
}
finally { [IO.File]::WriteAllText($manifest, $original) }

$packages = @(Get-ChildItem $destination -Recurse -Filter *.msix | Where-Object { $_.FullName -notmatch '\\Dependencies\\' })
if ($packages.Count -ne 1) { throw "Expected one package and found $($packages.Count)." }
$packages[0].FullName
