# Plateformes cibles

## Windows (tests en cours)
- Godot **4.6.x .NET** + SDK **.NET 10**. Ouvrir `game/project.godot`, F5.
- Export : preset **Windows x64** (`exports/windows-x64/EddyBoomOver.exe`, PCK embarqué).
- Manettes : XInput (Xbox) et DirectInput/SDL (PS4/PS5, 8BitDo, génériques). Le menu Pause liste les manettes détectées.

## Linux arm64 — Raspberry Pi 4/5 + RetroPie (cible future)
- Rendu **Compatibility** (OpenGL ES 3 / GL 3.3) imposé dans `project.godot` → OK sur le GPU VideoCore VI/VII.
- Preset **Linux arm64 (Raspberry Pi / RetroPie)** → `exports/linux-arm64/EddyBoomOver.arm64` (+ dossier `data_EddyBoomOver_linuxbsd_arm64` .NET).
- Lancement comme « port » RetroPie :
  ```bash
  mkdir -p ~/RetroPie/roms/ports/eddy-boom-over
  cp -r exports/linux-arm64/* ~/RetroPie/roms/ports/eddy-boom-over/
  cp tools/retropie/eddy-boom-over.sh ~/RetroPie/roms/ports/
  ```
  Redémarrer EmulationStation → *Ports* → *eddy-boom-over*. Quitter : **Select + Start** maintenus 1 s.
- Points à valider sur le matériel (spec 006, tâches manuelles) : 60 FPS en 1080p, mapping des manettes RetroPie, son ALSA.

## Pourquoi pas d'images bitmap ?
Le style (trait noir épais, aplats) est dessiné en code (`game/scripts/Render/Toon.cs`) : zéro asset à charger, net à toutes les résolutions, et léger pour le Pi. Les sprites définitifs pourront remplacer ce rendu sans toucher au Core.

Seule exception : l'illustration de l'écran-titre (`game/assets/title/title.jpg`, spec 020), libérée dès que la carte s'ouvre.
