[CmdletBinding()]
param(
    [ValidateRange(1, 168)]
    [int] $ValidForHours = 1,

    [string] $BackendHost = "will@192.168.1.35"
)

$ErrorActionPreference = "Stop"

$ssh = Get-Command ssh.exe -ErrorAction Stop
$remoteCommand = "REALLYCOOL_DATA_DIR=/home/will/.local/share/reallycool-backend/data " +
    "/home/will/.local/share/reallycool-backend/app/reallycool-backend create-code $ValidForHours"

Write-Host "Creating a four-word, single-use setup code over SSH..."
$output = @(& $ssh.Source $BackendHost $remoteCommand)
if ($LASTEXITCODE -ne 0)
{
    throw "The backend did not create a setup code. Check the SSH connection and try again."
}

$code = ($output | Where-Object { $_ -match '^[a-z0-9]+(?: [a-z0-9]+){3}$' } | Select-Object -Last 1)
if ([string]::IsNullOrWhiteSpace($code))
{
    throw "The backend returned an unexpected response. No setup code will be shown."
}

Write-Host ""
Write-Host "Send these four words only to the intended recipient:"
Write-Host ""
Write-Host $code -ForegroundColor Yellow
Write-Host ""
Write-Host "It expires in $ValidForHours hour(s) and can be used once. It cannot be displayed again."
Write-Host "Do not save it in notes, screenshots, shell history, or source control."

$code = $null
$output = $null
