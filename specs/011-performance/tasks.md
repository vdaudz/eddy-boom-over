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
- [ ] Mesure réelle sur Raspberry Pi (à faire par le mainteneur)
