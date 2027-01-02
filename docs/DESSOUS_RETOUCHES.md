# Les dessous : retouches (V3.28.2)

Les donjons ont été vus dans Unity pour la première fois le 1er janvier 2027 (81 photos). Ils gardent leur caractère ; seul ce qui suit change. Affichage et outils
d'essai seulement : aires, obstacles, règles, données et sauvegardes ne bougent pas. Aucun achat, rien à préparer ni à réimporter.

**Les retouches n'ont pas été vues dans Unity.** L'aperçu hors de Unity a d'abord été comparé aux photos : même champ (50°, il était à 60), lanterne restée à la porte comme
pendant la tournée. Écart moyen de 3 à 11 points sur 255 là où le décor est le même ; il manque à l'aperçu les créatures, les pièges, les portes et l'ancien rideau.

| Défaut vu | Cause | Remède |
|---|---|---|
| Crypte dessinée au feutre | joints presque noirs, une dalle sur trois fendue du même trait, taille en hachures de 7,6 cm, tons tirés pierre par pierre, et la même image relue en géant par-dessus | mortier clair qui affleure ou se vide par endroits, une fente fine sur une dalle sur sept au plus, taille de 2 cm à peine visible, grain, lits et trous de coquilles ; lecture large floue ; tranche des arcs éclairée comme une arête usée |
| Calcaire (cascade, mine aux cristaux) : les mêmes petits traits noirs | fissures partout, profondes et très sombres | fissures rares, fines, du ton de la roche ; les draperies et les petits trous restent. Les grottes noyées ont une autre roche, sans fissures |
| Mine : verre brisé, taches orange, bois rouge | cellules aux arêtes nettes soulignées de noir ; seuil dur du minerai ; cernes du bois de 13 cm | pans qui se fondent, ressauts et fentes irrégulières ; filets de cuivre qui accrochent la lampe ; bois gris-brun au fil de 3 mm à 2 cm, nœuds, fentes de séchage, arêtes abattues et plus claires (`DungeonForm.Hewn`) |
| Galeries toutes violettes | lumière violette renvoyée telle quelle par toute la salle, roche teintée | basalte gris, lumière renvoyée grise à 60 % (`DungeonStyle.Plain`), violet des lampes plus pâle sur la roche ; les veines s'élargissent avec la distance et pâlissent d'autant |
| Égouts trop sombres | fond à 0,034 | fond à 0,088 : un tiers de clarté en plus sur les deux photos, lanternes inchangées |
| Gros rocher blanc, bloc bleu pâle | les **récoltes** (filons d'argent et de cuivre, amas du Seuil, cristaux de roche, champignons, cresson, lamelles), modèles du lot C posés par `WorldMarkers` avec leur matière du dehors | `EdS/Objet` à la pose, un réglage par modèle (`PropMatter`) ; un filon a des filets de métal (`_Filon`), un amas des cristaux qui luisent |
| Halo sans lanterne | lampe au cœur du poteau ; dans les cryptes et les égouts, lampes murées dans les parois sans retrait | lanterne pendue à une potence, du côté ouvert, ou devant la paroi, au-dessus des têtes ; halo plus petit, en pointe douce, passé devant le poteau |
| Écran blanc à l'entrée de la cascade | le jour éclairait le modèle du rideau à 40 cm ; trois rais l'un sur l'autre | un voile d'eau dans « EdS/Lueurs », borné, qui s'efface entre 3,4 m et 0,8 m de la caméra et derrière elle ; les rais s'effacent aussi. Le rideau gelé reste |
| Personnages gris et plats | les trois vraies lampes les atteignent bien, mais faiblement à plus de 6 m ; le remplissage, bleu, tombait d'aplomb | il vient du côté des lampes vues (`DungeonGlow.Side`) et prend la teinte du lieu : une face éclairée, une ombre, un liseré à contre-jour ; un tiers revient de tous côtés, personne n'est noir. Aucune lumière de plus |

## Ce que ça coûte

- **Dessins** : autant qu'avant (le voile remplace le modèle du rideau ; les lanternes sont dans l'enveloppe).
- **Triangles** : 13 000 à 15 500 de plus dans les deux mines aux étais (100 700 au plus, borne 120 000), moins de 700 ailleurs.
- **Shaders** : 2 à 3 % d'instructions de plus pour l'enveloppe et les objets, aucune lecture d'image de plus. Image du bois : 1 024 points au lieu de 512 (4 Mo de plus).
- **Processeur** : une somme sur les lampes quatre fois par seconde ; rien d'alloué par image.

## Les outils

`DungeonTour` mesure la vitesse de chaque lieu ; `CountryTour` photographie la campagne. Menus et précautions : [UNITY.md](UNITY.md#les-objets-et-lambiance-des-dessous-v3281). La vue du
jeu est tenue pendant la mesure (`CameraRig.Steady`) : inclinaison et distance de départ, souris ignorée, réglages du joueur rendus ensuite.

## À regarder dans Unity

1. Les shaders compilent : vérifiés avec DXC (Direct3D et Vulkan) et les fichiers d'URP, **pas avec FXC**.
2. L'ombre des personnages tourne avec la lampe la plus proche : elle doit glisser, pas sauter.
3. L'entrée de la grotte de la cascade, et le voile vu du fond de la salle ; puis gelé.
4. Un filon d'argent et un de cuivre à 3 m ; la lanterne d'un étai de face et de dos.
5. Les veines des galeries au loin, en marchant.

## Limites

- La direction du remplissage est celle de l'endroit du héros : un ennemi loin de lui, près d'une autre lampe, a la même.
- La vitesse mesurée dans l'éditeur est plus basse que celle du jeu construit : elle sert à comparer.
