# Builds MuckTD and makes the Thunderstore zip. Usage: .\package.ps1 [-OutDir <folder>]
param([string]$OutDir = [Environment]::GetFolderPath('Desktop'))
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$version = (Get-Content "$root\manifest.json" -Raw | ConvertFrom-Json).version_number
if (-not (Select-String -Path "$root\src\Plugin.cs" -SimpleMatch "Version = `"$version`"" -Quiet)) { throw "manifest.json and Plugin.cs have different versions" }
dotnet build "$root\MuckTD.csproj" -c Release --nologo -v q
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
$dll = Get-ChildItem "$root\bin\Release" -Recurse -Filter MuckTD.dll | Select-Object -First 1
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$zip = Join-Path $OutDir "MuckTD-$version.zip"
if (Test-Path $zip) { Remove-Item $zip }
$archive = [IO.Compression.ZipFile]::Open($zip, 'Create')
try {
    $files = [ordered]@{ 'manifest.json' = "$root\manifest.json"; 'README.md' = "$root\README.md"; 'CHANGELOG.md' = "$root\CHANGELOG.md"; 'icon.png' = "$root\icon.png"; 'plugins/MuckTD.dll' = $dll.FullName }
    foreach ($name in $files.Keys) { [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $files[$name], $name) }
} finally { $archive.Dispose() }
$zip
