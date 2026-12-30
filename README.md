
# Sort Park

Sort Park is a mobile ball-sorting puzzle game developed in Unity and C# as a team project for the **Good Job Game Jam 2026**.

The game extends traditional ball-sorting mechanics with unique blockers, boosters, progressive difficulty, and responsive gameplay.

## Gameplay Showcase

[![Sort Park Gameplay](https://img.youtube.com/vi/yzsdtFqaZt0/0.jpg)](https://youtube.com/shorts/yzsdtFqaZt0)

[Watch Gameplay on YouTube](https://youtube.com/shorts/yzsdtFqaZt0)

## Gameplay Features

- Color-based ball sorting with variable bottle capacities
- Six unique blocker mechanics:
  - Mystery Ball
  - Curtain
  - Locked Cabinet & Key Balloon
  - Color Reader
  - Magazine Bottle
  - Pressure Button
- Undo, Shuffle, and Extra Bottle boosters
- Progressive difficulty and interactive tutorials
- Lives, coins, and level progression systems
- Responsive layouts for mobile phones and tablets
- Visual effects, sound effects, and haptic feedback

## Technical Highlights

- **Modular Architecture:** Separation of platform-independent core game logic from Unity-dependent presentation and gameplay orchestration through dedicated assemblies.

- **Concurrent Move System:** Independent moves can be executed while previous move animations are still in progress. Bottle reservations prevent conflicting interactions and maintain consistent board state.

- **Extensible Gameplay Rules:** Modular transfer rules enable new blockers and gameplay mechanics to be introduced without modifying the fundamental transfer logic.

- **Data-Driven Level System:** JSON-based level definitions support configurable bottle capacities, positions, colors, and blocker configurations.

- **State Management:** Board snapshots, move history, undo functionality, and move availability detection.

- **Responsive Layout:** Dynamic board positioning and scaling across different mobile screen sizes and aspect ratios.

- **Animation and Feedback:** DOTween-powered animations, shader-based scene transitions, particle effects, audio, and haptic feedback.

- **Automated Testing:** Edit Mode and Play Mode test suites covering core logic and gameplay behavior.

## Project Structure

```text
Assets/
├── Scripts/
│   └── BallSort/
│       ├── Core/
│       ├── Gameplay/
│       ├── Data/
│       ├── View/
│       ├── UI/
│       ├── Level/
│       ├── Progression/
│       ├── Tutorial/
│       ├── Audio/
│       ├── Feedback/
│       └── Editor/
├── Levels/
├── Prefabs/
├── Scenes/
├── Settings/
└── Tests/
```

## Technologies

- Unity
- C#
- DOTween
- ShaderLab
- JSON
- Unity Test Framework
- Git

## Getting Started

1. Clone the repository:

   ```bash
   git clone https://github.com/EnfalElg/SortPark.git
   ```

2. Open the project through Unity Hub using the Unity version specified in `ProjectSettings/ProjectVersion.txt`.

3. Allow Unity to import the required assets and packages.

4. Open the main menu scene and enter Play Mode.

## Credits

- **Software Development:** Enfal Elgörmüş
- **Product Design & Art:** Collaborative team effort

Responsible for the entire software development 
process, including software architecture, gameplay 
systems, blocker and booster implementations, 
animation systems, UI integration, level management, 
mobile optimization, and automated testing.
