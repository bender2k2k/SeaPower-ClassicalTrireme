# Classical Trireme 1.1.0 for Sea Power

Source code: https://github.com/bender2k2k/SeaPower-ClassicalTrireme

A Greek trireme of the 5th century BC on the lines of the Olympias (Hellenic Navy, 1987).

## Files
- `GalleyOars.dll` - the Galleys plugin (oars, crew, rig, rowers, AI kybernetes, test of nerve, broken oars)
- `vessels/grc_trireme*.ini` - the trireme and its eight cities (athens, sparta, syracuse, miletus, corinth, corcyra, caria, phoenicia)
- `ships/grc_trireme/` - model, materials, one texture per city, relief maps (`*_relief.png`, loaded by the plugin)
- `ammunition/grc_ram.ini`, `systems/weapons/galleys_weapons.ini` - the Ram (Ramming & Collisions `RamWeapon`)
- `audio/galleys/` - oars (catch, release), hull wash, aulos, paean, breaking oars
- `missions/Patras 429 BC.ini`

## Requirements
Anchor Chain (+ preloader), Ramming & Collisions 1.1.5+, Boarding Parties 2.1+, Sailing 0.5.12+ for the sails (without it she keeps the simple sail of before). Recommended: Sinking Variety 0.4.2+ (`Fate=Awash`: the wreck stays afloat).

## Unit keys
- `[Galley]`: `CruiseKnots`, `SprintKnots`, `RigDefault` (Stowed / Stepped / Sailing), `RaiseSeconds`, `SailSeconds`, `SailMaxKnots`, `SailRudderFactor`, `SailVisualFactor`, `Stowed_<mesh>` poses, `ReinforcedBow=True` (Syracuse, Corinth).
- `[Ramming] RamFactor=12, HullStrength=0.5, RamWeapon=grc_ram`; `[BoardingParty] Marines=10, Name=Hoplites`; `[SinkingVariety] Fate=Awash`.

- `[Sail]`: her profile for Sailing, with `Galley=True`. Mainsail 95 m2, foresail 30 m2, both square, on lowering masts.

## Sails
With Sailing 0.5.12 the sails are worked by that mod: wind, heel, braced yards, leeway, gusts, torn sails, lost masts. The Galleys plugin keeps the oars, the rowers and the masts, and tells Sailing what speed the rowers can give (crew, fatigue, broken oars).
- **Make sail** (right-click menu of the ship): masts up in about two minutes, sails set, oars in. The rowers rest.
- **Clear for battle**: oars out at once, sails in, masts down.
- Oars and sails can work together: Ship > Sail starts and stops the oars and furls the sails one by one.
- With the wind astern or on the beam she makes about 5 knots in 10 knots of wind and 6 to 7 in 15. She does not point: closer than 78 degrees she must row.
- AI galleys on passage make sail when the wind serves and no enemy is within 11 km, and clear for battle when one comes within 5.5 km (`AiSails`).

## Model
Mesh names the plugin looks for: `grc_oar*` (oars), `grc_row_<bank>_<k>` (the men of a whole bank at the k-th instant of the stroke, the last one at rest; same vertices in the same order in all of them), `grc_crew_*`, `grc_steer`, `grc_rig_<mast>_mast`, `grc_rig_yard_<mast>_1`, `grc_rig_sail<mast>_set_<mast>`, `grc_rig_sail<mast>_furled_<mast>`, `grc_rig_lines`, `grc_trireme_hull_d` (breach to starboard, mirrored when she is struck to port).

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
`BepInEx\config\com.silvio.seapower.galleyoars.cfg`: stroke rates, stamina drain and recovery, AI kybernetes reaction time, alerts; `[Performance] SmoothRowers` (on how many ships near the camera the rowers move without steps: 2; lower it if the frame rate drops) and `FineTextures`; `[Sails] AiSails`.

## Version history
- 1.1.0 (Galleys plugin 1.2.0): the ship built anew, from the hull lines to the last rope: 116 rowers modelled at their oars, new hoplites, archers, sailors and officers, hull, deck, rig, eye and ram, new textures and relief for the eight cities, a breach of broken planks. Two masts with real sails by Sailing. Boarding by the grappling hooks of Boarding Parties: the ten hoplites fight, the rowers do not.
- Galleys plugin 1.1.3: a galley that boards keeps all her oars in for the whole boarding and until her hull is clear of the other ship (7 m of water), also after she has taken her. Before, they could go out again while still alongside, and break.
- 1.0.2: a ramming galley boats all her oars (both sides) as she closes and runs in on her way, and keeps them in until she is clear of her victim. The test of nerve happens only in a true head-on (each bow on the other), and also when both galleys are ramming each other: the one who loses her nerve breaks off, sheers away with her oars out and takes the blow. No more sideways nudging of a ship that sheers off. A galley going alongside to board boats all her oars too. Needs Ramming & Collisions 1.1.3 and Boarding Parties 1.0.2. Galleys plugin 1.1.2.
- 1.0.1: the plugin now starts from the Workshop copy through Anchor Chain (in 1.0.0 it did not start: sails stuck up, no oars, no mast commands). Galleys plugin 1.1.1.
- 1.0.0: first release (Galleys plugin 1.1.0).
