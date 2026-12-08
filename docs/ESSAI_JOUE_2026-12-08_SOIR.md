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
| 3 | M | Chute puis reprise : une image de 0,4 à 0,6 s (« zone : corps et créatures (morceau) » 0,2 s : une seule créature prend plus que la tranche de 6 ms ; « zone : carte demandée » 0,07 à 0,14 s). | Non corrigé |
| 4 | M | Réveil, étape 1 : Odile se déplace devant le moulin pendant qu'on va lui parler ; trois « Approche-toi encore d'Odile… » avant le dialogue (le retard des touches à distance aggrave). | Non corrigé |
| 5 | M | Sous l'auvent de la forge, la caméra vient contre le héros : on ne voit plus que l'établi, puis le sol, et plus le héros ; sous l'auvent du moulin, les poteaux cachent le combat contre le premier loup. | Non corrigé |
| 6 | M | Écran titre, pendant le choix « Nouvelle partie » et sa confirmation : 2 à 6 images par seconde (150 à 580 ms par image, rendu) sur ce PC. | Non corrigé |
| 7 | M | Premières images dans la zone après « Continuer » au lancement : 1,1 s deux fois (« monde (Advance) » 0,3 s, passants 0,2 s, horizon et musique 0,1 s chacun). | Non corrigé |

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

## Questions pour Damien (posées le 8 décembre 2026, 19 h)

1. Défaut 1 : la carrière et les ruines (niveau minimum 6) sont sur le chemin de l'étape de la porte, dès le niveau 1. Que faire ?
   - **A (recommandé)** : la carrière et les ruines au niveau minimum 1, comme le village et le moulin (le plan met la carrière dans le
     chapitre 1, niveaux 1 à 5) ; leurs créatures montent avec le joueur comme partout (deux niveaux sous lui).
   - **B** : la carrière et les ruines restent au niveau 6 ; un filon de fer de plus côté village (au moulin, niveau 1) pour la quête.
   - **C** : rien ne change ; le texte de la quête dit qu'il faut être plus fort (niveau 6) pour aller à la carrière.

   **Réponse de Damien (8 décembre 2026, 19 h) : B, « Filon côté village »** (corrigé dans la V3.08).
