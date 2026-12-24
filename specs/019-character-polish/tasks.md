# 019 — Tâches

- [x] Spec rédigée
- [x] Tests rouges CP-01 … CP-09
- [x] Core : `MaterialTexture`, `LimbMesh`, `PoseBlend`, `RunCycle`, `EddyPose`/`EddyPoser`/`EddyAnimator`, `FollowThrough`, `TurnAround` → tests verts
- [x] Godot : `Render/Paint` (polygones et membres peints)
- [x] Eddy (`PlayerVisual`)
- [x] Chat-Bombe, Gueule-Plante, Pieuvre, Grenadier / Monstre, Chat-Baraqué, Boss
- [x] Outil `--charshots` et vérification selftest CP-11
- [x] `dotnet test`, `--selftest` (High & Low), `--perfdiag`, `--perfbench`
- [x] Planches avant / après dans `docs/media/019/`

## Mesures (CP-10)

Appels de dessin par personnage (`--charshots`), même pose avant / après :

| Personnage | Avant | Après |
|---|---:|---:|
| Eddy | 351 | 151 |
| Chat-Bombe | 161 | 56 |
| Gueule-Plante | 211 | 49 |
| Pieuvre | 593 | 78 |
| Grenadier | 127 | 66 |
| Chat-Baraqué | 225 | 83 |
| Boss | 231 | 177 |

Image complète au départ de 1-1 (`--perfdiag`) : 1662 → 893 appels. Allocations (`--perfbench`) : 4,6 → 4,9 Ko / image (budget 16 Ko).
Mesuré en rendu logiciel, dans un conteneur ; pas encore mesuré sur Raspberry Pi.

![Avant / après](../../docs/media/019/avant-apres.jpg)
![Animations avant / après](../../docs/media/019/animations.gif)

## Révision 2 — un seul tenant

- [x] Essais comparés en jeu (3 pistes), choix du joueur : contour unique, corps souple, Eddy d'abord
- [x] Visage épuré : sourcils, nez et oreilles retirés (CP-17)
- [x] Bras refaits : épaules au bord du torse, un seul trait jusqu'à la main, balancier, frappe à deux mains (CP-18)
- [x] Tests rouges CP-15, CP-16
- [x] Core : `SpineWarp`, bassin (`HipTilt`) et étirement dans `EddyPose`
- [x] Godot : contour unique et trait teinté dans `Paint`, Eddy converti (CP-14)
- [x] Eddy accepté par le joueur : on continue avec les autres

Planche (haut : pièces séparées ; bas : un seul tenant) :

![Eddy d’un seul tenant](../../docs/media/019/eddy-un-seul-tenant.jpg)

Vérifié : 317 tests, `--selftest` 55/55 (aussi en `--fx=low`), `--selftest-hell` 19/19, 151 appels de dessin, 5,0 Ko alloués par image.
Non testé sur Raspberry Pi.

## Révision 3 — jouer comme dans un dessin animé télé

- [x] Principe « corps entier, naturel mais exagéré » inscrit dans la spec
- [x] Tests rouges CP-19 … CP-23
- [x] Core : `SquashStretch`, `BodyMotion`, `Acting`, `CatGait`, `LimbMesh` à largeur variable
- [x] Chat-Bombe
- [x] Gueule-Plante
- [x] Pieuvre
- [x] Grenadier / Monstre
- [x] Chat-Baraqué
- [x] Boss
- [x] Vérifications : tests, `--selftest` (High et Low), `--selftest-hell`, `--perfbench`
- [x] Retours joueur : tête de la plante en boule, sans yeux, lèvres de la même peau, langue rouge, tige à épines (CP-25) ; Chat-Bombe plus dodu (CP-26)

Planche (haut : pièces séparées ; bas : un seul tenant) :

![Six personnages avant / après](../../docs/media/019/six-personnages-avant-apres.jpg)
![Six personnages en mouvement](../../docs/media/019/six-personnages.gif)

Vérifié : 338 tests, `--selftest` 55/55 (aussi en `--fx=low`), `--selftest-hell` 19/19, 5,9 Ko alloués par image (`--perfbench`).
Non testé sur Raspberry Pi.
