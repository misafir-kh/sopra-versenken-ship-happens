# Sopra Versenken – Ship Happens

A single-player tactical naval strategy game (*Battleship* with turn-based combat, bonus turns on hits, configurable fleets, and a Hunt-and-Target AI), developed in **Godot Engine 4.7 (.NET)** and **C# (.NET 8)** as part of the Software Engineering individual project (WiSe 2026/2027) at Ulm University.

---

## Purpose & Motivation

This project implements a modular, testable desktop game based on formal requirements engineering and UML architecture modeling. It separates domain models, game rules, AI decision-making, and Godot UI presentation so that core mechanics can be verified independently through automated unit tests.

### Key Features
- **Configurable Board & Fleet:** Board dimensions ($x \times y$ per half, $x \times 2y$ total) and ship types/quantities are loaded from `config.json` with automatic validation and fallback defaults.
- **Interactive Placement Phase:** Place, rotate ($90^\circ$), reposition, randomize, or reset ships on the player's half with live validity previews while the AI places its fleet hidden behind fog.
- **Turn-Based Attack Phase:** Players and AI alternate attacks; hitting a ship grants consecutive bonus turns until a shot misses or all enemy ships are sunk.
- **Hunt-and-Target AI:** Probability-density hunting combined with adjacent/directional target tracking without accessing hidden board information.
- **In-Game Help & Match Summary:** Accessible help overlay explaining rules and controls, plus post-match statistics on the result screen.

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
   git clone <repository-url>
   cd kheder-misafir
   ```
2. Build the C# solution:
   ```bash
   dotnet build
   ```
3. Launch the game:
   - **Via Godot Editor:** Open `project.godot` in Godot 4.7 (.NET) and press **F5**.
   - **Via Command Line:**
     ```bash
     godot --path .
     ```

---

## Configuration (`config.json`)

At startup, `ConfigManager` reads `config.json` from the project root directory to configure the WebSocket server URL, board half dimensions (`x`, `y`), lightning event settings, and ship definitions. If `config.json` is missing or contains invalid values, the application automatically falls back to a valid default configuration.

---

## Running Automated Unit Tests

Automated unit tests are located in the separate xUnit test project `tests/SopraVersenken.Tests/` and cover configuration loading (`ConfigManagerTests`), ship placement rules (`PlacementTests`), attack resolution and sinking (`AttackManagerTests`), and victory detection (`VictoryCheckerTests`).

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
│   └── textures/                  # Backgrounds, water tiles, ship sprites, and hit/miss effects
├── scenes/
│   ├── Startscreen.tscn           # Main menu (New Game, Help, Exit)
│   ├── Gamescreen.tscn            # Main gameplay screen with both board halves and HUDs
│   ├── HelpScreen.tscn            # Overlay displaying game rules and controls
│   └── ResultScreen.tscn          # Post-match statistics and winner screen
├── scripts/
│   ├── config/                    # JSON configuration loading and validation
│   ├── model/                     # Domain model
│   │   ├── board/                 # Board, board halves, sides, and tiles
│   │   ├── fleet/                 # Ships, ship types, orientations, and fleets
│   │   ├── combat/                # Attack definitions and attack outcome models
│   │   └── core/                  # Central match state and game phases
│   ├── logic/                     # Game rules and AI
│   │   ├── placement/             # Ship placement validation and management
│   │   ├── combat/                # Attack execution and victory evaluation
│   │   ├── flow/                  # Round, turn, phase, and match controllers
│   │   └── ai/                    # AI knowledge state and Hunt-and-Target strategy
│   └── ui/                        # Godot UI scripts for screens, HUD panels, and buttons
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