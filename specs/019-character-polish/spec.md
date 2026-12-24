# 019 — Personnages : matières peintes & animations fluides

> Source : demande joueur « plus de textures aux personnages, animations plus smooth, polir le tout » · Statut : implémentée (démo)

## Contexte
Depuis la spec 010 le décor est « peint », mais les personnages restent en **aplats** : ils paraissent collés sur l'image.
Côté animation, les poses sont calculées par état (`if (running) … else …`) et **changent d'un coup** : repos → course,
saut → chute, fin de batte, demi-tour. Les pieds glissent en course et rien ne « suit » le mouvement du corps.

Choix validés : **tous les personnages, Eddy en priorité** ; style **BD peinte** (matières lisibles, lavis, hachures) ;
animation **fluide et réactive** (transitions courtes, inertie des accessoires, **aucun délai ajouté aux commandes**).

## User stories
- En tant que joueur, je veux reconnaître les matières (poils, tissu, cuir, bois, métal martelé) sur les personnages.
- En tant que joueur, je veux que les poses s'enchaînent sans saut, sans que le personnage réponde moins vite.
- En tant que joueur, je veux que cheveux, sac, tunique et queues suivent le mouvement avec un léger retard.
- En tant que joueur sur Raspberry Pi, je veux que cela ne coûte rien en fluidité.

## Critères d'acceptation

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| CP-01 | une matière (`MaterialTexture`) | on la génère deux fois | résultat identique ; luminance dans `[0,1]`, contraste perceptible mais limité (écart max − min entre 0,1 et 0,75) ; moyenne ≥ 0,7 | `MaterialTextureTests.CP01_*` |
| CP-02 | une matière affichée en répétition | on compare les bords opposés | le raccord n'est pas plus marqué que le grain intérieur (tuile sans couture) | `CP02_*` |
| CP-03 | une épine de membre (jambe, queue, tentacule) | on construit le maillage (`LimbMesh`) | un seul maillage (encre + remplissage + bouts ronds), aucun `NaN` même avec des points confondus, indices valides, encre d'épaisseur constante, coordonnées de texture ancrées à la longueur du membre | `LimbMeshTests.CP03_*` |
| CP-04 | un changement de pose (`PoseBlend`) | la transition démarre | la valeur affichée est **continue**, rejoint exactement la cible à la fin de la durée, et le résultat ne dépend pas du nombre d'images par seconde | `PoseBlendTests.CP04_*` |
| CP-05 | Eddy en appui pendant la course | le corps avance de `d` px | le pied posé recule de `d` px (±10 %) dans le repère du corps : **il ne glisse pas** ; la trajectoire du pied est continue sur tout le cycle | `RunCycleTests.CP05_*` |
| CP-06 | Eddy passe de repos à course, saut, chute, batte, désamorçage | on compare deux images à 60 fps | aucune partie du corps ne saute : main, pied et tête bougent d'une image à l'autre de moins de 16 px (hors batte et appui de course) | `EddyAnimatorTests.CP06_*` |
| CP-07 | un coup de batte | la hitbox devient active (0,04 s) | la batte dessinée est **exactement** sur l'angle de référence : le fondu n'ajoute aucun retard | `EddyAnimatorTests.CP07_*` |
| CP-08 | un accessoire souple (`FollowThrough` : cheveux, sac, tunique, queue) | le corps démarre, s'arrête ou se téléporte | il part en retard, dépasse puis revient au repos (< 1 s), reste borné, et donne le même mouvement à 30, 60 et 144 fps | `FollowThroughTests.CP08_*` |
| CP-09 | un demi-tour | le personnage change de sens | la silhouette pivote en ≤ 0,1 s sans jamais devenir plate ; pendant un coup de batte elle est immédiatement du bon côté | `TurnAroundTests.CP09_*` |
| CP-10 | les personnages à l'écran | on mesure les appels de dessin (`--perfdiag`) | Eddy et ennemis coûtent **au plus autant** d'appels qu'avant ; allocations ≤ 16 Ko / image (PF-06) | `--perfdiag`, `--perfbench` |
| CP-11 | un ennemi animé | son état change (mèche allumée, visée, charge) | l'allure change sans saut de phase ; l'animation avance à chaque image affichée et se fige pendant l'arrêt sur image | manuel (`--charshots`), selftest `CP-11` |
| CP-12 | les 7 personnages | en jeu | matières lisibles, ancrées au corps (elles ne « nagent » pas), lavis d'ombre cohérents, encre nette | manuel (`--charshots`) |
| CP-13 | règles, hitboxes, physique | — | aucun changement : tests et `--selftest` existants verts | CI |

