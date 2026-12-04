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

« Vérification » dit ce que les tests du cœur prouvent, et ce qui a été vu pendant l'essai sur le PC (éditeur, section suivante).

| # | Correction | Vérification |
|---|---|---|
| perso à l'envers | Les corps humains de Quaternius regardaient vers l'arrière de leur corps (héros et villageois marchaient le dos en avant ; le regard de la tête partait du mauvais côté) : le modèle est tourné d'un demi-tour dans son corps (`HumanLooks.BodyYaw`, 180°). Les personnages de MakeHuman gardent leur réglage. | Test (branchement) ; vu en jeu (éditeur) : marche, créateur, écran titre, Odile. |
| 1 | La qualité ne recharge plus rien en jeu : un cran est sauvegardé et compte au prochain lancement (textures comprises). | Test (Cycle n'applique plus rien) ; vu en jeu (éditeur) : plus de gel. |
| 2 | Libellé court (« Qualité : moyenne · au redémarrage ») ; les rangées de l'écran titre rétrécissent au lieu de déborder ; l'aide de la qualité (automatique, petite machine, prochain lancement) sous le menu. | Tests (libellés, aide, longueur). |
| 3 | Aide sous le menu des réglages pour le volume (flèches, bords, centre : canal suivant), la luminosité, la résolution ; au menu de pause, une ligne sous le volume. | Tests. |
| 4 | Créateur et « Mon personnage… » : la caméra était déjà devant le héros (V2.96) ; c'est le corps qui regardait en arrière (voir la première ligne). | Vu en jeu (éditeur, créateur). |
| 5 | Sous le créateur, plus rien du jeu (vie, compétences, carte, quête, étiquettes). | Test (branchement). |
| 6 | La couverture d'Odile : laine brune mate traversée d'une bande tissée, pliée en ballot à côté du héros une fois debout (plus de plaque orange plate). | Test (branchement) ; vu en jeu (éditeur). |
| 7 | Étapes « frapper », « se garder », « parer » : le repère de l'objectif (carte, petite carte, boussole) est sur le loup du moulin le plus proche, en vie, sinon sa place. | Test (repère sur un loup du moulin ; pas de repère pour « boire »). |
| 8 | Plus d'annonce « Journal : … » à chaque étape du réveil (l'étape est dans la bulle, avec son signal). | Test. |
| 9 | Sur PC, la bulle d'étape à droite, à la place du cadre de la quête (plus sur Odile, à gauche) ; au doigt, à gauche comme avant. | Test (branchement) ; vu en jeu (éditeur). |
| 10 | Les PNJ se tournaient bien vers le héros, mais leur corps regardait en arrière (première ligne). | Vu en jeu (éditeur) : Odile. |
| 11 | « F : parler au capitaine Bérenger » : préposition contractée avec l'article du nom (au, à la, à l', aux ; du, de la, de l', des). | Tests. |
| 12, 13 | Contre un mur ou sous un auvent, la vue monte au plus de 50° (au lieu de 74°) et seulement si cela laisse au moins 1,2 m à la caméra ; caméra presque dans le héros (moins de 0,9 m) : son corps ne se dessine plus, son ombre reste. | Tests (règles) ; un cas reste (caméra sur un toit en appentis, section suivante). |
| 14 | Un villageois ou un PNJ entre la caméra et le héros ne se dessine plus (son ombre reste), sauf tout contre le héros. | Tests (règle) ; vu en jeu (éditeur). |
| 15 | Une étiquette de la scène (PNJ, lieu, porte) qui passerait sur un panneau du jeu n'est pas montrée (comme celles des combattants). | Test (branchement). |
| 16 | Un atelier qui porte le nom d'une porte toute proche (le moulin) n'a plus d'étiquette à lui. | Test (le moulin seul). |
| 17 | Les arbres simplifiés de la région : troncs à six pans, sapins en trois étages de cônes à huit pans, feuillus en deux houppiers ronds, ombrés en douceur (plus de pyramides plates). Les modèles détaillés restent ceux de la zone. | Test (branchement) ; à voir en jeu. |
| 18 | Pas encore corrigé : à regarder pendant l'essai sur le PC (matériau de l'eau selon le tronçon, fossé sans eau). | — |
| 19 | Mort d'une bête : une poussière basse, légère et brève, plus le nuage du pack. | Test (branchement). |
| 20 | Rien ne change (réponse de Damien). | — |
| 21 | Le prochain coup d'une créature ne s'annonce (fiche de la cible, étiquette) que si elle est engagée et sa cible à portée de ce coup : plus de « Charge · 3,7 s » qui recommence pour une bête calme ou de l'autre côté de la rivière. | Tests (scénario des Vallons, scénario des annonces, règle de portée) ; en partie (section suivante). |
| 22 | Repère « Bourg d'Aube » sur la boussole, la petite carte et la grande carte (à travers le brouillard) tant que son point sûr n'est pas découvert ; les panneaux des croisements se lisent à 45 m. | Tests ; vu en jeu (boussole, grande carte). |
| 23 | Grande carte : zoom à la molette (× 2 jusqu'à × 8, autour du point sous la souris) ; à l'ouverture, la vue entoure la zone découverte, le joueur, l'objectif et le Bourg. | Tests (zoom) ; vu en jeu (éditeur). |
| 24 | U sans cheval : un seul message. | Test. |
| 25 | Une récolte s'écrit au-dessus du héros (« +1 Herbe de l'aube »), en plus de l'annonce. | Test (compteur) ; à voir. |
| 26 | « Pomme du verger » : l'image du pack est la pomme rouge (après la prochaine « Préparer l'essai de style ») ; sa fiche dit « Sert à faire : … ». | Tests. |
| 27 | Atelier : au-dessus de son niveau, le risque d'échec se dit aussi quand il manque des matériaux (une recette se tente jusqu'à deux niveaux au-dessus du sien ; plus haut, « Niveau de métier insuffisant » seul). | Tests. |
| 28 | « 0 point d'Éclat à placer », « 2 points d'Éclat… » (plus de « point(s) »). | Tests. |
| 29 | Carte d'aventurier : « Tu n'es pas inscrit à la Guilde des aventuriers : sa Maison est au Bourg d'Aube. » | Test. |

