# 012 — Carte de progression (World Map)

> Source : GDD §6 & `docs/concept-art/01-world-map.jpg` · Statut : validée

## Contexte
Relier les niveaux du jeu (*Le Marais de la Litière* `1-1` et *L'Enfer du Volcan* `2-1`) via une carte de progression cartoon fidèle au concept original (`01-world-map.jpg`), avec déblocage progressif, suivi des meilleurs records et persistance JSON.

## User stories
- En tant que joueur, je veux voir ma progression sur une carte illustrée des 5 biomes afin de choisir un niveau débloqué.
- En tant que joueur, je veux que terminer `1-1` débloque `2-1` et sauvegarde mes meilleurs scores/collectibles.

## Critères d'acceptation

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| WM-01 | Une progression vierge | On vérifie l'état des niveaux | `1-1` est débloqué et `2-1` est verrouillé | `WorldMapTests.WM01_Initial_progress_unlocks_1_1_and_locks_2_1` |
| WM-02 | `2-1` verrouillé | On enregistre la complétion de `1-1` | `1-1` est complété et `2-1` devient débloqué | `WorldMapTests.WM02_Completing_1_1_unlocks_2_1` |
| WM-03 | Un niveau déjà complété avec un score/temps donné | On le refait avec un moins bon ou un meilleur run | Les meilleurs records sont fusionnés sans régresser ; les totaux globaux somment tous les niveaux jouables | `WorldMapTests.WM03_Best_records_merge_without_regression_and_sum_globally` |
| WM-04 | Un objet `WorldProgress` ou une chaîne JSON vide/corrompue | On appelle `ToJson()` / `FromJson()` | La sérialisation est fidèle et les données invalides ne lèvent aucune exception | `WorldMapTests.WM04_Json_roundtrip_and_corrupt_input_safety` |
| WM-05 | Un `WorldMapNavigator` sur la carte | On se déplace et on tente de lancer un nœud | Refuse `Locked` et `ComingSoon`, autorise `EnterLevel` sur un nœud débloqué | `WorldMapTests.WM05_Navigator_moves_and_guards_locked_or_coming_soon_nodes` |
| WM-06 | L'option `UnlockAll` activée | On vérifie `2-1` | Tous les niveaux jouables sont immédiatement débloqués | `WorldMapTests.WM06_UnlockAll_unlocks_every_playable_level` |
| WM-07 | L'écran `WorldMapNode` ouvert | Le joueur navigue avec `ActionNames` | La carte simplifiée affiche les 3 niveaux implémentés (`1-1`, `P-1` (spec 018), `2-1`) et le 3e niveau éventuel (`3-1`), le ruban de compteurs et le Petit Barbare animé | manuel |

### Révision 2 — Carte aplatie à la Super Mario

> Source : demande joueur « Refaire le dessin de la carte des niveaux. Plus applati à la super mario. » · Statut : en cours

Remplacer la vue à horizon plat et disques isolés par une vue oblique plongeante plein océan (esprit *Super Mario World* / *New Super Mario Bros. U*) avec îles organiques extrudées en relief de « table », routes sinueuses à ponts, mini-décors emblématiques des 4 zones et décor statique précuit.

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| WM-08 | Les contours des 4 îles principales (`WorldMapLayout`) | On les échantillonne pour un viewport `1920×1080` | Ils sont horaires (`SignedArea > 0` en Y-bas), bornés à l'écran et contiennent chacun strictement leur nœud `LevelCatalog.MapNodes` | `WorldMapTests.WM08_Island_plateaus_are_clockwise_and_contain_their_nodes` |
| WM-09 | Un contour d'île et une hauteur de falaise | On appelle `WorldMapLayout.BuildCliffFacets` | Toutes les facettes sont orientées au sud, extrudées vers le bas de `cliffHeight`, sans `NaN`, et triées d'arrière en avant (`SortY` croissant) | `WorldMapTests.WM09_Cliff_facets_extrude_downward_and_sort_back_to_front` |
| WM-10 | Les 3 segments de route (`1-1→P-1`, `P-1→2-1`, `2-1→3-1`) | On échantillonne les courbes et `EvalHeroPosition` | Chaque segment relie exactement les nœuds `i` et `i+1`, reste dans la zone sûre hors ruban/carte basse, et interpole dans les deux sens | `WorldMapTests.WM10_Routes_connect_adjacent_nodes_within_safe_bounds_and_move_hero` |
| WM-11 | L'écran `WorldMapNode` ouvert | Le rendu s'affiche | Esthétique pixel rétro `480×270` filtrée `Nearest` (océan tuilé 16-bit sans horizon de ciel, îles extrudées en falaises pixel, routes continues **sans pointillés** distinguant débloqué/verrouillé, sprites pixel animés pour pastilles/drapeaux/cadenas/Boss/nuages/Eddy, cadres UI rétro) | manuel (`--mapshot`) |
| WM-12 | Un `PixelBuffer` pur C# | On rasterise un masque d'île et un sprite ASCII avec contour `1 px` | Résultat déterministe sans dépendance Godot, masque contenant le nœud de l'île, contour posé exactement autour des pixels opaques | `WorldMapTests.WM12_PixelBuffer_rasterizes_island_masks_and_sprites_deterministically` |

## Hors périmètre
- Niveau `3-1` jouable (jalon `ComingSoon` éventuel sur la carte).
- Sauvegarde cloud / multi-profils.

## Notes techniques
- Core : `Level/LevelCatalog.cs`, `World/WorldMapLayout.cs`, `World/PixelBuffer.cs`, `Progress/WorldProgress.cs`, `Progress/WorldMapNavigator.cs`.
- Godot : `UI/WorldMapArt.cs`, `UI/WorldMapNode.cs`, `World/GameApp.cs`.
- Persistance : `user://progress.json` ; flags CLI `--unlock-all`, `--mapshot=PATH`, `--mapselect=ID`.
