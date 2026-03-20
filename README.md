# BlippoAccess

An accessibility mod for [Blippo+](https://store.steampowered.com/app/3323850/Blippo/) that adds screen reader support via [Tolk](https://github.com/ndarilek/tolk).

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
- F12: Toggle debug mode

## Building from Source

Requires .NET SDK 6.0+.

```
dotnet build BlippoAccess.csproj
```

The built DLL is automatically copied to the Blippo+ Mods folder.

## License

See [LICENSE](LICENSE) for details.
