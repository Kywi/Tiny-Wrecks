# Tiny Wrecks — Project Rules & Architecture (`AGENTS.md`)

## 1. Project Overview & Communication Style
- **Tiny Wrecks** is a 2D arcade vehicle brawler (`1P vs AI` and local `2P`) targeting Android, with full desktop keyboard support for PC testing.
- Engine & stack: **Unity 6 (`6000.6.12f1`, 2D URP)**, **New Input System** (`activeInputHandler: 1`), **TextMesh Pro**, **uGUI**.
- Communicate with the user in **Ukrainian**, concisely and to the point.
- Format referenced project files in responses as clickable `file:///` Markdown links resolved from the active workspace root.

### Core Gameplay Rules
- **No HP, levels, or upgrades:** strictly instant one-hit knockouts when a driver's helmet (`DriverHead`) hits the opponent's vehicle, arena floor/walls/ramps, or hazards (`KillHazard`, `SpinningSawHazard`). Own chassis and wheels never kill the driver (`Physics2D.IgnoreCollision` + `OwnerVehicle` check).
- Knockout feedback: explosion burst (`ExplosionPool`), brief slow-motion (`0.2x`), camera shake (`DynamicArenaCamera`), `+1` star to the opponent, and quick round auto-restart.
- **Pacing:** first to `5` stars wins (`MatchConfig.starsToWin = 5`); after `~15s` **Sudden Death** activates (rising lava or acid sea).
- **Never add an artificial jump when pressing Left+Right simultaneously.** `MatchInputRouter` resolves overlapping inputs via last-pressed priority (`ResolveAxis`); air time must come purely from physics, suspension, ramps, walls, and hazards.

---

## 2. Unity Editor & Unity CLI (`com.unity.pipeline`) Workflow

### Opening & Connecting to the Editor
- **Do NOT launch `unity open` or `Unity.exe` from the agent terminal during interactive development.** On Windows, agent shells run inside an isolated background desktop (`MainWindowHandle == 0`), which makes any agent-launched Editor invisible on the user's monitor and locks `Temp/UnityLockfile`.
- The user opens the project via **Unity Hub**, and the agent connects to that live window through the local `com.unity.pipeline` server.
- Invoke the Unity CLI via `unity` (if on `PATH`, or `%LOCALAPPDATA%\Unity\bin\unity.exe` on Windows / standard install path on macOS/Linux) from the project root, or always pass:
  `--project-path "<workspace-root>" --caller plugin --skill unity-pipeline` on every `unity command` call.

### Fast Iteration Loop (No Long Builds)
- Keep Editor background ticking enabled during sessions:
  `editor set_auto_tick -- --enabled true`
- Do not build `.exe` / `.apk` binaries unless explicitly requested — test and showcase changes immediately in **Play Mode** inside the user's open Editor:
  1. `editor.playmode stop` (if playing) -> `status --until-ready`
  2. Edit C# scripts or configs
  3. `script recompile` -> `status --until-ready` -> verify `script recompile_status --format json` and `console status --format json` (`0` errors)
  4. `editor.playmode start` -> `status --until-ready` -> `editor focus` (leave Play Mode running so the user can test right away).
- **Never call `console clear`.**
- **Never leave temporary debug logs or verification scripts inside `Assets/`.**

### Authoring Scenes, Prefabs & Assets
- **Do NOT hand-edit `.unity`, `.prefab`, or complex YAML files.** Perform scene, UI, prefab, and serialized field updates via Unity CLI commands or C# Editor scripts placed in `AgentScripts/` (outside `Assets/`), executed via:
  `script run -- --file AgentScripts/<File>.cs --entry <Type.Method>`
- In scene builder scripts, always call `EditorSceneManager.NewScene(..., NewSceneMode.Single)` **before** loading assets with `AssetDatabase.LoadAssetAtPath(...)`, otherwise `NewScene` unloads unreferenced asset handles.

---

## 3. Unity 6.6 & 2D Physics Conventions
- **Unity 6 (`6000.6.12f1`) API:**
  - Use `Rigidbody2D.linearVelocity`, `linearDamping`, and `angularDamping` (not deprecated `velocity` / `drag`).
  - Use `Object.FindAnyObjectByType<T>()` (avoid `FindFirstObjectByType`, which triggers `CS0618`).
- **Input (`UnityEngine.InputSystem`):**
  - Use New Input System only (`Keyboard.current`, `InputSystemUIInputModule`). Never use legacy `UnityEngine.Input`.
  - In `1P VS AI` (`SoloModeArrowsControlP1 = true`), P1 on PC responds to both `A/D` and `Left/Right Arrows`, and P2 touch buttons are hidden.
  - In `2P LOCAL`: `A/D` (plus left touch buttons) control P1; `Left/Right Arrows` (plus right touch buttons) control P2.
