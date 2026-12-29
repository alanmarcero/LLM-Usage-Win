param(
    [switch]$SelfContained
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$csproj = Join-Path $repoRoot "src\LlmUsageWin\LlmUsageWin.csproj"

[xml]$xml = Get-Content $csproj
$version = $xml.Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { $version = "1.0.0" }

$suffix = if ($SelfContained) { "win-x64-standalone" } else { "win-x64" }
$publishDir = Join-Path $repoRoot "publish\$suffix"
$releaseDir = Join-Path $repoRoot "release"
$zipPath = Join-Path $releaseDir "LLM-Usage-Win-$version-$suffix.zip"

if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null

$scArg = if ($SelfContained) { "true" } else { "false" }

dotnet publish $csproj `
    -c Release `
    -r win-x64 `
    --self-contained $scArg `
    -p:PublishSingleFile=false `
    -p:DebugType=none `
    -o $publishDir

if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

foreach ($doc in @("LICENSE", "THIRD_PARTY.md", "README.md")) {
    $docPath = Join-Path $repoRoot $doc
    if (Test-Path $docPath) { Copy-Item $docPath -Destination $publishDir -Force }
}

if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
Compress-Archive -Path "$publishDir\*" -DestinationPath $zipPath -CompressionLevel Optimal

Write-Host "Built release archive: $zipPath"
