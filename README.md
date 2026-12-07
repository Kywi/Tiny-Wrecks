# Tiny Wrecks

A fast-paced 2D arcade vehicle brawler for **Android** and **PC** built with **Unity 6 (`6000.6.12f1`, 2D URP)** and the **New Input System**.

## Gameplay

- **One-Hit Knockouts:** No HP bars or upgrades — landing a hit on the opponent's helmet (`DriverHead`) or flipping onto the arena floor/hazards triggers an instant explosion, brief slow-motion (`0.2x`), camera shake, and `+1` star.
- **First to 5 Stars:** Matches play to `5` stars across **Random** or manually selected cars and arenas.
- **Sudden Death:** After `~15s`, rising lava or an acid sea forces aggressive finishes.
- **5 Vehicle Archetypes:** `Dune Buggy`, `Monster Truck`, `Formula Racer`, `Heavy Rig`, and `Stunt ATV`, each with custom suspension, mass, silhouette, and counter-pick matchups.
- **4 Arenas & Hazards:** `Classic Stadium`, `Sawblade Pit` (oscillating circular saw), `Island Bridge` (open edges over acid sea), and `Halfpipe Dome` (curved stunt walls).
- **Tactical AI (`1P vs AI`):** Adapts between `BOT - AGGRO` (relentless pressure with counter-picks), `BOT - TRICKY` (spacing, bait feints, wall vaults when countered), and `BOT` (balanced neutral).

## Controls

| Mode | Player 1 | Player 2 / Bot |
| :--- | :--- | :--- |
| **1P vs AI** | `A` / `D` or `Left` / `Right` Arrows (or left touch buttons) | Tactical AI |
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
    Configs/                     # MatchConfig + 5 VehicleConfig assets
    PhysicsMaterials/            # Tire, chassis, and arena 2D materials
    Prefabs/                     # Universal vehicle prefab & 4 arena prefabs
    Scripts/                     # TinyWrecks.Runtime C# architecture
    Sprites/                     # Procedural geometric sprites
AgentScripts/                    # Editor-only builder & verification utilities
AGENTS.md                        # AI workflow rules & technical conventions
```
