# La campagne des Vallons : les défauts des photos (V3.29.0)

Affichage seulement : aucun scénario, aucune collision, aucune créature, aucune sauvegarde ne change ; aucun achat, aucun réimport. **Rien n'a été vu dans Unity** : les causes sont prouvées par le code, les données et la projection des photos ; les remèdes sont vérifiés par des images calculées hors de Unity.

## Causes et remèdes

| Vu sur les photos | Cause exacte | Maintenant |
|---|---|---|
| Deux « œufs » gris foncé au-dessus des charrettes du hameau | La fumée d'un lieu pillé (attaque du hameau manquée, V2.5) : des sphères pleines étirées à 3,5 m, qui montent ; l'une sortait d'un toit. Les débris étaient des cubes. | `SoftSmoke` : vraie fumée légère au-dessus de foyers de poutres calcinées, caisses éventrées (`PillageLooks`), hors des maisons et du décor. Même cause, même remède : brume des cicatrices, vapeur des pièges de donjon. |
| Cubes et murs beiges de la carrière et du village | Les modèles d'atelier `bloc1` à `bloc6`, `front_de_taille`, `mur_nord`, `mur_sud` : de vraies boîtes, à texture presque unie. Le « tas d'éclats » : un disque blanc. | `CutStones` : piles, blocs fendus, gradins, front de taille à bancs, murs ruinés à deux parements et blocage, éclats au pied. Même emprise, même hauteur, un dessin par obstacle. Aussi : 6 pierres taillées de la mine, 2 piles et 4 blocs d'ancrage de ponts. |
| Long fil bleu-noir sur les collines | Une ombre fausse : au-delà des ombres portées, URP rend la coordonnée (0, 0, z du monde) ; nos matières ne lisaient pas la fin des ombres (`GetMainLightShadowFade`), donc toute la bande du monde entre z = 0 et z = 1 m passait à l'ombre. | `SoleilOmbre.hlsl` (`EdsSoleil`) dans `Sol`, `Herbe`, `Crue`, `Neige`, `Berge`, `Campagne` et `Feuillage` (ses deux lectures) ; un test refuse toute autre lecture de l'ombre du soleil. Le bord lointain des ombres devient doux. |
| Maison au pignon gris uni, vide noir dessous | La maison du berger avait un pavillon de ville du catalogue : pignon d'enduit uni, soubassement peint en noir. Pas de vrai vide : tout bâtiment des Vallons est sur un replat (0,00 m d'écart de sol sous chacun). | La maison de pierre et de lauzes du refuge du col, enfoncée de 8 cm. |
| Même dalle répétée en créneaux sur les crêtes | `ValleyLooks.CliffModules` : des pans de 16 m identiques, un tous les 12 m, à ± 10 % de hauteur. | `CragLooks` : pans de longueur, hauteur, sens et penchant inégaux, trouées comblées de rochers, épaules, pierrailles au pied. Sur le relief affiché, la roche dépasse de 0,9 m au moins le sol où l'on s'arrête, de chaque côté et d'un bout à l'autre (`CragLooks.Stops`) ; un pan suit les pentes raides et s'étire là où le terrain le couvrirait. Seules des pierres de moins de 30 cm sortent de la bande. |
| Poteau noir et violet dans l'herbe | La faille vers l'Envers de la vallée (340, 560), et celle de la mine (960, 260). Voulue, mais posée nue dans l'herbe. | Dalles noires soulevées à son pied ; dans sa fente, la déchirure lumineuse des failles du Seuil. |
| Grands arbres blancs sans feuilles | Voulus : l'essence corrompue, à moins de 13 m des pierres du Seuil (`TreeSource.Seuil`). | Inchangés. |

**Inventaire des obstacles des Vallons** : aucun ne finit en prisme de secours. 40 avaient un modèle d'atelier, 26 un rocher du catalogue (dont les gradins de la mine et les deux éboulements), le reste un kit.

**Bergerie floue** : le modèle et le réglage. Texture de 1 024 pixels étirée jusqu'à 1,5 fois le long du toit (`CoteauxLooks.SheepfoldStretch`), encore divisée par deux par la limite de textures d'un PC modeste. Non corrigé : il faudrait une texture plus fine, donc un réimport.

## Coût

- Pierres taillées : 39 500 triangles pour toute la vallée (21 obstacles, chacun son dessin, comme avant) ; carrière et village ensemble, 32 700.
- Crêtes : 128 pans au lieu de 176 ; 4 131 rochers. Dans la zone, les pierrailles en un dessin et les grands rochers en un dessin par 16 m de bande : chacun s'efface entre la caméra et le héros. Un dessin par case (deux sur un PC modeste), moins de 25 000 triangles par case. Pas d'ombre sur téléphone ; pas d'ombre des pierrailles sur un PC modeste.
- Hameau pillé : 2 dessins et 3 fumées, au lieu de 9 dessins. Failles : 3 dessins de plus chacune.
- Rien n'est alloué par image ; la mise en place des rochers est tirée une fois, sur un fil de calcul, et refaite seulement si le sol des crêtes change.

## À regarder dans Unity

1. Carrière et village à midi : les blocs, le front de taille, les murs ruinés (teinte de `CutStones.Tint`).
2. Crêtes depuis la bergerie, puis au pied : la teinte des rochers (`CragLooks.Tint`) contre celle des pans.
3. Collines à l'est de la carrière et à l'ouest du village : plus de fil ; ombres douces au loin.
4. Une attaque du hameau manquée et une cicatrice : la fumée et la brume, de jour, de nuit et dans le brouillard.
5. La faille de la vallée, de face et de dos : la lumière doit être entre les deux piliers.
6. La crête vers (324, 1146) et (344, 1141) : de la roche partout où l'on est arrêté ; le héros visible derrière.

## Limites

- Le moulin à foulon garde une maison de ville du catalogue jusqu'à sa reconstruction ; les gradins de la mine et les éboulements restent des rochers du catalogue.
- Dans une case lointaine sans décor, la crête n'est pas dessinée, comme avant.
- Seules les fumées de cette version s'effacent dans le brouillard (`_Brume` du shader « EdS/Particule », neutre ailleurs) ; celles des forges, non.
- Tests : `V3290DefautsTests`, `V3154ValleeForetTests` ; rendus de contrôle : `scripts/atelier/vallee/apercu_vallee.py`.
