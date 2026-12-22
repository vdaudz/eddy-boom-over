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

## Hors périmètre
- Niveau `3-1` jouable (jalon `ComingSoon` éventuel sur la carte).
- Sauvegarde cloud / multi-profils.

## Notes techniques
- Core : `Level/LevelCatalog.cs`, `Progress/WorldProgress.cs`, `Progress/WorldMapNavigator.cs`.
- Godot : `UI/WorldMapNode.cs`, `World/GameApp.cs`.
- Persistance : `user://progress.json` ; flag CLI `--unlock-all`.
