# Tiny Wrecks — Agent Rules & Engineering Guardrails (`AGENTS.md`)

## 1. Project & Communication Rules
- **Stack:** **Tiny Wrecks** is a 2D arcade vehicle brawler for Android & PC on **Unity 6 (`6000.6.12f1`, 2D URP)**, **New Input System** (`activeInputHandler: 1`), **TextMesh Pro**, and **uGUI**.
- **Communication:** reply in **Ukrainian**, concisely and to the point; format project file references as clickable `file:///` Markdown links resolved from the active workspace root.
- **Design invariants:**
  - **No HP, levels, or upgrades:** strictly one-hit helmet (`DriverHead`) knockouts with self-vehicle immunity (`Physics2D.IgnoreCollision` + `OwnerVehicle` check).
  - **No artificial Left+Right jump:** `MatchInputRouter` resolves overlapping inputs via last-pressed priority (`ResolveAxis`); air time must come purely from physics, suspension, ramps, walls, and hazards.

## 2. Unity Editor & CLI Workflow (`com.unity.pipeline`)
- **Do NOT launch `unity open` or `Unity.exe` from the agent shell** during interactive work (`MainWindowHandle == 0` on Windows sandbox desktops hides the window and locks `Temp/UnityLockfile`). Connect to the user's Unity Hub Editor via `unity` (or `%LOCALAPPDATA%\Unity\bin\unity.exe` on Windows) with `--project-path "<workspace-root>" --caller plugin --skill unity-pipeline`.
- **Fast Play Mode loop (no `.exe`/`.apk` builds unless asked):** keep `editor set_auto_tick -- --enabled true`, then `editor.playmode stop` -> `status --until-ready` -> edit scripts -> `script recompile` -> `status --until-ready` -> check `script recompile_status --format json` & `console status --format json` (`0` errors) -> `editor.playmode start` -> `status --until-ready` -> `editor focus`.
- **Forbidden:** `console clear`, temporary debug logs or verification scripts inside `Assets/`, and hand-editing `.unity`, `.prefab`, or complex YAML files.
- **Editor automation:** author scenes, prefabs, UI, and assets via CLI or C# Editor scripts in `AgentScripts/` (outside `Assets/`) using `script run -- --file AgentScripts/<File>.cs --entry <Type.Method>`. In scene builders, always call `EditorSceneManager.NewScene(..., NewSceneMode.Single)` **before** `AssetDatabase.LoadAssetAtPath(...)`.

## 3. Unity 6.6 & 2D Physics Guardrails
- **APIs:** use `Rigidbody2D.linearVelocity`, `linearDamping`, `angularDamping`, `Object.FindAnyObjectByType<T>()` (avoid deprecated `velocity`, `drag`, `FindFirstObjectByType`), and `UnityEngine.InputSystem` only.
- **Vehicle joint rig (`Vehicle_Buggy.prefab`):** root has **no** `Rigidbody2D`; its 4 sibling rigidbodies (`Chassis`, `RearWheel`, `FrontWheel`, `DriverHead`) stay at `localScale = Vector3.one` so joints never distort. Per-car scaling and silhouettes live on collider-less child `SpriteRenderer`s (`BodyVisual`, `FrontAccent`, `RearAccent`, `DriverTorso`, `WheelVisual`) so roof rollovers expose `DriverHead`. `WheelJoint2D` drive uses `wheelMotorSign = -1f`.
- **Head wobble (`HeadWobble2D`):** compute spring torque in radians (`Mathf.Deg2Rad`) scaled by neck-pivot inertia (`headRb.inertia + m * d^2`) with implicit damping (`1 + 2*zeta*omega*dt + omega^2*dt^2`, `angularDamping = 6.0`, `gravityScale = 0.35`).

## 4. Layout & Extending Content
- **Folders:** `Assets/Scenes/TinyWrecksArena.unity` (single persistent scene); `Assets/TinyWrecks/Scripts/` (`TinyWrecks.Runtime.asmdef`: `Config/`, `Vehicles/`, `Arena/`, `Input/`, `Gameplay/`, `UI/`); `Assets/TinyWrecks/Configs/`; `Assets/TinyWrecks/Prefabs/` (`Arenas/`); `AgentScripts/` (Editor scripts outside `Assets/`).
- **Add vehicle:** create `VehicleConfig` (`Create -> TinyWrecks -> Vehicle Config`), pick `visualStyle`, wire `countersVehicles` / `counteredByVehicles`, add to `MatchManager.vehicleCatalog`.
- **Add arena:** create prefab with `ArenaController`, `SpawnPoint_P1` / `SpawnPoint_P2`, `LavaHazard` (`KillHazard`), bounds & hazards, add to `MatchManager.arenaPrefabs`.

## 5. Feature State (`CHANGELOG.md`)
- `CHANGELOG.md` is the single source of truth for implemented features, controls, vehicles, arenas, AI stances, and backlog — do not duplicate it here. Update `CHANGELOG.md` (1 concise bullet per feature, `< 80` lines) whenever features or content change.

@[CHANGELOG.md](CHANGELOG.md)
