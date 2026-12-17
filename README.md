# Simple Photo Importer

A Windows 11 importer for Android phones, modelled on the classic **Import Pictures and Videos** wizard.
Plug in the phone and AutoPlay offers **Import photos and videos (Simple Photo Importer)**. Pick it
(or make it the default) and the importer pops up:

1. **N new photos and videos were found**: *Review, organize, and group items to import* or *Import all new items now* (with an optional name).
2. **Review**: items grouped by time gap, with an *Adjust groups* slider (30 minutes … 30 days, or one group). Each group has a name box, a checkbox and *View all N items*; individual items can be deselected.
3. **Importing item X of Y**, with an *Erase after importing* checkbox.
4. The imported folder opens in File Explorer. If anything failed, a summary lists each problem.

**More options** covers destination folders (photos and videos separately), folder naming
(*Date imported/Date taken/Date taken range + Name*, *Name + Date taken*, *Name*, *None*), file naming,
*Import only new items*, *Erase from device after importing* and *Open File Explorer after importing*.

## Using it

- Windows 10 1809 or later (built for Windows 11). x64 and ARM64 installers.
- On the phone: unlock it, tap the **USB** notification and choose **File transfer** (or **PTP**).
  Locked phones and phones in "charging only" mode don't share any storage.
- To skip the AutoPlay prompt: **Settings → Bluetooth & devices → AutoPlay**, then set your phone to
  *Import photos and videos (Simple Photo Importer)*. The installer offers to open that page, and so does *More options*.
- The importer scans `DCIM`, `Pictures` and `Movies` on every storage of the phone, skipping hidden folders such as `.thumbnails` and `.trashed-*`.
- "Import only new items" is tracked per phone in `%LOCALAPPDATA%\SimplePhotoImporter\history`, so
  photos stay "already imported" even after you move or delete them on the PC. Settings are in `settings.json` in the same folder.

## Troubleshooting

Problems are logged to `%LOCALAPPDATA%\SimplePhotoImporter\logs\importer.log`. That covers startup, the devices found,
the AutoPlay hand-off, scan and import results, and every error. If something goes wrong, the app shows the
error with *Try again* instead of closing.

## Building

On Windows, with the .NET 10 SDK and Inno Setup 6 (`winget install JRSoftware.InnoSetup`):

```powershell
./build.ps1                 # tests, self-contained publish, artifacts/installer/SimplePhotoImporter-Setup-1.0.0-x64.exe
./build.ps1 -Arch arm64
```

`.github/workflows/build.yml` does the same for both architectures on every push and uploads the installers.
Core tests also run on Linux/macOS: `dotnet test tests/PhotoImporter.Core.Tests`.

## How it fits together

```mermaid
sequenceDiagram
    participant W as Windows AutoPlay
    participant C as PhotoImporter.exe -Embedding (COM server)
    participant U as PhotoImporter.exe --device id (UI)
    participant P as Phone (MTP)
    W->>C: CoCreateInstance(CLSID) then IHWEventHandler.HandleEvent(deviceId)
    C->>U: start with --device deviceId, then exit
    U->>P: WPD: scan DCIM / Pictures / Movies
    U->>P: download, then optionally delete
```

Phones are *non-volume* (WPD/MTP) devices. AutoPlay only hands those to a COM class implementing
`IHWEventHandler`; a plain command-line verb does not work for them. The installer registers:

| Key (HKLM) | Purpose |
| --- | --- |
| `Software\Classes\CLSID\{04156DFA-…}\LocalServer32` | `PhotoImporter.exe`, started by COM with `-Embedding` |
| `Software\Classes\SimplePhotoImporter.AutoPlay\CLSID` | ProgID that the handler points to |
| `…\AutoplayHandlers\Handlers\SimplePhotoImporterImportOnArrival` | Action, provider, icon and ProgID shown in AutoPlay |
| `…\AutoplayHandlers\EventHandlers\WPD\Source\{WPD_CONTENT_TYPE_IMAGE / _VIDEO}` | Offers the handler for devices that hold pictures or videos |

| Project | Contents |
| --- | --- |
| `src/PhotoImporter.Core` | Platform-neutral logic: capture-date detection (EXIF-free, from MTP dates and Android file names), time-gap grouping, folder/file naming, import history, and the copy → verify → erase runner. Never overwrites files, never leaves partial files, erases only verified copies. |
| `src/PhotoImporter.Wpd` | Phone access through [MediaDevices](https://github.com/Bassman2/MediaDevices) (WPD/MTP). |
| `src/PhotoImporter.AutoPlay` | The `IHWEventHandler` out-of-process COM server (source-generated COM interop). |
| `src/PhotoImporter.App` | WinUI 3 (Windows App SDK 2.7, unpackaged, self-contained) UI. Its `Main` also hosts the COM server. |
| `installer/PhotoImporter.iss` | Inno Setup script: files, Start menu entry, COM and AutoPlay registration. All of it is removed on uninstall. |

## Common issues

If Powershell refuses to let you build due to script access errors, can temporarily enable scripts like so:

```
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
```

If Inno Setup is not found, consider appending it to the PATH variable like so:

```
$innoDir = "$env:LOCALAPPDATA\Programs\Inno Setup 6"
$currentPath = [Environment]::GetEnvironmentVariable("Path", "User")
if ($currentPath -notlike "*$innoDir*") {
  [Environment]::SetEnvironmentVariable("Path", "$currentPath;$innoDir", "User")
}
$env:Path += ";$innoDir"
```

