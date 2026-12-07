# Tiny Wrecks — Feature Changelog

> Single source of truth for implemented gameplay, content, and backlog — auto-included via `AGENTS.md`.

## Stage 3 — Pixel Art Overhaul, 8 Vehicles, King of the Hill & Audio/VFX Juice
- **Crisp Pixel Art Visuals (`Assets/TinyWrecks/Sprites/Pixel/`):** Two-layer grayscale-paint + `#0D101A`-outlined `32 PPU` `Point`-filtered vehicle hulls (`VehicleController`), per-car wheels, dynamic suspension struts (`LateUpdate`), pixel helmet, tiled steel girders, stadium floodlight backdrop, 9-slice UI panels (`BuildStage3Master`).
- **3 New Roster Vehicles (`8` total):** Added `Forklift` (low physical steel `frontWedgeCollider` scoop), `Battle Bus` (long heavy multi-window chassis), and `Armored APC` (low-CG front-ram glacis wedge) with updated 8-car counter-pick matrix (`VehicleConfig`).
- **King of the Hill Survival Mode (`MatchManager`, `MatchHudController`):** Endless single-life enemy wave mode (`GameMode.KingOfTheHill`) with instant full-speed (`1.0x`) transitions on bot kills (slow-mo triggers only on player defeat), per-wave Sudden Death lava reset, farthest-spawn wave placement, and persistent `BestKothStreak` in `PlayerPrefs`.
- **Procedural DSP Audio & Pooled VFX:** `ArcadeAudioManager` (`44.1 kHz` SVF-filtered synth: `8` per-vehicle combustion/servo engine profiles on dual LPF-modulated P1/P2 channels scaled by `Time.timeScale`, menu car-select rev previews, 5-voice SFX pool preventing pitch crosstalk, phase-integrated crashes, resonant sawblade ring, `PlayPartSever`, 3-layer KO boom, warm fanfares, `TW_AudioMuted`), `ArenaVfxManager` (metal/saw sparks, landing/peel-out dust), and KO hit-flash + `ExplosionPool` pixel debris chunks.
- **Sawblade Part Dismemberment (`SpinningSawHazard`, `VehicleController`):** Direct saw strikes shear off wheels (`TrySeverWheel`, disables `WheelJoint2D` & strut, belly-scrape sparks, active 1-wheel axle-balance stabilizer + `1.45x` motor boost) and `Forklift`/`Armored APC` front wedges (`TrySeverFrontWedge`, swaps `brokenBodyDetailSprite`, spawns `SeveredWedge`), slinging severed parts tangentially as opponent-lethal KO projectiles with owner self-immunity (`Sawblade Pit` lowered to `y = 1.85m`).
- **Mass-Scaled Airborne Control (`VehicleController`, `VehicleConfig`):** True airborne (`_airborneTimer > 0.08s`) drops angular damping (`0.18x`) and scales pitch torque inversely by `CurrentTotalMass` (`(6.0 / CurrentTotalMass)^0.55` + `1.3x` counter-spin authority), letting light cars flip easily (`138.8°` on `Stunt ATV` vs `20.4°` on `Battle Bus` in `0.40s` freefall).

## Stage 2 — Modes, Vehicles, Arenas & Tactical AI
- **Main Menu & Match Flow:** `1P VS AI` / `2P LOCAL` toggle, `RANDOM` or manual car/arena cycling, `MENU (ESC)` pause-free exit, `REMATCH` & `MAIN MENU` on Winner screen (`MatchManager`, `MatchHudController`, `Assets/Scenes/TinyWrecksArena.unity`).
- **5 Distinct Vehicles (`Assets/TinyWrecks/Configs/`):** `Dune Buggy`, `Monster Truck`, `Formula Racer`, `Heavy Rig`, `Stunt ATV` using `VehicleConfig` + `VehicleVisualStyle` silhouettes on shared `Vehicle_Buggy.prefab`.
- **4 Hazard Arenas (`Assets/TinyWrecks/Prefabs/Arenas/`):** `Classic Stadium`, `Sawblade Pit` (`SpinningSawHazard` oscillating saw), `Island Bridge` (open edges over always-active acid sea), `Halfpipe Dome` (curved quarter-pipe walls).
- **Tactical Counter-Pick AI:** `AiDriverController` state machine (`StalkWait`, `FeintBait`, `RampAmbush`, `WallVault`, `CounterBackstep`, `FullStrike`) + `VehicleConfig.EvaluateMatchupAgainst` stances: `+1` `BOT - AGGRO` (presses counter-picks, Formula wedges flat at `0°`), `-1` `BOT - TRICKY` (kites `5.8–7.6m`, baits, wall-vaults, punishes `|angle| > 22°`), `0` `BOT` (neutral).
- **Physics & Input Polish:** 2D gravity `-12.5` (`ProjectSettings/Physics2DSettings.asset`), jitter-free `HeadWobble2D`, last-pressed key priority (`MatchInputRouter`), `1P` arrows+`A/D` (`SoloModeArrowsControlP1`, P2 touch hidden) vs `2P` `A/D` + `Arrows`, `1280x720` resizable window (`Esc` quit).

## Stage 1 — Core Prototype
- **One-Hit KO Loop:** Instant helmet knockouts (`DriverHead`), `ExplosionPool` burst, `0.2x` slow-mo, `DynamicArenaCamera` shake, `5`-star scoring, and `~15s` Sudden Death rising liquid (`KillHazard`, `ArenaController`).
- **2D Drivetrain & Controls:** Sibling-`Rigidbody2D` `WheelJoint2D` suspension (`VehicleController`), multi-touch `HoldButton` + New Input System bindings.

## Backlog / Not Yet Implemented
- **Music & Audio Mix:** Add optional procedural/looping arcade chiptune BGM track alongside existing procedural SFX.
- **Android Polish & Release:** Safe Area UI padding, fixed landscape lock, target FPS configuration, and APK/AAB build verification.
