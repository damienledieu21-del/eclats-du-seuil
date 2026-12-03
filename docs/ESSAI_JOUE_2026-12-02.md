# Essai complet joué par Claude du 2 décembre 2026 (éditeur Unity du PC de Damien)

Demande de Damien (2 décembre, 14 h 52) : « Lance le jeu de toi même et fait un essai du début à la fin mais pas seulement les zones, regardent les graphismes, le moindre bug, l'affichage, les combats, l'interface, la carte, les pnj, les animaux, regarde vraiment tout ».

Conditions :
- copie locale de Damien sur `main` à la fusion de la PR #308 (V2.93) ;
- jeu lancé dans l'éditeur Unity 6000.3.26f1 du PC de Damien (8 Go, GTX 470 de 1,2 Go, i5-760, clavier AZERTY), fenêtre Game de 1080 × 768, joué l'après-midi du 2 décembre par captures d'écran, au clavier et à la souris ;
- **nouvelle partie** pour jouer le vrai début (titre, création, réveil, première quête) ; la partie d'avant est mise de côté par le jeu dans `sauvegardes/vallons.json.ancienne` (dossier de données du jeu) et une copie plus ancienne (2 décembre, 3 h 05) reste dans `unity/Logs/EssaiAuto/20261202-030521/vallons.avant-essai.json` ;
- zones lointaines (égouts, galeries, grottes noyées, marais, Envers) vues par l'essai automatique « parcours complet » du 2 décembre à 3 h 05 (`unity/Logs/EssaiAuto/20261202-030521/rapport.txt`, 18 captures) ;
- en fin d'essai : F6, sortie du mode Jeu. La nouvelle partie (niveau 1, quête « Les traces sous le moulin ») est la sauvegarde actuelle.

## Ce qui marche

- Écran titre, « Nouvelle partie » et sa confirmation (au second clic, voir défaut 1), introduction, création du personnage, entrée dans le village.
- Le héros est de nouveau le chevalier gardien avec son Écu du novice (V2.92) ; la face avant du bouclier est texturée.
- Le sanglier est redevenu brun (V2.93).
- Déplacements (Z Q S D), caméra à la souris, parler (F), journal (J), fiche du personnage (I), atelier (K), carte (L), arbre des Éclats (T), sauvegarde (F6).
- Mort et reprise : trois morts, chaque fois « Entrée » ramène au village avec toute la vie, rien n'est perdu.
- Récolte (au second essai, voir défaut 16) ; la fiche du personnage montre le sac (2 / 24), la bourse, l'expérience (25 / 80) et les métiers (forge, herboristerie, minage).
- Essai automatique : 48 étapes sur 48, **aucune erreur** dans la console ; souterrains fluides (83 à 105 images/s), Envers correct (50 à 60).

## Défauts trouvés

