# 007 — Polish visuel : personnages & effets spéciaux

> Source : comparaison démo vs maquette et vidéo cibles (Gemini) · Statut : implémentée (démo)

## Contexte
La démo est lisible mais plate : aplats sans volume, animations raides, explosions minimalistes.
Objectif : donner du **jus** (squash & stretch, particules, hit-stop, secousses) et du **volume**
(ombrage, reflets, halos) aux personnages et aux effets, **sans toucher aux dimensions, à la physique
ni aux règles**. Le rendu reste 100 % procédural (aucune image), compatible *Compatibility*.
Cible « PC d'abord » avec un niveau de qualité réduit pour le Raspberry Pi.

## User stories
- En tant que joueur, je veux sentir l'impact d'un coup de batte (arrêt sur image, étincelles, secousse).
- En tant que joueur, je veux des explosions spectaculaires dont le rayon visible correspond au rayon réel.
- En tant que joueur, je veux des personnages vivants (clignements, anticipation, rebonds, poussière).
- En tant que joueur sur Raspberry Pi, je veux que le jeu reste fluide malgré les effets.

## Critères d'acceptation

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| VP-01 | secousse d'écran | on ajoute du trauma | il est borné à 1 et l'amplitude vaut `max × trauma²` au plus | `ScreenShakeTests.VP01_*` |
| VP-02 | secousse active | le temps passe | le trauma décroît jusqu'à 0, l'offset et le roulis redeviennent exactement nuls | `VP02_*` |
| VP-03 | arrêt sur image | demandé pour d secondes | la simulation est gelée d secondes (plafonné à 0,12 s), la plus longue demande l'emporte | `HitStopTests.VP03_*` |
| VP-04 | ressort de squash | impulsion | il oscille puis revient au repos (< 1 s), reste stable même avec un grand `dt` | `SpringTests.VP04_*` |
| VP-05 | réservoir de particules plein | nouvelle émission | la plus ancienne est recyclée, la capacité n'est jamais dépassée | `ParticleSimTests.VP05_*` |
| VP-06 | particule | durée de vie écoulée | elle disparaît ; gravité et frottement sont intégrés pendant sa vie | `VP06_*` |
| VP-07 | qualité `Low` | — | budgets ≤ `High`, halos additifs et flash désactivés, une émission ≥ 1 reste ≥ 1 | `FxQualityTests.VP07_*` |
| VP-08 | coup de batte qui touche | — | hit-stop, étincelles d'impact, onde, secousse | selftest (CB-07 inchangé) + manuel |
| VP-09 | explosion de rayon R | — | flash, onde de choc jusqu'à ~R, champignon (tête de chat hurlante pour un Chat-Bombe) qui se carbonise puis se dissipe en fumée, braises, flammes, débris, mot BD | manuel (`--fxshots`) |
| VP-10 | personnages | en jeu | ombrage + reflet, ombre de contact, clignement, squash & stretch, poussière de course/saut/atterrissage | manuel (captures) |
| VP-11 | règles et dimensions | — | aucun changement : tous les tests et le `--selftest` existants passent tels quels | CI |

## Hors périmètre
- Décor, parallaxe, plateformes, HUD (PR suivante « décor & ambiance »).
- Sprites / textures peintes, audio.
- Changement de taille des personnages, hitbox, niveau, caméra.

## Notes techniques
- Core (`Fx/`) : `ScreenShake` (modèle « trauma », bruit déterministe), `HitStop`, `Spring`, `ParticleSim` (pool fixe), `FxQuality`.
- Godot : `Fx/FxSystem` (un seul nœud dessine toutes les particules + couche additive pour les halos),
  `Fx/ExplosionFx`, `Fx/ComicText`, `Render/Toon` (ombrage : `ShadedEllipse`, `Glow`, `GroundShadow`).
- Qualité : `--fx=low|high` après `--` ; par défaut `low` sur architecture ARM, `high` sinon.
- Le hit-stop gèle uniquement la simulation de `GameWorld` (les particules continuent).
