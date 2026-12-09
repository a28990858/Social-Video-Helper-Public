# Social Video Cover Helper

A Windows desktop utility for selecting video frames as opening covers, adding optional text, extracting cover images, and compressing videos locally.

---

## AI-assisted development

This project was developed with assistance from generative AI. AI was used to support software design discussions, code suggestions, user interface development, error handling, testing, and documentation.

The project author reviewed, modified, integrated, and tested the code before release. AI-generated content may contain errors, and the project author is responsible for the final design decisions, functionality, testing, and release.

---

## Why I built it

Our colleagues often needs to select a specific frame from a video and use it as an opening cover, add optional text, or compress video files that are too large to share or upload. These tasks are usually simple, but they can involve too many steps across different software tools.

I built this utility to make those common tasks faster and easier.

---

## Screenshot

<img src="docs/images/app-screenshot.png" alt="Social Video Cover Helper application screenshot" width="500">

## Function Description

### UI redesign branch

The UI follows the light palette in the Figma **UI Color** frame. Wide windows use settings on the left and preview on the right. Narrow windows stack these sections and scroll vertically, with export actions fixed at the bottom. Text scaling remains available at 100%, 110%, and 120%.

- The skip buttons move backward/forward 10 seconds, clamped to the video boundaries.
- The playback button uses the embedded Figma play and pause icons. Clicking toggles playback.
- Idle Cancel closes the application. During export, Cancel or closing the Outputting dialog requests cancellation; the application stays open.
- Image and compression modes retain the settings cards but disable controls that do not apply.
- Outputting displays real export progress; Done appears after the final file is saved.
- The Figma SVG icons are embedded in the EXE. See [the icon notes](docs/ui-icons.md). The native window title bar and native input controls are retained.

**Built-in video preview**

Import a video and preview it directly in the app using Windows Media Foundation. No separate media player is required.

- Drag the timeline to find the frame you want
- See the selected frame immediately after importing, without starting playback
- Use the large right-side preview for both landscape and portrait videos
- See every setting in the default window, with unboxed output controls below the preview
- Keep the preview position and Cover time synchronized
- See the current time and total video duration
- Play, pause, and loop the preview
- Preview audio plays at the video's original volume

**Cover + video**

Add a selected video frame to the beginning of your video, with optional cover text.

- Choose the frame to use as the cover
- Add text if needed
- Export a new video with the cover included at the beginning

**Extract cover image**

Save a selected video frame as a PNG image for use as a thumbnail, preview image, or social media cover.

- Choose the exact frame you want
- Export it as a high-quality PNG image

**Compress video only**

Reduce the video file size when you need an Instagram-ready MP4 under 100 MB.

- Full HD, 2K, 4K, 5K, 6K, and larger portrait videos are limited to 1080 × 1920 before compression.
- Full HD, 2K, 4K, 5K, 6K, and larger landscape videos are limited to 1920 × 1080 before compression.
- The original aspect ratio is preserved. Non-16:9 or non-9:16 video is fitted inside the social-media frame without stretching.
- Smaller HD video keeps its original dimensions and is compressed without resizing.
- The same resize-before-compression behavior applies to both the video and its opening cover when **Keep output under 100 MB for Instagram** is selected in **Cover + video** mode.

---

## Download for general users

If you only want to use the application, download the latest release:

[Download the latest release](../../releases/latest)

1. Download `Social Video Helper.zip`.
2. Extract the files.
3. Run `Social Video Helper.exe`.

For testing the renamed build, run `SocialVideoCoverHelper-Test.exe`.

The release EXE includes its video engine, so no separate FFmpeg installation, internet connection, or extra download is required. All video processing is performed locally. No videos are uploaded to the internet.

### General-user limitations

- Windows 10 or Windows 11 is required. Earlier Windows versions are not supported.
- The application targets .NET Framework 4.7.2. Windows 10 and Windows 11 normally include a newer compatible version, so most users do not need to install .NET separately.
- A 64-bit Intel or AMD processor is required. Dual-core is the minimum; a modern 4-core processor or better is recommended for faster video exports.
- 4 GB RAM is the minimum; 8 GB or more is recommended for 1080p or longer videos.
- Keep at least 2 GB of free disk space, plus enough space for the output video and temporary rendering files. High-resolution or long videos may require substantially more.
- A 1280 × 720 or larger display is recommended. The interface can be resized, but smaller screens may be less comfortable to use.
- Supported input extensions are `.mp4`, `.mov`, `.m4v`, `.avi`, and `.webm`. Video codecs and unusual files that FFmpeg cannot decode are not supported.
- Video output is MP4; cover-image output is PNG. The compression modes target an output below 100 MB and may fail for videos that cannot reach that size at the minimum quality setting.
- The release ZIP already contains FFmpeg. Do not delete or move its bundled FFmpeg files.

---

## Build from source

Requirements:

- Windows 10 or Windows 11
- Visual Studio or .NET Framework 4.7.2 developer tools
- Internet access during setup to download FFmpeg

Run the following commands from the project directory:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\scripts\download-ffmpeg.ps1
dotnet build .\SocialVideoCoverHelper.csproj -c Release
```

To build and package the user release, run `.\scripts\package-release.ps1`. The project folder will contain `Social Video Helper.zip` with `Social Video Helper.exe` and `User Guide.txt`.

For each development review, build the small diagnostic launcher after the application:

```powershell
dotnet build .\tests\DeveloperTest.csproj -c Release
```

`bin\Release\net472\` is the only application output folder and contains two EXEs: `SocialVideoCoverHelper.exe` for users and `SocialVideoCoverHelper-DeveloperTest.exe` for development review. Run the test EXE beside the main EXE to inspect the same application; unexpected UI errors are logged under `%TEMP%\SocialCoverHelper\developer-test.log`. Distribute only `SocialVideoCoverHelper.exe` to users. The generated `.exe.config` files are unnecessary and are disabled for both builds. Debug builds are redirected to `%TEMP%\SocialCoverHelper\Debug\` so they do not create another folder under `bin`.

The FFmpeg binaries are downloaded into `tools\ffmpeg\`. They are intentionally not committed to this repository.
The download script pins the FFmpeg version and verifies the archive against the SHA-256 value published by the build provider before installing either executable. A mismatch stops the build setup without installing the downloaded files.

---

## Privacy and security

The application processes videos locally and does not upload them to the internet.

The application is not currently code-signed. Windows SmartScreen may display a warning the first time it runs because Windows cannot verify the publisher identity. Only run the application downloaded from a source you trust.

---

## Third-party licensing

The release and build process use a GPL-enabled FFmpeg Windows build supplied by gyan.dev, not directly by the FFmpeg project.

FFmpeg's core is LGPL, but this build enables GPL components including `libx264`. See:

- [FFmpeg legal information](https://ffmpeg.org/legal.html)
- [FFmpeg Windows builds](https://www.gyan.dev/ffmpeg/builds/)
- [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)

The application source code is provided under the license in [LICENSE](LICENSE).
