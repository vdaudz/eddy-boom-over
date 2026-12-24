# CLAUDE.md — Eddy Boom Over

Jeu de plateforme 2D cartoon (*Game Over* × *Exploding Kittens*). Godot **4.6 .NET**, C# **.NET 10**.
Langue de travail : français (docs, specs, messages). Code et identifiants : anglais.

## Workflow obligatoire : SDD + TDD
1. **Spec d'abord** : toute feature/changement de comportement commence dans `specs/NNN-*/spec.md`
   (critères d'acceptation avec ID, ex. `CB-07`). Voir `specs/README.md`.
2. **Test rouge** : écrire le test xUnit nommé d'après l'ID (`CB07_…`) dans `tests/EddyBoomOver.Core.Tests`.
3. **Code vert** dans `src/EddyBoomOver.Core` (C# pur, **aucune dépendance Godot**).
4. **Intégration Godot** mince dans `game/scripts` (lecture input → Core → rendu).
5. Scénario in-engine si l'AC dépend de la physique/du rendu : `game/scripts/Dev/DevDirector.cs` (`--selftest`).
6. Cocher `specs/NNN-*/tasks.md`, PR vers `main` (jamais de push direct).

## Commandes
```bash
dotnet test tests/EddyBoomOver.Core.Tests            # tests unitaires (rapides, sans Godot)
dotnet build game/EddyBoomOver.csproj                # compile le jeu
godot --headless --path game --import                # 1re fois : import des ressources
godot --headless --path game -- --selftest           # scénarios in-engine (exit code 0/1)
godot --path game                                    # jouer
godot --path game -- --screenshots=$PWD/artifacts/screenshots   # captures pour les PR
godot --path game -- --fxshots=$PWD/artifacts/fx                # gros plans persos/effets (spec 007)
godot --path game --fixed-fps 60 -- --charshots=$PWD/artifacts/char   # persos : gros plans + bandes image par image (spec 019) ; --only=eddy|chat|plante|pieuvre|baraque|boss|plage|monstre
godot --path game --fixed-fps 60 --write-movie $PWD/artifacts/eddy.avi -- --level=1-1 --charreel   # tous les mouvements d'Eddy en gros plan, puis au ralenti
godot --path game -- --introshots=$PWD/artifacts/intro           # intro et écran-titre (spec 020)
godot --path game -- --level=P-1                                 # démarrer sur un niveau (1-1, P-1, 2-1)
godot --path game -- --magicshots=$PWD/artifacts/magic           # captures magie ; ajouter --level=P-1 pour la plage
godot --path game -- --tipshots=$PWD/artifacts/tips --level=1-1  # bulles d'astuce, une capture par type d'ennemi (spec 021)
godot --path game --write-movie $PWD/artifacts/run.avi -- --level=P-1 --demo   # vidéo de gameplay ; --magicreel : effets magiques
godot --path game -- --fx=low                                    # effets allégés (défaut sur ARM / Raspberry Pi)
godot --path game -- --perfbench=$PWD/artifacts/perf/run.txt    # parcours démo : fps réels, ralenti, CPU, allocations (spec 011)
godot --path game -- --perfdiag                                  # coût de chaque couche (temps réel, GPU, appels de dessin)
```

## Architecture
- `src/EddyBoomOver.Core` : règles (motor, combat, ennemis, vies, tally, caméra, bindings, layout du niveau).
- `game/scripts/World/GameWorld.cs` : orchestre une frame physique dans un ordre fixe, résout les interactions (AABB + explosions).
- `game/scripts/Actors|World|UI|Fx` : nœuds Godot, dessin procédural (`Render/Toon.cs` : trait noir épais + aplats).
- Pas de `.tscn` par entité : tout est construit depuis `LevelLayout` par `LevelBuilder`.
- Personnages (spec 019) : `Render/Paint` (matières, membres en un seul maillage ; appeler `Paint.Setup(this)` dans `_Ready`), poses et inertie dans
  `Core/Animation`. Chaque personnage est dessiné d'un seul tenant : `Paint.BeginInk/BeginFill/End` (contour noir de la silhouette seule), `Paint.Place`
  au lieu de `DrawSetTransformMatrix`, torse plié par `SpineWarp`. Mouvement de corps entier : `Acting` (consigne) → `BodyMotion` (bassin → poitrine → tête) → `Elastic` (ce qui suit).
  Membres : `Paint.Tube` (un rayon par articulation, `melt` = racine fondue dans le corps) ; yeux : `CartoonEye` (paupières, jamais de sourcils). Horloge d'animation des ennemis : `ActorClock.Step(delta)` dans `_Process`, phases accumulées (jamais `temps × vitesse variable`).
- Performance (spec 011) : Godot n'agrège pas les polygones (1 polygone = 1 appel de dessin). Le décor fixe implémente
  `IBakedArt` et est précuit par `Render/StaticArtBaker` ; les nœuds animés se redessinent dans `_Process`, jamais au tick.

## Contraintes
- Moteur de rendu **Compatibility** obligatoire (Raspberry Pi / RetroPie). Testé par `ProjectContractTests`.
- Inputs : passer par `GameActions` / `DefaultBindings` (jamais de touche en dur dans le jeu).
- Commits : messages conventionnels (`feat:`, `fix:`, `test:`, `docs:`, `spec:`).
