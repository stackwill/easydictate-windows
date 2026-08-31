$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

$root = Split-Path -Parent $PSScriptRoot
$dotnet = Join-Path $root ".dotnet/dotnet.exe"
if (-not (Test-Path $dotnet)) { $dotnet = "dotnet" }
$solution = Join-Path $root "EasyDictate.sln"
$coreTests = Join-Path $root "tests/EasyDictate.Core.Tests/EasyDictate.Core.Tests.csproj"
$appTests = Join-Path $root "tests/EasyDictate.App.Tests/EasyDictate.App.Tests.csproj"
$app = Join-Path $root "src/EasyDictate.App/EasyDictate.App.csproj"
$artifactDirectory = Join-Path $root "artifacts/win-x64"

function Invoke-CheckedDotNet {
    param(
        [string] $Label,
        [string[]] $Arguments
    )

    $lines = @(& $dotnet @Arguments 2>&1 | ForEach-Object { "$_"; Write-Host "$_" })
    if ($LASTEXITCODE -eq 0) { return }

    $detail = (($lines | Select-Object -Last 30) -join "`n")
    $escaped = $detail.Replace("%", "%25").Replace("`r", "%0D").Replace("`n", "%0A")
    Write-Host "::error file=scripts/verify-windows.ps1::$Label failed.%0A$escaped"
    throw "$Label failed."
}

Invoke-CheckedDotNet "Core checks" @(
    "run", "--project", $coreTests, "--configuration", "Release"
)

# Build the entire solution so CI covers the Windows app, shared core, tests, and backend.
Invoke-CheckedDotNet "Full solution build" @(
    "build", $solution, "--configuration", "Release"
)

Invoke-CheckedDotNet "Windows diagnostic checks" @(
    "run", "--project", $appTests, "--configuration", "Release"
)

Invoke-CheckedDotNet "Windows publish" @(
    "publish", $app,
    "--configuration", "Release",
    "--runtime", "win-x64",
    "--self-contained", "true",
    "-p:PublishSingleFile=true",
    "--output", $artifactDirectory
)

$executable = Join-Path $artifactDirectory "LesJoyeuxDictate.exe"
if (-not (Test-Path $executable)) { throw "Published executable was not produced." }
if ((Get-Item $executable).Length -lt 1MB) { throw "Published executable is unexpectedly small." }

Write-Host "Windows verification completed: $executable"
