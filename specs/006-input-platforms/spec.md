# 006 — Input manettes USB & plateformes cibles

> Source : demande produit · Statut : implémentée (démo)

## Contexte
Tests d'abord sous **Windows** avec des manettes USB, puis à terme sur **Linux arm64 / RetroPie** (Raspberry Pi 4/5).
Godot utilise la base SDL GameController : Xbox, PlayStation, 8BitDo et la plupart des manettes USB génériques sont reconnues avec la disposition « position » (Sud = A/Croix).

## Mappage par défaut

| Action      | Clavier            | Manette (position SDL)        |
|-------------|--------------------|-------------------------------|
| Gauche/Droite | ← → / A D        | stick gauche, croix directionnelle |
| Haut/Bas (grimper, traverser) | ↑ ↓ / W S | stick gauche, croix |
| Sauter      | Espace, Z          | Sud (A / Croix)               |
| Batte       | J, X               | Ouest (X / Carré)             |
| Désamorcer  | K, C               | Est (B / Rond)                |
| Magie (spec 012) | L, V          | Nord (Y / Triangle)           |
| Pause       | Échap, Entrée      | Start                         |
| Recommencer (en pause) | R       | Select / Back                 |
| Quitter     | (en pause) Q       | maintenir Select + Start 1 s  |

## Critères d'acceptation

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| IP-01 | chaque action | — | ≥ 1 touche clavier ET ≥ 1 entrée manette | `DefaultBindingsTests.IP01_*` |
| IP-02 | actions de gameplay | — | aucune touche ni bouton partagé entre deux actions | `IP02_*` |
| IP-03 | déplacements | — | stick gauche ET croix directionnelle | `IP03_*` |
| IP-04 | Select + Start | maintenus 1 s | quitter (convention RetroPie), une seule fois par appui | `HoldComboTests.IP04_*` |
| IP-05 | plusieurs manettes branchées | — | toutes pilotent le joueur (device = tous) | manuel |
| IP-06 | projet Godot | — | moteur de rendu **Compatibility** (GLES3, OK Raspberry Pi) ; presets d'export Windows x64 et Linux arm64 | `ProjectContractTests.IP06_*` |
| IP-07 | timeline d'inputs scriptée | lecture | restitue les entrées dans l'ordre, « appui » vrai une seule frame | `InputTimelineTests.IP07_*` |

## Notes techniques
- Core : `Input/DefaultBindings`, `Input/HoldCombo`, `Input/InputTimeline`.
- Godot : `Input/InputBootstrap` (autoload) enregistre l'InputMap au démarrage depuis `DefaultBindings`.
- RetroPie : lancer le binaire arm64 exporté via un « port » (`/home/pi/RetroPie/roms/ports/eddy-boom-over.sh`), voir `docs/PLATFORMS.md`.
