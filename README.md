# NecessaryFixes

![NecessaryFixes](media/thumbnail.jpg)

Fixes for bugs in the game itself.

- Sleeping keeps vents, pipes and tanks running, so the room does not run out of air
- A signal that is infinite (NaN) or not a number becomes 0, and can not break rotors or stop a world from loading
- A huge signal can not make pumps, valves or warp drives run thousands of times too fast
- Pipe networks never hold more than they can, and never mix two fluids
- Reduced chances for ships and players to end up inside the ground

Each fix can be switched off in the settings file.

Every player needs this mod, and so does the server.

## Install

The easy way is [Stellar Mod Manager](https://github.com/jollyname/StellarModManager). By hand: install [MelonLoader](https://melonwiki.xyz/) for StellarDrive, then put `NecessaryFixes.dll` from the [releases](https://github.com/3ndl3ssSkys/StellarDrive-NecessaryFixes/releases) into the game's `Mods` folder.

Tested on StellarDrive Demo 0.8.3.

## Build it yourself

You need the [.NET SDK](https://dotnet.microsoft.com/download) (8 or newer) and the game with MelonLoader in it. The project uses the game's own DLLs from your copy, so none are included here.

1. Copy `GameDir.props.example` to `GameDir.props` and put your StellarDrive Demo folder in it.
2. Run `dotnet build -c Release`.

The DLL ends up in `bin/Release`.

## Licence

MIT, see [LICENSE](LICENSE).
