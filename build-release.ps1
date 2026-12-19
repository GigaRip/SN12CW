# build-release.ps1 — build SN12C.exe for release, sign it with Azure Artifact Signing,
# and zip it.
#
# Usage:
#   .\build-release.ps1              test, publish, sign, zip
#   .\build-release.ps1 -NoSign      build and zip only (SmartScreen will warn elsewhere)
#
# The exe is a single self-contained file: it needs no .NET installed where it runs.
# The zip lands in artifacts\, which git ignores.
#
# One-time prerequisites for signing:
#   - The "Artifact Signing Certificate Profile Signer" role on the signing account, for
#     the identity you sign in with. Owning the account does not grant it.
#   - A sign-in. With the Azure CLI installed, "az login" beforehand is used; without it,
#     a browser window asks you to sign in. A personal Microsoft account can only sign in
#     to a named directory, so the sign-in goes to the one below; -Tenant names another.
#   - The Windows SDK (for signtool.exe) and the .NET 10 runtime, which the signing
#     client runs on: winget install Microsoft.DotNet.Runtime.10
#
# Run from the repo root (where SN12CW.sln lives).

[CmdletBinding()]
param(
    # The directory to sign in to: Tenant ID under Microsoft Entra ID in the Azure portal.
    [string]$Tenant = 'a7e38700-1823-4b60-8b68-a9ebc62e6104',
    [switch]$NoSign
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$Project = 'SN12C.App\SN12C.App.csproj'
$Runtime = 'win-x64'
# The account's "Account URI" in the Azure portal. It goes with the account's region.
$Endpoint = 'https://eus.codesigning.azure.net'
$SigningAccount = 'softwarenerd-signing'
$CertificateProfile = 'gigarip-public'
$SigningClient = 'Microsoft.ArtifactSigning.Client'
$SigningClientVersion = '1.0.151'
$TimestampServer = 'http://timestamp.acs.microsoft.com'
$OutDir = Join-Path $PSScriptRoot 'artifacts'
$BuildDir = Join-Path $OutDir 'release'

function Invoke-Checked([string]$What, [scriptblock]$Command) {
    & $Command
    if ($LASTEXITCODE -ne 0) { throw "$What failed (exit code $LASTEXITCODE)." }
}

Set-Location $PSScriptRoot
$Version = (dotnet msbuild $Project -getProperty:Version).Trim()
if ($LASTEXITCODE -ne 0 -or -not $Version) { throw 'Could not read the version from the project.' }
$Name = "SN12C-$Version-$Runtime"

if (Test-Path $BuildDir) { Remove-Item $BuildDir -Recurse -Force }
New-Item -ItemType Directory -Force $BuildDir | Out-Null

Write-Host "==> Testing"
Invoke-Checked 'The tests' { dotnet test --nologo -v quiet }

Write-Host "==> Publishing SN-12C $Version for $Runtime"
$PublishDir = Join-Path $BuildDir 'publish'
Invoke-Checked 'Publishing' {
    dotnet publish $Project --nologo -v quiet -c Release -r $Runtime --self-contained `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true -p:DebugType=none -o $PublishDir
}
$Exe = Join-Path $PublishDir 'SN12C.exe'
if (-not (Test-Path $Exe)) { throw "Publishing left no $Exe." }

if (-not $NoSign) {
    $SignTool = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\signtool.exe" -ErrorAction SilentlyContinue |
        Sort-Object { [version]$_.Directory.Parent.Name } | Select-Object -Last 1
    if (-not $SignTool) { throw 'signtool.exe was not found. Install the Windows SDK.' }

    # Without its runtime the signing client fails without a word.
    if (-not (dotnet --list-runtimes | Select-String '^Microsoft\.NETCore\.App 1\d\.')) {
        throw 'The signing client needs the .NET 10 runtime: winget install Microsoft.DotNet.Runtime.10'
    }

    # The signing client is the piece signtool loads to reach Artifact Signing. It is
    # fetched from nuget.org once and kept.
    $ClientDir = Join-Path $OutDir "signing-client\$SigningClientVersion"
    $Dlib = Join-Path $ClientDir 'bin\x64\Azure.CodeSigning.Dlib.dll'
    if (-not (Test-Path $Dlib)) {
        Write-Host "==> Fetching $SigningClient $SigningClientVersion"
        $Id = $SigningClient.ToLowerInvariant()
        $Package = Join-Path $BuildDir "$Id.zip"
        Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/$Id/$SigningClientVersion/$Id.$SigningClientVersion.nupkg" -OutFile $Package
        Expand-Archive $Package -DestinationPath $ClientDir -Force
        if (-not (Test-Path $Dlib)) { throw "The signing client package has no $Dlib." }
    }

    $Metadata = Join-Path $BuildDir 'signing-metadata.json'
    @{
        Endpoint               = $Endpoint
        CodeSigningAccountName = $SigningAccount
        CertificateProfileName = $CertificateProfile
        # Neither exists off Azure, and waiting for them to fail takes a while.
        ExcludeCredentials     = @('ManagedIdentityCredential', 'WorkloadIdentityCredential')
    } | ConvertTo-Json | Set-Content $Metadata -Encoding utf8

    $env:AZURE_TENANT_ID = $Tenant
    Write-Host "==> Signing as $CertificateProfile ($SigningAccount)"
    Invoke-Checked 'Signing' {
        & $SignTool.FullName sign /v /fd SHA256 /tr $TimestampServer /td SHA256 /dlib $Dlib /dmdf $Metadata $Exe
    }
    Invoke-Checked 'Checking the signature' { & $SignTool.FullName verify /pa $Exe }
}

$Zip = Join-Path $OutDir "$Name.zip"
Compress-Archive -Path $Exe -DestinationPath $Zip -Force
if ($NoSign) { Write-Host '==> Not signed.' }
Write-Host "==> $Zip"
