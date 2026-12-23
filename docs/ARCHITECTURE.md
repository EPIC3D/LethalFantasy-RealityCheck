# Code structure

How the code of this repository fits together, for anyone who wants to read or change it.
The diagrams show the main connections, not every call. State: RealityCheck 0.7.0, Mod Menu 0.3.0.

An arrow means "calls" or "reads from", unless its label says otherwise.

## Overview

```mermaid
flowchart TB
    Game["LethalFantasy<br/>(Unity game)"]

    subgraph RC["RealityCheck"]
        direction TB
        Hooks["Harmony hooks"]
        Host["Host object<br/>components with their own Update"]
        Show["What you see<br/>panels, holograms, reports"]
        Feel["What you feel<br/>heat, cold, wind, quakes"]
        Model["Calculations<br/>SizeStats"]
        Base["Settings, bodies, true heights<br/>Plugin, TrueScale"]
        Api["Api<br/>public, for other mods"]
    end

    Menu["LFModMenu<br/>MODS settings tab"]
    Snow["LetItSnow<br/>(separate mod, optional)"]

    Game -->|"game events"| Hooks
    Game -->|"every frame"| Host
    Hooks --> Show
    Hooks --> Feel
    Host --> Show
    Host --> Feel
    Show --> Model
    Feel --> Model
    Show --> Base
    Feel --> Base
    Api --> Feel
    Snow --> Api
    Menu -.->|"lists the settings of every mod"| Base
```

The two plugins do not reference each other: the Mod Menu finds settings through BepInEx
(see [MODMENU_INTEGRATION.md](MODMENU_INTEGRATION.md)).

## How the game drives the mod

The plugin's own object gets no `Update` calls in this game, so there are two ways in:
hooks on the game's methods, and a separate `RealityCheck_Host` object created in `Plugin.Awake`.

```mermaid
flowchart LR
    GameUI["GameUI.Update"] --> GameUiTick["GameUiTick (Ui.cs)"]
    GameUiTick --> HudPanel["HudPanel<br/>corner panel, popups"]
    GameUiTick --> FeelPanel["FeelPanel<br/>how you feel"]
    GameUiTick --> EnvInfo["EnvInfo<br/>sweat sampling"]
    PauseMenu["PauseMenu.Update"] --> PauseMenuTick["PauseMenuTick (Ui.cs)"]
    PauseMenuTick --> PausePanel["PausePanel<br/>pause menu tabs"]
```

These two run every frame and drive the panels. The other hooks:

| Game method | Hook | What it does |
| --- | --- | --- |
| `Giantess.GetSizeUIParameters` | `HudPatch` | Height and weight on the size bar |
| `PauseMenu.UpdateGtsArt` | `PauseRuler` | Tape beside her picture |
| `DialogueManager.SetupNextString` | `DialogueFacts` | Replies to her lines, shown by `HudPanel` |
| `Armature.PlayFootstepImpactSound` | `StepHook` | Warm footprint, kept by `FeelPanel` |
| `Armature.PlayFootstepImpactSound` | `StepSoundDelay` (QuakeDelay.cs) | Far steps are heard late |
| `Armature.PlayFootstepScreenShake` | `QuakeDelay` | Far steps are felt late |
| `GiantessBehaviourStompLeyline.BehaviourUpdate` | `LeylineStomp` | Heat of her leyline stomp, to `FeelPanel` |
| `PlayerDriver.DamagePlayer` | `StompHit` | Burst of heat when she steps on you, to `FeelPanel` |
| `PotionItem.OnUseInteract` | `PotionCure` | A potion resets your body temperature |
| `PlayerDriver.GetCameraLocalPositionTarget` | `EyeHeight` | Camera at your eye height |
| `ScoreManager.OnComplete`, `OnDeath` | `LevelReport.cs` | Mission report |

Components on the host object:

| Component | What it does | Key |
| --- | --- | --- |
| `HoloScale` | Holographic measuring tape | H |
| `HoloTable` | You at her size | J |
| `Lineup` | Giantesses at natural size | F9 |
| `StareZoom` | Staring zoom | Q, wheel button |
| `LevelReport` | Counts during the mission, shows the report | |
| `JumpWatch` | Notices her jumps and landings | |
| `Mushroom` | Edible mushrooms | |
| `Steam`, `Glow`, `SweatDrops` | Steam, glowing footprints, sweat drops | |
| `Shiver` | Trembling view when you are cold | |
| `BodyProbe` | Developer tool: measures the models (off by default) | F8 |

