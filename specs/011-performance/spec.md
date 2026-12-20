# 011 — Performance : 60 fps fluides (PC & Raspberry Pi)

> Source : retour joueur « à-coups ponctuels en mouvement » · Statut : implémentée

## Contexte
Objectif : **60 fps stables sur PC et Raspberry Pi**, sans à-coups pendant le mouvement.
Le profilage (mode `--perfbench`, parcours complet de la démo) a mis en évidence trois inefficiences :

| # | Constat (avant) | Mesure |
|---|-----------------|--------|
| 1 | Acteurs et caméra ne bougent qu'au tick physique (60 Hz), sans interpolation | saccades dès que l'affichage et la physique se désynchronisent (écran ≠ 60 Hz, frame en retard) |
| 2 | Les nœuds animés se redessinent **à chaque frame, même hors écran**, en allouant (LINQ, `List`, `ToArray`, chaînes du HUD) | **~70 Ko alloués / frame** (335 Mo sur le parcours) ; les pics CPU de 23 à 78 ms coïncident avec les passages du GC ; ~3,3 ms/frame de `_Draw` sur PC rapide (×6–10 sur Pi) |
| 3 | Les couches de fond (forêts, collines) re-soumettent **4 tuiles de 2400 px** de feuillage vectoriel + shader « wash » à chaque frame | **~40 % du temps de rendu** (rendu logiciel llvmpipe, joueur immobile) |

## User stories
- En tant que joueur, je veux un défilement sans saccades, même sur un écran 75/120/144 Hz.
- En tant que joueur sur Raspberry Pi, je veux que le jeu ne se fige pas une fraction de seconde en pleine course.
- En tant que dev, je veux mesurer la performance d'un parcours reproductible pour éviter les régressions.

## Critères d'acceptation

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| PF-01 | le projet Godot | — | l'interpolation physique est activée (`physics/common/physics_interpolation=true`) | `ProjectContractTests.PF01_*` |
| PF-02 | un téléport (respawn, checkpoint, outil dev) | la frame suivante est affichée | le joueur et la caméra apparaissent directement à destination (pas de « traînée » interpolée) | selftest `PF-02` |
| PF-03 | des échantillons de frames | on agrège | moyenne, percentiles, max, nombre d'à-coups (> 1,5 frame à 60 fps), allocations / frame et collections GC sont rapportés | `FrameStatsTests.PF03_*` |
| PF-04 | une boîte monde et la vue caméra (centre, taille, zoom) | on teste la visibilité | visible si elle chevauche la vue élargie d'une marge ; invisible sinon | `ViewCullTests.PF04_*` |
| PF-05 | un nœud animé (marais toxique, checkpoint, ennemis, TNT) hors écran | les frames passent | il ne se redessine pas ; il se redessine dès qu'il revient dans la vue | selftest `PF-05` |
| PF-06 | le parcours `--perfbench` | il se termine | allocations managées moyennes **≤ 16 Ko / frame** (avant : ~70 Ko) ; le mode sort en code 1 sinon. Les échantillonneurs de formes écrivent dans un `Span` fourni, sans allocation | `--perfbench`, `OrganicShapeSpanTests.PF06_*`, `FrameStatsTests.PF06_*` |
| PF-07 | le décor de fond (collines, forêt moyenne, silhouettes proches) | le niveau démarre | chaque couche est rendue **une seule fois** dans une texture, puis affichée en quads texturés (plus de géométrie re-soumise par frame) | selftest `PF-07` |
| PF-08 | le décor précuit | on compare les captures avant / après | aucune différence perceptible (même parallaxe, même lavis) | manuel (captures PR) |
| PF-09 | le HUD (vies, compteurs, score, tacos) | les valeurs ne changent pas | le panneau statique n'est pas redessiné ; seuls le point de progression et les overlays le sont | selftest `PF-09` |

## Hors périmètre
- Résolution de rendu interne réduite sur Pi (piste suivante si le GPU du Pi reste limitant).
- Remplacement du dessin immédiat des personnages par des sprites précalculés.

## Notes techniques
- `Core/Diagnostics/FrameStats` (PF-03), `Core/Geometry/ViewCull` (PF-04).
- `game/scripts/Dev/PerfProbe.cs` + mode `--perfbench[=FICHIER]` / `--perfbench=still` dans `DevDirector`.
  Le temps CPU couvre physique + process + flush des `_Draw` différés (le rendu GPU est mesuré à part).
- `Render/OnScreen.cs` : aide au culling (rectangle visible de la caméra courante → `ViewCull`).
- `World/BackgroundNode` : `SubViewport` en `UpdateMode.Once` par couche statique, tuile centrale
  rendue avec ses voisines pour un raccord parfait, affichée en `Sprite2D` à texture répétée
  (matériau `PremultAlpha`, échelle 0,5 en `--fx=low`). Le lavis est désormais ancré à la couche
  (il suit le parallaxe) au lieu d'être fixe à l'écran : plus fidèle à l'intention « ancré au monde » de la spec 010.
- `Render/SpanDraw.cs` : extensions `SpanColoredPolygon/SpanPolygon/SpanPolyline` (les surcharges
  `ReadOnlySpan` de Godot 4.6 n'ont pas de paramètres par défaut, le compilateur choisirait sinon la version tableau).
  `Toon` travaille sur des `stackalloc` (jamais dans une boucle) et `MemoryMarshal.Cast` (zéro copie Core ↔ Godot).
- `Input/ActionNames.cs` : `StringName` en cache (`IsActionPressed(string)` alloue à chaque appel).
- `Render/GroundProbe.cs` : `RayCast2D` réutilisé pour l'ombre portée (remplace `IntersectRay`, qui alloue requête + dictionnaire).
- `UI/Hud` : panneau statique redessiné seulement si sa clé (`record struct`) change (PF-09) ;
  `SwampAtmosphereLayer.PaperOverlay` : grain papier + vignette redessinés seulement au redimensionnement.
- `BackgroundNode` : priorité de process 100 et centre de parallaxe lu dans `CanvasTransform` (après la caméra interpolée).

## Résultats mesurés (`--perfbench`, parcours démo complet, ~4 900 frames)

| Run | CPU moy. | CPU max | À-coups | Allocations | GC | Code |
|-----|---------:|--------:|--------:|------------:|---:|:----:|
| main · High   | 4,26 ms | 69,0 ms | 5 | 69,8 Ko/frame (333 Mo) | 3 | 1 |
| main · Low    | 3,54 ms | 77,3 ms | 7 | 65,3 Ko/frame | 3 | 1 |
| 011 · High    | 3,37 ms | 27,5 ms | 1 | 0,6 Ko/frame (3,1 Mo) | 0 | 0 |
| 011 · Low     | 2,71 ms | 23,9 ms | 1 | 0,8 Ko/frame | 0 | 0 |

Rendu logiciel (xvfb + llvmpipe, `--perfbench=still`, proxy de charge GPU — **pas une mesure Pi**) :
High 301 → 199 ms (−34 %), Low 224 → 172 ms (−23 %).
