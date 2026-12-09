param([string]$InstallDir = "$PSScriptRoot\..\tools\ffmpeg")
$ErrorActionPreference = 'Stop'
$version = '9.0.1'
$url = "https://www.gyan.dev/ffmpeg/builds/packages/ffmpeg-$version-essentials_build.zip"
$expectedSha256 = 'fec81ae03971d9dd4be3ebe02e263bd2ec1d789483f931bdba5f5715e65da2e9'
$work = Join-Path ([IO.Path]::GetTempPath()) ("SocialVideoCoverHelper-ffmpeg-" + [guid]::NewGuid().ToString('N'))
$download = Join-Path $work "ffmpeg-$version-essentials_build.zip"
$extract = Join-Path $work 'extract'
$target = [IO.Path]::GetFullPath($InstallDir)

try {
    New-Item -ItemType Directory -Path $work | Out-Null
    Write-Host "Downloading FFmpeg $version from gyan.dev..."
    Invoke-WebRequest -Uri $url -OutFile $download

    $actualSha256 = (Get-FileHash -LiteralPath $download -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actualSha256 -ne $expectedSha256) {
        throw "FFmpeg download failed integrity verification. Expected SHA-256 $expectedSha256 but received $actualSha256. Nothing was installed."
    }

    Expand-Archive -LiteralPath $download -DestinationPath $extract
    $ffmpeg = Get-ChildItem -LiteralPath $extract -Filter ffmpeg.exe -File -Recurse | Select-Object -First 1
    $ffprobe = Get-ChildItem -LiteralPath $extract -Filter ffprobe.exe -File -Recurse | Select-Object -First 1
    if (-not $ffmpeg -or -not $ffprobe) { throw 'The verified archive did not contain ffmpeg.exe and ffprobe.exe.' }

    New-Item -ItemType Directory -Force -Path $target | Out-Null
    Copy-Item -LiteralPath $ffmpeg.FullName -Destination (Join-Path $target 'ffmpeg.exe') -Force
    Copy-Item -LiteralPath $ffprobe.FullName -Destination (Join-Path $target 'ffprobe.exe') -Force
    Write-Host 'Installed:' (Join-Path $target 'ffmpeg.exe')
    Write-Host 'Verified SHA-256:' $actualSha256
    Write-Host 'This build is GPL because it includes GPL-enabled codecs such as libx264.'
    Write-Host 'Source: https://www.gyan.dev/ffmpeg/builds/  |  FFmpeg: https://ffmpeg.org/'
}
finally {
    if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
}
