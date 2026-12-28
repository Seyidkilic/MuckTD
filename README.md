# MuckTD

A tower defense mode for Muck. An **Ancient Core** stands in the middle of the island, and every night a wave comes for it. Gather by day, build towers, and keep the Core alive.

Works alone and in multiplayer, also together with the PvP mod [MuckEllo](https://github.com/Seyidkilic/MuckEllo). **Every player in the lobby needs the mod, in the same version.** The mode runs in Survival games.

## How it works

- The Core is placed for you at the start. Standing near it heals you and raises your damage.
- If you die while the Core stands, you respawn next to it after a few seconds and keep your items.
- The first time the Core falls, its shield breaks: the wave is wiped out, the Core is restored and you get extra time to prepare. The second time, the game is over.
- By day, orange arrows show where the coming wave will reach the Core. Build there.
- Towers cost materials and go up to tier 5. A tower that loses all its HP stops working until you repair it.
- Look at a tower and open the panel to choose its targets: nearest to the Core, strongest, nearest to the tower, or bosses first.
- After each wave a report shows which towers did the work, what hurt the Core and which towers never hit anything.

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

Every creature is made for this mod: its own model, animations, attacks, effects and sounds.

| Creature | From day | Watch out |
| --- | --- | --- |
| Fusepot | 2 | A cracked pot full of fire. Runs at your towers and bursts |
| Totterstack | 3 | Three gourd imps on each other's shoulders. Falls apart into three when beaten |
| Tollback | 6 | A hermit living in a temple bell. Armored, ignores you and rings its bell against towers |
| Spindle Mender | 7 | A haunted bobbin with needle arms. Stitches up the wave around it |
| Inkheron | 9 | A bird of living ink. Spits from afar and blots out towers so they stop firing |

| Boss | Day | Watch out |
| --- | --- | --- |
| Hollowhorn | 5 | A giant stag of roots. Its hooves raise thorns under every tower around it |
| Rime Mother | 10 | An ancient ice nautilus. Freezes towers and hatches rimelings |
| Old Caldera | 15 | A toad with a volcano on its back. Rains lava on your towers |
| The Eclipse | 20 | A dead sun with six hands. Blinks toward the Core and tears the sky open |

After day 20 the bosses return in the same order every five days.

## Install

Use a mod manager, or install BepInEx for Muck and copy `plugins/MuckTD.dll` into `BepInEx/plugins`.

## Settings

Start the game once, then edit the mod's file in `BepInEx/config`. You can change the keys, wave size, tower and Core strength, whether items are kept on death, whether the new creatures and the orange arrows appear, and how many particles, sounds and shadows they make. Particles are reduced by themselves when the game runs below 50 FPS. The host's game rules count for everyone.

## Building from source

`dotnet build -c Release` builds the DLL and copies it into the game's plugins folder. If Muck is not in the default Steam folder, set `MuckDir` in `MuckTD.csproj`. `package.ps1` makes the Thunderstore zip. Models, textures and sounds are made by the scripts in `Art` (Blender 5.3, Python and Unity 2019.4.19f1); the finished bundle is already in `Assets`.

Made by Kyzanaa.
