# Les dessous : objets et ambiance (V3.28.1)

Refonte des donjons (« Go » de Damien du 29 décembre 2026). L'enveloppe (murs, voûtes, sol, lumière cuite, caméra) est la V3.28.0 ; ici, **ce qu'il y a dedans**.
Affichage et son seulement : places, tailles utiles, états et règles du cœur, sauvegardes et formats ne changent pas. Aucun achat, aucune image nouvelle, rien à
préparer, rien à réimporter. **Vu dans Unity le 1er janvier 2027** ; retouches : [DESSOUS_RETOUCHES.md](DESSOUS_RETOUCHES.md). Les images de contrôle viennent d'un rendu à part, avec les formules mêmes des shaders.

## Pourquoi les objets avaient l'air de pâte à modeler

| Cause | Mesure | Remède |
|---|---|---|
| La lumière de remplissage tombe d'aplomb (70°) : elle est portée par le « soleil » depuis la V2.94. L'ambiance (0,16) était réglée avant l'espace Linéaire : convertie, elle ne vaut plus que 0,02 | dessus d'un objet **plus de 20 fois** plus clair que son dessous : d'où le blanc sur le dessus, le noir sur les flancs | `EdS/Objet` : la même lumière, répartie presque également (0,42 en haut, 0,16 en bas) |
| Images livrées en 1 024 px, au quart sur le PC de Damien : 256 px pour un bassin de 16 m | un point de l'image : jusqu'à 6 cm | grain de pierre ou de bois à deux échelles, calculé de près (images des façades, V3.26.3) |
| Quatre images presque unies (éboulis et paroi de grotte, paroi de mine, grille de crypte) | écart de 1 à 4 sur 255 | grandes nuances et teinte par modèle (`PropMatter`) |
| Ni arête usée, ni creux, ni pied sale | | courbure lue à l'écran, crasse du thème sur 75 cm, ombre de contact, humidité, poussière mince par plaques |

## Ce qui est fait

- **Leviers, pièges, mécanismes, sceau, pierre de l'Héroïque** (`DungeonShapes`) : pierre taillée aux arêtes abattues, ferrures, bois, runes gravées. Ils bougent : le
  levier bascule quand on le tire, la roue du mécanisme avance d'un cran, les lames tournent, les **pointes jaillissent à l'instant du coup annoncé par le moteur**
  (jamais à un autre moment). Vapeur du gaz, poussière qui tombe sous une voûte fendue, fil et borne des fléchettes, laisse de mer.
  Un piège **pas remarqué** : un détail au sol de la taille d'avant, sans lueur. **Remarqué** : un anneau rouge net, son bord est la portée exacte.
- **Énigmes et trésors** (dehors aussi) : dalle gravée dans son cadre, qui s'enfonce et s'allume ; coffre, reliquaire, urne, sac, bourse, cache.
- **Anneaux au sol** (`RingLooks`, `GroundRing`) : filet clair, liseré sombre, sol visible au milieu, à la place des disques unis (points sûrs, seuils, cible, allié).
  Les disques jaunes sous le héros et les compagnons étaient ceux des **seuils de porte** : aucun autre disque n'est dessiné sous eux.
- **Eau** (`DungeonWaters`, `EdS/EauDessous`) : l'enveloppe creuse le sol d'environ 50 cm sous les bassins, les canaux et la rivière ; l'eau **remplit ce creux jusqu'à la
  rive**, 9 cm sous le sol, si bien que la rive cache toujours le bord de la surface. La margelle du kit n'est plus posée là (elle flottait au-dessus du creux) : aux
  égouts, c'est la bordure de pierre de l'enveloppe ; ailleurs, des pierres de rive dans l'emprise de l'eau, plus grosses aux coins. Sombre, transparente au bord,
  verdâtre aux égouts, turquoise sombre aux grottes noyées ; reflets des lampes, rides, ronds des gouttes, crasse qui flotte. Sans l'enveloppe, l'eau suit comme prévu le
  contour intérieur de la margelle, relevé sur les modèles.
- **Lumières** : une flamme, un halo, des braises et une fumée fine à chaque lampe de `DungeonLamps` ; le support d'une lampe de mur est celui de l'enveloppe. Toutes les
  lampes vues du héros éclairent les objets par le shader ; les 3 plus proches (5 sur un PC complet, 1 au téléphone) sont de vraies lumières, pour les personnages : leur
  part au shader baisse d'autant, jamais deux fois la même lumière. Elles excluent la couche des murs (30, `DungeonSkin.Layer`), où la leur est cuite ;
  seule la lueur d'un passage de marée, qui va et vient avec l'eau, reste la lumière du décor et éclaire aussi les murs.
- **Lumière sans source** (`DungeonGlow.Ambience`, `StyleWorld.SetCaveFill`) : les personnages et les objets n'ont pas la lumière cuite des murs ; avec le même remplissage froid
  partout, ils étaient blêmes dans le noir et gris près d'une torche. Il baisse de moitié loin des lampes et prend leur couleur auprès d'elles, en fondu, à la place du
  héros (pas à celle de chaque personnage). Avec l'ancienne boîte, rien ne change.
