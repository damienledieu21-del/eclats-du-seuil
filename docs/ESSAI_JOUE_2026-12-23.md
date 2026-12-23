# Essai joué du 23 décembre 2026 (jeu construit de `main`)

Douze points relevés sur captures, dont une fausse alerte (3), corrigés dans la branche `essai-2312`. Règles de jeu, quêtes et récompenses inchangées.

**Ce qui est prouvé** : les règles d'affichage par les tests ; les scripts Unity compilent contre `tests/EdS.Unity.CompileCheck` ; les shaders de la
neige, de la crue et du ciel d'orage passent un compilateur HLSL avec des bouchons à la place d'URP ; la neige, la crue et l'orage ont été dessinés
hors de Unity avec leurs formules, l'ancien défaut compris ([planche](cartes/essai_2312.jpg)). **Ce qui ne l'est pas** : le rendu dans Unity, que
personne n'a encore vu.

## Défauts et corrections

| # | Défaut | Cause | Correction |
|---|---|---|---|
| 1 | **Neige trouée** sur la place du Bourg : plaques d'herbe en facettes. | La nappe de neige prenait une hauteur du sol tous les 2,4 m, 3 cm au-dessus de lui ; le sol en a une tous les 0,9 m : partout où il est bombé, il passait au travers. Redessiné hors de Unity, le défaut est identique. | `SnowSheet` : la nappe prend les points mêmes du sol, finement là où il le faut, sans fente. Sur les chemins de terre, la neige est tassée, avec un bord fondu et irrégulier. |
| 2 | **Images pixelisées** : enseigne de l'étal, logo et peinture du titre. | La qualité automatique réduit au quart toute image qui a des versions réduites, celles-là comprises. | Peintures du titre : plus de versions réduites. Logo, icônes, image des étals : limite ignorée. Une soixantaine d'images réimportées une fois, sans `AssetPostprocessor`. |
| 3 | **Icônes de compétences** sur l'écran titre après « Quitter l'aventure ». | **Fausse alerte** : les quatre captures de l'écran titre, relues, n'en montrent aucune. | Rien à corriger. Une fragilité trouvée en cherchant est réglée quand même : l'interface se cache avant tout le reste, même si le mode photo, l'arbre ou le livre est en erreur. |
| 4 | **Cylindres orange** près de la boulangerie. | Les pains longs de son panier. Le Bourg est en pente à cet endroit : le sol montait de 0,6 à 0,8 m à côté de l'étal et enterrait le panier. Trois autres étals penchaient aussi. | Chaque étal a son replat, comme les PNJ et les ateliers. Le sol est plat sous les sept étals et leur décor ; aucun autre replat ne bouge. |
| 5 | **Fenêtre de l'échoppe** : texte coupé, prix caché, « de ta main » deux fois. | Une ligne de 30 points pour un texte de deux lignes ; le nom disait déjà la signature. | Le prix a sa colonne, un long nom rapetisse, la fenêtre est plus large, « de ta main » une seule fois. |
| 6 | **Auberge** : « Auberge du Seuil » sur l'enseigne. | Un seul texte différait. | « Auberge de l'Aube » partout. |
| 7 | **Brume invisible** au réveil de l'Écho. | Ce n'est pas l'essai : le monde déclare bien la brume (507 sur 1 000, à 4 h 50, sans rien forcer). Mais sa distance était une part de la vue ; depuis que la vue porte à 900 m, elle finissait à 526 m. | La brume du matin a ses propres distances (environ 200 m à cette heure, 80 m au plus fort), et des nappes basses rasent le sol. |
| 8 | **Crue** comme une route à bandes blanches. | L'écume suivait le courant en filets de 6,5 m, avec une ligne de chaque côté du lit ; l'eau, trop lisse, virait au gris au loin ; l'ombre des arbres y faisait des taches nettes. | Flocons et moutons courts, au gué, aux bords et autour des pierres ; vagues larges, reflets et éclats ; brune au loin ; bord fondu ; herbe, roseaux et fougères noyés cachés jusqu'à la décrue. |
| 9 | **Orage** : bande de brume bleu clair sous un plafond noir. | La brume gardait la couleur du beau temps, le ciel la noircissait de son côté. | La brume prend le gris de l'orage et les nuages partent d'elle : au ras des collines, même couleur. Ciel et sol moins sombres le jour ; la nuit ne change pas. |
| 10 | **Nuit Rouge** : neige rouge tomate. | La teinte s'ajoutait à une lune déjà rouge, et les réglages de l'image creusent l'écart : 3,4 fois plus de rouge que de vert devenait 17 fois à l'écran (pixels de la capture). | Teinte bien plus terne et un peu plus sombre ; plus rien de la lumière rouge dessous. |
| 11 | **Neige mauve** juste avant 22 h. | La lune se lève à 21 h 30 mais gardait l'orangé du couchant jusqu'à 22 h 30, ajouté au bleu de la nuit ; la veille d'une Nuit Rouge, la neige prenait en plus un peu de sa teinte. Pas la fête. | La lune a sa couleur dès son lever ; la veille, la neige reste bleue. |
| 12 | **« Herboristerie de Sauge · ouverte »** la Nuit Rouge. | L'enseigne lisait les horaires, pas la fermeture de cette nuit-là ; le commerce, lui, était bien refusé. | L'enseigne, la fumée et le bandeau suivent `MoonClosed` (test sur toutes les boutiques). |

## À regarder au prochain essai

- La place du Bourg sous la neige, de près et de haut ; les chemins de terre ; au loin, si de l'herbe perce encore.
- Le Bourg autour des étals : les replats ont changé la pente derrière eux.
- La crue par temps clair et sous l'orage ; le retour de l'herbe à la décrue.
- La brume à 5 h au bord du lac ; l'orage à 10 h ; la Nuit Rouge et la nuit qui la précède.

## Limites

- Les teintes de la Nuit Rouge sont réglées d'après les pixels des captures, pas dans Unity.
- La nappe de neige est en 64 tuiles, triées par la caméra, en trois finesses : de 42 000 à 83 000 triangles dans le champ au Bourg sur un PC modeste
  (calculés par `eds apercu-neige`, dans huit directions), contre 80 000 avant, toujours tous dessinés. Tant qu'il neige, Unity dessine aussi son sol
  plus finement. Ni ce coût, ni celui des nappes de brume ne sont mesurés dans Unity.
- Les nappes de brume ne se posent que là où le sol est presque plat : peu ou pas en pente.
- La neige est à 3 cm du sol (5 sur téléphone) jusqu'à 28 m. Au-delà, Unity simplifie le sol : elle s'y lève de 30 cm au plus pour le couvrir, et peut manger le pied des objets lointains.

## Relecture par un agent indépendant (PR #429)

Aucun défaut bloquant ; ce n'est pas une revue Codex. Remarques traitées : neige découpée en tuiles et posée sur plusieurs images ; plus près du sol, et
jamais levée au-dessus de l'eau mince ; brume du matin sans saut quand elle se lève ; nappes de brume seulement sur sol plat ; matière partagée des fumées
gardée ; réouverture d'une boutique jamais annoncée pendant une Nuit Rouge ; calcul de neige en échec refait une seule fois ; test des transitions resserré.