## From her size to a number on the screen

```mermaid
flowchart TB
    Scale["Giantess.scale"] --> Height["Plugin.HeightOf"]
    TrueScale["TrueScale<br/>real metres per scale unit"] --> Height
    Clothes["Clothes<br/>weight of her outfit"] --> Body
    Config["Settings"] --> Body["Plugin.BodyOf<br/>natural height, weight, feet"]
    Height --> Stats
    Body --> Stats

    Stats["SizeStats, one partial class in four files<br/>SizeMath.cs: square-cube law<br/>Physics2.cs: air, throws, heat, stomps<br/>Sound.cs: loudness, hearing<br/>GroundMath.cs: sinking, floating"]

    Stats --> Fmt["Fmt (Format.cs)<br/>units, comparisons"]
    Fmt --> Screen["Panels, tapes, holograms"]
```

Arrows here follow the data. The formulas and their sources are in [SCIENCE.md](SCIENCE.md); why the
game's own height number is not used by default is in [SCALE_SURVEY.md](SCALE_SURVEY.md).

## Panels and holograms

```mermaid
flowchart TB
    subgraph Panels["Panels"]
        PausePanel --> SoundPage["SoundPage<br/>SOUND tab"]
        PausePanel --> HoverTip["HoverTip<br/>tooltips"]
        PausePanel --> StareLabel["StareLabel<br/>staring line"]
        HudPanel --> Stare["Stare<br/>staring meter, achievements"]
        HudPanel --> AchSound["AchSound<br/>achievement sound"]
        StareZoom --> Stare
    end

    subgraph Holo["Holograms"]
        HoloScale["HoloScale (H)"] --> HoloBuilding["HoloBuilding<br/>real-size building, with H and J on"]
        HoloTable["HoloTable (J)"] --> HoloModels["HoloModels<br/>low-poly shapes"]
        HoloTable --> HoloGlobe["HoloGlobe<br/>small Earth, her throw"]
        HoloTable --> HoloSolar["HoloSolar<br/>throws that leave the Earth"]
        HoloBuilding --> HoloModels
    end
```

`HoloTable` is rebuilt only when something it shows has changed.

## Heat, cold and wind

`FeelPanel` is the centre: it keeps your body temperature, her footprints and the air around you.

```mermaid
flowchart LR
    Climate["Climate<br/>air by map and time"] --> FeelPanel
    Hearth["Hearth<br/>forge, cauldron"] --> FeelPanel
    Wind["Wind<br/>her movement and breath"] --> FeelPanel
    Footwear["Footwear<br/>what her shoes hold back"] --> FeelPanel
    Steps["StepHook, LeylineStomp,<br/>JumpWatch, StompHit"] --> FeelPanel
    Cures["PotionCure, Mushroom"] --> FeelPanel

    FeelPanel(["FeelPanel"])

    FeelPanel <--> Precip["Precip<br/>rain or snow from her sweat"]
    FeelPanel --> Shiver
    FeelPanel --> ColdEffects["ColdEffects<br/>slower, frost, death"]
    FeelPanel --> Effects["Steam, Glow, SweatDrops"]
    FeelPanel --> LevelReport["LevelReport<br/>coldest and hottest"]
    FeelPanel --> Api["Api"] --> LetItSnow["LetItSnow"]
    LetItSnow -.->|"extra cold (ExternalOffsetC)"| Climate
```

Arrows here follow the data too.

## LFModMenu

| File | What it does | Hook |
| --- | --- | --- |
| `Plugin.cs` | Its own settings | |
| `ModsTab.cs` | Builds the MODS tab from every plugin's settings | `Settings.Start` |
| `PauseInfo.cs` | The `Plugins:` line in the pause menu | `PauseMenu.UpdateDebugTextMesh` |

## Where to change what

| To change | Look in |
| --- | --- |
| A setting or a natural body | `Plugin.cs` |
| A formula | `SizeMath.cs`, `Physics2.cs`, `Sound.cs`, `GroundMath.cs` |
| A comparison ("like a …") or a unit | `Format.cs` |
| A line in the pause menu | `PausePanel.cs`, `SoundPage.cs` |
| A hologram's shape | `HoloModels.cs` |
| What other mods can read | `Api.cs` |
