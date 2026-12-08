# Essai joué par Claude du 8 décembre 2026 (jeu construit, PC de Damien)

Demande de Damien (8 décembre 2026) : après la fusion de la V3.05 (PR #329, portes sans écran), « Essai joué complet » : jouer au jeu
construit comme un joueur, noter ce qui ne va pas, puis corriger.

Conditions :
- jeu construit (`unity/Builds/PC`) depuis `main` à la fusion de la PR #329, PC de Damien (GTX 470 de 1,2 Go, i5-760, 8 Go, clavier
  AZERTY), plein écran 1920 × 1080, qualité automatique (textures au quart), joué de 10 h 35 à 11 h 00 par captures d'écran ;
- **partie de Damien** (niveau 1, « Les traces sous le moulin ») reprise d'abord, puis **nouvelle partie** (titre, introduction, création,
  réveil) ; la partie de Damien copiée avant l'essai et remise **à l'octet près** à la fin ;
- une fenêtre restée au premier plan cachait le coin haut droit de l'écran (petite carte, quête suivie) : ces deux éléments ne sont pas
  vérifiés ;
- les portes, dessous, Envers, marches et voyages sont mesurés par l'essai des portes de la V3.05 ([PERFS §20](PERFS.md)).

## Ce qui marche

- Écran titre (héros de la partie, réglages, « Nouvelle partie » et sa confirmation), introduction « Chapitre 1 », création du personnage
  avec le héros **de face** (défaut 4 du 3 décembre réglé) et l'interface masquée ; « Mon personnage… » depuis la pause, au même endroit.
- Réveil : bulle d'étape (touches et gestes), dialogue d'Odile et ses trois réponses, passage à l'étape « frapper ».
- Combat : cible (Tab), compétences, « Morsure » annoncée, loup tué (+25 points d'expérience, peau de loup), chute (« Tu es tombé. Rien de
  ce que tu as acquis n'est perdu. »), reprise à la place du village, vie pleine.
- Dialogues d'Aldric (« F : parler à Aldric, archer de la garde » : l'article est juste), de Maëlle, d'Odile (« Approche-toi encore
  d'Odile… » quand on est trop loin).
- Livre : journal (quêtes, découvertes), carte (lieux découverts, voyage rapide), personnage (équipement du novice, sac, statut,
  expérience, métiers).
- Aucune erreur dans le journal du jeu pendant l'essai.

## Défauts trouvés

Gravité : **B** bloquant, **G** gênant, **M** mineur.

| # | Gravité | Défaut | Suite |
|---|---|---|---|
| 1 | G | « Quitter l'aventure » puis « Continuer » : une image figée de **2,5 à 3,6 s** (la partie relue et ses repères posés en une image). | Corrigé (V3.06) |
| 2 | G | « Les traces sous le moulin », étape de la porte : l'étoile (boussole, carte) montre Maëlle, à la forge, alors qu'il faut d'abord trois minerais de fer à la carrière, à l'est. | Corrigé (V3.06) |
| 3 | M | Juste après une reprise ou une chute : une image de 0,2 à 0,27 s (« repères et villageois en marche » : la grille des trajets des villageois refaite sur le fil du jeu). | Corrigé (V3.06) |
| 4 | M | Réveil, étape « frapper » : « touches 1 à 4 » et « 1 · 2 · 3 · 4 », alors que le héros n'a que deux compétences au niveau 1. | Corrigé (V3.06) |
| 5 | G | Nouvelle partie : en allant parler à Odile (étape 1), un loup du moulin vient sur le héros avant l'étape qui apprend à combattre ; mort en 25 s la première fois. | Question 1 |
| 6 | M | Création : la tenue change à peine l'aspect (« Acier bleuté » et « Lin écru » semblent pareils). Les teintes sont légères, voulues pour les villageois. | Question 2 |
| 7 | M | Texte de la quête : « la forge de Maëlle, juste au nord de la place du village (K) » : on ne comprend pas que K ouvre l'atelier. | Corrigé (V3.07) |
| 8 | M | Étiquettes de PNJ coupées au bord gauche de l'écran (« …NTIE DE MAËLLE »). | Corrigé (V3.07) |
| 9 | M | Un muret de pierres sèches traverse la rivière près du gué. | Corrigé (V3.07) |

Remarque : au clavier à distance de l'essai, la touche « 1 » envoyée avec Maj ne lançait pas la compétence (Maj lève la garde) ; avec la
vraie touche « & / 1 » d'un clavier AZERTY, la compétence part. Le jeu n'est pas en cause.

## Relevé des images lentes (jeu construit, 25 min de jeu)

- Reprise après « Quitter l'aventure » : 2 533 à 3 642 ms d'une image (partie lue 1,4 à 2,4 s, repères des PNJ 0,5 à 0,6 s) : défaut 1.
- Après une reprise ou une chute : « repères et villageois en marche » 215 à 269 ms : défaut 3.
- Première créature d'un genre posée : 0,19 à 0,27 s (connu, [PERFS §20](PERFS.md)).
- Rendu (« reste ») de 0,3 à 0,8 s par moments : premier rendu d'un endroit (textures envoyées à la carte graphique de 1,2 Go).

## V3.06 : les corrections

1. **Retour au titre sans image figée** (`EdsGame.ReopenAdventure`) : après « Quitter l'aventure », la partie est relue sur un fil de
   calcul (`StartPreload`, comme au lancement) puis ouverte par morceaux, une image entre chacun ; l'écran titre s'anime et « Continuer »
   attend la fin.
