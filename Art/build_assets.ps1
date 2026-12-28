# Rebuilds Assets/mucktdbundle: models (Blender), effect textures and sounds (Python with numpy and Pillow), shaders (Unity).
# Needs Unity 2019.4.19f1, the game's version.
param(
    [string]$Blender = "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe",
    [string]$Unity = "C:\Program Files\Unity\Hub\Editor\2019.4.19f1\Editor\Unity.exe",
    [string]$Work = (Join-Path $env:TEMP "MuckTDArt"),
    [string]$Preview = "-"
)
$ErrorActionPreference = "Stop"
$art = $PSScriptRoot
$project = Join-Path $Work "project"
$models = Join-Path $project "Assets\Models"
foreach ($folder in $models, "$project\Assets\Editor", "$project\Assets\Shaders", "$project\Packages", "$project\ProjectSettings", "$project\Out") { New-Item -ItemType Directory -Force $folder | Out-Null }
Set-Content "$project\ProjectSettings\ProjectVersion.txt" "m_EditorVersion: 2019.4.19f1" -Encoding ascii
Set-Content "$project\Packages\manifest.json" '{"dependencies":{"com.unity.modules.animation":"1.0.0","com.unity.modules.audio":"1.0.0","com.unity.modules.assetbundle":"1.0.0","com.unity.modules.physics":"1.0.0","com.unity.modules.imageconversion":"1.0.0"}}' -Encoding ascii
Copy-Item "$art\unity\Editor\BuildBundle.cs" "$project\Assets\Editor\BuildBundle.cs" -Force
Copy-Item "$art\unity\Shaders\*" "$project\Assets\Shaders" -Force
python "$art\fx\make_textures.py" $models
python "$art\fx\make_sounds.py" $models

# Three Blender processes, a third of the models each.
$jobs = foreach ($part in "0/3", "1/3", "2/3") {
    $log = Join-Path $Work ("blender" + $part[0] + ".log")
    Start-Process $Blender -ArgumentList "-b", "--factory-startup", "-P", "`"$art\blender\build_models.py`"", "--", "`"$models`"", "`"$Preview`"", $part -RedirectStandardOutput $log -WindowStyle Hidden -PassThru
}
$jobs | Wait-Process -Timeout 300

$unityRun = Start-Process $Unity -ArgumentList "-batchmode", "-nographics", "-quit", "-projectPath", "`"$project`"", "-executeMethod", "BuildBundle.Run", "-logFile", "`"$Work\unity.log`"" -WindowStyle Hidden -PassThru
$unityRun | Wait-Process -Timeout 600
Get-Content "$project\Out\report.txt"
Copy-Item "$project\Out\mucktdbundle" (Join-Path (Split-Path $art) "Assets\mucktdbundle") -Force
Get-Item (Join-Path (Split-Path $art) "Assets\mucktdbundle") | Select-Object Name, Length
