[日本語](README.md) | **English**

# DiskPort

DiskPort is a Windows tool for working with MSX and NEC PC-98 floppy disks using a USB floppy drive.
Format disks, write disk images and back up your floppies with a click or a drag and drop. No DOS commands needed.

![DiskPort](docs/screenshot.png)

> **Note:** The app's interface is currently in Japanese only. See [What the Japanese labels mean](#what-the-japanese-labels-mean) below.

## Features

| Feature | How | Details |
|---|---|---|
| Format | Click one of the two disks | **MSX 2DD 720KB** / **PC-98 2HD 1.23MB** |
| Write an image | Drag an image file onto the window (or click the drive) | DSK / IMG / HDM / XDF / FDI / D88 and more |
| Back up a disk | Click the button at the bottom | Saves the inserted disk as DSK / HDM / IMG |

- After formatting, every track is read back to check that it is readable. After writing an image, every track is read back and compared with the image. Results are shown per track in green or red.
- When backing up, unreadable tracks are retried sector by sector. Sectors that still cannot be read are filled with zeros, and you are told how many there were.
- When a job finishes, the drive **stays locked until you eject the disk**, so Windows cannot add a `System Volume Information` folder to it.

### Supported image formats

| Format | Written as |
|---|---|
| DSK (720KB) | MSX 2DD |
| DSK (360KB) | MSX 1DD, single-sided |
| HDM / XDF / TFD etc. (1.23MB) | PC-98 2HD |
| FDI | PC-98 2HD and others (detected from the header) |
| D88 | 2DD 720KB / 2HD 1.23MB / 2HD 1.44MB |

D88 images with non-standard sectors, such as copy-protected disks, are rejected because an ordinary floppy drive cannot reproduce them.

## Requirements

- Windows 10 / 11 (64-bit)
- A 3.5-inch USB floppy drive
  - The PC-98 1.23MB format needs a **3-mode** drive (one that also supports 360 rpm, 1024 bytes/sector). Many USB floppy drives sold outside Japan are not 3-mode, so check before you buy.
  - Tested with: TEAC FD-05PUB (standard Windows driver)
- Tested on real machines: formatted disks were read on a Sony HB-F1XV (MSX2+) and a NEC PC-9821As

## Getting started

1. Download `DiskPort.exe` from [Releases](../../releases). You do not need to install .NET.
2. Connect your USB floppy drive and run `DiskPort.exe`.
3. DiskPort writes to the disk directly, so it may ask to restart as administrator.

**Formatting a disk or writing an image erases everything on that disk.**

### What the Japanese labels mean

| On screen | Meaning |
|---|---|
| ドライブ | Drive |
| MSX 用 | Format for MSX (2DD 720KB) |
| PC-98 用 | Format for PC-98 (2HD 1.23MB) |
| FD の中身をファイルに吸い出す(バックアップ) | Save this disk to an image file (backup) |
| ここにドロップして書き込み | Drop here to write to the disk |
| よろしいですか? | Are you sure? (shown before the disk is erased) |
| 完了 | Done |
| 注意 | Warning (some tracks or sectors failed) |
| 失敗 | Failed |
| ディスクを取り出してください | Please eject the disk |
| 取り出さずに終わる | Finish without ejecting |
| 管理者として起動し直しますか? | Restart as administrator? |

### Tips

- Before backing up a valuable disk, slide its tab to the **write-protected** position so that Windows cannot write to it.
- To stop Windows from adding `System Volume Information` when you insert the disk again later, turn off indexing of removable drives. This applies to all removable drives, including USB sticks. Run in PowerShell as administrator:

  ```powershell
  $key = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Windows Search'
  if (-not (Test-Path $key)) { New-Item -Path $key -Force | Out-Null }
  New-ItemProperty -Path $key -Name DisableRemovableDriveIndexing -PropertyType DWord -Value 1 -Force
  ```

## Format details

| | MSX 2DD | PC-98 2HD |
|---|---|---|
| Layout | 80 tracks × 2 sides × 9 sectors × 512 bytes | 77 tracks × 2 sides × 8 sectors × 1024 bytes |
| Media ID | F9 | FE |
| Free space | 713KB | 1,221KB |
| Boot sector | Returns immediately, so the MSX starts Disk BASIC | Shows "Not a system disk" and stops |

## Building

Requires the .NET 8 SDK.

```powershell
dotnet build DiskPort.csproj
```

Single-file release build:

```powershell
dotnet publish DiskPort.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish
```

The icon is drawn by `tools/IconGen`.

## License

[MIT](LICENSE)
