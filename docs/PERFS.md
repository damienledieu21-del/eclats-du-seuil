# Performances — audit V2.53 (27 novembre 2026)

Demande de Damien : le jeu saccade sur son PC (GTX 470 à 1224 Mo, 4 Go de RAM, classé « PC modeste » par `MachineTier.Detect`) depuis l'ajout des galeries, grottes noyées, Envers, Bourg de 119 maisons, égouts et crypte. Audit **par lecture du code** de `unity/Assets/EdS` et `src/EdS.Runtime` : Unity n'a pas été lancé, **aucun chiffre ci-dessous n'est mesuré** ; les poids sont des estimations à confirmer ce soir au Profiler.

## 1. Corrigé dans cette PR

| # | Cause | Poids estimé | Correction | Règle testée |
|---|---|---|---|---|
| 1 | **Le réglage Qualité (#247) ne touche pas le rendu** : il ne règle que les textures (mipmaps), le chargement par cases et les ressources lourdes. Un PC modeste garde le rendu de l'essai réaliste : ombres du soleil sur **90 m en 4 cascades, carte 4096**, ombres **douces**, **MSAA ×4**, **occlusion ambiante de l'écran (SSAO)**. | Le plus gros gain attendu côté carte graphique : chaque objet qui projette une ombre est redessiné dans chaque cascade (jusqu'à 4 fois) ; la SSAO est une passe plein écran ; carte 4096 = 64 Mo de mémoire vidéo sur 1224. | Rendu **`EdS_URP_Modeste`** créé par la préparation (menu *Préparer l'essai de style*) : **50 m, 2 cascades, carte 2048, ombres dures, MSAA ×2, sans SSAO** ; 8 lumières par objet gardées (intérieurs), image et profondeur de la scène gardées (eau, failles). Choisi au lancement quand la classe est « PC modeste » (Automatique sur le PC de Damien, ou réglage **Basse**). Dans l'éditeur, le rendu du projet revient à la sortie du mode Jeu (gestionnaire nommé, idempotent) et, si l'éditeur a été tué en plein jeu, à sa prochaine ouverture (`EdsRenderRestore`) ; le rendu modeste reprend l'échelle de rendu, le HDR et l'étalonnage du rendu du projet. | `PerfRules.Render` (`V253PerfsTests`) |
| 2 | **Feux des intérieurs à ombres douces** sur tout ordinateur (lumière ponctuelle : 6 vues de la pièce à chaque image). | Fort à l'intérieur (maisons, taverne, crypte avec feux). | Sans ombre sur un PC modeste. | `PerfRules.FireShadows` |
| 3 | **Petits objets qui projettent une ombre** (bougies, gobelets, cailloux, petites caisses, lanternes) : tous les modèles posés gardent l'ombre de leur prefab. | Des centaines de petits objets dessinés dans chaque cascade. | Sur PC modeste et téléphone, un objet de moins de **0,6 m** (plus grand côté) ne projette plus d'ombre ; les corps animés gardent la leur ; rien ne change sur le PC complet. Une passe au chargement de la zone (`SpaceView.SmallCasters`), intérieurs et souterrains compris. | `PerfRules.CastsShadow` |
| 4 | **Décors qui cachent le joueur évalués à chaque image** : un `Occluder` par renderer (une maison du Bourg en a des dizaines : estimation de 3 000 à 5 000 dans le Bourg) ; pour chacun, test d'objet Unity détruit, trois segments, puis **une écriture `renderer.enabled` ou `localScale` par décor et par image**, même sans changement. | Côté processeur : quelques milliers d'appels au moteur par image (estimation 0,5 à 2 ms sur un vieux processeur). | Boîte des segments caméra-corps calculée une fois par image ; un décor au repos hors de cette boîte est sauté sans appel à Unity ; écritures seulement quand l'état change. Aucun changement visuel (propriété testée : jamais un décor qui cache le joueur n'est sauté). | `OccluderRules.Reach`, `OccluderRules.Overlap` |
| 5 | Pas de mesure en jeu. | — | **F9** : images par seconde, temps moyen et pire image sur 2 s, saccades (images de plus de 50 ms) depuis le lancement, classe de la machine et rendu utilisé. Tableau fixe, texte refait deux fois par seconde (aucune allocation par image). | `FrameStats` |

**À faire par Damien avant l'essai** : relancer **Éclats du Seuil → Préparer l'essai de style** (crée `Assets/Style/Generated/EdS_URP_Modeste` et le pose au catalogue ; la fenêtre de fin dit « rendu du PC modeste : oui »).

## 1 bis. Corrigé en V2.59 (suite de l'audit, sans changement visuel)

| # | Cause (ancien numéro de la liste 2) | Correction | Règle testée |
|---|---|---|---|
| 1 | **Bourg construit d'un bloc au chargement** (2.2) : 119 maisons instanciées deux fois, palissade, sols, colliders détruits, vitres. | Au chargement, seules les lanternes de porte (avant le décor de nuit) et les boîtes qui arrêtent la caméra sont faites (elles ne dépendent que des pièces). Les modèles sont posés ensuite **par lots à chaque image** (`SpaceView.BourgStep`, appelé par `Cut`), **les plus proches de la caméra d'abord** (ordre pris à la première image), dans le budget de construction de la machine (`StreamingProfile.BudgetMs`, 2 ms, au moins une pièce par image, au plus 32). Une pièce posée après coup reçoit ce que le décor du chargement reçoit à la fin : coupure d'ombre des petits objets, assombrissement de l'Envers. La sonde de reflets de la rivière est reprise une fois le Bourg entier posé (même image qu'avant). | `BourgBuild.Order`, `BourgBuild.Continue` |
| 2 | **Ombre de la version lointaine des maisons** (2.3). | LOD1 sans ombre sur PC modeste et téléphone. Elle n'y apparaît qu'à 45 m (30 m), au bord de la distance d'ombre (50 m, 35 m) : la bande où l'ombre s'efface déjà. **Gardée sur le PC complet** (LOD1 à 70 m, ombres jusqu'à 90 m : la couper se verrait). | `PerfRules.FarHouseShadow` |
| 3 | **Envers : occulteurs retirés en O(n²)** à chaque case quittée (2.4). | Occulteurs (et, pour les lieux, racines qui gardent leur clarté) **retenus par case** à sa construction ; une case quittée les retire en un seul passage (`List.RemoveAll` sur une marque). Liste des cases à défaire réutilisée (avant : une liste neuve par image). Les cases construites après coup passent par `SmallCasters`. | tests de branchement (`V259PerfsSuiteTests`) |
| 4 | **Petites allocations régulières** (2.6). | Tri des lanternes sans allocation (tableaux gardés, sélection des huit plus proches, même ordre que `LampOrder`) ; indication d'action (`string.Format`) refaite seulement quand son texte change ; horloge de l'entraînement refaite à chaque seconde ; texte de l'aide construit seulement quand elle est affichée. | `TownModels.LampOrder` (surcharge sans allocation, comparée à l'ancienne sur 300 tirages) |

À regarder à l'essai : entrée dans le Bourg (plus de saccade au chargement ; les maisons lointaines apparaissent pendant les premières secondes), colonne *GC Alloc* en marchant dans le Bourg de nuit et dans l'Envers.

## 2. Reste à faire, classé par gain attendu

