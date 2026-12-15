# Third-party notices

The code of MiSide Access is licensed under the MIT License; see `LICENSE`. That license covers only the mod's own code. The components below keep their own licenses.

## Prism (speech output)

Since version 0.22.0 the mod speaks through Prism, a screen reader and speech engine abstraction library. It ships next to the mod as `UserLibs\prism.dll`, so that a new user does not get silence without an explanation.

- Project: Prism, https://github.com/ethindp/prism
- Version shipped: 0.18.4, the official `prism-windows-x64.zip` release package (file `dynamic/release/bin/prism.dll`, SHA-256 of the archive 623ab4d0efb00d0cd278ed9e6c79c96b60951d285bf2ba8524ce4b718d003520).
- License: Mozilla Public License 2.0, full text in `lib/prism-licenses/prism/mpl-2.0.txt`.
- Prism includes code from other projects under their own licenses (simdutf, Moderncom, dr_libs, `{fmt}`, concurrentqueue, Highway, Djinni, NVGT, wayland-protocols, and the NVDA controller client RPC definitions). The upstream `NOTICE` file and every license text are kept in `lib/prism-licenses`.
- The mod does not modify Prism and calls it through its public C interface. Its source code is available at the address above, as MPL 2.0 requires. You may replace `UserLibs\prism.dll` with your own build of the same major version.

## The model for navigation: BlindLusion

The way you get around the game world in this mod follows BlindLusion.KK, the accessibility mod for Koikatsu Party by ON1XN (https://setzaryix.github.io/arozv/): targets in groups, browsed with Page Up and Page Down, Home to read a target and End to describe it, Shift Home to walk to it, left Alt Home to teleport and G to use it from a distance.

This is credit for the idea and the key layout. MiSide Access contains no code or files from BlindLusion, and its author is not involved in this mod.

## Code derived from other accessibility mods

The speech queue, the announcement history and the layout of the F1 to F4 keys come from PvZ Replanted Accessibility by the same author (MIT). That mod in turn builds on:

- PvZA11y, Copyright (c) 2023 Clark (CG8516), MIT License;
- PvZ-Replanted-A11y, Copyright (c) 2025 Chengyu HAN, MIT License.

## Trademarks

MiSide is a game by AIHASTO. This mod is unofficial, not affiliated with or endorsed by the game's authors. It contains no game code or assets and requires a legal copy of the game.
