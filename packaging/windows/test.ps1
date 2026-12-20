# Installs, upgrades and uninstalls a build for real, and starts the portable version. Meant for CI.
param([Parameter(Mandatory)][string]$Arch)
$ErrorActionPreference = 'Stop'

function Step($name) {
  Write-Host "$(Get-Date -Format HH:mm:ss) $name"
}

function Check($name, $ok) {
  if (-not $ok) { throw "FAILED: $name" }
  Step "ok: $name"
}

function Wait-Until($seconds, [scriptblock]$condition) {
  $timer = [Diagnostics.Stopwatch]::StartNew()
  while ($timer.Elapsed.TotalSeconds -lt $seconds) {
    if (& $condition) { return $true }
    Start-Sleep 1
  }
  return $false
}

function Test-SetupOpens($folder) {
  Step "starting the bot in $folder"
  $bot = Start-Process "$folder\PenguinTwitchBot.exe" -WorkingDirectory $folder -PassThru
  try {
    return Wait-Until 60 {
      try { (Invoke-RestMethod http://localhost:5000/api/setup/state -TimeoutSec 5).authorized } catch { $false }
    }
  } finally {
    Step 'stopping the bot'
    Stop-Process $bot -Force -ErrorAction Continue
    if (-not $bot.WaitForExit(30000)) { throw 'FAILED: the bot did not stop within 30 seconds' }
  }
}

function Invoke-Silently($program) {
  $name = Split-Path $program -Leaf
  $log = Join-Path $env:TEMP "$name-$(New-Guid).log"
  Step "running $name"
  $process = Start-Process $program -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$log`"" -PassThru
  $null = $process.Handle # Without this, ExitCode stays empty.
  $exited = $process.WaitForExit(180000)
  if (-not $exited -or $process.ExitCode -ne 0) {
    Get-Content $log -Tail 40 -ErrorAction Continue | Out-Host
    Get-Process | Sort-Object StartTime -ErrorAction SilentlyContinue | Select-Object -Last 20 Id, ProcessName, StartTime | Format-Table | Out-Host
  }
  if (-not $exited) {
    $process.Kill($true)
    throw "FAILED: $name did not finish within 3 minutes"
  }
  Check "$name exits cleanly" ($process.ExitCode -eq 0)
}

$setup = Resolve-Path "PenguinTwitchBot-Windows-$Arch-Setup.exe"
$app = "$env:LOCALAPPDATA\Programs\PenguinTwitchBot"

Invoke-Silently $setup
Check 'setup opens after installing' (Test-SetupOpens $app)
Check 'Start Menu shortcuts exist' (Test-Path "$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Penguin Twitch Bot\Run Setup Again.lnk")

Set-Content "$app\wwwroot\audio\mine.mp3" 'mine'
Set-Content "$app\wwwroot\app\old-file.js" ''
(Get-Content "$app\appsettings.json" -Raw).Replace('Penguin Twitch Bot', 'My Bot') | Set-Content "$app\appsettings.json"
Invoke-Silently $setup
Check 'settings survive an upgrade' ((Get-Content "$app\appsettings.json" -Raw).Contains('My Bot'))
Check 'old dashboard files are removed' (-not (Test-Path "$app\wwwroot\app\old-file.js"))

Invoke-Silently "$app\unins000.exe"
Check 'the uninstaller finishes' (Wait-Until 60 { -not (Test-Path "$app\unins000.exe") })
Check 'the program is removed' (-not (Test-Path "$app\PenguinTwitchBot.exe"))
Check 'settings and media are kept' ((Test-Path "$app\appsettings.json") -and (Test-Path "$app\wwwroot\audio\mine.mp3"))

Step 'unpacking the portable version'
Expand-Archive "PenguinTwitchBot-Windows-$Arch-Portable.zip" portable
Check 'setup opens in the portable version' (Test-SetupOpens (Resolve-Path portable).Path)
