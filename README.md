# Classical Trireme for Sea Power

The Galleys plugin (`GalleyOars.dll`) of the Classical Trireme mod: oars, crew, rig, helmsman and test of nerve. The ship itself (model, textures, sounds, mission) is distributed with the Workshop item and is not part of this repository.

- **Steam Workshop:** https://steamcommunity.com/sharedfiles/filedetails/?id=3841038656
- **Version:** 1.1.3 (Galleys plugin)
- **Requires:** Anchor Chain, Ramming & Collisions, Boarding Parties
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

## License

[MIT](LICENSE). Sea Power is by Triassic Games and published by MicroProse; this is an unofficial mod.
