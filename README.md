# 💥 Eddy Boom Over

Plateforme 2D cartoon : **Game Over** (le Petit Barbare, morts absurdes en série) × **Exploding Kittens** (chats-bombes, Tacocats).
Démo jouable : **1-1 « Le Marais de la Litière »** (vertical slice du [GDD](docs/GDD.md) §7).

![Démo](docs/media/demo.gif)

| | |
|---|---|
| ![](docs/media/02-bomb-cat.png) | ![](docs/media/05-bridge-octopus.png) |
| ![](docs/media/06-gueule-plante.png) | ![](docs/media/07-game-over.png) |

## Jouer sur ton PC (Windows)

1. Installe le **SDK .NET 10** : <https://dotnet.microsoft.com/download/dotnet/10.0>
2. Installe **Godot 4.6.x – version .NET** : <https://godotengine.org/download/windows/> (« Godot Engine – .NET »)
3. Clone la repo, puis dans Godot : *Importer* → `game/project.godot` → **▶ (F5)**
   *(ou en ligne de commande : `godot --path game`)*
4. Branche une ou plusieurs manettes USB (Xbox, PlayStation, 8BitDo, génériques SDL) : elles pilotent toutes le héros.

Alternative sans rien installer : l'action GitHub **CI → Export** produit `EddyBoomOver-windows-x64` (zip téléchargeable dans l'onglet *Actions*, lancement manuel via *Run workflow*).

### Contrôles

| Action | Manette | Clavier |
|---|---|---|
| Courir / grimper | stick gauche, croix | ← → ↑ ↓ / WASD |
| Sauter, double saut | **A** (Croix) | Espace, Z |
| Batte cloutée (renvoyer les Chats-Bombes, TNT, assommer la Gueule-Plante) | **X** (Carré) | J, X |
| Désamorcer (avec une pince) | **B** (Rond) | K, C |
| Magie : boire la potion / lancer un sort | **Y** (Triangle) | L, V |
| Traverser une planche | Bas + A | Bas + Espace |
| Pause / reprendre | Start | Échap |
| Recommencer (en pause) | Select | R |
| Quitter | maintenir **Select + Start** 1 s | Q (en pause) |

## Développement — SDD + TDD

```
specs/NNN-feature/spec.md   →  tests/…Core.Tests (rouge)  →  src/EddyBoomOver.Core (vert)  →  game/ (Godot)  →  PR
```

- **Specs** : [`specs/`](specs/README.md) — chaque critère d'acceptation a un ID (`PM-03`, `CB-07`…) repris dans le nom du test.
- **Core** (`src/EddyBoomOver.Core`) : toutes les règles en C# pur, sans Godot → tests xUnit en ~100 ms.
- **Jeu** (`game/`) : Godot 4.6 .NET, rendu *Compatibility* (Raspberry Pi), dessin procédural trait noir + aplats.
- **Selftest in-engine** : `godot --headless --path game -- --selftest` (écran-titre, marais, carte puis plage, utilisé par la CI ; `--selftest-hell` pour l'Enfer).

```bash
dotnet test tests/EddyBoomOver.Core.Tests
dotnet build game/EddyBoomOver.csproj
godot --headless --path game --import
godot --headless --path game -- --selftest
```

Docs : [architecture](docs/ARCHITECTURE.md) · [plateformes & RetroPie](docs/PLATFORMS.md) · [branches & PR](docs/CONTRIBUTING.md) · [concept art](docs/concept-art/).
