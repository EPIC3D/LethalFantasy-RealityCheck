# The science behind RealityCheck – calculations and sources

How RealityCheck gets its numbers. Everything is an estimate: well-known scaling
laws applied to the game's characters, with rough reference values. Good for the
order of magnitude, not for engineering.

## Scale factor

`k = height / natural height` (Akipo 1.62 m, Red 1.72 m, Blue 1.70 m by default).

| Quantity | Scales with | Example at k = 15 (24 m) |
| --- | --- | --- |
| Lengths (foot, finger, step) | k | ×15 |
| Areas (skin, sole) | k² | ×225 |
| Volume, mass | k³ | ×3375 |

Body surface at natural size: Mosteller, `√(height_cm · mass_kg / 3600)` m².

## Real (R) and fantasy (F)

Both keep her cells the size of ours – there are just more of them.

| | (R) real | (F) fantasy |
| --- | --- | --- |
| Metabolism, heat, food | Kleiber: ∝ M^0.75 → k^2.25 | every cell like ours: k³ |
| Muscle force, lifting | ∝ cross-section: k² | k³ |
| Throwing speed | constant: muscle work ∝ mass (Borelli, like the jump) | k |
| Walking speed | Froude number: `v = √(Fr · g · leg)`, Fr ≈ 0.25 → √k | k |

## Limits

| Limit | Formula | Where it fails (Akipo, Earth) |
| --- | --- | --- |
| Bones | walking femur stress 25 MPa · k, cortical bone ~170 MPa | ~11 m |
| Ground | pressure `M·g / (2 · sole area)` ∝ k, against layered ground (see below) | ~18 m (sinks > 5 cm) |
| Heart → brain | `90 mmHg + ρ_blood · g · 0.19 · height` (giraffe ~300 mmHg) | ~14 m |
| Heat (F) | walking 130 W/m² · k vs. best-case cooling ~800 W/m² (dry + sweat) | ~11 m |
| Heat (R) | 130 W/m² · k^0.25 | ~12 km |
| Reaction | `0.2 s + (3 · 0.15 m · k + 0.9 · height) / 60 m/s` (thinking, three times through the brain, down to the foot; an estimate) vs. one real step ∝ √k | ~300 m |

Wading (R): the water piles up `v² / 2g` high at her legs, ~7% of her height; a tsunami runs at `√(g · 4 km)` ≈ 200 m/s.

Brain power: 20 W · k^2.25 (R, Kleiber) or · k³ (F, every cell like ours).

Bone, ground and blood loads are proportional to `g · k`, so in lower gravity the
limits rise by `1/g` (Mars, 0.38 g: ×2.6). The load feels Earth-like when
`g · k = 1`.

The "largest possible" size shown in game is 90% of the bone limit.

## Sinking into the ground

Standing still on both feet. A typical ground is assumed: topsoil to 0.3 m, firm
clay to 3 m, dense gravel to 20 m, weathered rock to 60 m, then jointed granite.

- **Soil:** Terzaghi/Vesic bearing capacity,
  `q = c·Nc·sc·dc + σ·Nq·sq + ½·γ·B·Nγ·sγ` (σ = weight of the ground above the
  sole, B = sole width; clay undrained, 50 kPa; gravel φ = 38°, grains crushed
  above ~50 MPa).
- **Rock:** Carter–Kulhawy lower bound with the Hoek–Brown strength,
  `pA = σ + σci·(mb·σ/σci + s)^a`, `q = pA + σci·(mb·pA/σci + s)^a`; granite
  150 MPa, GSI 75. It grows with depth, so she always stops somewhere.
- **Layers:** the ground gives way about one sole width deep; the layers in that
  zone are averaged by thickness, weak ones counting the most (harmonic mean).
  A simplification of ours, as is the bounded elastic compression added on top.
- **Shoes:** thin heels carry on a small area until they have gone in; then the
  whole sole carries. That she would topple is ignored.
- **Liquids:** Archimedes, `share under = 985 / ρ`, with the body's volume by
  height from de Leva (1996). Quicksand (1900 kg/m³): up to the waist, lava
  (2600): up to the hips – at any size.

## Air, heat and sound

- **Atmosphere:** International Standard Atmosphere (ISO 2533) for temperature
  and pressure with height; oxygen partial pressure for breathing.
