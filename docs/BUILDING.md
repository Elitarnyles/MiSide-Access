# Building MiSide Access

## What you need

- MiSide, the full game, installed from Steam. The demo is not needed.
- MelonLoader 0.7.2 in the game folder. Start the game once after installing it: on that first start MelonLoader generates the folder `MelonLoader\Il2CppAssemblies`, and the mod is compiled against it.
- .NET SDK 8.

## Build

Run this in the main folder of the repository:

```
dotnet build src\MiSideAccess.Full -c Release
```

The game folder is expected in `C:\Program Files (x86)\Steam\steamapps\common\MiSide`. If yours is elsewhere, pass it:

```
dotnet build src\MiSideAccess.Full -c Release -p:FullGameDir="D:\SteamLibrary\steamapps\common\MiSide"
```

The build copies the mod to the game's `Mods` folder and `prism.dll` to `UserLibs`, so close the game first. To compile without copying anything, add `-p:NoDeploy=true`.

The built file is `src\MiSideAccess.Full\bin\Release\MiSideAccess.dll`.

## Release package

This command needs PowerShell 7. It builds the mod and makes a zip in the folder `dist`, ready to unpack into the game folder:

```
pwsh -NoProfile -File tools\package.ps1
```

It also accepts the game folder: `-GameFolder "D:\SteamLibrary\steamapps\common\MiSide"`.

The zip includes the language packs kept in `src\MiSideAccess\Localization` (except `en`, which is built into the mod).

## Good to know

- The source code and the text files contain the whole story of the game.
- The version number is in two places, `Directory.Build.props` and `src\MiSideAccess\Core.cs`. The build stops when they differ.
- The source files have no comments. The author's working notes are in Polish and are not published.
- The mod's diagnostic log and some diagnostic messages in the code are in Polish.
