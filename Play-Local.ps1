param([int]$Port = 7777)
$ErrorActionPreference = 'Stop'
$taskRoot = $PSScriptRoot
# Newest versioned build (Builds\Dodgeball_x.y.z), else the old Builds\Dodgeball.
$taskBuild = Get-ChildItem -LiteralPath (Join-Path $taskRoot 'Builds') -Directory -Filter 'Dodgeball_*' -ErrorAction SilentlyContinue |
    Where-Object { $_.Name -match '^Dodgeball_\d+\.\d+\.\d+$' } | Sort-Object { [version]($_.Name.Substring(10)) } | Select-Object -Last 1
$taskDir = if ($taskBuild) { $taskBuild.FullName } else { Join-Path $taskRoot 'Builds\Dodgeball' }
$taskClient = Join-Path $taskDir 'Dodgeball.exe'
$taskServer = Join-Path $taskDir 'Server\Dodgeball.Server.exe'
if (-not (Test-Path -LiteralPath $taskClient)) { throw 'Build the Unity client first: P90 > Build Windows Client.' }
if (-not (Test-Path -LiteralPath $taskServer)) { throw 'Build the C# server and rebuild the Unity client. See README.txt.' }
$taskLogs = Join-Path $taskRoot 'Temp\P90'
New-Item -ItemType Directory -Path $taskLogs -Force | Out-Null
$taskServerProcess = Start-Process -FilePath $taskServer -ArgumentList @('--port', $Port) -WorkingDirectory (Split-Path $taskServer) -WindowStyle Hidden -PassThru
Start-Sleep -Milliseconds 700
# The following windows are the two interactive game clients requested by this launcher.
$taskFirst = Start-Process -FilePath $taskClient -ArgumentList @('--p90-connect', '127.0.0.1', '--p90-port', $Port, '--p90-name', 'CYAN', '-screen-fullscreen', '0', '-screen-width', '1100', '-screen-height', '720') -WorkingDirectory (Split-Path $taskClient) -PassThru
$taskSecond = Start-Process -FilePath $taskClient -ArgumentList @('--p90-connect', '127.0.0.1', '--p90-port', $Port, '--p90-name', 'CORAL', '-screen-fullscreen', '0', '-screen-width', '1100', '-screen-height', '720') -WorkingDirectory (Split-Path $taskClient) -PassThru
Write-Host "Server PID: $($taskServerProcess.Id), client PIDs: $($taskFirst.Id), $($taskSecond.Id)"
Write-Host 'Use Alt+Tab to switch clients. Escape unlocks the mouse. The match starts automatically when both join.'
Write-Host "After playing, close both games. Stop the server with: Stop-Process -Id $($taskServerProcess.Id)"
