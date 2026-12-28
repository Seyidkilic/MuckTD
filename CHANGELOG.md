# Changelog

## 1.3.1
**Fixed**
- From the second match on without restarting Muck, the shop showed "?" instead of items, purchases gave nothing and selling gave no refund.

## 1.3.0
All players in a lobby need this version; it does not work together with 1.2.0.

**New**
- Choose what a tower shoots at: nearest to the Core, strongest, nearest to the tower, or bosses first. Set it for one tower or for all of its type in the tower panel.
- A report after every wave: the three towers that did the most, the share of the players, what the Core lost and to whom, towers knocked out, and towers that never hit anything. The last report stays in the panel.
- A marker shows where a boss is while it is far away, and also the last three enemies of a wave, so nobody has to search for them. By day the display names the boss of the coming night.
- By day, orange arrows around the Core show where the next wave will come from (can be switched off: `Looks / ShowEnemyPaths`). A line tells new players when they can build their first tower.

**Better**
- Balance: the Archer Guard does a quarter more damage. The Marksman shoots a little slower and not quite as far; it did most of the work of every defense by itself.
- The rushes on day 4 and 6 are smaller. They needed as many towers as the boss between them, or more.
- The Mortar Cannon aims at where its target will be instead of where it was.

**Fixed**
- Wyverns attacking the Core or a tower climbed higher and higher until nobody could reach them, and the wave never ended.
- Errors when somebody hit something while another player was still loading.
- An error when a creature died in the moment it appeared.

## 1.2.0
All players in a lobby need this version.

**New**
- All nine creatures were redesigned from scratch and renamed: Fusepot, Totterstack, Tollback, Spindle Mender and Inkheron, and the bosses Hollowhorn, Rime Mother, Old Caldera and The Eclipse.
- They no longer borrow anything from the game's mobs. Each has its own walk, attacks, arrival and death, and its own hit effects and sounds. Bosses have two attacks and one or two abilities.
- Creatures flash, flinch and lose pieces of clay, bell metal, wood, ink or ice when hit, and burn away when they die.
- New effects for abilities: roots and ice breaking out of the ground, lava bombs from the crater, ink over blinded towers, ice around frozen ones, healing threads.
- Settings for particles, creature sounds and shadows (`Looks`).

**Better**
- A crowd of 70 creatures now costs less than the same number of base game mobs. Particles are reduced by themselves when the frame rate drops.

## 1.1.0
All players in a lobby need this version; it does not work together with 1.0.0.

**New**
- Five creatures with their own models, animations and abilities: Ember Mite, Gloop, Siege Beetle, Moss Shaman and Hex Wraith. They join the waves one after another from day 2 on.
- Four milestone bosses: Grove Titan (day 5), Frost Matriarch (day 10), Forge Tyrant (day 15) and Void Herald (day 20). They return in the same order every five days after that.
- New effects: attack warnings on the ground, meteors, shockwaves, frozen and cursed towers.
- You keep your items and armor when you respawn at the Core. The host can switch this off (`Respawn / KeepInventory`).
- The new creatures can be switched off by the host (`Waves / NewCreatures`).

**Fixed**
- Calling the next wave while one was still running skipped a day. It now only works between waves.
- When the Core's shield broke during the day, the wave of the coming night was skipped.
- Two players upgrading the same tower at the same moment could get a tier for the price of a cheaper one.
- The Core panel covered the name of a boss.

## 1.0.0
- First version: Ancient Core, eight towers with five tiers, nightly waves, respawning at the Core.
