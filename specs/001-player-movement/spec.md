# 001 — Déplacement du Petit Barbare

> Source : GDD §3, §7.1 · Statut : implémentée (démo)

## Contexte
Prise en main immédiate, rythme nerveux. Le contrôle doit être « pardonnant » (coyote time, buffer de saut) pour que chaque mort soit drôle et jamais injuste.

## User stories
- En tant que joueur, je cours et saute avec réactivité, au clavier comme à la manette.
- En tant que joueur, je fais un double saut pour atteindre les chemins en hauteur.
- En tant que joueur, je grimpe aux échelles et cordes pour explorer la verticalité.

## Critères d'acceptation

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| PM-01 | joueur au sol | il pousse à droite assez longtemps | la vitesse atteint `MaxRunSpeed` sans la dépasser | `PlayerMotorTests.PM01_*` |
| PM-02 | joueur au sol en course | il relâche la direction | il s'arrête en < 0,15 s | `PM02_*` |
| PM-03 | joueur au sol | il appuie sur Saut | vitesse verticale = −`JumpVelocity` | `PM03_*` |
| PM-04 | joueur en l'air | il appuie sur Saut | un seul double saut est possible avant de retoucher le sol | `PM04_*` |
| PM-05 | joueur qui vient de quitter un rebord (< 0,1 s) | il appuie sur Saut | c'est un saut « sol » (coyote time), pas le double saut | `PM05_*` |
| PM-06 | joueur qui tombe | il appuie sur Saut ≤ 0,12 s avant d'atterrir | il saute dès l'atterrissage (buffer) | `PM06_*` |
| PM-07 | joueur qui monte | il relâche Saut | la vitesse montante est coupée (saut court) | `PM07_*` |
| PM-08 | joueur en chute | le temps passe | la vitesse de chute plafonne à `MaxFallSpeed` | `PM08_*` |
| PM-09 | — | dernière direction horizontale | `Facing` suit cette direction (batte orientée) | `PM09_*` |
| PM-10 | joueur sur une échelle/corde | il pousse Haut | il grimpe sans gravité à `ClimbSpeed` | `PM10_*` |
| PM-11 | joueur accroché | il appuie sur Saut | il saute et lâche la corde | `PM11_*` |
| PM-12 | joueur sur une planche (sens unique) | Bas + Saut | il traverse la planche vers le bas | `PM12_*` |
| PM-13 | stick avec dérive < zone morte | — | aucun mouvement | `PM13_*` |
| PM-14 | joueur figé (désamorçage, mort) | il appuie sur Saut/direction | rien ne se passe, il freine | `PM14_*` |
| PM-15 | tuning par défaut | — | hauteur max saut + double saut ≥ 300 px (contrat level design) | `PM15_*` |

## Hors périmètre
- Glissade, wall-jump, dash.

## Notes techniques
- Core : `Player/PlayerMotor`, `Player/PlayerTuning`, `Player/PlayerInput`.
- Godot : `Actors/PlayerNode` (CharacterBody2D, `MoveAndSlide`), origine du nœud = pieds.
- Planches et pont : collisions « one-way » sur la couche physique 3.
