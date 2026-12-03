# Essai complet joué par Claude du 3 décembre 2026 (éditeur Unity du PC de Damien)

Demande de Damien (3 décembre, 15 h 28) : « refait un test intégral en regardant tous les détails », après la fusion de la V2.98 (PR #314, tous les défauts connus corrigés).

Conditions :
- copie locale de Damien sur `main` à la fusion de la PR #314 (V2.98) ;
- jeu lancé dans l'éditeur Unity 6000.3.26f1 du PC de Damien (8 Go, GTX 470 de 1,2 Go, i5-760, clavier AZERTY), fenêtre Game de 1080 × 768, qualité « basse » du jeu, joué de 15 h 49 à 16 h 08 par captures d'écran, au clavier et à la souris ;
- **partie de Damien** (niveau 1, quête « Les traces sous le moulin ») jouée d'abord, puis **nouvelle partie** (titre, création, réveil) ; la partie de Damien a été copiée avant l'essai (accès au dossier des sauvegardes accordé par Damien) et remise **à l'octet près** à la fin ; copies dans `unity/Logs/EssaiJoue/20261203/sauvegardes-avant-test/` ;
- lieux lointains (égouts, galeries, Envers, Bourg) vus par l'essai automatique « sombres » de 15 h 33 (22 étapes sur 22, aucune erreur) et le « parcours complet » de 13 h 09 (51 sur 51) ;
- **non fait** : le jeu construit (la construction renomme le dossier des sauvegardes et des réglages, V2.74 : à faire quand Damien le décide) ; le Bourg à pied (voir défaut 22) ; boutiques, Guilde, intérieurs, monture.

## Ce qui marche

- Écran titre, réglages (luminosité, volumes par canal, plein écran, résolution affichés), « Nouvelle partie » et sa confirmation « Effacer la sauvegarde ? », introduction (« Une touche : passer » bien centré), création du personnage avec aperçu en direct (corps, coiffure, barbe « sans objet » pour un corps de femme, cheveux, tenue), première étape du réveil et dialogue d'Odile (choix de réponses).
- Livre du Bastion : personnage (équipement, sac, statut, expérience, métiers, infobulles), compétences, arbre des Éclats, journal (principales, secondaires, carte d'aventurier et réputations), atelier (recettes et raisons du refus), carte et voyage rapide.
- Dialogues (Colombe, Maëlle, Odile), récolte (herbe de l'aube dans le sac), combat au clic sur les icônes des compétences (étourdissement, recharges affichées), potion (« +300 PV »), butin et expérience à la mort du loup, menu de pause (réglages, « Mon personnage… », « Quitter l'aventure » vers le titre).
- Toit de la forge retiré quand on est dessous (défaut 25 du 2 décembre : vérifié) ; villageois d'aspects différents (défaut 34 : vérifié) ; étape de la quête dans son cadre, Envers et dessous lisibles (V2.98).
- Essais automatiques : aucune erreur de la console ; dessous 97 à 101 images/s, Envers 59 à 61, village 25,6, Bourg 27,2.

## Défauts trouvés

Gravité : **B** bloquant, **G** gênant, **M** mineur. « Piste » : cause probable, **à vérifier** avant toute correction. Aucun de ces défauts n'est encore corrigé.

### Écran titre, réglages, création

| # | Gravité | Défaut | Piste |
|---|---|---|---|
| 1 | G | Réglages, **Qualité** : chaque changement fige le jeu 40 à 70 s sans message (Unity « ne répond pas ») ; les clics faits pendant le gel s'appliquent après, on dépasse le réglage voulu (défaut 10 du 30 novembre, toujours là). | Textures relues à chaque cran (limite des mipmaps) et cache du sol vidé ; écran d'attente ou changement au relancement seulement. |
| 2 | M | Libellé de la qualité trop long : « Qualité : moyenne · relancer le jeu · peut ralentir sur cette machine » sur deux lignes ; « Qualité : automatique (textures au quart) » coupé au bord du cadre. | Texte de la rangée à raccourcir ou à faire tenir. |
| 3 | M | Volume : « Musique : 70 % (1/4) » ; un clic sur la ligne passe au canal suivant (Ambiance 2/4…), les flèches changent la valeur ; rien ne le dit. | Petite aide sous la rangée. |
| 4 | G | Création du personnage (nouvelle partie) et « Mon personnage… » (pause) : la caméra montre le héros **de dos** ; on ne voit ni le visage, ni la barbe, ni la coiffure (défaut 3 du 2 décembre pas réglé sur ce point). | Orientation du héros lue avant qu'il soit tourné, ou caméra de jeu reprise après celle du créateur. |
| 5 | M | Sous le créateur, l'interface du jeu reste affichée (vie, quête, petite carte). | Masquer le HUD comme pour les dialogues. |

### Début de partie et quête du réveil

| # | Gravité | Défaut | Piste |
|---|---|---|---|
| 6 | G | Au réveil, une **plaque orange plate** sur le sol, collée au disque bleu du point sûr de la place du village. | À identifier (annonce au sol, repère, dalle sans texture ?). |
| 7 | G | Étape 2 du réveil (« Un loup rôde derrière le moulin, contre la haie du nord ») : aucun loup trouvé derrière le moulin ; Tab ne cible qu'un sanglier lointain. | À vérifier : place du loup de l'ouverture ou sa présence au début de la session. |
| 8 | M | Au passage à l'étape 2, l'annonce de l'étape s'écrit en petit par-dessus la bulle et la scène pendant quelques secondes (doublon de la bulle). | Pas d'annonce flottante pour une étape déjà dans la bulle. |
| 9 | M | La bulle d'étape (à gauche) cache Odile, à qui il faut parler. | Place de la bulle, ou PNJ visé gardé hors de la bulle. |
| 10 | M | Odile, Colombe et Maëlle parlent sans se tourner vers le héros. | Les PNJ du décor ne se tournent pas en dialogue. |
| 11 | M | « F : parler à Le capitaine Bérenger, de la garde » (au lieu de « au capitaine Bérenger »). | Élision et contraction de l'article (`FrenchText`). |

### Caméra et affichage

| # | Gravité | Défaut | Piste |
|---|---|---|---|
| 12 | G | **Caméra contre un mur** (défaut 19) : le héros reculant contre le mur de la maison derrière la forge, la caméra se met à environ 1 m au-dessus de sa tête et regarde droit en bas : le héros remplit l'écran, plus rien d'autre. Elle revient en s'éloignant du mur. | La montée de la vue (V2.96) et le rapprochement contre le mur s'additionnent ; garder une distance minimale. |
| 13 | M | Sous l'auvent de la forge, la caméra monte très haut et le héros finit en bas de l'écran, derrière la barre des compétences. | Même cause que 12. |
| 14 | M | Un villageois entre la caméra et le héros le cache (seuls les décors s'effacent). | Effacer aussi les personnages du décor proches de la caméra. |
| 15 | G | Étiquettes des PNJ et des lieux (« Maëlle, la forgeronne · à la forge », « Forge de Maëlle », « Odile, la meunière · au moulin ») **à moitié cachées** sous le cadre de la vie et sous la boussole (défaut 32 : elles passent dessous au lieu d'être déplacées ou cachées entières). | Même règle que pour les étiquettes des combattants (`CoversPanels`), pour les étiquettes de la scène. |
| 16 | M | Deux étiquettes « MOULIN » côte à côte au-dessus de la porte du moulin. | Deux portes ou un repère en double. |
| 17 | G | **Sapins en cônes plats** (arbres simplifiés de la région, comme les pyramides retirées de l'Envers au défaut 28) à quelques mètres du héros, à l'ouest de la plaine. | Le décor détaillé des arbres manque à cet endroit, ou la distance des arbres simplifiés est trop courte. |
| 18 | M | Rivière près du gué : ruban bleu plat sans reflet ni bord (ailleurs, au bief du moulin, l'eau a sa texture) ; un fossé gris sans eau à l'ouest du village. | Matériau de l'eau selon le tronçon. |
| 19 | G | Mort du loup : un gros **nuage brun opaque** couvre le héros et le loup pendant près de 2 s. | Effet de mort trop grand ou trop opaque. |

### Combat

| # | Gravité | Défaut | Piste |
|---|---|---|---|
| 20 | G | Un loup de niveau 1 à la **porte du moulin** (là où mène la quête principale) enlève 220 → 76 PV en une quinzaine de secondes ; il faut la potion pour le tuer ; ses frères reviennent toutes les 90 s à cette porte. | **Question pour Damien** (décision du 2 décembre : le danger autour du village reste dès le niveau 1) : aussi à la porte du moulin, à ce rythme ? |
| 21 | G | Cadre de cible : un sanglier hors de vue reste ciblé (Tab ne trouve que lui), son « Charge · 3,7 s » ne descend pas ou recommence ; la cible ne se lâche pas. | Cible trop lointaine gardée ; annonce figée d'une créature hors de la zone active. |
| — | — | Les touches 1 et 2 envoyées à distance n'arrivent pas (clavier AZERTY, déjà vu le 1er décembre) ; le clic sur les icônes marche. | Outil de pilotage à distance : **à vérifier au vrai clavier**. |

### Monde et interface du livre

| # | Gravité | Défaut | Piste |
|---|---|---|---|
| 22 | G | En début de partie, le **Bourg** (1 km à l'ouest) est introuvable à pied : carte dans le brouillard, aucun repère sur la boussole, et à l'ouest de la plaine le héros ne passe plus (lisière de la forêt). | **Question pour Damien** : un panneau ou un repère « Bourg d'Aube » dès le début, ou la route mise en avant ? |
| 23 | G | Carte (onglet du livre) : toute la région à une seule échelle, **sans zoom** (la molette ne fait rien) ; en début de partie, la zone découverte est une petite tache où les noms s'empilent (Moulin, Objectif, Maëlle, Odile, Hautes pierres). | Zoom à la molette, ou carte centrée sur la zone découverte. |
| 24 | M | U sans monture : deux messages, « Tu n'as pas de monture. » puis « pas de monture ici » (le second redondant, sans majuscule). | Un seul message. |
| 25 | M | Herbe de l'aube récoltée : aucun message visible (l'objet arrive bien dans le sac). | Annonce de récolte trop brève ou absente. |
| 26 | M | « Pomme du verger » : icône de fruit vert hérissé (on dirait un durian) et aucune ligne d'usage. | Icône et texte de l'objet. |
| 27 | M | Atelier : la raison du refus varie : « Il te manque des matériaux » pour l'épée de garde (forge niv. 2) et le casque (niv. 3) alors que le niveau manque aussi ; « Niveau de métier insuffisant » pour les gantelets (niv. 4). | Ordre des raisons du refus. |
| 28 | M | Arbre des Éclats : « 0 POINT(S) D'ÉCLAT À PLACER » (pluriel entre parenthèses). | Accord du nombre. |
| 29 | M | Carte d'aventurier : « Tu n'es pas encore inscrit à la guilde » sans dire où (la Guilde est au Bourg). | Phrase à compléter. |

Vus et écartés : le menu de pause n'apparaissait parfois qu'après une autre touche, et l'écran titre ne revenait qu'au mouvement de la souris : l'éditeur ralentit son affichage quand il n'est pas au premier plan (une fenêtre « PyDoc » est passée devant pendant l'essai) ; à revoir dans le jeu construit seulement si cela s'y produit.

## Pas testé

Jeu construit (résolution, plein écran, gel de la qualité hors de l'éditeur, reprise des sauvegardes sous le nouveau nom), boutiques, Guilde, intérieurs, monture, halte et maison, pêche, cuisine, cartes, fêtes, dessous et Envers à pied (vus seulement par les essais automatiques), mort et reprise.

## Questions pour Damien

1. Défaut 20 : le loup de la porte du moulin, qui revient toutes les 90 s, doit-il rester aussi fort au niveau 1, là où commence la quête principale ?
2. Défaut 22 : faut-il guider vers le Bourg dès le début (panneau, repère, route mise en avant) ?
3. Jeu construit : je le construis et je le teste (cela renomme le dossier des sauvegardes et des réglages, la partie est reprise automatiquement) ?

## Réponses de Damien (3 décembre 2026)

16 h 17 : « 1 oui 2 oui 3 oui, et en plus de tout ces default notre perso marche toujours du mauvais sens et corrige les 29 d'un coup ».

1. Défaut 20 : le loup de la porte du moulin **reste aussi fort** (rien ne change).
2. Défaut 22 : **guider vers le Bourg dès le début** (panneau, repère sur la boussole).
3. Jeu construit : **oui**, le construire et le tester comme un joueur.

Consignées dans la [feuille de route](FEUILLE_DE_ROUTE.md#décisions-validées).

## V2.99 : les corrections

Rien n'est encore vérifié en jeu sur cette ligne de tableau : « Vérification » dit ce que les tests du cœur prouvent ; l'essai sur le PC (éditeur et jeu construit) suit la PR.

| # | Correction | Vérification |
|---|---|---|
| perso à l'envers | Les corps humains de Quaternius regardaient vers l'arrière de leur corps (héros et villageois marchaient le dos en avant ; le regard de la tête partait du mauvais côté) : le modèle est tourné d'un demi-tour dans son corps (`HumanLooks.BodyYaw`, 180°). Les personnages de MakeHuman gardent leur réglage. | Test (branchement) ; à voir en jeu : marche, créateur, écran titre, PNJ. |
| 1 | La qualité ne recharge plus rien en jeu : un cran est sauvegardé et compte au prochain lancement (textures comprises). | Test (Cycle n'applique plus rien). |
| 2 | Libellé court (« Qualité : moyenne · au redémarrage ») ; les rangées de l'écran titre rétrécissent au lieu de déborder ; l'aide de la qualité (automatique, petite machine, prochain lancement) sous le menu. | Tests (libellés, aide, longueur). |
| 3 | Aide sous le menu des réglages pour le volume (flèches, bords, centre : canal suivant), la luminosité, la résolution ; au menu de pause, une ligne sous le volume. | Tests. |
| 4 | Créateur et « Mon personnage… » : la caméra était déjà devant le héros (V2.96) ; c'est le corps qui regardait en arrière (voir la première ligne). | À voir en jeu. |
| 5 | Sous le créateur, plus rien du jeu (vie, compétences, carte, quête, étiquettes). | Test (branchement). |
| 6 | La couverture d'Odile : laine brune mate traversée d'une bande tissée, pliée en ballot à côté du héros une fois debout (plus de plaque orange plate). | Test (branchement) ; à voir. |
| 7 | Étapes « frapper », « se garder », « parer » : le repère de l'objectif (carte, petite carte, boussole) est sur le loup du moulin le plus proche, en vie, sinon sa place. | Test (repère sur un loup du moulin ; pas de repère pour « boire »). |
| 8 | Plus d'annonce « Journal : … » à chaque étape du réveil (l'étape est dans la bulle, avec son signal). | Test. |
| 9 | Sur PC, la bulle d'étape à droite, à la place du cadre de la quête (plus sur Odile, à gauche) ; au doigt, à gauche comme avant. | Test (branchement) ; à voir. |
| 10 | Les PNJ se tournaient bien vers le héros, mais leur corps regardait en arrière (première ligne). | À voir en jeu. |
| 11 | « F : parler au capitaine Bérenger » : préposition contractée avec l'article du nom (au, à la, à l', aux ; du, de la, de l', des). | Tests. |
| 12, 13 | Contre un mur ou sous un auvent, la vue monte au plus de 50° (au lieu de 74°) et seulement si cela laisse au moins 1,2 m à la caméra ; caméra presque dans le héros (moins de 0,9 m) : son corps ne se dessine plus, son ombre reste. | Tests (règles) ; à voir. |
| 14 | Un villageois ou un PNJ entre la caméra et le héros ne se dessine plus (son ombre reste), sauf tout contre le héros. | Tests (règle). |
| 15 | Une étiquette de la scène (PNJ, lieu, porte) qui passerait sur un panneau du jeu n'est pas montrée (comme celles des combattants). | Test (branchement). |
| 16 | Un atelier qui porte le nom d'une porte toute proche (le moulin) n'a plus d'étiquette à lui. | Test (le moulin seul). |
| 17 | Les arbres simplifiés de la région : troncs à six pans, sapins en trois étages de cônes à huit pans, feuillus en deux houppiers ronds, ombrés en douceur (plus de pyramides plates). Les modèles détaillés restent ceux de la zone. | Test (branchement) ; à voir en jeu. |
| 18 | Pas encore corrigé : à regarder pendant l'essai sur le PC (matériau de l'eau selon le tronçon, fossé sans eau). | — |
| 19 | Mort d'une bête : une poussière basse, légère et brève, plus le nuage du pack. | Test (branchement). |
| 20 | Rien ne change (réponse de Damien). | — |
| 21 | Le prochain coup d'une créature ne s'annonce (fiche de la cible, étiquette) que si elle est engagée et sa cible à portée de ce coup : plus de « Charge · 3,7 s » qui recommence pour une bête calme ou de l'autre côté de la rivière. | Tests (scénario des Vallons, scénario des annonces). |
| 22 | Repère « Bourg d'Aube » sur la boussole, la petite carte et la grande carte (à travers le brouillard) tant que son point sûr n'est pas découvert ; les panneaux des croisements se lisent à 45 m. | Tests. |
| 23 | Grande carte : zoom à la molette (× 2 jusqu'à × 8, autour du point sous la souris) ; à l'ouverture, la vue entoure la zone découverte. | Tests (zoom). |
| 24 | U sans cheval : un seul message. | Test. |
| 25 | Une récolte s'écrit au-dessus du héros (« +1 Herbe de l'aube »), en plus de l'annonce. | Test (compteur) ; à voir. |
| 26 | « Pomme du verger » : l'image du pack est la pomme rouge (après la prochaine « Préparer l'essai de style ») ; sa fiche dit « Sert à faire : … ». | Tests. |
| 27 | Atelier : au-dessus de son niveau, le risque d'échec se dit aussi quand il manque des matériaux (une recette se tente jusqu'à deux niveaux au-dessus du sien ; plus haut, « Niveau de métier insuffisant » seul). | Tests. |
| 28 | « 0 point d'Éclat à placer », « 2 points d'Éclat… » (plus de « point(s) »). | Tests. |
| 29 | Carte d'aventurier : « Tu n'es pas inscrit à la Guilde des aventuriers : sa Maison est au Bourg d'Aube. » | Test. |
