# Essai joué du 10 décembre 2026, matin (V3.14, nouvelle partie)

Jeu construit sur le PC de Damien (main `869cbea`, V3.14), joué par Claude de 10 h 37 à 11 h 20, **en nouvelle partie**. Les
sauvegardes avaient été copiées avant ; elles ont été remises à l'identique après (vérifié octet par octet). Une seconde construction
(branche `v3.14.1-clics-fiche`, journal des clics) a servi à trouver la cause du défaut 1.

## Vérifié dans le jeu construit

| Point | Résultat |
|---|---|
| Premier loup (V3.14) | **ne vient plus** : de la place du village au repère de la porte du moulin, à Odile, au filon et à la forge, aucun loup engagé, vie pleine (220) |
| Coffre d'Odile (V3.12) | donné après son récit ; gambison, coiffe, braies, bottes, cape portés (« Équipé : effet à la prochaine halte ») ; ceinture et épaulières : « Niveau insuffisant » (niveau 2) |
| Ligne du sac (V3.13) | écrite dans la fiche et dans `Player.log` pour chaque clic reçu (`None`, `LevelTooLow`) ; plus aucun refus « en plein combat » |
| Voyage rapide (V3.11.1) | du moulin à la place du village : accepté (pas de plein combat), changement de 0,2 s ; les pièces portées comptent après (vie 280) |
| Filon du moulin | trois minerais de fer, un toutes les 20 s, sans loup |
| Forge dans la forge couverte (V3.13) | ferrure forgée à l'enclume de Maëlle, auvent effacé, personnage visible |
| Pièces de Maëlle | données à la pose de la ferrure : hachette, targe, brassards, gants (toutes niveau 2) |
| Porte du moulin | ouverte au retour dans la partie (la reprise compte comme halte) ; étape suivante : « Passe la porte du moulin et suis les traces vers le nord » |
| Toit du moulin (V3.13) | intérieur du moulin sans toit, personnage visible (« Salle du moulin », « Étage des meules ») |
| Lancement | aventure ouverte à 35,4 s puis 34,8 s (juste après une construction) |

## Défauts relevés

| # | Gravité | Défaut | Statut |
|---|---|---|---|
| 1 | M | **Les clics à droite de l'écran n'arrivent pas au jeu** : dans la fiche, les cases 5 à 8 du sac, les onglets Journal et Carte ; à l'écran titre, « Nouvelle partie » et « Quitter » (un clic surligne, Entrée valide). Le survol marche (la fiche de l'objet s'affiche) ; le journal des clics (V3.14.1) n'a **rien** reçu pour ces clics (ni appui ni relâchement), alors que les clics à gauche (cases 1 à 4, onglet Compétences) sont tous reçus. Le jeu lit la place de la souris pour tout l'écran, mais les boutons de la souris vont à la fenêtre qui est dessous : **une autre fenêtre, invisible pour l'outil de l'essai, couvre le tiers droit de l'écran** (probablement l'application Claude). C'était aussi le défaut 3 de l'essai du 9 décembre (clics « porter » sans effet). | **Pas un défaut du jeu** ; à vérifier par Damien sur son écran |
| 2 | M | La halte après la ferrure n'a pas été préparée d'avance (aucune ligne « Porte approchée : halte suivante » après la pose) : la préparation de la V3.13 attendait « aucune porte proche », or la porte de la forge et celle de l'intérieur du moulin sont à 14 et 16 m de la place du village (portée d'approche : 30 m). Au village, la halte suivante ne se préparait donc jamais. | **Corrigé (V3.14.2)** : seules les portes qui ont quelque chose à préparer comptent (`AdventureSession.DoorPrepares`) ; une pièce ne retient plus la halte suivante ni les fenêtres voisines, et ne jette plus une préparation faite |
| 3 | P | Meute et Croc-Gris non essayés : nouvelle partie au niveau 1, le jeu conseille le niveau 4. | À essayer sur la partie de Damien |

## Ce que fait la V3.14.1

- `ClickWatch.TraceClicks` : quand un écran de l'aventure est ouvert, chaque appui et relâchement du bouton gauche est écrit dans
  `Player.log` avec les trois premiers éléments de l'interface sous la souris (« Clic (relâché) à 1187, 763 : « Fond » dans « Case » … »).
  Un clic de souris qui n'apparaît pas n'est jamais arrivé au jeu (sauf s'il tombe sur l'image même où l'écran s'ouvre ou se ferme ;
  au doigt, la trace suppose la souris simulée par le toucher, réglage par défaut d'Unity). La trace reste dans le jeu livré : une ligne
  par appui ou relâchement, écran ouvert seulement.
- `UiPointer` : un clic pris pour la fin d'un glissé est écrit (avant : ignoré sans trace).

## Au prochain essai

Garder l'application Claude réduite (ou sur un autre écran) pendant l'essai ; halte après la ferrure (« Porte approchée : halte
suivante … ») ; pré des loups, meute et Croc-Gris équipé, sur la partie de Damien.
