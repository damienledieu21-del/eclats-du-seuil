# Essai joué du 10 décembre 2026, nuit (V3.12 et V3.13, nouvelle partie)

Jeu construit sur le PC de Damien (main `e4cf277` : V3.13 et V3.13 halte préparée, construction finie à 1 h 58), joué par Claude de
1 h 59 à 2 h 25, **en nouvelle partie** (« Nouvelle partie », « Oui, effacer et recommencer »). Les quatre sauvegardes et
`reprise-faite.txt` avaient été copiés avant ; ils ont été remis à l'identique après l'essai (vérifié octet par octet), et une copie reste
dans `sauvegardes-avant-essai-2026-12-10`, à côté du dossier `sauvegardes`. Relevés : `Player.log` du PC, et la partie rejouée par le
moteur (`AdventureSession`, comme le jeu).

L'essai s'est arrêté au bout d'un quart d'heure : le personnage restait « en plein combat » partout autour du moulin (défaut 1), ce qui
refusait le sac, la halte et le voyage rapide. La suite du plan (pièces de Maëlle, forge couverte, toit de l'atelier du moulin, halte après
la ferrure, meute) reste à jouer au prochain essai.

## Vérifié dans le jeu construit

| Point | Résultat |
|---|---|
| Coffre d'Odile (V3.12), nouvelle partie | **donné** après son récit (réponse « Je sais me battre ») : gambison, coiffe, braies, bottes, cape, ceinture, épaulières dans le sac (8/24 avec les potions) |
| Ligne du sac dans la fiche (V3.13) | **écrite** : « Gambison : En plein combat : change ton équipement hors combat. » ; `Player.log` : `Sac : porter item.gambison (place 1) : InCombat` (trois fois) |
| Défaut 3 de l'essai du 9 décembre, soir (clics « porter » sans effet) | **cause trouvée** : les clics étaient refusés « en plein combat » (défaut 1 ci-dessous) ; le refus est maintenant lisible |
| Lancement juste après une construction (pas après un redémarrage) | aventure ouverte à **38,9 s**, écran titre à environ 40 s ; pas comparable aux 68 s du défaut 6 (PC redémarré) |

## Défauts relevés

| # | Gravité | Défaut | Statut |
|---|---|---|---|
| 1 | G | **« Plein combat » sans fin autour du moulin** : après le premier loup, le sac (trois clics), la halte et le voyage sont refusés, même à la forge de Maëlle, sans ennemi visible. Rejoué par le moteur : `loup2`, appelé par la meute quand `loup1` attaque, s'engage sur le personnage mais reste bloqué au nord de la haie, contre la **porte condamnée du moulin** ; un ennemi engagé qui vise le personnage compte à sa laisse (20 m) : Odile, le moulin et le filon restaient « en plein combat ». | **Corrigé (V3.14)** : une bête engagée qui n'avance plus vers sa cible lâche au bout de 8 s, comme pour la laisse |
| 2 | M | **Le loup du moulin attaque dès l'étape 1**, avant Odile : en marchant vers le repère de la porte du moulin, le personnage passe à 6,6 m de `loup1` (aggro 7 m) ; 135 points de vie perdus au niveau 1 (220). | **Corrigé (V3.14, demande de Damien)** : `loup1` recule contre la porte du moulin, en (−3 ; 18,2) |
| 3 | M | Le sac refuse l'équipement à cause d'un loup **calme** à moins de 12 m (règle de la halte). | **Changé (V3.14, choix de Damien)** : l'équipement suit la règle du voyage (A2) : un ennemi calme ne compte qu'à moins de 5 m |
| 4 | P | Après la fermeture de la carte (M), l'outil de l'essai a trouvé la fenêtre du jeu « sans réponse » pendant environ deux minutes (touches refusées), alors que l'horloge du jeu avançait et que `saccades.txt` n'a rien noté (aucune image lente). | À observer au prochain essai (probablement l'outil, pas le jeu) |

## Ce que fait la V3.14

- **Bête bloquée** (`ZonePopulations`) : engagée, sa cible au-delà de sa portée et de 3 m (entre les bords), sans bouger d'un mètre
  pendant 8 s : elle lâche comme pour la laisse (ni mort, ni butin ; une vie calme la remplace chez elle). Un tireur à sa distance, une
  bête qui encercle ou qui se bat ne sont jamais concernés.
- **Équipement** : sac, fiche, retrait et échange suivent la règle du voyage (`WorldSession.InCombatForGear`) ; la halte, les talents
  et le reste gardent les 12 m.
- **Journal du jeu** : un refus « en plein combat » du sac dit qui le tient (`Sac : porter … : InCombat : loup2 (engagé, le vise, à 14 m)`).
- **Premier loup** : `loup1` en (−3 ; 18,2), contre la porte du moulin (au sud de la haie : le loup de l'étape « frapper »), même
  aggro (7 m) : le chemin de la place à la porte du moulin, à Odile et au filon ne l'engage plus.

Tests : `V314EssaiNuitTests` (nouvelle partie jouée par la session du jeu : le chemin de l'essai sans combat ; le second loup appelé par
la meute lâche et le combat finit ; règle de l'équipement).

## Au prochain essai (en nouvelle partie)

Pièces de Maëlle, forge dans la forge couverte, ligne du sac (qui tient le combat, s'il y en a un), toit de l'atelier du moulin, halte
après la ferrure (« Porte approchée : halte suivante … » puis un changement court), meute et Croc-Gris équipé ; fenêtre « sans réponse »
après la carte.
