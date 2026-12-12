# Essai joué du 10 décembre 2026, soir (V3.14.2, chapitre 2)

Jeu construit sur le PC de Damien (branche `v3.14.2-halte-preparee` à `607fc4c`, même contenu que `main` à `24f98e3` après la fusion de la
PR #346), joué par Claude de 16 h 40 à 17 h 25. Les sauvegardes de Damien ont été remplacées par des parties d'essai, puis remises à
l'identique après chaque essai (vérifié octet par octet).

Parties d'essai :

- **halte** : la ferrure en poche, étape « passage » (pour la V3.14.2) ;
- **chapitre 2** : début du chapitre 2, faite à partir de la partie neuve du matin : niveau 6, tout l'équipement du chapitre 1 porté,
  chapitre 1 fini jusqu'à Gaspard, reprise au camp de la carrière. Pour gagner du temps, la place du Bourg et la porte de l'Est du Bourg
  y sont déjà découvertes (voyage rapide) : la route du bourg (1,1 km) a été faite par la session du jeu (ci-dessous), pas à la main.

Les mêmes étapes ont été jouées par la **session du jeu** (`AdventureSession`, le moteur du jeu sans Unity) : marche par la route,
portes, touche F, voyage rapide, guilde. Ce passage est devenu un test (`V3143EssaiChapitre2Tests`).

## Vérifié dans le jeu construit

| Point | Résultat |
|---|---|
| Halte préparée (V3.14.2) | après la ferrure, en revenant vers la place : « Porte approchée : halte suivante moulin : sol calculé, herbe calculée en 7,8 s » ; halte : image du changement 0,1 s, décor construit en 0,7 s, par morceaux ; puis « Passe la porte du moulin » |
| Gaspard | « Un souvenir remonte » (le souvenir de la meute, laissé à revivre par la partie d'essai), puis son dialogue ; « J'irai au bourg » : quête « Le bourg d'Aube » ; « Le passage est ouvert : il sera franchissable après ta prochaine halte » |
| Voyage rapide | carte (L) : Place du village, Camp de la carrière, Place du Bourg, Porte de l'Est du Bourg |
| Chapelle | porte, Sœur Albe (dialogue complet, confiance +1, +80 points d'expérience) ; étape suivante : Mathurin |
| Auberge | porte, Perrine (la serveuse) et Mathurin derrière son comptoir ; « F : commercer avec Mathurin l'aubergiste » ; F ouvre sa boutique (défaut 1) |
| Renart | « F : commercer avec Renart » (défaut 2), mais F ouvre bien son dialogue ; réponse ferme : la piste des ruines |
| Ruines | deux essais au niveau 6, vie pleine (310) : **tombé deux fois en moins de 10 s**, l'archer jamais touché (défaut 3) |

## Défauts relevés

| # | Gravité | Défaut | Statut |
|---|---|---|---|
| 1 | M | **Mathurin, attendu par la quête, ouvre sa boutique** : la quête dit « Demande à Mathurin… », l'invite dit « F : commercer avec Mathurin », et le dialogue n'est que derrière un petit bouton « Parler » gris, en bas à droite de la boutique (dans l'essai, sous la fenêtre de l'application Claude : impossible à cliquer). Rien ne dit que la quête attend ce bouton. | **Corrigé (V3.14.3)**, sans changer le choix du 30 octobre (F ouvre la boutique) : l'invite devient « F : commercer avec Mathurin l'aubergiste · pour ta quête : son bouton Parler » ; la boutique dit « Mathurin l'aubergiste a quelque chose à te dire pour ta quête » et son bouton devient « Parler (quête) », doré. Question 2 pour la suite |
| 2 | P | « F : commercer avec Renart » alors que son étal est fermé jusqu'à son aveu : F ouvre son dialogue. L'invite ne suivait pas ce que fait F (et un employé qui sert, comme Perrine, avait « parler » alors que F ouvre la boutique). | **Corrigé (V3.14.3)** : l'invite suit `AdventureSession.OpensShop`, la même règle que la touche F |
| 3 | G | **Les ruines tuent en quelques secondes** : l'archer qui fait le guet (l'objectif du chapitre) reste à 6 à 9 m, recule derrière les murs en ruine et fait pleuvoir ses flèches ; le sanglier à côté de la route charge. Au niveau 6 avec tout l'équipement du chapitre 1 : 310 PV perdus en moins de 10 s, deux fois, l'archer à 192/192. Les ruines sont au niveau 6 : dégâts ×2,5 (+30 % par niveau), charge du sanglier d'environ 60 PV. Dans la session du jeu, un pilote qui le poursuit sans faute le tue, mais perd 54 % de sa vie, et l'archer l'entraîne à 57 m au nord, chez les archers de la tour. | **Corrigé (V3.14.4, choix A)** |
| 4 | G | **La seule route entre le village et Gaspard traverse les ruines** : l'archer se tient sur la route (passage des ruines), le sanglier à 6 m d'elle. Au chapitre 1 (niveau 4 ou 5 chez Gaspard), le joueur qui passe perd 30 PV ; celui qui combat tombe (session du jeu : 3 chutes sur 3, au niveau 4 et au niveau 5). Après une chute, la reprise au camp de la carrière remet le joueur à 13 m du sanglier, qui s'engage dès qu'on prend la route. | **Corrigé (V3.14.4, choix A)** |
| 5 | P | Le texte du souvenir passé (« Un souvenir remonte » → Passer) restait affiché sur le dialogue de Gaspard pendant 5 s et cachait ses réponses. | **Corrigé (V3.14.3)** : pendant un dialogue, les annonces attendent sans vieillir ; elles reparaissent quand il se ferme |
| 6 | P | Le titre de la boutique (« MATHURIN L'AUBERGISTE ») passait sous les onglets du livre. | **Corrigé (V3.14.3)** : le titre s'arrête avant le premier onglet et rétrécit pour y tenir |
| 7 | P | Après Gaspard, aucune quête n'est suivie (la quête finie était suivie quand elle a commencé la suivante) : le bourg d'Aube est montré sous la petite carte, mais l'avis « approche-toi encore » et le rappel de la quête dans l'invite ne le comptaient pas. | **Corrigé (V3.14.3)** : ils suivent la quête montrée (la suivie, sinon la première principale en cours) |
| 8 | P | Caméra au bourg : près de la porte de la chapelle, la vue plonge au ras du sol et le héros disparaît ; les charrettes et la toile blanche de l'étal près de la place du Bourg couvrent le héros ou un tiers de l'écran. | **V3.16** : la vue tourne autour du héros contre un mur ; étals, charrettes et chariots en fondu (à vérifier à l'essai) |
| 9 | P | Voyage rapide : 6,1 s (place du Bourg) et 8,8 s (camp de la carrière) de construction sous l'écran de chargement, presque tout pour les créatures (5,7 et 8,4 s) ; la halte du village : 0,7 s. | **V3.16** : seuls les corps à moins de 50 m se font sous l'écran, les autres ensuite par lots (à mesurer à l'essai) |
| 10 | P | Potion (P) appuyée à 65 PV juste avant la seconde chute : le sac montrait encore 2 potions après la reprise. Bue trop tard, ou rendue avec la chute ? | **V3.16** : vérifié, une potion bue ne revient pas ; elle avait été refusée (recharge de 20 s, ou trop tard), sans un mot : le motif s'affiche désormais |

## Chapitre 2 dans la session du jeu (test `V3143EssaiChapitre2Tests`)

Du camp de la carrière, au niveau 6 : Gaspard ; la route du bourg à pied (le sanglier et l'archer engagent, puis lâchent ; environ 230 s de
marche) ; la chapelle (l'allée du milieu, entre les bancs) ; l'auberge (F ouvre la boutique de Mathurin, l'invite et la boutique rappellent
la quête, le bouton Parler ouvre son dialogue) ; Renart (F ouvre son dialogue) ; voyage rapide au camp, l'archer annoncé vaincu à
l'histoire (son combat est la question 1) ; voyage rapide au bourg ; la bourse rendue à Sœur Albe ; F devant Dame Brunehilde ouvre le
tableau de la guilde, inscription ; Renart avoue : chapitre 2 fini (« Les champs et le hameau » commence).

Récompenses relevées par la sonde de l'essai (avec le combat de l'archer) : du niveau 6 au niveau 9 (de 740 à 1 992 points
d'expérience), 9 argent 30 cuivre.

## Questions pour Damien

1. **Les ruines** (défauts 3 et 4). Options : **A**, éloigner le sanglier de la route et garder l'archer du guet dans les ruines (une laisse
   courte : il ne recule plus jusqu'à la tour) ; **B**, A, et les ruines au niveau 5 au lieu de 6 (dégâts ×2,2 au lieu de ×2,5) ; **C**,
   faire passer la route de Gaspard hors des ruines (chemin du sud) ; **D**, laisser ainsi (le chapitre 2 veut le niveau 6 ou plus).
   Recommandation de Claude : **A**, vérifié par des combats simulés (un héros de niveau 6 doit vaincre l'archer seul en gardant au moins
   la moitié de sa vie), puis **B** si l'essai montre encore des chutes.
2. **Les marchands attendus par la quête** (défaut 1). La V3.14.3 garde F pour la boutique (choix du 30 octobre) et rappelle le bouton
   Parler (invite et bouton doré). Option : quand la quête attend ce marchand, F ouvre directement son dialogue (la boutique au F suivant).
   Recommandation de Claude : garder la V3.14.3, et passer à l'option si le rappel ne suffit pas à l'essai.

## Réponse de Damien et V3.14.4 (10 décembre 2026, 19 h)

Réponse de Damien : « 1 A et 2 on garde ».

- **Question 1, choix A (V3.14.4)** : le sanglier part de (16 ; −6) à (11 ; −43,5), au bord du lac des Aubes (niveau 6, comme les
  ruines), à 14 m du chemin du lac et à 32 m du camp de la carrière (son aggro : 10 m). L'archer qui fait le guet n'a plus de distance minimale :
  il ne recule plus devant le Bastion, il garde son poste et tire (une laisse courte seule l'aurait renvoyé chez lui, vie pleine, chaque
  fois qu'il reculait jusqu'à son bord). Sa laisse (20 m) le ramène s'il suit un joueur qui passe. Les ruines restent au niveau 6.
- **Mesuré par la session du jeu** (pilote qui ne pare pas et ne boit pas) :
  - niveau 6, du camp à l'archer : l'archer tombé à moins de 8 m de chez lui, 118 à 152 PV sur 310 restent (avant : deux chutes en
    moins de 10 s dans l'essai joué) ;
  - niveaux 4 et 5, du village à Gaspard : en passant, 30 PV perdus, plus de sanglier ; en combattant l'archer, aucune chute, 142 PV
    sur 300 restent (avant : 3 chutes sur 3).
- **Question 2** : la V3.14.3 est gardée.

## Au prochain essai

- Les ruines (V3.14.4) : l'archer du guet à son poste, plus de sanglier sur la route de Gaspard.
- Mathurin : l'invite « pour ta quête : son bouton Parler » et le bouton doré.
- La meute et Croc-Gris (toujours pas essayés à la main).
