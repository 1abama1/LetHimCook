# Audio direction and mix checks

[Morning cue map](docs/evidence/cue-map.md) lists 39 keys and three music and ambience fields with their serialized paths. A binding alone does not prove playback. Master controls the listener. SFX controls pooled one-shots and station loops. Music controls the day track and adaptive layers. Ambience controls the alley and a quieter kitchen bed. At night the identical night track and ambience reference are played once.

|Event|Cue and placement|Review in player|
|---|---|---|
|Feet, movement, bins|step_walk, step_sprint, step_sneak share AnnaWalk with different gains. dumpster_open reuses a closing sound.|Check rhythm against animation, distance and quiet walking.|
|Chopping and heating|chop, cook_start, cooking_loop, boiling_loop, cook_done|Overlap both stoves, leave the station, pause and close. Check loop ownership under repeated plates.|
|Cupboard and plates|cabinet_open, plate_pickup, plate_return, plate_place, ingredient_pickup, ingredient_add, trash_throw|Check ceramic contact, stacking and discard.|
|Tickets and money|customer_arrive, order_fail, order_success, till, buy_ingredients, bribe, inspector_fine|Till on payment. Check doubled cues and clarity over music.|
|Dialogue and warnings|ui_open, ui_confirm, ingredient_pickup ticks, warning, error, battery_pickup, flashlight_dead|Hear the short opening ticks and confirm they stop. Test muted SFX.|
|Walk-in|freezer is a 0.8 s latch. grinder is a 2 s spatial motor loop. cellar is an 8 s ballast and drip bed.|Open, load, start, cancel and repeat. Listen across Day 4 close and menu return.|
|Pressure|tension and critical are synthesized 8 s layers. Fear, day, patience, inspection and locker raise the blend. Pursuit targets maximum. Pulse pitch rises with pressure.|Compare fresh game, low patience, chase and late service. Confirm intensity zero, pause and resume.|
|Legacy|attack, kill and stealth_kill remain serialized in the inherited library.|Excluded from campaign staging. Do not use as footage.|

The six new PCM files are mono, 22,050 Hz, 16-bit. Reproduce with Python 3 and Tools/create_foley.py. The score uses detuned bowed harmonics, a low pedal and paired pulses. A reused till chime marks sampled three-hour boundaries. The accelerated clock may skip a boundary. Bespoke bells, ticket tear, voiced whispers and off-screen movement remain open. BobbikMan should compare headphones and speakers, check clipping and loop seams, match cue levels and record faculty feedback before sign-off.
