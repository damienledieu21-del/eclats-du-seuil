# La rase campagne et les feuillages (V3.29.2)

Demande de Damien du 30 décembre 2026 : « les collines sont vides et les arbres ont l'air faux ». **Affichage seulement** : ni monde joué, ni collision, ni créature, ni
sauvegarde, ni journal ne changent ; aucun achat, aucun fichier à importer ni à préparer. **Rien n'a été vu dans Unity.**

![En haut, les photos du jeu ; au milieu, les mêmes places dans le rendu de contrôle ; en bas, les arbres de l'atelier avant et après, puis le bocage](cartes/campagne_collines_3012.jpg)

*Le rendu de contrôle (hors de Unity) lit les shaders, les maillages et les couleurs du jeu ; les maisons y sont des blocs, les herbes hautes et les arbres de la zone manquent.*

## Pourquoi les arbres étaient bleus

| Défaut vu | Cause | Correction |
|---|---|---|
| Feuilles gris-bleu, plates | Les cartes des arbres portent la normale du houppier (vers le dehors) mais montrent leur dos ; `Feuillage.shader` la retournait vers le cœur de l'arbre : pas de soleil, et tout le reflet rasant du ciel par-dessus | Une feuille garde sa normale, ne reflète plus le ciel (`_SPECULAR_SETUP`), et la lumière de l'ombre y perd son bleu (`FeuilleLumiere.hlsl`) |
| Silhouettes bleu-noir au loin | L'imposteur est peint avec ses ombres, puis éclairé de nouveau, à plat | Il reprend un volume, et la couleur de l'arbre qu'il remplace : une correction mesurée par essence et par saison (`AtelierLeaves.ImpostorGain`) |
| Saules presque gris | Feuillage d'été peint très pâle | `AtelierLeaves.LeafTint` (saule, bouleau, fruitiers, aulne ; jeunes feuilles du printemps) |
| Pas de contre-jour | Seules les feuilles en plein soleil laissaient passer la lumière | Celles qu'une ou deux autres cachent aussi, d'un vert jaune |

Preuve par le calcul : le rendu d'avant, refait hors de Unity avec les vrais arbres, retrouve les mêmes turquoises et les mêmes silhouettes que les photos.

## Ce qui peuple la campagne

`Countryside` (EdS.Runtime) calcule tout, sans donnée ni hasard : la même à chaque lancement, à chaque heure et à toute étape de l'histoire. Un parcellaire irrégulier porte
haies, murets et cultures (pré, chaume, foin en meules, jachère, labour, trèfle) ; s'y ajoutent bosquets (creux et crêtes d'abord), arbres isolés, buissons, rives (saules,
aulnes, roseaux), rochers et pierriers des pentes, bruyère et genêts des hauteurs. Seize pays ont leur caractère (`Lands`) : bocage serré à l'ouest, grands champs à l'est,
lande et murets sur les hautes collines, arbres morts dans les terres du Seuil. Les cultures se serrent autour des villages.

**On passe au travers de tout** (arbres, haies, murets, meules, rochers). Rien ne ressemble donc à un mur : murets de 0,95 m au plus, haies de 2,10 m au plus, une trouée de
4 m au moins tous les 30 à 38 m (plus long bout sans passage : 42 m), rochers de 0,70 m au plus. Les feuilles entre la caméra et le héros se replient.

**Écarts gardés** : 2,6 m du bord d'une route (3,6 m pour un arbre), 3,5 m d'un obstacle, 7 m d'un lieu bâti, 2,6 m de l'eau ; 13 m et plus d'une créature, 9 à 10 m d'un PNJ (à
toute heure), d'une récolte, d'une porte, d'un point sûr, d'une découverte, 34 m d'un boss du monde (`AdventureSession.Countryside.cs`, contrôlé contre les fichiers de données).

## Le lointain

Les mêmes choses existent en deux finesses, de la même matière et des mêmes couleurs : carreaux de 128 m de près, blocs de 256 m jusqu'à 690 m (la brume du jour est pleine à
620 m). Elles se relaient **carte par carte** dans le shader ; le relais n'avance pas tant que le carreau proche manque. Les forêts, qui n'existaient que dans les cases
proches, se voient aussi de loin. Le sol prend la teinte des parcelles, des nuances larges de 170 à 620 m, et l'ombre des bosquets ; ses taches, qui se répétaient tous les 67 m,
s'effacent au loin (`CampagneSol.hlsl`).

## Coût, par le calcul (PC modeste, 24 vues)

- **17 à 28 dessins**, ombres comprises (budget : une cinquantaine) ; 45 000 à 205 000 triangles envoyés. En forêt, trois dessins par case disparaissent (les cônes d'avant).
- Un morceau posé par image au plus ; tout le calcul sur un fil à part ; rien d'alloué par image tant qu'on reste dans les mêmes carreaux.
- Mémoire : images de 5,6 Mo (feuillages) et 7,1 Mo (teinte), maillages de 1 à 2 Mo par carreau proche.
- Au chargement, sur un fil à part : 2 à 3 s de calcul avant le premier morceau, puis la teinte du sol, qui vient en fondu (mesuré sur la machine de l'atelier, pas sur l'i5-760). Le calcul part avant les cases du sol (`CountryView.Prepare`), et les morceaux autour de l'arrivée se posent derrière l'écran titre (`CountryView.Settle`), quatre secondes au plus avec le reste (`ArrivalSettle`). Un calcul qui échoue éteint la campagne : les cases faites ensuite reprennent leurs arbres simples.

## Voir et régler

```bash
dotnet run --project src/EdS.Cli -c Release -- apercu-campagne /tmp/scene --lieu min 1016 150 --lieu ouest -360 0
python3 -I scripts/atelier/campagne/apercu.py /tmp/scene /tmp/vues min_nord,ouest jour,jour-hiver,soir
```

`scripts/atelier/campagne/arbres.py` compare les arbres de l'atelier avant et après, et refait la table des imposteurs. Couleurs : `CountryPalette` ; densités : `Countryside.Lands` ;
distances : `CountryProfile`.

## Limites

- Shaders compilés avec DXC (Direct3D et Vulkan, fichiers d'URP 6000.3), pas avec FXC ni dans Unity.
- Pas de campagne sur téléphone ni dans l'Envers ; sans le shader, les cases gardent leurs cônes.
- Les vergers du sud ne se voient pas de loin : leurs arbres ne sont posés que dans la fenêtre de la zone.
- La caméra peut traverser un houppier : il se replie, sans la repousser.
