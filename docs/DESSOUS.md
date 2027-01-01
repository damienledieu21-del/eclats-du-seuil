# Les dessous : l'enveloppe (V3.28.0)

« Go » de Damien du 29 décembre 2026 : refaire les donjons au niveau de la place du Bourg. Ce lot fait **l'enveloppe** (murs, voûtes, sols, lumière,
caméra). Les objets, les leviers, les pièges, les flammes et la brume sont le lot V3.28.1. Affichage seulement : aires, obstacles, portes, règles, données,
formats et sauvegarde ne changent pas.

**Vu dans Unity le 1er janvier 2027** (81 photos) ; retouches : [DESSOUS_RETOUCHES.md](DESSOUS_RETOUCHES.md). Les images jointes viennent d'un aperçu hors de Unity, avec les formules du shader.

## Ce qui n'allait pas

Photos du 29 décembre 2026, quatorze dessous : une seule boîte de 40 à 60 m, le même mur de pierres sèches, un sol plat comme un parquet, pas de plafond,
une caméra dehors qui regarde à travers des murs translucides, une lumière plate, des parois de kit posées comme des rochers blanchâtres.

## Les règles

1. **Le plan commande** (`DungeonPlan`) : l'aire, les obstacles et les portes sont lus, jamais changés. Rien de l'enveloppe n'est dans l'aire praticable entre
   8 cm et 2 m du sol ; les parois et les piliers du plan gardent leur emprise.
2. **Les murs reculent vers l'extérieur** : 0,2 à 2,4 m, et jusqu'à 5 m pour une alcôve ou une galerie bouchée. Ce qui dépasse de l'aire est barré par quelque
   chose qu'on comprend : éboulis, bassin noir, banc de pierre, grille, planches clouées, gradins de basalte.
3. **Un plafond partout**, de 2,7 m au fond d'une alcôve à 8,9 m au milieu d'une grande salle.
4. **Le sol** bouge de 4,5 cm au plus : les pieds restent posés. Les chemins usés suivent le plus court passage entre les portes et les lieux. Le lit des eaux
   basses est creusé d'environ 50 cm.
5. **La lumière est cuite** : chaque lampe de `DungeonLamps` éclaire selon la loi d'URP, avec ombre sur le plan, un rebond approché et une ombre de contact.
   Le sens de la lumière est gardé, pour que le relief et l'eau y répondent.
6. **La même zone donne toujours la même enveloppe**, au bit près sur une même machine.

## Les six thèmes

| Thème | Zones | Ce qu'on reconnaît |
|---|---|---|
| Mine | mine_galeries, mine_filons | roche cassée en écailles et taillée au pic, cadres de bois tous les 5 m, lattis entre les poteaux, galeries condamnées, veines de cuivre, terre noire de charbon |
| Grotte | mine_cristaux, grotte_cascade | calcaire humide en draperies, stalactites, colonnes, bassins noirs, bouquets de cristaux |
| Crypte | crypte_abbaye, crypte_tombeau, crypte_reliquaire, crypte_chapelle | pierre de taille, berceaux sur arcs doubleaux et pilastres, arcades sur les piliers, niches à tombes et à ossements, dallage usé |
| Égouts | egouts_collecteur, egouts_citerne | brique, berceaux bas, ligne de crasse à 95 cm, tuyaux et coulures, galeries grillées, margelle au bord de l'eau |
| Galeries du Seuil | galeries_seuil, galeries_eclats | tout en prismes de basalte : sol, murs en gradins, voûte pendante ; le violet luit dans les joints, plus fort près du gouffre |
| Grottes noyées | grottes_noyees_bassins, grottes_noyees_epaves | calcaire rongé, encoche et ligne de marée, algues qui luisent, sable ridé, lanternes des pilleurs |

