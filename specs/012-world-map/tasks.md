# 012 — Tâches

- [x] Spec rédigée (`specs/012-world-map/spec.md`)
- [x] Tests unitaires écrits pour chaque AC (`WM01_…` à `WM06_…`)
- [x] Implémentation Core (`LevelCatalog`, `WorldProgress`, `WorldMapNavigator`) → tests verts
- [x] Intégration Godot (`WorldMapNode`, `GameApp`, `Main.tscn`, `GameFlow`, `Hud`)
- [ ] Vérification manuelle en jeu (binaire Godot requis)

## Révision 2 — Carte aplatie à la Super Mario
- [x] Spec rédigée (`WM-08` à `WM-11`)
- [x] Géométrie pure Core (`WorldMapLayout` + positions `LevelCatalog`)
- [x] Tests unitaires (`WM08_…` à `WM10_…`) → tests verts
- [x] Rendu statique (`WorldMapArt`) & carte précuite/animée (`WorldMapNode` + `--mapshot` dans `GameApp`)
- [x] Vérification `dotnet test`, `dotnet build`, `--selftest` et inspection visuelle `--mapshot`
