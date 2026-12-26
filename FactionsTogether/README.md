# Factions Together

A Timberborn mod that lets you keep every faction mod enabled at the same time. You still play one
faction per settlement, but you no longer have to switch mods off to do it.

## Why faction mods clash

Timberborn itself can hold any number of factions. The trouble is that every enabled mod's files are
loaded into every settlement, whichever faction it plays:

- Whitepaws replaces the shared tutorial files with versions that name its own buildings. Any other
  faction then stops with `Building not found: Flag_Lumberjack.Whitepaws`.
- Several mods define the same good, need or menu group (grapes, coal, clay, dams). The game blends
  them, and whichever mod loads last wins.

## What this mod does

Just before a settlement loads, it checks which faction the settlement plays and hides the files of the
faction mods it does not use, along with add-ons made only for those. The result is the same as if you
had disabled them. Everything comes back in the main menu.

No files on disk are changed and nothing is written into your saves. The other factions can still be
unlocked while you play.

It works with any faction mod, not a fixed list, and needs no setup.

## Install

```
./install.sh
```

Then enable **Factions Together** and **Harmony** in the game's mod list. The game's log
(`Player.log`) says what was set aside, on lines starting with `[Factions Together]`.

## Settings

`settings.json` in the installed mod folder. Mods are listed by the `Id` in their `manifest.json`.

| Setting | Meaning |
| --- | --- |
| `NeverSetAside` | Mods that always stay loaded. |
| `DoNothingWhenEnabled` | Mods that mix factions on purpose, such as Faction Mixer and OmniFaction. They need every faction present, so this mod steps back when one is enabled. |

## Limits

- It does not put several factions in one settlement. OmniFaction does that.
- Each faction mod still needs the other mods it lists as required.
- A hidden mod's code still runs. Emberpelts, Leaf Coats and Whitepaws have no code of their own, but the
  script packs they rely on do, and those stay loaded.
- The map editor has no faction, so nothing is hidden there.
- In co-op, everyone needs this mod and the same mod list.

## Tests

```
dotnet run --project tests
dotnet run --project tests -- <mod folder> <mod folder> ...
```

The second form also checks that the given faction mods stop affecting each other. Point it at the
folders that hold each mod's `manifest.json`.
