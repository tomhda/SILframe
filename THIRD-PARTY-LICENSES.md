# Third-party software and notices

SILframe bundles the following executable dependencies. The Release script copies the notices and upstream license texts into `ThirdPartyNotices` beside the application.

## FFmpeg

- Package: FFmpeg 9.1 essentials, Windows x64 static build by Gyan Doshi (`www.gyan.dev`). This build includes `libx264` and `libx265` and is marked **GPL v3** in the package README.
- Archive: [`ffmpeg-9.1-essentials_build.7z`](https://www.gyan.dev/ffmpeg/builds/packages/ffmpeg-9.1-essentials_build.7z)
- Archive SHA-256: `835b9a733445ba7a56a37a26cf7bde84e2f3ce7da2a8ec984276bb2abb1b922c`
- Binaries: `ffmpeg.exe` SHA-256 `ed8f66cb877087a96f5bbb40a2944f0e764f2ad8870d5cb647360d912e62bc07`; `ffprobe.exe` SHA-256 `df0199f606faa88e9ad192732a7c3987acfb647663534c297772e17730611a08`.
- License text: [GNU GPL version 3](https://www.gnu.org/licenses/gpl-3.0.txt), copied from the pinned archive as `vendor/ffmpeg/LICENSE.txt` and into the Release notices.
- Source: [FFmpeg source commit `74e4393595`](https://github.com/FFmpeg/FFmpeg/commit/74e4393595), [Gyan's official Windows build page](https://www.gyan.dev/ffmpeg/builds/), and the [GyanD/codexffmpeg build/release repository](https://github.com/GyanD/codexffmpeg). The pinned archive's `README.txt` records its release version, build configuration, enabled external libraries, and source commit. That build README is included in `ThirdPartyNotices`.

This FFmpeg binary is GPLv3. SILframe itself is licensed under GPLv3 (see [`LICENSE`](LICENSE)). Each SILframe release is published together with a source bundle built by `tools/build-source-bundle.ps1`; [`docs/SOURCES.md`](docs/SOURCES.md) describes what it contains.

## libmpv

- Package: `mpv-dev-lgpl` x86_64, built by [zhongfly/mpv-winbuild](https://github.com/zhongfly/mpv-winbuild) from mpv commit [`af4a2cd74959d5f734f3d772dae7362c661cf740`](https://github.com/mpv-player/mpv/commit/af4a2cd74959d5f734f3d772dae7362c661cf740). The builder describes this variant as LGPLv2.1+ and says it excludes LGPL-incompatible packages. Its release notes also link to the [build workflow](https://github.com/zhongfly/mpv-winbuild/actions/runs/50795989382).
- Archive: [`mpv-dev-lgpl-x86_64-20261221-git-af4a2cd749.7z`](https://github.com/zhongfly/mpv-winbuild/releases/download/2026-12-21-af4a2cd749/mpv-dev-lgpl-x86_64-20261221-git-af4a2cd749.7z)
- Archive SHA-256: `32f644986efc0fe61088b572259d8897933c437a3825d08a1530687bd497e58a`
- DLL: `libmpv-2.dll` SHA-256 `79b8612eca071a4c797d2be3585360ca7abb4b0fcc1eb870a50b1d9fde4d079e`.
- License text and notices: `vendor/mpv/LICENSE.LGPL.txt` is `LICENSE.LGPL` from the exact mpv commit above; `vendor/mpv/Copyright.txt` is that commit's upstream component-license notice. Both are copied to `ThirdPartyNotices`.
- Source: [mpv source commit](https://github.com/mpv-player/mpv/tree/af4a2cd74959d5f734f3d772dae7362c661cf740) and [mpv-winbuild project](https://github.com/zhongfly/mpv-winbuild). The release archive contains the development headers/import library and DLL, but no source tree; consult the linked build workflow and repository for its build recipe and source references.

## Microsoft Windows App SDK

- NuGet package `Microsoft.WindowsAppSDK` version `2.5.1`, declared by `SILframe/SILframe.csproj` and included in the self-contained Release output.
- Project: [Microsoft Windows App SDK](https://github.com/microsoft/windowsappsdk).
- The package's `license.txt` is copied from the restored NuGet package into `ThirdPartyNotices/Microsoft-Windows-App-SDK-LICENSE.txt` by `tools/build-release.ps1`. Follow those Microsoft Software License Terms for the redistributable package files.

## Dependency verification

`tools/bootstrap-dependencies.ps1` pins and verifies the complete archive hashes before extraction, checks archive paths for rooted or parent-traversal entries, extracts only named files, verifies each staged file hash, and rejects mismatching existing files instead of silently replacing them. The mpv-winbuild project removes its releases after about a month, so the pinned mpv archive is also attached to the SILframe release; the script downloads that copy when the first URL is gone, and checks it against the same hash. It also fetches the two mpv notice files from the immutable upstream commit URL and verifies their hashes. `tools/build-release.ps1` clean-builds Release, copies and hash-checks generated WinUI XAML/PRI resources that `dotnet publish` omits, rechecks the staged native hashes, and checks that all expected files landed in the Release output.
