# 002 — Combat, Chats-Bombes & ennemis

> Source : GDD §3 (Swing, Defuse), §4 Bestiaire · Statut : implémentée (démo)

## Contexte
Le cœur comique : frapper un Chat-Bombe à la batte pour l'envoyer exploser ailleurs, ou le désamorcer à la pince. Les explosions s'enchaînent (TNT, autres chats).

## Critères d'acceptation

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| CB-01 | joueur libre | il frappe | le swing dure 0,28 s, hitbox active de 0,04 à 0,20 s, puis court cooldown | `SwingActionTests.CB01_*` |
| CB-02 | swing actif | — | la hitbox est devant le joueur selon `Facing` | `CB02_*` |
| CB-03 | un swing | il touche une cible | chaque cible n'est touchée qu'une fois par swing | `CB03_*` |
| CB-04 | Chat-Bombe en patrouille | il atteint une borne | il fait demi-tour | `BombCatTests.CB04_*` |
| CB-05 | Chat-Bombe en patrouille | joueur vivant à < 300 px | la mèche s'allume et il poursuit le joueur (dans ses bornes) | `CB05_*` |
| CB-06 | mèche allumée | elle arrive à 0 | le chat explose | `CB06_*` |
| CB-07 | chat touché par la batte | — | il est projeté dans le sens du coup, en cloche, et explose à l'impact | `CB07_*` |
| CB-08 | joueur à < 130 px d'un chat actif | Désamorcer | succès seulement avec ≥ 1 kit ; le kit est consommé, `DEFUSE` +1 | `DefuseRulesTests.CB08_*` |
| CB-09 | chat désamorcé ou explosé | batte / explosion | aucun effet | `CB09_*` |
| CB-10 | caisse TNT | frappée | explose après 0,9 s ; prise dans une explosion : après 0,15 s (réaction en chaîne) | `TntCrateTests.CB10_*` |
| CB-11 | Gueule-Plante | cycle | attente 1,3 s (mâchoire qui s'ouvre = télégraphe) puis claquement 0,45 s, létal seulement au claquement | `ChomperTests.CB11_*` |
| CB-12 | Gueule-Plante | batte / explosion | étourdie 2,5 s / détruite | `CB12_*` |
| CB-13 | explosion de rayon R | — | touche toute boîte dont la distance au centre ≤ R | `BlastTests.CB13_*` |
| CB-14 | Pieuvre de la fosse | cycle | sous l'acide, bulles (télégraphe), tentacules dressées (létales), redescente | `OctopusTests.CB14_*` |
| CB-15 | chats à mèche allumée | le joueur meurt | ils reviennent en patrouille à leur point de départ | `CB15_*` |
| CB-16 | contact joueur ↔ chat actif | — | ~~le chat explose~~ → remplacé par PT-01 (spec 015) : le contact allume la mèche, le chat n'explose qu'à la fin du décompte | `PlaytestTuningTests.PT01_*` |

## Hors périmètre
- Chat Zombie, Chat-Laser, Patate trampoline, troncs cloutés (mondes suivants).

## Notes techniques
- Core : `Combat/SwingAction`, `Combat/Blast`, `Combat/DefuseRules`, `Enemies/BombCat`, `Enemies/TntCrate`, `Enemies/Chomper`, `Enemies/Octopus`.
- Godot : `World/GameWorld` orchestre les interactions (AABB), `Actors/*Node` affichent.
