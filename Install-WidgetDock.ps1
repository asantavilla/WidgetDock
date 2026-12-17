# Install a per-user build and register it with Windows Start search.
$ErrorActionPreference = 'Stop'
$install = Join-Path $env:LOCALAPPDATA 'Programs\WidgetDock'
dotnet publish (Join-Path $PSScriptRoot 'src\WidgetDock\WidgetDock.csproj') -c Release --no-self-contained -o $install
if ($LASTEXITCODE -ne 0) { throw 'WidgetDock publish failed.' }

$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'WidgetDock.lnk'))
$link.TargetPath = Join-Path $install 'WidgetDock.exe'
$link.WorkingDirectory = $install
$link.Save()
Write-Output "Installed WidgetDock in $install. Search Start for WidgetDock."
