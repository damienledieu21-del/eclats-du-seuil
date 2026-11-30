# Essai joué par Claude du 30 novembre 2026 (jeu construit pour le PC de Damien)

Jeu construit avec le menu « Construire le jeu pour ce PC » (V2.64). Il a tourné sur le PC de Damien : 8 Go, GTX 470, Direct3D 11. Claude l'a joué par captures d'écran, au clavier et à la souris, de 0 h 40 à 1 h 30.

Parcouru :
- écran titre et réglages ;
- Bourg (place du marché) ;
- Village (forge de Maëlle, intérieur de la forge couverte) ;
- tous les onglets du Bastion (I, B, T, J, K, L) ;
- pause, sauvegarde, voyage rapide, monture, ciblage.

Les dessous et l'Envers sont couverts par l'essai automatique du 29 novembre (docs/PERFS.md §6).

Statut de chaque ligne :
- « à corriger » : défaut sans décision de gameplay.
- « question » : il faut l'avis de Damien.

## Bloquant ou très visible

1. **Cerf = fleur** (à corriger). Le journal du jeu indique `Cerf : celandine_01_2k` (une plante, mise à l'échelle 11,3). Le cerf est donc dessiné avec un modèle de fleur géante. Même ligne dans la boîte « Essai de style » de l'éditeur.
2. **Paysan « Pull Plant Idle » de taille nulle** (à corriger). Le journal indique « hauteur importée 0 m, largeur 0 m » : ce villageois est invisible ou dégénéré.
3. **Changements de zone très longs, sans écran de chargement** (à corriger). Il faut 35 à 85 s d'écran figé (gris, puis « ne répond pas ») pour un voyage rapide, ou pour entrer et sortir d'un petit intérieur. Aucun écran de chargement, aucune barre d'avancement.
4. **Clics de souris avalés** (à corriger). Le premier clic sur un bouton n'est souvent pas pris en compte :
   - « Réglages » sur l'écran titre ;
   - l'onglet ATELIER (la touche K marche) ;
   - les boutons de voyage rapide (un deuxième clic a lancé le voyage une fois, pas l'autre).
5. **Voyage rapide refusé sans explication** (à corriger). Il est sans doute refusé pendant un combat, puisqu'un loup était ciblé, mais rien ne le dit.
6. **Loup invisible** (à corriger). Au Village, le cadre de cible affichait « Loup 294/294 · Morsure 1,2 s » en boucle, sans loup visible ni dégâts.
7. **Dalles de la place du marché** (à corriger). Les dalles flottent à des hauteurs différentes, avec des trous qui laissent voir l'herbe, et de l'herbe pousse à travers. Leur texture est très floue et presque blanche, on dirait de la neige.
8. **Caméra dans le décor** (à corriger) :
   - sous l'appentis de la forge, l'écran devient entièrement marron ;
   - le toit de l'appentis cache Maëlle et Colombe : on ne voit que leurs étiquettes ;
   - ce toit est une plaque marron sans texture.

## Interface

9. Réglages : « Luminosité : Luminosité : 100 % » (mot en double).
10. Changer la qualité fige le jeu 20 à 40 s sans message. Le titre n'offre que la qualité et la luminosité ; la pause a en plus la musique. Il manque le volume des effets, la résolution et le plein écran.
11. Bordure orange-rouge permanente autour de l'écran (titre, jeu, menus), même avec la vie pleine.
12. Compétences : « Frappe du rempartHeurt de bouclier », libellés collés. « Apprises · 8 », mais 7 visibles, sans barre de défilement.
13. Arbre des éclats : il s'ouvre hors du cadre du Bastion (mise en page différente), et « T · FERMER (ÉCHAP) » est coupé au bord droit.
14. Atelier :
    - le texte orange « Pas ici : approche-toi… » passe sous le bouton FABRIQUER et est coupé au bord de la carte ;
    - la ligne des métiers en bas sort du panneau.
15. Personnage : l'aide en bas (« …l'échanger avec l'au… ») sort du panneau.
16. Carte :
    - fond beige uni, zones découvertes en noir, aspect inachevé ;
    - noms qui se chevauchent (Bourg d'Aube, Tour de guet / Village, Abbaye en ruine) ;
    - taille différente d'une ouverture à l'autre, et la première fois la carte déborde à droite.
17. Étiquettes des PNJ et des lieux dessinées par-dessus l'interface. « Maëlle, la forgeronne · à la forge » passe sur le panneau de la boussole.
18. Panneau de la boussole grand et opaque, au centre-haut de l'écran : il cache le décor.
19. Petit cadre « 0 » à côté de la vie, sans explication.
20. Marqueurs au sol en disques plats opaques : le point sûr en cyan, les portes en jaune, les annonces d'attaque. Rendu brut.
21. Journal : aucune quête en cours ni secondaire au niveau 11 (« Aucune quête dans cet onglet »), rien n'indique quoi faire ensuite. **Réponse de Damien (30 novembre, 1 h) : normal, il n'a pas suivi l'histoire, il s'est seulement promené.** Pas un défaut.
22. Monture (U) : rien ne se passe, aucun message.
23. Noms des portes trompeurs. Dans la « Forge couverte de Maëlle », la porte s'appelle « Forge de Maëlle », mais elle ramène dehors dans les Vallons.
24. Héros blanc, surexposé, dans l'intérieur de la forge : lumière du foyer trop forte.

## Construction

25. Réglages du joueur : société « DefaultCompany », produit « unity ». La sauvegarde est dans `AppData/LocalLow/DefaultCompany/unity/`. Il faut mettre « Éclats du Seuil » partout, en gardant les sauvegardes (migration).

## Non vérifié

- Dialogues et commerce : pas réussi à atteindre Maëlle ni Colombe, cachées sous le toit.
- Quêtes en cours : le journal est vide.
- Combat complet : le loup était invisible.
- Envers en jeu, nouvelle partie (elle aurait écrasé la sauvegarde), sons.
