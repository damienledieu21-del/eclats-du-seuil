# L'eau et les chemins de la campagne (V3.29.1)

Demande de Damien : la campagne doit avoir l'air d'un jeu de 2026. Ce document couvre les rives et les chemins des Vallons, qui ressemblaient à des
tracés de plan. **Affichage seulement** : aucun obstacle, aucune donnée, aucune règle, aucune sauvegarde ne change ; aucun achat, aucun paquet.

**Rien n'a été vu dans Unity.** Ce qui est prouvé : les calculs, par les tests `V3291CampagneEauTests` ; les scripts Unity compilent contre
`tests/EdS.Unity.CompileCheck` ; `Berge.shader` compile avec DXC et les fichiers d'URP (Direct3D et Vulkan) ; les formes ont été regardées sur des images
calculées hors de Unity, avec les formules mêmes de `Sol.hlsl` et `Berge.hlsl`.

## Ce qui change

| Avant | Maintenant |
|---|---|
| L'étang est un octogone, la rivière un canal, cernés d'une bande marron de largeur constante. | La ligne d'eau serpente contre le vrai bord : berge abrupte où l'herbe va jusqu'à l'eau, petites plages de sable ou de galets, coins arrondis. La terre se fond dans le pré sur une largeur qui varie. Roseaux, pierres, touffes et racines au bord. |
| Le grand lac a une rive droite sur des centaines de mètres. | Plages qui entrent dans le pré (jusqu'à 7 m, on y marche), roselières jusqu'à 11 m dans l'eau, hauts-fonds clairs jusqu'à 17 m, bancs de galets et rochers détachés de la rive. |
| Au loin, la rivière est une bande bleue au bord net. | Dans les cases lointaines, un ruban de rive suit la même ligne d'eau, roselières et plages du lac comprises. |
| Les chemins tournent à angle droit, largeur constante, bord net. | Virages arrondis, raccourci usé en dedans des virages serrés, largeur qui varie, évasés aux croisements et devant les portes, bord mordu par l'herbe, cailloux, herbe au milieu des chemins peu passés. Même tracé au loin. |
| Un gué ouvert était un trou de pré entre deux bouts de rivière. | Un lit de galets mouillés à fleur de sol relie les deux bouts. |

## Les deux écarts à connaître

- **Rive : au plus 1,6 m, toujours du côté de l'eau.** Le vrai bord est celui de la collision. Mesuré sur 7 800 points, un par mètre de toutes les rives :
  de 0,21 à 1,61 m, 0,75 m en moyenne. Le héros s'arrête à 0,5 m du vrai bord (son rayon) : il ne marche jamais sur l'eau, et le sol dessiné sous lui
  est celui où il se tient, à 5 cm près. Les bancs du lac sont toujours séparés de la rive par de l'eau.
- **Chemins : au plus 1,5 m** entre l'axe dessiné et la ligne des données (1,34 m au pire, au sentier de la cascade). Cette ligne, que suivent les PNJ et
  la monture, garde toujours au moins 40 cm de terre de chaque côté (58 cm au pire).

## Les ouvrages

`ShoreCalm` garde l'eau au pied de ce qui s'y appuie (rive à 0,65 m au plus du vrai bord) : pont du village, moulin, murets de la haie qui finissent
dans la rivière, pied des pontons, postes de pêche, pont suspendu, pied de la cascade, portes du bord de l'eau. Ni roseau ni rocher sur les pontons, les
barques et la ligne des pêcheurs. La bande du lac qui gèle reste nue : ni voile, ni pierre, ni roseau. La crue passe par-dessus les rives comme avant ; elle
couvre aussi les hauts-fonds. Les pieds des roseaux descendent maintenant dans l'eau : ceux de la rivière étaient posés à la hauteur du pré, jusqu'à 30 cm au-dessus de l'eau.

## Comment c'est fait

- `src/EdS.Runtime/ShoreLooks.cs` : une fonction dit, en chaque point, la hauteur, la couleur et l'opacité de la rive ; les maillages, les plantes, l'herbe et
  les tests la lisent tous. `ShoreCalm` : les ouvrages. `PathLooks.cs` : l'axe et la largeur dessinés d'un chemin, sa part de terre, son ruban lointain.
- Le lit du terrain descend un peu plus tôt (`ShoreLooks.Dig`) : la rive dessinée le couvre. Les sols et l'herbe gardés sur le disque sont donc recalculés
  **une fois** par endroit (`StyleWorld.GroundVersion`) : la première visite de chaque coin est aussi longue qu'une première fois.
- `Berge.shader` prend sa couleur dans le maillage ; la photo de terre n'en donne plus que le grain. La même matière sert au voile des hauts-fonds (juste
  après l'eau, avant la crue) et aux chemins lointains.
- L'hiver, la neige s'arrête au ras de l'eau, dans le lit creusé comme dans les cases lointaines, où l'eau est plus haute (`ShoreLooks.Dry`, `FarDry`) ; la
  saison ne teinte que le gazon de la berge, ni les hauts-fonds, ni les roselières.
- `unity/Assets/EdS/Game/SpaceView.Rives.cs` : tout se calcule sur un fil, en route pendant que le reste du décor se pose. Rien n'est alloué par image.
  Trois calculs séparés : les bords de l'aire entière (gardés, avec les portes dans leur clé), la rive de la fenêtre, et ce qui la garnit
  (`EdgeGarnish` : pierres, racines, plantes de cette fenêtre seule). Les bords et la garniture ne sont **jamais attendus** par le fil du jeu : pas prêts, ils se
  posent plus tard, un morceau par image. La rive de la fenêtre, elle, est attendue quand un décor se pose d'un coup, comme le sol qu'elle couvre. Sur un
  téléphone, seules les pierres du bord de l'eau sont calculées.

## Coût

Par fenêtre de 474 m, sur un PC modeste :

| | Étang et village | Grand lac | Vallée |
|---|---|---|---|
| Rive (un dessin, comme avant) | 26 300 triangles | 41 600 | 29 700 |
| Voile des hauts-fonds (un dessin de plus) | 600 | 3 000 | aucun |
| Pierres et cailloux (un dessin, comme avant) | 18 300 | 14 100 | 20 000 |
| Racines (un dessin de plus) | 5 400 | 4 100 | 5 800 |

Touffes et roseaux se dessinent par cases de 24 m au lieu de 8 : une quarantaine de cases au village tout autour du héros, dont la caméra voit le quart
environ. Cases lointaines : un dessin de plus là où il y a de l'eau, au plus 1 500 triangles. Calculs, sur la machine de l'atelier : 0,1 à 0,7 s pour
la rive d'une fenêtre, 0,1 s pour ce qui la garnit, sur un fil à part. **Le coût réel sur le PC de Damien n'est pas mesuré.**

## Quoi regarder dans Unity

Les places des photos `vil_lac_est`, `vil_pont`, `lac_haut`, `lac_est`, `val_haut`, `min_haut`, et le gué de la vallée (340, 650) :

- la couleur de la terre, du sable et du gazon de la rive contre celle du pré : elles sont réglées sur des images calculées ;
- les hauts-fonds : clairs sans avoir l'air d'un film posé sur l'eau ;
- le pied du moulin, du pont et des pontons ;
- le raccord de la rive au bord de la fenêtre détaillée, à 237 m du centre du secteur.

Image de contrôle : `eds apercu-rives` et `scripts/atelier/rives/apercu.py` ([mode d'emploi](../scripts/atelier/README.md)).

## Limites

- La rivière reste droite : elle ondule dans son lit de 3 m, elle ne fait pas de méandres.
- Sur un PC modeste, le sol a une maille de 0,93 m : les ornières ne s'y peignent pas, et l'herbe du milieu des chemins n'est faite que de touffes.
- La carte du joueur montre toujours le tracé des données.
- Au poste de pêche `gue_du_moulin`, le bouchon tombe à 6 m du pêcheur, alors que la rivière fait 3 m de large. C'était déjà le cas ; rien n'a été changé.

## Question pour Damien : de vrais méandres ?

- **Ce que ça changerait** : la rivière tournerait vraiment, avec des boucles de 10 à 30 m, et on la longerait autrement ; collisions, gués, ponts, berges à pêche et chemins voisins bougeraient avec elle.
- **Ce que ça coûterait** : réécrire la vingtaine de bandes droites de `scenarios/zones/vallons.json` en bandes courtes, puis revérifier gués, crue, moulin, cascade, PNJ, créatures et places de reprise des sauvegardes ; aucun achat.
- **Ma recommandation** : juger d'abord cette version à l'écran, puis essayer les méandres sur la seule vallée (de 100 à 940 en z), où presque rien n'est bâti au bord.
