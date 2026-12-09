$ErrorActionPreference = 'Stop'

$projectRoot = Split-Path -Parent $PSScriptRoot
$deliveryRoot = Split-Path -Parent $projectRoot
$releaseExe = Join-Path $projectRoot 'bin\Release\net472\SocialVideoCoverHelper.exe'
$guide = Join-Path $projectRoot 'docs\User Guide.txt'
$package = Join-Path $deliveryRoot 'Social Video Helper.zip'
$tempPackage = Join-Path $deliveryRoot ("Social Video Helper.$([guid]::NewGuid()).tmp.zip")

dotnet build (Join-Path $projectRoot 'SocialVideoCoverHelper.csproj') -c Release
if ($LASTEXITCODE -ne 0) { throw "Release build failed (exit code $LASTEXITCODE)." }

Add-Type -AssemblyName System.IO.Compression.FileSystem
try {
    $archive = [IO.Compression.ZipFile]::Open($tempPackage, 'Create')
    try {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $releaseExe, 'Social Video Helper.exe')
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $guide, 'User Guide.txt')
    } finally {
        $archive.Dispose()
    }

    Move-Item -LiteralPath $tempPackage -Destination $package -Force
} finally {
    if (Test-Path -LiteralPath $tempPackage) { Remove-Item -LiteralPath $tempPackage }
}

Write-Output $package
