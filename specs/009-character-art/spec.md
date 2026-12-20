# 009 — Retouche artistique des personnages

> Source : GIF cible + concept art `02-hero-bestiary.jpg` · Statut : implémentée (démo)

## Contexte
Après la spec 008 (décor, ambiance du marais et HUD), les personnages méritent une passe de
finition organique pour s'intégrer pleinement au style BD illustré du GIF de référence et du
concept art **sans asset manuel** et **en gardant exactement les mêmes proportions, hitboxes,
physique et règles**.

## User stories
- En tant que joueur, je veux un Eddy expressif (cheveux en bataille, vraies cornes recourbées, revers en fourrure, gourdin noueux, mimiques marquées) qui reste parfaitement lisible dans toutes ses animations et morts.
- En tant que joueur, je veux un Chat-Bombe irrésistible (silhouette ébouriffée, regard « derpy » hagard quand la mèche brûle, queue fuselée, étincelle rayonnante) proche du GIF cible.
- En tant que joueur, je veux une Gueule-Plante et une Pieuvre vraiment organiques (mâchoires charnues, bave translucide, tentacules fuselés en spirale continue).
- En tant que joueur, je veux zéro changement de taille, hitbox ou gameplay.

## Critères d'acceptation

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| CA-01 | `OrganicShape.SampleQuadratic` / `SampleCubic` | échantillonnage d'une courbe avec `segments` points | exactement `segments + 1` points, extrémités exactes, point médian dévié vers le contrôle | `OrganicShapeTests.CA01_*` |
| CA-02 | `OrganicShape.TaperedRibbon` | épine valide (y compris segments très proches) | polygone fermé de longueur `2 * spine.Length`, aucune valeur `NaN`/`Infinity`, épaisseur décroissante entre début et fin | `OrganicShapeTests.CA02_*` |
| CA-03 | `OrganicShape.FurBlob` | génération d'une silhouette ébouriffée | strictement déterministe, tous les points dans `[rx - tuftAmp, rx + tuftAmp]` × `[ry - tuftAmp, ry + tuftAmp]` | `OrganicShapeTests.CA03_*` |
| CA-04 | Eddy (`PlayerVisual`) | repos, course, saut, swing, désamorçage, victoire, morts | cheveux bruns, vraies cornes Viking recourbées, bandeau cintré, fourrure sur bottes, gourdin noueux, yeux/bouches expressifs, tinting `C(...)` intact | manuel (`--fxshots` / `--screenshots`) |
| CA-05 | Chat-Bombe (`BombCatNode`) | patrouille, mèche allumée, battu, désamorcé | corps ébouriffé, grands yeux ronds « derpy » à pupilles contractées en panique, queue fuselée, douille métal, étincelle rayonnante | manuel (`--fxshots` / `--screenshots`) |
| CA-06 | Gueule-Plante (`ChomperNode`) | attente, morsure, assommée | mâchoires courbes charnues, gorge sombre, langue, filaments de bave, tige fuselée et feuilles galbées | manuel (`--fxshots` / `--screenshots`) |
| CA-07 | Pieuvre (`OctopusNode`) & TNT (`TntNode`) | sortie de l'acide / mèche allumée | tentacules en rubans fuselés continus à bout en spirale, manteau bulbeux humide, ventouses ombrées ; caisse TNT chanfreinée harmonisée | manuel (`--fxshots` / `--screenshots`) |
| CA-08 | règles, proportions et rendu | — | `dotnet test`, `dotnet build`, `--selftest` (High & Low), `--screenshots` et `--fxshots` verts sans erreur de triangulation | CI / selftest / logs |

## Hors périmètre
- Sprites / PNG peints manuellement.
- Audio / SFX.
- Modification des hitboxes, physique, `LevelLayout` ou `SwampSlice`.

## Notes techniques
- Core pur (`src/EddyBoomOver.Core/Geometry/OrganicShape.cs`) : courbes quadratiques/cubiques, rubans fuselés sûrs et silhouettes ébouriffées déterministes.
- Godot (`game/scripts/`) : `Render/Palette.cs`, `Render/Toon.cs` (`ToGodot`, `TaperedStroke`), `Actors/PlayerVisual.cs`, `Actors/BombCatNode.cs`, `Actors/ChomperNode.cs`, `Actors/OctopusNode.cs`, `Actors/TntNode.cs`.
