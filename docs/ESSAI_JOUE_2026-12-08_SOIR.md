# Essai joué par Claude du 8 décembre 2026, soir (jeu construit, PC de Damien)

Demande de Damien (8 décembre 2026, 17 h 26) : « Corrige les 3 points et faut un nouvel essai joué ». Après les corrections de la V3.07
(PR #332 : texte de la porte, étiquettes au bord de l'écran, muret sur la rivière, journal), jouer au jeu construit comme un joueur,
noter ce qui ne va pas, puis corriger.

Conditions :
- jeu construit (`unity/Builds/PC`) depuis la branche de la V3.07 (tête `5c83eee`), PC de Damien (GTX 470 de 1,2 Go, i5-760, 8 Go,
  clavier AZERTY), plein écran 1920 × 1080, qualité automatique, joué de 18 h 33 à 18 h 44 par captures d'écran et touches envoyées
  à distance (chaque action arrive avec une ou deux secondes de retard : un combat se joue mal ainsi) ;
- **partie de Damien** (Chevalier gardien, niveau 1, « Les traces sous le moulin », étape de la porte) reprise d'abord, puis **nouvelle
  partie** (titre, confirmation, création, réveil jusqu'au premier loup) ; la partie de Damien copiée avant et remise **à l'octet près** à
  la fin (vérifié) ;
- une fenêtre restée au premier plan cache le coin haut droit de l'écran (petite carte, quête suivie) : non vérifiés ; pendant l'essai, une
  fenêtre « PyDoc (Python 3.13) » s'est ouverte sur le PC (pas le jeu) et a pris le clavier une fois ;
- images lentes relevées par le jeu lui-même (`saccades.txt`).

## Ce qui marche

- Les corrections de la V3.07, vues dans le jeu : « COLOMBE, L'APPRENTIE DE MAËLLE · À LA FORGE » et « ALDRIC, ARCHER DE LA GARDE · AU
  GUÉ » entiers au bord gauche ; le texte de la porte (« la touche K ouvre l'atelier ») entier dans le journal, la quête suivante en
  dessous ; au nord du gué, les deux murets s'arrêtent chacun à sa berge.
- Dialogues : capitaine Bérenger (« F : parler au capitaine Bérenger, de la garde »), Odile et ses réponses.
- Nouvelle partie : confirmation « Oui, effacer et recommencer », création (héros de face, « Acier bleuté » bleu-gris), réveil : bulle
  d'étape (touches et gestes), étape « frapper » avec « touches 1 et 2 ; au doigt, boutons 1 et 2 » et « 1 · 2 » (V3.06), loup tué
  (points d'expérience), étape suivante (garde : clic droit ou Maj).
- Chute (« Tu es tombé. Rien de ce que tu as acquis n'est perdu. ») et reprise à la place du village, vie pleine.
- Atelier (K) : recettes de la forge et de l'herboristerie, « Pas ici : approche-toi d'un atelier ou du nœud » hors de la forge.
- Carte (M) : molette pour zoomer, lieux découverts.
- Aucune erreur dans le journal du jeu pendant l'essai.

## Défauts trouvés

Gravité : **B** bloquant, **G** gênant, **M** mineur.

| # | Gravité | Défaut | Suite |
|---|---|---|---|
| 1 | B | « Les traces sous le moulin », étape de la porte : les trois minerais de fer ne se trouvent qu'à la **carrière** (filons en (31, −14), (44, −2), (54, 4)), lieu de **niveau minimum 6**, et le chemin passe par les **ruines** (niveau 6) juste après le gué, où le sanglier attaque. Pour un héros de niveau 1, le sanglier a 272 PV (170 au niveau 1) et sa charge 62 dégâts bruts (25) : **trois chutes en trois essais**, en quelques secondes. Le plan des Vallons met pourtant la carrière dans le chapitre 1 (« niveaux 1 à 5 », [PLAN_VALLONS_SOLO](PLAN_VALLONS_SOLO.md)). | Corrigé (V3.08, réponse B) |
| 2 | G | « Nouvelle partie » : une image figée de **2,5 s** juste après « Oui, effacer et recommencer » (« démarrage : partie lue » 1,4 s, « zone : repères, PNJ » 0,5 s) : la partie était ouverte d'un bloc. | Corrigé (V3.08) |
| 3 | M | Chute puis reprise : une image de 0,4 à 0,6 s (« zone : corps et créatures (morceau) » 0,2 s : une seule créature prend plus que la tranche de 6 ms ; « zone : carte demandée » 0,07 à 0,14 s). | Corrigé (V3.09) |
| 4 | M | Réveil, étape 1 : Odile se déplace devant le moulin pendant qu'on va lui parler ; trois « Approche-toi encore d'Odile… » avant le dialogue (le retard des touches à distance aggrave). | Non reproduit (V3.09) |
| 5 | M | Sous l'auvent de la forge, la caméra vient contre le héros : on ne voit plus que l'établi, puis le sol, et plus le héros ; sous l'auvent du moulin, les poteaux cachent le combat contre le premier loup. | Non reproduit (V3.09) |
| 6 | M | Écran titre, pendant le choix « Nouvelle partie » et sa confirmation : 2 à 6 images par seconde (150 à 580 ms par image, rendu) sur ce PC. | Corrigé (V3.10) |
| 7 | M | Premières images dans la zone après « Continuer » au lancement : 1,1 s deux fois (« monde (Advance) » 0,3 s, passants 0,2 s, horizon et musique 0,1 s chacun). | Corrigé (V3.10) |

## Relevé des images lentes (jeu construit, essai de 18 h 33)

- Pendant le jeu, hors chargements : aucune image de plus de 0,2 s, sauf à la reprise après une chute (défaut 3 : 0,42 et 0,60 s), une
  image de 3 s quand la fenêtre PyDoc a pris le premier plan (rendu, pas le jeu) et une image de 0,64 s à « Quitter l'aventure »
  (« fin de Update, autres scripts, animation »).
- Nouvelle partie : 2,5 s (défaut 2) ; création, première image de la zone : 0,65 s (« corps et créatures (morceau) » 0,2 s, « arène :
  corps » 0,1 s).

## Corrections de la V3.08 (8 décembre 2026)

- Défaut 2 : « Nouvelle partie » lit la partie sur un fil de calcul et l'ouvre par morceaux (`ReopenAdventure`, comme le retour à l'écran
  titre de la V3.06) ; l'écran titre reste plein (son fondu de sortie attend que la partie soit prête : `TitleView.Tick`), rien de
  l'ancienne partie ne se montre entre-temps. Mesuré dans le jeu construit (20 h 04) : sous l'écran titre, aucune image de plus de
  0,34 s (le rendu de l'écran titre, défaut 6) ; puis l'introduction et le créateur. Reste une image de 0,95 s à la première image dans la
  zone (« repères et villageois en marche » 0,48 s, « corps et créatures (morceau) » 0,28 s), de la même famille que le défaut 7 : non
  corrigée ici.
- Défaut 1 vu dans le jeu construit : l'étoile de la boussole au nord-est ; le filon entre la roue du moulin et la rivière ; « F : récolter
  Minerai de fer », « Récolte : Minerai de fer ×1 (+12 en Minage) », le filon revenu 20 s après ; le texte de l'étape dans le journal.

- Défaut 1 (réponse de Damien, B : « Filon côté village ») : un filon de fer au pied du moulin, côté rivière (`filon_moulin`, (2, 8),
  lieu du moulin de niveau 1, à plus de 3 m de la porte du moulin et des places d'Odile, hors de portée des loups du moulin ; même modèle
  que le petit filon de la carrière). Il réapparaît en 20 s au lieu de 60 s : les trois minerais de la quête se récoltent en moins d'une
  minute. La carrière et les ruines restent au niveau 6. L'étoile de la quête (boussole, carte) mène à ce filon, le plus proche ; le texte
  de l'étape dit « au filon au pied du moulin, côté rivière (la carrière, à l'est de la rivière, en a d'autres, mais ses bêtes sont bien
  plus fortes) ».

## V3.09 : les petits défauts (8 décembre 2026, soir)

Demande de Damien (8 décembre 2026, 20 h 20) : « Corrige tout ». Le relevé des saccades est plus fin (repères : nœuds et étals, emploi du
temps, trajets, PNJ montrés, corps des PNJ ; un corps de créature ou de PNJ lent est nommé dans le journal du jeu), puis trois essais du
jeu construit (20 h 47, 21 h 18 et 21 h 45).

- Défaut 3 (reprise après une chute) : la zone était reconstruite d'un bloc, en une image (les « morceaux » de créatures, 0,2 s, tous dans
  la même image ; une créature seule à 0,19 s au premier essai, aucune au-dessus de 40 ms au second), plus la carte. La reprise passe maintenant par la construction
  par morceaux des changements de zone, sous un écran noir court (`ChangeSession` : le héros était à terre à la dernière image de la
  session montrée ; relu aussi après le monde de l'image, relecture indépendante). Mesuré dans le jeu construit (21 h 47) : écran noir
  court, trois images de construction (0,17 s au plus, les créatures dessous), puis une image de 0,34 s au premier rendu du village (rendu,
  comme après une porte), au lieu d'une image de 0,44 à 0,60 s en pleine vue.
- Défaut 4 (Odile) : **non reproduit**. Sans toucher le clavier, Odile reste à sa place devant le moulin (huit secondes d'observation ; sa
  place vient de l'heure, (−8, 3) le matin). Les « Approche-toi encore… » venaient du jeu à distance : touches en retard, et une caméra
  basse qui se tourne derrière le héros quand il marche de côté ; la portée pour parler est de 3 m.
- Défaut 5 (caméra sous l'auvent de la forge) : **non reproduit** avec la caméra à son inclinaison : le héros reste visible, la vue est
  serrée (environ 2 m). L'image de l'essai (héros caché, le sol) venait de la souris en mode « souris libre », qui avait couché la caméra
  vers le sol pendant les clics à distance dans la fenêtre du jeu.
- Défaut 6 (écran titre lent) : il ne l'est que pendant les 5 à 7 s où la partie s'ouvre derrière lui (après « Quitter l'aventure » ou
  « Nouvelle partie ») : 100 à 250 ms par image, dont 2 à 8 ms de scripts du jeu, le reste hors des scripts (rendu, envoi des textures) ;
  au repos, l'écran titre est fluide. La lecture de la partie sur un fil de calcul est passée en priorité « sous la normale » : sans effet
  mesurable. Non corrigé ; le menu répond pendant ce temps.
- Défaut 7 (premières images dans la zone) : après « Continuer », la première image dure 0,8 à 1,4 s (monde 0,06 à 0,46 s, passants et
  habitants 0,08 à 0,29 s, neige posée 0,12 s, musique 0,08 s, horizon 0,07 s, saisons 0,04 à 0,11 s) ; après « Nouvelle partie », 0,3 à
  0,5 s (« repères : corps des PNJ » 0,15 à 0,27 s, aucun PNJ seul au-dessus de 40 ms). Beaucoup de petits premiers passages, sans cause
  unique : non corrigé, à reprendre dans un chantier de performances (préparer ces premiers passages sous l'écran titre).

## V3.10 : chantier des performances (9 décembre 2026)

Demande de Damien (9 décembre 2026, 0 h 51) : « Fait 1 puis enchaîne 2 » (le chantier des performances, puis un essai joué complet).
Mesures dans le jeu construit, sur le PC de Damien (i5 760, quatre cœurs ; GTX 470 ; 8 Go, dont 84 à 93 % pris pendant les essais,
l'éditeur Unity ouvert). Le relevé des saccades découpe maintenant toute l'image : scripts passés avant le jeu, rendu des caméras,
OnGUI, « entre deux images » (affichage, carte graphique, physique, entrées), temps de Unity (`FrameTimingManager`) et mémoire du PC.

Ce que le relevé a montré (essai de 1 h 52) :

- Écran titre lent (défaut 6) : ni les scripts ni la mémoire gérée, mais le rendu (« rendu des caméras » 60 à 180 ms) pendant que la
  carte peinte de la zone se calcule en arrière-plan (environ 20 s sur ce processeur à quatre cœurs) : les fils de rendu de Unity
  attendaient un cœur libre.
- Premières images (défaut 7) : sous Mono, chaque méthode est compilée à son premier appel ; la première image payait aussi les premiers
  pas des passants et des PNJ, leurs corps, et surtout la grille de navigation des créatures, construite sur le fil du jeu à la première
  recherche de chemin (jusqu'à 4,4 s, quelques secondes après « Continuer ») car sa préparation d'avance ne commençait qu'à la première
  image de l'aventure.

Corrections :

- Le code des projets portables (environ 19 000 méthodes) est compilé d'avance sur un fil de calcul en priorité basse au lancement
  (4,6 à 5,3 s, pendant le logo et le chargement) (`CodeWarmup`).
- Sous l'écran titre (et sous l'écran de chargement d'une porte ou d'une reprise), les premières images de la zone sont répétées en trois
  passes : grilles de navigation lancées, repères, PNJ et leurs corps, foule, saisons, neige, habitants, vue posée sur le personnage,
  cicatrices, caravanes, terres corrompues, portes, chantiers, décor, météo et nuit ; le monde n'avance pas, aucun son, ni commande ; puis
  deux rendus du monde derrière l'écran opaque (textures, modèles et shaders prêts) (`RehearseShown`).
- La carte peinte se calcule en priorité basse (`LowPriority`) : le rendu passe avant.
- En revenant à l'écran titre, les modèles et textures de la partie quittée sont rendus à la mémoire avant de la relire.
- Un fichier `essai-perf.txt` du dossier des données coupe une préparation pour la mesurer (« sans-code », « sans-repetition »,
  « sans-liberation ») ; sans fichier, tout est actif.

Mesuré dans le jeu construit (2 h 31, même parcours : « Continuer », retour à l'écran titre, « Continuer », retour à l'écran titre) :

| Moment | Avant (V3.09, 8 décembre 21 h 45 ; V3.10 sans les corrections du 2e temps, 1 h 52) | V3.10 |
|---|---|---|
| Lancement jusqu'à l'aventure ouverte | 36,7 s | 36,6 s (répétition comprise, 0,4 s) |
| Premières images après « Continuer » | 0,73 s puis 0,37 s ; puis 4,4 s (grille de navigation) | 0,18 s, 0,11 s, 0,14 s |
| « Continuer » après un retour à l'écran titre | 0,51 s puis 1,64 s | 0,11 s (une seule image au-dessus de 0,1 s) |
| Écran titre après « Quitter l'aventure » | des dizaines d'images de 0,11 à 0,3 s | deux morceaux de construction à 0,12 s, une image à 0,15 s |

Limites : une image de 0,1 à 0,14 s reste aux premières secondes (corps des PNJ qui entrent dans la vue, 75 à 80 ms) ; la mémoire du PC
était prise à 84 à 93 % pendant ces essais (éditeur Unity ouvert), ce qui rend les mesures variables d'un essai à l'autre.

## Questions pour Damien (posées le 8 décembre 2026, 19 h)

1. Défaut 1 : la carrière et les ruines (niveau minimum 6) sont sur le chemin de l'étape de la porte, dès le niveau 1. Que faire ?
   - **A (recommandé)** : la carrière et les ruines au niveau minimum 1, comme le village et le moulin (le plan met la carrière dans le
     chapitre 1, niveaux 1 à 5) ; leurs créatures montent avec le joueur comme partout (deux niveaux sous lui).
   - **B** : la carrière et les ruines restent au niveau 6 ; un filon de fer de plus côté village (au moulin, niveau 1) pour la quête.
   - **C** : rien ne change ; le texte de la quête dit qu'il faut être plus fort (niveau 6) pour aller à la carrière.

   **Réponse de Damien (8 décembre 2026, 19 h) : B, « Filon côté village »** (corrigé dans la V3.08).
