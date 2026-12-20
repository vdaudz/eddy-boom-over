# 011 — Performance : 60 fps fluides (PC & Raspberry Pi)

> Source : retour joueur « à-coups ponctuels en mouvement », puis « lag visible aux sauts et doubles sauts sur PC », puis « ralenti général / slow motion en course, au saut et au coup de batte » · Statut : implémentée (retour n° 3)

## Contexte
Objectif : **60 fps stables sur PC et Raspberry Pi**, sans à-coups pendant le mouvement.
Le profilage (mode `--perfbench`, parcours complet de la démo) a mis en évidence trois inefficiences :

| # | Constat (avant) | Mesure |
|---|-----------------|--------|
| 1 | Acteurs et caméra ne bougent qu'au tick physique (60 Hz), sans interpolation | saccades dès que l'affichage et la physique se désynchronisent (écran ≠ 60 Hz, frame en retard) |
| 2 | Les nœuds animés se redessinent **à chaque frame, même hors écran**, en allouant (LINQ, `List`, `ToArray`, chaînes du HUD) | **~70 Ko alloués / frame** (335 Mo sur le parcours) ; les pics CPU de 23 à 78 ms coïncident avec les passages du GC ; ~3,3 ms/frame de `_Draw` sur PC rapide (×6–10 sur Pi) |
| 3 | Les couches de fond (forêts, collines) re-soumettent **4 tuiles de 2400 px** de feuillage vectoriel + shader « wash » à chaque frame | **~40 % du temps de rendu** (rendu logiciel llvmpipe, joueur immobile) |
| 4 | *(retour n° 2)* Les animations du perso (étirement, vrille du double saut, inclinaison, ombre) n'avancent qu'au tick physique, alors que sa position est interpolée à chaque image | la silhouette « accroche » au saut : 2 images sur 3 identiques sur un écran 144 Hz |
| 5 | *(retour n° 2)* Physique à 60 Hz + interpolation : l'affichage montre l'état avec ~1 tick de retard, plus jusqu'à 1 tick d'attente de l'appui | ~25 ms entre l'appui et le décollage visible |
| 6 | *(retour n° 2)* `physics_jitter_fix` laissé à 0,5 alors que Godot recommande 0 avec l'interpolation | cadence des ticks irrégulière |
| 7 | *(retour n° 3)* Sur un vrai GPU (AMD Radeon intégré, Windows), le décor fixe (plateformes, arbres, ponts, échelles, sortie) est dessiné en formes vectorielles immédiates : **~17 800 appels de dessin et 736 000 triangles par image**, joueur immobile. Godot n'agrège pas les polygones : un polygone = un appel | **~200 ms par image réelle (~5 fps)** ; au-delà de 66 ms Godot abandonne le temps de jeu à rattraper → **ralenti** (×3) ; masquer le seul décor fixe ramène l'image à 29 ms |
| 8 | *(retour n° 3)* `--perfbench` lisait le `delta` de Godot, **déjà plafonné** par le budget de rattrapage : il affichait 66 ms au lieu de 200 et ne voyait pas le ralenti. Le CSV utilisait la virgule décimale de la locale | mesure trompeuse, CSV illisible |
| 9 | *(retour n° 3)* Étincelles de mèche, traînée de feu du chat frappé et poussière émises **par tick** : la physique à 120 Hz (PF-11) les avait doublées | surcharge au coup de batte |
| 10 | *(retour n° 3)* Chaque pickup (≈ 25 formes : halos, oreilles, contours, visage) coûte ≈ 25 appels de dessin | ~1 300 à 3 500 appels avec checkpoints et sortie |