- **2D Physics & Vehicle Construction (`VehicleController` + `HeadWobble2D`):**
  - Global 2D gravity is tuned to **`(0, -12.5)`** in `ProjectSettings/Physics2DSettings.asset`.
  - `Vehicle_Buggy.prefab` has **no** `Rigidbody2D` on its root; all 4 rigidbody parts (`Chassis`, `RearWheel`, `FrontWheel`, `DriverHead`) are direct siblings under the root with `localScale = Vector3.one` so `WheelJoint2D` and `HingeJoint2D` never distort.
  - Per-archetype chassis/wheel scaling and silhouette accents live on visual-only child `SpriteRenderer` objects (`BodyVisual`, `FrontAccent`, `RearAccent`, `DriverTorso`, `WheelVisual`) with **no `Collider2D`**, guaranteeing that rollovers onto the roof expose `DriverHead` to the ground.
  - Wheel drive motors use `wheelMotorSign = -1f` so axis `+1` accelerates wheels rightward (`+X`).
  - `HeadWobble2D` computes spring torque in radians (`Mathf.Deg2Rad`) scaled by neck-pivot inertia (`headRb.inertia + m * d^2`) with implicit damping (`1 + 2*zeta*omega*dt + omega^2*dt^2`, `headRb.angularDamping = 6.0`, `gravityScale = 0.35`) to eliminate high-frequency helmet jitter.

---

## 4. Architecture & Folder Layout
- **`Assets/Scenes/TinyWrecksArena.unity`** — single persistent scene (Main Menu, in-game HUD, dynamic camera, and multi-round loop without scene reloads).
- **`Assets/TinyWrecks/Scripts/`** (`TinyWrecks.Runtime.asmdef`):
  - `Config/` — `Palette.cs`, `MatchConfig.cs`, `VehicleConfig.cs` (physics, geometry, `VehicleVisualStyle`, counter-pick matrix `countersVehicles` / `counteredByVehicles`).
  - `Vehicles/` — `VehicleController.cs`, `DriverHead.cs`, `HeadWobble2D.cs`.
  - `Arena/` — `ArenaController.cs`, `KillHazard.cs`, `SpinningSawHazard.cs`.
  - `Input/` — `HoldButton.cs` (pointerId-tracked multi-touch), `MatchInputRouter.cs`.
  - `Gameplay/` — `MatchManager.cs`, `AiDriverController.cs`, `DynamicArenaCamera.cs`, `ExplosionPool.cs`.
  - `UI/` — `MatchHudController.cs`.
- **`Assets/TinyWrecks/Configs/`** — `DefaultMatchConfig.asset` and 5 vehicle configs: `BuggyConfig`, `MonsterTruckConfig`, `FormulaConfig`, `HeavyTruckConfig`, `StuntBikeConfig`.
- **`Assets/TinyWrecks/Prefabs/`** — universal `Vehicle_Buggy.prefab` and arena prefabs under `Arenas/`: `Arena_ClassicStadium`, `Arena_SawbladePit`, `Arena_IslandBridge`, `Arena_HalfpipeDome`.
- **`AgentScripts/`** — Editor-only builder and verification scripts outside `Assets/` (`BuildStage2Content.cs`, `WireCounterPicks.cs`, etc.).

### AI & Counter-Pick Stances
- `AiDriverController` runs a tactical state machine (`StalkWait`, `FeintBait`, `RampAmbush`, `WallVault`, `CounterBackstep`, `FullStrike`) with aerial dodging, cliff/saw awareness, and 3 matchup stances from `VehicleConfig.EvaluateMatchupAgainst`:
  - **`+1` (`BOT - AGGRO`)** — AI counters player: relentless `FullStrike` pressure and quick re-rams (`Formula Racer` keeps pitch flat at `0°` to wedge tall trucks).
  - **`-1` (`BOT - TRICKY`)** — player counters AI: wide kiting (`5.8–7.6m`), bait feints, early `WallVault` escapes, and surgical punishes (`|angle| > 22°`).
  - **`0` (`BOT`)** — neutral matchup with balanced tactical variety.

### Extending Content
- **New vehicle:** create a `VehicleConfig` asset (`Create -> TinyWrecks -> Vehicle Config`), pick a `visualStyle` (or extend `VehicleVisualStyle` + `ApplySilhouetteAccents`), optionally wire `countersVehicles` / `counteredByVehicles`, and add it to `MatchManager.vehicleCatalog`.
- **New arena:** build a prefab with `ArenaController`, `SpawnPoint_P1` / `SpawnPoint_P2`, `LavaHazard` (`KillHazard`), arena geometry, camera bounds, and optional hazards (e.g., `SpinningSawHazard`), then add it to `MatchManager.arenaPrefabs`.
