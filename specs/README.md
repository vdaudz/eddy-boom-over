# Specs — Spec-Driven Development (SDD)

Chaque feature du jeu naît d'une **spec** avant d'avoir du code. Le cycle :

```
 spec.md  ──►  tasks.md  ──►  test rouge  ──►  code vert  ──►  refactor  ──►  PR
 (quoi/pourquoi) (découpage)   (xUnit, ID AC)   (Core puis Godot)            (main protégée)
```

## Règles

1. **Une feature = un dossier** `specs/NNN-nom-court/` avec `spec.md` et `tasks.md` (gabarits dans `_templates/`).
2. **Chaque critère d'acceptation a un ID** (`PM-03`, `CB-07`…). Le test qui le couvre porte cet ID dans son nom :
   `public void PM03_Jump_from_floor_sets_upward_velocity()`.
3. **Logique = `src/EddyBoomOver.Core`** (C# pur, sans Godot, testé par xUnit).
   **Présentation = `game/`** (nœuds Godot, dessin, physique). Le code Godot reste mince : il lit l'input, appelle le Core, affiche.
4. Un AC non testable en unitaire (rendu, ressenti manette) est marqué `manuel` ou `selftest` (scénario in-engine, voir `game/scripts/Dev/SelfTest.cs`).
5. Une spec modifiée = tests mis à jour **dans la même PR**.

## Index des features

| #   | Feature                                   | Préfixe AC | Statut |
|-----|-------------------------------------------|------------|--------|
| 001 | [Déplacement du joueur](001-player-movement/spec.md)       | PM | ✅ démo |
| 002 | [Combat, bombes & ennemis](002-combat-bombs/spec.md)        | CB | ✅ démo |
| 003 | [Mort & respawn instantané](003-death-respawn/spec.md)      | DR | ✅ démo |
| 004 | [Collectibles & HUD](004-collectibles-hud/spec.md)          | CH | ✅ démo |
| 005 | [Vertical slice : Marais de la Litière](005-swamp-vertical-slice/spec.md) | VS | ✅ démo |
| 006 | [Input manettes & plateformes cibles](006-input-platforms/spec.md) | IP | ✅ démo |
| 007 | [Polish visuel : personnages & effets](007-visual-polish/spec.md) | VP | ✅ démo |
| 008 | [Décor, ambiance du marais & HUD](008-swamp-atmosphere/spec.md) | DA | ✅ démo |
| 009 | [Retouche artistique des personnages](009-character-art/spec.md) | CA | ✅ démo |
| 010 | [Rendu BD peint, profondeur 2.5D & personnages](010-painterly-render/spec.md) | PR | ✅ démo |
| 011 | [Performance : 60 fps fluides](011-performance/spec.md) | PF | ✅ démo |
| 012 | [Carte de progression](012-world-map/spec.md) | WM | 🚧 en cours |
| 013 | [Ennemi Chat-Baraqué (abdos)](013-buff-cat/spec.md) | BC | 🚧 en cours |
| 014 | [Niveau 2 « Enfer » & Boss Chat-Bombe Suprême](014-hell-level-boss/spec.md) | HL | 🚧 en cours |
| 015 | [Retours de playtest du niveau 2](015-playtest-hell/spec.md) | PT | 🚧 en cours |
| 016 | [Potions & baguettes magiques](016-magic-items/spec.md) | MG | ✅ démo |
| 017 | [Grenadiers & grenades renvoyables](017-grenadiers/spec.md) | GR | ✅ démo |
| 018 | [Niveau « L'Oasis Explosive »](018-beach-level/spec.md) | BL | ✅ démo |
| 019 | [Personnages : matières peintes & animations fluides](019-character-polish/spec.md) | CP | ✅ démo |
| 020 | [Intro & écran-titre](020-title-intro/spec.md) | TI | ✅ démo |
| 021 | [Astuces à la première rencontre](021-first-encounter-tips/spec.md) | AS | ✅ démo |
| 022 | [Audio : effets sonores & musiques par niveau](022-audio/spec.md) | AU | ✅ démo |

Prochaines specs suggérées : 023 boss Gueule-Plante (1-B).
