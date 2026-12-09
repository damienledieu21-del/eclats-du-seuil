# Essai joué du 9 décembre 2026, soir (V3.11 à V3.12)

Jeu construit sur le PC de Damien (main `640ce98` : V3.11, V3.11.1 voyage A2, V3.11.2 carte sur un fil, V3.12 équipement du chapitre 1),
joué par Claude de 20 h 41 à 20 h 53, sur la partie de test de Damien (mission « Les traces sous le moulin », étape `passage`, niveau 1,
après le récit d'Odile : le coffre d'Odile n'est donc pas donné à cette partie ; il est vérifié par le moteur, `V191Chapitre1Tests`). Les
sauvegardes ont été remises à l'identique après l'essai (vérifié octet par octet). Relevés : `Player.log` et `saccades.txt` du PC.

## Vérifié dans le jeu construit

| Point | Résultat |
|---|---|
| Halte (défaut 1 du 9 décembre, 11,2 s figé) | **0,6 s** de construction, 7 images (par morceaux) |
| Reprise après une défaite (défaut 2, 2,3 s d'attente) | **0,7 s**, la partie reprend à la place du village |
| Voyage rapide depuis le filon du moulin (défaut 3, choix A2) | **proposé et fait** (0,5 s), plus de « plein combat » |
| Compteur du journal (V3.11) | « À réunir : Ferrure 0/1 · Minerai de fer 0/3 », puis 3/3 après la récolte |
| Maëlle pose la ferrure (V3.11, V3.12) | réplique complète ; « Reçu » : hachette, targe, brassards, gants |
| Étape de la meute (V3.12) | « niveau 4 conseillé, avec l'équipement d'Odile et de Maëlle » |
| Entrée et sortie de la forge couverte | 0,7 s chacune |
| Défaut 8 (images lentes au village après la halte) | après l'arrivée, quelques images lentes isolées seulement ; les images lentes restantes tombent pendant l'écran de chargement, avec « carte en peinture » (rendu des caméras 100 à 220 ms, carte graphique 3 ms, attente de l'affichage jusqu'à 91 ms) |

## Défauts relevés

| # | Gravité | Défaut | Statut |
|---|---|---|---|
| 1 | M | Le voyage qui suit la pose de la ferrure (la porte du moulin s'ouvre, la carte change) montre l'écran de chargement **12,8 s** (créatures 10,2 s, 377 images) ; les autres changements prennent 0,5 à 0,7 s. | À corriger |
| 2 | M | Dans la **forge couverte de Maëlle**, à côté de l'**Enclume**, l'atelier (K) dit « Pas ici : approche-toi d'un atelier ou du nœud » : la ferrure ne se forge que dehors, devant la forge. | À corriger |
| 3 | M | **Équiper depuis le sac** : des clics sans effet ni message visible (les gants avant le voyage, les brassards après, au niveau 2). Le moteur accepte le même geste depuis la même sauvegarde (« Équipé ») : cause non trouvée ; le message de refus éventuel est caché par la fiche. | À examiner |
| 4 | M | Deux loups au mur du moulin tuent le héros de niveau 2 (hachette et targe portées, gants pas encore comptés), sous l'auvent du moulin. | À surveiller (même constat que le 9 décembre, nuit) |
| 5 | P | Derrière le moulin (côté nord), le **toit de l'auvent** du moulin couvre tout l'écran : la transparence de la V3.11 vaut pour le moulin, pas pour son auvent. | À corriger |
| 6 | P | Lancement après le redémarrage du PC : premières images répétées à 68 s, écran titre fermé à 83,5 s (disque froid ?). | À mesurer de nouveau |

Pas vu : le coffre d'Odile (partie déjà au-delà de son récit), le chapitre 2 (pas atteint dans le temps de l'essai).
