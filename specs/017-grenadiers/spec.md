# 017 — Grenadiers & grenades renvoyables

> Source : demande utilisateur (planches *Game Over*) · Statut : implémentée

## Contexte
Des monstres en bouée lancent des grenades. Le joueur les renvoie à la batte, avec le même geste que pour les Chats-Bombes.

## Critères d'acceptation

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| GR-01 | grenadier au repos | joueur vivant à portée (900 × 520 px) | il vise 0,7 s (télégraphe) puis lance | `GrenadierTests.GR01_*` |
| GR-02 | lancer | — | cloche qui retombe sur la position du joueur | `GR02_*` |
| GR-03 | grenade lancée | 2,4 s passent | elle explose (rayon 150) ; le contact seul ne la déclenche pas | `GrenadeTests.GR03_*` |
| GR-04 | grenade en vol ou au sol | coup de batte | elle repart dans le sens du coup, une seule fois | `GR04_*` |
| GR-05 | grenade frappée | un grenadier devant, à ≤ 1100 px | la trajectoire retombe sur lui (aide à la visée) | `GR05_*` |
| GR-06 | grenade renvoyée | elle touche un ennemi ou une TNT | explosion immédiate | `GR06_*` + selftest |
| GR-07 | grenadier | batte / explosion | étourdi 2,5 s / détruit | `GrenadierTests.GR07_*` |
| GR-08 | grenadier | sa grenade est encore active | il n'en lance pas d'autre | `GR08_*` |
| GR-09 | mort du joueur | respawn | grenades effacées, grenadiers survivants au repos | `GR09_*` |
| GR-10 | grenadier détruit par une grenade renvoyée | — | +75 points | `GR10_*` |

## Notes techniques
- Core : `Enemies/Grenadier`, `Enemies/Grenade`, `Combat/Ballistics`. Godot : `Actors/GrenadierNode`, `Actors/GrenadeNode` (une grenade réutilisée par grenadier).
