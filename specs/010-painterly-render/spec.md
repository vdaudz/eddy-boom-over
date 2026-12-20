# 010 — Rendu BD peint, profondeur 2.5D & personnages expressifs

> Source : comparaison directe démo 008–009 vs cible de droite (`image.png`) · Statut : implémentée (démo)

## Contexte
Les specs 007 à 009 ont amélioré les formes mais conservaient un rendu « vectoriel plat » :
traits noirs trop épais (`4.5–6 px`), aplats sans texture, chemin 2D strict et silhouettes
géométriques (arbres en boules lisses, cornes d'Eddy trop grandes, Chat-Bombe en boule ronde).
Cette spec opère un **changement de stratégie technique 100 % procédural** (zéro asset manuel,
compatible `gl_compatibility`) :
- **Shaders GLSL `canvas_item`** (`painterly_surface.gdshader`, `swamp_water.gdshader`)
  ancrés dans l'espace monde pour donner une texture aquarelle/pierre/écorce/eau sans scintillement.
- **Hiérarchie d'encre chaude** (`#231c17`, épaisseurs fines `1.6–2.8 px`, encre ambre `#915614`
  pour les chatons dorés, zéro contour noir sur les plans lointains).
- **Profondeur 2.5D / 3/4** (chemin sablé s'étendant derrière et devant les pieds sans toucher
  la hitbox à `Y = 0`, planches de pont 3/4, rocher moussu peint au coin bas-gauche).
- **Arbres par squelette de branches + grappes de feuilles découpées** (`FoliageCanopy`).
- **Refonte expressive d'Eddy** (cornes Viking proportionnées, batte en avant) et du
  **Chat-Bombe quadrupède** (4 pattes, corps arqué, grosse tête paniquée).

## Critères d'acceptation

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| PR-01 | `FoliageCanopy.Build` | appelé deux fois avec la même graine | déterministe ; tous les segments de branche sont effilés (`WidthA >= WidthB > 0`) | `PainterlyRenderTests.PR01_*` |
| PR-02 | `FoliageCanopy.Build` | arbre généré | touffes de feuilles à `Shade` dans `[0, 1]` et ancres de mousse au-dessus du pied (`Y < root.Y`) | `PainterlyRenderTests.PR02_*` |
| PR-03 | `PainterlyStyle.From` | `FxQuality.Low` vs `High` | `Low` désactive shaders et hachures tout en gardant des traits fins | `PainterlyRenderTests.PR03_*` |
| PR-04 | shaders GLSL | rendus en `gl_compatibility` / `llvmpipe` | zéro `SHADER ERROR` / `ERROR` dans les logs `--selftest`, `--screenshots` et `--fxshots` | selftest / logs |
| PR-05 | plateformes & pont | en jeu | chemin supérieur 2.5D en relief derrière/devant `Y = 0`, maçonnerie hachurée à traits fins, pont 3/4 ; hitboxes inchangées | manuel (captures) |
| PR-06 | arbres & marais | en jeu | arbres noueux branchus à feuillage découpé, grand arbre immergé à droite du pont, eau caustique à rides elliptiques, rocher moussu bas-gauche | manuel (captures) |
| PR-07 | Eddy & Chat-Bombe | en jeu | Eddy avec cornes proportionnées et batte en avant ; Chat-Bombe quadrupède expressif à grosse tête paniquée et étincelle rayonnante | manuel (`--screenshots` / `--fxshots`) |
| PR-08 | HUD & collectibles | en jeu | chatons dorés à encre ambre chaude, icône de pince à côté de `DEFUSE`, score centré, bandeau d'aide sombre arrondi | manuel (captures) |
| PR-09 | règles et physique | — | `dotnet test`, `dotnet build`, `--selftest` (High & Low) verts | CI / selftest |

## Hors périmètre
- Sprites / textures PNG peints à la main.
- Audio / SFX.
- Modification de la physique, des hitboxes, de `SwampSlice` ou des règles de gameplay.