2. **L'étoile mène à ce qui manque d'abord** (`AdventureSession.Objective`, `FirstNeed`, `SourceOf`) : pour une étape où un PNJ prend des
   objets (livraison, ou réponse qui ouvre un passage), tant qu'ils manquent, l'étoile mène au nœud de récolte le plus proche (de saison,
   prêt de préférence), ou, pour un objet qui se fabrique, à la source de ce qui manque de ses composants, puis à l'atelier de la recette.
   Une étape « récolter » montre aussi sa source. Pour la porte du moulin : le filon de la carrière, puis la forge de Maëlle, puis Maëlle.
3. **Trajets des villageois préparés sur un fil de calcul** (`AdventureSession.PathsReady`) : la grille des trajets (et sa grille de
   navigation) se calcule hors du fil du jeu ; en attendant, les villageois marchent en ligne droite, puis reprennent leur trajet. Mêmes
   trajets qu'avant.
4. **Réveil** : « touches 1 et 2 ; au doigt, boutons 1 et 2 », et « 1 · 2 » dans la bulle.
5. **Villageois** : au plus 6 ms de trajets refaits par image ; ceux qui restent attendent l'image suivante (relevé de la mesure ci-dessous :
   0,14 à 0,19 s d'une image quand tous refont leur trajet à la fois).
6. Relecture indépendante : une erreur pendant la réouverture est montrée (jamais « en préparation » pour toujours) ; une nouvelle session
   sur le même espace (chute, halte) garde la grille des trajets ; l'étoile compte les objets disponibles comme la livraison.

### Mesure dans le jeu construit (8 décembre 2026, 11 h 58 à 12 h 00, corrections 1 à 4)

- « Quitter l'aventure » puis « Continuer » : plus aucune image de plus de 0,3 s (2,5 à 3,6 s avant) ; l'écran « Préparation du monde… »
  s'anime pendant la relecture, puis l'écran titre revient.
- Partie de Damien : l'étoile de la boussole est à l'est (le filon de la carrière), plus au nord-ouest avec le Bourg.
- Restait : « repères et villageois en marche » 0,14 à 0,19 s à la reprise (tous les trajets refaits à la fois) : correction 5, mesurée
  seulement par les tests.

## Réponses de Damien (8 décembre 2026)

13 h 59 : « On laisse, oui mets des couleurs plus franches ».

1. Défaut 5 : rien ne change ; le loup du moulin peut venir dès la première étape du réveil.
2. Défaut 6 : **V3.06b**, les treize tenues du héros ont leurs propres teintes, franches (`HumanWardrobe.Tints`, indices 40 à 52 ;
   `HeroLooks.ClothesTint`) ; « Acier bleuté » n'est plus la teinte neutre. Les villageois et les fêtes gardent les leurs.
   Les étoffes du pack sont sombres et brunes (moyenne mesurée des cartes de couleur : sRGB environ 0,26 ; 0,22 ; 0,14) : une simple
   teinte les assombrit encore (dans le jeu construit, « Bleu de guède » paraissait noir, « Toile claire » kaki). La teinte du héros y est
   donc « peinte » : chaque canal, en linéaire, vaut la teinte × 0,5 ÷ la moyenne de l'étoffe (`HumanWardrobe.HeroPaint`,
   `HeroFabricLinear`), après une saturation de 1,5. Vérifié dans le créateur du jeu construit (quatre aperçus successifs).

## Corrections de la V3.07 (8 décembre 2026)

- Défaut 7 : le texte de l'étape de la porte dit « près de l'enclume, la touche K ouvre l'atelier ; au doigt, le bouton Atelier ».
  Vu dans le jeu construit : sur cinq lignes, ce texte passait sous le titre de la quête suivante du journal (« Le réveil ·
  accomplie ») ; chaque quête du journal prend maintenant la place de son texte (`JournalLayout`, estimation du nombre de lignes),
  les suivantes descendent d'autant ; un texte de deux lignes garde la place d'avant.
- Défaut 8 : une étiquette de la scène près du bord de l'écran est décalée vers l'intérieur et reste entière (`LabelLayout.KeepInside`,
  largeur estimée × 1,1, marge de 8) ; les noms des PNJ le sont avant leur mise en place (`WorldMarkers.Labels`), pour que deux noms
  voisins ne se chevauchent pas une fois décalés, les autres étiquettes dans `HudView.Label`. Une étiquette dont le point est hors de
  l'écran n'est plus montrée (avant, elle y débordait à moitié).
- Défaut 9 : le muret `haie_est` (de x = 0 à 17, en z = 19 à 20) passait sur le bras nord de la rivière (x de 4 à 7), 18 m au nord du gué.
  Il est coupé en deux, une partie sur chaque berge (`haie_est` de 7 à 17, `haie_est_rive_ouest` de 0 à 4), dans `vallons.json` et
  `vallons_chef.json` ; la rivière bloque déjà le passage entre les deux, rien ne change pour le déplacement. Seule la vue (l'eau ne la
  bloque pas) s'ouvre sur les 3 m au-dessus de la rivière que le muret cachait. Un test vérifie qu'aucun muret des zones livrées ne
  passe sur l'eau.

## Questions pour Damien (posées le 8 décembre 2026, 11 h 30)

1. Défaut 5 : au tout début d'une nouvelle partie, les loups du moulin viennent sur le héros pendant qu'il va parler à Odile, avant
   l'étape qui apprend à frapper. Le 3 décembre, tu as gardé le loup du moulin aussi fort au niveau 1. Est-ce qu'on le laisse aussi venir
   pendant la première étape, ou est-ce qu'on fait attendre ces loups derrière le moulin jusqu'à l'étape « frapper » ?
2. Défaut 6 : faut-il des couleurs de tenue plus franches pour le héros (les villageois gardent leurs teintes légères) ?