## Essai de la V2.99 sur le PC de Damien (éditeur Unity, 3 décembre 2026, 17 h 45 à 18 h 30)

Nouvelle partie dans l'éditeur (fenêtre de jeu de 1 080 × 768), sauvegarde de Damien copiée avant et remise à l'identique après.

**Vu en jeu, conforme** : le héros marche dans le bon sens (de dos quand il avance), de face dans le créateur et sur l'écran titre ;
la qualité change sans gel, avec « au redémarrage » et l'aide sous le menu ; la couverture pliée à côté du héros au réveil ; la bulle
d'étape à droite ; Odile se tourne vers le héros pendant le dialogue ; « F : parler à Odile, la meunière » ; repères du Bourg et de
l'objectif sur la boussole ; zoom de la grande carte à la molette ; le compte à rebours du loup (« Morsure · 0,6 s ») seulement au
contact ; Odile, entre la caméra et le héros, ne se dessine plus.

**Jeu construit** (« Éclats du Seuil → Préparer l'essai de style », puis « Construire le jeu pour ce PC » : 4 645 Mo, `unity/Builds/PC`), lancé
comme un joueur, en plein écran 1 920 × 1 080 :
- au premier lancement, les sauvegardes de l'ancien dossier ont été reprises dans le nouveau (`Éclats du Seuil/Éclats du Seuil/sauvegardes`, marqueur
  `reprise-faite.txt`) ;
- l'écran titre montre le héros de face, le menu dans l'écran, les réglages (« Qualité : automatique », aide dessous) ;
- « Continuer » reprend la partie de Damien sur la place du village ; le héros avance de dos ;
- au menu de pause : l'aide du volume sous sa ligne ; « Mon personnage… » montre le héros de face, sans rien du jeu dessous ;
- « Quitter l'aventure », puis « Quitter », ferment bien le jeu ;
- sauvegardes des deux dossiers remises à l'identique après l'essai.

**À surveiller** (vu, pas corrigé) :
- au lancement, la zone se prépare derrière l'écran titre : une image de 49 à 60 s (Windows dit que le jeu « ne répond pas ») ;
- un simple passage par l'écran titre réécrit la sauvegarde (« sessions » + 1).

