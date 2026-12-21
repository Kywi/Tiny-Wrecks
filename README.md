# Tiny Wrecks

A fast-paced 2D arcade vehicle brawler for **Android** and **PC** built with **Unity 6 (`6000.6.12f1`, 2D URP)** and the **New Input System**.

## Gameplay

- **One-Hit Knockouts:** No HP bars or upgrades — landing a hit on the opponent's helmet (`DriverHead`) or flipping onto the arena floor/hazards triggers an instant KO explosion, hit-flash, `0.2x` slow-motion, camera shake, and pixel debris.
- **4 Game Modes (`1P VS AI`, `2P LOCAL`, `KING OF HILL`, `MISSIONS`):** First-to-5-stars duels (`1P` & `2P`), endless **King of the Hill** wave survival (`Streak` / `Best Streak`), and a **12-Mission Solo Campaign** (2★/3★ duels, wave survival, locked mutators, and Boss **Mega-Dozer**).
- **Chaos Round Mutators:** Toggle `OFF`, `MOON GRAVITY`, `TURBO NITRO`, `BLACK ICE`, `ONE-WHEEL`, `TNT AIRDROP`, or `RANDOM` directly from the Main Menu.
- **Sudden Death:** After `~15s`, rising lava or an acid sea forces aggressive finishes (resets per wave in King of the Hill).
- **9 Pixel-Art Vehicles:** `Dune Buggy`, `Monster Truck`, `Formula Racer`, `Heavy Rig`, `Stunt ATV`, `Forklift` (low steel scoop collider), `Battle Bus`, `Armored APC`, and campaign-unlockable **Wrecker Dozer** (beat Mission #12 Boss), each with suspension struts, mass-scaled air pitch control, and counter-pick matchups.
- **8 Arenas & Interactive Hazards:** `Classic Stadium`, `Sawblade Pit`, `Island Bridge`, `Halfpipe Dome`, `Minefield Crater` (armed floor mines + dynamic `TNT` crates), `Crumbling Bridge` (`Intact -> Cracked -> Collapsed` steel slabs over acid), `Crusher Foundry` (telegraphing overhead hydraulic press), and bespoke Mission #12 Boss arena **`Dozer Pit`** (molten-edge steel demolition deck), rendered in crisp `32 PPU` pixel art.
- **Tactical AI (`1P`, `KOTH`, `MISSIONS`):** Adapts between `BOT - AGGRO`, `BOT - TRICKY`, neutral `BOT`, and `BOSS`, while dodging sawblades/overhead crushers and bulldozing passive players on open decks.
- **Procedural DSP Audio & VFX:** Zero-dependency `44.1 kHz` SVF-filtered synth with `9` distinct per-vehicle engine loops, dual LPF-modulated P1/P2 engine channels, menu rev previews, multi-voice crash/saw/sever/bridge/crusher/KO SFX, sparks/dust VFX, and a Main Menu `SFX: ON/OFF` toggle.

## Controls

| Mode | Player 1 | Player 2 / Bot |
| :--- | :--- | :--- |
| **1P vs AI / KOTH / Missions** | `A` / `D` or `Left` / `Right` Arrows (or left touch buttons) | Tactical AI / Boss |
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
    Configs/                     # MatchConfig + 9 VehicleConfig assets & MissionCatalog
    PhysicsMaterials/            # Tire, chassis, and arena 2D materials
    Prefabs/                     # Vehicle prefab, TntCrate prefab & 8 arena prefabs
    Scripts/                     # TinyWrecks.Runtime C# architecture (incl. procedural SFX & VFX)
    Sprites/Pixel/               # 32 PPU Point-filtered Pixel Art spritesheet assets
AgentScripts/                    # Editor-only builder & verification utilities
AGENTS.md                        # AI workflow rules & technical conventions
CHANGELOG.md                     # Condensed feature ledger auto-included by AGENTS.md
```
