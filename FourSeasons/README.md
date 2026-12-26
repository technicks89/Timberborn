# Four Seasons

A Timberborn mod that adds spring, summer, autumn and winter on their own calendar,
separate from the game's weather cycles. Built against Timberborn 1.1.2.9.

| | Spring | Summer | Autumn | Winter |
|---|---|---|---|---|
| Plant growth | +25% | normal | -25% | -80% |
| River flow | +30% | -10% | normal | -30% |
| Beaver hunger | normal | normal | normal | +25% |
| Beaver thirst | normal | +25% | normal | normal |
| Drought length | -40% | +40% | -20% | -30% |
| Badtide chance | -25% | -25% | +75% | -25% |

- Seasons last 12 days. River flow and the visuals ease in over the first 3 days.
- Plant growth includes trees, crops, bushes, and the regrowth of gathered goods.
- A drought or badtide uses the season it starts in. Badwater sources keep their normal flow.
- Leaves turn in autumn, and snow covers the ground and leaves in winter. Water, buildings
  and paths get no snow, and some crops (such as wheat) keep their color.
- Autumn and winter soften the game's strongly colored light, so sunsets do not turn snow red.
- The mod writes nothing to save files.

## Install

Needs the [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=3284904751) mod.

    ./install.sh

Building needs the .NET SDK (`sudo pacman -S dotnet-sdk`). Set `STEAMAPPS` or `MODS_DIR` if
the game is not in `~/Games/SteamLibrary`.

## Settings

Edit `mod/Configurations/FourSeasonsConfig.blueprint.json`, run `./install.sh` and restart the
game. Numbers are multipliers, so `1.25` means +25%. `SeasonalVisuals: false` turns off
the snow, leaf colors and lighting.

Changing `SeasonLengthInDays` in a running settlement moves it to a different date.

## Multiplayer

The season depends only on the day number, so players cannot disagree about it. Everyone needs
the same version of the mod with the same settings.

## Tests

    dotnet run --project tests/tests.csproj

These cover the calendar, growth timing, leaf detection, snow blending and
estimated snow brightness. To check the rest in
the game, open the developer menu and use "Four Seasons: Skip to next season".