Gravité : **B** bloquant, **G** gênant, **M** mineur. « Piste » : cause probable, **à vérifier** avant toute correction (rien n'est encore prouvé). Aucun de ces défauts n'est encore corrigé.

### Début de partie (titre, création, réveil)

| # | Gravité | Défaut | Piste |
|---|---|---|---|
| 1 | G | « Oui, effacer et recommencer » : le premier clic ne fait que surligner le bouton, il faut cliquer une deuxième fois (défaut 2 de l'essai du 1er décembre, toujours là). | Le premier clic donne le focus au bouton (interface IMGUI sous le canevas ?). |
| 2 | M | Introduction : « Une touche : passer » est collé au bord gauche de l'écran. | Ancrage du texte. |
| 3 | G | Création du personnage : la caméra montre le dos du héros ; l'aperçu de départ (paladin) ne correspond pas aux options affichées ; « PAUSE » se superpose à l'écran ; ligne « Barbe : fait par le personnage » incompréhensible ; la tenue « Lin écru » paraît sombre. | Caméra de l'aperçu orientée à l'envers ; aperçu construit avant l'application des options. |
| 4 | M | Boutons « VALIDER », « Valider les points », « Fabriquer » : dégradé rose-bleu qui détonne avec le reste de l'interface (or et brun). | Style de bouton par défaut. |
| 5 | G | Juste après la création, caméra très loin et très haut (environ 20 m). | Distance de caméra non remise à sa valeur de jeu. |
| 6 | M | Réglages : « Résolution : 1080 × 768 » (taille de la fenêtre Game de l'éditeur, à revoir dans le jeu construit) ; un seul volume (« Musique »). | — |

### Quêtes et textes

| # | Gravité | Défaut | Piste |
|---|---|---|---|
| 7 | **B** | Début de partie mortel : des loups attaquent au moulin avant l'étape du loup, des sangliers rôdent près du village ; héros niveau 1 mort trois fois : 1) un loup ; 2) l'archer niveau 6 des ruines et sa « Pluie », puis une charge de sanglier à 154 dégâts sur le chemin de l'est ; 3) un sanglier des champs de 170 points de vie. Sur la petite carte, les lieux de campagne vus par l'essai automatique sont marqués niveau 8 à 20 (« Rives du lac » 8, « Vallée de la rivière » 10, « Route de l'Est » 20). | Arbitrage de gameplay : **question pour Damien** (voir plus bas). |
| 8 | G | Le loup du réveil, tué avant son étape : Odile dit toujours qu'il est derrière le moulin ; l'étape ne se passe qu'avec « Je sais me battre », qui saute tout « Le réveil » (« Quête passée », le journal la dit « accomplie »). | L'étape attend son propre loup au lieu de constater qu'il est mort. |
| 9 | M | Fautes : « Approche-toi encore de Odile » (→ « d'Odile ») ; « noeud » (→ « nœud »). | Textes du jeu. |
| 10 | G | Textes longs de quête ou d'événement : lignes non coupées qui traversent tout l'écran ; messages flottants qui chevauchent les panneaux ; le panneau de quête coupe les noms de lieux à sa droite (« S LA BOUCHE DU MARCHÉ », « US LES PIERRES LEVÉES »). | Largeur maximale et retour à la ligne absents. |
| 11 | M | « K : forger (Moulin) » s'affiche au moulin, alors que la quête envoie à la forge de Maëlle. | Atelier du moulin nommé « forger » ? |
| 12 | M | N (maison) : rien ne se passe et aucun message tant qu'on n'a pas de maison ou qu'on n'est pas à son point sûr. | `EdsGame` ne dit rien quand `CanGoHome` est faux. |

### Combats

| # | Gravité | Défaut | Piste |
|---|---|---|---|
| 13 | G | Un loup mort garde son nom « LOUP » et sa barre de vie au-dessus du corps. | Plaque de nom non retirée à la mort. |
| 14 | G | Compétences « Refusé » hors de portée (2,5 m), sans dire pourquoi et sans rapprocher le héros. | Message de refus générique. |
| 15 | G | P (potion) ne fait rien : les 2 potions du sac ne sont jamais bues. | `AdventureSession.Drink()` utilise les charges du moteur (`ConsumableCharges`), pas les potions du sac. |
| 16 | M | « F : récolter » affiché, mais F répond « rien à récolter ici » ; ça marche au second essai. | Portée de l'invite plus grande que celle de la récolte. |

### Graphismes : héros, animaux, objets

| # | Gravité | Défaut | Piste |
|---|---|---|---|
| 17 | G | Bouclier : la face arrière est une plaque plate, grise ou brune, sans texture ; il flotte à côté du héros à l'écran titre, à la création et à la mort. | Face arrière sans matériau texturé ; accroche à la main absente hors jeu. |
| 18 | G | Tout blancs, sans texture : loup, cerf, vaches (« Cow 1 (V2.9) », `Vache_nataliekirk.fbx`), épouvantail, points de récolte (« Pomme du verger », « Mouches de mai »), lame de l'épée. | Textures intégrées aux `.fbx` non extraites ou non liées aux matériaux. |
| 19 | G | Caméra : elle passe dans le héros près des murs des ruines, se colle parfois tout près face à lui ; à la forge, le bouclier bouche la moitié de l'écran. | Collision de caméra trop courte. |

### Graphismes : décor et zones

| # | Gravité | Défaut | Piste |
|---|---|---|---|
| 20 | G | Routes noires comme de l'asphalte. | Matériau ou éclairage des routes. |
| 21 | G | Pont près du moulin sans eau dessous. | Eau de la rivière absente à cet endroit. |
| 22 | G | Eau du lac noire (essai « Marais — roselières » : la moitié droite de l'écran est noire, un muret seul au bord). | Shader d'eau non pris en charge par le rendu modeste. |
| 23 | **B** | Terres corrompues (« entrée des galeries, nord des pierres levées ») : écran entièrement gris-blanc, ni héros ni décor visibles ; le nom du lieu s'affiche en tout petit sous la boussole. | Brouillard de la corruption beaucoup trop dense. |
| 24 | G | Souterrains (égouts, galeries, grottes noyées) presque noirs : on devine à peine le héros et les ennemis. | Lumière d'ambiance trop faible. |
| 25 | M | Toit de l'abri de la forge : brun uni, il cache les personnages (pas de transparence quand on passe dessous). | — |
| 26 | M | Place du Bourg vue de haut : les pavés ressemblent à un gravier gris clair uniforme. | Texture des pavés trop petite ou trop claire. |
| 27 | M | Lieux « pas encore reconstruits » (moulin à foulon, relais du pont) : invite « Porte fermée » au milieu de l'herbe, aucun bâtiment ni porte visible. | — |
| 28 | M | Envers, forêt : grands éclats sombres et anguleux partout. | **Question pour Damien** : voulu ou modèle cassé ? |

### Interface, carte, personnages

| # | Gravité | Défaut | Piste |
|---|---|---|---|
| 29 | G | Carte (L) presque vide ; l'étiquette « Objectif » recouvre la flèche du joueur. | — |
| 30 | M | Arbre des Éclats (T) : pas de barre d'onglets du Bastion (les autres pages l'ont). | — |
| 31 | M | Fiche du personnage (I) : libellés des emplacements minuscules, qui mordent sur le dessin du Sceau (« Épée du novice », « Écu du novice »). | — |
| 32 | M | Nom et barres d'un ennemi qui passent sur la vie et l'endurance du héros (araignée de cristal). | — |
| 33 | M | Nouvelle partie : l'horloge affiche « jour 0 ». | Compteur de jours à partir de 0. |
| 34 | M | Foule de villageois identiques près du puits du Bourg. | Même apparence tirée pour tous. |

### Performances et console

| # | Gravité | Défaut | Piste |
|---|---|---|---|
| 35 | G | Bourg : 11,8 images/s en moyenne, 3,7 au 1 % le plus bas, 58 saccades de plus de 100 ms (essai de 3 h 05) ; environ 12 images/s à midi en jeu, monde (« Advance ») 21 à 37 ms par image. Campagne : 20 à 26 images/s. | Simulation du monde du Bourg trop chère à chaque image. |
| 36 | M | Avertissement de compilation CS0219 « rooms » (`src/EdS.Runtime/LotCModels.cs`, ligne 564). | Constante locale utilisée seulement comme valeur par défaut d'une fonction locale. |

## Priorités proposées

0. Le début de partie mortel (défaut 7) : selon la réponse de Damien à la question 1.
1. Les textures blanches (défaut 18) et le dos du bouclier (17) : ce sont les plus visibles.
2. L'eau, les routes et le pont (20 à 22), le brouillard blanc des terres corrompues (23), les souterrains noirs (24), puis le reste du décor (25 à 27 ; 28 selon la question 2).
3. Combats et quêtes : la potion (15), les compétences refusées sans explication (14), le loup mort qui garde sa barre (13), la récolte (16), le loup du réveil (8), la caméra (5, 19).
4. Les textes et l'interface (1 à 4, 6, 9 à 12, 29 à 34), l'avertissement de compilation (36).
5. Le Bourg à 12 images/s (35).

## Questions pour Damien

1. Début de partie (défaut 7) : faut-il éloigner ou affaiblir les loups, les sangliers et l'archer niveau 6 autour du village, ou garder ce danger dès le niveau 1 ?
2. Envers, forêt (défaut 28) : les grands éclats sombres sont-ils voulus ?
3. Sauvegarde : garder la nouvelle partie de l'essai ou remettre la partie d'avant (`vallons.json.ancienne`) ?

## Réponses de Damien (2 décembre 2026)

- Défaut 7 : on garde le danger autour du village dès le niveau 1 (« faut juste pas y aller ») : **décision de Damien**, rien n'est changé.
- Défaut 28 : les éclats sombres de la forêt de l'Envers sont **un modèle cassé** (à corriger).
- Sauvegarde : on garde la nouvelle partie de l'essai.
- « Corrige les 35 défauts » (20 h 03) : V2.94 (graphismes), puis V2.95 (le reste).

## V2.94 : graphismes

Outil d'abord : l'essai automatique relève, après chaque mesure, les matériaux de la scène (`materiaux.txt` : chemin de l'objet, matériau,
shader, textures, couleur, maillage sans UV ; réglages des matériaux d'eau) et peut remettre la partie du joueur à la fin (mot
`remettre` dans le fichier `ESSAI`). Le premier relevé (essai de 20 h 15) a donné la cause des modèles blancs ; le second (20 h 46,
code de la V2.94) la vérifie.

| # | Correction | Vérifié |
|---|---|---|
| 18 | Les modèles Sketchfab convertis de GLB en FBX gardaient leurs images intégrées nommées « Image_0 » **sans extension** : Unity ne les lisait pas, les matériaux sortaient sans texture (relevé : « AUCUNE TEXTURE » pour l'épée, l'épouvantail, la vache, le cheval, l'âne, le coq, le four à pain…). `FbxEmbeddedMedia` lit ces images ; l'outil de l'éditeur `EdsEmbeddedTextures` les écrit à côté du modèle (`<modèle>_textures`, 1024 px au plus), crée un matériau URP par matériau du FBX (couleur, relief, découpe de la transparence) et redirige l'import. Fait seul au chargement de l'éditeur ; menu « Éclats du Seuil → Textures intégrées des modèles (Sketchfab) » pour tout refaire. | Sur le PC de Damien : 79 modèles réparés, 377 images ; relevé de 20 h 46 : vache, cheval, épouvantail, épée et four texturés. |
| 17 | Le héros fait au créateur (corps Quaternius) portait le bouclier de repli (des cubes) posé sur le corps, à côté du bras. Il porte maintenant le maillage et les matériaux du vrai bouclier du paladin, sur l'avant-bras gauche (même place, même côté, même orientation par rapport à l'avant-bras), et le suit. | Relevé : « Bouclier (V2.94) < lowerarm_l », texture du paladin. Orientation à juger à l'œil. |
| 23 | Brume linéaire inversée près d'une cicatrice du Seuil : fin ramenée à 30 % (270 m) sous le début reculé à 35 % de la distance de vue (315 m) : tout l'écran gris-blanc. `FogRules` garde le début avant la fin. | Capture 25 de 20 h 46 : terres corrompues visibles (héros, pierres, herbe). |
| 20 | Les routes de la région étaient des rubans d'une couleur unie, sans coordonnées de texture. Elles prennent la terre battue des chemins du catalogue, répétée tous les 4 m. | Code ; à voir sur une capture de route de la région. |
| 24 | Dessous presque noirs (image moyenne 24 sur 255). Lanterne du personnage plus forte (2,4 → 8), puis, la lanterne ne suffisant pas sur cette machine (image toujours à 26), une lumière de remplissage froide et faible par la lumière principale (rendue partout). | Lanterne : sans effet visible à 20 h 46 ; remplissage : à vérifier au prochain essai. |
| 25 | Le toit de planches des ateliers couverts (forge de Maëlle) est retiré tant que le joueur est dessous. | Code. |
| 26 | Les pavés du catalogue (rues pavées) un peu assombris (0,72 / 0,70 / 0,68) : place du Bourg moins délavée. | Code. |
| 22 | Lac noir : le relevé de l'essai donne la couleur du fond de l'eau du sample à 0,16 / 0,16 / 0,13, opaque dès 4 m : un lac profond prenait cette couleur presque noire. Un fond presque noir est remplacé par un bleu-vert profond (0,10 / 0,24 / 0,30), opaque à 8 m seulement ; une couleur déjà claire, réglée dans le matériau, est gardée. | À vérifier (capture 32). |
| 28 | Dans l'Envers, les arbres simplifiés de la région (pyramides des feuillus, assombries) couvraient l'aire de jeu : ils ne sont plus posés dans l'Envers. | À vérifier (capture 40). |

Restent ouverts dans la V2.94 : 21 (pont sans eau : le pont du village a son eau dans le code ; non reproduit par l'essai automatique, à revoir sur une capture) et 27 (portes fermées sans bâtiment : le décor d'un lieu « en ruine » ne montre rien, choix du sous-lot V2.43.3 ; question pour Damien : montrer des ruines devant ces portes ?).

## Vérification à l'écran (essai automatique de 22 h 38, code de la V2.95)

Parcours complet sur le PC de Damien : 48 étapes sur 48, aucune erreur de la console, partie de Damien remise à la fin (puis deux essais de contrôle, à 23 h 14, 23 h 38 et 23 h 45 ; `materiaux.txt` donne maintenant, pour chaque lieu, la neige montrée et le sol au centre de l'écran). Avant l'essai, le
menu de réparation des textures intégrées a été relancé (79 modèles, 377 images, découpe de la transparence recalculée). Clartés
mesurées sur la zone sous le héros (sur 255).

| # | Constat | Suite |
|---|---|---|
| 18 | Rochers, animaux et objets texturés (captures 08 et 32). | Vérifié. |
| 20 | Route de l'Est en terre battue texturée (capture 11). | Vérifié. |
| 22 | Lac et rivière bleu-vert (captures 08 et 32). | Vérifié. |
| 24 | Égouts : murs de pierre lisibles grâce au remplissage (capture 13 ; clarté 23 → 27, encore sombre). | Vérifié. |
| 28 | Forêt de l'Envers sans les pyramides sombres (capture 40). | Vérifié. |
| 26 | Place du Bourg toujours blanche au soleil du matin (218 ; 110 à l'essai de 3 h 05, sous une autre lumière). La teinte des pavés du catalogue (V2.94, puis 0,52 à l'essai de 23 h 14) ne change rien : le relevé de 23 h 38 (sol au centre de l'écran) montre que le sol vu est la dalle du Bourg « r01_paves_place », dont la zone des pavés de la texture est un gris clair à grains fins ; aucune neige (plaine 0, col au-dessus de 195 m, place à 13,5 m). | V2.95 : les dalles de la place reçoivent une copie teintée de leur matériau (0,70 / 0,66 / 0,60) ; la teinte des pavés du catalogue revient à celle de la V2.94. Vérifié à 23 h 45 : place en pierre beige-gris (174 / 157 / 123 au lieu de 218 / 210 / 189, même lumière). |
| 17 | Bouclier du paladin rattaché à l'avant-bras gauche, mais **flottant** à une cinquantaine de centimètres au-dessus de l'épaule. | V2.95 : avant-bras du paladin mesuré dans la pose de liaison des maillages (celle des sommets du bouclier), centre du bouclier gardé sur l'avant-bras ; l'essai écrit l'écart au coude dans `materiaux.txt`. Vérifié à 23 h 14 : à 0,09 m du coude, sur l'avant-bras (capture 02). |
| 35 | Bourg à 12,8 images/s. | Ouvert. |

## V2.96 : les défauts restants (demande de Damien du 3 décembre 2026, 2 h 15)

« Mets à jour github. Mets des ruines visibles devant les portes. Corrige 15, 3, 8, 19, 21, 29, 30, 31, 34, 35, 1. »

| # | Correction | Vérifié |
|---|---|---|
| 27 | **Décision de Damien du 3 décembre 2026** : devant la porte fermée d'un lieu pas encore reconstruit qui n'est celle d'aucun bâtiment (relais du pont, moulin à foulon, dortoir de l'abbaye), deux piliers de part et d'autre du passage, un pan de mur bas et un tas d'éclats (modèles de l'atelier ramenés à leur hauteur ; blocs de pierre sans eux). Elles partent quand le lieu est reconstruit. Essai automatique du 3 décembre (3 h 36) : les piliers se voient de part et d'autre de la porte du moulin à foulon et du relais du pont ; la pierre claire de l'atelier paraissait blanche au soleil (le tas d'éclats : un disque blanc dans le pré) : les ruines prennent une copie assombrie de leurs matériaux. | Tests ; vu sur les captures (4 h 23 : pierre grise, plus blanche). |
| 15 | Les objets de soin n'étaient emportés qu'à l'ouverture de la session : une potion gagnée en route attendait la suivante. Le moteur reçoit maintenant une pile de charges possibles par sorte (au plus 16 sortes : celles du sac d'abord, puis du soin le plus fort au plus faible) et l'on ne boit que ce que le sac contient. P à vie pleine : « Vie pleine : pas besoin de boire. » | Tests (dont une potion reçue en route, bue aussitôt). |
| 8 | Les loups du moulin (`loup1`, `loup2`), sur qui l'ouverture fait frapper, garder et parer, reviennent après 5 s au lieu de 90 tant que l'ouverture attend l'un de ces gestes. | Code. |
| 1 | Titre : un clic qui rend la main au jeu (fenêtre inactive, vue Game de l'éditeur) perdait son appui ; son relâchement sur une rangée vaut maintenant le clic. | Code. |
| 3 | Créateur : le héros prend tout de suite l'aspect des choix affichés ; la caméra se place face à lui d'après son orientation réelle ; plus de « Pause » sous le créateur ; « Barbe : sans objet » (corps de femme) ou « propre à ce personnage » (MakeHuman) au lieu de « fait par le personnage » ; « Lin écru » éclairci (204 / 190 / 158 ; repeint à la prochaine préparation de l'essai de style). | Tests ; à voir. |
| 19 | Caméra : un mur à moins de 2,4 m derrière le héros fait monter la vue au-dessus de lui (par pas de 8°, jusqu'à 74°), en douceur ; elle redescend une fois le mur passé. L'inclinaison du joueur ne change pas. | Tests de la règle ; à voir. |
| 21 | Pont près du moulin : l'essai automatique passe maintenant devant le moulin du village (« Village — moulin et pont ») pour le voir sur une capture. Essai du 3 décembre (4 h 23), le héros mené à la main jusqu'au pont pendant l'attente : la rivière passe sous le pont de bois du village, de l'eau des deux côtés du tablier (capture « 05_Village___moulin_et_pont »). Aucun changement du code de l'eau. | Vu sur la capture ; non reproduit. |
| 29 | Carte : le nom « Objectif » passe sous son repère quand la flèche du joueur est juste au-dessus ; brouillard moins opaque (235 → 200) : la forme du pays se devine, noms et repères restent cachés (décision du 15 novembre). La capture « 91_Ecran_Map » de l'essai du 3 décembre montre la vraie cause du « presque vide » : la carte peinte n'était pas prête (« la carte se dessine… », parchemin uni) : le jeu oubliait les cartes peintes à chaque porte et ne repeignait l'aire entière qu'à l'ouverture de la carte (des minutes sur ce PC). Elles sont maintenant gardées (deux aires entières) et celle de la zone se peint dès qu'elle est montrée ; le relief, plus rapide (défaut 35), la peint aussi plus vite. | Vu (essai de 4 h 23, capture « 91_Ecran_Map ») : carte peinte (champs, forêt, lac), forme du pays devinée sous le brouillard ; prête 42 s après le lancement. |
| 30 | Arbre des Éclats : la barre d'onglets du livre, l'arbre en onglet actif ; un autre onglet ferme l'arbre (sans rien garder) et ouvre son écran. | Vu (capture « 93_Ecran_Talents ») : onglets du livre, « Arbre des Éclats » en or. |
| 31 | Fiche : noms des places et des objets plus grands (14 et 15) ; plaque sombre sous ceux des places posées sur le Sceau. | Vu (capture « 90_Ecran_Inventory ») : « Arme / Épée du novice », « Bouclier / Écu du novice » et les reliques lisibles sur leur plaque. |
| 34 | Villageois et habitants du décor : un corps humain tiré de leur identifiant dès que les villageois humains sont voulus, même si leur métier a un personnage de Mixamo (tous les habitants d'un métier portaient le même modèle). | À voir. |
| 35 | Le relevé des saccades du Bourg montrait « décor de l'espace » à 105 ms par image lente ; découpé, l'essai du 3 décembre donne **« Bourg posé par lots » à 100 ms par image** : chaque dalle demandait la hauteur du sol à chacun de ses sommets, et chaque hauteur parcourait toutes les eaux et tous les replats de l'aire. Relief rangé (mêmes nombres à l'octet près, 6 à 8 fois plus vite) et hauteurs des dalles prises sur une grille gardée (voir `docs/PERFS.md`, section 7). | Mesuré (essais de 4 h 23 et 4 h 49) : Bourg 11,6 → 28,0 images/s, 46 saccades → 1. Le village reste à 15,6 (simulation du monde pendant le combat du loup du moulin) : à étudier à part. |

L'essai automatique capture aussi, à la fin du parcours, la fiche, la carte, le journal et l'arbre des Éclats.

## V2.98 : ce qui restait (inventaire du 3 décembre 2026)

Demande de Damien (3 décembre 2026, 12 h 46) : « On finit tous les défauts avant de commencer un nouveau chantier ». Inventaire des essais du 30 novembre, du 1er et du 2 décembre, et des captures de l'essai automatique du 3 décembre (4 h 49) : les 35 défauts ci-dessus sont traités (V2.94 à V2.97) ; restaient ceux-ci.

| Défaut | Correction | Vérifié |
|---|---|---|
| Envers presque noir (12 à 16 sur 255 autour du héros ; « l'Envers reste très sombre », essai du 29 novembre) | Exposition propre de l'Envers, lumière ambiante plus forte, « soleil noir » un peu moins bas, contraste ajouté retiré ; la nuit des Vallons ne l'assombrit plus. | Essai de 13 h 09 : 54 à 64 sur 255, sol, pierres et héros lisibles, crépuscule violet ([PERFS.md](PERFS.md#9-les-défauts-restants-v298-3-décembre-2026)). |
| 24 (suite) : dessous encore sombres (28 sur 255) | Remplissage doublé, un demi-diaphragme de plus, brume moins noire, vignetage réduit. | Essai de 13 h 09 : 47 à 49 sur 255 (épaves : 66). |
| 10 (fin) : étape de la quête suivie qui sortait de son cadre (deux lignes sous le panneau, sur toutes les captures) | L'étape rétrécit pour tenir dans son cadre. | Captures de 13 h 09 : l'étape tient dans le panneau. |
| Noms des ennemis groupés l'un sur l'autre (deux araignées de cristal) | Une étiquette qui en chevaucherait une autre monte au-dessus d'elle (`LabelStack`) ; montée sur un panneau, elle reprend sa place. | Capture « galeries du Seuil » de 13 h 09 : trois araignées, trois noms l'un au-dessus de l'autre. |
| Saccade d'environ 1 s à la première recherche de chemin d'une créature d'une nouvelle taille (relevée au V2.97) | Grilles de navigation préparées sur les fils de calcul pendant le chargement, puis adoptées (`NavWarmup`) ; le combat ne change pas. | Tests ; essai de 13 h 09 : plus d'image de plus de 250 ms dans la simulation pendant le jeu. |

Vus sur les mêmes captures, sans changement à faire : la vue près de la grotte de la cascade et de la palissade du déversoir n'est plus bouchée (caméra arrêtée par les rochers et les murs depuis la V2.90) ; les vaches blanches du 2 décembre étaient le défaut 18 (textures intégrées illisibles, V2.94). Restent à voir en jouant : 19 (caméra contre un mur), 34 (villageois tous différents), 25 (toit de la forge sous lequel on se tient), 6 (résolution dans le jeu construit, et non dans l'éditeur).

