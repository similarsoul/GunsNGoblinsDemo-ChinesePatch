param(
    [Parameter(Mandatory = $true)]
    [string]$GameDir,

    [Parameter(Mandatory = $true)]
    [string]$BepInExZip,

    [Parameter(Mandatory = $true)]
    [string]$XUnityZip
)

$ErrorActionPreference = 'Stop'

$expectedBepInEx = '82F9878551030F54657792C0740D9D51A09500EEAE1FBA21106B0C441E6732C4'
$expectedXUnity = 'FBB7D1BBE2C7CC168DA6DCCBC500FB74786A85A548F52495C8A1592AC46407F5'
$repoRoot = Split-Path -Parent $PSScriptRoot
$buildRoot = Join-Path $repoRoot 'build'
$overlayRoot = Join-Path $buildRoot 'overlay'
$managed = Join-Path $GameDir "Guns 'n Goblins_Data\Managed"
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'

if (-not (Test-Path -LiteralPath (Join-Path $GameDir "Guns 'n Goblins.exe"))) {
    throw 'GameDir is not the Guns n Goblins Demo directory.'
}

if (-not (Test-Path -LiteralPath $csc)) {
    throw 'The .NET Framework C# compiler was not found.'
}

foreach ($item in @(
    @{ Path = $BepInExZip; Expected = $expectedBepInEx },
    @{ Path = $XUnityZip; Expected = $expectedXUnity }
)) {
    $actual = (Get-FileHash -LiteralPath $item.Path -Algorithm SHA256).Hash
    if ($actual -ne $item.Expected) {
        throw "Package hash mismatch: $($item.Path)"
    }
}

if (Test-Path -LiteralPath $buildRoot) {
    Remove-Item -LiteralPath $buildRoot -Recurse -Force
}

New-Item -ItemType Directory -Path $buildRoot,$overlayRoot -Force | Out-Null
Expand-Archive -LiteralPath $BepInExZip -DestinationPath (Join-Path $buildRoot 'bepinex')

$fontPluginDir = Join-Path $overlayRoot 'BepInEx\plugins\GunsNGoblinsChineseFontFix'
$translationDir = Join-Path $overlayRoot 'BepInEx\Translation\zh-CN\Text'
$configDir = Join-Path $overlayRoot 'BepInEx\config'
New-Item -ItemType Directory -Path $fontPluginDir,$translationDir,$configDir -Force | Out-Null

$fontSource = Join-Path $repoRoot 'src\FontFix\GunsNGoblinsChineseFontFix.cs'
$fontDll = Join-Path $fontPluginDir 'GunsNGoblinsChineseFontFix.dll'
$bepinexDll = Join-Path $buildRoot 'bepinex\BepInEx\core\BepInEx.dll'

$fontArguments = @(
    '/nologo', '/target:library', '/optimize+',
    "/out:$fontDll",
    "/reference:$managed\netstandard.dll",
    "/reference:$bepinexDll",
    "/reference:$managed\UnityEngine.dll",
    "/reference:$managed\UnityEngine.CoreModule.dll",
    "/reference:$managed\UnityEngine.UI.dll",
    "/reference:$managed\UnityEngine.UIModule.dll",
    "/reference:$managed\Unity.TextMeshPro.dll",
    "/reference:$managed\UnityEngine.TextCoreFontEngineModule.dll",
    "/reference:$managed\UnityEngine.TextCoreTextEngineModule.dll",
    $fontSource
)
& $csc @fontArguments
if ($LASTEXITCODE -ne 0) { throw 'Font plugin compilation failed.' }

Copy-Item -LiteralPath (Join-Path $repoRoot 'config\AutoTranslatorConfig.ini') -Destination $configDir
Copy-Item -Path (Join-Path $repoRoot 'translations\zh-CN\Text\*') -Destination $translationDir
Copy-Item -LiteralPath (Join-Path $repoRoot 'THIRD_PARTY_NOTICES.md') -Destination $overlayRoot

$overlayZip = Join-Path $buildRoot 'GNGChineseOverlay.zip'
Compress-Archive -Path (Join-Path $overlayRoot '*') -DestinationPath $overlayZip -CompressionLevel Optimal
$overlayHash = (Get-FileHash -LiteralPath $overlayZip -Algorithm SHA256).Hash

$installerSource = Get-Content -LiteralPath (Join-Path $repoRoot 'src\Installer\GunsNGoblinsChineseInstaller.cs') -Raw -Encoding ASCII
$installerSource = [regex]::Replace(
    $installerSource,
    'new Package\("GNG\.Overlay\.zip", "[A-F0-9]{64}"\)',
    "new Package(`"GNG.Overlay.zip`", `"$overlayHash`")")
$generatedSource = Join-Path $buildRoot 'GunsNGoblinsChineseInstaller.generated.cs'
Set-Content -LiteralPath $generatedSource -Value $installerSource -Encoding ASCII

$output = Join-Path $repoRoot 'dist\GunsNGoblinsDemo-ChinesePatch-v1.0.exe'
$manifest = Join-Path $repoRoot 'src\Installer\app.manifest'
$installerArguments = @(
    '/nologo', '/target:winexe', '/platform:anycpu', '/optimize+',
    "/win32manifest:$manifest",
    "/out:$output",
    '/reference:System.dll',
    '/reference:System.Core.dll',
    '/reference:System.Windows.Forms.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.IO.Compression.dll',
    '/reference:System.IO.Compression.FileSystem.dll',
    "/resource:$BepInExZip,GNG.BepInEx.zip",
    "/resource:$XUnityZip,GNG.XUnity.zip",
    "/resource:$overlayZip,GNG.Overlay.zip",
    $generatedSource
)
& $csc @installerArguments
if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed.' }

$installerHash = (Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash
Set-Content -LiteralPath (Join-Path $repoRoot 'dist\SHA256SUMS.txt') -Encoding UTF8 -Value "$installerHash  $([IO.Path]::GetFileName($output))"

Write-Host "Build complete: $output"
Write-Host "SHA-256: $installerHash"