1. ~~**Allègements « téléphone » qui ne s'appliquent pas au PC modeste**~~ (fait en V2.63, section 5 ; barré au V2.98) (ils testent `Application.isMobilePlatform` au lieu de la classe) : densité de l'herbe (×1 au lieu de ÷5, touffes de 16 brins au lieu de 8, distance pleine ; `StyleGrass.Create`), blé (`SpaceView.cs`, pas de 0,32 m), villageois (`catalog.Villagers` au lieu d'un tiers), bétail, halo (bloom), sonde de reflets en 512, erreur de relief du terrain (3 au lieu de 8), eau du sample, particules (`Effects.cs`). **Changement visuel** sur le PC modeste : à décider avec Damien après mesure (proposition : herbe ÷2 et bloom coupé sur PC modeste). Règle à écrire : `PerfRules.Reduced(tier)` existe déjà.
2. ~~**Bourg construit d'un bloc au chargement**~~ (fait en V2.59, section 1 bis) (`SpaceView.BourgDecor`) : 119 maisons, chacune instanciée deux fois (détaillée et lointaine), colliders détruits après coup (`Object.Destroy` par collider), vitres de nuit. Saccade **au chargement** de la zone, pas en jeu. Piste : construction par cases comme `CellStreamView` (budget en ms par image), ou prefabs sans colliders préparés par le menu.
3. ~~**Ombres des maisons lointaines**~~ (fait en V2.59 sur PC modeste et téléphone, section 1 bis) : la version lointaine (LOD1) projette aussi une ombre ; avec 50 m d'ombres c'est moins grave. Piste : `shadowCastingMode = Off` sur le LOD1 au-delà de la distance d'ombre (sans effet visible).
4. ~~**Envers et lieux de l'Envers par cases**~~ (fait en V2.59, section 1 bis) (`SpaceView.Envers.cs:367`, `SpaceView.EnversLieux.cs:55`) : à chaque case quittée, `_occluders.Where(o => o.Transform.IsChildOf(cell)).ToList()` puis `List.Remove` (parcours de toute la liste pour chaque décor) : O(n²) à chaque changement de case, petite saccade en marchant. Piste : une liste de décors par case. Les cases chargées après coup ne passent pas non plus par `SmallCasters`.
5. **Matériaux copiés** (`r.materials` dans `GearLook`, `StyleLook`, `CompanionView`) : une copie par personnage et par matériau, à la création (suivies par `MaterialCopies`). Avec le SRP Batcher d'URP, des matériaux différents du même shader restent groupés : gain faible, à vérifier seulement si le Profiler montre beaucoup de *SetPass calls*.
6. ~~**Petites allocations régulières**~~ (fait en V2.59 pour les lanternes et les textes cités, section 1 bis) : tri des lanternes 4 fois par seconde (deux listes et un `Select(...).ToList()`, `SpaceView.Night.cs`), textes de l'interface refaits à chaque image (`string.Format` des indications, horloge de l'entraînement). Quelques centaines d'octets par image : ramasse-miettes toutes les quelques secondes, à confirmer (colonne GC Alloc).
7. **Pas de regroupement statique** du décor posé (`StaticBatchingUtility`) ni d'instancing GPU pour les maisons et accessoires répétés : à essayer seulement si les *Batches* dépassent quelques milliers.
8. Textures : déjà au quart sur PC modeste (`globalTextureMipmapLimit` = 2) ; rien à faire avant mesure.

## 3. Ce soir avec Damien : quoi regarder et où

