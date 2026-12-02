[CmdletBinding()]
param(
    [ValidatePattern('^[A-Za-z0-9][A-Za-z0-9._-]{0,40}$')]
    [string]$ArtifactSuffix = 'GitHub'
)

$ErrorActionPreference = 'Stop'
$previewScript = Join-Path $PSScriptRoot 'Build-8.3.0.0-Preview.ps1'
if (!(Test-Path -LiteralPath $previewScript -PathType Leaf)) { throw "Missing build script: $previewScript" }
& $previewScript -Edition Free -Channel GitHub -ArtifactSuffix $ArtifactSuffix
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
