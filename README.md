<p align="center">
  <img src="docs/images/realitycheck_banner.svg" alt="LethalFantasy RealityCheck" width="600">
</p>

<p align="center">
  <img src="https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fraw.githubusercontent.com%2FEPIC3D%2FLethal-Fantasy-Projects%2Fmain%2Fdownloads.json&query=%24.repos.RealityCheck.total&color=green&label=Total%20Downloads" alt="Total Downloads">
  <img src="https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fraw.githubusercontent.com%2FEPIC3D%2FLethal-Fantasy-Projects%2Fmain%2Fdownloads.json&query=%24.repos.RealityCheck.latest&color=blue&label=Latest%20Release" alt="Latest Release Downloads">
</p>

<br>

# LethalFantasy – RealityCheck

A BepInEx plugin for **LethalFantasy** that puts the giantesses' size into
real-world terms. How heavy is she, how hot, how loud, how far could she throw
you – and where would real physics stop her? Every number is shown as a
well-known comparison first (a jumbo jet, the Eiffel Tower, an Olympic pool);
the raw values are one hover away.

Its settings can be changed in the game with **Mod Menu**, which comes with the
[LethalFantasy Mod Manager](https://github.com/EPIC3D/LethalFantasy-ModManager).

## What you get

**During gameplay** – the panels only show up when they have something to say:

- **Size bar:** her real height and her weight. The game's number runs about
  1.6× larger than its own world (doors are 2.08 m, you are 1.70 m), so by
  default the bar shows the real height (`56 m  2.1 kt`); in heels, geta or
  boots it says so (`15.9 m with heels`). `[General] Heights` switches back to
  the game's number, or shows both.
- **Bottom right, when you look at her:** her weight, your size to her, her
  height and how warm it feels up there, each as a comparison. Changed
  examples pop as she grows; the panel fades out when you look away.
- **Bottom left, when something changes:** air temperature (map, time of day,
  height), your altitude and oxygen, the wind from her movement,
  the felt temperature with her body warmth, and how your body copes
  (sweating, panting, heatstroke, or getting cold). Shrinking counts too.
- **Popups:** growth milestones ("SOLANA is now taller than the Eiffel
  Tower!"), replies to what she just said, and a fun fact now and then.
- **Weather from her:** the sweat she evaporates rises, condenses and falls
  back around her as rain – or as slowly drifting snow when it is freezing.
  When she steps, sweat shaken off her legs comes down as a short shower.
- **Warm and cold places:** the anvil forge and the cauldron warm you; indoors
  there is no wind and you slowly warm up; a healing potion cures heatstroke
  and hypothermia.
- **Steam and glowing prints:** in cold air her body, her fresh footprints and,
  if you like, every breath steam (`Steam`, `HerBreath`, `YourBreath`, all off by default); very hot footprints glow through a cracked crust.
- **Survival** (optional, all off by default, `[Survival]`): the cold slows you a little, refills stamina more slowly,
  frosts the screen edges and darkens the view; frostbite below -25 °C felt
  can kill you (the game's own death, so revive charms work). Pairs with the
  separate **LetItSnow** mod for a full winter.
- **Staring meter:** Q or the mouse wheel button toggles a small zoom while you look at a
  giantess. One unbroken stare long enough earns your next rank with her
  (Curious glancer … The Adoring Fan, one rank per stare). Each rank unlocks a
  stronger zoom (the mouse wheel moves within it), she answers with one of her
  own staring lines, and your gaze speeds up her growth: her passive growth
  rises the longer the stare lasts (scaled by your rank), and every full
  minute, rank or achievement gives her a shrine-blessing-sized burst.
- **Holographic measuring tape** (optional, key H): a see-through tape beside
  her with her height, the well-known heights she has reached and her own body
  levels (shoulders, bust, waist, hips, knee, ankle); a ring around her foot
  with sole area, pressure and weight; your distance to her. Zoom onto a part
  of her (down to her toes) to read its numbers.
- **You at her size** (key J): the well-known things she has outgrown as small
  holograms on the ground in front of you, shrunk the way she sees them, each
  over the outline of her sole, with a 2 m tape. From about 280 m a small
  Earth stands beside them, with her throw over it.
- **Line-up** (key F9): copies of the giantesses at their natural size,
  barefoot, beside you with a tape, a house door and your eye level.
- **Delayed quakes:** her far steps are seen first, then the ground shakes,
  then you hear them, as over the real distance.
- **Level report:** when a mission ends (complete or death), a short summary of
  how big she grew, her steps, stomps and quakes, and how far you walked.
- **Achievements:** Stiff Neck, Aching Feet, Everything Hurts, Worth It?,
  Too Hot to Handle, and one for each giantess after ten minutes of staring –
  a blue banner top right, with a sound.

**In the pause menu** – a tabbed panel, one page per topic, with a character
selector (Akipo, Solana, Selena) and your staring rank with her. **+** opens a
big two-column view:

| Tab | About |
| --- | --- |
| SIZE | Height, weight, volume, body parts; you from her point of view |
| BODY | Strength, walking speed, ground pressure, sinking into the ground |
| FOOD | What she eats and drinks per day |
| THROW | How far she throws a ball – or you – with air drag and G-forces |
| STOMP | Stomp and jump energy, earthquake strength, how far it is felt |
| SOUND | How loud she is, how far she is heard, can she hear you |
| AIR | Thin air at her head, her breath, clouds |
| HEAT | Body heat, sweat, overheating |
| COOL | Cooling off in normal air, in the sea, under waterfalls, at the South Pole |
| TOUCH | Her warmth on you, her hand, a hug, her lap |
| SKIN | Her skin up close: ridges, pores, hair |
| LIMITS | Where real physics would stop her: bones, ground, blood, heat, air |
| THIS MAP | Extras for the Rain, Shoe, Sock and Stomach environments |

**(R) and (F):** many values come in two versions. *(R)eal* scales her body like
a real animal of her size would work (slower metabolism, weaker per mass);
*(F)antasy* keeps every cell working like ours, just more of them. The tooltips
explain each.

All numbers are square–cube law estimates with rough reference values – fun,
not science. The formulas are written from scratch for this plugin.
Formulas and further reading: [docs/SCIENCE.md](docs/SCIENCE.md).

Supports **LethalFantasy beta 1.0.3** (Akipo, Red twin, Blue twin).

**LethalFantasy** is made by **LadyAlice** – support the original game on
[Patreon](https://www.patreon.com/cw/LadyAliceR18). This is an unofficial
fan-made mod and is not affiliated with or endorsed by the game's creator.

> **Disclaimer:** This software is provided "as is", without warranty of any
> kind. Use it at your own risk. The author accepts no responsibility for any
> damage, data loss or game issues resulting from its use. See
> [LICENSE](LICENSE) for details.

## Installation

### With the Mod Manager (recommended, Windows)

The [LethalFantasy Mod Manager](https://github.com/EPIC3D/LethalFantasy-ModManager)
installs BepInEx and the mods, checks their signatures and keeps them up to date.

1. Download the Mod Manager from its Releases page, start it and choose your game
   folder.
2. Install BepInEx there if it is missing.
3. Choose **RealityCheck** and install it.
4. Optional: install **Mod Menu** from the same list, to change the settings in the
   game.
5. Start the game.

### By hand

1. Install **[BepInEx 5](https://github.com/BepInEx/BepInEx/releases) (x64, 5.4.x)** into the LethalFantasy folder and start the game once.
2. Download `LethalFantasy-RealityCheck-<version>.zip` from the
   [Releases](../../releases) page and unzip it into the LethalFantasy folder. The
   `.sig` file beside it is only for the Mod Manager.
3. Start the game. The settings file appears after the first start.

The package puts three files into `BepInEx\plugins\RealityCheck\`: `realitycheck.dll`
(the mod), `game-versions.txt` (the game versions it was tested with) and
`realitycheck.dll.signed` (lets the Mod Manager recognise a copy you unzipped
yourself; keep it).

### Updating from 0.7.0 or earlier

Install the new version over the old one, either way. Then:

- **Settings file:** it gets a new name, `realitycheck.cfg`, at the first start. Your
  settings are kept.
- **Cold and heat effects** start switched off. Turn on what you want in `[Survival]`.
- **Mod Menu** is no longer in this package. The copy you already have
  (`BepInEx\plugins\LFModMenu`) stays and keeps working.

### To remove it

Remove it in the Mod Manager, or delete the folder `BepInEx\plugins\RealityCheck`.

## Settings in the game: Mod Menu

**Mod Menu** is a separate, optional plugin that adds a **MODS** tab to the game's
settings (*Settings → MODS*), for every installed BepInEx plugin. It comes with the
Mod Manager. Without it, change the settings in the config file.

## Configuration

Settings are in `<LethalFantasy>\BepInEx\config\`, or in the MODS tab if you have Mod Menu:

- `realitycheck.cfg` (up to 0.7.0: `com.epicopy.realitycheck.cfg`, renamed by itself)
  - `[General] Units` – Metric, Imperial or Both
  - `[HUD]` – weight on the size bar, corner panel (`CornerPanelOnLook`), fun
    facts (`ShowTips`) and other popups (`ShowInfoPopups`), their position and
    interval; the staring meter (`StaringMeter`, `StareZoomStrength`,
    `StareDialogue`, `StareGrowth`) and the reset switches
    (`ResetAchievements`, `ResetStaringStats`); the measuring tape (`HoloTape`,
    `HoloTapeKey`), a real-size building beside her (`HoloTapeBuilding`), you at her size (`HoloTableKey`, its globe: `HoloTableThrow`), the line-up
    (`LineupKey`) and the level report (`LevelReport`)
  - `[General] Heights` – Real (default), GameAndReal or Game
  - `[PausePanel] Show`, `SizeTape`
  - `[Feel]` – the bottom-left panel; `OnlyOnChange`, `BodyTimeScale` (how fast you heat up or
    chill), `AirTemperatureOffset`, `BaseBreeze` (0 = still air), her heat
    (`HerHeatEffects`, `HerHeatModel`), her sweat (`HerSweat`,
    `BigSweatDrops`), her breath (`HerBreath`, off)
  - `[Survival]` – all off by default: `ColdEffects`, `FrostScreen`, `ColdShiver`,
    `HeatEffects` (fainting from her heat, hot footprints wear your shield down)
  - `[Bodies]` – the natural height and weight of each character and of you
    (Akipo 1.62 m / 55 kg, Red 1.72 m / 68 kg, Blue 1.70 m / 66 kg – assumptions,
    bust included; clothes and shoes are added on top), `PlayerHeight` (1.70 m)
    and `CameraFollowsHeight` (your view at that eye height)

## Building from source

Requirements: .NET SDK (any version that can build `netstandard2.1`) and a local
LethalFantasy install **with BepInEx 5** – the build references the game's own
`Assembly-CSharp.dll`, Unity and BepInEx assemblies, which are not part of this
repository.

```powershell
# 1. Tell the build where your game is
Copy-Item GamePath.props.example GamePath.props
#    then edit GamePath.props -> <LethalFantasyDir>

# 2. Build
dotnet build src\RealityCheck\RealityCheck.csproj -c Release

# 3. Release zip (needs Python)
python tools\pack.py
```

### Repository layout

```
src/RealityCheck/Plugin.cs      Settings, character bodies
src/RealityCheck/SizeMath.cs    Square–cube scaling: mass, area, strength, pressure
src/RealityCheck/Physics2.cs    Air, throws, heat and sweat, cooling, stomps, food
src/RealityCheck/Sound.cs       Loudness, hearing range, voice pitch
src/RealityCheck/Format.cs      Units and the comparison ladders
src/RealityCheck/PausePanel.cs  Pause menu tabs
src/RealityCheck/SoundPage.cs   SOUND tab
src/RealityCheck/EnvInfo.cs     Rain / Shoe / Sock / Stomach environments
src/RealityCheck/HudPanel.cs    Bottom-right panel and fun-fact popup
src/RealityCheck/FeelPanel.cs   Bottom-left: how you feel
src/RealityCheck/Climate.cs     Air temperature per map, time and environment
src/RealityCheck/Wind.cs        Wind from her movement and breath, her warmth
src/RealityCheck/HoloScale.cs   Holographic measuring tape
src/RealityCheck/HoloBuilding.cs Real-size building beside her
src/RealityCheck/HoloGlobe.cs   Small Earth with the path of her throw
src/RealityCheck/HoloSolar.cs   How far her throw gets once it leaves the Earth
src/RealityCheck/GroundMath.cs  Soil and rock mechanics, floating
src/RealityCheck/HoloTable.cs   You at her size (its shapes: HoloModels.cs)
src/RealityCheck/LevelReport.cs Mission report
src/RealityCheck/Clothes.cs     Weight of her outfit and shoes
src/RealityCheck/HudPatch.cs    Weight on the size bar
src/RealityCheck/Ui.cs          Panels, tooltips (HoverTip.cs), game hooks
src/RealityCheck/game-versions.txt  Tested game versions, copied into the release
src/LFModMenu/                  Old copy of Mod Menu, no longer released from here
tools/pack.py                   Builds the release zip
docs/MODMENU_INTEGRATION.md     How other mods show up in the MODS tab
docs/SCIENCE.md                 Calculations, limits and sources
docs/ARCHITECTURE.md            Code structure, with diagrams
```

## Notes

- This is an unofficial fan mod and is not affiliated with the LethalFantasy developers.
- No game content is included or redistributed: no game, Unity, BepInEx or
  Harmony binaries, no game art, audio or text.

## Data

The mountains of "you at her size" are cut from public-domain elevation data:
NASA SRTM and ASTER GDEM (a product of METI and NASA), and 3DEP data courtesy of
the U.S. Geological Survey.

## License

[MIT](LICENSE)

## Support

If you enjoy the game, please support its author, LadyAlice, first:
<https://www.patreon.com/cw/LadyAliceR18>.

If you'd also like to support this mod:

[![ko-fi](https://ko-fi.com/img/githubbutton_sm.svg)](https://ko-fi.com/E6Z42AUOBQ)
