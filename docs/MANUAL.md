# Classical Trireme 1.0.2 for Sea Power

Source code: https://github.com/bender2k2k/SeaPower-ClassicalTrireme

A Greek trireme of the 5th century BC on the lines of the Olympias (Hellenic Navy, 1987).

## Files
- `GalleyOars.dll` - the Galleys plugin (oars, crew, rig, rowers, AI kybernetes, test of nerve, broken oars)
- `vessels/grc_trireme*.ini` - the trireme and its eight cities (athens, sparta, syracuse, miletus, corinth, corcyra, caria, phoenicia)
- `ships/grc_trireme/` - model, materials, one texture per city
- `ammunition/grc_ram.ini`, `systems/weapons/galleys_weapons.ini` - the Ram (Ramming & Collisions `RamWeapon`)
- `audio/galleys/` - oars (catch, release), hull wash, aulos, paean, breaking oars
- `missions/Patras 429 BC.ini`

## Requirements
Anchor Chain (+ preloader), Ramming & Collisions 1.1.3+, Boarding Parties 1.0.2+. Recommended: Sinking Variety 0.4.2+ (`Fate=Awash`: the wreck stays afloat).

## Unit keys
- `[Galley]`: `CruiseKnots`, `SprintKnots`, `RigDefault` (Stowed / Stepped / Sailing), `RaiseSeconds`, `SailSeconds`, `SailMaxKnots`, `SailRudderFactor`, `SailVisualFactor`, `Stowed_<mesh>` poses, `ReinforcedBow=True` (Syracuse, Corinth).
- `[Ramming] RamFactor=12, HullStrength=0.5, RamWeapon=grc_ram`; `[BoardingParty] Marines=10, Name=Hoplites`; `[SinkingVariety] Fate=Awash`.

## Crew quality (sprint / cruise / helm / fatigue)
Green 0.78 / 0.85 / 0.65 / 1.45 - Trained 0.88 / 0.92 / 0.80 / 1.20 - Seasoned 0.95 / 0.97 / 0.92 / 1.05 - Veterans 1 - Ultra 1.06 / 1.03 / 1.15 / 0.85.
Helm grows up to +40% when slow (turning on the oars) and falls to 0.4 at sprint.

## AI galleys
- The game's collision avoidance is off between enemy galleys; the kybernetes sees with a delay (Green 6 s ... Ultra 0.8 s) and turns to face a galley charging him.
- Test of nerve in a true head-on (each bow on the other; also when both are ramming each other): chance to sheer off Green 0.85, Trained 0.70, Seasoned 0.55, Veterans 0.40, Ultra 0.25 (x0.15 with ReinforcedBow, x1.3 if the attacker has it); he sheers 8-15 degrees at 4-13 s from impact. The rammer then holds her course (RamApi.HoldCourse) ; every ramming galley boats all her oars as she closes.

## Oars
An oar that is out and lies inside another hull breaks (relative speed > 2 kn). A side that has lost a fifth of its oars counts zero: power = mean of the sides, helm x (1 - 0.6 x imbalance).

## Sound
One catch and one release sound per side with oars out, in time with the stroke (volume by speed and oars intact); hull wash loop by speed; an aulos phrase on every stroke (not under sail); the paean when a Ram order starts (once a minute at most); breaking oars. 3D, on the game's Sfx mixer; one-shots muted above 2.5x time compression. `[Sound]` in the config: Enabled, Volume, Aulos, AulosVolume, Paean.

## Configuration
`BepInEx\config\com.silvio.seapower.galleyoars.cfg`: stroke rates, stamina drain and recovery, AI kybernetes reaction time, alerts.

## Version history
- Galleys plugin 1.1.3: a galley that boards keeps all her oars in for the whole boarding and until her hull is clear of the other ship (7 m of water), also after she has taken her. Before, they could go out again while still alongside, and break.
- 1.0.2: a ramming galley boats all her oars (both sides) as she closes and runs in on her way, and keeps them in until she is clear of her victim. The test of nerve happens only in a true head-on (each bow on the other), and also when both galleys are ramming each other: the one who loses her nerve breaks off, sheers away with her oars out and takes the blow. No more sideways nudging of a ship that sheers off. A galley going alongside to board boats all her oars too. Needs Ramming & Collisions 1.1.3 and Boarding Parties 1.0.2. Galleys plugin 1.1.2.
- 1.0.1: the plugin now starts from the Workshop copy through Anchor Chain (in 1.0.0 it did not start: sails stuck up, no oars, no mast commands). Galleys plugin 1.1.1.
- 1.0.0: first release (Galleys plugin 1.1.0).
