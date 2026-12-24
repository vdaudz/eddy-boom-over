# Architecture

```mermaid
flowchart LR
  subgraph Specs["specs/ (SDD)"]
    S[spec.md<br/>AC: PM-xx, CB-xx…]
  end
  subgraph Tests["tests/EddyBoomOver.Core.Tests (xUnit)"]
    T[PM03_… CB07_… VS04_…]
  end
  subgraph Core["src/EddyBoomOver.Core (C# pur, net10.0)"]
    M[Player/PlayerMotor]
    C[Combat/SwingAction · Blast · DefuseRules]
    E[Enemies/BombCat · TntCrate · Chomper · Octopus]
    P[Progress/LifeSystem · Tally · LevelProgress]
    L[Level/LevelLayout · SwampSlice]
    I[Input/DefaultBindings · HoldCombo · InputTimeline]
    K[Camera/CameraFollow]
    AN[Animation/EddyAnimator · PoseBlend · FollowThrough]
  end
  subgraph Game["game/ (Godot 4.6 .NET)"]
    W[World/GameWorld<br/>ordre de frame fixe]
    B[World/LevelBuilder]
    A[Actors/*Node · PlayerVisual]
    R[Render/Paint · Toon]
    H[UI/Hud]
    D[Dev/DevDirector<br/>--selftest --screenshots --demo]
    IB[Input/InputBootstrap autoload]
  end
  S --> T --> Core
  L --> B --> A
  AN --> A --> R
  W --> M & C & E & P & K
  IB --> I
  D --> W
```

## Une frame physique (`GameWorld._PhysicsProcess`)

1. `LifeSystem.Update` → respawn instantané au checkpoint ou GAME OVER (rechargement de scène).
2. Ennemis : Chats-Bombes (patrouille / mèche / vol), Gueule-Plante, Pieuvre, TNT.
3. Joueur : input (manette, clavier ou `InputTimeline` scriptée) → `PlayerMotor.Step` → `MoveAndSlide`.
4. Interactions (AABB Core) : batte, désamorçage, dangers, collectibles, checkpoints, EXIT.
5. Chats en vol → impacts ; puis **résolution des explosions en cascade** (chat → TNT → chat…).
6. Progression, caméra (`CameraFollow` : lissage, anticipation, bornes, secousse).

## Couches physiques
| # | Nom | Usage |
|---|-----|-------|
| 1 | world | blocs de pierre |
| 2 | player | le héros |
| 3 | one_way | planches, pont de corde (traversables par Bas + Saut) |
| 4 | enemies | Chats-Bombes |
