# Atelier : nos propres modèles 3D, construits par script Blender

Décision de Damien du 9 novembre 2026 : nous fabriquons nous-mêmes les modèles 3D du jeu. Ils sont à nous (tous droits réservés, comme le dépôt).

- `atelier_lib.py` : bibliothèque commune. Elle contient les matières (moellons, pierre de taille, enduit vieilli, chêne, tuiles avec mousse, pavés, pain…) et les constructeurs (boîtes, poutres, lots de milliers de pièces avec une teinte propre à chacune).
- `kit_abbaye_fiches.json`, `kit_abbaye_tripo.py`, `kit_abbaye.py`, `kit_abbaye_apercu.py` : le kit de l'abbaye en ruine (V3.15.1), douze modèles (onze générés par Tripo d'après des descriptions, l'arcade effondrée taillée dans l'arcade debout) finis dans Blender (voir plus bas).
- `fort/` : le kit de la mine, du fort des bandits, des terres corrompues et des passages (V3.15.6), dix-neuf modèles générés par Tripo et finis dans Blender (voir plus bas).
- `boulangerie_firmin.py` : la boulangerie de Firmin, pour l'obstacle `maison2` des Vallons (14,5 × 11 m, porte au milieu du sud). Elle se compose de la maison à colombages et du fournil avec son cul-de-four.

Chaque bâtiment se construit en deux versions :
1. une version **détaillée** (pierre par pierre, tuile par tuile ; environ 380 000 triangles) pour les images ;
2. une version **de jeu** (moins de 1 000 triangles), sur laquelle le détail est « cuit » en deux textures : couleur (`_couleur.jpg`) et relief (`_normale.png`, espace tangent OpenGL).

## Lancer

Blender en module Python : `python -m venv v && v/bin/pip install bpy==5.2.3`.

```bash
v/bin/python -I boulangerie_firmin.py <sortie> none bake                  # version de jeu : .fbx + textures
v/bin/python -I boulangerie_firmin.py <sortie> aube_face,jour_rue          # images de la version détaillée
v/bin/python -I boulangerie_firmin.py <sortie> jour_rue bake               # images de la version de jeu
```

Variables : `BAKE_C` et `BAKE_N` (taille des textures, 2048 par défaut pour la couleur), `RX`, `RY`, `SAMPLES` (rendu).

Les fichiers produits vont dans `unity/Assets/EdS/Modeles/Batiments/<id de l'obstacle>/` (voir docs/UNITY.md).

Conventions : mètres, façade vers −Y dans Blender (+Z dans Unity), export FBX « Forward −Z, Up Y », un seul matériau, pied dans l'emprise de l'obstacle avec 6 % de marge.

## Kit de l'abbaye en ruine (V3.15.1)

Les modèles de ce kit ne sont pas construits par script : ils sont générés par Tripo d'après les descriptions des fiches, puis finis dans Blender comme les kits de novembre (un seul maillage, long côté sur X, taille de la fiche, pivot au sol au centre, allègement, textures 1 024 px).

```bash
# 1. Génération (dépense : 20 crédits par modèle). La clé n'est jamais dans le dépôt : fichier nommé par TRIPO_KEY_FILE (défaut ~/.secrets/tripo_api_key).
python -I kit_abbaye_tripo.py <bruts> tous            # ou des codes : A01 A05…
python -I kit_abbaye_tripo.py <bruts> compte          # crédits comptés par Tripo pour chaque tâche, et leur somme
# 2. Finition : <nom>.fbx, <nom>_couleur.jpg, <nom>_normale.png à plat, et une planche de contrôle par modèle (face, côté, dessus, oblique).
v/bin/python -I kit_abbaye.py <bruts> <fini> <rendus> tous
# 3. Copier <fini>/* dans unity/Assets/EdS/Modeles/Resources/Abbaye/ ; les tailles de kit_abbaye_fiches.json sont celles d'AbbeyLooks (test V3151AbbayeTests).
# 4. Aperçu d'ensemble de la pose (modules.json : la liste des modules d'AbbeyLooks.Modules pour les obstacles de l'abbaye).
v/bin/python -I kit_abbaye_apercu.py <modules.json> <fini> <images>
```

L'arcade effondrée (A06) n'a pas de description : elle est taillée dans l'arcade debout (A05) par `kit_abbaye.py` (« coupe » de la fiche).

## Kit de la mine, du fort, des terres corrompues et des passages (V3.15.6)

Dix-neuf modèles générés par Tripo d'après les descriptions de `fort/modeles.json` (F01 à F19), puis finis dans Blender. Ordre de la finition, pour chaque modèle : un seul maillage, long côté au sol sur X, « tourner » de la fiche (l'avant vers −Y), mise à l'échelle sans étirement, **allègement, puis soudure, puis export** (pivot au sol au centre, textures de 1 024 px, FBX « Forward −Z, Up Y »). Tripo respecte mal les proportions : les mesures du modèle fini (`fort/mesures.json`) font foi, et `FortMineLooks.SizeOf` les reprend (test `V3156FortMineTests`).

```bash
# 1. Génération (dépense : 20 crédits par modèle). La clé n'est jamais dans le dépôt : fichier nommé par TRIPO_KEY_FILE (défaut ~/.secrets/tripo_api_key).
python -I fort/tripo_fort.py <bruts> tous            # ou des codes : F01 F07… ; l'identifiant de chaque tâche est noté dès sa création
python -I fort/tripo_fort.py <bruts> compte          # crédits comptés par Tripo pour chaque tâche (consumed_credit), et leur somme
# 2. Finition : <nom>.fbx, <nom>_couleur.jpg, <nom>_normale.png à plat, mesures.json, et une planche de contrôle par modèle.
v/bin/python -I fort/finir_fort.py <bruts> <finis> <rendus> tous
# 3. Copier <finis>/* dans unity/Assets/EdS/Modeles/Resources/FortMine/, puis reporter mesures.json dans FortMineLooks.Sizes (et « tablier » dans BridgeDeck).
# 4. Poses des rendus : EDS_FORT_POSES=<chemin> dotnet test --filter Les_rendus_de_controle, puis remplacer fort/poses.json par ce fichier.
# 5. Rendus de contrôle (planche des modèles et neuf lieux), à passer en JPEG dans docs/cartes/kit_fort_*.jpg.
v/bin/python -I fort/apercu_fort.py <FortMine> scenarios/zones/vallons.json data/v0/world/zones/vallons.json <images>
```