Trois façons de bâtir : `DungeonRock` (une surface tirée d'un champ de distances), `DungeonMasonry` (salles, berceaux, travées), `DungeonPrisms` (un pavage dont
les arêtes tombent sur les bords de l'aire).

## Les lumières partagées

`DungeonLamps.For(plan)` donne la liste, toujours dans le même ordre : identifiant, genre (torche, lanterne, bougie, brasero, cristal, jour, lueur), place, couleur,
portée, force. `Mounted` : lampe ajoutée au mur ; l'enveloppe dessine son support, la flamme est au lot des objets. `Tide` : à marée haute seulement ; la lumière cuite, elle,
ne suit pas la marée. Une lumière temps réel posée près d'une lampe doit exclure la couche 30 (`DungeonSkin.Layer`), sinon elle compte deux fois sur les murs.

## Ce que ça coûte

Compté par `eds apercu-dessous`. Un morceau est un dessin ; il est redessiné une fois de plus quand l'occlusion d'écran est active. Rien n'est alloué par image.

| Zone | Morceaux | dont piliers | Sommets | Triangles |
|---|---|---|---|---|
| mine_galeries | 28 | 0 | 78 250 | 99 320 |
| mine_filons | 30 | 0 | 76 184 | 100 657 |
| mine_cristaux | 30 | 0 | 63 572 | 106 134 |
| grotte_cascade | 18 | 0 | 40 480 | 66 374 |
| crypte_abbaye | 27 | 4 | 43 889 | 50 392 |
| crypte_tombeau | 18 | 2 | 37 923 | 42 272 |
| crypte_reliquaire | 6 | 0 | 13 311 | 13 102 |
| crypte_chapelle | 22 | 4 | 48 208 | 51 494 |
| egouts_collecteur | 34 | 4 | 55 996 | 66 288 |
| egouts_citerne | 26 | 4 | 40 714 | 47 242 |
| galeries_seuil | 32 | 2 | 77 010 | 52 152 |
| galeries_eclats | 27 | 2 | 64 913 | 43 898 |
| grottes_noyees_bassins | 32 | 2 | 62 023 | 105 076 |
| grottes_noyees_epaves | 32 | 2 | 60 640 | 102 626 |

Bornes tenues par les tests : 60 morceaux, 120 000 triangles. Calcul sur la machine de travail (2 cœurs) : 0,03 à 0,9 s par enveloppe, 0,1 à 1,6 s par image, sur un
fil de calcul. **Le temps sur le PC de Damien n'est pas mesuré.** Mémoire des images : 5,3 Mo pour 1 024 points, 1,3 Mo pour 512 ; cinq au plus.

## À regarder dans Unity, dans cet ordre

1. **Le shader compile** et les dessous n'ont ni rose ni noir (console : « Dessous : shader … absent »).
2. **Les murs ne sont pas éclairés deux fois** près d'une lanterne ou d'une bougie : la couche 30 et `cullingMask` font leur travail.
3. **La caméra** : aucune sortie de la salle, pas de saccade sous les cadres de la mine, dans les passages des cryptes et dos à un mur.
4. **La clarté**, image par image, contre l'aperçu : `DessousTuning.Set("lumiere", …)`, `Set("ambiance", …)`.
5. **Les objets du kit contre l'enveloppe** : ascenseur, échelles, escaliers, passages noyés, faille ; un objet peut mordre dans la roche ou en être écarté.
6. **Le temps d'entrée** dans un dessous, et la fluidité (F9) dans les grottes noyées et la mine aux cristaux, les plus lourdes.
7. **Le « Noir complet »** d'une course héroïque, et l'entrée de nuit.

Pour des photos de contrôle : le milieu de quatre lieux est **dans une paroi** (salle des pilleurs, galerie des filons, chambre des éboulis, galerie du
collecteur) : la photo y montrerait le vide derrière les murs. `DungeonShell.Lookout(lieu)` rend la place praticable la plus proche ; l'aperçu s'en sert.

## Limites connues

- Les salles restent des rectangles : l'enveloppe les habille, elle ne change pas où l'on marche.
- Aux raccords de deux voûtes, un rayon sur 250 au plus touche le dos d'une face : un point ou deux à l'écran, jamais le vide.
- Les objets et les personnages ne reçoivent pas la lumière cuite : seulement l'ambiance, la lanterne et les lumières fixes d'avant.
- Les voûtes du plan (arcades de 16 à 22 m aux égouts) portent plus loin qu'une vraie maçonnerie.
