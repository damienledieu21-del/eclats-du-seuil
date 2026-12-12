# Essai complet du jeu, 10 décembre 2026 (soir)

Demande de Damien (10 décembre 2026, 21 h 46) : « Fais un essai complet du jeu toi-même : tu pars du début, tu explores vraiment toutes les cartes en regardant tout ce qu'il y a à regarder, et tu me fais un rapport à la fin. »

Choix de Damien pour la méthode (même soir) :

- **Mélange** : le moteur passe tout en revue, et je joue à la main les lieux clés dans le jeu construit, avec des captures d'écran.
- **Tout ce qui existe** : les Vallons, les intérieurs, les dessous, l'Envers.
- **Parties préparées** : un vrai début de partie, puis des sauts de niveau par des sauvegardes préparées.
- **Rapport d'abord** : ce rapport, avec les choix à faire, puis les corrections.

Ce document est un rapport : **aucune règle, donnée ni code du jeu n'a changé**.

## Comment l'essai a été fait

- **Jeu construit** depuis `main` (`9ce3917`, V3.14.4), sur le PC de Damien. J'ai lancé une nouvelle partie : l'histoire jusqu'au niveau 2, puis la porte du moulin.
- **Partie de tournée** préparée pour l'essai et jamais livrée dans le dépôt :
  - niveau 25 (le plafond du jeu), le meilleur équipement jusqu'au niveau 25, 10 potions ;
  - les 23 points sûrs des Vallons découverts, tous les passages ouverts ;
  - j'ai fait les 23 voyages rapides, avec une ou deux vues à chaque arrivée.
- **Partie dans l'Envers** : reprise à l'autel de l'Aube, puis passage de la faille vers la surface.
- **Intérieurs et dessous** : l'herboristerie du Bourg et les galeries de la mine.
- **Relevé par le moteur**, sur les 41 zones :
  - réciprocité des portes ;
  - accessibilité de chaque point sûr, porte, PNJ, récolte, pêche et créature sur une grille de marche (rayon 0,5 m) ;
  - créatures hostiles près des points sûrs, des portes et des chemins ;
  - niveaux des lieux le long des routes.
- **Sondes moteur** pour vérifier ce que j'ai vu en jeu : le loup du réveil, les morsures, le rôdeur du chemin du nord.
- **Sauvegardes de Damien** : remises à l'identique à la fin. Les cinq fichiers ont été comparés octet par octet avec la copie faite avant l'essai.

