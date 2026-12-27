# Tiny Wrecks

A fast-paced 2D arcade vehicle brawler for **Android** and **PC** built with **Unity 6 (`6000.6.12f1`, 2D URP)** and the **New Input System**.

## Gameplay

- **One-Hit Knockouts:** No HP bars or upgrades — landing a hit on the opponent's helmet (`DriverHead`) triggers a crisp comic hit-flash, hollow bonk SFX, `0.2x` slow-motion, camera shake, **physically bouncing detached helmet**, **break-apart wheels** (struts hidden), and hood smoke/pixel debris; fiery explosions trigger strictly on mines/TNT centered on the chassis.
- **4 Game Modes (`1P VS AI`, `2P LOCAL`, `KING OF HILL`, `MISSIONS`):** First-to-5-stars duels (`1P` & `2P`), continuous **King of the Hill** multi-bot wave survival (random `1–3` teaming bots per wave, no P1 respawn between waves, no rising lava, and loose non-lethal interactive rubber wheels left on the arena), and a **12-Mission Solo Campaign** (2★/3★ duels, wave survival, locked mutators, and Boss **Mega-Dozer**).
- **Chaos Round Mutators:** Toggle `OFF`, `MOON GRAVITY`, `TURBO NITRO`, `BLACK ICE`, `ONE-WHEEL`, `TNT AIRDROP`, or `RANDOM` directly from the Main Menu (with lunar sky & twinkling starfield, nitro flames & speed lines, black-ice crust/icicles/snowfall, and pulsing airdrop warning markers).
- **Sudden Death:** After `~15s`, rising pixel-art lava or an acid sea (`0.76` m/s — 1.5x slower for longer brawls) with **1D spring-wave surface physics**, vehicle plunge splashes, wading wakes, viscous drag, and bubbling/eruption/sizzle audio forces aggressive finishes — preceded by a stylized **5s pressure-gauge alarm card**, rising floor embers, and a punchy **`3..2..1`** countdown stamp with escalating arcade beeps (resets per wave in King of the Hill).
- **9 Pixel-Art Vehicles & Garage Preview:** `Dune Buggy`, `Monster Truck`, `Formula Racer`, `Heavy Rig`, `Stunt ATV`, `Forklift` (low steel scoop collider), `Battle Bus`, `Armored APC`, and campaign-unlockable **Wrecker Dozer** (beat Mission #12 Boss), with a live Main Menu **Garage Car Preview Card** (`SPD`/`MASS`/`FLIP` bars), suspension struts, damage smoke/sparks when crippled, mass-scaled air pitch control, and counter-pick matchups.
- **8 Biome Arenas & Interactive Hazards:** `Classic Stadium`, `Sawblade Pit`, `Island Bridge`, `Halfpipe Dome`, `Minefield Crater` (armed floor mines + dynamic `TNT` crates), `Crumbling Bridge` (`Intact -> Cracked -> Collapsed` steel slabs over acid), `Crusher Foundry` (telegraphing overhead hydraulic press), and bespoke Mission #12 Boss arena **`Dozer Pit`** (molten-edge steel demolition deck), styled with stadium, foundry, acid-bay, and crater-night `32 PPU` pixel-art backdrops.
- **Tactical AI (`1P`, `KOTH`, `MISSIONS`):** Selectable **`AI: ROOKIE / PRO / ACE`** difficulty; adapts between `BOT - AGGRO`, `BOT - TRICKY`, neutral `BOT`, and `BOSS`, while dodging sawblades/overhead crushers and bulldozing passive players on open decks.
- **Chiptune BGM, Real Engine Loops, Hit-Stop & VFX:** `7` CC0 chiptune tracks (`Menu`, rotating 5-track `Battle` playlist, `Boss`) and `9` distinct CC0/CC-BY 3.0 mono vehicle engine loops ([`CREDITS.txt`](Assets/TinyWrecks/Audio/CREDITS.txt)) with auto-RMS loudness normalization, procedural `44.1 kHz` SVF fallback, ducking/LPF in Pause & slow-mo, dual LPF-modulated P1/P2 engine channels, menu rev previews, multi-voice crash/saw/sever/bridge/crusher/countdown/KO SFX, `36–48ms` clash/sever hit-stop, sparks/dust/ember VFX, and persistent `SFX` / `BGM` toggles & menu selections.
- **UX, Pixel Typography & Android Readiness:** Global **Jersey 15** outlined pixel-art TMP font (`Assets/TinyWrecks/Fonts/`, SIL OFL 1.1), Pause overlay (`ESC` / `PAUSE (ESC)`), `NEXT MISSION` button on Mission Clear, `SafeAreaFitter` HUD cutout wrapper, `60 FPS` target, `SleepTimeout.NeverSleep`, and landscape-only orientation lock.

## Controls

| Mode | Player 1 | Player 2 / Bot |
| :--- | :--- | :--- |
| **1P vs AI / KOTH / Missions** | `A` / `D` or `Left` / `Right` Arrows (or left touch buttons) | Tactical AI / Boss |
| **2P Local** | `A` / `D` (or left touch buttons) | `Left` / `Right` Arrows (or right touch buttons) |

- **Menu / Match Shortcuts:** `Enter` / `Space` starts a match from the Main Menu; `Esc` toggles the Pause Overlay during play (`RESUME` / `RESTART` / `SFX` / `BGM` / `MAIN MENU`) and quits on the Main Menu in standalone builds.

## Quick Start

1. Open the repository in **Unity Hub** using **Unity `6000.6.12f1`**.
2. Open [`Assets/Scenes/TinyWrecksArena.unity`](Assets/Scenes/TinyWrecksArena.unity).
3. Press **Play**.

## Project Layout

```text
Assets/
  Scenes/TinyWrecksArena.unity   # Persistent arena, menu, HUD, and match loop
  TinyWrecks/
    Audio/                       # CC0 chiptune BGM (Music/), 9 engine loops (Engines/) & CREDITS.txt
    Configs/                     # MatchConfig + 9 VehicleConfig assets & MissionCatalog
    PhysicsMaterials/            # Tire, chassis, and arena 2D materials
    Prefabs/                     # Vehicle prefab, TntCrate prefab & 8 arena prefabs
    Scripts/                     # TinyWrecks.Runtime C# architecture (incl. procedural SFX & VFX)
    Sprites/Pixel/               # 32 PPU Point-filtered Pixel Art spritesheet assets
AgentScripts/                    # Editor-only builder & verification utilities
AGENTS.md                        # AI workflow rules & technical conventions
CHANGELOG.md                     # Condensed feature ledger auto-included by AGENTS.md
```
