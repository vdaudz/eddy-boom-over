# 003 — Mort hilarante & respawn instantané

> Source : GDD §1, §3 (Game Over), §7.3 · Statut : implémentée (démo)

## Contexte
L'esprit *Game Over* : on meurt souvent, de façon absurde, et on repart **tout de suite**, sans écran de chargement.

## Critères d'acceptation

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| DR-01 | joueur vivant | un piège le tue | vies −1, cause mémorisée, état mort | `LifeSystemTests.DR01_*` |
| DR-02 | joueur mort | 0,9 s passent | réapparition au dernier checkpoint, même scène | `DR02_*` |
| DR-03 | joueur fraîchement réapparu | ennemi / explosion dans la 1re seconde | ignoré ; mais acide et chute tuent quand même | `DR03_*` |
| DR-04 | checkpoints | le joueur repasse un ancien | le checkpoint courant ne recule jamais | `DR04_*` |
| DR-05 | dernière vie perdue | fin de l'animation | GAME OVER : vies remises à 3, retour au début du niveau | `DR05_*` |
| DR-06 | joueur déjà mort | autre piège | pas de double mort | `DR06_*` |
| DR-07 | chaque cause (explosion, acide, croqué, pieuvre, chute) | mort | un gag texte en français s'affiche | `DeathGagsTests.DR07_*` |
| DR-08 | joueur tombé dans la fosse | — | mort « dissous » puis respawn | selftest |

## Notes techniques
- Core : `Progress/LifeSystem`, `Progress/DeathCause`, `Progress/DeathGags`.
- Godot : animation de mort dessinée (calciné, dissous, aplati, englouti) dans `Actors/PlayerVisual`.