- **Lanterne du héros** : moins orange (1 ; 0,88 ; 0,72). Pas d'ombre : une lumière ponctuelle avec ombre redessine la scène six fois.
- **Ambiance** : brume basse, poussière près des sources et dans le jour des portes, gouttes, scintillement des cristaux, rais de jour, bruits espacés de 4 à 12 s
  (gouttes, bois, rats, cailloux, chaînes, cristaux, courant d'air) et feu des torches. Par-dessus les nappes de chaque milieu (V2.54), inchangées.
- **Détails de vie** (`DungeonDetails`) : 26 sortes, 21 à 85 par dessous sur PC modeste, **contre le mur que l'enveloppe dessine et sur le sol qu'on voit** (`DungeonFoot` lance des rayons
  sur ses triangles) : ils reculent avec la roche, jusqu'à 1,3 m ; rien dans une galerie bouchée ni sur un sol trop bosselé. Au-dessus de la cheville (12 cm), aucun ne sort de la bande de 0,5 m où le
  centre d'un personnage ne peut pas aller ; jamais à moins de 2,8 m d'une porte ni de 1,7 m d'un piège, d'un trésor ou d'un personnage (vérifié point par point,
  dans les quatorze dessous).
- **Photos** : « Éclats du Seuil → Essais → Dessous → Photos », ou `EdS.Game.DungeonTour.Take("apres")`. Mêmes places et mêmes noms que le 29 décembre 2026 ; quand le centre d'un lieu
  est dans une paroi, deux photos de plus à la place praticable la plus proche (`…_place.jpg`).

## Ce que ça coûte

| | Avant | Maintenant |
|---|---|---|
| Flammes, halos, braises, fumée, poussière, gouttes, brume, rais | rien | **1 dessin** pour tout (56 à 166 éléments sur PC modeste, 900 au plus), aucun calcul du processeur |
| Détails et pierres de rive | rien | **4 à 12 dessins** (un par carré de 24 m), 15 000 à 68 000 triangles, sans ombre portée |
| Pièges, leviers, sceau et pierre (tous remarqués, un dessous) | 8 à 21 dessins | 8 à 15 |
| Objets du kit, eau | un dessin par pièce | pareil, moins les margelles (1 à 6 dessins de moins là où il y a de l'eau) |
| Lumières temps réel | une par lampe de décor (jusqu'à 11), plus la lanterne | 3 plus la lanterne (PC modeste) |

Soit **au plus 13 dessins de plus** par dessous, comptés sur les maillages (pas mesurés dans Unity), pour 40 permis. `EdS/Objet` : 42 lectures d'image au plus de près, comme
`EdS/Facade` ; au-delà de 14 m (20 sur un PC complet), le grain n'est plus lu. Aucune allocation par image une fois le lieu posé ; détails et bruits se calculent sur un autre fil à l'arrivée.

## Régler en direct

`EdS.Game.DungeonTuning.Set("fond", 0.8)` : `"fond"` (lumière sans source sur les objets), `"dessous"` et `"dessus"` (sa part en bas et en haut), `"lueurs"` ; `Reset()` rend
les réglages du jeu. Rien n'est sauvegardé.

## Refaire les images de contrôle

Commandes en tête de `scripts/atelier/dessous_objets/apercu.py` : planches des objets, modèles du kit avant et après, et « ensemble » : enveloppe, objets, eau, flammes et un
personnage gris moyen, avec la caméra et la courbe d'image de l'aperçu de l'enveloppe. `bassins.py` relève le contour d'un nouveau bassin.

## Limites

- Les trois shaders ont été compilés avec DXC et les fichiers d'URP 6000.3 (Direct3D et Vulkan), **pas avec FXC**, celui de Unity pour Direct3D 11.
- Les lampes d'une autre pièce ne comptent que si le héros peut les voir : derrière lui, un objet peut s'éteindre en 0,6 s quand il passe un angle.
- La lumière sans source suit le héros : un ennemi au loin, près d'une torche, a celle du héros (plus sa vraie lumière si c'est une des 3 plus proches).
- Le sol de l'enveloppe bouge de −4,5 à +0,6 cm : un piège ou une dalle, posés à zéro, restent entiers mais peuvent laisser un jour de 2 à 4 cm sous un bord.
- Le passage noyé d'une porte d'eau n'est pas creusé par l'enveloppe : son eau reste une flaque aux bords ronds, devant la porte.
- Les modèles des portes (échelles, ascenseur, passages, passerelles) ne sont pas dans les images de contrôle.
- Le coffre, l'urne et les énigmes gardent dehors la matière ordinaire des étals : `EdS/Objet` n'est réglé que pour la pénombre.
- La chapelle (un intérieur) n'est pas touchée, sauf l'anneau de ses portes.
