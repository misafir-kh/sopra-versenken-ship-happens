# Sopra Versenken – Ship Happens

A single-player tactical naval strategy game (*Battleship* with turn-based combat, bonus turns on hits, configurable fleets, WebSocket lightning events, a $2 \times 2$ quadrant ship with a special ability, JSON save/load slots, and a Hunt-and-Target AI), developed in **Godot Engine 4.7 (.NET)** and **C# (.NET 8)** as part of the Software Engineering individual project (WiSe 2026/2027) at Ulm University.

---

## Purpose & Motivation

This project implements a modular, testable desktop game based on formal requirements engineering and UML architecture modeling. It separates domain models, game rules, network/persistence services, AI decision-making, and Godot UI presentation so that core mechanics can be verified independently through automated unit tests.

### Key Features
- **Configurable Board & Fleet:** Board dimensions ($x \times y$ per half, $x \times 2y$ total), ship types/quantities, and lightning event settings are loaded from `config.json` with automatic validation and fallback defaults.
- **Interactive Placement Phase:** Place, rotate ($90^\circ$), reposition, randomize, or reset ships on the player's half with live validity previews while the AI places its fleet hidden behind fog.
- **$2 \times 2$ Quadrant Ship & Special Ability:** Supports $2 \times 2$ quadrant ships in addition to linear ships; completely sinking a quadrant ship automatically triggers an attack on the up to four outer diagonal corner tiles on the opposing board half.
- **Turn-Based Attack Phase:** Players and AI alternate attacks; hitting a ship grants consecutive bonus turns until a shot misses or all enemy ships are sunk.
- **WebSocket Lightning Events:** Starting from the configured start round, the client queries the lightning server at the beginning of each round for both participants, executing 5-tile orthogonal area strikes on `LIGHTNING_STRUCK` and continuing gracefully if the server is unreachable.
- **Hunt-and-Target AI:** Probability-density hunting combined with adjacent/directional target tracking without accessing hidden board information.
- **Save & Load System (3 Slots):** Save, load, overwrite (with confirmation dialog), or delete matches across three persistent JSON save slots including board preview thumbnails.
- **In-Game Help & Match Summary:** Accessible help overlay explaining rules and controls, plus post-match statistics (including lightning strikes) on the result screen.

---

## Documentation

Architectural diagrams (state, activity, and class diagrams) and design descriptions are documented in the project's **GitLab Wiki** (`Home` and linked subpages).

---

## Prerequisites & Installation

- **Godot Engine 4.7 (.NET Edition)**
- **.NET SDK 8.0** (or newer)

### Build & Run
1. Clone the repository and enter the project directory:
   ```bash
   git clone https://gitlab.uni-ulm.de/softwaregrundprojekt/2026-2027/einzelprojekt/tutorium-esad/kheder-misafir/kheder-misafir.git
   cd kheder-misafir
   ```
2. Build the C# solution:
   ```bash
   dotnet build
   ```
3. Launch the game:
   - **Via Godot Editor:** Open `project.godot` in Godot 4.7 (.NET) and press **F5**.

---

## Configuration (`config.json`)

At startup, `ConfigManager` reads `config.json` from the project root directory to configure the WebSocket server URL, board half dimensions (`x`, `y`), lightning event settings (`enabled`, `startRound`), and ship definitions (including $2 \times 2$ `Quadrant` ships). If `config.json` is missing or contains invalid values, the application automatically falls back to a valid default configuration.

---

## Running Automated Unit Tests

Automated unit tests are located in the separate xUnit test project `tests/SopraVersenken.Tests/` and cover configuration loading (`ConfigManagerTests`), ship placement rules (`PlacementTests`), attack resolution and sinking (`AttackManagerTests`), the $2 \times 2$ quadrant ship and its diagonal special ability (`QuadrantShipTests`), WebSocket lightning events (`LightningEventTests`), JSON save/load slots (`SaveManagerTests`), turn flow and AI targeting (`GameFlowAndAiTests`), and victory detection (`VictoryCheckerTests`).

Run all tests from the repository root:
```bash
dotnet test
```

---

## Project Structure

```text
kheder-misafir/
├── project.godot                  # Godot 4.7 (.NET) project configuration
├── Template.csproj / Template.sln # C#/.NET project and solution files
├── config.json                    # External JSON game configuration
├── assets/
│   ├── fonts/Freckle_Face/        # Freckle Face font and OFL.txt license
│   ├── licenses.txt               # Asset licensing overview
│   └── textures/                  # Backgrounds, water tiles, ship sprites, and hit/miss/explosion effects
├── scenes/
│   ├── Startscreen.tscn           # Main menu (New Game, Load Game, Help, Exit)
│   ├── SaveSlotsMenu.tscn         # 3-slot save/load/delete dialog with preview thumbnails
│   ├── Gamescreen.tscn            # Main gameplay screen with both board halves and HUDs
│   ├── HelpScreen.tscn            # Overlay displaying game rules and controls
│   └── ResultScreen.tscn          # Post-match statistics and winner screen
├── scripts/
│   ├── config/                    # JSON configuration loading and validation
│   ├── model/                     # Domain model
│   │   ├── board/                 # Board, board halves, sides, and tiles
│   │   ├── fleet/                 # Ships (linear & 2x2 quadrant), ship types, orientations, and fleets
│   │   ├── combat/                # Regular, lightning, and special-ability attack & outcome models
│   │   ├── events/                # Lightning event and round execution result models
│   │   └── core/                  # Central match state and game phases
│   ├── logic/                     # Game rules and AI
│   │   ├── placement/             # Ship placement validation and management
│   │   ├── combat/                # Attack execution, multi-tile effects, and victory evaluation
│   │   ├── flow/                  # Round, turn, phase, and match controllers
│   │   └── ai/                    # AI knowledge state and Hunt-and-Target strategy
│   ├── network/                   # WebSocket client, JSON request/response schemas, and lightning service
│   ├── persistence/               # 3-slot JSON save/load/delete manager and snapshot DTOs
│   └── ui/                        # Godot UI scripts for screens, HUD panels, dialogs, and buttons
└── tests/
    └── SopraVersenken.Tests/      # Automated xUnit test suite
```

---

## Author & Credits

- **Author:** Misafir Kheder (Software Engineering Individual Project, Ulm University)

---

## Licenses & External Resources

- **Font – *Freckle Face*** (`assets/fonts/Freckle_Face/FreckleFace-Regular.ttf`): Licensed under the **SIL Open Font License, Version 1.1** (see `assets/fonts/Freckle_Face/OFL.txt`).
- **Textures & Sprites** (`assets/textures/`): Custom visual assets created for this project (see `assets/licenses.txt`).