# Essai joué du 9 décembre 2026 (nuit) : V3.10, jeu construit

Demande de Damien (9 décembre 2026, 0 h 51) : « Fait 1 puis enchaîne 2 » (le chantier des performances V3.10, PR #335, puis un essai
joué complet). Essai de 2 h 45 à 3 h 07 sur le PC de Damien (i5 760, GTX 470, 8 Go), jeu construit de la V3.10 (`da69be6`), partie de
Damien (Bastion, niveau 1 puis 2, quête « Les traces sous le moulin »), joué à distance par Claude au clavier (la souris n'a pas servi
dans le jeu : en « souris libre », elle couche la caméra). Sauvegardes de Damien remises à l'octet près ensuite (`.ancienne` comprises,
non touchées). Aucune erreur dans le journal du jeu.

## Ce qui marche

- « Continuer » : la zone s'affiche sans à-coup (premières images de 0,1 à 0,2 s, V3.10).
- Quête « Les traces sous le moulin » jusqu'au pré des loups : trois minerais récoltés au filon du moulin (il revient en 20 s), ferrure
  fabriquée à la forge (K), donnée à Maëlle (dialogue, « Maëlle t'accorde davantage sa confiance »), barrière du moulin ouverte après une
  halte, passage vers le pré.
- Combat contre les loups : compétences (1 et 2), attaques annoncées au sol, potion (+100 PV), butin (peau de loup), expérience (+25).
- Chute (« Tu es tombé. Rien de ce que tu as acquis n'est perdu. ») puis reprise à la place du village, PV pleins.
- Journal, carte, atelier, arbre des Éclats (1 point à placer), fiche du personnage, menu de pause, retour à l'écran titre, « Quitter ».

## Défauts trouvés

| # | Gravité | Défaut | Statut |
|---|---|---|---|
| 1 | G | « Faire halte » (place du village) fige le jeu **11,2 s** d'une seule image (l'écran reste gris foncé) : la zone est reconstruite d'un bloc (cases du sol 1,5 s, attente du sol 1,4 s, routes, taches et champs 1,4 s, obstacles 0,9 s, attente de l'herbe 0,7 s…). Une halte change de session dans la même zone : elle ne passe ni par la construction par morceaux des changements de zone (V3.05) ni par celle de la reprise après une chute (V3.09). | Corrigé (V3.11) |
| 2 | M | La reprise après une chute attend **2,3 s** la carte de la zone (117 images d'attente « carte ») ; l'écran noir court devient l'écran peint. La carte de la zone a été recalculée en entier sur un fil de calcul, alors que celle de l'ouverture est gardée (`FinishPreload`) ; cause à trouver (piste : la halte d'avant a ouvert le passage du moulin, la carte gardée ne vaut plus). | Corrigé (V3.11) |
| 3 | M | Près du filon du moulin, un **sanglier de l'autre rive** (272 PV) accroche le héros : il annonce une charge en boucle (2,3 s, 1,2 s, 3,0 s, 4,0 s…) sans jamais venir, et tant qu'il est accroché le voyage rapide est refusé (« Pas de voyage en plein combat »). À chaque passage près du filon. | Corrigé (V3.11.1, choix A2) |
| 4 | M | Au pré des loups, la meute (Croc-Gris et deux loups) tue le héros de niveau 2 en 8 s environ depuis 178 PV, potion bue ; juste avant, deux loups au mur du moulin lui avaient pris 170 PV. | Niveau conseillé (V3.11, choix C) ; équipement du chapitre 1 (V3.12, choix A3) |
| 5 | P | Toit du moulin vu de près (côté rivière, deux fois) : un grand aplat brun sans texture couvre la moitié à deux tiers de l'écran ; on ne voit que les jambes du héros. | Corrigé (V3.11) |
| 6 | P | Dialogue de Maëlle : elle demande « Tu veux que je la pose sur la porte du moulin ? » et la réponse du joueur dit « je la pose » ; puis « La porte du moulin s'ouvrira à ton prochain passage », alors qu'elle s'ouvre à la halte suivante (le journal le dit). | Corrigé (V3.11) |
| 7 | P | Le journal ne montre pas le compte des minerais (0/3 à 3/3) pendant l'étape. | Corrigé (V3.11) |
| 8 | P | Au village, juste après la halte, 10 s d'images de 100 à 330 ms (rendu des caméras 50 à 275 ms, carte graphique 40 à 85 ms), pendant que la carte se repeint en priorité basse. Non attribué (GTX 470). | Piste corrigée (V3.11.2), à mesurer |

## Mesures

- Lancement jusqu'à l'aventure ouverte : 36,6 s ; « Continuer » : 0,18 s, 0,11 s, 0,14 s ; « Continuer » après un retour à l'écran
  titre : 0,11 s (voir [le rapport de la V3.10](ESSAI_JOUE_2026-12-08_SOIR.md#v310--chantier-des-performances-9-décembre-2026)).
- Halte : une image de 11,2 s (défaut 1). Reprise après une chute : 2,6 s sous l'écran de chargement, dont 2,3 s d'attente de la carte
  (défaut 2).
- Mémoire du PC pendant l'essai : 71 à 73 % (éditeur Unity ouvert).

## Questions pour Damien

1. **La meute du pré des loups** (défaut 4) : au niveau 2, elle tue le héros en 8 s. Options : A, la laisser ainsi (il faut monter de
   niveau avant, l'étape dit « Méfie-toi de la meute ») ; B, l'affaiblir pour un héros de niveau 2 (Croc-Gris seul d'abord, les loups
   ensuite) ; C, prévenir plus clairement (niveau conseillé dans le journal). Recommandation de Claude : C, et B si l'essai montre encore
   des chutes en série.
2. **Le sanglier de l'autre rive** (défaut 3) : une créature qui ne peut pas atteindre le héros (rivière, mur) l'accroche quand même.
   Options : A, une créature sans chemin vers le héros renonce au bout de quelques secondes et ne compte plus pour « en combat » (le voyage
   rapide redevient possible) ; B, réduire sa distance d'accroche ; C, laisser ainsi. Recommandation de Claude : A (une règle du moteur,
   avec ses tests et un nouveau journal de référence si un journal change).

## Suite proposée (V3.11)

Défauts 1, 2, 5, 6 et 7 (sans décision de jeu), mesure du défaut 8, puis 3 et 4 selon les réponses.

## Réponse de Damien et V3.11 (9 décembre 2026)

Réponse de Damien (9 décembre 2026, 9 h 41) : « Je choisi tes recommandations puis 3.11 » : question 1, C (niveau conseillé), puis B si
besoin ; question 2, A ; puis la V3.11.

- **Question 2 reprise** : rejouée dans le moteur (partie neuve des Vallons, personnage posé au filon du moulin, 20 s), la scène montre que
  le sanglier (16, -6) ne s'engage jamais (il reste chez lui, à 19,8 m) et qu'un chemin existe vers le héros (par le gué). Le voyage
  rapide était refusé par **le loup du moulin, calme, à 9,2 m** : la règle « en plein combat » compte tout ennemi vivant à moins de 12 m,
  engagé ou non. Le sanglier n'était que dans le cadre de cible (la cible du personnage), avec le minuteur de sa charge. Le choix A ne
  corrige donc pas ce défaut : nouvelle question posée à Damien le 9 décembre 2026 (A2 : seuls les ennemis engagés, et ceux à moins de
  5 m, bloquent le voyage ; B2 : éloigner encore le filon ; C2 : laisser). Réponse de Damien (9 décembre 2026, 11 h 40) : « A2 ».
  **V3.11.1** : pour le voyage rapide, un ennemi calme ne compte qu'à moins de 5 m ; un ennemi engagé, à moins de 12 m ou s'il vise le
  personnage à sa laisse (`WorldSession.InCombatForTravel`). La halte, les talents, l'équipement et le reste gardent les 12 m.
- **Défaut 1 et 2** : toute session après la première (porte, voyage, reprise, **halte**) se construit par morceaux sous l'écran de
  chargement ; sa carte est préparée sur un fil de calcul puis gardée parmi les cartes connues (la reprise suivante la reprend). La carte
  gardée à l'ouverture ne valait plus après la halte, qui avait ouvert le passage du moulin (contenu de la carte changé).
- **Défaut 4** (choix C) : « niveau 4 conseillé » dans les étapes du pré des loups (comme celle de Croc-Gris).
- **Défaut 5** : la caméra dans la boîte du moulin le fait passer en transparence (comme le porche d'une maison, V3.00).
- **Défaut 6** : « La ferrure tiendra : pose-la sur la porte du moulin. » ; « La porte du moulin s'ouvrira après ta prochaine halte. »
- **Défaut 7** : le journal montre ce qu'il faut réunir pour l'étape, compté dans le sac : « À réunir : Ferrure 0/1 · Minerai de fer 2/3 »
  (objets que le PNJ prend ; pour un objet qui se fabrique et qui manque, les composants de sa recette).

## V3.11.2 — carte peinte sur un seul fil (9 décembre 2026)

- **Défaut 8, piste** : la carte se peint « en priorité basse » depuis la V3.10, mais seul le fil qui lance le calcul était abaissé ; le
  calcul se partageait ensuite entre deux fils du partage (la moitié des cœurs), restés en **priorité normale** : deux des quatre cœurs du
  PC de Damien étaient pris au jeu et au rendu pendant les 10 à 20 s de la peinture (au titre, puis après la halte, qui change la carte).
  Le jeu peint désormais sur **un seul fil**, celui qui est abaissé (`MapPainter.Paint(…, threads: 1)`, mêmes pixels, testé) ; la carte
  met plus de temps à paraître, sans gêner les images.
- **Relevé** : une ligne de saccade finit par « carte en peinture » quand une image de la carte se calcule. À mesurer au prochain essai :
  si les images lentes restent sans « carte en peinture », la cause est ailleurs (autres calculs de fond : sol, herbe, chemins).

## V3.12 — équipement du chapitre 1 (9 décembre 2026)

- **Défaut 4, cause trouvée** (combats simulés par le moteur, avec l'équipement qu'a vraiment le joueur) : avec l'épée et l'écu du novice,
  Croc-Gris reste invaincu du niveau 2 au niveau 6, même en parant tout ; trois loups tuent le héros à partir du niveau 4. Les tests
  d'équilibre supposaient un héros portant seize pièces ordinaires de son niveau, qu'aucun joueur n'a au chapitre 1.
- **Choix de Damien (9 décembre 2026, vers 17 h 45) : A3**, équiper le héros au chapitre 1, sans toucher aux monstres. Détail dans
  [MONDE.md](MONDE.md#équipement-du-chapitre-1-v312-choix-a3-de-damien-du-9-décembre-2026).

