param(
    [string]$GameDir = "D:\Steam\steamapps\common\Dyson Sphere Program",
    [string]$BepInExCoreDir = ""
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($BepInExCoreDir)) {
    $profileCore = Join-Path $env:APPDATA "r2modmanPlus-local\DysonSphereProgram\profiles\Default\BepInEx\core"
    $fallbackCore = Join-Path $PSScriptRoot "..\.tools\BepInEx_x64_5.4.19.0\BepInEx\core"
    $BepInExCoreDir = if (Test-Path -LiteralPath (Join-Path $profileCore "BepInEx.dll")) {
        $profileCore
    } else {
        $fallbackCore
    }
}

$projectPath = Join-Path $PSScriptRoot "DSPVegetationScale.csproj"
$testProject = Join-Path $PSScriptRoot "tests\DSPVegetationScale.Tests.csproj"
$geometryTestProject = Join-Path $PSScriptRoot "tests\DSPVegetationScale.GeometryTests.csproj"
$patchVerifierProject = Join-Path $PSScriptRoot "tests\DSPVegetationScale.PatchVerifier.csproj"
$patchVerifierExe = Join-Path $PSScriptRoot "tests\bin\Release\net46\DSPVegetationScale.PatchVerifier.exe"
$outputDll = Join-Path $PSScriptRoot "bin\Release\net46\DSPVegetationScale.dll"
$manifestPath = Join-Path $PSScriptRoot "thunderstore\manifest.json"
$packageVersion = (Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json).version_number
$distDir = Join-Path $PSScriptRoot "dist"
$packageDir = Join-Path $distDir "package"
$zipPath = Join-Path $distDir "GiantPlants-$packageVersion.zip"
$iconPath = Join-Path $PSScriptRoot "thunderstore\icon.png"

& dotnet run --project $testProject -c Release
if ($LASTEXITCODE -ne 0) {
    throw "Distribution tests failed with exit code $LASTEXITCODE."
}

& dotnet run --project $geometryTestProject -c Release "-p:GameDir=$GameDir"
if ($LASTEXITCODE -ne 0) {
    throw "Embedded collider geometry tests failed with exit code $LASTEXITCODE."
}

& dotnet build $projectPath -c Release --no-incremental "-p:GameDir=$GameDir" "-p:BepInExCoreDir=$BepInExCoreDir"
if ($LASTEXITCODE -ne 0) {
    throw "Build failed with exit code $LASTEXITCODE."
}

& dotnet build $patchVerifierProject -c Release --no-incremental "-p:GameDir=$GameDir" "-p:BepInExCoreDir=$BepInExCoreDir"
if ($LASTEXITCODE -ne 0) {
    throw "Patch verifier build failed with exit code $LASTEXITCODE."
}

& $patchVerifierExe $GameDir $BepInExCoreDir
if ($LASTEXITCODE -ne 0) {
    throw "Patch verification failed with exit code $LASTEXITCODE."
}

& (Join-Path $PSScriptRoot "Create-Icon.ps1") -OutputPath $iconPath

if (Test-Path -LiteralPath $distDir) {
    $resolvedDist = (Resolve-Path -LiteralPath $distDir).Path
    $resolvedProject = (Resolve-Path -LiteralPath $PSScriptRoot).Path
    if (!$resolvedDist.StartsWith($resolvedProject, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to clear a dist directory outside the project."
    }
    Remove-Item -LiteralPath $distDir -Recurse -Force
}

New-Item -ItemType Directory -Path $packageDir -Force | Out-Null
Copy-Item -LiteralPath $outputDll -Destination $packageDir
Copy-Item -LiteralPath $manifestPath -Destination $packageDir
Copy-Item -LiteralPath $iconPath -Destination $packageDir
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "README.md") -Destination $packageDir
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "CHANGELOG.md") -Destination $packageDir
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "showcase") -Destination $packageDir -Recurse

Compress-Archive -Path (Join-Path $packageDir "*") -DestinationPath $zipPath -CompressionLevel Optimal

Write-Host "Built: $outputDll"
Write-Host "Package: $zipPath"
