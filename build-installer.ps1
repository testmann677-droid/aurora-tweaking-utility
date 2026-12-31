#Requires -Version 5.1
<#
.SYNOPSIS
    Builds Aurora Tweaks in three editions: Basic, Advanced and Premium.

.DESCRIPTION
    For each edition the script publishes the WPF app for win-x64, packs it into the setup
    payload, publishes the custom setup with that payload embedded, and publishes a standalone
    single-file app. Outputs in artifacts:
      AuroraTweaks-Basic-Setup.exe, AuroraTweaks-Advanced-Setup.exe, AuroraTweaks-Premium-Setup.exe
      AuroraTweaks-Basic-<version>-win-x64.exe, AuroraTweaks-Advanced-<version>-win-x64.exe,
      AuroraTweaks-Premium-<version>-win-x64.exe
      SHA256SUMS.txt
    The screenshots zip is added by the smoke-test workflow after the Windows run.
#>
[CmdletBinding()]
param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [string]$Dotnet = "dotnet"
)

$ErrorActionPreference = "Stop"

$root = $PSScriptRoot
$appProject = Join-Path $root "src\AuroraTweakingUtility\AuroraTweakingUtility.csproj"
$setupProject = Join-Path $root "src\AuroraTweakingUtility.Installer\AuroraTweakingUtility.Installer.csproj"
$payload = Join-Path $root "src\AuroraTweakingUtility.Installer\Payload\payload.zip"
$artifacts = Join-Path $root "artifacts"
$checksumFile = Join-Path $root "SHA256SUMS.txt"
$editions = @("Basic", "Advanced", "Premium")

if (-not (Test-Path -LiteralPath $appProject)) { throw "App project was not found at: $appProject" }
if (-not (Test-Path -LiteralPath $setupProject)) { throw "Setup project was not found at: $setupProject" }

$appVersion = ([xml](Get-Content -LiteralPath $appProject -Raw)).Project.PropertyGroup |
    ForEach-Object { $_.Version } |
    Where-Object { -not [string]::IsNullOrWhiteSpace($_) } |
    Select-Object -First 1
if ([string]::IsNullOrWhiteSpace($appVersion)) { $appVersion = "1.4.0" }

New-Item -ItemType Directory -Path $artifacts -Force | Out-Null
New-Item -ItemType Directory -Path (Split-Path -Parent $payload) -Force | Out-Null
$checksumLines = New-Object System.Collections.Generic.List[string]

foreach ($edition in $editions) {
    Write-Host ""
    Write-Host "=== Building Aurora Tweaks $edition ===" -ForegroundColor Cyan

    $appPublish = Join-Path $artifacts "app-$edition"
    if (Test-Path -LiteralPath $appPublish) { Remove-Item -LiteralPath $appPublish -Recurse -Force }
    New-Item -ItemType Directory -Path $appPublish -Force | Out-Null

    Write-Host "Publishing the app payload ($edition, $Configuration, $Runtime)..."
    & $Dotnet publish $appProject -c $Configuration -r $Runtime --self-contained true `
        -p:Edition=$edition -p:DebugType=none -p:DebugSymbols=false -o $appPublish
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish of the app ($edition) failed with exit code $LASTEXITCODE." }
    if (-not (Test-Path -LiteralPath (Join-Path $appPublish "AuroraTweakingUtility.exe"))) {
        throw "Publish output for $edition is incomplete."
    }

    Get-ChildItem -LiteralPath $appPublish -Filter "*.pdb" -Recurse -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue

    if (Test-Path -LiteralPath $payload) { Remove-Item -LiteralPath $payload -Force }
    Compress-Archive -Path (Join-Path $appPublish "*") -DestinationPath $payload -CompressionLevel Optimal -Force

    $setupOut = Join-Path $artifacts "setup-$edition"
    if (Test-Path -LiteralPath $setupOut) { Remove-Item -LiteralPath $setupOut -Recurse -Force }

    Write-Host "Publishing the setup ($edition)..."
    & $Dotnet publish $setupProject -c $Configuration -r $Runtime --self-contained true `
        -p:Edition=$edition -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o $setupOut
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish of the setup ($edition) failed with exit code $LASTEXITCODE." }

    $setupBuilt = Join-Path $setupOut "AuroraTweakingUtility-Setup.exe"
    if (-not (Test-Path -LiteralPath $setupBuilt)) { throw "Setup was not produced for $edition at: $setupBuilt" }
    $setupName = "AuroraTweaks-$edition-Setup.exe"
    $setupFinal = Join-Path $artifacts $setupName
    Copy-Item -LiteralPath $setupBuilt -Destination $setupFinal -Force

    $singleOut = Join-Path $artifacts "app-single-$edition"
    if (Test-Path -LiteralPath $singleOut) { Remove-Item -LiteralPath $singleOut -Recurse -Force }
    Write-Host "Publishing the standalone app executable ($edition)..."
    & $Dotnet publish $appProject -c $Configuration -r $Runtime --self-contained true `
        -p:Edition=$edition -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o $singleOut
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish of the standalone app ($edition) failed with exit code $LASTEXITCODE." }

    $singleBuilt = Join-Path $singleOut "AuroraTweakingUtility.exe"
    if (-not (Test-Path -LiteralPath $singleBuilt)) { throw "The standalone app executable was not produced for $edition." }
    $appName = "AuroraTweaks-$edition-$appVersion-$Runtime.exe"
    $appFinal = Join-Path $artifacts $appName
    Copy-Item -LiteralPath $singleBuilt -Destination $appFinal -Force

    $setupHash = (Get-FileHash -LiteralPath $setupFinal -Algorithm SHA256).Hash.ToLowerInvariant()
    $appHash = (Get-FileHash -LiteralPath $appFinal -Algorithm SHA256).Hash.ToLowerInvariant()
    $checksumLines.Add("$setupHash  $setupName")
    $checksumLines.Add("$appHash  $appName")

    $setupSizeMb = [math]::Round((Get-Item -LiteralPath $setupFinal).Length / 1MB, 1)
    $appSizeMb = [math]::Round((Get-Item -LiteralPath $appFinal).Length / 1MB, 1)
    Write-Host "Setup created: $setupFinal ($setupSizeMb MB)"
    Write-Host "Standalone app created: $appFinal ($appSizeMb MB)"
}

$checksumLines | Out-File -LiteralPath $checksumFile -Encoding ascii
Write-Host ""
Write-Host "All three editions are built."
Write-Host "Checksums written to: $checksumFile"