**Limite importante.** Entre deux captures, le jeu continue de tourner pendant que je réfléchis : plusieurs secondes s'écoulent. Je ne peux donc pas juger le combat en temps réel (parade parfaite, esquive, rythme). Mes deux chutes en jeu viennent de là, pas d'un défaut : au moteur, depuis la même sauvegarde, la morsure du loup fait 9 PV (10 bruts, moins l'armure) toutes les 1,5 s. Le ressenti du combat reste à juger par Damien.

## Ce qui marche bien

- **Début de partie** : carte de chapitre, création du personnage, place du village, dialogue d'Odile, coffre des veilleurs (7 pièces), équipement au clic (« effet à la prochaine halte »).
- **Fabrication** : récolte du filon du moulin (repousse en 20 s), ferrure à la forge (K), Maëlle qui la pose. Niveau 2, +60 XP et +50 cuivre arrivent bien.
- **Voyage rapide** :
  - les 23 destinations fonctionnent ;
  - le voyage compte comme une halte (PV pleins, équipement appliqué) ;
  - la carte s'ouvre sur la page du point où l'on est.
- **Intérieurs et dessous** :
  - l'herboristerie est meublée, chaleureuse, avec sa vue « maison de poupée » quand la caméra sort des murs ;
  - la galerie d'entrée de la mine a ses torches et son point sûr.
- **Envers** : ciel violet, arbres renversés suspendus, herbe sombre, failles bien visibles des deux côtés. L'aller-retour par la faille fonctionne.
- **Bourg d'Aube** : vivant (étals, foule, gardes, PNJ nommés).
- **Moteur** :
  - **0 écart** de réciprocité sur les portes ;
  - dans les 41 zones, **tous** les points sûrs, portes, PNJ, récoltes, coins de pêche et créatures sont accessibles (passages ouverts) ;
  - la progression des niveaux le long des routes suit les chapitres (village 1, ruines 6, carrière et hameau 6, plaine de l'est 11, tour de guet 11, camp des rôdeurs 16, route d'Ambre jusqu'à 22).

## Défauts trouvés

Classement : **majeur** (gêne le jeu ou trompe le joueur), **moyen** (se voit tout de suite), **mineur**.

### Majeurs

1. **Le loup du réveil revient en écho presque invisible** (tutoriel, étapes frapper, garder, parer).
   - Ce qui se passe :
     - pendant le réveil, les loups du moulin reviennent **5 s** après leur mort (V2.96) ;
     - le rendu les traite comme « revenus d'entre les morts » (`EchoLooks.Of`) : un petit loup **bleu pâle translucide**, discret en plein jour, souvent caché par l'établi ;
     - son cadre de cible dit « Loup 150/150 ».
   - En jeu : j'ai cru être mordu par un loup invisible. Le héros, entamé et sans potion (les deux bues pendant le tutoriel), est tombé au tutoriel.
   - Sonde moteur : `loup1` meurt à 19,9 s, `loup1_v2` est là à 24,9 s.
   - Proposition : pendant le réveil, ces loups reviennent **avec leur rendu ordinaire** (pas d'écho). Question 1.
2. **Les points sûrs sont souvent loin de ce qu'ils nomment, et la caméra plonge.**
   - Avec la vue par défaut, on voit environ 15 m autour du héros. Après un voyage rapide, on arrive dans l'herbe, au bord d'un chemin, sans voir le lieu.
   - Distance entre le point sûr et le repère du lieu le plus proche (relevé sur les données, au rectangle englobant de l'obstacle ; rochers, haies, arbres ordinaires et rivières mis à part) :

     | Point sûr | Repère le plus proche | Distance |
     |---|---|---|
     | Gué de la vallée | cabane du pêcheur (rivière à 26 m) | 66 m |
     | Pied du fort | palissade du fort | 56 m |
     | Château viticole | grange du chai (château à 66 m) | 43 m |
     | Pontons du lac | maisons sur pilotis | 33 m |
     | Hameau des mineurs | première maison | 32 m |
     | Place du marché du Bourg | puits | 31 m |
     | Arbre millénaire | l'arbre lui-même (le cercle des druides est à 18 m) | 29 m |
     | Pied de la cascade | falaise de la cascade (des rochers à 14 m) | 26 m |
     | Parvis de l'abbaye | façade en ruine | 22 m |
     | Lacets du col | tour de guet isolée | 141 m |
     | Lisière des terres grises | premier arbre mort à 119 m, ravin à 359 m | – |

   - À l'inverse, la place du village, la place du Bourg, la ferme des champs, le hameau et le camp de la carrière sont à 3 à 8 m de leurs maisons ou de leurs murs : là, on voit le lieu.
   - Depuis « Devant le fort », on ne voit pas le fort dans la vue par défaut. La vue basse (touche C) le montre.
   - Question 2.

### Moyens

3. **Abbaye en ruine** :
   - à l'image, des rangées de rochers blancs et quelques poteaux sombres ;
   - ni nef, ni murs, ni cloître reconnaissables ;
   - c'est la limite connue (« murs en habit d'éboulement en attendant leurs modèles »), mais le lieu ne se reconnaît pas. Question 3.
4. **Place du marché du Bourg** :
   - on arrive au milieu d'une immense esplanade de sable vide ;
   - les maisons autour n'apparaissent qu'après une quinzaine de secondes (chargement par morceaux) ;
   - pendant ce temps, on se croit au bord du vide.
5. **Terres corrompues du Seuil** :
   - à la lisière comme près de la faille de l'Envers, tout est vert et ensoleillé ;
   - à corruption nulle, rien ne dit « corrompu » alors que le nom l'annonce.
6. **Neige des hauteurs** (pied de la tour de signal) :
   - sol blanc uniforme, surexposé, sans relief ;
   - fougères et touffes d'herbe vert vif posées dessus.
7. **Feu de camp de Gaspard** :
   - c'est un disque orange plat (le marqueur d'atelier « braises », un cylindre) ;
   - aucun vrai feu (bûches, pierres, flammes) ;
   - le four de Firmin a aussi pour marqueur une sphère, mais un modèle de four du catalogue (`BreadOven`) est posé à côté quand il existe : je ne l'ai pas vu en jeu, donc pas jugé.
8. **Caméra cachée par le décor** :
   - au pied du moulin, la caméra se colle au mur : pendant tout un combat, le loup n'est jamais visible ;
   - en forêt, un sapin couvre la moitié de l'écran ;
   - près des bâtiments, la caméra descend au ras du sol.
9. **Pontons du lac** : aucun ponton ni barque (modèles en attente).
10. **Arbre millénaire** : je ne l'ai pas trouvé à vue depuis son point sûr. Il est à 29 m, et sa couronne est sans doute au-dessus de la caméra plongeante.

### Mineurs

11. **Quête sautée** : après « Je sais me battre » (le réveil sauté), le journal affiche « Le réveil · **accomplie** ».
12. **Odile, sans réaction** : à la réponse « Votre fils ne sortirait-il pas la nuit ? », le dialogue se ferme sans réplique d'Odile. Elle est vexée (confiance −1), mais le joueur ne le voit pas.
13. **Atelier du moulin** : les 8 meubles ont tous la même icône de coffre.
14. **Bannière de niveau** : « Niveau 2 » s'affiche par-dessus quatre autres messages au même endroit (porte, expérience, pièces).
15. **Libellé de la faille** : « F : passer la porte (Faille vers les Vallons) ». « Passer la faille » irait mieux.
16. **Mini-carte** : elle devient noire, avec seulement des points, dans les endroits pas encore explorés et parfois juste après une halte.
17. **Bord du monde** : depuis la lisière des terres grises, la fin du sol et un plan d'eau se voient à l'horizon.
18. **Pas de régénération** des PV hors combat : 145 sur 280 pendant une trentaine de secondes. Seules la halte et le voyage soignent. À confirmer comme choix.
19. **Niveau des lieux** : avec un héros de niveau 25, tous les lieux affichent « niveau 23 », le village compris (mise à l'échelle sur le joueur). À confirmer comme choix.
20. **Rôdeur du chemin du nord** :
    - le rôdeur des pierres du Seuil (niveau 21) se met en combat au passage sur le chemin du nord (7 m, aggro 9 m) ;
    - sonde moteur aux niveaux 6 et 11 : il ne touche pas un héros qui continue sa route ;
    - simple remarque.

### Relevé du moteur, à garder en tête

- **Intérieurs très serrés** pour un personnage de 0,5 m de rayon : la forge (1 à 2 m² où marcher), le moulin (2 m²), la cuisine de l'auberge (1 m²), la chaumière (1 m²), les meules du moulin (2 m²) et la tour (5 m²). Tout y reste accessible, mais on y bouge à peine.
- **Créatures hostiles tout près d'un chemin ou d'une porte** (hors loups du moulin, voulus) :

  | Créature | Niveau | Près de |
  |---|---|---|
  | bandit à l'épée 4 | 6 | 2 m du chemin du lac |
  | archer 3 | 11 | 5 m de la porte de la tour, 3 m du chemin du nord |
  | sanglier 5 | 1 | 7 m du chemin des champs |
  | sanglier 8 | 6 | 6 m du chemin de l'est |
  | loups de nuit 1 et 4 | 1, la nuit | 3 à 4 m de la porte du souvenir |
  | écho de l'abbaye 3 | 20 | 6 m de la porte du dortoir |
  | bandit de la mine 1 | 18 | 3 m du chemin de la bouche |
  | écho de nuit de la chute 1 | 10, la nuit | sur le sentier de la cascade |

  À trier : voulu (embuscade) ou à éloigner, comme le sanglier de Gaspard au V3.14.4.

## Questions pour Damien

1. **Loup du réveil** (défaut 1). Pendant le réveil, les loups du moulin qui reviennent :
   - **A** (recommandé) : gardent leur rendu ordinaire. L'écho reste réservé aux bêtes revenues hors du tutoriel.
   - **B** : restent des échos, mais plus visibles (solidité plus forte, nom « Écho de loup »).
   - **C** : on ne change rien.
2. **Points sûrs loin de leur lieu** (défaut 2) :
   - **A** (recommandé) : rapprocher les points sûrs concernés à 10 m au plus de leur repère (gué, fort, château, pontons, mineurs, marché, arbre, cascade, abbaye, col, lisière), sans toucher aux chemins ni aux créatures ;
   - **B** : garder les points sûrs, mais tourner la caméra vers le repère à l'arrivée ;
   - **C** : une vue par défaut moins plongeante ou un dézoom plus loin à la molette ;
   - A et C peuvent aller ensemble.
3. **Abbaye, pontons, feu de camp** (défauts 3, 7 et 9) :
   - commander des modèles (dépense de crédits, ton accord) ;
   - ou les faire en code d'ici là (murs de nef et de cloître en pierre, pontons en planches, feu de bûches) ;
   - ou attendre.
4. **Petits défauts 11 à 17** : je les corrige d'un coup ? Il y a la quête « accomplie » à la place de « passée », la réplique d'Odile vexée, les icônes des meubles, la bannière de niveau qui recouvre, « passer la faille », la mini-carte noire et le bord du monde.
5. **Choix à confirmer** (18 et 19) : pas de régénération hors combat ; niveau des lieux affiché à l'échelle du joueur.
6. **Créatures près des chemins** (tableau ci-dessus) : on les trie ensemble, ou je propose une liste de celles à éloigner ?

## Ce qui n'a pas été vu à la main

Le relevé du moteur couvre ces lieux (accès, portes), mais pas leur image :

- les autres intérieurs : auberge et étages, chapelle, guilde, maison du joueur, boulangerie, épicerie, mercerie, tour, grange, chaumière ;
- les autres dessous : grottes noyées, crypte de l'abbaye et de la chapelle, égouts, galeries du Seuil et des éclats, mine (filons et cristaux), grotte de la cascade ;
- les douze lieux de l'Envers au-delà de l'autel de l'Aube ;
- les chapitres 2 à 5 joués de bout en bout (le chapitre 2 a été essayé au moteur le même jour, [ESSAI_JOUE_2026-12-10_SOIR.md](ESSAI_JOUE_2026-12-10_SOIR.md)).

## Réponses de Damien (10 décembre 2026, vers 22 h 45)

1. **Loup du réveil** : **rendu normal**. Pendant le réveil, les loups du moulin qui reviennent gardent leur rendu ordinaire. L'écho reste pour les bêtes revenues hors du tutoriel.
2. **Points sûrs** : **rapprochés à 10 m au plus de leur repère**, sans toucher aux chemins ni aux créatures. Cela concerne le gué, le château, les pontons, les mineurs, le marché, l'arbre millénaire, la cascade et l'abbaye.
   - « Pied du fort », « Lacets du col » et « Lisière des terres grises » **ne bougent pas** (cas limites, recommandation retenue).
3. **Abbaye, pontons, feu de camp** : **commander des modèles**. Le budget en crédits Tripo reste à fixer : Damien a demandé combien il en reste, et je ne peux pas voir le solde de son compte depuis la session.
4. **Petits défauts 11 à 17** : **tous corrigés d'un coup**.
5. et 6. : pas encore de réponse (régénération hors combat, niveau des lieux affiché, tri des créatures près des chemins).

## Suites (V3.16, 11 décembre 2026, PR #362)

Décisions de Damien du 11 décembre 2026 (vers 20 h 40) pour les questions 5 et 6 : les points de vie remontent lentement hors combat ; le nom d'un lieu affiche son niveau de départ.

- Défaut 18 (régénération) : **V3.16.1**, 6 s hors combat puis 2 % des PV maximaux par seconde (provisoire).
- Défaut 19 (niveau des lieux) : **V3.16.2**, « Village · niveau 1+ ».
- Créatures près des chemins (question 6) : **V3.16.3**, tableau avant/après dans [MONDE.md](MONDE.md#réglages-et-défauts-des-vallons-v316-11-décembre-2026) ; la sentinelle de la mine et le bandit de grand chemin du lac sont gardés en embuscade, les sept autres éloignés.
- Défauts 4 (marché vide), 6 (neige des hauteurs), 8 (caméra), 17 (bord du monde) : corrigés dans Unity, **à vérifier à l'essai** ([UNITY.md](UNITY.md#réglages-et-défauts-v316-11-décembre-2026)).

