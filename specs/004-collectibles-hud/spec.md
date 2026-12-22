# 004 — Collectibles & HUD

> Source : GDD §5 · Statut : implémentée (démo)

## Critères d'acceptation

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| CH-01 | chaton doré | le joueur le touche | compteur +1 (sur le total du niveau) | `TallyTests.CH01_*` |
| CH-02 | Tacocat caché | ramassé | compteur Tacocats +1 ; +1 vie au-delà de 3 (PT-04, spec 015) | `CH02_*`, `PT04_*` |
| CH-03 | kit (pince) | ramassé / utilisé | +1 / −1, jamais négatif | `CH03_*` |
| CH-04 | — | — | score = chatons × 10 + tacocats × 100 + désamorçages × 50 | `CH04_*` |
| CH-05 | barre `EXIT ->` | le joueur avance / recule | ratio dans [0,1] ; la meilleure progression est conservée | `LevelProgressTests.CH05_*` |
| CH-06 | HUD | — | textes « DEFUSE: 01/02 », « 12/59 », vies en têtes de chat | `HudFormatterTests.CH06_*` |
| CH-07 | mort | — | les collectibles déjà pris restent acquis | `CH07_*` |

## Notes techniques
- Core : `Progress/Tally`, `Progress/LevelProgress`, `Progress/HudFormatter`.
- Godot : `UI/Hud` (CanvasLayer) — vies en haut à gauche, progression vers `EXIT` en haut à droite.
