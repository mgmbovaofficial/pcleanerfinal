# CleanMyPC Gaming Edition

A small, open-source Windows 10/11 WPF utility written in C#/.NET 8.

## Features
- Live CPU and memory usage overview.
- Detects common Fortnite, Minecraft Java/Bedrock and Roblox process names.
- Optional, reversible `AboveNormal` process priority for detected games.
- Scans the current user's top-level temporary folder and offers deletion of files older than seven days, with confirmation.
- Skips locked or inaccessible files and processes.

## Build
Requirements: Windows 10/11 and the .NET 8 SDK.

```powershell
dotnet restore
dotnet build -c Release
dotnet run
```

## Safety and limitations
This is a lightweight helper, not a magic FPS booster. It does not overclock hardware, change GPU driver settings, edit game files, disable Windows services, terminate background processes, or promise an FPS increase. Process priority can have different effects on different PCs; use Restore after gaming. The temp cleaner only handles top-level files in the current user's temp directory that are older than seven days. Review files before deleting anything important.

## License
MIT — see [LICENSE](LICENSE).