Avant : *Préparer l'essai de style* ; réglage Qualité sur **Automatique** ; construire ou jouer dans l'éditeur (l'éditeur coûte plus cher : noter les deux si possible).

**A. F9 en jeu** (relever « i/s », « ms », « pire », « saccades », la classe et le rendu affichés : il doit dire « PC modeste · EdS_URP_Modeste ») à ces six endroits, 20 s immobile puis 20 s en marchant :
1. Pré des Vallons en plein jour ; 2. place du marché du Bourg, de jour puis de nuit (lanternes) ; 3. dans une maison avec un feu ; 4. égouts ; 5. crypte ; 6. Envers (en traversant plusieurs cases). Puis refaire 1 et 2 en Qualité **Haute** (relancer le jeu) pour comparer avec l'ancien rendu.

**B. Profiler** (*Window → Analysis → Profiler*, cocher *Deep Profile* seulement pour une image précise), sur le Bourg de nuit puis l'Envers :
- **CPU Usage**, vue *Hierarchy*, trier par *Self ms* : `PlayerLoop → Update.ScriptRunBehaviourUpdate → EdsGame.Update`, et dedans `ArenaView.SyncSpace` → `SpaceView.Cut` (décors qui cachent le joueur, herbe, eau, passants) ; `LateUpdate` de l'interface ; `Camera.Render` et `Shadows.RenderShadowMap` / *MainLightShadow*.
- Colonne **GC Alloc** de l'image : viser moins de 1 Ko ; noter les fonctions qui allouent. Les pics **GC.Collect** dans le graphe sont des saccades.
- Les pics isolés (cliquer dessus) en marchant : chercher `CellStreamView`, `Instantiate`, `Destroy`, `IsChildOf` (cases de l'Envers).
- **Rendering** : *Batches*, *SetPass calls*, *Shadow casters*, *Triangles* (aussi dans *Stats* de la vue Game).
- **GPU Usage** (si la GTX 470 le permet en DirectX 11) : part des ombres, de l'opaque, du post-traitement.
- **Memory** : mémoire des textures et des maillages contre les 1224 Mo de la carte.

**C. Frame Debugger** (*Window → Analysis → Frame Debugger*) sur le Bourg : nombre de passes d'ombre (2 attendues avec le rendu modeste, 4 avant), présence de la SSAO (absente attendue), nombre de dessins de l'herbe.

**Décisions à prendre avec les chiffres** : allègements visuels de la liste 2.1 pour le PC modeste (herbe, bloom, villageois) ; construction du Bourg par cases si le chargement saccade.

## 4. Essai automatique du 29 novembre 2026 (mesuré, dans l'éditeur)

Fait par Claude sur le PC de Damien (GTX 470, i5-760, **4 Go de RAM**), `main` à `ef322af`, avec un outil d'essai de l'éditeur gardé hors du dépôt (`unity/Assets/EdS/Settings/Editor/EdsEssaiAuto.cs`, dossier ignoré) : le héros passe d'un lieu à l'autre par les portes du jeu, attend que le lieu se charge (25 s dehors, 45 s sous terre), mesure 20 s immobile et prend une capture. Images par seconde moyennes, pire image entre parenthèses :

| Lieu | Ultra (fenêtre Game 1370×777) | Basse + Unity « Very Low » (623×349) |
|---|---|---|
| Bourg, bouche d'égout du marché | 2,6 (12,6 s) | 16,3 (0,85 s) |
| Campagne, moulin à foulon | 16,8 | 16,6 (2,8 s) |
| Forêt, grotte de la cascade | 14,3 | 20,0 (0,76 s) |
| Campagne, relais du pont | 13,1 (7,3 s) | 21,7 (0,9 s) |
| Égouts (collecteur, citerne) | 79 à 99 | 93 à 103 |
| Galeries (Seuil, éclats) | 88 à 104 | 100 à 105 |
| Grottes noyées, bassins | 76 | 114 |
| Marais, roselières | — | 20,0 (1,3 s) |
| Envers (terres corrompues, village, abbaye) | — | 41 à 54 |

Aucune erreur à la console sur les deux parcours.

**Gels au passage d'une porte : la mémoire, pas le moteur.** Unity a cessé de dessiner pendant **12 à 15 minutes** (puis est reparti) après certains passages de porte : vers les épaves, en remontant des égouts, en entrant dans les galeries, dans l'Envers ; un voyage rapide à la carte a fait de même. Les mêmes 30 passages rejoués hors d'Unity (cœur seul, même sauvegarde) prennent 2 s en tout, sans blocage. Mesuré à chaque porte au troisième essai : Unity réserve **2,45 à 2,6 Go**, plus **0,7 Go** de mémoire C#, sur une machine de 4 Go (Windows et l'éditeur compris) : la mémoire est pleine et Windows écrit sur le disque à chaque reconstruction d'une zone. La mémoire réservée monte d'environ **15 Mo par porte** (+140 Mo en 9 portes) : petite fuite possible à chercher (maillages, matériaux ou textures d'une zone quittée), sans expliquer les gels à elle seule. **Conséquence : la fluidité ne peut pas être jugée sur cette machine dans l'éditeur** ; à refaire sur le nouveau PC (32 Go conseillés).

**Textures gardées lisibles (corrigé en V2.62)** : la préparation lit les pixels de quelques textures (peaux des corps, couleur et transparence des feuillages réunies) et les laissait lisibles ; une texture lisible garde une copie de ses pixels en mémoire vive, en plus de la mémoire vidéo (une peau en 4096 × 4096 : environ 85 Mo avec ses mipmaps). Elles redeviennent non lisibles une fois lues (aussi celles rendues lisibles par une préparation plus ancienne), et une texture déjà faite d'après des sources inchangées n'est plus relue. **À faire par Damien** : relancer *Préparer l'essai de style* une fois. Gain réel à mesurer (non mesuré ici : il dépend de la taille des textures livrées).

**Allègements du PC modeste et mémoire rendue (V2.63, accord de Damien du 29 novembre 2026)** : le décor était allégé seulement sur téléphone (tests sur `Application.isMobilePlatform`) ; le PC modeste l'est maintenant aussi, entre les deux (`PerfRules.Scene`) : herbe ÷ 2 et dessinée aux trois quarts de la distance, plantes et arbres de lisière × 0,6, villageois ÷ 2, bétail × 0,75, moins d'épis de blé, relief lointain moins fin, sonde de reflets en 256, particules × 0,6, **halo (bloom) coupé** ; téléphone et PC complet inchangés. **Mémoire** : aucun appel à `Resources.UnloadUnusedAssets` dans le jeu : tout ce qui avait été chargé pour une zone quittée (modèles, textures, sons) restait en mémoire jusqu'à la fin de la partie, et les modèles des dessous (grotte, crypte, mine) étaient gardés dans des caches statiques. Désormais, trois images après chaque porte ou voyage rapide, les caches sont vidés et Unity rend ce qui ne sert plus (petite pause possible, cachée par le fondu). Gain non mesuré ici : à relever avec l'essai automatique.

**Jouer hors de l'éditeur et sons allégés (V2.64, accord de Damien du 29 novembre 2026)** : l'éditeur de Unity prend à lui seul une bonne part des 4 Go. Nouveau menu **« Éclats du Seuil → Construire le jeu pour ce PC »** : le jeu construit pour Windows (`unity/Builds/PC/EclatsDuSeuil.exe`, non suivi) ne prend que ce dont le jeu a besoin. Si l'éditeur est réglé pour le téléphone (Android), les textures sont importées dans les formats du téléphone, que la GTX 470 ne lit pas : Unity les décompresse en mémoire. Un avertissement s'affiche alors à l'ouverture du projet (PC de moins de 6 Go), et le menu **« Régler le projet pour ce PC »** repasse sur Windows (réimport des textures, une seule fois). **Sons** : tout ce qui n'est ni musique ni nappe d'ambiance passe en mono (bruitages, longs enregistrements, ambiances placées dans le monde comme le four ou les cloches, que Unity spatialise en mono de toute façon) : moitié de mémoire pour ces sons. Les nappes d'ambiance restent compressées en mémoire : les lire en continu depuis le disque aurait rendu leur départ décalé peu fiable. Appliqué en relançant « Préparer l'essai de style ». Gains non mesurés ici.

**Dessous presque noirs** (égouts, galeries, grottes), même 45 s après l'arrivée : corrigé en V2.60 (ambiance près de trois fois plus claire, brume moins noire et plus lointaine, lanterne qui suit le personnage).

## 5. Essai automatique dans l'éditeur (V2.61)

L'outil de l'essai du 29 novembre est versé au dépôt : **Éclats du Seuil → Essais → Automatique → Parcours complet** (ou **→ Dessous**, égouts, galeries et grottes seulement). Il lance le jeu, choisit « Continuer », suit le parcours (`EssaiRoutes`, portes vérifiées contre les zones livrées par `V261EssaiAutoTests`) en passant les portes du jeu, et à chaque arrêt attend le chargement (25 s dehors, 45 s sous terre), mesure 20 s (images par seconde moyennes et du 1 % le plus lent, image médiane et pire, saccades de plus de 100 ms, erreurs de la console, mémoire) et prend une capture. La partie est sauvegardée à chaque porte, comme en jeu ; une copie de la sauvegarde est faite au départ et remise si l'essai s'arrête avant la fin (ou si l'on quitte le mode Jeu) ; un essai terminé laisse le héros au Bourg. Les portes sont passées sans les conditions du jeu (portée, marée et souffle, porte fermée, scène) : l'essai mesure l'affichage des lieux, pas leur accès. Il demande une partie en cours, le héros dehors dans les Vallons. Résultats dans `unity/Logs/EssaiAuto/<date>/rapport.txt` (ignoré par git), journal des étapes dans `unity/Logs/EssaiAuto/etat.txt`. Lancement sans toucher à l'éditeur : un fichier `unity/Logs/EssaiAuto/ESSAI` qui contient `complet` ou `dessous`, suivi de `minimum` pour passer d'abord le jeu en « Basse » et Unity au niveau de qualité le plus bas (réglages gardés ensuite).

## 6. Essai du 29 novembre 2026 au soir, avec 8 Go (V2.66)

Damien a récupéré 4 Go de mémoire : une barrette était mal enfoncée. L'essai automatique (parcours complet, réglage Unity « Ultra », fenêtre 1150×768) est allé au bout : **48 étapes sur 48 en 31 minutes, aucune erreur, aucun gel**. Comparé à l'essai à 4 Go en qualité minimale :

| Lieu | 4 Go | 8 Go |
|---|---|---|
| Bourg | 16 i/s | 22 i/s |
| Campagne | 17 à 25 i/s | 26 à 32 i/s |
| Dessous (égouts, galeries, grottes) | 93 à 114 i/s | 95 à 120 i/s |
| Envers | 41 à 54 i/s | 62 à 67 i/s |
| Pire image dehors | jusqu'à 2,8 s | 0,25 à 0,4 s |

**Reste dehors :** une dizaine d'images de plus de 100 ms par mesure de 20 s. V2.66 ajoute sous chaque mesure le nombre de ces saccades qui tombent pendant un ramassage de la mémoire C# (GC) : le prochain essai dira si c'est la cause. Réserve : avec le ramassage incrémental de Unity, le compteur n'avance qu'à la fin d'un cycle complet ; une saccade comptée « hors GC » peut donc venir d'une tranche de ramassage. Il faudra confirmer au profileur.

**Corrigé en V2.66 :**
- Libellés de l'aide qui se chevauchaient.
- État du monde coupé au bord de l'écran.
- Décors des portes qui bouchaient la vue : failles des galeries et de l'Envers, entrées des grottes noyées, passage noyé, bouches d'égout et déversoirs. Ils sont maintenant coupés quand ils se trouvent entre la caméra et le héros.
- Essai qui s'arrêtait si le héros n'était pas dehors : il revient seul dans les Vallons par le plus court chemin.

**Vu, non corrigé :**
- Les grands disques bleus et jaunes sous le héros sont les annonces d'attaque des ennemis (la morsure du rat) : c'est voulu.
- La vue bouchée près de la grotte de la cascade et de la palissade du déversoir : ces décors sont hors des familles corrigées ici.
- L'Envers reste très sombre.


## 7. Le Bourg à 12 images par seconde : le relief affiché (V2.96, 3 décembre 2026)

Essai automatique du 3 décembre 2026 à 3 h 36 (GTX 470, i5 760, 8 Go, Unity « Ultra », fenêtre 1080×768, dans l'éditeur) : Bourg 11,6 et 12,6 images/s (image médiane 80 à 84 ms, 46 saccades par mesure), village 13,2, campagne 19 à 28, dessous 86 à 103, Envers 50 à 56. Le relevé des saccades, découpé en V2.96, montre que le « décor de l'espace » du Bourg était presque tout entier **« Bourg posé par lots » : 100 ms par image**. Chaque dalle du kit du Bourg posée sur le sol (V2.92) demandait la hauteur du sol affiché à chacun de ses sommets (un millier, découpe comprise), et chaque hauteur parcourait toutes les eaux de l'aire entière (deux fois) et tous ses replats : 15 à 20 µs par hauteur sur la machine de la CI, une centaine sur le PC de l'essai.

**Corrigé en V2.96 :**
- `GroundRelief` : une eau dont la boîte est plus loin que l'eau la plus proche trouvée est sautée (un polygone n'est jamais plus près que sa boîte) ; la distance à l'eau est calculée une fois par hauteur ; les replats sont rangés par carreaux de 16 m, parcourus dans leur ordre d'origine. **Mêmes nombres à l'octet près** (`GroundRelief.Reference`, comparé sur 40 000 points des Vallons par `V296PerformanceTests`), 6 à 8 fois plus vite (2 à 3 µs par hauteur sur la machine de la CI). Le chargement des zones (« sol et relief », jusqu'à 6 s par zone dans l'essai), la peinture de la carte, l'herbe et tout ce qui se pose au sol en profitent aussi.
- Dalles du Bourg : la hauteur est prise aux nœuds d'une grille du monde de 0,5 m, gardés pour tout le Bourg, et interpolée entre eux pour chaque sommet (deux dalles voisines lisent les mêmes nœuds : aucune fente ; écart au relief exact de moins d'un millimètre).
- Grande carte : elle n'est plus oubliée à chaque porte (deux aires entières gardées, celle qui a servi le moins récemment part la première) et celle de la zone se peint dès qu'elle est montrée ; avant, après chaque maison, elle se repeignait à la première ouverture de la carte (des minutes sur ce PC, sous un parchemin uni : le défaut 29, « carte presque vide »).

**Mesuré** (essais du 3 décembre 2026 à 4 h 23 et 4 h 49, même machine, même réglage ; parcours complet, 51 étapes sur 51, aucune erreur) :

| Lieu | 3 h 36 (avant) | 4 h 49 (V2.96) |
|---|---|---|
| Bourg — bouche d'égout du marché | 11,6 i/s, 46 saccades | 28,0 i/s, 1 saccade |
| Bourg — retour (fin) | 12,6 i/s, 46 saccades | 27,3 i/s, 1 saccade |
| Village — moulin et pont | 13,2 i/s | 15,6 i/s |
| Campagne (moulin à foulon, relais du pont, déversoir, pierres levées, marais) | 18,8 à 27,5 i/s | 31,8 à 42,9 i/s |
| Forêt — grotte de la cascade | 24,1 i/s | 37,1 i/s |
| Envers | 49,5 à 55,9 i/s | 55,3 à 62,4 i/s |
| Dessous | 86 à 103 i/s | 77 à 102 i/s (inchangé) |

La carte de l'aire entière est prête 42 s après le lancement (avant : à la première ouverture de la carte, après chaque porte). Une image de 3,7 s dans les galeries des éclats (essai de 4 h 49) est hors du jeu (« reste : rendu, éditeur, autre », jeu 4,6 ms), vue une seule fois.

**Reste :** le village (15,6 i/s) : la simulation du monde (« monde (Advance) ») y coûte 30 à 70 ms par image lente, jusqu'à 360 ms, pendant que le loup du moulin mord le héros laissé immobile, et la mémoire est ramassée toutes les 1,3 s environ. À étudier à part.

## 8. Le village : la simulation du monde (V2.97, 3 décembre 2026)

Le Bourg corrigé (section 7), le village restait à 15,6 images/s (essai de 4 h 49) : « monde (Advance) » à 30-70 ms par image lente, jusqu'à 360 ms, et la mémoire ramassée toutes les 1,3 s, pendant que le loup du moulin mord le héros laissé immobile. Mesuré hors de Unity (même partie, mêmes portes que l'essai, 60 s de jeu, machine de la CI) : **1,2 Mo fabriqués par tick** (20 ticks par seconde : 24 Mo par seconde, d'où les ramassages) et 2,7 à 4 ms de simulation par image.

Causes (profil par échantillonnage) :
- les questions « qui peut mourir à ce tick » (registre des événements, plusieurs fois par tick), « un ennemi près de moi ? » (repos, musique, garde de la cible), et le relevé des retours fabriquaient **la vue entière de chaque combattant de la zone** (`CombatEngine.View`), et chaque vue d'une bête cherchait sa cible : l'ennemi le plus proche parmi tous les combattants ;
- chaque question d'hostilité entre deux équipes (dans cette recherche) **fabriquait une chaîne** (clé de trêve) : 442 Mo de chaînes en 60 s.

**Corrigé en V2.97**, mêmes réponses :
- `CombatEngine.PresenceOf` (présence, départ, arrivée, mort, équipe, engagement, place) et `CountersOf` : ce que dit la vue, sans la fabriquer ; utilisés par la zone (morts possibles), les populations (la vue entière seulement pour une bête engagée), le relevé des retours et la garde de la cible ;
- ennemis proches : la présence et la distance d'abord, la vue entière et la ligne de vue seulement à portée ;
- trêves : paires d'équipes sans chaîne fabriquée ; hostilité gardée par paire d'équipes numérotées dans le moteur ; états actifs et blocages de la vue sans requête fabriquée ;
- clés de mort fabriquées une fois par combattant.

Résultat sur la même mesure : **111 Ko par tick** (10 fois moins), **0,9 à 1,5 ms par image** (2,5 à 4 fois moins). Les six journaux de référence de la CI sont identiques à l'octet près et se rejouent. `V297VillageTests` compare, à chaque seconde du combat du moulin, la présence, les compteurs et les ennemis proches avec ce que donnait le calcul d'avant.

**Essai sur le PC de Damien** (3 décembre 2026, 11 h 11, parcours complet, 51 étapes sur 51, aucune erreur) : **village 15,6 → 24,8 images/s** (image médiane 60 → 41 ms, saccades 19 → 3, ramassages de la mémoire pendant la mesure 14 → 7) ; Bourg 27,9 et 27,0 (inchangé) ; campagne 32,3 à 45,1 ; dessous 93,6 à 112,7 (77 à 102 avant) ; Envers 58,8 à 63,7.

Reste connu : la première fois qu'une créature d'une taille donnée se déplace dans une session, le moteur construit sa grille de navigation (0,1 s ici, de l'ordre d'une seconde sur le PC de l'essai), une fois par session. Traité au V2.98 (section 9 : grilles préparées d'avance).

## 9. Les défauts restants (V2.98, 3 décembre 2026)

Demande de Damien (3 décembre 2026, 12 h 46) : « On finit tous les défauts avant de commencer un nouveau chantier ». Inventaire des essais du 30 novembre au 3 décembre : voir [l'essai joué du 2 décembre](ESSAI_JOUE_2026-12-02.md#v298--ce-qui-restait-inventaire-du-3-décembre-2026).

**Grilles de navigation préparées d'avance.** La première recherche de chemin d'une créature d'une nouvelle taille faisait construire au moteur, pendant l'image, la grille de sa classe d'emprise (0,1 s ici, de l'ordre d'une seconde sur le PC de l'essai) ; de même pour la première course d'un passant ou d'une bête paisible. `Navigator.Prepare` construit une grille sans toucher au navigateur (l'aire, les obstacles et leur index ne changent jamais après sa construction : l'appel est sûr sur un autre fil) ; `Navigator.Adopt` la lui confie, sur le fil du moteur. `NavWarmup` (Runtime) lance une préparation par classe d'emprise sur les fils de calcul et les adopte à l'image suivante ; le jeu prépare les grilles de chaque nouveau moteur (emprises des combattants placés de la zone ou du secteur) et celle des passants, pendant l'écran de chargement. Une grille pas encore prête est construite comme avant, la même : grilles identiques case par case sur le secteur du cœur, chemins identiques, journal du scénario `espace_chemins` identique (`V298NavigationPrepareeTests`). Limite : seules les emprises connues à la création du moteur sont préparées (une créature d'une autre taille arrivée plus tard construit encore sa grille à sa première recherche).

**Clarté de l'Envers et des dessous** (essai automatique du 3 décembre 2026, 13 h 09, parcours complet, 51 étapes sur 51, aucune erreur ; clarté moyenne sur 255 de la zone autour du héros, sous l'interface) :