### Révision 2 — un personnage d'un seul tenant

> Retour joueur : « ça rajoute des détails, mais les personnages sont encore formés de formes séparées, au lieu de former un
> tout intégré, fondu et cohérent » · « je n'aime pas les sourcils ajoutés ».
> Choix sur planche : **contour unique** (piste A), **corps souple**, **Eddy d'abord** puis les 6 autres après validation.

| ID    | Étant donné | Quand | Alors | Test |
|-------|-------------|-------|-------|------|
| CP-14 | Eddy, dans toutes ses poses | on le dessine | l'encre noire n'entoure que la **silhouette entière**, en un seul appel de dessin ; entre deux parties il ne reste qu'un trait fin dans une teinte de la matière, et aucun entre deux morceaux de la même matière (manche et tunique) ; une seule lumière éclaire tout le corps | manuel (`--charshots`) |
| CP-15 | la colonne vertébrale (`SpineWarp`) | le torse se penche, se courbe ou s'étire | le torse se **plie progressivement** du bassin à la nuque, sans pli ni déchirure ; droit, il est inchangé ; au-dessus de la nuque, la tête et les épaules restent rigides ; étiré, il s'amincit | `SpineWarpTests.CP15_*` |
| CP-16 | Eddy au repos, en course, en saut, à la batte | la pose évolue | le bassin et la nuque n'ont pas le même angle (le corps ondule) ; la batte reste exactement sur son angle de référence (CP-07) | `EddyAnimatorTests.CP16_*` |
| CP-17 | le visage d'Eddy | en jeu | épuré : des yeux, une bouche, des joues ; ni sourcils, ni nez, ni oreilles | manuel (`--charshots`) |
| CP-18 | les bras d'Eddy | dans toutes les poses | l'épaule part du bord du torse, la manche prolonge la tunique et le bras va d'un seul trait jusqu'à la main ; la main reste à portée (jamais d'étirement), le coude ne saute pas et plie dans un sens naturel ; le bras libre passe devant le corps et balance ; la batte se frappe **à deux mains** | `EddyArmTests.CP18_*` + manuel |

## Hors périmètre
- Décor, HUD, objets (TNT, grenades, collectibles), effets, audio.
- Taille et proportions des personnages, hitboxes, vitesses.
- Sprites ou images peintes à la main : tout reste procédural.

## Notes techniques
- **Matières** : textures de luminance 128 × 128 générées en C# (`Core/Fx/MaterialTexture`), multipliées par la couleur du
  polygone. Un polygone texturé coûte le même appel de dessin qu'un aplat. Les coordonnées sont prises dans le repère du
  corps **avant** transformation : la matière suit l'étirement, la vrille et le demi-tour.
- **Lavis** : couleur par sommet, fonction linéaire de la position (rendu identique quelle que soit la triangulation).
- **Membres** : `Core/Geometry/LimbMesh` remplace N lignes + N disques par une seule liste de triangles.
- **Poses** : `Core/Animation/EddyPose` (structure de nombres), `EddyPoser` (pose cible, fonction pure de l'état),
  `PoseBlend` (*inertialisation* : l'écart à la nouvelle cible est capturé puis amorti ; la cible n'est jamais filtrée,
  donc pas de retard), `EddyAnimator` (assemblage).
- **Contour unique** (CP-14) : le corps est dessiné deux fois. Première passe : `Paint` accumule l'encre de toutes les parties
  dans une seule liste de triangles. Deuxième passe : les remplissages la recouvrent, et seule la bordure extérieure dépasse.
- **Corps souple** (CP-15) : `Core/Animation/SpineWarp` courbe les sommets des vêtements après le calcul des coordonnées de
  texture : la matière se plie avec le corps.
- `FollowThrough` : ressort amorti piloté par la vitesse du corps, résolu sous forme exacte (indépendant des fps).
- Nouvel outil `--charshots=DIR` : gros plans des personnages, et bandes image par image des transitions.
