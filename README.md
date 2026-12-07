# Tiny Wrecks

A fast-paced 2D arcade vehicle brawler for **Android** and **PC** built with **Unity 6 (`6000.6.12f1`, 2D URP)** and the **New Input System**.

## Gameplay

- **One-Hit Knockouts:** No HP bars or upgrades — landing a hit on the opponent's helmet (`DriverHead`) or flipping onto the arena floor/hazards triggers an instant KO explosion, hit-flash, `0.2x` slow-motion, camera shake, and pixel debris.
- **3 Game Modes (`1P VS AI`, `2P LOCAL`, `KING OF HILL`):** First-to-5-stars duels (`1P` & `2P`), plus endless single-life **King of the Hill** wave survival tracking live `Streak` and persistent `Best Streak`.
- **Sudden Death:** After `~15s`, rising lava or an acid sea forces aggressive finishes (resets per wave in King of the Hill).
- **8 Pixel-Art Vehicles:** `Dune Buggy`, `Monster Truck`, `Formula Racer`, `Heavy Rig`, `Stunt ATV`, `Forklift` (low steel front scoop collider), `Battle Bus` (long heavy multi-window brawler), and `Armored APC` (low-CG ram wedge), each with dynamic suspension struts, mass-scaled mid-air pitch control, and counter-pick matchups.
- **4 Arenas & Hazards:** `Classic Stadium`, `Sawblade Pit` (oscillating circular saw that slices off wheels and `Forklift`/`Armored APC` wedges into lethal flying ricochet projectiles), `Island Bridge` (open edges over acid sea), and `Halfpipe Dome` (curved stunt walls) rendered with crisp `32 PPU` pixel art.
- **Tactical AI (`1P` & `King of the Hill`):** Adapts between `BOT - AGGRO` (relentless pressure with counter-picks), `BOT - TRICKY` (spacing, bait feints, wall vaults when countered), and `BOT` (balanced neutral).
- **Procedural DSP Audio & VFX:** Zero-dependency `44.1 kHz` SVF-filtered synth with `8` distinct per-vehicle engine loops (`Buggy` boxer-4, `Monster Truck` cross-plane V8, `Formula` screaming V10, `Heavy Rig` turbo diesel, `Forklift` electric-hydraulic servo, etc.), dual LPF-modulated P1/P2 engine channels, menu rev previews, multi-voice crash/saw/sever/KO SFX, sparks/dust VFX, and a Main Menu `SFX: ON/OFF` toggle.

## Controls

| Mode | Player 1 | Player 2 / Bot |
| :--- | :--- | :--- |
| **1P vs AI / KOTH** | `A` / `D` or `Left` / `Right` Arrows (or left touch buttons) | Tactical AI |
| **2P Local** | `A` / `D` (or left touch buttons) | `Left` / `Right` Arrows (or right touch buttons) |

- **Menu / Match Shortcuts:** `Enter` / `Space` starts a match from the Main Menu; `Esc` opens the menu (`Application.Quit()` on the Main Menu in standalone builds).

## Quick Start

1. Open the repository in **Unity Hub** using **Unity `6000.6.12f1`**.
2. Open [`Assets/Scenes/TinyWrecksArena.unity`](Assets/Scenes/TinyWrecksArena.unity).
3. Press **Play**.

## Project Layout

```text
Assets/
  Scenes/TinyWrecksArena.unity   # Persistent arena, menu, HUD, and match loop
  TinyWrecks/
    Configs/                     # MatchConfig + 8 VehicleConfig assets
    PhysicsMaterials/            # Tire, chassis, and arena 2D materials
    Prefabs/                     # Universal vehicle prefab & 4 arena prefabs
    Scripts/                     # TinyWrecks.Runtime C# architecture (incl. procedural SFX & VFX)
    Sprites/Pixel/               # 32 PPU Point-filtered Pixel Art spritesheet assets
AgentScripts/                    # Editor-only builder & verification utilities
AGENTS.md                        # AI workflow rules & technical conventions
CHANGELOG.md                     # Condensed feature ledger auto-included by AGENTS.md
```
