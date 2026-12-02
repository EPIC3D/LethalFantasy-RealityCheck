# Handoff – Hunt mode (hide and seek)

For: the next Claude session on this repo. Status: **idea only, nothing implemented** (2026-12-01).
User communicates in Hungarian; code and in-game text English only. Commit/push only when asked.
Decompiled game: `D:\dev\LethalFantasy-TTS\.decompiled\all_103.cs`. Game: `D:\dev\beta_1.0.3`.

## Scope

**A separate mod** (user, 2026-12-01) – its own BepInEx plugin and repo/folder, not part of RealityCheck.
Its settings show up in LF Mod Menu automatically (bool / enum / ranged numbers in its BepInEx Config).
Reuse patterns from RealityCheck where handy (own host GameObject with DontDestroyOnLoad, Harmony
patches with try/catch), but no code dependency between the two.

## The user's flow

Hunt mode → Hide and seek → Line-of-sight checks → Search → (back to patrol)

## Building blocks already in the game (found by name, not yet read in detail)

- Behaviour state machines: `GiantessBehaviourState<T>` with public `T state`, `stateTime`, `State(newState)`.
- Chasing the player: `GiantessBehaviourAngerStomp`, `GiantessBehaviourAngerJump`
  (states Turning, ChasePlayer, JumpPlayerStart, JumpingPlayer, BigJumpStart, BigJumping, HoldFoot,
  ReturnFootToIdle; `DetermineAttack()`), `GiantessBehaviourEndGameChase`.
- Walking: `GiantessBehaviourCasualWalking`, `GiantessBehaviourStompWalking`, `GiantessBehaviourEventLocation`
  (probably "go to a place" – check how the destination is set).
- Detection: `giantess.stareCheck.IsWithinView()` (StareCheck.StareResult), `Armature.PlayerDetectionCheck()`.
- Anger / growth hooks: `growth.AddAnger/RemoveAnger/AddNutrition/UpdateScaleGrowth`,
  `GiantessBehaviourIdleDialogue.Instance.DirectRequestDialogue(IdleType)`.
- Player hiding cues: `PlayerDriver.underRoof`, shrinking (`Plugin.PlayerScale()`), houses.
- The user's other mod LethalFantasy-HandleWithCare (LFPoke, `D:\dev\LethalFantasy-HandleWithCare`)
  already changes giantess behaviour – look there for how behaviours are switched safely.

## Proposed plan (agreed in principle, not started)

1. **Probe (cheap):** how `GiantessAI` picks/switches behaviours, how a walk gets a target position.
2. **First playable:** Mod Menu toggle `HuntMode`; line of sight = raycast from her eyes (head/headFront)
   to the player's camera, with a view cone and distance, blocked by buildings/terrain/trees, harder
   under a roof or shrunk; seen → reuse the anger chase; lost → remember last-seen point and walk there.
3. **Polish:** look around at the last-seen point, check nearby houses, a suspicion meter, her own
   dialogue lines while searching (only existing game lines), then back to patrol.

## Open questions for the user

- When she finds you: stomp, pick you up, or just a "caught" banner and a new round?
- One giantess hunting, or several at once?
- Release: after 0.4.0 (snow cover) – the user's weekly budget matters; keep rounds batched.
