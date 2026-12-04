# STORY OF SEASONS: Grand Bazaar Save Sync

**Grand Bazaar Save Sync** transfers game saves between **Nintendo Switch and Windows PC** over USB using **DBI's MTP responder**. It gives you a manual cross-save workflow. Compare save slots, choose which ones to transfer, and verify the copied files. The tool backs up both sides before writing.

[Download for Windows](../../releases/latest) · [简体中文](#简体中文) · [日本語](#日本語) · [Build from source](#build-from-source)

## Requirements

| Platform | Requirement |
| --- | --- |
| Windows PC | 64-bit Windows with the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) and a PC installation of **STORY OF SEASONS: Grand Bazaar** |
| Nintendo Switch | A Switch that can run [DBI](https://github.com/rashevskyv/dbi#run-mtp-responder), a USB data cable, and a user with a save for the game. PC-to-Switch transfers require writable DBI save storage. |
| Game | Use compatible game versions on both platforms. DLC availability can affect the items and mail shown after loading a save. |

## Transfer saves

1. Download `GrandBazaarSync.zip` from [Releases](../../releases/latest). Extract the ZIP and run `GrandBazaarSync.exe` from the extracted folder. **Language** switches the UI between English, 简体中文, and 日本語.
2. Close the game on both devices. Connect the Switch to the PC and start **Run MTP responder** in DBI.
3. Select **Detect USB**. Choose the intended PC and Switch profiles if more than one appears. If a PC save folder needs to be selected manually, choose the folder containing the `SaveData*.sav` files.
4. Select **Switch → PC** or **PC → Switch**, then **Compare saves**. The table shows which slots match and which can be added or replaced. Select the slots you want to transfer.
5. Select **Sync selected** and confirm the source, destination, and slots. If Windows prompts about duplicate files during a Switch write, choose **Copy and Replace**. Keep the cable connected until the app reports verification.

### What gets transferred

| Save component | Switch | PC |
| --- | --- | --- |
| Progress | `DataN` | `SaveDataN.sav` |
| Slot metadata | `SlotSystemN` | `SaveSlotSystemN.sav` |

The app compares both files with SHA-256. A source slot needs both files to be eligible. Slot 0 is the autosave. **Choose local copy** lets you compare or transfer against a DBI export folder on disk. System data is included in backups so each platform can keep managing its own settings.

## Backups and recovery

Select **Open backups** to find each sync under `%LOCALAPPDATA%\GrandBazaarSync\Backups`. Each batch contains the pre-sync `PC` and `Switch` copies and a `sync.json` log.

- **To recover a PC slot**, close the game and restore its matching `SaveDataN.sav` and `SaveSlotSystemN.sav` from the batch's `PC` folder to the same PC profile.
- **To recover a Switch slot**, close the game and copy its matching `DataN` and `SlotSystemN` from the batch's `Switch` folder into the same game and user folder under DBI's **7: Saves** storage.
- **If a USB write is interrupted**, finish or close any Windows copy dialog, reconnect, and compare again. Check `sync.json` to identify the affected slots. If either side's pre-sync state is needed, use the matching batch.

### Troubleshooting

| What you see | What to check |
| --- | --- |
| **Switch not found** | Confirm **Run MTP responder** is active, use a USB data cable, and look for the Switch in Windows File Explorer. |
| **DBI is not showing 7: Saves** | Check that DBI exposes the **7: Saves** storage over MTP. |
| **PC save folder is missing** | Create an in-game PC save, then try again or select the profile directory under `%APPDATA%\STORY OF SEASONS Grand Bazaar`. |
| **A slot is incomplete** | Check that the source has both files listed above. |
| **Write or verification failed** | Check writable save access in DBI and accept the Windows overwrite prompt when replacing the selected slots. Compare the slots again after the transfer ends. |

## Build from source

Use the [.NET 10 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) on Windows.

```powershell
dotnet build .\Source\GrandBazaarSync.csproj -c Release
```

The app is written in C# with Windows Forms. It uses [MediaDevices 2.0.0](https://www.nuget.org/packages/MediaDevices/2.0.0) to access Windows Portable Devices. See [MediaDevices-LICENSE.txt](MediaDevices-LICENSE.txt) for the dependency's license. This is a community tool for the game.

## 简体中文

**《牧场物语 来吧！风之繁华集市》Switch 与电脑存档互传工具。** 支持 Switch → PC 和 PC → Switch，使用 DBI 的 USB MTP，按槽位比对存档，写入前备份，写入后验证。

从 [Releases](../../releases/latest) 下载并完整解压 `GrandBazaarSync.zip`，运行 `GrandBazaarSync.exe`。右上角选择 **简体中文**。退出两端游戏，在 Switch 上启动 DBI 的 **Run MTP responder**，然后依次选择 **检测 USB**、同步方向、**比较存档** 和 **同步所选**。

## 日本語

**『牧場物語 Let's！風のグランドバザール』の Nintendo Switch・PC 間セーブデータ転送ツールです。** DBI の USB MTP を使い、スロットごとの比較と双方向転送、書き込み前のバックアップ、書き込み後の検証ができます。

[Releases](../../releases/latest) から `GrandBazaarSync.zip` をダウンロードし、展開したフォルダー内の `GrandBazaarSync.exe` を起動してください。右上で **日本語** に切り替えられます。両方のゲームを終了し、Switch の DBI で **Run MTP responder** を起動したら、**USB を検出**、同期方向、**セーブを比較**、**選択したスロットを同期** の順に操作します。
