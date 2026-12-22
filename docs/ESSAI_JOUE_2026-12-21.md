# Essai joué du 21 décembre 2026, soir (`main` à `90f1f35`)

Jeu construit depuis `main` (`90f1f35`), et l'éditeur Unity pour l'incendie, sur le PC de Damien. Défauts relevés sur captures, corrigés dans la
branche `correctifs-essai-2112`.

**Ce qui est prouvé** : les règles (cœur, données, disposition de l'interface) par les tests ; les scripts Unity compilent contre
`tests/EdS.Unity.CompileCheck`. **Ce qui ne l'est pas** : le rendu ; rien de ces corrections n'a encore été vu dans Unity.

## Défauts et corrections

| # | Gravité | Défaut | Correction |
|---|---|---|---|
| 1 | G | **Pierre de l'Héroïque inaccessible** à la chapelle (au milieu des quatre cierges : F disait toujours « attiser ») et à l'abbaye (à 1,1 m du gisant de l'abbesse) ; à la grotte de la cascade, le levier passait avant elle. | La touche d'action va **au plus proche**, un seul choix pour l'indication et l'action (`AdventureSession.NearestAction`). Pierres de la chapelle, de l'abbaye et de la mine (à 0,7 m d'un levier) déplacées ; validateur ; test des sept donjons ([MONDE.md](MONDE.md#touche-daction-la-plus-proche-gagne-essai-du-21-décembre-2026)). |
| 1 bis | G | **F ouvre le dialogue de Gaspard**, compagnon qui suit et reste à deux pas (cloche, coffre ; pendant l'incendie, seau plein, un sanglier en train de charger). | Un compagnon qui suit passe en dernier ; il se tait en plein combat, le seau à la main, pendant une course héroïque dans son donjon (`AdventureSession.Silence`), et l'indication dit pourquoi s'il a une quête. Il garde sa place normale s'il a une quête à finir ou une quête principale à donner. |
| 2 | M | Le cadre de l'indication d'action et celui du lieu sous la petite carte ne suivent pas leur texte, qui déborde des deux côtés. | Le cadre s'élargit, puis le texte passe sur deux lignes (`HudPlates`, `HudLayoutV21.PromptFor`, `PlaceFor`). Tous les textes d'indication et tous les noms de lieux du jeu sont vérifiés, PC et téléphone. |
| 3 | M | Annonces du centre en blanc, illisibles sur la neige, écrites sur les noms et les barres des compagnons. | Un fond sombre à la largeur de chaque annonce ; les noms des compagnons et des lieux s'effacent dessous. |
| 4 | M | Course héroïque : chrono minuscule, collé aux noms des ennemis ; « Noir complet » presque aussi clair qu'avant. | Un panneau à elle, sous la quête suivie ; lumières sans source à 15 %, brume noire à 14 m, la lanterne du héros reste. Aucune règle de jeu ne change. |
| 5 | P | Fenêtre d'un Écho-souvenir : l'aide des touches tombe sur les compétences, l'indication « F : revoir l'Écho » reste derrière ; un Écho regardé ne se voit presque plus. | L'aide est dans la fenêtre, l'indication se cache ; opacité d'un Écho regardé de 0,28 à 0,42 (pas encore regardé : 0,50 à 0,56). |
| 6 | P | Étal d'étoffes du Bourg : panier au haut noir, côté du comptoir noir. | **Cause : notre texture.** La cuisson de `etal_etoffes_vallons_couleur.jpg` a laissé noires des zones utilisées par le modèle (3,4 % de sa surface) ; même défaut sur l'étal de légumes (3,0 %). Zones remplies de la couleur voisine ; modèles et normales inchangés. |
| 7 | P | Une bulle de passant (« … ») derrière la barre de compétences. | Ni nom, ni bulle, ni plaque dans la zone de la barre et de l'indication (`HudLayoutV21.CoversBottom`). |

## À regarder au prochain essai

- La pierre de la chapelle, dans l'angle de l'entrée (−5 ; −2) ; celle de l'abbaye (4,5 ; 8) ; celle de la mine (0,5 ; 7,1).
- Mine et grotte de la cascade : une bête ou un bandit rôde près de la pierre ; tant qu'il est engagé, F répond « un ennemi est trop près ».
- « Noir complet » : le cercle de la lanterne se lit-il assez, le fond est-il assez noir ? Les réglages sont dans `HeroicLooks` (`Dark…`).
- Le panneau de la course sous la quête, l'indication sur deux lignes (indice d'une cloche), les annonces sur la neige.
- Le panier et le comptoir de l'étal d'étoffes.

## Reste ouvert

- D'autres modèles de l'atelier ont le même noir dans leur texture, en plus petit ou à des endroits qui peuvent être voulus (fenêtres, creux) :
  murs des ruines (8 %), grange (5 %), barrière et moulin (3 à 4 %), maisons 8, 9 et 10 (3 %). Pas touchés : à juger à l'écran.
