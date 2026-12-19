# 005 — Vertical slice : Le Marais de la Litière (1-1)

> Source : GDD §2, §6, §7.2, §7.4 · Concept : `docs/concept-art/04-level-swamp.jpg` · Statut : implémentée (démo)

## Contexte
Une salle unique, large et verticale, qui démontre tout le gameplay : pont de corde au-dessus d'une fosse toxique (avec pieuvre), 2 Chats-Bombes, 1 Gueule-Plante, des caisses TNT, un tracé de chatons dorés et un panneau `EXIT`.

## Critères d'acceptation

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| VS-01 | layout du niveau | — | contient : ≥ 1 pont de corde, ≥ 1 fosse toxique, **2** Chats-Bombes, **1** Gueule-Plante, ≥ 1 TNT, ≥ 20 chatons dorés, 1 EXIT, ≥ 1 échelle ou corde | `SwampSliceTests.VS01_*` |
| VS-02 | spawn et EXIT | — | posés sur une surface ; EXIT à droite du spawn | `VS02_*` |
| VS-03 | chaque Chat-Bombe | — | ses bornes de patrouille sont sur sa plateforme | `VS03_*` |
| VS-04 | chaque chaton doré / Tacocat | — | hors des blocs solides et de l'acide ; atteignable depuis une surface à ≤ 260 px (saut ≤ hauteur max, ou chute), ou sur une corde. Les arcs au-dessus du vide sont permis (tracé de saut) | `VS04_*` |
| VS-05 | checkpoints | — | indexés 0..n dans l'ordre gauche → droite | `VS05_*` |
| VS-06 | tous les éléments | — | dans les limites du niveau | `VS06_*` |
| VS-07 | caméra | le joueur bouge | suivi lissé, anticipation dans le sens de course, bornée au niveau, recentrage instantané au respawn | `CameraFollowTests.VS07_*` |
| VS-08 | caméra | — | zoom ≤ 0,85 (vue très dézoomée « à la Rayman ») | `VS08_*` |
| VS-09 | tracés de chatons | — | arcs/segments générés réguliers | `TrailBuilderTests.VS09_*` |
| VS-10 | joueur sur l'EXIT | — | écran « NIVEAU TERMINÉ » + stats, rejouer avec A | selftest |

## Notes techniques
- Core : `Level/LevelLayout`, `Level/SwampSlice`, `Level/TrailBuilder`, `Camera/CameraFollow`.
- Godot : `World/LevelBuilder` instancie les nœuds depuis le layout (pas de tilemap pour la démo : géométrie dessinée en code, style trait noir épais + aplats).
