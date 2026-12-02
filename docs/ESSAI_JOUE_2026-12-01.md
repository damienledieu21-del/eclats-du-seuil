# Essai complet joué par Claude du 1er décembre 2026 (éditeur Unity du PC de Damien)

Demande de Damien (30 novembre, 23 h 52) : « un test du jeu de A à Z », rapport complet à la fin.

Conditions :
- jeu lancé dans l'éditeur Unity du PC de Damien (8 Go, GTX 470, i5-760), joué par captures d'écran au clavier et à la souris, de 23 h 53 à 0 h 45 ;
- copie locale de Damien : elle ne contient **pas** les corrections des PR #283 à #295, encore en revue ; plusieurs défauts ci-dessous y sont déjà corrigés (colonne « Correction ») ;
- parties jouées : la partie de Damien (niveau 11, Bourg), puis une **nouvelle partie** (Damien a accepté que sa sauvegarde soit effacée) ; la sauvegarde niveau 11 reste dans `unity/Logs/EssaiAuto/20261201-000159/vallons.avant-essai.json` ;
- essai automatique « parcours complet » lancé dans la foulée (rapport `unity/Logs/EssaiAuto/20261201-000159/rapport.txt`).

## Ce qui marche

- Écran titre, confirmation « Effacer la sauvegarde ? », création du personnage (corps, coiffure, barbe, peau, cheveux, tenue), validation.
- Déplacements, caméra libre à la souris, molette.
- Tous les onglets du Bastion s'ouvrent : Personnage, Compétences, Arbre des éclats, Journal (principales, secondaires, carte d'aventurier, réputation), Atelier, Carte.
- Voyage rapide (Bourg vers Ferme des champs) : il fonctionne.
- Portes : les 18 portes du parcours automatique sont passées sans erreur ; les portes fermées le disent (« le lieu n'est pas encore reconstruit », « un ennemi est trop près »).
- Mort et reprise : « Rien de ce que tu as acquis n'est perdu », Entrée ramène à la Place du village avec toute la vie.
- Sauvegarde F6 : « Partie sauvegardée ».
- Aucune erreur dans la console sur les 48 étapes de l'essai automatique.

## Défauts trouvés

Gravité : **B** bloquant, **G** gênant, **M** mineur. « Correction » : PR qui le corrige déjà (non fusionnée) ou « à faire ».

### Début de partie

| # | Gravité | Défaut | Correction |
|---|---|---|---|
| 1 | G | Lancement : 60 à 80 s d'écran noir avant le titre ; « Nouvelle partie » fige l'éditeur environ 2 min. | à faire (mesurer dans le jeu construit) |
| 2 | G | Premier clic avalé : « Oui, effacer et recommencer » ne réagit qu'au deuxième clic. | à faire (point 1 de l'essai du 30 novembre) |
| 3 | G | Au réveil, trois panneaux se superposent : aide (H), création du personnage, « Le réveil » ; le texte du réveil est affiché deux fois (« Étape 1/6 » à gauche et encadré à droite) et l'encadré de droite déborde par le bas. | à faire |
| 4 | M | Texte de développeur visible : « Les personnages de MakeHuman apparaissent ici une fois importés (docs/CREER_PERSONNAGES.md) ». | à faire |
| 5 | G | Création : le personnage n'est pas visible pendant les choix (caméra derrière, panneau devant) ; on choisit à l'aveugle. | à faire |
| 6 | **B** | Étape 1 du tutoriel : un **loup** attaque sur la place du village au niveau 1, il n'est **pas visible** (le libellé « LOUP » flotte au-dessus d'une silhouette humaine), et le héros meurt sans pouvoir le toucher. | #289 (modèle du loup) ; à vérifier : loup dans le village au départ |
| 7 | G | Près du moulin, F essaie de passer la porte du moulin au lieu de parler à Odile, que le tutoriel demande d'aller voir ; plus loin, « Personne à qui parler » à 5 m d'elle. | à faire |

