# BlippoAccess

An accessibility mod for [Blippo+](https://store.steampowered.com/app/3323850/Blippo/) that adds screen reader support via [Tolk](https://github.com/ndarilek/tolk).

## Features

- Screen change announcements
- Menu navigation and button reading
- Program Guide channel and episode info
- Channel change announcements on the broadcast screen
- New message arrival alerts
- Message reading with line-by-line support
- Femtofax message reading
- Video caption reading
- Packette Load step announcements
- Signal Loss modal announcements
- Tooltip reading
- Broadcast elapsed time (F6)
- Credits section reading with auto-scroll tracking
- Tuner Calibration slider reading
- Announcement history (F3/F4)
- Where am I (F2)

## Requirements

- Blippo+ (Steam, v1.0.3+)
- [MelonLoader](https://github.com/LavaGang/MelonLoader) v0.7.x
- A screen reader (NVDA, JAWS, etc.)

## Installation

1. Install MelonLoader for Blippo+
2. Download the latest release from the [Releases](../../releases) page
3. Copy `BlippoAccess.dll` to the `Mods` folder in your Blippo+ game directory
4. Copy `Tolk.dll` and `nvdaControllerClient64.dll` to the Blippo+ game directory (next to `Blippo+.exe`)
5. Launch the game

## Key Bindings

- F1: Help
- F2: Where am I (current screen)
- F3: History back
- F4: History forward
- F5: Repeat last announcement
- F6: Elapsed time (broadcast) / Read credits section (credits)
- Ctrl+Up: Previous line
- Ctrl+Down: Next line
- F12: Toggle debug mode

## Building from Source

Requires .NET SDK 6.0+.

```
dotnet build BlippoAccess.csproj
```

The built DLL is automatically copied to the Blippo+ Mods folder.

## Acknowledgments

Several polish ideas in this release (speech deduplication window, menu title/button
consolidation, reactive broadcast and new-message handlers) were inspired by
[VIPPotato/BlippoAccess](https://github.com/VIPPotato/BlippoAccess), a parallel
accessibility mod for Blippo+. Thanks to VIPPotato for graciously allowing the reuse.

## License

See [LICENSE](LICENSE) for details.
