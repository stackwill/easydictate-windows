[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string] $Version,
    [string] $Server = 'will@192.168.1.35',
    [string] $PublicBaseUrl = 'https://reallycool.lol',
    [switch] $AllowUnsigned
)

$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Set-Location $repository

if (-not $AllowUnsigned) {
    throw 'This pilot currently produces an unsigned installer. Pass -AllowUnsigned deliberately, or add code-signing before releasing.'
}

$changes = & git status --porcelain
if ($LASTEXITCODE -ne 0 -or $changes) {
    throw 'Commit or stash every change before publishing. A release must map to one clean Git commit.'
}

$dotnet = Join-Path $repository '.dotnet\dotnet.exe'
if (-not (Test-Path $dotnet)) { $dotnet = 'dotnet' }
$publishDirectory = Join-Path $repository 'artifacts\server-publish'
$releaseDirectory = Join-Path $repository 'artifacts\server-release'
foreach ($directory in @($publishDirectory, $releaseDirectory)) {
    if (Test-Path $directory) {
        $resolved = (Resolve-Path $directory).Path
        if (-not $resolved.StartsWith((Join-Path $repository 'artifacts'), [StringComparison]::OrdinalIgnoreCase)) {
            throw "Refusing to clear unexpected directory: $resolved"
        }
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
    New-Item -ItemType Directory -Path $directory | Out-Null
}

& $dotnet tool restore
if ($LASTEXITCODE -ne 0) { throw 'Tool restore failed.' }
& $dotnet run --project tests\EasyDictate.Core.Tests\EasyDictate.Core.Tests.csproj --configuration Release
if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
& $dotnet build EasyDictate.sln --configuration Release -p:Version=$Version
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
& $dotnet publish src\EasyDictate.App\EasyDictate.App.csproj --configuration Release --runtime win-x64 --self-contained true -p:PublishSingleFile=true -p:Version=$Version --output $publishDirectory
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }

$feedProbe = Invoke-WebRequest -Uri "$PublicBaseUrl/updates/releases.win.json" -TimeoutSec 15 -SkipHttpErrorCheck
if ($feedProbe.StatusCode -eq 200) {
    & $dotnet tool run vpk -- download http --url "$PublicBaseUrl/updates" --outputDir $releaseDirectory
    if ($LASTEXITCODE -ne 0) { throw 'Could not download the previous release feed.' }
} elseif ($feedProbe.StatusCode -eq 404) {
    Write-Host 'No existing release feed was found; building an initial full package.'
} else {
    throw "The update service returned HTTP $($feedProbe.StatusCode); release stopped."
}

$notes = Join-Path $repository 'artifacts\release-notes.md'
@(
    "# Les Joyeux Dictate $Version"
    ''
    'Unsigned pilot release.'
    ''
    'Git commit:'
    (& git rev-parse HEAD)
) | Set-Content -LiteralPath $notes -Encoding utf8

& $dotnet tool run vpk -- pack --packId Stackwill.LesJoyeuxDictate --packVersion $Version --packDir $publishDirectory --mainExe LesJoyeuxDictate.exe --packTitle 'Les Joyeux Dictate' --packAuthors Stackwill --releaseNotes $notes --shortcuts StartMenuRoot --outputDir $releaseDirectory
if ($LASTEXITCODE -ne 0) { throw 'Installer packaging failed.' }

$remoteDirectory = "/home/will/.local/share/reallycool-backend/data/incoming/$Version"
& ssh $Server "mkdir -p '$remoteDirectory'"
if ($LASTEXITCODE -ne 0) { throw 'Could not prepare the server upload directory.' }
Get-ChildItem -LiteralPath $releaseDirectory -File | ForEach-Object {
    & scp $_.FullName "${Server}:$remoteDirectory/$($_.Name)"
    if ($LASTEXITCODE -ne 0) { throw "Upload failed for $($_.Name)." }
}
& ssh $Server "REALLYCOOL_DATA_DIR=/home/will/.local/share/reallycool-backend/data /home/will/.local/share/reallycool-backend/app/reallycool-backend promote '$Version'"
if ($LASTEXITCODE -ne 0) { throw 'The server rejected the release.' }

$feed = Invoke-RestMethod -Uri "$PublicBaseUrl/updates/releases.win.json" -TimeoutSec 20
$installerProbe = Join-Path $env:TEMP "les-joyeux-dictate-installer-probe-$PID.tmp"
try {
    Invoke-WebRequest -Uri "$PublicBaseUrl/download" -Headers @{ Range = 'bytes=0-0' } -OutFile $installerProbe -TimeoutSec 20
    if (-not (Test-Path $installerProbe) -or (Get-Item $installerProbe).Length -ne 1) {
        throw 'Installer verification did not return the requested byte.'
    }
} finally {
    Remove-Item -LiteralPath $installerProbe -Force -ErrorAction SilentlyContinue
}
Write-Host "Published Les Joyeux Dictate $Version from commit $(& git rev-parse --short HEAD)."
Write-Host "Installer: $PublicBaseUrl/download"
Write-Host "Feed contains $(@($feed).Count) release document(s)."
