# 011 — Tâches

- [x] Profilage : mode `--perfbench` (frame, CPU, allocations, GC, rendu) + mesures de référence
- [x] Spec rédigée
- [x] Tests rouges PF-01, PF-03, PF-04
- [x] Core `Diagnostics/FrameStats`, `Geometry/ViewCull` → tests verts
- [x] Piste 1 : interpolation physique + resets sur téléport (PF-01, PF-02)
- [x] Piste 2 : culling hors écran (PF-05) + suppression des allocations par frame (PF-06)
- [x] Piste 3 : précuisson des couches de fond (PF-07)
- [x] `dotnet test`, `dotnet build`, `--selftest` (High & Low), `--perfbench` avant / après
- [x] Captures avant / après (PF-08)
- [x] PF-09 : HUD statique redessiné seulement sur changement
- [x] Retour n° 2 : PF-10 (animation à chaque image + ombre lissée), PF-11 (physique 120 Hz PC / 60 Hz Pi), PF-12 (`jitter_fix=0`)
- [x] Selftest 23/23 en High (120 Hz) et Low (60 Hz), `--perfbench` 60 / 120 Hz
- [x] Retour n° 3 : spec PF-13 à PF-18, tests rouges (`BakeGridTests`, `RateEmitterTests`, `FrameStatsTests.PF16_*`, `TickRateTests.PF17_*`)
- [x] PF-13 décor fixe précuit, PF-14 pickups en sprites, PF-15 débit d'émission, PF-16 perfbench à l'horloge murale + `--perfdiag`, PF-17 60 Hz, PF-18 redessin une fois par image
- [x] Selftest 26/26 en High et Low, `--perfbench` High / Low, captures avant / après identiques
- [ ] Ressenti du saut validé sur PC par le mainteneur
- [ ] Mesure réelle sur Raspberry Pi (à faire par le mainteneur)
