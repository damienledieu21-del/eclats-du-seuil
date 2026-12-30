# Atelier : nos propres modèles 3D, construits par script Blender

Décision de Damien du 9 novembre 2026 : nous fabriquons nous-mêmes les modèles 3D du jeu. Ils sont à nous (tous droits réservés, comme le dépôt).

- `atelier_lib.py` : bibliothèque commune. Elle contient les matières (moellons, pierre de taille, enduit vieilli, chêne, tuiles avec mousse, pavés, pain…) et les constructeurs (boîtes, poutres, lots de milliers de pièces avec une teinte propre à chacune).
- `kit_abbaye_fiches.json`, `kit_abbaye_tripo.py`, `kit_abbaye.py`, `kit_abbaye_apercu.py` : le kit de l'abbaye en ruine (V3.15.1), douze modèles (onze générés par Tripo d'après des descriptions, l'arcade effondrée taillée dans l'arcade debout) finis dans Blender (voir plus bas).
- `fort/` : le kit de la mine, du fort des bandits, des terres corrompues et des passages (V3.15.6), dix-neuf modèles générés par Tripo et finis dans Blender (voir plus bas).
- `boulangerie_firmin.py` : la boulangerie de Firmin, pour l'obstacle `maison2` des Vallons (14,5 × 11 m, porte au milieu du sud). Elle se compose de la maison à colombages et du fournil avec son cul-de-four.
- `vallee/` : le kit de la vallée, de la cascade et de la forêt (V3.15.4), onze modèles générés par Tripo d'après des descriptions, finis dans Blender (voir plus bas).
- `cascade/` : la cascade de glace sculptée (V3.23.17), un modèle généré par Tripo et fini dans Blender avec les outils de `vallee/finir_vallee.py` (voir plus bas).
- `tripo_sur.py` (V3.24.9) : garde-fous communs des scripts Tripo, tirés de `villageois/tripo_villageois.py` (revue Codex de la PR #406) et employés par `donjons/tripo_creatures.py`, `coteaux/tripo_coteaux.py`, `fort/tripo_fort.py`, `vallee/tripo_vallee.py`, `cascade/tripo_cascade.py`, `kit_abbaye_tripo.py`, `lac/tripo_lac.py`, `heros/tripo_heros.py` et `villageois/` : téléchargement dans un temporaire du même dossier (au moins 1 Ko, égal au `Content-Length`, en-tête « glTF » qui dit la taille du .glb) puis `os.replace` ; un fichier absent, vide ou tronqué compte comme absent ; une tâche réussie dont le fichier manque est retéléchargée par son identifiant, sans nouvelle dépense ; une tâche notée sans résultat est reprise, jamais doublée ; une nouvelle tâche (payante) ne part que sans tâche notée, après un échec, ou avec `REFAIRE=1` (l'ancienne reste dans les notes, `anciennes`) ; les notes (`tache.json`, `taches.json`, `depenses.json`) sont écrites d'un coup ; l'aperçu `.webp` est accessoire (son échec ne fait pas perdre le modèle). `lac` et `heros` traitent maintenant les fiches l'une après l'autre (elles partaient toutes ensemble) ; `kit_abbaye_tripo.py` ne note plus `solde_apres` (le compte est partagé). Les scripts ajoutent le dossier de ce module à `sys.path` (sous `python -I` celui du script n'y est pas). Règles testées hors ligne par `TRIPO_KEY_FILE=/nonexistent python3 -I test_tripo_sur.py` (doublures : aucun réseau, aucune clé, aucune création de tâche ; pas lancé par la CI).
- `lune/lune_fendue.py` (V3.24.7, correctifs) : les trois textures de la lune fendue (lune, fêlure, halo) et leur planche, dessinées par le code (numpy et Pillow seulement, ni Blender ni service).
- `etals/` (V3.24.6e) : les étals d'artisan. `etals_matieres.py` dessine leur image commune et `cases.json` (numpy et Pillow seulement, ni Blender ni service) ; `planche_etals.py` rend leurs planches de contrôle dans Blender d'après les maillages du jeu (`eds etals sortie.json`).
- `villageois/` : le kit des villageois (V3.24), dix habitants générés par Tripo avec un squelette humanoïde aux noms de Mixamo, finis dans Blender (voir plus bas).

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

## Kit du lac (V3.15.2) : modèles de Tripo finis dans Blender

Le dossier `lac/` contient ce qui a servi au kit du lac des Aubes et au feu de camp (`unity/Assets/EdS/Modeles/Resources/Lac/`), pour pouvoir le refaire :

- `modeles.json` : les fiches (nom, taille en mètres, nombre de faces demandé, description envoyée à Tripo, style commun) ;
- `tripo_lac.py <dossier de travail> [nom ...]` : commande les modèles (une tâche par fiche, 20 crédits chacune) et range les `.glb`. La clé est lue dans le fichier nommé par `TRIPO_KEY_FILE` (par défaut `~/.secrets/tripo_api_key`) : elle n'est jamais écrite ni affichée. **Chaque lancement dépense des crédits** : accord de Damien d'abord ;
- `finir_lac.py <dossier de travail> <dossier de sortie> [nom ...]` : finition (un seul maillage, grand côté sur X, échelle de la fiche, pivot au sol au centre, sommets soudés puis allégés à 50 %, textures de 1 024 px, FBX), quatre rendus de contrôle par modèle et `mesures.json` ;
- `mesures.json` : tailles, triangles et hauteur du tablier des modèles livrés (relues par `V3152LacTests`).

```bash
python tripo_lac.py /tmp/lac                       # dépense des crédits
v/bin/python -I finir_lac.py /tmp/lac /tmp/lac/sortie
```
## Kit de la vallée, de la cascade et de la forêt (V3.15.4)

Ces modèles ne sont pas construits par script : Tripo les génère d'après les descriptions de `vallee/modeles.json`, puis Blender les finit (un seul maillage, long côté au sol sur X, avant vers −Y, échelle unique, pivot au sol au centre, allègement au nombre de triangles de la fiche, textures de 1 024 px). Tripo respecte mal les proportions : le modèle reçu n'est jamais étiré, et ses mesures (`vallee/mesures.json`) deviennent les tailles de `ValleyLooks.SizeOf`.

```bash
# 1. Génération (dépense : 20 crédits par modèle). La clé n'est jamais dans le dépôt : fichier nommé par TRIPO_KEY_FILE (défaut ~/.secrets/tripo_api_key).
#    L'identifiant de chaque tâche est écrit dans <bruts>/<code>/tache.json dès sa création ; une tâche réussie n'est refaite qu'avec REFAIRE=1.
python -I vallee/tripo_vallee.py <bruts> tous          # ou des codes : V01 V04…
python -I vallee/tripo_vallee.py <bruts> compte        # crédits comptés par Tripo pour chaque tâche (anciennes comprises), et leur somme
# 2. Finition : <nom>.fbx, <nom>_couleur.jpg, <nom>_normale.png à plat, une planche de contrôle par modèle, et vallee/mesures.json.
v/bin/python -I vallee/finir_vallee.py <bruts> <fini> <rendus> tous
# 3. Copier <fini>/* dans unity/Assets/EdS/Modeles/Resources/Vallee/ et reporter mesures.json dans ValleyLooks.Sizes (test V3154ValleeForetTests).
# 4. Rendus de contrôle (docs/cartes/kit_vallee_*.jpg, PNG à passer en JPEG) : la planche des modèles et chaque lieu de vallee/poses.json.
v/bin/python -I vallee/apercu_vallee.py unity/Assets/EdS/Modeles/Resources/Vallee scenarios/zones/vallons.json <images>
```

`vallee/poses.json` liste, pour chaque lieu rendu, les pièces que posent `ValleyLooks.Layout` et `ValleyLooks.OpenBridges` dans son rectangle, et la nappe de la chute d'eau (`WaterfallLooks.Sheet`) ; il se refait avec `EDS_VALLEE_POSES=<chemin> dotnet test --filter Les_rendus_de_controle` ; le test `Les_rendus_de_controle_posent_ce_que_posent_les_regles` refuse qu'il s'en écarte.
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

## Kit des coteaux, des hautes collines et de l'autel de l'Aube (V3.15.5)

Le dossier `coteaux/` contient ce qui a servi aux douze modèles de `unity/Assets/EdS/Modeles/Resources/Coteaux/`, pour pouvoir les refaire :

- `modeles.json` : les fiches (code, nom, taille en mètres ajustée au modèle reçu, triangles visés, description envoyée à Tripo, style commun ; les bêtes ont leur propre style, le style commun interdisant les animaux) ;
- `tripo_coteaux.py <bruts> <code|tous>…` : commande les modèles (une tâche par fiche, 20 crédits chacune). La clé est lue dans le fichier nommé par `TRIPO_KEY_FILE` (par défaut `~/.secrets/tripo_api_key`) : elle n'est jamais écrite ni affichée. Le dossier de la fiche est créé et l'identifiant de la tâche noté avant l'attente : une commande interrompue est reprise sans seconde dépense. **Chaque lancement dépense des crédits** : accord de Damien d'abord. `tripo_coteaux.py <bruts> compte` relit ce que chaque tâche a coûté (`consumed_credit` ; le compte est partagé, la baisse du solde ne dit rien) ;
- `depenses.json` : les douze tâches du 11 décembre 2026 et leurs crédits (240 en tout, aucune refaite) ;
- `finir_coteaux.py <bruts> <sortie> <rendus> <code|tous>…` : finition (un seul maillage, grand côté sur X, « tourner » de la fiche, échelle sans étirement, puis **alléger, souder, exporter**, dans cet ordre ; pivot au sol au centre, textures de 1 024 px, FBX), une planche de contrôle par modèle et `mesures.json` (tailles et triangles, relus par `CoteauxLooks.SizeOf` et `V3155CoteauxCollinesTests`) ;
- `apercu_coteaux.py <modèles finis> <scenarios/zones/vallons.json> <images> [planche] [lieu…]` : la planche des douze modèles et chaque lieu posé comme dans le jeu, d'après `poses.json` (écrit par le test : `EDS_COTEAUX_POSES=<chemin> dotnet test --filter Les_rendus_de_controle`) ; les images, passées en JPEG, sont `docs/cartes/kit_coteaux_*.jpg`.

```bash
python -I coteaux/tripo_coteaux.py <bruts> tous                       # dépense des crédits
v/bin/python -I coteaux/finir_coteaux.py <bruts> <sortie> <rendus> tous
v/bin/python -I coteaux/apercu_coteaux.py <sortie> ../../scenarios/zones/vallons.json <images>
```
## Kit du héros (V3.15.3) : modèles de Tripo finis dans Blender

Le dossier `heros/` contient ce qui a servi au kit du héros (`unity/Assets/EdS/Modeles/Resources/Heros/` : cape, masse, hache, marteau, épée, rondache, écu, pavois), pour pouvoir le refaire :

- `modeles.json` : les fiches (nom, genre, hauteur finie en mètres, nombre de faces demandé, description envoyée à Tripo, style commun ; pour une arme la part « prise », et « tete » : « bas » pour l'épée ; pour la cape « serrer » et « profil » ; pour la rondache « rond » et « epaisseur ») ;
- `tripo_heros.py <dossier de travail> <nom> [nom ...]` : commande les modèles nommés (une tâche par fiche, 20 crédits chacune ; sans nom, rien n'est commandé) et range les `.glb`. La clé est lue dans le fichier nommé par `TRIPO_KEY_FILE` (par défaut `~/.secrets/tripo_api_key`) : elle n'est jamais écrite ni affichée. Le dossier de travail est créé avant toute commande, l'identifiant de chaque tâche noté dès sa création dans `depenses.json`, puis sa dépense réelle (`consumed_credit` : le compte est partagé, le solde ne dit rien). Une commande qui ferait dépasser le budget du kit (180 crédits : 100, puis 80 pour la reprise) est refusée avant tout appel payant. **Chaque lancement dépense des crédits** : accord de Damien d'abord ;
- `finir_heros.py <dossier de travail> <dossier de sortie> [nom ...]` : finition selon le genre. Arme : manche debout, tête (ou pointe) en haut, côté lourd de la tête vers l'avant, pivot à la prise. Cape : pan pendu à son col, beau côté vers l'arrière, resserré, écarté du dos par le profil de la fiche, pivot au col. Bouclier : face vers l'avant, pivot au centre du dos ; le corps de la rondache ramené à son épaisseur. Puis allégement à 50 %, **ensuite** soudure des sommets (dans l'autre ordre, la texture glisse d'un îlot d'UV sur l'autre), textures de 1 024 px, masque de métal de 512 px (sauf la cape), FBX plein et FBX léger (`_leger`, 40 %), et `mesures.json` ;
- `apercu_heros.py <dossier du kit fini> <dossier des images>` : rendus de contrôle (Cycles, processeur, six minutes environ) : planche, versions légères, mannequins équipés de face et de dos (`docs/cartes/kit_heros_*.jpg`) ;
- `mesures.json` : tailles, bornes et triangles des modèles livrés ; `depenses.json` : les neuf tâches et leurs crédits (relus par `V3153HerosTests`).

```bash
python tripo_heros.py /tmp/heros cape_heros                       # dépense des crédits
v/bin/python -I finir_heros.py /tmp/heros /tmp/heros/sortie
v/bin/python -I apercu_heros.py /tmp/heros/sortie /tmp/heros/rendus
```

Conventions du kit : mètres, l'avant du héros vers −Y dans Blender (+Z dans Unity), export FBX « Forward −Z, Up Y », un seul matériau du nom du modèle.

## Cascade de glace sculptée (V3.23.17)

Décision de Damien du 18 décembre 2026 (0 h 22) : un modèle Tripo de cascade de glace, une ou deux tentatives au plus. Le dossier `cascade/` contient la fiche (`modeles.json`, G01), la génération (`tripo_cascade.py` : texture détaillée, 40 000 faces demandées, au plus `ESSAIS` tâches, 2 par défaut, l'identifiant noté dès la création ; la clé est lue dans le fichier nommé par `TRIPO_KEY_FILE`, par défaut `~/.secrets/tripo_api_key`, jamais écrite ni affichée), la finition (`finir_cascade.py`, qui reprend les outils de `vallee/finir_vallee.py` : un seul maillage, « tourner » de la fiche (le brut reçu avait sa face de glace vers +X), échelle d'après la hauteur, allègement puis soudure, pivot au sol au centre, textures de 1 024 px, FBX), les mesures (`mesures.json`, reprises par `IceFallLooks.ModelSize`) et la dépense (`depenses.json` : 30 crédits, une seule tâche).

```bash
python -I cascade/tripo_cascade.py <bruts> G01          # dépense des crédits : accord de Damien d'abord
python -I cascade/tripo_cascade.py <bruts> compte       # crédits comptés par Tripo pour chaque tâche, et leur somme
v/bin/python -I cascade/finir_cascade.py <bruts> <fini> <rendus> G01
# Copier <fini>/* dans unity/Assets/EdS/Modeles/Resources/Cascade/ ; la planche <rendus>/cascade_glace.png, en JPEG, est docs/cartes/kit_cascade_glace.jpg.
```

## Cadre des Vallons (V3.24.10)

Décision de Damien du 21 décembre 2026 (21 h 16) : un modèle Tripo pour ce meuble, **45 crédits au plus**, reprises comprises. Le dossier `cadre/` contient la fiche (`modeles.json`, K01), la génération (`tripo_cadre.py` : 20 crédits, texture courante, garde-fous de `tripo_sur.py` ; le plafond est dans le script, le journal commun à tous les dossiers de bruts est `depenses.json`, à committer après chaque dépense : une réservation y est inscrite sous verrou avant l'appel payant, complétée par l'identifiant dès la réponse, puis par l'état et les crédits réels ; une réservation restée sans identifiant compte 20 crédits et bloque toute commande jusqu'à vérification du compte Tripo ; une tâche en cours est reprise depuis n'importe quel dossier ; est refusée avant tout appel une tâche qui dépasserait le plafond, une fiche déjà réussie sans `REFAIRE=1`, ou toute commande si le journal est absent, illisible, verrouillé ou non inscriptible), la finition (`finir_cadre.py`, outils de `vallee/finir_vallee.py` : cartes vers −Y, plus grande échelle qui tient dans la boîte de la fiche, allègement puis soudure, pivot au sol, couleur 1 024 px, relief 512 px, FBX, planche de contrôle et rendu contre un mur d'après les fichiers finis), les mesures (`mesures.json`, reprises par `HomeModels.ValleyFrameSize`) et la dépense (`depenses.json` : 20 crédits, une seule tâche).

```bash
python -I cadre/tripo_cadre.py <bruts> K01          # dépense des crédits : accord de Damien d'abord
python -I cadre/tripo_cadre.py <bruts> compte       # crédits comptés par Tripo pour chaque tâche (portés au journal), et leur somme
v/bin/python -I cadre/finir_cadre.py <bruts> <fini> <rendus> K01
# Copier <fini>/* dans unity/Assets/EdS/Modeles/Resources/Maison/ ; <rendus>/cadre_des_vallons_scene.png, en JPEG, est docs/cartes/kit_cadre_des_vallons.jpg.
```

## Kit des villageois (V3.24)

Décision de Damien du 19 décembre 2026 (20 h 33) : le kit Tripo des villageois, **560 crédits au plus**, reprises comprises. Dix habitants des Vallons (fiches V01 à V10 de `villageois/modeles.json`, identifiants `habitantpaysan`… de `VillageLife.ModelOf`) : modèle texturé d'après une description, puis squelette bipède de Tripo aux **noms d'os de Mixamo** (`spec` « mixamo »), dont Unity fait un avatar Humanoid ; le jeu les anime avec ses propres animations humaines (attente, marche, parler, saluer, danser, gestes des métiers). Aucune animation de Tripo n'est livrée : la marche payée pour V01 n'a servi qu'à contrôler le squelette.

- `modeles.json` : les fiches (code, nom, identifiant d'habitant, taille finie, faces demandées, description), la pose, le style et le squelette demandés ;
- `tripo_villageois.py <bruts> generer|verifier|riguer|essayer|chaine <code>…` : commande à Tripo (modèle 20 crédits, contrôle gratuit, squelette 25, marche d'essai 10) ; `solde`, `compte` (crédits relevés par Tripo pour chaque tâche) et `releve` (écrit `depenses.json` d'après les notes, sans réseau). Le plafond de 560 crédits est dans le script (`PLAFOND`) : la somme des tâches notées plus l'étape demandée ne le dépasse jamais, le solde est relu avant chaque commande, l'identifiant de chaque tâche est noté dès sa création ; une étape réussie dont le fichier manque (ou est vide, ou tronqué : moins de 1 Ko, ou un .glb dont l'en-tête « glTF » n'annonce pas la taille du fichier) reprend la sortie de sa tâche par son identifiant, sans nouvelle dépense (une nouvelle tâche demande `REFAIRE=1`) ; un téléchargement passe par un fichier temporaire du même dossier, vérifié (taille au moins 1 Ko, égale au `Content-Length` annoncé, en-tête du .glb) puis remplacé d'un coup (une coupure, même une fermeture propre avant la fin, ne laisse rien à la place du fichier) ; règles testées hors ligne par `python3 -I villageois/test_tripo_villageois.py` (doublures, aucun réseau ; pas lancé par la CI). La clé est lue dans le fichier nommé par `TRIPO_KEY_FILE` (défaut `~/.secrets/tripo_api_key`), jamais écrite ni affichée ;
- `finir_villageois.py <bruts> <fini> <rendus> <code>…|tous` (Blender) : avant (les orteils) vers −Y, taille de la fiche, pieds au sol, centre de l'emprise à l'origine, rotation et échelle appliquées (aucune transformation sur les objets exportés), puis **pose de repos remise en T exact** (bras reçus de 5 à 56° hors de l'horizontale, 55,7° pour le boulanger ; genoux pliés jusqu'à 34°, le fermier ; mesures `bras_avant_reprise` et `genoux_avant_reprise` de `mesures.json` ; Unity fait l'avatar d'après la pose de repos) ; textures de 1 024 px ; export `villageois_<nom>.fbx` « Forward −Z, Up Y », sans animation ni os de bout ; `mesures.json` ; images de contrôle (repos de face, de profil, de trois quarts ; attente, pas, salut, assis posés sur les os de Mixamo ; la marche de Tripo pour V01) ;
- `planche_villageois.py <rendus> <images>` : les planches `docs/cartes/villageois_<nom>.jpg` et `docs/cartes/villageois_kit.jpg` ;
- `mesures.json` : tailles, bornes, triangles, os et pente des bras (avant et après la reprise en T) des modèles livrés ; `depenses.json` : les tâches et leurs crédits (relus par `V324VillageoisTripoTests`).

```bash
python -I villageois/tripo_villageois.py <bruts> solde                 # gratuit
python -I villageois/tripo_villageois.py <bruts> chaine V01            # dépense des crédits : accord de Damien d'abord
python -I villageois/tripo_villageois.py <bruts> releve
v/bin/python -I villageois/finir_villageois.py <bruts> <fini> <rendus> tous
python3 -I villageois/planche_villageois.py <rendus> docs/cartes
# Copier <fini>/* dans unity/Assets/EdS/Modeles/Resources/Villageois/, puis dans Unity : Éclats du Seuil → Préparer l'essai de style.
```

Squelette : la v3.0 de Tripo (« v3.0-20260909 ») n'existe que dans son API v3 (`openapi.tripo3d.ai`), fermée au réseau des sessions de Claude ; l'API v2 refuse ce numéro (HTTP 400, sans dépense). Le kit a donc le squelette bipède par défaut de l'API v2 (« v1.0-20240301 », celui des corps debout des donjons), avec les noms de Mixamo. Le préréglage bipède de la v2.5, qui a échoué pour le golem et le spectre, n'est pas employé.

## Façades des bâtiments (V3.26.3)

Le dossier `facades/` tire de la couleur cuite et du maillage de chaque bâtiment les images lues par le shader `EdS/Facade`. Tout est calculé ici : ni service, ni
téléchargement, ni dépense ; les images sont à nous.

```bash
B=unity/Assets/EdS/Modeles/Batiments ; R=unity/Assets/EdS/Modeles/Resources/Facades
v/bin/python -I facades/maillages.py $B <travail>             # dans Blender : <travail>/<modèle>.npz (lecture seule des .fbx)
python3 facades/masques.py $B <travail> $R <planches>          # numpy, Pillow, scipy : masques, matières, fenetres.json, planches de contrôle
python3 facades/details.py $R planche.jpg                      # l'image de détail (bois, enduit, pierre, tuile)
# Aperçu avant / après hors de Unity : passes de Blender, puis le calcul du shader refait en numpy (à garder égal à Facade.hlsl).
v/bin/python -I facades/apercu_passes.py $B <vues> "pres=auberge_vallons;-0.6,-7.4,1.9;0.4,-4.2,3.1;55"
python3 facades/apercu.py $B $R <vues> pres.jpg pres 0 2       # 0 : jour, 1 : nuit ; 2 : textures au quart
```

Après `masques.py`, reporter le nombre de fenêtres dans `FacadeLooks.Windows` (vérifié par `V3263FacadesTests`). La classification suit les couleurs franches de
l'atelier : regarder les planches (jaune : vitre, brun : bois, bleu foncé : moellon, bleu clair : pierre de taille, crème : enduit, orange : tuile, rose : fer).

## Sol de la place du Bourg (V3.26.5)

`sol/apercu.py` dessine hors de Unity le sol du jeu avec les formules mêmes des shaders (`Sol.hlsl`, `SolTeinte.hlsl`, `NeigeLumiere.hlsl`), lues dans `unity/Assets/EdS/Game`.
Aucune image n'est livrée : celles du sol sont calculées par le jeu (`GroundImages`, `GroundPlan`).

```bash
dotnet run --project src/EdS.Cli -c Release -- apercu-sol <scène>        # plan, images, hauteurs, touffes : ce que le jeu calcule
v/bin/python -I facades/maillages.py $B <scène>/batiments                # facultatif, dans Blender : les vrais bâtiments (sinon des blocs)
python3 -I sol/apercu.py <scène> <sortie> ete_hauteur,pluie_est,hiver_jeu 1138   # moderngl, numpy, Pillow ; <ambiance>_<vue>
SOL="bords=0,usure=0.5" python3 -I sol/apercu.py <scène> <sortie> ete_pres       # essayer un réglage
```

Ambiances : ete, soir, nuit, pluie, hiver, hiversoir, hivernuit, peu (un peu de neige). Vues : ouest, est, sentier, hauteur (les photos de contrôle du jeu), pres, bord,
mur, dessus, loin, jeu. La lumière est recopiée de `LightTable` ; les photos d'herbe et de terre sont des remplaçantes.

### Trous des bâtiments (V3.26.4)

```bash
v/bin/python -I facades/trous.py $B <planches> [<modèle> ...]  # dos des faces en rouge, 24 vues par bâtiment ; trous.json : où ils sont
python3 facades/vitrine_mercerie.py $B                         # les étoffes de la mercerie, dans un vide de sa couleur cuite (sur l'image livrée)
v/bin/python -I facades/boucher_trous.py $B                    # ajoute les faces manquantes ; relançable, vérifie que rien d'autre ne change
```

`ajouts.py` dit combien de faces l'atelier avait livrées (`LIVRES`), quel bois déjà cuit reprennent les faces ajoutées et où sont les cases de la vitrine ;
`maillages.py` et `masques.py` s'en servent : les masques ne dépendent pas des faces ajoutées. Ensuite, relancer `maillages.py` et `masques.py`. Dans `trous.py`, un
objet mince aux deux faces confondues (les ciseaux de l'enseigne) peut rester un peu rouge sans être un trou.

Le dossier `dessous_objets/` (V3.28.1) montre hors de Unity les objets et l'ambiance des dessous, avec les formules mêmes des shaders : voir l'en-tête de `apercu.py`.

## Rives et chemins de la campagne (V3.29.1)

`rives/apercu.py` dessine hors de Unity un coin de campagne que le jeu calcule, avec les formules de `Sol.hlsl` et `Berge.hlsl`. L'eau imite celle du jeu ; pontons, murs et
maisons sont des blocs ; il n'y a pas d'arbres. Une vue se donne comme les photos du jeu : œil (x, z, hauteur), cible (x, z, hauteur), champ facultatif.

```bash
dotnet run --project src/EdS.Cli -c Release -- apercu-rives <scène> 5.5 -54       # une fenêtre de 474 m centrée là ; --loin : ses cases lointaines
python3 rives/apercu.py <scène> <sortie> vil_lac_est:26,-44,2.6,-5,-56,0          # moderngl, numpy, Pillow
```
