# 015 — Retours de playtest du niveau 2 (équilibrage)

> Source : retours de playtest du 2026-12-22 · Statut : validée

## Contexte
Le niveau 2 « Enfer » est apprécié mais trop difficile :
1. les Chats-Bombes explosent dès qu'on les touche (on atterrit trop près → BOUM immédiat) ;
2. le Chat-Baraqué est trop rapide ;
3. on ne comprend pas comment vaincre le boss ;
4. on ne peut pas gagner de vies.

## User stories
- En tant que joueur, je veux qu'un Chat-Bombe n'explose qu'à la fin de son décompte, et voir ce décompte, pour avoir le temps de réagir.
- En tant que joueur, je veux un Chat-Baraqué plus lent et plus lisible.
- En tant que joueur, je veux que le jeu m'explique quoi faire pendant le combat de boss.
- En tant que joueur, je veux gagner une vie (au-delà de 3) en ramassant un tacocat.

## Critères d'acceptation

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| PT-01 | Chat-Bombe actif (patrouille ou mèche allumée) | le joueur le touche (`NotifyPlayerContact`) | il **n'explose pas** ; s'il patrouillait, sa mèche s'allume (`FuseLit`, décompte plein). Il n'explose qu'à la fin du décompte, frappé en vol contre un obstacle, ou pris dans une explosion | `PlaytestTuningTests.PT01_Contact_lights_fuse_but_never_explodes` |
| PT-02 | Chat-Bombe à mèche allumée ou en vol | — | `FuseSecondsLeft` = secondes restantes arrondies au supérieur (3, 2, 1) ; 0 sinon. Affiché au-dessus du chat sur une minuterie de bombe : boîtier noir, afficheur rouge 7 segments « 0:03 » (segments éteints visibles, deux-points clignotants, chiffres qui clignotent à la dernière seconde) | `PlaytestTuningTests.PT02_Fuse_seconds_left_counts_down` + manuel |
| PT-03 | `BuffCatTuning.Default` | — | Chat-Baraqué ralenti : patrouille 70 px/s (était 85), charge 270 px/s (était 380), télégraphe « FLEX » 0,85 s (était 0,65) | `PlaytestTuningTests.PT03_Buff_cat_is_slower` |
| PT-04 | joueur vivant | il ramasse un tacocat (`GainLife`) | +1 vie, **au-delà de 3** jusqu'à `MaxBonusLives = 9` ; au plafond, rien ne change. Un GAME OVER remet toujours 3 vies | `PlaytestTuningTests.PT04_Tacocat_grants_extra_life_above_max` |
| PT-05 | HUD avec plus de 3 vies | — | `HudFormatter.Hearts(lives, max)` renvoie `max(lives, max)` têtes de chat, toutes pleines au-delà de 3 | `PlaytestTuningTests.PT05_Hearts_grow_beyond_max` |
| PT-06 | combat de boss affiché | état `Active` / `Hurt` / `Vulnerable` | une consigne s'affiche sous la barre de vie : frapper un mini Chat-Bombe vers le boss, puis foncer sur le bouton vert `DEFUSE!` | `PlaytestTuningTests.PT06_Boss_hint_explains_the_fight` |

## Comment vaincre le boss (rappel de la spec 014)
1. Entrer dans l'arène : le boss se réveille, un chrono de 60 s démarre.
2. Éviter les lasers croisés (télégraphe d'1 s avant le tir).
3. Le boss fait apparaître des mini Chats-Bombes : **frapper l'un d'eux à la batte vers le boss**. L'explosion l'étourdit 5,5 s.
4. Pendant qu'il est étourdi (barre verte), **foncer sur le gros bouton vert `DEFUSE!`** : −1 PV et +10 s au chrono.
5. Recommencer 3 fois. Si le chrono tombe à 0 : explosion, on perd une vie et le boss est réinitialisé.

## Hors périmètre
- Vies conservées d'un niveau à l'autre (chaque niveau commence à 3 vies).

## Notes techniques
- Core : `Enemies/BombCat.cs`, `Enemies/BuffCat.cs`, `Progress/LifeSystem.cs`, `Progress/HudFormatter.cs`.
- Godot : `World/GameWorld.cs` (contact chat, tacocat), `Actors/BombCatNode.cs` (minuterie 7 segments), `UI/Hud.cs` (vies, consigne de boss).
- Remplace CB-16 (spec 002) et les valeurs de BC-02/BC-03 (spec 013).
