# Handoff – Snow cover (RealityCheck 0.4.0)

For: the next Claude session on this repo. Status: **design agreed, nothing implemented** (2026-12-02).
User communicates in Hungarian; code and in-game text English only. Commit/push only when asked.
Game: `D:\dev\beta_1.0.3` – **Unity 2022.3.62, URP** (UnityPlayer.dll 2022.3.62.4911901).

## Scope

**3D snow (step 2, real thickness) will be a separate mod named LetItSnow** (user, 2026-12-02) – its
own BepInEx plugin. It **must work with RealityCheck's temperature model** (user, 2026-12-02): her
heat, the air temperature where you are, snowfall (`Precip.Snow`/rate), steam, glowing prints.
Proposed: soft dependency (`[BepInDependency(RealityCheck GUID, SoftDependency)]`) + a small, stable
public static API in RealityCheck (e.g. `RealityCheck.Climate`: AirTempAt(pos), HeatAt(pos),
SnowRate, IsSnowing, step/contact events), read by LetItSnow via reflection or a direct reference.
Without RealityCheck LetItSnow is **passive** (user, 2026-12-02): no fallback model, it does nothing. Open: does the step 1 white projection stay in
RealityCheck (0.4.0) or also move to LetItSnow?

## What the user wants (2026-12-02)

1. **Where:** ground and houses (roofs). Anything covered from above (projected from the sky) gets
   no snow – but the edge must be soft, as if snow had been blown in under open places.
2. **Look:** step 1 is just a white projection. Real geometry (thickness) is wanted later if feasible.
3. **Melting:** footprints and her heat melt it away (it disappears); it may regenerate from fresh
   snowfall when conditions allow (below freezing + `Precip.Snow`).
4. Unity Editor for shader bundles: user is installing it (needs exactly 2022.3.62 + matching URP).

## Core idea: one snow-depth map around the player

- **Occlusion:** an orthographic top-down camera (depth only) over an area around the player →
  height map of "what is hit first from above". A point gets snow only if its surface height ≈ that
  height (it is the top). Blur the mask (a few metres) → soft "blown-in" edges.
- **Depth map** (R float texture, same area, scrolls with the player): grows with snowfall rate,
  `0` where occluded. Melt stamps: footprints (`StepHook` + `Footwear` contact area), her body heat
  near her (reuse `Steam`/`Glow` heat data), glowing prints. Regrowth = snowfall adds depth again.
- **Step 1 – white:** shader samples mask × depth → blends to white on surfaces facing up (normal.y).
- **Step 2 – geometry:** a grid mesh draped on the top-surface height map, raised by depth
  (vertex displacement from the same texture; no tessellation needed). Footprints become real dents.

## Interaction: visual only (user, 2026-12-02)

Characters, objects, her body/heat press into or melt the depth map (stamped from their positions and
bounds); feet/objects visually sink because the snow mesh is lower there. No colliders on the snow,
no slowdown, no physics effect on anyone. Gameplay stays unchanged for now; a player slowdown in deep
snow is a possible later idea (optional, off by default).

## Rendering options (decide in the probe)

- **A (preferred, needs bundle):** own URP shader built in Unity 2022.3.62 → AssetBundle loaded by the
  plugin. Either a decal/projector-style volume or the draped mesh from step 2.
- **B (no bundle, try first):** URP `DecalProjector` – only works if the game's URP renderer has the
  Decal feature and the decal shader is in the build; check via reflection. Or a draped mesh using a
  built-in URP Lit material (white) with per-vertex alpha – possible but coarse.

## Probe first (cheap)

- Terrain: Unity `Terrain` or meshes? Layers of ground/buildings/trees (for the top-down camera mask).
- URP asset/renderer data: is `DecalRendererFeature` present? Which shaders are in the build?
- Where `Precip.Snow` / temperature come from (`FeelPanel`) – reuse for accumulation rate.

## Open points

- Area size / resolution around the player (e.g. 200 m at 0.25 m/texel) vs. her scale up to 23 040 m.
- Does snow on her body matter? (Not requested – skip.)