Les images par seconde ne sont pas mesurées : deux exemplaires du jeu tournaient par erreur pendant une partie de l'essai.

**Trouvé pendant l'essai et corrigé (V2.99, 3/n)** :

| Constat | Correction |
|---|---|
| Menu de l'écran titre et son aide coupés au bord droit dans une fenêtre plus étroite que le 16:9 (4:3, 1 080 × 768). | Le menu revient dans la fenêtre, à 40 du bord (`TitleScreen.MenuRow`, `MenuEdge`). |
| Texte de la première étape du réveil coupé sous « F : parler ». | La bulle prend la hauteur de son texte, mesurée une fois par étape. |
| « Fait : » suivi de tout le paragraphe de l'étape, au milieu de l'écran, à la fin de l'étape « Odile ». | Plus de « Fait : » pour les étapes du réveil (la bulle passe à la suivante, avec son signal). |
| « Approche-toi encore d'Odile, la meunière pour lui parler. » | Virgule qui ferme l'apposition (`FrenchText.Inside`). |
| Repère de l'objectif caché sous celui du Bourg quand tous deux sont au même bord de la boussole ; nom du Bourg contre le cadre de la cible. | L'objectif se dessine par-dessus ; deux repères au même bord se mettent côte à côte ; le nom du Bourg se tait sous la cible et le coup annoncé. |
| À l'ouverture de la grande carte, le Bourg hors de la vue (relecture indépendante, vu ensuite en jeu). | La vue entoure aussi le joueur, l'objectif et le Bourg. |

**Relecture indépendante (agent neuf), corrigé** : la molette réglait aussi la caméra quand la carte était ouverte ; grossie, la carte
dessinait repères, noms et brouillard dans les marges ; corps du héros sans hystérésis près de 0,9 m ; un passant caché même quand la
caméra voit par-dessus sa tête ; « relancement » ; « commercer avec Le … » ; « Sert à faire » hors de `fr.json` ; tests renforcés
(recettes à la forge, portée des coups annoncés, règle des 1,2 m).

