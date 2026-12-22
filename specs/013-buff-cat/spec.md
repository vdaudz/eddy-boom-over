# 013 — Ennemi Chat-Baraqué (abdos)

> Source : demande utilisateur · Statut : validée

## Contexte
Ajouter un nouvel ennemi/obstacle comique et imposant : le **Chat-Baraqué** (*BuffCat*), un bodybuilder félin fier de ses 6 abdos sculptés. Il bloque le passage, flexe ses muscles en télégraphe avant de charger, fait rebondir la batte sur ses abdos en acier, mais peut être assommé en sautant sur sa tête ou éliminé par une explosion.

## User stories
- En tant que joueur, je veux affronter/éviter un chat musclé avec des abdos qui exige soit un saut sur la tête, soit une explosion, plutôt qu'un simple coup de batte.

## Critères d'acceptation

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| BC-01 | Un `BuffCat` en `Patrolling` | Il atteint `PatrolMinX` ou `PatrolMaxX` | Il fait demi-tour et patrouille entre ses bornes | `BuffCatTests.BC01_Patrols_and_turns_at_bounds` |
| BC-02 | Un `BuffCat` en `Patrolling` | Le joueur entre dans `DetectRadius` (380 px) et `|dy| <= 140` | Il s'arrête, fait face au joueur et passe en `Flexing` (`0.85s`, PT-03) | `BuffCatTests.BC02_Detects_player_and_enters_flexing` |
| BC-03 | Un `BuffCat` en `Flexing` | `FlexDuration` s'écoule | Il passe en `Charging` (`ChargeSpeed = 270f` depuis PT-03, `IsLethal == true`) puis en `Recovering` à la borne ou après `MaxChargeDuration` (`1.4s`) | `BuffCatTests.BC03_Charges_lethally_then_recovers` |
| BC-04 | Un `BuffCat` non vaincu | La batte le frappe (`OnBatHit`) | Il ne meurt pas, renvoie `BatClanged`, interrompt une éventuelle charge et passe en `Recovering` face à l'attaquant | `BuffCatTests.BC04_Bat_clangs_off_abs_and_triggers_recoil` |
| BC-05 | Un `BuffCat` actif | Le joueur le touche latéralement ou saute sur sa tête | `IsBlocking` vrai en `Patrolling`/`Flexing`/`Recovering` ; `OnStomped()` le passe en `Dazed` (`1.4s`) et `ConsumeShove()` gère le cooldown de repoussée | `BuffCatTests.BC05_Blocks_side_and_dazes_on_stomp` |
| BC-06 | Un `BuffCat` vivant | Une explosion l'atteint (`DefeatByBlast`) | Il passe définitivement en `Defeated` | `BuffCatTests.BC06_Blast_defeats_buff_cat` |
| BC-07 | Un `BuffCat` vivant et un `BuffCat` `Defeated` | `ResetToSpawn()` est appelé (mort du joueur) | Le vivant revient en `Patrolling` au spawn ; le `Defeated` reste `Defeated` | `BuffCatTests.BC07_ResetToSpawn_does_not_resurrect_defeated` |
| BC-08 | `DeathCause.BuffCat` | On consulte `DeathGags` | Des gags français non vides sont disponibles | `BuffCatTests.BC08_DeathCause_BuffCat_has_gags` |

## Hors périmètre
- Variantes de boss Chat-Baraqué.
- Désamorçage à la pince (il n'a pas de mèche !).

## Notes techniques
- Core : `Enemies/BuffCat.cs`, `Progress/DeathCause.cs`, `Progress/DeathGags.cs`.
- Godot : `Actors/BuffCatNode.cs`, `Actors/PlayerVisual.cs` (animation de mort écrasé/propulsé).
- Constantes : `BodySize = (94, 130)`, `PatrolSpeed = 85`, `ChargeSpeed = 380`, `StompBounceVelocity = 920`, `ShoveSpeed = (460, -300)`.
