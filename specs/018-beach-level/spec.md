# 018 — Niveau « L'Oasis Explosive » (plage, oasis, désert)

> Source : demande utilisateur (planches *Game Over*) · Statut : implémentée

## Contexte
Escale facultative de la carte : plage et pontons, îlot aux palmiers, pont de l'oasis, pyramide, désert. Ennemi vedette : le grenadier (spec 017).

## Critères d'acceptation

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| BL-01 | layout | — | thème plage, ≥ 3 grenadiers, 1 pieuvre, 1 pont, ≥ 1 TNT, ≥ 1 Chat-Bombe, ≥ 20 chatons, 3 tacocats, ≥ 1 pince | `BeachOasisTests.BL01_*` |
| BL-02 | spawn, EXIT, ennemis, checkpoints | — | posés sur une surface ; patrouilles sur leur plateforme ; checkpoints ordonnés | `BL02_*` |
| BL-03 | EXIT | — | atteignable depuis le spawn par sauts, cordes et ponts | `BL03_*` |
| BL-04 | collectibles | — | hors du décor solide et de l'eau, dans les limites | `BL04_*` |
| BL-05 | carte du monde (spec 012) | `1-1` terminé | `P-1` se débloque entre `1-1` et `2-1` ; il reste facultatif (`2-1` ne dépend que de `1-1`) ; game over = même niveau | `LevelCatalogTests.BL05_*` + selftest |
| BL-06 | mer / oasis | le joueur y tombe | mort « noyé », sans tenir compte de l'invulnérabilité | `BL06_*` + selftest |
| BL-07 | thème plage | — | ciel, dunes, palmiers, sable et mer propres au niveau ; aucun élément du marais | captures |

## Notes techniques
- Core : `Level/BeachOasis`, `Level/LevelCatalog`, `LevelTheme`. Godot : `World/SeaNode`, `World/BeachPropsNode`.
- Dev : `--level=P-1` démarre directement sur la plage.
