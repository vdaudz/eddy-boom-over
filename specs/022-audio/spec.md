# 022 — Audio : Effets sonores (SFX) & Trames musicales par niveau

> Source : demande utilisateur · Statut : implémentée

## Contexte
Ajouter un système audio complet **100 % procédural** (aucun asset binaire externe, aucune dépendance tierce), cohérent avec la direction procédurale d'*Eddy Boom Over* :
- Des effets sonores cartoon (SFX) pour les déplacements, la batte, les bombes, les explosions, le désamorçage, les collectibles, la magie, les ennemis, le boss, les morts et l'interface.
- Une trame musicale stéréo distincte, bouclée sans clic et adaptée à chaque ambiance :
  - **Plage `P-1` (« L'Oasis Explosive »)** : **Reggae / Roots Dub tropical** (86 BPM, Sol majeur, batterie *one-drop*, guitare *skank* en contretemps avec écho dub stéréo, orgue Hammond *bubble*, basse dub ronde, mélodie steel pan).
  - **Marais `1-1` (« Le Marais de la Litière »)** : **Bayou Cartoon** (114 BPM, Ré dorien, basse rebondissante, banjo/marimba marécageux, bois espiègle, percussions bois/grenouille).
  - **Enfer `2-1` (« L'Enfer du Volcan »)** : **Hard Rock / Cartoon Metal volcanique** (142 BPM, Mi phrygien, double-kick, power chords saturés stéréo, basse lourde, lead enflammé).
  - **Boss `2-1` (Chat-Bombe Suprême)** : **Electro-Metal Boss** (162 BPM, Do mineur harmonique, basse galopante à l'octave, cuivres/orgue dramatiques, roulements de caisse claire).
  - **Carte du monde** : **Aventure Cartoon** (108 BPM, Fa majeur, arpèges marimba/harpe, basse pizzicato, mélodie optimiste).

## Critères d'acceptation

| ID | Étant donné | Quand | Alors | Test |
|----|-------------|-------|-------|------|
| AU-01 | chaque valeur de `SfxId` | on appelle `SfxSynthesizer.Synthesize(id)` | buffer PCM mono 32 000 Hz non vide, fini (pas de NaN/Inf), audible (`RMS > 0.01`), sans clipping (`max(|s|) <= 1.0`), formes d'onde distinctes selon le son | `AudioSynthesizerTests.AU01_*` |
| AU-02 | chaque `LevelTheme` (+ état boss) et la carte | on interroge `MusicSelector` | chaque niveau reçoit une piste musicale distincte (`Swamp`, `Beach`, `Hell`, `Boss` si boss actif, `WorldMap`) | `AudioSynthesizerTests.AU02_*` |
| AU-03 | chaque valeur de `MusicTrackId` | on appelle `MusicComposer.Synthesize(id)` | boucle stéréo 32 000 Hz de durée exacte (BPM × mesures), rendue en 2 passes sans clic à la couture (`|fin - début| < 0.25`), tempos ordonnés `Beach < WorldMap < Swamp < Hell < Boss`, énergie contretemps présente sur `Beach` (reggae) | `AudioSynthesizerTests.AU03_*` |
| AU-04 | `SfxCooldownTracker` | plusieurs déclenchements rapprochés | anti-spam par `SfxId` ; les `GoldenKitten` consécutifs montent en hauteur (combo) puis retombent après une pause | `AudioStateTests.AU04_*` |
| AU-05 | `AudioState` | modification volume / mute / pause / JSON | volumes bornés dans `[0, 1]`, mute coupe les gains, pause atténue la musique (ducking), sérialisation JSON tolérante aux entrées vides/corrompues | `AudioStateTests.AU05_*` |
| AU-06 | chaque `DeathCause` et chaque `MagicEffect` | on appelle `AudioEvents.ForDeath` / `ForMagic` | aucune exception ; correspondances cohérentes vers les `SfxId` | `AudioSynthesizerTests.AU06_*` |
| AU-07 | `GameActions.Mute` | on inspecte `DefaultBindings` | touche `M` associée sans conflit avec `GameActions.Gameplay` ni `Restart` | `AudioStateTests.AU07_*` |
| AU-08 | le jeu lancé en moteur | on joue l'intro, `1-1` (et ses astuces), la carte, `P-1` puis `2-1` (boss) | `AudioManager` crée les bus `Music`/`SFX`, joue les SFX (intro, astuces, gameplay) et bascule vers `WorldMap`, `Swamp`, `Beach`, `Hell`, `Boss` puis retour `Hell` | selftest + selftest-hell |

## Notes techniques
- Core : `src/EddyBoomOver.Core/Audio/` (`AudioIds.cs`, `AudioState.cs`, `SynthDsp.cs`, `SfxSynthesizer.cs`, `MusicComposer.cs`).
- Godot : `game/scripts/Audio/AudioManager.cs` (autoload), bus `Music` & `SFX`, crossfade stéréo, ducking, persistance `user://audio.json`, bascule mute `M` et affichage dans le panneau Pause (`Hud.cs` couche dynamique).
- Carte du monde sans toucher `WorldMapNode.cs` (compatibilité PR #9) : `game/scripts/UI/WorldMapNode.Audio.cs` (classe partielle exposant `_nav.SelectedIndex` et `_shakeTimer`) observée par `AudioManager` via `SceneTree.NodeAdded`.
- Écran-titre (`TitleNode.cs`) : `TitleFuse` (mèche grésillante dédiée sans miaulement), `Explosion` (BOOM), `TitleStinger` (jingle d'apparition du titre), `TitleStart` (confirmation lors du passage vers la carte) ; `M` ignoré par `IsAnyPress`.
- Astuces (`TipBubbleNode.cs`) : `TipOpen` (bulle BD *plop-ding* douce à l'ouverture), `TipClose` (*poup* discret au début de la disparition).
- Format Godot `AudioStreamWav` : `LoopEnd` exprimé en *frames* par canal (pas en octets).
