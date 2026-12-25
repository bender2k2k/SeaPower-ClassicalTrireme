# Classical Trireme for Sea Power

The Galleys plugin (`GalleyOars.dll`) of the Classical Trireme mod: oars, crew, rig, helmsman and test of nerve. The ship itself (model, textures, sounds, mission) is distributed with the Workshop item and is not part of this repository.

- **Steam Workshop:** https://steamcommunity.com/sharedfiles/filedetails/?id=3841038656
- **Version:** 1.2.0 (Galleys plugin)
- **Requires:** Anchor Chain, Ramming & Collisions, Boarding Parties, Sailing
- **Manual:** [docs/MANUAL.md](docs/MANUAL.md)

This repository holds the source code of `GalleyOars.dll`. To play, subscribe on the Workshop: you do not need anything from here.

## Building

You need the .NET SDK 8 (see `global.json`), Sea Power with BepInEx 5, and Anchor Chain from the Workshop.

```
dotnet build src/GalleyOars/GalleyOars.csproj -c Release
```

If the game is not in the default Steam folder:

```
dotnet build src/GalleyOars/GalleyOars.csproj -c Release /p:GameDir="D:\SteamLibrary\steamapps\common\Sea Power"
```

The result is in `src/<project>/bin/Release/netstandard2.1/`. The build is deterministic: the same source, the same game and Anchor Chain versions and the same SDK give the same file. No game, BepInEx or Anchor Chain files are included here; they are read from your own installation.

## Published builds

The DLL on the Workshop is the one this source gives. Its SHA-256:

| Version | File | SHA-256 |
|---|---|---|
| 1.2.0 | `GalleyOars.dll` | `8ad5b28b6e50b57cbfb9ca57b238e02bb425135d9b98c5ee37032bb05c102180` |
| 1.1.3 | `GalleyOars.dll` | `888900f2374c95846ae7f7876b971233f5cc6df3f54520da741f338b3f8c94e5` |

## License

[MIT](LICENSE). Sea Power is by Triassic Games and published by MicroProse; this is an unofficial mod.
