# Installs, upgrades and uninstalls a build for real, and starts the portable version. Meant for CI.
param([Parameter(Mandatory)][string]$Arch)
$ErrorActionPreference = 'Stop'

function Check($name, $ok) {
  if (-not $ok) { throw "FAILED: $name" }
  Write-Host "ok: $name"
}

function Test-SetupOpens($folder) {
  $bot = Start-Process "$folder\PenguinTwitchBot.exe" -WorkingDirectory $folder -PassThru
  try {
    foreach ($i in 1..60) {
      Start-Sleep 1
      try { if ((Invoke-RestMethod http://localhost:5000/api/setup/state).authorized) { return $true } } catch { }
    }
    return $false
  } finally {
    Stop-Process $bot -Force
    $bot.WaitForExit()
  }
}

function Invoke-Silently($program, $arguments) {
  $process = Start-Process $program -ArgumentList (@('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART') + $arguments) -Wait -PassThru
  Check "$(Split-Path $program -Leaf) exits cleanly" ($process.ExitCode -eq 0)
}

$setup = Resolve-Path "PenguinTwitchBot-Windows-$Arch-Setup.exe"
$app = "$env:LOCALAPPDATA\Programs\PenguinTwitchBot"

Invoke-Silently $setup @()
Check 'setup opens after installing' (Test-SetupOpens $app)
Check 'Start Menu shortcuts exist' (Test-Path "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Penguin Twitch Bot\Run Setup Again.lnk")

Set-Content "$app\wwwroot\audio\mine.mp3" 'mine'
Set-Content "$app\wwwroot\app\old-file.js" ''
(Get-Content "$app\appsettings.json" -Raw).Replace('Penguin Twitch Bot', 'My Bot') | Set-Content "$app\appsettings.json"
Invoke-Silently $setup @()
Check 'settings survive an upgrade' ((Get-Content "$app\appsettings.json" -Raw).Contains('My Bot'))
Check 'old dashboard files are removed' (-not (Test-Path "$app\wwwroot\app\old-file.js"))

Invoke-Silently "$app\unins000.exe" @()
Start-Sleep 5
Check 'the program is removed' (-not (Test-Path "$app\PenguinTwitchBot.exe"))
Check 'settings and media are kept' ((Test-Path "$app\appsettings.json") -and (Test-Path "$app\wwwroot\audio\mine.mp3"))

Expand-Archive "PenguinTwitchBot-Windows-$Arch-Portable.zip" portable
Check 'setup opens in the portable version' (Test-SetupOpens (Resolve-Path portable).Path)
