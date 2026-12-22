# 016 — Potions & baguettes magiques

> Source : demande utilisateur (planches *Game Over*) · Statut : implémentée

## Contexte
La magie ne rend jamais tout à fait le service attendu. Chaque niveau cache **un** objet magique dans un **détour** :
une potion (Erlenmeyer) **ou** une baguette, tirée au hasard à chaque partie. L'effet aussi est tiré au hasard à
chaque usage : bon, gênant, parfois mortel (« chaos total », choix validé).

## User stories
- En tant que joueur, je veux être tenté par un détour dont je ne connais pas la récompense.
- En tant que joueur, je veux hésiter avant de boire la potion ou d'agiter la baguette.

## Critères d'acceptation

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| MG-01 | chaque niveau du catalogue | — | un seul emplacement magique, atteignable, mais inutile pour rejoindre l'EXIT (détour) | `LevelCatalogTests.MG01_*` |
| MG-02 | début d'un niveau | — | l'objet est une potion ou une baguette, à 50/50 | `MagicTableTests.MG02_*` |
| MG-03 | un usage | tirage 0..1 | l'effet suit les poids du tableau ci-dessous ; chaque effet est possible ; 10 % de mortels | `MG03_*` |
| MG-04 | objet ramassé | touche Magie | potion : 1 dose, baguette : 3 charges (0,5 s entre deux sorts) ; vide = objet perdu | `MagicStateTests.MG04_*` |
| MG-05 | potion à durée active | le temps passe / mort | l'effet se termine ; la mort l'annule, l'objet non utilisé est conservé | `MG05_*` |
| MG-06 | Plume, Turbo, Tournis | le joueur bouge | gravité ×0,5 / vitesse ×1,6 / gauche et droite inversées | `MotorModifiersTests.MG06_*` |
| MG-07 | Mini | — | hurtbox ×0,5, batte trop lourde (pas de swing) | `MG07_*` |
| MG-08 | Monstre | contact / explosion | invulnérable (sauf noyade, acide, lave, chute) et écrase les ennemis touchés, sauf le boss | `MG08_*` + selftest |
| MG-09 | sort visant un ennemi | — | cible = ennemi actif le plus proche devant le joueur, à ≤ 700 px | `SpellTargetingTests.MG09_*` |
| MG-10 | Métamorphose | cible | l'ennemi devient un objet inoffensif (le boss résiste) | `MG10_*` + selftest |
| MG-11 | Note géante | — | ombre 0,8 s à l'endroit du lanceur, puis chute : écrase tout ce qui est dessous | `GiantNoteTests.MG11_*` |
| MG-12 | Cœur | vies < max | +1 vie, jamais au-delà du maximum | `SpellTests.MG12_*` |
| MG-13 | touche Magie | clavier / manette | `L` ou `V` / bouton nord (Y) | `MG13_*` |

### Tirage

| Potion (1 dose) | Poids | | Baguette (3 charges) | Poids |
|---|---|---|---|---|
| Monstre (8 s) | 25 | | Métamorphose | 30 |
| Plume (10 s) | 18 | | Boule de feu | 20 |
| Turbo (8 s) | 17 | | Note géante (esquivable) | 15 |
| Mini (8 s) | 15 | | Rappel au checkpoint | 13 |
| Tournis (6 s) | 15 | | Cœur (+1 vie) | 12 |
| **Boum (mortel)** | 10 | | **Retour de flamme (mortel)** | 10 |

## Hors périmètre
- Audio, inventaire multiple, transport d'un objet d'un niveau à l'autre.

## Notes techniques
- Core : `Magic/*`, `Player/MotorModifiers`. Godot : `World/MagicPickupNode`, `World/GameWorld.Magic.cs`, `Actors/GiantNoteNode`, `Actors/HexedPropNode`.