**Restent, pour la suite** (aucun n'est corrigé par la V2.99) :

- **Caméra sur un toit en appentis** : au combat du réveil, au nord du moulin, la caméra se pose sur le toit du porche d'une maison
  voisine (le porche dépasse l'emprise de la maison, qui seule a une boîte pour la caméra) ; le toit remplit le bas de l'écran et
  cache le loup. Un dégagement au-dessus des toits a été essayé puis retiré (4/n) : il ne réglait pas ce cas.
- **Défaut 18** : le bief du moulin et la rivière sont toujours une bande bleue plate.
- **Défaut 21**, en partie : le compte à rebours ne s'affiche plus hors de portée, mais la cible lointaine (sanglier) reste choisie
  et gardée (`TargetKeeper` inchangé).
- **Défaut 17**, en partie : seule la forme des arbres simplifiés change, pas la distance où les arbres détaillés apparaissent.
- La touche M (; en QWERTY) ouvre le menu de développement « Jeu en réseau », dont les titres débordent.
- La boussole suit l'orientation du héros, pas celle de la vue : au combat, le héros se tourne vers sa cible et la boussole tourne
  alors que la vue ne bouge pas.
- Les messages flottants longs passent en partie sous la bulle du réveil.

## V3.00 : les huit défauts restés (demande de Damien : « Corrige les 8 »)

| Défaut | Correction | Vérifié |
|---|---|---|
| Caméra sur un toit en appentis (porche hors de l'emprise) | Un bâtiment posé d'après un modèle a une enveloppe : la boîte de tout le modèle (porche, auvent), plus son emprise ; la caméra qui y entre (marge de 0,4 m, `OccluderRules.CameraInside`) l'efface comme un mur qui cache le joueur. | Test (règle, branchement). |
| Gel d'une minute au lancement | La partie est lue sur un fil de calcul pendant que l'écran titre s'anime (`Preload`) ; l'aventure s'ouvre ensuite en cinq morceaux, une image entre chacun (`OpenAdventure`), le jeu restant « en préparation » jusqu'au dernier ; les étapes du lancement s'écrivent dans le journal du jeu (`FrameProbe.Mark`, `Player.log` du jeu construit). | Test (branchement) ; relevé dans l'éditeur : partie lue en 4,7 s derrière l'écran titre, le plus long morceau est la construction de la zone (11,7 s). |
| Cible lointaine gardée (défaut 21) | Une créature calme n'est choisie d'elle-même qu'à 10 m au plus (`TargetKeeper.QuietRangeMeters`, emprises comprises), et lâchée au-delà ; une créature engagée l'est dans toute la portée (20 m) ; celle que le joueur choisit (Tab, clic) reste la sienne. | Tests (loup calme à 16 m : pas de cible ; Tab : gardé). |
| Eau plate (défaut 18) | L'eau faite par le code (rivière de la zone, eau et glace des cases) a des coordonnées de texture (pas de 8 m) : les rides du matériau s'y dessinent. Les ravins ont la terre des chemins, assombrie, au lieu d'un gris uni. | Test (branchement) ; vu en jeu (éditeur) : la rivière près du pont a ses rides. |
| Arbres simplifiés tout près du héros (défaut 17) | Les grandes forêts qui débordent sur la fenêtre de la zone (forêt des Loups profonde, au nord-ouest de la plaine) y sont en arbres détaillés : les places des cases (`CellDecor.HoleTrees`), un sur trois, au plus 500 autour du centre de la fenêtre (`CellDecor.ZoneForest`) ; les cases n'y posent plus d'arbre simplifié et gardent les leurs au-delà (`CellDecor.ZoneOwns`). | Tests (mêmes places que les cases, disque, plafond) ; vu en jeu (éditeur, voir plus bas). |
| M ouvre « Jeu en réseau » | M (AZERTY ; « ; » en QWERTY) ouvre la carte, comme L ; le menu de développement passe sur F10 en aventure (l'aide et les raccourcis le disent). | Tests ; vu en jeu (éditeur) : M ouvre et ferme la carte, l'aide montre « L ou M » et « F10 ». |
| Boussole | La boussole et ses repères suivent la vue (la caméra) ; la flèche de la petite carte suit le héros. | Test (branchement) ; vu en jeu (éditeur) : la boussole tourne avec la vue. |
| Messages sous la bulle du réveil | Les messages flottants passent au-dessus de la bulle (`StoryStage.PcBubbleTop`). | Test (branchement). |

**Trouvé pendant l'essai et corrigé** : à chaque image d'un combat contre un sanglier dans la plaine de l'ouest, la console de Unity affichait
« Collection was modified; enumeration operation may not execute » (`Zone.Encounters`, appelé à chaque tick du monde) : le regroupement des
rencontres raccourcissait les chemins de son union-find (écriture dans le dictionnaire) pendant qu'il en parcourait les clés. .NET récent
accepte l'écriture d'une clé déjà présente pendant un parcours, Mono (le runtime de Unity) non : les tests passaient, le jeu non. Les clés
sont copiées avant le regroupement.

**Changement de ressenti (à confirmer par Damien)** : le jeu ne choisit plus de lui-même une bête calme au-delà de 10 m (avant : 20 m).

**Essai sur le PC (éditeur, 3 décembre 2026, 20 h 45 à 22 h)** : partie de Damien copiée avant et remise à l'identique après chaque
lancement (le dossier de l'éditeur est maintenant aussi celui du jeu construit : `Éclats du Seuil/Éclats du Seuil/sauvegardes`).
- Lancement : « partie lue d'avance » à 16,5 s (4,7 s sur le fil de calcul, l'écran titre animé), repères 1,6 s, musique et réveil 0,8 s,
  construction de la zone 11,7 s (le seul long morceau, une image), aventure ouverte à 30,9 s du début du mode Play.
- Vu : rivière avec ses rides ; boussole qui tourne avec la vue ; M ouvre et ferme la carte ; aide « L ou M » et « F10 » ; plus d'erreur
  « Collection was modified » au combat (sanglier de la plaine de l'ouest) après la correction.
- Au pied de la forêt des Loups profonde (nord-ouest de la plaine) : avant la deuxième version des forêts, des sapins simplifiés à 15-30 m
  du héros ; avec la version finale, la lisière est faite d'arbres de l'atelier (bouleaux et épicéas aux couleurs de la saison), sans
  arbre simplifié en vue de près ; au loin, quelques imposteurs pâles dans la brume. Aucune erreur dans la console.
- Non vu en jeu : le porche (la caméra ne s'y est pas posée pendant l'essai), la bulle du réveil (nouvelle partie).
- Jeu construit : construit (« Construire le jeu pour ce PC », 10 min), pas encore lancé : l'outil de pilotage n'a pas le droit de lancer un
  programme hors de sa liste ; le relevé du lancement (`Player.log`, lignes « Démarrage : … ») attend que Damien le lance.
- Remarque de l'essai : deux fois, dans l'éditeur, le clic sur « Continuer » n'a rien fait (Entrée, oui) pendant que la hiérarchie de
  l'éditeur affichait des milliers d'objets (recherche « arbre ») ; à revoir dans le jeu construit.

## V3.01 : le reste (demande de Damien : « Corrige tout le reste et test tout » ; la portée de 10 m gardée)

| Point | Correction | Vérifié |
|---|---|---|
| Lancement : une seule image de 35 s (catalogue et tout ce qu'il référence, 4,5 Go dont 4,1 Go de textures), puis la zone d'un seul tenant (10,7 s) | Le catalogue se lit en arrière-plan (`StyleCatalog.BeginLoad`, `Resources.LoadAsync`, priorité haute et envoi des textures par tranches de 8 ms le temps du chargement) pendant que les données et la partie se lisent (fil de calcul) ; la zone se construit par étapes, une image entre chacune (`SpaceView.Dress`, `ArenaView.PopulateSteps`, `ShowAdventureSessionSteps`) ; l'étape s'écrit en bas de l'écran (« Chargement des images et des sons… », « Préparation du monde… »). | Tests (branchement) ; relevé du jeu construit (plus bas). |
| Écran titre à 6-10 images/s | Sous un écran titre opaque (préparation, titre entièrement apparu), la caméra du jeu ne dessine plus le monde : elle efface seulement l'écran (`CameraRig.Cover`, masque vide ; pas de « No cameras rendering » dans l'éditeur). | Test ; éditeur : images de 13 à 40 ms sous le titre. |
| Clic sur l'écran titre sans effet | Appui et relâchement aussi lus par l'IMGUI (un clic court entre deux images, à faible cadence), une seule fois par image. **Cause trouvée sur le PC** : une fenêtre Python (python.exe, hors de la liste de l'outil de pilotage, donc invisible sur ses captures) couvre la droite de l'écran, là où est le menu ; elle prend les clics (elle passe devant après un clic). Ailleurs, les clics arrivent (pause, « Quitter l'aventure », création du personnage). | Test ; jeu construit : clics au centre et à gauche reçus, survol du menu suivi ; Entrée valide. |
| Sauvegarde réécrite sous l'écran titre | Plus de sauvegarde tant que l'écran titre attend (`SaveAdventure`). | Test ; éditeur : lancement jusqu'au titre puis arrêt, sauvegarde inchangée (même date). |
| Rivière sans berges (défaut 18) | Une bande de terre le long de chaque bord de l'eau, côté terre (`StyleRules.RiverBanks`, 1,1 m vers la terre et 0,2 m sur l'eau, texture des chemins assombrie, sans ombre). | Tests (côté terre, sens des sommets, bord commun de deux bras) ; vu dans l'éditeur. |
| Toit de l'auvent de la forge dans le bas de l'écran | Vu pendant l'essai du jeu construit : caméra au nord de l'auvent, joueur au sud, à plus de 7 m. Le toit s'efface aussi quand la ligne de vue caméra-joueur passe à moins de 1 m de son emprise (`AwningRules.SegmentDistance`, retour à 1,5 m). | Tests (segment qui traverse, en biais, parallèle, coin, hystérésis). |
| Portée de la cible calme | Décision de Damien du 4 décembre 2026 : 10 m gardés. | Test. |

**Essai du jeu construit sur le PC (4 décembre 2026, 1 h 24)**, construit par « Construire le jeu pour ce PC » (9 min) :
- `Player.log` : début 2,9 s ; données prêtes 18,1 s ; catalogue lu 18,2 s (lu pendant les données) ; partie lue d'avance 24,8 s ;
  zone construite 39,5 s ; aventure ouverte 39,9 s ; écran titre peu après.
- `saccades.txt` : **il reste une image de 16,7 s** (fin de la lecture du catalogue sur le fil du jeu : Unity intègre d'un bloc tout ce que le
  catalogue référence), puis 4,8 s (sol et relief), 5,1 s (obstacles et maisons, et leur envoi à la carte graphique), 2,5 s (repères),
  2,0 s (pont, toits, herbe) et 2,8 s (première image du monde, quand le titre apparaît). Avant : 35 s d'une image, puis 10,7 s.
- Vu : écran titre (Continuer au clavier) ; aventure de Damien ; pause et « Quitter l'aventure » à la souris ; nouvelle partie (confirmation,
  introduction, création, réveil) : bulle de l'étape 1 à droite, texte entier, « F : parler » dessous ; message flottant au-dessus du héros,
  pas sous la bulle.
- Éditeur, après la V3.01 (2/n) : écran titre sans « No cameras rendering » ; aucune erreur dans la console à la compilation.
- Relecture indépendante (agent neuf, pas une revue Codex) : un appui pendant la dernière image de l'entrée du titre pouvait valoir un
  clic à la première lecture du menu (l'IMGUI passe après Update) : l'IMGUI n'est plus écoutée avant cette première lecture ; un décor
  dont la pose a été interrompue est fini avant d'être repris (`SpaceView.Reset`). Gardé tel quel : les réglages de chargement ne sont pas
  rendus si le démarrage échoue avant la fin de la lecture du catalogue (le démarrage est alors de toute façon interrompu).
- Revue Codex (tête `efb57bc`) : les berges oubliaient le raccord de la rivière sous le pont (deux bandes de terre en travers du cours
  d'eau, montées sur le tablier) : le raccord fait partie de l'eau, et les berges sont posées sur le sol seul, sous le tablier (4/n).
- Non vu : la caméra sur le porche au nord du moulin (V3.00 ; cas non reproduit) ; les berges dans le jeu construit (vues dans l'éditeur) ;
  les berges sous le pont après la correction de la revue Codex (test seulement ; l'éditeur compile et lance le jeu).
- Sauvegardes de Damien copiées avant et remises à l'octet près après l'essai. La nouvelle partie de l'essai a laissé `vallons.json.ancienne`
  et `vallons.json.bak.ancienne` (copies faites par le jeu, sans importance, à supprimer).

**Reste, pour un prochain chantier (à décider par Damien)** : le vrai remède au lancement est de ne plus tout charger d'un coup. Le catalogue
référence 4,5 Go d'objets ; tout est chargé avant la première image du monde, même ce que la zone n'utilise pas. Proposition : charger à la
demande (par zone et par distance), le sol et le relief préparés sur un fil de calcul et gardés sur le disque, et les shaders préchauffés
derrière l'écran titre.

**Vérifications dans le jeu construit V3.02 (4 décembre 2026, 12 h 42, partie de l'essai, « Continuer »)** ; sauvegardes copiées avant et remises
à l'octet près après :
- **Berges sous le pont** (V3.01, 4/n) : l'eau passe sous le tablier, les berges suivent la rivière de part et d'autre, aucune bande de terre
  en travers du cours d'eau ni sur le tablier. Vu.
- **Porche au nord du moulin** (V3.00) : passé derrière le moulin (un loup y attaque, comme à l'étape 2 du réveil) : le toit ne remplit pas
  le bas de l'écran. Vu une fois, sans que la caméra entre dans le bâtiment : à revoir si le cas revient.
- **Auvent de la forge** (V3.01) : passé autour de la forge, le toit ne gêne pas la vue ; le cas exact (caméra au nord de l'auvent, joueur à
  plus de 7 m au sud) n'a pas été reproduit.
- **Arbres pâles** : les arbres pâles du village sont des bouleaux sans feuilles (hiver, date du monde) ; au loin, les imposteurs pâlissent
  dans la brume (brouillard normal). Rien à corriger.