### Personnages, monstres, textures

| # | Gravité | Défaut | Correction |
|---|---|---|---|
| 8 | **B** | Le bouclier du nouveau héros est un rectangle beige plat, sans texture. | à faire |
| 9 | G | À la mort, le héros devient sombre avec une tache blanche à la place de la tête. | à faire |
| 10 | G | Héros niveau 11 : le modèle porte une armure de plaques complète et un heaume alors que l'équipement est « Gambison » et rien sur la tête. | à faire |
| 11 | G | Place du marché : pavé blanc et flou, touffes d'herbe et fougères qui poussent au milieu des dalles. | à faire (point 5 du 30 novembre) |
| 12 | G | Murs des maisons pixelisés (qualité « Basse ») ; rocher de la grotte de la cascade blanc, sans texture, et la caméra passe dedans. | à faire |
| 13 | G | Disques au sol énormes et opaques (bleu turquoise, jaune, rouge) sous le héros aux points sûrs et aux portes. | à faire (point 20) |
| 14 | M | La caméra se met devant le héros (on voit son visage) et passe dans les murs et les troncs. | à faire |

### Combat

| # | Gravité | Défaut | Correction |
|---|---|---|---|
| 15 | **B** | Aucun coup porté pendant l'essai : compétences 1 à 4 et clic sans effet (endurance inchangée, ennemi à 100 %). Clic sur l'icône d'une compétence ajouté (V2.88) ; touches 1 et 2 vérifiées au vrai clavier par Damien le 2 décembre 2026 (« Oui ça marche ») et clic sur les icônes 1 et 2 utilisé pendant l'essai du 2 décembre (`ESSAI_JOUE_2026-12-02.md`) : les coups partent. Touches 3 et 4 non revérifiées (le héros de la nouvelle partie n'a que deux compétences). | corrigé pour 1 et 2 ; 3 et 4 à revérifier |
| 16 | G | « Quitter l'aventure » ne ramène pas au titre : il ouvre l'ancienne arène (autre héros, 440 de vie) avec un sanglier immobile au loin dont la « Charge » repart sans fin. | à faire |

### Interface et menus

| # | Gravité | Défaut | Correction |
|---|---|---|---|
| 17 | G | Arbre des éclats : s'ouvre hors du cadre du Bastion, boutons du bas coupés, « Fermer » invisible. | #295 |
| 18 | G | Compétences : « Frappe du rempartHeurt de bouclier » collés ; « Apprises · 8 » pour 7 lignes. | #292 (libellés) ; « 8 / 7 » à faire |
| 19 | G | Personnage : libellés de l'équipement qui se chevauchent (Arme / Épaules, Bouclier / Jambes, Relique / Brassards, Statut / Mains) ; aide du bas coupée à droite. | #292 (aide) ; chevauchements à faire |
| 20 | G | Atelier : le message « Pas ici : approche-toi de l'atelier… » passe sous le bouton « Fabriquer » et sort de la carte ; ligne des métiers coupée. | #292 (métiers) ; message à faire |
| 21 | G | Carte : toujours noire après 25 s (peinture jamais finie) ; noms qui se chevauchent (Moulin à foulon / Cabane du pêcheur, Bourg d'Aube / Église). | #294 (peinture) ; noms à faire |
| 22 | G | Mini-carte vide (cercle bleu clair) ou noire dans les zones extérieures de l'essai automatique. | à faire (même cause que 21 probablement) |
| 23 | M | Cadre « 0 » à côté de la vie ; boussole étroite qui ne suit pas toujours la caméra. | #293 |
| 24 | M | L'aide (H) se rouvre à chaque changement de zone et couvre un tiers de l'écran. | à faire |
| 25 | M | Déversoir des égouts : la mini-carte annonce « Bourg d'Aube » ; le relais du pont est à côté d'une « Route de l'Est · niveau 20 ». | à vérifier |

### Quêtes et contenu

| # | Gravité | Défaut | Correction |
|---|---|---|---|
| 26 | M | Niveau 11 : deux quêtes principales finies, aucune secondaire ; pas encore inscrit à la guilde. Pas un défaut (point 21 du 30 novembre), mais il n'y a plus rien à faire. | contenu |
| 27 | M | Moulin à foulon et relais du pont : portes visibles mais lieux « pas encore reconstruits ». | contenu |

### Performances (essai automatique, PC de Damien)

| Lieu | images/s moy. | 1 % bas | saccades > 100 ms / 20 s |
|---|---|---|---|
| Bourg | 20 | 3 | 11 |
| Moulin à foulon (vallée) | 26 | 3 | 11 |
| Grotte de la cascade | 27 | 3 | 13 |
| Relais du pont | 30 | 4 | 11 |
| Égouts, collecteur | 84 | 23 | 1 |
| Égouts, citerne | 101 | 25 | 1 |
| Déversoir | 25 | 3 | 11 |

- 28 (G) : à l'extérieur, environ 11 saccades de plus de 100 ms toutes les 20 s, sans lien avec le ramassage de la mémoire (point déjà suivi, cause inconnue).
- 29 (à vérifier) : à partir des galeries du Seuil (étape 20), Unity n'a plus rien dessiné jusqu'à la fin de l'essai, puis l'éditeur ne répondait plus pendant 2 min. Peut-être l'écran de veille de Windows, peut-être un blocage du rendu : à refaire de jour, écran allumé. Les galeries, grottes noyées, marais et l'Envers ne sont donc pas vus cette fois.

## Pas testé

Dialogue complet avec un PNJ, commerce, monture, maison, jeu en réseau, galeries, grottes noyées, marais et Envers vus à l'écran (voir 29).

## Priorités proposées

1. Combat et début de partie : 6, 15, 8, 7, 3.
2. Fusionner les PR #283 à #295 (17 à 23 en partie), puis refaire un essai.
3. Textures et sol : 11, 12, 13, 9, 10.

## Suivi des corrections (1er décembre 2026, nuit)

- Fusionné avec #297 : loup visible (6, en partie), arbre des éclats dans le cadre (17), boussole et cadre « 0 » (23).
- #299 (regroupement) : textes (18 à 20 en partie), carte (21), bouclier (8), F près d'Odile (7).
- V2.86 (« fais tout en les regroupant ») : 3 (aide et quête suivie cachées sous la bulle du réveil), 4 (texte MakeHuman retiré), 16 (« Quitter l'aventure » ramène au titre), 19 (libellés de l'équipement), 20 (message de l'atelier), 21 (noms de la carte), 13 (disques translucides), 11 (herbe et plantes hors de la place pavée), 24 (choix de l'aide gardé).
- V2.87 (1er décembre, matin, demande de Damien « fais 9/10/12 ») :
  - 9 : la teinte de mort garde la transparence des matières (des mèches devenues opaques montraient leur fond clair), éteint aussi leur lueur, et touche les matières à `_MainColor` ou `_TintColor`. Cause la plus probable, **à vérifier en jeu**.
  - 10 : le héros n'est plus le paladin de Mixamo (plaques et heaume fixés dans le modèle) : il prend le corps humain, habillé d'après son armure portée (étoffe, cuir ou métal pour chaque partie ; casque seulement si un casque est porté) ; changer une pièce le rhabille hors combat.
  - 12 : en qualité « Basse », les textures des bâtiments et du décor du bourg perdent un cran de moins (groupe `EdS_Batiments`), celles d'au plus 512 px restent pleines (rangées à l'ouverture de l'éditeur ; première ouverture : réimport des textures des bâtiments). Un modèle de kit des dessous sans texture (rocher blanc de la grotte) est remplacé par la forme de roche, avec un avertissement : relancer « Préparer l'essai de style ». La caméra qui passe dans le rocher relève du point 14.
- V2.88 (1er décembre, après-midi), 15 :
  - Moteur hors de cause : une nouvelle partie jouée sans Unity (héros qui marche vers le premier loup, touches 1 et 2) tue le loup en 18 s.
  - Au niveau 1, seules les places 1 et 2 ont une compétence : 3 et 4 disent « emplacement vide ».
  - Rejoué dans l'éditeur à distance : les flèches et F arrivent, les chiffres 1 à 4 jamais (ni « 1 » ni Maj+1). Les touches de l'essai de la nuit ne sont donc jamais arrivées ; à vérifier au vrai clavier par Damien.
  - Le clic sur les icônes de compétence ne faisait rien sur PC (seuls les boutons tactiles réagissaient) : il lance désormais la compétence, comme sa touche, curseur visible (Alt tenu, après Échap, ou réglage « clic maintenu ») : en vue libre, le curseur est verrouillé au centre de l'écran. Un clic dans le monde en vue libre ne fait toujours rien (pas de coup au clic).
- V2.89 (1er décembre, fin d'après-midi), 28 :
  - Essai automatique de 16 h 20 : toutes les saccades dehors tombent toutes les 2,0 s (intervalle médian) ; aucune pendant un ramassage de la mémoire.
  - La neige posée (`SnowCover`) parcourait tout le décor et la région toutes les 2 s en hiver : la recherche avance maintenant par morceaux de 1,5 ms par image. Ce n'est pas toute la cause : les essais du 29 et du 30 novembre (automne, sans neige) avaient déjà 10 à 13 saccades dehors.
  - Relevé ajouté (`FrameProbe`, `HitchLog`) : à chaque image de plus de 100 ms, une ligne dans `unity/Logs/EssaiAuto/saccades.txt` (ou `saccades.txt` du dossier des données du jeu construit) avec ce qu'a pris le jeu, ses morceaux les plus longs et le reste (rendu, éditeur).
- V2.90 (1er décembre, soirée), 1 et 3, 14, 5, 22 :
  - Relevé de l'essai de 20 h 10 : chaque entrée dans les Vallons prenait 56 à 70 s, dont le sol 38 à 50 s, les cases du sol 8 s, l'herbe 6 à 8 s, les plantes 2 s.
  - Sol calculé en parallèle, en 512 sur PC modeste, repris pour la même carte ; cases du sol préchargées 1,5 s au plus (le reste en marchant) ; herbe triée en parallèle et reprise pour la même carte. Essai de 20 h 54 (avant le tri parallèle de l'herbe) : 16 à 19 s par entrée.
  - 14 : murs, rochers, falaises et ruines arrêtent la caméra (pas les portes battantes, l'Envers, les panneaux, les poteaux). « Caméra devant le héros » : le recul à reculons existe ; probablement les déplacements envoyés à distance.
  - 5 : créateur à gauche, caméra devant le héros, aperçu en direct, aspect d'avant rendu à l'annulation.
  - 22 : mini-carte peinte sur les captures de 17 h 07 (réglé par la peinture de la carte, #294).
- V2.91 (1er décembre, nuit) :
  - Plantes (2 s par entrée dans les Vallons) : places retenues au chargement, plantes posées ensuite par lots à chaque image, les plus proches d'abord (comme le Bourg).
  - 2 (premier clic) : non reproduit dans l'éditeur à 23 h 20 (« Nouvelle partie », puis « Non, garder ma partie », chacun au premier clic). Cause probable : dans l'éditeur, le premier clic sur la vue Game qui n'a pas le focus ne sert qu'à le lui donner ; le jeu construit n'est pas concerné.
- Pas corrigés, à voir en jeu : 1 (durées de chargement), 2 (premier clic : rien d'anormal dans le code du menu ; probablement le focus de l'éditeur), plantes (2 s par entrée), premier clic (2), 15 au vrai clavier.

## Retour de Damien du 2 décembre 2026 (1 h 25)

Damien a joué la version du 2 décembre (V2.91) : « le personnage et beaucoup de PNJ marchent à l'envers, les vaches sont toutes blanches, le chemin en pavé est totalement buggé », puis « le changement de skin du héros aussi, son vrai bouclier qui a disparu ».

Constats (essais automatiques du 1er décembre à 0 h 01, 16 h 20 et du 2 décembre à 0 h 38, partie de Damien en direct) :

- **Héros** : la partie en cours est une nouvelle partie (créée pendant l'essai du 1er décembre, sauvegarde niveau 11 effacée avec l'accord de Damien) ; son aspect vient du créateur (corps humain). La V2.87 donnait aussi le corps humain aux parties d'avant le créateur. Copie de la partie niveau 11 : `unity/Logs/EssaiAuto/20261201-000159/vallons.avant-essai.json`.
- **Pavés** : la V2.71 posait les 252 dalles de la place du marché (90 m de côté) sur un seul plan, jusqu'à 4,6 m au-dessus du sol affiché ; le héros marchait dessous (caméra dans les pavés, héros invisible, essais de 16 h 20 et de 0 h 38). Les rues pavées et les ruelles, couchées chacune sur sa pente, flottaient en dalles inclinées le long de la palissade.
- **Marche à l'envers** : vu sur le héros qui recule (vue 2, touche arrière : il garde son regard, sous-lot 11.9) : le corps humain jouait sa course à l'endroit en glissant en arrière. Aucun pas à rebours n'existait pour aucun corps.
- **Vaches blanches** : pas encore reproduit (nuit dans la partie, aucune vache dans le champ de vue) ; aucun changement de code récent trouvé sur les bêtes.

V2.92 :
- Le héros d'une partie d'avant le créateur reste le paladin de Mixamo, avec son armure et son bouclier (retour sur la V2.87) ; le défaut 10 (armure de plaques quel que soit l'équipement) revient, question posée à Damien.
- Un corps qui avance à l'opposé de son regard (plus de 107° : le héros qui recule, une bête qui recule) joue son pas à rebours ; un cycle humain joué à rebours repart de sa fin. Pas vérifié en mouvement dans Unity (les captures à distance ne montrent qu'une image).
- Sols du kit du Bourg (dalles de la place, bordures, rues pavées, ruelles) : les grandes faces sont découpées en triangles d'un mètre au plus, puis chaque sommet suit le sol affiché ; le dessus est à 4 cm au-dessus du sol (bordures : 12 cm). Deux dalles voisines partagent leurs coins : aucun trou, aucune dalle en l'air, personnages et objets restent sur les pavés. Les maillages de ces quatre pièces sont rendus lisibles (jeu construit) par l'éditeur au lancement ; sans cela, la pose sur la pente d'avant sert de repli.

V2.93 (2 décembre, nuit) :
- **Bêtes blanches** (vaches, cerfs, sanglier, vus dans la partie de Damien) : aucun fichier de modèle ni réglage d'import des bêtes n'a changé depuis novembre. La vérification de l'essai ne trouve aucune matière blanche.
- La mémoire graphique relevée par les essais automatiques (`etat.txt`) est passée de 600 à 700 Mo (jusqu'au 1er décembre à 0 h 24) à 925 à 975 Mo dès l'essai de 16 h 24, juste après la V2.87. La carte de Damien (GTX 470) a 1,2 Go.
- La V2.87 gardait pleines les textures des bâtiments d'au plus 512 px (528 textures) et ne retirait qu'un cran aux grandes (471). Cause probable des textures blanches : la mémoire vidéo saturée.
- Maintenant, aucune texture de bâtiment n'ignore plus la limite. Le cran de moins ne vaut que sur un PC d'au moins 2 Go de mémoire vidéo et de plus de 4 Go de mémoire (jamais sur téléphone, ni avec une mémoire vidéo inconnue). Sinon, les murs reprennent la netteté d'avant (défaut 12 rouvert sur le PC de Damien).
- Essai automatique de 3 h 05 avec ce réglage : mémoire graphique de 760 à 806 Mo (avant : 925 à 975 Mo).
