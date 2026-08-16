$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

$root = Split-Path -Parent $PSScriptRoot
$coreTests = Join-Path $root "tests/EasyDictate.Core.Tests/EasyDictate.Core.Tests.csproj"
$app = Join-Path $root "src/EasyDictate.App/EasyDictate.App.csproj"
$artifactDirectory = Join-Path $root "artifacts/win-x64"

dotnet run --project $coreTests --configuration Release
if ($LASTEXITCODE -ne 0) { throw "Core checks failed." }

# This is a clean runner: the core test restore does not restore the WPF/NAudio project.
dotnet build $app --configuration Release
if ($LASTEXITCODE -ne 0) { throw "Windows application build failed." }

dotnet publish $app `
    --configuration Release `
    --runtime win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    --output $artifactDirectory
if ($LASTEXITCODE -ne 0) { throw "Windows publish failed." }

$executable = Join-Path $artifactDirectory "EasyDictate.App.exe"
if (-not (Test-Path $executable)) { throw "Published executable was not produced." }
if ((Get-Item $executable).Length -lt 1MB) { throw "Published executable is unexpectedly small." }

Write-Host "Windows verification completed: $executable"