| Lieu | Avant (4 h 49) | Après (13 h 09) |
|---|---|---|
| Égouts — collecteur | 28,7 | 48,4 |
| Galeries — galeries du Seuil | 27,6 | 46,9 |
| Grottes noyées — bassins | 28,9 | 49,1 |
| Envers — faille des terres corrompues | 16,3 | 63,9 |
| Envers — village | 15,0 | 59,3 |
| Envers — forêt | 14,9 | 61,1 |
| Envers — abbaye | 12,2 | 54,1 |
| Bourg, campagne, marais (témoins) | 115 à 165 | inchangés |

Envers : exposition propre (+1,5 diaphragme, à la place de celle de l'heure de la surface : la nuit des Vallons ne l'assombrit plus), lumière ambiante plus forte, « soleil noir » à 14-18° (12-16° avant), contraste ajouté retiré, brume et ciel assombris d'autant : le crépuscule reste violet. Dessous : remplissage doublé (0,45 → 0,9), un demi-diaphragme de plus qu'une pièce, brume de 10 à 40 m un peu moins noire, vignetage réduit.

**Mesures du même essai** : aucune image de plus de 250 ms dans la simulation pendant le jeu (une à 11 h 12, au V2.97, en sortant du moulin) ; village 24,3 images/s, Bourg 27,9 et 28,1, dessous 94 à 110, Envers 59 à 64. Une image de 1,2 s dans les bassins des grottes noyées est hors du jeu (« reste : rendu, éditeur, autre », jeu 2,9 ms), comme celle de 3,7 s des galeries des éclats à l'essai de 4 h 49.

