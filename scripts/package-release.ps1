$ErrorActionPreference = 'Stop'

$projectRoot = Split-Path -Parent $PSScriptRoot
$deliveryRoot = Split-Path -Parent $projectRoot
$releaseExe = Join-Path $projectRoot 'bin\Release\net472\SocialVideoCoverHelper.exe'
$guide = Join-Path $projectRoot 'docs\User Guide.txt'
dotnet build (Join-Path $projectRoot 'SocialVideoCoverHelper.csproj') -c Release
if ($LASTEXITCODE -ne 0) { throw "Release build failed (exit code $LASTEXITCODE)." }

$version = (Get-Item -LiteralPath $releaseExe).VersionInfo.ProductVersion
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "Expected a three-part release version, received '$version'." }
$package = Join-Path $deliveryRoot "Social-Video-Helper-v$version-portable.zip"
if (Test-Path -LiteralPath $package) { throw "A package for v$version already exists." }
$tempPackage = Join-Path $deliveryRoot ("Social-Video-Helper.$([guid]::NewGuid()).tmp.zip")

Add-Type -AssemblyName System.IO.Compression.FileSystem
try {
    $archive = [IO.Compression.ZipFile]::Open($tempPackage, 'Create')
    try {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $releaseExe, 'Social Video Helper.exe')
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $guide, 'User Guide.txt')
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, (Join-Path $projectRoot 'LICENSE'), 'LICENSE.txt')
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, (Join-Path $projectRoot 'THIRD-PARTY-NOTICES.md'), 'THIRD-PARTY-NOTICES.md')
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, (Join-Path $projectRoot 'assets\fonts\OFL.txt'), 'licenses/Roboto-OFL.txt')
    } finally {
        $archive.Dispose()
    }

    [IO.File]::Move($tempPackage, $package)
} finally {
    if (Test-Path -LiteralPath $tempPackage) { Remove-Item -LiteralPath $tempPackage }
}

Write-Output $package
