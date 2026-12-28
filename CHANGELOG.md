# Changelog

## 0.7.1 – Fixes, Mod Menu moved out

Tested against LethalFantasy beta 1.0.3. Works on its own; LetItSnow 0.2.0 recommended.

**Mod Menu is no longer in this package.** The MODS settings tab moved to the
LethalFantasy Mod Manager: install it there from the list. If you update by hand,
the copy you already have (`BepInEx\plugins\LFModMenu`) stays and keeps working.
RealityCheck itself does not need it; without it, the settings are in the config file.

The package now has a `game-versions.txt` with the game versions it was tested with.

**Cold and heat are only a readout now, unless you want more**

- New `[Survival]` settings, all off by default: `ColdEffects` (slower, frostbite,
  freezing to death), `FrostScreen`, `ColdShiver` and `HeatEffects` (fainting from
  her heat, hot footprints wearing your shield down). They were on before. Your
  old choices are not taken over: switch on what you want to keep.
- While they are off, cold and heat no longer keep the bottom-left panel on screen.
- Her breath is a setting of its own, `[Feel] HerBreath`, off by default: its warmth
  and wind on you, and with `Steam` its visible cloud.

**Settings file:** now `BepInEx\config\realitycheck.cfg`. The old
`com.epicopy.realitycheck.cfg` is renamed at the first start, with your settings.

**Your body**

- Coming back to life gives you a normal, warm body and 15 s of grace again;
  in missions you kept the cold and the frostbite.
- Switching the feel panel off while you freeze no longer leaves the frost on the
  screen and you slowed down.
- A held mushroom is no longer eaten by typing in a menu, or while paused or stunned.

**Her footprints**

- Being held under her foot no longer fills the map with copies of one hot print.
- A hot footprint wears your shield down by 1–5% a second (with `HeatEffects`), the
  hotter the faster; it was five times as fast.
- Steam and glow lie on the ground at the biggest sizes too, not up in the air.
- The light of glowing prints goes out when you switch them off.
- The stomp's footprint depth counts her heels or geta right (it was several
  times too deep).

**Numbers and texts**

- The pause menu follows at once when you change units, heights or bodies.
- Forces in lbf were 1000 times too small.
- Distances on the SOUND page no longer change when she bends down.
- One air temperature at her head everywhere: map, time of day and winter count.
- The corner panel counts her shoes, and "Feels" follows the time of day.
- Changing `Heights` in a mission no longer brings false growth messages.
- With `Heights` on Game: right distances and delays when her heat is off, and the
  tape fits each giantess in a mixed level.
- Better wording ("outweighs all humans", not "an all humans"), and Sydney Harbour
  instead of two solids among the water examples.

**Other**

- Two achievements at once are both shown, one after the other.
- When the game drops her staring line, the right giantess tries again.
- Your staring time is saved when you quit.
- The pause panel opens in its quick view after a level change, with the whole page.
- The holographic tape finds its font again in each level, and an error no longer
  switches it off until a restart. "You at her size" follows every change of shoes.
- For LetItSnow: no old warmth, sweat or snowfall left over after a level.

## 0.7.0 – Better holograms, real mountains, real ground

Tested against LethalFantasy beta 1.0.3. LF Mod Menu 0.3.0. Works on its own; LetItSnow 0.2.0 recommended.

**You at her size** (key J)

- The buildings and objects are low-poly holograms you can recognise, with more
  detail the bigger they stand.
- The mountains are blocks cut from the real land, in true proportions (NASA
  SRTM/ASTER, USGS 3DEP data).
- An airliner at 11 km, true to scale and with its trail, the low clouds
  (1–2 km) and the cirrus (8–12 km), once she is tall enough.
- The next thing she will outgrow stands at the end of the row, in gold.
- When you are a speck to her (under 2 mm): one of her hairs, as thick
  as it really is beside you.
- Her throw over a small Earth (`[HUD] HoloTableThrow`), once her fantasy throw
  goes farther than 100 km, or where it goes when it leaves the Earth. All her
  hair, end to end, is wound around it, and footprints show an hour's walk; the ring
  where the throw starts is as far as she can see, the orange one as far as her step is felt.
- The whole table shrinks with you (shrink house, enchantments) and comes along
  into the house. When she is tiny too, the factor and "you" are right.

**A building beside her** (`[HUD] HoloTapeBuilding`): with the holographic tape
(H) and you at her size (J) both on, the building closest to her height stands
next to her as a hologram, at its real size.

