# Scale survey: the game's metre versus its world (beta 1.0.3, 2026-12-21)

## Summary
The game builds its world in true metres (1 Unity unit = 1 m). The size number it shows for a giantess
is about **1.6× too large** compared with that world. It comes from `Giantess.GetScaleInMeters`:
`scale × LootZoneManager.meterPerScale`, where `meterPerScale` is 30. The lobby has no LootZoneManager,
so the mod uses the same default, 30.

## Measurements
| What | Measured | Method |
|---|---|---|
| House doors (`HouseDoor_01/02`) | 0.97–0.99 × **2.08** units | MeshRenderer bounds, village map |
| Player camera above the ground | **1.58** units | `Camera.main` y minus the ground raycast under the player |
| Player camera above the player origin | 1.49–1.50 units | the origin sits ~8 cm above the ground |
| Player height (derived) | **~1.70 m** | eyes at ~0.93 of a person's height |
| Akipo, game "90 m" (scale 3) | head **52.0–52.7** units → ~56 m | head bone height / 0.93 |
| Akipo, lobby "24 m" (scale 0.8) | head 13.95 units → ~15 m | same |
| Game metres per unit, from her | **1.59–1.62** | `HeightOf / (head / 0.93)` |

The F9 Lineup check (`Lineup.cs`) supports this. It copies the models in their standing rest pose,
without shoes or hats, and scales them to their natural heights (Akipo 1.62–1.64, Solana 1.72, Selena 1.70 m).
They then stand plausibly beside the 2.08 m door outline and the player's 1.58 m eye line.

## Consequences
- Real height ≈ game height × **0.62**. This is about 18.3–19.4 real metres per scale unit instead of 30.
- Examples:
  - a game "90 m" is ~56 m;
  - the game's minimum at the start of a mission (90 m) is ~56 m;
  - the 23 040 m cap is ~14.3 km;
  - a game "1.64 m" is ~1.02 m to the player.
- Weights computed from the game number are about 4× too large, because they scale with the cube (1.6³).

## What RealityCheck does now
- `TrueScale.cs` holds her standing height per scale unit: Akipo 19.35, Solana 18.3, Selena 18.35
  (whole barefoot models, F9 log of 2026-12-23). Until 0.6.0 it was
  measured in the game, which depended on her footwear: with heels the legs or feet are parts named after the shoe and were left out
  (11.5 for Akipo, 17.1 for Solana).
  Check them again if the game changes its models.
- `[General] Heights`:
  - `Game` shows the game's number only;
  - `GameAndReal` shows "(real 56 m)" on the size bar;
  - `Real` (default) puts the real number on the size bar and in every comparison, through `Plugin.HeightOf`.
- HoloTable (J) and Lineup (F9) always use true units.
- `[Bodies] PlayerHeight` now defaults to 1.70 m, the game's player.
- `[Bodies] CameraFollowsHeight` moves the camera to that height's eyes. It adds one multiplier to the
  game's `cameraLocalPositionYModifier` stat.

## Open
- The cause is unknown. `meterPerScale = 30` looks hand-picked and was probably never checked against
  the doors, because at 90 m and above nobody can tell by eye. This is worth asking the developer.
- Is the ratio the same for every character model? Yes, nearly: Solana 18.3, Selena 18.35 m per scale unit (`[TrueScale]` log).

## Feet (measured on the bare models, F9 line-up)
| Model | Foot length / height | Width / length | At natural height |
|---|---|---|---|
| Akipo | 0.129 | 0.38 | 20.8 × 7.8 cm |
| Solana, Selena | 0.120 | 0.41 | 20.4–20.7 × 8.3–8.5 cm |

An average person is 0.152, so the models have stylised small feet. The mod now uses the measured values (`Plugin.BodyOf`).