## User stories
- En tant que joueur, je veux un défilement sans saccades, même sur un écran 75/120/144 Hz.
- En tant que joueur sur Raspberry Pi, je veux que le jeu ne se fige pas une fraction de seconde en pleine course.
- En tant que joueur, je veux que le saut parte dès l'appui et que la vrille du double saut soit fluide.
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
| PF-10 | le perso en mouvement (saut, double saut, course) et un affichage plus rapide que la physique | les images passent | étirement, vrille, cycle de course, inclinaison et ombre avancent **à chaque image affichée** (vitesse et pieds mélangés entre deux ticks via `TickBlend`) ; l'animation se fige pendant le hit-stop | `TickBlendTests.PF10_*`, selftest `PF-10` |
| PF-11 | le jeu sur PC (effets High) / sur Pi (Low) | il démarre | *(remplacé par PF-17 : 60 Hz partout)* la physique tourne à **120 Hz** sur PC et **60 Hz** sur Pi (`--physics-hz=N` pour forcer), avec le même budget de rattrapage (~66 ms) ; hauteurs et durée des sauts identiques à ±3 % | `TickRateTests.PF11_*`, selftest `PF-11` |
| PF-12 | le projet Godot | — | `physics/common/physics_jitter_fix=0.0` (recommandation Godot avec l'interpolation) | `ProjectContractTests.PF12_*` |
| PF-13 | le niveau construit | la première image est rendue | le décor fixe (plateformes, arbres et buissons, ponts de corde, échelles et cordes, sortie) est rendu **une seule fois** dans des tuiles de texture (une couche par plan `ZIndex`, seules les cases de grille touchées par le décor, marge de 2 px contre les joints), puis affiché en sprites ; il n'est plus soumis à chaque image ; collisions inchangées | `BakeGridTests.PF13_*`, selftest `PF-13` |
| PF-14 | les pickups (chaton doré, tacocat, pince) | le niveau démarre | chaque sorte est dessinée **une fois** dans une texture partagée (halo compris) ; un pickup affiché = **un quad texturé** ; flottement, rotation et disparition à la collecte inchangés | selftest `PF-14` |
| PF-15 | un émetteur continu (étincelles de mèche, traînée de feu, poussière du chat allumé) | la physique tourne à 30, 60, 120 ou 240 Hz | il émet **le même nombre de particules par seconde** (débit accumulé, reste fractionnaire conservé) | `RateEmitterTests.PF15_*` |
| PF-16 | le mode `--perfbench` | des images passent | le temps d'image est mesuré à **l'horloge murale** (pas le `delta` plafonné) ; le **ralenti** (part du temps réel non simulée) et les fps réels sont rapportés ; le CSV utilise le point décimal. Le mode `--perfdiag` masque chaque couche tour à tour et rapporte temps d'image réel, GPU, appels de dessin et primitives | `FrameStatsTests.PF16_*`, `--perfbench`, `--perfdiag` |
| PF-18 | un ennemi animé à l'écran (chat, plante, pieuvre, TNT) et plusieurs ticks physiques par image | les images passent | son dessin est reconstruit **au plus une fois par image affichée** (dans `_Process`, pas au tick : Godot vide la file des dessins différés après chaque tick). Les joints arrondis des contours (`Toon.Closed`) et le croissant d'ombre (`Toon.ShadedEllipse`) sont soumis en **une liste de triangles** chacun au lieu d'un appel par cercle / quad | selftest `PF-18` |
| PF-17 | le jeu sur PC comme sur Pi | il démarre | la physique tourne à **60 Hz** (remplace le 120 Hz PC de PF-11 ; `--physics-hz=N` pour forcer), budget de rattrapage ~66 ms | `TickRateTests.PF17_*`, selftest `PF-11` |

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

- `Core/Timing/TickRate` (PF-11) et `Core/Timing/TickBlend` (PF-10). `GameWorld._EnterTree` règle
  `Engine.PhysicsTicksPerSecond` et `MaxPhysicsStepsPerFrame`. `PlayerVisual.Tick` (physique) ne fait plus
  qu'échantillonner ; `_Process` fait avancer l'animation. Les attentes du selftest sont en durée (`Ticks60`),
  indépendantes de la fréquence physique.
- Coût du 120 Hz mesuré à 60 fps (2 ticks par image) : CPU 5,1 → 6,3 ms par image (budget 16,7 ms) ; le Pi reste à 60 Hz.

## Résultats mesurés (`--perfbench`, parcours démo complet, ~4 900 frames)

| Run | CPU moy. | CPU max | À-coups | Allocations | GC | Code |
|-----|---------:|--------:|--------:|------------:|---:|:----:|
| main · High   | 4,26 ms | 69,0 ms | 5 | 69,8 Ko/frame (333 Mo) | 3 | 1 |
| main · Low    | 3,54 ms | 77,3 ms | 7 | 65,3 Ko/frame | 3 | 1 |
| 011 · High    | 3,37 ms | 27,5 ms | 1 | 0,6 Ko/frame (3,1 Mo) | 0 | 0 |
| 011 · Low     | 2,71 ms | 23,9 ms | 1 | 0,8 Ko/frame | 0 | 0 |

Rendu logiciel (xvfb + llvmpipe, `--perfbench=still`, proxy de charge GPU — **pas une mesure Pi**) :
High 301 → 199 ms (−34 %), Low 224 → 172 ms (−23 %).

Retour n° 2 (`--perfbench`, High) : CPU moyen 4,2 ms à 120 Hz (3,7 ms à 60 Hz), 0 GC, ~1 Ko/frame.
Vrille du double saut : 42 images distinctes sur 43 affichées (avant : 17, une par tick).

## Retour n° 3 — ralenti général (PF-13 à PF-18)

Mesures sur le PC du mainteneur (Windows 11, AMD Radeon intégré, OpenGL Compatibility, fenêtre 1600×900),
mode `--perfdiag` (joueur immobile au départ) puis `--perfbench` (parcours démo). Le temps d'image est
désormais mesuré à l'horloge murale (PF-16).

| Situation | Avant | Après |
|-----------|------:|------:|
| Immobile au départ : appels de dessin / primitives | 17 800 / 736 000 | ~1 700 / 83 000 |
| Immobile au départ : image réelle | ~200 ms (5 fps), ralenti ×3 | 17,8 ms (56 fps), ralenti 0 %, 0 à-coup |
| Pieuvre qui émerge en bord d'écran (CPU de la frame) | 80–160 ms (4 dessins par image) | ~8 ms |
| Parcours démo · High | ~66 ms « affichés », réels bien plus | **56,6 fps**, ralenti 0 %, CPU 7,7 ms, rendu 9,8 ms |
| Parcours démo · Low | — | 54 fps, ralenti 0,1 % |

Causes et corrections :
- **Décor fixe précuit (PF-13)** : `Render/StaticArtBaker`. Les items de rendu des nœuds fixes (`IBakedArt` :
  plateformes, arbres, ponts, échelles, sortie) quittent le canvas principal pour un `World2D` hors écran par plan
  `ZIndex` (`RenderingServer.CanvasItemSetParent`) ; des `SubViewport` partageant ce monde rendent une fois chaque case
  de grille de 512 px touchée (`Core/Geometry/BakeGrid`), affichées en `Sprite2D` (région sans la marge de 2 px,
  matériau `PremultAlpha`). Les nœuds gardent leurs corps physiques ; le shader peint, ancré sur `MODEL_MATRIX`, rend
  la même chose. Échelle 0,75 sur PC (141 tuiles, ~81 Mo), 0,5 sur Pi (~36 Mo).
- **Pickups (PF-14)** : une texture par sorte (`StaticArtBaker.Sprite`, ×2 pour rester net à la collecte), un quad par
  pickup ; le fondu de collecte module les 4 canaux (texture prémultipliée). Checkpoints laissés vectoriels : ~10 appels,
  redessinés seulement à l'écran.
- **Débit d'émission (PF-15)** : `Core/Fx/RateEmitter` pour étincelles de mèche (chat, TNT), traînée de feu et
  poussière du chat allumé ; débits = ancienne émission par tick à 60 Hz.
- **Mesure (PF-16)** : `FrameStats` reçoit temps réel + temps de jeu (`RealFps`, `SlowdownPercent`), résumé et CSV en
  culture invariante (colonne `draw_calls` ajoutée). `--perfbench=still,FICHIER` écrit aussi les résultats.
  `--perfdiag` masque chaque couche tour à tour.
- **60 Hz partout (PF-17)** : le 120 Hz doublait le coût physique et tout ce qui est fait par tick.
- **Redessin une fois par image (PF-18)** : c'était la cause des pics de 80–160 ms au passage de la pieuvre ou du chat ;
  `Toon.Closed` dessinait un cercle par sommet (une ellipse de 28 points = 29 appels), `ShadedEllipse` 13 quads.

Pistes restantes (détails visibles, à trancher après essai) : nombre de formes des arbres, des plateformes et des
ponts (n'agit plus que sur la mémoire et le chargement grâce au précuit), particules (poussière, étincelles,
explosion), atmosphère (rocher, branche, lucioles), double contour et ombrages des personnages.
