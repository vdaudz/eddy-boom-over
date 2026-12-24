# 020 — Intro & écran-titre

> Source : illustration fournie par l'auteur (`game/assets/title/title.jpg`) · Statut : implémentée

## Contexte
Le jeu s'ouvrait directement sur la carte. On veut une ouverture qui donne le ton en 2 secondes :
une mèche, un BOOM, puis le chat-champignon plein écran, vivant (zoom lent, braises), avec le titre.

## User stories
- En tant que joueur, je veux une ouverture explosive afin d'entrer tout de suite dans l'univers du jeu.
- En tant que joueur pressé, je veux passer l'intro avec n'importe quelle touche.

## Déroulé

| Temps | Phase | À l'écran |
|-------|-------|-----------|
| 0 – 0,5 s | `Fuse` | noir, étincelle qui court sur la mèche |
| 0,5 – 2 s | `Boom` | flash, secousse, l'image surgit (zoom avant qui se pose), « BOOM ! », puis le titre |
| ≥ 2 s | `Title` | image en zoom lent, braises, « APPUIE SUR UNE TOUCHE » |
| après appui | `Leaving` → `Done` | fondu au noir (0,35 s), puis la carte |

## Critères d'acceptation

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| TI-01 | Une intro neuve | Le temps passe sans appui | `Fuse` → `Boom` → `Title` en 2 s, puis attente sans limite | `TitleSequenceTests.TI01_…` |
| TI-02 | L'intro en cours (`Fuse` ou `Boom`) | Appui | Passe directement à `Title`, sans ouvrir la carte | `TitleSequenceTests.TI02_…` |
| TI-03 | L'écran-titre | Appui | Fondu, puis `Done` ; les appuis pendant le fondu sont ignorés | `TitleSequenceTests.TI03_…` |
| TI-04 | Le BOOM | Il se produit, ou l'intro est passée avant | Il est signalé une seule fois, ou jamais si l'intro est passée avant | `TitleSequenceTests.TI04_…` |
| TI-05 | Une image très longue (chargement) | `Update` reçoit un grand `dt` | Le pas est plafonné : ni l'intro ni le fondu ne sont sautés | `TitleSequenceTests.TI05_…` |
| TI-06 | Toute taille de fenêtre, zoom et secousse | On cadre l'image | Elle garde ses proportions et couvre tout l'écran, sans bord visible | `CoverFitTests.TI06_…` |
| TI-07 | Le jeu lancé normalement | Deux appuis | La carte s'ouvre et aucun niveau ne démarre avec ces appuis | selftest |
| TI-08 | Retour à la carte depuis un niveau, ou lancement direct (`--level=…`, outils) | — | Pas d'intro | selftest / manuel |
| TI-09 | Clavier ou manette | Touche ou bouton quelconque | Compte comme appui, sauf quitter (Q, Select + Start maintenus 1 s) | manuel |

## Hors périmètre
- Son (voir la spec audio à venir).
- Cadrage dédié aux écrans 4:3 : l'image y est rognée sur les côtés.
- La bulle « J'ME.. » coupée au bord droit fait partie de l'illustration : gardée telle quelle.

## Notes techniques
- Core : `Title/TitleSequence.cs` (phases, zoom, fondus), `Geometry/CoverFit.cs`.
- Godot : `UI/TitleNode.cs`, `World/GameApp.cs`. Captures : `--introshots=DIR`.
- Seule image bitmap du jeu ; elle est libérée en ouvrant la carte.
