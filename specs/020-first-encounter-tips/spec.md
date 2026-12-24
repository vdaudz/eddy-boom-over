# 020 — Astuces à la première rencontre

> Source : demande utilisateur · Statut : implémentée

## Contexte
Chaque ennemi a sa règle (batte, saut sur la tête, attente…) et rien ne l'explique avant la première mort.
À la première rencontre, une bulle de BD accrochée à l'ennemi donne l'astuce, sans mettre le jeu en pause.

Choix validés : bulle sur l'élément · ennemis et boss seulement · mémoire remise à zéro à chaque lancement du jeu.

## User stories
- En tant que nouveau joueur, je veux comprendre comment battre un ennemi que je vois pour la première fois.
- En tant que joueur habitué, je ne veux pas relire la même astuce après une mort ou un changement de niveau.

## Critères d'acceptation

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| AS-01 | ennemi jamais rencontré | il est à l'écran, à ≤ 900 px d'Eddy vivant (boss : dès son réveil, sans limite de distance) | son astuce s'affiche, le jeu continue | `TipGuideTests.AS01_*` + selftest |
| AS-02 | astuce affichée | 6 s passent | elle disparaît et ne revient plus, même pour un autre ennemi du même type | `AS02_*` |
| AS-03 | astuce affichée | Eddy meurt, l'ennemi est vaincu ou sort de l'écran | elle disparaît ; elle ne compte comme vue qu'après 2 s d'affichage | `AS03_*` |
| AS-04 | plusieurs nouveautés à l'écran | — | une seule bulle à la fois, la plus proche d'abord, puis la suivante | `AS04_*` |
| AS-05 | astuce vue | nouveau niveau, game over ou retour carte | elle ne revient pas ; tout est oublié au prochain lancement du jeu | `AS05_*` + selftest |
| AS-06 | pieuvre immergée | — | pas d'astuce tant qu'elle ne fait pas de bulles ; une fois affichée, l'astuce reste pendant la plongée | `AS06_*` |
| AS-07 | chaque type d'ennemi | — | un titre et deux lignes de 36 caractères au plus ; les touches viennent de `DefaultBindings` | `TipCatalogTests.AS07_*` |
| AS-08 | ennemi près d'un bord | — | la bulle reste entière à l'écran, sous le HUD du haut ; sa pointe vise l'ennemi | `TipBubbleLayoutTests.AS08_*` |
| AS-09 | bulle affichée | Eddy passe derrière | elle devient translucide | manuel |

## Hors périmètre
- Objets, décor interactif et dangers du terrain (possible plus tard : ajouter un `TipSubject`).
- Mémoire entre deux lancements, option pour désactiver les astuces.

## Notes techniques
- Core : `Tips/TipGuide` (quand et quoi), `Tips/TipCatalog` (textes), `Tips/TipBubbleLayout` (où).
- Godot : `World/GameWorld.Tips` (liste des ennemis), `UI/TipBubbleNode` (dessin). Les astuces vues vivent dans `GameApp`.
- Captures : `--tipshots=DIR` (avec `--level=…`).
