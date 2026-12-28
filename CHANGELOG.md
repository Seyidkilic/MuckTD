# Changelog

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
