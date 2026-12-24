# MiSide Access

MiSide Access is a free mod for the game [MiSide](https://store.steampowered.com/app/2527500) that makes it playable without sight. You play the whole game with a screen reader and a keyboard. You don't need a mouse, a gamepad or sighted help.

This is version 0.22.0, the first public release. Made by Elitarny Les.

- [Download the mod](https://github.com/Elitarnyles/MiSide-Access/releases/latest)
- [How to install it](#installation)
- [The keys you need at the start](#quick-start-the-keys)
- [What to do when you hear nothing](#when-you-hear-nothing)
- [How to report a problem](#reporting-problems)

**Spoiler warning.** This page gives away nothing about the story, but the source code and the mod's text files in this repository contain all of it. If you haven't finished the game, download only the mod's zip file from the releases page.

## What the mod does

The mod covers the whole full game: the language screen you see on the first start, the menus and settings, and the story up to the credits, with the mini-games and the optional things along the way. The author finished the whole game with it, using NVDA, and got all 26 achievements.

The mod:
- reads menus, conversations, goals, hints and text in the game world;
- briefly tells you what can be seen but not heard;
- lists the things, doors and characters near you and walks you to the one you choose;
- explains the mini-games and tells you what changed after each move;
- has autopilots for moments that depend on eyesight or fast reactions.

The mod speaks English and Polish and follows the language of the game. A Simplified Chinese language pack is included in the release package, and the community can add other languages.

It was tested with the full version of MiSide on Steam, the one that calls itself 0.93L. MiSide Demo needs a separate mod file, which is not part of this release.

The mod doesn't change the game's files or your saves, and it doesn't connect to the internet. MelonLoader, the program that loads the mod, contacts its own server each time the game starts.

## Requirements

- 64-bit Windows. The mod was tested on Windows 11.
- MiSide, the full game, on Steam.
- MelonLoader 0.7.2, a free program that loads mods. The next section tells you how to install it.
- A screen reader. The mod was tested with NVDA.
- An internet connection the first time you start the game with MelonLoader, because it downloads some files then.
- A keyboard with Home, End, Page Up and Page Down. On many laptops you press them together with Fn. You don't need a numpad.

Headphones help: some sounds tell you which way to go. Be careful with the volume: the game has sudden loud noises meant to scare you. It also has flashing lights.

## Installation

To install the mod you unpack two zip files into the game folder. Close the game first.

### Step 1: find the game folder

The game is usually here:

```
C:\Program Files (x86)\Steam\steamapps\common\MiSide
```

Press Windows R, paste this path and press Enter. If a folder with the file `MiSideFull.exe` opens, you have found it.

If Windows can't find the folder, ask Steam:

1. Press Windows R, type `steam://gameproperties/2527500` and press Enter. Steam opens the properties of MiSide.
2. Choose "Installed Files", then the "Browse..." button. The game folder opens.
3. Press Alt D, then Control C. The path of the folder is now on the clipboard. Use it in the next steps instead of the one above.

### Step 2: MelonLoader

1. Download [MelonLoader.x64.zip](https://github.com/LavaGang/MelonLoader/releases/download/v0.7.2/MelonLoader.x64.zip). The link leads to the official 0.7.2 release and starts the download right away.
2. Unpack this file into the game folder. Select it in your Downloads folder, press Shift F10 and choose "Extract All". In the edit field, replace the path with the path of the game folder and press Enter.

You can also unpack it with a command. Press Windows R, type `cmd`, press Enter, paste the line below and press Enter again. If no message appears, it worked.

```
C:\Windows\System32\tar.exe -xf "%USERPROFILE%\Downloads\MelonLoader.x64.zip" -C "C:\Program Files (x86)\Steam\steamapps\common\MiSide"
```

The game folder should now have a folder named `MelonLoader` and a file named `version.dll` next to `MiSideFull.exe`. If you see a folder named `MelonLoader.x64` instead, move what is inside it to the game folder.

### Step 3: MiSide Access

1. Open the [mod's releases page on GitHub](https://github.com/Elitarnyles/MiSide-Access/releases/latest) and download `MiSideAccess-0.22.0.zip`. Don't take the files named "Source code": GitHub adds them by itself, they don't work as a mod and they contain the whole story.
2. Unpack it into the game folder in the same way. If Windows asks whether to merge folders or replace files, agree.

Or use a command:

```
C:\Windows\System32\tar.exe -xf "%USERPROFILE%\Downloads\MiSideAccess-0.22.0.zip" -C "C:\Program Files (x86)\Steam\steamapps\common\MiSide"
```

The game folder should now have the files `Mods\MiSideAccess.dll` and `UserLibs\prism.dll`. This guide is in `UserData\MiSideAccess\README.html`.

### Step 4: the first start

1. Start your screen reader, then Steam.
2. Start the game from Steam, or press Windows R and enter `steam://rungameid/2527500`.
3. Wait. The first time, MelonLoader has to prepare its files and the mod is silent. This took about half a minute on the author's computer; with a slower computer or connection it can take a few minutes. A MelonLoader text window opens, and your screen reader may read lines from it. Don't close it.

Then you will hear:

- "MiSide Access ready, version 0.22.0, for the full game."
- "F5: the keys that work in the current place."
- "AIHASTO. Space skips it." This is the logo of the game's developer.

To check that everything works, press F11. The mod should say "Self-test: all good." If the mod speaks but doesn't react to keys, press Alt Tab to go to the game window.

From the second start on, the first sentence comes after about ten seconds.

## Starting to play: language, voices and name

The first time you start the game, a screen where you choose the language and the voices appears after the logo:

- up and down arrows move through the list;
- left and right arrows move between the languages, the voices and the Continue button;
- a letter jumps to a language that starts with it;
- Enter selects.

English is selected at first.

The mod follows the language of the game. It speaks Polish when the game is in Polish and English in every other case, unless you have a community language pack. Until you choose a language for the first time, the mod speaks Polish on Polish Windows and English on any other. If you change the language in the game, the mod switches too.

If you turn on voice acting in the same language as the text, the mod says only who is speaking, so it doesn't talk over the actors. When the voices are in a different language from the text, the mod reads the whole lines.

If you already have a save, New Game replaces it, so the mod asks you to press Enter a second time.

Early in the story the game asks for your name. The field already has the name from your Steam profile. You can delete it with Backspace and type something else, using the letters A to Z. A nickname is best, because the name also ends up in the files you attach to problem reports.

## Quick start: the keys

The key to remember is F5. It tells you which keys work in the place you are in. Press it twice quickly for the other keys, and three times quickly for the keys that work everywhere.

### Everywhere

- F5: key help.
- F1: where you are and what is near.
- F2: what is selected or in front of you.
- F3: the whole screen. While you are walking, what you carry.
- F4: the goal of the game. In the menu, your progress and save.
- Right Control: silences the screen reader. Don't use left Control for this, because it makes your character crouch.
- Left and right bracket: earlier and later sentences of the mod, in case you missed one.
- Left Alt M: turns the mod's speech off and on.

### Menus and the in-game phone

- Up and down arrows: another item.
- Left and right arrows: change a value in the settings.
- Enter: select.
- Backspace: previous screen.
- Space or E: next line of a phone conversation.

### Walking

Targets are the things, furniture, doors and characters near you. Three keys are usually enough: press Page Down until you hear the target you want, Shift Home to walk to it, and Enter to use it.

The mod gives directions as on a clock face: 12 o'clock is straight ahead, 3 is to your right, 6 is behind you and 9 is to your left.

- Page Down and Page Up: next and previous target near you. With Shift: another group of targets, such as doors or characters.
- Shift Home: walk to the selected target.
- Enter: use the target.
- Shift Enter: go through the selected door.
- Home: read the target again. End: describe it.
- G: use the target from a distance, when Enter is not enough.
- Comma and period: turn left and right. Slash: turn around.
- B: which room or place you are in.
- Arrows or W, A, S and D: walk on your own.
- E: a key of the game itself. The mod tells you when the game asks for it.
- Escape: pause.

### Choosing an answer in a conversation

- Page Down and Page Up: next and previous answer.
- Enter: choose it.

### Autopilot keys

- Shift Home: starts or stops the autopilot in places that have one.
- Shift Enter, pressed twice: hands a puzzle over to the autopilot.

## Autopilots

Some parts of the game need eyesight, fast mouse movements or quick reactions. The mod has autopilots for them: they lead your character, aim or play for you. The mod usually tells you when an autopilot takes over.

The autopilots for parts you have to get through to continue the story are on from the start: sneaking, escapes, running past obstacles, aiming and the like. Shift Home stops any of them, and starts it again. It's best to play these parts with the autopilot. You can play them yourself, but that has been tested much less.

In the mini-games the autopilots are off at first, so that you can play them yourself. These are the penguin game, the fight on the TV, the snake game, the race, the shooter on the arcade machine, the handheld console and the arcade game on the computer. Shift Home starts the autopilot there.

Puzzles without a time limit, the button game and the rhythm game have an autopilot on demand: press Shift Enter twice.

Some mini-games and puzzles give Steam achievements. The game also awards them when the autopilot wins, and they can't be taken back. If you want to earn them yourself, don't turn on the autopilot there.

The autopilots were tested at about 60 frames per second and below. If an autopilot often loses on a fast computer, turn on vertical sync in the game's settings.

## Settings

The mod's settings are in a text file. It is created the first time you start the game with the mod:

```
C:\Program Files (x86)\Steam\steamapps\common\MiSide\UserData\MelonPreferences.cfg
```

Close the game first, because while it runs it can save this file again and undo your changes. Then press Windows R and paste:

```
notepad "C:\Program Files (x86)\Steam\steamapps\common\MiSide\UserData\MelonPreferences.cfg"
```

The mod's settings begin at the line `[MiSideAccess]`. There is a short description above each one. The values `true` and `false` mean on and off.

These are worth a look at the start:

- `SpeechCharsPerSecond`: how fast your screen reader speaks, in characters per second. The default is 18. Raise it if the mod repeats sentences you have already heard. Lower it if sentences get lost.
- `AllowSapi`: `true` lets the mod use a Windows voice when no screen reader is running.
- `VoiceLineMode`: `"read"` makes the mod read whole lines even when an actor speaks them.
- `SpeakHints`: `false` turns off the hints about keys once you know them.
- `SoundVolume`: the volume of the mod's own sounds, from 0 to 100. In the game, left Alt with minus or equals changes it.
- `CollectiblesOnList`: `true` helps you collect everything on a second playthrough. It gives away where hidden things are, so leave it at `false` the first time.
- `Language`: `"auto"` is the language of the game, `"en"` and `"pl"` are always English or Polish.
- `PenguinsAutoPlay`, `FightAutoPlay`, `SnakeAutoPlay`, `RaceAutoPlay`, `ArcadeShooterAutoPlay`, `TetrisAutoPlay` (the handheld console) and `QuadLinerAutoPlay` (the arcade game on the computer): `true` makes the autopilot play that mini-game from the start.

You can change the mod's keys in the same file. Their settings begin with `Key`.

## Speech and screen readers

The mod speaks through the Prism library, which supports NVDA, JAWS and several other screen readers, and Narrator through Windows accessibility events. It was tested only with NVDA. If you play with another screen reader, please report how it works.

You can also start the screen reader after the game: the mod finds it by itself. If none is running when the game starts, the mod says so once with a Windows voice and then stays silent until you start one or turn on `AllowSapi`.

## When you hear nothing

Check these things in order:

1. Is this the first start after installing the mod or updating the game? Wait a few minutes.
2. Is your screen reader running?
3. Is the game window in front? The MelonLoader window can take the keyboard when the game starts. Press Alt Tab to switch to the game. If this happens often, change `hide_console` to `true` in the file `UserData\Loader.cfg` in the game folder.
4. Is the mod's speech on? Press left Alt M. If you hear "Mod speech off", press it again. The mod remembers this setting the next time you start the game.
5. Does MelonLoader work? The game folder should have a file `MelonLoader\Latest.log` with today's date. If it doesn't, the MelonLoader files are in the wrong place: `version.dll` has to be next to `MiSideFull.exe`.
6. Are the files `Mods\MiSideAccess.dll` and `UserLibs\prism.dll` there? If one is missing, unpack the mod's zip again.
7. Does MelonLoader say that .NET is missing? It needs the .NET 6 Desktop Runtime, and its authors say it installs it by itself. If that fails, get the x64 version from https://dotnet.microsoft.com/download/dotnet/6.0

If nothing helped, report the problem and attach `MelonLoader\Latest.log`.

## Updates

Install a new version of the mod the same way as the first one: close the game and unpack the new zip into the game folder, replacing the files. Your settings stay.

After a game update, the first start takes longer again, because MelonLoader prepares its files anew. If the game's version is different from the one the mod was tested with, the mod tells you when the game starts. Parts of the mod may then be silent or work incorrectly, so check whether a newer version of the mod is available.

## Uninstalling

To remove only the mod, close the game and delete these from its folder:

- the file `Mods\MiSideAccess.dll`;
- the file `UserLibs\prism.dll`;
- the folder `UserData\MiSideAccess`.

To remove MelonLoader too, delete the file `version.dll` and the folder `MelonLoader`. If you have no other mods for this game, you can also delete the folders `Mods`, `Plugins`, `UserData` and `UserLibs`.

Your saved games are stored elsewhere and are not affected.

## Reporting problems

Report problems on the [mod's issues page on GitHub](https://github.com/Elitarnyles/MiSide-Access/issues/new/choose), in English or Polish. You need a free GitHub account for this. The form tells you what to write. These things help the most:

- where you were in the game, the last key you pressed and what you heard;
- the sentence you hear after F11, which is the result of the self-test;
- a file with the state of the game. Press F10 in that place before you leave it, and the mod saves the file in the folder `UserData\MiSideAccess\dumps`;
- the newest file from the folder `UserData\MiSideAccess\logs`.

Both folders are in the game folder.

Reports are public. These files contain text from the game, and they may contain your name in the game. So please:

- attach them as files instead of pasting what is in them;
- keep the story out of the title of your report; a chapter number is enough;
- if you don't want to show that name, remove it from the files first. In Notepad, Control H does that.

## Other languages

You can translate the mod without programming, because its texts are in plain text files. The page [Translating the mod](docs/TRANSLATING.md) in the repository explains how to make a language pack. The templates contain text from the whole game, so finish it first.

Finished packs kept in `src\MiSideAccess\Localization\<code>` are copied into the release zip under `UserData\MiSideAccess\lang\<code>`. The Simplified Chinese pack is in `src\MiSideAccess\Localization\zh`.

## Building from source

You don't need this to play. If you want to build the mod yourself, see the page [Building](docs/BUILDING.md) in the repository. The source code gives away the whole story of the game.

## Credits and licenses

The mod was made by Elitarny Les. Its code is under the MIT License; the text is in the file [LICENSE](LICENSE).

The mod relies on the work of others:

- [BlindLusion by ON1XN](https://setzaryix.github.io/arozv/), an accessibility mod for Koikatsu Party. It was the model for getting around the game world in this mod: the list of targets near you and its groups, walking to a target, using it from a distance, and the keys for all that. It showed that a game like this can be comfortable to play without sight;
- Prism, the speech library, under the Mozilla Public License 2.0;
- MelonLoader, the program that loads the mod, installed separately;
- accessibility mods for Plants vs. Zombies, where the speech queue and the layout of the F1 to F4 keys come from.

Details are in [THIRD-PARTY-NOTICES](THIRD-PARTY-NOTICES.md).

MiSide is a game by AIHASTO. This mod is unofficial and not affiliated with the game's developer.
