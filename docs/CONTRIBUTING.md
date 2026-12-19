# Branches & Pull Requests

- `main` est **protégée** : aucun push direct, PR obligatoire, CI verte requise.
- Une branche par spec/feature : `feat/007-world-map`, `fix/cb07-batted-cat`, `spec/008-audio`.
- Cycle : `spec:` (PR de spec, relue) → `test:` + `feat:` (implémentation) → PR avec captures.

## Protéger `main` (une fois, sur GitHub)
*Settings → Branches → Add branch ruleset* (ou *Add rule*) sur `main` :
1. ✅ Require a pull request before merging
2. ✅ Require status checks to pass → `Core (xUnit)` et `Godot selftest (headless)`
3. ✅ Block force pushes

## Workflow local
```bash
git switch -c feat/NNN-ma-feature
# 1. specs/NNN-ma-feature/spec.md  2. tests rouges  3. code  4. selftest
dotnet test tests/EddyBoomOver.Core.Tests && godot --headless --path game -- --selftest
git push -u origin feat/NNN-ma-feature   # puis ouvrir la PR
```
