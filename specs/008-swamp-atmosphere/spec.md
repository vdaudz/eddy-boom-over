# 008 — Décor, ambiance du marais & HUD

> Source : comparaison démo vs GIF cible (Gemini) · Statut : implémentée (démo)

## Contexte
Après la spec 007 (personnages et effets spéciaux), le décor de la démo reste plat : falaises
triangulaires en arrière-plan, murs en rectangles gris uniformes, acide fluo sans profondeur ni
vapeur, et HUD minimaliste. Objectif : enrichir **procéduralement** (zéro asset externe manuel)
le décor, l'atmosphère du marais et le HUD en s'inspirant du GIF de référence, **sans modifier
les proportions, les hitboxes, la physique ni les règles du jeu**. Le rendu reste 100 % compatible
*Compatibility* avec un mode allégé `--fx=low` pour Raspberry Pi.

## User stories
- En tant que joueur, je veux un marais profond et atmosphérique (collines courbes, brume, arbres noueux, mousse pendante, vapeur acide) qui fait ressortir Eddy et les Chats-Bombes.
- En tant que joueur, je veux des plateformes en pierre moussue naturelles avec corniche claire et racines, et du bois veiné, tout en gardant des appuis et hitboxes parfaitement lisibles.
- En tant que joueur, je veux un HUD cohérent avec le style BD illustré (têtes de chat ombrées, titre du niveau, barre EXIT soignée, panneaux Pause / Victoire travaillés).
- En tant que joueur sur Raspberry Pi, je veux que le mode `--fx=low` désactive les passes atmosphériques coûteuses.

## Critères d'acceptation

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| DA-01 | mur en pierre `StoneWallLayout.Build` | appelé deux fois avec la même graine | résultat strictement déterministe ; tous les moellons restent dans `[6, width - 6]` × `[topCap, height - 4]` | `SwampAtmosphereTests.DA01_*` |
| DA-02 | plateforme petite (`220×80`, `450×110`), fine (`260×24`) ou immense (`2500×750`, `200×2300`) | génération du mur | aucun moellon dégénéré (`Width >= 10` et `Height >= 10`), encoches nulles à `y = 0` | `SwampAtmosphereTests.DA02_*` |
| DA-03 | `SwampBackdrop` | calcul d'offset parallaxe (`cameraX` positif, nul ou négatif) et profil de crête | offset dans `(-tileWidth, 0]` sans saut ; crête périodique (`heights[0] ≈ heights[^1]`) | `SwampAtmosphereTests.DA03_*` |
| DA-04 | `SwampBackdrop.BuildTrees` | génération des arbres sur une tuile | espacement circulaire minimal respecté entre tous les arbres, raccord de tuile inclus | `SwampAtmosphereTests.DA04_*` |
| DA-05 | `AtmosphereQuality.From` | `FxQuality.Low` vs `High` | tous les budgets `Low` ≤ `High`, options coûteuses (`ForegroundSilhouettes`, `PaperGrain`, `Vignette`, `WaterReflections`) désactivées en `Low` | `SwampAtmosphereTests.DA05_*` |
| DA-06 | arrière-plan parallaxe & arbres scéniques | en jeu | ciel 3 bandes, rayons diffus, collines organiques, brume, arbres de marais à mousse espagnole pendante sans contour dur sur les plans lointains | manuel (captures) |
| DA-07 | plateformes, acide, pont, échelle, corde, sortie | en jeu | moellons chanfreinés, corniche claire alignée sur `Y = 0`, mousse volumineuse, racines, acide dégradé à vapeur et reflets immergés | manuel (captures) |
| DA-08 | ambiance d'avant-plan | qualité `High` | coins discrets uniquement, lucioles douces, vignette et grain papier subtils sans masquer le jeu ni le HUD | manuel (captures) |
| DA-09 | HUD | en jeu / pause / victoire | `CatHead` et icônes ombrées, titre `1-1 LE MARAIS DE LA LITIÈRE` + score discret, textes `HudFormatter` préservés | manuel (captures) |
| DA-10 | proportions, règles et compatibilité | — | aucun changement de physique/hitbox/niveau ; `dotnet test`, `dotnet build`, `--selftest` (High & Low) verts | CI / selftest |

## Hors périmètre
- Assets PNG/sprites peints à la main.
- Audio / SFX (spec 009).
- Modification des personnages (déjà polish en spec 007) sauf ajustement mineur de lisibilité si nécessaire.
- Changement de taille de `SwampSlice`, des plateformes, des ennemis ou de la caméra.

## Notes techniques
- Core pur (`src/EddyBoomOver.Core`) :
  - `World/StoneWallLayout.cs` : disposition déterministe des moellons, coussins de mousse, racines et encoches latérales.
  - `World/SwampBackdrop.cs` : offset parallaxe euclidien, profils de collines périodiques multi-harmoniques, placement espacé d'arbres de marais.
  - `Fx/AtmosphereQuality.cs` : budgets d'ambiance dérivés de `FxQuality` (sans casser `FxQuality`).
- Godot (`game/scripts`) :
  - `Render/Palette.cs`, `Render/ProceduralTextures.cs` (`MistPuff`, `Vignette`, `PaperGrain`), `Render/Toon.cs` (`GradientRect`, `BeveledStone`, `MossClump`).
  - `World/BackgroundNode.cs`, `World/WorldPropsNode.cs`, `World/SwampAtmosphereLayer.cs`, `World/PlatformNode.cs`, `World/ToxicPitNode.cs`, `World/RopeBridgeNode.cs`, `World/ClimbableNode.cs`, `World/ExitNode.cs`, `World/CheckpointNode.cs`, `World/PickupNode.cs`, `World/LevelBuilder.cs`.
  - `UI/Hud.cs`.
