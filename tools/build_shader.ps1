param(
    [string]$Unity = ""
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrEmpty($Unity)) {
    # Keep this script ASCII-only for Windows PowerShell 5.1.
    $Unity = "D:\unity" + [char]0x7F16 + [char]0x8F91 + [char]0x5668 +
        "\2022.3.62f2c1\Editor\Unity.exe"
}
if (!(Test-Path $Unity)) { throw "Unity editor not found: $Unity" }
$project = Join-Path $root "build/unity-atmosphere"
$assets = Join-Path $project "Assets"
$shaderDir = Join-Path $assets "Shaders"
New-Item -ItemType Directory -Force $shaderDir | Out-Null
New-Item -ItemType Directory -Force (Join-Path $assets "Editor") | Out-Null
$builder = Join-Path $root "tools/unity/BuildGalaxyAtmosphere.cs"
Get-ChildItem -LiteralPath (Join-Path $root "src/Galaxy/Shaders") -File |
    ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $shaderDir $_.Name) -Force }
Copy-Item -LiteralPath $builder -Destination (Join-Path $assets "Editor/BuildGalaxyAtmosphere.cs") -Force
$log = Join-Path $root "build/atmosphere-shader-build.log"
$arguments = @(
    "-batchmode", "-nographics", "-quit",
    "-projectPath", $project,
    "-executeMethod", "BuildGalaxyAtmosphere.Build",
    "-logFile", $log
)
# Unity.exe is a GUI executable: Start-Process -Wait is required for a reliable exit code.
$process = Start-Process -WindowStyle Hidden -FilePath $Unity -ArgumentList $arguments -PassThru -Wait
if ($process.ExitCode -ne 0) { throw "Unity shader bundle build failed ($($process.ExitCode)); see $log" }
$shaderErrors = Select-String -Path $log -Pattern "Shader error" -SimpleMatch
if ($shaderErrors) { throw "Shader compile errors found; see $log" }
$bundle = Join-Path $project "BuildOutput/galaxy_atmosphere.bundle"
if (!(Test-Path $bundle)) { throw "Missing built bundle: $bundle" }
$outDir = Join-Path $root "src/Galaxy/AssetBundles"
New-Item -ItemType Directory -Force $outDir | Out-Null
Copy-Item -LiteralPath $bundle -Destination (Join-Path $outDir "galaxy_atmosphere.bundle") -Force
Write-Host "Installed shader bundle: $outDir\galaxy_atmosphere.bundle"
