# MuckTD

A tower defense mode for Muck. An **Ancient Core** stands in the middle of the island, and every night a wave comes for it. Gather by day, build towers, and keep the Core alive.

Works alone and in multiplayer. **Every player in the lobby needs the mod, in the same version.** The mode runs in Survival games.

## How it works

- The Core is placed for you at the start. Standing near it heals you and raises your damage.
- If you die while the Core stands, you respawn next to it after a few seconds and keep your items.
- The first time the Core falls, its shield breaks: the wave is wiped out, the Core is restored and you get extra time to prepare. The second time, the game is over.
- Towers cost materials and go up to tier 5. A tower that loses all its HP stops working until you repair it.

| Key | Action |
| --- | --- |
| `T` | Open the tower panel (build, upgrade, repair) |
| `F6` | Host: move the Core to where you stand |
| `F7` | Host: call the next wave early |

## Towers

| Tower | What it does |
| --- | --- |
| Archer Guard | Reliable, single target |
| Marksman | Long range, goes for the strongest enemy |
| Repeater | Short range, very fast |
| Mortar Cannon | Slow, splash damage |
| Piercing Ballista | Bolt goes through every enemy in a line |
| Cryo Spire | Slows and freezes |
| Repulsor | Knocks enemies back |
| Amplifier | Strengthens the towers around it |

## New creatures

| Creature | From day | Watch out |
| --- | --- | --- |
| Ember Mite | 2 | Runs at your towers and explodes |
| Gloop | 3 | Splits into three when it dies |
| Siege Beetle | 6 | Armored, ignores you and rams towers |
| Moss Shaman | 7 | Heals the wave around it |
| Hex Wraith | 9 | Curses a tower so it stops firing |

| Boss | Day | Watch out |
| --- | --- | --- |
| Grove Titan | 5 | Its stomp hits every tower around it |
| Frost Matriarch | 10 | Freezes towers and hatches broodlings |
| Forge Tyrant | 15 | Calls molten rock onto your towers |
| Void Herald | 20 | Blinks toward the Core and opens rifts |

After day 20 the bosses return in the same order every five days.

## Install

Use a mod manager, or install BepInEx for Muck and copy `plugins/MuckTD.dll` into `BepInEx/plugins`.

## Settings

Start the game once, then edit the mod's file in `BepInEx/config`. You can change the keys, wave size, tower and Core strength, whether items are kept on death, and whether the new creatures appear. The host's game rules count for everyone.

## Building from source

`dotnet build -c Release` builds the DLL and copies it into the game's plugins folder. If Muck is not in the default Steam folder, set `MuckDir` in `MuckTD.csproj`. `package.ps1` makes the Thunderstore zip. The models are made by the scripts in `Art` (Blender 5.3 and Unity 2019.4.19f1); the finished bundle is already in `Assets`.

Made by Kyzanaa.