**Numbers and pages**

- Sinking is calculated anew: soil and rock mechanics layer by layer, thin heels
  only until they are buried, and no more "through bedrock": rock gets stronger
  with depth, so she always stops. Also how deep she would float in quicksand
  or lava. See docs/SCIENCE.md.
- Throws: her real throw is only as fast as ours at any size (muscles do work in
  proportion to mass, as for the jump) – it was far too strong. Long throws
  follow the round Earth, and the impact counts the fall from her height.
- "Detects you?" replaces "Can she spot you?": even standing still, only if you
  move, or not at all; also held to her eye. Her bigger eye is not sharper than
  ours any more: the flaws of its lens grow with it.
- "Reacts in": how long until her foot could stop once she sees you. With real
  nerves she notices you only after stepping on you, from about 300 m up.
- "Open ocean": how far up it would reach on her (average depth beyond the
  shallow shelf), and whether she could walk across;
  "Her wake": the wave at her legs as she does.
- "Brain power": what her brain runs on, and how long a signal takes across it.
- Air pressure and density follow the standard atmosphere (at 14 km 14%, not 19%).
- Fixes: weight of her eye, one shadow length everywhere (the game's own sun),
  the ground facts agree with the new sinking.
- New height examples: a wine bottle, a stool, a giraffe, a lighthouse and
  Mount St. Helens; the chair now counts with its back (0.9 m) and replaces the
  table.
- Fix: her true height was sometimes up to a third off, depending on her footwear
  (with heels her legs were not measured). Now fixed numbers per character.
- Fix: the line-up (F9) shows her barefoot at the right size whatever she wears.
- Fix: with Manabound, the size bar keeps the real height and weight below 24 m.

## 0.6.0 – True scale, you at her size, line-up

Tested against LethalFantasy beta 1.0.3. LF Mod Menu 0.3.0. Works on its own; LetItSnow 0.2.0 recommended.

**True scale.** Measured in the game: its world is built in real metres (house
doors 2.08 m, the player 1.70 m with eyes at 1.58 m), but its size number runs
about 1.6× larger than her model (90 m at mission start is ~56 m real).
See [docs/SCALE_SURVEY.md](docs/SCALE_SURVEY.md).

- `[General] Heights`: Real (default) shows the real height on the size bar,
  the tapes and in every comparison; GameAndReal shows both; Game the game's
  number only. LetItSnow's snow and flood depths follow it.
- Shoes count: heels, geta, pokkuri and boots lift her (measured on the
  models, up to ~12 cm at her natural size); the shown height says
  "with heels" etc. Her weight and body sizes stay barefoot.
- Measured feet: Akipo 0.129 × her height (width 0.38 of the length), the
  twins 0.120 (0.41) instead of an average.
- `[Bodies] PlayerHeight` now 1.70 m by default (the game's player); new
  `CameraFollowsHeight` moves your view to that eye height (not while she
  holds or carries you).

**New**

- **You at her size** (key J): the well-known things she has outgrown as small
  wire holograms on the ground in front of you, shrunk the way she sees them,
  each over the outline of her sole, labels lying on the ground, a 2 m tape.
- **Line-up** (key F9): copies of the giantesses at their natural size,
  barefoot and without hats, beside you with a tape, a house door outline and
  your eye level.
- **Pause menu size tape** beside her picture (`[PausePanel] SizeTape`).
- **Delayed quakes:** her far steps shake the ground after the time a ground
  wave needs, and are heard at the speed of sound (`[Feel] QuakeDelay`).

**Fixes**

- Hotkeys no longer fire while you type in a text field (Mod Menu search).
- The measuring tape no longer depends on her pose; no per-frame allocations.
- Less work per frame: the sun is looked up once per scene.

**LF Mod Menu 0.3.0:** sections collapse, and a search box filters the settings.

## 0.5.1 – More body sizes, smoother lobby

Tested against LethalFantasy beta 1.0.3. LF Mod Menu 0.2.0. Works on its own; LetItSnow 0.2.0 recommended.

- New body sizes on the SIZE page: belly button (across, depth, how much water it
  holds), earlobe, pupil, tongue, heart (size and the blood of one beat).
- SKIN page: all her hair end to end, its weight, and how many times it would
  wrap the Moon or the Earth.
- FOOD page: her stomach stretched to its limit.
- Smaller volume examples: a drop of water, a thimble.
- The mushroom's rainbow flows smoothly (no more square seams).
- Smoother lobby and levels: whole-scene searches (trap sound, forge and
  cauldron warmth) no longer repeat on a timer; no per-frame allocations in the
  HUD hook.

## 0.5.0 – Holographic measuring tape, level report, measured bodies

Tested against LethalFantasy beta 1.0.3. LF Mod Menu 0.2.0. Works on its own; LetItSnow 0.2.0 recommended.

**Holographic measuring tape** (off by default; `[HUD] HoloTape`, toggle key H)

- A see-through tape beside the giantess you look at: her name and height, round
  ticks (metres, or feet with Imperial units), the well-known heights she has
  reached, each linked to the tape.
- Her body levels on the tape, read from her skeleton so they follow her pose:
  shoulders, bust, waist, hips, knee, ankle.
- A ring around the foot she stands on: sole area, ground pressure, her weight.
- Your distance to her.
- Zoom onto a part of her (head, chest, hips, hand, arm, leg, foot, toes) to see
  its numbers; the rest of the hologram fades out meanwhile.
- Up close or when she is huge, the tape runs straight up through her middle.

**Level report** (`[HUD] LevelReport`)

- When a mission is complete – or you die – a short report: how big she grew,
  her weight, steps, stomps, jumps and strongest quake, how far you walked, the
  coldest and hottest you felt, mushrooms eaten.

**Bodies**

- Proportions measured on the game's models: leg length, knee height and
  shoulder width now follow them.
- Natural weights include the bust (Akipo 55 kg, Red 68 kg, Blue 66 kg) and her
  current clothes and shoes are added.
- "Natural size" line on the SIZE page; wisdom tooth (with crown surface), lips
  furrows, goosebumps in the cold.

**Other**

- Her Moon and Sun lines get a fact every time: how tall she would have to be to
  grab them, and what her weight would match.
- New comparisons: Uluru, the concrete of Three Gorges Dam (river-flow and
  Sydney Harbour examples removed).
- Replies to her lines are always shown, even after a scene change.

## 0.4.2 – Forge heat, edible mushrooms, calmer steam

Tested against LethalFantasy beta 1.0.3. LF Mod Menu 0.2.0. Works on its own; LetItSnow 0.2.0 recommended.

- Edible mushrooms: hold one of the game's own (rare) mushrooms and press Use – for 90 s
  the world shimmers in rainbow colours and the cold does not touch you.
- The forge, the furnace and the oven are the heat sources of a workshop now (not the anvil).
- Her leyline stomp heats the ground; the warm crushed ground under you adds to "feels like".
- The cold drains your shield as documented, without breaking it or its animation.
- Jumps are no longer counted from her walking stride.
- Steam is drawn only near you and in front of the camera, with smaller close puffs (better FPS).

## 0.4.0 – Steam, glowing prints, cold survival

Tested against LethalFantasy beta 1.0.3. LF Mod Menu 0.2.0. Works on its own; with
**LetItSnow** (separate mod) the cold becomes a winter survival mode.

**Her body on the map**

- Steam: her body, her fresh footprints (while they still hold water) and every breath
  (hers and yours, also while talking) steam in cold air; breath shows only below about
  7 °C, earlier in humid air.
- Glowing footprints: very hot prints glow through a cracked crust and light up the ground.
- Footwear: the contact area of her shoes or bare soles sets the print size and pressure.
- Steps follow the game's own footstep event; jump landings count too.
- Wind from her moves slower at small sizes (scaled by the square root of her size).

**Cold**

- Getting cold slows you a little (at most 15 %) and refills stamina more slowly (at most half).
- Frost creeps in from the screen edges and the view darkens as you freeze; it fades in
  and out over about 10 seconds.
- Frostbite builds up below -25 °C felt (about 2 minutes at -40 °C) and kills you through
  the game's own death, so shields and revive charms work. New achievement: Frozen Solid.
- 15 seconds of grace when a level starts and after you come back to life; coming back
  gives you a normal, warm body, like a potion.
- You warm up faster in mild air, and much faster by a fire.

**Other**

- The staring zoom moved from right click (used by the game) to **Q** or the **mouse wheel button**.
- A small public API (`RealityCheck.Api`) for other mods: temperatures, her warmth, her
  hot prints, sweat, snowfall, and an external temperature offset.

## 0.3.1 – Hotfix

- Hotfix for 0.3.0: the snow's flake texture and material are made once per session instead of
  once per map (a small memory leak). LF Mod Menu is unchanged (0.2.0).

## 0.3.0 – Her weather, staring meter, achievements

Tested against LethalFantasy beta 1.0.3. LF Mod Menu 0.2.0.

**Her body on the map**

- Her own weather: evaporated sweat rains back around her, as slow drifting
  snow below freezing; a step shakes a short shower off her legs.
- Her heat builds up in the air, draws wind towards her and can make you
  faint (screen effect only). `HerHeatModel` now defaults to Real.
- Fresh footprints stay warm for a while; each of her toes warms you.
- Optional big sweat drops from her feet, calves and hands (`BigSweatDrops`,
  off by default; the game's giant-feet drops, not realistic).

**You**

- Exertion follows your stamina bar; indoors there is no wind and you warm
  up slowly; the anvil forge and the cauldron warm you; a healing potion
  cures heatstroke and hypothermia; the view shivers when you are chilled.
- The wind line shows names only ("a strong wind"), no km/h.

**Staring meter and achievements**

- Right click toggles a staring zoom. Long unbroken stares earn ranks with
  each giantess, one per stare; ranks unlock a stronger zoom (mouse wheel
  within it), she answers with one of her own staring lines, and your gaze
  speeds up her growth (passive boost and blessing-sized bursts).
- Achievements with a blue banner and sound: Stiff Neck, Aching Feet,
  Everything Hurts, Worth It?, Too Hot to Handle, plus one per giantess.
- Reset switches for achievements and staring stats.

**Popups and pages**

- Replies to what she just said; fun facts (`ShowTips`) and other popups
  (`ShowInfoPopups`) can be switched separately.
- COOL: a normal-air baseline. LIMITS: "Largest possible" moved to the fun
  facts.

**Fixed**

- False hurricane winds in the lobby (old bone samples, your own walking).

**LF Mod Menu 0.2.0**

- Plugins with their own config file can list entries via `ModMenuEntries`
  (LethalFantasy TTS: on/off and volume).

## 0.2.0 – Calmer screen, bigger pause view, more facts

Tested against LethalFantasy beta 1.0.3. LF Mod Menu is unchanged (0.1.0).

**Less on screen**

- The bottom-right panel shows only while you look at a giantess, then fades
  out (`[HUD] CornerPanelOnLook`). It follows the one you look at.
- The bottom-left panel shows only when your state changes, while a giantess
  warms or blows on you, or when it gets dangerous (`[Feel] OnlyOnChange`).
- Bottom-right: names in their dialogue-box colours, and no name when she is
  the only giantess on the map.

**New**

- Growth milestones: "SOLANA is now taller than the Eiffel Tower!"
- Changed examples in the bottom-right panel pop as she grows.
- Pause menu: **+** opens a big two-column view; faint row bands for easier
  reading; buttons styled like the pause menu.
- Shrinking (shrink house, enchantments) is followed: "you to her", your
  weight, and your body heat – a small body chills and warms much faster.
- Shoe level: you stand under a giant hovering foot – shade, warmth radiating
  from her sole, and the real size of her sweat drops.
- LIMITS: the largest size her body shape could just about work at.
- Many new fun facts: bigger cells or atoms instead of more, Mars gravity,
  her own gravity in space, eyes and stars, smell, touch.
- Optional everyday breeze (`[Feel] BaseBreeze`, off by default).
- [docs/SCIENCE.md](docs/SCIENCE.md): the calculations and sources.

**Fixed**

- "Can she spot you?" uses one realistic answer (her bigger eye sees sharper,
  up to the limit of air shimmer).
- Tooltips stay on screen; rounded corners on the HUD boxes.
- War-related comparisons replaced with neutral ones.
- Several robustness fixes (spawning at height 0, one error no longer turns
  off all HUD panels).

## 0.1.0 – First release

Tested against LethalFantasy beta 1.0.3.

**RealityCheck**

- Her weight on the size bar.
- Bottom-right panel: the nearest giantess in comparisons.
- Bottom-left panel: air, altitude, oxygen, wind, felt temperature and your body.
- Fun-fact popup.
- Pause menu panel with 12 tabs (SIZE … LIMITS) plus THIS MAP for the
  Rain, Shoe, Sock and Stomach environments.
- Real (R) and fantasy (F) values side by side; raw numbers in tooltips.

**LF Mod Menu**

- MODS settings tab for every BepInEx plugin.
- `Plugins:` line in the pause menu.
