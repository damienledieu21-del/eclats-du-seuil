# Prototype Unity — guide pas à pas (Windows)

Le prototype (lot 9) se trouve dans le dossier `unity/` du dépôt. Unity compile lui-même le cœur du jeu depuis `src/` : rien d'autre à installer que Unity et GitHub Desktop, et aucune scène à préparer.

## 1. Installer (une seule fois)

1. **Unity Hub** : [unity.com/download](https://unity.com/download), version Windows (x64 sur un processeur Intel ou AMD).
2. Dans le Hub : se connecter (compte Unity gratuit), puis **Preferences → Licenses → Add → Get a free personal license**.
3. **Installs → Install Editor → Unity 6.3 (LTS)**, version `6000.3.26f1` (celle du projet) ou une autre `6000.3.x`. Modules : *Microsoft Visual Studio Community* et *Windows Build Support (IL2CPP)*. Prévoir 15 Go ; sur un SSD si possible.
4. **GitHub Desktop** : [desktop.github.com](https://desktop.github.com), se connecter avec son compte GitHub, puis **File → Clone repository → eclats-du-seuil**.

## 2. Récupérer la bonne version

Le prototype est sur `main` depuis la fin du lot 9 (19 octobre 2026) :

1. Dans GitHub Desktop, en haut : **Current branch → main**.
2. **Fetch origin** puis **Pull origin** pour prendre les dernières modifications.

Pour essayer une PR avant sa fusion, choisir sa branche de la même façon (onglet *Other branches*), puis revenir sur `main` une fois la PR fusionnée.

## 3. Ouvrir le projet

1. Unity Hub → **Projects → Add → Add project from disk**.
2. Choisir le dossier **`unity`** à l'intérieur du dépôt cloné (par exemple `Documents\GitHub\eclats-du-seuil\unity`), pas le dépôt lui-même.
3. Si le Hub signale une version manquante (une autre `6000.3.x` est installée), **ne pas l'installer** : cocher la version 6.3 installée, puis ouvrir et accepter le changement de version.
4. La première ouverture prend plusieurs minutes : Unity importe le moteur de rendu et compile le cœur du jeu.
5. À la fin, la console (onglet **Console**) doit afficher « Éclats du Seuil : rendu URP configuré ». Le projet n'a pas de scène : la scène vide proposée par Unity suffit.

## 4. Jouer

Appuyer sur **Play** (▶ en haut au centre). Depuis le sous-lot 12.8, le jeu s'ouvre sur **l'aventure dans les Vallons d'Aube** (section 4 bis) ; **N** passe aux séances d'entraînement, puis revient à l'aventure. La première séance est la **scène de démonstration des Vallons** (sous-lot 11.6) : elle se construit : un coin de campagne en formes simples, avec un moulin, une rivière et son pont, des arbres, un abri sous un toit et un passage étroit entre deux murs. Le Bastion (capsule bleue) part du sud-ouest ; une meute attend : trois loups derrière le moulin, un sanglier au-delà de la rivière, un archer derrière le passage étroit.

- **Le déplacement est simulé par le moteur** : le décor arrête le Bastion, il ne traverse pas les ennemis, un étourdissement l'immobilise ; les portées et la ligne de vue des compétences comptent (une compétence hors de portée ou sans vue est refusée, avec la raison à l'écran).
- **Un ennemi caché par le décor n'apparaît pas** tant que le Bastion ne le voit pas (même règle que la ligne de vue des compétences) : au départ, les loups sont cachés derrière le moulin ; le sanglier et l'archer se voient par-dessus la rivière, qui est basse (sous-lot 11.9). Il ne se cible pas non plus : Tab ne propose que des ennemis en vue. Une cible qui passe derrière le décor reste la cible **une seconde** (sous-lot 11.9 : un loup qui passe derrière un tronc ne fait plus changer de cible), puis elle est remplacée par le premier ennemi en vue, ou lâchée s'il n'y en a aucun (la garde ne se tourne alors vers personne). Une cible morte est remplacée aussitôt.
- Les ennemis attendent ; ils s'engagent quand on s'approche (ou qu'on les frappe), puis approchent, encerclent, gardent leurs distances (l'archer) ou chargent (le sanglier).
- **Les attaques annoncées sont dessinées au sol** : contour orange de la zone, remplissage rouge qui grandit jusqu'à l'impact. Sortir de la zone avant l'impact l'esquive ; un coup dirigé annoncé est un cercle sous sa cible.
- **Caméra** (façon World of Warcraft depuis l'essai réaliste 9) : elle tourne autour du personnage ; la souris l'oriente et l'incline, la molette la rapproche (jusqu'à l'épaule) ou l'éloigne (24 m) ; elle ne tourne jamais toute seule ; **C** la remet derrière le personnage ; distance, inclinaison et réglages sont gardés d'une partie à l'autre. Caméra basse (derrière le personnage), reculer (S, ou le stick vers le bas) fait marcher le Bastion **à reculons** en regardant devant lui (sous-lot 11.9) ; caméra haute, il se tourne vers sa marche. Un mur, un arbre ou le toit qui cache le Bastion s'abaisse ou s'efface le temps qu'il passe.

Garde et parade sont nécessaires ; quand tous les ennemis sont morts, c'est la victoire ; si le Bastion tombe, c'est la défaite. Retour arrière pour recommencer, N pour les autres séances (meute à vaincre, entraînement, S1 à S5 : sans décor, le déplacement y reste visuel).

Les touches sont lues **par leur position** sur le clavier (Unity 6) : le tableau donne les lettres d'un clavier **AZERTY**. En QWERTY, Z Q S D deviennent W A S D, A / E deviennent Q / E, et M reste M.

| Touche | Action |
|---|---|
| Z Q S D ou flèches | se déplacer (simulé par le moteur dans les Vallons, visuel dans les séances sans décor) |
| clic droit (ou Maj) maintenu | garde : un coup est bloqué (endurance) |
| Espace | parade parfaite, juste avant l'impact |
| 1 à 6 | compétences des places actives (sous-lot V1.8 ; les touches 7 et 8 ne servent pas encore : aucune règle n'ouvre la 7e ni la 8e place) |
| R | ultime (100 de Résonance) |
| Tab | ennemi suivant comme cible |
| C | remettre la caméra derrière le personnage |
| A / E | tourner la caméra (en douceur, tant qu'on tient) |
| souris (sans clic) | **caméra à la souris libre** (choix de Damien du 26 octobre 2026, comme ESO) : gauche-droite tourne la vue, haut-bas l'incline ; curseur caché hors des écrans et des menus. Réglage de la pause : **clic gauche maintenu** à la place, comme World of Warcraft (le curseur reste alors visible) |
| Alt maintenu | rend le curseur (pour cliquer) ; **Échap** le rend aussi (pour arrêter le jeu dans l'éditeur), un clic dans le jeu le reprend |
| molette | rapprocher ou éloigner la caméra (1,6 à 24 m ; 8 m au plus dans une maison) ; bouton du milieu maintenu (curseur rendu) : tourner librement |
| T | écran des talents (combat en pause) ; T ou Échap pour le fermer |
| N | scénario suivant (Vallons, meute à vaincre, entraînement, S1 à S5), puis retour à l'aventure |
| F1 à F5 | build : Rempart, Contrecoup, Gardien, hybride, niveau 10 |
| Retour arrière | recommencer la séance |
| Échap | pause et **réglages** (souris libre ou clic maintenu, haut-bas inversé, sensibilité de la souris) |
| H | masquer ou afficher l'aide |
| F8 | afficher ou cacher les commandes au doigt (essai au PC ; voir la section 7) |
| M | jeu en réseau à deux (voir la section 6) |

À l'écran : barres de PV, d'endurance, de Résonance et de Charges en bas ; les compétences avec leur recharge ; au-dessus de chaque ennemi, sa barre de PV (« PV infinis » pour un ennemi d'entraînement) et une **barre de télégraphie** qui se remplit avant son coup ; un ennemi mort s'assombrit, n'attaque plus, et la cible passe au suivant (rouge vif : coup **imparable**, à encaisser sans garde ni parade) ; la fiche de la cible en haut à droite ; les textes de combat (dégâts, « Bloqué », « Parade parfaite ! »).

### Ce que tu vérifies dans les Vallons (sous-lot 11.6)

Les quatre vérifications de H14, à noter pour le rapport du 11.9 :

1. **Même combat dans les deux vues** : jouer en vue 1, puis en vue 2 ; la caméra ne change ni les portées, ni les collisions, ni les règles.
2. **Obstacles et passages** : passer le pont et le passage étroit, longer le moulin, entrer sous le toit ; se faire encercler par les loups près d'un arbre ou d'un mur (règle de contact A en place : le Bastion ne doit jamais rester coincé).
3. **Commande et stabilité** : le personnage répond tout de suite, s'arrête net, ne tremble pas contre un mur ; la caméra ne saute pas.
4. **Lisibilité et performances** : les annonces au sol se lisent dans les deux vues, un ennemi caché le reste vraiment, l'image reste fluide.

Note aussi ce qui gêne (vitesse, caméra, taille des zones) : ce sont des réglages.

## 4 bis. L'aventure dans les Vallons d'Aube (sous-lot 12.8)

Toute la zone en formes simples : le village, le moulin, la rivière, le pré des loups, les ruines, la carrière et la petite zone du Seuil ; les créatures réapparaissent, le Gardien du Seuil attend au cœur des pierres dressées. Les **PNJ** sont des capsules dorées (Odile au moulin, Maëlle à la forge du village, Gaspard au camp de la carrière), les **herbes** des boules vertes, les **filons** des cubes gris (cachés le temps de repousser), les **points sûrs** des disques bleus. Les noms s'affichent quand on s'approche ; une indication en bas dit ce qui est possible ici (« F : parler à Odile », « F : récolter… », « Entrée : faire halte »).

La partie est **sauvegardée toute seule** (quelques secondes après chaque changement, à chaque halte, en quittant le jeu ou en le passant en arrière-plan sur téléphone) ; on la retrouve au lancement suivant. Pour repartir de zéro, supprimer le dossier `sauvegardes` du dossier de l'application (Unity : `Application.persistentDataPath`).

| Touche | Action |
|---|---|
| F | parler au PNJ à portée (3 m) — à un marchand : ouvrir sa boutique (V1.1) —, sinon récolter le nœud à portée |
| 1 à 9 (ou clic) | choisir une réponse du dialogue (parmi celles affichées) ; Échap ou le bouton Fermer (au doigt) le ferme |
| I | personnage : les 18 places d'équipement (V1.2), le sac avec ses filtres et son rangement, la comparaison au survol, les métiers (porter, retirer, échanger) |
| J | journal de quête et découvertes : onglets **Principales** et **Secondaires**, bouton **Suivre** (la quête suivie est sous la petite carte et son objectif sur la carte), boutons des **récompenses au choix** (V1.6) |
| K | atelier : recettes, ce qu'il manque, fabriquer (à la forge de Maëlle, à l'ouest du village, juste au nord de la place : enclume grise, « K : forger » s'affiche quand on y est) |
| P | boire un objet de soin emporté (le plus petit d'abord) |
| L | carte en grand (noms des lieux, PNJ, points sûrs, objectif) ; L, Échap ou Fermer pour revenir. En petit, elle reste en haut à droite (12.9d) |
| B | écran des compétences (sous-lot V1.5) : la barre de ta prochaine halte, les compétences apprises et à venir ; glisser une compétence sur une place, hors combat seulement (voir plus bas). K reste l'atelier |
| G | écran **Troupe** (V3.23.22) : qui suit le héros, places prises, « Suivre » / « Attendre » ; au téléphone, l'onglet « Troupe » du livre |
| Z (sur un clavier AZERTY, la touche marquée W ; touches lues par leur position) | onglet **Chronique** du livre (V3.24.9) : la chronique du Bourg, lisible partout, sans aller au panneau de la place ; au téléphone, l'onglet « Chronique » du livre |
| Entrée | faire halte près d'un point sûr (aucun ennemi proche) : sauvegarde, PV pleins ; après une défaite : reprendre au dernier point sûr |
| F6 | sauvegarder maintenant |
| N | quitter l'aventure (sauvegardée) pour l'entraînement |

Les touches de combat sont celles de l'entraînement (garde, parade, compétences, Tab, caméra). La cible se choisit parmi les ennemis en vue à 20 m au plus, du plus proche au plus loin. Le monde **s'arrête** pendant un dialogue, un écran ouvert ou la pause (jeu en solo). Au doigt, un écran ou un dialogue ouvert masque les boutons tactiles du jeu : seuls ses propres boutons (dont Fermer) répondent.

**Niveau et équipement** gagnés ou changés en route prennent effet à la **halte** suivante (le combat en cours garde le build d'entrée). **Compétences gagnées** (12.9b, barre de V1.8) : Provocation au niveau 3 (touche 3), Barrière d'acier au niveau 5 (touche 4, sur toi), Onde de rupture (touche 5, la 5e place s'ouvre avec elle) et l'ultime Bastion absolu (R, place ouverte dès le niveau 1) au niveau 10 ; Contrecoup (niveau 7) va dans la réserve. Le message du niveau annonce la compétence, la halte l'équipe et dit sa touche. Une ancienne sauvegarde garde sa barre : une compétence déjà connue avant V1.8 n'est pas placée d'office (elle reste dans la réserve). La **porte du moulin**, une fois ferrée par Maëlle, se franchit aussi après une halte. Une **défaite** ne fait rien perdre : Entrée reprend au dernier point sûr approché, PV pleins.

**Compétences** (sous-lot V1.5, décision de Damien : « partout hors combat ») : B, ou l'onglet **Compétences** du panneau (au doigt : **Sac**, puis l'onglet). À gauche, la barre telle qu'elle sera à ta prochaine halte : les places actives en éclats (touches 1 à 6), l'ultime (R), les passives en nœuds ; une place fermée dit le niveau qui l'ouvre (sous-lot V1.8 : 4 actives et l'ultime dès le niveau 1, 5e au niveau 10, 6e au niveau 20 ; passives aux niveaux 1, 5, 20 et 30). À droite, les compétences apprises (leur touche, ou « Réserve ») et celles à apprendre plus haut. **Glisse** une compétence sur une place (souris ou doigt), ou **touche-la puis touche la place** ; deux compétences de la barre s'échangent ainsi (un glissé qui revient sur sa place ne fait rien). La fiche du bas dit ce que fait la compétence (coût, recharge, portée, effet) ; une compétence à apprendre se survole ou se touche aussi. Refusé (motif sous la barre) tant qu'un ennemi est à moins de 12 m ou qu'un ennemi engagé te vise, même de loin, pendant une conversation ou si tu es tombé ; une place fermée ou une compétence pas encore apprise aussi ; à la souris, le **clic droit** sur une place la vide (réponse de Damien du 30 octobre 2026 : une place peut rester vide ; la halte ne la remplit plus). Une action qui ne change rien ne dit rien. Ce qui est gardé prend effet à la **halte** suivante (le combat en cours garde sa barre). Depuis V1.8, **Provocation** (niveau 3) prend la 3e place d'elle-même ; **Contrecoup** (niveau 7) arrive dans la **réserve** (barre pleine) : à toi de le placer, par exemple dans la 6e place au niveau 20. Si la boutique ferme pendant qu'elle est ouverte (la nuit qui tombe), le cœur rend ses offres non achetables (motif `Closed`) : leur bouton « Acheter » se grise. Une seule passive est apprise pour 2 places à partir du niveau 5 : la 2e affiche « Rien à placer pour l'instant ».

Au doigt : **Agir** (F) et **Potion** au-dessus de la garde, **Sac**, **Journal** et **Atelier** en haut, **Halte** à la place de « Rejouer ». Au doigt, seul le bouton **Garde** lève la garde (12.9c : marcher en touchant Agir ne la lève plus).

**Carte** (12.9d, demande de Damien du 25 octobre 2026) : la petite carte des Vallons, nord en haut, est en haut à droite ; la fiche de la cible passe à sa gauche et, au doigt, la rangée Menu, Aide… descend sous elle. Elle montre le décor (rivière en bleu), toi (point jaune), l'**objectif de l'étape en cours** (étoile orange : le lieu à atteindre, le PNJ à qui parler, la créature à vaincre), les PNJ (blanc), les points sûrs (vert), la forge (gris), les filons et herbes (petits points) et les ennemis **en vue** seulement (rouge, violet pour le chef). Toucher la carte, ou L, l'ouvre en grand avec les noms ; le monde s'arrête pendant ce temps, comme pour les autres écrans.

Ce que tu vérifies pour l'écran des compétences (V1.5) : B l'ouvre et le ferme ; glisser une compétence sur une autre place les échange (souris, puis au doigt sur le Note8) ; toucher une compétence puis une place fait pareil (un seul échange, un seul message ; un doigt qui glisse et se lève sur la même place ne fait rien, le choix reste) ; une place fermée affiche son niveau et refuse ; près d'un loup, le refus « Pas en plein combat » s'affiche ; après une halte, les touches 1 à 6 lancent les compétences dans le nouvel ordre ; quitter et relancer le jeu garde l'ordre choisi.

Ce que tu vérifies (essai du 12.9) : la mission d'Odile de bout en bout (traces, ferrure forgée, pré des loups, manifestation, rôdeur, Gardien, retour) ; la récolte et la fabrication ; l'inventaire et l'équipement ; une défaite et la reprise ; quitter puis relancer le jeu (la partie revient) ; la lisibilité des écrans sur PC et sur le Note8.

**Monnaie, marchands et voyage rapide** (sous-lot V1.1 ; règles : [MONDE.md](MONDE.md#monnaie-marchands-et-voyage-rapide-sous-lot-v11)) :

- **Bourse** : dans l'écran du personnage (I), à droite du titre du sac : « Bourse · 3 or 45 argent 12 cuivre ». Les quêtes et la vente en donnent ; le bruit des pièces sonne à chaque gain, achat ou rachat.
- **Marchands du bourg** (capsules dorées tant qu'ils n'ont pas de personnage Mixamo : dossiers `Mixamo/Armurier`, `Mixamo/Herboriste`, `Mixamo/Epiciere`) : Garin l'armurier au sud de la place, Sauge l'herboriste près de l'étal du sud, Bertille l'épicière près de l'étal du nord. « F : commercer avec… » s'affiche à 3 m ; **F** ouvre la boutique (le monde s'arrête, comme pour les autres écrans ; Échap ou I, J, K, L la ferment). Boutique fermée à cette heure : le message le dit et le dialogue du marchand s'ouvre à la place.
- **La boutique** : à gauche, ce qui est en vente aujourd'hui (prix, bouton **Acheter**, grisé quand l'or manque ou que le sac est plein ; le prix passe au rouge sans assez d'or) ; à droite, ton **sac** : **clic** vend un objet, **clic droit** toute la pile (au doigt : un toucher, un objet) ; la fiche au survol dit le prix de revente, « Ne se vend pas » pour un objet de quête ; un objet porté ou une potion emportée au combat ne se vendent pas (le message dit pourquoi) ; sur une pile de potions dont une partie est emportée, seule la part libre se vend. Plus de neuf offres : des boutons **<** et **>** autour de « 1 / 2 » changent de page. En dessous, **Rachat** : ce que tu as vendu depuis le lancement du jeu, au même prix (clic : racheter). En bas, la bourse et **Parler** (le dialogue du marchand). Chaque achat, vente ou refus s'écrit dans les messages.
- **Voyage rapide** : la carte (L) a une colonne **Voyage rapide** à gauche : un bouton par point sûr découvert (« Tu es ici » là où tu es). Un point sûr se découvre en passant à 5 m (« Point sûr découvert : … ») ; celui où tu commences l'est déjà. Hors combat seulement (aucun ennemi à 12 m, aucun ennemi qui te vise) : sinon les boutons sont grisés et la raison s'affiche sous eux. Le point où tu es reste grisé (« Tu es ici » : fais une halte). Plus de sept points sûrs : boutons **<** et **>** sous la liste. Le voyage sauvegarde, fait un fondu au noir et t'amène au point sûr, PV pleins, comme une halte. Gratuit.

Ce que tu vérifies (V1.1) : la bourse dans l'écran du personnage ; la boutique de chaque marchand (acheter une potion chez Sauge, vendre une peau de loup chez Bertille, la racheter) ; un achat refusé sans assez d'or ; le stock de Garin qui change d'un jour du monde à l'autre (2 h de jeu à l'époque, 3 h depuis le 30 octobre 2026) ; la découverte de la place du bourg, puis le voyage rapide vers la place du village depuis la carte, et le refus près d'un loup ; quitter et relancer le jeu (bourse et points sûrs gardés, rachats oubliés).

### Équipement complet (sous-lot V1.2)

Règles : [MONDE.md](MONDE.md#équipement-complet-sous-lot-v12). Aucune touche nouvelle : tout se fait dans l'écran du personnage (**I**, ou **Sac** au doigt).

- **Les 18 places** autour du sceau du Bastion : à gauche la tête, les épaules, la cape, le torse, les brassards et les mains ; à droite la ceinture, les jambes, les pieds, le cou et les deux anneaux ; sur le sceau l'arme, le bouclier, les deux reliques, l'**Éclat du Seuil** au centre et l'**outil de métier** en bas. Chaque case dit sa place et l'objet porté (couleur de sa rareté).
- **Porter** : clic sur un objet du sac (un anneau va au premier doigt libre). **Retirer** : clic sur l'objet porté ; le bouclier du Bastion et l'Éclat ne se retirent pas (« Cette place reste toujours occupée… ») : on en porte un autre à la place. **Échanger** les deux anneaux ou les deux reliques : clic droit sur l'un. En plein combat, tout est refusé (« En plein combat : change ton équipement hors combat. »). L'effet vient à ta prochaine halte.
- **Comparaison** : au survol d'un objet, la fiche montre son niveau requis, l'arbre auquel il convient et ce qu'il remplacerait, puis chaque valeur « porté → nouveau » avec l'écart **en vert** (mieux) ou **en rouge** (moins bien) ; pour un bouclier : part bloquée en garde, endurance par blocage, fenêtre de parade. Elle marche aussi dans la boutique de Garin.
- **Sac** : sous le sac, les filtres **Tout**, **Équipement**, **À ma portée** (ce que ton niveau permet), **Soins**, **Matériaux**, et le bouton **Ranger** (par sorte, puis par rareté, puis par niveau, à chaque clic).
- **Sur le Bastion** se voient l'arme, le bouclier et la cape (V3.15.3 : d'abord les modèles du [kit du héros](#kit-du-héros--cape-armes-et-boucliers-v3153-11-décembre-2026) ; ce qui suit est le repli). Avec le paladin de Mixamo, son épée et son bouclier (dans le modèle) prennent la teinte de la rareté ; une masse, une hache ou un marteau cache l'épée et prend une **forme simple** dans la main droite ; la **cape** est une **forme simple** dans le dos (aucun modèle de cape dans les packs déposés, aucun achat sans l'accord de Damien). Sans modèle, arme et bouclier sont aussi des formes simples. Les pièces d'armure ne se voient pas : elles attendront des modèles en morceaux.

Sous-lot V1.3 (effets d'équipement, [MONDE.md](MONDE.md#effets-déquipement-ensembles-et-propriétés-tirées-sous-lot-v13)) : la **fiche** d'un objet du sac ou porté compte ses **propriétés tirées** dans les écarts, puis montre ses détails : chaque propriété (« Vigueur : +24 pv maximaux »), son **effet** (en vert s'il s'ajoute à ce que tu portes, en rouge pour l'effet de l'objet remplacé, perdu), son **ensemble** (« Ensemble « Garde de la tour » : 3 → 4/6 pièces ») et chaque palier (vert s'il s'ouvre, rouge s'il se ferme, atténué tant qu'il ne vaut pas). Vendre un objet aux propriétés tirées vend celui-là, et le racheter le rend avec ses propriétés.

Ce que tu vérifies (V1.3) : survoler la Lame du Seuil ou l'Amulette de l'aube (effet en vert), une pièce de la Tenue du veneur (pièces portées sur le total), un objet tombé d'une créature (une propriété tirée) ; porter l'amulette, faire halte, réussir une parade parfaite (une Charge de plus) ; relire les textes des effets et des ensembles.

Sous-lot V1.4 (forge, qualité, usure, [MONDE.md](MONDE.md#forge-qualité-usure-sous-lot-v14)) : dans l'**atelier** (K), le bouton Fabriquer d'une recette de forge à qualité ouvre le **petit jeu de forge** : un curseur va et vient sur une barre, la cible dorée au milieu ; trois frappes (**Espace**, clic sur la barre, ou bouton **Frapper**, au doigt aussi) ; les notes et les chances (chef-d'œuvre, supérieure, rater) s'affichent ; à la troisième frappe, le cœur forge la pièce et le message dit sa qualité. Une recette au-dessus de ton niveau dit son risque de rater sur sa carte. La **fiche** d'un objet montre sa qualité (« Chef-d'œuvre, signé Bastion ») et sa solidité quand elle est entamée ; un objet porté usé à zéro a un bord rouge. Bouton **Réparer · prix** en bas de l'atelier quand tu es à la forge, et dans la boutique de l'armurier.

Ce que tu vérifies (V1.4) : récolter du minerai, forger une ferrure puis une épée de garde (le petit jeu, sa qualité) ; tenter le casque de fer à un niveau de forge trop bas (risque affiché, échec possible avec la moitié des matériaux rendue) ; combattre jusqu'à voir la solidité baisser dans la fiche, puis réparer à la forge et chez l'armurier.

Ce que tu vérifies (V1.2) : une nouvelle partie commence avec l'Éclat, l'épée et l'écu portés ; une ancienne partie reçoit l'Éclat (« Équipement mis à jour ») ; acheter la targe chez Garin, comparer (part bloquée en rouge, endurance et parade en vert), la porter, faire halte, puis essayer une parade un peu tôt ; le bouclier ne se retire pas, mais s'échange ; deux anneaux et leur échange au clic droit ; les filtres et Ranger ; la cape visible dans le dos (forme simple), et à quel point la teinte de l'épée et du bouclier du paladin se voit.

## 5. Talents

Touche **T** : le combat se met en pause et l'écran des talents s'ouvre, avec les trois arbres du Bastion (Rempart, Contrecoup, Gardien).

- **+** et **−** ajoutent ou retirent un point. Un bouton grisé signale un point refusé ; un clic dessus affiche la raison (plus de point, prérequis, seuil de 18 points du talent majeur ★, un seul majeur par build, talent dont un autre dépend).
- **Partir de** : charge un build de référence (Rempart, Contrecoup, Gardien, hybride, niveau 10) ; **Tout retirer** repart de zéro.
- **Jouer ce build** relance la séance avec le build composé (« Personnalisé ») ; il reste actif en changeant de scénario (N). F1 à F5 reviennent à un build de référence.

Le niveau et les compétences équipées sont ceux du build de départ ; le build composé n'est pas encore sauvegardé (il disparaît à l'arrêt du jeu).

## 6. Jouer à deux en réseau (lot 10)

Touche **M** : le menu du réseau s'ouvre. On y tape son nom, puis on choisit une façon de jouer. La partie est une **coopération** : deux Bastions contre deux loups et un hurleur. Depuis le sous-lot 11.1, la meute peut mourir (scénario `coop/meute_a_vaincre`, 90 s) : quand elle est vaincue, c'est la victoire des deux joueurs. Le serveur mène le combat ; si un joueur perd la connexion, le combat continue, son personnage baisse la garde, et le jeu revient tout seul dans la partie s'il retrouve le réseau dans les 30 s.

**a. Essayer seul, avec un équipier robot** (le plus simple pour un premier essai) :

1. Play, puis **M** → **Héberger avec un équipier robot**.
2. La salle d'attente montre les deux places ; le robot est déjà prêt. Clic sur **Je suis prêt** : le combat commence.
3. Le robot joue simplement (garde quand un coup arrive, parade, compétences, Barrière d'acier sur toi). **G** choisit l'allié visé par tes soutiens (cercle vert).

**b. À deux PC sur le même réseau (box, Wi-Fi)** :

1. PC qui héberge : Play → **M** → **Héberger la partie**. Windows peut demander d'autoriser Unity sur le réseau : accepter pour les **réseaux privés**. La salle d'attente affiche l'adresse à donner (par exemple `192.168.1.20`).
2. Autre PC (même projet ouvert dans Unity, même branche) : Play → **M** → taper cette adresse → **Rejoindre**.
3. Chacun clique sur **Je suis prêt**.

**c. Sur un seul PC, deux fenêtres** : Unity n'ouvre pas deux fois le même projet ; on construit donc le jeu une fois.

1. **File → Build Profiles → Windows → Build**, et choisir le dossier **`unity/Build`** (il est ignoré par GitHub Desktop). Le jeu construit emporte ses propres données (celles du dépôt au moment de la construction) et ne lit plus celles du dépôt : après un *Pull*, reconstruire avant de jouer à deux.
2. Dans l'éditeur : Play → **M** → **Héberger la partie**.
3. Lancer le jeu construit (`unity/Build/…exe`) → **M** → adresse `127.0.0.1` → **Rejoindre**.

**d. Avec le serveur dédié** (outil .NET, pour les curieux) : `dotnet run --project src/EdS.Server -- --local --robot` dans un terminal ouvert dans le dépôt, puis dans Unity **M** → adresse `127.0.0.1` → **Rejoindre**.

**e. Les Vallons à deux, arrivée en plein combat (sous-lot 11.7)** : le menu propose aussi **Héberger les Vallons à deux** et **Héberger les Vallons, robot qui arrive après 10 s de combat**. Dans les Vallons, on marche (ZQSD) et le serveur résout tout : déplacements, cible, attaques annoncées. Le combat commence dès que les joueurs présents sont prêts ; l'autre joueur (ou le robot, 10 s après le début) entre **pendant** l'affrontement, à sa place ou juste à côté si elle est prise. Ce que tu vérifies :

1. **Seul avec le robot** : Play → **M** → **Héberger les Vallons, robot qui arrive après 10 s de combat** → **Je suis prêt**. Le bandeau sous le chrono compte les secondes avant le robot ; il apparaît en vert près de la place de départ, et le combat continue sans saccade.
2. **Ta marche** : ton personnage part dès que tu appuies et s'arrête dès que tu lâches, même avec du ping (sa place est prédite, puis corrigée en douceur si le serveur en décide autrement). Il ne traverse ni le décor ni les ennemis.
3. **À deux PC** (comme en **b**, mais avec **Héberger les Vallons à deux**) : l'un commence seul, l'autre rejoint quand il veut ; chacun voit l'autre marcher, les mêmes ennemis aux mêmes places, et un loup tué meurt chez les deux en même temps.
4. **Coupure** : couper le Wi-Fi d'un PC quelques secondes : au retour, la partie reprend à l'état courant (pas de longue attente).

Dans la salle d'attente : **F1 à F5** changent de build de référence, **T** ouvre les talents (« Jouer ce build » envoie le build composé au serveur, qui le vérifie). En combat, le temps aller-retour (ping) s'affiche sous le chrono, avec l'avance de la télégraphie : en réseau, la barre orange au-dessus d'un assaillant se remplit en avance du ping (sous-lot 10.6), il suffit donc de parer « à vue », comme en solo ; en réseau local, l'avance ne dépasse pas quelques millisecondes. Pas de pause en réseau. **Quitter la partie** ramène au menu ; **Revenir au jeu solo** reprend l'entraînement ; ouvert depuis l'aventure (M), il la laisse continuer telle quelle.

## 7. Jouer sur téléphone (sous-lot 11.8)

Premier essai tactile : la scène des Vallons au doigt, d'abord dans le **simulateur d'appareils** de l'éditeur, puis sur le **Galaxy Note8** (Android). L'iPhone 13 demande un Mac avec Xcode : pas pour cet essai.

**Les commandes au doigt** (téléphone tenu à l'horizontale ; disposition de l'**interface V2.1** depuis le 14 novembre 2026, voir plus bas) :

| Où | Geste | Action |
|---|---|---|
| moitié gauche | poser le pouce et le pousser | marcher (le stick apparaît là où le pouce se pose ; au repos, son cercle est dessiné en bas à gauche) |
| en bas à droite | toucher **Parade** (le plus gros bouton) | parade parfaite |
| sous la parade | maintenir **Garde** | garde |
| rangée du bas | **1** à **6** | compétences (icône et recharge dessinées dans la case) |
| au-dessus | **Ultime**, **Potion**, **Cible**, **Agir** (ou **Allié** en réseau) | ultime, boire, ennemi suivant, parler ou récolter |
| en haut à droite, à gauche de la carte | **Pause**, **Vue**… puis **Plus** | la rangée utile ; **Plus** ouvre un tiroir avec ce qui n'y tient pas (Sac, Journal, Talents, Atelier, Halte ou Rejouer, Scène, Aide, Menu) |
| la petite carte | toucher | l'agrandir |
| moitié droite, hors des boutons | glisser un doigt | tourner la vue (gauche-droite) et l'incliner (haut-bas) |
| moitié droite | écarter ou rapprocher deux doigts | rapprocher ou éloigner la caméra |

**a. Dans l'éditeur, sans téléphone** : **Window → General → Device Simulator**. Dans l'onglet *Simulator* qui s'ouvre, choisir un téléphone (un Samsung Galaxy si la liste en propose un, sinon un téléphone Android récent), le tourner à l'horizontale (bouton de rotation), puis **Play** : la souris fait le doigt (un seul doigt : le pincement ne s'essaie que sur le vrai téléphone). Vérifier que les boutons ne cachent ni les barres ni la fiche de la cible. Au PC sans simulateur, **F8** affiche aussi les commandes (la souris fait un doigt).

**b. Installer sur le Note8** (une seule fois pour les étapes 1 à 3) :

1. **Unity Hub → Installs** → roue dentée de Unity 6.3 → **Add modules** → cocher **Android Build Support** avec **OpenJDK** et **Android SDK & NDK Tools** (environ 5 Go).
2. **Sur le Note8** : *Paramètres → À propos du téléphone → Informations sur le logiciel* → toucher **7 fois** *Numéro de version* (« Mode développeur activé ») ; puis *Paramètres → Options de développement* → activer **Débogage USB**. Brancher le téléphone au PC en USB et accepter « Autoriser le débogage USB » sur le téléphone.
3. **Dans Unity** : **File → Build Profiles → Android → Switch Platform** (long la première fois). Puis **Player Settings** (dans la même fenêtre) → *Other Settings* : **Scripting Backend : IL2CPP**, **Target Architectures : ARM64** coché, **Minimum API Level** : d'abord relever la version d'Android du Note8 (*Paramètres → À propos du téléphone → Informations sur le logiciel → Version d'Android* ; elle n'est pas connue d'avance, L11-D11), puis choisir une API minimale qui ne la dépasse pas : la valeur proposée par Unity si elle est au plus celle du téléphone, sinon celle du téléphone (Android 8.0 : *API level 26* ; 8.1 : *27* ; 9 : *28*). Une API minimale au-dessus de la version du téléphone donne un jeu impossible à installer. Note la version relevée dans la fiche d'essai. Si l'écran reste noir au premier essai : décocher *Auto Graphics API* et mettre **OpenGLES3** en premier.
4. **Build Profiles → Android** : *Run Device* → choisir le **Note8** (bouton *Refresh* s'il n'apparaît pas) → **Build And Run** → dossier **`unity/Build/Android`** (ignoré par GitHub Desktop), nom `eclats.apk`. Unity construit le jeu (plusieurs minutes la première fois), l'installe et le lance. Depuis le sous-lot 11.9, Unity ne demande plus d'enregistrer de scène : à l'ouverture du projet, la scène de démarrage **`Assets/EdS/Scenes/Jeu.unity`** est créée et inscrite en tête de la liste de construction (une construction a besoin d'une scène, même vide ; le jeu se construit lui-même au lancement ; ce fichier est ignoré par GitHub Desktop ; menu **Éclats du Seuil → Créer la scène de démarrage** pour la refaire). L'ancienne scène `Assets/Essai.unity`, si tu l'as gardée, peut rester ou être supprimée.
5. Au premier lancement : « Préparation des données du jeu… » (les données et scénarios du dépôt, emportés dans le jeu, sont recopiés sur le téléphone), puis les Vallons. Après une nouvelle construction dont les données ont changé, la copie est refaite à neuf au lancement suivant.

**c. Ce que tu vérifies sur le téléphone** (rapport au 11.9) :

1. **Installation et démarrage** : le jeu s'installe, démarre, garde l'écran allumé, tourne avec le téléphone (deux sens à l'horizontale).
2. **Marche au pouce** : départ, arrêt, changement de direction ; la marche suit bien la caméra.
3. **Boutons** : assez grands, bien placés pour les pouces ; garde maintenue et parade au bon moment.
4. **Gestes de la caméra** : pincer pour rapprocher ou éloigner, glisser pour tourner et incliner ; rien ne tourne tout seul.
5. **Lisibilité et fluidité** : annonces au sol, barres, textes lisibles ; image fluide (ombres et anticrénelage coupés sur téléphone).
6. **En réseau** (si tu veux) : PC qui héberge les Vallons (section 6), téléphone sur le même Wi-Fi → **Menu** → adresse du PC → **Rejoindre**.

## 7 bis. Essai de style (packs gratuits)

Décision de Damien du 25 octobre 2026 : un petit essai de style après le 12.9, avant le lot 13, pour voir les Vallons avec de vrais modèles, tout en gratuit (licence CC0 : utilisables même dans un jeu vendu). Sans pack, le jeu garde ses formes simples : rien n'est obligatoire.

1. **Télécharger** : [Lowpoly Animated Knight](https://quaternius.itch.io/lowpoly-animated-knight) (le héros), [Animated Animals Low Poly](https://opengameart.org/content/animated-animales-low-poly) (le loup), [Lowpoly Animated Farm Animal Pack](https://opengameart.org/content/lowpoly-animated-farm-animal-pack) (le cochon, en attendant un sanglier), [Stylized Nature MegaKit](https://quaternius.itch.io/stylized-nature-megakit) (arbres, rochers, plantes ; version gratuite), et les sons [Impact Sounds](https://kenney.nl/assets/impact-sounds) et [RPG Audio](https://kenney.nl/assets/rpg-audio) de Kenney.
2. **Déposer** : dézipper chaque pack dans `unity/Assets/Style/` (un sous-dossier par pack, noms libres). Garder les dossiers **FBX** (et **Textures** s'il y en a) et les sons (`.ogg`) ; supprimer les dossiers **Blend** (Unity demanderait Blender), OBJ et glTF ne servent pas. Ce dossier n'est pas suivi par git : il ne part pas sur GitHub.
3. **Préparer** : dans Unity, menu **Éclats du Seuil → Préparer l'essai de style**. Il trouve les modèles et les sons par leur nom, règle l'import des modèles animés et écrit le catalogue `Assets/Style/Resources/StyleCatalog` ; une fenêtre dit ce qu'il a trouvé (héros, loup, sanglier, nombre d'arbres, de rochers, de plantes et de sons).
4. **Jouer** : Play. Le Bastion est un chevalier, les loups et les sangliers ont leur modèle, les arbres, les blocs de la carrière et les pierres du Seuil deviennent des arbres et des rochers, des plantes poussent sur le sol ; coups, blocages, parades, morts et potions ont un son. L'archer, le rôdeur, le Gardien et les PNJ gardent leur forme simple pour cet essai.
5. **Un modèle de travers** : dans `Assets/Style/Resources/StyleCatalog` (inspecteur), *Hero Yaw*, *Wolf Yaw* et *Boar Yaw* tournent le héros, le loup ou le sanglier (90, 180 ou −90) ; on peut aussi y glisser un autre modèle à la main.
6. **Sur le téléphone** : Build And Run comme d'habitude (section 7) ; les packs partent dans le jeu construit.

Limites des packs gratuits : le loup n'a que l'attente et la marche (il marche aussi quand il court), le cochon que l'attente (il glisse) ; sans animation de mort, ils se couchent sur le flanc. Le chevalier n'a pas d'épée en main ni de bouclier (le disque bleu de la garde reste). Les feuillages peuvent paraître pleins (matériaux importés sans transparence) : à régler si le style est gardé.

Ce que tu regardes : si le style low poly te plaît sur PC et sur le Note8, si on voit mieux qui est qui, si les animations suivent (attente, marche, course, attaque quand tu lances une compétence, mort), si les sons aident, et si l'image reste fluide sur le téléphone. Les modèles ne changent rien au combat : les emprises et les obstacles du moteur restent les mêmes ; les plantes n'arrêtent rien.

### Essai réaliste (26 octobre 2026)

Avis de Damien sur le premier essai : « bof j'aime pas trop je voulais quelque chose de vraiment réaliste ». Direction choisie : « un mélange de réaliste et de stylisé coloré », « lumineux, réaliste mais pas trop », « le plus réaliste possible ». Le même outil sert, avec des fichiers réalistes rangés par Claude dans `unity/Assets/Style` (toujours non suivi par git) :

- `Mixamo/` : le paladin avec épée et bouclier (*Paladin W/Prop J Nordstrom*, avec sa peau) et cinq animations sans peau, « FBX for Unity », 30 images par seconde : attente, marche et course sur place, coup d'épée (*Downward Slash*), mort (*Falling Back Death*). Mixamo est gratuit avec un compte Adobe ; ses personnages et animations s'emploient dans un jeu.
- `PolyHaven/` (licence CC0, textures en 1k) : le ciel (`Sky/`, *kloofendal 48d partly cloudy puresky*), les sols (`Ground/` : herbe, terre, roche, avec leur relief), des plantes (herbes, fougère, mousse, arbustes, ortie, ficaire, pissenlit), des rochers (dont des lots de plusieurs rochers) et du bois mort (souches, tronc couché).
- Les arbres restent ceux du MegaKit : Poly Haven n'en a pas d'assez légers pour un jeu (70 à 700 Mo par arbre).

1. **Préparer** : menu **Éclats du Seuil → Préparer l'essai de style** (relancer après chaque ajout de fichiers). En plus du catalogue, il règle les cartes de relief, crée les matériaux des modèles Poly Haven (avec la transparence des feuilles et de l'herbe), renomme les animations Mixamo d'après leur fichier, crée le ciel et le matériau du terrain dans `Assets/Style/Generated`, et active les effets d'image d'URP s'ils étaient coupés. La fenêtre de fin dit ce qu'il a trouvé (héros et nombre d'animations à part, sols, ciel, bois mort).
2. **Jouer** : Play. Le sol devient un terrain peint (herbe, terre sous les arbres et par taches, roche autour des blocs, des pierres et des murs) qui déborde de l'aire, une forêt (et du bois mort) pousse autour, le ciel, le soleil, l'ambiance, la brume et les couleurs de l'image changent, le Bastion est le paladin, animé.
3. **Régler pendant le jeu** : dans `Assets/Style/Resources/StyleCatalog` (inspecteur), partie *Lumière et couleurs* : couleur, force, hauteur et direction du soleil, couleurs d'ambiance, brume (début, fin, couleur), luminosité, contraste, couleurs plus vives, halo, bords assombris. Les changements se voient tout de suite dans l'éditeur (Play en cours) et sont gardés. Pour revenir aux réglages de l'essai : clic droit sur le titre du catalogue dans l'inspecteur → *Remettre la lumière et les couleurs par défaut* (le menu de préparation le fait aussi, une fois, quand Claude change ces réglages). Les textures de sol se changent aussi à la main (glisser une autre texture du dossier `Ground`). Le nombre d'arbres autour, de plantes, la largeur de la forêt et la taille des textures du sol comptent au prochain combat.

Premier essai (26 octobre 2026, vidéo de Damien) et corrections : le paladin était tout blanc (textures restées dans le fichier Mixamo : elles sont maintenant sorties dans `Mixamo/Textures` et posées sur son matériau) ; image trop claire et jaune (soleil, ambiance et exposition baissés, contraste relevé : réglages version 2) ; rangées de pissenlits et arbustes alignés (Poly Haven livre chaque modèle en lot de variantes avec leurs niveaux de détail : une seule variante est gardée, d'après les noms des pièces) ; arbres du MegaKit coupés à tort (la règle des lots ne vise plus que les fichiers Poly Haven).

**Demandes de Damien du 26 octobre 2026 au soir** (« les loups et les buissons sont tout blancs aussi, les PNJ, les bâtiments et la rivière sont à faire aussi, j'aimerais aussi qu'on puisse bouger la caméra avec la souris ») :

- **Personnages** : un dossier par personnage dans `Mixamo/` (nom du dossier = celui du PNJ ou de l'ennemi, sans accent) : `Odile` (*Peasant Girl*), `Maelle` (*Maria J J Ong*), `Gaspard` (*Knight D Pelegrini*), `Archer` (*Erika Archer* avec arc), `Rodeur` (*Nightshade J Friedrich*), `Gardien` (*Warrok W Kurniawan*, les deux formes du Gardien). Dans chaque dossier, le fichier avec la peau et les animations, nommées d'après leur mouvement (« Archer Idle », « Archer Walk », « Archer Death »). Les PNJ respirent sur place ; l'archer, le rôdeur et le Gardien marchent, courent et meurent. Hauteur et rotation de chacun se règlent dans le catalogue (*Characters*).
- **Bâtiments** (`PolyHaven/Surfaces`, CC0) : murs en pierre (*rustic stone wall*), moulin en crépi (*plastered stone wall*) avec un toit de tuiles (*clay roof tiles*) et des ailes en planches (*weathered brown planks*), piliers et pont en planches, toit des piliers en tuiles, murets du bord en pavés (*cobblestone floor*) ; textures à l'échelle du monde (taille d'une répétition réglable dans *Surfaces*).
- **Rivière** : eau faite par le code (couleur réglable, surface lisse qui reflète, petites vagues qui glissent).
- **Loups et sangliers** : leurs packs n'ont pas de texture ; ils prennent une couleur (*Wolf Color*, *Boar Color*). **Buissons blancs** : il manquait des textures du MegaKit (ajoutées depuis le zip de Damien) ; le menu réimporte les modèles dont un matériau est resté sans texture.
- **Caméra à la souris libre** (choix de Damien : « comme ESO ») : voir le tableau des commandes ci-dessus.

**Demandes de Damien du 27 octobre 2026** (« la forge est à faire, les minerais et l'herbe de l'Aube aussi, le pont, les bâtiments, l'eau ne sont pas du tout réalistes, Odile est tournée du mauvais côté, les espèces de buissons tout rouges je ne sais pas si c'est normal, le mur à côté de l'archer ne me plaît pas, peut-être mettre quelque chose d'autre ») et ses choix :

- **Eau** : vraie eau, shader `EdS/Eau` du jeu (`Assets/EdS/Game/Eau.shader`) : transparente, elle reflète le ciel du catalogue d'autant plus qu'on la regarde de biais, porte deux couches de vagues qui avancent et renvoie l'éclat du soleil. Le lit de la rivière est creusé dans le terrain (1 m, berges en pente douce, terre mouillée sur les bords), la surface est 30 cm sous le sol où l'on marche, et la rivière coule aussi sous le pont. Ses réglages (couleurs, taille et force des vagues, opacité, reflet) se changent dans `Assets/Style/Generated/Eau` ; la couleur de base reste *Water Color* du catalogue. Rien ne change au combat : la rivière arrête toujours la marche, pas la vue.
- **Pont** : un tronçon du ponton en bois de Poly Haven (*modular wooden pier*), tablier au ras du sol, pieux dans le lit.
- **Mur près de l'archer** (choix de Damien : « rondins faits par moi ») : les murs et la porte du moulin deviennent une palissade de rondins taillés en pointe (deux rangs décalés, hauteurs variées), écorce de Poly Haven (*bark brown 02*). Les haies, jusque-là des blocs de pierre, deviennent des haies d'arbustes de Poly Haven. Emprises du moteur inchangées.
- **Forge de Maëlle** : enclume de fer sur son billot (faite par le code), marteau couché dessus (*cross pein hammer*), foyer de pierre (*stone fire pit*) avec des braises et une lueur qui vacille, tonneau (*barrel 03*) et caisse (*wooden crate 02*).
- **Herbe de l'Aube** : une pervenche de Poly Haven (*periwinkle plant*), plus grande que nature. **Filons de fer** : un rocher réaliste veiné d'éclats de minerai rouille.
- **PNJ** : au repos, chacun regarde le point sûr le plus proche (d'où l'on arrive) ; il se tourne vers toi quand tu passes à moins de 8 m.
- **Buissons rouges** : c'était un buisson d'automne du MegaKit, mêlé aux plantes de Poly Haven ; seules les plantes réalistes restent quand il y en a.
- **Herbe trop jaune** : l'herbe du sol prend une teinte plus verte (*Grass Tint* du catalogue, blanc pour la couleur d'origine).
- **Moulin** (choix de Damien : le moulin blanc A de Sketchfab, *Windmill* de Tim0, licence CC-BY : l'auteur est cité dans les [crédits](CREDITS.md)) : déposé dans `Sketchfab/Windmill` (fichier *Windmill anim+LOD*, ses textures et la transparence des toiles). Il est livré avec sa version simplifiée posée à côté : seul le moulin détaillé est gardé. Sa tour prend la largeur de l'emprise du moulin, ses ailes tournent. S'il regarde de travers, sa rotation se règle dans le catalogue (*Props* → *Mill* → *Yaw*, par exemple 90, 180 ou −90) ; sans lui, l'ancien moulin reste.
- Correctif : une deuxième préparation ne remplace plus les matières des personnages de Mixamo par une seule texture.

Objets téléchargés par Claude chez Damien (Poly Haven, CC0, 1k) : `PolyHaven/barrel_03`, `cross_pein_hammer`, `modular_wooden_pier`, `periwinkle_plant`, `stone_fire_pit`, `wooden_crate_02`, et `PolyHaven/Surfaces/bark_brown_02` ; de Sketchfab (compte de Damien, CC BY) : `Sketchfab/Windmill`. Le fort en pierre (*modular fort 01*, 44,7 Mo), téléchargé par erreur (Claude le croyait en bois), est resté dans le zip de `Téléchargements` et n'est pas déposé dans le projet.

Limites de l'essai 3 (en partie levées par l'essai 4 ci-dessous) : les arbres restent dessinés (MegaKit) ; les loups et les sangliers restent ceux des packs low poly (choix de Damien : les animaux plus tard) ; sur le téléphone, la forêt est réduite au tiers, les plantes à la moitié, les arbustes des haies espacés, le relief du terrain plus grossier et le halo coupé, mais l'essai réaliste n'est pas encore réglé pour le Note8 (à faire si le style est gardé) ; hors du lit de la rivière, le terrain est plat comme le sol du moteur ; l'eau n'a pas d'écume ni de reflets des objets (seulement du ciel).

### Essai réaliste 4 (27 octobre 2026)

Demande de Damien : « je veux vraiment le plus réaliste possible dès maintenant, on ne pourrait pas faire 2 packs de textures différents, 1 pour le PC et 1 pour le téléphone ? », puis « je veux vraiment le max du réalisme ! ». Téléchargement accepté (« Oui, tout », environ 391 Mo), rangé par Claude dans `unity/Assets/Style` (toujours non suivi par git) :

- `PolyHaven2k/` (CC0, en 2k au lieu de 1k) : les sols (`Ground/`, 12 textures), les matières des bâtiments et l'écorce (`Surfaces/`, 12 textures), et les 26 modèles déjà employés (plantes, rochers, bois mort, objets de la forge, ponton, pervenche, arbustes des haies).
- `PolyHaven2k/Sky/` : le même ciel en 8k (75 Mo). **À déposer par Damien** (trop gros pour le transfert de Claude, limité à 30 Mo par fichier) : dans `Téléchargements`, clic droit sur `polyhaven-ciel-8k.zip` → *Extraire tout…* → destination `D:\eclats-du-seuil\unity\Assets\Style`. Sans lui, le ciel 1k reste.
- `Sketchfab/Arbres/` (CC BY, de *evolveduk*, cité dans les [crédits](CREDITS.md)) : quatre vrais arbres, chêne (`Oak`), pin (`Pine`), épicéa (`Spruce`) et bouleau (`Birch`), avec leurs textures d'écorce et de feuillage (couleur, relief, transparence).

Les anciens fichiers 1k peuvent rester : quand un fichier de Poly Haven est là en plusieurs résolutions, seule la plus haute compte.

1. **Préparer** : menu **Éclats du Seuil → Préparer l'essai de style**. La première fois, Unity réimporte toutes les textures (plusieurs minutes). La fenêtre de fin dit en plus si l'herbe en brins et le rendu du téléphone sont prêts, et combien de pièces de chaque arbre ont été habillées (« Arbre oak.fbx : 2 pièces habillées »).
2. **Jouer** : Play.

Ce qui change :

- **Arbres** : les quatre arbres de Sketchfab remplacent ceux du MegaKit (forêt et arbres de l'aire). Chaque arbre est préparé une fois dans `Assets/Style/Generated` (« oak (arbre) ») : écorce et feuillage reçoivent chacun leur matériau, les feuilles sont découpées et ne se dégarnissent pas au loin. Hauteur réglable dans le catalogue (*Tree Height*, 11 m ; les arbres de l'aire en font les quatre cinquièmes) ; emprises du moteur inchangées.
- **Vent** : arbres, arbustes, plantes et herbe de l'Aube bougent au vent (shader `EdS/Feuillage` du jeu : balancement qui croît avec la hauteur, feuilles qui frémissent, lumière du soleil qui traverse les feuilles à contre-jour), les arbres moins que les herbes. Les ombres bougent avec eux.
- **Herbe en brins** : de vraies touffes d'herbe (11 brins courbés, couleur du pied à la pointe, quelques brins secs) poussent sur le sol en herbe, environ 4 par m² (*Grass Density*), hors des obstacles, de la terre et de la rivière, dessinées jusqu'à 45 m de la caméra (*Grass Distance*). Couleurs et vent se règlent dans `Assets/Style/Generated/Herbe`. Shader `EdS/Herbe` du jeu.
- **Reflets** : la rivière reflète maintenant les berges, les arbres, la palissade et le moulin (une sonde de reflets prise une fois au début du combat), plus le ciel.
- **Rendu de l'ordinateur** : ombres fines sur 90 m en quatre cascades (carte 4096), ombres douces, bords lissés (MSAA ×4), occlusion ambiante de l'écran (les creux et les pieds des objets s'assombrissent), lumières des feux par pixel. Le menu règle le rendu URP du projet.
- **Deux packs de textures, un seul dépôt** (réponse à la demande de Damien) : chaque texture est gardée une fois, en pleine taille pour le PC (2k, le ciel 8k) ; Unity la réduit lui-même pour Android à la construction (1k, le ciel 2k), sans second téléchargement. Le téléphone a aussi son rendu plus léger (`Assets/Style/Generated/EdS_URP_Telephone` : ombres sur 35 m, deux cascades, sans ombres douces ni occlusion), choisi par le jeu au lancement sur Android ; l'herbe y est cinq fois moins dense, en touffes de 6 brins, et dessinée à moitié moins loin.

Ce que tu regardes : si les arbres et l'herbe font vrai de près comme de loin, si le vent est naturel (ni trop, ni trop peu : *Wind* dans les matériaux de `Generated`), si l'eau reflète bien ses berges, et si l'image reste fluide sur ton PC.

Limites : la sonde de reflets est prise une fois (un personnage qui bouge n'apparaît pas dans l'eau) ; l'herbe en brins ne pousse que sur l'aire du combat (le terrain qui déborde garde sa texture d'herbe) et ne projette pas d'ombre ; les arbres de Sketchfab sont des fichiers anciens (FBX 6.1 de Tree It) : si Unity n'arrivait pas à les lire, les arbres du MegaKit resteraient (la fenêtre de fin dit combien de pièces de chaque arbre ont été habillées) ; le rendu du téléphone n'est pas encore essayé sur le Note8.

### Essai réaliste 5 (27 octobre 2026)

Avis de Damien sur l'essai 4 (vidéo du 27 octobre 2026 au matin) : « c'est déjà beaucoup mieux dans le global », puis : « il faudrait texturer le bâtiment », « l'herbe pourrait être encore mieux », « le gros bloc en brique, je ne sais pas trop à quoi il sert », « le pont, on pourrait l'améliorer », « le mur de feuilles derrière les loups, je ne suis pas fan », « je voudrais qu'on améliore complètement l'esthétisme de l'interface ». Ses choix : muret de pierres sèches, pont cintré fait par Claude, interface façon Diablo 4 (des icônes au lieu de texte), police et icônes gratuites.

Rien à télécharger de plus : la police et les icônes viennent avec la branche (`unity/Assets/EdS/Interface`). Préparer comme d'habitude (menu **Éclats du Seuil → Préparer l'essai de style**), puis Play.

Ce qui change :

- **Abri à piliers** (près de la forge) : une vraie charpente faite par le code : poteaux de bois équarri sur des socles de pierre, sablières, entraits, aisseliers, poinçons, faîtage et chevrons, toit à deux pans couvert de tuiles posées en rangées parallèles au faîtage, avec une faîtière ronde et des débords tout autour. Le toit s'efface quand tu passes dessous.
- **« Gros bloc en brique »** : c'était le *front de taille* de la carrière (la paroi d'où l'on tire les blocs). Il devient une paroi de gros rochers du catalogue, un second rang plus petit au pied et quelques blocs tombés, tous dans son emprise.
- **Mur de feuilles** → **muret de pierres sèches** (ton choix) : assises de pierres irrégulières en quinconce, plus large en bas qu'en haut, pierres traversantes aux deux bouts, couronnement de pierres posées de chant ; pierre brute du sol (roche moussue de Poly Haven). Il s'abaisse comme un mur quand il te cache.
- **Pont** → **pont cintré en bois** fait par le code (ton choix) : planches posées une à une (largeurs et jeux variés), trois longerons qui suivent le cintre, poteaux et deux lisses de rondins de chaque côté, culées de pierres sur les rives. Le tablier monte de 35 cm au milieu, et les personnages montent avec lui (affichage seulement : le combat ne change pas).
- **Herbe** : brins plus fins et plus nombreux (16 par touffe, 8 sur téléphone), plaques d'herbe plus haute et plus rase, plaques plus sèches, coins fleuris (blanc, jaune, violet, bleu), léger reflet du soleil, pied moins sombre ; au loin, l'herbe s'abaisse en douceur au lieu d'apparaître d'un coup. Les nouvelles couleurs de `Assets/Style/Generated/Herbe` sont posées une fois par le menu ; tes réglages faits ensuite sont gardés.
- **Interface façon Diablo 4** (ton choix) :
  - globe de **vie** à gauche et d'**endurance** à droite (le liquide monte et descend), valeur au milieu ;
  - **compétences en icônes** entre les deux : touche dans le coin (1 à 6, R pour l'ultime ; sous-lot V1.8 : six éclats, trois de chaque côté du sceau, l'ultime au bout à droite, chaque éclat à sa place fixe), recharge en arc avec le temps restant, coût d'endurance en bas (rouge s'il en manque), ultime qui luit quand elle est prête ;
  - **Résonance** en barre fine et **Charges** en losanges au-dessus des compétences ; **garde** en icône de bouclier au-dessus du globe de vie (argent quand tu gardes, or pendant la parade) ;
  - cadres d'or sur les panneaux (aide, cible, carte, écrans de l'aventure, du réseau et des talents), boutons et champs assortis, police **Cinzel** pour les titres, les noms et les chiffres ;
  - sur téléphone, le tout est plus petit et plus serré quand les commandes tactiles sont affichées.

Ce que tu regardes : l'abri et ses tuiles, le muret, le pont (traverse-le), la paroi de la carrière, l'herbe de près et de loin, et l'interface pendant un combat (recharges, globes, garde).

Limites : les icônes ne couvrent que les compétences du Bastion (une icône d'épée pour les autres) ; la raison d'une compétence indisponible n'est plus écrite sous la case (la case s'assombrit, et le coût passe au rouge s'il manque d'endurance) ; l'interface n'est pas encore essayée sur le Note8 ; la sonde de reflets de l'eau est prise une fois.

### Essai réaliste 6 (27 octobre 2026)

Interface « Fragments du Seuil », étape 1.

Avis de Damien sur l'essai 5 (vidéo du 27 octobre 2026, 21 h 20) : « Le bouclier se modélise comme ça quand je l'active c'est à corriger », « je voudrais que la mini Map soit améliorée là ça fait vraiment schéma », « l'interface est mieux mais c'est pas ce que je préfère pareil pour l'inventaire, l'aide tout ces petits détails », puis (22 h 45) « Les attaques aussi des ennemis sont à changer c'est à dire la charge rouge du sanglier ou les rond des autres personnages ». Après plusieurs séries de maquettes (« quelque chose de plus futuriste », « qui fait vraiment plus jeux vidéo », « je veux vraiment qu'on crée quelque chose de nouveau »), il a choisi une identité créée pour le jeu, **« Fragments du Seuil »** (l'interface faite des éclats du Seuil, couleurs de l'aube : or, rose, turquoise), retouchée en vidéo (« Le mur de briques, l'animation de la parade avec le mur bleu j'aime pas faut le supprimer, le reste est bien »).

L'essai 6 se fait en trois étapes : **1. l'interface en jeu** (cette branche), 2. les écrans (Personnage, Journal, Atelier, dialogues) et l'arbre des Éclats ouvrable dans l'aventure, 3. les finitions animées.

**Préparer.** Rien à télécharger : polices, dessins et icônes viennent avec la branche. À la première ouverture, Unity ajoute le paquet *Unity UI* (uGUI) et l'éditeur importe tout seul les ressources de **TextMeshPro** (dossier `Assets/TextMesh Pro`, non suivi par git ; menu **Éclats du Seuil → Préparer l'interface (TextMeshPro)** pour le refaire). Sans elles, le jeu marche quand même, avec un texte moins net. Puis **Préparer l'essai de style** comme d'habitude, et Play.

Ce qui change :

- **Plus de disque sur le bouclier** : le chevalier garde son vrai bouclier. Quand tu gardes, l'interface affiche « Garde levée » (turquoise), « Parade » (or) ou « Garde brisée » (rouge). Si tu ajoutes à son dossier l'animation Mixamo **« Sword And Shield Block »** (à l'essai 7, Claude a déposé « Sword And Shield Block Idle », la garde tenue en boucle), il lève aussi son bouclier quand il garde à l'arrêt (sans elle, il reste au repos). Le disque reste seulement pour le corps simple, sans modèle.
- **L'interface en jeu refaite en uGUI** (texte TextMeshPro, net à toute taille) :
  - en bas, le **sceau fendu** du Bastion : la vie à gauche (rouge), l'endurance à droite (ambre), en liquide qui ondule. La **Résonance** brille dans la fissure du milieu, et les **Charges** sont des éclats en arc au-dessus ;
  - les **compétences en éclats** flottants autour du sceau : icônes peintes, recharge en cercle avec le temps, coût d'endurance (rouge s'il en manque), touche dessous. Un éclair passe quand tu lances, une lueur quand elle revient ;
  - en haut au milieu, la **cible** dans une barre fendue aux ailes dorées : son vrai nom (« Sanglier », plus « SANGLIER_V2 »), la part de vie perdue qui reste claire un instant, et l'**annonce du prochain coup** (« Charge · 2,5 s », « imparable » en rouge) ;
  - au-dessus des combattants : **nom et barre de vie**, et la barre du coup qui arrive ;
  - en haut à droite, la **carte peinte** de la zone (forêt, rivière, pont, toits, moulin, rochers), centrée sur toi, nord en haut. Ta flèche tourne avec toi ; elle montre les ennemis en vue, les PNJ, les points sûrs, l'atelier, les récoltes et l'objectif (ramené au bord s'il est loin). Dessous : le lieu, la zone et l'heure, puis la **quête en cours** et son avancée. **L** ouvre toujours la grande carte, maintenant peinte elle aussi ;
  - l'**aide** (H) en dalle brisée, une touche par ligne (T : talents, dans l'aventure) ;
  - les messages, la pause, l'indication d'action (« F : parler à… ») et l'annonce de défaite au milieu de l'écran ;
  - effets : reflets qui passent, braises qui montent du sceau, éclats de lumière.
- **Annonces des attaques au sol refaites** (la « charge rouge du sanglier », les ronds) :
  - une forme translucide au bord lumineux, avec un front qui avance jusqu'au bout au moment du coup ;
  - des chevrons qui filent vers l'avant pour une charge ou un cône, des ondes pour un cercle ;
  - couleur ambre qui rougit à l'approche, rouge vif et pulsé si l'attaque est imparable ;
  - les anneaux sous la cible (or) et l'allié visé (turquoise) prennent le même style.

Ce que tu regardes :
- le sceau pendant un combat : vie, endurance, Résonance, Charges ;
- les recharges des éclats ;
- la cible et son annonce ;
- les annonces au sol du sanglier et des loups ;
- la carte en marchant (la flèche tourne, les repères bougent) ;
- la garde : plus de disque.

**Étape 2 : l'arbre des Éclats dans l'aventure.** **T** ouvre l'arbre des talents dans l'aventure. Avant, il ne s'ouvrait qu'à l'entraînement.
- Une constellation par arbre : la graine de lumière en bas, les talents en éclats hexagonaux avec leurs icônes peintes et leurs rangs en losanges, la chaîne qui monte vers le **talent majeur**, entouré de l'anneau des points placés dans l'arbre.
- **Clic** : un point. **Clic droit** : un point de moins. Au doigt, les boutons + et − de la fiche du talent ; la fiche dit aussi ce que fait le talent et ce qu'il exige.
- **Valider les points** les garde : ils prennent effet à ta prochaine halte, comme l'équipement. **Annuler** (ou T, Échap) ferme sans rien garder.
- Pas en plein combat : éloigne-toi d'abord des ennemis (12 m).
- Sur téléphone, le bouton **Talents** est dans la rangée du haut.

**Étape 2 : les écrans de l'aventure.** Ils sont refaits dans le même style, en un grand panneau à onglets : **Personnage**, **Arbre des Éclats**, **Journal**, **Atelier**, **Carte**. Un clic sur l'onglet change d'écran.
- **Personnage** (I) :
  - l'équipement porté autour du sceau du Bastion : arme, bouclier, torse, cou ;
  - le statut : attributs, PV, endurance, points d'Éclat à placer ;
  - le **sac** en cases avec icônes : la fiche d'un objet s'ouvre au survol, avec ses bonus et son niveau requis. Clic : le porter. Clic sur un objet porté : le retirer ;
  - la barre d'expérience et les métiers.
- **Journal** (J) : les quêtes avec leur étape et leur avancée, et les découvertes. Sous-lot V1.6 : deux onglets (principales, secondaires, au clic ou au doigt), « Suivre » sur chaque quête en cours, et un bouton par objet quand une quête attend le choix de sa récompense ; aucune touche de plus que J.
- **Atelier** (K) : les recettes en cartes, avec ce qu'il faut, ce qu'on obtient, pourquoi ce n'est pas possible ici, et le bouton **Fabriquer**.
- **Carte** (L) : la carte peinte en grand, avec les noms des lieux, des PNJ et des points sûrs, l'objectif et les ennemis en vue.
- **Dialogue** : en bas de l'écran, réponses en boutons. Les touches 1 à 9 marchent toujours.

**Étape 3 : finitions animées.**
- Un **niveau gagné** s'annonce en grand : titre doré, rayons de lumière qui tournent, « Effet à ta prochaine halte ».
- Quand ta **vie passe sous 30 %**, les bords de l'écran rougissent et battent, de plus en plus vite.
- La barre de la **cible blanchit** un instant à chaque coup qu'elle prend.
- Le panneau des écrans et l'arbre des Éclats apparaissent **en fondu**.

Limites des étapes 1 à 3 :
- les menus du réseau et l'écran des talents de l'entraînement gardent l'ancienne interface ;
- la mise en page n'a pas encore été essayée sur le Note8 ;
- la flèche du joueur ne tourne pas encore sur la grande carte.

### Essai réaliste 7 (28 octobre 2026)

Avis de Damien sur l'essai 6 (photo du 28 octobre 2026, 1 h 41) : « Tout est bon les icônes sont juste trop gros faut tous les rétrécir, c'est quoi les petits trucs juste au dessus de la barre de vie ? Si c'est juste de l'esthétique tu peux les enlever. » Puis, pour la même correction : « Fait moi tout ça aussi » : sons d'interface libres, effets en particules, animations Mixamo (garde, coups variés), packs gratuits.

**Préparer.** Claude a déposé les fichiers dans ton projet (dossier `Assets/Style`, non suivi par git) :
- `Mixamo` : la garde « Sword And Shield Block Idle » et 7 gestes du chevalier (coup haut, coup de garde, coup de pied, frappe puissante, sort, coup reçu, coup sur la garde) ;
- `Mixamo/Archer`, `Rodeur`, `Gardien` : l'attaque et le coup reçu de chacun, plus le bond et le rugissement du Gardien ;
- `Music` : les musiques du village, de l'exploration, du combat et du Gardien ;
- `Ambience` : les nappes des oiseaux, du vent et de la rivière ;
- `Sounds/Combat`, `Sounds/Creatures`, `Sounds/Loot` : l'épée qui fend l'air, les sorts, les grognements, le rugissement, les pièces.

Les sons de l'interface et les textures des particules viennent avec la branche. Menu **Éclats du Seuil → Préparer l'essai de style**, puis Play. La fenêtre de fin compte maintenant les bruitages variés, les musiques (sur 4) et les ambiances (sur 3).

Ce qui change :
- **Compétences plus petites** : les éclats sont réduits d'un quart et rapprochés du sceau ; la touche, le coût et la recharge restent lisibles.
- **Les petits losanges au-dessus du sceau** sont tes **Charges de Rempart** (0 à 5) : tu en gagnes une à chaque parade parfaite, et Contrecoup les dépense. Ils n'apparaissent plus quand tu n'en as aucune. Ceux que tu détiens brillent en or, avec un halo ; les places libres restent pâles.
- **Sons de l'interface** (Kenney, CC0) : clic et survol des boutons, ouverture et fermeture du livre et de l'arbre, onglets, compétence prête, Charge gagnée, éclat placé ou retiré, validation, erreur, fanfare du niveau et des quêtes.
- **Effets en particules en 3D** (textures CC0 de Kenney, shader « EdS/Particule ») :
  - coup reçu : étincelles et éclair, plus forts quand le coup fait mal ;
  - coup gardé : étincelles turquoise ;
  - parade parfaite : éclair d'or, emblème des Éclats, onde au sol ;
  - garde brisée : éclats rouges et fumée ;
  - compétence : arc de lumière devant l'épée, ou cercle tournant au sol pour un sort ;
  - niveau gagné : colonne de lumière et étoiles ;
  - potion : éclats verts ; mort : poussière ; Charge gagnée : éclat d'or ;
  - coup critique : éclair et onde d'or sur ta cible ; onde du Gardien : onde et poussière à ses pieds.
- **La caméra tremble** quand tu prends un coup, gardes, pares ou que ta garde casse, et quand le Gardien rugit ou meurt. Le tremblement suit la force du coup (quelques centimètres pour un coup gardé, une vingtaine pour un gros coup) et se calme en moins d'une seconde.
- **Gestes variés** : chaque compétence du Bastion a son geste :
  - Frappe du rempart : coup haut ;
  - Heurt de bouclier : coup de garde ;
  - Contrecoup : frappe puissante ;
  - Onde de rupture : taille vers le sol ;
  - Provocation, Barrière d'acier, Bastion absolu : sort.

  Le chevalier accuse les coups, ou les encaisse sur son bouclier quand il garde.
- **Les adversaires attaquent vraiment** : jusqu'ici, ils ne jouaient jamais leur attaque.
  - Une attaque annoncée au sol (charge du sanglier, pluie de flèches, ondes) fait jouer leur geste un peu avant l'impact.
  - Une attaque immédiate (morsure du loup, flèche, éclat, griffe du Gardien) fait jouer le sien un peu avant le coup, si sa cible est à portée.
  - Avec un cri : grognement du loup ou du sanglier ; le Gardien rugit pour son onde et bondit pour sa ruée.
  - L'archer, le rôdeur et le Gardien accusent aussi les coups.
- **Musique et ambiance** : la musique suit le lieu et le combat (village, exploration, combat, Gardien), en fondu. Une musique quittée reprend où elle en était ; il faut rester quatre secondes dans un lieu pour que sa musique arrive (pas de va-et-vient au bord du village). Les oiseaux et le vent tournent en boucle, et la rivière s'entend en s'approchant de son lit. Tout baisse pendant la pause. Les volumes se règlent dans le catalogue (`MusicVolume`, `AmbienceVolume`).

Ce que tu regardes :
- les éclats plus petits ;
- les Charges après une parade parfaite (Espace au bon moment) ;
- les effets pendant un combat ;
- les gestes des compétences 1 à 6 et R (la touche 5 n'est plus l'ultime depuis V1.8 ; 7 et 8 ne font rien pour l'instant) ;
- le loup ou le Gardien qui attaque ;
- la musique quand tu sors du village, puis quand tu combats ;
- la rivière près du pont.

Limites :
- rien n'a encore été essayé dans Unity ni sur le Note8 ;
- les animaux des packs (loup, sanglier) gardent leurs propres animations ;
- la musique du village couvre tout le lieu « Village » ;
- l'agrandissement de la zone de jeu se fait dans la PR suivante.

### Vallons agrandis (28 octobre 2026)

Demande de Damien : « est-ce que tu peux aussi agrandir la map et l'améliorer ? je parle vraiment d'un grand agrandissement, on pourrait mettre des batiments, des routes ou pleins d'autres choses », puis « pas besoin de m'envoyer un plan fais le et on verra après ».

**Préparer.** Rien à télécharger : tout est fait par le code avec les textures déjà dans `Assets/Style` (crépi, pierre, planches, tuiles, pavés, terre). Menu **Éclats du Seuil → Préparer l'essai de style**, puis Play.

Ce qui change :
- **La zone fait 240 × 170 m** (84 × 58 avant). Le village, le moulin, la carrière et le Seuil n'ont pas bougé.
- **Bourg d'Aube**, à l'ouest :
  - huit maisons à colombages (soubassement de pierre, fenêtres à volets, porte côté rue avec ses marches, cheminée) ;
  - une auberge à deux étages avec son enseigne, une chapelle de pierre au clocher d'ardoises ;
  - une place pavée avec son puits et deux étals à auvent rayé.
- **Champs du sud** : grange, ferme, champs de blé (mûr ou vert) et labours. Une maison de plus au hameau de la carrière.
- **Autres lieux** :
  - le **lac des Aubes**, où se jette la rivière ;
  - le **hameau de la carrière** ;
  - la **tour de guet** crénelée, au nord ;
  - le **camp des rôdeurs** (palissades, tentes), au nord-est ;
  - de **grands bois**, dont la forêt des Loups.
- **Routes** : chemins de terre battue et place pavée relient tous les lieux. On y marche comme ailleurs.
- **Dix-sept créatures de plus** (loups, sangliers, archers, rôdeurs), et cinq nœuds de récolte de plus.
- **Trois haltes de plus** : place du bourg, ferme des champs, hameau de la carrière.
- La **carte (L)** et la petite carte montrent tout : toits, routes, pavés, champs, bois, tentes.
- La musique du village joue aussi dans le bourg et le hameau ; la rivière s'entend sur toute sa longueur et au bord du lac.
- Une halte ne reconstruit plus le décor ni ne repeint la carte : elle est plus rapide.
- Sur téléphone : moins d'arbres dans les bois, de plantes et de blé, et le blé se dessine moins loin.

Ce que tu regardes :
- le chemin du village vers le bourg (grand-rue, à l'ouest du pont) ;
- les maisons de près et la place pavée ;
- les champs et la grange au sud du bourg ;
- le lac au sud ;
- la tour et le camp au nord-est ;
- la carte (L) ;
- si le jeu reste fluide (surtout sur le Note8).

Limites :
- rien n'a encore été essayé dans Unity ni sur le Note8 ;
- les bâtiments sont faits par le code, sans modèle 3D : on peut les remplacer par des modèles de l'Asset Store si tu en veux ;
- le bourg n'a pas encore d'habitants (pas de PNJ nouveaux) ;
- on n'entre pas dans les bâtiments : ce sont des obstacles pleins.

### Essai réaliste 8 (28 octobre 2026)

Demande de Damien : « je veux que tu ajoutes les points 1 à 5 » (vrais bâtiments en 3D, villageois, eau, rochers et terrain des exemples de Unity, effets de combat, textures d'ambientCG), « on focus sur le PC pour l'instant ».

**Déjà déposé par Claude dans `Assets/Style`** (non suivi par git) :
- `Sketchfab/Batiments/<Genre>/<Modèle>/` : dix-sept bâtiments de Sketchfab, préparés dans Blender (porte vers +z, base au sol, textures 2k) : huit maisons, l'auberge, la chapelle de Fagnolle, la grange, le puits, trois étals, la tour de Fougères, la tente ;
- `Mixamo/Paysan`, `Mixamo/Garde`, `Mixamo/Sentinelle` : trois villageois et leurs animations (attente, parler, regarder autour, cueillir, marcher) ;
- `AmbientCG/Ground` (terre battue des chemins, terre labourée des champs) et `AmbientCG/Surfaces` (pavés de la place).

**Importés dans Unity** le 28 octobre 2026 (Package Manager → My Assets ; ils restent à la racine de `Assets` et ne sont pas suivis par git) : Viking Village, Terrain Sample, Hit Effects FREE, Magic Effects FREE, Free Slash VFX, Realistic Furry Wolf, Particle Pack ; et l'exemple « Production Ready Shaders » de Shader Graph (Package Manager → In Project → Shader Graph → Samples). À l'import :
- toujours **Skip** quand Unity propose d'installer des dépendances (le Terrain Sample demande HDRP, Free Slash VFX une version plus ancienne d'URP) ;
- dossiers de démo décochés : `Scene Demo` (Hit Effects), `Demo scene` (Magic Effects), `Demo` et `TextMesh Pro` (Free Slash VFX), `TerrainBrushes`, `Textures/Heightmaps` et le profil de HDRP de `Settings` (Terrain Sample, 1,6 Go sinon), `HDRP` et `LRP(Built-in)` (loup), `TextMesh Pro`, `Scenes`, `Settings` (rendus de démonstration), `Shared/Environment`, `Shared/Scripts` et `TutorialInfo` (Particle Pack, qui demandait aussi le nouveau système de saisie : refusé) ;
- Viking Village : ses deux scripts de démonstration (`Scripts/ControlSwitch.cs`, `Scripts/FlyingRigidbodyFirstPersonController.cs`) demandaient le nouveau système de saisie et les Standard Assets et empêchaient Unity de compiler ; ils sont remplacés par des coquilles vides au même nom (le reste du pack ne s'en sert pas pour le jeu).

**Préparer.** Menu **Éclats du Seuil → Préparer l'essai de style** (il mesure les bâtiments, prépare leurs matériaux, range les villageois et choisit les effets), puis Play.

Ce qui change :
- **Bourg** : chaque maison, l'auberge, la chapelle, la grange, le puits, les étals, la tour et les tentes prennent un vrai modèle 3D, porte vers la route, ajusté à son emprise (un peu étiré au besoin, jamais plus d'un quart) ; une maison sur deux en miroir. Un modèle qui laisserait plus de 15 % de vide le long d'un côté de son emprise (le joueur y buterait contre un mur invisible) est tourné d'un quart de tour s'il la remplit mieux ainsi, porte de côté : c'est le cas de l'auberge. Sans modèle d'un genre, ou si le seul modèle serait trop déformé, le bâtiment fait par le code reste.
- **Villageois** (affichage seulement, ils n'arrêtent rien) : au puits un paysan qui parle à un garde, un marchand derrière chaque étal, deux gardes à la porte du moulin, une sentinelle devant l'auberge, des paysans qui cueillent dans les champs, un passant qui va et vient sur la place. Le tiers sur téléphone.
- **Sol** : les chemins en terre battue, les champs en terre labourée (sur ordinateur) ; la place en vieux pavés.
- **Combat** (sur ordinateur) : impacts, critiques, garde, parade (avec l'emblème des Éclats), taille d'épée, sorts, soin, niveau, mort et onde du Gardien prennent les effets des packs. Leur taille, leur rotation et leur durée se règlent dans le catalogue (`Assets/Style/Resources/StyleCatalog`, rubrique « Vfx »). Hit Effects FREE et Magic Effects FREE sont faits pour l'ancien rendu de Unity et sortiraient roses : la préparation passe les matériaux des effets choisis sur les shaders de particules d'URP (texture, couleur, mélange ; comme le convertisseur de Unity).
- **Rochers, plantes et buissons** (point 3) : les rochers de Viking Village, les fougères, herbes, vivaces et buissons du Book of the Dead (dans Viking Village), du Terrain Sample et des Production Ready Shaders passent devant ceux de Poly Haven, qui complètent (chaque exemple donne les siens à tour de rôle). Les menhirs, piliers et buissons secs ne sont pas pris.
- **Terrain** (point 3) : l'herbe, la terre et la roche du sol prennent les couches du Terrain Sample (`Grass_A`, `Muddy`, `Rock`) ; les chemins et les champs gardent ceux d'ambientCG. La teinte de l'herbe du catalogue (`GrassTint`) s'applique toujours : la remettre en blanc si l'herbe sort trop verte.
- **Loup réaliste** (point 6, gratuit) : « Realistic Furry Wolf » (échantillon gratuit de Rip Vertices Studio, ajouté le 28 octobre 2026 à la demande de Damien) remplace le loup stylisé : sa variante pour URP (`Assets/Wolf/URP/Wolf/Prefab/Wolf_URP.prefab`), avec son pelage et ses animations (attente, marche, course, deux morsures, coup reçu, hurlement, mort), passées en « Legacy » par la préparation. S'il regarde de travers, régler `WolfYaw` dans le catalogue. Le sanglier reste celui du pack stylisé (aucun sanglier réaliste gratuit).
- **Forge** (sur ordinateur) : flammes et fumée du « Particle Pack » de Unity (gratuit) dans le foyer ; taille réglable dans le catalogue (« Vfx », `ForgeFire` et `ForgeSmoke`).
- **Eau** (point 3, sur ordinateur) : la rivière prend l'eau de lac des Production Ready Shaders (rides, reflets, lit vu par transparence, couleur de la profondeur), réglable dans son matériau `WaterLake` ; la préparation garde pour cela l'image et la profondeur de la scène dans le rendu de l'ordinateur. Le téléphone garde l'eau « EdS/Eau ».

Ce que tu regardes :
- le bourg de près : maisons, porte côté rue, rien qui flotte ni ne s'enfonce ;
- les villageois (animations, place, aucun dans un mur) ;
- les chemins et les champs ;
- un combat : effets bien placés, à la bonne taille, aucun rose ;
- la rivière, les rochers, les fougères et les buissons, la couleur du sol ;
- si le jeu reste fluide.

Limites :
- rien n'a encore été essayé en jeu (les packs sont importés et le projet compile chez Damien) ;
- l'eau de ruisseau des Production Ready Shaders (qui coule) n'est pas prise : elle suit les coordonnées de texture du maillage, que la surface de la rivière n'a pas ; l'eau de lac ride sans courant ;
- les emprises des maisons (6 à 8 m) sont petites pour les plus belles maisons de Sketchfab (11 à 16 m) : elles servent peu ; on peut agrandir les emprises si tu veux ;
- villageois sans dialogue ni trajet libre (le passant fait l'aller-retour sur la place) ;
- effets des packs sur ordinateur seulement.

### Intérieurs (28 octobre 2026)

Demande de Damien : entrer dans les maisons « comme dans une vraie maison », par une porte qui mène à une pièce à part (« on fait la façon 1 »), avec « de beaux intérieurs bien détaillés ». Fonctionnement : [MONDE.md](MONDE.md#intérieurs).

**Déjà déposé par Claude** (non suivi par git) : `Assets/Style/PolyHaven/Interieurs/<modèle>/`, 46 meubles et objets de Poly Haven en 1k (lit, armoire, commode, tables, bancs, tabourets, chaises, étagères, coffre, caisses, tonneaux, seaux, lanternes, lustres, chandeliers, bougeoirs, vaisselle, bouteilles, jarres, paniers, pommes, oignons, bouclier, épée, marteau, hache, balai, tableau, rouet, porte, statue ; liste dans [CREDITS.md](CREDITS.md)).

**Préparer.** Menu **Éclats du Seuil → Préparer l'essai de style**, puis Play. La préparation range les objets dans le catalogue (rubrique « Furniture » de `Assets/Style/Resources/StyleCatalog`) et leur donne leurs matières (couleur, relief, métal).

Ce que tu fais :
- trois portes au bourg, signalées par un disque doré : l'**auberge**, la **chapelle** et une **maison** ; approche-toi et appuie sur **F** (« F : passer la porte ») ;
- l'écran passe au noir un instant, tu es dans la pièce, devant la porte ; la même touche te ramène au bourg, devant la maison ;
- pas de passage si un ennemi est à moins de 12 m (le message le dit).

Ce que tu regardes :
- l'**auberge** : comptoir garni et aubergiste, quatre tables avec bancs, bougies et vaisselle, cheminée qui brûle, tonneaux, caisses, étagères, escalier, armes et lanternes aux murs, deux clients ;
- la **chapelle** : bancs, autel avec chandeliers, statue, grandes fenêtres et leurs rayons de lumière, lustres, une fidèle ;
- la **maison** : lit, coffre, armoire, rouet, table garnie, cheminée, l'habitant ;
- la lumière (feu et bougies qui vacillent, pièce sombre autour), la taille et le sens des objets (rien qui flotte, rien de travers), les murs qui s'effacent quand ils te cachent.

Réglages : la rotation (`Yaw`) et la taille (`Scale`) de chaque objet dans la rubrique « Furniture » du catalogue (gardées d'une préparation à l'autre) ; la lumière des intérieurs dans `IndoorAmbient`, `IndoorExposure` et `IndoorLights`.

Limites :
- rien n'a encore été essayé en jeu ;
- une pièce n'a qu'un niveau (l'escalier est un décor), les portes ne se ferment pas à clé ;
- les gens des intérieurs ne parlent pas (l'histoire et les métiers restent dehors) ;
- un objet sans modèle (Poly Haven absent) garde une forme simple faite par le code.

### Essai réaliste 9 : interface et caméra (29 octobre 2026)

Demandes de Damien : « la case où il y a les points de vie et l'endurance est trop grande, elle cache le perso, il faut la réduire » ; « je n'aime pas les vues de caméra, il faudrait les retravailler » (« elle bouge mal ») ; style choisi : **World of Warcraft** ; souris : « sans clic comme maintenant mais on peut le changer dans les réglages ».

Ce qui change :
- **Le sceau** de la vie et de l'endurance est réduit d'environ moitié et collé au bas de l'écran ; ses chiffres sont dessinés plus gros pour rester lisibles ; les compétences et les Charges se resserrent autour.
- **La caméra** tourne autour du personnage : la souris l'oriente (gauche-droite) et l'incline (haut-bas) sans changer sa distance ; la molette la rapproche ou l'éloigne, du très près au loin ; **elle ne tourne plus jamais toute seule** (avant, elle suivait la marche du personnage) ; A / E la tournent en douceur ; **C** la remet derrière toi. Par en dessous, elle se rapproche pour ne pas passer sous le sol. Dans une maison, elle reste à 8 m au plus.
- **Réglages** dans la pause (Échap) : souris libre (sans clic, comme avant) ou clic gauche maintenu (comme World of Warcraft), haut-bas inversé, sensibilité de la souris. Ils sont gardés d'une partie à l'autre.

Ce que tu regardes : le personnage bien visible au-dessus du sceau ; la caméra qui répond tout de suite à la souris, sans à-coups ni rotation toute seule ; le zoom ; les réglages de la pause.

Limites : rien n'a encore été essayé en jeu ; la caméra ne butte pas contre les murs (les murs qui cachent le personnage s'effacent, comme avant) ; V1.10 : en fondu transparent).

### Chapitre 1 : l'ouverture et le souvenir jouable (sous-lot V1.9.8, 5 novembre 2026)

PR B du chapitre 1 enrichi ([MONDE.md](MONDE.md#chapitre-1-enrichi--louverture-le-souvenir-jouable-croc-gris-sous-lot-v196)) : la mise en scène est dans `StoryStage.cs` ; le cœur décide de tout (quêtes, scène, combats), Unity ne fait que montrer. Aucun fichier payant : formes, lumières et sons faits par le code.

- **Le réveil** (nouvelle partie) : écran noir, « Éclats du Seuil », « Chapitre 1 · Les traces sous le moulin », la première phrase du journal ; les yeux s'ouvrent (un clignement) ; le personnage est couché sur la place sous une couverture rouge, il se relève (la couverture reste dans l'herbe). Une touche (sauf Échap, qui met en pause) passe l'écran noir. Le réveil ne se joue **qu'une fois** : seulement sur une partie dont le temps du monde n'a jamais avancé (recommandation par défaut, en attendant ton choix) ; dès qu'on a joué et sauvegardé, il ne revient plus. Aucun format de sauvegarde n'a changé.
- **Le tutoriel** : une bulle à gauche pour chaque étape de « Le réveil » (étape n/6, le texte du journal, la touche du PC qui clignote) ; au doigt, le bouton de l'étape (1, Garde, Parade, Potion, Agir) a un halo d'or. « Je sais me battre » chez Odile : **« Quête passée »** s'affiche en grand.
- **Le souvenir proposé** (après la meute) : « Un souvenir remonte » ; **V** ou le bouton : revivre ; **X** ou le bouton : passer (le texte du souvenir reste à l'écran le temps d'être lu). L'Éclat lance une lueur bleue tant que le souvenir attend.
- **Dans le souvenir** : fondu blanc, « Souvenir de la Rupture — Galeran — » ; nuit bleue, brume au sol, couleurs lavées ; la musique se tait, un chœur fait par le code chante. Au fond, la **porte de lumière** (arche blanche et voile), **sept Seuillards** en robe sombre qui se balancent, la **reine Ysolde** (robe sombre, cercle d'or, petit linceul blanc), la **lune** derrière la porte. Le personnage s'appelle « Galeran » au-dessus de sa tête : lance trop haute pour lui, épaulières et plastron neufs (son épée et son écu sont cachés). Après la dernière réponse d'Ysolde : éclair blanc, la porte s'ouvre, des milliers de voix, **la lune se fend**, la musique de combat revient. **L'Écho de la Rupture** est une silhouette de lumière avec un halo et des voix qui tournent. **X** passe le souvenir à tout moment, même pendant un dialogue ; au doigt, un bouton « Passer le souvenir » en haut de l'écran. Une partie reprise dans le souvenir déjà fini (l'Écho vaincu) rentre seule au pré ; le retour attend la fin d'une pause ou d'un écran ouvert.
- **Le retour** : l'Écho vaincu, une colonne de lumière, le blanc monte, puis le pré revient en fondu blanc avec le texte du retour (« La lumière t'entre dans la paume… »).
- **Les Vallons** : Croc-Gris est un loup bien plus grand que les autres (sa seconde forme encore plus) ; quand il devient « enragé », il hurle (son fait par le code), la caméra tremble. Après lui, une **silhouette en manteau sombre** apparaît quelques secondes à la lisière nord du pré, un éclat qui brille à la main, puis disparaît dans un nuage. Au milieu du rond de champignons (près de l'endroit du souvenir), une **pierre plate gravée** de signes bleus qui pulsent. Le **collier de Croc-Gris** porté : un croc d'ivoire sur la poitrine.
- Les **répliques de nuit** des villageois et le reste des dialogues passaient déjà par l'écran du dialogue : rien à changer.

**À vérifier à l'écran, dans cet ordre** (Play dans l'éditeur ; pour une nouvelle partie, renommer d'abord la sauvegarde `sauvegardes/vallons.json` du dossier des données persistantes d'Unity, sous Windows `AppData\LocalLow\…`, pour la retrouver ensuite) :

1. Nouvelle partie : l'écran noir, le titre, la phrase, les yeux qui s'ouvrent, le personnage couché qui se relève (pas enfoncé dans le sol, pas en l'air) ; une touche passe l'écran noir. Quitter après quelques pas, relancer : pas de nouveau réveil.
2. La bulle du tutoriel à chaque étape (parler à Odile, frapper, garder, parer, boire, revenir) ; avec F8 (commandes au doigt), le halo sur le bon bouton.
3. Une seconde nouvelle partie : « Je sais me battre » chez Odile → « Quête passée » en grand, la bulle disparaît.
4. Jusqu'à la meute : la proposition du souvenir ; **X** (passer) une fois sur une copie de sauvegarde, puis **V** (revivre) sur l'autre.
5. Le souvenir : le fondu blanc, le changement d'ambiance (brume, couleurs, silence puis chœur), la porte en arche (pas d'autel ni de chandeliers), les sept Seuillards, Ysolde (pas de paysan à sa place), « Galeran » et sa lance, la lune visible au-dessus du mur du fond.
6. Pendant un dialogue avec Ysolde, X (ou le bouton au doigt) passe bien le souvenir (sur une copie de sauvegarde). Parler à Ysolde jusqu'au bout : l'éclair, la porte qui s'ouvre, la lune fendue, les voix ; puis le combat de l'Écho (silhouette lumineuse, halo).
7. La victoire : le retour au pré en blanc, le texte du retour lisible ; l'ambiance des Vallons revenue (ciel, brume, musique).
8. Croc-Gris : sa taille, son hurlement à la seconde forme ; la silhouette à la lisière après la victoire ; le collier sur la poitrine une fois porté ; la pierre gravée dans le rond de champignons.
9. Sur téléphone si possible : la bulle, le halo, les boutons du souvenir au doigt, la fluidité dans le souvenir.

Limites : rien n'a encore été vu à l'écran (seule la compilation est vérifiée, contre les bouchons de l'API Unity) ; les formes de la reine, des Seuillards, de la silhouette et de Galeran sont faites de primitives (pas de modèle) ; l'arme et l'armure de Galeran sont posées sur le modèle du joueur à des hauteurs moyennes (elles peuvent flotter ou s'enfoncer selon le modèle) ; le voile, la brume et le halo demandent le shader des particules d'URP (sans lui, ils ne sont pas dessinés) ; la lune n'est visible que si la caméra regarde vers le fond de la salle ; le chant et le hurlement sont des sons de synthèse simples ; le texte de repli d'un souvenir passé et celui du retour restent à l'écran de 7 à 18 s (aucune touche pour les fermer) ; les trois textes ajoutés (« Un souvenir remonte », « L'Éclat brûle dans ta paume. », « Déjà aguerri ? … ») sont des propositions, dans `texts/fr.json` (clés `text.ui.souvenir.prompt`, `text.ui.souvenir.call`, `text.ui.reveil.aguerri`, textes 0.11.1) ; les autres libellés de l'interface (« Revivre le souvenir (V) », « Passer (X) », « X : passer le souvenir ») restent écrits dans le code, comme les autres libellés d'Unity.

### Essai V1.10 : maisons du bourg agrandies et les 5 défauts de l'essai 10 (5 novembre 2026)

**Liste de vérification à remplir** : [ESSAI_V1.10.md](ESSAI_V1.10.md) (quoi tester, dans quel ordre, une case et une remarque par point). Avant de jouer : menu **Éclats du Seuil → Préparer et lancer l'essai** (il prépare comme « Préparer l'essai de style », qui règle le rendu et la lumière des intérieurs).

**Outils d'essai (V1.10.1)**, scripts d'éditeur `unity/Assets/EdS/Editor/EdsEssaiTools.cs` (compilés en CI par `EdS.Unity.CompileCheck`) :
- menu **Éclats du Seuil → Préparer et lancer l'essai** : enchaîne la scène de démarrage, « Préparer l'essai de style » (rapport dans la Console au lieu d'une fenêtre), l'ouverture de `Assets/EdS/Scenes/Jeu.unity` puis le mode Jeu. Relançable : jeu déjà lancé = simple message ; scène ouverte modifiée = la question habituelle de Unity (annuler arrête le lancement, la préparation reste faite) ; dossier `Assets/Style` absent = message et arrêt. « Préparer l'essai de style » reste disponible seul.
- menu **Éclats du Seuil → Sauvegarder le dossier des ressources** : zip horodaté de `Assets/Style` (packs, Poly Haven, Mixamo, Sketchfab : non suivi par git) dans `Documents/EdS-Sauvegardes/Style-AAAA-MM-JJ_HH-MM-SS.zip`, hors du projet. Message de réussite ou d'échec (avec la cause). Ne supprime ni n'écrase rien ; un zip interrompu reste en `.incomplet`, à supprimer à la main.
- Logique testée : la sauvegarde et la décision « ouvrir la scène seule ? » (scène active et nombre de scènes ouvertes) sont dans `src/EdS.Runtime/EssaiTools.cs`, testées sur de vrais fichiers temporaires (`V1101OutilsEssaiTests`) ; le script d'éditeur ne fait qu'appeler et afficher.
- Détails : la sauvegarde avance avec une barre de progression, relit le zip (ouverture et nombre d'entrées) avant de dire « Réussi », distingue un zip complet non renommé (`.incomplet` à renommer) d'un zip incomplet, et prévient si Documents est dans OneDrive (le zip partirait dans le nuage). Le lancement survit à un rechargement de domaine (drapeau `SessionState` relu au chargement, mode Jeu lancé une seule fois) ; la scène de démarrage est ouverte seule (les scènes additives sont fermées après la question d'enregistrement de Unity).
- Limites : non essayés sous Unity (compilation seulement en CI) ; le zip peut être gros (plusieurs Go) et Unity se fige pendant sa création.

- **Maisons du bourg de toutes tailles** (décision de Damien : « Je veux des maisons de toutes tailles ») : trois petites (6,5 à 7 m), deux moyennes (10 m) et trois grandes (12 à 14,5 m, dont la Maison de la Guilde), pour que les grandes maisons de Sketchfab (11 à 16 m) aient leur place ; deux mètres au moins entre deux bâtiments ; la porte de la guilde suit sa façade ([MONDE.md](MONDE.md#les-vallons-en-données-sous-lot-124)).
- **Intérieur trop sombre** — cause : URP n'éclaire chaque objet que par ses **4** lumières d'appoint les plus fortes ; une pièce en a jusqu'à 7 et son sol et chaque mur sont un seul objet : trois lumières sur sept ne les éclairaient pas ; la lumière d'ambiance des pièces était aussi très basse. Correction : 8 lumières par objet sur ordinateur (réglage du rendu, fait par la préparation), ambiance, exposition et force des lumières des pièces relevées une fois (catalogue, réglages `IndoorAmbient`, `IndoorExposure`, `IndoorLights`, toujours modifiables).
- **Caméra qui passe dans les poutres** — cause : dans une pièce, la caméra est au-dessus du plafond (8 m du personnage, 22° : 4 à 5 m de haut, poutres à 2,7 m) ; seules les poutres sur la ligne de la tête s'effaçaient, les autres traversaient l'image. Correction : une poutre s'efface en fondu dès que la caméra arrive à sa hauteur, et revient quand la caméra repasse dessous.
- **Murs qui ne passent pas en fondu** (transparence à 25 % : **retenue par Damien** à la relecture de la PR #97) — cause : un décor ne comptait que s'il était entre la caméra et la **tête** ; il s'abaissait (murs) ou disparaissait d'un coup (modèles, toits). Correction : le bas des jambes, le milieu et la tête comptent ; le décor devient **transparent** en un quart de seconde (copie transparente de ses matériaux d'URP), puis redevient plein ; un décor dont le shader ne sait pas être transparent garde l'ancienne coupe.
- **Tache blanche du feu** — cause : les braises de la cheminée brillaient à 3,5 fois le blanc (et la lueur de la forge à 3,2) : le tonemapping et le halo (bloom) les étalaient en une tache blanche ; s'y ajoutait le halo additif du Particle Pack. Correction : braises à 1,4, et les parties « halo » ou « air qui ondule » du feu du pack ne sont plus dessinées (flammes, braises et étincelles restent).
- **Fumée noire de la forge** — cause probable : la fumée du Particle Pack est une fumée **éclairée** (passée sur « Particles/Lit » d'URP) ; au-dessus du foyer, sans lumière qui la touche, elle sortait noire. Correction : une fumée faite par le jeu, non éclairée, gris clair, qui monte et s'efface (aussi sur téléphone).

Limites : rien n'a été vu à l'écran (compilation contre les bouchons de l'API Unity seulement) ; les causes de la tache blanche et de la fumée sont déduites du code (le Particle Pack n'est pas dans le dépôt) ; la transparence suppose les matériaux d'URP (« Lit ») : les feuillages et les shaders des packs gardent l'ancienne coupe ; les maisons hors du bourg (champs, hameau) ne changent pas.

### Essai V2.1 : jour et nuit qui changent le monde

**Pour voir la nuit sans l'attendre** (la journée dure 3 h, la nuit commence à 22 h du monde) : hors du mode Jeu, menu **Éclats du Seuil → Essais → Nuit → Avancer la partie à 21 h 55** (aussi : « à 4 h 55 » pour l'aube, « à minuit »). Seul le temps du monde avance ; la partie, le personnage et le reste de la sauvegarde ne changent pas. Puis lancer l'aventure. Pour régler la lumière sans changer l'heure du monde : dans le catalogue de style, **Preview Hour** (heure montrée par la lumière, éditeur seulement ; -1 = l'heure du monde).

À vérifier, dans l'ordre :

1. **Crépuscule (21 h 55 → 22 h)** : le ciel et la lumière passent à l'orangé puis au bleu **sans saut** ; les lanternes (à côté des portes, réverbères le long des rues pavées) et les fenêtres des maisons faites par le code s'allument peu à peu (de 19 h 15 à 20 h 30 depuis la V3.26.2).
2. **À 22 h** : deux messages, « La nuit tombe. Des loups hurlent dans le pré… » et « Des lueurs pâles flottent sur les ruines… ». Des loups arrivent dans le pré et la forêt ; des **échos** (loups pâles et bleutés) dans les ruines, au lac et sous la tour. Les sangliers des champs, des vergers et de la plaine s'en vont (sauf s'ils se battent : ils finissent le combat).
3. **La nuit est bleue et lisible, pas noire** : on voit le chemin, les maisons, les loups à 20 m. Trop sombre ou trop clair : curseur **Night Brightness** (clarté de la nuit) du catalogue (1 = prévu). Lanternes trop fortes ou trop faibles : **Lantern Intensity** (force des lanternes).
4. **Villageois** : Odile devant le moulin, Maëlle et l'apprentie, Garin, Bertille, le doyen, l'herboriste du hameau et le fermier **marchent jusqu'à leur porte** ; on leur parle là (F), quêtes et livraisons comprises ; Garin et Bertille disent « Boutique fermée à cette heure ». Aldric, le capitaine, Lison, Sauge (ouverte), le boulanger, Gaspard et Renart (ouvert) restent à leur place. Les passants du bourg rentrent ; un veilleur sur quatre reste dehors.
5. **Ambiance** : feux follets qui flottent sur le lac, la rivière et les ruines ; yeux de hiboux qui clignent dans quelques arbres ; les oiseaux se taisent.
   **Son de la nuit (choix de Damien du 6 novembre 2026 : il dépose lui-même un fichier CC0)** : le mettre dans **`unity/Assets/Style/Ambience/`** sous le nom **`nuit_grillons_hibou.ogg`** (conseillé). Le code reconnaît tout fichier de ce dossier (ou d'un dossier `Ambiance`) dont le nom contient l'un des mots `nuit`, `night`, `grillon`, `cricket`, `hibou` ou `owl` (majuscules, espaces et accents ignorés ; ces mots passent avant « oiseaux », « vent » et « rivière »). Formats : ceux qu'Unity importe comme son, **`.ogg`** (conseillé), `.wav`, `.mp3`, `.aiff`. Une boucle de 1 à 3 minutes suffit. Puis menu **Éclats du Seuil → Préparer l'essai de style** (il range le son dans le catalogue), et jouer : la nappe monte de 19 h à 22 h et s'efface à l'aube. **Sans ce fichier, le jeu marche comme avant** : aucune nappe de nuit (la place est simplement vide, `StyleAudio` saute une ambiance sans son), les oiseaux baissent quand même la nuit. Aucun asset payant.
6. **La garde de nuit d'Aldric** se joue toujours (crépuscule ou nuit, deux loups : les loups de la nuit comptent) ; **Croc-Gris** et le **puits qui murmure** aussi.
7. **Aube (4 h 55 → 5 h)** : les bêtes de la nuit s'en vont dès qu'elles sont au calme, les sangliers reviennent à leur place, les villageois retournent à leur place, l'aube est rose, les lanternes s'éteignent vers 6 h.

Limites : rien n'a été vu à l'écran (compilation contre les bouchons de l'API Unity seulement) ; huit lumières de lanternes au plus éclairent vraiment (les plus proches de la caméra ; URP en applique quatre par objet, donc le terrain n'en reçoit que quatre) ; les bâtiments de Sketchfab n'ont que leur lanterne de porte (pas de fenêtres allumées) ; les ciels qui n'ont ni `_Exposure` ni `_Tint` gardent leur clarté.

### Essai V2.2 : météo

Le temps est tiré du **jour du monde** (le même jour a toujours le même temps, avant comme après un chargement) : huit tranches de 3 h du monde (22 min 30 s de jeu chacune), qui changent en douceur (environ 5 min 30 s de jeu). Le jour 0 (début d'une nouvelle partie) est toujours beau. Détail : [MONDE.md](MONDE.md#météo-sous-lot-v22).

**Pour le voir sans l'attendre**, menu **Éclats du Seuil → Essais → Météo → …** (pluie fine, averse, orage, brume du matin, ciel couvert, temps clair) :

- **hors du mode Jeu**, il avance la sauvegarde jusqu'au prochain moment où il fait ce temps (seul le temps du monde avance, comme l'essai de la nuit) : tout est vrai, répliques des villageois comprises. Avant d'écrire, une copie est gardée à côté (`vallons.json.essai-<date-heure>.bak`, jamais écrasée ; l'essai de la nuit fait de même) ;
- **en mode Jeu**, il force seulement l'affichage et le son de pluie (rien ne change dans la partie, les villageois parlent du vrai temps) ; « temps du monde (ne plus forcer) » rend le temps tiré du jour.

À vérifier, dans l'ordre :

1. **Pluie fine puis averse** : des gouttes fines et un peu penchées tombent autour du personnage, des petites éclaboussures au sol ; le ciel se couvre, la lumière baisse et grisonne **sans saut**, la brume se rapproche un peu ; les **flaques** apparaissent peu à peu sur les chemins et **sèchent** en environ un quart d'heure de jeu après la pluie. Les passants du bourg rentrent sous l'averse (un sur trois reste dehors) ; pas sous la pluie fine.
2. **Orage** (rare : l'après-midi ou le soir) : **éclairs** (la scène s'éclaire deux fois très vite, en blanc bleuté), puis le **tonnerre** une demi-seconde à cinq secondes plus tard (plus fort et plus tôt quand l'orage est là) ; les lanternes s'allument en plein jour. Dans une maison : ni gouttes ni éclairs, la pluie sur le toit et le tonnerre assourdi.
3. **Brume du matin** (de 4 h à 9 h 30 du monde, un jour sur trois environ) : une brume blanche et proche (rose à l'aube), qui se lève doucement vers 9 h.
4. **La nuit sous la pluie reste bleue et lisible** (V2.1) : on voit toujours le chemin et les loups.
5. **Répliques** : sous la pluie, Firmin, Renart, Maëlle, Achille, Josse, le capitaine, Aldric, Bertille et Garance parlent du temps ; sous l'orage, Firmin, le capitaine et frère Anselme ; dans la brume, Achille, Josse, Aldric et Sauge (quand ils n'ont pas une quête à dire).
6. **Réglages** : aucun curseur nouveau ; la clarté se règle toujours avec ceux du catalogue (Night Brightness, Exposure…).

**Sons (facultatifs, choix de Damien : il dépose lui-même des fichiers CC0)** : dans **`unity/Assets/Style/Ambience/`**, noms conseillés **`pluie.ogg`** (une boucle de pluie, 1 à 3 minutes) et **`orage_tonnerre.ogg`** (un seul coup de tonnerre, 3 à 8 secondes). Le code reconnaît tout fichier de ce dossier dont le nom contient `pluie`, `rain` ou `averse` (la nappe de pluie, en boucle ; un fichier « thunderstorm_rain » compte comme pluie) et `orage`, `thunder` ou `tonnerre` (le coup de tonnerre, joué une fois après chaque éclair, jamais en boucle). Formats : `.ogg` (conseillé), `.wav`, `.mp3`, `.aiff`. Puis menu **Éclats du Seuil → Préparer l'essai de style**. **Sans ces fichiers, le jeu marche** : une pluie et un tonnerre de synthèse (faits une fois au démarrage) les remplacent. **Déposés chez Damien le 6 novembre 2026** : `pluie.ogg` (BigSoundBank n° 1290) et `orage_tonnerre.ogg` (BigSoundBank n° 3114), tous deux CC0 ([crédits](CREDITS.md)). Les deux suivent le curseur **Ambience Volume** du catalogue (0 : muets), le tonnerre comme la pluie. Déposés aussi le même jour dans **`Assets/Style/Sounds/RPG`** : `anvil_1.ogg` et `anvil_2.ogg` (BigSoundBank n° 3590, « Anvil #2 », CC0, découpés ; reconnus par le mot `anvil` : son de la forge) et `potion_drink.ogg` (n° 3247, « Drink from the gourd #1 », CC0, découpé ; mots `potion`, `drink` : potion bue). Revue Codex de la PR #101 : la colonne de pluie suit la hauteur de la caméra (`WeatherCycle.RainColumn`) : de près comme de 25 m de haut, les gouttes touchent le sol.

Limites : rien n'a été vu à l'écran (compilation contre les bouchons de l'API Unity seulement) ; les flaques sont des disques sombres et lisses (aucun reflet calculé : elles prennent le ciel par la réflexion d'URP) ; le sol lui-même ne devient pas brillant ; sans brume au catalogue, celle de la météo part de 30 à 180 m avec la couleur de brume du catalogue ; la pluie ne passe pas sous les toits (les gouttes traversent les auvents).

### Essai V2.3 : la journée du village

Les PNJ importants suivent leur journée (emploi du temps de l'histoire) et les passants du bourg font leurs courses. Détail et emplois du temps : [MONDE.md](MONDE.md#villageois-qui-suivent-leur-journée-sous-lot-v23).

**Pour le voir sans l'attendre**, hors du mode Jeu, menu **Éclats du Seuil → Essais → Journée du village → …** (5 h 30 l'aube, 9 h 15 le marché, 12 h 15 midi, 14 h 30 l'après-midi, 19 h 45 la taverne, 22 h 15 chacun rentre, ou la prochaine averse) : il avance la sauvegarde jusqu'à ce moment (seul le temps du monde avance, une copie `vallons.json.essai-<date-heure>.bak` est gardée) et dit ce qu'il faut voir. Puis lancer l'aventure.

À vérifier, dans l'ordre :

1. **Ils marchent jusqu'à leur lieu** (au pas, en ligne droite) et s'y arrêtent ; sous leur nom, ce qu'ils font (« Firmin, le boulanger · au marché »).
2. **Midi** : Firmin vend son pain sur la place, Garin et le capitaine mangent devant l'auberge, Bertille et Renart aux nouvelles près du puits, Odile rince ses sacs à la rivière. À l'étal de Garin, la touche d'action dit où il est ; on lui achète devant l'auberge.
3. **Le soir** : la terrasse de l'auberge se remplit (Firmin, Maëlle, Bertille, Renart, le fermier) ; Gaspard au coin du feu ; veillée au hameau ; Mathurin (dans l'auberge) parle de ceux qui sont dehors.
4. **Leurs répliques changent avec le lieu** (F) : Firmin à la sieste, Aldric « en ronde assise » à la taverne, Lison qui joue au loup… Les quêtes passent toujours avant.
5. **Sous une averse** (pas une pluie fine), ceux qui sont dehors vont à l'abri (sous l'auvent de l'auberge, du moulin, de l'étal) et le disent.
6. **Passants du bourg** : un sur trois va au puits le matin, un sur trois rentre manger à midi (il disparaît dans une maison), un sur trois vient devant l'auberge le soir, puis chacun revient à sa place (la nuit et sous l'averse, ils rentrent comme avant).

7. **Dans les maisons** : Mathurin descend à la cave l'après-midi et sert entre les tables le soir, Frère Anselme balaie les bancs et ouvre la porte aux vêpres, Sœur Albe prie à midi, Rosalie à sa fenêtre (et sa lanterne le soir) ou à son rouet, Dame Brunehilde au tableau puis au coin du feu, Aubin à table à midi, Ysaline dans les rayonnages ; dehors, Ysarn l'oreille contre une pierre, le déserteur à la maraude, Thibaut sur les tombes.

Limites : rien n'a été vu à l'écran (compilation contre les bouchons de l'API Unity seulement) ; les PNJ et les passants marchent en ligne droite (ils peuvent frôler un mur) ; la « taverne » est la terrasse devant l'auberge : les PNJ du dehors n'entrent pas dans l'intérieur.

### Essai V2.4 : animaux paisibles et bêtes qui se battent

Menu **Éclats du Seuil → Essais → Animaux → …** (hors du mode Jeu ; seul le temps du monde avance, une copie de la sauvegarde est gardée) : **l'aube des cerfs** (prochaine aube à 5 h 10 sans averse ni orage), **le crépuscule des lièvres** (19 h 10), **la brume (loups gris et échos)** (prochain matin de brume). Le message dit où aller. Liste de vérification : [ESSAI_V1.10.md](ESSAI_V1.10.md#9-les-animaux-v24) ; règles : [MONDE.md](MONDE.md#animaux-paisibles-et-bêtes-qui-se-battent-sous-lot-v24).

- **Cerfs et lièvres** : aucun modèle livré ; ils sont **dessinés en formes simples** (`WildlifeLook`, pièces de `EdS.Runtime.Wildlife`) : corps, cou, tête, bois et queue blanche pour le cerf ; corps rond, longues oreilles et queue blanche pour le lièvre ; les pattes balancent et le corps rebondit à la course (le lièvre bondit), immobiles à l'arrêt ; couchés sur le flanc à leur mort. Un matériau par couleur, partagé. Ils se tournent dans le sens de leur course (le moteur les oriente).
- **Loups gris de la brume** : le modèle du loup ; **échos de la brume** : pâles comme ceux de la nuit (`loup_echo5`, `loup_echo6`).
- **Noms affichés** : « Cerf », « Lièvre », « Loup gris ».

Limites : rien n'a été vu à l'écran (compilation contre les bouchons de l'API Unity seulement) ; pas de son propre aux cerfs ni aux lièvres ; un modèle Mixamo ou de l'Asset Store pourra remplacer les formes simples plus tard (dossier `Cerf`, `Lievre`).

### Essai V2.4.1 : bêtes qui se promènent

Menu **Éclats du Seuil → Essais → Bêtes qui se promènent → …** (hors du mode Jeu ; seul le temps du monde avance, une copie de la sauvegarde est gardée) : **le matin (harde, meute, sangliers)** (7 h 30 d'un jour sans averse ni orage) et **le crépuscule (lièvres)** (19 h 10). Liste de vérification : [ESSAI_V1.10.md](ESSAI_V1.10.md#12-les-bêtes-qui-se-promènent-v241) ; règles : [MONDE.md](MONDE.md#bêtes-qui-se-promènent-sous-lot-v241).

- **Cerfs et lièvres** (`WildlifeLook`) : la tête (cou, tête, museau, yeux, bois ; oreilles du lièvre) tourne autour d'une **nuque** (`Wildlife.Neck`) ; posture lissée d'après `CombatantView.Wander` (`Wildlife.Pose`) : **tête basse qui mâchonne** pour brouter (`graze`), relevée un instant toutes les sept secondes ; **tête haute** pour guetter (`watch`) ; lièvre **ramassé** entre deux bonds (`crouch`). Les pattes suivent la vitesse affichée, comme avant (marche lente au pas, bonds du lièvre).
- **Loups et sangliers des packs** (`StyleBody`) : la marche lente joue le clip de marche ; à l'arrêt, une bête qui broute ou fouille joue un clip **« Eat », « Graze », « Sniff » ou « Dig »** s'il existe (`StyleMotion.Graze`, réservé : jamais pris pour l'attente), sinon l'attente.

Limites : rien n'a été vu à l'écran (compilation contre les bouchons de l'API Unity seulement) ; les loups qui patrouillent n'ont pas d'animation de reniflement propre sans clip du pack.

### Essai V2.8 : les chemins

Menu **Éclats du Seuil → Essais → Chemins → …** (hors du mode Jeu ; seul le temps du monde avance, une copie de la sauvegarde est gardée) : **11 h 30 (les PNJ traversent le bourg)** et **19 h (portes de l'auberge, passants)**. Fiche d'essai : [ESSAI_V1.10.md](ESSAI_V1.10.md#15-les-chemins-v28) ; règles : [MONDE.md](MONDE.md#recherche-de-chemin-sous-lot-v28).

- **PNJ** (`WorldMarkers.Walk`) : chaque repère a un `Walker` ; il vise le prochain point de passage du trajet (`AdventureSession.Paths`, recalculé quand sa place change), puis sa place ; parti, il marche jusqu'à la porte et disparaît (comme en V2.3.1). Dans une pièce, le corps suit le repère (`ArenaView.MoveSpeaker`).
- **Passants** (`SpaceView.Errand`) : même chose vers la place de leur course (trajets de l'espace de la vue, construits à la première course).
- Sans aucun chemin, ils vont droit comme avant (`Walker.StraightWhenBlocked`).

Limites : rien n'a été vu à l'écran (compilation contre les bouchons de l'API Unity seulement).

### Essai V2.9 : vrais modèles et sons

Demande de Damien du 7 novembre 2026 : remplacer les formes simples par de vrais modèles et de vrais sons, « le mieux possible ». Les fichiers (tous gratuits, CC0 ou CC BY 4.0 : [crédits](CREDITS.md)) restent chez Damien dans `unity/Assets/Style`, **non suivis par git**. Sans eux, chacun garde ses formes simples et ses sons faits par le code.

**Déposer** (déjà fait chez Damien, sauf le chat converti) :

- `Assets/Style/Animals/Quaternius/` : `Wolf_Quaternius.fbx`, `Stag_Quaternius.fbx`, `Deer_Quaternius.fbx` ;
- `Assets/Style/Sketchfab/Animaux/` : `Rabbit_Pneshik.fbx` et `Rabbit_Pneshik_tex.png`, `Boar_Hanabi.fbx`, et **`Cat_Stripe_DreamNoms.fbx`** (le chat converti par Claude depuis la source Blender livrée avec le modèle : Unity ne lit pas le `.glb`, qui peut rester à côté ; le fichier `Source/Cat_Stripe_DreamNoms.blend.txt` ne sert à rien et peut être supprimé) ;
- `Assets/Style/Sounds/Animaux/` : les `eds_…ogg` (miaulements, ronron, cloches, verre, miroir, hurlements, brame, sanglier, lièvre, bourdon).

**Préparer** : menu **Éclats du Seuil → Préparer l'essai de style**. Il trouve les bêtes par leur nom (« stag », « deer », « rabbit », « boar », « cat », « wolf_quaternius »…), règle leur import (animations « Legacy » : attente, marche, galop et brouter en boucle), donne au lièvre sa texture (matériau `Generated/Rabbit_Pneshik.mat`), laisse au sanglier et au chat leurs couleurs (une préparation précédente qui leur aurait collé la texture du lièvre est défaite), garde les longs enregistrements compressés en mémoire (téléphone), et range tout dans le catalogue. Sa fenêtre dit « Cerf : …, biche : …, lièvre : …, chat : … » et « Voix des bêtes, cloches et failles : 11 sur 11 ».

**Qui prend quoi** :

| Bête | Modèle | Animations |
|---|---|---|
| Loups (gris, de la nuit, de la brume, Croc-Gris) | le loup réaliste de l'Asset Store s'il est là (inchangé), sinon `Wolf_Quaternius` (à la place du loup du premier pack, qui n'avait que l'attente et la marche) | attente, marche, galop, attaque, coup reçu, mort, manger (quand il fouille) |
| Loup blanc (contrat de la guilde) | le même, éclairci (**White Wolf Color**) | idem |
| Échos | le même, pâli et bleuté comme avant | idem |
| Cerfs | `cerf1` (le chef) et un sur trois : `Stag_Quaternius` (bois) ; les autres : `Deer_Quaternius` (biche) | attente, marche, galop (fuite), brouter (« Eating »), mort |
| Lièvres | `Rabbit_Pneshik` | attente, marche, course (fuite), manger, mort |
| Sangliers | `Boar_Hanabi` (sans squelette) | **par le code** : il se dandine au pas, bondit un peu au trot, fouille le groin au sol par à-coups, charge le groin en avant, sursaute quand on le frappe, se couche sur le flanc à sa mort |
| Pain-d'Épice | `Cat_Stripe_DreamNoms`, **teint en roux** (pelage et rayures du compagnon ; collier rouge et yeux verts gardés, les yeux luisent la nuit) | marche, course, attente, queue qui fouette (assis, étirement), regard qui fait le tour, tapi (en boule) |

Les marches et galops prennent une cadence qui suit la vitesse (moins de pattes qui glissent). Toutes les bêtes sont centrées sur leur corps (le sanglier et le lièvre sont posés loin de leur origine dans leur fichier).

**Sons** (en 3D, à la place de la bête ; distance d'écoute : **Beast Hearing**, 60 m ; volume : **Beast Volume**) :

- **Pain-d'Épice** : un des six miaulements, mélangés mais toujours dans le même ordre ; le ronron joué par passages de 7 s (le fichier dure 91 s). Sans fichier : les sons faits par le code.
- **Loups** : hurlements la nuit et dans la brume, toutes les 35 à 80 s, venant du loup le plus proche (jusqu'à 120 m) ; passages choisis dans les deux enregistrements là où l'on entend la meute.
- **Cerfs** : brame rare (toutes les 100 à 220 s), seulement de 4 h 30 à 7 h 30 et de 18 h 30 à 21 h 30, d'un cerf à bois, sur un des six appels mesurés dans l'enregistrement de 149 s.
- **Lièvres** : un bruit de course dans l'herbe quand l'un détale.
- **Sangliers** : grognements courts (2,6 s) toutes les 9 à 22 s, du sanglier le plus proche à moins de 30 m.
- **Hameau attaqué (V2.5)** : le **tocsin**, neuf coups rapides de la cloche, entendu de loin ; hameau défendu : la **cloche d'église** une douzaine de secondes.
- **Failles du Seuil (V2.5, V2.6)** : **verre qui éclate** à l'ouverture (plus bas à chaque vague), **bourdonnement** en boucle autour de la faille ouverte, **miroir qui explose** quand elle se referme (ou s'échappe) ; une cicatrice qui grandit crisse comme du verre (plus grave).
- Les voix se taisent en pause, pendant une scène et dans une maison ; quatre à la fois au plus.

**Réglages du catalogue** (`Assets/Style/Resources/StyleCatalog`, en-tête « Sous-lot V2.9 ») : **Stag Yaw**, **Doe Yaw**, **Hare Yaw**, **Cat Yaw** (et **Wolf Yaw**, **Boar Yaw**) tournent un modèle qui marche de travers (90, 180, −90…). La préparation propose une fois **Boar Yaw = 60,7** pour le sanglier de Hanabi_Map (son groin pointe à 60,7° dans son fichier, mesuré sous Blender) ; **si le sanglier marche de côté ou à reculons, essayer −60,7 ou 240,7**. **Tint Cat** (teindre le chat), **Cat Height** (0,36 m), **White Wolf Color**.

**Décisions de Damien du 7 novembre 2026 (19 h 39)**, sur les trois recommandations de la PR #114 : les loups prennent le loup réaliste de l'Asset Store d'abord, puis celui de roo3d, puis celui de Quaternius ; un cerf à bois sur trois dans la harde (le chef compris), les autres sont des biches ; la fréquence actuelle des hurlements (toutes les 35 à 80 s la nuit et par brume) et du brame (toutes les 100 à 220 s à l'aube et au crépuscule) est gardée pour l'essai.

#### 2e vague (7 novembre 2026, au soir) : bêtes plus réalistes, ferme, ambiances par lieu, pas, musiques

Déposée chez Damien : `Assets/Style/Sketchfab/Animaux2/` (modèles en `.glb`, que Unity ne lit pas), `Assets/Style/Sounds/Monde/` (ambiances et bruitages), `Assets/Style/Music/ScottBuckley/` (trois musiques). **À déposer** dans `Assets/Style/Sketchfab/Animaux2/` : les FBX convertis par Claude (même nom, `.fbx`) : `CerfRouge_Suiteofart`, `Elan_WildMesh`, `Faon_AssetsAnimated`, `Sanglier_Dakta`, `Lievre_bluekiwi`, `Loup_roo3d`, `Loup_rhcreations` (facultatif, non retenu), `Corbeau_alexanders823`, `Vache_rukh3d`, `Chien_quander`, `Cheval_henry7` ; les `.glb` peuvent rester (Unity les ignore). Puis **Préparer l'essai de style** : la fenêtre dit aussi « Ferme : corbeau …, vache …, chien …, cheval … » et « Portail, pas et cris de la ferme : 13 sur 13 ».

Conversion (Claude, Blender 5.2 en ligne de commande) : la chaîne d'objets vides de Sketchfab est aplatie (les bêtes sont debout, groin ou museau vers l'avant : aucune rotation à régler), seules les animations utiles sont gardées et renommées (`Idle`, `Walk`, `Trot`, `Run`, `Eat`, `Dig`, `Attack`, `Hurt`, `Death`, `Lie`…, les variantes « en place » quand le modèle en a), les textures de 4096 px ramenées à 2048 px et incluses dans le fichier ; chaque FBX a été relu sous Blender (poses de chaque clip au sol, debout). Le lièvre de bluekiwi avait sa texture sur l'émission : rebranchée sur la couleur.

**Le meilleur modèle par bête** (la préparation choisit dans cet ordre ; un modèle absent laisse sa place au suivant, puis aux formes simples) :

| Bête | Ordre | Remarque |
|---|---|---|
| Cerf à bois | élan de WildMesh → cerf élaphe de Suiteofart → Stag de Quaternius | **demande de Damien du 7 novembre 2026 (19 h 58)** : l'élan d'abord, toutes ses postures sont animées (attente, marche, trot, course, sprint, brouter, coup reçu, mort, couché) ; son déplacement intégré aux clips de marche, de trot, de course et de mort a été retiré à la conversion (il marche sur place, le jeu le déplace). Le cerf élaphe en repli (ni mort, ni brouter, ni attaque : couché sur le flanc à sa mort) |
| Biche | faon d'Assets_Animated → Deer de Quaternius | 1,35 m |
| Sanglier | sanglier de Dakta.Grower.Nzl → Hanabi_Map | **demande de Damien du 7 novembre 2026 (19 h 58)** : livré sans texture, il a reçu à la conversion une **texture de pelage peinte par Claude** (1024 px, sur ses UV, d'après la place de chaque point dans la pose debout : dos et crinière sombres, flancs bruns, ventre plus clair, pattes et sabots noirs, groin, soies striées le long du corps) ; il était aussi tourné de 42° dans son fichier : redressé à la conversion. Les sangliers d'anru97580 (texturé, mais d'échelle cassée à la conversion) et d'emptypen2477 (sans texture) ont été essayés et ne sont pas retenus |
| Lièvre | lièvre de bluekiwi.dog → lapin de Pneshik | attente, marche, course seulement |
| Loup | loup réaliste de l'Asset Store (inchangé) → loup de roo3d → Quaternius | le loup de roo3d n'a ni attaque, ni mort, ni coup reçu |

Une bête **sans clip d'attaque ou de coup reçu** charge (museau en avant) ou sursaute par le code, par-dessus son animation.

**Ferme et champs** (décor seulement, ni collision ni combat ; **Livestock** du catalogue : 1 = prévu, 0 = aucune, moitié sur téléphone) : trois vaches et cinq corbeaux dans les champs, deux chevaux et un chien au hameau, un chien au bourg, trois corbeaux aux ruines, posés hors des bâtiments, des routes et (vaches, chevaux) des champs cultivés. **Ils se déplacent** (demande de Damien du 7 novembre 2026, 19 h 58 ; affichage seulement, rien dans le cœur) : chacun erre autour de sa place dans son lieu (vaches 6 m, chevaux 7 m, chien 12 m au trot, corbeaux 2,5 m en sautillant), marche jusqu'à un but puis se repose 6 à 16 s (attente, manger, s'asseoir), se tourne en douceur ; un but n'est pris que s'il est dans le lieu, hors des maisons, des obstacles et des routes (sauf pour le chien) et, pour les vaches et les chevaux, si la ligne droite ne coupe pas un champ cultivé ; le trajet vient de la **recherche de chemin du sous-lot V2.8** (`Walker`, `WalkPaths` : il contourne maisons, murs et rochers, calculé seulement au changement de but) ; sans chemin, la bête renonce et se repose. Les chevaux ont leur clip de marche ; la vache et le chien n'en ont pas dans leur fichier : pendant la marche, leur attente est arrêtée et les **hauts de pattes de leur squelette balancent par le code** (pas en diagonale, d'après la distance parcourue ; os reconnus par leur nom : `L_hip`, `R_shoulder` du chien, `LEGF.L`, `LEGB.R` de la vache), avec un léger tangage et un petit rebond du corps ; un modèle sans os reconnus ni composant Animation erre quand même, le corps seul balancé (revue Codex de la PR #114, tour 2). Mêmes buts et mêmes repos d'une partie à l'autre (déterministe, `BeastCalls.WanderTarget`), sans allocation par image ; les **corbeaux s'envolent** en croassant à moins de 7 m et reviennent une minute plus tard. Cris en 3D : meuglements, hennissements, aboiements, croassements le jour ; le **coq** à l'aube (4 h 45 à 8 h) et les **poules** le jour au hameau ; le **mouton** aux champs ; la **hulotte** la nuit dans la forêt des Loups.

**Ambiances par lieu et par heure** (fichiers du dossier `Sounds/Monde`, reconnus par leur nom ; volume général : **Ambience Volume**) :

- au bourg, au village et au hameau : **rumeur** de 6 h à 21 h, **marché** de 7 h 30 à 13 h (plus faible jusqu'à 18 h), **taverne** de loin de 18 h 30 à 23 h 30 ; dans l'auberge : la taverne seule ;
- **forge** (charbon et soufflet) jusqu'à 25 m du lieu « forge » de Maëlle, de 7 h à 19 h ;
- **feu de camp** au camp des rôdeurs et à la carrière (plus fort la nuit) ;
- **campagne** aux champs, vergers, plaines, pré et lac, le jour ; **forêt** dans la forêt des Loups (plus calme la nuit) ; la forêt et son ruisseau comptent comme la rivière ;
- les **grillons** de simous00 servent de nappe de nuit si Damien n'a pas déposé la sienne (`nuit_grillons_hibou.ogg` passe devant) ;
- la pluie baisse le marché, la campagne et le feu ; le combat baisse tout de moitié.

**Pas du personnage** (**Step Volume**, 0,35) : un pas tous les 0,75 m au pas (1,4 m en courant), pris un à un dans les enregistrements : **gravier** sur les routes et les sols sans herbe, **feuilles** dans la forêt, **herbe** ailleurs, **plancher** dans les maisons.

**Failles** : un **portail** qui s'ouvre (au départ) avec le verre. **Tocsin** : la **petite cloche** (un seul coup, frappée vite) ; **hameau défendu** : une des quatre **cloches d'église** (dont celle du village français de kevp888, CC BY).

**Musiques** de Scott Buckley : « Into The Wilds » pour l'**exploration** (devant « Woodland Fantasy »), « Sanctum » **au Seuil** et à son cœur (hors combat), « The Legend of Kvothe » pendant les **scènes de l'histoire** (sauf le souvenir, qui a son chant).

Liste de vérification : [ESSAI_V1.10.md](ESSAI_V1.10.md#16-vrais-modèles-et-sons-v29).

Limites : rien n'a été vu à l'écran (compilation contre les bouchons de l'API Unity seulement) ; les FBX convertis ont été relus sous Blender, pas dans Unity ; le cheval de henry_7 a des pièces (crinière, selle) mal tenues par son squelette sous Blender, à vérifier ; la marche de la vache et du chien est faite par le code (les os de pattes de la vache sont peut-être des cibles qui ne déforment rien : alors seul le corps se balance) ; la texture du sanglier est peinte par le code (crédible de loin, sans le détail d'une photo) ; l'orientation du sanglier de Hanabi et la taille des bêtes sont calculées, pas vérifiées dans Unity ; le sanglier n'a pas de vraies pattes qui bougent (le corps se balance) ; l'auteur du chat juge lui-même ses animations d'attente « ratées » (seules la marche et la course sont soignées), elles servent faute de mieux ; le chat ne s'assoit pas vraiment (debout, la queue qui fouette) ; aucun son de cerf ou de lièvre blessé.

### Essai V2.9.1 : échos fantômes et failles

Demande de Damien du 7 novembre 2026. Liste de vérification : [ESSAI_V1.10.md](ESSAI_V1.10.md) (§ 17). Rien à déposer : menu **Éclats du Seuil → Préparer l'essai de style**, puis Play.

- **Qui est un écho** (`EchoLooks.Of`, code pur de `EdS.Runtime`, testé : `V291EchosTests` ; décision de Damien du 7 novembre 2026, 22 h 45 : « ce qui revient après sa mort ou ce qui sort du Seuil », [MONDE.md](MONDE.md)) : les échos de la nuit (`loup_echo…`, bleu froid) ; **tout ce qui sort du Seuil** (créatures d'une faille ouverte, échos rôdeurs d'une cicatrice, gibier compris : violet du Seuil) ; le loup blanc (blanc d'argent) ; l'Écho de la Rupture et les Voix (or pâle) ; **toute bête revenue après sa mort** (un loup ou un sanglier dont la vie précédente est vraiment morte : `WorldSession.ReturnedFromDeath`, gris-bleu pâle ; le suffixe `…_v2` seul ne suffit pas : première arrivée d'un loup de la nuit, laisse, réveil à ses heures, revue Codex de la PR #115) ; un **chef ou le Gardien déjà tué** qu'on recombat (son fait de victoire est connu). Pas des échos : le gibier qui revient (la forêt se repeuple), un chef contre qui on a perdu (jamais mort ; ses `…_v2` viennent d'une arrivée refusée), les bandits et les rôdeurs (des hommes). Couleurs par sorte **validées** par Damien.
- **Rendu spectral** (shader `EdS/Echo`, écrit pour le jeu, URP) : contour lumineux (fresnel), corps transparent qui garde le grain de la texture du modèle, scintillement et bandes de lumière qui montent, ondulation à peine visible, aucune ombre ; une première passe n'écrit que la profondeur (pas de pattes vues à travers le corps). **Solidité** : selon la sorte, plus forte la nuit et sur une cicatrice (+0,08 par palier), plus faible quand l'écho est blessé (jamais sous 0,35 : il reste lisible). **Dissolution** : il se forme en 1,2 s (lueurs qui montent) et se défait en 1,6 s à sa mort, le haut d'abord, en braises de sa couleur (au lieu de la poussière). **Traînée** : trois à cinq lueurs par seconde quand il bouge (deux fois plus la nuit, moitié moins sur téléphone). Une seule copie de matériau par matériau d'origine et par sorte ; le reste passe par un bloc de propriétés (`EchoGhosts`).
- **Failles** (shader `EdS/Faille`) : une déchirure verticale qui fait face à la caméra, aux lèvres déchiquetées qui brûlent, un vide violet qui tourne ; sur ordinateur, le décor autour est tiré vers la fente (image opaque de la scène, déjà gardée par la préparation pour l'eau) ; sa lumière bat ; des lueurs sont aspirées vers elle. Elle remplace le cœur pâle de la V2.5 (les éclats sombres qui tournent restent) et **grandit avec le palier** de la cicatrice où elle s'ouvre (+30 % par palier, battement plus rapide, plus de lueurs). Les sons restent ceux de la V2.9 (verre, bourdonnement, miroir).
- **Cicatrices** : une déchirure dormante couchée au cœur, plus longue et plus ouverte à chaque palier, qui bat doucement (sans distorsion ni lumière).
- **Replis** : les deux shaders n'ont qu'un sous-shader, pour URP (`FallBack Off`) : hors d'URP ils ne dessineraient rien. Le jeu ne les emploie donc que si le rendu URP est actif **et** que Unity dit le shader pris en charge (`isSupported`, vérifié aussi pour les matériaux emportés dans le jeu construit) ; sinon, les échos gardent la teinte pâle de la V2.1 (jamais invisibles) et les failles les formes simples de la V2.5. La distorsion n'est mise que si le rendu actif garde l'image opaque de la scène (`supportsCameraOpaqueTexture`), jamais sur téléphone. Le jeu construit emporte les deux shaders par deux matériaux modèles (`EdsEcho`, `EdsFaille`, voir `EdsBuildShaders`).

Limites : rien n'a été vu à l'écran (compilation des scripts contre les bouchons de l'API Unity seulement ; **les shaders ne sont pas compilés par la CI**, une faute ne se verrait qu'à l'ouverture dans Unity) ; un écho dont le modèle a ses propres shaders (pas « Lit » d'URP) perd ses réglages de texture particuliers (il garde la texture principale) ; les poils ou feuilles **en fondu** d'URP sont découpés à 0,3 (bords plus durs), ceux d'un autre shader sans découpe deviennent pleins ; un écho sorti de la vue puis revu ne rejoue pas sa formation (seul un écho parti puis revenu la rejoue) ; **pas encore affichés** (décision du 7 novembre) : le gibier apparu la nuit près du Seuil et une bête rare ou unique du gibier tuée qui revient (aucune n'existe encore) ; un écho dressé garde sa sorte jusqu'au combat suivant ; la mémoire des morts n'est pas sauvegardée (une partie rechargée repart des créatures du scénario, sans vie suivante) (une créature sortie du Seuil après son apparition n'est pas rhabillée) ; la dissolution part de l'origine du modèle (selon le modèle, le bas ou le milieu du corps).

### Essai V2.9.2 : vraies animations, vrais corps, 3e et 4e vagues

Demande de Damien du 7 novembre 2026 (« pousse les idées au maximum, reste léger sur mobile »). Liste de vérification : [ESSAI_V1.10.md](ESSAI_V1.10.md) (§ 18). Fichiers gratuits (CC0 ou CC BY 4.0 : [crédits](CREDITS.md)), **non suivis par git**.

**Déposer** (les `.glb` peuvent rester à côté : Unity les ignore) :

- `Assets/Style/Sketchfab/Animaux3/` : les huit FBX convertis par Claude (même nom que les GLB) : `Biche_WildMesh.fbx`, `Ane_WildMesh.fbx`, `CerfCel_WildMesh.fbx`, `Ours_WildMesh.fbx`, `Poule_kill6lucius.fbx`, `Coq_rukh3d.fbx`, `Vache_nataliekirk.fbx`, `Chien_SharPei_artsiom.fbx` ;
- déjà chez Damien : `Assets/Style/Animals/Quaternius/` (Ultimate Animated Animals : Cow, Bull, Husky, ShibaInu, Donkey, Horse), `Assets/Style/Quaternius/{UAL1,UAL2,BaseCharacters,FarmAnimals}`, `Assets/Style/Sounds/Monde/` (sons Freesound de la 3e vague, reconnus par leur numéro `FS…` dans le nom), `Assets/Style/Music/OGA/` (*The Old Tower Inn*, *Determined Pursuit*, *Night Town*). Dans `BaseCharacters`, garder le dossier `Hairstyles/Rigged to Head Bone/FBX (Unity)` (les coiffures « Origin at 0 » ne suivent pas la tête et sont ignorées) et les `Textures`.

**Préparer** : menu **Éclats du Seuil → Préparer l'essai de style** (la première fois, compter une à deux minutes de plus : il peint 52 tenues). La fenêtre dit en plus « Basse-cour : âne …, poule …, coq … ; ours : … », « **Corps humains : prêts** (52 tenues, N animations, 5 coiffures, barbe) » ou la raison s'ils ne le sont pas, « Portail, pas, cris de la ferme, sabots et souffle des failles : … sur 15 », « musiques : … sur 8, ambiances : … sur 14 ».

Conversion des huit GLB (Claude, Blender 5.2 en ligne de commande, même méthode que la 2e vague, puis plus loin) : objets vides de Sketchfab aplatis (les bois du cerf restent sur l'os de sa tête) ; chaque bête tournée museau en avant d'après sa tête et sa queue, posée au sol et centrée, à sa taille réelle ; seuls les clips utiles gardés et renommés (`Idle`, `Idle2`, `Walk`, `Trot`, `Run`, `Sprint`, `Eat`, `Attack`, `Attack2`, `Hurt`, `Death`, `Lie`, `Sit`, `Rear`, `Roar`, `Call`, `Flee`, `Flap` selon la bête) ; **déplacement intégré retiré** (os racine) ; **chaque clip complet** (un os animé dans un clip et pas dans un autre reçoit sa valeur de repos : sinon le composant Animation garde la pose laissée par le clip d'avant) ; **chaque clip posé au sol image par image** (aucun sabot ni ventre sous le sol : l'ours et l'âne couchés s'enfonçaient de 17 et 31 cm) ; **un seul emplacement d'animation par clip** (l'âne avait aussi celui de son objet vide parent : sans cela, ses clips sortaient tournés de 90°) ; textures (au plus 2048 px) incluses ; le chien d'artsiom avait sa texture sur l'émission (rebranchée sur la couleur) ; le poulet rôti livré avec la poule est retiré. Chaque FBX a été relu sous Blender (bête debout au sol, museau devant, chaque clip au sol), avec des vues de côté rendues pour l'œil. **Le coq** : sa marche et sa course tiraient un ergot à un mètre (défaut du fichier d'origine) : seuls son picorage (`Eat`) et une attente (`Idle`, le même picorage) sont gardés ; il marche par le code. **La vache de nataliekirk** n'a qu'une attente (320 images : tête, queue, une patte qui se déplace) ; elle marche par le code, ses hauts de pattes (`L_Front_1`, `R_Hind_1`) reconnus.

**Le meilleur modèle par bête** (la préparation choisit dans cet ordre ; un modèle absent laisse sa place au suivant) :

| Bête | Ordre |
|---|---|
| Cerf à bois | élan de WildMesh → cerf élaphe de Suiteofart → **cerf « cel shading » de WildMesh** (dessin plus franc, 55 animations) → Stag de Quaternius |
| Biche | **biche de WildMesh** (attente, marche, trot, course, brouter, coup reçu, mort, couchée) → faon d'Assets_Animated → Deer de Quaternius |
| Vache | **vache de nataliekirk** → vache de rukh3d → Cow de Quaternius (animée) → vache de la ferme de Quaternius → Bull de Quaternius (ordre réel de la préparation, relevé par le test du vérificateur V2.9.3) |
| Chien | **Shar Pei d'artsiom** (attente, assis, marche) → chien de quander → Husky, Shiba Inu de Quaternius → Pug de la ferme |
| Cheval | cheval de henry_7 → Horse de Quaternius → cheval de la ferme |
| **Âne** (nouveau) | âne de WildMesh (117 animations, 11 gardées) → Donkey de Quaternius |
| **Poule**, **coq** (nouveaux) | poule de kill6lucius ; coq de rukh3d |
| **Ours** (nouveau) | ours de WildMesh : l'ours de la nuit, l'ourse (1,45 m) et ses deux oursons (0,75 m, décor), le vieux Brunot (2,2 m) ; **décision de Damien du 8 novembre 2026**, contenu dans [MONDE.md](MONDE.md#les-ours-de-la-forêt-des-loups-sous-lot-v292) |

Le cochon rose de la ferme n'est jamais pris pour un sanglier. **Basse-cour** (décor, **Livestock**) : au hameau un âne, cinq poules et le coq (leurs cris partent d'eux : les poules et le coq chantaient du milieu du hameau) ; au bourg un âne et trois poules. Un cheval ou un âne qui marche à moins de 25 m fait **claquer ses sabots** (passages de l'enregistrement des pavés). Un âne sans fichier de braiment prend le hennissement, plus grave.

**Corps humains** (4e vague, Universal Base Characters et Universal Animation Library 1 et 2 de Quaternius) :

- **Qui** : les villageois du décor (paysans, gardes, sentinelles), les PNJ qui parlent (dehors et dans les maisons), les bandits, rôdeurs et archers qui n'ont pas leur personnage de Mixamo, et le héros si le paladin manque (**Human Hero**). Réglage **Human Villagers** du catalogue : décoché, les villageois reprennent leurs personnages de Mixamo. Le Gardien garde le sien.
- **Aspect, toujours le même pour un même PNJ** (`HumanLooks.For`, testé) : homme ou femme (les PNJ nommés d'après [ECRITURE.md](ECRITURE.md) : Odile, Sœur Albe, Maëlle, Lison, Rosalie, Aubine et Sauge sont des femmes ; Gaspard, Firmin, Frère Anselme, Mathurin, le capitaine… des hommes), peau claire ou sombre (environ une sur cinq), cinq coiffures, barbe (près d'un homme sur deux), six couleurs de cheveux (gris pour les anciens), taille (femmes 1,62 à 1,72 m, hommes 1,72 à 1,86 m) et carrure variées.
- **Tenues** : le pack ne livre que des corps nus (sous-vêtements). La préparation **peint les vêtements sur la peau** de chaque corps, d'après les os qui portent chaque partie : tunique (buste, bras, jusqu'à mi-cuisse), ceinture, chausses, bottes jusqu'au mollet ; la tête et les mains gardent la peau (assombrie pour la peau sombre) ; les plis du corps restent en ombre douce, avec un grain de tissu. Treize tenues : cinq de paysans (lin écru, vert de saule, rouille, bleu de guède, toile claire), le tabard bleu des gardes, le rouge des sentinelles, la robe claire du clergé (Albe, le prêtre, le doyen), le tablier de cuir de la forge (Maëlle, l'armurier, l'apprentie), le drap prune des marchands (Renart, l'épicière, le boulanger, Mathurin), le vert des rôdeurs, le cuir sombre des bandits, l'acier bleuté du héros. Une texture de 1024 px par corps, peau et tenue (512 sur Android), un matériau partagé par tenue (`Assets/Style/Generated/Humains`).
- **Animations Humanoid** (avatar fait par Unity depuis chaque fichier ; si Unity ne reconnaît pas le squelette, la fenêtre le dit et rien ne change) : un graphe d'animation par corps (Playables, sans contrôleur à préparer) avec fondus normalisés ; les noms des prises sont donnés à l'import : `Idle`, `Talk`, `Talk_No`, `Talk_Yes`, `Look_FoldArms`, `Lean_Rail` (non employée), `Walk`, `Walk_Formal`, `Walk_Carry`, `Run`, `Sprint`, `Gather_Harvest`, `Gather_Plant`, `Gather_Water`, `Gather_Table`, `Gather_Kneel`, `Work_Chop`, `Seated_Rest`, `Seated_Chat`, `Dance`, `Wave_Call`, `Drink` ; combat : `Attack_A`, `Attack_B`, `Attack_C`, `Attack_Heavy`, `Attack_Combo`, `Attack_Sword`, `Attack_Hook`, `Attack_Punch`, `Block_Shield`, `Block_Sword`, `Guard_Break`, `Hurt_Chest`, `Hurt_Head`, `Hurt_Knockback`, `Cast`, `Death`. Un villageois qui « cueille » fait le travail de son métier (la forge frappe, les paysans récoltent, sèment ou arrosent, les marchands rangent leur étal). Les animations éteintes sont en pause, un corps hors de l'écran n'est pas animé (téléphone).
- **Repli** : sans l'un des fichiers (corps, bibliothèques, textures), les personnages gardent exactement leurs modèles d'avant ; jamais de corps invisible.

**Sons et musiques** (fichiers reconnus par leur numéro Freesound, qui passent devant ceux du même genre) : la **forge** de thefilmbakery (marteau et enclume) devant le charbon ; la **salle de l'auberge à table** (couverts, conversations) aux heures des repas (11 h 30 à 14 h, 18 h 30 à 22 h 30 ; plus bas entre deux) ; le **bord du lac** (lieux « lac ») ; la **pluie** sur le jardin et le toit de tôle ; le **ruisseau** de tim.kahn pour la rivière ; le **vent dans la forêt** ; le **tocsin** sonné par la grosse cloche de la tour de Falun (sept coups lents au lieu de neuf rapides) ; la courte volée de TSP-Talk parmi les cloches d'église ; un **souffle magique** quand une faille s'ouvre et à chaque vague. Musiques : **Determined Pursuit** pour le Gardien et pour tout combat **pendant une attaque** (pillage ou faille en cours), **Night Town** au bourg la nuit (passé la moitié de la nuit qui tombe), **The Old Tower Inn** dans l'auberge ; sans elles, la musique du village (ou du combat).

Limites : rien n'a été vu dans Unity (compilation contre les bouchons de l'API seulement) ; les FBX ont été relus sous Blender, pas dans Unity ; **la reconnaissance Humanoid du squelette des Universal Base Characters par Unity n'est pas vérifiée** (noms d'os du mannequin d'Unreal, que Unity reconnaît d'ordinaire ; sinon la fenêtre le dit) ; les vêtements sont peints sur un corps musclé de super-héros : de près, ils font **collants** (pas de plis, pas de jupe qui flotte) ; **décision de Damien du 8 novembre 2026** : un pack de vrais vêtements libres sera cherché plus tard (fait au sous-lot V2.9.4, ci-dessous) ; les gardes n'ont ni casque ni arme en main ; le coq ne marche pas avec ses pattes ; aucun braiment d'âne n'est déposé. Proportions des villageois (environ une femme sur deux chez les paysans, une peau sombre sur cinq) **gardées par Damien le 8 novembre 2026**.

### Essai V2.9.4 : vrais vêtements des villageois

Demande de Damien du 8 novembre 2026 (« de vrais vêtements médiévaux » à la place des tenues peintes, qui font « collant » de près). Liste de vérification : [ESSAI_V1.10.md](ESSAI_V1.10.md) (§ 19).

**Le pack choisi** : [*Modular Character Outfits - Fantasy*](https://quaternius.com/packs/modularcharacteroutfitsfantasy.html) de **Quaternius** (novembre 2025), **licence CC0** (« Free to use in personal, educational and commercial projects », page du pack ; « Creative Commons Zero v1.0 Universal », page itch.io). 12 tenues faites de 62 pièces séparées, 3 variantes de texture par tenue, rig Humanoid, **fait pour les têtes des Universal Base Characters et compatible avec les Universal Animation Library** (pages du pack) : même squelette que nos corps, donc rien à re-rigger. **Version gratuite déposée par Damien le 8 novembre 2026** (46 fichiers lus par Claude) : deux familles seulement, **paysan** (*Peasant* : haut, bras, bas, pieds) et **rôdeur** (*Ranger* : haut avec deux ceintures, bras avec brassard, bas, bottes, capuche `Head_Hood`, épaulières `Acc_Pauldron(s)`), pour l'homme et la femme ; `Exports/FBX (Unity)/Modular Parts` (une pièce par fichier) et `Exports/FBX (Unity)/Outfits` (les mêmes maillages réunis : ignorés en double) ; matériaux `MI_Peasant`, `MI_Ranger`, peau des mains `MI_Regular_Male`/`MI_Regular_Female` ; textures `T_Peasant_BaseColor`, `T_Peasant_2_BaseColor`, `T_Ranger_BaseColor`, `T_Ranger_3_BaseColor` (deux variantes chacune), `_Normal`, `_ORM`, et la seule peau **sombre** des mains (`T_Regular_*_Dark_BaseColor`) ; 65 os, ceux des Universal Base Characters ; 600 à 6 300 triangles par pièce (bottes du rôdeur : 6 325). Le *Readme* du pack : « only the head of the model is required. Using the full body will result in clipping » (d'où le corps réduit à sa tête). Les autres familles (chevalier, noble, magicien… d'après des projets publics, non vérifié) sont dans la version *Source*. Formats FBX, glTF, OBJ (page de Quaternius) ; .blend dans la version *Source*. Fichiers à télécharger, d'après la page itch.io lue le 8 novembre 2026 : `Modular Character Outfits - Fantasy[Standard].zip` (263 Mo, prix libre, « Name your own price ») et `Modular Character Outfits - Fantasy[Source].zip` (688 Mo, 15 $ ou plus).

Autres pistes : la recherche n'a trouvé aucun autre pack libre (CC0 ou CC BY) fait pour ce squelette ; Kenney, OpenGameArt et Sketchfab n'ont pas été fouillés en détail (leurs personnages seraient à re-rigger, ce pack-ci non) ; Asset Store, Fab, Synty, Mixamo exclus. Détail : `eds-scratch/v294/CHOIX.md` (hors dépôt).

**À télécharger (navigateur)** :

1. Ouvrir <https://quaternius.itch.io/modular-character-outfits-fantasy>, suivre le bouton de téléchargement (prix libre : 0 accepté), télécharger **`Modular Character Outfits - Fantasy[Standard].zip`** (263 Mo, page itch.io). Ou bien le bouton **Download** de la page <https://quaternius.com/packs/modularcharacteroutfitsfantasy.html> (version gratuite).
2. (Fait par Damien le 8 novembre 2026.) Dézipper, puis copier **seulement `Exports/FBX (Unity)`** **et `Textures`** dans `D:\eclats-du-seuil\unity\Assets\Style\Quaternius\Outfits\` (créer le dossier `Outfits`). Ne pas copier les dossiers glTF, OBJ ni les projets Unreal ou Godot (des pièces en double).
3. Le pack gratuit contient « 60-70 % » du pack (page de Quaternius) ; la version **Source** (15 $ ou plus, page itch.io ; ou par Patreon) a tout. **Décision de Damien du 8 novembre 2026** : la version gratuite d'abord, l'achat décidé après l'essai ; en attendant, les familles absentes se complètent des autres (un garde sans armure de chevalier prend les pièces du rôdeur).

**Préparer** : menu **Éclats du Seuil → Préparer l'essai de style**. La ligne des corps humains finit par « vrais vêtements : prêts (N pièces : Peasant …, Ranger …, Knight … ; … coiffes, … capes ; … étoffes, peau des mains) » ou dit pourquoi ils ne le sont pas (« aucune pièce dans Assets/Style/Quaternius/Outfits », « il manque un haut, des bras, un bas ou des pieds »). Les pièces sont importées sans animation (elles prennent les os du corps, comme les coiffures) ; chaque maillage est reconnu à son nom (`HumanWardrobe.Classify` : famille, place, homme ou femme ; les niveaux de détail réduits, têtes, cheveux et corps nus du pack sont ignorés) ; une **étoffe partagée** par famille, corps et variante de texture (`Generated/Humains/Etoffe_…`), la peau des mains (`Peau_…`, d'après les textures « Regular » du pack) ; les corps réduits à **leur tête et leur cou** (`Tete_H`, `Tete_F`), portés sous les vêtements pour que rien ne traverse (sans eux : pas de vrais vêtements). Dans un fichier de plusieurs maillages, chaque maillage est une pièce à part, reconnue à son seul nom (un maillage au nom inconnu est ignoré). Un maillage dont le nom prolonge celui d'une pièce du même fichier (`Male_Ranger_Arms_Bracer`, `Male_Ranger_Body_Belt_1`) est posé avec elle (`HumanWardrobe.Pieces`) ; chaque pièce n'est prise qu'une fois (`Modular Parts` avant `Outfits`). Étoffes : seulement les cartes de couleur (« BaseColor », « Albedo », « Diffuse », « Color » ; jamais relief, ORM, rugosité, métal, opacité, brillance, détail), reliées au matériau de la pièce par la racine du nom (`MI_Peasant` ↔ `T_Peasant_2_BaseColor`, `HumanWardrobe.FabricStem`), avec leur relief (`T_Peasant_Normal`) : une pièce à plusieurs matériaux garde chacun le sien. Peau des mains : seulement les matériaux de peau connus (`MI_Regular_Male`, `MI_Regular_Female`) ; la peau sombre est celle du pack, **la peau claire en est tirée** par la préparation (`Peau_H_claire.png`, `Peau_F_claire.png` : chaque canal multiplié par le rapport des peaux claire et sombre des Universal Base Characters).

**Les tenues** (`HumanWardrobe.Plan`, testé ; la graine des traits du corps reste l'identifiant seul, le rôle choisit la tenue, l'identifiant ses variantes). Chaque métier demande ses familles dans l'ordre ; **avec la version gratuite**, une famille absente laisse sa place au rôdeur puis au paysan, et le métier se reconnaît à sa **teinte** (une seule par métier), à ses accessoires et à son usure :

| Qui | Tenue |
|---|---|
| Paysans, paysannes | pièces de paysan, teintes de lin, saule, rouille, guède ; chapeau de paille l'été (un sur trois, s'il y en a un : pas dans la version gratuite) |
| Forge (Maëlle, l'armurier, l'apprentie) | haut et bas de paysan, bras (avec brassard) et bottes de rôdeur, teinte **cuir**, tablier s'il y en a un ; jamais de manteau (le feu tient chaud) |
| Boulanger, épicière, aubergiste | paysan avec tablier (s'il y en a un) ; les jours de fête, le drap noble |
| Marchand aisé (Renart), intendant, maîtresse | pièces de noble, chapeau une fois sur deux ; un cercle les jours de fête ; version gratuite : paysan **prune**, habits neufs |
| Gardes | armure de chevalier, casque sept fois sur dix (moins l'été, jamais le casque à cornes), **épaulières toujours**, gorgerin l'hiver ; version gratuite : rôdeur **bleu de la garde** avec épaulières, tête nue |
| Capitaine | armure, **épaulières au lion**, cape souvent ; drap noble les jours de fête |
| Sentinelles | haut, bras et bottes de rôdeur, jambières de chevalier, épaulières ; **rouge** des sentinelles |
| Clergé (Albe, le prêtre, le doyen) | robe de magicien ; chapeau pour le doyen et les jours de fête, sinon capuche une fois sur deux ; version gratuite : paysan en **laine claire**, capuche de moine (celle du rôdeur) |
| Rôdeurs | rôdeur **vert de forêt**, capuche sept fois sur dix, épaulières une fois sur deux |
| Bandits, déserteurs | rôdeur **usé**, teinte de nuit ou de cuir, capuche presque toujours, épaulières (piquées si elles existent) parfois |
| Héros (s'il prend un corps humain) | chevalier, épaulières au lion, cape une fois sur deux, visage découvert |

- **Saisons** (**décision de Damien du 8 novembre 2026** : la saison des tenues suit la saison du jeu ; réglage **Human Season** du catalogue, *Auto* : `HumanBodies.GameSeason`, posée par le calendrier du jeu, **le printemps tant qu'il n'y en a pas** ; le calendrier de V2.10 la branchera ; les autres valeurs la forcent pour l'essai) : l'hiver, une cape pour presque tous et une capuche pour plus d'un sur deux ; l'automne, une cape pour un sur trois ; l'été, ni cape ni capuche. **Pluie** (bruine, averse, orage, au moment où le villageois apparaît) : les capuches se lèvent.
- **Fête** (réglage **Human Festival**, ou `HumanBodies.Festival` posé par les fêtes du bourg à venir) : couleurs de fête (or, garance, bleuet, safran), habits neufs, drap noble pour les marchands et un paysan sur trois.
- **Usure selon le statut** : neuve pour les gens aisés, le clergé et le héros ; usée (couleur passée et brunie, sans lustre) pour les bandits, les déserteurs, la veuve ; de l'une à l'autre chez les paysans.
- **Couleurs** : la texture du pack (une de ses trois variantes) multipliée par une teinte du métier (bleu de la garde, rouge des sentinelles, laine claire du clergé, prune des marchands…), une copie partagée par matériau, teinte et usure (jamais une par personnage).
- Sous une capuche ou un casque, pas de coiffure ; sous un chapeau, une couronne ou un cercle, une coiffure rase (les cheveux longs, les chignons et la raie traverseraient) ; la barbe reste.
- **Téléphone** : une seule pièce facultative posée par personne (la coiffe d'abord, puis la cape, les épaulières, le col, le tablier ; une coiffe absente du pack ne prend pas la place des épaulières). Estimation (non mesurée) : par personne, 5 à 9 maillages animés sur téléphone (tête, coiffure, barbe, 4 pièces avec ceintures et brassard, une facultative) et jusqu'à 12 sur ordinateur, contre 2 ou 3 avec les tenues peintes ; triangles d'un paysan habillé ≈ 6 600 (homme : haut 2 588, bras 3 560, bas 752, pieds 1 726… moins que les 12 566 du corps entier), d'un rôdeur ≈ 16 000 (ses bottes : 6 325) plus la tête ; au bourg sur téléphone (14 / 3 ≈ 4 villageois et les PNJ en vue, une dizaine de corps), de l'ordre de 60 à 90 rendus animés au lieu de 25. À mesurer sur le Note8 (§ 19.10).
- **Repli** : réglage **Human Clothes** décoché, aucune pièce, une pièce obligatoire (haut, bras, bas, pieds) absente pour ce corps, un os d'une pièce obligatoire introuvable sur le corps, ou la tête seule du corps non faite : **la tenue peinte de V2.9.2**, entière (jamais un corps nu ni à moitié habillé). Une pièce facultative (coiffe, cape, épaulières, col, tablier) qui ne s'attache pas est simplement omise : le reste de la tenue est porté. Sans corps humains prêts : les modèles d'avant.

Limites : **rien n'a été vu dans Unity** (compilation contre les bouchons de l'API, tests de la logique sur les vrais noms des fichiers, FBX lus par Claude hors d'Unity) ; **les os des pièces correspondent par leur nom à ceux des Universal Base Characters** (`Head`, `neck_01`… : à confirmer dans Unity ; sinon la tenue peinte revient) ; la version gratuite n'a que le paysan et le rôdeur (gardes et clergé s'en distinguent par la teinte et les accessoires) ; un col large peut laisser voir le bas du cou ; le tablier n'existe peut-être pas dans le pack (rien n'est alors posé) ; la tenue est choisie quand le villageois apparaît (une averse qui commence ne relève pas les capuches de ceux qui sont déjà là, une saison qui change n'habille que ceux qui apparaissent ensuite) ; les pièces ne sont ni fusionnées ni simplifiées au loin (à faire si l'essai sur téléphone le demande).

### Vérifier l'essai (sous-lot V2.9.3)

But : savoir **en un clic** si tout est prêt. Menu **Éclats du Seuil → Vérifier l'essai** (aussi lancé tout seul par **Préparer et lancer l'essai**). Il ne change rien au projet, **sauf le rapport** (ignoré par git ; un test refuse tout autre appel d'écriture dans le vérificateur) : il regarde et écrit ce rapport dans `unity/Assets/EdS/VERIFICATION_ESSAI.md`, dans la Console et, **seulement s'il y a de l'orange ou du rouge**, dans une fenêtre (« Vérification de l'essai », boutons « Relancer la vérification » et « Ouvrir le fichier du rapport ») ; tout vert, la Console dit « ✅ tout est prêt » (**décisions de Damien du 8 novembre 2026** : cette règle, et le rouge réservé aux vrais blocages listés plus bas).

**Dans « Préparer et lancer l'essai »** : la **base** (Unity, rendu, shaders, compilation, paquet, données, dossier `Assets/Style` : tout ce qui peut bloquer) est vérifiée d'abord ; s'il y a du rouge, le rapport s'ouvre et Unity demande « Lancer quand même ? ». La **suite** (scène, réglages de build, catalogue, ressources) est vérifiée une fois la préparation faite, en reprenant la base : une seule passe de chaque, les données ne sont chargées qu'une fois.

**Ce qu'il regarde** :

- **Unity et rendu** : la version de Unity (comparée à `ProjectSettings/ProjectVersion.txt`, même série attendue), le rendu URP actif, l'image opaque de la scène (distorsion des failles, eau), les shaders du jeu (`EdS/Echo`, `EdS/Faille`, `EdS/Eau`, `EdS/Herbe`, `EdS/Feuillage`, `EdS/Particule`, `EdS/Annonce` : trouvés et pris en charge), les ressources de TextMeshPro ;
- **projet** : la compilation des scripts, le paquet `com.eclats.core` et ses sept assemblées, la scène de démarrage et sa place en tête des réglages de build, les **données JSON** (chargées par le jeu lui-même, `AdventureSession.Load`, son validateur, sans lire ni écrire de sauvegarde) ; un loup ou un sanglier de l'Asset Store n'est compté que s'il passe le même filtre que la préparation (matériaux URP, modèle animé derrière lui) : sinon il est signalé en orange et c'est le fichier suivant qui compte, le dossier `Assets/Style` et le catalogue de l'essai ;
- **chaque ressource attendue** : le meilleur modèle par bête et ses replis (le héros, les quinze bêtes des tableaux ci-dessus), avec le contrôle de l'import (animations « Legacy » réglées par la préparation, animations présentes, taille plausible) ; les corps humains (deux corps, deux bibliothèques d'animations, import Humanoid et **avatar valable**, animations renommées, quatre peaux, cinq coiffures et la barbe) ; les **vrais vêtements** de la V2.9.4 (pack *Modular Character Outfits - Fantasy* dans `Assets/Style/Quaternius/Outfits` : pièces reconnues par `HumanWardrobe.Pieces` comme le fait la préparation, prêts si haut, bras, bas et pieds sont couverts — règle partagée `EssaiManifest.OutfitReady` —, sinon repli sur les tenues peintes ; pièces Peasant et Ranger, étoffes, peau des mains, import « Generic » sans animation) ; les 40 bruitages, 8 musiques et 15 ambiances (comme la préparation, le premier fichier de la liste qui se charge comme un son ; ceux qui ne se chargent pas sont signalés) ; le ciel, les sols, les chemins, les champs et les matières des bâtiments.

**Le résumé** (en haut de la fenêtre et du fichier) : **✅ prêt** ; **⚠️ prêt avec replis** (l'essai se lance ; la liste dit ce qui prend un repli : formes simples, son fait par le code, fichier pas encore préparé…) ; **❌ bloquant** (une phrase simple par problème : quoi faire). Chaque ligne orange donne **le nom du fichier et le dossier exact** où le déposer (le meilleur d'abord) ; un fichier rangé dans un autre sous-dossier de `Assets/Style` compte quand même (seul son nom est comparé). Dans la fenêtre, les symboles deviennent « OK », « REPLI », « BLOQUANT » en couleur. **Bloquant** : rendu URP absent, scripts en erreur, paquet introuvable ou non compilé, données refusées, dossier `Assets/Style` absent ; tout le reste a un repli. Si la vérification du lancement trouve un problème bloquant, Unity demande « Lancer quand même ? ».

**Une seule liste** : les ressources attendues sont dans `src/EdS.Runtime/EssaiCheck.cs` (`EssaiManifest`), reconnues par les mêmes règles que la préparation (`StyleRules.Candidates`, `PickSound`, `MusicFiles`, `AmbienceFiles`, `HumanLooks`) ; la préparation y lit ses listes de sons et les noms des corps. Le test `V293VerificationTests` lit les scripts : chaque case cherchée par `EdsStyle`, chaque shader cherché par le jeu, chaque coiffure prise par `EdsHumans` doit être dans la liste, et les fichiers de chaque bête doivent sortir dans l'ordre où la préparation les choisit.

Limites : rien n'a été vu dans Unity (compilation contre les bouchons de l'API seulement) ; la taille d'un modèle est lue sur ses maillages sans le poser dans la scène (approximative : seule une échelle cassée, nulle ou de plus de 50 m, est signalée) ; le vérificateur ne compile pas les shaders lui-même (il dit seulement si Unity les trouve et les prend en charge) ; les personnages de Mixamo des PNJ (dossiers par personnage) ne sont pas listés un à un ; les noms exacts des sons ne sont pas imposés (le rapport donne le mot que le nom doit contenir).

### Essai V2.11 : la 5e vague branchée

Liste partagée : `src/EdS.Runtime/Wave5.cs` (préparation `EdsWave5`, jeu `Wave5View`, vérificateur : section « 5e vague »). Chaque rôle a ses fichiers du meilleur au repli, reconnus par leur **nom** (dans n'importe quel dossier) ; un fichier absent ne change rien (formes simples, ancien modèle, son d'avant). Réglages de la conversion appliqués par le jeu sur ses copies des matériaux : transparence découpée (corbeau animé, foin, toiles), lueur (menhirs, cristaux, portail, feu follet), teinte des modèles sans texture (bannières, farine, fantôme), modèles qui flottent (liche, chauve-souris), squelette de one_boy découpé en cinq clips (`Wave5.SkeletonCuts`), lourds jamais sur téléphone (tours en ruine, guirlande, demi-cape, gambison, marché).

- **Branché** : grand loup d'emptypen2477 pour Croc-Gris et le loup blanc (`Wave5.IsDireWolf` ; les autres loups gardent roo3d) ; corbeau animé (envol et vol) devant l'ancien ; Galeran en chevalier à la lance (ou roi), sinon formes simples avec le heaume ; masse, haches, épée en main (prise mesurée par la préparation, réglable : *Grip Axis*, *Grip Sign*) et demi-cape ; menhirs sur les pierres du Seuil, cristaux et feu follet au cœur, portail autour des failles ; four de Firmin, farine, vitrine (pains de Megascans d'abord), poires de Bertille, épouvantail, foin, charrette, guirlande et bannières quand *Human Festival* est coché ; intérieurs de `PolyHaven/Interieurs2` et `PolyHaven/Cuisine` ; gestes de métier (`Mixamo/Metiers`, Humanoid) ; musiques *Song of the Forge* (forge) et crypte ; nappes meule, fête, crypte ; braises du four en son 3D ; icônes de CraftPix.
- **Prêt** (lieu ou créature absents des Vallons) : araignées, rat, chauve-souris, squelettes, liche, fantôme, troll, ogre, golem, loup-garou, sorcière, prêtre, ouvrière, arbalète, dague, gambison, crypte et donjon (cercueils, os, crânes, autel, stèles, torches, kits), fontaine, lanterne, marché, champignons.
- **Décisions de Damien du 9 novembre 2026** : le pont de pierre de JooL remplace le pont cintré (repli sans le modèle) ; les tours en ruine aux ruines, sur ordinateur seulement.
- **Non branché** : interfaces de Kenney et de Lamoot (style plat, loin des « Fragments du Seuil »).
- **Hors dépôt** : CraftPix (Asset Store) et Megascans (Fab) ; manifeste écrit par la préparation dans `Assets/Style/Generated/LICENCES_ASSET_STORE.md`.

### Essai V2.12 : les packs de l'Asset Store

Liste partagée : `src/EdS.Runtime/AssetStore.cs` (même forme que la 5e vague : rôles ajoutés à la fin de `Wave5Role`, préparation `EdsWave5`, jeu `Wave5View` et `WorldMarkers`, vérificateur : sections « Packs de l'Asset Store »). Les packs sont importés par Damien **à la racine de `Assets`** (pas dans `Assets/Style`) et ne vont **jamais** dans le dépôt (licence standard de l'Asset Store) : seuls leurs chemins sont ici. Un prefab est reconnu par la **fin de son chemin** (dossier du pack et nom), pour que des noms courts (« Wall », « Tent », « Bread1 ») ne soient jamais pris ailleurs ; le dossier HDRP de RPG Food Props n'est jamais lu.

- **Branché** : vitrine du fournil (LUMI d'abord, puis Megascans, Sketchfab, Poly Haven ; l'étal de RPG Food Props sert de table s'il manque celle de Poly Haven) ; étal de Bertille (table garnie, caisses garnies) ; étal sous tente au bourg les jours de fête (ordinateur seulement) ; `WorldMarkers.MarketStall` sert aussi au jour de marché de la V2.10 (étal près de Lison) ; forge (enclume, établi, présentoir d'armes, bac, tonneau) à chaque atelier ; roue à eau sur la rive la plus proche du moulin (ordinateur seulement) ; abri à bêtes (ordinateur seulement), rouet, seau et souche au hameau ; tonneaux, seau, caisses, échelle, charrette à bras et souche au village et au bourg, charrette au bourg ; deux tentes et une caisse au camp des rôdeurs.
- **Intérieurs** : tonneau, seau, pots, vases, chopes, bols, tables des packs, **en repli seulement** (une sorte que les intérieurs de Poly Haven ou de Sketchfab n'ont pas).
- **Interface** (décision de Damien du 9 novembre 2026 : **la pierre**) : les grandes fenêtres (livre : sac, boutique, dialogue ; forge, voyage, réglages) prennent la **planche de pierre** de Fantasy Wooden GUI (`UiKit.WindowSprite`) ; les petits cadres (infobulle, avis, aide, quête) gardent la dalle du jeu. La pierre, sombre, garde lisibles le texte clair et les filets d'or des « Fragments du Seuil » ; le parchemin reste en option (`Gui Board Kind` = Parchment), Off rend la dalle du jeu ; `Gui Border Fraction` règle les bords gardés entiers (part du plus petit côté de l'image) ; les boutons en bois, plus cartoon, ne sont pas pris.
- **Sons** : Basic RPG Sounds seulement **en repli** d'un bruitage qui n'a aucun fichier chez Damien, et seulement les sons au nom médiéval (lames, armures, bois, pièces, potions, pas…) sans mot arcade ou moderne (`AssetStore.ModernWords` : bumper, d-pad, pistolet, explosion, laser…).
- **Icônes de CraftPix** : chemin réel `Assets/Fantasy RPG Icons Pack/Asset/<Catégorie> Icons/{Background,No Background}/` ; la version **sans fond** d'abord ; une pièce d'armure sans icône à son nom prend la catégorie « Armor Icons ». La préparation et le vérificateur disent combien d'objets sont reliés.
- **Décor lointain** (décision de Damien du 9 novembre 2026) : quelques maisons, la taverne et le moulin du pack de village au-delà du bord de l'aire de jeu (près du hameau, du village, du bourg et des champs), tournés vers elle, sur ordinateur seulement ; les maisons de Sketchfab et le moulin de Tim0 restent.
- **Marchand venu de loin** (décision de Damien du 9 novembre 2026) : tomates, oranges, pastèques et citrouilles réservées à l'étal exotique de **Maître Anseau, le colporteur** de la V2.10 (`Wave5Role.ExoticFruit`, `WorldMarkers.ExoticStall`), jamais sur les étals ordinaires ; affichage seulement (ses offres restent celles des données).
- **Fêtes de la V2.10** : guirlande, bannières, étal sous tente, étal de Lison et étal du colporteur sont posés une fois et montrés seulement pendant une fête (`AdventureSession.Festive`, ou le réglage « Human Festival » du catalogue).
- **Prêt** (hors du catalogue tant que rien n'est posé : rien ne part dans le jeu construit) : bâtiment de forge et armes posées du pack de village, château modulaire (tours, murs, ponts, portes, maisons), donjon modulaire (murs, dalles, arches, torches, rambardes), armures modulaires de SopaDopa (homme, femme ; 1,3 Go : ordinateur seulement).
- **Téléphone** : la construction pour Android ou iOS retire du catalogue, le temps de la construction, tout ce qui est « jamais sur téléphone » (`EdsPhoneBuild`) : ces modèles ne pèsent rien dans l'APK (V2.11 comprise : grand loup, demi-cape, pont de pierre, tours en ruine, guirlande).
- **Réglages** : positions et tailles estimées sans Unity ; chaque objet se règle dans le catalogue (5e vague → Scale, Yaw, **Offset**, gardés d'une préparation à l'autre).
- **Hors dépôt** : le manifeste `Assets/Style/Generated/LICENCES_ASSET_STORE.md` a une ligne par pack (dossier, usage, fichiers pris).

### PC modeste (sous-lot V2.12.4)

Essai de Damien du 9 novembre 2026 : « System out of memory » (MemoryLabel Texture, `d3d11 failed to create 2D texture` 2048, erreur 8007000e, ALLOC_GFX ~1,9 Go) sur son PC (4 Go de RAM, GTX 470 à 1224 Mo, Direct3D 11) : les textures 2K/4K (Poly Haven, Megascans, packs de l'Asset Store) dépassent sa mémoire vidéo.

- **Règle partagée** `src/EdS.Runtime/MachineTier.cs` (testée : `V2124PcModesteTests`) : téléphone → `Phone` ; sinon **PC modeste** si mémoire vidéo < 3072 Mo ou mémoire < 6144 Mo, sinon `Full` (une mémoire inconnue, 0, ne compte pas). Limite de mipmaps automatique : 0 sur téléphone (inchangé) et sur PC complet ; sur PC modeste 2 (quart) si mémoire vidéo ≤ 1536 Mo ou mémoire ≤ 4096 Mo, sinon 1 (moitié).
- **Jeu** `unity/Assets/EdS/Game/DeviceQuality.cs` : au démarrage (`EdsGame.Start`), `QualitySettings.globalTextureMipmapLimit` selon le réglage du joueur. L'ancien réglage « Qualité des textures : auto / pleine / moitié / quart » (`eds.textures`) est remplacé par le réglage « Qualité » (voir plus bas).
- **Ressources lourdes** : sur PC modeste, celles « jamais sur téléphone » (`Wave5Fix.NotOnPhone`, 5e vague et Asset Store) ne se montrent pas, comme sur téléphone (`StyleCatalog.Shown` teste `DeviceQuality.Light`) ; l'ancien rendu reste. Le calcul hors champ des corps animés est coupé aussi.
- **Vérifier l'essai** : ligne « Machine et textures » (classe, mémoires, limite appliquée).
- **Limite** : les modèles écartés restent référencés par le catalogue (seule la construction pour téléphone les retire, `EdsPhoneBuild`) ; leurs textures peuvent donc encore être chargées ; la limite de mipmaps réduit toutes les textures, elle. Dans l'éditeur, la vue Scène garde ses propres textures.

### Réglage « Qualité » forcée (21 novembre 2026)

Demande de Damien : graphismes trop bas sur son PC (1 224 Mo de mémoire vidéo, 4 Go de RAM), que le jeu classe en PC modeste (textures au quart, 1 case de détail, brume à 900 m, ressources lourdes écartées). Il peut maintenant forcer le niveau.

- **Où** : menu **Échap → Réglages**, bouton « Qualité » (à la place de « Textures »), et rangée « Qualité » des réglages de l'écran titre. Chaque clic : **Automatique** (par défaut, la détection du sous-lot V2.12.4) → **Basse** → **Moyenne** → **Haute** → Automatique.
- **Règle partagée** `MachineTier.Level` (`src/EdS.Runtime/MachineTier.cs`, testée : `QualiteForceeTests`) :

  | Réglage | Classe utilisée (cases, brume, arbres, images) | Ressources lourdes | Textures |
  |---|---|---|---|
  | Automatique | détectée | selon la détection | selon la détection |
  | Basse | PC modeste (un téléphone reste téléphone) : 1 case de détail, brume 900 m | écartées | quart (limite 2) |
  | Moyenne | PC complet (un téléphone reste téléphone) : 2 cases de détail, brume sur toute la région | écartées | moitié (limite 1) |
  | Haute | PC complet | montrées | pleines (limite 0) |

- **Quand** : depuis la V2.99 (essai joué du 3 décembre 2026, défaut 1 : chaque cran figeait le PC de Damien 40 à 70 s), **tout** le réglage, textures comprises, est lu une fois au lancement (`DeviceQuality.Session`) et ne change qu'en **relançant le jeu** (le fermer et le rouvrir) : un clic ne recharge plus rien. Le bouton le dit sur la même ligne (« Qualité : haute · au redémarrage ») tant que le niveau de la partie diffère du réglage ; à l'écran titre, l'aide sous le menu explique l'automatique et avertit sur une petite machine (au menu de pause, « · peut ralentir »).
- **Avertissement** : en Moyenne ou Haute sur un téléphone ou un PC modeste (dont le PC de Damien), le bouton ajoute « · peut ralentir sur cette machine ».
- **Retenu** : `PlayerPrefs` `eds.qualite` (0 automatique, 1 basse, 2 moyenne, 3 haute ; autre valeur : automatique), comme la luminosité. L'ancienne clé `eds.textures` n'est plus lue : le réglage repart sur Automatique.
- **Vérifier l'essai** : la ligne « Machine et textures » dit le niveau forcé (« qualité forcée : haute (réglages d'un PC complet), peut ralentir sur cette machine ») ; « Chargement par cases » suit le réglage.
- **Limite** : aucun format ne change (préférence locale seulement). Moyenne ou Haute sur un PC à 1 224 Mo peut redonner le « System out of memory » du 9 novembre : revenir en Automatique ou Basse depuis l'écran titre.

### L'atelier : nos propres bâtiments (sous-lot V2.17)

Décision de Damien du 9 novembre 2026 : « créer nous-mêmes les modèles 3D ». Claude les construit par script Blender ; ils sont au projet (tous droits réservés, comme le dépôt) et **suivis par git**, contrairement à `Assets/Style`.

- **Rangement** : `unity/Assets/EdS/Modeles/Batiments/<obstacle>/<nom>.fbx`, avec `<nom>_couleur` (albédo, `.jpg` ou `.png`, jusqu'à 4096) et `<nom>_normale` (normal map, espace tangent, convention OpenGL comme Blender, `.png` ou `.jpg`). Le dossier dit l'obstacle (`TownModels.OwnBuildingOf`, testé : `V217AtelierTests`). Premier modèle : `maison2/boulangerie_firmin.fbx` (boulangerie de Firmin, Vallons).
- **Conventions du modèle** : mètre, échelle 1 ; pivot au centre de l'emprise des murs, au sol (rien dessous) ; façade (porte) vers **+Z dans Unity** (dans Blender : façade vers −Y, export FBX « Forward −Z, Up Y », `bake_space_transform`) ; Unity lit le FBX en changeant le signe de x : la droite de la façade vue de dehors (+X de Blender) est −x dans le repère du modèle ; pied visé dans l'emprise (14,5 × 11 m pour `maison2`) plus 6 % ; **un seul matériau** (son nom est libre).
- **Préparation** (« Préparer l'essai de style », `EdsStyle.OwnBuildings`) : pied mesuré comme pour Sketchfab (`Foot`) ; la normale en type *Normal map* ; taille d'import gardée (4096, réglée par fichier ; le mode PC modeste réduit déjà en global) ; matériau URP Lit `Assets/Style/Generated/<nom>.mat` (`_BaseMap`, `_BumpMap`, `_NORMALMAP`, brillant 0,15) ; la matière du FBX remappée vers lui puis réimport. Relançable sans risque ; sans dossier, rien. Note « Bâtiments de l'atelier » dans le rapport. `EdsMaterialRepair` ne touche pas à ces modèles.
- **Pose** (`SpaceView.OwnBuilding`) : avant Sketchfab, façade verrouillée vers la porte, **jamais en miroir** (l'enseigne peinte se lirait à l'envers), échelle 1 depuis la V2.18 (`TownModels.OwnFit`, avant : `TownModels.Fit`), **posé à son pivot** (au sol par convention ; une partie enterrée, comme le cul-de-four de la boulangerie, ne relève pas le bâtiment, revue Codex de la PR #136) ; mêmes occulteurs et boîtes de caméra (`PlaceModel`, commun avec `ModelBuilding`). Sans modèle de l'atelier, la suite reste (Sketchfab, puis le bâtiment fait par le code).
- **Enseigne, lanterne, cheminée** : le modèle porte les siennes. Pour un bâtiment de l'atelier posé, le code ne fait plus le maillage de l'enseigne (`ShopsView`) ni celui de la lanterne ; il garde la **lumière** de nuit : sur la lanterne du modèle si elle est connue (V2.18, `TownModels.OwnLantern` : boulangerie x −1,3, y 1,94, z 5,9), sinon à 0,4 m à droite de la porte, 2,2 m de haut, 0,4 m devant l'emprise (`TownModels.OwnDoorLantern`). La fumée du fournil sort de la cheminée du modèle (`TownModels.OwnChimney` : boulangerie x −4,9, y 7,45, z −2,05 dans le repère du modèle depuis la V2.18, placée par `TownModels.OwnPoint` avec le pied mesuré `BuildingLook.Offset`) ; un modèle sans cheminée connue n'a pas de fumée faite par le code. Un nouveau modèle à cheminée s'ajoute dans `OwnChimney`.
- **Les `.meta` ne sont pas suivis** (règle `*.meta` du dépôt) : le remap et le matériau sont refaits par le menu sur chaque poste.
- **V2.18, nouvelle boulangerie de Firmin** : modèle Blender **validé par Damien le 10 novembre 2026** (atelier `Boulangerie_Firmin`, scripts de construction gardés hors du dépôt pour l’instant (atelier `Eclats_du_Seuil_AssetLab/Boulangerie_Firmin`), à verser dans une PR séparée ; `scripts/atelier/` contient encore ceux de la V2.17). Version de jeu : le **LOD1 cuit** (619 triangles, un seul matériau, atlas couleur `.jpg` et normale `.png` en 2048), recentré à l'export (`export_jeu.py` : X − 7,25, Y − 5,5, sol à 0 ; le dôme du four ne descend plus sous terre). **Pose à l'échelle 1** (décision technique du 10 novembre 2026, prise pour Damien : une échelle non uniforme déformerait portes et pains) : `TownModels.OwnFit` ne fait que tourner le modèle vers la porte et poser son pivot (centre du pied des murs) au centre de l'emprise, sans `Fit` ; `OwnChimney` et `OwnLantern` sont placés par `TownModels.OwnPlace`. Les débords (rives du toit, potence de l'enseigne, appentis du four ; pied mesuré 15,70 × 12,94 m pour 14,5 × 11) sortent de l'emprise : c'est voulu. Damien autorise à **remplacer directement** les prochains bâtiments de l'atelier par leur nouveau modèle validé, sans repasser par une étape intermédiaire. Tests : `V218BoulangerieTests`.
- **V2.19, auberge et chapelle des Vallons** : modèles Blender de l'atelier (`Auberge`, `Chapelle`), remplacement direct autorisé par Damien. Versions de jeu : le **LOD1 cuit**, un seul matériau, recentré sur le **pied des murs** (sans débords), sol à 0 : `auberge/auberge_vallons.fbx` (1 282 triangles ; corps et abri X 0 – 11,50, Y 0 – 8,00 : X − 5,75, Y − 4,00) et `chapelle/chapelle_vallons.fbx` (1 004 triangles ; nef X 0 – 7,20, Y 0 – 12,50 : X − 3,60, Y − 6,25). Couleur `.jpg` en 2048, **normale `.png` réduite à 1024** (en 2048 elle passait 5 Mo). Portes : auberge au milieu du grand côté sud (12 m), chapelle au milieu du petit côté nord (8 m), comme les façades des modèles ; à l'échelle 1, les bancs de l'auberge et le muret du parvis de la chapelle dépassent un peu de l'emprise vers le chemin (moins de 0,5 m). Fumée : seulement la cheminée C2 de la **cuisine** de l'auberge (`OwnChimney` : x −1,65, y 13,45, z −2,0), quand l'auberge est ouverte (`AdventureSession.KitchenChimneys`, jamais de cheminée devinée sans modèle) ; lumière sur sa **lanterne au-dessus de la porte** (`OwnLantern` : x 0, y 3,25, z 4,55). La chapelle n'a ni cheminée ni lanterne : sa lumière de porte reste celle de `OwnDoorLantern`. `KindOfModel` ne donne plus de genre Sketchfab à un modèle de l'atelier (le dossier `auberge`). Tests : `V219AubergeChapelleTests`.
- **V2.20, épicerie de Bertille** : modèle Blender de l'atelier (`Epicerie`, d'après la fiche technique et la décision de Damien du 10 novembre 2026 : meules de fromage, tresses d'ail et d'oignons, tonneau de sel, pots de miel, sacs d'épices, passage central libre), remplacement direct autorisé, posé sur l'obstacle `maison4` (12 × 13 m, porte `porte_epicerie` au milieu du côté nord). Version de jeu : le **LOD1 cuit** (1 291 triangles, un seul matériau), recentré sur le **pied des murs** (corps X 0 – 10,80, Y 0 – 9,40 : X − 5,40, Y − 4,70), sol à 0 : `maison4/epicerie_vallons.fbx`, couleur `.jpg` en 2048, normale `.png` en 1024. **Échelle 1, `OwnFit`** : la façade (avec l'auvent marchand et l'enseigne « Épicerie ») regarde la porte du jeu ; la porte du modèle tombe dans son axe, à z −9,80 (2,8 m avant la porte du jeu, à z −7) ; l'auvent et les sacs de grain dépassent de 0,24 m l'emprise vers la porte, c'est voulu. **Pas de fumée** : l'épicière n'a ni fournée (`Chimneys`) ni cuisine de service (`KitchenChimneys`, réservé aux auberges), donc rien dans ses horaires ne justifie un feu ; `OwnChimney` reste nul (cheminée du modèle à X 8,90, Y 4,70, sommet 11,55, si Damien veut un feu d'âtre plus tard). **Pas de lanterne** dans le modèle (la fiche n'en prévoit pas) : `OwnLantern` reste nul, la lumière de nuit est celle d'`OwnDoorLantern`. Aucun code du jeu ne change. Tests : `V220EpicerieTests` (dont l'orientation sur les vraies données de zone). Le test de la cuisine de l'auberge (`V219AubergeChapelleTests`) fixe désormais l'heure du monde et attend des valeurs écrites en dur (fumée à 00:30, rien à 03:00, fumée à 06:00).
- **V2.21, herboristerie de Sauge et épicerie retouchée** : modèle Blender de l'atelier (`Herboristerie`, remplacement direct autorisé), posé sur l'obstacle `maison7` (6,5 × 6,5 m, porte `porte_herboristerie` au milieu du côté **ouest**, vers le chemin des champs). Version de jeu : le **LOD1 cuit** (1 066 triangles, un seul matériau, plantes cuites dans l'atlas), recentré sur le **pied des murs** (X 0 – 4,50, Y 0 – 5,20 : X − 2,25, Y − 2,60), sol à 0 : `maison7/herboristerie_sauge.fbx`, couleur `.jpg` en 2048, normale `.png` en 1024. **Échelle 1, `OwnFit`** : la façade (enseigne « Sauge ») regarde la porte du jeu ; la porte du modèle tombe dans son axe, à x −57,35 (1,65 m avant la porte du jeu, à x −59) ; le **jardin** (plates-bandes à droite de la maison vue de dehors, donc au sud) dépasse l'emprise de 0,65 m vers −z, sur une place libre (testé : aucun obstacle, chemin loin). **Lanterne** : `OwnLantern` (x −1,05, y 1,925, z 2,82) ; décision de Damien du 10 novembre 2026, Sauge reste ouverte jour et nuit et sa lanterne reste allumée : `TownModels.OwnLanternAlwaysLit` la marque, et `SpaceView.Night` lui garde sa lumière à pleine force le jour (`TownModels.LanternLevel`), quand elle est parmi les huit lanternes les plus proches de la caméra. **Pas de fumée** : ni fournée, ni cuisine, ni âtre décidé (`OwnChimney` nul ; cheminée du modèle à x 0, y 6,05, z −1,60). **Épicerie** (décision de Damien du 10 novembre 2026 au soir) : nouveau modèle avec une **lanterne** de fer forgé sous l'auvent, à droite de la porte (console à X 6,75 dans Blender, hors du passage X 4,40 – 6,40), LOD1 de 1 319 triangles ; `OwnLantern` (x −1,35, y 1,99, z 5,00), allumée la nuit ; **feu d'âtre** pendant les heures d'ouverture : `AdventureSession.KitchenChimneys` donne aussi les épiceries (genre `grocer`, identifiant `atre/…`, allumé quand la boutique est `Open` : de 5 h à 22 h, sauf le jour de repos), et `OwnChimney` (x −3,50, y 11,55, z 0, le mitron sur le faîtage) ; `ShopsView` ne devine une cheminée que pour un fournil (`cheminee/…`). Atelier : `toit_deux_pans()` ne pose plus les planches de rive des deux pans dans le même plan (bande noire au faîtage), correction reprise de l'herboristerie ; versions de jeu de l'auberge et de la chapelle inchangées (écart de 4 mm, invisible sur le LOD1). Tests : `V221HerboristerieTests` (dont l'orientation sur les vraies données de zone et l'âtre à heure fixe, valeurs écrites en dur) ; `V219AubergeChapelleTests` et `V220EpicerieTests` adaptés.
- **V2.22, mercerie de Margot, maison de la Guilde, feu de tisanes de Sauge** : modèles Blender de l'atelier (`Mercerie`, `Guilde`), remplacement direct autorisé. Versions de jeu : le **LOD1 cuit**, un seul matériau, recentré sur le **pied des murs**, sol à 0, couleur `.jpg` en 2048, normale `.png` en 1024 : `maison1/mercerie_vallons.fbx` (807 triangles ; corps X 0 – 6,40, Y 0 – 5,80 : X − 3,20, Y − 2,90) et `maison6/guilde_vallons.fbx` (972 triangles ; corps X 0 – 13,20, Y 0 – 10,00 : X − 6,60, Y − 5,00). **Échelle 1, `OwnFit`**, orientation testée sur les vraies données de zone : la mercerie (`maison1`, 7 × 6,5 m, porte `porte_mercerie` au milieu du côté nord, −z) a sa porte P1 dans l'axe, à z 4,35 (porte du jeu à z 3) ; la Guilde (`maison6`, 14 × 13 m, porte `porte_guilde` au milieu du côté sud, +z) a sa porte principale dans l'axe, à z −8,50 (porte du jeu à z −6) ; son **perron** (3,20 × 2,60 m) sort de l'emprise vers la porte et s'arrête à z −5,90, 0,10 m au-delà du point de la porte : c'est voulu (place libre, grand-rue ouest à plus de 2 m). **Lanterne** de la mercerie : `OwnLantern` (x −0,80, y 1,925, z 3,12 : à 0,80 m à droite de la porte), allumée la nuit ; la Guilde n'en a pas (fiche : blason et bannières seulement), sa lumière reste celle d'`OwnDoorLantern`. **Pas de fumée** pour elles : la mercière n'a aucun feu dans son métier, et la Guilde n'a ni boutique, ni heures, ni âtre dans les données (`OwnChimney` nul). **Sauge** (décision de Damien du 10 novembre 2026 au soir) : un **feu de tisanes**, fumée **légère et permanente** sur la cheminée de l'herboristerie (fiche : X 2,25, Y 4,20, sommet 6,05 ; `OwnChimney` x 0, y 6,05, z −1,60) : `AdventureSession.KitchenChimneys` donne aussi les herboristeries (genre `herbalist`, identifiant `tisane/…`, allumé à toute heure) ; `TownModels.SmokeStrength` vaut 0,35 pour ce feu (1 pour les autres) ; `ShopsView` le montre avec la fumée du jeu allégée (`Effects.Smoke(…, strength)` : moins de bouffées, plus petites et plus pâles), pas celle du pack. **Relecture de la PR #140** : les huit lumières de `SpaceView.Night` sont données par `TownModels.LampOrder` : le jour et au crépuscule (lanternes du monde < 1), les lanternes toujours allumées passent d'abord, puis les plus proches ; la nuit, seule la distance compte. Tests : `V222MercerieGuildeTests` ; `V221HerboristerieTests` adapté.
- **V2.23, maison de Rosalie et maisons 3, 8, 9, 10** : modèles Blender de l'atelier (`Maison_Rosalie`, `Maisons_Simples/Maison_3`, `_8`, `_9`, `_10`), remplacement direct. Versions de jeu : le **LOD1 cuit**, un seul matériau, recentré sur le **pied des murs** (sans débords ni annexes), sol à 0, couleur `.jpg` en 2048, normale `.png` en 1024 : `maison5/maison_rosalie_vallons.fbx` (836 triangles ; murs X 0 – 6,40, Y 0 – 7,80 : X − 3,20, Y − 3,90), `maison3/maison3_vallons.fbx` (650 ; 9,40 × 8,40 : X − 4,70, Y − 4,20), `maison8/maison8_vallons.fbx` (701 ; 5,40 × 5,90 : X − 2,70, Y − 2,95), `maison9/maison9_vallons.fbx` (766 ; corps 4,40 × 5,40 : X − 2,20, Y − 2,70) et `maison10/maison10_vallons.fbx` (734 ; 6,40 × 5,40 : X − 3,20, Y − 2,70). **Échelle 1, `OwnFit`**, orientation testée sur les vraies données de zone : Rosalie (`maison5`, 10 × 9 m) regarde sa porte `porte_maison` (au nord, −z) et sa porte P1 tombe dans l'axe, à z 4,60 (porte du jeu à z 3) ; les maisons sans porte regardent la route la plus proche (`TownRules.FacingOf`) : 3 vers +z (10 × 9 m), 8 vers −z (6 × 6,5 m), 9 vers +x (7 × 6 m), 10 vers −z (7 × 6 m). Les maisons 3, 8 et 10 tiennent exactement dans leur emprise, toit compris. **Écarts** : la parcelle de Rosalie (10 × 9) est celle de l'emprise, mais le modèle est centré sur la maison et non sur la parcelle : le potager et sa clôture sortent de **1,44 m** à l'est (+x, à droite de la façade), 1,50 m restent libres à l'ouest ; l'emprise de la maison 9 est posée en long sur x (7 m) alors que la façade, tournée vers l'est, met ses 7 m sur z : l'**appentis** sort de **1,50 m** au sud (+z), à 1,70 m du bord du chemin des champs. Rien ne touche un autre obstacle ; données de zone inchangées (question posée à Damien). **Pas de fumée** : aucune de ces maisons n'a de boutique, donc ni fournée, ni cuisine, ni âtre (`OwnChimney` nul ; cheminée de Rosalie à x 0, y 9,90, z −1,90 si Damien décide d'un feu de maison). **Pas de lanterne** dans les modèles : `OwnLantern` nul, lumière de porte d'`OwnDoorLantern`. Aucun code du jeu ne change. Maison 9 : la sous-face du débord du toit principal traverse de 14 cm la couverture de l'appentis (invisible de l'extérieur, cotes de la fiche gardées). Tests : `V223MaisonsTests`.
- **V2.25.1, chemin de la grange** : aucune ligne de Unity changée ; le chemin (`chemin_de_la_grange`) et l'aire de terre battue (`aire_de_la_grange`) devant la porte charretière sont deux routes de la zone (`data.roads`), que le sol du décor (`StyleWorld`, `TownRules.RoadWeight`), les flaques et la carte peinte (`MapPainter`) prennent comme les autres. La façade nord de la grange est maintenant aussi celle que donne la route la plus proche (`TownRules.FacingOf`), `TownModels.OwnFacing` la garde.
- **V2.25, grange, moulin, tour, puits, étals, tente, palissades du camp ; LOD1 refaits** : modèles Blender de l'atelier (`Grange`, `Moulin`, `Tour`, `Petits_Elements/*`), LOD1 cuits, un seul matériau, couleur `.jpg` 2048, normale `.png` 1024, échelle 1 : `grange/grange_vallons.fbx` (façade au nord, +z, côté bourg : `TownModels.OwnFacing`, sinon ses 12 m tomberaient sur les 8 m de l'emprise), `moulin/moulin_vallons.fbx` (façade à l'ouest, vers le chemin du moulin ; recentré sur ses murs, son emprise de 6 × 6 a son centre 0,50 m à côté : `TownModels.OwnFootCenter`), `moulin/moulin_roue.fbx` (même matière que le moulin, `BuildingLook.Wheel`, posée au centre attendu de ses rendus `TownModels.OwnPartCenter`, tourne autour de son axe x à `MillWheelDegreesPerSecond` ≈ 23°/s, aubes basses dans le sens du courant : `MillTurn`) et `moulin/moulin_eau.fbx` (`BuildingLook.Water`, eau simple `StyleWorld.Stream` dont la texture défile le long de v à 0,7 m/s), `tour/tour_vallons.fbx`, `puits/puits_vallons.fbx`, `etal1/etal_legumes_vallons.fbx`, `etal2/etal_etoffes_vallons.fbx`, `tente/tente_camp.fbx` (les trois tentes : `TownModels.OwnModelFolder`, tournées vers leur route), `palissade_camp1/` et `palissade_camp2/` (face extérieure hors du camp ; n'arrêtent pas la caméra, comme la palissade de rondins). Le moulin et les palissades, qui ne sont pas des bâtiments du bourg, passent par `SpaceView.OwnPiece` avant le moulin de Tim0 et la palissade faite par le code ; `WorldMarkers.StoreDecor` ne pose plus la roue de l'Asset Store quand le moulin de l'atelier est là. Les LOD1 des onze bâtiments déjà livrés (sauf la boulangerie) sont remplacés par des LOD1 refaits avec le nettoyage corrigé de l'atelier (un mur entier y manquait), mêmes noms, mêmes recentrages.
- **V2.25.2, pierres du Seuil, barrière du moulin, ruines, carrière** : modèles Blender de l'atelier (`Pierres_Seuil`, `Barriere_Moulin`, `Ruines`, `Carriere`), exports de jeu seuls (LOD1 cuits, un matériau, couleur `.jpg` 2048, normale `.png` 1024, échelle 1, pivot au sol), un dossier par obstacle : `pierre_seuil1/pierre_seuil_m1.fbx` (et `_m2`, `_m3`, chacun avec sa carte **`_emission.png`** 2048, que `OwnMaterial` branche en `_EmissionMap`), `porte_moulin/barriere_moulin.fbx` (objets `Poteaux`, `Vantail_G`, `Vantail_D`, `Chaine_Fermee`, `Chaine_Ouverte`), `mur_nord/`, `mur_sud/` (débris dans le même modèle), `pilier1/` à `pilier4/`, `front_de_taille/`, `bloc1/` à `bloc6/`. Nouveau dossier **`Assets/EdS/Modeles/Decor/<groupe>/`** pour les petits décors posés par le jeu (`AtelierDecor.OwnDecorOf`, atlas `<groupe>_couleur`) : `pierres_seuil_accessoires/` (cailloux P, M, G et touffe, matière en double face) et `carriere/` (chèvre, traîneau, outils, tas d'éclats) ; le menu les range dans `StyleCatalog.OwnDecor`. Tous passent par `SpaceView.OwnPiece` (avant la palissade, le muret, le front fait de rochers, les menhirs de DragonJojo et les rochers des packs) ; façades : `TownModels.OwnFacing` (barrière au nord, front à l'ouest, murs à l'est). Pierres : `SpaceView.OwnStone` (lacet `AtelierDecor.SeuilStoneYaw`), une copie de leur matière dont `_EmissionColor` suit `StyleWorld.Lamps` (`AtelierDecor.SeuilGlow` : 0,25 le jour, 1,6 la nuit) ; cailloux et touffes : `AtelierDecor.SeuilPebbles`, `SeuilTufts` (places fixes, hors obstacles et routes). Barrière : `GateSwing` (vantaux accrochés à des axes posés sur leurs charnières `AtelierDecor.GatePivot`, `GateProgress`/`GateAngle` : 3 s, départ et arrivée doux, indépendant de la cadence, rien d'alloué par image) ; `SpaceView.Gates` relit `AdventureSession.GateOpen` deux fois par seconde ; une barrière dont l'obstacle est déjà retiré est posée ouverte (`AdventureMap.Gates`). `SpaceView.Roof` ne pose plus l'abri sur des piliers de l'atelier ; `WorldMarkers` ne pose plus les tours en ruine quand le mur nord de l'atelier est là. Accessoires de la carrière : `AtelierDecor.QuarryProps`, devant la face exploitée. **Relief (V2.24)** : les obstacles montent sur leur replat par `SpaceView.Obstacle` ; la barrière posée ouverte (`OpenGates`) aussi (`GroundRelief` garde le replat des portes de `AdventureMap.Gates`) ; les petits décors au plus bas de `StyleWorld.StandHeight` sous leur pied (`AtelierDecor.Foot`). Tests : `V2252DecorTests`.
- **V2.25.4, arbres de l'atelier** : les arbres de `Vegetation` (14 essences × 6 arbres + arbre millénaire) remplacent ceux de Quaternius et de Sketchfab partout où le jeu pose des arbres : obstacles `arbre1` à `8`, bois, lisière, et **arbres de décor** posés par le code (rangs des **vergers**, saules et aulnes des **berges** de la rivière et du lac, arbres **corrompus** autour des pierres du Seuil ; décor seul : on les traverse). Règles sans Unity : `AtelierTrees` (essence par lieu, âge, lacet et échelle 0,9-1,1 tirés de la position au centimètre, places libres : ni route, ni point sûr, ni porte, ni obstacle). Vue : `SpaceView.Trees.cs`. Fichiers : `Modeles/Arbres/<essence>/` (FBX de jeu : `_LOD1`, `_LOD2`, `_LOD3` quad d'imposteur, `_collision` retirée au chargement, `_feuilles_sol`) et `textures/` (écorces JPEG 1024, reliefs et émission JPEG 512, atlas de feuillage PNG 2048 à palette, imposteurs PNG 1024 × 512 à palette) : **76 Mo** au lieu de 389 Mo. Menu **Préparer l'essai de style** : matières `Generated/<essence>_<rôle>.mat` au shader `EdS/Feuillage` (vent 0,08 sur écorce et feuillage, alpha découpé à 0,5, feuillage et imposteur en double face, écorce de face, couleur de sommet × 1,1, lumière à travers les feuilles), téléphone : écorces 512, feuillage 1024, imposteurs 512. **LOD** : LODGroup LOD1 → LOD2 → imposteur → rien, à 40 / 120 / 450 m sur PC fort, 28 / 80 / 300 m sur PC modeste, 18 / 50 / 200 m sur téléphone (seuils d'écran calculés d'après la taille de l'arbre et le champ de la caméra) ; un arbre du cœur des bois sur deux (sur quatre sur téléphone). **Imposteur** : quad tourné vers la caméra, cellule de l'angle le plus proche parmi 8 et de la saison (bloc de propriétés réutilisé, mis à jour seulement quand la cellule change, rien d'alloué par image). **Saisons** : le feuillage suit la saison du monde (calendrier, 28 jours), l'été sans partie ; menu **Essais → Saisons** (en mode Jeu) ; feuilles au sol en automne seulement. **Corrompu** : veines lumineuses suivant l'heure comme les pierres du Seuil. `Feuillage.shader` : `_VertexTint`, `_GlowMap`/`_GlowColor`, `_FaceCull` ajoutés, défauts neutres (matières existantes inchangées). **Arbre millénaire** : livré et préparé (`StyleCatalog.Millenaire`), **pas posé** : aucun lieu pour lui dans les Vallons actuels (il ira avec la grande carte, V2.32). Pas de vigne dans les Vallons actuels : le cyprès n'est pas encore posé.

### L'enceinte du Bourg fortifié (sous-lot V2.30.2)

16 novembre 2026. Modèles de l'atelier du Bourg (`Eclats_du_Seuil_AssetLab/Bourg_Fortifie`, groupes `Palissade` et `Tours_Portes`, journal `AVANCEMENT.md`), faits pour le projet, posés sur l'enceinte du V2.30 sans changer les données de zone ni le moteur.

- **Fichiers** : `Assets/EdS/Modeles/Decor/bourg_enceinte/bourg_<pièce>.fbx` (exports de jeu de l'atelier : LOD1 sur atlas, un matériau, échelle 1, pivot au sol, façade extérieure vers −Y dans Blender donc +z dans Unity), chacun avec **son** atlas `bourg_<pièce>_couleur.jpg` (réduit à 1 024) et `_normale.png` (réduite à 512) ; le menu (`EdsStyle.OwnDecorPieces`) prend l'atlas propre d'un FBX quand il existe, sinon celui du groupe comme avant. Dix pièces, 5,8 Mo : `f01_palissade`, `f03_palissade_escalier`, `f04_palissade_abimee`, `f04_palissade_reparee`, `f05_ronde_couverte`, `f06_tour_guet`, `f07_tour_flanquement`, `f08_porte_est`, `f09_porte_ouest`, `f10_porte_nord`. Pas de LOD0, de `.blend` ni de rendu.
- **Règles sans Unity** (`EdS.Runtime/BourgModels.cs`, `Dress`) : chaque côté de l'enceinte (pans `palissade_ville_*` d'une même ligne) est fermé d'un coin à l'autre par des modules de 6 m (F01 ; tous les 25 modules un escalier de ronde F03 ; un sur dix abîmé ou réparé F04, tirés du rang) serrés sans jour, sauf là où sont une tour ou une porte (la palissade y entre de 0,30 m). Tours (`tour_ville_*`, sauf le clocher) : tour de flanquement F07 (7 × 7) sur l'obstacle (8 × 8 ou 7 × 7), face extérieure dehors (coins : vers le nord ou le sud). **Portes** : dans chaque ouverture entre deux pans, F08 à l'est, F09 à l'ouest, F10 (la porte du Nord du dossier) sur la poterne sud, passage centré sur l'ouverture et sur la route ; leurs **vantaux** sont rabattus vers la ville (−100° et +100° autour de leurs charnières, `BourgModels.OpenParts`) et la **herse** de F09 levée de 5,70 m : le passage des données est toujours libre. F09 a ses deux tours : il couvre les deux tours de porte des données (pas de F07 à l'ouest). **Ronde couverte** F05 (garde-corps et auvent) sur les modules à moins de 20 m d'une porte, 1,04 m vers la ville (origines de l'atelier). **Tours de guet** F06 (plan illustré : quatre) au milieu du plus long pan de chaque côté, 1,50 m vers la ville (accroche `A_ronde`).
- **Vue** (`SpaceView.Bourg.cs`) : un obstacle habillé (`BourgDress.Needs`) dont toutes les pièces sont au catalogue n'a plus de forme faite par le code (ni rondins, ni tour) ; les pièces proches de la fenêtre (40 m) sont posées chacune sur le sol affiché (au plus bas sous son pied, V2.24), sans collision, et s'effacent quand elles cachent le joueur. Sans les modèles, rien ne change.
- **Écarts connus** (testés, valeurs écrites en dur ; question à Damien) : les ouvertures des données sont plus larges que les passages des modèles : on **traverse** 4 m de palissade de chaque côté de la porte de l'Est (ouverture 20 m, porte 12 m), 4 m de tour de chaque côté de la porte de l'Ouest (14 m, passage 6 m), 2 m de tour de chaque côté de la poterne (7 m, passage 3 m) ; à l'ouest, les tours des données (8 × 8) dépassent de la palissade sans modèle. Les tours de guet et la ronde couverte sont du décor (on les traverse, rien n'est bâti à moins de 21,5 m de la palissade). **Fossé et ponts** (F11 à F15) **non posés** : les données n'ont pas de fossé et le relief ne sait pas le creuser (un pont sur un sol plat n'aurait pas de sens) ; **talus** F12 non posé avec eux ; la palissade **courbe** F02 n'est pas livrée (les pans du V2.30 sont droits). Environ 370 modules pour tout le tour (≈ 350 000 triangles s'ils étaient tous posés ; seuls ceux proches de la fenêtre le sont). **Rien n'a été vérifié dans Unity** (compilation `EdS.Unity.CompileCheck` et tests portables seulement) : en particulier les noms des objets mobiles du FBX (`Vantail_G`, `Vantail_D`, `Herse`), lus dans les fichiers.
- **Relecture indépendante** (16 novembre 2026) : l'habillage est calculé **une fois sur l'aire entière** (`AdventureMap.Bourg`, sur `Whole`) et chaque fenêtre de secteur n'en pose que ce qui la touche (`BourgDress.Near`) : calculé sur une fenêtre, le centre de l'enceinte, les faces extérieures et les portes étaient faux. Pour le téléphone : matières du Bourg instanciées (`enableInstancing`, menu) ; occulteurs pour les pièces de 6 m et plus seulement (`BourgModels.Occludes` : tours, portes, bâtiments ; ni modules de palissade ni petits décors).
- Tests : `V2302BourgEnceinteTests` (dont deux fenêtres de secteur, au milieu des côtés ouest et nord).

### Monuments, étals et maisons du Bourg fortifié (sous-lot V2.30.3)

16 novembre 2026, à la suite du V2.30.2 (même chaîne : `BourgModels.Dress`, `SpaceView.Bourg.cs`, un atlas par pièce, couleur 1 024, normale 512). Données de zone et moteur inchangés.

- **Fichiers** : `Modeles/Decor/bourg_monuments/` (20 pièces, 12 Mo : `p01_eglise`, `p02_parvis`, `p03_cimetiere`, `p04_halle`, `p05_prevot`, `p06_corps_de_garde`, `p07_ecuries`, `p08_grenier`, `p09_lavoir`, `p10_four_banal`, `p11_fontaine`, `p12_puits`, étals `r11_etal_legumes` à `r18_etal_poteries`) et `Modeles/Decor/bourg_maisons/` (13 maisons types, 8,2 Mo : `h01` à `h12`, avec `h10_angle_miroir`).
- **Monuments** (`BourgModels.Monuments`) : l'**église** (`chapelle_ville_eglise`) face au **sud**, vers la route d'Ambre et la place (tournée vers le nord, son portail tomberait sur le clocher des données) ; elle porte son propre clocher (avant gauche) : l'obstacle `tour_ville_clocher`, derrière le chevet, n'a plus de forme (couvert par l'église). **Parvis** contre la façade, **cimetière clos** à l'est de la nef, portillon vers l'église. **Halle** face au nord (vers la place). **Écuries** face au sud, façade sur le bord de l'obstacle. **Puits** de la place. **Grande maison** (50 × 32) : la cour des bâtiments publics, façades sur la place : corps de garde à l'est, maison du prévôt et son beffroi au milieu, four banal à l'ouest, grenier au fond. **Étals** : les six de la place (légumes, fruits, pain, poisson, viande, fromages, dans l'ordre des numéros), tournés vers la route ; étoffes et poteries à côté des deux étals du sud ; **fontaine** et **lavoir** au sud de la place (décor).
- **Maisons** (`BourgModels.HousesOf`) : les 119 `maison_ville_NN` ; pignon sur rue (règle des maisons types) sur le **petit côté** de l'emprise (toutes sont plus longues en x : façade à l'est ou à l'ouest, vers la route la plus proche des deux), maison type tirée de l'identifiant parmi celles qui tiennent dans l'emprise (à 0,15 m près) et dont la surface vaut au moins 55 % de la plus grande qui tient.
- **Vue** : un bâtiment habillé arrête la caméra à son emprise, jusqu'au haut de ses pièces (comme les modèles de l'atelier). Pas de lanterne de porte ni de lumière de fenêtre pour eux (le bâtiment fait par le code n'est plus posé) ; pas de fumée.
- **Écarts connus** (testés) : église 18 × 34 sur 16 × 30 (1 m de chaque côté, 2,1 m au sud) ; clocher des données (6 × 6) sans modèle, derrière le chevet ; **écuries** en U de 30 × 24 sur 30 × 16 : l'aile arrière dépasse de **8 m** au nord (traversable) ; four banal : 1,5 m d'auvent hors de la grande maison ; la grande maison garde des parties vides mais bloquantes (la cour) ; puits 0,5 m hors de son obstacle. **H09** (notable large, 11 m de façade) ne tient sur aucune emprise : livrée, pas posée. Maisons tournées vers les ruelles supposées entre les îlots (aucune rue dans les données) : grand côté le long des routes. Boutiques P13 à P18 (armurier, forgeron, tanneur, apothicaire, tailleur, taverne) non livrées : aucun obstacle ni boutique dans les données. **Rien n'a été vérifié dans Unity.**
- Tests : `V2303BourgMonumentsMaisonsTests` ; `V2302BourgEnceinteTests` ne regarde que l'enceinte.

### Kit modulaire du Bourg d'Aube (25 novembre 2026)

**Décisions de Damien du 25 novembre 2026** : le style du kit (`Eclats_du_Seuil_AssetLab/Bourg_Kit`, `STYLE.md` et planches) est **validé tel quel** ; **toit d'ardoise pour les maisons de notable**, environ une sur six (comme M05 et M12) ; une **version légère pour la distance** de chaque maison, générée depuis la même recette, avec un **LOD Unity** ; le kit remplace les **maisons ordinaires** du Bourg (`maison_ville_NN`, 119) ; les **bâtiments nommés** déjà faits (boutiques P13 à P18, notable H09, monuments, grande maison du prévôt) sont **gardés tels quels**. Choix par défaut pris d'après les recommandations de `STYLE.md` (à confirmer, signalés dans la PR) : **étages de 3 m**, **encorbellements de 0,5 m**, **texture palette et shader URP standard** (URP Lit, aucun shader écrit).

- **Fichiers** : `Modeles/Decor/bourg_kit/` (25 fichiers, 2,3 Mo) : les 12 maisons `bourg_kit_m01_etroite_pignon` à `bourg_kit_m12_lucarnes` (3 252 à 9 410 triangles), leur version lointaine `…_lod1` (66 à 282 triangles) et la texture palette `bourg_kit_couleur.png` (32 × 40 px, une case de 4 px par teinte, 76 teintes). Exports de jeu de l'atelier (`construire.py jeu`, version lointaine par `scripts/lointaine.py` : volumes par étage, pierre ou enduit, poutres de colombage, fenêtres, volets et portes peints, toit en grands pans, pignons, faîtage, cheminées, lucarnes, galeries, auvents ; scripts gardés dans l'atelier) : pivot au **centre de l'emprise des murs**, au sol, façade vers +z, échelle 1, un seul matériau.
- **Import** (`EdsStyle`, « Préparer l'essai de style ») : groupe de décor `bourg_kit` (`AtelierDecor.OwnDecorOf`) ; un seul matériau URP Lit `Generated/bourg_kit.mat` pour les 24 modèles, instancié ; la palette est importée en **filtrage point, sans mipmaps, sans compression, bords serrés** (les mipmaps mêleraient les teintes voisines au loin), dès son premier import (`EdsBourgKitTextures`, `AssetPostprocessor`, relecture de la PR #255).
- **Choix de la maison** (`BourgKit.Choose`, appelé par `BourgModels.HousesOf`) : même façade que les anciennes maisons (petit côté de l'emprise, vers la route la plus proche) ; maisons qui tiennent dans l'emprise (0,15 m en profondeur, 0,65 m de débord de toit de chaque côté, `BourgKit.SideTolerance`) ; **notable en ardoise** sur un emplacement sur cinq où une maison d'ardoise tient (21 sur 119, ≈ une sur six) ; parmi les plus grandes du groupe (au moins 55 % de la surface de la plus grande), une **tirée du centre de l'emprise** (`BourgKit.Key`, pas de l'identifiant). Les douze maisons sont posées (M11 18 fois, M05 et M07 4 fois). L'**avant** de la maison (auvents compris) est au **bord de l'emprise côté rue**, centrée en largeur ; la cour (V2.30.4) part du centre de l'emprise.
- **Version lointaine** (`SpaceView.KitLod`) : la maison et sa version `_lod1` sous un **LODGroup** : détaillée jusqu'à 30 m (téléphone), 45 m (PC modeste) ou 70 m, lointaine jusqu'à 400, 550 ou 800 m, rien au-delà (`BourgKit.LodHeights`). Sans version lointaine au catalogue, la maison détaillée reste seule.
- **Triangles** (testés, `BourgKitTests`) : les 119 maisons font **753 302 triangles en détail** et **22 568 de loin** (≈ 190 par maison) ; avec le LOD, seules les maisons à moins de 30 à 70 m de la caméra sont détaillées (une dizaine dans le Bourg, ≈ 70 000 triangles).
- **Nuit** : lanterne de porte (R21) à droite de la porte de la recette (`BourgModels.FrontDoor`), avancée de l'encorbellement + 0,1 m sur M01 et M04 (`KitHouse.Overhang`) ; avec la maison de repli, la lanterne va sur la porte de l'ancienne maison (`BourgFallback.When`). Fenêtres de façade du rez-de-chaussée et du premier étage qui s'allument (`BourgModels.FacadeWindows`), rangées sous la maison et dans son LOD détaillé (elles s'effacent avec elle).
- **Repli** : chaque maison du kit garde l'ancienne maison type (H01 à H12) tirée comme avant, au centre de l'emprise (`BourgPiece.Fallback`, `BourgDress.Fallbacks`) : si le modèle du kit manque, la vue pose l'ancienne ; sans l'une ni l'autre, la forme faite par le code reste.
- **Dalles blanches dans l'herbe** (vues par Damien autour du Bourg) : c'étaient les **sols de l'atelier** posés en modules plats de 6 m (`r01_paves_place` : 252 modules sur la place du marché, `r02_rue_pavee` : 79 sur la route d'Ambre, `r03_ruelle_terre`, bordures) **au plus bas du sol sous leur pied** (règle des bâtiments, V2.24) : sur une pente, le module s'enterrait et seuls ses coins clairs sortaient de l'herbe, épars. Corrigé (`BourgGround.OnSlope`, calcul pur testé, revue Codex de la PR #255 ; posé par `SpaceView.GroundOnSlope`) : un sol est **couché sur la pente** (normale tirée de quatre points à son demi-pied), monté juste assez pour qu'aucun coin ni milieu de bord ne passe sous le sol, plus 2 cm. Les pavés du kit (2 × 2 m, 392 triangles) ne les remplacent pas : la place seule en demanderait ≈ 2 270, soit ≈ 890 000 triangles, plus que tout le Bourg en détail.
- Tests : `BourgKitTests` (chaque emplacement a sa maison, choix déterministe et tiré de la position, ardoise, bâtiments nommés inchangés, repli, modèles et triangles comptés dans les FBX, LOD) ; `V2303BourgMonumentsMaisonsTests` vérifie maintenant les maisons types de repli.

### Rues et accessoires du Bourg fortifié (sous-lot V2.30.4)

16 novembre 2026, à la suite du V2.30.3. Décor seul (aucun obstacle ne lui correspond, il n'arrête rien) ; données de zone et moteur inchangés.

- **Fichiers** : `Modeles/Decor/bourg_rues/` (41 pièces, 18 Mo, un atlas par pièce, couleur 1 024, normale 512) : voirie `r01_paves_place`, `r01_bordure`, `r02_rue_pavee`, `r03_ruelle_terre` ; charrettes R19 (3), chariots de caravane R20 (4), bancs R22 (2), abreuvoir R23, pilori R24, panneaux sans texte R25 (3), tonneaux R26, caisses R27, ballots R28 (3 de chaque) ; garde : barrière de péage F16, brasero F17, râtelier sur pieds F18, bannière sur mât F19 ; cours : appentis H21 (2), puits privé H22, latrines H23, tas de bois H24 (3), potager H25 (3).
- **Table de décor** (`BourgModels.Streets`) : place du marché pavée (modules de 6 m sur le rectangle des étals agrandi de 3 m ; les pavés passent sous les étals et le puits) et bordée (sauf en travers d'une route) ; route d'Ambre pavée et chemin des vignes en ruelle de terre, dans les murs, hors de la place et à plus de 12 m des portes ; à chaque porte, deux braseros dedans, un râtelier, deux bannières dehors, un panneau à 25 m dedans ; barrière de péage ouverte (lisse le long de la route) devant la porte de l'Est ; quatre chariots de caravane dans la porte de l'Ouest ; marchandises derrière chaque étal, trois charrettes à côté des étals ; bancs autour de la fontaine, pilori sur la place, abreuvoir devant les écuries ; un élément de cour derrière une maison sur trois. Une place prise (obstacle, route sauf pour les sols, autre accessoire, à 0,30 m près) est sautée : rien ne gêne la marche des PNJ, les portes des intérieurs ni le passage des portes de la ville (testé).
- **Vue** : comme les autres pièces du Bourg ; les sols (pavés, rues, bordures) ne s'effacent pas devant le joueur.
- **Non posés** (et non livrés) : pièces murales qui demandent une hauteur de pose sur une façade (lanterne sur potence R21, corde à linge R29, auvents R30, râtelier mural F18, bannière sur potence F19) ; kit de façades H13 à H20 (pans, portes, volets, lucarnes, cheminée : faits pour composer des maisons, les maisons types les portent déjà) ; caniveau R04, trottoir R05, marches R06, rampe R07, grille R08, bouche et entrée d'égout R09 et R10 (sous la rue pavée ou sans dénivelé dans les données ; les égouts viendront au V2.49). Sols posés à plat au plus bas de leur pied : sur une pente, leur côté haut s'enfonce (à voir dans Unity). **Rien n'a été vérifié dans Unity.**
- **Relecture indépendante** (16 novembre 2026) : la table est calculée sur l'aire entière (`AdventureMap.Bourg`) : mêmes accessoires d'une fenêtre à l'autre, y compris dans un secteur sans porte ; les sols sont posés en dernier et jamais sous la fontaine, le lavoir, le parvis, le cimetière, le pilori ou l'abreuvoir ; les sols et petits décors n'ont pas d'occulteur.
- Tests : `V2304BourgRuesTests`.

### Décisions du 16 novembre 2026 pour le Bourg fortifié (sous-lot V2.30.5)

Décisions de Damien du 16 novembre 2026 (vers 21 h 30) ; données de zone détaillées dans [MONDE.md](MONDE.md).

- **Fossé** : modules F11 de 6 m serrés le long de chaque obstacle `fosse_ville_*` (face extérieure dehors), ponts F13 (est), F14 (ouest), F15 (poterne) au milieu du fossé devant chaque porte, talus F12 au pied intérieur de chaque module droit de palissade. Le relief est creusé (`GroundRelief.Moat`) : le terrain des cases, le décor et les personnages descendent dans le fossé ; modules et ponts sont posés au niveau du **bord** (`BourgModels.OnRim`, `SpaceView.RimGround`). Un obstacle du fossé dont les modules manquent garde la forme faite par le code.
- **Boutiques et maison notable** : P13 à P18 et H09 sur leurs nouveaux obstacles (`BourgModels.ShopModel`), façade vers la route d'Ambre.
- **Façades vivantes** (`BourgModels.Facades`) : pièces murales posées à la hauteur de leur accroche moins la hauteur du modèle (`BourgPiece.Height`) : une **lanterne sur potence** R21 à 0,9 m à droite de la porte de chaque maison et boutique, sur le mur de façade du modèle posé (seuil de l'export de jeu, `BourgModels.FrontDoor` ; revue Codex de la PR #204 : pas sur l'emprise de collision, souvent plus grande) (sa lumière est la lumière de porte, allumée la nuit) ; un **auvent** R30 au-dessus de l'entrée de chaque boutique ; deux **bannières sur potence** F19 sur la maison du prévôt ; un **râtelier mural** F18 sur le corps de garde ; une **corde à linge** R29 dans les ruelles entre boutiques voisines (les maisons numérotées sont à plus de 30 m les unes des autres). Les monuments habillés (église, halle, écuries, cour du prévôt) retrouvent la **lanterne de porte** faite par le code ; les **fenêtres** côté rue d'un bâtiment habillé (entre ses volets `Volet_…_G` et `_D` du rez-de-chaussée et du premier étage, deux au plus) prennent le fond de fenêtre qui s'allume la nuit. Revue Codex de la PR #204 : les modèles dont les volets ne sont pas des objets séparés (boutiques P13 à P18, maison du prévôt, corps de garde, écuries : un seul maillage par FBX) ont des fenêtres de façade posées par `BourgModels.FacadeWindows` (rez-de-chaussée à 1,60 m et étage à 4,80 m, au quart et aux trois quarts de la largeur ; logement des écuries aux baies de la fiche P07) : approximation, les baies réelles des modèles n'ont pas été relevées.
- **Non fait** : le kit de façades H13 à H20 n'est pas utilisé (les maisons types ont déjà leurs pans, portes, volets, lucarnes et cheminées ; l'adapter demanderait de recomposer les maisons) ; F12 « talus fin » non livré. **Rien n'a été vérifié dans Unity**, en particulier les noms des volets et la hauteur réelle des accroches.
- Fichiers ajoutés : `bourg_enceinte/` (F11, F12, F13, F14, F15), `bourg_monuments/` (P13 à P18), `bourg_rues/` (R21, R29, cinq R30, F18 mural, F19 sur potence), 23 pièces, environ 13 Mo.
- Tests : `V2305BourgDecisionsTests` ; `V2302`, `V2303`, `V2304` adaptés (portes sans écart, écuries sans débord).

### Relief des Vallons (sous-lot V2.24)

Affichage seulement (décision de Damien du 11 novembre 2026) ; détail des règles : [MONDE.md](MONDE.md#relief-des-vallons-sous-lot-v224).

- **Point d'entrée** : `StyleWorld.StandHeight(x, z)` = relief (`GroundRelief`, posé par `StyleWorld.UseRelief(carte)` avant les repères d'une zone et par `SpaceView`, retiré à sa destruction ; plat sans terrain peint) + tablier du pont. `StyleWorld.OnGround(p)` remonte un point de la hauteur du sol, `StyleWorld.GroundTilt(x, z)` couche une chose plate sur la pente.
- **Terrain** : la carte des hauteurs ajoute le relief (hauteur totale 40 m au lieu de 10, base 3 m) ; la roche affleure sur les pentes raides hors de l'aire ; les couches (terre battue, pavés, champs, herbe) restent peintes comme avant.
- **Eau** : la rivière et le lac restent à leur niveau (le relief y vaut 0).
- **Décor de `SpaceView`** : un obstacle bâti monte tout entier sur son replat (`Obstacle` → `Lift`, avec ses occulteurs et ses boîtes de caméra) ; arbres, plantes, lisière et bois au point le plus bas sous leur pied ; rues pavées et labours, découpés en morceaux de 1 m (`TownShapes.Pavement`/`Furrows`, paramètre `step` : 5 cm d'écart au sol au plus entre deux sommets, relecture de la PR #144), et murets de pierres sèches (pierres de moins de 0,7 m) suivent le sol sommet par sommet (`Drape`) ; muret du bord de l'aire en tronçons de 4 m ; abri sur le replat de ses piliers ; villageois, lanternes, réverbères, feux follets, hiboux, flaques (couchées sur la pente), herbe et blé (cases d'herbe) suivent le sol ; annonces d'attaque sommet par sommet.
- **Ailleurs** : marqueurs, PNJ qui marchent, nœuds de récolte, forge (`WorldMarkers`), enseignes, étals, cheminées, ateliers couverts (`ShopsView`), décor des packs posé par `Wave5View.PlaceNear`, failles et fumées des événements, cicatrices du Seuil, pluie, couverture et silhouette du chapitre 1 ; les personnages et les bêtes passaient déjà par `StandHeight`.
- **Restent plats** : intérieurs, arène, souvenirs (zones sans route), le pont de pierre des packs (posé sur l'eau, à 0).
- **Modèles de V2.25** (fusion de `main`) : moulin (avec sa roue qui tourne et l'eau de son bief, enfants du repère du modèle : montés avec lui, même hauteur par rapport au bâtiment), palissades du camp (`OwnPiece`, dans `ObstacleShape`, donc montées par `Obstacle`), grange, tour, puits, étals et tentes : chacun sur son replat horizontal, débords compris jusqu'à 1,4 m de l'emprise (`V224ReliefTests`).
- **Caméra** (revue Codex de la PR #144, accord de Damien) : près du bord des Vallons, une vue éloignée et basse passait sous les collines. `CameraRig.Follow` rapproche la caméra quand le sol affiché (`StyleWorld.StandHeight`) passe entre elle et le personnage (`CameraRules.TerrainClearDistance` : points du rayon tous les 0,5 m, affinés ; 0,35 m au-dessus du sol), vite mais sans saut (`CameraRules.SettleTerrain`, 14/s en se rapprochant, 4/s en revenant), et garde sa hauteur au-dessus du sol sous elle (`CameraRules.AboveGround`). Un délégué gardé : aucune allocation par image. Sans relief, rien ne change (`GroundSafeDistance` et les boîtes des bâtiments).
- **Rien n'a été vérifié dans Unity** : seuls la compilation (`EdS.Unity.CompileCheck`) et les tests portables le sont.

### Chargement par cases (sous-lot V2.27)

Affichage seulement ([plan de la grande carte](PLAN_GRANDE_CARTE.md#6-le-rendu-recommandation), § 6). Le cœur est portable et testé sans Unity (`src/EdS.Runtime`, tests `V227StreamingTests`) ; Unity ne fait que montrer.

- **Réglages** (`StreamingProfile.For(DeviceQuality.Tier)`) :

  | | Téléphone | PC modeste | PC complet |
  |---|---|---|---|
  | Anneau 0 (détail) | 3 × 3 cases, 65 × 65 points (2 m) | 3 × 3 cases, 129 × 129 (1 m) | 5 × 5 cases, 129 × 129 |
  | Anneau 1 (simplifié) | 5 × 5 cases, 17 × 17 (8 m) | 7 × 7 cases, 33 × 33 (4 m) | 7 × 7 cases, 33 × 33 |
  | Brume (distance de vue) | 600 m | 900 m | toute la région |
  | Mémoire des maillages | 16 Mo | 24 Mo | 96 Mo |
  | Ombres du terrain | non | anneau 0 | anneau 0 |

  Partout : terrain lointain de toute la région en maille de 32 m (12 blocs de 1 024 m, 24 576 triangles), 2 ms de construction par image, hystérésis de 16 m, délai de déchargement de 10 s.
- **Ancrage et anneaux** (`CellStreamer`) : la case d'ancrage ne change que lorsque la caméra en sort de plus de 16 m ; les anneaux se comptent en cases autour d'elle. Une case quittée garde son maillage 10 s (demi-tour sans reconstruction), sauf si la mémoire ou les triangles dépassent le budget. Un changement à la fois, ordre stable : ce qui gagne du détail d'abord (anneau, distance, rangée, colonne).
- **Construction étalée** (`TerrainPatch`) : un pas = une rangée de hauteurs, de sommets ou de triangles ; `CellStreamView.Frame` fait des pas tant que 2 ms ne sont pas écoulées (au moins un). **Montrer** un changement (copie des maillages vers Unity, case et bloc lointain ensemble) est un pas à part, toujours le **premier** d'une image : son coût entre dans le budget, jamais après d'autres pas (et `eds mesures cases` le compte). Tableaux (masque des quadrilatères compris), objets, maillages et l'objet du changement en cours sont recyclés. Une exception (relief, montreur) abandonne proprement le changement (`RegionTerrain.Cancel`), qui sera redemandé ; `Warm` respecte son plafond de pas.
- **Budgets** : mémoire et triangles (ceux-ci comptent les 24 576 triangles du terrain lointain) ; au-delà, les cases gardées cèdent leur détail tout de suite, la plus ancienne d'abord (`StreamingProfile.WithBudgets` pour les essais). Passer de l'anneau 1 à l'anneau 0 ne refait pas le bloc lointain (son trou ne change pas).
- **Sans trou ni double sol** (`RegionTerrain`) : chaque bloc lointain est troué sous les cases qui ont leur maillage ; la case et son bloc changent à la même image, **d'un seul coup** (revue Codex de la PR #154) : `ITerrainSink` prépare la case puis le bloc dans des objets de réserve (rien ne change à l'écran, un échec est oublié par `Discard` et le changement redemandé), puis `Publish` échange les objets préparés avec ceux montrés (rien qui puisse échouer) ; le `CellStreamer` n'enregistre le changement qu'après. Deux cases de même finesse se raccordent aux mêmes points (mêmes hauteurs, mêmes normales) ; entre finesses, des jupes de 6 m bouchent les fentes. Le terrain peint de la zone (`SpaceView.Covered` : l'aire et sa marge de forêt) reste au-dessus : rien n'est fait dessous, et le terrain des cases s'enfonce de 0,2 m à son bord.
- **Relief** : la hauteur est celle de V2.24 (`StyleWorld.Relief`, `GroundRelief.Height`) ; hors de l'aire, ce sont ses collines et falaises de bord, en attendant la surface de V2.28.
- **Secteurs** (V2.26) : avec l'hystérésis, l'anneau 0 couvre toujours au moins 112 m autour de la caméra, donc les 96 m d'activation des secteurs de simulation (test de la chevauchée à 20 m/s à travers plusieurs bords de secteur). `CellStreamer.DetailSectors` donne les secteurs montrés en détail.
- **Branchement** : `ArenaView` appelle `CellStreamView.Use(carte, sol couvert)` à chaque construction d'espace (caché dans une pièce, une arène, une zone sans région ; gardé pour la même zone : ressortir d'une maison ne le refait pas ; si Unity a détruit sa racine, maillages et matériau sont libérés et il est refait) et `CellStreamView.Frame(caméra)` à chaque image. `StyleWorld.ViewDistance` recule la brume du catalogue et le plan lointain de la caméra jusqu'à la distance de vue (la brume du temps la rapproche toujours). La fenêtre de vérification affiche la ligne « Chargement par cases » ; `CellStreamView.Stats` donne cases, mémoire et temps de la dernière et de la pire image.
- **Mesures** : `eds mesures cases [--secondes N]` (chevauchée depuis le cœur à 5, 13 et 20 m/s, 30 images par seconde, pour chaque classe de machine) : temps par image, images au-delà de 2,5 ms, images sans anneau 0 complet (l'anneau 1 est alors montré, jamais un trou), mémoire, triangles, appels de dessin. Processeur de la machine qui lance l'outil seulement.
- **Pas encore** : décor par cases (arbres en imposteurs, rochers, herbe, silhouettes des grands lieux : modèles demandés, surface de V2.28) ; le décor du cœur reste construit d'un coup par `SpaceView`. **Rien n'a été vérifié dans Unity** ni sur un Note8 : seuls la compilation (`EdS.Unity.CompileCheck`), les tests portables et les mesures sur PC le sont.

### Décor de la région par cases (sous-lot V2.28d, partie 1)

- **Quoi** : autour de la caméra, les cases de l'anneau de détail (anneau 0 de `StreamingProfile`) reçoivent le décor de la région en plus de leur terrain : **eau** des rivières et du lac (plate, au niveau 0 de l'eau), **gorge et ravins** (roche sombre drapée sur le relief), **routes** (rubans drapés sur le relief, échantillonnés tous les 4 m), **arbres** (bois de la zone et nappes des lieux de forêt : un maillage de troncs et un de houppiers par case ; cônes pour la forêt des Loups, feuillus ailleurs) et **rochers des parois** (éboulement, falaises : modèles de l'atelier, comme le front de taille).
- **Calcul sans Unity** : `CellDecor.For(carte de l'aire entière, repère, case, trou)` (EdS.Runtime) : tout est coupé à la case (polygones par Sutherland–Hodgman, routes par Liang–Barsky), et hors du sol déjà couvert par la vue de la zone (`SpaceView.Covered`, au plus quatre rectangles) : rien en double ni manquant d'une case à l'autre (bords partagés, chaque point dans une seule case, grille des arbres de forêt fixée au monde, 7 m, une maille sur six vide). Au plus 1 200 arbres par case : au-delà, la case garde ceux dont la clé de tirage (fixée au monde) est la plus petite, un sous-échantillon uniforme et déterministe ; une seule grille pour tous les lieux de forêt (pas de double), pas de nappe sur un bois de la zone. Essais : `V228dDecorCasesTests` (toute la région : eau, routes et rochers retrouvés exactement, arbres hors des routes et des obstacles, déterministe ; rien sous la fenêtre du cœur).
- **Unity** : `CellStreamView` calcule et construit (inactif) le décor d'une case quand il prépare cette case dans l'anneau de détail (d'un coup : le budget de l'image est compté entre deux préparations, une case de forêt peut le dépasser de quelques millisecondes) ; la publication ne fait qu'échanger les objets déjà faits (même image que le terrain) ; un échec de préparation est rattrapé (`Discard`) ; le décor est détruit (objets et maillages) quand la case quitte l'anneau ou se décharge.
- **Limites** : formes simples faites par le code (pas encore les modèles d'arbres de l'atelier en imposteurs) ; eau plate à 0 (comme le relief) ; calcul d'une case de forêt en une fois (quelques millisecondes) ; seulement l'anneau de détail (les anneaux lointains gardent le terrain nu) ; mesures sur téléphone à faire.

### Interface V2.1 : HUD et commandes au doigt (14 novembre 2026)

Le dossier **Interface V2.1** (PDF du 12 novembre 2026, `Eclats_du_Seuil_AssetLab/Interface/v2_1/`) fait foi. Cette étape intègre d'abord le plus visible : le HUD de jeu et les commandes au doigt, puis le livre d'aventure (remarques du catalogue). Affichage seulement : aucune règle de jeu ne change.

- **Disposition** (`src/EdS.Runtime/HudLayoutV21.cs`, sans Unity, testée par `InterfaceV21Tests`) : les cotes de la maquette de la page 20 (PC 1 920 × 1 080, téléphone 960 × 432 unités). Chaque élément s'accroche à un bord dans la **zone sûre** du téléphone (encoche, caméra, gestes : `Screen.safeArea`). Une unité vaut 2,5 pixels du canevas (1 080 de haut) jusqu'au 16:9 ; en 4:3, elle diminue pour garder 768 unités de large. Les éléments du milieu (cible, boussole, annonces, indication) se glissent entre ceux des bords. Cibles tactiles : 72 pour la parade, 64 pour la garde, 56 pour les compétences, 48 pour le reste, 8 d'écart ; sur le Note8, 9 mm au moins pour le combat.
- **HUD** (`HudView`) : en haut à gauche, la vie et l'endurance en barres chiffrées, la Résonance dans sa case, les Charges dessous, puis la garde et les altérations ; en haut au milieu, la cible (nom, vie, coup annoncé), la boussole et l'heure (aventure), l'état du monde ou le minuteur, puis trois annonces au plus ; en haut à droite, la mini-carte, le lieu et la quête suivie ; en bas, les compétences en cases carrées (PC : barre au milieu ; téléphone : dans les boutons mêmes). Le sceau et les éclats de l'essai réaliste 6 sont retirés.
- **Matières** (`UiV21Art`) : cuir sombre, filet d'or d'une unité, liseré intérieur, coins de 12 qui ne s'étirent pas, rail sombre des barres, cercle du joystick, table du livre : tout est dessiné par le code (fait pour le jeu, aucune licence tierce).
- **Textes** : les libellés du HUD et des boutons viennent des données (`text.ui.hud.*` dans `data/v0/world/texts/fr.json`, `UiTexts`). Sur téléphone, les textes suivent la charte (16 unités pour l'essentiel, 14 au plus petit) et les noms au-dessus des ennemis, les chiffres de combat et les fenêtres du centre grossissent.
- **Esquive** (réponse de Damien du 14 novembre 2026, 21 h 03 : il veut une vraie esquive, chantier séparé dans le cœur) : la place du bouton Esquive de la maquette (sous la parade) est prévue dans `HudLayoutV21` et reste **masquée** tant que la règle n'existe pas ; **activée par la PR « Esquive »** (décision de Damien du 14 novembre 2026, 21 h 05, qui remplace L11-D4 ; moteur 0.32.0) : dans un combat positionné, le bouton Esquive est montré et la garde monte à gauche de la parade ; au PC, **Ctrl gauche** (aide : « Ctrl : Esquive ») ; bond vers le joystick, sinon en arrière (`ICombatClient.Dodge`). Le libellé « ENDURANCE » (« END. » sur téléphone) est confirmé par Damien.
- **Livre d'aventure** : il est posé sur une table de cuir qui couvre tout l'écran (plus de bandes sombres vides de chaque côté) et grandit jusqu'à la hauteur de l'écran ; sous-titre, onglets et « Fermer » sont plus grands.

**Ce que tu regardes dans Unity** (rien n'a pu être vérifié ici) :
1. **PC, 16:9** : vie et endurance en haut à gauche, lisibles ; la cible en haut au milieu quand tu en as une (nom, barre, coup annoncé qui bat) ; la boussole qui tourne avec le personnage et l'heure dessous ; la carte et la quête à droite ; les compétences en bas au milieu (icône, recharge, coût, touche).
2. **Simulateur d'appareils** (*Window → General → Device Simulator*), **Galaxy Note8** s'il est proposé, puis un téléphone 16:9 et une tablette 4:3, à l'horizontale, ou **F8** au PC : rien ne sort de l'écran ni ne passe sous l'encoche ; les boutons ne cachent ni les barres ni la cible ; **Plus** ouvre et ferme le tiroir ; le cercle du joystick est en bas à gauche.
3. **Sur le Note8** : les pouces atteignent la parade, la garde et les compétences sans gêne ; les textes se lisent à bout de bras.
4. **Livre** (I, J, K, L) : plus de bandes noires de chaque côté, le livre est plus grand, les onglets se lisent.

Limites : les compétences gardent leurs icônes peintes (packs CC BY déjà crédités) ; les autres boutons portent un libellé, pas encore d'icône faite pour le jeu ; pas encore de mode édition du HUD (déplacer, agrandir) ni de profil gaucher ; le livre garde ses pages de l'essai 6 (seuls le fond, la taille et les petits textes changent) ; certains textes du HUD existant (sous-titre du lieu, marqueurs de la carte, aide) se recalculent encore quand ils changent, mais les chiffres de combat ne s'écrivent plus qu'au changement.

### Plusieurs secteurs à l'écran (sous-lot V2.28b (3))

Affichage seulement ([plan de la grande carte](PLAN_GRANDE_CARTE.md#7-sous-lots), V2.28b (3)) ; aucun format ne change. Le cœur est portable et testé sans Unity (`src/EdS.Runtime/SectorCrowd.cs`, tests `V228b3AffichageTests`) ; Unity ne fait que montrer.

- **Créatures de tous les secteurs ouverts** (`SectorCrowd`) : en plus de celles de la session du personnage (`ArenaView`), celles des autres secteurs ouverts de l'hôte sont montrées (`SectorCrowdView`) : présentes, vivantes, avec un corps, jamais un personnage (le combattant quitté au passage est parti). Relues **une fois par tick du monde** (`WorldSession.SectorsTick`, le tick de l'hôte, qui avance même si la session du personnage est fermée pendant qu'il attend une place ; pas le tick d'un moteur), elles glissent entre deux ticks à la fraction du tick du personnage (`GlideTrack`) ; un ennemi hors de vue (décor de l'aire entière) est caché, comme dans la session. Clé d'affichage `secteur/identité` (deux secteurs peuvent avoir la même identité). La carte (petite et grande) montre aussi ceux en vue. Au-delà de 140 m du personnage, un corps est caché et n'est pas mis à jour ; au plus 4 corps sont faits par image (un secteur qui s'ouvre ne fait pas tous ses corps d'un coup). Tant que le combattant du personnage manque, son camp est inconnu : personne n'est montré en ennemi, et le camp est relu dès qu'il apparaît.
- **Lecture sans allocation** : la liste des secteurs n'est recopiée que si elle change (`WorldSession.SectorsVersion`, `OpenSectorZones`, lecture seule) ; les places sont lues par `CombatEngine.PlaceAt` (lecture seule, sans allocation, au contraire de `View`) ; une fiche et un corps ne sont faits qu'à la première vue d'une créature (matériau partagé par couleur). La partie est donnée à chaque image (aucun rappel qui retient une partie remplacée). Mesure (60 loups dans le secteur voisin, 1 000 ticks, machine partagée très chargée, charge ≈ 30) : relecture de 17 à 53 µs en moyenne par tick, **0 octet alloué**.
- **Décor et carte de l'aire entière** : pour une zone à plusieurs secteurs, la carte (`AdventureMap.Space`) et le décor (`SpaceView`) sont ceux de l'aire entière (`WorldSession.AreaSpace`, telle que l'hôte l'a tirée à son ouverture), gardés d'un passage à l'autre : ni décor refait ni carte repeinte au passage. Les Vallons livrés (aire dans le cœur) gardent ceux de leur session, comme avant.
- **Passage sans saut** (`PassageGlide`) : le personnage arrive dans le secteur voisin au tick qui suit son départ ; pendant ce tick, son nouveau combattant n'est pas encore présent. Il est montré à sa place d'arrivée et son glissement continue d'un moteur à l'autre ; une place d'arrivée inconnue est prédite en prolongeant le dernier pas (deux ticks au plus, puis caché) ; un combattant parti est caché tout de suite. Son corps est gardé sous sa nouvelle identité (même modèle, même pas, arme et cape). `EdsGame.FollowRebind`, dans l'ordre : **relever** (places montrées des créatures de la session quittée, reprises parmi celles des autres secteurs), **propager** (corps et glissement du personnage), **remplacer** (corps de la session d'arrivée, partis des places où ils étaient montrés). Il est fait juste après l'avance du temps de l'image, avant l'affichage (avant : une image montrait le nouveau moteur avec les corps de l'ancien).
- **Pas encore** : les créatures lointaines n'ont ni écho fantôme, ni oursons, ni voix (elles les ont dès que le personnage entre dans leur secteur) ; le décor est l'aire tirée à l'ouverture de l'hôte (une porte ouverte pendant le monde reste dans le décor jusqu'à la halte suivante) ; décor par cases au V2.28d. **Rien n'a été vérifié dans Unity** : seuls la compilation (`EdS.Unity.CompileCheck`) et les tests portables le sont.

## Horizon lointain (sous-lot V2.29, première partie)

Plan de la grande carte, § 6.3. `HorizonProfile` (`src/EdS.Runtime`, sans Unity, déterministe) donne la silhouette des terres lointaines en 720 points d'azimut (0 : le nord, +z), pour un anneau de 6 000 m :
- les **Crêtes de Fer** au nord-est, centrées sur 45°, sur 38° de part et d'autre : pics nets jusqu'à 900 m, enneigés au-dessus de 560 m ;
- la **Forêt des Murmures** au nord-ouest, centrée sur 315° (plan, § 4.0 bis), sur 42° de part et d'autre : cimes géantes de 120 à 190 m ;
- des collines basses ailleurs (40 à 82 m).
- **la mer** à l'ouest (sous-lot V2.29 (2) : la Côte des Brumes, au-delà d'Havre d'Ambre, à la place des collines), centrée sur 245°, sur 32° de part et d'autre : un horizon plat à 2 m, gris-bleu (`HorizonLayer.Sea`).

Les natures se raccordent en douceur. `HorizonView` (Unity) en fait un seul maillage, posé à 92 % du plan lointain de la caméra, qui la suit à chaque image (`EdsGame.LateUpdate`) en gardant les angles du profil de référence (hauteur réduite autour de l’altitude de la caméra). Il est dessiné après le décor opaque, sans écrire la profondeur (`Sprites/Default`, file 2999) : tout le décor proche passe devant. Ses couleurs se fondent dans la brume du moment : le pied s'y perd, la forêt reste voilée, les neiges restent plus nettes. Il est caché dans les pièces et dans le souvenir de la Rupture.

### Panoramas peints (sous-lot V2.29.2, 16 novembre 2026)

Les cinq panoramas livrés par ChatGPT (commandés par Damien : printemps, été, automne, hiver, Envers) remplacent les silhouettes. `HorizonPanorama` (`src/EdS.Runtime`, sans Unity) porte les règles, `HorizonView` (Unity) la bande :
- **Calage** : image circulaire de 360°, nord à la colonne 0, est au quart (4 096 sur 16 384), 45,511 px/° ; horizon à 200 px du bas de 1 024 (v = 0,1953125 ; 50 px sur 256, 100 sur 512), soit de -4,39° à +18,11° ; Crêtes de Fer jusqu'à 8,5°. La bande est un cylindre de 144 pans posé à 92 % du plan lointain, qui suit la caméra ; ses hauteurs sont celles du profil de référence (6 000 m) mises à l'échelle, comme les silhouettes : l'angle au-dessus de l'horizon ne dépend ni du plan lointain ni de l'altitude de la caméra (`HorizonPanorama.WorldY`).
- **Lumière** : textures neutres, teintées par la lumière de l'heure et du temps (`StyleWorld.HorizonLight`) et un peu fondues dans la brume ; le ciel du jeu reste visible derrière (alpha).
- **Saison** : texture de la saison montrée (`SeasonLook`, calendrier du 15 novembre : 1er mars, 1er juin, 1er septembre, 1er décembre). Pendant les 7 jours de transition, la saison d'avant reste dessous (opacité jusqu'à mi-transition, puis elle s'efface) et la nouvelle apparaît dessus (opacité = progression adoucie).
- **L'Envers** : pas encore affiché dans le jeu. `HorizonView.Reversed` reste faux ; sa texture (`horizon_reverse_*`) n'est chargée que s'il devient vrai. Prête, non utilisée.
- **Tailles** : PC (modeste et complet) 8 192 × 512, téléphone 4 096 × 256 (`HorizonPanorama.Width`). Pas de 16 384 dans le dépôt (images de 4 096 × 256 d'origine pour le téléphone, 16 384 × 1 024 réduites par moitié avec Lanczos pour le PC). Fichiers : `unity/Assets/EdS/Interface/Resources/EdsHorizon/horizon_<saison>_<largeur>.png` (11 Mo en tout) ; réglages d'import par `EdsHorizonTextures` (taille maximale 8 192, sans mipmaps, bords bloqués).
- **Secours** : sans textures, les silhouettes de `HorizonProfile` servent encore (le profil reste dans le cœur, avec ses essais). Caché dans les pièces et dans le souvenir de la Rupture, comme avant.
- Compilation de contrôle seulement (`tests/EdS.Unity.CompileCheck`) : pas d'essai dans Unity dans cette PR. Essais du cœur : `V2292PanoramaTests`. Origine des images : [CREDITS.md](CREDITS.md).

**À venir** :
- le tour de caméra du point de vue du sommet. Le **brouillard à dissiper** et le **point de vue du sommet** sont faits au V2.29 (2) ([DONNEES.md](DONNEES.md#brouillard-de-carte-et-point-de-vue-du-sommet-sous-lot-v229-2)) : brouillard posé sur la grande carte du livre d'aventure.

Essais : `V229HorizonTests`, `V2292PanoramaTests`.

### Les vraies cartes des Trois Feux (sous-lot V2.32.1, 17 novembre 2026)

Livraison ChatGPT (`Eclats_du_Seuil_AssetLab/Trois_Feux`) : 56 cartes de 750 × 1050 (27 faces et un dos, édition ordinaire `STD` et dorée `OR`), tapis 1920 × 1080, cycle 256 × 256. `unity/Assets/EdS/Game/AdventureBook.Cards.cs` :
- **Fichiers** : `unity/Assets/EdS/Interface/Resources/EdsTroisFeux/` : `Cartes/` en PNG réduits à 375 × 525 (Lanczos) puis posés sur une marge transparente de **376 × 528**, multiples de 4 pour que Unity puisse les compresser sur PC (375 × 525 ne le permet pas) ; transparence gardée, ~20 Mo en tout avec le tapis), `tapis_1920.jpg` et `tapis_1280.jpg` (JPEG 85, choisi selon la hauteur de l'écran : 800 et plus pour le grand), `cycle.png` (256). Import (`EdsCardTextures`, `EdsInterfaceSetup.cs`) : compression de Unity, sans mipmaps, non lisibles. Icône du jeu doré : `Resources/EdsInterface/Peintes/jeu_des_trois_feux.png` (dos doré dans 128 × 128).
- **Mise en page** : tapis de 1920 × 1080 au centre (réduit si l'écran est plus étroit que 16:9), places à (280, 564, 848, 1132, 1416) en x, 222 × 311, rangée du PNJ à y 116 et celle du joueur à y 652 ; cartes posées au centre (143 × 200), textes sur deux plaques sombres de part et d'autre, pastilles des manches sous le cycle du tapis.
- **Entrées** : `AdventureBook.ReadCardsInput` (appelée par `EdsGame` quand la table est ouverte) : survol de la souris, clic, ou toucher en `TouchPhase.Began` seulement (la souris simulée à partir du doigt est ignorée) ; touches 1 à 5 et Échap comme avant.
- **Mémoire** : textures chargées par `Resources.Load` à l'ouverture, rendues par `Resources.UnloadAsset` à la fermeture de la table ou du livre ; aucun cache statique ; l'image de la main, du PNJ et des cartes posées réutilise des `RawImage` créés une fois.
- **Décisions de Damien (17 novembre 2026)** : 20 Mo d'images dans le dépôt, acceptable ; jeu doré repéré à l'ouverture de la table, effet à la partie suivante. **Entrées** : l'image où la table s'ouvre est ignorée ; au repos la zone d'une carte est sa place, la carte survolée seule l'étend vers le haut (« Se lever » est à y 586 à 614, hors zone).
- Essais : `V2321CartesImagesTests` ; compilation de contrôle seulement (`tests/EdS.Unity.CompileCheck`, qui reçoit `Resources.UnloadAsset`). À essayer dans Unity par Damien : calage des places sur le tapis, lisibilité des textes, retournement, téléphone.

## Lot C : modèles Tripo (16 novembre 2026)

Modèles du lot C (324 modèles finis à l'atelier, `Eclats_du_Seuil_AssetLab/Lot_C`), intégrés par PR empilées. Provenance : [CREDITS.md](CREDITS.md).

- **Rangement** : `Assets/EdS/Modeles/LotC/<catégorie>/<code>/<code>.fbx` (un seul maillage : le LOD1 de l'atelier, ou le LOD0 pour un objet porté en main de moins de 20 000 triangles : arbalètes, épieux, couteaux, lances et dagues des butins ; collision `UCX_` et autres LOD retirés ; échelle réelle en mètres, pivot au sol, axes −Z avant, Y haut), `<code>_couleur.jpg` (1024 au plus, 512 si le plus grand côté fait moins de 0,5 m) et `<code>_normale.png` (512). Environ 0,8 Mo par modèle.
- **Lien avec les données** : `LotCModels` (sans Unity) : chaque code, sa catégorie, son nom et ses cibles (`item:` objet du catalogue, `node:` nœud de récolte, puis `room:`, `piece:`, `village:` pour les intérieurs et le village) ; un modèle qu'aucune donnée ne décrit encore porte la raison (`Pending`) et n'est posé nulle part. Testé sur les vraies données : `LotCModelsTests` (fichiers, budget des textures, chaque cible existe).
- **Préparer** : le menu range dans `StyleCatalog.LotC` **les seuls modèles reliés aux données** (`LotCPieces`, matière de chacun par `OwnMaterial`) ; ceux en attente (`Pending`) ne sont ni chargés ni emportés dans le jeu construit (relecture de la PR #196 : mémoire du téléphone). `LotCModels.Find`, les cibles et `StyleCatalog.LotCModel` passent par des index construits une fois. Pose : `LotCLook.Place` (sans collision, bas des rendus au sol).
- **PR 1 (arbalète, butins, récoltes)** : les **nœuds de récolte** prennent leur modèle (`WorldMarkers.LotCNode`) : herbe de l'Aube sur les six nœuds d'herbes, primevère argentée, sauge de pluie, cèpes, trompettes du sous-bois (plantes grossies 2 fois, comme la pervenche d'avant), filons de fer en trois tailles (petit : `filon_ouest`, `filon_tour` ; moyen : `filon_centre`, `filon_pierres` ; grand : `filon_est`, à l'échelle réelle). Sans le modèle, l'essai d'avant reste (pervenche, rocher hérissé de minerai). Le trophée des Trois Bornes est relié à son objet (`item.trophee_des_trois_bornes`) ; les objets du sac n'ont pas encore d'affichage 3D.
- **PR 2 (objets du village, 75 modèles)** : la **forge de Maëlle** prend le foyer maçonné (`C_OV_A03`, braises sur sa sole vers 0,85 m, lueur juste au-dessus), l'enclume sur billot (`C_OV_A02`, le marteau posé sur sa table), le marteau moyen, le tonneau debout et la caisse moyenne (par `StyleLook.Prop` et `LotCModels.ForVillage`) ; les décors posés par le jeu prennent leur modèle (`Wave5View.Place`) : sacs de farine du fournil (trois tailles, tirées de l'identifiant), table de pains, caisse de poires de Bertille, charrette du hameau, bannières de fête ; les **panneaux** des croisements (obstacles `panneau_…`) deviennent le panneau sur poteau (`C_OV_C14`, `LotCModels.ForObstacle`). Sans modèle, l'essai d'avant reste. Relecture de la PR #197 : jamais deux enclumes (celle du code seulement sans l'enclume Tripo) ; l'échelle et « une seule variante » de `StyleLook.Prop`, la hauteur et le rang de `Wave5View.Place` valent aussi pour le modèle Tripo ; `Wave5View.Has` et `LotCModels.ForVillage` passent par des index. **Sans place** (posés nulle part) : les autres pièces de forge (auvent, soufflet, établi, outils, bac de trempe, râtelier, présentoir, charbon, meule), l'éclairage (réverbère, lanternes, torche : la lumière de nuit est réglée sur les lanternes faites par le code, à brancher avec un essai), le mobilier de rue, le marché et les décors de fête sans place dans les données, le puits et l'étal couverts (modèles de l'atelier déjà en place, Bourg au chantier du Bourg fortifié), la guirlande de fanions (sans mâts, alors que le jeu la pose au sol).
- **PR 3 (intérieurs de l'auberge, de la boulangerie et de la guilde, 70 modèles)** : dans une pièce, le meuble Tripo relié à un obstacle (`room:lieu/obstacle`, `LotCModels.ForRoom`) remplace celui du code ou du catalogue (`SpaceView.LotCFurniture`) : posé **dans l'emprise de l'obstacle** (`LotCModels.Fit` : avant vers la pièce, dos au mur le plus proche, grand côté le long de l'emprise, échelle de 1,15 au plus, petit côté aminci s'il dépasse, copies côte à côte le long d'un comptoir ou d'une étagère) : il ne déborde jamais de son obstacle, donc ne gêne ni porte ni passage (données de zone inchangées) ; relecture de la PR #200 : l'amincissement porte sur l'axe du modèle posé le long du petit côté de l'emprise, même pour un modèle presque carré resté sans quart de tour (testé), l'emprise de chaque modèle est mesurée une fois par code, le lieu de la pièce (`_room`) est oublié en sortie ; le corps du meuble posé par l'aménagement (table, étagères, caisses, tonneau…) n'est plus posé, les sièges et la vaisselle restent et se posent sur le modèle (`LotCModels.Replaces`). Les petits objets d'une sorte (`piece:lieu/sorte`, `ForPiece`) prennent leur modèle Tripo : bancs de l'auberge, miches et pelle de la boulangerie, écuelles, gobelets, marmites, cruches, lanternes, bougeoirs. Reliés : auberge (âtre, quatre tables, comptoir, tonneaux, étagère, caisses), boulangerie (comptoir de l'auberge, le sien étant trop profond pour l'obstacle ; étagère à pains, pétrin, sacs de farine), guilde (comptoir, tables des contrats, cheminée, rayonnage, caisses), archives (rayonnages, table, coffre, cheminée). Le four voûté de la boulangerie reste celui du code (sa bouche et sa lumière). Revue Codex de la PR #200 : les objets posés sans parent sur un comptoir Tripo (vaisselle, lanterne, panier) suivent le haut du modèle (`SpaceView.SurfaceY`, `InteriorRules.SurfaceHeight`), à leur écart d'origine. Relecture Codex de la PR #200 : une cheminée Tripo garde le feu de celle du code (bûches, braises, flammes et fumée du pack, `SpaceView.HearthFire`). **Sans place** : chambres, dortoir, réserve et cuisine de l'auberge, logement de Firmin, présentoir, table à façonner, banneton, râtelier de pelles, gueule du four, bureau, fauteuil, armoire, coffres, trophées, lutrin, objets de mur, registres, encrier, couverture, oreiller, torchon.
- **PR 4 (intérieurs du village, 93 modèles)** : même pose que la PR 3. Reliés : **chapelle** (huit bancs de nef, autel, deux supports de cierges, cierges), **épicerie** (comptoir de vente, rayonnage de pots, étagères à denrées, tonneaux de sel, sacs de réserve, bocaux, cruches, paniers, lanterne suspendue), **herboristerie** (petit comptoir, étagère de bocaux, étagère interdite en hauteur, table de tri, bocaux, fioles, paniers, lanterne), **mercerie** (comptoir de vente, table de coupe, rouet, rouleaux et étagère, coffre, tabourets, rouleaux de lin, paniers, lanterne), **maison du bourg**, qui est celle de Rosalie (`maison5`) : lit clos, cheminée domestique, table familiale, coffre, étagère à vaisselle, rouet, tabourets, bougeoir, assiettes, cruche, écuelles, paniers, lanterne suspendue. La statue de la chapelle et l'armoire et le tonneau de la maison gardent leur modèle d'avant. Revue Codex de la PR #201 : les huit bancs de nef regardent tous l'autel (quart de tour imposé, `LotCModels.YawFor` ; l'avant du modèle a été lu dans son export : dossier côté −x de Blender) ; à vérifier à l'essai dans Unity. Revues Codex de la PR #201 : les objets posés sans parent sur un comptoir, l'autel ou un support de cierges (vaisselle, lanterne, panier, chandeliers, bougies) suivent le haut du modèle Tripo qui remplace le meuble (`SpaceView.SurfaceY`, `InteriorRules.SurfaceHeight`), à leur écart d'origine ; leurs lumières restent à la hauteur de l'aménagement. **Sans place** : crypte, reliquaire, armoire de sacristie, table de fromages, rayonnage de réserve et bureau de l'épicerie, alambic et mortier, métier à tisser et mannequin, étage de Rosalie, banc ; intérieurs absents des données : forge, grange, moulin, tour de guet, maison paysanne ; petits objets que l'aménagement ne pose pas (livre, miel, fromage, ail, mortier, herbes, ciseaux, écheveau, bobine, couverture, oreiller, outils, registre).
- **PR 5 (intérieurs des nouveaux lieux, 29 modèles, catégories 05 et 06)** : versés au dépôt et rangés au catalogue, **reliés à rien** : aucun de ces lieux (fiches I01 à I21 : buste, forge maçonnée, chevalet à écharner, dressoirs, garde-robes, âtres, claie à fromages, râteliers, filet, tableau des équipes…) n'a encore de pièce ni de lieu dans les données. Bilan du lot C : **324 modèles intégrés (219 Mo), 76 reliés aux données, 248 en attente**, chacun avec sa raison dans `LotCModels` (`Pending`).
- **PR 6 (intérieurs de métier, décisions de Damien du 16 novembre 2026 vers 21 h 40)** : huit pièces nouvelles dans les données ([MONDE.md](MONDE.md#intérieurs-de-métier-lot-c-décisions-du-16-novembre-2026)) : forge couverte, grange, moulin (salle et étage des meules), tour de guet, maison paysanne, cuisine et chambres de l'auberge, meublées par 43 modèles du lot C reliés de plus (`room:`, et 4 déjà reliés ailleurs : étagère de la cuisine, caisses, coffre, lanterne suspendue), même pose que la PR 3 ; un objet de métier sans modèle préparé devient un bloc de bois (`InteriorFurniture.Fixture`). **Forge de Maëlle** : le soufflet, le bac de trempe, le tas de charbon, la meule, le râtelier d'armes, le présentoir de fers et l'établi posés autour d'elle (`LotCModels.ForgeYard`, `WorldMarkers.ForgeYard`), les sept outils en rang sur l'établi (`ForgeToolCodes`) ; places testées sans Unity (rien ne se chevauche, ni sur le chemin ni sur un obstacle, loin de Maëlle et de son apprentie, passage libre jusqu'à elle). Plantes grossies 2 fois et trois tailles de filons : gardées. La PR 5 (#202) reste en brouillon. Bilan : **134 modèles reliés, 190 en attente** (15 pièces de forge avec l'auvent, 43 meubles de plus). Le 17 novembre 2026 (décisions de Damien, vers 0 h 10) : plans recalés sur les fiches de ChatGPT, auberge sur trois niveaux (chambres, logement et dortoir, combles), **auvent de la forge** (`C_OV_A01`, `LotCModels.ForgeAwning`) posé au-dessus de la cour (poteaux testés hors des pièces, du chemin et du passage) ; le grenier de la maison paysanne (V1) repasse en attente. Pas vu dans Unity : l'avant des modèles et l'orientation des outils sur l'établi sont à vérifier à l'essai.
- **V2.56.2 (meubles des nouveaux lieux, 21 novembre 2026)** : 12 des 22 modèles en attente de la PR 5 sont posés dans les intérieurs des lieux reconstruits, chacun sur un obstacle nouveau de sa pièce (zones en `0.2.0-provisoire`, même pose que la PR 3) : **moulin à foulon** (table d'égouttage `table_egouttage`, peaux sur claie `ratelier_peaux`), **atelier du charron** (râtelier de haches `ratelier_haches`, étagère à bocaux `etagere_bocaux`), **salle de garde de la tour de signal** (tableau des équipes `tableau_equipes`, banc de sas `banc_sas`, cloche `cloche_signal`), **dortoir de l'abbaye** (armoire à vêtements `armoire_vetements`, garde-robe `armoire_garde_robe`, buste sur socle `statue_buste`), **relais du pont** (dressoir `etagere_dressoir`, évier de pierre `bac_evier`). `InteriorRules` reconnaît deux mots stricts de plus (`cloche`, `tableau`, avant « table »). Restent en attente, trop grands pour ces pièces ou sans place qui leur convienne : forge maçonnée, chevalet à écharner, foyer de cuisson, dressoir I06b, âtre du logis, garde-robe I13c, table et deux bancs, claie à fromages, filet sur traverse, étagère de bocaux I20. Placement hors de leur propre lieu : **option A retenue par Damien le 21 novembre 2026** (les 12 gardés, les 10 autres attendent leur lieu, comme décidé le 16 novembre). Essais : `InterieursTests`, `LotCModelsTests`. Rien n'a été vu dans Unity.
- **Sans données (posés nulle part)** : les cinq arbalètes (aucune arbalète dans le catalogue ni dans les classes), les 25 butins des grottes noyées et leurs récoltes (cresson des suintements, lamelles d'Éclat), les champignons et cristaux de la mine, les filons de cuivre et d'argent, les amas du Seuil, le cresson des sources, les quatre plats des saisons, la grappe, la hotte et le panier des vendanges.
- Limites : rien n'a été vu dans Unity (compilation contre les bouchons seulement) ; l'orientation des plantes et des filons est tirée de leur identifiant ; les chapeaux de lune gardent l'essai d'avant (pas de modèle du lot C).

### Pâtisseries de Firmin (19 novembre 2026)

Dossier de Damien « Les pains et pâtisseries » (`Eclats_du_Seuil_AssetLab/Firmin` : 16 modèles Tripo retouchés dans Blender, icônes, `PLAN.csv`). Provenance : [CREDITS.md](CREDITS.md).

- **Modèles** : `Assets/EdS/Modeles/LotC/09_Firmin/<code>/` (même chaîne que le lot C : un maillage, le LOD1 de l'atelier, environ 5 900 faces ; couleur JPEG 512 ; **normale PNG 256** au lieu de 512, pour le poids : ce sont des objets de moins de 0,3 m ; 6,1 Mo pour les 16). Les `.meta` ne sont pas versionnés (comme tout le lot C) : la préparation (`EdsStyle.LotCPieces`, `OwnMaterial`) fait le matériau et le range dans `StyleCatalog.LotC`. Table : `FirminPastries` et `LotCModels.Firmin` (cibles `item:` et `quality:objet/qualité`, `LotCModels.ForQuality`).
- **Trois niveaux de réussite** pour la couronne des moissons, la tarte renversée et la fouace des Semailles (N1 raté, N2 correct, N3 maîtrisé) : une pièce de la main du joueur suit sa qualité (normale N1, supérieure N2, chef-d'œuvre N3) ; une pièce sans marque (celle de l'étal) est celle de Firmin, N3 (`FirminPastries.Level`, proposition à valider).
- **Étal du fournil** (`WorldMarkers.FirminStall`) : avec les modèles préparés, la table du fournil montre ce que la boulangerie a encore en vente (`AdventureSession.FirminShowcase` : offres du jour, jours et saisons du schéma 7 des marchands, rien d'épuisé), 6 pièces au plus, refait une fois par minute du monde si la liste change ; sans eux, la vitrine d'avant (pains scannés).
- **Concours** : la pièce présentée au juge (`StoryEventKind.ItemPresented`) est posée en tête de l'étal ce jour du monde, au modèle de son niveau (`AdventureSession.PresentedPastry`, pas sauvegardé).
- **Icônes** : 16 icônes peintes du dossier en 128 px (`Resources/EdsInterface/Peintes`, cadre gris neutre d'origine), devant le pack de CraftPix (`ItemIcons.Keywords` vide pour ces objets) ; dans le sac, l'icône suit le niveau de la pièce (`FirminPastries.Icon`). Fiche : ce qui se lit dans la pièce (`text.firmin.*`).
- Limites : rien n'a été vu dans Unity (compilation contre les bouchons seulement) ; le verre du bocal de levain (matériau transparent à part dans l'atelier) prend le matériau unique du modèle, donc opaque ; pâtisserie tenue en main : V2.56.1 ci-dessous ; quelques modèles s'écartent des cotes du dossier en largeur (FIR04 0,13 m pour 0,11 ; FIR05 0,28 × 0,28 pour 0,28 × 0,19 : proportions de Tripo).

### Pâtisserie tenue en main (V2.56.1, 21 novembre 2026)

Décision de Damien du 19 novembre 2026 ([CADRAGE](CADRAGE.md) § 7 duodecies : « plus tard, avec les objets portés du héros »). Affichage seulement : moteur, sauvegarde et données inchangés.

- **Règle** (`HeldPastries.For`, sans Unity, testée) : en **mangeant** un objet de soin qui est une pâtisserie de Firmin (`AdventureSession.Drink` note `Eaten` et `Meals`), celle-ci reste **2,5 s** dans la main gauche, même en combat ou à cheval ; sinon, **hors combat, à pied et hors scène**, le héros tient la plus réussie de **ses** pièces (marquées de sa main, `WorldSession.SignerId` : celles qu'il garde pour le juge), à égalité la première de l'étal. Jamais les copies achetées portées, ni la pâte feuilletée ni le levain. **Option A retenue par Damien le 21 novembre 2026.**
- **Pose** (`GearLook.ShowHeld`, `ArenaView.ShowHeld`, `EdsGame`) : le modèle de Firmin du bon niveau (`FirminPastries.Model`), à l'échelle réelle, centré dans la paume de l'os de la main gauche (`LeftHand`, `hand.l`, `hand_l`) ; sans cet os, devant le flanc gauche du corps simple. Refait seulement quand la pièce change.
- Essais : `V2561PatisserieEnMainTests`. Limites : rien n'a été vu dans Unity (compilation contre les bouchons seulement) ; décalage dans la paume fixé à la main (0,09 m le long de l'os), à régler dans Unity ; le bouclier du paladin est sur le bras gauche : la pièce passe devant ; les plats de fête mangés (`EatFeastDish`) ne passent pas en main (leurs modèles P01 ne sont pas dans le dépôt).

## Les fêtes d'Orsédia dans le jeu : étal et interface (sous-lot F4, 19 novembre 2026)

Cœur déjà fusionné (F1 à F3 : `feasts.json` v2, sauvegarde v27, `WorldSession.Feasts.cs`). Ce sous-lot l'affiche dans le jeu, sans changer les règles, la sauvegarde ni les données de fête ; textes **0.38.0**.

- **Activités auprès des invités** : réponses ajoutées au dialogue d'un invité de la fête en cours (après celles de l'histoire et des cartes, `AdventureSession.FeastAnswers`) : « [Fête] Le défilé des masques (+10 Obole du Masque) », ou « (déjà fait aujourd'hui) » (essai à blanc des règles). Choisie : `WorldSession.JoinFeast` ; refus annoncé, rien ne change.
- **Étal de Maître Florentin** : la réponse « [Fête] Voir l'étal de fête. » de son dialogue ouvre un panneau du livre (`AdventureScreens.Panel.Feast`, `AdventureBook.Feast.cs`, même présentation que la boutique) : les offres du mois (icône, nom, sorte, prix en monnaie de la fête, Acheter grisé avec l'état : acquis, pas assez de pièces en rouge, plats gardés), la **récompense de l'an dernier en rattrapage** (« Rien à rattraper » sinon), la monnaie de la fête et son icône, où en est la fête (activités faites sur celles qu'il faut, ou fête gagnée), l'accroche, les règles de la monnaie, les autres monnaies de fête gardées, le bouton Parler. Ouvert une seule fois par la demande du dialogue (`TakeFeastStallRequest`), fermé par Échap comme la boutique ; le jeu est figé tant qu'il est ouvert (pas de fuite d'entrées) ; boutons uGUI (souris et toucher).
- **Annonces** : pièces gagnées avec le total (« +10 Obole du Masque (10 / 999). »), plafond atteint et pièces perdues, fête gagnée (récompense, et titre la première fois), compteurs pleins ; les mêmes pour un concours de l'histoire (événements du dialogue).
- **Bourse** : la monnaie de la fête en cours à la suite de la bourse (écran du personnage) ; toutes les monnaies gardées dans le panneau de l'étal.
- **Étal sur la place** (`WorldMarkers.Feasts.cs`, pose sans Unity `FeastLooks.Stall`) : pendant la fête, devant le forain (qui regarde le point sûr le plus proche, comme tout PNJ au repos) à 1,9 m, la tente ou la table du marché (packs de l'Asset Store, comme l'étal du colporteur) ; ses décorations du mois (`stall`) aux bouts de l'étal puis de part et d'autre du forain, l'avant vers les visiteurs, chacune à une place libre (emprise en disques le long de sa largeur, marge de 0,25 m : obstacles, étal, forain, autres décorations), sinon pas posée. Refait quand la fête change, retiré après elle. Testé sur les vraies données pour les 12 fêtes : toutes posées, hors des obstacles, des PNJ, des invités et des portes.
- **Relecture indépendante de la PR #218** : l'étal n'apparaît ni en intérieur (`!Indoors`) ni hors de la zone de l'histoire (`WorldSession.FeastStall` : `InStoryZone`) ; l'étal lui-même est posé hors des obstacles, des rues et des chemins (le dallage de la place, route `place_…`, n'en est pas une : le forain s'y tient), des PNJ (places de jour et de pluie), des invités, des points sûrs et des portes : devant le forain si c'est libre, sinon tourné autour de lui puis un peu plus loin ; pose calculée par le cœur une fois par fête (`AdventureSession.FeastStallLayout`) ; un double clic sur Acheter n'achète qu'une fois (bouton bloqué jusqu'au rafraîchissement suivant). Décisions de Damien du 19 novembre 2026 : réponses du dialogue et bourse gardées.
- **Modèles** : les **40 décorations d'étal** seulement (`Assets/EdS/Modeles/Fetes/<code>/<code>.fbx`, couleur JPEG 1 024, ou 512 sous 0,5 m, normale PNG 512 ; maillage réduit à 6 000 faces au plus, 4 000 sous 1 m, 2 500 sous 0,5 m), 28 Mo ; mêmes axes que le lot C (avant vers +z) ; préparés par le menu (`EdsStyle.FeastPieces`, `StyleCatalog.Feasts`, `LotCLook.PlaceFeast`). Les 20 autres décorations viennent avec le décor du mois (F5).
- **Icônes** : 108 icônes 128 × 128 (`Peintes/fete_f01_d01.png`…, `scripts/icones_fetes.py`) : plat, monnaie et récompense d'après les icônes du dossier, décorations et costume détourés de leur image de référence.
- Tests : `FetesF4EtalTests` (aventure sur les vraies données au Carnaval : étal, achats, refus, rattrapage l'année d'après, activité de Lison, plafond et fête gagnée ; pose de l'étal pour les 12 fêtes ; modèles, budget, icônes, textes ; contrôles de source Unity).
- Limites : rien n'a été vu dans Unity (compilation contre les bouchons seulement) ; l'avant des modèles des fêtes est supposé comme celui du lot C ; sans les packs de l'Asset Store, l'étal n'a pas de tente ni de table, seulement ses décorations ; s'il marche (emploi du temps), l'étal reste à sa place de fête ; aucune collision (un joueur peut traverser l'étal).

## Le décor du mois des fêtes (sous-lot F5, 19 novembre 2026)

- Pendant chaque fête, ses **cinq décorations** (arches, lanternes, bannières, mâts…) sont posées sur la **place du village** (là où se tient le forain, lieu `bourg`) et sur la **place du marché du Bourg** (`place_du_marche_de_la_ville`) : une de chaque par place, à la première place qui convient sur des cercles de 4 à 22 m autour du centre du lieu (16 directions), tournées vers le centre (`FeastLooks.Village`, sans Unity ; `AdventureSession.FeastDecorPieces`, calculé une fois par fête sur la carte entière).
- **Places validées** : emprise (disques le long de la largeur, marge de 0,25 m) hors des obstacles, **hors des routes** (bord de la chaussée), à **2,5 m des portes**, à 1 m des PNJ (places de la journée et de pluie comprises), des invités de toutes les fêtes, des points sûrs et des accessoires du Bourg fortifié, sans toucher l'étal du forain ni ses décorations, ni une autre décoration. Testé sur les vraies données pour les 12 fêtes : les cinq décorations sur chacune des deux places, au moins une dans chaque autre lieu.
- **Décisions de Damien du 19 novembre 2026** : le décor va aussi **devant l'auberge** et au **parvis de la chapelle** (carré de 14 m devant leur porte, côté rue) et aux **portes du Bourg fortifié** (carré de 16 m à 9 m de chaque porte, côté ville), mêmes règles de placement (`AdventureSession.FeastDecorPlaces`). Comme pour l'étal, le dallage d'une place (route `place_…`) n'est pas une rue : une décoration peut s'y poser ; jamais sur une rue ni un chemin. **Maison du joueur** : décidée, en chantier à part après les lieux reconstruits (les décorations achetées y seront posées).
- **Relecture indépendante de la PR #219** : le calcul est gardé par fête **et par zone**, et jamais vide en mémoire (une fête commencée en intérieur, ou une sauvegarde reprise en intérieur, pose le décor en sortant) ; le test vérifie les vraies distances aux PNJ, invités, points sûrs, portes, accessoires du Bourg et à l'étal.
- **Retirées après la fête** : le décor est posé avec l'étal (`WorldMarkers.Feasts.cs`) et détruit avec lui quand la fête change ou finit.
- **Modèles** : les **60 décorations** (les 20 de plus que l'étal), 42 Mo en tout ; ni plats, ni monnaies, ni récompenses en 3D.
- **Décorations achetées par le joueur** : pas encore de maison du joueur (décidée par Damien le 19 novembre 2026, chantier à venir) : elles restent dans la sauvegarde (`owned`) sans être posées.
- Tests : `FetesF5DecorTests` ; `FetesF4EtalTests` (60 modèles, budget).
- Limites : pas vu dans Unity ; les arches ne sont pas posées au-dessus des routes (elles bloqueraient le passage sans collision réglée) : elles se tiennent sur la place, à côté.

## Costumes, plats et ambiances des fêtes (sous-lot F6, 19 novembre 2026)

- **Tenues** : un jour de fête d'Orsédia, les habitants génériques sortent leurs beaux habits (comme avant) aux **deux teintes de la fête** (`HumanWardrobe.FeastTints` : lanternes or et rouge, liens rose et vert tendre… Givre blanc de glace et bleu de givre ; 24 teintes de plus dans `HumanWardrobe.Tints`), par `HumanBodies.Feast` (posé par `EdsGame`). Gardes, bandits et héros gardent leurs couleurs. Les costumes C01 ne sont pas modélisés : la teinte en tient lieu, sans accessoire propre à chaque fête.
- **Plats** : aucun système de nourriture n'existait. Les plats achetés chez le forain (compteur `dishes`, sauvegarde v27 **inchangée**) se mangent : opération du cœur `FeastRules.Eat` / `WorldSession.EatFeastDish` (un plat de moins ; refus `NoDish`, hors combat ; refus atomiques), dans l'écran du personnage (« Plats de fête » sous l'aide du sac : une case par plat, un clic en mange un). **Réconfort** annoncé et affiché dans le bandeau du lieu pendant 60 minutes du monde (« Réconforté (Tourte des vœux) ») : **aucune statistique de combat**, ni soin ni bonus.
- **Ambiance** (`FeastMood.Of`, `StyleWorld.SetFeast`) : par-dessus l'heure et le temps, dehors seulement : teinte de la lumière et de la brume, brume rapprochée (semailles, moissons, Échos, Givre), lanternes allumées la nuit (Lanternes, Feux du Seuil, Échos, Veillée…). La neige reste celle de la saison (hiver) : pas de chute de neige propre au Givre.
- **Écrans de chargement** : pendant une fête (dehors, zone de l'histoire), l'écran peint est l'**image d'ambiance de la fête** avec son accroche (`LoadingScreens.ForFeast`, `Chargements/1920` et `/1280`, `ch_fete_01.jpg`…, 8 Mo en tout), par le même `LoadingView`.
- **Relecture indépendante de la PR #220** : l'ambiance et la tenue de fête (état statique de `StyleWorld` et `HumanBodies`) sont remises à zéro en quittant l'aventure ; un clic sur un plat mange le plat de la fête de sa case (jamais le suivant) ; refus en combat et sans plat testés côté cœur, état inchangé.
- **Décisions de Damien du 19 novembre 2026** : réconfort à rendre réel hors combat (60 minutes de jeu, +10 % proposé, sans statistique de combat ; demande un changement du moteur) ; accessoire par fête plus tard, avec les costumes en 3D.
- Textes **0.39.0**. Tests : `FetesF6CostumesPlatsTests`. Pas vu dans Unity.


### Accessoires de fête des habitants (V2.56.3, 21 novembre 2026)

Décision de Damien du 19 novembre 2026 ([CADRAGE](CADRAGE.md) § 7 undecies : « un accessoire par fête, plus tard, avec les costumes en 3D »). Affichage seulement.

- **Quel accessoire** (`FeastAccessories`, sans Unity, testé ; **décision de Damien du 21 novembre 2026, option B**) : les habitants en fête tiennent **le plat de la fête** (P01) en main droite, porté à plat ; la récompense n'est pas portée, pour qu'elle reste rare. **Exception** : au Carnaval, le **masque de l'Autre Rôle** (R01), vrai accessoire de costume, se porte sur le visage.
- **Qui** : les mêmes habitants que ceux qui prennent les teintes de la fête (`HumanWardrobe.FeastTints`) : ni gardes, ni bandits, ni le héros ; posé à l'habillage (`StyleLook.Dress` → `FeastAccessoryLook.Attach`), attaché à l'os (`Head`, `hand_r`/`RightHand`), il suit l'animation. Comme la tenue, un habitant déjà là quand la fête commence garde son aspect jusqu'à sa réapparition.
- **Modèles** : les 11 plats `Modeles/Fetes/F01_P01` … `F12_P01` (sans celui du Carnaval) et le masque `F03_R01` (même chaîne que les décorations : maillage réduit à 2 500 faces, couleur JPEG 512, normale PNG 512 ; 5,3 Mo pour les 12), rangés par le menu avec les autres (`StyleCatalog.Feasts`).
- Essais : `V2563AccessoiresDeFeteTests`, `FetesF4EtalTests` (72 dossiers : 60 décorations, 11 plats, le masque). Limites : rien n'a été vu dans Unity (compilation contre les bouchons seulement) ; décalages (visage, poitrine, main) fixés à la main ; le masque est plus petit que sa cote du dossier (échelle Tripo : 0,125 m de large pour 0,22) ; la main droite ne se ferme pas sur le plat.

## La grotte derrière la cascade (chantier V2.46, 21 novembre 2026)

- **Un dessous** (`AdventureMap.Underground`) est dessiné par `SpaceView.Cave` : sol et murs de roche autour de l'aire, chaque obstacle selon sa pièce (`CaveLooks.PieceFor` : paroi, stalagmites, pilier, bassin d'eau, cristaux qui luisent, éboulis, coffre), le **rideau d'eau** sur la porte et le jour qui passe à travers (lumière qui suit l'heure : éteinte la nuit).
- **Pénombre** : `StyleWorld.SetCave` passe à l'abri comme une pièce (ni ciel, ni soleil) avec la lumière froide et la brume presque noire de `CaveLooks` (de 5 à 24 m). La pluie (`WeatherFx`), la neige au sol (`SnowCover`) et les voix des bêtes du dehors suivent `AdventureSession.Sheltered` (intérieur ou dessous) : la pluie restait affichée dans un dessous (noté au V2.45.2), c'est corrigé.
- **Modèles du kit** (faits le 21 novembre 2026, 240 crédits validés par Damien) : `Assets/EdS/Modeles/Resources/Grotte/<nom>.fbx` avec `<nom>_couleur.jpg` et `<nom>_normale.png`, à plat (`paroi_grotte`, `stalagmites`, `pilier_grotte`, `rideau_d_eau`, `bassin_grotte`, `cristaux_grotte`, `eboulis_grotte`, `coffre_grotte` ; `CaveLooks.Models`, `CaveLooks.NameOf`). Finition Blender de l'atelier (`Grotte/finir_grotte.py`) : un seul maillage, pivot au sol au centre, allégé à 50 %, plus grand côté horizontal sur X, rideau d'eau tourné vers l'intérieur (+Z). **Préparer** (menu du style, `EdsStyle.CavePieces`) leur donne leur matière URP (couleur, normale) ; le jeu les charge par leur nom (`Resources.Load("Grotte/<nom>")`), étirés à l'emprise de leur obstacle, sans collision. Si un modèle manque, une forme simple le remplace (prisme de roche, cônes pour les stalagmites, nappe d'eau).
- **À essayer** : entrer par la porte au pied de la cascade (à l'est du bassin), vérifier la pénombre, l'absence de pluie quand il pleut dehors, le jour du rideau d'eau de jour et de nuit, le gardien au fond de la salle du bassin.

## Les mines de la carrière (chantier V2.47.2, 22 novembre 2026)

- **La mine** est un dessous dessiné par `SpaceView.Cave` (même pénombre, ni pluie ni neige) ; ses obstacles qui ne sont pas du kit de grotte prennent une pièce du **kit de mine** (`SpaceView.Mine`, `MineLooks.PieceFor`) : paroi boisée, étai (avec une lanterne : lumière chaude), rails, wagonnet, filon, effondrement, caisses, **cristaux du Seuil** (violets, ils luisent), coffre, **rivière souterraine** (eau qui ondule sur un lit sombre). La caverne du fond reprend les parois et stalagmites du kit de grotte.
- **Passerelle** : posée sur l'écart entre deux bras de la rivière (`MineLooks.Bridges`). **Portes** : l'**ascenseur** sur les portes de genre puits, les **échelles** sur les portes de genre escalier (`MapDoor.Kind`), le jour de la bouche (sans rideau d'eau) sur la porte qui mène dehors.
- **Modèles du kit** (faits le 22 novembre 2026, 390 crédits validés par Damien le même jour) : `Assets/EdS/Modeles/Resources/Mines/<nom>.fbx` avec `<nom>_couleur.jpg` et `<nom>_normale.png`, à plat (`MineLooks.Models` : `paroi_mine`, `etai_mine`, `rails_mine`, `wagonnet_mine`, `ascenseur_mine`, `filon_mine`, `effondrement_mine`, `passerelle_mine`, `cristaux_seuil`, `lanterne_mine`, `echelles_mine`, `coffre_mine`, `caisses_mine`). Finition Blender de l'atelier (`Mines/finir_mines.py`, comme la grotte) : un seul maillage, pivot au sol au centre, allégé à 50 %, plus grand côté horizontal sur X, échelle de la fiche. **Préparer** (`EdsStyle.MinePieces`) leur donne leur matière URP ; le jeu les charge par leur nom (`Resources.Load("Mines/<nom>")`), sans collision. **Pose** (`MineLooks.Fit`) : étirés à l'emprise de leur obstacle au sol, tournés d'un quart de tour si leur long côté la croise (rails le long d'une voie nord-sud, passerelle au-dessus de la rivière), à la **hauteur fixe de leur pièce** (`MineLooks.ModelHeightOf` : rails 0,25 m, passerelle 1,2 m, paroi 6 m…) : une pièce longue et plate reste plate. L'ascenseur, les échelles et les lanternes gardent leur taille de fiche. Si un modèle manque, des formes simples : prismes de roche et de bois, chevalement de quatre montants et sa cage pour l'ascenseur, bouche noire et montants pour les échelles, planches et garde-corps pour la passerelle.
- **À essayer** : entrer par la bouche de la mine (devant les planches, au carreau), descendre par l'ascenseur puis les échelles, vérifier les lanternes des étais, la rivière et la passerelle, la lueur violette des cristaux au fond.


## La vallée, la cascade et la forêt des Loups (V3.15.4, 11 décembre 2026)

Décision de Damien du 10 décembre 2026 (« modèles Tripo… de la vallée, de la forêt », « je veux vraiment que tout soit au Max ») : les lieux de la vallée et de la cascade (V2.31) et de la forêt (V2.32) prennent les modèles de leur kit. Règles pures dans `EdS.Runtime/ValleyLooks.cs` (testées : `V3154ValleeForetTests`), pose dans `SpaceView.Vallee.cs` et, hors de la fenêtre de la zone, dans `CellStreamView`. **Affichage seulement** : aucun obstacle, aucune règle, aucune donnée du moteur ne change.

- **Kit** : onze modèles générés par Tripo, à plat dans `Assets/EdS/Modeles/Resources/Vallee` (`<nom>.fbx`, `<nom>_couleur.jpg`, `<nom>_normale.png`, textures de 1 024 px). Tripo respecte mal les proportions demandées : les tailles sont celles des modèles reçus (`scripts/atelier/vallee/mesures.json`), jamais étirés par l'atelier.

| Modèle | Taille (long × large × haut) | Triangles | Sert à |
| --- | --- | --- | --- |
| `falaise_vallee` | 12 × 9,5 × 12,9 m | 4 999 | pan de falaise en strates, sommet moussu (variante 1) |
| `falaise_eboulis_vallee` | 12 × 8,2 × 13,2 m | 4 999 | pan de falaise fissuré, éboulis au pied (variante 2) |
| `cabane_pecheur_vallee` | 5 × 4,2 × 3,7 m | 10 000 | cabane du pêcheur : planches grises, chaume, nasses et filets |
| `pont_suspendu_vallee` | 9,6 × 2,6 × 3,4 m | 7 000 | pont suspendu : planches, cordes, quatre poteaux sur dés de pierre |
| `taniere_foret` | 5 × 4,6 × 3,4 m | 6 000 | gueule de la tanière : rochers sombres, crâne de cerf, racines |
| `rocher_taniere_foret` | 4,5 × 3,8 × 3,7 m | 4 000 | rocher moussu de la tanière, os rongés au pied |
| `cabane_bucheron_foret` | 6 × 4,3 × 4,1 m | 9 999 | cabane du bûcheron : rondins, bardeaux moussus, tas de bois |
| `pierre_druide_foret` | 0,9 × 0,9 × 4 m | 3 000 | pierre levée aux spirales gravées (variante 1) |
| `pierre_druide_couchee_foret` | 1,9 × 1,9 × 2,2 m | 2 999 | pierre brisée, son sommet tombé à son pied (variante 2) |
| `souche_foret` | 1,8 × 1,7 × 1,05 m | 2 500 | souche aux champignons |
| `tronc_couche_foret` | 5 × 2 × 1,6 m | 3 500 | tronc couché moussu |

- **Quelle pièce pour quel obstacle** (`ValleyLooks.PieceFor`, par le début de l'identifiant) : `falaise…` (cascade, collines, crête), `maison_cabane_du_pecheur…`, `maison_cabane_du_bucheron…`, `bloc_taniere…`, `bloc_cercle_des_druides…`, et le passage `riviere_vallee_pont_suspendu…`. Les ancrages du pont et les rochers du bassin gardent leur rocher. Souches et troncs couchés n'ont pas d'obstacle (décor).
- **Pose** (`ValleyLooks.Layout`, une fois par aire : 176 pans de falaise, 2 cabanes, 5 rochers de tanière, 9 pierres, environ 440 souches et troncs sur un PC fort) :
  - **falaises** : chaque bande est découpée le long de son grand axe (la crête en biais garde son sens) en pans égaux au pas le plus proche de 12 m, sur toute l'épaisseur de l'emprise ; chaque pan déborde de 35 % sur ses voisins (les rochers s'amincissent vers leurs bouts), sans dépasser les bouts ; les deux variantes alternent sans jamais trois pans pareils de suite, un demi-tour sur deux, hauteur de 9 à 14 m (± 10 %). La paroi de la cascade (14 m d'épaisseur) est une grande paroi : pans de 20 m, hauts de 18 à 19 m ;
  - **cabanes** : dans leur emprise, proportions gardées (au plus 15 % d'étirement), la porte vers celui des deux grands côtés le plus proche d'un sentier ; la lanterne de porte reste, du côté de la porte ;
  - **tanière** : la gueule (crâne de cerf, os) sur le bloc du fond du fer à cheval, tournée vers l'ouverture (le sud) ; un rocher moussu sur chacun des quatre autres blocs, chacun remplissant son emprise ;
  - **cercle des druides** : six pierres levées (environ 4 m) et trois brisées (numéros multiples de trois), une face vers l'arbre millénaire, chacune dans son emprise ;
  - **souches et troncs couchés** : cinq dans la cour du bûcheron (rien devant la porte), quatre autour de la tanière (dehors), et un semis dans les lieux de forêt (une maille de 30 m sur trois), toujours à 3 m au moins d'un sentier, hors des obstacles et à l'écart des pieds des arbres des nappes (`CellDecor.ForestSpot`) ;
  - **pont suspendu** (`ValleyLooks.OpenPassages`, `BridgeFor`) : posé seulement quand le passage est **ouvert** (son obstacle n'est plus dans la session alors que son emprise touche la fenêtre), en travers de la rivière, ses poteaux sur les berges entre les ancrages. Comme sous le pont du village (le précédent : la coupure entre `riviere_sud` et `riviere_nord`), le **lit est creusé** sous lui (`SpaceView.Rivers` reçoit le passage ouvert) et l'**eau coule dessous** ; le héros reste à la hauteur des berges (`StyleWorld.StandHeight` ne suit pas le lit), donc **sur les planches**, posées 2 cm au-dessus du sol (le modèle est enfoncé de la hauteur de son tablier). Le tablier est **aussi large que le passage** (6 m : on marche sur toute sa largeur, jamais au-dessus de l'eau à côté du pont) ; le modèle est donc élargi 2,3 fois (ses planches, posées en travers, s'allongent). Fermé, le passage reste de l'eau, comme avant.
- **Chute d'eau de la cascade** (demande de Damien du 11 décembre 2026 ; `EdS.Runtime/WaterfallLooks.cs`, `SpaceView.Cascade.cs`, `WaterfallFlow.cs`) : une chute tombe là où une eau vient toucher une falaise du kit (`WaterfallLooks.Falls` : aux Vallons, une seule, la rivière de la vallée contre `falaise_cascade`, en (588,8 ; 1 078), face au bassin). Tout vient des données : la place (le milieu des sommets de l'eau contre la falaise), la largeur (celle de l'eau, × 1,6 : 4,2 m), la hauteur (86 % du pan de falaise au-dessus : environ 15,5 m). La **nappe** (`Sheet` : 16 rangs de trois sommets, 10 sur un PC modeste, 6 sur un téléphone) quitte la lèvre en retrait dans la roche, retombe en arc jusqu'à l'eau, s'élargit et blanchit ; sa **texture de filets d'eau** est faite par le code (`Streak`, 64 × 128, sans couture) et **défile** vers le bas (`Scroll`, 0,85 tour par seconde ; `WaterfallFlow.Update` : un décalage de texture et une clarté, aucune allocation), assombrie la nuit. Au pied, **brume** qui monte (30 bouffées au plus, 16 sur un PC modeste, 8 sur un téléphone) et **écume** qui jaillit (48, 24, aucune sur un téléphone). Shader « EdS/Particule » (sans éclairage, déjà dans les builds) : l'eau du jeu (`StyleWorld.Water`, « EdS/Eau ») ne convient pas à une nappe verticale, ses vagues étant projetées sur le sol. La zone la pose si son pied est sous sa fenêtre, la case de son pied sinon. Sans les pans de falaise du kit, pas de chute (comme avant) ; jamais dans l'Envers.
- **La chute gèle en hiver** (V3.15.7 ; demande de Damien du 11 décembre 2026, réponse « Oui » à « faut-il faire geler la chute d'eau en hiver ? » ; affichage seulement) : `WaterfallFlow.Update` lit la glace montrée (`SeasonView.Shown.Ice`, de 0 à 1 : celle du lac, même calendrier, du 1er au 7 décembre ; en réseau, la saison du serveur par le même `SeasonView` ; 0 sans saison montrée) et la passe aux règles pures de `WaterfallLooks` (bornées, NaN = 0) : `Freeze` (taux de gel), `FlowSpeed` (1 moins le gel : nappe figée une fois gelée), `Spray` et `Rumble` (le carré du reste : brume, écume et grondement nuls une fois gelée, éteints avant la nappe), `Tint` (teinte bleu pâle `IceR/G/B` remplaçant jusqu'à 85 % de celle de la nappe, opacité jusqu'à 1,45 fois).
  - **Sans saut** : le défilement suit un temps de flot accumulé (`_flowTime`, une avance par image, commun aux chutes) au lieu de `Time.time` ; quand le gel change, la vitesse change, jamais la position.
  - **Matériau partagé** : `_Tint` (rgb remplace la couleur des sommets selon a) et `_Opacity` (multiple) sont écrits seulement à un changement du gel, avec des identifiants `Shader.PropertyToID` gardés. Ces deux propriétés sont nouvelles dans `Particule.shader` (deux rendus, dans le tampon par matériau) avec des valeurs neutres (`(1, 1, 1, 0)` et `1` : `lerp` à 0 et `saturate` d'une opacité déjà dans [0, 1]) : les autres matériaux de ce shader (fumées, étincelles, braises) ne les posent pas et ne changent pas.
  - **Particules et son** : le débit de la brume et de l'écume (`rateOverTime` de plein été gardé dans `WaterfallFlow`) et le volume du grondement (`SoundMixer.Retrack`, qui change le volume de base d'une source déjà suivie, le gain du canal restant appliqué) ne sont posés qu'à un changement du gel ; aucune allocation par image.
  - **Pas fait** (fait au V3.23.15, [plus bas](#la-chute-gelée-qui-se-voit-v32315)) : stalactites et liseré de givre au pied (facultatif, laissé de côté : la nappe prise par la glace suffit pour une première version). La glace garde la texture de filets d'eau, immobile. À juger en jeu (rien n'a été vu dans Unity) : du 1er au 7 décembre, la nappe ralentit, pâlit et se tait ; à partir du 8, elle est prise par la glace.
- **Rochers du bassin et ancrages du pont** (`bloc_rocher_chute_1` à `6`, `bloc_ancrage_pont_suspendu_chute_1` à `4`) : ils ne sont pas de ce kit ; en jeu ce sont des rochers du catalogue (`StyleSlot.Rock`, comme les blocs de la carrière). Les blocs gris des images de contrôle ne sont qu'un raccourci du rendu Blender.
- **Zone et cases** : la vue de la zone pose les pièces dont le centre est sous sa fenêtre peinte (`SpaceView.Covered`) : avec leur obstacle s'il est dans la session (`ValleyObstacle`), sinon d'après l'aire entière (`ValleyDecor`, `ValleyLooks.Beyond` : décor sans obstacle et obstacles qui ne touchent pas la fenêtre sans marge) ; les cases posent les autres (`ValleyLooks.ForCell`), et ne posent plus les rochers de paroi des falaises (`ValleyLooks.CliffRock`). Ni double, ni manque (essai sur les vraies données, dix fenêtres).
- **Machines** : sur un téléphone, pans de falaise allongés (pas × 1,4 : 126 au lieu de 176) et pas de semis dans les sous-bois (les cours restent) ; sur un PC modeste, la moitié du semis, et les petites pièces ne projettent pas d'ombre. Les grandes pièces (3 m et plus) sont des occulteurs, comme les murs.
- **Repli** : s'il manque un modèle d'une pièce (ou ses matières, avant « Préparer l'essai de style »), tout ce qui porte cette pièce garde son habit d'avant (paroi de rochers, maison du catalogue, rocher), dans la zone comme dans les cases ; souches, troncs et pont ne sont alors pas posés (il n'y avait rien). Rien dans l'Envers ni dans un dessous.
- **Atelier** (`scripts/atelier/vallee/`) : `modeles.json` (fiches et descriptions données à Tripo), `tripo_vallee.py` (génération ; l'identifiant de chaque tâche est noté dès sa création ; clé lue hors du dépôt), `finir_vallee.py` (Blender : un seul maillage, long côté sur X, échelle unique, allègement, pivot au sol, textures 1 024 px, export FBX, `mesures.json`), `apercu_vallee.py` et `poses.json` (rendus de contrôle ; `poses.json` se refait avec `EDS_VALLEE_POSES=<chemin> dotnet test --filter Les_rendus_de_controle`).
- **Images de contrôle** (Blender, pas Unity ; pièces posées d'après `ValleyLooks`, sol plat, eau en bleu dans son lit, nappe de la chute en blanc sans sa texture ni sa brume, autres obstacles en blocs gris, héros en rouge) : [les onze modèles](cartes/kit_vallee_modeles.jpg), [cascade](cartes/kit_vallee_cascade.jpg), [falaise des collines](cartes/kit_vallee_falaise_des_collines.jpg), [cabane du pêcheur](cartes/kit_vallee_cabane_du_pecheur.jpg), [pont suspendu](cartes/kit_vallee_pont_suspendu.jpg), [tanière](cartes/kit_vallee_taniere_de_la_meute.jpg), [cabane du bûcheron](cartes/kit_vallee_cabane_du_bucheron.jpg), [cercle des druides](cartes/kit_vallee_cercle_des_druides.jpg).
- **Relecture indépendante de la PR #355** (11 décembre 2026) :
  - souches et troncs restent à 2,5 m au moins des places où l'on s'arrête (`ValleyLooks.KeepClear` : places de jour des PNJ, points sûrs, ateliers, nœuds de récolte, portes, secrets ; 143 places et 40 portes aux Vallons). Les places qui changent avec l'heure (`Clearings`, `Speakers`) ne comptent pas : la mise en place reste la même à toute heure ;
  - les arbres que la vue de la zone dessine sous sa fenêtre dans les grandes forêts (`SpaceView.RegionForest`) sont les places des cases (`CellDecor.HoleTrees`, donc des pieds de `ForestSpot`) : souches et troncs s'en écartaient déjà, un essai le montre sur trois fenêtres de la forêt profonde ;
  - `ValleyPose` mesure les bornes de chaque modèle une seule fois (première copie), puis pose par le calcul ; plus de recherche de collision sur un modèle qui n'en a pas ;
  - occulteurs : chaque pan de falaise (un maillage, un rendu) reste un occulteur, car on peut marcher derrière une falaise partout, pas seulement près d'un chemin. Coût : au plus 48 pans sous la fenêtre peinte la plus chargée (essai), soit moins de la moitié des occulteurs des rochers de paroi d'avant (un rocher et son rocher de pied tous les 3,2 m) ;
  - les matières des modèles répétés (pans de falaise, souches, troncs, rochers de tanière, pierres) sont instanciées par l'éditeur (`ValleyLooks.Instanced`), comme celles des pièces du Bourg ;
  - la règle « un passage ouvert du pont donne un lit à creuser » est une règle pure testée (`ValleyLooks.PassageBeds`), lue par `SpaceView.Rivers` et par le décor ;
  - `WaterfallFlow` garde ses identifiants de propriété (`Shader.PropertyToID`) ;
  - hauteurs : la zone (`StyleWorld.StandHeight`) et les cases (`_relief.Height`) lisent le même relief (`StyleWorld.Relief`), donc une pièce a le même sol des deux côtés du raccord ; seul le pied de la chute différait (lit creusé dans la zone, eau posée à plat dans les cases) : il finit maintenant à la surface de l'eau réellement dessinée (`WaterfallLooks.WaterSurface`) ;
  - **son de la chute** : un grondement posé à son pied (`WaterfallLooks.Sound` : la boucle de la rivière du catalogue, plus grave, en son 3D sur le canal de l'ambiance, comme les braises du four de Firmin ; plein jusqu'à 6,5 m, éteint à 58 m). Sans cette boucle au catalogue, pas de grondement (la nappe de la rivière s'entend déjà à moins de 30 m de l'eau).
- **Limites** : rien n'a été vu dans Unity (compilation contre les bouchons et tests seulement) : la chute d'eau, sa brume et le pont au-dessus de son lit creusé sont à juger en jeu. La chute gèle l'hiver (V3.15.7, ci-dessous) ; son grondement reprend la boucle de la rivière (pas de son propre). Sur le pont, le héros marche à la hauteur des berges, sur un tablier plat (pas de tablier bombé ou surélevé : `StyleWorld.Deck` ne connaît qu'un pont, droit sur x, celui du village) ; les planches du modèle sont inégales de quelques centimètres ; ses poteaux, élargis avec lui, sont plus épais que sur la fiche. Souches et troncs n'arrêtent pas la marche (le moteur ne les connaît pas). Un tronc peut croiser un arbre d'un bois (`bois…`, autre grille que les nappes) s'il en est à plus de 2 m de l'emprise. La pierre levée, fine, est élargie jusqu'à 1,8 fois pour tenir son emprise. Les deux pans de bout de la crête dépassent son emprise d'un coin de moins de 1,6 m.
- **Rochers du catalogue teintés et diagnostic du kit de la vallée** (V3.15.8 ; essai en jeu du 11 décembre 2026, build de main a045849 ; affichage seulement : aucune règle ni donnée ne change) : les rochers du catalogue (`StyleSlot.Rock`, `pf_boulder_*`) apparaissaient presque blancs, crème et lisses au soleil (bassin de la cascade, bord du lac, front de la Grande carrière, relais du pont ; défaut noté dans [ESSAI_COMPLET_2026-12-10.md](ESSAI_COMPLET_2026-12-10.md) et [ESSAI_JOUE_2026-12-01.md](ESSAI_JOUE_2026-12-01.md)).
  - **Teinte** : règle pure `RockLooks` (`EdS.Runtime`) : `Tint` = 0,60 / 0,57 / 0,52, produit avec la couleur de base de chaque matière. Départ : `RuinTint` des gravats (0,62 / 0,60 / 0,56, V2.96), un peu plus sombre (le crème est plus clair que la pierre des ruines) et plus chaude (bleu à 0,87 du rouge, contre 0,90). `Tinted(id)` : les rochers des gravats (`gravats/…`) gardent leur seule teinte `RuinTint`, jamais teints deux fois.
  - **Mécanisme** : `StyleLook.Retint`, comme `RuinLook` : une copie de matière par matière d'origine (partagée par tous les rochers de la vue, jamais une par instance), rendue avec la vue (`SpaceView` : `Own` ; `CellStreamView` : rendue dans `Destroy`). Posé sur les obstacles `bloc…` / `pierreseuil…`, la carrière (`QuarryFace` : rangées, second rang, blocs tombés) et les rochers des cases (`CellRock`).
  - **Diagnostic du kit de la vallée** : `ValleyReady` écrit, une seule fois par modèle, un `Debug.LogWarning` quand un modèle est introuvable dans `Resources/Vallee` (`Resources.Load` nul) ; chargé mais rejeté par `Dressed` (matières sans texture), c'est `Dressed` qui avertit déjà ; « une seule fois » vaut par zone chargée (`ForgetValley` vide les ensembles à chaque changement de zone) ; `ValleyFallback` écrit une ligne d'information, une seule fois par obstacle, quand une falaise (ou tout obstacle du kit) retombe sur l'ancien habit, côté zone (`ValleyObstacle`) comme côté cases (`CellStreamView`). Le Player.log dira donc pourquoi la cascade est pâle.
  - **Caches** : `ForgetZoneModels` appelle `ForgetValley()` (pièces prêtes, bornes, mise en place de l'aire, avertissements), comme `ForgetCoteaux()` ; `V263PcModesteTests` le vérifie.
  - **Limites** : rien n'a été vu dans Unity. Le rocher du filon de fer (`WorldMarkers.Ore`) n'est volontairement pas teinté, pour rester repérable. La teinte est choisie d'après la description de l'essai (crème presque blanc), pas d'après une mesure de pixels : à juger en jeu. On ne sait pas encore si la falaise pâle de la cascade vient d'un kit retiré (repli) ou de blocs `bloc_rocher_chute_*` qui le masquent : la prochaine session le dira par le Player.log (aucune ligne « Kit de la vallée » : le kit est posé, les blocs le masquent).
- **À vérifier en jeu par Damien** : après « Préparer l'essai de style », 1) au pied de la cascade (612 ; 1 052), la paroi domine le bassin, l'eau tombe de la falaise dans la rivière avec sa brume, et les falaises se suivent sans trou vers l'ouest ; 2) la cabane du pêcheur (gué sud) et celle du bûcheron (−520 ; 470) ont leur porte du côté du sentier ; 3) passages de la vallée ouverts, le pont suspendu enjambe la rivière, l'eau coule dessous et l'on marche sur ses planches sur toute la largeur du passage ; 4) la tanière (−1 180 ; 1 064) s'ouvre au sud, la meute devant la gueule ; 5) les neuf pierres entourent l'arbre millénaire ; 6) en forêt, aucune souche sur un sentier.


## Les cryptes de l'abbaye et de la chapelle (chantier V2.48.2, 22 novembre 2026)

- **Une crypte** est un dessous dessiné par `SpaceView.Cave` (pénombre, ni pluie ni neige, ni leur son) ; ses obstacles prennent une pièce du **kit de crypte** (`SpaceView.Crypt`, `CryptLooks.PieceFor`) : mur maçonné et pilier (**occulteurs**, modèle ou forme simple), gisant, sarcophage, ossuaire, grille, candélabre et bougies (**lumières chaudes**), autel funéraire, tombeau de l'abbé, coffre (celui du kit de mine). Chaque pièce garde la hauteur de sa fiche, quelle que soit son emprise (`MineLooks.Fit`).
- **Voûte** sur l'écart entre deux grilles (`CryptLooks.Arches`, occulteur) ; **escalier de crypte** sur chaque porte, avec le jour de la nef (qui suit le jour du dehors) sur celle qui remonte à l'abbaye.
- **Chapelle** : la dalle descellée (porte de genre trappe) est **au sol** : ni porte adossée ni ouverture de mur (`CryptLooks.OnFloor`, `InteriorRules`) ; une dalle de pierre un peu de travers (ou le modèle `dalle_crypte`). Sans étiquette ni repère tant qu'on ne l'a pas passée (V2.48.1).
- **Moines** : corps humain en robe du clergé et rendu d'écho revenu (V2.48.1 : `HumanLooks`, `EchoLooks`).
- **Modèles du kit** (kit **fait** : dépense Tripo de 390 crédits validée par Damien le 22 novembre 2026) : `Assets/EdS/Modeles/Resources/Crypte/<nom>.fbx` avec `<nom>_couleur.jpg` et `<nom>_normale.png` (`CryptLooks.Models` : `mur_crypte`, `voute_crypte`, `pilier_crypte`, `gisant_crypte`, `sarcophage_crypte`, `ossuaire_crypte`, `grille_crypte`, `candelabre_crypte`, `bougies_crypte`, `autel_crypte`, `tombeau_abbe`, `escalier_crypte`, `dalle_crypte`) ; générés par `Crypte/tripo_crypte.py`, finis dans Blender par `Crypte/finir_crypte.py` (atelier, hors dépôt : un seul maillage, pivot au sol, allégés à 50 %, plus grand côté horizontal sur X). Formes simples en repli si un modèle manque.
- **Murs et ossuaires en tuiles** (relecture indépendante de la PR #251) : un mur n'est jamais étiré sur une grande emprise (16 × 14 m) ; le modèle est répété en tuiles qui couvrent l'emprise (`CryptLooks.Tiles` : au plus 1,5 fois le modèle sur chaque axe, 24 tuiles au plus).
- **Escalier de remplacement** (relecture indépendante de la PR #251) : la volée longe le bord, à 0,8 m de la place d'arrivée (on n'apparaît pas dedans) et sans sortir de l'aire (`CryptLooks.StairSteps`) ; le modèle est posé sur la même emprise.
- **À essayer** : descendre par l'escalier du chœur de l'abbaye, passer la grille de l'ossuaire puis l'escalier du tombeau ; dans la chapelle du Bourg, chercher la dalle au fond à droite.

## Les égouts du Bourg (chantier V2.49.2, 23 novembre 2026)

- **Les égouts** sont deux dessous dessinés par `SpaceView.Cave` (pénombre, ni pluie ni neige, ni leur son) ; leurs obstacles prennent une pièce du **kit d'égout** (`SpaceView.Sewer`, `SewerLooks.PieceFor`) : mur de brique et pilier (**occulteurs**, modèle ou forme simple), canal et bassin (**eau sombre** au ras du sol, margelle), grille, tuyau, déversoir, caisses des contrebandiers, repaires (**lanterne** chaude du passeur, **lueur verdâtre** de l'eau croupie chez la bête). Chaque pièce garde la hauteur de sa fiche.
- **Jamais étirés** : le mur et le canal sont répétés en **tuiles** (`CryptLooks.Tiles`, au plus 1,5 fois le modèle sur chaque axe) ; les autres pièces sont mises à l'échelle de leur emprise sans qu'un axe dépasse 1,5 fois l'autre (`SewerLooks.Fit`, le modèle reste centré).
- **Passerelles** sur l'écart entre deux tronçons du canal (`SewerLooks.Bridges`) ; **voûtes** (occulteurs) sur l'écart entre deux grilles et sur chaque passerelle (`SewerLooks.Arches`).
- **Portes** : le **jour du Bourg** (qui suit le jour du dehors) sur la bouche du marché et le déversoir ; une **échelle** contre le mur le plus proche sur la bouche et sur l'échelle de la citerne (genre puits), à côté de la place d'arrivée (`SewerLooks.LadderAt`) ; rien au déversoir (on sort à pied).
- **Côté Bourg** : la **bouche d'égout** au sol de la place du marché et le **déversoir** au pied du talus, 3,8 m au sud du fossé sud, sur le sol affiché (`SewerLooks.SurfaceModel`, `SpaceView.SewerEntrances`) ; grille de fer et arche de pierre en repli.
- **Créatures** : contrebandiers et passeur en personnage « bandit », loups-échos et bête en modèle de loup au rendu d'écho de la nuit (V2.49.1).
- **Modèles du kit** (kit **fait** : dépense Tripo de 390 crédits validée par Damien le 23 novembre 2026) : `Assets/EdS/Modeles/Resources/Egouts/<nom>.fbx` avec `<nom>_couleur.jpg` et `<nom>_normale.png` (`SewerLooks.Models` : `mur_egout`, `voute_egout`, `canal_egout`, `passerelle_egout`, `grille_egout`, `echelle_egout`, `bouche_egout`, `tuyau_egout`, `deversoir_egout`, `caisses_egout`, `repaire_egout`, `pilier_egout`, `bassin_egout`) ; générés par `Egouts/tripo_egouts.py`, finis dans Blender par `Egouts/finir_egouts.py` (atelier, hors dépôt : un seul maillage, pivot au sol, allégés à 50 %, plus grand côté horizontal sur X ; la bouche, sortie debout, est couchée face ajourée en haut ; le déversoir est tourné pour que son ouverture soit l'avant du modèle). Formes simples en repli si un modèle manque (testé). `EdsStyle` prépare leurs matières dès que le dossier existe.
- **Bouche et déversoir côté Bourg** (demandes du 23 novembre 2026) : la bouche affleure 3 cm au-dessus des pavés posés sur le point le plus haut du sol sous elle, le reste enfoui (`SewerLooks.ManholeBase`) : jamais noyée, même en pente ; le déversoir (2 × 2,9 m, 1,5 m de haut, proportions du modèle) **regarde le Bourg** (`SewerLooks.OutfallYaw`, vers le centre de la palissade), jamais tourné d'un quart par la pose.
- **Rats et rats géants** (décision de Damien du 23 novembre 2026 ; modèle du 25 novembre 2026) : le **rat animé de Tripo** (`Resources/Rats/rat_egout.fbx`, rat géant rigué en quadrupède avec sa marche, préparé en « Legacy » par `EdsStyle`) habille les deux : 0,6 m pour le rat géant, 0,3 m et un peu plus gris pour le petit rat. Il n'a que sa marche : à l'arrêt, la marche **figée** (`Locomotion.StillWalkRate`), la morsure est un **élan** fait par le code, la mort le **couche sur le flanc**. Les rats ne grognent ni ne hurlent (`StyleRules.Voiced` ; aucun son de rat dans le projet). Sans le modèle, le **loup** à petite échelle reste en repli (testé).
- **À essayer** : descendre par la bouche d'égout du marché, passer le canal par une passerelle, monter à la salle des contrebandiers, descendre l'échelle de la citerne ; ressortir par le déversoir, au sud du fossé ; voir la bouche affleurer les pavés et le déversoir ouvert vers le Bourg ; croiser les rats (petits loups en attendant leur modèle).

## Les galeries sous les pierres du Seuil (chantier V2.50b, 26 novembre 2026)

- **Les galeries** sont deux dessous dessinés par `SpaceView.Cave` (pénombre, ni pluie ni neige, ni leur son) ; leurs obstacles prennent une pièce du **kit de galeries cristallines** (`SpaceView.Gallery`, `GalleryLooks.PieceFor`) : paroi de basalte veinée de cristal, pilier et **éclat géant** (**occulteurs**, modèle ou forme simple), amas de cristaux, gouffre (creux sombre sous le sol), autel des éclats et éboulis (bas). Les galeries passent avant les autres kits ; aucun autre dessous n'est pris pour une galerie (préfixes distincts : `amas_cristal_*`, et non `cristaux_*` de la grotte et de la mine).
- **Lueur violette** des cristaux du Seuil (`GalleryLooks.GlowOf`, `GlowColor`) : éclats géants, amas, autel, fond du gouffre et faille, par des lumières ponctuelles ; **aucun shader nouveau** (pas de risque de mot réservé HLSL).
- **Jamais étirés, jamais troués** : la paroi et le gouffre sont répétés en **tuiles** d'après les **bornes réelles** du modèle chargé (`SewerLooks.WallTiles`, `TileFit`) ; les autres pièces sans qu'un axe dépasse 1,5 fois l'autre (`SewerLooks.Fit`). Pose par `FitSewerModel` : l'échelle sur une pose alignée sur les axes du modèle, le lacet au-dessus (jamais d'échelle non uniforme au-dessus d'un enfant tourné) ; l'éclat géant de remplacement aussi (échelle sur l'enfant, lacet sur le parent).
- **Ponts de pierre** sur l'écart entre deux tronçons du gouffre (`GalleryLooks.Bridges`), débordant d'un demi-mètre sur chaque rive (`BridgeSpan`), avec une voûte de roche (occulteur) au-dessus. Le modèle fini est une passerelle étroite (4 × 0,89 m) : il est posé en **dalles côte à côte** sur toute la largeur (`GalleryLooks.BridgeSlabs`, bornes réelles, sans trou). Le **gouffre** (un creux profond ouvert vers le haut) est **enfoncé dans le sol**, ses lèvres à 15 cm au-dessus (`GalleryLooks.ChasmPose`). Relecture indépendante des PR #256 et #258 : le **sol de la grotte est découpé autour du gouffre** (`GalleryLooks.FloorPieces`, `ChasmHoles`), sinon le sol plein le recouvrait ; sous le sol, un fond sombre et quatre parois de roche (`ChasmPit`) : on voit un vrai creux, et les ponts le franchissent.
- **Portes** : le **jour des pierres levées** (qui suit le jour du dehors) sur la porte du dehors ; la **faille** contre la paroi la plus proche sur les portes de genre faille, à côté de la place d'arrivée (`GalleryLooks.RiftAt`).
- **Côté surface** : l'**entrée des galeries** entre les pierres levées, marches tournées vers le centre du cercle (`GalleryLooks.SurfaceModel`, `EntranceYaw`, `SpaceView.GalleryEntrance`) ; dalle sombre en repli.
- **Créatures** : loups-échos et veilleur en modèle de loup au **rendu de faille** violet, ours cristallisés et ours des éclats en ours (V2.50a). **Créatures de cristal** (décision de Damien du 26 novembre 2026) : l'araignée et le golem prennent leur modèle animé dans `Resources/Galeries/Creatures/<araignee_cristal|golem_cristal>` (`GalleryLooks.CreatureModel` ; kit Tripo **fait** : validé par Damien et généré le 26 novembre 2026, 155 crédits réels ; fini par `Galeries/Creatures/finir_creatures.py`, tourné face à l'avant, allégé de moitié, pivot au sol ; l'araignée avec sa marche, le **golem statique** car sa marche bipède a échoué chez Tripo, remboursée, sans nouvel essai). **Le veilleur des éclats** (ses trois formes) prend le **veilleur en cristal** avec sa marche (`veilleur_cristal`, 1,4 m), en gardant son rendu d'écho de faille ; sans lui, le loup-écho ; sans lui, le loup (0,6 m) et l'ours (2,4 m), **teintés de cristal** (`GalleryLooks.CrystalTint`), sans voix.
- **Modèles du kit** (**kit fait** : 11 modèles lancés par Damien le 26 novembre 2026, 220 crédits réels ; finis dans Blender par `Galeries/finir_galeries.py` : un maillage, allégé de moitié, pivot au sol, textures de 1024 px) : `Assets/EdS/Modeles/Resources/Galeries/<nom>.fbx` avec `<nom>_couleur.jpg` et `<nom>_normale.png` (`GalleryLooks.Models` : `paroi_cristal`, `eclat_geant`, `amas_cristal`, `pilier_cristal`, `gouffre_cristal`, `pont_pierre`, `autel_eclats`, `eboulis_cristal`, `faille_eclats`, `entree_galeries`, `voute_cristal`), matières préparées par `EdsStyle` (`GalleryPieces`) ; formes simples en repli tant qu'ils manquent.
- **À essayer** : descendre entre les pierres levées, passer le gouffre par un pont de pierre, battre l'ours des éclats sur la rive nord, prendre la faille, voir la salle des éclats géants et son autel luire ; ressortir par la faille puis la porte du cercle.

## Les grottes noyées du lac (chantier V2.50.1b, 26 novembre 2026)

- **Les grottes noyées** sont deux dessous dessinés par `SpaceView.Cave` (pénombre, ni pluie ni neige, ni leur son). Leurs obstacles prennent une pièce du **kit de grotte noyée** (`SpaceView.Drowned`, `DrownedLooks.PieceFor`) :
  - paroi de calcaire, pilier de voûte basse (la voûte l'enjambe), rocher et épave : **occulteurs** ;
  - bassin : l'eau du jeu (`StyleWorld.Water`, « EdS/Eau » ou l'eau des samples, **aucun shader nouveau**) au ras du sol ;
  - algues et coffre englouti.
- **Jamais étirées** : les parois sont répétées en **tuiles** d'après les bornes réelles du modèle (`SewerLooks.WallTiles`). Les autres pièces sont posées par `FitSewerModel` (échelle avant le lacet, sans cisaillement).
- **Passages noyés** : devant chaque porte d'eau (chenal, siphon), une eau de 4 × 3 m tournée vers la paroi, à 0,8 m de la place de la porte (`DrownedLooks.PoolAt`), avec sa lueur verte et bleue et le modèle du passage. L'eau du **chenal** se montre à **marée haute seulement** (`SpaceView.Tide`, appelé à chaque image depuis `WorldSession.Tide`) ; celle du **siphon**, toujours.
- **Marée à l'écran** : quand rien d'autre n'est à faire, l'indication du bas montre la marée (« Marée haute : elle descend dans 2 h 15 », `AdventureSession.TideHint`). Devant une porte d'eau, l'indication dit s'il faut plonger, attendre la marée basse ou trouver plus de souffle.
- **Côté marais** : l'entrée dans les roselières, sur la porte `porte_grottes_noyees`, posée sur le sol affiché (`DrownedLooks.SurfaceModel`, `SpaceView.DrownedEntrances`). En repli : une bouche de roche entre deux touffes de roseaux.
- **Modèles du kit** (**faits** : 12 modèles Tripo, 240 crédits réels validés par Damien le 26 novembre 2026, finis dans Blender par `finir_noyees.py` : un seul maillage, échelle de la fiche, pivot au sol, allégés à 50 %, textures de 1 024 px) : `Assets/EdS/Modeles/Resources/Noyees/<nom>.fbx` avec `<nom>_couleur.jpg` et `<nom>_normale.png` (`DrownedLooks.Models`). Les matières sont préparées par `EdsStyle.DrownedPieces`. Si un modèle manque, une forme simple le remplace.
- **Décor** : des **stalactites** pendent au plafond (5 m) au-dessus de chaque rocher et de chaque pilier de voûte (`DrownedLooks.Stalactites`, bas à 2,5 m) ; le **repaire des pilleurs** (obstacle `repaire_noyee_pilleurs`, au nord des bassins, avec sa lanterne) et l'**ancre** (obstacle `ancre_noyee_epave`, à côté du coffre de la cale) sont des obstacles, posés comme les autres pièces.
- **À essayer** :
  1. entrer par les roselières (au nord du lac, à l'est des pontons, après le pont de la rivière des champs) ;
  2. passer le chenal à pied à marée basse, puis en plongée à marée haute ;
  3. vaincre le capitaine, puis prendre le siphon avec la coquille de souffle.
## Le lac des Aubes, ses pontons et le feu de camp (V3.15.2, 11 décembre 2026)

Essai complet du 10 décembre 2026, défauts 7 (« le feu de camp de Gaspard est un disque orange plat ») et 9 (« Pontons du lac : aucun ponton ni barque »). **Affichage seulement** : aucun obstacle, aucune donnée de zone, aucune règle du moteur ne change ; rien dans l'Envers ni dans les dessous.

- **Kit du lac** : 9 modèles Tripo finis dans Blender (`scripts/atelier/lac/`, fiches `modeles.json`, mesures `mesures.json`), dans `Assets/EdS/Modeles/Resources/Lac/<nom>.fbx` avec `<nom>_couleur.jpg` et `<nom>_normale.png` (`LakeLooks.Models`). Les matières sont préparées par `EdsStyle.LakePieces` (menu « Préparer l'essai de style », à relancer après la mise à jour).

  | Modèle | Taille (m) | Triangles | Rôle |
  | --- | --- | --- | --- |
  | `ponton_lac` | 4,0 × 1,93 × 1,6 | 7 973 | tronçon droit de ponton (tablier à 1,38 m du pied des pieux) |
  | `ponton_bout_lac` | 3,2 × 2,95 × 3,42 | 8 960 | plate-forme du bout : quatre pieux d'amarrage, lanterne, tonneaux |
  | `barque_lac` | 3,8 × 2,13 × 1,05 | 6 982 | barque amarrée, rames à bord |
  | `barque_au_sec_lac` | 3,8 × 1,82 × 1,38 | 5 969 | barque tirée au sec, sur ses cales |
  | `cabane_pilotis_lac` | 4,71 × 6,0 × 6,29 | 11 917 | cabane de pêcheur sur pilotis, porche et échelle au pignon |
  | `roseliere_lac` | 3,5 × 3,03 × 2,59 | 7 966 | touffe de roseaux et de massettes |
  | `ruine_ile_lac` | 6,0 × 5,7 × 3,87 | 9 966 | ruine de l'île des saules dormants |
  | `feu_de_camp_lac` | 1,9 × 1,87 × 1,43 | 6 973 | feu de camp : cercle de pierres, bûches, braises, marmite au trépied |
  | `sechoir_filets_lac` | 3,0 × 1,16 × 2,62 | 6 962 | séchoir à filets (filet retouché en maille de chanvre) |

- **Obstacles du marais** (`SpaceView.Lac.cs`, `LakeLooks.PieceFor`) :
  - `maison_pilotis_marais_1..3` : la **cabane sur pilotis**, le porche tourné vers le bord de l'eau le plus proche (`LakeLooks.CabinYaw` ; le sud s'il n'y a pas d'eau). Elle tient dans son emprise de 6 × 5 m, élargie d'un cinquième au plus (`LakeLooks.Fit`). Occulteur, et boîte de caméra comme une maison ;
  - `haie_roseliere_marais_1..5` : quatre **touffes de roseaux** de 3,5 m le long des 14 m, chacune tournée et grandie d'après son identifiant (`LakeLooks.ReedTufts`), posée sur son sol ;
  - `eboulement_ruine_ile_marais` : la **ruine de l'île**, ajustée à ses 6 × 5 m. Occulteur.
  - **Repli** : sans son modèle (ou modèle sans matière), l'obstacle garde l'habit d'avant (maison du catalogue, muret de pierres sèches, rochers de l'éboulement).
- **Pontons** (`LakeLooks.Layout`, posés par `SpaceView.LakeDecor`) : il n'y a pas d'obstacle de ponton. Chaque ponton part du **point de la rive le plus proche** du lieu qu'il sert, perpendiculaire à la rive, vers le large. Aucun hasard : la liste est la même à chaque chargement.

  | Ponton | Lieu servi | Pièces |
  | --- | --- | --- |
  | `ponton_du_chemin` | bout du chemin des pontons (3,55 ; −873,3 : le chemin, prolongé de 14 m, mène au pied du ponton ; relecture de la PR #352), lieu « Pontons du lac » | 5 tronçons, plate-forme, branche en L de 2 tronçons, 2 barques, 1 barque au sec, 1 séchoir, 4 touffes de roseaux |
  | `ponton_cabane_1` | cabane 1 (−90 ; −884) | 2 tronçons, 1 barque, 2 touffes |
  | `ponton_cabane_2` | cabane 2 (40 ; −856) | 3 tronçons, plate-forme, 1 barque, 1 barque au sec, 1 séchoir, 2 touffes |
  | `ponton_cabane_3` | cabane 3 (300 ; −840) | 2 tronçons, 1 barque, 1 barque au sec, 2 touffes |
  | `ponton_de_peche` | poste de pêche « ponton de l'ouest » du petit lac du village (−9 ; −54) | 2 tronçons, 1 barque, 2 touffes |

  - **Hauteurs** : le dessus du tablier est à 15 cm au-dessus de la rive, soit 45 cm au-dessus de l'eau (`StyleRules.WaterLevel`) ; les pieux descendent dans le lit. Le premier tronçon commence 0,6 m en retrait de la rive.
  - **Barques** : à 2,3 m de l'axe du ponton, parallèles à lui à 7° près, à leur ligne d'eau. Elles **se balancent** (`BoatBob`, `LakeLooks.Bob` : 2,5 cm, 2° de roulis, chacune à son rythme).
  - **Sur la rive** : barque au sec et séchoir à 2,2 m au moins de tout obstacle, de l'eau et du bord des chemins (`LakeLooks.Clear`) ; une pièce qui ne tient pas n'est pas posée.
  - **Hiver** : aucun ponton ne touche la bande de glace praticable (`riviere_glace_du_lac_marais`) : le chemin d'hiver vers l'île reste libre. Un ponton trop long pour son eau est raccourci.
  - On ne marche pas sur les pontons : le lac reste un obstacle (décision de gameplay inchangée). Voir les limites ci-dessous.
- **Feu de camp de Gaspard** (`WorldMarkers.Campfire.cs`, atelier `feu_de_camp`) : le modèle `feu_de_camp_lac` remplace le cylindre « braises » (qui reste en repli, sans le modèle). Par le code :
  - **flammes** en particules du jeu (« EdS/Particule », additif, sans éclairage ni ombre), des bûches jusque sous la marmite (0,62 m) ;
  - **braises** : trois lueurs lentes à plat sur les cendres ; **étincelles** sur ordinateur seulement ; **vapeur** légère au-dessus de la marmite (`Effects.Smoke`) ;
  - **lueur chaude** : une lumière ponctuelle sans ombre (portée 7 m), qui vacille (`LakeLooks.CampfireFlicker`) ;
  - **budget** (`LakeLooks.CampfireBudget`, d'après `DeviceQuality`) : téléphone 10 flammes, pas d'étincelles ; bon PC 28 flammes et 12 étincelles ; PC modeste (facteur 0,6) 17 et 7.
- **Limites** :
  - rien n'a été vu dans Unity depuis la session : les scripts sont compilés contre les stubs (`EdS.Unity.CompileCheck`) et les règles testées (`V3152LacTests`), mais les hauteurs (tablier, ligne d'eau des barques), le sens du porche et la force des flammes sont à juger à l'écran ;
  - on ne peut pas monter sur un ponton (le lac est un obstacle) ; le rendre praticable serait un changement de données et de gameplay, à décider par Damien ;
  - la cabane a un toit de bardeaux (un premier essai au toit de chaume sortait déchiqueté et a été refait) ; la barque « retournée » demandée est sortie à l'endroit sur ses cales : gardée comme barque au sec ;
  - pas de lanterne de nuit propre aux cabanes ni de son de feu ; la neige de l'hiver ne couvre pas ces modèles.
- **À essayer** : relancer « Préparer l'essai de style » ; aller au point sûr « Pontons du lac » (grand ponton, barques qui bougent, séchoir) ; longer la rive vers l'est jusqu'aux cabanes 2 et 3 ; regarder le poste de pêche du petit lac au sud du village ; aller voir Gaspard à son feu, de jour puis de nuit.

## Les coteaux, les hautes collines et l'autel de l'Aube (V3.15.5, 11 décembre 2026)

Décision de Damien du 10 décembre 2026 : « modèles Tripo… des coteaux, des collines… et de l'autel de l'Aube », « je veux vraiment que tout soit au Max ». **Affichage seulement** : aucun obstacle, aucune donnée de zone, aucune règle du moteur ne change ; à part l'autel, rien dans l'Envers ni dans les dessous.

- **Kit** : 12 modèles Tripo finis dans Blender (`scripts/atelier/coteaux/`, fiches `modeles.json`, mesures `mesures.json`, dépenses `depenses.json`), dans `Assets/EdS/Modeles/Resources/Coteaux/<nom>.fbx` avec `<nom>_couleur.jpg` et `<nom>_normale.png` (`CoteauxLooks.Models`). Les matières sont préparées par `EdsStyle.CoteauxPieces` (menu « Préparer l'essai de style », **à relancer après la mise à jour**) ; celles des modèles répétés (pan d'enclos, cairn, cuve, charrette, mouton, chèvre) sont instanciées, comme les pièces du Bourg (`CoteauxLooks.Instanced`).

  | Modèle | Taille (m) | Triangles | Rôle |
  | --- | --- | --- | --- |
  | `chateau_viticole_coteaux` | 24,0 × 12,65 × 15,0 | 14 000 | logis du château (`maison_chateau_vignes`) |
  | `tour_chateau_coteaux` | 4,24 × 4,23 × 16,0 | 6 999 | les deux tours (`tour_chateau_vignes_…`) |
  | `pressoir_coteaux` | 10,0 × 7,71 × 6,17 | 11 999 | pressoir (`grange_pressoir_vignes`) |
  | `chai_coteaux` | 12,01 × 5,16 × 3,61 | 11 997 | chai (`grange_chai_vignes`) |
  | `cuve_coteaux` | 2,0 × 1,52 × 2,07 | 2 999 | cuves de vendange (décor) |
  | `charrette_vendange_coteaux` | 3,79 × 2,29 × 2,47 | 5 000 | charrettes de vendange (décor) |
  | `bergerie_collines` | 9,99 × 8,37 × 5,86 | 11 999 | bergerie (`grange_bergerie_bergers`) |
  | `enclos_pierre_collines` | 4,0 × 1,22 × 1,38 | 3 000 | pans de l'enclos (`mur_enclos_bergers_…`) |
  | `cairn_collines` | 1,58 × 1,41 × 2,8 | 2 999 | cairns de la crête (`bloc_cairn_bergers_…`) |
  | `mouton_collines` | 1,25 × 0,44 × 0,96 | 2 500 | moutons (décor) |
  | `chevre_collines` | 1,2 × 0,43 × 1,06 | 2 500 | chèvres (décor) |
  | `autel_aube` | 2,0 × 1,68 × 1,65 | 6 000 | autel de l'Aube (`envers_autel_de_l_aube`, dans l'Envers) |

- **Règles pures** (`src/EdS.Runtime/CoteauxLooks.cs`, testées par `V3155CoteauxCollinesTests`) : la pièce de chaque obstacle vient de son identifiant et de l'étiquette de son lieu (`PieceFor` : « …_vignes », « …_bergers ») ; `Layout` donne toutes les pièces de l'aire entière, toujours les mêmes (60 sur un PC fort) :
  - **château** : le logis tient dans son emprise, sa porte vers l'allée du château (au nord) ; une **tour** ronde à chaque bout, tournée vers le dehors, plus haute que lui (19 m contre 14) ;
  - **pressoir** et **chai** : à égale distance de l'allée par leurs deux grands côtés, ils regardent la cour, vers le château (`Facing`) ; deux cuves et une charrette dans la cour du pressoir, une cuve et une charrette dans celle du chai, une charrette au bout de chaque bloc de rangs de vigne, du côté du château ;
  - **bergerie** : le modèle reçu a sa porte en pignon et il est presque aussi large que long ; son faîte suit l'emprise, son pignon à la porte regarde l'enclos, son toit déborde l'emprise de 12 % en travers et il est allongé d'une fois et demie au plus (`Sheepfold`) ;
  - **enclos** : chaque mur est une suite de pans de 4 m, sans trou ni débord, chacun pénétrant un peu ses voisins (`WallModules`, 26 pans ; 18 sur un téléphone, où le pas est allongé de 40 %) ;
  - **cairns** : un par emprise, élargi plus que grandi (la flèche reçue est étroite), hauteur et lacet tirés de l'identifiant ;
  - **moutons et chèvres** : ce ne sont pas des créatures du jeu (ni combat, ni collision, ni animation) : un troupeau dans l'enclos, une bête au plus par maille de 6,5 m, une sur quatre est une chèvre (12 bêtes sur un PC fort, les trois quarts sur un PC modeste, la moitié sur un téléphone : `FlockShare`), et quatre bêtes le long de la bergerie ; les murs d'enclos sont groupés par leur étiquette seule : deux enclos de même étiquette seraient pris pour un seul (les données n'en ont qu'un, le test les compte) ;
  - **décor sans collision** (cuves, charrettes, bêtes) : à 2,5 m au moins, bord à bord, des portes, places de PNJ, points sûrs, ateliers, nœuds de récolte, secrets (`KeepClear`) et du bord des chemins, hors de tout obstacle (par son polygone) et de tout champ cultivé (`AdventureMap.AreaFields`) ; une place prise est essayée plus loin, puis abandonnée ;
  - **autel de l'Aube** (`AltarFor`) : sans étirement, dans son emprise, son soleil levant tourné vers la place dégagée la plus proche (la carte ne dit pas lesquelles sont des points sûrs) : dans les données, c'est son point sûr, 7 m au nord, la suivante étant à plus de trois fois cette distance (vérifié par le test).
- **Pose** (`SpaceView.Coteaux.cs`) : `CoteauxPose` met chaque copie à la taille de sa pièce d'après les bornes du modèle, **mesurées une seule fois par modèle**, puis la pose par le calcul sur son sol (le plus bas sous elle), enfoncée de quelques centimètres ; la mise en place est gardée **par carte** (la zone courante et la zone préchargée ne se la disputent pas) et une aire sans pièce du kit n'en calcule aucune ; les pièces de plus de 3 m sont des occulteurs, les petites ne font pas d'ombre sur une machine modeste. La session ne reçoit que les obstacles qui touchent sa fenêtre sans marge : la zone pose les pièces dont le centre est sous sa fenêtre peinte (`Covered`), avec leur obstacle (`CoteauxObstacle`) ou d'après l'aire entière (`CoteauxDecor`, `CoteauxLooks.Beyond`), et les cases posent les autres (`CellStreamView`, `CoteauxLooks.ForCell`) : ni double, ni manque (test de partition sur les vraies données, quinze fenêtres).
- **Autel de l'Aube** : la seule pièce posée dans l'Envers (`SpaceView.Envers.cs`, avant l'ancien modèle `Envers/autel_de_l_aube`) ; il garde sa lueur chaude et sa clarté.
- **Repli** : si le modèle d'une pièce manque (ou n'a pas encore ses matières), ce qui la porte garde l'habit d'avant (maison, tour et grange du catalogue, muret de pierres sèches, rocher ; ancien modèle de l'Envers puis bloc clair pour l'autel) et son décor sans obstacle n'est pas posé. Au changement de zone, ce qui dépend des modèles est oublié avec eux (`ForgetZoneModels`).
- **Rendus de contrôle** (Blender, `apercu_coteaux.py`, d'après `poses.json` que le test compare aux règles ; sol plat, sans les matières ni la lumière du jeu) : [planche](cartes/kit_coteaux_modeles.jpg), [château](cartes/kit_coteaux_chateau.jpg), [domaine](cartes/kit_coteaux_domaine.jpg), [pressoir](cartes/kit_coteaux_pressoir.jpg), [chai](cartes/kit_coteaux_chai.jpg), [vignes](cartes/kit_coteaux_vignes.jpg), [enclos](cartes/kit_coteaux_enclos.jpg), [bergerie](cartes/kit_coteaux_bergerie.jpg), [cairn](cartes/kit_coteaux_cairn.jpg), [autel de l'Aube](cartes/kit_coteaux_autel_de_l_aube.jpg).
- **Limites** : pas encore vu dans Unity (ni les matières, ni la pose sur le relief, ni le coût en images par seconde) ; les bêtes sont immobiles et l'on passe au travers ; la bergerie est allongée d'une fois et demie, le chai est plus étroit que son emprise (on bute à environ 0,8 m de ses murs), la tour est élargie plus que grandie ; le pressoir reçu est fermé sur trois côtés et demi (la presse se voit par une seule travée) ; la maison du berger, la tour de signal, les haies et les rangs de vigne gardent leur habit ; le reflet de ces lieux dans l'Envers garde ses propres pièces.

## Villageois vivants (chantier V2.58, 27 novembre 2026)

Règles et journées : [MONDE.md](MONDE.md#villageois-vivants-chantier-v258-27-novembre-2026). Dans le jeu (`SpaceView.Residents.cs`) : dans les Vallons, les habitants **les plus proches de la caméra** reçoivent un corps (personnage du catalogue de leur métier : paysan, boulanger, forgeron, marchand ; enfants à 72 %), 10 au plus en qualité Basse (le PC de Damien), 18 en Moyenne, 28 en Haute ; ils suivent leur journée sur les routes, rentrent chez eux (ils disparaissent à leur porte), s'abritent sous l'averse, vont sur la place les jours de fête. Ils regardent le joueur qui passe, le saluent (la phrase s'affiche au-dessus d'eux, comme les noms des PNJ) et bavardent entre eux.

- **À vérifier** : entrer dans le Bourg vers 8 h (marchands à l'étal, enfants sur la place), vers 12 h 30 (presque personne : ils mangent), vers 20 h (terrasse de l'auberge), la nuit (rues vides), sous une averse (sous les auvents), un jour de fête (la place pleine) ; passer près d'un habitant arrêté (il se tourne et salue) ; changer la qualité (le nombre d'habitants suit, après relance).
- **Modèles du kit des villageois** (Tripo, **faits** le 19 décembre 2026, V3.24 : voir la section suivante) : chaque habitant prend le modèle de son identifiant (`habitantpaysan`, `habitantpaysanne`, `habitantvieilhomme`, `habitantvieillefemme`, `habitantgarcon`, `habitantfillette`, `habitantboulanger`, `habitantforgeron`, `habitantmarchande`, `habitantfermier`) ; sans lui, le repli est le personnage existant du métier, comme avant.

### Kit des villageois (V3.24, 19 décembre 2026)

Décision de Damien du 19 décembre 2026 (20 h 33) : le kit Tripo des villageois, **560 crédits au plus**. Dix modèles d'habitants des Vallons, générés par Tripo d'après des descriptions (style du jeu : réalisme stylisé, couleurs naturelles sourdes, mains vides, robes et tabliers coupés au genou), avec le **squelette bipède de Tripo aux noms d'os de Mixamo**, finis dans Blender (`scripts/atelier/villageois/`). **Rien n'est vu dans Unity depuis le cloud** : les modèles sont contrôlés sur des rendus Blender, le code est compilé (`EdS.Unity.CompileCheck`) et testé hors Unity (`V324VillageoisTripoTests`).

- **Après la mise à jour** : relancer **Éclats du Seuil → Préparer l'essai de style** (ou construire le jeu : la construction prépare ce qui manque ; pour cette famille, un modèle sans avatar Humanoid valide ou sans texture compte comme non prêt, `VillagerReady`, revue Codex de la PR #406). `EdsStyle.VillagerPieces` importe chaque FBX de `Resources/Villageois` en **Humanoid** (avatar fait d'après le modèle, aucune animation importée) et fait sa matière de ses deux textures. Sans cela, les habitants gardent le personnage de leur métier.
- **Animations** : celles des corps humains du catalogue (`HumanCatalog.Clips` : attente, marche, parler, oui et non, saluer, danser, boire, gestes des métiers), jouées par le même graphe Humanoid (`HumanMotion`, pieds posés sur le relief sauf en qualité modeste) : aucune animation de Tripo n'est livrée. Sans ces animations (corps humains absents d'`Assets/Style`), le modèle du kit n'est pas posé.
- **Branchement** (`SpaceView.DressResident`) : le modèle du kit d'abord (`StyleLook.DressVillager`, `VillagerKitLook.Prefab`), à la taille de sa fiche (`VillagerKit.FitHeight` : l'échelle de l'enfant, 0,72, et de l'ancien, 0,96, est compensée, le modèle étant déjà à sa taille ; le petit écart de ±5 % de chacun reste) ; sinon un personnage du catalogue à son nom, sinon le personnage de son métier, comme avant. Un modèle absent, sans matière ou dont Unity n'a pas fait un avatar Humanoid n'est jamais posé (un avertissement le dit une fois dans la Console).
- **Pose de repos** : le squelette reçu a les bras tendus 5 à 56° hors de l'horizontale et les genoux pliés jusqu'à 34° (le fermier) ; l'atelier remet une **pose en T exacte** (bras à l'horizontale, droit sur le côté, genoux tendus), car Unity fait l'avatar d'après la pose de repos. Avant vers +Z, pieds au sol, pivot au centre de l'emprise.
- **Squelette** : 23 os aux noms de Mixamo (`mixamorig:Hips`… mains sans doigts), version « v1.0-20240301 » de Tripo. La v3.0 demandée n'est pas joignable d'ici (l'API v2 refuse ce numéro ; l'API v3, `openapi.tripo3d.ai`, est fermée au réseau des sessions de Claude) ; le préréglage bipède de la v2.5, qui a échoué pour le golem et le spectre, n'est pas employé. Contrôle : marche de Tripo sur V01 (10 crédits) et poses posées dans Blender sur chaque modèle (attente, pas, salut, assis).
- **Planches de contrôle** (Blender, pas Unity) : [le kit](cartes/villageois_kit.jpg) (au repos, puis dans l'attente), et une par modèle (`docs/cartes/villageois_<nom>.jpg` : face, profil, trois quarts, attente, pas, salut, assis ; la marche de Tripo pour le paysan).

| Modèle | Fichier | Habitants | Taille finie (envergure en T × profondeur × hauteur) | Triangles | Reprise : bras / genoux | Crédits |
|---|---|---|---|---|---|---|
| V01 Paysan | `villageois_paysan` | journaliers (hommes) | 1,8 × 0,43 × 1,78 m | 11969 | 15,9° / 10,2° | 55 |
| V02 Paysanne | `villageois_paysanne` | journalières, fermières, lavandières | 1,62 × 0,35 × 1,66 m | 11977 | 17,6° / 7,9° | 45 |
| V03 Vieil homme | `villageois_vieil_homme` | anciens | 1,7 × 0,42 × 1,7 m | 11984 | 22,2° / 4,7° | 45 |
| V04 Vieille femme | `villageois_vieille_femme` | anciennes | 1,63 × 0,4 × 1,58 m | 11922 | 15,5° / 6,4° | 45 |
| V05 Garçon | `villageois_garcon` | garçons | 1,27 × 0,26 × 1,3 m | 9942 | 5,0° / 4,5° | 45 |
| V06 Fillette | `villageois_fillette` | filles | 1,14 × 0,3 × 1,24 m | 9959 | 18,5° / 2,5° | 45 |
| V07 Boulanger | `villageois_boulanger` | boulangers | 1,91 × 0,43 × 1,76 m | 11997 | 55,7° / 10,3° | 45 |
| V08 Forgeron | `villageois_forgeron` | forgerons | 2,33 × 0,56 × 1,84 m | 11983 | 31,6° / 3,9° | 45 |
| V09 Marchande | `villageois_marchande` | marchands et marchandes | 1,62 × 0,44 × 1,68 m | 11918 | 11,3° / 9,2° | 45 |
| V10 Fermier | `villageois_fermier` | fermiers | 1,83 × 0,42 × 1,8 m | 11998 | 16,5° / 34,3° | 45 |

- **Poids** : 10 FBX d'environ 1 Mo, textures de 1 024 px (couleur JPEG, relief PNG) : 20 Mo de plus dans le dépôt, versionnés comme les kits précédents (sans LFS). Au plus 12 000 triangles par modèle, un seul maillage et une seule matière (un corps humain habillé en a 5 à 12).
- **Crédits Tripo** (`scripts/atelier/villageois/depenses.json`, relevés par tâche) : **460 crédits sur le plafond de 560** (10 modèles à 20, 10 squelettes à 25, une marche d'essai à 10 ; aucune reprise) ; solde du compte avant 970, **après 510**.
- **À vérifier dans Unity** : la Console après « Préparer l'essai de style » (« Villageois : 10 modèles du kit (avatar Humanoid…) ») ; entrer dans le Bourg vers 8 h : les habitants portent les nouveaux modèles, marchent sans glisser, saluent, bavardent ; un enfant fait environ 1,25 à 1,3 m ; la nuit, sous l'averse, un jour de fête comme avant.
- **Limites** : rien n'est vu dans Unity (avatar Humanoid, orientation, matières et coût en images par seconde à confirmer) ; les mains n'ont pas de doigts animés ; les robes se déforment avec les jambes en marchant et assis ; le forgeron est très large d'épaules (2,33 m d'envergure en T) ; les habitants du kit ne portent pas l'accessoire des fêtes d'Orsédia ni les tenues de saison (capes, capuches) des corps humains ; un seul modèle par métier et par sexe (tous les boulangers se ressemblent, toutes les marchandes aussi, le marchand homme compris) ; les villageois du décor de la région et les PNJ gardent leurs corps humains.

## 8. En cas de problème

- **Je ne sais pas si tout est prêt** : menu **Éclats du Seuil → Vérifier l'essai** (sous-lot V2.9.3) ; envoyer à Claude le fichier `unity/Assets/EdS/VERIFICATION_ESSAI.md` s'il reste du rouge ou de l'orange.
- **Objets roses** : le rendu URP n'est pas configuré. Menu **Éclats du Seuil → Configurer le rendu URP**, puis relancer Play.
- **Jeu construit et mises à jour** (correctif du 28 décembre 2026) : un jeu construit prend toujours les données emportées dans `StreamingAssets/eds` quand elles sont complètes (copiées à chaque construction) ; le dépôt ne sert que dans l'éditeur, ou si elles manquent. Un *Pull* ne change donc plus un jeu déjà construit : le reconstruire pour en profiter.
- **Écran « L'aventure ne peut pas s'ouvrir »** : données ou sauvegarde refusées. La sauvegarde n'est ni écrite ni déplacée ; « Réessayer » relit les données (sur Android, une copie incomplète est refaite), « Quitter » ferme le jeu. Quand la sauvegarde est en cause, « Nouvelle partie » est proposée, avec la confirmation de l'écran titre. Clavier : flèches, Entrée, Échap. Le détail est dans le journal du jeu (`Player.log`, ou la Console de l'éditeur) : l'envoyer à Claude. Une sauvegarde illisible (copie de secours comprise) arrête aussi sur cet écran, au lieu de commencer une nouvelle partie par-dessus.
- **Fichiers de sauvegarde** (`sauvegardes/` dans le dossier du jeu) : `vallons.json`, sa copie de secours `.bak`. Une partie venue d'une version plus récente du jeu n'est jamais remplacée par une copie plus ancienne. Un fichier principal abîmé est gardé en `.abimee` avant que la copie de secours soit reprise. « Nouvelle partie » range l'ancienne en `.ancienne` (puis `.ancienne.2`…, jamais écrasée).
- **Cadre rouge « Impossible de charger le jeu »** : le dossier `unity` a été déplacé hors du dépôt. Il doit rester à côté de `data/` et `scenarios/`.
- **Erreurs rouges dans la Console** : faire une capture de la Console et l'envoyer à Claude.
- **Fichiers modifiés dans GitHub Desktop** après une ouverture (`ProjectVersion.txt` notamment) : c'est Unity qui les réécrit ; ne rien valider (*Commit*). Si un *Pull* refuse à cause d'eux : clic droit sur le fichier → *Discard changes*, puis *Pull*.
- Pour remettre le projet à zéro : fermer Unity et supprimer le dossier `unity/Library` (il est recréé à l'ouverture).
- **Réseau : « connexion impossible »** : vérifier l'adresse, que l'autre PC héberge bien (salle d'attente affichée) et que le pare-feu Windows autorise Unity (ou le jeu construit) sur les réseaux privés, port 7777.
- **Réseau : « désynchronisation persistante »** : ne devrait jamais arriver ; faire une capture et l'envoyer à Claude (c'est exactement ce que le lot 10 doit détecter).
- **Réseau : « protocole 1 non pris en charge »** (ou 2, ou 3) : les deux PC n'ont pas la même version du projet ; faire un *Pull* sur les deux (sous-lot 11.7 : protocole 2 ; sous-lot 11.9 : protocole 3 ; sous-lot V1.8 : protocole 4).
- **Téléphone non proposé dans *Run Device*** : câble de données (pas seulement de charge), débogage USB activé, autorisation acceptée sur le téléphone ; débrancher, rebrancher, *Refresh*.
- **Téléphone : écran bloqué sur « Préparation des données du jeu… » avec un sol rose** (premier essai du 22 octobre 2026) : le jeu construit n'emportait pas son shader de couleur. Corrigé : chaque construction emporte un matériau modèle (`EdsBuildShaders`) ; faire un *Pull*, puis **Build And Run** à nouveau. Si un cadre rouge « Démarrage du jeu impossible » s'affiche, envoyer une photo à Claude.
- **Essai 6 : textes de l'interface un peu flous ou sans ombre** : les ressources de TextMeshPro ne sont pas encore importées (message « ressources de TextMeshPro absentes » dans la Console). Menu **Éclats du Seuil → Préparer l'interface (TextMeshPro)**, puis relancer Play.
- **Téléphone : « Impossible de préparer les données du jeu »** : le jeu a été construit sans ses données (projet Unity déplacé hors du dépôt) ; reconstruire depuis le projet du dépôt.

## Ce qui est provisoire

Graphismes en formes simples, écrans en IMGUI (l'interface en jeu est en uGUI depuis l'essai réaliste 6), une seule touche par compétence. Le déplacement n'est simulé que dans la scène des Vallons (les autres séances et la coopération en réseau n'ont pas de décor ; le réseau dans l'espace vient au 11.7). Détail : [LIMITES_LOT_9.md](LIMITES_LOT_9.md#sous-lot-93--projet-unity) et [LIMITES_LOT_11.md](LIMITES_LOT_11.md#sous-lot-116--scène-de-démonstration-des-vallons).


### Carte et décor d'une fenêtre (sous-lot V2.28c (2a))

Avant la surface étendue des Vallons (4 096 × 3 072 m), la carte et le décor ne portent plus sur toute l'aire quand elle est plus large que **deux fenêtres (768 m)** :

- **Fenêtre** (`AdventureMap.WindowOf`) : le carré du secteur du personnage et **64 m** autour, coupés à l'aire, soit au plus 384 m de côté. Elle contient toute la session du secteur (marge de 32 m, hystérésis de 8 m) et la petite carte (20 m autour du personnage). `AdventureSession.Map` est cette fenêtre. Elle change quand le personnage passe dans un autre secteur : petite carte repeinte, décor refait (`ArenaView.Populate`, nouvelle clé de `SpaceView`). Le coût de ce passage est borné par la taille d'une fenêtre.
- **Grande carte** : `AdventureSession.RegionMap`, l'aire entière.
- **Images** : `PaintedMap` en garde **deux au plus** (la petite carte et la grande, une seule quand c'est la même carte), chacune d'au plus 2 048 pixels de côté (`MapPainter.Size`), soit 32 Mo au plus en RVBA.
- **Relief d'affichage et ombrage de l'image** : calculés sur l'aire entière (`AdventureMap.Whole`), pour éviter toute couture d'une fenêtre à l'autre.
- **Décor d'une fenêtre** : seuls les vrais bords de l'aire ont leur muret et leur lisière d'arbres. Les bords de la fenêtre, en plein monde, n'en ont pas ; le terrain de la région chargé par cases (V2.27) continue au-delà.
- **Relecture indépendante de la PR #166** :
  - **hystérésis** : la fenêtre d'un secteur reste tant que le personnage est à moins de 40 m de son carré (`AdventureMap.WindowKeepMeters`). Passé chez le voisin à 8 m du bord, la fenêtre ne change qu'une fois le personnage bien avancé, et le changement ne tombe pas sur l'image du passage. Après un voyage, une halte ou une reprise, la fenêtre est celle du secteur d'arrivée (le secteur gardé est lié à sa session) ;
  - **images** (`MapImages`, dans le cœur, testé) : l'aire entière, la plus chère, est gardée en priorité. La fenêtre précédente reste montrée sur la petite carte (`PaintedMap.Shown`, placée d'après sa propre carte) jusqu'à ce que la nouvelle soit prête, puis elle est oubliée. Une image oubliée en cours de calcul est annulée. Trois images au plus pendant un passage (48 Mo), deux sinon (32 Mo) ;
  - **ombrage de l'image** : grille de relief d'au plus 512 cases de côté (`MapPainter.ReliefStep`, 9 m pour toute la région) ;
  - **sans couture** : champs, lisière d'arbres et ombrage sont calculés d'après l'aire entière. Les plantes d'une fenêtre sont tirées par case de 32 m du monde (graine de la case) : une case garde les mêmes plantes d'une fenêtre à l'autre ;
  - **lus sur l'aire entière** (`RegionMap`) : enseignes et cheminées des boutiques, `ShopsView`, décor lointain et de la vague 5 (`WorldMarkers`), repères de l'histoire (`StoryStage`). Aucune boutique d'un autre secteur ne disparaît ;
  - **limite** : au changement de fenêtre, le décor (`SpaceView`) et le terrain (`CellStreamView.Warm`) sont encore refaits dans la même image. L'étalement sous un budget n'est pas fait ; il reste au V2.28d (décor par cases).
- **Aires plus petites** : une aire d'au plus 768 m (les Vallons livrés d'aujourd'hui, les zones d'essai à deux secteurs) garde la carte et le décor de l'aire entière, gardés d'un passage à l'autre, comme au V2.28b (3).

## Compagnons dans le HUD V2.1 (décisions de Damien du 14 novembre 2026)

- **Panneau du compagnon** (`HudPart.Companion`, seulement quand le joueur a un compagnon) : nom, ordre en cours en toutes lettres, jauge de lien. PC : sous les effets, le groupe descend ; téléphone : à la place du groupe (en solo, le compagnon en tient lieu).
- **Menu des ordres** : six cases avec leur mot (Suivre, Attendre, Cibler, Protéger, Revenir, À deux ; dossier p. 35 : cinq ordres au plus, jamais la couleur seule). « À deux ! » quand la jauge est pleine.
- **Clavier** : **O** ouvre ou ferme le menu, puis **1 à 5** (les compétences ne partent pas tant qu'il est ouvert) ; **Maj + O** change de compagnon (avec deux) ; **Y** lance l'attaque à deux (jamais automatique).
- **Doigt** : toucher le panneau ouvre le menu ; chaque case donne son ordre ; « À deux » lance l'attaque à deux.
- Code : `EdS.Runtime/CompanionControls.cs` (modèle testé hors Unity), `RealtimeCombat` (`ICompanionCommands`), `HudLayoutV21` (cases), `HudView.Companions`, `TouchControls`, `EdsGame.ReadCompanionInput`. Textes : `text.ui.hud.companion.*`.
- **Compilation de contrôle seulement** (`tests/EdS.Unity.CompileCheck`) : pas d'essai dans Unity dans cette PR. Le compagnon est montré dans la scène comme les autres combattants (allié) ; un modèle et des animations propres viendront avec les ressources du dossier.


## Logo définitif et ouverture du logo (sous-lot V2.54, 16 novembre 2026)

Sujet 13 de la feuille de route (« L'âme du jeu ») : le logo n° 1 choisi par Damien le 29 octobre 2026 (lettres d'or fendues), livré par le dossier ChatGPT « Logo définitif » (provenance dans [CREDITS](CREDITS.md)).

- **Images** (`Assets/EdS/Interface/Resources/EdsInterface/Logo/`) : 01 complet, 02 sans fêlure, 03 fêlure seule (calque), 04 blanc, 06 avec la devise « Ce qui est brisé peut encore briller. », en **2 048 × 1 024** (`2048/`, PC fort) et **1 024 × 512** (`1024/`, téléphone et PC modeste, comme `DeviceQuality.Light`), PNG avec transparence ; les 4 096 × 2 048 d'origine ne sont pas dans le dépôt. L'icône 05 (1 024 × 1 024) est dans `Assets/EdS/Icone/` (hors `Resources` : elle n'est pas embarquée dans le jeu).
- **Ouverture au lancement** (`EdS.Runtime/LogoIntro.cs`, testé, et `EdS.Game/LogoView.cs`, affichage) : 02 apparaît (0,8 s), la fêlure (03) **s'ouvre de haut en bas** pendant 1,6 s (de 1,2 s à 2,8 s) puis sa lueur pulse doucement, la version avec devise (06) apparaît par-dessus (2,8 s à 3,6 s), fondu de sortie à partir de 5,0 s ; durée totale **5,6 s**. **Un appui** (front d'une touche, du clic ou d'un doigt posé, `Gestures.Pressed` ; un appui commencé avant l'apparition ne compte jamais) après 0,4 s lance un **rattrapage** : le temps de l'ouverture court quatre fois plus vite jusqu'au fondu de sortie (`LogoIntro.Advance`), sans saut d'opacité. Le temps est celui de l'affichage (`Time.unscaledDeltaTime`) ; aucune allocation par image (textures en cache, rectangles et couleurs par valeur) ; aucune horloge dans le cœur. Pendant l'ouverture, **rien ne passe au jeu** (relecture indépendante du 17 novembre 2026) : `Update` rend la main avant toute lecture des commandes (clavier, souris, doigt, `_stage.ReadInput`), le jeu n'avance pas, l'`EventSystem` de l'uGUI est coupé et l'IMGUI du jeu est dessinée avec `GUI.enabled = false`. **Mémoire** : les trois images de l'ouverture sont libérées à la fin (`UiKit.Forget`, `Resources.UnloadAsset`), les chemins sont calculés une fois (aucune chaîne par image). `EdsAppIcon` ne remplace pas des icônes déjà posées (Android comprises) ; seul le menu les remplace. Sans les images, pas d'ouverture.
- **Version fixe** : `LogoIntro.Fixed(fondClair, largeurAffichée)` choisit 04 (blanc) sur fond clair ou sous 256 px, 06 (avec devise) à partir de 400 px, 01 entre les deux ; `LogoView.DrawStatic(zone, fondClair)` la dessine (pas encore branchée : le jeu n'a pas d'écran titre ni de menu avec logo).
- **Icône de l'application** : `Editor/EdsAppIcon.cs` pose l'icône 1 024 dans les réglages du lecteur (icône par défaut pour PC, Android : icônes à une couche ; chaque taille demandée reçoit l'image) à l'ouverture du projet **si l'icône par défaut est vide**, ou par le menu « Éclats du Seuil → Appliquer l'icône de l'application ». **`ProjectSettings/ProjectSettings.asset` n'est pas suivi par git** : le dépôt ne modifie aucun réglage du lecteur. Script d'éditeur non compilé en CI et **non essayé dans Unity**.
- **Limites** : compilation de contrôle seulement (`tests/EdS.Unity.CompileCheck`), pas d'essai dans Unity ; logo vivant « selon la fin choisie » : pas encore. Tests : `V254LogoTests`.

## Écrans de chargement peints (sous-lot V2.53, 16 novembre 2026)

- Sujet 13 de la feuille de route (« L'âme du jeu »). Rien n'existait comme écran de chargement : seuls un fondu au noir (portes, voyage rapide) et un fondu blanc (souvenir). Ces fondus restent pour les intérieurs et le souvenir ; l'écran peint remplace le fondu au noir du **voyage rapide** et s'ouvre à la **reprise d'une sauvegarde** (dehors seulement ; pas à la création d'un personnage).
- Cœur testé hors Unity : `EdS.Runtime/LoadingScreens.cs`. Le premier lieu des données (ordre du fichier de zone) qui a une image donne l'écran de la destination, sinon le village ; les plaines n'ont pas d'image propre. Douze grands lieux : Bourg d'Aube, village, vallée et cascade, château et coteaux, forêt des Loups, hautes collines, abbaye, marais et île (lac des Aubes), carrière et mine, fort des bandits, terres du Seuil, col et pont des Murmures (gorge et route du col). `AdventureSession.LoadingHere()` lit le lieu du personnage.
- Affichage : `Game/LoadingView.cs` (image plein écran recadrée sans déformation, phrase en bas sur une bande sombre légère, fine barre de temps, fondu de 0,6 s, 3 s au plus, un geste après 1 s l'abrège), branché dans `EdsGame` (`StartLoading`, `Tick` hors du temps de jeu). Sans l'image, fond sombre et phrase.
- Images : `Resources/EdsInterface/Chargements/1920` (PC) et `/1280` (téléphone et PC modeste, `MachineTier.Light`), `ch_NN_<lieu>.jpg`, 3,6 Mo et 1,9 Mo en tout. Phrases : `text.loading.<lieu>` dans `fr.json` (contenu inchangé en version). Aucune liste de conseils n'existe : la phrase du lieu seule.
- Tests : `V253ChargementsTests` ; compilation de contrôle (`tests/EdS.Unity.CompileCheck`, stub `ScaleMode`). Pas d'essai dans Unity dans cette PR.
- **Décisions de Damien du 16 novembre 2026 (vers 23 h 55)** : écran peint pour les voyages rapides et la reprise de sauvegarde seulement (les portes d'intérieur gardent le fondu au noir) ; durée de 3 s, passable après 1 s.
- Relecture indépendante de la PR #207 (pas une revue Codex) : l'image est chargée au début de l'écran (`Resources.Load`, hors du cache de `UiKit`) et libérée à sa fin (`Resources.UnloadAsset`) ; import de `Chargements` par `EdsLoadingTextures` (compression, sans mipmaps) ; le jeu ne tourne pas sous l'écran (`EdsGame.GameDelta`, `frozen` : ni temps de jeu, ni combat, ni commande) ; seul un nouvel appui (`TouchPhase.Began`) abrège l'écran ; le test lit les dimensions et le ratio réels des JPEG.


## Écran titre vivant (sous-lot V2.55, 16 novembre 2026)

Sujet 13 (« écran titre vivant ») : après l'ouverture du logo (V2.54), un écran titre montre le décor de la saison et de l'heure du monde, le héros du joueur et le logo avec la devise ; le joueur choisit dans un menu (voir plus bas). Provenance des peintures : [CREDITS](CREDITS.md).

- **Règles** (`EdS.Runtime/TitleScreen.cs`, testé) : décor `TitleScreen.Pick(saison, minuteDuJour, envers)`. Saison : `AdventureSession.SeasonShown.Season` (la même que les saisons du jeu). Moment, sur l'heure du monde (`World.Zone.Time.Minute`) : nuit jusqu'à 5 h, aube 5 h à 9 h, jour 9 h à 17 h 30, **crépuscule 17 h 30 à 21 h avec la peinture de l'aube** (proposition : il n'y a pas de peinture de crépuscule), nuit dès 21 h ; fondu d'une heure autour de chaque frontière (adouci) entre les deux peintures voisines. **L'Envers** (image 13, fêlure ouverte) remplace tout quand l'hôte passe `envers = true` ; **aucun état Envers n'existe encore dans le jeu** : `EdsGame` passe `false`, la règle et l'image sont prêtes.
- **Images** (`Interface/Resources/EdsInterface/Titre/`) : 13 JPEG qualité 85, **1 920 × 1 080** (PC fort) et **1 280 × 720** (téléphone, PC modeste), pas de 4K.
- **Placement** (repère des peintures 3 840 × 2 160, converti par `TitleScreen.Place`, recadrage sans déformation ; bande de sécurité 15 % à 85 %) : héros dans l'enveloppe x 960, y 1056, 640 × 720 (pieds en 1280, 1776, un tiers de la hauteur) ; logo dans le canevas 900 × 450 en (2880, 270), jamais plus étroit que 420 pixels d'écran ; invite en bas de la bande de sécurité.
- **Affichage** (`EdS.Game/TitleView.cs`) : décor mélangé avec une dérive très lente (zoom 1 à 1,02 en 40 s), héros, logo (`LogoView.DrawStatic`, avec la devise dès 400 px), menu à droite (voir plus bas). **Le héros est le vrai modèle du joueur** (`ArenaView.Player`, donc l'aspect choisi) : pendant l'écran il passe sur la couche 31, une caméra à part (cullingMask 31, fond transparent) le rend dans une texture 640 × 720 (320 × 360 sur téléphone et PC modeste) vue de trois quarts à 3,7 m, avec une lumière directionnelle de la teinte du décor (`TitleScreen.LightFor`, mélangée comme le décor) ; fin d'écran : couches rendues, caméra, lumière et texture détruites. Sa petite animation de repos est celle de son animateur. Le créateur de personnage d'une nouvelle partie attend la fin de l'écran titre. Le jeu est gelé dessous (`frozen`). Sans peintures : fond sombre ; sans partie (erreur de démarrage, entraînement) : pas d'écran titre.
- **Limites** : **un seul décor (le Seuil des Vallons) pour tous les lieux**, alors que la feuille de route parle du « dernier lieu visité » ; pas d'essai dans Unity (compilation de contrôle seulement : la caméra du héros, la couche 31, l'éclairage et l'aspect du modèle sont à voir) ; brume animée et lumière dynamique du dossier de livraison restent à faire ; le menu a seulement quatre rangées (pas de gestion de plusieurs sauvegardes).

### V2.55 : relecture indépendante et décisions de Damien du 17 novembre 2026 (vers 0 h 40)

- **Décisions** : l'ouverture du logo de **5,6 s est gardée** ; **quatre décors de crépuscule** (un par saison, même cadrage) seront commandés : le créneau est réservé (`TitleMoment.Dusk`, numéros 14 à 17, `titre_14_printemps_crepuscule` etc., `TitleScreen.DuskPainted = false`) et **l'aube sert le soir en attendant** ; passer `DuskPainted` à vrai quand les images sont dans le dépôt (un test exige alors les quatre fichiers). **Menu de l'écran titre** : Continuer (seulement s'il y a une sauvegarde), Nouvelle partie, Réglages, Quitter (pas sur téléphone).
- **Menu** (`EdS.Runtime/TitleMenu.cs`, testé : pages, rangées, boucle, confirmation, réglages) : clavier (flèches, Entrée ou Espace, Échap, gauche et droite sur un réglage), souris (survol puis clic), doigt (nouvel appui sur la rangée). **Nouvelle partie** sur une sauvegarde demande une confirmation (« Non, garder ma partie » est la rangée par défaut) ; le jeu met alors la sauvegarde de côté (`vallons.json.ancienne` et `vallons.json.bak.ancienne`, remplacées à chaque fois) et recharge un monde neuf pendant le fondu. **Réglages** : qualité des textures et luminosité (les mêmes que la pause). Placement : colonne à droite sous le logo (`TitleScreen.MenuRow`). Style : polices et dorures de l'interface (`HudArt`, Cinzel), pas le style uGUI V2.1 (le menu est dessiné en IMGUI comme le reste de l'écran titre).
- **Relecture** : le jeu est inerte sous l'écran titre comme sous le logo (même court-circuit dans `Update`, `EventSystem` coupé, `GUI.enabled = false`) ; **le créateur de personnage ne s'ouvre qu'à la fin de l'écran titre (le réveil, lui, est réinitialisé tout de suite mais ne court qu'ensuite)** ; la lumière du héros ne touche que la couche 31 (`cullingMask`) ; l'équipement ajouté après la mise en place passe aussi sur la couche 31 (relu deux fois par seconde) ; `TitleView.Hide()` est appelé dans `OnDisable` ; peintures et images du logo libérées à la fin (`UiKit.Forget`), chemins calculés une fois.

### V2.55 : crépuscules livrés et revue Codex (17 novembre 2026)

- **Crépuscules livrés** : les quatre peintures (`titre_14_printemps_crepuscule` à `titre_17_hiver_crepuscule`, JPEG q85, 1 920 × 1 080 et 1 280 × 720, même cadrage) sont dans le dépôt ; **`TitleScreen.DuskPainted` est vrai** : de 17 h 30 à 21 h le décor est le crépuscule de la saison (fondu avec le jour avant, avec la nuit après). Un test exige les huit fichiers. Provenance : [CREDITS](CREDITS.md).
- **Revue Codex** : l'`EventSystem` coupé sous le logo est gardé pour être rendu (#208 : désactivé, il n'est plus `EventSystem.current`) ; une nouvelle partie lancée sur une sauvegarde détruit les anciens repères (`WorldMarkers`) avant d'en créer ; au doigt, la moitié gauche de la rangée Luminosité la diminue, la droite l'augmente (flèches « ‹ › » affichées).

- **Revue Codex (P1)** : `_stage.Begin` n'est plus différé (il détruisait le décor d'un souvenir repris, construit par `ShowAdventureSession`) ; il passe toujours avant `ShowAdventureSession`. Le réveil ne court pas sous l'écran titre parce que son temps passe dans `AfterSync`, que `Update` n'atteint pas tant que l'écran couvre le jeu. Test : `V255EcranTitreTests`.
- **Revue Codex (P1, P2)** : « Nouvelle partie » met de côté la sauvegarde **et** sa copie de secours (`SaveStore.SetAside` : copie vers `.ancienne` et `.bak.ancienne`, puis retrait ; rien n'est retiré si une copie échoue), sans quoi `SaveStore.Read` reprendrait le `.bak` ; la caméra du héros cadre depuis ses pieds (`ArenaView.FeetOffset`), pas depuis le centre de la capsule. Tests : `V255EcranTitreTests`.
- **Correctif du 28 décembre 2026** : une copie `.ancienne` déjà là n’est plus remplacée (`.ancienne.2`, etc.).
- **Revue Codex (P2)** : si la sauvegarde ne peut pas être mise de côté, « Nouvelle partie » est annulée (l'ancienne partie est reprise) avec un message ; l'équipement (arme, bouclier, cape) est montré dès `StartAdventure`, pour que le héros de l'écran titre ne soit pas nu.

## Caravanes sur les routes (sous-lot V2.41.2)

`CaravansView` montre les caravanes que donne `AdventureSession.Caravans` (au dehors seulement, à moins de 600 m de la caméra) : affichage seul, la place vient du cœur (`CaravanSchedule`, V2.41.1). Les pièces sont posées par `CaravanLooks.Layout` (cœur, essayé) : en route, chaque chariot bâché a son attelage devant lui, le suivant 9 m derrière ; attaquée, les coffres de marchandises sont posés à côté du chariot de tête ; pillée, le chariot de tête est couché sur le flanc, sans attelage, les autres de travers, deux coffres éventrés sur la route. Chaque pièce est posée sur le sol affiché et la caravane tournée dans le sens de la marche.

**Modèles** : trois modèles prévus, pris par leur nom (`CaravanLooks.Models` : `chariot_bache`, `attelage`, `coffres_marchandises`) dans `Assets/EdS/Modeles/Caravanes/<nom>/<nom>.fbx` (ou `.glb`), rangés dans le catalogue (`StyleCatalog.Caravans`) par le menu « Préparer l'essai de style » et mis à la taille demandée à l'atelier (`CaravanLooks.Size`). **Versés** (dépense Tripo de 90 crédits au plus validée par Damien le 21 novembre 2026) : générés par Tripo (`Eclats_du_Seuil_AssetLab/Caravanes/modeles.json`, `tripo_caravanes.py`), finis dans Blender par `finir_caravanes.py` (un seul maillage, axe de marche en longueur, avant vers −Y dans Blender, donc vers +Z dans Unity, export « Forward −Z, Up Y », `bake_space_transform`, comme les bâtiments de l'atelier ; longueur de la fiche ; pivot au sol ; allégés à 50 %, environ 8 000 sommets ; textures `<nom>_couleur.jpg` et `<nom>_normale.png` en 1024 px, matériau URP fait par le menu). Sens vérifié sur des rendus Blender (timon et têtes des bœufs vers l'avant), pas dans Unity. Pour un modèle absent, des formes simples de la même taille restent en repli : plateau, roues et timon de bois, bâche claire ; deux bœufs bruns sous un joug ; deux coffres cerclés et un rouleau de drap. Non vérifié dans l'éditeur Unity (compilé contre `EdS.Unity.CompileCheck`).

## L'Envers des Vallons (chantier V2.51b, 26 novembre 2026)

Le même décor que la surface (cases en reflet : `zone.envers_vallons` reprend les obstacles et les routes des Vallons), habillé par `SpaceView.Envers.cs` d'après les règles pures de `EdS.Runtime/EnversLook.cs` (testées : `V251bEnversUnityTests`) :

- **Matériaux sombres** : chaque matériau du décor posé (bâtiments, arbres, rochers, modèles de l'atelier et du Bourg) est remplacé par sa variante sombre, une copie par matériau d'origine mise en cache (pas une par objet), désaturée, assombrie et tirée vers le violet (`EnversLook.Darken`, jamais plus claire) ; le terrain et l'herbe passent par le filtre de couleur de l'image. L'autel de l'Aube garde sa clarté et sa lueur chaude.
- **Lumière et ciel** (`StyleWorld.SetEnvers`) : crépuscule violet perpétuel qui respire trois fois par jour du monde, « soleil noir » bas à l'opposé de celui de la surface, brume violette de 35 à 220 m, ciel teinté, saturation baissée et filtre violet ; le panorama de l'horizon montre l'Envers (`HorizonView.Reversed`, déjà prêt au V2.29.2).
- **Saison et temps** (**Retenu**, décisions de Damien du 26 novembre 2026) : pas de saisons dans l'Envers (automne mort figé, ni neige ni glace) ; pas de météo propre : le temps des Vallons y est montré à sa façon, rien ne tombe (ciel couvert ou brume violette), la pluie de la surface monte en **cendres** autour de la caméra (12 sur téléphone, 32 sur PC modeste, 80 sur PC fort ; densité selon le temps, l'orage le plus dense).
- **Chargement par cases** (relecture indépendante des PR #260 et #261 : le PC de Damien saccade) : formes flottantes et semis ne sont construits que pour les cases proches de la caméra (128, 192 ou 320 m selon la machine ; au plus 2 cases par image, la plus proche d'abord ; défaites au-delà du rayon plus 64 m, avec leurs occulteurs ; `EnversLook.CellsNear`, `CellKept`) : sur PC modeste, une vingtaine de cases au lieu des 768 de l'aire. L'autel de l'Aube, les brasiers et les failles (modèle et enfants, lame « EdS/Faille ») gardent leur clarté : jamais assombris.
- **Formes flottantes** : rochers, débris et arches brisées au-dessus de chaque case de la vue (1, 2 ou 4 par case selon la machine), de 18 à 42 m, tirées par un hachage de la case (même tirage à chaque visite), lente oscillation ; sans ombre ; occulteurs (fondu quand elles cachent le personnage).
- **Retouches** : arbres morts aux racines vers le ciel et ruines inversées (occulteurs), éclats noirs, autel de l'Aube ; **failles** dessinées sur les portes de genre faille, des deux côtés (modèle, sinon une lame de lumière « EdS/Faille »), avec une lueur violette.
- **Son** : les nappes du monde se taisent, un bourdon grave fait par le code (`EnversLook.Drone`, boucle de 4 s sans couture) monte ; la musique est celle du Seuil.
- **Personne** : ni villageois ni bêtes de la ferme dans l'Envers.
- **Modèles** : `Assets/EdS/Modeles/Resources/Envers/<nom>` : **14 modèles Tripo** générés le 26 novembre 2026 (20 crédits chacun, 280 crédits) et finis dans Blender (`Envers/finir_envers.py` de l'AssetLab : un seul maillage, pivot au sol au centre, allégés à 50 %, à 35 % pour les formes flottantes et le semis, textures de 1 024 px), reconnus par `EnversLook.NameOf` et leurs matières faites par `EdsStyle`. L'herbe morte (E08) et les racines suspendues (E14) ont échoué deux fois chez Tripo (remboursées) : toujours dessinées par le code (lames croisées ; racines sous les rochers flottants, pas sur téléphone). Formes simples en repli pour chaque pièce. Pose d'après les bornes réelles, échelle avant le lacet (`FitSewerModel`, `EnversLook.FitScale`) ; ruines inversées et maisons effondrées en **tuiles** sur un obstacle allongé, calculées sur les bornes réelles du modèle (`SewerLooks.WallTiles`). Palier 2 (statue inversée, maison effondrée, pierre levée fendue, brasier violet) reconnu par préfixe d'obstacle (`envers_statue_inversee_…`, etc.), prêt pour le V2.52.
- **Semis au sol** : souches de cendre, champignons lumineux et herbe morte par case (2, 4 ou 10 selon la machine), hors des obstacles et des routes, sans ombre (`EnversLook.Scatter`).

## L'Envers des douze lieux (chantier V2.52b, 27 novembre 2026)

Les pièces des douze lieux de l'Envers (V2.52a) et les secrets sont dessinés par `SpaceView.EnversLieux.cs`, d'après les règles pures de `EdS.Runtime/EnversLieux.cs` (testées : `V252bEnversLieuxUnityTests`).

- **Par cases autour de la caméra** (le PC de Damien est modeste) : les obstacles des lieux (`envers_moulin_renverse_…`, `envers_clocher_renverse_…`, `envers_cascade_figee_…`, `envers_tonneaux_renverses_…`, `envers_arbre_millenaire_mort`, `envers_cairn_suspendu_…`, `envers_palissade_calcinee_…`, `envers_wagonnet_suspendu_…`, `envers_rosace_brisee_…`, `envers_barque_noire_…`, `envers_pont_brise_…`) ne sont pas construits avec le reste du décor : ils sont rangés par case de 128 m, puis construits seulement dans le rayon de la caméra (128, 192 ou 320 m selon la machine, au plus deux cases par image), au plus 4, 10 ou 32 pièces par case (les plus grandes d'abord), et défaits avec leurs occulteurs quand la caméra s'éloigne.
- **Pose** : bornes réelles du modèle, échelle avant le lacet (`FitSewerModel`), palissade en tuiles sans trou ; sol local : le plus bas de l'emprise pour une pièce posée, le plus haut plus un écart pour le cairn suspendu et le pont brisé (`EnversLieux.Ground`) ; grandes pièces occultantes ; matériaux sombres de l'Envers. Saison toujours l'automne mort (V2.51b).
- **Secrets** (`AdventureMap.Secrets`) : coffre reflet ou stèle aux murmures à leur place, lacet tiré de leur identifiant, lueur violette (sauf sur téléphone), jamais assombris ; « F : fouiller » / « F : lire » à portée (`AdventureSession.SecretHint`, touche d'action).
- **Créatures** (`Resources/Envers2/Creatures`) : le **chien de cendre** (marche « Legacy ») pour les chiens de l'Envers ; le **spectre reflet** (statique : la marche bipède a échoué chez Tripo) pour les moines renversés et l'abbé renversé, qui flotte en ondulant (`EnversFloat`, `EnversLieux.WraithBob`). Sans modèle : le loup et le moine en robe, au rendu de faille.
- **Repli** : chaque pièce sans modèle devient un prisme sombre ; un secret sans modèle, une boîte.
- **Kit** : 13 modèles et 2 créatures Tripo du 27 novembre 2026 (dépense validée d'avance, environ 360 crédits réels), finis dans Blender (`Envers2/finir_envers2.py`, `Envers2/Creatures/finir_creatures.py` de l'AssetLab), à plat dans `Assets/EdS/Modeles/Resources/Envers2`.

## L'abbaye en ruine des Vallons (V3.15.1, 11 décembre 2026)

Essai complet du 10 décembre 2026, défaut 3 (« l'abbaye n'est que des rangées de rochers blancs et quelques poteaux sombres ; ni nef, ni murs, ni cloître reconnaissables ») : l'abbaye (V2.35) prend les modèles de son kit. Règles pures dans `EdS.Runtime/AbbeyLooks.cs` (testées : `V3151AbbayeTests`), pose dans `SpaceView.Abbey.cs` et, hors de la fenêtre de la zone, dans `CellStreamView`. **Affichage seulement** : aucun obstacle, aucune règle, aucune donnée du moteur ne change.

- **Kit** : douze modèles (onze générés par Tripo, l'arcade effondrée taillée dans l'arcade debout par `kit_abbaye.py`) à plat dans `Assets/EdS/Modeles/Resources/Abbaye` (`<nom>.fbx`, `<nom>_couleur.jpg`, `<nom>_normale.png`, textures de 1 024 px), calcaire clair patiné, mousse et lierre :

| Modèle | Taille (long × épais × haut) | Triangles | Sert à |
| --- | --- | --- | --- |
| `mur_nef_abbaye` | 8 × 1,2 × 11 m | 5 996 | pan de nef à fenêtre en ogive, contreforts |
| `mur_effondre_abbaye` | 8 × 1,2 × 3,6 m | 3 996 | pan effondré de la nef et du dortoir |
| `choeur_abbaye` | 12 × 1,4 × 15,5 m | 9 995 | grande verrière du chevet |
| `facade_abbaye` | 4,2 × 1,2 × 13 m | 7 994 | reste de la façade ouest (pile à pinacle), de chaque côté du portail |
| `arcade_cloitre_abbaye` | 10 × 1 × 4 m | 5 998 | arcade du cloître debout (cinq arcs sur mur bahut) |
| `arcade_effondree_abbaye` | 10 × 1 × 3,4 m | 6 431 | arcade effondrée (une pile, des fûts brisés, le mur bahut) |
| `statue_debout_abbaye` | 1 × 1 × 2,2 m | 3 999 | statue de moine encore debout |
| `statue_brisee_abbaye` | 1 × 1 × 1,8 m | 3 992 | statue brisée (torse sans tête sur son socle) |
| `enceinte_abbaye` | 9 × 1,2 × 2,5 m | 2 397 | pan d'enceinte debout |
| `enceinte_ecroulee_abbaye` | 9 × 1,2 × 1,9 m | 2 397 | pan d'enceinte écroulé |
| `tour_porterie_abbaye` | 4,4 × 4,4 × 7,5 m | 7 990 | tour ronde de la porterie, sommet éventré |
| `mur_dortoir_abbaye` | 5 × 1 × 7 m | 3 998 | pan du dortoir à deux niveaux |

- **Quelle pièce pour quel obstacle** (`AbbeyLooks.PieceFor`, par le début de l'identifiant, s'il porte le mot « abbaye ») : `eboulement_ruine_nef_…` (murs de la nef), `eboulement_ruine_choeur_…` (chevet : la verrière au milieu, un pan de nef de chaque côté), `eboulement_ruine_facade_…` (restes de façade, du côté du portail), `eboulement_ruine_cloitre_…` (arcades), `eboulement_ruine_dortoir_…`, `eboulement_ruine_enceinte_…`, `tour_porterie_…`, `bloc_statue_…` (statues 1 et 3 debout, 2 et 4 brisées). Les trois murets du jardin (`haie_jardin_abbaye_…`) gardent leur muret de pierres sèches.
- **Pose** (`AbbeyLooks.Modules`) : un mur est découpé le long de son grand axe en modules égaux, au plus près de la longueur de la fiche ; ils remplissent l'emprise exactement, sans trou ni débord (119 modules pour toute l'abbaye : 64 d'enceinte, 15 de nef, 3 de chevet, 2 de façade, 11 d'arcades, 18 de dortoir, 4 statues, 2 tours). Variante debout ou effondrée (un quart des pans pour la nef, 45 % pour l'enceinte, jamais un mur tout effondré), sens (demi-tour) et hauteur (± 6 %) de chaque module sont tirés de l'identifiant de l'obstacle et du rang du module : les mêmes d'une partie, d'une machine et d'une vue à l'autre. Chaque module est posé sur le sol le plus bas sous lui (`SpaceView.AbbeyPose`), rempli par `PoseModel` (la pose de `FitSewerModel`, échelle avant le lacet). Tout module de plus de 3 m est un occulteur (il s'efface devant le héros) ; l'enceinte et les statues non.
- **Zone et cases** : la vue de la zone pose les modules dont le centre est sous sa fenêtre (`SpaceView.Covered`), les cases (`CellDecor.For(…, abbeyKit: true)`, `CellDecorSet.Ruins`) les autres, à la place des rochers. La session ne reçoit que les obstacles qui touchent sa fenêtre sans marge : les pièces de l'abbaye entre cette fenêtre et la fenêtre peinte (par exemple les tours de la porterie, pour une fenêtre qui commence à z = 114) sont posées par la zone d'après l'aire entière (`AbbeyLooks.BeyondSession`, revue Codex de la PR #353). Ni double, ni manque dans les cases de détail (anneau 0) ; plus loin, rien n'est posé, comme avant (ni modules, ni rochers). Les modules posés par les cases n'ont pas d'occulteurs : un mur de plus de 3 m au bord de la fenêtre de la zone ne s'efface pas devant le héros (cas rare, accepté).
- **Machines** : sur un téléphone, les modules sont allongés (pas × 1,4 : au moins un cinquième de modules en moins) ; le PC modeste garde la longueur des fiches (les modules répétés sont légers : 2 400 triangles pour l'enceinte, environ 442 000 pour les 119 modules de toute l'abbaye).
- **Repli** : s'il manque un seul modèle du kit (ou ses matières, avant « Préparer l'essai de style »), l'abbaye garde partout son habit d'avant (paroi de rochers, tour de guet, rocher). Dans l'Envers, rien ne change : le reflet de l'abbaye garde ses propres pièces. Le décor du chantier du dortoir (`RebuildDecor`) est inchangé : ses murs en ruine sont maintenant ces modules.
- **Atelier** (`scripts/atelier/`) : `kit_abbaye_fiches.json` (fiches : tailles, descriptions données à Tripo), `kit_abbaye_tripo.py` (génération, clé lue hors du dépôt), `kit_abbaye.py` (finition Blender : un seul maillage, long côté sur X, taille de la fiche, pivot au sol au centre, allègement, pierre ramenée à une même teinte de calcaire, textures 1 024 px, export FBX, planche de contrôle), `kit_abbaye_apercu.py` (aperçu d'ensemble de la pose). L'arcade effondrée est taillée dans l'arcade debout par le script (les deux essais de Tripo n'avaient pas les proportions d'un mur long et bas).
- **Images de contrôle** (Blender, pas Unity ; pose calculée par `AbbeyLooks.Modules`, sol plat, héros en rouge) : [les douze modèles](cartes/kit_abbaye_modeles.jpg), [ensemble](cartes/kit_abbaye_apercu_ensemble.jpg), [nef](cartes/kit_abbaye_apercu_nef.jpg), [cloître](cartes/kit_abbaye_apercu_cloitre.jpg), [porterie](cartes/kit_abbaye_apercu_porterie.jpg).
- **À vérifier en jeu par Damien** (rien n'a été vu dans Unity : compilation contre les stubs et tests seulement) : après « Préparer l'essai de style », aller à l'abbaye (est des Vallons) ; 1) la nef se reconnaît (deux longs murs à fenêtres en ogive, la grande verrière à l'est, les deux piles de façade à l'ouest) ; 2) le cloître a ses arcades et ses quatre statues, la porterie ses deux tours rondes au sud, l'enceinte fait le tour ; 3) on ne traverse aucun mur et on passe partout où l'on passait (brèche ouest, porterie, mur sud ouvert de la nef, portail) ; 4) les murs s'effacent quand ils cachent le héros ; 5) pas de trou ni de mur couché entre deux modules, pas de module qui flotte ou s'enfonce sur une pente ; 6) en s'éloignant, l'abbaye reste la même (pas de rochers qui reviennent) ; 7) la fluidité autour de l'abbaye (F9) n'est pas pire qu'avant ; 8) la teinte de la pierre va avec le reste des Vallons.

## La mine, le fort, les terres corrompues et les passages (V3.15.6, 11 décembre 2026)

Décision de Damien du 10 décembre 2026 (« modèles Tripo… de la mine, du fort, des terres corrompues, des passages », « je veux vraiment que tout soit au Max ») : la mine en surface (V2.37), le fort des bandits (V2.38), les terres corrompues (V2.39) et les passages (V2.40) prennent les modèles de leur kit. Règles pures dans `EdS.Runtime/FortMineLooks.cs` (testées : `V3156FortMineTests`), pose dans `SpaceView.FortMine.cs` et, hors de la fenêtre de la zone, dans `CellStreamView`. **Affichage seulement** : aucun obstacle, aucune règle, aucune donnée du moteur ne change.

- **Kit** : dix-neuf modèles générés par Tripo, à plat dans `Assets/EdS/Modeles/Resources/FortMine` (`<nom>.fbx`, `<nom>_couleur.jpg`, `<nom>_normale.png`, textures de 1 024 px), 137 992 triangles en tout. Tailles mesurées après la finition (`scripts/atelier/fort/mesures.json`, reprises par `FortMineLooks.SizeOf`) : axe x du modèle × axe z (d'avant en arrière) × hauteur.

| Modèle | Taille (x × z × haut) | Triangles | Sert à |
| --- | --- | --- | --- |
| `treuil_mine` | 4,99 × 4,43 × 8,03 m | 8 000 | treuil de la mine (`tour_treuil_mine`) |
| `wagonnet_mine` | 1,89 × 0,78 × 1,03 m | 3 000 | wagonnet sur les rails (décor sans obstacle) |
| `rails_mine` | 3,99 × 1,12 × 0,36 m | 2 000 | tronçon de voie le long du chemin de la bouche (décor sans obstacle) |
| `maison_mineur_mine` | 5,99 × 5,48 × 5,26 m | 9 999 | maison de mineur en pierre (numéros impairs) |
| `maison_mineur_bois_mine` | 6 × 5,16 × 4,51 m | 10 000 | maison de mineur en planches (numéros pairs) |
| `chapelle_mineurs_mine` | 7,19 × 9 × 11,34 m | 10 000 | chapelle des mineurs, porte au pignon |
| `donjon_fort` | 14 × 11,92 × 32,35 m | 13 998 | donjon du fort (tassé à 24 m) |
| `tour_angle_fort` | 5,98 × 5,86 × 15,4 m | 8 000 | tour d'angle de la palissade (tassée à 11,6 m) |
| `tente_fort` | 4,39 × 4,25 × 3,91 m | 4 999 | tente des bandits, entrée vers la cour |
| `cage_fort` | 3,01 × 2,68 × 3,05 m | 5 000 | cage du fort (`palissade_cage_fort`) |
| `tour_guet_fort` | 6,01 × 4,61 × 15,49 m | 8 000 | tour de guet isolée (tassée à 12 m) |
| `pierre_levee_corrompue` | 2,34 × 1,8 × 5,01 m | 4 000 | pierre levée dressée du cercle |
| `pierre_levee_fendue_corrompue` | 3,92 × 2,22 × 4,18 m | 4 000 | pierre levée fendue (numéros multiples de trois) |
| `eclat_corrompu` | 2,2 × 2,15 × 2,62 m | 3 000 | éclat affleurant |
| `faille_corrompue` | 10 × 4,62 × 1,61 m | 3 999 | tronçon de faille basse, posé sur son creux |
| `arche_col_passage` | 21,49 × 9,83 × 18,3 m | 9 999 | arche du col, d'un pilier à l'autre |
| `refuge_col_passage` | 7 × 5,96 × 5,57 m | 9 999 | refuge du col |
| `pont_murmures_passage` | 21,96 × 7,4 × 12,13 m | 9 999 | première travée du pont des Murmures (chaussée à 7,6 m du pied) |
| `poste_peage_passage` | 6 × 3,97 × 5,24 m | 10 000 | poste de péage |

- **Quelle pièce pour quel obstacle** (`FortMineLooks.PieceFor`, par le début de l'identifiant) : `tour_treuil_mine`, `maison_mineur_mine_…` (six), `chapelle_des_mineurs_mine`, `tour_donjon_fort`, `tour_angle_fort_…` (quatre), `tente_fort_…` (quatre), `palissade_cage_fort`, `tour_de_guet_isolee_fort`, `bloc_pierre_levee_corrompu_…` (dix), `bloc_eclat_corrompu_…` (huit), `ravin_faille_corrompu_…` (quatre), `bloc_arche_col_passage_…` (deux piliers, une arche), `maison_refuge_du_col_passage`, `bloc_culee_pont_des_murmures_passage_…` (deux culées, un pont), `maison_poste_de_peage_passage`. **Gardent leur habit** : la palissade du fort (rondins faits par le code), les gradins, les blocs taillés et la bouche de la mine, les autels et les arbres morts, les portes fermées du pont et du péage, l'éboulement du col, les culées du pont (rochers) et le creux sombre des failles (sous leurs tronçons).
- **Pose** (`FortMineLooks.Layout`, 108 pièces sur un PC, 89 sur un téléphone, calculées une fois par aire) :
  - *bâtiments* (maisons, chapelle, refuge, poste de péage) : le grand côté du modèle sur le grand côté de l'emprise, la porte du côté le plus proche d'une route (`DoorSide` ; la chapelle a sa porte au pignon), échelle unique puis étirement d'au plus 15 % par côté pour remplir l'emprise ; les maisons gardent leur lanterne de porte ;
  - *tours* (treuil, donjon, tours d'angle, tour de guet, cage) : l'avant vers la route la plus proche ; Tripo fait des tours bien plus élancées que demandé (le donjon reçu ferait 32 m sur son emprise de 14 m) : elles sont tassées jusqu'à leur borne (`MaxHeight` : 24 m, 11,5 m, 12 m), au plus d'un quart (`Squash`) ;
  - *tentes* : rondes, l'entrée vers le milieu des quatre tentes (la cour) ;
  - *pierres levées* : une face vers le centre du cercle, hauteur de la fiche à ± 10 %, fendues pour les numéros 3, 9 et 12 ; elles débordent leur emprise d'un quart au plus ;
  - *éclats* : cristaux au centre de l'obstacle, gravats étalés sur une fois et demie l'emprise, lacet et hauteur tirés de l'identifiant ;
  - *failles* : 33 tronçons bout à bout le long des quatre failles (24 sur un téléphone, pas × 1,4), larges de 1,4 fois le creux, hauts de 0,9 m ;
  - *arche du col* : une seule arche dont les deux piliers tombent sur les deux obstacles (`ArchPillarShare`), soit 34 m de large pour 22 m de haut ; seuls les piliers qu'une arche couvre perdent leur rocher (`ArchPillars` : le premier et le dernier d'un groupe d'au moins deux ; un pilier isolé, ou celui du milieu de trois, garde son habit d'avant) ;
  - *pont des Murmures* : la première travée, entre les deux culées (80 % de leur intervalle : 12 m de large, 36 m de long), part de leur face du côté de la rive et s'avance au-dessus de la gorge ; sa hauteur est bornée comme celle de l'arche (`BridgeMaxScale` : 1,3 fois sa fiche, soit 15,8 m dont 9,6 m sous la rive) et elle est enfoncée pour que sa chaussée soit une marche (30 cm) au-dessus de la rive ; le sol est pris sur la rive (`GroundSpots`) ;
  - *rails et wagonnets* (aucun obstacle, aucune collision) : 32 tronçons (127 m) le long du chemin de la bouche, à 3,5 m de son bord, au nord (du côté de la bouche) ; deux wagonnets sur ces rails (un seul sur un téléphone), le premier près de la bouche. Un tronçon ou un wagonnet n'est pas posé à moins de 2,5 m d'une place à garder dégagée (`KeepClear` : places de jour des PNJ, points sûrs, ateliers, nœuds de récolte, portes, secrets) ou d'une autre route, ni sur un obstacle (ravins et gorges compris : une voie ne franchit pas un creux) ; un wagonnet reste aussi à 2,5 m du chemin de sa voie.
- **Zone et cases** : la vue de la zone pose les pièces dont le centre est sous sa fenêtre peinte (`SpaceView.Covered`) : avec leur obstacle s'il est dans la session (`FortMineObstacle`), sinon d'après l'aire entière (`FortMineDecor`, `FortMineLooks.Beyond` : pièces posées à part, et pièces des obstacles qui ne touchent pas la fenêtre sans marge) ; les cases de détail posent les autres (`FortMineLooks.ForCell`). Ni double, ni manque (test de partition sur dix-sept secteurs des vraies données).
- **Coût** : les bornes de chaque modèle sont mesurées une seule fois (`FortMineShapeOf`, sur une copie d'essai aussitôt détruite), toutes les copies sont posées par le calcul ; `PieceFor` n'alloue rien (débuts d'identifiant pré-calculés) ; aucune pose ni allocation par image ; les modèles répétés (rails, failles, pierres, éclats, tentes, tours d'angle, maisons) ont une matière instanciée (`FortMineLooks.Instanced`, `EdsStyle.FortMine.cs`) ; les modèles passent par le cache vidé à chaque changement de zone (`ForgetZoneModels`, avec `ForgetFortMine`).
- **Repli** : s'il manque un modèle d'une pièce (ou ses matières, avant « Préparer l'essai de style », ou des bornes mesurables : il n'est jamais posé à son échelle d'import, un avertissement le dit une fois par modèle), tout ce qui porte cette pièce garde l'habit d'avant (bâtiment du catalogue, rocher, palissade) et son décor n'est pas posé. Rien dans l'Envers ni dans un dessous.
- **Atelier** (`scripts/atelier/fort/`) : `modeles.json` (fiches F01 à F19), `tripo_fort.py` (génération, compte des crédits par tâche), `finir_fort.py` (finition : alléger, puis souder, puis exporter ; `mesures.json`), `apercu_fort.py` et `poses.json` (rendus de contrôle ; le test vérifie que `poses.json` dit ce que posent les règles).
- **Images de contrôle** (Blender, pas Unity ; sol plat, sans relief) : [planche des dix-neuf modèles](cartes/kit_fort_modeles.jpg), [village des mineurs](cartes/kit_fort_village_des_mineurs.jpg), [carreau de la mine](cartes/kit_fort_carreau_de_la_mine.jpg), [fort des bandits](cartes/kit_fort_fort_des_bandits.jpg), [tour de guet](cartes/kit_fort_tour_de_guet.jpg), [cercle des pierres levées](cartes/kit_fort_cercle_des_pierres_levees.jpg), [faille et éclat](cartes/kit_fort_faille_et_eclat.jpg), [col des Crêtes de Fer](cartes/kit_fort_col_des_cretes_de_fer.jpg), [pont des Murmures](cartes/kit_fort_pont_des_murmures.jpg), [poste de péage](cartes/kit_fort_poste_de_peage.jpg).
- **Limites connues** : (1) rien n'a été vu dans Unity (compilation contre `EdS.Unity.CompileCheck` et règles testées seulement) : l'orientation des modèles importés (avant vers +z) suit la convention des kits précédents, à vérifier en jeu ; (2) les piliers de l'arche sont bien plus larges (environ 7 m) que leurs obstacles (1,6 m) : on traverse leur bord à pied ; de même les gravats des éclats, les lèvres des failles et la pierre fendue débordent un peu leur obstacle ; (3) la gorge n'est pas creusée par le relief : les piles du pont sont sous le sol, on ne voit que sa chaussée, ses parapets et ses pylônes au-dessus du creux sombre ; (4) les tours sont tassées d'un quart (pierres et rondins un peu écrasés) ; (5) les maisons du kit n'ont pas de fenêtres allumées la nuit (elles gardent leur lanterne de porte), et leur porte peut ne pas être du côté d'où sortent leurs habitants (`TownRules.FacingOf`) ; (6) le wagonnet de Tripo a des roues de charrette et deux brancards ; (7) `FrameOf`, `KeepClear` et la géométrie des lacets existent aussi dans le kit de la vallée (V3.15.4, pas encore fusionné) : à mettre en commun quand les deux seront dans `main`.

## Créatures des donjons (V3.18, 11 décembre 2026)

Décision de Damien du 11 décembre 2026 : au moins huit sortes de monstres par donjon, avec de nouvelles créatures ([MONDE.md](MONDE.md#créatures-des-donjons--huit-sortes-au-moins-par-donjon-v318)). **Rien n'est vu dans Unity depuis le cloud** : ce qui suit est écrit, compilé (`EdS.Unity.CompileCheck`) et testé hors Unity ; à vérifier en jeu.

- **Un modèle par espèce, pris par son nom** : `StyleLook.Dress` charge `Resources/Donjons/Creatures/<nom>` (`DungeonCreatures.ModelOf` : `gisant_releve`, `chauve_souris`, `salamandre`, `crabe_des_roches`, `crapaud_buffle`, `molosse`, `brute`, `alchimiste`, `noye_revenu`, `mineur_revenu`, `chantre_revenu`, `copiste_revenu`, `chapelain_revenu`, `rampant`, `fossoyeur_revenu`, `feu_follet`, `eclat_vivant`, `traqueur_de_l_envers`, `eveille_perdu`). Un fichier de ce nom posé plus tard est pris sans changer le code ; il regarde vers +Z, est mis à la hauteur de l'espèce et joue ses propres prises (jamais celles du loup).
- **Le gisant relevé** (essai de qualité, seul modèle fait) : `gisant_releve.fbx` (19 976 triangles, 41 os, 1,95 m), `gisant_releve_couleur.jpg` et `gisant_releve_normale.png` (1 024 px). Chaîne complète chez Tripo : modèle texturé d'après une description (20 crédits), squelette bipède (25), cinq animations (10 chacune : attente, marche, attaque, coup reçu, chute). Fini par `scripts/atelier/donjons/finir_creatures.py` : quatre prises « Idle » (8 s), « Walk » (2,3 s, **rendue sur place** : celle de Tripo avançait), « Attack » (2,2 s, fenêtre du coup) et « Death » (2,4 s), à 30 images par seconde ; tourné vers l'avant, pieds au sol. **Le coup reçu de Tripo est écarté** : c'est une longue pose de blessé à genoux (14 s), pas un sursaut (10 crédits sans usage, notés). Planche de contrôle : [creature_gisant_releve.jpg](cartes/creature_gisant_releve.jpg) (attente, marche, attaque, mort). Statue de pierre : pas de rendu d'écho, pas de voix.
- **Après la mise à jour** : relancer **Éclats du Seuil → Préparer l'essai de style** : `EdsStyle.DungeonCreaturePieces` passe le FBX en animations « Legacy » (boucle pour l'attente et la marche) et fait sa matière de ses deux textures, comme pour le rat et les créatures de cristal. Sans cela, le gisant reste immobile.
- **Replis des autres espèces** (`DungeonCreatures.All`) : **corps humain** pour les bandits (brute, alchimiste : personnage « bandit »), les moines revenus (robe du clergé, rendu d'écho gris-bleu), les autres revenus (noyé, mineur, fossoyeur : rendu d'écho revenu) et l'Éveillé perdu (en armes, rendu de faille violet) ; **loup à la taille et à la teinte de l'espèce** pour les bêtes (chauve-souris 0,45 m, salamandre 0,85 m depuis la V3.18.1, crabe 0,5 m, crapaud 0,45 m, molosse 0,8 m, rampant 0,4 m avec rendu d'écho, traqueur 0,9 m avec rendu de faille) ; **boule de lumière** faite par le code pour le feu follet (bleu pâle) et l'éclat vivant (violet) : sphère de 0,5 à 0,6 m à hauteur de poitrine, avec sa lueur (`DungeonCreatureLook.Orb`), jamais un corps. Seuls le molosse, le traqueur et les corps humains gardent une voix.
- **Matières partagées** (relecture indépendante de la PR #364) : aucune matière par créature. Le loup de repli prend une copie teintée par espèce et par matière d'origine (`DungeonCreatureLook.Tint`, par `StyleLook.Retint`) ; les boules de lumière une matière par couleur d'espèce ; toutes sont rendues quand la vue du combat est refaite (`DungeonCreatureLook.Release`).
- **Noms** (`DisplayNames`) : celui de l'espèce, ou celui du lieu pour les bandits (« Brute des contrebandiers », « Molosse des pilleurs d'épaves ») ; les 38 attaques ont leur nom.
- **Crédits Tripo** (`scripts/atelier/donjons/depenses.json`, relevés par tâche) : **95 dépensés sur 160**, il en reste 65. **Estimation pour les autres** (`modeles.json`, prix constatés : modèle 20, squelette 25, animation 10) : 1 160 crédits pour 17 modèles ; c'est une dépense, à valider par Damien.
- **Atelier** (`scripts/atelier/donjons/`) : `modeles.json` (18 fiches D01 à D18 : description, squelette, prises), `tripo_creatures.py` (génération, contrôle gratuit, squelette, animations ; plafond `BUDGET` obligatoire, solde relu avant chaque commande, clé lue hors du dépôt), `finir_creatures.py` (Blender), `mesures.json`, `depenses.json`.
- **Limites** : animations « Legacy » jouées par le composant `Animation` comme les autres créatures (pas de mélange entre marche et attaque) ; la mort fait tomber le gisant d'environ 1,5 m sur le côté ; sa texture est une pierre claire, sans lueur bleue (à juger en jeu, dans la pénombre de la crypte) ; la boule de lumière n'a pas d'animation.

## Modèles des créatures et des chefs des donjons (V3.18.1, 12 décembre 2026)

Décisions de Damien du 12 décembre 2026 (0 h 25 et 0 h 27, crédits Tripo rechargés) : faire **les modèles des dix-sept autres créatures** et **les modèles propres des chefs des donjons**. Affichage seulement : aucune règle, aucune donnée de combat, aucun nom, aucun format ne change. **Rien n'est vu dans Unity depuis le cloud** : les modèles sont contrôlés sur des rendus Blender (une planche par modèle, `docs/cartes/creature_<nom>.jpg` : six poses de chaque prise), le code est compilé (`EdS.Unity.CompileCheck`) et testé hors Unity (`V3181ModelesTests`).

- **Après la mise à jour** : relancer **Éclats du Seuil → Préparer l'essai de style**. `EdsStyle.DungeonCreaturePieces` passe les 30 FBX (18 espèces, 12 chefs) en animations « Legacy » et fait leur matière ; sans cela, ils restent immobiles ou sans texture.
- **Les dix-sept créatures** (`Resources/Donjons/Creatures/<nom>`, 1205 crédits) : chaque espèce a maintenant son modèle, sauf le feu follet, qui reste la boule de lumière du code. Les replis de la V3.18 (corps humain, loup teinté, boule de lumière) ne servent plus que si un fichier manque.

| Espèce | Modèle | Taille finie (largeur × longueur × hauteur) | Triangles | Os | Prises (attente, marche, attaque, mort) | Crédits |
|---|---|---|---|---|---|---|
| Chauve-souris des cavernes | `chauve_souris` | 0,67 × 0,54 × 0,45 m | 7961 | 5 | toutes écrites dans l'atelier | 20 |
| Salamandre des profondeurs | `salamandre` | 1,13 × 1,32 × 0,85 m | 11985 | 28 | marche de Tripo ; attente, attaque et mort écrites dans l'atelier | 75 |
| Crabe des roches | `crabe_des_roches` | 0,93 × 0,62 × 0,5 m | 12000 | 29 | marche de Tripo ; attente, attaque et mort écrites dans l'atelier | 55 |
| Crapaud-buffle | `crapaud_buffle` | 0,48 × 0,5 × 0,45 m | 9992 | 40 | marche de Tripo ; attente, attaque et mort écrites dans l'atelier | 55 |
| Molosse | `molosse` | 0,45 × 1,26 × 0,8 m | 11992 | 22 | marche de Tripo ; attente, attaque et mort écrites dans l'atelier | 55 |
| Brute | `brute` | 2,27 × 0,84 × 1,95 m | 19928 | 41 | toutes de Tripo | 85 |
| Alchimiste | `alchimiste` | 1,84 × 0,39 × 1,75 m | 19947 | 41 | toutes de Tripo | 95 |
| Noyé revenu | `noye_revenu` | 1,84 × 0,49 × 1,8 m | 19941 | 41 | toutes de Tripo | 85 |
| Mineur revenu | `mineur_revenu` | 1,51 × 0,55 × 1,75 m | 19940 | 41 | toutes de Tripo | 85 |
| Chantre revenu | `chantre_revenu` | 1,76 × 0,41 × 1,75 m | 19984 | 41 | toutes de Tripo | 95 |
| Copiste revenu | `copiste_revenu` | 1,67 × 0,57 × 1,75 m | 19972 | 41 | toutes de Tripo | 95 |
| Chapelain revenu | `chapelain_revenu` | 1,86 × 0,41 × 1,9 m | 19984 | 41 | toutes de Tripo | 105 |
| Rampant de l'ossuaire | `rampant` | 0,46 × 0,87 × 0,4 m | 11911 | 55 | marche de Tripo ; attente, attaque et mort écrites dans l'atelier | 55 |
| Fossoyeur revenu | `fossoyeur_revenu` | 1,78 × 0,56 × 1,8 m | 19971 | 41 | toutes de Tripo | 85 |
| Éclat vivant | `eclat_vivant` | 0,49 × 0,49 × 0,6 m | 5738 | 1 | toutes écrites dans l'atelier | 20 |
| Traqueur de l'Envers | `traqueur_de_l_envers` | 0,54 × 1,35 × 0,9 m | 11998 | 40 | marche de Tripo ; attente, attaque et mort écrites dans l'atelier | 55 |
| Éveillé perdu | `eveille_perdu` | 1,81 × 0,43 × 1,85 m | 19974 | 41 | toutes de Tripo | 85 |

- **Les chefs** (`Resources/Donjons/Creatures/Chefs/<nom>`, 860 crédits) : les sept donjons ont treize chefs (un par zone). Douze reçoivent un modèle ; le treizième, le **veilleur des éclats**, a le sien depuis la V2.50b (`Galeries/Creatures/veilleur_cristal`). Toutes les formes d'un chef (« furieux », « courroucé », « déchiré »…) prennent le même modèle. Fiches (silhouette, matières, taille, signature) : `scripts/atelier/donjons/modeles.json`, codes C01 à C13.

| Chef (donjon) | Modèle | Signature | Corps | Taille finie | Triangles | Os | Prises | Crédits |
|---|---|---|---|---|---|---|---|---|
| Gardien de la grotte (Grotte de la cascade) | `Chefs/gardien_de_la_grotte` | dos bossu couvert de mousse et de petits cristaux bleus, œil blanc | à quatre pattes | 1,14 × 2,46 × 1,9 m | 15796 | 33 | marche de Tripo ; attente, attaque et mort écrites dans l'atelier | 55 |
| Chef des pilleurs (Mines, galeries) | `Chefs/chef_des_pilleurs` | cuirasse cabossée sur gambison rouge, fourrure de loup, lanterne de mineur à la ceinture | debout | 1,97 × 0,66 × 2,0 m | 23980 | 41 | toutes de Tripo | 85 |
| Bête des éboulis (Mines, filons) | `Chefs/bete_des_eboulis` | cuirasse de roche et de gravats sur le dos et le front, veines de minerai roux | à quatre pattes | 1,44 × 2,98 × 2,0 m | 15984 | 33 | marche de Tripo ; attente, attaque et mort écrites dans l'atelier | 55 |
| Gardien des cristaux (Mines, cœur de cristal) | `Chefs/gardien_des_cristaux` | crête de hauts cristaux bleu pâle le long de l'échine | à quatre pattes | 0,82 × 2,19 × 1,4 m | 15983 | 34 | marche de Tripo ; attente, attaque et mort écrites dans l'atelier | 55 |
| Gardien de l'ossuaire (Crypte de l'abbaye) | `Chefs/gardien_de_l_ossuaire` | armure d'ossements : cage thoracique en plastron, crânes aux épaules | debout | 2,26 × 0,61 × 2,1 m | 23890 | 41 | toutes de Tripo | 85 |
| Abbé sans repos (Crypte de l'abbaye, tombeau) | `Chefs/abbe_sans_repos` | mitre fendue blanc et or, chasuble pourpre brodée d'or, croix pectorale | debout | 1,83 × 0,41 × 2,05 m | 23967 | 41 | toutes de Tripo | 105 |
| Sacristain (Crypte de la chapelle) | `Chefs/sacristain` | grand trousseau de clés, éteignoir et cierges à la ceinture | debout | 1,86 × 0,53 × 1,8 m | 23965 | 41 | toutes de Tripo | 85 |
| Passeur des contrebandiers (Égouts, collecteur) | `Chefs/passeur_des_contrebandiers` | chapeau ciré à large bord, cuissardes, rouleau de corde dans le dos | debout | 1,8 × 0,88 × 1,9 m | 23980 | 41 | toutes de Tripo | 85 |
| Bête de la citerne (Égouts, citerne) | `Chefs/bete_de_la_citerne` | collier de fer rompu et chaîne, poil trempé verdâtre | à quatre pattes | 0,83 × 2,19 × 1,35 m | 15967 | 34 | marche de Tripo ; attente, attaque et mort écrites dans l'atelier | 55 |
| Ours des éclats (Galeries du Seuil) | `Chefs/ours_des_eclats` | gros éclats violets jaillissant du dos et des épaules, demi-masque de cristal | à quatre pattes | 1,3 × 2,69 × 2,0 m | 15958 | 43 | marche de Tripo ; attente, attaque et mort écrites dans l'atelier | 55 |
| Capitaine des pilleurs (Grottes noyées, bassins) | `Chefs/capitaine_des_pilleurs` | manteau de mer bleu passé, écharpe rouge, épaulière couverte de bernacles | debout | 1,72 × 0,5 × 1,9 m | 23972 | 41 | toutes de Tripo | 85 |
| Écho de l'épave (Grottes noyées, épaves) | `Chefs/echo_de_l_epave` | filet de pêche, varech et bernacles sur le dos | à quatre pattes | 0,94 × 2,15 × 1,35 m | 15960 | 38 | marche de Tripo ; attente, attaque et mort écrites dans l'atelier | 55 |

- **Branchement** (`src/EdS.Runtime/DungeonChiefs.cs`, `DungeonCreatures.cs`) : `DungeonCreatures.Of(id)` est la question que pose le rendu (`StyleLook.Dress`) ; elle rend l'espèce (`SpeciesOf`), sinon le chef dont l'identifiant est une forme (`DungeonChiefs.Of` : l'identifiant de la première forme, seul ou suivi de « _ »). Le chef n'apporte que son modèle (`Chefs/<nom>`) et sa hauteur. Tout le reste d'un chef se demande comme avant, à `SpeciesOf`, qui ne rend jamais un chef : nom affiché (`DisplayNames`), rendu d'écho (`EchoLooks` : les loups-échos et les moines revenus gardent leur rendu de fantôme par-dessus le modèle ; un bandit ou un ours seulement s'il a déjà été tué), voix, place du catalogue. **Sans le fichier, rien ne change** : l'ours, le loup-écho, le bandit ou le moine d'avant, à sa taille d'avant.
- **Hauteur** (`StyleLook.Dress`, une ligne) : un modèle des donjons garde la hauteur de sa fiche ; la brute, l'alchimiste et les chefs des bandits ne prennent plus celle du personnage « bandit » du catalogue.
- **Chaîne** (`scripts/atelier/donjons/`) : `tripo_creatures.py` (modèle 20 crédits, contrôle gratuit, squelette 25, animation 10 ; les squelettes à quatre et six pattes demandent `RIG_VERSION=v2.5-20260210`, sans quoi la tâche échoue sans rien coûter) ; `finir_creatures.py` (Blender) ; `planche_creatures.py` (planches). **Tripo ne donne qu'une marche aux bêtes** (un seul préréglage pour quatre ou six pattes, aucun pour des ailes) : leur attente (souffle, tête qui regarde), leur attaque (recul puis détente, 0,9 s) et leur mort (sur le flanc ; sur le dos pour le crabe, le crapaud et la salamandre) sont **écrites dans l'atelier** sur le squelette de Tripo (fiche : « procedural »). La **chauve-souris** n'a pas de squelette chez Tripo : cinq os posés dans Blender (corps, deux ailes de deux segments), quatre prises en vol à 1,2 m du sol (battement, piqué, chute). L'**éclat vivant** : un os, il flotte à 0,7 m, darde, tombe. Le préréglage « hurt » n'est payé pour aucun modèle.
- **Prises des corps debout** : attente 8 s, marche 2,3 s rendue sur place, attaque (coup de taille, fenêtre de 2,2 s), chute 2,4 s. Trois attaques refaites : le « tir » de Tripo est un tir à genoux au fusil après un bond de côté ; l'alchimiste **lance** (préréglage « pitch_baseball », 2,6 s), le copiste et le chantre **jettent un sort** (« cast_a_spell », 3 s).
- **Tailles** : la hauteur de chaque modèle est celle de son espèce. Deux espèces changent de hauteur, pour que le modèle soit à l'échelle du héros : la **chauve-souris** passe de 0,3 à 0,45 m (ailes relevées comprises : 67 cm d'envergure) et la **salamandre** de 0,55 à 0,85 m (1,3 m de long). Les chefs : 1,8 à 2,1 m debout, 1,35 à 2 m à quatre pattes (l'ours d'avant faisait 1,6 m, le loup-écho 0,95 m).
- **Poids** : 18 + 12 FBX de 0,6 à 4 Mo, textures de 1 024 px (couleur JPEG, relief PNG) ; 119 Mo de plus dans le dépôt, versionnés comme le gisant (sans LFS). Au plus 20 000 triangles et 55 os pour une créature, 24 000 triangles et 43 os pour un chef.
- **Crédits Tripo** (`depenses.json`, bloc « v3181 », relevés par tâche) : **2 065 crédits sur le plafond de 2 400** ; solde avant 3 065, **après 1 000**. Dont six essais refaits (100 crédits) : salamandre (la première ressemblait à un axolotl rose), chapelain et abbé (robes jusqu'au sol, qu'un squelette déforme : refaites coupées au genou), trois attaques.
- **Limites** : rien n'est vu dans Unity ; les prises écrites dans l'atelier sont simples (les pattes ne suivent pas le sol pendant la détente de l'attaque) ; le squelette de Tripo du rampant et du crabe est approximatif (leur marche est à juger en jeu) ; la mort des corps debout les fait tomber à environ 1,5 m sur le côté, comme le gisant ; les revenus et les loups-échos portent le rendu de fantôme par-dessus leur modèle (leur texture se voit peu : c'est la silhouette qui compte) ; la chauve-souris et l'éclat vivant volent par leurs prises : leur barre de vie reste à la hauteur d'un corps au sol.

## La passe son des Vallons (chantier V2.54 « son », 27 novembre 2026)

Détail, inventaire, liste des fichiers à produire et chiffrage : [SONS.md](SONS.md).

- **Sans rien déposer**, le jeu sonne : nappes de synthèse des milieux (marais, grotte, égouts, galeries, grottes noyées, Envers, sous l'eau, rafales du col), pas selon le sol (herbe, gravier, feuilles, plancher, pierre, eau, neige, boue), coups, blocage, parade, mort, élan, sort, pièces, potion, récolte, enclume, héros blessé, coffre ouvert, porte passée, plongée et remontée. Un fichier déposé dans `Assets/Style/…/PasseSon` (nom donné par SONS.md) remplace le son de synthèse après **Éclats du Seuil → Préparer l'essai de style**.
- **Musique d'un lieu et d'un moment** : chaque souterrain et l'Envers ont la leur, l'exploration a une version de nuit et une d'hiver, le combat sous terre la sienne ; sans le fichier, le repli (galeries → grottes → crypte → exploration ; Envers → Seuil). Fondus : 1 s vers le combat, 4 s pour en sortir, 5 s pour l'Envers.
- **Réglages (pause)** : nouvelle ligne **Volume** : − / nom du canal / + ; un clic sur le nom passe de la musique à l'ambiance, aux effets, à l'interface. Gardé d'une partie à l'autre.
- **PC modeste** : au plus 24 bruitages à la fois (16 sur téléphone) ; les pas cèdent avant les coups, la mort et les portes passent toujours.

Décisions de Damien du 27 novembre 2026 : génération par IA validée (~32 $, comptes créés par Damien), volumes par défaut 70/80/90/80 validés (le jeu sonne comme avant à ces valeurs), recommandations sur les souterrains, le marais, le col et les sorts gardées. Mode d'emploi et prompts à copier : [SONS.md](SONS.md) sections 4 et 5.

Ce que tu vérifies : marcher du pré à la forêt, au col, aux pilotis du marais, puis descendre aux égouts, à la grotte de la cascade, aux galeries et aux grottes noyées (plonger) et passer dans l'Envers : la musique et la nappe changent en fondu, sans coupure ; les pas changent de sol ; un combat sous terre a sa musique ; ouvrir un coffre ; régler chaque volume à 0 puis à 100 %.

## Défauts des kits récents (branche `v2.55-defauts`, 27 novembre 2026)

Contrôlés sur des rendus Blender (Workbench, sans écran : face, côté, dessus, oblique), sans dépense Tripo :

- **Éclat noir** (`Envers/eclat_noir`) : pas couché mais trapu chez Tripo ; mis aux côtés de sa fiche, 1,5 × 1,5 × 3 m (`finir_envers.py`, `ETIRER`).
- **Ancre de l'épave** (`Noyees/ancre_noyee`) : penchée à ~45° ; redressée par calcul (`finir_noyees.py`, `REDRESSER`), 2,26 × 0,61 × 3 m. L'ancre et le repaire sont occulteurs (`DrownedLooks.Occludes`).
- **Gouffre des galeries** : le modèle est un bloc plein de 8 m qui bouchait le creux ; il n'est plus chargé (`GalleryLooks.ModelFor(Chasm)` nul) : fond, parois, lueur et lèvres procéduraux.
- **Golem de cristal** et **spectre reflet** : animations faites dans Blender par script sur leur squelette Tripo (`atelier/eds_marche_procedurale.py`) : marche lourde et attente du golem ; bras et traîne de la robe qui ondulent pour le spectre, qui flotte toujours par le code (`EnversFloat`). Prises « Walk » et « Idle », importées en « Legacy » comme les autres créatures (`CreatureWalks` vrai). Après la mise à jour, relancer **Éclats du Seuil → Préparer l'essai de style** pour que les deux FBX passent en « Legacy ».

## Kit du héros : cape, armes et boucliers (V3.15.3, 11 décembre 2026)

Décision de Damien du 10 décembre 2026 : « modèles Tripo… du héros (cape, armes) » ; reprise du 11 décembre (« si des trucs déjà faits sont à refaire, n'hésite pas ») : cape refaite, épée, écu et pavois ajoutés. Affichage seulement : aucune règle de jeu, aucune donnée de combat, aucune statistique ne change. Images de contrôle (Blender) : [planche](cartes/kit_heros_planche.jpg), [versions légères](cartes/kit_heros_leger.jpg), mannequins équipés de [face](cartes/kit_heros_equipe.jpg) et de [dos](cartes/kit_heros_equipe_dos.jpg) (des mannequins de formes simples : le modèle du héros n'est pas dans le dépôt).

- **Avant** : la masse, la hache et l'épée étaient des modèles de tiers (5e vague : Poly Haven, Sketchfab), le marteau celui de la forge, la cape une demi-cape de Sketchfab (jamais sur téléphone) ou une planche rouge ; tout bouclier montrait l'écu du paladin ou des boîtes. Tout cela reste le **repli**.
- **Modèles** (`unity/Assets/EdS/Modeles/Resources/Heros/`, 9 générations Tripo, **180 crédits**, finis dans Blender par `scripts/atelier/heros/finir_heros.py`) : un seul maillage, une matière, textures de 1 024 px (`<nom>_couleur.jpg`, `<nom>_normale.png`), masque de 512 px `<nom>_metal.png` pour l'acier (métal dans le rouge, lissé dans l'alpha ; pas pour la cape), et une **version légère** `<nom>_leger.fbx` (40 % des triangles, mêmes textures).

| Modèle | Taille finie (largeur × épaisseur × hauteur) | Triangles (plein / léger) | Pivot |
| --- | --- | --- | --- |
| `cape_heros` | 0,60 × 0,35 × 1,12 m | 4 994 / 1 998 | haut du col, sur l'axe du cou |
| `masse_heros` | 0,22 × 0,22 × 0,75 m | 3 000 / 1 200 | la prise, à 17 % de la hauteur depuis le pommeau |
| `hache_heros` | 0,09 × 0,26 × 0,72 m | 2 999 / 1 199 | la prise (17 %), le fer vers l'avant |
| `marteau_heros` | 0,14 × 0,37 × 0,80 m | 2 988 / 1 195 | la prise (16 %), la table vers l'avant |
| `epee_heros` | 0,06 × 0,20 × 1,00 m | 3 000 / 1 200 | la prise (10 %), la pointe en haut |
| `rondache_heros` | 0,62 × 0,11 × 0,62 m | 2 990 / 1 196 | centre du dos, la face vers l'avant |
| `ecu_heros` | 0,55 × 0,20 × 0,78 m | 2 995 / 1 198 | centre du dos de la planche (galbé) |
| `pavois_heros` | 0,60 × 0,25 × 1,12 m | 2 995 / 1 198 | centre du dos de la planche (galbé) |

- **La cape** : la première génération (un manteau fermé à emmanchures, coupé dans Blender) est abandonnée. La seconde est un vrai pan de drap pendu à son col, deux agrafes de bronze, plis verticaux, galon doré, en volume fermé (pas d'envers à doubler, aucune matière à deux faces). Blender la resserre à 88 % en largeur (60 cm, un peu plus que les épaules) et lui donne son **écart au dos** (`HeroKit.CloakGapAt`, « profil » de la fiche) : l'envers est à 6 cm de l'axe du cou au col, 10 cm aux omoplates, 15 cm aux reins, 28 cm à l'ourlet : elle tombe en s'éloignant des jambes.
- **Les autres** : la rondache est venue en tambour (45 cm d'épaisseur) ; son corps est ramené à 4,5 cm, la face, l'umbo et le cerclage gardés. Armes, écu et pavois sont tels que reçus (redressés, mis à l'échelle par leur hauteur) ; l'écu et le pavois gardent leur galbe.
- **Allégement** : les modèles sont allégés d'abord, soudés ensuite. Soudés d'abord (première livraison), l'allégement faisait glisser la texture d'un îlot d'UV sur l'autre (le chevron de l'écu partait en éclats, la peinture de la rondache légère bavait) : les cinq premiers modèles ont été refinis ainsi.
- **Règles pures** (`src/EdS.Runtime/HeroKit.cs`, testées par `V3153HerosTests`) : `WeaponModel` (masse et fléau, hache, marteau, épée), `ShieldModel` (rondache, écu, pavois), `ReplacesBodyShield` (le paladin garde son écu, une rondache ou un pavois le remplace), `ResourceFor` (téléphone : version légère), `TriangleBudget` (héros tout équipé : 10 989 triangles sur PC, 4 396 sur téléphone), `CloakScale` (à l'échelle du corps, entre 0,75 et 1,3), `CloakGapAt`, `CloakLift`, `CloakTilt`, `CloakFollow` (la cape se lève de 4,5° par m/s d'allure, 24° au plus, et frémit ; jamais vers l'avant), `ShieldScale`, `RarityTint` (45 % de la teinte de la rareté sur la laine, 30 % sur l'acier et le bois ; rien pour un objet commun).
- **Pose** (`unity/Assets/EdS/Game/GearLook.Heros.cs`, appelée d'abord par `GearLook`) :
  - **arme** (`KitWeapon`) : à sa taille réelle, pivot sur l'os de la main droite, manche dressé comme les armes de la 5e vague (`HeroKit.WeaponYaw` règle le lacet). Le paladin de Mixamo garde sa propre épée (dans son modèle, animée avec lui) : l'épée du kit sert aux autres corps ;
  - **cape** (`KitCloak`) : le col à l'os du cou (Mixamo « Neck », Quaternius « neck » ; sinon 17 cm au-dessus de l'os du haut du dos), tournée comme le corps (pas comme l'os), enfant de l'os du dos. Sur PC, `CapeSway` la lève quand le héros avance ; sur téléphone elle est immobile (aucun script par image) ;
  - **bouclier** (`KitShield`) : le centre de son dos à 55 % de l'avant-bras gauche, la face vers l'extérieur ; pour une rondache ou un pavois, le bouclier du paladin (un écu) est caché (V3.23.18 : [un seul bouclier](#un-seul-bouclier-sur-le-héros-v32318)) ;
  - **corps simple** (capsule, sans modèle) : places fixes (`SimpleGrip`, `SimpleCollar`, `SimpleShield`).
- **Repli** : un modèle absent, ou sans matières (« Préparer l'essai de style » pas refait : `SpaceView.Dressed`), n'est pas posé ; l'habit d'avant le remplace, pièce par pièce. Chaque modèle est cherché une seule fois, l'échec retenu aussi (un avertissement, pas un par changement d'équipement), jusqu'au prochain changement de zone, où ce cache est vidé avec ceux des dessous (`SpaceView.ForgetZoneModels`). Un corps à squelette dont l'os du haut du dos n'est pas reconnu garde la cape d'avant ; si ses rendus ne se mesurent pas, la cape du kit garde l'échelle 1. La décision « bouclier du kit ou non » est la règle pure `HeroKit.UsesKitShield`.
- **Matières** (menu « Préparer l'essai de style », `EdsStyle.Heros.cs`) : une matière URP par modèle comme les autres kits de l'atelier (`OwnMaterial`) ; la version légère prend la matière de la pleine ; le masque `_metal` est importé sans correction de couleur et posé en « Metallic Map » (lissé au plus 0,8).
- **Coût** : 39 fichiers, 13 Mo dans le dépôt. Sur téléphone : 4 396 triangles au plus pour le héros équipé, pas de `CapeSway`.

Ce que tu vérifies (V3.15.3) : refaire « Préparer l'essai de style » (la note « Kit du héros : 16 modèles » apparaît) ; porter la cape de laine (un pan rouge à galon doré dans le dos, agrafé aux épaules, qui se lève en courant et retombe à l'arrêt, sans que les jambes le traversent) ; porter la hachette du bûcheron, la masse du bourg, le marteau du carrier (l'arme dans la main droite, tête en haut) ; avec un héros fait au créateur, l'épée du kit ; porter la targe d'osier (rondache), le pavois du moulin, et un écu avec un héros fait au créateur (bouclier au bras gauche, face vers l'extérieur) ; un objet rare prend un reflet de la couleur de sa rareté.

**Limites** : rien de cela n'a été vu dans Unity (session sans éditeur) : seuls le code compilé contre les bouchons, les règles pures et les rendus Blender sont vérifiés. À regarder en premier à l'écran : l'orientation de l'arme dans la main (elle suit la convention des armes de la 5e vague, sur l'os de la main), la hauteur du col de la cape et son écart au dos (`CollarAboveBack`, `CloakBack`), le côté et l'inclinaison du bouclier, le pavois (1,12 m) qui peut toucher le sol ou la jambe selon la pose du bras. La cape est un maillage rigide : elle se lève en course, mais ne se plie pas ; son écart aux jambes est calculé pour un corps de 1,80 m, pas vérifié sur les animations. Les compagnons et les PNJ ne portent pas le kit.

## Collections, livre des exploits et sacs (V3.17, 11 décembre 2026)

- **Journal (J), quatrième onglet « Collections »** (`AdventureBook.Collections.cs`, aucune touche de plus) : cinq parties : **livre des
  exploits** (score, hauts faits obtenus sur le total, prochain palier, apparences débloquées et places de personnage offertes ; hauts faits
  par pages de sept, thème, nom, texte ou indice flou pour un caché « ??? », points, avancement « 37 / 100 » avec sa barre, récompense),
  **bestiaire** (trente-sept fiches par pages de dix-huit, « ??? » jamais vaincue ; victoires, lieu de vie, histoire, points faibles et butin révélés aux paliers,
  bonus contre l'espèce et prochain palier), **titres** (tous les titres gagnés : guilde, « As des Trois Feux », fêtes, collections ;
  Afficher / Retirer, un seul affiché), **bibliothèque** (livres lus et pages, « Lire » pour un livre qu'on a sur soi), **trophées** (gagnés
  ou non, à exposer dans la maison avec H). Un point « • » sur l'onglet signale un haut fait nouveau.
- **Notifications** : chaque annonce des collections passe par les messages du jeu ; un haut fait joue la fanfare des quêtes et écrit son
  nom en or au-dessus du héros (`EdsGame`, compteur `ExploitsAnnounced`).
- **Sacs** : clic sur un sac de l'inventaire pour le porter, sur un livre pour le lire ; quatre places de sacs sous l'inventaire (clic : ôter
  le sac) ; l'inventaire agrandi se feuillette par pages de 24 cases (personnage et boutique).
- **Trophées dans la maison** : les pièces `item.trophee_…` se posent comme les autres meubles ; elles prennent le modèle du socle du Trophée
  des Trois Bornes (`LotCModels`, C_BU_GS_A08) en attendant leurs propres modèles.
- Rien de cela n'a été vu dans Unity depuis le cloud : les scripts compilent contre `tests/EdS.Unity.CompileCheck` ; mise en page à vérifier
  à l'essai.

## Réglages et défauts (V3.16, 11 décembre 2026)

Défauts encore ouverts de l'[essai complet du 10 décembre](ESSAI_COMPLET_2026-12-10.md) et de l'[essai joué du 10 décembre, soir](ESSAI_JOUE_2026-12-10_SOIR.md) (PR #362). Rien n'a été vu dans Unity depuis le cloud : chaque point est **à vérifier à l'essai**. Règles de jeu : [MONDE.md](MONDE.md#réglages-et-défauts-des-vallons-v316-11-décembre-2026).

- **Repos hors combat** (V3.16.1) : au repos et blessé, la barre de vie dit « VIE 145 / 280 · repos » et luit doucement (battement de 2 s vers un rouge plus clair) (`HudView.Player`).
- **Niveau des lieux** (V3.16.2) : bandeau du lieu, colonne du voyage rapide (`AdventureSession.TravelLabel`) et noms des lieux sur la grande carte (« Ruines · 6+ », `PlaceLevels`).
- **Bord du monde** (défaut 17) : la vue d'un PC complet porte à 6 km, le terrain de la région s'arrêtait à son bord (4 × 3 km) : depuis la lisière des terres grises, la fin du sol, puis le vide sous la ligne d'horizon, lu comme un plan d'eau. Un **tablier** (`WorldApron`, testé dans le cœur ; `CellStreamView.Apron`) prolonge le sol tout autour de la région, de son bord (mêmes points que le terrain lointain, 0,3 m plus bas, 2 m de recouvrement) jusqu'à 600 m au-delà de la vue de la machine, en montant doucement de 12 m ; même matière que le terrain, sans ombre ; la brume l'efface au loin.
- **Neige des hauteurs** (défaut 6) : la couche de neige (`Neige.shader`) renvoie moins de lumière (elle dépassait le blanc de l'écran au soleil), a des ombres bleutées, marque le relief par la pente et a un grain doux ; elle ne dépasse jamais le blanc de l'écran. Sous la neige, l'herbe et le feuillage (`Herbe.shader`, `Feuillage.shader`) sont givrés, ternes et pâlis, faces dressées comprises (avant, seules les faces tournées vers le haut blanchissaient : touffes et fougères d'un vert vif sur la neige).
- **Place du marché vide une quinzaine de secondes** (défaut 4) : le Bourg se pose par lots après le chargement, les plus proches de la caméra d'abord : les centaines de pavés, bordures et rues autour du joueur passaient avant les maisons. L'ordre est maintenant **pondéré** (`BourgBuild.Weight`, `BourgBuild.Order` avec poids) : une pièce haute (3,5 m et plus : maisons, murs, tours, portes, église, halle) compte comme trois fois plus proche, une pièce plate (moins de 0,5 m) comme deux fois plus loin ; et tant qu'un bâtiment reste à poser à moins de 70 m de la caméra, le budget de l'image passe de 2 à 12 ms (`BourgBuild.Budget`).
- **Caméra cachée par le décor** (défaut 8, et défaut 8 de l'essai du soir) : (1) contre un mur, quand la montée de la vue ne suffit pas, la vue **tourne autour du héros** vers un côté libre (±15° par pas, au plus 60°, `CameraRules.SwingYaw`), en douceur, et revient à l'orientation du joueur une fois le mur passé ; les déplacements suivent l'orientation montrée (`CameraRig.Yaw`) ; (2) tous les arbres des bois et des grandes forêts sous la fenêtre (et plus seulement ceux de la lisière) sont coupés quand ils cachent le héros ; (3) les étals, charrettes et chariots du Bourg passent en fondu quand ils le cachent (`BourgModels.Occludes`).
- **Voyage rapide de 6 à 9 s** (défaut 9 de l'essai du soir : « presque tout pour les créatures », 5,7 et 8,4 s) : sous l'écran de chargement, seuls les corps des combattants à moins de 50 m du personnage (et au moins les 8 plus proches) se construisent, les plus proches d'abord (`BodyBuild.AtLoad`) ; les autres viennent ensuite, dans un budget de 4 ms par image, au moins un par image (`ArenaView.Discover`, qui faisait déjà les corps des créatures arrivées en route, et les fait désormais les plus proches d'abord, par lots). Le nombre de corps laissés pour après l'écran s'écrit dans le Player.log. À mesurer au prochain essai : la durée sous l'écran, et les images lentes juste après.


## Rares nommées et arène du camp (V3.22)

- **Panneau de l'arène** (`AdventureBook.Arena.cs`, `AdventureScreens.Panel.Arena`) : F près d'Edwige la Balafrée, dans la Fosse du camp
  (porte au camp des rôdeurs), l'ouvre comme le tableau de la guilde ; à gauche le nom de l'arène, le bilan (épreuves réussies, victoires), la
  manche en cours (Abandonner), le **tableau de chasse** des rares nommées (indice de la guilde, puis leur histoire une fois vaincues, huit
  par page) ; à droite les dix épreuves (genre, niveau, entrée, sablier, récompenses, classement personnel ; Entrer, ou Réclamer une
  récompense due ; grisé avec la raison) ; en bas Parler (son dialogue). Échap le ferme.
- **Ligne d'état** : pendant une manche, « Premier sang : vague 2 / 3 · 2 debout · 0 min 41 s / 4 min 00 s » (avant les autres invites) ;
  près d'Edwige, « F : la Fosse du camp (Edwige la Balafrée) ».
- **Rares et champions sans modèle nouveau** (`EdS.Runtime/RareLooks.cs`) : chacun prend le modèle de sa créature d'origine (le début de
  son identifiant : loup, sanglier, ours, bandit, rôdeur, écho, chien de cendre, salamandre, araignée de cristal), une hauteur propre pour les
  bêtes (Croc-d'Argent 1,3 m, Brise-Roc 2,3 m…), une teinte (une matière par créature : elles sont une ou deux à la fois) et son nom
  (`DisplayNames`). La Dame grise est une morte revenue (rendu d'écho gris-bleu).
- **Guilde** : un avis de chasse s'affiche « Avis de chasse » au tableau (au lieu de « Prime »).
- **Non vu sous Unity** : tout est compilé contre `tests/EdS.Unity.CompileCheck` depuis le cloud ; l'essai de Damien dira la place du
  panneau, la lisibilité des teintes et la porte de la Fosse.

## Forge poussée (V3.20)

Écran de la forge poussée ([MONDE.md](MONDE.md#forge-poussée--améliorations-pierres-runes-arme-légendaire-v320)). **Rien n'a été vu dans Unity**
(session sans éditeur) : le code est compilé contre les bouchons (`EdS.Unity.CompileCheck`) et les règles sont testées dans le cœur.

- **Entrée** : dans l'atelier (K), un bouton **« Forge poussée »** (à gauche de « Réparer ») apparaît à la forge de Maëlle, chez Ysarn
  (hautes pierres) et au cœur du Seuil ; il ouvre le panneau `AdventureScreens.Panel.Forge` (`AdventureBook.Upgrades.cs`,
  `EdsGame` prend la demande une fois). Le panneau se ferme de lui-même loin de ces lieux.
- **Trois colonnes** (comme le panneau de la maison) : les **pièces** (portées, puis du sac ; « Choisir ») ; la **pièce choisie**
  (amélioration, pierres, rune), son **amélioration** (« +3 → +4 · chance 90 % (base 90 %) · prix … », les matériaux avec ce que le
  sac en a, les **aides** avec − et +, et en rouge le risque : « au-delà de +7, un échec fait perdre un niveau ») ; à droite, les **pierres
  serties** (« Retirer · prix », « Briser »), les **pierres du sac** qui vont à la pièce (« Sertir »), la **rune gravée** (« Effacer ») et les
  **runes du sac** (« Graver », « Remplacer »). Une ligne en bas dit les runes actives et les accords atteints. Revue Codex de la
  PR #367 : les pierres et les runes du sac se **feuillettent** (flèches ‹ › et « 1 / n » sur la ligne de leur titre, dès qu'il y en a plus
  que de lignes : quatre pierres, trois runes), comme les pièces (« Suivantes ») ; règle pure `ForgePages` (pages, indices), testée contre
  le contenu livré (sept runes, jusqu'à dix sortes de pierres pour une bague ; trois emplacements et, depuis la V3.21.1, **quatre aides** (`ForgePages.AidRows` = 4 : flux, éclat de Seuil, braise, éclat d'Érance) tiennent sur leurs lignes : les lignes d'aide sont serrées (pas de 40 au lieu de 46) et l'avertissement rouge descend de 656 à 676 ; pas vu sous Unity).
- **La pièce choisie suit l'instance travaillée** (revue Codex de la PR #367, second tour) : après améliorer, sertir, retirer, graver ou
  effacer, l'écran garde l'instance que l'opération vient de travailler (`WorldSession.LastWorked`), retrouvée par son **identité**
  (`AdventureSession.Reselect`, règle pure `ForgeSelection.Find` ; place dans l'inventaire : `Inventory.Locate`) ; une opération refusée ne
  change rien et garde l'instance choisie. Jamais un autre exemplaire du même objet, même quand une pile de matériaux épuisée décale le sac
  (`[minerai ×2, épée A, épée B]` : après A, l'écran reste sur A, passée à la place 0). Si la pièce choisie n'est plus là, rien n'est choisi
  d'office à sa place (la première pièce ne l'est qu'à l'ouverture de l'écran).
- **Jamais de perte sans avertissement** : une amélioration qui peut faire perdre un niveau, briser une pierre, effacer ou remplacer une rune
  demandent un **second clic** (le bouton devient « Confirmer le risque » ou « Sûr ? » et l'avertissement s'affiche) ; le cœur refuse de
  toute façon une amélioration risquée non acceptée (`ForgeRefusal.RiskNotAccepted`).
  Revue Codex de la PR #367 (troisième tour) : la confirmation en attente est **liée à l'état exact présenté** (règle pure
  `ForgeConfirmation` : instance de la pièce par identité, niveau d'amélioration, pierre visée à sa place, rune gravée et rune qui la
  remplace, palier, chance, repli et aides de l'amélioration) ; le second clic ne confirme que si tout est identique, sinon il arme
  seulement. Elle tombe après toute opération (faite ou refusée), à tout changement de pièce, de page ou d'aides, et dès que la pièce
  présentée change : après « Retirer » la première pierre, la seconde, passée à la place 0, ne se brise jamais d'un seul clic.
- **Fiche d'objet** (`ItemComparison`) : « Amélioré +N : +X … », chaque pierre sertie, les emplacements libres, la rune (et « sans effet » si
  elle ne compte pas : même rune déjà active, ou plus de trois runes).
- **Messages** : réussite, échec (et ce qui revient), pose, retrait, gravure, refus (`text.ui.forge.*`, à relire par Damien).

Ce que tu vérifies : à la forge, K puis « Forge poussée » ; choisir l'épée portée, l'améliorer à +1 (or et minerai pris) ; sertir une pierre sur
un chef-d'œuvre ; chez Ysarn, graver une rune sur l'arme puis en graver une autre (second clic) ; voir la fiche de l'arme dans l'inventaire.

## Exploration récompensée (V3.19)

Ce que le cœur décide ([MONDE.md](MONDE.md#exploration-récompensée-v319-12-décembre-2026)) s'affiche par deux scripts, compilés en CI contre `tests/EdS.Unity.CompileCheck` ; **rien n'a été vu dans Unity** depuis le cloud (formes, tailles, couleurs et textes sont à juger à l'essai).

- **`ExplorationView.cs`** (créé par `EdsGame`, comme les caravanes) : d'après `AdventureSession.ExplorationMarks` (relues quatre fois par seconde au plus, à 70 m de la caméra), des **formes simples** posées sur le sol affiché (`StyleWorld.OnGround`), tournées d'un angle tiré de leur clé : **trésors** (coffre cerclé avec serrure dorée, couvercle levé une fois ouvert ; cache sous une dalle déplacée ; urne et son bouchon ; sac, bourse ; reliquaire), **pierres gravées** (stèle sur socle, signes dorés une fois lue), **éléments d'énigme** (levier abaissé quand il compte dans l'ordre ; dalle allumée ; pierre qui tourne d'un quart de face avec sa couronne ; mots et symboles sur de petites stèles, dorés quand ils sont choisis ou associés ; cloche ; brasero et sa flamme), **traces** (empreintes, branches cassées, tache de sang, poils, griffures sur un tronc, terre retournée) et **tanières**. Une marque n'est reconstruite que si son état change. Tailles et couleurs : `ExplorationLooks` (pur, testé).
- **Indications** (`EdsGame.AdventureHint`) : « F : ouvrir (Coffre de la lavandière) », « F : lire (Pierre des vergers) », « F : abaisser (Levier de la lune) », « F : tourner (Couronne d'or) », « F : examiner les traces », « F : fouiller la tanière »… ; sans rien d'autre à faire, la **ligne d'état** d'une énigme commencée tout près (« Leviers des ruines : 2 sur 4 », la phrase dite) ou l'**indice** d'un trésor caché (« Un collet rouillé pend à une branche basse… »). La touche d'action sans rien à portée **fouille les environs**, puis **creuse** avec une carte au trésor de la zone.
- **Carnet de l'explorateur** (`AdventureBook.Explorer.cs`) : bouton « Carnet » sur la page de la carte (L) ; par-dessus la carte peinte : rang et découvertes faites par genre, prochain rang, pistes en cours ; les **cartes au trésor** du sac, une par page : leur énigme et, pour une carte à dessin de la région où l'on est, **un morceau de la carte peinte** (`PaintedMap.Window`, 90 m autour du lieu, sans brouillard ni nom) avec une croix ; le **savoir des pierres**, une pierre lue par page.
- **Modèles 3D utiles** (à faire plus tard, sans crédits Tripo dépensés ici) : coffre de trésor (fermé, ouvert), cache sous dalle, urne, sac et bourse, reliquaire ; stèle gravée (une par époque si possible) ; levier de bronze ; dalle de bronze ; pierre levée tournante à couronne ; cloche suspendue, brasero ; empreintes (loup, ours, cerf, sanglier), branches cassées, griffures sur un tronc ; tanière et bauge. Les formes simples ont déjà leur taille (`ExplorationLooks.Size`).

## Les sept cloches à l'écran (V3.24.1)

Ce que le cœur décide ([MONDE.md](MONDE.md#les-sept-cloches-des-sept-couronnes-v3241-19-décembre-2026)) ; **rien n'a été vu dans l'éditeur
Unity** (session dans le nuage) : compilation contre `tests/EdS.Unity.CompileCheck` seulement, à essayer par Damien. Aucun modèle acheté.

- **`ExplorationView.cs`** : chaque cloche sous son **joug de bois** (deux poteaux, une traverse), en formes simples : épaule, robe, lèvre et
  battant ; perchée (clocher, branche), une corde pend jusqu'à la main ; endormie en **bronze vert-de-gris**, sonnée **dorée** et coiffée de
  sept fleurons d'or. Les sept sonnées, aux hautes pierres : la **salle des Sept Couronnes** (sept piliers de pierre blanche à 6 m du
  centre, chacun couronné d'or, une dalle glissée, l'escalier qui descend, la lueur du reliquaire jusqu'à ce qu'on l'ouvre ; décor sans
  collision) et le **Cerf d'Aube** : le modèle du cerf des Vallons (`StyleSlot.Stag`) teint d'une pâleur dorée par des matières partagées
  (`StyleLook.Retint`), tourné vers la salle (`ExplorationLooks.FacingYaw`), en attente ; sans modèle, sa silhouette en formes simples.
- **Son** : chaque coup part de la cloche (son en 3D, audible à 160 m) ; une note par cloche, **synthétisée** (`ExplorationLooks.BellStrike` :
  fondamentale de 196 à 440 Hz et partiels de cloche, pure et testée) ; resonner rejoue la note. Les sept notes sont synthétisées dès l'ouverture de l'aventure, une par image (relecture de la PR #401 : plus d'à-coup au premier coup).
- **Indications** : « F : sonner la cloche (Cloche des Vents) », « F : sonner encore (…) » ; motif d'un refus (muette, gardée, hors saison) ;
  l'indice de la cloche dans la ligne d'état.
- **Carnet de l'explorateur** : une ligne de plus, « Cloches des Couronnes : n / 7 » ; avec le cheval **et** le Cerf d'Aube, un bouton
  « Appeler le Cerf d'Aube » / « Appeler ton cheval ». U dit « Tu siffles le Cerf d'Aube… » quand c'est lui.
- **Modèles 3D utiles** (plus tard, sans crédits Tripo dépensés ici) : cloche de bronze sur son joug (endormie, sonnée), salle ronde aux
  sept piliers couronnés, cerf blanc aux bois dorés (monté et en attente).

## Grand Solitaire et compagnons à l'écran (V3.23)

Rien n'a été vu dans l'éditeur Unity (session dans le nuage) : compilation contre `tests/EdS.Unity.CompileCheck` seulement ; à essayer par Damien.

- **Le Grand Solitaire** : un aurochs géant (3,4 m au garrot, 6 m de long, cornes en lyre, raie claire, éclats du Seuil sur l'échine, yeux de braise) en formes simples (`Wildlife.Parts(WildlifeKind.Aurochs)`, testé hors de Unity ; `WildlifeLook` le fait marcher, pas lourd sans rebond). **Modèle** (décision de Damien du 13 décembre 2026) : le « Bull » des Ultimate Animated Animals de Quaternius (CC0), déjà dans le projet de Damien (`Assets/Style/Animals/Quaternius/`, hors du dépôt), trouvé par « Préparer l'essai de style » (case `StyleSlot.Aurochs`, mots « aurochs », « taureau », « bull », « bison », jamais « bulldog » ni « bull_head » ; animation passée en « Legacy » ; manifeste `EssaiManifest`) et posé par `AurochsModel` à 3,4 m au garrot ; un modèle déposé dans `Resources/GrandSolitaire/Aurochs` passe devant ; sans les deux, les formes simples.
- **Hors du combat** (`WorldBossView`) : il marche à sa place du temps serveur (glisse d'une seconde à l'autre), tourné vers son chemin, avec une lueur du Seuil (violette, rouge pulsée pendant l'assaut). **En combat**, sa forme est un combattant de l'arène, habillé du même aurochs (`ArenaView.Look`, jamais un corps humain) ; ses attaques sont annoncées au sol : l'**anneau** a sa forme (`TelegraphShapes.Ring`, centre vide), les **disques** du piétinement et des éclats sont des cercles à leur place, chacun à son instant.
- **Point faible ouvert** : une lueur dorée qui pulse du côté à frapper, à 3,5 m de la forme, à hauteur d'échine ; message « Point faible : … ! Frappe de flanc… ».
- **Dégâts au village** : planches couchées et poutre cassée devant chaque objectif brisé, jusqu'à la réparation ; invite « F : réparer la palissade (4 × Planche, 2 × Bois, 30 cuivre) ».
- **Compte à rebours** : la ligne d'état « Grand Solitaire : assaut sur le Bourg d'Aube dans 12 min » quand la touche d'action n'a rien d'autre à dire.
- **Compagnons** : les compagnons de la troupe sont des combattants alliés de l'arène (corps humain pour les mercenaires et les héros ; loup à leur taille pour Cendre et Brisecanne, ours pour Ronce) ; le panneau des compagnons du HUD (ordres, attaque à deux) fonctionne dans l'aventure comme dans l'arène. Tableau de la Guilde : bouton « Mercenaires » (engager, renvoyer).

## Compagnon au point de repli à l'écran (V3.23.1)

Décision de Damien du 14 décembre 2026 : contre le Grand Solitaire, un seul compagnon combat (règle de la PR #370) ; le second attend au point de repli de l'événement et se voit. `AdventureSession.CompanionsWaiting()` (portable, `WaitingCompanions.Build`) donne, pour chaque compagnon de `WorldSession.CompanionsAtFallback`, son nom, son identifiant de combattant et le point `CompanionFallback` ; la liste n'est refaite que lorsque le monde change. `CompanionFallbackView` (Unity) fait son corps une fois (le même qu'au combat : `StyleRules.ForCombatant` puis `StyleLook.Dress`, matières partagées du catalogue, un seul matériau partagé pour la capsule de repli, aucune copie par instance), le pose au point de repli (écart de 1,3 m entre deux), immobile (attente), tourné vers le joueur à son arrivée, sans collision ni allocation par image. Il se cache quand il revient au combat ou que le boss n'est plus engagé, et `Forget()` rend les corps au changement de zone (avec `SpaceView.ForgetZoneModels`). Dans le panneau des compagnons (`HudView.Companions`), une ligne grisée « Nom — attend au point de repli » (`text.ui.v323.companion.waiting`, textes 0.57.0) : un simple texte, jamais une case d'ordre ; il ne remplace pas le compagnon choisi et ne reçoit aucun ordre. Limites : la ligne se montre menu des ordres fermé (la place des cases) et le panneau se montre dès qu'un compagnon combat ou qu'un autre attend (revue de la PR #373 : une entrée retentée du combattant ne cache plus la ligne ; sans combattant, l'en-tête est vide) ; la ligne est bornée à deux lignes (`AdventureSession.MaxWaitingLines`, police réduite à la place disponible) ; le repli est vidé par le monde avant toute sortie du pas (zone finie, troupe en défaut) ; rien n'est vu dans Unity depuis le cloud. Aucun format de sauvegarde changé (v39).

## Signes, glace et Fosse (V3.23.14)

Essai en jeu du 17 décembre 2026 ([MONDE.md](MONDE.md#signes-du-grand-solitaire-glace-galeries-et-outil-dessai-v32314-essai-en-jeu-du-17-décembre-2026)). Compilé contre `tests/EdS.Unity.CompileCheck` seulement ; **rien n'est vu dans Unity depuis le cloud**.

- **Ligne du Grand Solitaire** (`EdsGame`) : `HudView.Clock(a.WorldStateLine)` (en haut, ligne de l'état du monde) au lieu de la dernière indication du bas (`AdventureHint`), où « F : faire halte » la cachait à un point sûr ; le boss d'abord, puis l'événement en cours, la cicatrice ou la corruption, séparés par « · » (décision de Damien du 17 décembre 2026) ; la ligne rétrécit ou passe sur deux lignes au besoin (`FitClock`). Grand avis violet : 8 s (`BossAnnounceSeconds`, 4,5 s avant).
- **Souvenir passé** (`StoryStage.Draw`) : après « Passer (X) », le résumé du souvenir restait par-dessus la fenêtre de dialogue (vu en parlant à Mâchefer) : un **dialogue ouvert l'efface**, comme un panneau (V3.23.10) ; le bandeau est caché pendant le dialogue ; l'indice « X : passer le souvenir » reste.
- **Glace du lac** (`FishingView.BuildIceSheet`) : le héros sur la glace se tenait sur une eau liquide qui ondulait (l'eau est à 0,3 m sous le sol où il marche ; le gel par le matériau de l'eau ne se voyait pas) et les trous de pêche étaient au ras du sol, sous la surface de l'eau. Une **nappe de glace opaque** (bleu très pâle, `WinterLook.IceSheetR/G/B`) couvre la bande praticable (`AdventureSession.IceStrips`), mailles de 2 m (`WinterLook.IceSheetCells`) posées sur le sol affiché, 2 cm au-dessus ; montrée seulement glace praticable (`AdventureSession.IceOpen`), comme les trous, posés au-dessus d'elle (`IceHoleLift`). Formes simples, aucun achat. Modèle utile plus tard : plaques de glace avec fissures et neige soufflée.
- **Fosse** (`AdventureBook.Arena.FitArenaCard`) : la note sous le bouton d'une épreuve fermée (« Réussissez d'abord l'épreuve précédente. ») avait sa 2e ligne coupée (36 de haut, corps 14). Elle prend toute la place sous le bouton (`BookLayout.CardNoteTop`, `CardNoteHeight` : 52 de haut, corps 12, trois lignes) et rétrécit au besoin ; chaque motif de refus tient (testé).
- **Limites** : rien n'a été vu dans Unity ; le bord de la nappe est une marche nette au-dessus de l'eau libre (pas de bord biseauté) ; la nappe est refaite à chaque nouvelle session (relief du moment).

## La cage de la garde (V3.23.13)

Demande de Damien du 15 décembre 2026 (« Fait mâchefer » ; règles dans [MONDE.md](MONDE.md#la-cage-de-la-garde-v32313-essai-du-15-décembre-2026)). Compilé contre `tests/EdS.Unity.CompileCheck` seulement ; **rien n'est vu dans Unity depuis le cloud**.

- **`StageFiguresView.Cage`** (même approche que le chenil de la V3.23.10 : formes simples posées par le code une fois, montrées dans la zone de l'histoire, dehors, hors souvenir ; `AdventureSession.GuardCageHere`, `GuardCageNow`) : socle de quatre longrines de pierre sous les barreaux ; barreaux de fer ronds tous les 20 cm sur les quatre côtés (2,3 m), poteaux d'angle, traverses du milieu et du haut ; toit de planches à deux pans et son faîtage ; paille et seau dans deux coins (Mâchefer se tient au milieu) ; **porte** à l'est, gonds au nord, avec son **cadenas** de laiton face à la gâche. Mâchefer dedans : porte fermée, cadenas ; cage vide (après le verdict, ou Mâchefer jamais livré) : la porte tourne vers l'extérieur (−100°, 120°/s) et le cadenas n'est plus là.
- **`SpaceView.ObstacleShape`** ne dessine pas les côtés de la cage (`GuardCage.IsBar`) : ce sont des obstacles bas du cœur (ni boîte de caméra, ni relèvement, ni carte : la carte ne montre pas les obstacles bas hors de l'eau).
- **Modèle 3D utile** (plus tard, aucun crédit Tripo dépensé ici) : cage de garde en fer forgé sur socle de pierre, toit de planches, porte à cadenas (2,6 × 2,6 m, 3,1 m au faîte). Le modèle `cage_fort` du fort des bandits (Tripo, V3.15.6 : cage de bois de 3 m) n'a pas été repris : sa porte ne s'ouvre pas.
- **Limites** : rien n'a été vu dans Unity ; la porte ouverte ne laisse pas entrer (le côté est reste un obstacle) ; le sol sous la cage est supposé à peu près plat (tout est posé à la hauteur du centre).

## La chute gelée qui se voit (V3.23.15)

Essai en jeu du 17 décembre 2026 vers 23 h 30 (build de main f515c10, sauvegarde « cascade », date réelle : hiver) : « la chute d'eau coule normalement, rien n'est gelé ». **Cause** : le cœur dit bien « hiver, glace prise » (testé à cette date, heure de Paris) et le V3.15.7 figeait la texture, éteignait brume, écume et grondement et bleuissait la nappe ; mais la nappe, déjà blanche (`_White` à 1), restait une nappe transparente à filets d'eau, que rien ne distinguait d'une eau qui tombe sur une image ; la rivière et le bassin, au pied, coulent (seul le lac gèle : réponse de Damien du 20 novembre 2026). Dans la grotte, le **rideau d'eau** vu de dedans ne gelait jamais (`SeasonShown` : ni glace à l'abri). Compilé contre `tests/EdS.Unity.CompileCheck` seulement ; **rien n'est vu dans Unity depuis le cloud**.

- **Règles pures** (`EdS.Runtime/FrozenFallLooks.cs`) : `Mesh(fall, rangs, colonnes, gel, dôme)` donne un maillage de glace : le **rideau de glace** (la nappe elle-même, deux faces) à partir de `CurtainFrom` (gel 0,5), **neuf colonnes de glace** (six sur un PC modeste, quatre sur un téléphone ; anneaux de six côtés, rayon de 0,16 à 0,42 m) qui pendent de la face le long de l'arc, longues de 35 à 100 % de l'arc et qui **s'allongent avec le gel** (du 1er au 7 décembre), et un **dôme de glace** au pied (rayon 0,55 fois la largeur du pied, 1,1 m de haut). Déterministe (aucun hasard), faces vers l'extérieur (testé), gel arrondi au pas de 0,05 (`Stepped`) avant de refaire le maillage. Couleur bleu très pâle (`R/G/B`), poli 0,75.
- **Chute du dehors** (`WaterfallFlow`) : `Update` (toujours sans allocation) appelle `ShowIce` seulement quand le gel change de pas : la **nappe d'eau se cache** dès le rideau de glace (`WaterShown`), le maillage de glace (enfant « Glace de la chute (V3.23.15) », matériau éclairé partagé, `_Cull` à 0 s'il existe) est refait sur la surface de l'eau dessinée (`Foot`). Brume, écume et grondement : comme au V3.15.7.
- **Rideau de la grotte** (`SpaceView.Cave`) : la même chute vue de dedans (`FrozenFallLooks.CaveCurtain` : lèvre en haut du mur, 1,4 m hors de la grotte, retombant vers l'intérieur, 5 m de large, sans dôme) ; elle remplace le modèle `rideau_d_eau` (ou son repli) quand la glace **du dehors** est prise : `AdventureSession.OutsideIce` (cœur, même à l'abri ; 0 sans date et dans l'Envers), posée par `SeasonView.OutsideIce` (en réseau : la saison du serveur). Le jour du rideau passe toujours. **Portée** : le rideau d'eau (et donc sa glace) est posé sur chaque porte vers le dehors d'une **grotte ordinaire** (dessous sans kit de mine, crypte, égouts, grottes noyées ni galeries) ; aujourd'hui, seule la grotte de la cascade en est une. Une future grotte ordinaire aurait le même rideau, qui gèlerait de même (gardé tel quel : le rideau n'est pas propre à la cascade non plus). **Relecture indépendante de la PR #387** : la chute du dehors et le rideau de la grotte basculent au **même seuil** (le gel est arrondi au pas de 0,05 dans `WaterShown`/`CurtainShown` elles-mêmes ; avant, entre 0,475 et 0,5, la chute était gelée et pas le rideau) ; la glace du dehors suit **une seule règle** en solo et en réseau (`FrozenFallLooks.OutsideIce` : 0 sans date et dans l'Envers ; `SeasonView.SyncServer` reçoit l'Envers de l'aventure montrée).
- **Limites** : rien n'a été vu dans Unity ; le rideau de glace garde la forme exacte de la nappe (pas de bourrelets) ; la rivière et le bassin au pied coulent (décision du 20 novembre 2026 : seul le lac gèle) ; aucun modèle acheté. Modèle utile plus tard : une cascade de glace sculptée (Tripo) avec stalactites et neige soufflée.

## Mode photo et cartes postales (V3.24.3)

**Décision de Damien du 19 décembre 2026 (14 h 36)** : mode photo et cartes postales (idée 8 du [plan des Vallons encore plus loin](PLAN_VALLONS_ENCORE_PLUS_LOIN.md#8-mode-photo-et-cartes-postales)). Les règles (points de vue, carte postale, sauvegarde) sont dans [MONDE.md](MONDE.md#points-de-vue-et-cartes-postales-v3243). Compilé contre `tests/EdS.Unity.CompileCheck` seulement ; **rien n'est vu dans Unity depuis le cloud**. Aucune règle de combat ni journal ne change ; sauvegarde v44 ; textes 0.71.0.

- **Ouvrir** : **F12** (contexte Exploration de `KeyBindings`, `PhotoKey` ; **attention** : F12 est aussi, par défaut, la touche de capture d'écran de Steam : dans un jeu lancé par Steam, F12 ouvre le mode photo **et** Steam prend sa propre capture ; on peut changer la touche de Steam dans ses réglages), hors combat, hors dialogue, hors écran, hors pause ; au toucher (et aussi à la souris), le bouton **« Mode photo »** de l'**album** (page de la carte, L). En combat, refusé avec « Pas de photo en plein combat. » (`AdventureSession.TryOpenPhotoMode`, `WorldSession.PhotoModeRefusal`). Ouvert, le mode met le **monde du solo en pause** comme un écran du livre (l'heure est donc figée à l'image : ni créature, ni lumière, ni météo ne bougent) ; il se ferme par F12, Échap ou « Quitter » (Échap ne met pas en pause), et à la sortie de l'aventure.
- **Caméra libre bornée** (`EdS.Game/PhotoMode.cs`, règles pures `EdS.Runtime/PhotoRules.cs`, testées) : Z Q S D (touches physiques W A S D) la déplacent, A / E (Q / E en QWERTY : `KeyCode.Q` et `KeyCode.E`, lues par leur place comme toutes les touches du jeu) la descendent ou la montent ; un bouton de la souris tenu hors des boutons tourne la vue ; la molette règle le **champ** (20° à 80°). Au toucher : un doigt regarde, deux doigts déplacent, pincer règle le champ. La caméra reste à **12 m** au plus du milieu du corps du héros, **8 m** au plus au-dessus de ses pieds et **0,4 m** au moins au-dessus du sol sous elle (relief compris) : elle ne passe pas sous le terrain et ne part pas seule. Relevée au-dessus d'un relief haut, elle est ramenée vers le héros à l'horizontale jusqu'à tenir ses bornes ; si c'est impossible (sol qui monte de plus de 12 m tout près), **« jamais sous le sol » prime** (relecture indépendante de la PR #402). **Limite** : sans collisions dans le décor, elle peut entrer dans un mur proche (comme la caméra du jeu, qui ne voit que les murs des maisons).
- **Interface cachée** : le héros n'est jamais caché par la caméra proche pendant le mode (la distance de la caméra du jeu y est figée) ; le HUD, le livre, les commandes tactiles du jeu (IMGUI) ne se dessinent pas ; seul le petit cadre du mode (titre, filtre, pose, flou, champ, point de vue, aide, boutons Photo, Filtre, Flou, Pose, Quitter) reste, et il est **caché à l'image capturée**.
- **Réglages** : **X** filtre suivant (naturel, chaud, froid, sépia, noir et blanc, vif, rêve : saturation, contraste, exposition, teinte, vignette) ; **F** profondeur de champ (flou **gaussien** d'URP, le moins coûteux, mis au point sur le héros) ; **R** pose du héros (naturelle, face à l'objectif, de profil, regarde l'horizon : son orientation à l'image seulement, appliquée après le jeu dans `LateUpdate`) ; **C** revenir derrière le héros ; **H** cacher l'aide. Filtres et flou passent par un **volume d'URP propre au mode** (priorité 50, poids 0 hors du mode : **rien ne coûte hors du mode**) ; sans URP, ni filtre ni flou. **Limite** : sur une machine où le post-traitement est coupé, filtres et flou ne se voient pas.
- **Capture** : **Espace** (ou « Photo ») : le cœur juge d'abord la carte postale (`AdventureSession.TakePhoto`, sur la place du héros et la direction de la vue, sans lire l'image), puis la photo est prise à la fin de l'image (`ScreenCapture.CaptureScreenshotAsTexture`), en PNG dans le dossier **`Photos`** du dossier de données du joueur (`Application.persistentDataPath/Photos`, `eclats_AAAAMMJJ_HHMMSS.png`), hors de la sauvegarde ; une photo qui vaut une carte est aussi copiée, **réduite à 640 px au plus** (même proportion, par le processeur graphique), en `carte_<point de vue>.png` (la dernière réussie), montrée dans l'album ; si seule cette copie échoue, le message dit que la photo est bien enregistrée. Un message dit la carte gagnée (ou ce qui manque au point de vue) et le fichier enregistré (ou l'échec : disque plein, dossier interdit).
- **Points de vue cachés** : rien sur la carte ; en arrivant à un point de vue dont la carte manque, un message discret (« Un beau point de vue… (F12 ou le livre : mode photo) ») ; dans le mode photo, la ligne du point de vue (« Un beau point de vue… », ou son nom une fois la carte à l'album).
- **Album** (`AdventureBook.Album.cs`, données `AdventureSession.Album`) : bouton **« Album »** sur la page de la carte (L), à côté du **Carnet** (un seul des deux ouvert) : vingt-deux cartes par pages de six ; une carte trouvée montre son **illustration fixe** (une peinture déjà livrée : écran de chargement ou écran titre, toujours en 1 280 × 720, rendues à la fermeture ; les photos du joueur lues pour l'album, sans copie côté processeur, sont détruites à la fermeture ; l'album n'est recalculé qu'au changement des cartes trouvées ou de la page), son nom, sa légende et, dans un coin, **ta photo** ; une carte manquante, l'illustration assombrie, « Carte manquante » et un **indice**. Compte « n cartes postales sur 22 », dossier des photos et crédits des illustrations en bas.
- **Lieu d'essai `photo`** : `eds essai-sauvegarde essai/photo.json --lieu photo` : à 2,5 m du point de vue « L'arbre millénaire » (sans condition), face à lui ; F12, regarder l'arbre au nord, Espace : « Carte postale ajoutée à l'album : L'arbre millénaire », puis L, Album.
- **À essayer** : ouvrir le mode en combat (refus) ; déplacer la caméra loin (elle s'arrête à 12 m), sous le relief (elle reste au-dessus) ; chaque filtre, le flou, chaque pose ; une photo hors point de vue (fichier seul), au point de vue dans le mauvais sens (« ce n'est pas ce qu'il faut cadrer »), dans le bon sens ; l'album (illustration, ta photo, indices) ; le dossier `Photos` ; au téléphone : un doigt, deux doigts, pincer, boutons.
- **Tests** : `V3243PhotoTests` (catégorie World) ; `MaisonTouchesTests` lit aussi `EdsGame.Photo.cs` et `PhotoMode.cs` ; versions de sauvegarde (44) et des textes (0.71.0) mises à jour dans les tests qui les vérifient ; bouchons `ScreenCapture.CaptureScreenshotAsTexture`, `Volume.weight`, `DepthOfField` ajoutés à `UnityApiStubs.cs`.
- **Limites** : rien n'a été vu dans Unity (placement des boutons, lisibilité, rendu des filtres, coût réel du flou au téléphone) ; pas de geste du héros (salut, assis : il n'a pas ces animations) ; pas de réglage de l'heure (l'heure est figée, pas choisie) ; l'album complet ne donne encore ni titre ni meuble (retenu par Damien le 19 décembre 2026, 20 h, pour un petit lot plus tard) ; la mise au point suit le héros, pas le centre de l'image.

## Feuillage et arbres bien plus effacés devant le héros (V3.23.25)

Constat de l'essai automatique du 19 décembre 2026 (capture « 35_Marais — roselières ») : un saule entre la caméra et le héros passait bien en transparence, mais **à 25 % comme un mur** ; ses feuilles en couches, dessinées sans écriture de profondeur, s'additionnaient (quatre couches à 25 % couvrent 68 % de l'image) et couvraient près de la moitié de l'écran. Même effet plus léger sur « 21_Campagne — déversoir des égouts » (forme translucide autour du héros). Compilé contre `tests/EdS.Unity.CompileCheck` seulement ; **rien n'est vu dans Unity depuis le cloud**. Affichage seulement : aucune règle de jeu, sauvegarde ni journal ne change.

- **Genre de chaque matière** (`OccluderRules.KindOf`, testé), posé une fois quand le fondu se prépare. Seuls les **arbres et plantes déclarés** (`AddModelOccluders(…, plant: true)` : arbres de l'atelier, arbres des packs des obstacles, de la lisière, des bois et des grandes forêts, boule de feuillage simple ; pas le bois mort) ont du feuillage : un nom de feuillage (matière ou texture : « leaf », « leaves », « foliage », « feuill », « needle », « aiguille », « twig », « brindille », « branch », « rameau », ou « …_Feuillage » de l'atelier) ou une matière découpée par la transparence (`_AlphaClip` d'URP) y fait du **feuillage**, une **écorce** (« bark », « ecorce », « trunk », « tronc » ; pas « wood », « bois » ni « stem », relecture indépendante de la PR #397) reste **solide**, et le reste (feuilles et tronc dans une seule matière, atlas « Wood » d'un modèle d'une pièce compris) est une **plante**. Hors des plantes déclarées, tout est **solide** (mousse ou lierre d'un rocher ou d'un mur, « rock_leaf_moss » : 25 %).
- **Opacité selon le genre et la distance** (`OccluderRules.FadeAlphaFor`, distance de la caméra à la boîte du décor, `DistanceToBox`) : **solide 25 %, inchangé** (murs, rochers, troncs : retenu par Damien à la PR #97) ; **feuillage** de 0 % à 3 m et moins (il n'est plus dessiné : le renderer passe en « ombres seulement » quand toutes ses matières sont effacées) à 6 % à 10 m et plus ; **plante** d'une seule matière de 8 % (3 m) à 15 % (10 m), pour deviner encore sa silhouette. Linéaire entre 3 et 10 m.
- **Sans clignotement, retour progressif** : un décor qui vient de cacher le héros le reste **0,3 s** (`OccluderRules.Hold`, `Held` : au bord de la ligne de vue, il ne passe plus d'opaque à transparent d'une image à l'autre ; vaut aussi pour la coupe des décors qui ne savent pas devenir transparents) ; l'effacement prend un quart de seconde, le **retour au plein une demi-seconde** (`Advance`, `ReturnSpeed`). `Occluder.Cut` est désormais l'avancée du fondu (1 plein, 0 effacé), chaque matière allant de son opacité pleine à celle de son genre (`Mix`).
- **Arbres de l'atelier** (relecture indépendante de la PR #397 : leur shader découpé `EdS/Feuillage`, sans « _Surface », faisait abandonner le fondu ; le renderer entier, tronc compris, s'éteignait) : le shader a maintenant un fondu propre, caché (`_Fade`, `_FadeSrc`, `_FadeDst`, `_FadeZWrite` ; par défaut plein, sans mélange, profondeur écrite : rendu identique à avant). Leur copie de fondu (`LeafFade`) passe la passe éclairée en mélange alpha, sans écriture de profondeur, dans la file des transparents ; son opacité est `_Fade`, la découpe par l'alpha de la texture et de `_BaseColor` garde la forme des feuilles et l'ombre. Au passage en transparence, puis à chaque changement de saison ou de lueur tant que l'arbre reste effacé (revue Codex de la PR #397 : `TreeSeason` et `TreeGlow` avancent une version, la coupe resynchronise les copies en usage, sans allocation), la copie reprend la texture de la saison, la saison d'avant en fondu et la lueur des veines (`LeafSync`, `SyncLeaves`) ; l'ombre découpée suit. Feuilles presque invisibles, écorce à 25 %, comme les autres arbres. **Le shader n'est pas compilé par la CI** : une faute ne se verrait qu'à l'ouverture dans Unity.
- **Ombres gardées** (même relecture) : un renderer dont toutes les matières sont effacées (feuillage tout près) passe en « ombres seulement » (`ShadowCastingMode.ShadowsOnly`) au lieu de s'éteindre : son ombre au sol reste, sans saut. Un décor au-dessus ou un toit sous lequel on se tient s'éteint comme avant ; un renderer sans ombre d'origine aussi.
- **Caché ↔ transparent lissé** (revue Codex de la PR #397) : l'opacité plancher d'un toit ou d'une poutre effacés (0) et celle de son genre passent de l'une à l'autre en 0,25 s (`Occluder.HideMix`, comme `Cut`), au lieu d'un saut quand `hidden` change pendant le maintien. Sans allocation.
- **Branchement Unity** (`SpaceView.Cut`, `ApplyFade`, `Show`) : opacités recalculées chaque image par simple calcul, rien n'est réécrit dans Unity sans changement (avancée et opacités à 1/1000 près), aucune allocation par image ; état « dessiné » et ombre d'origine tenus renderer par renderer (`ShownEach`, `Shadow`), rendus à leur état d'origine par `ReleaseFade`.
- **Tests** : `V32325FeuillageTests` (genres de 21 matières, dont mousse et lierre hors plante, atlas « Wood », « system » ; shader `EdS/Feuillage` et branchement lus dans le code ; 25 % des solides à toute distance, feuillage et plante selon la distance, continuité, mélange, effacement et retour, maintien au bord de la ligne de vue, distance à une boîte) ; `V110EssaiTests` inchangé ; trois tests qui lisent le code (`StyleRulesTests`, `V316AffichageTests`) suivent l'appel `AddModelOccluders(…, plant: …)`.
- **Décision de Damien du 19 décembre 2026 (vers 14 h 50)** : murs et rochers tout près de la caméra **restent à 25 %** (recommandation de Claude retenue).
- **Limites** : rien n'a été vu dans Unity (ni le fondu des arbres de l'atelier, ni le shader modifié, ni les ombres). Pendant le fondu, la copie transparente d'un arbre de l'atelier n'écrit pas la profondeur : ses feuilles et son écorce se mélangent sans tri entre elles (à 6 % et 25 %, peu visible). Le genre se lit aux noms : une feuille dans une matière sans nom parlant, hors d'un arbre déclaré, reste solide (25 %). Le saule de la capture n'a pas pu être identifié depuis le cloud : s'il reste trop visible, noter le nom de ses matières (Inspector).

## Boutons du haut à droite du livre sans effet (V3.23.24)

Constats en jeu du 19 décembre 2026 (14 h 30, build de `main` 0585282, jeu en fenêtre d'environ 1920 × 1040) : sauvegarde d'essai `arene`, F devant Edwige la Balafrée, trois clics sur « Entrer dans la Fosse » de « Premier sang » (ouverte, bouton doré, première carte de la colonne de droite) : rien, pas de message, livre toujours ouvert, rien dans `Player.log` ; même chose la nuit d'avant (0 h 05) sur « Engager » (Guilde, mercenaires, même place), bourse inchangée. Les boutons de la colonne de gauche (Troupe) et « Mercenaires » en bas à droite répondaient. Compilé contre `tests/EdS.Unity.CompileCheck` (la partie Windows aussi, avec `UNITY_STANDALONE_WIN` défini) ; **rien n'est vu dans Unity depuis le cloud**. Aucune règle de jeu, sauvegarde, donnée ni journal de combat ne change ; aucun texte ajouté.

- **Cause : pas certaine sans le PC, la plus probable est hors du jeu.** Relu dans le code : rien du jeu ne peut passer sur ce bouton. Le livre est sur la toile du dessus (ordre 15 ; HUD 10 ; l'arbre des Éclats, 20, est caché quand il est fermé) et une table opaque aux clics couvre tout l'écran sous lui ; les textes et images ne prennent aucun clic (`raycastTarget` à faux) ; les pages cachées sont désactivées ; le bouton est le dernier enfant de sa carte, dans la carte, avec son action (`MakeContractRow`) ; aucun masque ni `CanvasGroup` ne le coupe. Le cœur accepte l'épreuve dans l'état montré (bouton doré = `ArenaEntry.CanStart`, testé sur la sauvegarde `arene` : F devant Edwige, « Premier sang » commence, 1 argent payé, livre fermé). Surtout, depuis la V3.14.1, `ClickWatch.TraceClicks` écrit une ligne « Clic (appui) à x, y : … » pour **chaque** appui que le jeu reçoit pendant qu'un écran est ouvert, même si rien n'est dessous : sans aucune ligne, ces clics ne sont pas arrivés au jeu. C'est le défaut déjà trouvé deux fois sur ce PC : le 3 décembre (une fenêtre python.exe, absente des captures de l'outil de pilotage, couvrait la droite de l'écran et prenait les clics du menu titre) et le 14 décembre (clics morts en haut à droite, « Pêche » et la même « Entrer dans la Fosse », V3.23.4).
- **Diagnostic : le jeu dit où part un clic perdu** (`WindowsClicks`, règles `EdS.Runtime/ClickDiagnosis`) : dans le jeu construit pour Windows, à chaque appui du bouton gauche pendant qu'un écran est ouvert **et que la fenêtre du jeu (classe `UnityWndClass` de ce programme) est au premier plan** (à cette image ou à la précédente : une fenêtre qui prend le clic peut passer devant aussitôt), le jeu regarde quelle fenêtre est sous la souris ; si c'est celle d'un autre programme posée sur la fenêtre du jeu, `Player.log` écrit « Clic hors du jeu à x, y (pixels de l'écran) : une fenêtre du programme « python.exe » (n° …, classe « … ») est posée sur celle du jeu et prend ce clic ; le jeu ne le reçoit pas. », et le livre l'écrit 8 s à la place du sous-titre, en rose (« Clic pris par une autre fenêtre, posée sur le jeu : « python.exe » »). **Vie privée** (relecture indépendante de la PR #396) : seuls le nom du programme et la classe de la fenêtre sont écrits, **jamais son titre** (nom d'un document, d'une page, d'un message), ni au journal ni à l'écran. Mesure seulement, une lecture par image écran ouvert, remise à zéro écran fermé ; rien hors de Windows ni **dans l'éditeur** (le jeu y est la vue Game d'Unity, pas une fenêtre à lui : le diagnostic n'y tourne pas).
- **Chaque clic de carte arrivé au jeu s'écrit avec son résultat** : « Fosse : « Entrer dans la Fosse » sur « Premier sang » → épreuve commencée » (ou « refusé : motif »), « Guilde : « Engager » sur « Aveline Dorne » → … », « Troupe : « Suivre » sur « … » → … ». Avec les lignes « Clic » de la V3.14.1, `Player.log` dit donc toujours où est allé un clic : à une autre fenêtre, à autre chose du jeu (nom de l'objet), ou au bouton (et ce que le cœur a répondu).
- **Un refus de la Fosse s'écrit dans le panneau** : le motif (entrer, réclamer, abandonner ; `AdventureSession.ArenaNote`) remplace 8 s (`ArenaNoteSeconds`) la ligne de la manche sous le nom de l'arène, en rose, et s'efface quand le panneau se ferme ; avant, il ne partait qu'aux annonces du HUD, sous le livre ouvert. Un bouton grisé garde son motif sous lui (V3.23.14).
- **Le HUD ne reçoit plus aucun clic sous le livre** (`HudView.Clickable`) : livre ou arbre des Éclats ouvert, le `GraphicRaycaster` de la toile du HUD est coupé (quête suivie, petite carte, ligne de l'état du monde, cadre de cible, éclats), même si l'ordre des toiles changeait un jour, en pause aussi ; il revient livre fermé (fond des éclats, réglages de la pause).
- **À essayer** (lieu `arene`) : F devant Edwige, « Entrer dans la Fosse » sur « Premier sang » : le livre se ferme et la manche commence. Si rien ne se passe : lire `Player.log` (ligne « Clic hors du jeu … » : fermer ce programme, souvent python.exe, et recommencer ; ligne « Clic (appui) … » : l'objet nommé prend le clic ; ligne « Fosse : … refusé : … » : le motif). Le même essai à la main, souris du PC, sans l'outil de pilotage, dira si la fenêtre est à lui.
- **Tests** : `V32324BoutonsTests` (catégorie `World` : « Premier sang » commence depuis la sauvegarde `arene` ; motif de chaque refus gardé pour le livre, sans rien changer ; ordre des toiles, HUD sans rayons sous le livre, seules cibles de clic voulues, bouton dernier enfant de sa carte et branché ; règle et textes du clic perdu ; appel du relevé à chaque image d'un écran ouvert).
- **Limites** : c'est un diagnostic, pas une correction : rien n'a été vu dans Unity ni sur le PC et la cause reste à confirmer par la ligne « Clic hors du jeu » ; si la fenêtre qui prend les clics reste ensuite au premier plan, seul le premier clic perdu est nommé (les suivants ne le sont plus : le jeu n'est plus devant) ; une fenêtre posée sur le jeu mais transparente aux clics (couche `WS_EX_TRANSPARENT`) n'est pas nommée, puisqu'elle ne prend pas le clic ; un clic plus court qu'une image est pris par le bit « appuyé depuis » de Windows, que Windows ne garantit pas toujours (les lignes « Clic » du jeu, elles, ne dépendent pas de lui).

## Écran Troupe : ordre stable et motif lisible (V3.23.23)

Constats en jeu du 19 décembre 2026 (11 h 10, build de `main` 9cb91b2, sauvegarde d'essai `troupe`). Compilé contre `tests/EdS.Unity.CompileCheck` seulement ; **rien n'est vu dans Unity depuis le cloud**. Aucune règle de jeu, sauvegarde ni journal ne change ; textes 0.66.0.

- **La liste se réordonnait sous le curseur** : « Attendre » sur Gaspard (1re ligne), puis, 2 s après, « Suivre » sur Aveline Dorne (3e ligne) faisait suivre Brisecanne : la liste venait d'être retriée (ceux qui suivent d'abord) et Brisecanne avait pris la ligne d'Aveline. Désormais l'ordre des lignes est **celui de la troupe sauvegardée** (`SavedCompanions.Recruited`, rangée par identifiant, donc à peu près par prénom : Aveline, Brisecanne, Cendre, Gaspard) et **ne dépend ni de qui suit ou attend, ni des chutes, ni du combat** (`TroopRoster.Build`) ; il ne change qu'en recrutant ou en renvoyant quelqu'un, ce qui ne se fait pas depuis cet écran. Un clic touche toujours la ligne visée. (La V3.23.22 disait « ordre du recrutement » : c'était en fait l'ordre des identifiants.)
- **La place de ceux qui suivent** (l'ordre des places décide qui combat seul le Grand Solitaire) ne se lit plus à leur rang dans la liste : leur état dit « **Te suit · place 1** » ou « place 2 » (`text.ui.v32323.troop.follows_slot`, `TroopRoster.SlotOf`) ; avec une seule place ouverte, seulement « Te suit ».
- **Motif tronqué** (« Places prises : fais d'abord attendre un… ») : cause lue dans le code, pas vue dans Unity. Chaque carte du livre faite par `MakeContractRow` (Guilde, mercenaires, Fosse, Troupe) a une barre d'avancée posée sur un **fond sombre et opaque** (160 × 8, à 174 du bord droit et 74 du haut) ; la barre était cachée sur ces cartes, **pas son fond**, qui passait en travers de la note sous le bouton (de 42 à 94 du haut, 180 de large) et coupait sa deuxième ligne. Le fond est maintenant gardé (`ContractRow.Track`) et se montre ou se cache **avec** la barre (`AdventureBook.ShowBar`) : seules les cartes des contrats en cours, qui montrent leur avancée, l'affichent. Le motif tient sur deux lignes sous le bouton (`BookLayout.CardNoteFits`, testé), comme sur les cartes de la Guilde (V3.23.21) ; cela vaut aussi pour les notes des mercenaires et de la Fosse.
- **À essayer** (lieu `troupe`) : G ; « Attendre » sur Gaspard puis, aussitôt, « Suivre » sur Aveline Dorne : c'est elle qui suit, aucune ligne n'a bougé ; « Te suit · place 1 » sur Cendre, « place 2 » sur Aveline ; sous le bouton grisé de Brisecanne (places prises), le motif entier, sans barre sombre en travers.
- **Tests** : `V32323TroupeTests` (ordre identique sur 544 troupes : toutes les façons de suivre, de tomber, en combat ou non ; le geste de l'essai rejoué ; fond de la barre caché avec elle ; textes 0.66.0) ; `V32322TroupeTests` et la version des textes dans six tests mis à jour.
- **Limites** : rien n'a été vu dans Unity ; si le motif reste coupé, une capture dira s'il s'agit d'autre chose que ce fond (la note est en corps 12, sur 180 de large).

## Les restes des Vallons dans Unity (V3.23.27)

Affichage seulement ; rien n'a été vu dans Unity (compilation de contrôle seulement). Détail du contenu : [MONDE.md](MONDE.md#les-restes-des-vallons-v32327).

- **Nœuds des dessous** : `WorldMarkers` pose les nœuds de `AdventureSession.Nodes()`, qui rend désormais ceux de la zone en cours (mine, grottes noyées) : filons de cuivre et d'argent, amas du Seuil (trois tailles), cristaux de roche, champignons souterrains, cresson des suintements, amas de lamelles d'Éclat, avec leurs modèles du lot C (`LotCModels.ForNode` ; échelle réelle pour les filons, amas et lamelles, plantes grossies deux fois).
- **Crypte de la chapelle** : `SpaceView.Crypt` pose la table votive (C_IN2_C_1_02) et le coffre scellé (C_IN2_C_1_03) du lot C à la place de l'autel et du coffre du kit des cryptes, dans leur emprise (`LotCModels.ForCrypt`, premier lieu de la crypte retenu par `SpaceView.Cave`) ; sans le modèle, la pièce du kit reste.
- **Écran titre** : `EdsGame.TickTitle` passe l'état Envers de la partie chargée (`AdventureSession.InEnvers`) : le titre de l'Envers (`titre_13_envers`) quand la dernière partie est dans l'Envers.
- **Modèles reliés** (42 : les 25 butins des grottes noyées, 10 récoltes de la mine et des grottes, les 2 meubles de la crypte, les 4 plats de saison et le cresson des sources) : relancer **« Préparer l'essai de style »** pour qu'ils entrent dans `StyleCatalog.LotC` (seuls les modèles reliés y sont rangés). Les curiosités des grottes noyées se posent chez soi sur leur propre modèle (`HomeLook`, `LotCModels.ForItem`).
- **Limites** : les armes des grottes noyées gardent en main la forme de l'épée (le modèle du lot C de chaque arme n'est pas encore tenu en main) ; Nyx a la forme simple de villageoise.

## Écran Troupe (V3.23.22)

**Décision de Damien du 19 décembre 2026, 0 h 45** : un écran « Troupe » pour choisir qui suit le héros ([MONDE.md](MONDE.md#écran-troupe--qui-suit-le-héros-v32322) pour les règles). Compilé contre `tests/EdS.Unity.CompileCheck` seulement ; **rien n'est vu dans Unity depuis le cloud**. Aucune règle de combat, sauvegarde ni journal ne change ; textes 0.65.0.

- **Onglet et touche** : « Troupe » est le troisième onglet du livre (après Personnage et Compétences, `AdventureBook.Tabs`, `AdventureScreens.Panel.Troop`) ; **G** l'ouvre et le ferme (`KeyBindings.TroopKey`, « G comme groupe » : libre dans l'aventure, elle ne servait qu'au combat en réseau à deux). Au téléphone, il n'y a pas de bouton tactile de plus : l'onglet du livre se touche du doigt. Pour que sept onglets tiennent, leur corps passe de 21 à 19 et leur marge de 18 à 16 (`HudTextsV21`, vérifié par `InterfaceV21Tests`).
- **Écran** (`AdventureBook.Troop.cs`) : « Places : 2/2 » en haut ; l'aide (ou, 8 s, le résultat du dernier geste) dessous ; dix cartes par page (deux colonnes de cinq, 700 × 98, pages « < 1 / 2 > » au-delà) : genre et rôle (« Héros · contrôle de passage »), nom, description (deux lignes au plus), état coloré (« Te suit » turquoise, « Attend » gris, « À terre jusqu'à la halte » rouge) et un bouton « Suivre » ou « Attendre » ; un bouton grisé a son motif sous lui (« Places prises : fais d'abord attendre un compagnon. », « À terre : il se relèvera à la prochaine halte. », « Pas pendant un combat : éloigne-toi des ennemis. »). Mêmes cartes que le tableau de la Guilde (`FitGuildCard`) : le texte s'arrête avant la colonne du bouton ; les notes tiennent sous le bouton sans rétrécir (`BookLayout.CardNoteFits`, testé). Ceux qui suivent sont en tête, dans l'ordre des places, puis ceux qui attendent, dans l'ordre du recrutement (`TroopRoster.Build`, `AdventureSession.Troop`, refaite seulement quand la troupe ou le combat changent) ; **remplacé par la V3.23.23** (ordre stable, ci-dessus).
- **Guilde** : le motif « places prises » d'une carte de mercenaire renvoie vers la Troupe (G).
- **Lieu d'essai** : `eds essai-sauvegarde --lieu troupe` (place du Bourg ; Gaspard et Cendre suivent, 2/2 ; Brisecanne et Aveline Dorne attendent). À essayer : G, « Attendre » sur Cendre (elle part), « Suivre » sur Brisecanne (il arrive derrière le héros), puis Gaspard qui attend (il retourne à son poste) et Aveline qui suit.
- **Tests** : `V32322TroupeTests` ; `V32321PetitLotTests`, `V3232SauvegardeEssaiTests` (nouveau motif de la Guilde) et la version des textes dans six tests mis à jour.
- **Limites** : rien n'a été vu dans Unity (onglets à 19, cartes, couleurs, note) ; pas de bouton tactile dédié (l'onglet suffit) ; changer l'ordre des deux qui suivent (qui combat seul le Grand Solitaire) n'a pas de bouton : faire attendre puis suivre le premier le met en second.

## Petit lot V3.23.21 : souvenir qui se ferme, cascade bleu glacé, mercenaires, cartes de la Guilde, rares d'essai

Demandes de Damien du 18 décembre 2026 (23 h 48) et constats en jeu du 19 décembre 2026 vers 0 h 05 (build de `main` 60d39ed). Compilé contre `tests/EdS.Unity.CompileCheck` seulement ; **rien n'est vu dans Unity depuis le cloud**. Aucune règle de combat, donnée de combat, sauvegarde, aucun journal ne change ; textes 0.64.0 (un motif de refus).

- **Le texte du souvenir passé** (« Souvenir de la Rupture. Le pré s'efface… », panneau du milieu bas : la légende longue de `StoryStage`, 7 à 18 s) se ferme tout de suite avec **X** (après la proposition « Revivre (V) / Passer (X) », qui garde ses touches, et le souvenir en cours, où X le passe) ou **Échap** (`EdsGame` : avant la pause, sans mettre en pause ; en pause, Échap reprend le jeu, et X n'agit pas) ; au doigt, un bouton « Fermer » ; l'indice « X ou Échap : fermer » est écrit sous le panneau. Le montrer après « Passer (X) » reste **voulu** (V1.9.8, relecture de la PR #96 : savoir ce qu'on a manqué) ; il reste lisible dans les découvertes du journal.
- **Il revenait à chaque reprise** des sauvegardes d'essai : l'outil rejouait l'étape de la meute (fait `fact.ch1.souvenir.a_revivre`) sans le fait de fin du souvenir (`fact.ch1.souvenir.vecu`), donc « Un souvenir remonte » à chaque chargement, puis ce texte après X. Toute scène commencée par l'histoire rejouée est maintenant **vécue** (`EssaiSave.StoryOf`). Dans une vraie partie, rien ne change : une fois passé ou joué, le fait de fin est sauvegardé et le souvenir n'est plus proposé (`V196OuvertureTests`).
- **Décision de Damien du 18 décembre 2026 (20 h 51)** : caméra rapprochée, le titre de guilde du héros est caché (V3.23.20, ci-dessous).
- **Cascade de glace sculptée** (V3.23.17) : la matière est **teintée d'un bleu glacé pâle** (`IceFallLooks.Tint` = 0,78 ; 0,89 ; 1, couleur de base multipliée par la texture, qui rendait blanc-gris), à l'étape « Préparer l'essai de style » (`EdsStyle.IceFallFinish`) et **avant chaque construction** pour une matière déjà faite (`EdsStyle.IceFallTintForBuild`, appelé par `PrepareForBuild`) ; aucune nouvelle dépense Tripo. **Largeur** : le V3.23.17 mettait tout le modèle (blocs du pied et pan de roche compris) à la largeur de la nappe à t = ½ ; sur la planche, le rideau de glace n'en fait qu'environ 0,6 (`IceFallLooks.CurtainShare`), soit à peine 0,6 fois la nappe à mi-hauteur : nettement plus étroit. Maintenant le **rideau** a la largeur de la nappe d'été **à mi-hauteur** (t = √½, `IceFallLooks.SheetWidthAtMidHeight`) : le modèle est 1,6 fois plus large ; hauteur, épaisseur (plus petite des deux échelles) et pied inchangés.
- **Mercenaires** (`WorldSession.HireMercenary`, `GuildMercenaries`, `AdventureSession.MercenaryNote`) : rejoué sans Unity sur la sauvegarde d'essai `guilde` de `main`, « Engager » Aveline Dorne **réussissait** dans le cœur (300 cuivre retirés), mais Gaspard et Cendre tenaient les **deux places** : elle entrait dans la troupe sans place, ne suivait pas (aucun écran ne choisit encore qui suit) et le message (« Il te suit dès maintenant ») passait **sous le livre ouvert** (les annonces du HUD sont sous les écrans de l'aventure). Désormais, places prises, l'engagement est **refusé sans rien changer**, bouton grisé, motif sur chaque carte : « Tes places de compagnon sont prises (Gaspard, Cendre) : aucune place libre pour un mercenaire. » (« …un mercenaire engagé ne pourrait pas te suivre. Renvoie d'abord un mercenaire. » seulement si un mercenaire actif peut être renvoyé : `AdventureSession.NoFreeSlotKey`, relecture indépendante de la PR #393) Le résultat du dernier « Engager » ou « Renvoyer » (accord ou refus) s'écrit aussi **dans le tableau**, à la place de l'aide, 8 s. Le lieu d'essai `guilde` garde **une place libre** (Gaspard suit, Cendre attend dans la troupe). Les contrats ne sont plus montrés puis cachés à chaque image sous les mercenaires. Si « Engager » ne fait toujours rien à l'essai (aucun son de clic, aucun texte), les lignes « Appui / Relâché » de `Player.log` (V3.14.1) diront ce qui prend le clic.
- **Cartes du tableau de la Guilde** (mercenaires et contrats, `AdventureBook.FitGuildCard`) : comme les cartes de la Fosse (V3.23.4), le texte s'arrête avant la colonne du bouton et de la note (`BookLayout.CardTextWidth`, 480 sur 700), la description revient à la ligne (deux lignes en corps 13, toutes les descriptions des six mercenaires y tiennent, testé) et rétrécit au besoin ; la note prend la place sous le bouton. « …discipline méticuleuse. » (Nahla Serein) ne sort plus de la carte.
- **Lieux d'essai des rares** (`EssaiSave.RareFacts`) : le lieu d'une rare nommée pose lui-même les faits qu'elle demande (`when.facts` de `rares.json` ; le Héraut sans visage : `fact.chef.vaincu`), avec les choix de dialogue qui les posent ; seule la **saison réelle** (qui ne tient pas à la sauvegarde) peut encore refuser.
- **Tests** : `V32321PetitLotTests` (catégorie `World`) ; `V32317NeigeTests`, `V32319MenuTests`, `V3232SauvegardeEssaiTests`, `V3233CendreTests`, `V32314EssaiTests` mis à jour ; versions des textes (0.64.0) dans six tests.
- **Limites** : rien n'a été vu dans Unity (teinte, largeur, panneau, bouton « Fermer », cartes) ; la part 0,6 du rideau est mesurée à l'œil sur la planche de contrôle ; une troupe pleine ne peut toujours pas changer qui suit (question à Damien dans la PR).

## Les noms au-dessus des têtes laissent libre le haut de l'écran (V3.23.20)

Essai en jeu du 18 décembre 2026 (build de `main`) : un nom au-dessus d'une tête, en capitales (« LAME DE LA GUILDE »), se posait sur la ligne de l'état du monde sous la boussole (`AdventureSession.WorldStateLine` : « Grand Solitaire : la terre tremble tout près, là dans 3 min », « Le Grand Solitaire est vaincu : les Vallons respirent ») et la rendait illisible ; souvent il semblait collé en haut au milieu de l'écran. Affichage seulement : aucune règle de jeu, aucun format ne change.

- **Cause probable** (lue dans le code, pas vue dans Unity) : « Lame de la Guilde » est le **titre de guilde du héros** (`text.title.guilde.lame`), dessiné au-dessus de sa tête (`EdsGame.UpdateHud` : `AdventureSession.ShownTitle`, 2,4 m au-dessus de ses pieds), donc toujours au milieu de l'écran. Caméra rapprochée (molette), ce point monte vers le haut de l'écran : à 8 m (réglage de départ, inclinaison 22°, champ de 50°) il tombe vers 415 px sur 1 080, sous la ligne de l'état du monde ; vers 3 m, vers 180 px, en plein cadre de la cible et boussole. Les étiquettes de la scène n'étaient cachées que sur la vie, la cible, la boussole, la petite carte et les quêtes (`HudLayoutV21.CoversPanels`, V2.95) : ni la ligne de l'état du monde, ni le coup annoncé, ni les trous entre ces lignes, ni le dessus de l'écran (une étiquette dont le centre est juste au-dessus du bord se voyait à moitié, « collée » en haut). Les étiquettes des combattants (`HudView.Overhead`) n'avaient aucun contrôle de bord, et un point tout contre la caméra (profondeur positive mais minuscule) se projetait n'importe où.
- **Règles pures** (testées hors Unity) : `WorldLabels.OnScreen(x, y, profondeur, largeur, hauteur)` (`EdS.Runtime/WorldLabels.cs`) : une étiquette n'est montrée que si son point d'ancrage est à **0,3 m au moins devant la caméra** (`MinDepth` ; le plan proche est à 0,1 m) et **dans l'écran** ; sinon rien, jamais collée au bord. `HudLayoutV21.CoversTopLines(x, y, l, h, rôle)` : une étiquette ne passe ni sur la **ligne de l'état du monde** quand un texte y est affiché, ni sur celle du **coup annoncé** quand il y en a un, chacune **à sa taille exacte** (aucune marge, aucune bande jusqu'au bord), ni **au-dessus du haut de l'écran** (coupée). Rôles (`WorldLabelRole`) : `Name` (noms, titre du héros) suit la règle ; `Target` (plaque de la cible actuelle) et `Speech` (bulles des habitants) en sont exempts. `HudLayoutV21.Shown(cible, annonce, état du monde)` dit ce qui est affiché (affichage seulement, sans toucher la disposition) ; le **cadre de la cible** ne compte dans `CoversPanels` (V2.95, avec sa marge) que s'il y a une cible. Sur PC 1 920 × 1 080 : 34 + 34 px réservés au plus, en plus de l'existant (environ 6 % de la hauteur).
- **Branchement Unity** : `HudView.Layout` donne à la disposition l'état de l'image précédente (cadre de la cible, coup annoncé, texte de l'état du monde sous la boussole : la cible et l'horloge sont posées après les étiquettes). `HudView.Overhead` (noms et barres des combattants, compagnons et mercenaires) et `HudView.Label` (PNJ, repères, silhouettes, titre du héros ; bulles des habitants avec `speech`) commencent par `WorldLabels.OnScreen` à la place de `screen.z <= 0`, puis passent par `CoversTopLines` ; une plaque montée d'un cran (V2.98) sur une ligne du haut reprend sa place. Textes flottants, `WorldMarkers.Labels`, `StageFiguresView.Labels` : profondeur minimale `WorldLabels.MinDepth`.
- **Tests** : `V32320NomsTests` (catégorie `Runtime`) : le titre posé sur la ligne de l'état du monde affichée est caché sur cinq largeurs, PC et téléphone, trois modes, avec et sans compagnon ; sans texte, rien n'est réservé à sa place ; sans coup annoncé, sa ligne non plus ; juste sous la ligne, rien n'est caché ; coupée par le haut, cachée ; la plaque de la cible, une bulle et le nom d'un PNJ en haut au milieu restent montrés ; sans cible, son cadre ne cache rien ; `OnScreen` aux bornes ; le HUD branche les règles.
- **À regarder à l'essai** : le titre du héros disparaît quand la caméra est assez rapprochée pour le poser sur la ligne de l'état du monde (quand elle porte un texte ; il revient en reculant la caméra ou quand la ligne est vide) : c'est la recommandation (cacher plutôt que déplacer), question posée à Damien. Rien n'a été vu dans Unity depuis le cloud. Relecture indépendante de la PR #392 : la première version réservait une bande fixe jusqu'au bord (environ 32 % de la hauteur sur PC), qui cachait la plaque de la cible, les noms lointains et les bulles ; remplacée par les seules lignes affichées.
- **Décision de Damien du 18 décembre 2026, 20 h 51** (réponse à la question de la PR #392, fusionnée) : caméra rapprochée, le titre de guilde du héros est **caché** (pas descendu sous la ligne du haut) : la recommandation ci-dessus est retenue, le comportement du V3.23.20 ne change pas. Inscrite dans les décisions validées de [FEUILLE_DE_ROUTE.md](FEUILLE_DE_ROUTE.md#décisions-validées) (V3.23.21).

## Menu « Éclats du Seuil » rangé, et la construction qui prépare ce qui manque (V3.23.19)

Essai en jeu du 18 décembre 2026, 14 h 40 (PC de Damien, écran de 1456 × 819). Outils de l'éditeur seulement : aucune règle, donnée, sauvegarde, aucun journal ni texte du jeu ne change. Compilé contre `tests/EdS.Unity.CompileCheck` seulement ; **rien n'est vu dans Unity depuis le cloud**.

- **La cascade de glace restait en formes simples** dans le jeu construit : le modèle Tripo (V3.23.17) ne reçoit sa matière que par « Préparer l'essai de style », et `SpaceView.Dressed` écarte un modèle sans matière. Désormais, **toute construction prépare d'abord ce qui manque** (`EdsStyle.PrepareForBuild`, `EdsStyle.Construction.cs`), sans relancer toute la préparation du style : chaque famille chargée par son nom dans `Resources` (grotte, mine, crypte, créatures et chefs des donjons, galeries, égouts, grottes noyées, lac, kit du héros, coteaux, Envers, Envers des lieux, abbaye, mine et fort, rats, vallée, **cascade de glace**) dont un modèle serait écarté par le jeu (même règle, `SpaceView.Wears`) repasse par son étape (pour la cascade : matière URP d'après `cascade_glace_couleur` et `cascade_glace_normale`, glace polie) ; les familles prêtes ne sont pas touchées. Le **Grand Solitaire** (V3.23) : si le catalogue n'a pas d'aurochs alors que le « Bull » de Quaternius est dans `Assets/Style`, il le reçoit (animations « Legacy », matière). Sans `Assets/Style`, sans modèle ou sans texture : rien n'est cassé, une note le dit dans la Console et le jeu garde les formes simples. Une famille restée sans matière (textures absentes) est notée une fois, puis n'est plus refaite aux constructions suivantes de la session tant que ses modèles sans matière et les textures de son dossier ne changent pas (chemins et empreintes de Unity : une texture renommée en « _couleur », ajoutée ou modifiée relance l'étape ; revue Codex de la PR #391) ; une étape qui échoue (shader introuvable…) est notée dans la Console et la construction continue (relecture indépendante de la PR #391).
- **Où** : « Construire le jeu pour ce PC » et « Mesures → Construire le jeu de mesure » (`EdsPcBuild`, avant le rangement des étagères) ; bouton « Build » ou « Build And Run » de la fenêtre de construction de Unity, en particulier pour le **téléphone** (`EdsBuildPreparation` : `BuildPlayerWindow.RegisterBuildPlayerHandler`, puis la construction par défaut). Toute autre construction (script) : au début, une vérification qui ne change rien avertit dans la Console si un modèle serait encore écarté (réimporter un modèle pendant la construction n'est pas sûr).
- **Autres modèles récents** (V3.23.x) vérifiés : la cascade de glace était le seul modèle chargé par son nom ajouté depuis la V3.18.1 ; l'aurochs dépend du catalogue (traité ci-dessus) ; les icônes peintes de la pêche ont leurs réglages d'import automatiques (`EdsInterfaceTextures`). Un test exige que chaque dossier de modèles de `Assets/EdS/Modeles/Resources` et chaque étape « …Pieces(notes) » de la préparation figurent dans la liste de la construction.
- **Menu rangé** : il dépassait l'écran (83 entrées à la racine, dont 64 essais) ; les entrées du bas, dont « Préparer l'essai de style », étaient inaccessibles. La racine n'a plus que **19 entrées** (un test exige au plus 20), dans cet ordre, les groupes séparés par un trait (priorités explicites des `MenuItem`) :
  - Construire le jeu pour ce PC ; Régler le projet pour ce PC ; Préparer l'essai de style ; Préparer et lancer l'essai ; Lancer l'essai (déjà préparé) ; Vérifier l'essai ; Sauvegarder le dossier des ressources ;
  - Créer la scène de démarrage ; Configurer le rendu URP ; Préparer l'interface (TextMeshPro) ; Appliquer l'icône de l'application ; Importer les personnages MakeHuman ; Textures intégrées des modèles (Sketchfab) ; Textures des bâtiments (netteté en qualité Basse) ; Textures : chargement progressif (lancement plus court) ; Shaders : relever en jouant (lancement plus court) ; Poses calmes des villageois (sans tout préparer) ;
  - **Mesures** → Construire le jeu de mesure (Profiler), Analyser le relevé du lancement (Profiler), Rapport du catalogue (tailles par famille) ;
  - **Essais** → vingt-deux sous-menus (V3.24.7 : « Lune fendue » ; V3.26.2 : « Lumière » ; V3.26.3 : « Façades » ; V3.26.5 : « Sol » ; V3.27.0 : « Impacts » ; V3.28.1 : « Dessous » ; V3.28.2 : « Campagne ») (l'ancien « Essai de la météo : averse » devient « Essais → Météo → Averse ») :

| Sous-menu de « Essais » | Ancien début du nom | Entrées |
|---|---|---|
| Automatique | Essai automatique : | Parcours complet, Dessous |
| Journée du village | Essai de la journée du village : | 5 h 30, l'aube (Firmin au fournil) ; 9 h 15, le marché ; 12 h 15, midi ; 14 h 30, l'après-midi ; 19 h 45, la taverne ; 22 h 15, chacun rentre ; La prochaine averse (on s'abrite) |
| PNJ qui changent de lieu | Essai des PNJ qui changent de lieu : | 6 h 25, Rosalie va prier à la chapelle ; 11 h 55, le puits et la salle à midi ; 15 h 25, la tournée de Frère Anselme ; 15 h 55, Mathurin sort fumer ; 18 h 25, la salle de l'auberge se remplit |
| Chemins | Essai des chemins : | 11 h 30 (les PNJ traversent le bourg) ; 19 h (portes de l'auberge, passants) |
| Boutiques | Essai des boutiques : | Mercredi de marché, 6 h 30 (installation) ; Mercredi de marché, 9 h (marché) ; Mercredi de marché, 18 h (démontage) ; Jeudi, 10 h (place calme) ; Mardi, 5 h (avant la première fournée) ; Mardi, 6 h (pains chauds) ; Mardi, 19 h 15 (rupture du soir) ; Lundi, 10 h (jour de repos du fournil) ; Dimanche, 10 h (Garin et Bertille fermés) |
| Fêtes | Essai des fêtes : | Jour de marché, 8 h ; Semailles, 9 h ; Fête des Moissons, 10 h 30 ; Veillée des Contes, 19 h ; Le lendemain, 9 h (stock regagné) |
| Météo | Essai de la météo : | Pluie fine ; Averse ; Orage ; Brume du matin ; Ciel couvert ; Temps clair ; Temps du monde (ne plus forcer) ; V3.24.5, date d'essai donnée au cœur : Printemps (crue des gués) ; Été (incendie des champs) ; Date réelle (ne plus forcer) |
| Lune fendue | (nouveau, V3.24.7) | date d'essai donnée au cœur, avec la sauvegarde d'essai « lune » : Nuit Rouge ; Veille (la lune rosit) ; Date réelle (ne plus forcer) |
| Nuit | Essai de la nuit : | Avancer la partie à 21 h 55 ; Avancer la partie à 4 h 55 ; Avancer la partie à minuit |
| Lumière | (nouveau, V3.26.2) | affichage seul, le héros sur la place du Bourg : Photos de la place ; Montrer midi ; Montrer le soir (20 h 30) ; Table et heure du monde |
| Façades | (nouveau, V3.26.3) | affichage seul, mode Jeu : Sans le détail de près ; Détail renforcé ; Toutes les fenêtres allumées (la nuit) ; Réglages du jeu |
| Sol | (nouveau, V3.26.5) | affichage seul, mode Jeu : Sol trempé, sans pluie ; Relief renforcé ; Sans usure ni bords irréguliers ; Réglages du jeu |
| Impacts | (nouveau, V3.27.0) | affichage seul, mode Jeu, une bête à moins de 30 m : Toutes les sortes, une par seconde ; Les sept matières, une par seconde ; Coup léger ; Coup lourd ; Coup critique ; Coup de grâce ; Reçu de la droite ; Reçu dans le dos ; Gardé ; Garde brisée ; Parade parfaite ; Réglages du jeu |
| Dessous | (nouveau, V3.28.1) | mode Jeu dans l'éditeur, héros dans les Vallons, **sauvegarde d'essai** : Photos |
| Campagne | (nouveau, V3.28.2) | mode Jeu dans l'éditeur, héros dans les Vallons, **sauvegarde d'essai** : Photos ; Photos d'été |
| Saisons | Essai des saisons : | Printemps ; Été ; Automne ; Hiver ; Saison du monde (ne plus forcer) |
| Animaux | Essai des animaux : | L'aube des cerfs ; Le crépuscule des lièvres ; La brume (loups gris et échos) |
| Bêtes qui se promènent | Essai des bêtes qui se promènent : | Le matin (harde, meute, sangliers) ; Le crépuscule (lièvres) |
| Événements | Essai des événements : | L'attaque du hameau maintenant ; Ouvrir une faille du Seuil ; La chasse de l'aube (loups et sangliers) |
| Seuil qui grandit | Essai du Seuil qui grandit : | Une cicatrice aux ruines (palier 1) ; Une cicatrice aux ruines (palier 3, échos rôdeurs) ; Une cicatrice au lac (palier 1) ; Une cicatrice dans le pré (palier 2) ; Avancer de 2 jours du monde ; Avancer de 6 jours du monde ; Effacer toutes les cicatrices |
| Suites du Seuil | Essai des suites du Seuil : | Propager une cicatrice (des ruines vers le lac) ; Lancer la quête de Sœur Albe (une cicatrice, deux éclats) |
| Compagnon | Essai du compagnon : | Montrer Pain-d'Épice ; Ne plus forcer |

- Les guides d'essai (`ESSAI_V1.10.md`, `PERFS.md`, ce document) citent les nouveaux chemins ; les comptes rendus d'essais passés gardent les anciens noms.
- **Limites** : rien n'a été vu dans Unity ; le bouton de la fenêtre « Build Profiles » de Unity 6 doit passer par le gestionnaire enregistré (`RegisterBuildPlayerHandler`) : à confirmer à la première construction pour téléphone (sinon, l'avertissement de la Console le dit, et « Préparer l'essai de style » reste le recours) ; la vérification charge les modèles des familles (quelques secondes avant chaque construction).

## Un seul bouclier sur le héros (V3.23.18)

Essai en jeu de Damien du 18 décembre 2026 à 14 h 28 (photo) : le héros Bastion porte le pavois des hautes pierres et la lame de la tour ; le bouclier est **dédoublé** : le pavois du kit tenu devant, et un écu pointu (bleu sombre et vert, liseré doré) qui le traverse en biais, sur le même avant-bras. Affichage seulement : aucune règle, donnée, sauvegarde ni journal ne change.

- **Ce qu'on sait** : le grand bouclier est bien le pavois du kit (`pavois_heros` : planche droite à bord blanc, bandes vertes, traverse en haut, vérifié sur son maillage et sa texture). L'écu pointu n'est ni le pavois une deuxième fois ni l'écu du kit (bleu et ocre, bord gris) : le plus probable est **l'écu du paladin de Mixamo** (dans son modèle), qui aurait dû être caché pour un pavois (`HeroKit.ReplacesBodyShield`) et qui est resté visible. La cause exacte n'est **pas établie avec certitude** sans Unity : soit la pièce du paladin n'était pas dans la liste des pièces à cacher (relevée seulement parmi les rendus actifs, et seulement si son nom contenait « shield »), soit elle a été rallumée après coup, soit un corps du héros resté d'un remplissage précédent (deux remplissages de l'arène entremêlés) se tenait dans le nouveau.
- **Correction** (`GearLook.cs`, `ArenaView.cs`, règles pures dans `HeroKit`) :
  - une seule pose : `HeroKit.ShieldSources` donne les sources à essayer dans l'ordre (kit puis bouclier du corps pour un pavois ou une rondache sur le paladin ; bouclier du corps seul pour un écu ; kit, copie du bouclier du paladin, formes simples pour un corps sans bouclier) ; la première posée est la seule, et le bouclier du corps n'est montré que s'il est cette source (`ShowsBodyShield`) ;
  - pièces de bouclier du corps reconnues par `HeroKit.IsBodyShieldPart` (« shield », « bouclier », « buckler », sans les supports posés ni les modèles du kit), **actives ou non** ; à chaque image, une pièce qui doit être cachée et qu'un autre a rallumée est éteinte à nouveau (rien n'est rallumé hors changement : le souvenir de Galeran garde le corps caché) ; même garde pour l'épée du corps ;
  - à chaque changement d'équipement, tout support resté sur le corps (« Bouclier ( », « Arme ( », « Cape ( », `HeroKit.IsGearHolder`) est détruit avant d'en poser un nouveau ;
  - un nouveau corps du héros défait d'abord le précédent et ce qu'il porte (`ArenaView.PopulateSteps`), même s'il n'était plus dans la liste des corps.
- **L'épée** : sur la photo, la lame part de la main vers le haut, derrière l'épaule, la poignée sous la main : c'est la garde au repos du paladin (son épée, dans son modèle) ; rien d'anormal vu, une seule épée. L'épée du corps ne se montre que si aucune arme n'est posée à sa place (jamais deux épées).
- **À regarder à l'essai** : la console écrit une ligne à chaque changement d'équipement visible, par exemple « Équipement visible (V3.23.18) : bouclier Tower par Kit ; pièces de bouclier du corps : Paladin_J_Nordstrom_Shield (cachées) ; arme Sword (celle du corps) ». Si l'écu se voit encore : noter cette ligne (en particulier « aucune » pièce de bouclier, ou « bouclier fondu dans un maillage du corps », qui voudrait dire que l'écu fait partie d'un autre maillage et ne peut pas se cacher pièce par pièce), et regarder dans la hiérarchie (Scene, en jeu) ce qui pend sous `mixamorig:LeftForeArm` du héros et s'il y a deux corps du héros.
- Tests : `V32318BouclierTests` (règle pure : jamais deux boucliers, pour toute forme, corps avec ou sans bouclier et toute machine ; le cas de la photo ; noms reconnus ; gardes dans le code Unity). Compilé contre `tests/EdS.Unity.CompileCheck` ; **rien n'est vu dans Unity depuis le cloud**.

## La neige qui tombe et la cascade de glace sculptée (V3.23.17)

Décisions de Damien du 18 décembre 2026, 0 h 22 (réponses aux questions de la PR #387) : neige qui tombe à la place de la pluie en hiver ; dépense acceptée pour un modèle Tripo de cascade de glace ; seul le lac gèle. Règles dans [MONDE.md](MONDE.md#la-neige-qui-tombe-et-la-cascade-de-glace-sculptée-v32317). Compilé contre `tests/EdS.Unity.CompileCheck` seulement ; **rien n'est vu dans Unity depuis le cloud**.

- **Neige** (`StyleWeather`) : à chaque image, la part de neige (`SnowfallLooks.SnowShare(SeasonView.Shown, sol sous la caméra)`) partage la chute montrée (`SnowfallLooks.Split`) : la pluie (gouttes, éclaboussures, pluie de synthèse) baisse d'autant, les **flocons** prennent le reste. Flocons : particules « lueur » face à la caméra (`Billboard`), blanches (alpha 0,85), tournées au hasard, 0,04 à 0,09 m (0,06 à 0,12 sur téléphone), qui tombent à 0,9 à 1,5 m/s et **dérivent** (module de bruit : force 0,6, fréquence 0,3, défilement 0,15, deux octaves ; une seule, qualité basse, sur téléphone). Quantités selon la machine (`SnowfallLooks.Profile(DeviceQuality.Tier)`) : PC 2 400 flocons au plus, 140 par seconde, boîte de 30 m ; PC modeste 1 200, 70, 24 m ; téléphone 500, 29, 18 m. La colonne suit la hauteur de la caméra (`SnowfallLooks.Column`, comme la pluie) : le plafond n'est jamais dépassé (testé). Rien à l'abri ni pendant le souvenir de la Rupture (mêmes conditions que la pluie). La **nappe de pluie du catalogue** (`StyleAudio`) baisse de la même part (`StyleWeather.SnowShare`) : la neige tombe sans bruit de pluie. À l'abri, on entend la chute entière, non partagée (`SnowfallLooks.HeardRain` : la saison d'une pièce garde son hiver, mais la pluie sur le toit s'entend comme avant ; revue Codex de la PR #389 : la pluie de synthèse se coupait en hiver à l'intérieur). Le menu d'essai de la météo (temps forcé) montre de la neige en hiver.
- **Cascade de glace sculptée** (`WaterfallFlow`, `IceFallLooks`) : une fois la chute prise (`IceFallLooks.Shown` : même seuil arrondi que le rideau, `CurtainFrom`), le modèle `Resources/Cascade/cascade_glace` (cherché une fois, écarté s'il n'a pas reçu ses matières : `SpaceView.Dressed`) est posé d'après `IceFallLooks.Pose` : face de glace vers le large, largeur de la nappe à mi-hauteur, de la lèvre à 0,25 m sous l'eau, épaisseur à la plus petite des deux échelles, avant du pied au pied de la nappe (le pan de roche du dos rentre dans la falaise) ; mise à la taille d'après ses bornes visibles mesurées une fois, **en gardant la transformation d'import du FBX** sous « pose » (comme `SpaceView.ValleyPose` ; revue Codex de la PR #389 : la mesurer puis l'effacer pouvait coucher ou déformer la cascade), échelle avant le lacet. `IceFallLooks.ModelSize` (mesures de l'atelier) ne donne que l'épaisseur voulue ; la mise à la taille suit les bornes réelles. La nappe d'eau, le rideau, les colonnes et le dôme simples se cachent. Pendant la formation (gel sous 0,5), les colonnes simples s'allongent comme au V3.23.15. **Repli** : sans le modèle, les formes simples du V3.23.15. Le **rideau vu de la grotte** garde les formes simples (le modèle est fait pour être vu de face). Modèle et bornes oubliés à chaque changement de zone (`WaterfallFlow.ForgetSculpture`). Matière : étape « Préparer l'essai de style » (`EdsStyle.Cascade.cs` : matière URP d'après `cascade_glace_couleur` et `cascade_glace_normale`, poli 0,75) ; depuis la V3.23.19, aussi faite par toute construction du jeu si elle manque (`EdsStyle.PrepareForBuild`).
- **Le modèle** : généré par Tripo le 18 décembre 2026 (une seule tentative, texture détaillée, 40 000 faces demandées, **30 crédits**), fini dans Blender (`scripts/atelier/cascade/` : face de glace vers −Y, hauteur 11 m, 12 000 triangles, soudé, textures 1 024 px) : 6,47 × 6,07 × 11,02 m ; fichiers : FBX 1,0 Mo, couleur JPEG 0,16 Mo, relief PNG 0,87 Mo (**2,0 Mo** en tout). Planche de contrôle : `docs/cartes/kit_cascade_glace.jpg`.
- **Relecture indépendante de la PR #389** : en réseau, `SeasonView.SyncServer` montrait la saison brute du serveur même dans l'Envers (neige qui tombe, neige au sol et teinte d'hiver un jour d'hiver) ; la saison affichée suit maintenant **une seule règle** en solo et en réseau (`SeasonLook.Displayed` : Envers → son automne figé, abri → ni neige ni glace). À l'abri, le son de la pluie sur le toit ne baisse plus avec la neige (`StyleWeather.SnowShare` : le partage réellement affiché, 0 à l'abri). Le matériau des flocons est libéré avec les autres à la fin de l'aventure.
- **Limites** : rien n'a été vu dans Unity ; la glace est opaque (matière URP « Lit » polie : le bleu pâle vient de la texture, pas d'un vrai rendu translucide) ; la cascade n'est pas lissée d'un gel à l'autre (elle apparaît d'un coup au seuil du rideau, comme le rideau simple) ; les flocons ne se posent pas (la neige au sol reste celle de `SnowCover`) et traversent les toits comme la pluie ; aucun son propre à la neige.


## Les Vallons au max à l'écran (V3.23.26)

Décision de Damien du 19 décembre 2026, 14 h 33. Règles dans [MONDE.md](MONDE.md#les-vallons-au-max--échos-de-la-brume-coffre-des-bergers-sous-la-neige-neige-qui-se-pose-v32326). Compilé contre `tests/EdS.Unity.CompileCheck` seulement (bouchons ajoutés : `Graphics.DrawMesh`, `ParticleSystem.Particle`, `GetParticles`, `SetParticles`) ; **rien n'est vu dans Unity depuis le cloud**. Aucun modèle acheté (aucun crédit Tripo).

- **Échos de la brume** (`EchoGhosts`, `EchoLooks`, sorte `EchoKind.Mist` pour « loup_echo_brume… ») : le modèle du loup habillé du shader des échos, **gris de brume et violet** (le plus transparent : solidité 0,42, scintillement 0,75). **Souvenir en morceaux** (direction artistique, sujet 49) : toutes les 0,24 s, la pose du moment est **cuite** (`SkinnedMeshRenderer.BakeMesh`, maillages faits une fois par écho et réutilisés, détruits avec lui) et redessinée en **silhouette figée** qui s'efface en 0,72 s (`Graphics.DrawMesh`, son propre matériau d'écho, la moitié de sa solidité au départ) : 3 silhouettes sur PC, 2 sur PC modeste, 1 sur téléphone (`EchoLooks.Repeats`) ; **l'image saute** par moments (`EchoLooks.Jump` : une tranche de 0,9 s sur deux, 0,08 s, de 0,12 à 0,3 m de côté : il pâlit, sa copie se montre décalée) ; des **éclats violets** se détachent du corps (4 par seconde, 2 sur téléphone). Les échos de la nuit, des failles et la brume de la V2.4 gardent leur rendu.
- **Coffre des bergers** (`ExplorationView`, `ExplorationMark.Snow`) : l'hiver, dehors, non ouvert : **dôme de neige tassée** (`ExplorationLooks.Dome` : rayon de la demi-diagonale du coffre plus 0,25 m, hauteur du coffre plus 0,12 m), un **coin du couvercle** qui dépasse, deux mottes ; à l'ouverture par F, une **bouffée de neige** (`Effects.SnowPuff`) et le coffre ouvert dans un **bourrelet** de six mottes ; hors de l'hiver, le coffre ordinaire.
- **Neige qui ne traverse plus les toits** (`StyleWeather`, `SnowShelter`) : les obstacles à toit de la carte montrée (`SnowfallLooks.Roofed` : maisons, auberge, chapelles, granges, puits, étals, tours, tentes, moulins, cabanes, bergerie, château, chai, pressoir, refuge, poste, forge… ; ni ruines, ni haies, ni bois) remplissent une **grille d'un mètre** autour de la caméra (côté de la boîte des flocons plus 12 m, refaite quand la caméra s'éloigne d'un huitième du côté ou que la carte change : aucun flocon n'en sort entre deux constructions) avec la hauteur de leur faîte (murs du bâtiment plus 3 m ; 4,5 m sans murs connus ; la tour à 12 m), débord de 0,6 m compris ; une image sur deux (une sur trois sur téléphone), un flocon entré sous un toit **disparaît**. Les toits gardent leur neige posée (`SnowCover`).
- **Neige qui se pose** (`SeasonView.Settle`, `SnowfallLooks.Settle`, `GroundSnow`) : pendant la chute, une **fine couche** monte doucement (pleine en 4 min sous une chute pleine ; au plus la moitié de la neige de plaine à son plein) et fond en 15 min une fois la chute finie ; le sol montre la plus forte de la neige de la saison (la neige de plaine déjà dessinée) et de cette couche, dehors et là où il neige seulement (ni à l'abri, ni dans l'Envers) : jamais moins que la neige de plaine. Revue Codex de la PR #399 : plaine et col séparés (`SnowfallLooks.Ground`) : la plaine (`_EdsSnow`, sans limite d'altitude) ne prend la neige fraîche que selon sa part de neige (hiver, neige de plaine, glace : `LowlandShare`), le col (`_EdsSnowPass`, masqué sous sa limite par les shaders) selon la sienne (`PassShare`) ; rien ne dépend de la hauteur de la caméra : une chute au col au printemps ne blanchit jamais la plaine, et la couche fond au lieu de disparaître d'un coup. La neige posée sur les toits, rochers et murets (`SnowCover`, `EdS/Neige`) suit la même valeur.
- **Son de la neige** (`SnowfallLooks.Hush`, fait par le code, aucun fichier) : un **souffle doux et étouffé** (bruit filtré deux fois vers les graves, qui ondule en 3,7 s, boucle de 6 s en fondu), dehors seulement, à 0,55 au plus de la nappe d'ambiance, selon la chute de neige montrée ; la pluie baisse déjà de la part de neige (V3.23.17) : on n'entend plus la pluie quand il neige. Quantités selon la qualité graphique : flocons (V3.23.17), silhouettes répétées, éclats, contrôle des toits une image sur deux (une sur trois sur téléphone). Relecture indépendante de la PR #399 : silhouettes à l'échelle de l'écho (`lossyScale`), matériaux gardés (aucun tableau par image), grille des toits agrandie, contrôle moins fréquent, neige fraîche remise à zéro avec la saison.
- **Limites** : rien n'a été vu dans Unity ; les silhouettes des Échos sont cuites du modèle animé (coût mesuré nulle part : dix Échos au plus, deux par volume) ; un flocon disparaît sous un toit sans se poser dessus (le toit garde la neige de `SnowCover`) ; les bâtiments du décor qui ne sont pas des obstacles de la zone (accessoires, maisons faites par le code seulement) ne protègent pas de la neige ; le son est une synthèse (un fichier CC0 « neige » pourrait le remplacer plus tard).
## Défauts de l'essai du 15 décembre 2026 (V3.23.10)

Essai en jeu du 15 décembre 2026 (build de `main` 765c817, écran de 1456 × 819 en capture), règles du monde dans [MONDE.md](MONDE.md#défauts-de-lessai-du-15-décembre-2026-v32310). Compilé contre `tests/EdS.Unity.CompileCheck` seulement ; **rien n'est vu dans Unity depuis le cloud**.

- **Forge poussée** (`AdventureBook.Upgrades.cs`) : sur une pierre sertie, le bouton « Retirer · 1 argent 80 cuivre » (110 px, une ligne, capitales espacées) débordait des deux côtés : sur « Briser » et hors du cadre. La ligne suit maintenant une règle pure (`EdS.Runtime/ForgeLayout.cs`, testée) : le nom (192 px), « Briser » (84 px), puis « Retirer » (150 px) **sur deux lignes, le prix abrégé dessous** (« 1 ar 80 cu », textes `text.ui.money.short.*`), côte à côte, 8 px entre eux, dans la ligne de 460 px. Le prix des pierres livrées tient à sa taille (12) ; le plus long que le validateur accepte (« 214748 or 36 ar 47 cu ») tient au plus petit du texte qui rétrécit (55 %).
- **Souvenir passé** (`StoryStage.Draw`) : la légende et le bandeau sont dessinés en OnGUI, donc au-dessus des panneaux uGUI. Un panneau ouvert (atelier, journal…), la pause ou les talents **effacent la légende** (le texte de repli du souvenir reste dans les découvertes du journal) et cachent le bandeau. **Voulu** : « Passer (X) » montre le texte de repli du souvenir (`scenes[].text`, 7 à 18 s) pour qu'un joueur qui saute la scène sache ce qu'il a manqué (V1.9.8, relecture de la PR #96).
- **Guilde** (`AdventureBook.Guild.cs`, `AdventureBook.Mercenaries.cs`) : le titre de la colonne suit l'onglet (« Contrats du jour » ou « Mercenaires de la Guilde ») ; sous les mercenaires, les flèches des pages des contrats sont cachées (`Pager.Hide`) et l'aide parle des mercenaires. « Passer l'épreuve » n'est montré que s'il y a une épreuve (`GuildCardView.TrialShown`) : au plus haut rang ouvert (E dans les Vallons), le bouton grisé ne pouvait rien faire ; la raison (« Le rang suivant viendra avec les autres régions. ») reste écrite au-dessus.
- **Un seul Gaspard** (`WorldMarkers` par `AdventureSession.NpcStage`) : quand Gaspard est un compagnon actif et debout, son PNJ est caché (repère « absent » à sa place de jour) ; le corps du compagnon le montre. Invite « F : parler à Gaspard » quand rien d'autre n'est à portée (`TroopNpcInReach`), où qu'aille la troupe (intérieurs compris).
- **`StageFiguresView.cs`** (créé par `EdsGame`, rendu au changement de zone) : les silhouettes placées par le cœur (`AdventureSession.StageFigures`), corps habillés comme les PNJ (`StyleLook.Dress`, sinon la capsule), nom au-dessus à moins de 14 m : le **juge du concours** (Maître Eudes) derrière sa table tout le jour du concours, les **quatre rivaux** (Fulbert et Aubry au ponton de l'ouest, Perrine et Isaure à la rive est ; décision de Damien du 15 décembre 2026) à leur poste pendant les heures du concours, **Brisecanne** couché devant le chenil avant son dressage, puis sur les talons du héros (1,8 m derrière lui, 5,5 m/s) pendant le dressage, le corps du compagnon Brisecanne (loup à 0,7 m, comme au combat). Le **chenil** de la ferme (formes simples : niche de planches, toit à deux pans, gamelle, enclos bas) près de la porte de la maison paysanne (`FarmKennel`).
- **Limites** : rien n'a été vu dans Unity ; les rivaux ne lancent pas de ligne (debout, tournés vers l'eau) ; le chien qui suit ne contourne pas les obstacles (ligne droite, il rattrape sa place au-delà de 8 m d'un coup) ; le chenil n'a pas de modèle (formes simples, aucun achat).

## À qui parle F, et des noms au-dessus des têtes (V3.23.16)

Essai en jeu du 18 décembre 2026 vers 0 h 15 (build de `main` f515c10). Cœur seulement (`EdS.Runtime`), aucun script Unity changé : l'invite de la touche F (`EdsGame`, `NpcInReach`) et la touche elle-même suivent le même choix ; aucun format changé, textes inchangés (0.62.0).

- **Le F parlait au mauvais PNJ** : sauvegarde d'essai `proces-capitaine` (PR #386), le héros à 2,5 m du capitaine Bérenger et face à lui, F ouvrait Mâchefer dans sa cage (plus proche), puis Gaspard, qui suit la troupe et reste toujours le plus proche ; le capitaine n'a jamais pu être choisi. `AdventureSession.NpcInReach` ne prend plus le plus proche mais le choix de `Interlocutors.Choose` (pur, entiers seulement), dans l'ordre : (1) un PNJ qui suit la troupe passe en dernier dès qu'un autre PNJ est à portée (3 m), sauf s'il est attendu par l'étape de la quête montrée : il garde alors son rang de PNJ attendu (relecture indépendante de la PR #388) ; (2) le PNJ que le héros regarde (cône de 90°, 45° de chaque côté du regard du moteur, `Angles.WithinArc` ; décision de Damien du 18 décembre 2026 : 90° gardé) ; (3) le PNJ que l'étape en cours de la quête montrée attend (« parle à »), puis celui qu'attend l'étape d'une autre quête commencée (parler ou livrer) ; (4) le plus proche ; (5) l'identifiant. Seul à portée, un PNJ est choisi comme avant ; Gaspard reste « discret » hors de ses étapes (V3.23.10).
- **Lieux d'essai devant un PNJ** : chaque lieu d'essai qui a une cible où se tient un PNJ (`guilde`, `chenil`, `machefer`, `runes`, et les lieux `proces-…` de la PR #386 dès qu'ils sont dans `main`) donne ce PNJ comme interlocuteur de F au départ (test). Les places de départ ne changent pas : le héros part déjà face à sa cible (V3.23.11), et le regard passe maintenant avant la distance. Vérifié sur une fusion locale avec la PR #386 : sans le nouveau choix, `proces-capitaine`, `proces-verdict` et `proces-verdict-sans` donnaient Mâchefer ; avec, le capitaine.
- **Nom brut au-dessus d'un ennemi** : « ECHO NUIT COL PASSAGE » (écho de la nuit au col, population `echo_nuit_col_passage`, près de Givre-Crin la nuit d'hiver) était l'identifiant `echo_nuit_col_passage1` mis en mots par le repli de `DisplayNames` (étiquettes au-dessus des têtes et fiche de la cible). 45 sortes d'ennemis des zones du jeu n'avaient pas de nom de table : 39 en reçoivent un dans `DisplayNames` (« Écho de la nuit du col », « Loup d'hiver du col », « Bandit du fort », « Rôdeur du péage », « Gardien de la grotte », « Le vieux Brunot », « Le Grand Solitaire enragé »…), les 6 noms d'un mot déjà justes (« Loup », « Sanglier », « Cerf », « Ours », « Ourse », « Archer ») y sont inscrits tels quels. `DisplayNames.IsNamed` dit si un nom vient d'une table ; un test lit tous les combattants de `scenarios/zones/*.json` (hors pièges, sans étiquette) et exige un nom pour chacun ; un autre vérifie que les noms à article (« Le vieux Brunot », « Le Grand Solitaire… », « Le Borgne », « L'abbé renversé ») passent intacts par `FrenchText` (« du vieux Brunot », « au Grand Solitaire »).
- **Limites** : rien n'a été vu dans Unity ; le regard est celui du moteur (sens de la dernière marche, ou celui de la reprise) : tourner seulement la caméra ne change pas l'interlocuteur. Le souvenir d'ouverture qui reparaît par-dessus les dialogues est traité par la PR #386.

## Grand Solitaire vaincu à l'écran (V3.23.12)

Essai en jeu du 15 décembre 2026 ([MONDE.md](MONDE.md#le-grand-solitaire-vaincu-sans-que-le-joueur-le-voie-v32312-essai-en-jeu-du-15-décembre-2026)). Compilé contre `tests/EdS.Unity.CompileCheck` seulement ; **rien n'est vu dans Unity depuis le cloud**.

- **Forme vaincue** (`ArenaView`, `AurochsModel.Fall`) : le corps habillé du modèle de l'aurochs gardait sa marche (ou son attente) en boucle une fois mort, debout et assombri. À sa mort, il joue son clip de mort une fois et le tient (`Wildlife.AurochsClip`, testé hors de Unity : « …|Death », sinon un nom qui commence par « death », « die » ou « dying ») ; sans clip de mort, il se couche sur le flanc (comme les formes simples, `WildlifeLook`). Vivant, le choix ne change pas (la marche, sinon l'attente ; jamais « manger »).
- **Repère** : `MapMarkerKind.WorldBoss` (violet vif, `HudView.WorldBossColor`) sur la mini-carte (au bord s'il est loin) et sur la carte du livre (avec son nom, à travers le brouillard).
- **Ligne d'état** : « Le Grand Solitaire est vaincu depuis N min : les Vallons respirent » pendant 10 min (cœur, `WorldBossStatus`).
- **Compagnons au repli jusqu'au premier coup du héros** (décision de Damien du 15 décembre 2026, règle du cœur) : à l'engagement, Gaspard et Cendre partent tous deux au point de repli (`CompanionFallbackView`, deux lignes grisées « — attend au point de repli » dans le panneau, en-tête vide faute de combattant) ; au premier coup du héros sur le boss, le premier revient se battre près de lui. Rien de nouveau à dessiner.
- **À vérifier en jeu** : la chute du « Bull » (nom réel du clip de mort dans le projet), le repère sur la mini-carte pendant qu'il erre, et qu'un clic ou Tab ciblent bien la forme vivante (le rejeu le cible tout seul à 21 h 55 min 59 s).

## Grand Solitaire à l'écran et touche de pêche (V3.23.5)

Essai en jeu du 14 décembre 2026 ([MONDE.md](MONDE.md#le-grand-solitaire-à-lécran-et-la-pêche-v3235-essai-en-jeu-du-14-décembre-2026)). Compilé contre `tests/EdS.Unity.CompileCheck` seulement ; rien n'est vu dans Unity depuis le cloud.

- **Grands avis** (`EdsGame`) : chaque nouvel avis du Grand Solitaire (`AdventureSession.WorldBossAnnounced` : trois signes, apparition, cible, assaut, issue) s'écrit en grand au-dessus du héros (`LastWorldBossAnnounce`, violet, 4,5 s : durée propre d'un écrit, `Floating.Seconds`) avec un grondement ; la ligne d'état montre les signes, leur direction et le temps avant l'apparition.
- **Corps** : `ArenaView` montre la forme hors de la ligne de vue (`StyleRules.AlwaysShown`) ; `SectorCrowdView` l'habille de l'aurochs (`AurochsModel.Dress`, sinon ses formes simples) ; elle mugit en attaquant, au plus une fois toutes les 8 s (`SyncGestures`, case `StyleSlot.Aurochs`) ; la ligne d'état dit « au loin » sans place du héros.
- **Pêche** : « Ça mord ! » s'écrit au-dessus du héros avec un son (`BitesAnnounced`) ; après la fenêtre, l'invite dit que le poisson a filé.

## Pêche à l'écran (V3.23)

Chantier V3.23 « Ce qui reste à moitié » ([plan des Vallons au max](PLAN_VALLONS_AU_MAX.md), règles dans [MONDE.md](MONDE.md#pêche-à-lécran-pêche-sous-la-glace-et-concours-du-lac-v323)). Affichage seulement : la pêche est réglée par le monde.

- **`FishingView.cs`** (créé par `EdsGame`, comme l'exploration) : ligne à l'eau (`AdventureSession.LineState`), une **canne** (poignée de liège, scion sombre qui s'affine, moulinet) tenue près de la main droite, levée puis abaissée en fouettant au lancer, posée en attente, qui tremble quand ça mord, relevée d'un coup à la prise ; la **ligne** (`LineRenderer`, 14 points, détendue en attente, tendue quand ça mord) ; le **bouchon** rouge et blanc qui vole sur un arc pendant 0,8 s, se pose à 6 m devant le héros, flotte (petites touches pour rien toutes les 4,5 s), **plonge et secoue** quand ça mord, reste immobile si la touche est passée ; le **poisson** qui sort de l'eau jusqu'à la main après une prise (0,9 s). Pêche sous la glace : la ligne descend dans le trou, au pied du héros. **Trous dans la glace** (trou sombre, bord de neige, seau, tabouret), montrés seulement glace praticable ; **table du juge** du concours (plateau, fanion, balance, registre). Règles pures testées : `EdS.Runtime/FishingLook.cs` (`V323PecheTests`).
- **Invites** (`EdsGame.AdventureHint` → `AdventureSession.FishingHint`) : « F : pêcher depuis le ponton de l'ouest du lac (Ver de terre × 12) », « F : ferrer ! », « F : ramener la ligne (attends que le bouchon plonge) », « F : prix du concours » ; sans appât : « Poste de pêche : il te faut un appât… ».
- **Carnet de pêche** (`AdventureBook.Fishing.cs`) : bouton « Pêche » sur la page du journal (J) ; lancers et prises, chaque espèce (prises et plus belle taille, ou « jamais prise »), les postes (ceux de la glace marqués « l'hiver, sur la glace ») et le concours du lac (prochain, en cours avec ta meilleure prise, classement une fois fini). Données du cœur : `AdventureSession.FishingNotes`.
- **Bouchon d'API** : `LineRenderer` ajouté à `tests/EdS.Unity.CompileCheck/UnityApiStubs.cs`.
- **Modèles 3D utiles** (à faire plus tard, sans crédits Tripo dépensés ici) : canne à pêche en bois avec moulinet (2,6 m), bouchon peint, cinq poissons des Vallons et les deux de la glace (posés sur la table du juge et dans la main), trou de pêche dans la glace avec son bord, seau et tabouret de pêcheur, table du juge avec balance et fanion.
- **Limites** : rien n'a été vu dans Unity (compilation contre les bouchons et règles testées seulement) ; pas de geste de lancer du héros (le corps ne bouge pas, seule la canne) ; la canne n'est pas tenue par l'os de la main (à régler dans Unity : `FishingView`, décalage de la main) ; l'arme reste visible pendant la pêche ; la hauteur de l'eau sous le bouchon est supposée (`StyleRules.WaterLevel` sous le sol du héros).

## Défauts d'affichage du livre d'aventure (V3.23.4)

Deux défauts du jeu vus le 14 décembre 2026 (build de `main`, écran de 1456 × 819). Règles portables dans `EdS.Runtime/BookLayout.cs` (testées par `V3234InterfaceTests`) ; le dessin reste dans `AdventureBook*.cs`.

- **Journal, colonne « Découvertes »** (`AdventureBook.Discoveries.cs`) : chaque entrée avait une hauteur fixe de 64 et la colonne n'en posait que neuf ; une entrée de huit lignes (« Souvenir de la Rupture… ») débordait sur la suivante. Maintenant chaque entrée prend la hauteur de son texte (`UiText.PreferredHeight`, mesure de TextMeshPro, ou l'estimation de `BookLayout.EntryHeight` si elle est plus grande), la colonne (196 à 836) est coupée en pages (`BookLayout.Pages`, au plus 16 entrées par page) et des boutons « < 1 / 2 > » (40 de haut) à droite du titre tournent les pages, à la souris comme au doigt ; la liste changée ramène à la première page, le titre suit la langue. La liste est relue deux fois par seconde au plus ; les lignes ne sont reposées que si la liste ou la page change (aucune allocation par image).
- **Fosse** (`AdventureBook.Arena.cs`) : conditions et récompense d'une épreuve tenaient sur une seule ligne sans retour et pouvaient déborder de la carte. Elles s'arrêtent maintenant avant la colonne de la note et du bouton (`BookLayout.CardTextWidth`, 480 pour une carte de 700), reviennent à la ligne (deux lignes chacune) et rétrécissent au besoin ; les cartes passent de 92 à 98 de haut (pas de 100 inchangé), avec 4 de marge en bas.
- **Bouton « Pêche » et clics morts en haut à droite : pas un défaut du jeu.** Le journal du jeu (`ClickWatch.TraceClicks`) n'a enregistré aucun de ces clics (seulement « Parler »), et juste après un clic sur « Entrer dans la Fosse » une fenêtre Python de la machine de Damien, invisible et toujours au premier plan, est passée devant : ces clics allaient à cette fenêtre. Le bouton « Pêche », la case « fermer » et le HUD sont donc inchangés (les essais de déplacement et de coupure des clics du HUD ont été retirés).
- **Limites** : rien n'a été vu dans Unity (règles et structure du code testées, compilation contre les bouchons ; `GetPreferredValues` ajouté au bouchon TextMeshPro).

## Donjons au max (V3.21)

Ce que le cœur décide ([MONDE.md](MONDE.md#donjons-au-max--pièges-énigmes-fantôme-de-nuit-réveil-renforcé-équilibrage-des-chefs-v321-12-décembre-2026)) s'affiche par un script, compilé en CI contre `tests/EdS.Unity.CompileCheck` ; **rien n'a été vu dans Unity** depuis le cloud.

- **`DungeonView.cs`** (créé par `EdsGame`, comme l'exploration) : d'après `AdventureSession.DungeonMarks` (relues quatre fois par seconde au plus, à 45 m de la caméra ; règles pures `DungeonLooks`), des formes simples posées sur le sol affiché : un piège **pas encore remarqué** ne montre qu'un détail (une petite tache de sa couleur) ; **remarqué**, il se montre (dalle percée de trous, fente et fil tendu, éboulis et voûte fendue, bouche et vapeur verte, roue à trois lames, laisse de mer) avec sa **zone de danger** en anneau rouge sombre au sol ; **désarmé**, il reste en place, éteint (gris). Mécanisme (petit bloc de laiton, visible une fois le piège remarqué) et **levier** (renversé une fois tiré). **Sceau de l'Érance** : six pierres levées autour d'un disque qui pulse doucement, violet quand il appelle, rouge pendant un réveil, terni quand il se recharge, gris quand il dort.
- Les **annonces** des coups de piège sont celles du moteur (zones au sol, comme les créatures) ; un piège n'a ni corps, ni étiquette, ni barre de vie, et ne se cible pas (`CombatDisplay`).
- **Indications** (`EdsGame.AdventureHint`) : « F : désarmer (la pierre de blocage des dalles) », « F : tirer le levier des pilleurs », « F : éveiller l'Érance (rang 1) », « F : apaiser l'Érance (rang 2, sans récompense) » ; **ligne d'état** : l'indice d'un piège remarqué tout près, ou « Érance · rang 2 : créatures, chefs et pièges à 175 % ». Porte fermée : « Fermé (Reliquaire des abbés) : un mécanisme le tient clos » (une porte secrète fermée ne se montre pas du tout).
- **Fantôme** : le frère Gaucelin prend le corps des moines revenus (robe du clergé, rendu d'écho gris-bleu pâle), en attendant son modèle.
- **Modèles 3D utiles** : liste dans [MONDE.md](MONDE.md#modèles-3d-utiles-sans-dépense-tripo-ici) (aucun crédit Tripo dépensé).

## Donjons héroïques (V3.24.4)

Ce que le cœur décide ([MONDE.md](MONDE.md#donjons-héroïques-v3244-20-décembre-2026)) s'affiche ainsi (compilé en CI contre
`tests/EdS.Unity.CompileCheck` ; **rien n'est vu dans Unity depuis le cloud** : l'essai en jeu de Damien juge) :

- **Pierre de l'Héroïque** (`DungeonView`, marque `DungeonMarkKind.HeroicStone` de `DungeonLooks.Marks`) : socle, pierre dressée grise
  (0,7 × 0,45 × 1,5 m), gravure et lueur qui disent son état (`HeroicLooks.StoneGlow`) : aux couleurs du donjon quand une course peut partir,
  l'or pendant la course, ternie sous l'Érance, morte tant que le dernier gardien n'est pas vaincu. Formes simples.
- **Indications** (`AdventureSession.DungeonHint`) : « F : lancer l'Héroïque (Un seul compagnon + Noir complet) », « F : abandonner la course
  héroïque (chrono 3 min 12 s) » ; annonces de départ, d'abandon, de défaite, de pièce gagnée, de fin (temps, palier, record), de piège réarmé.
- **« Sans soins »** (partout tant que la course dure) : près d'un point sûr, l'indication dit « Sans soins : pas de halte pendant la course
  héroïque » au lieu de « Entrée : faire halte » (`EdsGame.AdventureHint`).
- **Chrono** : depuis l'essai du 21 décembre 2026, la course a **son panneau** sur PC, sous la quête suivie (`HudPart.Heroic`,
  `HudView.Heroic`, `AdventureSession.HeroicRunNow`) : « Héroïque · 3 min 12 s » en or, « or avant 5 min 00 s », puis les règles, à la taille
  des autres textes ; la ligne d'état du haut garde le reste (`WorldStateLineOnly`). Téléphone : une ligne courte (« Héroïque · 3 min 12 s ·
  or avant 5 min 00 s ») dans la ligne d'état (`WorldStateLine`). Refait une fois par seconde au plus.
- **« Noir complet »** (`StyleWorld.SetHeroicDark`, appelé à chaque image d'après `AdventureSession.HeroicDarkness`) : dans un dessous,
  depuis l'essai du 21 décembre 2026 : lumière ambiante et de remplissage à **15 %** (`HeroicLooks.DarkFill`), brume presque noire de 3,5 à
  14 m (`DarkFog`, `DarkFogColor`), un demi-diaphragme de moins, bords plus sombres ; la **lanterne du héros** reste (10,4 m, 1,4 fois plus
  vive : `DarkLampRange`, `DarkLampIntensity`). Avant (1,1 diaphragme sur toute l'image), le héros s'assombrissait autant que le fond.
- **Apparences héroïques** (`GearLook`) : la couleur du donjon (`HeroicLooks.ColorOf`) remplace la teinte de la rareté de la pièce portée
  (arme, bouclier, cape ; `VisibleGear.Heroic`, `GearLooks.For(…, AdventureSession.HeroicTints)`). Livre, Collections › Titres : à droite, les
  apparences héroïques gagnées, « Porter » ou « Ôter » (une par pièce), feuilletées.
- **Modèles utiles plus tard** (aucune dépense ici) : une stèle gravée pour la pierre ; des pièces d'armure visibles en morceaux pour que les
  apparences habillent aussi l'armure.


## Sauvegarde d'essai avancée (V3.23.2)

Demande de Damien du 14 décembre 2026 : une partie **séparée de la sienne** (la vraie est au niveau 1, quête du moulin) pour essayer en jeu les nouveautés des Vallons. Outil seulement : aucune règle, aucune donnée, aucun format ne change (sauvegarde en version courante, v39). Code : `src/EdS.Tools/Saves/EssaiSave.cs` ; essais : `V3232SauvegardeEssaiTests`.

**La fabriquer** (depuis la racine du dépôt) :

```bash
dotnet run --project src/EdS.Cli -- essai-sauvegarde essai/vallons.json                 # reprise à la place du Bourg d'Aube
dotnet run --project src/EdS.Cli -- essai-sauvegarde essai/vallons.json --lieu village  # ou lac, arene, crypte (et, V3.23.7, guilde, chenil, machefer, glace, concours, forge, runes, donjons, piege, enigme ; V3.23.11 : ponton ; V3.24.3 : photo)
dotnet run --project src/EdS.Cli -- essai-sauvegarde --solitaire                        # prochaines venues du Grand Solitaire (heure de Paris)
```

Le fichier et sa copie de secours identique (`vallons.json.bak`) sont écrits (chacun d'abord à côté, `.tmp`, puis mis à sa place) ; la commande dit ce que contient la partie. **Elle refuse d'écraser** un fichier qui existe déjà (la sortie ou sa copie `.bak`) : choisir un autre nom, ou ajouter `--ecraser` (jamais sur la vraie partie sans l'avoir copiée). Une erreur (dossier des données introuvable, données refusées, écriture impossible) donne un message et le code 1 ; lancée hors de la racine du dépôt, donner `--data <dépôt>/data/v0 --scenarios <dépôt>/scenarios`. Lieux : `bourg` (par défaut : Guilde et mercenaires, chapelle, forgeron de la ville), `village` (forge de Maëlle, étang du concours de pêche), `lac` (pontons du grand lac, trou dans la glace l'hiver), `arene` (gradins de la Fosse), `crypte` (crypte de la chapelle, sous la dalle).

**La poser à la place de la vraie** (jeu fermé, ou hors du mode Jeu dans l'éditeur) :

1. Ouvrir le dossier des sauvegardes : `sauvegardes/` dans le dossier des données persistantes d'Unity (sous Windows `%USERPROFILE%\AppData\LocalLow\<société>\<produit>\sauvegardes\`, le chemin de `Application.persistentDataPath`).
2. **Copier d'abord la vraie partie** ailleurs : `vallons.json` **et** `vallons.json.bak` (par exemple dans un dossier `ma-partie`). Les deux comptent : sans la copie de secours, le jeu reprendrait l'autre fichier.
3. Mettre `vallons.json` et `vallons.json.bak` de l'essai à leur place (remplacer les deux).
4. Lancer le jeu, « Continuer ». Le jeu sauvegarde par-dessus pendant l'essai : c'est la partie d'essai qui avance.
5. **Remettre la vraie** : jeu fermé, supprimer les deux fichiers de l'essai et recopier `vallons.json` et `vallons.json.bak` de `ma-partie`.

**Ce qu'elle contient** : Bastion **niveau 25** (le plafond des données), 24 points de talents placés à l'éditeur dans l'ordre du build « Rempart », compétences et ultime ; chapitres **1 à 4 finis** avec toutes leurs quêtes secondaires (V3.23.8 : tour silencieuse, déserteur **aidé** (son choix rejoué : Aubine +1, bandits +50 ; la suite des contrebandiers reste à jouer), Aldric gardé secret, lettre de Guérin **gardée** (au sac, à montrer à Albe), carnet de Renart caché chez Josse, prime du Borgne, carnet du marchand, pont des Vallons… ; Mâchefer livré au capitaine), le chapitre 5 « Le Seuil » commencé, des quêtes secondaires finies (dont les deux épreuves de la Guilde, l'apprentie de Maëlle, le dressage de Brisecanne, le louveteau, le lien au feu) ; **à jouer** : « Le procès de Mâchefer », « Le Serment de Galeran » (Veille-Aube), les dix épreuves de **la Fosse** (chef des bandits vaincu) ; **troupe** : Gaspard, Cendre (actifs, deux places) et Brisecanne recrutés ; Guilde au **rang E** : les six mercenaires s'engagent ; **réputation** rejouée (quêtes finies, effets de leurs étapes, choix « Mâchefer livré » : garde +80, avec les factions liées) ; **40 000 cuivre** ; équipement très rare porté, l'arme déjà à **+7** (grenat taillé, rune d'aube) pour essayer tout de suite les paliers risqués ; les quatre sacs (une quinzaine de places libres pour les butins) ; les objets laissés par les quêtes finies (équipement du chapitre 1, anneau de cuivre, deux livres de contes, la première récompense au choix) ; matériaux de toute la forge poussée (minerai, ferrures, matériaux des donjons, acier d'aube, braises du Seuil, flux), pierres brutes et taillées, les six autres runes, **2 Éclats d'Érance**, appâts (vers, mouches), potions, élixirs, planches et bois (réparations du village) ; chefs de la crypte de la chapelle et de la grotte vaincus (leur **Érance** peut s'éveiller) ; points sûrs des Vallons découverts (voyage rapide) ; collections commencées (bestiaire, hauts faits gagnés par le jeu, un livre lu, trophées). **Heure du monde** : jour 13 à 5 h 50, un jour de **concours de pêche du lac** (ouvert de 6 h à 10 h du monde, soit dans 75 s).

**Lieux de départ au plus près de la chose à essayer (V3.23.7, demande de Damien du 15 décembre 2026 ; V3.23.11, décision de Damien du 15 décembre 2026 : « Oui ajoute la »)** : `--lieu` accepte aussi `guilde`, `troupe` (V3.23.22), `chenil`, `machefer`, `glace`, `concours`, `ponton`, `forge`, `runes`, `cascade`, `mine`, `abbaye`, `egouts`, `galeries`, `noyees`, `piege`, `enigme` (liste et explications : `eds essai-sauvegarde` sans argument ; la commande donne aussi, à chaque fabrication, la place de départ, le regard, la cible, sa distance et la condition). **V3.23.11 (sauvegarde v40)** : chaque lieu qui a une cible écrit une **place exacte de reprise** (`resume.position`, [DONNEES.md](DONNEES.md#place-exacte-de-reprise-v32311)) à **2,5 m** d'elle (le juge à 2 m, le poste du ponton à 1,5 m ; sinon 2,25, 2,75, 2 ou 3 m), **face à elle**, choisie par l'outil (`EssaiSave.Approach`, déterministe : seize directions, celles du côté du point sûr d'abord) parmi les places franchissables au début de la session (`WorldSession.ResumePlaceFree`) d'où la vue sur la cible est dégagée ; la fabrication recharge la sauvegarde écrite et refuse une place qui n'est pas prise. Le point sûr du lieu reste celui de la reprise si la place ne va pas. **Décision de Damien du 15 décembre 2026 (« Oui, place exacte »)** : le jeu écrit ensuite lui-même la place du héros et son regard à chaque sauvegarde (sauf en combat, tombé, dans une manche de l'arène ou le défi de la source, près d'un piège armé : point sûr seul ; [MONDE.md](MONDE.md)) ; relancé, il reprend là où l'on a quitté. Les lieux `bourg`, `village`, `lac`, `arene`, `crypte` (sans cible) partent de leur point sûr, comme avant. Aucune donnée de zone n'est ajoutée.

| Lieu | Zone, point sûr de repli, place exacte | À voir, distance | Condition |
|---|---|---|---|
| `guilde` | `zone.guilde`, `salle_commune`, (2,5 ; 3,1) | maîtresse de guilde (0 ; 3,1), **2,5 m** : tableau des mercenaires, à portée de parole ; V3.23.21 : une place de la troupe libre (Gaspard suit, Cendre attend) pour en engager un | aucune |
| `troupe` | Vallons, `place_du_bourg` (point sûr) | aucune : V3.23.22, troupe pleine (Gaspard et Cendre suivent), Brisecanne et Aveline Dorne (mercenaire engagée) attendent ; G ouvre la Troupe | aucune |
| `chenil` | Vallons, `ferme_des_champs`, (−68,31 ; −36,96) | le fermier (−66 ; −36), **2,5 m**, à portée de parole | **Brisecanne pas recruté** : le dressage est à son dernier pas ; parler au fermier fait arriver Brisecanne ; le fermier est aux champs de 5 h 30 à 12 h et de 13 h à 19 h |
| `machefer` | Vallons, `place_du_village`, (−7,5 ; −11) | Mâchefer dans sa cage (−5 ; −11), **2,5 m**, à portée de parole ; « Le procès de Mâchefer » est **en cours** à l'étape « geole » (V3.23.8) | aucune |
| `glace` | Vallons, `pontons_du_lac`, sur la glace (158,23 ; −998,23) | trou dans la glace (160 ; −1 000), **2,5 m**, à portée du poste | la glace dépend de la **date réelle** (heure de Paris) : praticable du 8 décembre à fin février ; la commande dit si elle l'est aujourd'hui. Le jeu donne la date au chargement (`AdventureSession.LoadAt`) : glace praticable, la partie reprend sur la glace ; sinon aux pontons (206 m) ; appâts en sac |
| `concours` | Vallons, `place_du_village`, (−1,77 ; −42,15) | le juge du concours (−1 ; −44), **2 m**, à portée | jour 13, **6 h 10** du monde : concours ouvert (jours 6, 13, 20…, de 6 h à 10 h, environ 29 min réelles) |
| `ponton` | Vallons, `place_du_village`, (−9,57 ; −52,61) | poste de pêche « ponton ouest » (−9 ; −54) de l'étang, **1,5 m** : pêcher tout de suite | appâts en sac ; jour de concours (5 h 50 : il ouvre à 6 h) |
| `forge` | `zone.forge`, `enclume`, (1,8 ; −1,22) | l'enclume (−0,05 ; −0,45), **2 m** (2,5 m n'est pas libre) : améliorer et **sertir** (gemmes taillées en sac) | aucune |
| `runes` | Vallons, `planque_des_contrebandiers`, (68,31 ; 50,96), dans les hautes pierres | Ysarn (66 ; 50), **2,5 m** ; on grave **sur place** ; runes en sac | le point sûr est secret : la sauvegarde a fini le sentier des contrebandiers (et le mot de passe, le remède du camp), qui pose `fact.v27.sentier_revele` (V3.23.8, relecture de la PR #379) ; on ne grave pas à la forge |
| `cascade`, `mine`, `abbaye`, `galeries`, `noyees` | Vallons, **devant l'entrée du donjon, dehors** : (602,31 ; 1 075,04), (1 183,23 ; 358,23), (1 756,69 ; 146,96), (1 569,5 ; −606), (417,5 ; −846) ; repli : `pied_de_la_cascade`, `bouche_de_la_mine`, `parvis_de_l_abbaye`, `lisiere_des_terres_grises`, `pontons_du_lac` | la porte du donjon, **2,5 m** (elle se passe à 2 m : un pas, puis F) | aucune (le chef de la cascade est déjà vaincu dans l'essai) |
| `egouts` | `zone.egouts_collecteur`, `sous_la_bouche_du_marche`, (−22,46 ; 0,19) | levier du piège à fléchettes « fil des contrebandiers » (−21,5 ; 2,5), **2,5 m** : à portée de désarmement (2 m plus l'emprise) | aucune |
| `piege` | `zone.mine_cristaux`, `pied_des_echelles`, (−1,73 ; 0,73) | levier du piège à lames « cristaux tranchants » (−3,5 ; 2,5), **2,5 m**, à portée de désarmement | aucune |
| `enigme` | Vallons, `camp_de_la_carriere`, (22,27 ; −10,77) | **premier levier** (« lune ») de l'énigme des leviers des ruines (20,5 ; −9), **2,5 m** ; les trois autres à moins de 20 m | aucune |
| `heroique` (V3.24.4) | `zone.crypte_chapelle`, `sous_la_dalle`, à 2,5 m de la pierre | la **pierre de l'Héroïque** (−5 ; −2, dans l'angle de l'entrée), prête (le sacristain est vaincu) : F lance une course (règle propre « Un seul compagnon » et règle de la semaine), F de nouveau l'abandonne | aucune |
| `photo` (V3.24.3) | Vallons, `arbre_millenaire`, à 2,5 m du point de vue | le **point de vue « L'arbre millénaire »** (−843 ; 770) : F12, cadrer l'arbre au nord, Espace : carte postale à l'album | aucune (point de vue sans condition) |

L'heure du monde reste le jour 13 à 5 h 50 pour tous les lieux sauf `concours`. **Unity** (V3.23.11) : le jeu se charge avec la date réelle (`AdventureSession.LoadAt`, `EdsGame`) ; une partie reprise à une place exacte (`AdventureSession.ResumedAtPlace`) montre le héros face à sa cible et tourne une fois la caméra derrière lui (`CameraRig.FaceYaw`, sans toucher aux réglages gardés). Les compagnons apparaissent près du héros, comme d'habitude. **Rien n'a été vu dans Unity** (cœur et compilation seulement).

**Lieux calculés à la fabrication (V3.23.14, demandes de Damien du 17 décembre 2026)** :

```bash
dotnet run --project src/EdS.Cli -- essai-sauvegarde essai/vallons.json --lieu solitaire                          # le Grand Solitaire, maintenant
dotnet run --project src/EdS.Cli -- essai-sauvegarde essai/vallons.json --lieu solitaire --heure 2026-12-17T23:20 # à un instant réel donné (heure de Paris)
dotnet run --project src/EdS.Cli -- essai-sauvegarde essai/vallons.json --lieu rare-givre_crin                    # une rare nommée
```

- `solitaire` : d'après l'**heure réelle de la fabrication** (`--heure` pour une autre), avec le même calcul que le jeu (l'occurrence rejouée depuis ses signes, `WorldBossEvent`). Venue **présente** (il erre, sa cible est annoncée, ou l'assaut) : le héros à environ **25 m** de lui, face à lui : sa forme entre dans le moteur au chargement (moins de 30 m) ; **pendant les signes** (ou s'ils commencent dans moins de 15 min) : à **32 m** de son point d'émergence, face à lui, et pas plus près : un joueur à moins de 30 m le fait émerger ailleurs (règle du jeu) ; deux pas vers lui après l'apparition. La place ne change rien à sa venue (rejouée avec le héros là), et, si possible, aucune créature hostile à moins de 15 m (relevé sur une partie chargée). **Lancer la partie tout de suite** : il marche à 1,4 m/s (84 m par minute de retard) ; il s'engage dès qu'il passe à moins de 30 m. **Sans venue en cours ni proche**, rien n'est écrit : la commande le dit et donne la prochaine (signes, apparition, heure à partir de laquelle relancer). La partie se charge avec la date réelle (jeu au premier plan pendant la venue).
- `proces-thibaut` (étape « cache », marché accepté : Thibaut à la pierre fendue, au sud du camp), `proces-doyen` (étape « bourse », bourse des fermes et lettre au sceau au sac, découverte de la cache ; 6 h 10 du monde : maître Josse sur sa place), `proces-capitaine` (étape « lettre », la lettre au sac), `proces-verdict` (étape « verdict », marché accepté) et `proces-verdict-sans` (marché refusé) : « Le procès de Mâchefer » en cours à cette étape, suivie ; les étapes d'avant sont faites (leurs faits, effets et objets).
- `rare-<id>` pour chacune des 16 rares nommées du tableau de chasse (V3.24.2 : et `brisaille`, le lieutenant de Mâchefer ; `croc_d_argent`, `grand_groin`, `mere_ronce`, `givre_crin`, `la_couleuvre`, `tranche_vigne`, `dame_grise`, `brise_roc`, `l_affame`, `chat_huant`, `gueule_de_cendre`, `heraut_sans_visage`, `dent_de_fer`, `braise_vive`, `tisseuse`) : le héros à 18 m de la place de sa créature, face à elle, dans sa zone (donjon ou Envers compris) ; le **jour, l'heure et la météo du monde** sont choisis (premier moment, à partir du jour 13, où ses conditions tiennent et où son occasion la tire) ; la partie rechargée doit la montrer, sinon rien n'est écrit. **La saison suit la date réelle** (pas la sauvegarde) : une rare d'une autre saison, un fait ou un niveau manquant sont dits (essai du 17 décembre, hiver : `grand_groin` (automne), `mere_ronce` (printemps, été) et `heraut_sans_visage` (fait `fact.chef.vaincu`) ne peuvent pas venir ; les douze autres oui). V3.23.21 : les faits qu'une rare demande sont posés par son lieu (`heraut_sans_visage` vient) ; seule la saison réelle refuse encore.

**Grand Solitaire** : il suit le **temps serveur** (l'heure réelle donnée par le jeu), pas l'heure du monde de la sauvegarde : fenêtres de 6 h, une chance sur deux, signes 3 min avant l'apparition, puis environ une heure (60 min pour l'arrêter, puis l'assaut). Une sauvegarde ne peut pas le faire venir plus tôt sans changer les règles : `essai-sauvegarde --solitaire [--depuis AAAA-MM-JJTHH:MM]` donne ses prochaines venues (vraie planification ; « EN COURS » pour une venue déjà commencée qui dure encore), il suffit d'être dans les Vallons (dehors) à ce moment-là. `--depuis` est une heure de Paris : une heure qui existe deux fois (fin octobre, de 2 h à 3 h) est prise au premier passage (heure d'été) ; une heure qui n'existe pas (fin mars, de 2 h à 3 h) est décalée d'une heure, comme l'horloge (2 h 30 devient 3 h 30).

**Limites** : rien n'a été vu dans Unity (fabriquée et chargée par le cœur seulement) ; l'histoire des quêtes finies est rejouée depuis l'histoire livrée (faits, découvertes, confiance, réputation, quêtes que leurs effets commencent, objets qui restent) ; **ne sont pas rejoués** : les autres répliques de dialogue (seuls les choix qui posent un fait ajouté à la main le sont : Mâchefer livré, rencontre de Gaspard), donc leurs faits « déjà rencontré », leurs dons d'argent ou d'objets hors quête et leur confiance ; la réputation des créatures vaincues (`defeated` : le bestiaire est posé à la main) et des événements du monde ; l'expérience et l'argent des quêtes (le niveau est mis au plafond, la bourse à 40 000) ; les points de Guilde des contrats ; les métiers ; il n'y a pas d'objet « canne à pêche » dans les données (la canne n'est qu'affichée) ; la pêche sous la glace suit la vraie date (glace praticable du 8 décembre à fin février).

## Les Vallons se souviennent de toi (V3.24.2)

Décision de Damien du 19 décembre 2026 (14 h 36). Cœur et données : [MONDE.md](MONDE.md#les-vallons-se-souviennent-de-toi-v3242-19-décembre-2026).
Affichage en **formes simples**, sans modèle acheté ni obstacle (`unity/Assets/EdS/Game/ChronicleView.cs`, relu deux fois par seconde par sa clé
`AdventureSession.ChronicleDecorKey`, refait seulement quand elle change) :

- **Le panneau de la chronique**, place du Bourg (−1099,5 ; −36,5), tourné vers la place : deux poteaux, une planche, un petit toit, six
  feuillets cloués. À 3 m : « F : lire la chronique du Bourg » ; **F** (ou Agir au doigt) ouvre la **fenêtre de la chronique** : son titre,
  les exploits du plus récent au plus ancien (« Jour 41 : … », ou « Avant que l'on tienne la chronique : … »), dix par page (◀ ▶), la ligne
  qui résume les plus anciennes au-delà de 64 ; **F**, **Échap** ou « Fermer » la referment (la touche qui la ferme ne la rouvre pas). La
  fenêtre fige le jeu comme un dialogue (`AdventureSession.ReadChronicle`, `ChronicleOpen`, `ChronicleShownLines`, `CloseChronicle`). Un
  PNJ à portée passe avant le panneau (comme `Interact`). Pendant la lecture, aucun raccourci (I, J, K, L, B, G, N, T, Entrée) n'ouvre d'écran par-dessus
  (revue Codex de la PR #404) : Échap ferme toujours la chronique d'abord.
- **Les traces de tes choix** : les **feux de la bande** sur la crête (trois feux de camp qui vacillent, lueurs orangées, couvertures, un
  piquet) tant que la bande se venge ; un **cairn** et des cendres une fois Brisaille vaincu ; la **peau du loup blanc** tendue sur son cadre
  chez Gaspard ; l'allure « cachette vide » est prête mais aucune trace ne l'emploie (question de la PR #403).
- **La tour du hameau** (exil de Mâchefer), au bord de la route d'Ambre : fondations dès l'ouverture du chantier, quatre piliers au premier
  palier, le plancher au deuxième, puis le garde-corps, le toit et un brasier en haut une fois reconstruite (Gilles le guetteur au pied) ;
  pendant le chantier, des perches d'échafaudage (en plus du décor commun des chantiers, `RebuildDecor`).

**Lieux d'essai** (outil `eds essai-sauvegarde --lieu …`, menu « Essais ») : `chronique` (devant le panneau, procès fini à l'exil : les
exploits déjà faits y sont sans jour), `tour-du-hameau` (la tour debout, devant Gilles), `revanche-parjure` et `revanche-carriere` (devant
maître Josse, qui offre « La revanche de la bande » ; les feux brûlent sur la crête). Tests : `V3242LieuxEssaiTests`.
V3.25.1 : `lettre` (à la guilde, devant Aubin, qui propose « La lettre de trente ans »), `lettre-elle` et `lettre-lui` (à l'auberge, devant le
capitaine, Dame Brunehilde à la porte, juste avant la demande). V3.25.4 : `noces-offre`, `noces-anselme`, `noces-temoin`, `noces-aldric`, `noces-thibaut`,
`noces-prevot`, `noces-pret`, `noces-matin`, `noces-voeux`, `noces-voeux-lui`, `noces-fete`, `noces-adieu` (une scène des noces chacun). V3.25.5 : le décor et la mise en scène des noces
(`WeddingView.cs`, `WorldMarkers.Wedding.cs`, [MONDE.md](MONDE.md#le-décor-des-noces-v3255)) se jugent dans `noces-matin` (décor, invités), `noces-voeux` (tout livré, Thibaut témoin),
`noces-voeux-lui` (rien de plus que le nécessaire, Aldric témoin), `noces-fete` (banquet, bal) et `noces-adieu` (22 h, lanternes).
V3.25.7 : les **poses calmes** se fabriquent avec « Préparer l'essai de style », ou seules, en quelques secondes, avec le menu **Éclats du Seuil → Poses calmes des villageois (sans tout préparer)**.
V3.25.6 : `noces-course` (une course héroïque en cours, frère Anselme prévient) et `noces-lendemain` (12 h 40, les mariés à table ; dehors, le banc des noces et les fers de la
guilde, dessinés par `ChronicleView.cs`).

**Limites** : rien n'a été vu dans Unity depuis le cloud (compilé contre `EdS.Unity.CompileCheck` seulement) ; formes simples à remplacer
par des modèles si Damien le veut ; la page de la chronique est un onglet du livre depuis la V3.24.9 (voir plus bas) ; le décor ne suit pas encore la pente du terrain sous chaque pièce (posé sur le sol au point d'ancrage).

## Onglet « Chronique » du livre (V3.24.9)

Décision de Damien du 19 décembre 2026 : la chronique du Bourg (V3.24.2) a son onglet dans le livre de l'aventure, à côté du Journal
(`unity/Assets/EdS/Game/AdventureBook.Chronicle.cs`). Touche **Z** (`KeyBindings.ChronicleKey`, dans les contextes Exploration et Panneau ;
Z était la seule lettre sans usage : V et X servent au souvenir proposé ; les touches sont lues par leur place, donc W sur un clavier AZERTY),
ou l'onglet au toucher ; elle n'est lue que dans le bloc des raccourcis d'écrans, jamais pendant la lecture de la fenêtre du panneau.

- **Contenu** : le titre du panneau (« Chronique du Bourg d'Aube »), « Exploits retenus : N », puis les exploits du plus récent au plus ancien
  (« Jour 41 : … », ou « Avant que l'on tienne la chronique : … »), neuf par page (< >), la ligne qui résume les plus anciennes au-delà de 64.
  Ce sont les lignes de la fenêtre du panneau (`AdventureSession.ChronicleTabLines`, gardées tant que la chronique ne change pas, donc rien
  de refait à chaque image) ; sans exploit, la phrase du panneau neuf. Affichage seulement : aucune écriture, aucun format qui change.
- **Place des onglets** : huit onglets au lieu de sept ; corps 17 (au lieu de 19) et marge de 10 (au lieu de 16) pour qu'ils tiennent jusqu'à
  x = 1 460 (test `V3249OngletChroniqueTests`). `TabFont` et `TabPadding` sont partagés : les onglets de l'arbre des talents (`TalentTreeView`) passent eux aussi au corps 17 et à la marge de 10. Le texte de l'onglet est « Chronique » (`text.v3242.chronique.livre`, déjà écrit).
- **Le panneau de la place et sa fenêtre (F) restent** : l'onglet ne les remplace pas.
- **Limites** : rien n'a été vu dans Unity depuis le cloud (compilé contre `EdS.Unity.CompileCheck` seulement) ; le corps 17 des onglets est à juger
  à l'œil ; pas de texte de chaque exploit plus long que deux lignes (testé pour les 55 exploits du catalogue).

## Une météo qui compte à l'écran (V3.24.5)

Décision de Damien du 19 décembre 2026 (« Tout », idée 3 ; réponse 4 : le gué coupé, jamais le chemin). Cœur et données :
[MONDE.md](MONDE.md#une-météo-qui-compte--foudre-crue-incendie-v3245-20-décembre-2026). Rendu refait le 21 décembre 2026
(essai dans Unity : dalles jaunes plates, cubes orange, boules noires, seau en cylindre), avec les modèles, l'eau, les particules et les sons
que le jeu a déjà, sans modèle acheté ni obstacle (`unity/Assets/EdS/Game/MeteoView*.cs`, créé et suivi par `EdsGame` comme les cicatrices ;
rien dans un intérieur ni dans une scène ; formes, tailles, couleurs et budgets : `EdS.Runtime/MeteoLooks.cs`, testés) :

- **Le champ de l'incendie** (`WorldSession.FieldFireNow`, `MeteoView.Field.cs`, `FieldWheat.cs`) : le **blé des champs voisins** (même touffe,
  mêmes couleurs, mêmes places dans les parcelles déjà semées, un lot de la carte graphique par case). En **été**, la pièce de 24 m × 24 m est
  semée en entier (décision de Damien du 22 décembre 2026 ; sauf le bout de labour qu'elle recouvre), avant, pendant et après le feu : rien ne change d'un coup quand il prend ; l'herbe et le blé du décor lui laissent la place
  (`FieldMask`). Chaque case de 6 m se lit d'un coup d'œil :

  | Case | À l'écran |
  |---|---|
  | saine | blé doré debout |
  | **le feu ira là** (voisine d'une case en feu) | blé debout **roussi**, des braises courent à son bord |
  | **en feu** | flammes (corps orange, cœur clair), lueur qui vacille, braises, **panache de fumée sombre** qui penche avec le vent ; les tiges s'affaissent et le sol noircit en quatre paliers |
  | brûlée | **sol noir** au bord irrégulier, chaumes calcinés épars |
  | éteinte à l'eau | tiges couchées et sombres, terre mouillée, vapeur blanche |
  | fauchée | chaumes ras et clairs, un nuage de paille quand elle tombe |

  Le feu éteint, le champ garde ses traces jusqu'à la fin du jour du monde (ce qu'on a sauvé se voit). Manqué, le **champ noir** paraît dès
  l'échec (même avant la fin prévue) et reste jusqu'à trois jours du monde après la fin prévue (`WorldSession.Aftermath("incendie_champ")`).
  Le choix est fait par `FieldWatch` (relecture indépendante de la PR #420) : la question de l'échec est reposée à l'image même où le feu finit
  (jamais de blé intact entre le feu et le champ noir) ; revenu devant le champ, chaque case reprend son palier (`FieldFire.IgnitedAt`).
  Les **puits** : le puits de l'atelier (`puits_vallons`), sinon celui du code, un seau à côté. Le feu **crépite** (boucle du feu de camp, 3D).
- **Le seau** (`MeteoView.Bucket.cs`) : de bois cerclé de fer, avec son eau ; il **pend par son anse à la main gauche**, d'aplomb, et se balance
  à la marche (la pâtisserie tenue s'efface le temps de le porter). Jeté : il bascule devant le héros, l'eau part **en gerbe** jusqu'à la case,
  qui fume ; bruit d'eau.
- **La touche d'action** (F, ou le bouton d'action) : au puits « F : puiser un seau », près d'une case en feu avec le seau « F : jeter l'eau
  sur le feu », près du blé voisin du feu « F : faucher le blé (coupe-feu) » (`AdventureSession.FireHint`, `ActOnFire`) ; sans seau près du
  feu, F le dit (« va au puits »). Devant une épave : « F : fouiller l'épave du gué sud » (`WreckHint`, `SearchWreck`).
- **La crue** (`AdventureSession.FloodedFords`, `FloodCourses`, `MeteoView.Flood.cs`, `Crue.shader`) : refaite après l'essai du 22 décembre 2026,
  voir [plus bas](#crue-berges-orage-essai-du-22-décembre-2026). L'avertissement « Le gué est en crue… » à 25 m. Après la crue, les **épaves**,
  dans la vase : au gué sud une **barque échouée** (kit du lac), au gué nord un **tronc en travers** (kit de la forêt), avec tonneau, caisse et
  planches.
- **La foudre** (`AdventureSession.StoneStrike`, `MeteoView.Bolt.cs`) : un **trait brisé** de 70 m et trois branches, cœur blanc et halo bleuté,
  qui tombe au sommet de la pierre levée frappée en **deux éclats** (0,5 s ; lumière ponctuelle, portée 70 m), étincelles et fumée, quand le
  joueur est à moins de 150 m du cercle pendant un orage. La **pierre de l'orage** est une petite pierre levée du cercle (kit du fort et de la
  mine) ; lue, son signe garde une lueur d'éclair. Le **Fils de l'Orage** prend le
  rendu des échos (`EdS/Echo`, bleu froid qui luit) ; il sortait jusque-là en homme simplement teinté de bleu.
- **Budget** (`MeteoLooks.Budget`) : cinq systèmes de particules pour tout le champ (jamais un par case), 830 particules au plus sur PC, 498 sur
  PC modeste, 170 sur téléphone (sans braises) ; trois lueurs sans ombre (une ailleurs) ; par gué en crue, 40 embruns (téléphone : aucun) ; rien
  n'est créé à chaque image, une case n'est refaite qu'à un changement d'état ou de palier.
- **Feuilles d'été presque blanches** (vues le même jour, date forcée de l'hiver à l'été) : **pas** un reste de neige ni de givre (en été la
  neige montrée est nulle, neige fraîche comprise : testé ; l'herbe, qui lit les mêmes réglages, est bien verte sur la capture). La cause : le
  **revers clair** des feuilles, peint dans les textures d'été de l'atelier, que le soleil de midi, la lumière à travers les feuilles et
  l'exposition montaient au blanc. `Feuillage.shader` adoucit les feuilles **vertes** très éclairées, sans changer leur teinte
  (`MeteoLooks.LeafRolloff`), **en été seulement** (fondu avec l'arrivée et la fin de la saison, `LeafSummer`) ; ombre, écorce, neige et autres
  saisons inchangées.
- **Essai de la crue et de l'incendie** (date réelle de printemps ou d'été) : en mode Jeu, menu **« Éclats du Seuil → Essais → Météo →
  Printemps (crue des gués) »**, **« Été (incendie des champs) »** ou **« Date réelle »** (`EdsMeteoTrial`, `SeasonView.SetTrialUtc` : la date
  d'essai part au cœur à l'image suivante, puis avance avec le jeu ; rien n'est sauvegardé).

**Lieux d'essai** (`eds essai-sauvegarde`, [ci-dessus](#sauvegarde-dessai-avancée-v3232)) :

| Lieu | Départ | À voir | Condition |
|---|---|---|---|
| `orage` | Vallons, au point sûr le plus proche du cercle, à 18 m du **Fils de l'Orage** | la rare nommée réveillée par l'orage (jour et heure du monde d'un orage calculés à la fabrication, comme `rare-fils_orage`) ; la **pierre de l'orage** se lit à l'éclair | aucune (l'orage est dans la sauvegarde) |
| `crue` | Vallons, `gue_de_la_vallee` (342,5 ; 646), au point sûr | le **gué sud en crue** (jour du monde où la pluie des 3 jours d'avant dépasse le seuil, 10 h) ; le pont suspendu au nord | **printemps** : menu « Essais → Météo → Printemps » |
| `incendie` | Vallons, `ferme_des_champs`, à 2,5 m du **puits de la ferme** (−62 ; −42) | le feu prend **3 minutes du monde** (22 s) après le chargement | **été** : menu « Essais → Météo → Été » |

**Limites** : le rendu refait le 21 décembre 2026 **n'a pas été vu dans Unity** (compilé contre `tests/EdS.Unity.CompileCheck` seulement) :
couleurs, tailles et cadences sont à juger à l'écran ; les flammes sont des bouffées (aucune image de flamme dans le jeu) ; la main ne se ferme pas sur l'anse et le héros n'a pas de geste pour jeter ou
faucher ; les puits du champ n'arrêtent pas la marche ; les fermiers ne courent pas au puits à l'écran (ils éteignent une case toutes les 6 minutes du monde dans
les règles) ; les autres pierres gravées gardent leur stèle en formes simples (V3.19).

## Échoppes d'artisan (V3.24.6)

Décisions de Damien du 19 décembre 2026, 20 h 30 (une échoppe pour chaque métier ; ce sous-lot : le moteur commun et la boulangerie ;
[MONDE.md](MONDE.md#échoppes-dartisan-le-moteur-commun-et-la-boulangerie-v3246)).

- **`StallView`** (formes simples, sans modèle acheté) : l'étal de chaque échoppe du catalogue dans sa zone (tréteaux, plateau, quatre
  perches, auvent de toile, rayé une fois l'échoppe louée, enseigne côté place) ; une forme par case posée (jusqu'à trois miches par case,
  plus grosses pour une pièce chère, dorées pour une pièce supérieure) ; un client (capsule, panier) s'arrête devant l'étal 5 s de jeu après
  chaque vente en personne (`AdventureSession.StallVisits`). Décor refait quand les pièces changent (relu deux fois par seconde).
- **Fenêtre de l'échoppe** (F à l'étal, `AdventureSession.Interact` après les PNJ à portée ; invite `StallHint`) : à louer, le loyer et la
  règle (« seules les pièces de ta main ») et le bouton « Louer l'étal » ; louée, le palier et la réputation de métier, la journée (marché,
  cuivre du jour sur le plafond, clients passés, ventes de Firmin), les cases (« Reprendre »), le sac (pièces que vend l'échoppe, « de ta
  main : n », « Poser 1 » et « Poser n », pages de huit), la commande du jour (« Accepter ») ou en cours (« Livrer »), « Héler les
  passants ». Comme la chronique : elle fige le jeu, couvre les boutons tactiles, bloque les raccourcis des écrans ; Échap ou F la ferment ;
  la touche qui la ferme ne la rouvre pas (`_stallClosedAt`).
- Annonces : ventes en personne (« Un client t'achète … : +n cuivre, +n de réputation de métier »), ventes de Firmin, client qui passe son
  chemin, commande perdue, palier atteint, motif de chaque refus.

**Limites** : rien n'a été vu dans Unity depuis le cloud (compilé contre `EdS.Unity.CompileCheck` seulement) ; formes simples (l'étal du
marché acheté pourra les remplacer) ; le client est une capsule qui apparaît sans marcher ; Firmin ne vient pas se tenir à l'étal.

**V3.24.6b** (forge-armurerie, officine et prévôt du marché, [MONDE.md](MONDE.md#forge-armurerie-officine-et-prévôt-du-marché-v3246b)) :
les deux étals nouveaux sont dessinés par le même `StallView` ; l'auvent et les pièces posées prennent la couleur du métier (plaques de fer
sombres à la forge-armurerie, fioles vertes à l'officine, miches au four). Un étal pas encore loué ne propose plus « Louer » quand le
catalogue a un prévôt (`AdventureSession.StallRentByProvost`) : sa fenêtre dit d'aller voir Maître Eudes ; la location se fait par les
réponses « [Étal] Louer l'étal … » de son dialogue (fenêtre de dialogue habituelle), et « [Registre] » y lit le palier de chaque échoppe
louée. Les PNJ nouveaux (Maître Eudes, Perrot, Mélisse, sœur Hildegarde) prennent l'apparence générique des villageois. Rien n'a été vu dans
Unity depuis le cloud.

**V3.24.6c** (menuiserie et atelier de lapidaire, [MONDE.md](MONDE.md#menuiserie-et-atelier-de-lapidaire-v3246c)) : mêmes étals de `StallView` ; auvent
ocre et pièces de bois clair à la menuiserie, auvent bleu et pierres chez le lapidaire (`StripeOf`, `GoodsOf`, `ShapeOf` : une forme par métier).
Guillemette, Odon et Enguerrand prennent l'apparence générique des villageois. Rien n'a été vu dans Unity depuis le cloud.

**V3.24.6d** (poissonnerie, comptoir de minerai, commandes croisées, [MONDE.md](MONDE.md#poissonnerie-comptoir-de-minerai-commandes-croisées-et-maître-artisan-v3246d)) :
`StallView` dessine la poissonnerie (toile d'eau, poissons allongés, plus clairs quand ils sont du jour) et le comptoir (toile rouille, blocs de minerai) ; la
fenêtre de l'échoppe dit « (du jour) » sur une case fraîche et « dont N du jour » dans le sac. Les commandes croisées passent par la fenêtre de dialogue du
prévôt (« [Commande croisée] … »). L'enseigne du maître artisan prend le socle des trophées (`LotCModels`).
Essai en jeu du 21 décembre 2026 : la fenêtre du prévôt n'a jamais plus de six réponses (menus « Louer un étal… » et « Mon registre… ») ; une longue
réponse de dialogue rétrécit dans son bouton. Rien n'a été vu dans Unity
depuis le cloud.

**V3.24.6e** (essai du 22 décembre 2026 : « quatre poteaux, un toit, une table orange vide, et une pancarte blanche ») : les étals ont leur vrai
décor. `StallView.Etals.cs` pose ce que calculent `StallLooks` (quelle pièce, où, combien), `StallBuild` (charpente, bâche, nappe, pancarte,
lanterne) et `StallShapes` (les formes du code), dans `EdS.Runtime` ; planches de contrôle hors Unity :
[jour](cartes/etals_jour.jpg), [états, hiver et nuit](cartes/etals_etats.jpg), [les 66 pièces](cartes/etals_pieces.jpg), [pancartes](cartes/etals_pancartes.jpg).

- **La table** montre les cases de l'échoppe : jusqu'à cinq pièces par case (trois sur PC modeste, deux sur téléphone), une de moins à chaque vente
  une fois sous ce nombre ; un brin vert : poisson du jour ; un carton au sceau doré : pièce supérieure ou chef-d'œuvre. Vingt-huit des 66 pièces
  prennent un modèle du lot C (pâtisseries de Firmin selon leur réussite, fioles teintées, meubles en petit, mortier, cristal, lamelle) ; les autres,
  et toutes si le modèle manque, une forme du code propre à chacune.
- **États** : à louer (table nue, toile écrue rapiécée, « À LOUER », petit panneau du métier) ; loué et vide (nappe, deux caisses vides, ardoise « Rien à
  vendre ») ; garni ; maître artisan (les sept échoppes au palier maximal : filet doré et cocarde sur chaque pancarte).
- **Décor du métier**, sans obstacle : balance, panier de pains et sac de farine ; enclume ; mortier, bouquets pendus et jarre ; rabot et billot ; loupe et
  blocs de pierre ; glace, balance et caisse de poissons ; balance et brouette de minerai. Lanterne dont les vitres suivent `StyleWorld.Lamps`.
- **Matière** : une image commune, `Resources/EdsEtals/etals.jpg` (2 048 px), dessinée par `scripts/atelier/etals/etals_matieres.py`, réglée à l'import
  par `EdsStallTextures` ; un étal se dessine en cinq maillages au plus d'une même matière (six avec les vitres), plus ses modèles.
- **Neige** : `SnowCover.Sync` reçoit `StallView.SnowRoot` (bâches et décor du dehors ; jamais les pièces, à l'abri) : même matière que les toits, donc
  rouge sombre la Nuit Rouge. La neige qui tombe, penchée sous l'orage, ne traverse pas les bâches (`StallView.Covers`, `StallBuild.Cover`, `SnowShelter`) ;
  la pluie, elle, traverse la bâche comme les autres toits. Les lanternes s'allument aussi quand l'orage assombrit le jour.
- **Clients** (`StallClients`, `StallView.Clients.cs`) : à chaque vente en personne, un villageois du kit (V3.24) arrive de la place à pied, s'arrête cinq
  secondes devant la table, la tête vers les pièces, et repart de l'autre côté ; choisi et secouru comme un habitant (kit, sinon personnage du catalogue
  de son métier ; une capsule seulement si le jeu n'a aucun personnage). Son chemin, droit, évite obstacles et autres étals. Trois à la fois au plus
  (deux sur PC modeste, un sur téléphone), pris sur le plafond des habitants (`VillageLife.Cap`).
- **Budgets** (`StallBudget`) : modèles par étal, outils compris 26 / 8 / 0 (PC, PC modeste, téléphone), pièces montrées à moins de 45 / 30 / 22 m,
  lumières 2 / 1 / 0. Rien n'est refait sans changement d'état ; au plus un étal par image ; une vente ne refait que les pièces de son étal
  (le décor au sol a sa propre clé : sa neige ne clignote pas). Les places se calculent avec les modèles vraiment au catalogue (demandés une fois,
  relus s'il change).

**À faire dans Unity** : relancer « Éclats du Seuil → Préparer l'essai de style » : quatre modèles du lot C jusqu'ici en attente (caisse ouverte, mortier,
bouquet d'herbes, billot) entrent au catalogue ; sans cela, leurs formes du code les remplacent. **Limites** : rien n'a été vu dans Unity (compilé
contre `EdS.Unity.CompileCheck`, lumière des planches : celle de Blender) ; la bâche ne s'efface pas quand elle passe entre la caméra et le héros
(comme l'auvent d'avant) ; le client arrive après la vente, dont la pièce a déjà quitté la table ; il apparaît et disparaît au bout de son chemin
(trois à neuf mètres) ; le premier affichage d'un étal lit ses modèles d'un coup.

## Nuits de lune fendue (V3.24.7)

Décision 1 de Damien du 19 décembre 2026 ([MONDE.md](MONDE.md#nuits-de-lune-fendue-v3247)).

- **`MoonView`** : la lune fendue dans le ciel de la nuit, blanc bleuté, rose la veille, rouge sang la Nuit Rouge ; éclat selon la phase
  (`MoonLooks`) ; matériau « Sprites/Default » (ni brume ni lumière, comme les panoramas de l'horizon). Ni dans une pièce ni dans l'Envers.
  Refaite par les correctifs du 21 décembre 2026 (ci-dessous) : les formes simples du début se lisaient comme un papillon.
- **`StyleWorld.SetRedMoon`** : la Nuit Rouge, la lumière ambiante, la brume et la lumière de la lune tirent vers le rouge
  (teintes de `MoonLooks`), à proportion de la part de nuit ; passage adouci en 4 s ; jamais le jour.
- **Écran** : la ligne du lieu dit la Nuit Rouge annoncée ou en cours (`AdventureSession.MoonLine`, lue à chaque image, refaite au plus
  une fois par demi-minute).
- **Livre, onglet Chronique** (`AdventureBook.Chronicle.cs`) : le calendrier de la lune fendue (`AdventureSession.MoonCalendarText` :
  phase, prochaine Nuit Rouge, heure de Paris) à droite du compte des exploits, corps 16, 800 de large, deux lignes au plus (testé) ;
  vide sans date. Le compte passe de 700 à 540 de large (« Exploits retenus : 999 » y tient sur une ligne).
- **Essai** : menu « Éclats du Seuil → Essais → Lune fendue » (Nuit Rouge : dix minutes après le début de la prochaine ; Veille : trois
  heures avant ; Date réelle), en mode Jeu, par la date d'essai de `SeasonView` (`SetTrialUtc`, le même code que la PR #409 de la météo,
  pour que les deux fusionnent sans conflit) ; avec la sauvegarde d'essai « lune ».
- Les failles de la lune, les reflets et le colporteur de l'Envers prennent les rendus déjà là (failles du V2.5, reflets de l'Envers, PNJ).
- Les deux Échos de lune fendue de la V3.24.8 (`ExplorationView`) se montrent la nuit de Nuit Rouge et celle de sa veille (voir [Les Échos qui racontent](#les-échos-qui-racontent-v3248)).

**Limites** : rien n'a été vu dans Unity depuis le cloud (compilé contre `EdS.Unity.CompileCheck` seulement) ; pas de volets ni de son
(chiens qui hurlent) ; en réseau, la lune n'est pas montrée.

### Correctifs de la Nuit Rouge (21 décembre 2026)

Défauts vus par Damien dans Unity le 21 décembre 2026 au soir. **Le nouveau rendu n'a pas été vu dans Unity** : images de synthèse seulement.

- **Une seule lune** : le ciel du jeu est une seule image (Poly Haven, *kloofendal 48d partly cloudy puresky*, « Skybox/Panoramic »), assombrie
  et bleuie la nuit : son **soleil** s'y lit comme une pleine lune blanche. `StyleWorld` lit une fois, au premier ciel posé, une réduction de
  1 024 × 512 du panorama par la carte graphique, `SkyMoon.Find` y trouve l'astre (point le plus clair, centre de sa tache, rotation du ciel
  comprise) et `MoonView` pose la lune fendue **exactement devant**, opaque, 3° de rayon (l'astre et son éblouissement en font 1). La lumière
  de la nuit vient de là (`StyleWorld.MoonDirection`). Panorama sans astre ou illisible : la place d'avant (42° de haut, à l'opposé du soleil).
  La console dit au lancement « Lune fendue : posée devant l'astre du panorama du ciel, à … ° de haut. »
- **La lune** : trois textures dessinées par le code, `scripts/atelier/lune/lune_fendue.py` (mers, cratères, fêlure fine et irrégulière, les deux
  moitiés à peine écartées ; lumière de la fêlure ; halo), dans `Interface/Resources/EdsCiel/`. Planche des trois états :
  [docs/cartes/lune_fendue.jpg](cartes/lune_fendue.jpg) (image de synthèse sur un ciel pris dans le jeu).
- **Le ciel rougit** : cinq teintes dans `MoonLooks` (sol, lumière de la lune, ciel, horizon, brume). Ciel dégagé de la capture : (13, 21, 42)
  devient (48, 15, 22), clarté × 1,29 ; le sol rougit moins (ambiance 1 ; 0,66 ; 0,62 au lieu de 1 ; 0,42 ; 0,38), le rouge vient de la lune.
- **Tout le monde rentre** : habitants (`VillageContext.RedNight`), passants et veilleurs du décor (`SpaceView.Village`, à pied de 22 h à 22 h 30
  jusqu'à la maison la plus proche), PNJ nommés (`WorldMarker.BehindDoor` : le corps marche jusqu'à la porte puis se cache, le nom reste sur la
  porte, F parle à travers). À l'aube, tout reprend.
- **Un seul `EventSystem`** : celui du jeu est coupé sous le logo et le titre ; coupé, il n'est plus `EventSystem.current`, et `UiKit.EnsureEvents`
  en créait un second. Il cherche maintenant aussi un système coupé.

**À regarder** (menu « Essais → Lune fendue → Nuit Rouge », sauvegarde « lune ») : une seule lune, ronde, fendue ; les ombres partent d'elle ; ciel et
horizon rouges ; à 22 h la place se vide à pied ; « Garin, l'armurier · à la maison » sur sa porte ; la console sans « 2 event systems » ; les
boutons du titre et du livre répondent. **Limites** : une nuit de nouvelle lune, le halo de l'image reste autour d'une lune pâle ; aucun volet dessiné.

## Les Échos qui racontent (V3.24.8)

Plan des Vallons encore plus loin, idée 5 ; décision 6 de Damien du 19 décembre 2026 ([MONDE.md](MONDE.md#les-échos-qui-racontent-et-la-quête-secrète-v3248)).

- **Silhouettes** (`ExplorationView`, marques `Echo` et `EchoSeen` d'`AdventureSession.ExplorationMarks`) : corps (capsule) et tête de
  lumière pâle, l'objet du témoin (lance du garde, lanterne du passeur et de la gardienne, cloche du crieur, épée de bois de la vieille
  reine), la voix d'en face en forme haute et violette sans tête, un cercle de lueur au sol. Matériau additif translucide (shader des
  particules d'URP, un par Écho, détruit avec lui) ; la lueur respire à chaque image par un bloc de propriétés (`MemoryEchoLooks.Breath`,
  chaque Écho à son rythme) ; regardé, il pâlit. Sans le shader, une forme pâle opaque. Formes simples, aucun achat.
- **La scène** (`EchoSceneView`) : panneau sombre bleuté au milieu bas : nom, « Souvenir de : … », une page à la fois en fondu (0,6 s) ;
  **F**, **Espace**, le bouton d'action au doigt ou « Suite » passent (pendant le fondu, la page s'affiche d'un coup), la dernière referme ;
  **Échap** ou « Fermer » referment à tout moment. Le monde du solo attend pendant la scène (comme sous la chronique) ; la touche qui la
  referme ne la rouvre pas (`_echoClosedAt`).
- **Carnet de l'explorateur** : sept genres (« Échos retrouvés : 7 / 13 ») ; onglet « Livre des Échos » à côté du savoir des pierres : une
  page de scène à la fois (« Le gué des âmes · 1/5 », la première dit le témoin), dans l'ordre du récit.
- **À vérifier en jeu** (lieux d'essai `echos-souvenirs`, `echos-douze`) : la silhouette se voit au crépuscule sur la crête, l'indice tout
  près, F ouvre la scène, F et Espace passent les pages, Échap referme ; le livre des Échos ; la nuit, le treizième devant la pierre de la
  reine, puis l'annonce « Ysarn voudra t'entendre ». Rien n'a été vu dans Unity depuis le cloud.
- **Échos de lune fendue** (« La porte », « La lune dans le lac ») : depuis la V3.24.7, la nuit de **Nuit Rouge** et celle de sa **veille**
  (lune rose), deux soirs par mois réel (décision de Damien du 21 décembre 2026 ; la date vient de `SeasonView`, comme la lune au ciel).
  Pour les voir : menu « Éclats du Seuil → Essais → Lune fendue → Nuit Rouge » (ou « Veille »), puis aller la nuit (après 22 h du monde)
  aux pierres dressées du Seuil (42, 29) ou sur la rive du lac des Aubes (14, −870) ; « Date réelle » revient à l'heure vraie (une nuit
  ordinaire : ils ne sont pas là, l'indice reste).

## Le Cadre des Vallons (V3.24.10)

Décision de Damien du 21 décembre 2026, 21 h 16 : un modèle Tripo pour ce meuble (récompense de l'album photo complet, V3.24.9), 45 crédits
au plus. Compilé contre `tests/EdS.Unity.CompileCheck` seulement ; **rien n'est vu dans Unity depuis le cloud**.

- **Le modèle** (`Assets/EdS/Modeles/Resources/Maison/cadre_des_vallons`) : généré par Tripo en une seule fois (**20 crédits**), fini dans
  Blender (`scripts/atelier/cadre/`) : 0,89 × 0,16 × 1,2 m (emprise du catalogue de la maison : 1 m × 0,25 m), 10 000 triangles, sans
  squelette ; FBX 0,8 Mo, couleur JPEG 1 024 px, relief PNG 512 px (**1,5 Mo** en tout). Rendu Blender :
  [kit_cadre_des_vallons.jpg](cartes/kit_cadre_des_vallons.jpg). Demandé en largeur, reçu en hauteur (deux colonnes de trois cartes) : gardé.
- **Le lien** : `HomeModels` (sans Unity) donne le modèle propre d'un meuble d'après son objet, `HomePieceLook.Own` le porte, et
  `SpaceView.Home` le pose (meuble et aperçu du mode décoration). Fichier absent ou matière pas encore posée (`SpaceView.Dressed`) : le
  **socle des trophées** (`C_BU_GS_A08`) reste, comme en V3.24.9. Le « Tableau des contrats » (`C_IN1_G0_03`) reste en attente.
- **La matière** : `EdsStyle.HomePieces`, appelée par « Préparer l'essai de style » et, si elle manque, **avant toute construction**
  (famille « Meubles de la maison » de `EdsStyle.Construction.cs`).
- **À vérifier en jeu** : le cadre posé contre un mur (N, mode décoration), cartes vers la pièce, aux quatre rotations.

## Interface après l'essai du 21 décembre 2026

Défauts et corrections : [ESSAI_JOUE_2026-12-21.md](ESSAI_JOUE_2026-12-21.md). Compilé contre `tests/EdS.Unity.CompileCheck`, règles pures
testées (`Essai2112InterfaceTests`) ; **rien n'a été vu dans Unity**.

- **Cadres qui suivent leur texte** (`HudPlates.Fit`, sans Unity) : le cadre s'élargit au texte jusqu'à sa largeur maximale, puis le texte passe
  sur deux lignes, puis rétrécit (70 % au plus petit), puis se coupe avec « … ». Une lettre est comptée 0,44 fois la taille de police (mesuré
  sur les deux polices Barlow Condensed du projet : 0,436 au plus pour un texte d'au moins vingt lettres, 0,35 en moyenne).
  - **Indication d'action** : `HudLayoutV21.PromptFor` (place normale `HudPart.Prompt`, la plus grande `HudPart.PromptWide` : 900 × 80 sur PC) ;
    la seconde ligne monte, jamais sur les compétences ni sur les annonces.
  - **Lieu sous la petite carte** : `HudLayoutV21.PlaceFor`, au plus la largeur des quêtes.
- **Annonces** : un fond sombre à la largeur du texte derrière chaque ligne (`HudLayoutV21.ToastFor`, opacité `HudPlates.BackAlpha`, contraste
  d'au moins 4,5 sur la neige). Les noms des lieux, des PNJ et des compagnons s'effacent sous les annonces affichées (`CoversToasts`) ; les
  ennemis et les bulles restent.
- **Barre de compétences et indication** : aucun nom, aucune bulle ni plaque derrière (`HudLayoutV21.CoversBottom`).
- **Scène d'un Écho** : l'aide des touches est dans la fenêtre, entre le compteur et les boutons ; l'indication d'action se cache.
- **Étals `etal_etoffes_vallons` et `etal_legumes_vallons`** : la texture de couleur avait des zones noires (jamais peintes par la cuisson)
  à l'intérieur des îlots UV (3,4 % et 3,0 % de leur surface : haut du panier, côté du comptoir, fentes) ; elles sont remplies de la couleur
  peinte la plus proche du même îlot. Ni le modèle ni la normale ne changent.

## Crue, berges, orage (essai du 22 décembre 2026)

Défauts et corrections : [ESSAI_JOUE_2026-12-22.md](ESSAI_JOUE_2026-12-22.md). Affichage seulement : aucune règle, valeur, donnée ni format ne
change. **Rien n'a été vu dans Unity** ; la crue, les berges et le ciel d'orage ont été dessinés hors de Unity avec les formules des shaders.

- **La crue** : `FloodCourse` (`EdS.Runtime`, testé) met bout à bout les bras de la rivière depuis chaque gué fermé, sur 170 m, et relie les deux gués :
  une seule crue de 572 m, du pied du pont suspendu (elle s'arrête avant : son tablier est au ras des berges) jusqu'en aval du gué sud. La surface
  est à 0,34 m au-dessus des berges au milieu du lit et descend sur les côtés ; **le bord est là où le sol dépasse l'eau** (10 à 20 m de large).
  La nappe (14 000 sommets) se calcule sur un fil de calcul.
- **`Crue.shader` et `Crue.hlsl`** : le maillage donne la place dans le courant, la hauteur d'eau, la force et le sens du courant. Bruit continu étiré
  dans le sens de l'eau (3 m/s dans le lit), écume en filets, au bord, autour des pierres et sur le gué ; un film transparent au bord. Chaque
  couche s'efface quand elle devient plus fine que le pixel. Téléphone : deux couches de moins (`CRUE_LEGER`).
- **Les berges** (`RiverDecor`, `Berge.shader`, `SpaceView.RiverSides`) : la terre se perd dans l'herbe. Dans la vallée et les
  champs, les rives avancent en plages l'une après l'autre (jusqu'à 1,15 m dans un lit de 3 m) : le filet d'eau serpente, et le fond se voit près du bord
  avec l'eau transparente du PC ; pierres, rochers, touffes d'herbe et roseaux (ni gué, ni chemin). La rivière du village et les lacs gardent leur
  largeur d'eau (`RiverDecor.SideOf`). Sans le shader, l'ancienne bande revient.
- **L'orage** (`StormSky`, `CielOrage.shader`, `WeatherCycle.StormSky`, `SkyFlash`, `Gale`) : un plafond de nuages par-dessus le panorama, gris sous
  l'averse, noir sous l'orage, là dès la première image d'une partie chargée en plein orage ; un trait d'éclair devant le regard, deux battements doux
  au plus (aucun réglage pour les personnes sensibles n'existe dans le jeu), des lueurs sans bruit entre deux. La neige d'orage tombe plus vite, penchée.
- **Hauteur de la pluie et de la neige** : comptée depuis le sol, et non plus depuis 0 (`StyleWeather.Update`).
- **La neige de la Nuit Rouge** (`MoonLooks.RedSnow`, `NeigeRouge.hlsl`, globale `_EdsRedSnow`) : sa clarté est gardée, sa teinte devient un rouge
  sombre et terne ; au sol, sur les toits, les berges, l'herbe et le feuillage givrés, le lac gelé.
- **Jeu construit** : `EdsBuildShaders` emporte les trois shaders (`EdsCrue`, `EdsBerge`, `EdsCielOrage`).

**Voir un rendu sans Unity** (OpenGL logiciel ; le sol, l'herbe et la lumière y sont simplifiés) :

```bash
pip install moderngl numpy pillow
dotnet run --project src/EdS.Cli -- apercu-crue /tmp/scene
python3 scripts/apercu_rendu.py /tmp/scene /tmp/vues   # les vues, et planche.jpg (l'image ci-dessous)
```

![Ancienne eau, crue, vue de dessus, berge, ciel d'orage, éclair](cartes/crue_orage_2212.jpg)

*De gauche à droite et de haut en bas : l'ancienne eau redessinée (le quadrillage de l'essai), la crue au gué, vue de dessus, la berge ordinaire, le ciel
d'orage, un éclair. Les deux quilles rouges mesurent 1,80 m.*

**Correctif du 23 décembre 2026** : `Berge.shader` ne compilait pas dans Unity (une variable nommée `pass`, mot réservé de HLSL). La CI ne compile pas les
shaders : `ShaderReservedWordsTests` refuse maintenant ces noms ; les autres erreurs de shader ne se voient toujours que dans la console d'Unity.

## Essai du 23 décembre 2026 : neige, images nettes, brume, crue, orage

Défauts et corrections : [ESSAI_JOUE_2026-12-23.md](ESSAI_JOUE_2026-12-23.md). Affichage seulement, sauf le nom de l'auberge et l'état des enseignes.

**Règle : ne jamais ajouter d'`AssetPostprocessor`, ni changer le `GetVersion` d'un existant.** Unity réimporte alors **toutes** les images du projet
(une heure sur le PC de Damien). Pour régler l'import de quelques images, faire comme `EdsBuildingTextures` et `EdsSharpTextures` : un script
d'éditeur (`InitializeOnLoad`, puis avant une construction) qui ne réimporte que celles dont le réglage change. Le dépôt ne suit aucun fichier `.meta`.
Un test (`Essai2312Tests.Aucun_nouveau_reimport_general`) refuse un nouveau `AssetPostprocessor` ou une version changée.

- **Images nettes** (`EdsSharpTextures`, règle `MachineTier.SharpOf`) : `Titre` sans versions réduites ; `Logo`, `Icones` et `EdsEtals` hors de la limite de textures.
- **Neige du sol** (`SnowCover`, `SnowSheet`, `NeigeSol.hlsl`) : nappe calculée sur un fil d'après les hauteurs du `Terrain`, en 64 tuiles de
  trois finesses (`SnowDetail`), leurs maillages faits un à un (1 ms par image) ; posée 3 cm au-dessus par le shader, plus haut au-delà de 28 m. Tant qu'il
  neige, `heightmapPixelError` descend à 1,5. Chemins lus dans la peinture du sol. Un sol encore en calcul (`StyleWorld.GroundReady`) ou caché attend.
- **Air** (`AirLooks`) : couleur de la brume sous la pluie et l'orage, distances de la brume du matin, voile de l'horizon peint ; `MistBanks` : nappes basses.
- **Crue** (`Crue.hlsl`, `FloodCover`, `FieldMask.Flood`) : les plantes que l'eau noie ne sont plus dessinées tant que la crue est haute.
- **Rendu de contrôle** : `eds apercu-crue` et `eds apercu-neige`, puis `scripts/apercu_rendu.py` ; juger la crue sur les vues `jeu_*`, prises de la caméra du jeu.

## Essai du 28 décembre 2026 : la brume du jeu construit

Défauts et corrections : [ESSAI_JOUE_2026-12-28.md](ESSAI_JOUE_2026-12-28.md).

**Règle : ce qui n'est allumé qu'en jouant doit être gardé exprès par la construction.** La scène construite est vide : Unity retire les variantes de shader
qu'aucune scène ni aucun matériau du projet n'emploie, et l'éditeur, lui, les montre toujours.

- **Brume** (`EdsBuildFog`, règles `BuildFog`) : avant chaque construction, « Fog Modes » passe sur « Custom » (`GraphicsSettings`, fichier non suivi) avec les
  modes posés par les scripts ; un test refuse un `FogMode` du jeu oublié. Après, la Console dit les variantes gardées ; s'il en manque, un
  avertissement (une fenêtre seulement si le réglage n'a pas pu être posé). « Réglage en place, shaders repris de la construction d'avant » : rien n'a été recompilé, c'est normal.
- **Mots-clés de matériaux** (`EdsBuildShaders`) : un modèle par combinaison posée en jouant (`EdsCouleurFondu`, `EdsCouleurLueur`, `EdsCouleurVoile`).
- **Étals** (`StallGround`, `AdventureMap.Stalls`) : aucune plante semée dans leur emprise.

## L'interface qui s'efface (V3.26.1)

Décision de Damien du 29 décembre 2026, 1 h 14 : « un HUD qui s'efface ». Affichage seulement. Règle pure `EdS.Runtime/HudPresence.cs` (testée par
`V3261InterfaceDiscreteTests`) ; `EdsGame.Situation` lit l'état de l'image, `HudView.ApplyPresence` pose les opacités (`CanvasGroup`).

| Élément | On le voit | Il s'efface (en 0,8 s) |
|---|---|---|
| Vie et endurance | l'une des deux n'est pas pleine, mort | 3 s après le retour au plein |
| Compétences | recharge, touche de compétence (même refusée), souris dessus ; toujours au doigt | 4 s après |
| Garde et altérations | garde, parade, altération en cours | 3 s après |
| Résonance et Charges | la valeur change ; toujours tant qu'il reste une Charge de Rempart | 3 s après |
| Compagnon | menu ouvert, compagnon blessé ou à terre, nouvel ordre ; toujours au doigt | 4 s après |
| Boussole et heure | toujours ; entières à la tombée de la nuit et au lever du jour | 5 s : 92 %, sans bande ni directions intermédiaires |
| Petite carte | toujours | 4 s : 70 % ; étoile, lieu à trouver et boss du monde à 100 % |
| Nom du lieu, zone, fête, marché | quand le lieu, la zone, la fête ou l'état du marché change (ni l'heure seule, ni les criées de la place), à la tombée de la nuit ; toujours si la Nuit Rouge est en cours ou annoncée | 6 s après |
| Quête suivie | titre toujours ; étape entière à une nouvelle étape ou avancée | 9 s : le panneau se replie sur le titre |
| Noms au-dessus des têtes | une seule personne (celle à qui l'on parlerait, sinon regardée, sinon la plus proche) et ceux qui importent : [V3.26.4](#les-trous-des-maisons-et-les-noms-de-la-place-v3264) | fondu de 0,2 s ; jamais deux noms qui se touchent |
| Titre du héros | comme les noms de tous | 4 s après |

- **Tout revient à la première image**, à la même place : ennemi engagé à moins de 45 m, ennemi calme à moins de 22 m (6 m pour un mannequin ou un
  piège), secteurs voisins compris, Alt tenu (il rend déjà le curseur, son rôle ne change pas ; après Alt+Tab, il attend d'être relâché ou pressé de nouveau), pause, réglage « toujours visible ». L'entraînement et le réseau gardent tout.
- **Dialogue, étal, livre** : les barres s'effacent en 0,3 s si elles ne servent pas ; le temps de lecture de la quête, du lieu et de la boussole attend
  la fin du dialogue. Le mode photo cache tout, comme avant.
- **Jamais effacés** (ils ne passent pas par la règle) : bords rouges de la vie basse, cible, coup annoncé, barre des ennemis, état du monde (crue,
  événement), annonces, indication « F : … », avis de défaite, course héroïque, niveau gagné. Objets et réputation : leurs annonces, inchangées.
- **Réglage** : pause, « Interface : discrète / toujours visible », `PlayerPrefs` `eds.interface.toujours`, jamais dans la sauvegarde du personnage.
  Rangées du panneau dans `PausePanelLayout` (testé) : au PC il reste au-dessus de l'indication « F : … » ; au téléphone, elle se tait pendant la pause.
- **Autre partie ou retour au titre** : tout se remontre (`HudView.NewGame`) ; le mode photo, lui, rend l'interface telle quelle.
- **Nuit Rouge** : annoncée 7 jours avant, elle ne garde la ligne du lieu affichée que la veille et le jour même (`AdventureSession.MoonAlertDays`,
  décision de Damien du 29 décembre 2026).
- **Lisibilité** : en espace linéaire, un fond à 0,86 tombait à 2,7 de contraste pour l'or sur la neige ; `HudPlates.PanelAlpha` = 0,96 donne 4,5 au
  moins pour les textes parchemin, or et aube, même sur du blanc pur (`HudContrast`). La boussole au repos garde 3 au moins, grâce au contour du texte.
- **Limites** : rien n'a été vu dans Unity. Le jeu n'a pas d'état « arme sortie » : garde, parade et recharges en tiennent lieu. Un nom qui
  passerait sur la place d'un panneau effacé reste caché, comme avant. L'aide (H) reste affichée tant qu'on ne la ferme pas.

À regarder : la place du Bourg après 15 s de marche ; le retour de l'interface à l'approche d'un loup ; le pli de la quête ; les noms dans la foule du
marché ; la boussole et le titre de la quête sur la neige de jour ; le panneau de la pause, resserré, avec une ligne de plus (PC et téléphone).

## La lumière de la place (V3.26.2)

Décision de Damien du 29 décembre 2026 : la place du Bourg d'abord, en deux ambiances soignées à égalité, **plein jour d'hiver** et **soir** (20 h 30).
Affichage seulement. Le projet est en espace **Linéaire** : `EdS.Runtime/LightTable.cs` est la table unique du dehors (six moments du jour, puis le temps et
la neige du sol), testée par `V3262LumiereTests` ; `StyleWorld.Refresh` l'applique. Pièces, dessous, souvenir et Envers gardent leurs réglages et le rendu
« Neutral ». Les curseurs du catalogue s'ajoutent en écart à leurs valeurs d'origine.

| Réglage | Plein jour | Soir |
|---|---|---|
| Soleil (couleur, force, hauteur) | (1 ; 0,91 ; 0,76), 2,7, celle du catalogue | (1 ; 0,63 ; 0,37), 2,6, 12° |
| Ambiance haut | (0,60 ; 0,69 ; 0,86) | (0,52 ; 0,48 ; 0,66) |
| Ambiance côtés | (0,61 ; 0,64 ; 0,70) | (0,58 ; 0,50 ; 0,58) |
| Ambiance sol, puis sol enneigé | (0,46 ; 0,44 ; 0,41), (0,80 ; 0,80 ; 0,82) | (0,42 ; 0,35 ; 0,36), (0,68 ; 0,57 ; 0,60) |
| Brume | (0,80 ; 0,87 ; 0,96), 45 à 620 m | (0,88 ; 0,63 ; 0,57), 35 à 500 m |
| Exposition, contraste, saturation, éclat | 0,35, 0, 2, 0,25 | 0,35, 0, 6, 0,40 |
| Haut du ciel | (0,20 ; 0,41 ; 0,76) | (0,30 ; 0,38 ; 0,63) |
| Neige au soleil, à l'ombre (teintes) | (1 ; 0,985 ; 0,95), (0,80 ; 0,90 ; 1,08) | (1 ; 0,74 ; 0,72), (0,86 ; 0,84 ; 1,04) |
| Brillance du sol | 0,12 (0,9 mouillé) | 0,6 |

- **Ce que l'espace Linéaire faussait** : les nombres écrits dans les shaders (givre, neige, glace, gravier, fleurs) étaient des couleurs d'écran ; la teinte de
  saison, la neige rouge et la teinte des couches du terrain sont des facteurs que Unity ne convertit pas ; l'ambre des lueurs [HDR] pâlissait ; les lampes et
  le soleil, au-dessus de 1, éclairaient moins ; la neige était bornée à 0,95, donc grise une fois les tons rendus. Règle : une `Color` de lumière, d'ambiance,
  de brume ou de matière reste une couleur d'écran ; un `Vector4`, une globale, une couleur [HDR] ou un nombre de shader passe par `LinearColor`.
- **Neige** (`NeigeLumiere.hlsl`) : elle prend la clarté du soleil et la teinte de la table, jamais l'or du soleil ; les lanternes proches l'éclairent (quatre au plus).
- **Ciel** (`Ciel.shader`, `Ciel.hlsl`) : couleurs de l'heure, nuages du panorama recolorés, lueur autour du soleil, étoiles ; au ras du sol, exactement la brume.
  Sans ce shader, le panorama teinté d'avant.
- **Tons** (`SceneTones`) : courbe de la famille « AgX », écrite ici, calculée une fois dans une table lue par « Color Lookup » d'URP après « Neutral ». Table
  absente ou refusée : « Neutral » seul.
- **Lanternes et fenêtres** : allumées de 19 h 15 à 20 h 30 (avant : de 20 h à 21 h 30).

**Régler en direct** (éditeur, mode Jeu ; sans effet dans le jeu construit) : `EdS.Game.LightTuning.Set("soleil.force", 2.4)` change ce qui est montré,
`Set("soir.soleil.force", 2.4)` la ligne du soir ; `Reset(nom)`, `ResetAll()` ; `Names()` liste noms et valeurs ; `ShowMinute(1230)` montre 20 h 30 (-1 : l'heure
du monde). Moments : `nuit`, `avantaube`, `aube`, `jour`, `soir`, `tombee`.

**Photos de contrôle** : héros sur la place, `EdS.Game.LightTour.Take("étiquette")` ou menu « Éclats du Seuil → Essais → Lumière → Photos de la place » : quatre
points de vue, cinq ambiances (midi, soir, aube, nuit, pluie), 20 images dans `Logs/Vitrine/<étiquette>/`. Heure et temps forcés à l'affichage seulement ; les
passants restent ceux de l'heure du monde, et la partie s'enregistre comme d'habitude : prendre une partie d'essai (`--lieu bourg`).

**Limites** : rien n'a été vu dans Unity. Les six shaders ont été compilés hors de Unity avec les fichiers d'URP 6000.3 (DXC), et les couleurs jugées sur un rendu de
contrôle simplifié. Les feuillages enneigés gardent la lumière dorée ; la rivière reflète encore le ciel de jour ; intérieurs, dessous et Envers n'ont pas été
réglés de nouveau pour l'espace Linéaire.

## Les façades de la place (V3.26.3)

Accord de Damien du 29 décembre 2026 (« place vitrine ») : les bâtiments de l'atelier étaient flous de près et leurs fenêtres restaient noires la nuit.
Affichage seulement. Quinze modèles de `Modeles/Batiments` portent maintenant le shader `EdS/Facade` : auberge, chapelle, grange, moulin, tour et les dix
maisons (dont la boulangerie, l'épicerie, la mercerie, la guilde, l'herboristerie). Ni la carrière, ni les étals, ni le puits, ni les ruines.

- **Rien à préparer** : le matériau est fait en jouant (`SpaceView.FacadeLook`) à partir de l'ancien ; ni « Préparer l'essai de style », ni modèle à réimporter. À
  l'ouverture, Unity importe 31 petites images (`Modeles/Resources/Facades`), puis `EdsFacadeTextures` les règle une fois (jamais
  par un `AssetPostprocessor`). Sans le shader, ou avant ce réglage, l'ancienne matière reste.
- **Bords nets** : la couleur cuite (2 048 px pour toute une maison, 512 px sur le PC de Damien, textures « au quart ») se lit un peu à côté du bord, du bon côté :
  bois, enduit, pierres, joints et vitres se touchent sur un pixel de l'écran. Un masque de 1 024 px par bâtiment donne la distance au bord ; il échappe à la limite de textures.
- **Détail de près** : bois, enduit, pierre, tuile, dans une seule image de 512 px (un relief par canal, neutre), posé à l'échelle du monde d'après la matière du
  point, le bois dans le sens de chaque poutre. Plein jusqu'à 8 m, plus rien à 25 m. Téléphone : aucun détail.
- **Fenêtres** : au rythme de `StyleWorld.Lamps` et de `LanternForce`, comme celles du reste du Bourg. Les trois quarts au souper, une sur dix à 3 h, les
  lève-tôt avant l'aube (`FacadeLooks.LitShare`) ; chaque fenêtre a son rang, toujours le même. L'auberge garde 85 % des siennes, l'herboristerie 60 %, la
  boulangerie 30 % ; un jour de noces, 95 % partout. La lanterne des modèles de l'auberge et de l'épicerie s'allume aussi. Le jour, les vitres renvoient un peu de ciel.
- **Neige** : toujours la couche à part `EdS/Neige`. **Fondu** d'un bâtiment qui cache le héros : comme avant, sans variante de plus.
- **Coût** : la passe éclairée a 48 variantes écrites, hors brume et instances ; URP et Unity retirent ce que le projet n'emploie pas (rendu par grappes,
  instances) : il doit en rester 24 par état de la brume (sans, linéaire, exponentielle), soit 72, plus 3 pour l'ombre et la profondeur. Mémoire :
  1,8 Mo par bâtiment présent (masque 1,3, matières 0,5) et 1,3 Mo de détail, soit 29 Mo au plus si les quinze sont là. Une lecture d'image de plus de loin, six de près.
- **Refaire les images** : `scripts/atelier/facades/` (voir son paragraphe dans `scripts/atelier/README.md`). Un nouveau bâtiment s'ajoute à `FacadeLooks.Windows`.

**Régler en direct** (éditeur, mode Jeu) : `EdS.Game.FacadeTuning.Set("detail", 0.6)`, `"nettete"`, `"debut"`, `"fin"` (mètres), `"fenetres.force"`,
`"fenetres.part"` (1 : toutes) ; `ResetAll()`, `Names()` ; ou « Éclats du Seuil → Essais → Façades ».

**À regarder** : l'auberge et la boulangerie à 3 m, de face puis de biais (le bois et les pierres ne doivent ni grouiller ni scintiller en marchant) ; le passage de 25 à
8 m, sans saut ; la place à 20 h 30, puis à 23 h et à 3 h ; une maison qui devient transparente devant le héros ; un toit sous la neige ; F9 devant une façade,
avec et sans le détail (menu « Sans le détail de près »).

**Limites** : rien n'a été vu dans Unity. Le shader a été compilé hors de Unity avec les fichiers d'URP 6000.3 (DXC : Direct3D et Vulkan, pas le compilateur FXC de
Direct3D 11) ; l'aspect a été jugé sur un calcul refait hors de Unity (`apercu.py`), à la lumière simplifiée. Les maisons du kit du Bourg (`Modeles/Decor`), le
puits, les étals et la roue du moulin gardent leur matière. Avec des textures au quart, les enseignes peintes restent illisibles et les croisillons un peu sombres.

## Les coups qui font mal (V3.27.0)

Chantier 3 validé par Damien le 29 décembre 2026. Affichage et son seulement ; en réseau, tout reste sur ce poste. Ce qui manquait et la table des forces :
[COUPS.md](COUPS.md). Rien à préparer, rien à importer, aucun achat.

- **Relevé des coups** : `ICombatClient.DrainImpacts` rend, tick par tick, qui a frappé qui, d'où, et avec quel effet (`Impacts.cs`, d'après
  `CombatEngine.ImpactsLastTick`, relevé d'observation du moteur). `EdsGame.Impacts.cs` montre chaque coup une fois ; un dégât qui dure ne laisse plus que deux gouttes et son nombre.
- **Pause** : `StyleBody.Tempo` règle l'allure des animations des deux corps (états du composant `Animation`, ou vitesse du mélangeur d'un corps humain). Elles
  rattrapent ensuite à 1,35 fois leur vitesse. Au plus 240 ms figées par seconde et par corps. Ni `Time.timeScale`, ni caméra, ni autres combattants.
- **Geste du héros** : une frappe commence 0,14 s avant son contact, l'armé est sauté ; éclats, son et nombre attendent ce contact.
- **Corps** : buste penché (tout le corps pour une bête), recul au plus de 40 cm sur le **modèle**, enfant du corps, posé après les animations et retiré à l'image
  suivante. Un mur, un muret ou la rivière raccourcit le recul (`ImpactRules.Room`). Sans animation de mort, le corps s'abat en 0,34 s du côté du coup.
- **Éclair de la matière** : `MaterialPropertyBlock` sur `_BaseColor`, jamais une copie de matériau, aucun mot-clé. Au plus trois éclairs par seconde à l'écran,
  tous coups confondus, le dernier gardé pour une parade, une garde brisée, un critique ou un coup de grâce. Un écho brille par son contour.
- **Caméra et écran** : une poussée dans le sens du coup, un seul retour ; le champ se resserre sur un critique, un coup de grâce ou une parade. Le bord d'où vient un
  coup reçu rougit (bleuté s'il est gardé).
- **Sons** : souffle de l'arme, choc de la matière, grave du poids ; enregistrements du projet pour la chair, le bouclier, la parade et l'épée, 56 bruitages calculés
  au chargement pour le reste. Variante et hauteur changent à chaque fois ; le volume baisse avec la distance (rien au-delà de 28 m).
- **Réglage** : pause, « Force des impacts : pleine / douce / aucune » (`PlayerPrefs` `eds.impacts`). Douce : tout à moitié. Aucune : ni pause, ni recul, ni éclair
  (de matière ou autour du coup), ni secousse (scènes comprises), ni bord d'écran, ni traînée ; restent les étincelles, les sons et les nombres. Le jeu n'avait pas d'autre réglage de ce genre.

**Coût** (compté, pas mesuré sur la GTX 470 ni l'i5-760) :

| Quoi | Quand | Combien |
|---|---|---|
| Rien ne se passe | chaque image | aucune allocation nouvelle : une liste vide parcourue, quatre bords éteints (non dessinés) |
| Particules | par coup, PC modeste | 7 à 22 selon la matière et la force, plus 3 à 5 de poussière ; 58 par image au plus, 48 au téléphone |
| Éclair de matière | 0,09 s, soit 2 à 3 images à 25 images/s, trois fois par seconde au plus | les matières du corps (24 au plus) sortent du lot du SRP Batcher : un appel de dessin chacune pendant ces images, puis le bloc est retiré |
| Recul contre le décor | une fois par coup | 0,07 ms pour 4 096 obstacles (mesuré dans le cloud ; l'aire des Vallons en a 467) |
| Traînée | pendant une frappe | un maillage de 90 points, 3 µs de calcul (cloud) |
| Bruitages | une fois, sous l'écran de chargement | 73 ms dans le cloud, davantage sur l'i5-760 ; 1,4 Mo |

En moins : les effets des packs étaient copiés puis détruits à chaque coup ; quatre copies par effet resservent maintenant. **Le choix de l'éclair** : une copie de matériau
par corps garderait le lot, mais coûterait de la mémoire et un accroc au premier coup, et se mêlerait à la teinte des morts et des étourdis (`StyleBody.Tint`) ; un mot-clé
d'émission doublerait des variantes. Le bloc ne coûte que pendant l'éclair.

**Régler en direct** (éditeur, mode Jeu) : `EdS.Game.HitTrial.Play("lourd")` (`leger`, `lourd`, `critique`, `mortel`) sur la bête la plus proche, `Receive("lourd", "droite")` (et
`bloque`, `brise`, `parade` ; `devant`, `droite`, `derriere`, `gauche`), `All()`, `AllMatters()`, `Material("pierre")`, `Set("pause.lourd", 90)`, `Names()`, `ResetAll()` ; ou « Éclats du
Seuil → Essais → Impacts ». Ni dégât, ni vie, ni sauvegarde. La Console dit combien de matières le dernier éclair a touchées.

**À regarder** :

1. Une frappe sur un loup : l'arme touche-t-elle quand les éclats jaillissent ? Sinon `geste.contact` (instant du contact dans l'animation, 0,45 s) puis `geste.avance`.
2. La pause : on la sent sans la voir. Trop : `pause.lourd` à 50 ; pas assez : 90. Les jambes d'un héros qui court ne doivent pas sauter en repartant.
3. Trois loups autour : chacun recule du bon côté ; personne ne glisse, n'entre dans un mur ni ne reste penché.
4. Garde, parade et coup reçu, les yeux fermés puis le son coupé : on doit les distinguer des deux façons.
5. Un coup reçu de chaque côté : le bon bord s'allume ; dans le dos, garde levée : « Dans le dos ! ».
6. Un mort sans animation (sanglier) et un avec (bandit) : la chute, la poussière et le choc sourd ensemble (`chute.duree`).
7. La traînée part-elle de la lame ? Avec l'épée du paladin, elle suit le bras, faute d'os d'épée connu.
8. F9 pendant un combat à cinq ennemis, avant et après ; « Aucune » dans la pause ; la rangée de plus dans le panneau, au PC et au téléphone.

**Vu dans Unity le 29 décembre 2026** (éditeur, au ralenti, un loup au village, un pilleur à la mine) : le choc, l'éclair rouge du pelage, les éclats, la chute et sa
poussière partent ensemble, au contact ; le bord rouge s'allume du bon côté. Corrigés sur place : un carré rose vif sur chaque critique (la racine de l'effet du pack n'a pas de
matière : `Effects.Unpaint`), des éclats blancs plus grands que le loup et une parade en boule jaune de trois mètres (réduits de 40 %), et l'herbe : des touffes noires, serrées et
toutes pareilles sur la neige. Sous la neige, sept touffes sur dix sont maintenant enfouies, par plaques ; les autres montrent un bout de paille givrée (`Herbe.shader`,
`EdsEnfoui`). Le blé et les roseaux ne changent pas.

**Limites** : les sons n'ont pas été écoutés, et le réseau, la garde et la traînée n'ont pas été regardés de près. Le contact du geste est une estimation, la même que l'avance des adversaires, pas une mesure de chaque animation. Une forme simple sans modèle (mannequin) ne se penche
pas ; le modèle du Grand Solitaire se penche mais ne se fige pas. Un coup donné au tick même d'un changement de secteur n'est pas montré ; son nombre, si.

## L'enveloppe des dessous (V3.28.0)

« Go » de Damien du 29 décembre 2026. Affichage seulement. Règles, thèmes, coûts comptés et liste de ce qu'il faut regarder : [DESSOUS.md](DESSOUS.md). Rien à préparer,
rien à importer, aucun achat ; aucun réglage d'import n'est touché.

- **Où** : `SpaceView.Shell.cs` (appelé par `Cave`) calcule `DungeonShell` et les images du thème sur un fil de calcul, puis pose les morceaux par tranches (`SliceMs`).
  Il remplace le sol, les quatre murs, les parois, les piliers et le gouffre des kits, et les voûtes des passages maçonnés. Les objets, les portes et l'eau restent ceux
  des kits. Sans le shader, ou si le calcul échoue, l'ancienne boîte est construite.
- **Matière** : « EdS/Dessous », une par dessous, emportée par la construction (`EdsBuildShaders.DessousName`). Trois images de 1 024 ou 512 points, calculées au
  chargement (`DungeonImages`), jamais réduites par le réglage des textures ; celles des deux derniers dessous sont gardées.
- **Préchauffage** : le relevé des variantes (`ShaderWarmup`, menu « Shaders ») se fait en jouant sur le PC ; il ne contient « EdS/Dessous » qu'une fois refait en
  passant par un dessous. D'ici là, la première entrée peut marquer un temps.
- **Lumière** : cuite dans les couleurs de sommets, avec le sens d'où elle vient. L'enveloppe est sur la couche 30 ; les lumières fixes (`CaveGlow`) l'excluent
  (`cullingMask`) et n'éclairent que les objets et les personnages. La lanterne du héros, elle, l'éclaire. L'enveloppe ne porte pas d'ombre, elle en reçoit.
- **Le jour** des portes suit l'heure (`DungeonSkin.Show`, appelé par `CaveDaylight`). Le « Noir complet » garde 12 % de la lumière cuite.
- **Caméra** : `CameraRig.Room` (`DungeonRoom`) raccourcit le bras devant la roche, la voûte et ce qui y pend ; 5,5 m au départ, 8 m au plus. Un pilier mince qui
  cache le héros s'efface ; un mur, jamais : la caméra ne passe pas derrière lui.
- **Réglage en direct** (éditeur) : `DessousTuning.Names()`, `Set("lumiere", 1.3)`, `Reset("lumiere")`, `ResetAll()`. Noms : lumiere, relief, humidite, jour, lueurs, ambiance,
  fond, ombre, vacillement.
- **Aperçu hors de Unity** : `dotnet run --project src/EdS.Cli -c Release -- apercu-dessous <scène>` (écrit aussi les coûts), puis
  `python3 -I scripts/atelier/dessous/apercu.py <scène> <sortie>`. Les objets du kit y sont si `scripts/atelier/dessous/maillages.py` (Blender) a été lancé avant.

## Le sol de la place et l'herbe (V3.26.5)

Accord de Damien du 29 décembre 2026 (« place vitrine ») : prés d'un vert uni, touffes d'une autre couleur que leur sol, bord des pavés tiré à la règle, flaques
mates, neige tachée avec une ligne droite. Affichage seulement. Sur ordinateur, le terrain peint de la zone et le terrain de la région portent le shader `EdS/Sol`.

- **D'où venait la ligne droite dans la neige** : pas d'une case du terrain, mais du bord des pavés (z = -41). La nappe de neige du sol et la neige des pavés, à demi
  transparentes, se superposaient sur la place (deux couches) et pas à côté (une seule). `EdS/Sol` peint la neige lui-même : plus de nappe, plus de couture. Là où la
  nappe reste (téléphone, ancien sol), un point de l'image n'en reçoit plus qu'une (`Stencil` de `Neige.shader`).
- **Un seul passage** (`Sol.shader`, calcul dans `Sol.hlsl`) : les cinq couches de la peinture, les pavés, la pluie et la neige. Les pavés de la place ne sont plus un
  maillage posé par-dessus ; il revient sans le shader, et dans l'Envers.
- **Herbe** : la couleur du pré vient de `SolTeinte.hlsl`, lu par le sol **et** par les touffes (`Herbe.shader`), avec de grandes taches sèches, grasses ou à l'abri ; des
  photos du catalogue, le sol ne garde que le grain. Une touffe prend la normale de son sol. « Teinte de l'herbe » du catalogue agit toujours, en écart à sa valeur
  d'origine. Saisons, givre et Nuit Rouge comme avant ; le blé et les roseaux gardent leurs couleurs.
- **Plan de la place** (`GroundPlan`, sans Unity) : 118 m de côté, 512 points, calculé sur un fil au chargement d'après les routes, les obstacles et les places des PNJ
  et des portes : distance au bord des pavés, chemins que tracent les gens (au plus court, en contournant les murs), pied des murs, ombre des bâtiments.
  Il règle les pavés qui manquent, l'usure, la mousse, les chemins tassés dans la neige, la neige plus épaisse contre les murs, et place 1 300 touffes et cailloux
  de bord (une moitié sur PC modeste).
- **Pluie** : le sol fonce, l'eau reste dans les creux ; elle renvoie le ciel (nuages compris) et la masse sombre des bâtiments, les lanternes y brillent. Les anciens
  disques de flaque ne sont plus posés.
- **Rien à préparer** : ni « Préparer l'essai de style », ni import. Les trois images (bruit, pavés, traces) sont calculées par `GroundImages` au lancement.
- **Coût** : à la compilation, 2 454 instructions et 62 lectures d'image si toutes les branches servaient à la fois, contre 1 223 et 41 pour **chacun** des deux passages du
  terrain d'URP (cinq couches) ; l'hiver, la nappe de neige en moins (1 076 instructions, 31 lectures, sur tout l'écran) et le sol n'est plus affiné. Mémoire
  vidéo : 8,3 Mo. Variantes : 48 écrites dans la passe éclairée, hors brume ; il doit en rester 24 par état de la brume, soit 72, plus 3 pour l'ombre et la
  profondeur ; aucun mot-clé à nous, aucune variante de plus dans `Herbe` et `Neige`. C'est un calcul, pas une mesure sur la GTX 470.

**Régler en direct** (éditeur, mode Jeu) : `EdS.Game.SolTuning.Set("herbe.taches", 0.5)` ; `"herbe.r"`, `"herbe.v"`, `"herbe.b"` (teinte, sol et touffes), `"bords"`,
`"usure"` (chemins et mousse), `"relief"`, `"flaques"`, `"neige.relief"`, `"neige.traces"`, `"neige.murs"`, `"paves.clarte"`, `"mouille"` (1 : trempé sans pluie) ;
`ResetAll()`, `Names()` ; ou « Éclats du Seuil → Essais → Sol ».

**À regarder** : la place aux quatre photos de contrôle, été, pluie et hiver ; le bord des pavés et le pied de l'auberge à 3 m ; un pré en pente avec ses touffes,
de près puis au loin ; la limite entre le terrain de la zone et celui de la région ; la neige qui commence (pavés d'abord découverts) ; les flaques le soir, près d'une
lanterne ; les pavés en marchant (rien ne doit grésiller) ; F9 sur la place, avant et après ; l'entrée du Bourg (pas d'attente plus longue).

**Rendu de contrôle** : `eds apercu-sol <scène>` puis `scripts/atelier/sol/apercu.py` (voir `scripts/atelier/README.md`) : les fichiers `.hlsl` y sont lus tels quels.

**Limites** : rien n'a été vu dans Unity. Le shader a été compilé avec les fichiers d'URP 6000.3 (DXC : Direct3D et Vulkan, pas FXC). Dans le rendu de contrôle, les photos
d'herbe et de terre sont dessinées à la place de celles du catalogue, absentes du dépôt : la clarté de la terre est à juger dans Unity. Les routes des cases lointaines
et les berges gardent leur matière. Téléphone : ancien sol, touffes d'avant.

## Les trous des maisons et les noms de la place (V3.26.4)

Défauts vus par Damien dans Unity le 29 décembre 2026. Affichage seulement ; rien à préparer : Unity réimporte seul huit modèles et trois images.

- **Trous** : Unity ne dessine pas le dos d'une face. `scripts/atelier/facades/trous.py` rend chaque bâtiment, dos des faces en rouge, sous 24 angles. Huit
  bâtiments sur quinze avaient des trous visibles : la **mercerie** (vitrines, angles des murs, ciseaux), l'**auberge** (dessous des deux
  encorbellements et du toit), la **grange**, la maison 3, l'**épicerie** et le **moulin** (dessous du toit), la **boulangerie** (dessous et bout de l'étage), la
  **guilde** (dessus du soubassement). `boucher_trous.py` ajoute 748 triangles en tout. Les faces livrées, le matériau, le pivot, l'échelle, les axes et le dépliage
  sont relus et identiques.
- **Vitrines de la mercerie** : deux petites boutiques ouvertes, avec étagères, rouleaux, piles et une étoffe pendue. Le soir, elles s'éclairent comme une fenêtre (rang
  159 sur 255 : allumées au souper, éteintes vers 23 h).
- **Noms** (`NameBoard`) : en promenade, le nom de **la personne à qui F parlerait** ; à défaut celle que l'on regarde (14 m), sinon la plus proche (4 m).
  S'y ajoutent la cible, les ennemis, un compagnon à la moitié de sa vie ou moins, la personne de la quête, les bulles et le titre du héros. Un nom est entier ou
  absent (fondu de 0,2 s) ; deux noms ne se touchent jamais : **Alt** les montre tous, décalés vers le haut, puis vers le bas ; s'il n'y a vraiment plus de
  place, le moins important manque.

**À regarder** : la mercerie de face à 3 m, puis de biais, à midi et à 20 h 30 ; l'auberge vue d'en bas, contre la façade ; les dessous de toit de la grange et du
moulin ; la place un jour de marché ou de noces, en marchant, puis Alt tenu ; un combat contre une meute (noms et barres décalés).

**Limites** : rien n'a été vu dans Unity ; la nouvelle ligne du shader (`FacadeVitrine`) n'y a pas été compilée. Les vitrines n'ont pas de verre. Les bâtiments hors
des quinze (carrière, étals, puits, ruines, kit du Bourg) n'ont pas été examinés.

## L'essai joué du 29 décembre 2026 (V3.27.1)

Défauts, causes et corrections : [ESSAI_JOUE_2026-12-29.md](ESSAI_JOUE_2026-12-29.md). Affichage seulement ; rien à préparer ni à réimporter.

**À regarder**, dans l'ordre d'une partie :

- **« Continuer » en pleine fête** : F9 dès l'arrivée, puis tourner la vue d'un tour complet. Dans le journal du jeu, la ligne « Pose finie derrière l'écran titre
  (V3.27.1) » donne la durée ; « il en reste » : quatre secondes n'ont pas suffi sur ce PC. L'écran titre attend jusqu'à quatre secondes de plus.
- **Promenade avec Gaspard et Cendre** : aucune invite en marchant ; elle vient une seconde et demie après l'arrêt et part au premier pas. F lui parle quand même.
  À l'arrivée, Cendre ne doit plus cacher le héros ; il ne doit pas clignoter non plus.
- **Dialogue à bout touchant** : le héros recule d'un pas, sans entrer dans un mur ni un étal, puis reprend sa place. Essayer Gaspard, Firmin derrière son étal, et une
  personne dans l'angle d'une pièce.
- **Caméra basse** derrière un banc des noces, la table du banquet, un tonneau du Bourg, la forge de Maëlle, une table de l'auberge : l'objet devient transparent.
- **Haut de l'écran** à l'aube, à midi sur la neige et la nuit : l'heure se lit, le voile ne fait pas une barre noire, aucun nom ne s'y pose.
- **La mine** (1185 ; 360), **la cascade** (600 ; 1076) et **la crypte** de l'abbaye (1759 ; 146), de loin, de près, puis à 21 h : bouche tournée vers l'arrivant, noir
  du passage sans trait clair, lanterne allumée, roche de la même teinte que celle du lieu. Les quatre autres entrées ont une lanterne.
- **Mini-carte** dans la mine, puis dehors l'hiver, l'été et l'automne ; **carte (M)** aux quatre grossissements, autour du Bourg et de la carrière ; les boutons de
  voyage.

**Coût** : une boîte comparée par petit meuble et par image (quelques centaines), aucun rayon ; neuf maillages de plus les jours de noce (huit bancs, un tonneau), avec
la même matière ; trois bouches construites avec leur zone ; la teinte de la carte, 10 ms sur un fil de calcul, une fois par saison.

**Shaders** : l'arrivée ne demande plus de relevé. Pour le premier soir ou la première pluie, refaire « Éclats du Seuil → Shaders : relever en jouant » (l'ancien relevé
date d'avant `EdS/Ciel`, `EdS/Sol` et `EdS/Facade`).

**Limites** : rien n'a été vu dans Unity ; le gain des premières secondes n'est pas mesuré. Le voyage rapide vers la fête n'est pas concerné.

## Les objets et l'ambiance des dessous (V3.28.1)

Pourquoi, quoi, coûts et limites : [DESSOUS_OBJETS.md](DESSOUS_OBJETS.md). Affichage et son seulement ; rien à préparer, aucun modèle ni image à réimporter : Unity ne
compile que trois shaders (`EdS/Objet`, `EdS/EauDessous`, `EdS/Lueurs`), et les matériaux se font en jouant.

- **Photos avant et après** : mode Jeu, une **sauvegarde d'essai**, le héros dehors dans les Vallons, puis « Essais → Dessous → Photos » (ou
  `EdS.Game.DungeonTour.Take("apres")`). Le héros passe vraiment les portes et la partie s'enregistre comme d'habitude. Environ 8 minutes ; images dans
  `Logs/Vitrine/<étiquette>/`, mêmes places, mêmes réglages et mêmes noms que la tournée du 29 décembre 2026 ; deux photos de plus (`…_place.jpg`) pour les lieux dont
  le centre est dans une paroi. V3.28.2 : la vue « a_jeu » est celle du jeu (22° d'inclinaison), et non celle que la souris avait laissée.
- **Vitesse** (V3.28.2) : dans chaque lieu, deux secondes depuis la place du héros, écrites dans `vitesse.txt` du même dossier : images par seconde en moyenne, pire
  image, dessins et triangles quand Unity les donne. L'attente de l'écran est coupée pendant la mesure, puis rendue.
- **Photos de la campagne** (V3.28.2) : menus « Essais → Campagne → Photos » et « Essais → Campagne → Photos d'été » (ou `EdS.Game.CountryTour.Take("apres", true)`), mêmes
  précautions. Le héros voyage aux sept points sûrs (carrière, village, ferme, vallée, lac, mineurs, bergerie), qu'il doit connaître : un voyage refusé est écrit dans
  `vitesse.txt` et ses photos manquent. Vingt-huit images aux places et aux noms de la série du 30 décembre 2026, temps clair, 11 h 30, vitesse à chaque point sûr. Heure,
  temps, date et vue sont rendus à la fin, même si la tournée s'arrête. « Photos d'été » donne au jeu la date du 15 juillet, comme « Essais → Météo → Été ».
- **Régler en direct** : `EdS.Game.DungeonTuning.Set("fond", 0.8)`, `"dessous"`, `"dessus"`, `"lueurs"` ; `Reset()`.
- **Sans un shader** (compilation refusée) : le kit garde son ancienne matière, l'eau celle de la rivière, les anneaux leur disque ; ni flamme ni brume. Jamais de rose.

**À regarder d'abord** : un personnage loin de toute lampe, puis près d'une torche (ni blême ni noir : `StyleWorld.SetCaveFill`) ; un mur près d'une lanterne (pas éclairé deux
fois : couche 30) ; le bassin de la grotte et celui de la citerne (l'eau remplit le creux, aucun trou, rien ne dépasse) ; les outils contre les murs de la mine ; un
wagonnet et une tombe à 2 m (grain, dessus pas blanc) ; un levier que l'on tire ; une dalle à pointes remarquée au moment du coup ; une torche de la crypte à 3 m ; les anneaux d'une porte sur la neige et sous terre.
## Les clients de l'étal qui négocient (V3.30.0)

Décision de Damien du 1er janvier 2027 ; règles et valeurs : [MONDE.md](MONDE.md#les-clients-de-létal-qui-négocient-v3300). Rien à préparer, aucun paquet, aucun achat.

**Quoi regarder** (`eds essai-sauvegarde <sortie.json> --lieu etal`, derrière l'étal de la boulangerie, à 9 h 10) :

1. **F**, pose les quatre brioches de ta main, puis « Héler les passants » : les clients ont un nom ou un caractère dans les annonces. Le cinquième marchande : Toinon, la doyenne du
   lavoir, offre 87 cuivre pour deux brioches affichées 84. L'écran de l'étal passe sur la scène.
2. Réponds avec **1**, **2** ou **3** (← et → changent ta contre-offre), ou à la souris. Ferme avec F ou Échap avant de répondre : elle attend devant la table, fait quelques pas en
   arrière, regarde de loin, revient ; l'invite dit « F : répondre à ton client (Toinon) ». Sans réponse, elle paie le prix affiché au bout de 30 secondes.
3. L'écran fermé, reste derrière l'étal : bulle lisible au-dessus du client, tête tournée vers les pièces, geste de parole, départ de là où il est, sans saut.
4. Hèle les cinq clients **sans fermer l'écran**, puis « Laisser réfléchir » : Toinon est bien devant la table, avec sa bulle, même si trois clients servis sont déjà là.
5. Un **enfant** est petit et trotte ; un **habitué** a toujours la même allure.

**À juger** : la taille de l'écran de la scène (1 100 sur 460), la longueur des bulles, le rythme de l'hésitation (4,5 s à la table, 2 s de loin), et si un client sur quatre qui
marchande est trop ou pas assez.

## Les rumeurs (V3.30.1)

Règles et valeurs : [MONDE.md](MONDE.md#les-villageois-se-souviennent--les-rumeurs-v3301). Rien à préparer ni à réimporter. Vue : `SpaceView.Rumors.cs` ; une bulle peut prendre deux lignes (`HudView.Label`).

**À regarder**, lieu d'essai `rumeurs` (place du Bourg, 19 h 20) :

- **La terrasse de l'auberge**, à une dizaine de mètres, sans bouger : deux clients parlent de Croc-Gris ou de Mâchefer, une seule conversation à la fois, puis une demi-minute de silence. Les bulles de deux lignes
  se lisent et ne couvrent pas les noms.
- **S'approcher au milieu d'une phrase** : ils se taisent, se tournent, puis l'un demande « C'est bien toi, pour… ? ». Traverser la place : les têtes suivent.
- **« Quoi de neuf ? »** chez Odile ou Aldric, deuxième conversation (la première fois, ils se présentent) : rétablir la vérité, rouvrir le dialogue ; en rajouter ; aller jusqu'à la piste, la suivre, revenir.
- **La salle de l'auberge**, le soir : deux PNJ attablés échangent une bribe ; la bulle est au-dessus de la bonne tête.
- **L'exemple de Damien** : tuer un loup près de la ferme l'après-midi ; à 19 h 30 à l'auberge ; le lendemain vers 11 h au hameau. Sauvegarder, quitter, revenir : on en parle encore.
- **À l'étal** (`etal`, ou son propre étal le lendemain d'un exploit) : certains clients bavards ou habitués disent une vraie nouvelle en payant ; la bulle a deux lignes au plus et se lit avant qu'ils partent.
- **La Dame grise** (`rare-dame_grise`, ou l'abbaye un matin de brume entre 5 h et 7 h) : elle est encore là après la nuit, dans la brume du cloître.
- **Silence** pendant un combat, un dialogue, la cérémonie des noces et la Nuit Rouge.

**Coût** : quatre fois par seconde, un test de silence et une recherche du lieu de chaque habitant montré ; les nouvelles d'un lieu sont refaites une fois par minute du monde (7,5 s). Rien n'est alloué entre deux bribes
par la mise en scène.

**Limites** : rien n'a été vu dans Unity (compilé contre `EdS.Unity.CompileCheck`).
