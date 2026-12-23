# Translating the mod

The mod speaks English and Polish. Any other language can be added as a language pack: a folder with text files. You don't need to program or build anything.

The files contain text from the whole game, so finish the game before you translate them.

## Make a pack

1. Open the folder `UserData\MiSideAccess\lang` in the game folder.
2. Make a folder in it with the code of your language, for example `de` for German.
3. Copy the English files into it. They are in the repository, in `src/MiSideAccess/Localization/en`. Start with `core.txt`, which has the menus, the keys and the most common sentences. You can add the other files later: whatever is missing is spoken in English.
4. Translate the text after the equals sign in each line. Save the files as UTF-8.
5. Add a file named `meta.txt` to the folder.

This is a `meta.txt` for German:

```
name = Deutsch
game = German
plural = de
decimal = ,
```

- `name` is the name of the language.
- `game` is the name of the game's own language folder, from `Data\Languages` in the game folder. The mod uses the pack when the game is in that language. You can give several names, separated by commas.
- `plural` is the rule for plural forms: pl, en, ru, uk, cs, sk, fr, de, es, it or pt. Choose the one that works like your language.
- `decimal` is the decimal separator.

Start the game again to hear the changes. To use a pack no matter which language the game is in, set `Language = "de"` in `UserData\MelonPreferences.cfg`.

## Rules for the text files

- A line is `key = text`. Don't change the key.
- Keep the places in braces, such as `{0}`. The mod puts a name or a number there. You can move them.
- Text with vertical bars holds the forms for different numbers, such as `item|items`. The rules pl, ru, uk, cs and sk need three forms, the others need two.
- Put the text in double quotes if it has to begin or end with a space.
- `\n` is a new line.
- Lines that begin with `#` are comments.

## Share it

Attach the folder as a zip file to an issue in the mod's repository on GitHub. Finished packs kept in the repository live in `src\MiSideAccess\Localization\<code>`; the packaging script copies each folder there that has a `meta.txt` into the release zip, under `UserData\MiSideAccess\lang\<code>`.

## Templates with the Polish text

The mod can also write templates with the original Polish text and the English one above it. Close the game, add the line `LangExportTemplate = true` under `[MiSideAccess]` in `UserData\MelonPreferences.cfg` and start the game. The templates appear in `UserData\MiSideAccess\lang\template`.