## 10. Chargement à la demande, première étape (V3.02, 4 décembre 2026)

Accord de Damien du 4 décembre 2026 (feuille de route). Mesures dans le **jeu construit** sur son PC (i5-760, GTX 470 1,2 Go), `Player.log`
(« Démarrage : … ») et `saccades.txt`, jeu au premier plan.

| | V3.01 (1 h 24) | V3.02, premier lancement (12 h 40) | V3.02, lancement suivant (12 h 41) |
|---|---|---|---|
| Plus longue image figée | 16,7 s (lecture du catalogue) | 5,1 s (première image du sol) | 2,2 s |
| Catalogue lu | 18,2 s | 21,2 s, **en arrière-plan** (images de 17 ms) | 5,7 s |
| Sol et relief | 4,8 s | 4,8 s (calculé, puis gardé sur le disque) | 1,6 s (relu du disque) |
| Aventure ouverte | 39,9 s | 36,4 s | 18,1 s |

- **Cause du gel de 15 à 17 s** : Unity traite les lectures dans l'ordre ; la peinture de l'écran titre (et ses polices), lue juste après le
  début de la lecture du catalogue, attendait la fin de celle-ci. Le chargement progressif des mipmaps seul ne changeait presque rien
  (15,4 s, puis 13,7 s). Corrigé : deux images d'abord pour l'écran titre, puis plus aucune lecture immédiate pendant le catalogue
  (`StyleCatalog.Pending`, `UiKit.Texture`, `UiSounds`).
- **Textures** : 1 980 textures des modèles en chargement progressif, 470 lues en entières ; 196 Mo de textures en mémoire au lancement
  (budget 459 Mo), pour 3,4 Go si tout était lu en entier (`FrameProbe.Textures`).
