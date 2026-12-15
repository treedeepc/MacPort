# MacPort 0.6.2 · macOS File Systems for Windows

**English** · [简体中文](README.zh-CN.md)

MacPort by TreeDeep lets you copy files from Mac disks to Windows. Mount APFS volumes as read-only drive letters in File Explorer, or browse HFS+ partitions inside MacPort and export individual files.

| File system | File Explorer | Encrypted volumes | Write access |
| --- | --- | --- | --- |
| APFS | One drive letter per partition, first volume only | Password unlock supported on compatible volumes | Read-only |
| HFS+ | In-app browsing and single-file export only | Unsupported | Read-only |

> **Test build.** MacPort is unsigned. Use it on a trusted computer and back up important data first. Cancel any Windows prompt to initialize, format or repair the source disk.

## Getting started

1. Unmount the volume in Paragon or any other disk utility. Avoid simultaneous access to the same volume.
2. [Build the installers](#building-from-source) and choose the package in `dist/` that matches your Windows architecture. The final setup page has **Launch MacPort** checked by default.
3. Start MacPort as a regular desktop user so File Explorer can see the drive. Connect the disk, select **Rescan devices**, then select the APFS partition in the sidebar. Check the program path when Windows requests administrator approval for physical disk access. Browsing physical HFS+ disks requires administrator privileges.
4. Verify the volume name and capacity. For an encrypted volume, enter the APFS password locally. Choose a free letter and select **Unlock and mount**. MacPort lists available letters from `D:` through `Z:` in alphabetical order and selects the first by default.
5. Select **Open in Explorer** or find the drive under **This PC**. Verify important copies against the original files on a Mac.
6. Before disconnecting the disk, close open files, choose **Unmount**, wait for the drive letter to disappear, then safely eject the device in Windows.

To try MacPort without a physical disk, prepare the [test images](#testing), then choose **Open disk image**. Use `sample.apfs` to mount the empty Studio volume or `files.hfs` to export a test file with a Chinese name. The optional `--inspect` argument reads volume details when MacPort finds a single supported APFS partition.

## Desktop and system tray

Closing or minimizing the window keeps mounted drives available. Click the tray icon once or launch MacPort again to restore the window. Right-click the icon for drive actions, **Settings**, **About MacPort** and **Exit MacPort**.

With multiple APFS partitions mounted, each drive has a submenu for opening it, viewing details and unmounting it. You can also unmount all drives at once. Switching partitions, browsing HFS+ or rescanning devices keeps current mounts active. Finish transfers before exiting or upgrading. Setup requests that MacPort unmount all its drives and exit.

Open **Settings** from the sidebar gear or the tray. The app follows the Windows display language by default and falls back to English. Changing the language immediately updates the tray menu, drive submenus and tooltip. Choose the system theme, light mode or dark mode. Startup at sign-in is off by default. Enabling it starts MacPort in the tray for the current Windows account.

The 12 interface languages are English, 简体中文, 繁體中文, Español, Français, Deutsch, Português, Русский, 日本語, 한국어, العربية and हिन्दी. Arabic uses a right-to-left layout while paths, drive letters and capacity units retain their left-to-right order. The installer, [license notice](docs/EULA.txt) and [privacy policy](docs/Privacy.txt) are presented in Simplified Chinese. The installer also includes the English GPL text. Translations are embedded from [Languages.txt](src/MacPort/Languages.txt).

## Passwords and automatic mounting

**Remember password** and **Auto-mount** are optional settings for physical APFS disks. Both are off by default. Use them only on a trusted personal account.

- After a successful mount, MacPort protects a saved password with Windows DPAPI for the current user. Eight dots indicate a saved password regardless of length. Type a replacement or delete all typed characters to reuse the saved password.
- Enabling auto-mount on an encrypted volume also enables password saving. **Clear saved password** deletes the local credential and disables auto-mount. An unlocked drive stays mounted until you unmount it.
- At startup or on reconnection, MacPort tries the previous drive letter, then the first free letter. Windows may still request approval. After manually unmounting, allow MacPort to detect disconnection before reconnecting the disk.

## Compatibility and limits

Target systems are Windows 7 SP1, 8.1 and 10 on x86 or x64, and Windows 11 on x64. Windows 7 requires SHA-2 driver support and current root certificates and has not been verified on physical hardware. Windows 8.0 lacks .NET Framework 4.8 support.

| Package | .NET Framework 4.8 | Included in both packages |
| --- | --- | --- |
| Lite | Downloads from Microsoft if missing | WinFsp 2.2, 7z.dll, MacPortReader.exe |
| Full | Includes the offline installer | WinFsp 2.2, 7z.dll, MacPortReader.exe |

End users do not need WSL, Linux or a separate 7-Zip installation. Uninstalling MacPort leaves shared dependencies in place.

- Windows WMI detects online GPT data disks, including internal drives, excluding system and boot disks. Partition offsets must be 4 KiB aligned. Use raw partition images with the `.apfs` extension for APFS mounting.
- The native Windows reader uses apfs-fuse. `Bridge.cs` supplies read-only blocks within partition boundaries on demand. Passwords travel through a standard input pipe and stay out of command lines and logs. Passwords and keys may be present in process memory during unlock.
- `Drive.cs` exposes directory listing, opening and reading through WinFsp. Compressed files, links, special files, snapshots, timestamps, extended attributes and permissions have limitations. Incompatible names or case collisions can prevent directory listing. Allocation figures for one volume only approximate container usage.
- The test build has no boot service, write support, disk repair or recovery from unexpected disconnection. The device helper uses a restricted pipe. Extended load testing, fault injection and broader validation across macOS versions remain outstanding.

## Building from source

The repository contains source, resources, scripts and documentation. Installers, binary dependencies and test images stay local. Run commands from the repository root.

### Prerequisites

- 64-bit Windows, .NET Framework 4.8, PowerShell and 7-Zip at `C:\Program Files\7-Zip\7z.exe`.
- Debian or WSL Debian with the i686 and x86_64 POSIX MinGW-w64 cross-compilers, C++17 and binutils.
- For packaging, place NSIS 3 Unicode (`makensis.exe`) and `i686-w64-mingw32-gcc.exe` on the Windows PATH. Otherwise adjust the machine-specific WSL fallback paths in [package.ps1](scripts/package.ps1).

| Local files | Source |
| --- | --- |
| `deps/x64/7z.dll`, `deps/x86/7z.dll` | [7-Zip](https://www.7-zip.org/) 26.06 for each architecture |
| `deps/winfsp-msil.dll`, `deps/winfsp.msi` | [WinFsp](https://github.com/winfsp/winfsp/releases) 2.2.26323 managed assembly and signed installer |
| `deps/WinFsp-License.txt`, `deps/7-Zip-License.txt` | Matching upstream license files |
| `deps/ndp48.exe` | [Microsoft .NET Framework 4.8 offline runtime](https://go.microsoft.com/fwlink/?linkid=2088631) matching the SHA-256 in `installer/FetchRuntime.c` |

Build both native readers on Debian.

```bash
bash scripts/native.sh x86
bash scripts/native.sh x64
```

Run the following in Windows PowerShell. Skip the last command for an application-only build. Packaging verifies dependency signatures and installer contents, then writes `dist/SHA256SUMS.txt`.

```powershell
.\scripts\icon.ps1
.\scripts\build.ps1
.\scripts\package.ps1
```

### Testing

Install WinFsp and reserve at least two free drive letters. Use synthetic images only. Prepare an empty 64 MiB APFS partition named `Studio` at `tests/fixtures/sample.apfs` and a matching HFS+ fixture at `tests/fixtures/files.hfs`. See [fixture.py](tests/fixture.py) and [Test.cs](tests/Test.cs) for layout and contents. The fixture generator expects a specific blank HFS+ image that is not included.

Run `.\scripts\test.ps1` for x86 and x64 checks covering directory reads, file export, source hashes, tray localization, mounting and unmounting two drives. After packaging the helpers, run `.\tests\Upgrade.ps1` to check shutdown during upgrades.

### Repository layout

| Directory | Contents |
| --- | --- |
| `src/MacPort/` and `src/Reader/` | Windows client, translations and native APFS reader |
| `installer/` | NSIS setup, runtime downloader and upgrade helpers |
| `assets/` and `docs/` | Icons, agreements, license notices and guides |
| `scripts/` and `tests/` | Build scripts and tests |
| `third_party/` | Vendored source and licenses |
| `deps/` and `tests/fixtures/` | Local dependencies and disk images |
| `build/` and `dist/` | Local binaries, test results, installers and checksums |
| `archive/` | Optional local history, unused by the build |

## License

Copyright © 2026 TreeDeep. Starting with version 0.6.2, MacPort's original code and project materials, including the Windows client, MacPortReader, installer and build scripts, are distributed under the [GNU General Public License, version 3 only](LICENSE) (SPDX identifier **GPL-3.0-only**). You may use, modify and redistribute MacPort under that license, including for a fee. MacPort comes without warranty to the extent permitted by law.

[Source and build scripts for 0.6.2](https://github.com/treedeepc/MacPort/tree/v0.6.2) · [Installer notice](docs/EULA.txt)

### Third-party components

Third-party code retains its own license notices. When distributing binaries online, provide equivalent access to the complete corresponding source at no extra charge alongside the download. Include the applicable notices and any changes needed to reproduce your build.

- [apfs-fuse](https://github.com/sgan81/apfs-fuse/tree/66b86bd525e8cb90f9012543be89b1f092b75cf3) is included under its [license](third_party/apfs-fuse/LICENSE) and individual file notices. See [native.sh](scripts/native.sh) for Windows adaptations.
- [WinFsp - Windows File System Proxy](https://github.com/winfsp/winfsp), Copyright (C) Bill Zissimopoulos. [WinFsp 2.2 source](https://github.com/winfsp/winfsp/tree/v2.2) · [GPLv3 and conditional FLOSS exception](docs/licenses/WinFsp-License.txt).
- MacPort uses 7z.dll from [7-Zip](https://www.7-zip.org/), primarily licensed under the [GNU LGPL](docs/licenses/LGPL-2.1.txt) with [additional BSD and unRAR terms](docs/licenses/7-Zip-License.txt). [7-Zip 26.06 source](https://github.com/ip7z/7zip/tree/26.06).
- Microsoft .NET Framework 4.8 is subject to Microsoft's own terms. Lite downloads it if needed. Full includes the offline installer.
