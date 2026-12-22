# 014 — Niveau 2 « Enfer » & Boss Chat-Bombe Suprême

> Source : GDD §6 & `docs/concept-art/03-boss-arena.jpg` · Statut : validée

## Contexte
Implémenter le 2e niveau jouable **2-1 « L'Enfer du Volcan »** à thématique infernale (lave bouillonnante, basalte/obsidienne, braises, ciel crépusculaire, champignons trampolines, Chats-Baraqués) culminant dans l'arène du **Boss : Chat-Bombe Suprême** avec lasers croisés, invocation de mini Chats-Bombes, compte à rebours et gros bouton vert `DEFUSE!`.

## User stories
- En tant que joueur, je veux traverser un niveau infernal plus nerveux que le marais puis vaincre le Chat-Bombe Suprême en lui renvoyant ses bombes et en appuyant sur `DEFUSE!`.

## Critères d'acceptation

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| HL-01 | `HellLevel.Create()` | On inspecte le layout | Id=`2-1`, Theme=`Hell`, contient lave, ponts de corde, échelle, corde, champignons trampolines, 3 `BuffCat`, 3 `BombCat`, 1 `Chomper`, 1 `Octopus`, TNT, >=30 chatons, 3 tacocats, >=3 pinces, 3 checkpoints, `BossArena` | `HellLevelTests.HL01_Contains_required_hell_elements` |
| HL-02 | `HellLevel.Create()` | On vérifie les positions | Spawn, exit, ennemis, TNT, checkpoints et trampolines reposent sur des surfaces ; patrouilles restent sur leurs plateformes | `HellLevelTests.HL02_Entities_and_patrols_stand_on_surfaces` |
| HL-03 | `HellLevel.Create()` | On vérifie les collectibles, checkpoints et bornes | Chatons/tacocats atteignables hors solide et hors lave ; checkpoints ordonnés gauche→droite ; tout est dans `Bounds` | `HellLevelTests.HL03_Pickups_reachable_checkpoints_ordered_and_in_bounds` |
| HL-04 | `LevelCatalog` | On demande `1-1` et `2-1` | Retourne les layouts et métadonnées correspondants | `HellLevelTests.HL04_Catalog_exposes_levels` |
| HL-05 | `PlayerMotor` | `ApplyImpulse(v, resetAirJumps)` | Annule l'escalade, applique `v`, réinitialise `AirJumpsUsed` si demandé | `PlayerMotorTests.HL05_ApplyImpulse_launches_player_and_optionally_resets_air_jumps` |
| HL-06 | `SupremeBossCat` `Dormant` | Le joueur franchit `ArenaTriggerX` | Passe en `Active`, démarre le chrono (`60s`) | `SupremeBossCatTests.HL06_Wakes_when_player_enters_arena` |
| HL-07 | `SupremeBossCat` `Active` | Le temps s'écoule | Invoque des mini Chats-Bombes sans dépasser `MaxMinions = 2` | `SupremeBossCatTests.HL07_Spawns_minions_up_to_cap` |
| HL-08 | `SupremeBossCat` `Active` | Le cycle laser tourne | Passe `Idle` → `Telegraph` → `Firing` → `Idle` ; `LaserBeam.Hits(Aabb)` est exact | `SupremeBossCatTests.HL08_Laser_cycle_and_intersection` |
| HL-09 | `SupremeBossCat` `Active` | `OnBombHit()` | Passe en `Vulnerable` (`5.5s`), coupe les lasers | `SupremeBossCatTests.HL09_Bomb_hit_makes_boss_vulnerable` |
| HL-10 | `SupremeBossCat` | `PressDefuseButton()` | En `Vulnerable` : -1 PV, +10s (plafonné à 60s), passe en `Hurt` ; hors `Vulnerable` : sans effet | `SupremeBossCatTests.HL10_Defuse_button_damages_only_when_vulnerable` |
| HL-11 | `SupremeBossCat` à 1 PV `Vulnerable` | `PressDefuseButton()` | Passe en `Defeated`, `IsExitLocked == false` | `SupremeBossCatTests.HL11_Defeat_unlocks_exit` |
| HL-12 | `SupremeBossCat` actif | Chrono à 0 / `Reset()` / `DeathCause.Lava|Laser` | Timeout signalé ; `Reset()` restaure `Dormant`/3 PV/60s ; `Lava` ignore l'invulnérabilité ; gags présents | `SupremeBossCatTests.HL12_Timeout_reset_and_death_causes` |

## Hors périmètre
- Audio / musique spécifique Enfer.
- Phase 2 avec projectiles multiples supplémentaires.

## Notes techniques
- Core : `Combat/LaserBeam.cs`, `Enemies/SupremeBossCat.cs`, `Level/HellLevel.cs`, `Level/LevelLayout.cs` (`LevelTheme`, `BuffCatDef`, `SpringPadDef`, `BossArenaDef`), `Player/PlayerMotor.cs`.
- Godot : `Actors/SupremeBossCatNode.cs`, `World/SpringPadNode.cs`, thématisation `Hell` dans `Palette`, `swamp_water.gdshader`, `ProceduralMaterials`, `BackgroundNode`, `PlatformNode`, `ToxicPitNode`, `WorldPropsNode`, `SwampAtmosphereLayer`, `ExitNode`, `OctopusNode`.
- CLI : `--level=2-1` et `--selftest-hell`.
