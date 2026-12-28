#Requires -Version 5.1
<#
.SYNOPSIS
    Builds Aurora Tweaking Utility and its custom setup.

.DESCRIPTION
    Publishes the WPF app for win-x64, packs it into a zip payload, then publishes the
    WPF setup with that payload embedded as a single self-contained executable.
    Also publishes a standalone single-file app executable with the version in its name.
    Writes:
      artifacts\AuroraTweakingUtility-Setup.exe
      artifacts\AuroraTweakingUtility-<version>-win-x64.exe
      SHA256SUMS.txt
    The screenshots zip is added by the smoke-test workflow after the Windows run.

.PARAMETER Configuration
    Build configuration. Default: Release.

.PARAMETER Runtime
    Target runtime identifier. Default: win-x64.

.PARAMETER Dotnet
    Path to the dotnet command. Default: dotnet.

.PARAMETER SkipAppPublish
    Reuse the existing artifacts\app folder instead of publishing the app again.

.EXAMPLE
    .\build-installer.ps1
#>
[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [string]$Dotnet = "dotnet",
    [switch]$SkipAppPublish
)

$ErrorActionPreference = "Stop"

$root = $PSScriptRoot
$appProject = Join-Path $root "src\AuroraTweakingUtility\AuroraTweakingUtility.csproj"
$setupProject = Join-Path $root "src\AuroraTweakingUtility.Installer\AuroraTweakingUtility.Installer.csproj"
$appPublish = Join-Path $root "artifacts\app"
$payload = Join-Path $root "src\AuroraTweakingUtility.Installer\Payload\payload.zip"
$setupOut = Join-Path $root "artifacts\setup"
$setupExe = Join-Path $setupOut "AuroraTweakingUtility-Setup.exe"
$finalExe = Join-Path $root "artifacts\AuroraTweakingUtility-Setup.exe"
$appSingleOut = Join-Path $root "artifacts\app-single"
$checksumFile = Join-Path $root "SHA256SUMS.txt"

if (-not (Test-Path -LiteralPath $appProject)) {
    throw "App project was not found at: $appProject"
}

if (-not (Test-Path -LiteralPath $setupProject)) {
    throw "Setup project was not found at: $setupProject"
}

# Read the product version from the app project so the standalone exe carries it in its name.
$appVersion = ([xml](Get-Content -LiteralPath $appProject -Raw)).Project.PropertyGroup |
    ForEach-Object { $_.Version } |
    Where-Object { -not [string]::IsNullOrWhiteSpace($_) } |
    Select-Object -First 1
if ([string]::IsNullOrWhiteSpace($appVersion)) {
    $appVersion = "1.0.0"
}
$appAssetName = "AuroraTweakingUtility-$appVersion-$Runtime.exe"
$appAsset = Join-Path $root "artifacts\$appAssetName"

if (-not $SkipAppPublish) {
    if (Test-Path -LiteralPath $appPublish) {
        Remove-Item -LiteralPath $appPublish -Recurse -Force
    }
    New-Item -ItemType Directory -Path $appPublish -Force | Out-Null

    Write-Host "Publishing Aurora Tweaking Utility ($Configuration, $Runtime)..."
    & $Dotnet publish $appProject -c $Configuration -r $Runtime --self-contained true `
        -p:DebugType=none -p:DebugSymbols=false -o $appPublish
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed with exit code $LASTEXITCODE."
    }
}

$appExe = Join-Path $appPublish "AuroraTweakingUtility.exe"
if (-not (Test-Path -LiteralPath $appExe)) {
    throw "Publish output is incomplete. Missing: $appExe"
}

Get-ChildItem -LiteralPath $appPublish -Filter "*.pdb" -Recurse -ErrorAction SilentlyContinue |
    Remove-Item -Force -ErrorAction SilentlyContinue

$payloadDir = Split-Path -Parent $payload
New-Item -ItemType Directory -Path $payloadDir -Force | Out-Null
if (Test-Path -LiteralPath $payload) {
    Remove-Item -LiteralPath $payload -Force
}

Write-Host "Packing the app payload..."
Compress-Archive -Path (Join-Path $appPublish "*") -DestinationPath $payload -CompressionLevel Optimal -Force
if (-not (Test-Path -LiteralPath $payload)) {
    throw "Failed to create the payload at: $payload"
}

if (Test-Path -LiteralPath $setupOut) {
    Remove-Item -LiteralPath $setupOut -Recurse -Force
}

Write-Host "Publishing Aurora Tweaking Utility Setup ($Configuration, $Runtime)..."
& $Dotnet publish $setupProject -c $Configuration -r $Runtime --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -p:DebugSymbols=false -o $setupOut
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish of the setup failed with exit code $LASTEXITCODE."
}

if (-not (Test-Path -LiteralPath $setupExe)) {
    throw "Setup was not produced at: $setupExe"
}

Copy-Item -LiteralPath $setupExe -Destination $finalExe -Force

# Standalone single-file app executable, published separately from the setup payload.
Write-Host "Publishing the standalone app executable ($Configuration, $Runtime)..."
if (Test-Path -LiteralPath $appSingleOut) {
    Remove-Item -LiteralPath $appSingleOut -Recurse -Force
}
& $Dotnet publish $appProject -c $Configuration -r $Runtime --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -p:DebugSymbols=false -o $appSingleOut
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish of the standalone app failed with exit code $LASTEXITCODE."
}

$singleExe = Join-Path $appSingleOut "AuroraTweakingUtility.exe"
if (-not (Test-Path -LiteralPath $singleExe)) {
    throw "The standalone app executable was not produced at: $singleExe"
}

if (Test-Path -LiteralPath $appAsset) {
    Remove-Item -LiteralPath $appAsset -Force
}
Copy-Item -LiteralPath $singleExe -Destination $appAsset -Force

$setupHash = (Get-FileHash -LiteralPath $finalExe -Algorithm SHA256).Hash.ToLowerInvariant()
$appHash = (Get-FileHash -LiteralPath $appAsset -Algorithm SHA256).Hash.ToLowerInvariant()
@(
    "$setupHash  AuroraTweakingUtility-Setup.exe"
    "$appHash  $appAssetName"
) | Out-File -LiteralPath $checksumFile -Encoding ascii

$setupSizeMb = [math]::Round((Get-Item -LiteralPath $finalExe).Length / 1MB, 1)
$appSizeMb = [math]::Round((Get-Item -LiteralPath $appAsset).Length / 1MB, 1)
Write-Host "Setup created: $finalExe ($setupSizeMb MB)"
Write-Host "Setup SHA-256: $setupHash"
Write-Host "Standalone app created: $appAsset ($appSizeMb MB)"
Write-Host "Standalone app SHA-256: $appHash"