- **Heat balance:** heat made vs. convection/radiation (~100 W/m² at 15 °C,
  thinner with height) plus sweat evaporation.
- **Radiant warmth:** Stefan–Boltzmann, `q = ε·σ·(T_skin⁴ − T_air⁴)`, with a
  view factor `0.5 · (r/x)²` for distance x.
- **Air warmed by her heat:** `ΔT = P / (ρ · c_p · v · A)`, A = her front area.
- **Sound:** spherical spreading (−6 dB per doubling of distance), air
  absorption, thinner air at height; voice pitch ∝ 1/k.
- **Throws:** quadratic air drag, integrated step by step with air density
  changing with height, over a round Earth; above 100 km the ball follows a
  Kepler ellipse, and only comes back if it is slower than the escape speed.
- **Her rain:** the sweat she evaporates (`W / L`, L = 2.43 MJ/kg) rises in her
  plume and falls back on a circle of radius `max(1 km, her height)`:
  `mm/h = (W / L) · 3600 / (π · R²)`. Below 0 °C it falls as snow. Sweat that
  cannot evaporate drips off; a step shakes a short shower off her legs.
- **Her sweat:** she sweats only what her heat balance needs, up to the
  evaporation limit of her skin; her core temperature follows
  `ΔT = (P_made − P_lost) · dt / (c_body · m)`.
- **Footprints:** crushing the ground turns the step's work into heat,
  `ΔT ≈ p / (ρ·c)` with rock/soil `ρ·c ≈ 2.2 MJ/(m³·K)`; a print cools in
  minutes when small, up to half an hour when huge.
- **Her body as warm spheres:** each body part (and each toe) is a 34 °C sphere
  of a fixed share of her height; their view factors add up for her radiant
  warmth on you.
- **Fires:** the anvil forge (~600 W/m² at 1 m) and the cauldron (~350 W/m²)
  fall off with `1 / d²`.
- **Your body:** heat made ∝ k^2.25 (activity from your stamina bar, up to
  ×6 when it runs empty), lost over skin ∝ k², stored in a body ∝ k³ – a
  shrunk you chills and warms like a mouse.

## Fun facts (not used in the calculations)

- **Bigger cells instead of more:** oxygen diffusion time `t = r² / (2D)`,
  D ≈ 2·10⁻⁹ m²/s, cell radius 5 µm · k.
- **Bigger atoms:** same charge spread over a bigger cloud → bonds ∝ 1/k, energy
  levels ∝ 1/k². Real-world analogue: Rydberg atoms.
- **Own gravity:** her volume treated as a ball, `g = G·M / r²`, escape speed
  `√(2·g·r)`. Centre pressure `P = (2π/3) · G · ρ² · R²`; soft tissue
  (~100 kPa) gives way at ~53 km thickness (~360 km tall).
- **Eyes:** same f-number → same brightness per cell; point-like stars ∝ pupil
  area (k²). Not sharper: the lens flaws scale with the eye, so the blur keeps
  the same angle. She notices you at ~3 arcmin standing still, at ~1 when you move.
- **Smell:** ~6 million smell cells (human) · k², bloodhound ~300 million.
- **Touch:** your weight to her is `M_you / k³`; below ~5 mg it is not felt.

## Further reading

- P. de Leva, "Adjustments to Zatsiorsky-Seluyanov's segment inertia
  parameters", *Journal of Biomechanics* 29 (1996).
- F. H. Kulhawy & J. P. Carter – bearing capacity of foundations on rock masses
  (1992); E. Hoek & E. T. Brown – the rock mass failure criterion.

- Galileo Galilei, *Two New Sciences* (1638) – the square–cube law and why
  giants would need thicker bones.
- J. B. S. Haldane, "On Being the Right Size" (1926) – a short, classic essay.
- M. Kleiber, "Body size and metabolism", *Hilgardia* (1932) – the ¾-power law.
- T. McMahon & J. T. Bonner, *On Size and Life* (1983).
- K. Schmidt-Nielsen, *Scaling: Why Is Animal Size So Important?* (1984).
- A. A. Biewener, "Biomechanics of mammalian terrestrial locomotion",
  *Science* (1990) – how bone stress limits large animals.
- R. McN. Alexander – papers and books on animal gaits and the Froude number.
- P. M. Sander et al., "Biology of the sauropod dinosaurs: the evolution of
  gigantism", *Biological Reviews* (2011).
