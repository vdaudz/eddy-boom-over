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
| Eddy | 351 | 159 |
| Chat-Bombe | 161 | 60 |
| Gueule-Plante | 211 | 72 |
| Pieuvre | 593 | 77 |
| Grenadier | 127 | 71 |
| Chat-Baraqué | 225 | 104 |
| Boss | 231 | 177 |

Image complète au départ de 1-1 (`--perfdiag`) : 1662 → 893 appels. Allocations (`--perfbench`) : 4,6 → 4,9 Ko / image (budget 16 Ko).
Mesuré en rendu logiciel, dans un conteneur ; pas encore mesuré sur Raspberry Pi.

![Avant / après](../../docs/media/019/avant-apres.jpg)
![Animations avant / après](../../docs/media/019/animations.gif)
