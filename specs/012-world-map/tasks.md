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

## Révision 3 — Esthétique pixel rétro 16-bit & suppression des pointillés
- [x] Spec mise à jour (`WM-11`, `WM-12`)
- [x] Moteur pixel pur C# (`PixelBuffer`) + test `WM12_…`
- [x] Générateur pixel-art `480×270` (`WorldMapArt`) sans pointillés + sprites pixel
- [x] Rendu `WorldMapNode` filtré `Nearest`, sans `DrawDynamicRoutes`, cadres UI rétro
- [x] Vérification `dotnet test`, `dotnet build`, `--selftest` et captures visuelles `--mapshot`