- **Sol** : fichier `cache/sol-*.bin` des données du jeu (6 Mo), clé avec le numéro du jeu construit (un nouveau jeu construit recalcule).
- **Morceaux** : obstacles et maisons par paquets de 60 ms ; cases du sol par morceaux (même budget total) ; l'herbe dans sa propre image.
- **Shaders** : préchauffage prêt (`ShaderWarmup`), sans effet tant qu'aucun relevé n'est fait (menu « Shaders : relever en jouant »,
  à faire dans l'éditeur en jouant un peu). La première image du monde ne prend plus que 0,35 à 0,7 s.
- **Reste** (prochaine étape) : au premier lancement de la journée, la lecture du catalogue prend encore 15 s (en arrière-plan : l'écran
  s'anime) ; la première image du sol (2 à 5 s) et celle de l'herbe (2 s). Le vrai remède reste de ne charger que ce que la zone utilise
  (catalogue par chemins, par zone et par distance).
- **Correction (V3.03)** : ces deux images n'étaient pas du rendu. `FrameProbe` prenait la durée d'une image dans
  `Time.unscaledDeltaTime`, qui a une image de retard : le temps d'une étape longue était compté à l'image suivante, en « reste (rendu…) ».
  Avec sa propre horloge (V3.03), c'est le calcul du sol et de l'herbe eux-mêmes (section 11).

## 11. Chargement par zone (V3.03, 4 et 5 décembre 2026)

Demande de Damien du 4 décembre 2026 : « Fait le gel de 2 à 5 secs aussi ». Même PC, jeu construit, un seul exemplaire lancé ; « froid » :
premier lancement d'un nouveau jeu construit (sol et herbe recalculés puis gardés) ; « chaud » : lancement suivant.

| | V3.02 (main), chaud | V3.03 (8/n), chaud | V3.03 (11/n), froid | V3.03 (11/n), chaud |
|---|---|---|---|---|
| Aventure ouverte | 18,1 s | 16,3 s | 30,5 s | **15,5 s** |
| Plus longue image du jeu (hors la toute première image du moteur, 0,9 à 1,8 s) | 2,2 s | 1,96 s (sol) | 3,5 s (sol calculé) | **0,94 s** |
| Images du jeu de plus d'une seconde | — | 2 (sol, repères) | 2 (sol, herbe) | **0** |

(V3.02 : relevé avec l'ancienne horloge de `FrameProbe`.)

- **Étagères du catalogue** (1 à 3/n) : les familles lourdes (5e vague, bâtiments, intérieurs, lot C, décor de l'atelier, icônes, fêtes,
  caravanes, corruption) rangées à part dans le jeu construit, une étagère par élément, lues d'avance d'après la liste du lancement
  précédent (`cache/etageres.txt`) ; textures en entier au lancement : 1,4 Go au lieu de 3,4.
- **Relevé juste** (8/n) : `FrameProbe` a sa propre horloge (voir la correction en section 10) ; étapes du sol nommées.
- **Herbe gardée sur le disque** (8/n, `cache/herbe-*.bin`, 10,7 Mo) : 1,9 s → 0,27 à 0,37 s ; contour des rivières calculé seulement si le
  sol l'est (1,6 s de moins quand il est relu).
- **Carte préparée avec la partie** (9/n, `MapWarmup`) : la carte de la zone, le Bourg, les champs de l'aire entière et le relief sont
  calculés sur le fil qui lit la partie ; le fil du jeu reprend le relief s'il vaut pour la même carte. Relief : 1,2 s → 8 ms ; les champs
  étaient les 1,5 s « avant le sol » ; image du sol relu : 1,96 s → 0,31 s.
- **Murets, rues, labours** (10/n, `DrapedShape`) : posés sur le sol avant le maillage, hauteurs en parallèle, normales et tangentes
  calculées une fois (avant : deux) ; le muret `haie_ouest` (118 728 sommets) : 0,84 s → 0,36 s.
- **Objets du jeu** (10/n) : un par image (caméra, arène, interface, talents, livre, effets, ambiance, mise en scène) : 0,8 à 1,2 s d'une
  image → au plus 0,36 s.
- **Repères et PNJ** (11/n) : posés par morceaux de 60 ms au plus à l'ouverture (1,1 à 1,8 s d'une image → au plus 0,42 s) ; au passage
  d'une porte, d'un seul coup comme avant.
- **Reste** : après une mise à jour du jeu (nouveau jeu construit), le premier lancement recalcule le sol (3,5 s d'une image) et l'herbe
  (1,9 s) ; les suivants les relisent. Les autres images longues restent sous 0,7 s (musique et réveil 0,5 s, première image du monde
  0,6 s).

## 12. Sol et herbe en arrière-plan (V3.04, 5 décembre 2026)

Accord de Damien du 5 décembre 2026 (« Fait 1 et 2 »). Le premier lancement après une mise à jour (nouveau jeu construit) recalculait
le sol et l'herbe sur le fil du jeu : 3,5 s puis 1,9 s d'une seule image. Les grilles du sol (`GroundCompute`, relief pris au départ) et
les cases d'herbe (matrices sans Unity, hauteur figée par `StyleWorld.StandHeightNow`, relecture du disque comprise) se calculent
maintenant sur un fil de calcul ; le décor les attend une image à la fois et les pose.

| | V3.03, froid | V3.04, froid | V3.04, chaud |
|---|---|---|---|
| Aventure ouverte | 30,5 s | 31,4 s | 15,1 s |
| Plus longue image du jeu (hors la toute première image du moteur) | 3,5 s (sol) | **0,87 s** (première image du monde) | **0,63 s** |
| Images du jeu de plus d'une seconde | 2 | **0** | **0** |

## 13. Portes sans image figée (V3.05, 5 décembre 2026)

Essai automatique dans l'éditeur (parcours « sombres » : moulin, égouts, galeries, Envers, retour au Bourg ; même PC). Le rapport de
l'essai donne maintenant, pour chaque porte, la pire image qui suit et le temps du changement de zone (`EdsAutoTrial`).

| | avant (main) | V3.05 |
|---|---|---|
| Pire image après une porte (Vallons, Envers) | 10,5 à 13,9 s | **0,64 s** |
| Portes avec une image de plus d'une seconde | 6 sur 16 | **0 sur 16** |

- **Par morceaux** (2/n) : `ChangeSession` construit la nouvelle zone (repères compris) par morceaux de 50 ms au plus, une image après
  l'autre, sous l'écran de chargement ; le monde et les commandes attendent, l'interface est cachée.
- **Carte préparée** (3/n) : carte, Bourg, champs et relief de la nouvelle zone calculés sur un fil de calcul avant la construction
  (1,3 à 1,5 s d'une image en entrant dans les Vallons).
- **Boucles parallèles** (4/n, 5/n) : une boucle parallèle lancée du fil du jeu attend aussi ses aides, qui peuvent attendre un fil libre
  derrière les calculs de fond (sol, herbe, navigation) : 9,3 s d'une image pour les 2 880 sommets de la place pavée de l'Envers (21 ms
  hors de Unity). Les petits drapés et petits champs se font maintenant sur le fil du jeu ; les grands restent en parallèle.
- **Reste** : l'écran de chargement des portes (étape suivante : un simple fondu, zone suivante préparée en approchant d'une porte).

## 14. Portes : écran noir court, zones revisitées reprises (V3.05, 2e partie, 6 décembre 2026)

Essai automatique dans l'éditeur (parcours « sombres », même PC). Le rapport donne maintenant, pour chaque changement de zone, le nombre
d'images, le temps de travail du fil du jeu, les morceaux les plus longs et les images passées à attendre la carte, le sol ou l'herbe.

| Changement de zone (éditeur) | 1re partie | 2e partie |
|---|---|---|
| Vers le moulin, les égouts, les galeries | 0,1 à 1,6 s sous l'écran peint (3 s avec ses fondus) | 0,1 à 1,2 s sous un **écran noir court** (effacé en 0,3 s) |
| Moulin -> Vallons, Envers -> Vallons | 4,3 à 4,9 s | **2,6 à 3,2 s** |
| Pire image après une porte | 0,64 s | 0,8 s (deux images de « rendu, éditeur » de 1,3 et 1,6 s à l'arrivée dans l'Envers, sans le jeu) |

- **Caméra éteinte** sous l'écran de chargement, morceaux de 120 ms (1/n).
- **Pas d'attente active** (3/n) : le sol et l'herbe calculés sur les fils de calcul sont attendus en rendant la main jusqu'à l'image suivante
  (le fil du jeu tournait à vide et leur prenait un cœur).
- **Zones revisitées** (4/n, 5/n) : relief, Bourg et champs repris d'une visite précédente de même signature (`AdventureMap.Adopt`,
  `MapWarmup.Prepare(session, earlier)`), pour les trois dernières aires avec relief.
- **Écran noir court** (7/n) : une porte montre un écran noir tenu pendant la construction ; au-delà de 0,8 s, l'écran peint prend sa place.
  Un voyage garde l'écran peint.
- **Reste** : dans l'éditeur, revenir dans les Vallons ou entrer dans l'Envers attend encore le sol et l'herbe recalculés (jusqu'à 12 s,
  sous l'écran peint, sans image figée) : l'éditeur ne garde pas le sol et l'herbe sur le disque ; le jeu construit les relit (V3.03, V3.04).
  À mesurer dans le jeu construit. Un monde vraiment sans écran (deux zones tenues à la fois, la suivante construite en approchant d'une
  porte) reste à faire : changement d'architecture (deux décors et deux moteurs de zone à la fois).

## 15. Portes dans le jeu construit, zone suivante préparée en approchant (V3.05, 3e partie, 6 décembre 2026)

**Essai des portes du jeu construit** (`DoorTrial`) : le fichier `essai-portes.txt` (une ligne : le parcours d'`EssaiRoutes`, « sombres »
par défaut) posé dans le dossier des données avant le lancement ; l'aventure ouverte et l'écran titre passé, le jeu passe seul les portes du
parcours et écrit `essai-portes-rapport.txt` (ligne « Changement de zone », pire image et images de plus de 250 ms par porte). La partie
est sauvegardée à chaque porte : sauvegardes à copier avant et à remettre après.

Mesure du 6 décembre 2026, avant la préparation (GTX 470, i5-760, disque dur, nouveau jeu construit : rien sur le disque) :

| Passage | Construction (sous l'écran) | Pire image après |
|---|---|---|
| Vallons -> intérieurs et dessous (moulin, égouts, galeries) | 0,1 à 0,8 s | 0,1 à 0,6 s |
| Retour dans les Vallons par la même porte, Envers -> Vallons par la même faille | 2,4 à 2,6 s | 0,2 à 0,4 s |
| Vallons ou Envers, coin pas encore visité | 5,6 à 9,6 s (attente du sol 16 à 45 images, de l'herbe 24 à 65) | 0,5 à 1,4 s |

Une image de 11,7 s (25 ramassages de la mémoire) au retour des galeries, avec deux jeux ouverts par erreur : à revérifier.

**Zone suivante préparée en approchant d'une porte** (`ArrivalPrep`, quand : `DoorApproach`, une fois par porte et par session, une à la fois) : à moins de 30 m d'une porte vers une grande aire, la carte
d'arrivée est faite sans rien changer à l'aventure (`AdventureSession.ArrivalMap` : session d'arrivée construite à part, comme `Pass` avant
d'écrire, avec les saisons et l'instant civil) ; son relief, son Bourg et ses champs sur un fil de calcul (`MapWarmup.Prepare(map, …)`) ;
son sol relu du disque ou calculé sur un autre (`SpaceView.PrepareGround`, même clé que le décor), gardé en mémoire (3 sols gardés). Un sol
encore en calcul à l'arrivée est repris par le décor (`GroundCache.PendingOf`), pas recalculé. Une préparation qui ne sert pas (porte non
passée, carte un peu différente à l'arrivée : clé différente) est perdue, sans effet.

Mesure du 6 décembre 2026 avec la préparation (même parcours, nouveau jeu construit : rien sur le disque) :

| Passage (coin pas encore visité) | Avant | Avec la préparation |
|---|---|---|
| Égouts -> Vallons (déversoir, bouche du marché) | 7,8 et 8,1 s | **4,9 et 4,8 s** |
| Galeries -> Vallons | 17,8 s (image de 11,7 s) | **5,1 s** |
| Vallons -> Envers (deux failles) | 5,6 et 7,9 s | **4,2 et 5,9 s** |
| Envers -> Vallons (faille du village) | 9,6 s | **7,4 s** |
| Pire image après une porte | 0,5 à 1,4 s | 0,2 à 0,6 s |

L'attente du sol a disparu partout (sol préparé en 1,3 à 3,9 s pendant l'approche ; carte d'arrivée 10 à 92 ms sur le fil du jeu). Il reste
l'attente de l'herbe (34 à 84 images) et la pose des cases du sol (environ 1,4 s d'une image, sous l'écran).

**Reste** : l'herbe préparée d'avance (elle dépend du pont et de la place pavée, posés pendant le décor) ; la pose des cases du sol en
plusieurs images.

## 16. Herbe préparée en approchant d'une porte (V3.05, 4e partie, 6 décembre 2026)

En approchant d'une porte, l'herbe du décor d'arrivée se calcule aussi d'avance (`SpaceView.PrepareGrass`, `StyleGrass.Prepare`) : même
filtre que le décor (`GrassFilter`), même clé, même place pavée (`SquareOf`), même tablier du pont (`DeckOf`), hauteur du sol d'après le
relief préparé (`StyleWorld.StandHeightFor`). Le décor reprend une herbe encore en calcul ; une herbe n'est gardée qu'une fois (3 gardées).

Essai des portes du jeu construit (même parcours, nouveau jeu construit : rien sur le disque) :

| Passage (coin pas encore visité) | Avant (V3.05, 2e partie) | Sol préparé (§15) | Sol et herbe préparés |
|---|---|---|---|
| Égouts -> Vallons (déversoir, bouche du marché) | 7,8 et 8,1 s | 4,9 et 4,8 s | **3,1 et 3,5 s** |
| Galeries -> Vallons | 17,8 s | 5,1 s | **3,2 s** |
| Vallons -> Envers (deux failles) | 5,6 et 7,9 s | 4,2 et 5,9 s | **2,4 et 3,6 s** |
| Envers -> Vallons (deux failles) | 2,6 et 9,6 s | 3,4 et 7,4 s | **3,5 et 5,0 s** |

Plus aucune attente du sol ni de l'herbe. Une image de 1,6 s juste après l'arrivée par le déversoir (une seule fois) : à suivre.

## 17. Ce qui reste sous l'écran d'une porte (V3.05, 5e partie, 6 décembre 2026)

Correction du §16 : les durées par nom de la ligne « Changement de zone » sont des **totaux** sur toutes les images du changement
(`FrameProbe.EndTrace`), pas des images seules. « Cases du sol (morceau) » (0,9 à 1,4 s) et « repères (morceau) » (0,5 à 1,3 s) sont donc
faits par morceaux d'environ 60 ms (`SpaceView.LoadSliceMs` ; un morceau commencé va à son terme), sous l'écran de chargement : pas
d'image figée d'une seconde.

Relevé à part (essai des portes du jeu construit, mêmes passages qu'au §16) :
- **Cases du sol** : c'est le budget de préchauffage du terrain de la région (`StreamingProfile.WarmBudgetMs`, 1,5 s) : les cases autour du
  centre de la fenêtre sont posées avant de montrer la zone, le reste en marchant. Ni la vue, ni les demandes, ni les reflets de la rivière ne
  comptent (moins de 10 ms).
- **Repères** : 0,5 à 1,3 s en tout ; le décor de la 5e vague et les boutiques 60 à 150 ms, le reste dans les PNJ, nœuds, points sûrs,
  ateliers et portes (revue Codex de la PR #326 : chaque partie est maintenant relevée avant de rendre la main ; à remesurer).
- Le reste du décor : obstacles et maisons 0,4 à 1 s, pavés et champs 0,3 s, villageois 0,1 à 0,25 s, plantes 0,1 à 0,25 s.

Raccourcir encore l'écran demande soit un préchauffage du terrain plus court (des cases lointaines qui apparaissent en marchant), soit des
repères et des cases préparés pendant l'approche (travail plus long).

## 18. Cases du sol autour du personnage, marches d'un secteur à l'autre, voyage (V3.05, 6e partie, 6 décembre 2026)

Accord de Damien du 6 décembre 2026. À une porte ou un voyage, les cases du sol ont un budget de 0,5 s (`StreamingProfile.DoorWarmBudgetMs`,
1,5 s avant ; l'ouverture du jeu ne change pas), autour du personnage quand il est posé (sinon le centre de la fenêtre, qui est le secteur
d'arrivée). En marchant d'un secteur à l'autre de la grande aire, la fenêtre voisine est préparée comme une porte (`AdventureSession.WindowMap`,
sol et herbe sur des fils de calcul), et les cases du sol refaites autour du personnage avec le même budget court.

L'essai des portes du jeu construit fait aussi trois marches de 40 s (est, nord, ouest) et des voyages rapides.

| Mesure (jeu construit, coin pas encore visité) | Avant (§16) | Maintenant |
|---|---|---|
| Égouts ou galeries -> Vallons | 3,1 à 3,5 s | **2,3 à 2,7 s** |
| Vallons -> Envers | 2,4 et 3,6 s | **1,5 et 2,5 s** |
| Envers -> Vallons | 3,5 et 5,0 s | **2,4 et 6,4 s** (le second : repères 1,8 s et décor 4,6 s, à suivre) |
| Marche d'un secteur à l'autre (une image figée) | **5,0 et 5,1 s** (mesuré avant ce changement) | **1,1 et 1,2 s** |
| Voyage rapide vers la place du village | non mesuré | 3,1 s, pire image 0,4 s |

Le décor refait en marchant tient encore dans une seule image (environ 1,1 s) : la suite est de le construire par morceaux pendant
l'approche, l'ancien encore montré (deux décors à la fois).

## 19. Deux décors à la fois en marchant d'un secteur à l'autre (V3.05, 7e partie, 7 décembre 2026)

Quand la fenêtre voisine est préparée (sol et herbe prêts, §18), son décor se construit **caché** pendant que le personnage marche vers elle
(`ArenaView.PrepareNext`, 6 ms par image) : racine active (les bornes des modèles restent justes), rien de dessiné (`SpaceView.Conceal`),
ni tablier du pont, ni sonde des reflets, ni Envers posés tant qu'il est caché (`SpaceView.Reassert`). Une fois ce décor fini, les cases du
sol de sa fenêtre se préparent aussi, racine inactive, autour du personnage à chaque image (`CellStreamView.StepNext`). Au passage, le décor
caché remplace le décor montré (`ArenaView.PromoteNext`) et ses cases sont reprises (`CellStreamView.UseSteps`) ; seule une case de
l'anneau de détail sans aucun maillage serait faite tout de suite (`CellStreamer.DetailCovered`), le détail suit avec le budget de chaque
image.

Deux défauts trouvés en chemin : au passage d'un secteur, la fenêtre était comparée avant que la carte soit relue (la fenêtre nouvelle
n'était donc ni relevée ni reprise) ; et la reprise des cases attendait l'horizon, puis le détail, ce qui prenait tout le budget.

| Marche d'un secteur à l'autre (jeu construit, essai des portes) | Avant (§18) | Maintenant |
|---|---|---|
| Fenêtre refaite au passage (une image) | **1,1 et 1,2 s** | **moins de 0,05 s** (décor caché repris, cases reprises) |
| Pire image des marches vers le nord et l'ouest (40 s) | 1,18 et 1,08 s | **0,28 et 0,23 s** |
| Décor caché, construit en marchant | | 7 à 10 images, 0,5 à 0,9 s de travail |
| Cases du sol de la fenêtre voisine, en marchant | | environ 300 images, 1,7 à 2,0 s de travail |

Reste : la première image du décor caché (son constructeur, environ 0,25 s : routes, champs, hauteurs du sol), les portes vers les Vallons
(2,3 à 2,7 s sous l'écran de chargement) et le retour de l'Envers vers le village (5,4 à 6,4 s, à suivre).


## 20. Portes sans écran : décor, repères et cases du sol gardés de côté ou construits cachés (V3.05, 8e partie, 7 décembre 2026)

Une zone du dehors quittée par une porte (moulin, égouts, galeries, failles de l'Envers) n'est plus détruite : son décor, ses repères et ses
cases du sol sont **gardés de côté** (un seul de chaque, sauf sur téléphone : `ArenaView.KeepAside`), racine active mais rien de montré,
allumé, entendu ni animé (`Concealment` : une racine désactivée puis réactivée refaisait chaque animation et chaque terrain, jusqu'à 1,3 s
d'une image), puis repris tels quels au retour (même clé). Le dehors ou le dessous derrière une porte se construit **caché** pendant que le
joueur approche (`ArrivalPrep` puis `ArenaView.PrepareNext`, ses cases du sol autour du point d'arrivée). L'écran noir court vient dès
l'image de la porte ; le voyage rapide met l'écran noir d'abord et voyage à l'image suivante. Le décor se pose par morceaux d'au plus
quelques millisecondes : champs, villageois, 5e vague, créatures ; les formes des obstacles, les places du sol et les murets de pierres
sèches (jusqu'à 118 728 sommets) se calculent sur un fil de calcul. Le relief ne s'aplanit plus qu'aux places qui ne changent pas avec
l'heure (PNJ à leur place de jour, points sûrs, ateliers, nœuds, portes : `AdventureMap.ReliefClearings`) : une zone revisitée à une
autre heure garde son relief, qui est repris au lieu d'être recalculé.

| Essai des portes (jeu construit, PC de l'essai) | Avant (§18, §19) | Maintenant |
|---|---|---|
| Portes vers les Vallons (moulin, égouts, galeries, failles des terres corrompues) | **2,3 à 2,7 s** sous l'écran | **0,2 à 0,4 s** de construction, pire image 0,15 à 0,22 s (0,47 s à la sortie du moulin) |
| Envers vers le village | **5,4 à 6,4 s** | **1,2 s** (dont 0,6 s de travail), pire image 0,73 s |
| Vallons vers l'Envers | 1,4 à 2,8 s | 0,4 à 0,5 s, pire image 0,25 à 0,32 s |
| Pièces et dessous (moulin, égouts, galeries) | | 0,0 à 0,6 s, pire image 0,07 à 0,35 s |
| Voyage rapide | 3,1 s, pire image 0,85 s | 0,8 s sous l'écran noir, pire image 0,27 s |
| Marche d'un secteur à l'autre | moins de 0,05 s | moins de 0,05 s (inchangé) |

Au retour au village, les animations de chaque créature se préparent dans son morceau (`Animator.Update(0)`), et non plus toutes à la
fin de l'image (1,0 s d'une image avant). Ce qui reste au-dessus de 0,2 s d'une image : la première créature d'un genre posée (son modèle chargé, 0,1 à 0,4 s), un terrain lointain
refait autour d'un point d'arrivée loin du départ (0,12 à 0,2 s), et le premier rendu d'un lieu jamais vu (textures envoyées à la carte
graphique, compté dans « reste »).
