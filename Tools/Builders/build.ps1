# Runs one scene/asset builder inside the open Unity Editor.
#
#   .\Tools\Builders\build.ps1 Mirror                 # runs CleanInstall.Build.Mirror.Build
#   .\Tools\Builders\build.ps1 Core Scenes            # runs CleanInstall.Build.Core.Scenes
#
# The builders are plain C# files kept outside Assets/, so they never compile into the game and add no
# menu items. Each run joins Common.cs with the chosen builder and hands the result to the editor through
# the Unity CLI ("unity command script run"). The editor must be open on this project and not in Play mode.
param(
    [Parameter(Mandatory = $true)][string]$Builder,
    [string]$Method = "Build",
    [int]$TimeoutSeconds = 240
)

$ErrorActionPreference = "Stop"
$project = (Resolve-Path (Join-Path $PSScriptRoot "..\..")).Path
$source = Join-Path $PSScriptRoot "$Builder.cs"
if (-not (Test-Path $source)) { throw "No builder named '$Builder' in $PSScriptRoot" }

$outDir = Join-Path $project "Temp\CIBuild"
New-Item -ItemType Directory -Force $outDir | Out-Null
$joined = Join-Path $outDir "$Builder.cs"
$text = (Get-Content (Join-Path $PSScriptRoot "Common.cs") -Raw) + "`n" + (Get-Content (Join-Path $PSScriptRoot "Shapes.cs") -Raw) + "`n" + (Get-Content $source -Raw)
[System.IO.File]::WriteAllText($joined, $text, (New-Object System.Text.UTF8Encoding($false)))

& unity command script run --file "Temp/CIBuild/$Builder.cs" --entry "CleanInstall.Build.$Builder.$Method" `
    --timeout $TimeoutSeconds --project-path $project --no-banner
exit $LASTEXITCODE
