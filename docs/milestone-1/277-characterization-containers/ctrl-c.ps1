# Gives the characterization a real Ctrl+C: starts run.sh in a hidden console of its own, waits until
# -WaitFile holds -WaitText, attaches to that console and sends the console event. -Twice sends it again,
# during the removal. Writes the exit code of the run. From the repository root:
#   powershell -NoProfile -File docs\issues\277-characterization-containers\ctrl-c.ps1 -Name x -Log x.txt -WaitFile x.txt -WaitText "database on"
param([string]$Name, [string]$Log, [string]$WaitFile, [string]$WaitText, [int]$After = 0, [switch]$Twice)
$ErrorActionPreference = 'Stop'
Add-Type -Namespace Native -Name Console -MemberDefinition @'
[DllImport("kernel32.dll")] public static extern bool FreeConsole();
[DllImport("kernel32.dll")] public static extern bool AttachConsole(uint processId);
[DllImport("kernel32.dll")] public static extern bool SetConsoleCtrlHandler(System.IntPtr handler, bool add);
[DllImport("kernel32.dll")] public static extern bool GenerateConsoleCtrlEvent(uint ctrlEvent, uint processGroup);
'@
$none = [System.IntPtr]::Zero
# a process can inherit "ignore Ctrl+C" from the shell that started it
[void][Native.Console]::SetConsoleCtrlHandler($none, $false)
$root = (Get-Location).Path -replace '\\', '/'
$command = "cd '$root' && exec bash docs/issues/004-dotnet10/run.sh net10.0 $Name > '$($Log -replace '\\', '/')' 2>&1"
$run = Start-Process -FilePath 'C:\Program Files\Git\usr\bin\bash.exe' -ArgumentList "-lc `"$command`"" -WindowStyle Hidden -PassThru
$null = $run.Handle
$deadline = (Get-Date).AddSeconds(300)
while (-not ((Test-Path $WaitFile) -and (Select-String -Path $WaitFile -SimpleMatch $WaitText -Quiet))) {
    if ($run.HasExited -or (Get-Date) -gt $deadline) { "never saw '$WaitText'"; exit 1 }
    Start-Sleep -Milliseconds 300
}
Start-Sleep -Seconds $After
# never send the event while attached to the console of the caller
[void][Native.Console]::FreeConsole()
if (-not [Native.Console]::AttachConsole($run.Id)) { "could not attach to the console of the run"; exit 1 }
[void][Native.Console]::SetConsoleCtrlHandler($none, $true)
$sent = [Native.Console]::GenerateConsoleCtrlEvent(0, 0)
if ($Twice) { Start-Sleep -Milliseconds 400; $again = [Native.Console]::GenerateConsoleCtrlEvent(0, 0) }
[void][Native.Console]::FreeConsole()
$run.WaitForExit()
"Ctrl+C sent: $sent$(if ($Twice) { ", again: $again" }); exit code $($run.ExitCode)"
