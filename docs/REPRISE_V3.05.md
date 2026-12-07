# Reprise : chantier V3.05, monde sans écran de chargement

Accord de Damien du 5 décembre 2026, 2 h 34 (« Fait 1 et 2 », inscrit dans `FEUILLE_DE_ROUTE.md`) : la zone autour du joueur se charge
au fil de sa marche, portes et intérieurs compris, sans fondu figé. Changement d'architecture accepté. Un achat, un paquet payant ou une
décision de gameplay sont posés à Damien.

À lire avant : `CLAUDE.md`, `docs/PERFS.md` (sections 10 à 12 : V3.02 à V3.04, méthode de mesure), ce fichier.

## Point de départ (fin de la V3.04)

- Lancement : plus aucune image du jeu de plus d'une seconde, au premier lancement après une mise à jour comme aux suivants.
- Outils déjà là : `MapWarmup` (carte, Bourg, champs, relief d'une session préparés sur un fil de calcul), `StyleWorld.GroundDeferred` et
  `GroundJob` (grilles du sol sur un fil de calcul), `StyleGrass.Begin` et `GrassJob` (herbe sur un fil de calcul, relue du disque),
  `SpaceView.Step` et `Finish` (décor par morceaux de 60 ms), `WorldMarkers(adventure, stepwise)` (repères par morceaux),
  `StyleShelf` (étagères du catalogue lues d'avance), `FrameProbe` (relevé `saccades.txt`, une ligne `Changement de zone` dans
  `Player.log` à chaque porte ou voyage).
- Changement de zone aujourd'hui (`EdsGame.ChangeSession`) : écran de chargement tenu opaque, une image pour le dessiner, puis
  `ShowAdventureSession()` d'un seul coup (une longue image figée sous l'écran), puis fondu au noir.

## Étapes proposées

1. **Mesurer** une porte (auberge, moulin), un dessous (grotte) et un voyage rapide dans le jeu construit : ligne `Changement de zone` de
   `Player.log` et images de `saccades.txt`.
2. **Changement de zone par morceaux** : `ShowAdventureSessionSteps()` déroulé sur plusieurs images (comme à l'ouverture du jeu), le
   monde arrêté et les commandes bloquées pendant ce temps, un fondu court au lieu de l'écran tenu ; plus aucune image figée.
3. **Zone suivante préparée d'avance** : quand le joueur approche d'une porte (quelques mètres), la carte, le relief, le sol, l'herbe et
   les étagères de la zone derrière se préparent sur un fil de calcul ; la porte passée, il ne reste que la pose.
4. **Portes sans écran** : intérieurs et dessous ouverts par un simple fondu (moins d'une demi-seconde) ; le voyage rapide garde son
   écran peint, sans image figée.
5. **Dehors** : vérifier que le passage d'une fenêtre de l'aire à une autre (surface étendue, `CellStreamView`) ne fige rien ; sinon même
   traitement.

Chaque étape : une branche et une PR, mesures avant et après dans le jeu construit, sauvegardes de Damien copiées avant et remises après
(vérifiées octet par octet), relecture indépendante, Codex, CI, fusion selon la règle 1.

## Avancement (6 décembre 2026)

- Étapes 1 et 2 faites (PR #322) : portes mesurées par l'essai automatique, changement de zone par morceaux, carte préparée sur un fil de calcul.
- Étapes 3 et 4, première forme (PR « V3.05, 2e partie ») : zones revisitées reprises (relief, Bourg, champs), attentes sans attente active,
  écran noir court pour les portes (l'écran peint seulement si la construction dure plus de 0,8 s).
- Reste : la zone suivante construite pendant que le joueur marche vers une porte (deux décors à la fois), et la mesure dans le jeu construit.
- 3e partie (PR #324) : portes mesurées dans le jeu construit (`DoorTrial`, [PERFS §15](PERFS.md)) ; zone suivante préparée en approchant
  d'une porte : carte, relief et sol (`ArrivalPrep`).
- 4e partie (PR #325) : l'herbe aussi ([PERFS §16](PERFS.md)) : 2,4 à 5,0 s pour un coin pas encore visité (7,8 à 9,6 s avant), plus aucune
  attente. Reste ([PERFS §17](PERFS.md)) : les cases du sol (budget de préchauffage) et les repères, faits par morceaux ; deux décors tenus
  à la fois.
- 5e partie (PR #326) : relevé à part de ce qui reste sous l'écran ([PERFS §17](PERFS.md)).
- 6e partie (PR #327) : cases du sol autour du personnage, budget 0,5 s à une porte ; fenêtre voisine préparée en marchant ; marches et
  voyages dans l'essai des portes ([PERFS §18](PERFS.md)) : portes vers les Vallons 2,3 à 2,7 s, marche d'un secteur à l'autre 1,1 s d'une
  image (5 s avant). Reste : le décor refait en marchant par morceaux (deux décors à la fois), puis les portes sans écran.
- 7e partie (PR #328) : deux décors à la fois en marchant ([PERFS §19](PERFS.md)) : décor et cases du sol de la fenêtre voisine construits
  cachés en marchant, repris au passage : moins de 0,05 s au passage d'un secteur (1,1 s avant). Reste : la première image du décor caché
  (0,25 s), les portes vers les Vallons sans écran, le retour de l'Envers vers le village (5 à 6 s).
- 8e partie (PR #329) : portes sans écran ([PERFS §20](PERFS.md)) : décor, repères et cases du sol d'une zone du dehors gardés de côté
  et repris au retour ; dehors et dessous derrière une porte construits cachés pendant l'approche ; écran noir dès l'image de la porte ;
  voyage rapide sous l'écran noir ; décor posé par morceaux, formes, places et murets sur un fil de calcul ; relief aplani aux places qui ne
  changent pas avec l'heure. Portes vers les Vallons 0,2 à 0,4 s (2,3 à 2,7 s avant), Envers vers le village 1,2 s (5,4 à 6,4 s),
  voyage sans image figée. Reste : la première créature d'un genre posée (0,1 à 0,4 s d'une image).
