[CmdletBinding()]
param(
    [ValidateSet('Free', 'Freemium')]
    [string]$Edition = 'Free',
    [ValidateSet('Portable', 'GitHub')]
    [string]$Channel = 'Portable',
    [ValidatePattern('^[A-Za-z0-9][A-Za-z0-9._-]{0,63}$')]
    [string]$ArtifactSuffix = ''
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
$AssemblyInfo = Get-Content -Raw -LiteralPath (Join-Path $Root 'prototypes/v5/Core/AssemblyInfo.cs')
if (!$AssemblyInfo.Contains('AssemblyFileVersion("8.3.1.0")')) { throw 'La versión del código fuente no coincide con este script.' }
$ArtifactsRoot = Join-Path $Root 'artifacts'
$DotnetHome = Join-Path $ArtifactsRoot 'dotnet-home-v8-3-1-0'
$LocalNuGetPackages = Join-Path $ArtifactsRoot 'nuget-cache-3.0.2'
$SharedNuGetPackages = Join-Path (Split-Path -Parent $Root) 'nuget-cache-3.0.2'
if ($env:NUGET_PACKAGES -and (Test-Path -LiteralPath $env:NUGET_PACKAGES)) { $NuGetPackages = $env:NUGET_PACKAGES }
elseif (Test-Path -LiteralPath $LocalNuGetPackages) { $NuGetPackages = $LocalNuGetPackages }
elseif (Test-Path -LiteralPath $SharedNuGetPackages) { $NuGetPackages = $SharedNuGetPackages }
else { $NuGetPackages = Join-Path $env:USERPROFILE '.nuget\packages' }
$ArtifactStem = 'AccessShot-8.3.1.0-' + $Edition
if ($ArtifactSuffix) { $ArtifactStem += '-' + $ArtifactSuffix }
$FinalExe = Join-Path $ArtifactsRoot ($ArtifactStem + '-Windows-x64.exe')
$ChecksumFile = Join-Path $ArtifactsRoot ('SHA256SUMS_' + $ArtifactStem + '.txt')
$BuildLog = Join-Path $ArtifactsRoot ('Build-8.3.1.0-' + $Edition + '-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.log')
$StageDir = Join-Path $ArtifactsRoot ('build-v8.3.1.0-' + $Edition + '-' + [guid]::NewGuid().ToString('N'))
$ArtifactsFullPath = [System.IO.Path]::GetFullPath($ArtifactsRoot).TrimEnd('\') + '\'
$StageFullPath = [System.IO.Path]::GetFullPath($StageDir)

if ($env:OS -ne 'Windows_NT') { throw 'Build this Windows Forms application on Windows x64.' }
if (!(Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'Install the .NET 10 SDK.' }
$null = New-Item -ItemType Directory -Force -Path $DotnetHome
$env:DOTNET_CLI_HOME = $DotnetHome
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:NUGET_PACKAGES = $NuGetPackages
$SdkVersion = (& dotnet --version).Trim()
if ($LASTEXITCODE -ne 0 -or $SdkVersion -notmatch '^10\.') { throw "The .NET 10 SDK is required; found '$SdkVersion'." }
if (!$StageFullPath.StartsWith($ArtifactsFullPath, [System.StringComparison]::OrdinalIgnoreCase)) { throw 'The temporary publish path is outside artifacts.' }
if (Test-Path -LiteralPath $FinalExe) { throw "Will not overwrite existing artifact: $FinalExe" }
if (Test-Path -LiteralPath $ChecksumFile) { throw "Will not overwrite existing checksum: $ChecksumFile" }

$ActionArt = Join-Path $Root 'prototypes/v5/ActionArt'
foreach ($ActionName in @('application', 'url', 'label', 'move', 'deleteModeFocus-v17', 'delete', 'reload')) {
    foreach ($ActionState in @('idle', 'active')) {
        $Frame = Join-Path $ActionArt "$ActionName-$ActionState.png"
        if (!(Test-Path -LiteralPath $Frame -PathType Leaf)) { throw "Missing action illustration: $Frame" }
    }
}
foreach ($ArtName in @('theme-track-dark', 'theme-track-light', 'theme-knob-moon', 'theme-knob-sun')) {
    $Frame = Join-Path $ActionArt "$ArtName.png"
    if (!(Test-Path -LiteralPath $Frame -PathType Leaf)) { throw "Missing action artwork: $Frame" }
}

Push-Location $Root
try {
    $FirstModule = $true
    foreach ($Project in @('src/Styles/AccessShotStyles.csproj', 'src/WindowsApps/AccessShotWindowsApps.csproj')) {
        $ModuleBuildArgs = @('build', $Project, '--configuration', 'Release')
        if ($FirstModule) { & dotnet @ModuleBuildArgs *> $BuildLog; $FirstModule = $false }
        else { & dotnet @ModuleBuildArgs *>> $BuildLog }
        $BuildExitCode = $LASTEXITCODE
        if ($BuildExitCode -ne 0) { Get-Content -LiteralPath $BuildLog -Tail 60; throw "Module build failed: $Project (log: $BuildLog)" }
    }

    $PublishArgs = @(
        'publish', 'prototypes/v5/Core/AccessShotCore.csproj',
        '--configuration', 'Release',
        '--runtime', 'win-x64',
        '--self-contained', 'true',
        '--output', $StageDir,
        '-p:Version=8.3.1.0',
        "-p:AccessShotEdition=$Edition",
        "-p:AccessShotChannel=$Channel",
        '-p:PublishSingleFile=true',
        '-p:IncludeAllContentForSelfExtract=true',
        '-p:IncludeNativeLibrariesForSelfExtract=true',
        '-p:EnableCompressionInSingleFile=true',
        '-p:PublishTrimmed=false',
        '-p:DebugSymbols=false',
        '-p:DebugType=None'
    )
    & dotnet @PublishArgs *>> $BuildLog
    if ($LASTEXITCODE -ne 0) { Get-Content -LiteralPath $BuildLog -Tail 80; throw "Publishing AccessShot 8.3.1.0 $Edition failed (log: $BuildLog)." }

    $PublishedExe = Join-Path $StageDir 'AccessShotCore.exe'
    if (!(Test-Path -LiteralPath $PublishedExe)) { throw "The publish output is missing: $PublishedExe" }
    Copy-Item -LiteralPath $PublishedExe -Destination $FinalExe
    $Hash = (Get-FileHash -LiteralPath $FinalExe -Algorithm SHA256).Hash.ToLowerInvariant()
    [System.IO.File]::WriteAllText($ChecksumFile, "$Hash  $([System.IO.Path]::GetFileName($FinalExe))`n", [System.Text.UTF8Encoding]::new($false))
    Get-Item -LiteralPath $FinalExe | Select-Object FullName, Length
    Write-Host "SHA-256: $Hash"
    Write-Host "Build log: $BuildLog"
} finally {
    if (Test-Path -LiteralPath $StageDir) { Remove-Item -LiteralPath $StageDir -Recurse -Force }
    Pop-Location
}
