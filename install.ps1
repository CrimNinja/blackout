# Builds Blackout, adds a desktop shortcut, and starts it at sign-in.
# Run again to update. Use -Uninstall to remove everything.
param([switch]$Uninstall)
$ErrorActionPreference = 'Stop'

$app = Join-Path $env:LOCALAPPDATA 'Programs\Blackout'
$exe = Join-Path $app 'Blackout.exe'
$desktop = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Blackout.lnk'
$startup = Join-Path ([Environment]::GetFolderPath('Startup')) 'Blackout.lnk'

# Ask any installed copy to restore the screens and close.
if (Test-Path $exe) {
    Start-Process $exe '--exit' -Wait
    Get-Process Blackout -ErrorAction Ignore | Where-Object Path -eq $exe | Wait-Process -Timeout 15
}

if ($Uninstall) {
    foreach ($path in $desktop, $startup, $app, (Join-Path $env:LOCALAPPDATA 'Blackout')) {
        if (Test-Path $path) { Remove-Item $path -Recurse -Force }
    }
    Write-Host 'Blackout removed.'
    return
}

dotnet publish (Join-Path $PSScriptRoot 'Blackout.csproj') -c Release -o $app --nologo
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

function New-Shortcut($path, $arguments, $description) {
    $link = (New-Object -ComObject WScript.Shell).CreateShortcut($path)
    $link.TargetPath = $exe
    $link.Arguments = $arguments
    $link.WorkingDirectory = $app
    $link.Description = $description
    $link.Save()
}
New-Shortcut $desktop '' 'Darken or restore the side screens'
New-Shortcut $startup '--tray' 'Blackout hotkey and tray icon'

Start-Process $exe '--tray'
Write-Host 'Installed. Press Ctrl+Alt+B (unless you changed it), or use the desktop shortcut.'
