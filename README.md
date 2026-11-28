# Large Watering Can

A watering can that holds 1,000 charges of water instead of 100, and fills and pours four times as fast. You craft it at
the Blacksmith, next to the game's own Watering Can.

A mod for [Kiln](https://frostdev.io/kiln), the mod framework and launcher for Enshrouded.

## What it does
- **Large Watering Can**: holds 1,000 charges. The game's Watering Can holds 100.
- It fills and pours four times as fast as the game's can. The game uses one rate for both, so filling faster also
  means watering faster. From empty, it should fill at a lake in about 25 seconds; the game's can takes about 10. Both
  times come from the game's data and haven't been timed in game yet.
- Recipe at the **Blacksmith**: 10 Metal Scraps, 6 Charcoal, 2 Coal Powder. The game's can costs 6 Metal Scraps,
  4 Charcoal and 1 Coal Powder.
- The game's own Watering Can, Water Pouch and Portable Water Pump stay as they are, unless the server turns on
  `gameContainersToo`, which makes them fill faster too.
- **`/watercan fill`** fills every Large Watering Can you carry, once.
- **Auto-refill:** `/watercan refill on` keeps your cans full while you pour (they refill as fast as they empty), until
  you turn it off with `/watercan refill off` or leave. `/watercan refill` says whether it is on. A server can turn it on
  for everyone who joins (`autoRefill`).
- With `gameContainersToo` on, both commands also fill the game's Watering Can, Water Pouch and Portable Water Pump.
- The commands are for admins unless the server sets `commandsForEveryone`.

### Why not 1,000,000?
The game sends each player a can's water as one 16-bit number, in units of 1/64 of a charge. That number stops at
65,535, which is 1,023 charges. A bigger can works on the server, but your game would show it full until it was down to
1,023. So 1,023 is the most a can can hold and still show the right amount.

There is also the time it takes. A can of 1,000,000 charges would need more than a day of holding the button at a lake to fill.

## Requirements
- **Kiln 0.2.0-dev.14 or later**, on the server and in every player's game. An older Kiln refuses this version of the
  mod; its log says it "needs a newer Kiln runtime". (1.0.0 runs on 0.2.0-dev.12 without the commands.)
- Joining players need Kiln, but not this mod: the server sends them the can. A server running it refuses players
  without Kiln.

## Install
**Playing on your own or hosting:** in the Kiln Launcher, open **Library**, drop in `large-watering-can-1.1.0.zip`, add it
to your profile, and press **Play**.

**Dedicated server:** unzip `large-watering-can-1.1.0.zip` into the server's `kiln/mods/` folder, so that you get
`kiln/mods/large-watering-can/kiln.mod.json`, and restart the server. Or use the launcher's server pages.

## Server settings
`kiln/config/large-watering-can.json` is written the first time the mod loads:

| Setting | Default | Range | What |
|---|---|---|---|
| `capacity` | 1000 | 1 to 1023 | Charges the Large Watering Can holds |
| `fillSpeed` | 4 | 0.25 to 8 | How fast it fills and pours, as a multiple of the game's can |
| `gameContainersToo` | false | | Also make the game's Watering Can, Water Pouch and Portable Water Pump fill `fillSpeed` times as fast, and let `/watercan` fill them. The Watering Can then pours that much faster too; the pump's spray may not change |
| `autoRefill` | false | | Auto-refill for every player who joins; each can turn it off for themselves with `/watercan refill off` |
| `commandsForEveryone` | false | | Let every player use `/watercan`. Off: admins only. A permissions rule on `large-watering-can.command.watercan` can still deny it |

Capacity, speed and `gameContainersToo` take effect when the mod loads: restart the server after you change them.
`autoRefill` and `commandsForEveryone` apply at once (`autoRefill` to players who join after the change). To skip the restart, write
`reload large-watering-can` into a file `kiln/control/reload.cmd` on the server. A new capacity applies to cans crafted
after the change. Values out of range are pulled back into range.

## Removing it
Large Watering Cans that players still have stay in the save as placeholders, as Kiln does for every removed mod, and
come back if you install it again. The game's containers go back to normal.

## Building from source
A Kiln mod project, built on Kiln's item blocks (`ItemKind.WateringCan`, `Holds`, `Flow`), `Items.Fuel` (filling) and
Kiln.Rules (auto-refill is a water rule on the player):
```sh
dotnet build -c Release -t:KilnPack -p:KilnPackageOutputPath=dist/
```
`LargeWateringCan.csproj` names the Kiln.Sdk version and `nuget.config` names the folder that holds it. Point both at the
`sdk/` folder of Kiln 0.2.0-dev.14 or later (`<Project Sdk="Kiln.Sdk/0.2.0-dev.14">`).

`tests/LabTest` is a separate mod for a lab server with no player: a spawned character runs `/watercan fill` and
`/watercan refill on|off` while the test drains its cans, and a full can is left in a chest for a restart. Build it the
same way, unzip both into a lab's `kiln/mods/`, set `"commandsForEveryone": true`, start the lab twice.

Licence: MIT.

## Support

[![Support Kiln and our mods on Ko-fi](https://frostdev.io/kiln/support/ko-fi-banner.png)](https://ko-fi.com/frostdev_ops)

Kiln and our mods are free. If they make your Enshrouded better, you can support us on [Ko-fi](https://ko-fi.com/frostdev_ops).
