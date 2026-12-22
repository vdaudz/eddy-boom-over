# Game Design Document (GDD) — Concept Crossover : *Game Over × Exploding Kittens*

## 1. Pitch & Concept Global

Un jeu de **plateforme 2D style cartoon** dynamique et vertical (inspiré de *Rayman*), mêlant l'humour slapstick d'essai-erreur de la BD **Game Over** (Midam) et la folie absurde/explosive du jeu **Exploding Kittens**.

* **Philosophie :** Aucune règle compliquée. Prise en main immédiate, rythme nerveux, morts hilarantes et réapparitions ultra-rapides.

---

## 2. Direction Artistique & Caméra

* **Style visuel :** Épuré, lisible et déjanté dans la veine d'*Exploding Kittens* (traits noirs épais, aplats de couleurs francs, expressions faciales exagérées, yeux globuleux). Public cible : ado / jeune adulte, humour comique et cool.
* **Caméra :** Vue **très éloignée (zoom out)** à la *Rayman* pour offrir un large espace de gameplay, une bonne lisibilité des pièges à venir et une verticalité marquée (chemins multiples, cordes, ponts suspendus).

---

## 3. Le Héros : Le Petit Barbare

* **Design :** Petit format, drôle et expressif, fidèle au Petit Barbare de *Game Over* (casque à cornes/pointes, tunique violette, batte cloutée).
* **États & Animations clés :**
  * `Idle` (Attente)
  * `Run` (Course nerveuse)
  * `Jump` / `Double Jump` (Saut agile)
  * `Attack` / `Swing` (Coup de batte cloutée pour frapper ou renvoyer les bombes)
  * `Defuse` (Action de désamorçage avec une pince)
  * `Game Over` (Animations de mort absurdes : calciné, électrocuté, soufflé en toast, etc.)

---

## 4. Bestiaire & Obstacles

* **Chat-Bombe :** Ennemi mobile avec une mèche allumée. Peut être renvoyé à la batte ou désamorcé.
* **Gueule-Plante :** Ennemi statique sur les rebords qui claque des dents.
* **Patate-Cratères :** Créature rebondissante servant d'obstacle ou de trampoline.
* **Grenadier :** Monstre en bouée canard qui lance des grenades ; on les lui renvoie à la batte (spec 017).
* **Chat Zombie :** Ennemi lent rôdant sur les plateformes et échafaudages.
* **Pieuvre Géante (3 yeux) :** Menace située dans les fosses d'acide/eau toxique en bas de l'écran.
* **Chat-Laser :** Tire des faisceaux lasers croisés (référence au pointeur laser d'*Exploding Kittens*).
* **Pièges mécaniques :** Troncs cloutés suspendus, caisses de TNT, pics, et lasers déclencheurs.

---

## 5. Collectibles & Interface (UI)

* **Collectibles :**
  * **Chatons dorés :** Équivalent des *Lums* dans *Rayman* (guident le joueur sur les trajectoires de saut).
  * **Tacocats :** Bonus de score / objets cachés.
  * **Kits de désamorçage (Pinces / Lasers) :** Permettent de désactiver les chats-bombes ou pièges.
* **Objet magique (un par niveau, dans un détour) :** potion en Erlenmeyer ou baguette, tirée au hasard, à l'effet imprévisible et parfois mortel (spec 016).
* **HUD minimaliste :**
  * Vies (cœurs en forme de têtes de chats) en haut à gauche.
  * Compteur `DEFUSE` (chats désamorcés) et collectibles.
  * Barre de progression vers la sortie (`EXIT ->`) en haut à droite.

---

## 6. Structure des Mondes & Progression

* **Carte du monde (Overworld Map) :**
  1. **Monde 1 : Le Marais de la Litière** (Niveaux 1-1 à 1-3 + Boss *Gueule-Plante*)
  * **Escale plage : L'Oasis Explosive** (niveau P-1, entre les mondes 1 et 2)
  2. **Monde 2 : Cratère Patate & Collines TNT** (Niveaux 2-1 à 2-3)
  3. **Monde 3 : L'Usine de Chats-Bombes** (Niveaux 3-1 à 3-3)
  4. **Monde 4 : Le Volcan de la Grande Explosion** (Niveaux 4-1 à 4-2 + Boss final)
  5. **Zone bonus / Thème : Le Cimetière des Vies Perdues**
* **Combat de Boss (ex: Chat-Bombe Suprême) :**
  * Arène multi-niveaux avec champignons trampolines, lasers et compte à rebours.
  * Le joueur doit renvoyer les bombes à la batte et atteindre le bouton vert `DEFUSE!` pour vider la barre de vie du boss.

---

## 7. Instructions pour l'Agent de Programmation (MVP suggéré)

Pour démarrer le prototype technique :

1. **Contrôles de plateforme 2D réactifs :** Déplacement gauche/droite, saut + double saut, escalade d'échelles/cordes et coup de batte (`Swing`) avec une hitbox capable de renvoyer un projectile (`Chat-Bombe`).
2. **Caméra :** Suivi fluide du joueur avec un ratio dézoomé (vue large).
3. **Système de mort/respawn instantané :** Contact avec un piège = animation `Game Over` rapide + réapparition au dernier checkpoint sans écran de chargement.
4. **Niveau de test (Vertical Slice) :** Créer une salle unique inspirée du *Marais de la Litière* contenant : un pont de corde, une fosse toxique, 2 Chats-Bombes, 1 Gueule-Plante, une caisse TNT, un tracé de Chatons dorés et un panneau `EXIT`.