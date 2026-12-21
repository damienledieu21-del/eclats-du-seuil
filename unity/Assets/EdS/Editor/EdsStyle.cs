using System.Collections.Generic;
using System.IO;
using System.Linq;
using EdS.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EdS.Game.Editor
{
    /// <summary>
    /// Essai de style (décision de Damien du 25 octobre 2026) : menu « Éclats du Seuil → Préparer l'essai de style ». Il parcourt les packs
    /// déposés dans <c>Assets/Style</c> (n'importe quels sous-dossiers), choisit les modèles et les sons par leur nom (<see cref="StyleRules"/>),
    /// règle l'import des modèles animés (animations « Legacy », attente, marche et course en boucle) et écrit le catalogue
    /// <c>Assets/Style/Resources/StyleCatalog.asset</c>, que le jeu lit au lancement. Relançable : il remplit de nouveau le catalogue.
    /// <para>
    /// Essai réaliste (26 octobre 2026) : il prépare aussi les fichiers de Poly Haven (cartes de relief, matériaux avec transparence pour
    /// l'herbe), les animations Mixamo du héros (fichiers rangés à côté de son modèle, renommées d'après le fichier), le ciel (matériau
    /// panoramique), le matériau du terrain et les textures de sol (dossier « Ground »), et active les effets d'image d'URP s'ils sont
    /// coupés. Les fichiers créés vont dans <c>Assets/Style/Generated</c>.
    /// </para>
    /// </summary>
    public static partial class EdsStyle
    {
        public const string Root = "Assets/Style";
        public const string CatalogFolder = Root + "/Resources";
        public const string CatalogPath = CatalogFolder + "/" + StyleCatalog.ResourceName + ".asset";
        public const string Generated = Root + "/Generated";

        /// <summary>Données d'effets d'image livrées avec URP (ce que coche « Post-processing » dans l'inspecteur du renderer).</summary>
        private const string PostProcessDataPath = "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset";

        [MenuItem("Éclats du Seuil/Préparer l'essai de style", false, 2)]
        private static void PrepareFromMenu() => Prepare(true);

        /// <summary>V1.10.1 : préparation relançable sans risque ; <paramref name="showReport"/> faux = rapport dans la Console seulement (menu « Préparer et lancer l'essai »). Faux renvoyé si le dossier des ressources manque.</summary>
        internal static bool Prepare(bool showReport)
        {
            if (!AssetDatabase.IsValidFolder(Root))
            {
                EditorUtility.DisplayDialog("Essai de style", "Dossier « " + Root + " » introuvable : dézippe d'abord les packs dans unity/Assets/Style.", "OK");
                return false;
            }
            if (!AssetDatabase.IsValidFolder(Generated)) AssetDatabase.CreateFolder(Root, "Generated");
            var notes = new List<string>();

            // Textures d'abord : cartes de relief, ciel (les matériaux et le terrain s'en servent).
            // Essai réaliste 4 (choix de Damien du 27 octobre 2026) : un fichier de Poly Haven présent en plusieurs résolutions (1k de l'essai
            // 3, 2k ou 8k de l'essai 4) ne compte qu'une fois, dans sa plus haute résolution.
            List<string> textures = StyleRules.Highest(AssetDatabase.FindAssets("t:Texture2D", new[] { Root }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => !p.StartsWith(Generated + "/") && !MadeHumans.IsUnderFolder(p)).Distinct()).ToList();   // V2.16 : MakeHuman a son propre import
            foreach (string path in textures) Texture(path);

            List<string> models = StyleRules.Highest(AssetDatabase.FindAssets("t:Model", new[] { Root }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => !MadeHumans.IsUnderFolder(p)).Distinct()).ToList();   // V2.16 : les personnages de MakeHuman ne sont pas des décors (EdsMakeHuman)
            List<string> sounds = AssetDatabase.FindAssets("t:AudioClip", new[] { Root }).Select(AssetDatabase.GUIDToAssetPath).Distinct().ToList();

            string hero = StyleRules.Candidates(models, StyleSlot.Hero).FirstOrDefault();
            string wolf = StyleRules.Candidates(models, StyleSlot.Wolf).FirstOrDefault();
            string boar = StyleRules.Candidates(models, StyleSlot.Boar).FirstOrDefault();
            // Essai réaliste 8 (point 6) : un loup ou un sanglier réaliste d'un pack de l'Asset Store (prefab prêt pour URP, « Realistic Furry
            // Wolf ») passe devant ceux des packs stylisés ; ses animations, lues comme les autres (« Legacy »), sont celles de son modèle.
            List<string> allPrefabs = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Distinct().ToList();
            string packWolf = PackAnimal(allPrefabs, StyleSlot.Wolf, notes), packBoar = PackAnimal(allPrefabs, StyleSlot.Boar, notes);
            foreach (string animated in new[] { hero, packWolf == null ? wolf : null, packBoar == null ? boar : null }.Where(p => p != null)) Legacy(animated, false);
            if (packWolf != null) wolf = packWolf;
            if (packBoar != null) boar = packBoar;
            IReadOnlyList<string> heroClips = StyleRules.Companions(hero, models);
            foreach (string clip in heroClips) Legacy(clip, true);
            // Sous-lot V2.9 (vrais modèles déposés par Damien) : cerf à bois et biche de Quaternius, lièvre de Pneshik, chat de DreamNoms
            // (converti en FBX) ; animations « Legacy » (attente, marche, galop et brouter en boucle). Les bêtes gardent leurs couleurs : elles
            // ne passent pas par les matériaux de Poly Haven (le lièvre, rangé avec le sanglier et le chat, aurait donné sa texture aux deux).
            string stag = StyleRules.Candidates(models, StyleSlot.Stag).FirstOrDefault();
            string doe = StyleRules.Candidates(models, StyleSlot.Doe).FirstOrDefault();
            string hare = StyleRules.Candidates(models, StyleSlot.Hare).FirstOrDefault();
            string cat = StyleRules.Candidates(models, StyleSlot.Cat).FirstOrDefault();
            // 2e vague : corbeau, vache, chien, cheval (bêtes de la ferme et des champs, posées par le jeu).
            string crow = StyleRules.Candidates(models, StyleSlot.Crow).FirstOrDefault();
            string cow = StyleRules.Candidates(models, StyleSlot.Cow).FirstOrDefault();
            string dog = StyleRules.Candidates(models, StyleSlot.Dog).FirstOrDefault();
            string horse = StyleRules.Candidates(models, StyleSlot.Horse).FirstOrDefault();
            // Sous-lot V2.9.2 (3e vague) : âne, poule, coq (basse-cour) et ours (prêt pour une créature « ours… »), convertis par Claude.
            string donkey = StyleRules.Candidates(models, StyleSlot.Donkey).FirstOrDefault();
            string hen = StyleRules.Candidates(models, StyleSlot.Hen).FirstOrDefault();
            string rooster = StyleRules.Candidates(models, StyleSlot.Rooster).FirstOrDefault();
            string bear = StyleRules.Candidates(models, StyleSlot.Bear).FirstOrDefault();
            // V3.23 (décision de Damien du 13 décembre 2026) : le Grand Solitaire prend le « Bull » de Quaternius, là où le pack est installé
            // (hors du dépôt) ; sans lui, l'aurochs en formes simples.
            string aurochs = StyleRules.Candidates(models, StyleSlot.Aurochs).FirstOrDefault();
            if (aurochs == null) notes.Add("Grand Solitaire : aucun taureau (« Bull » de Quaternius) dans Assets/Style : aurochs en formes simples.");
            foreach (string animated in new[] { stag, doe, hare, cat, crow, cow, dog, horse, donkey, hen, rooster, bear, aurochs }.Where(p => p != null)) Legacy(animated, false);
            var animals = new HashSet<string>(new[] { wolf, boar, stag, doe, hare, cat, crow, cow, dog, horse, donkey, hen, rooster, bear, aurochs }.Where(p => p != null));
            foreach (string animal in animals) AnimalMaterial(animal, notes);

            // Matériaux réalistes des modèles de Poly Haven (couleur, relief, transparence de l'herbe). Les personnages de Mixamo ont les leurs
            // (MixamoMaterials) : à une deuxième préparation, leurs textures déjà sorties ne doivent pas les remplacer toutes par une seule.
            // Essai réaliste 4 : arbres, arbustes et plantes bougent au vent (shader « EdS/Feuillage »), les arbres moins que les herbes.
            var wind = new Dictionary<string, float>();
            foreach (string p in StyleRules.ForCatalog(models, StyleSlot.Plant, 16).Concat(StyleRules.PropCandidates(models, StyleProp.Herb))) wind[p] = 1f;
            foreach (string p in StyleRules.ForCatalog(models, StyleSlot.Shrub, 6)) wind[p] = 0.6f;
            foreach (string p in StyleRules.ForCatalog(models, StyleSlot.Tree, 8)) wind[p] = 0.25f;
            // Arbres de Sketchfab (fichiers de Tree It, sans matière) : un modèle préparé par arbre, une matière par pièce (TreePrefab).
            var trees = new Dictionary<string, string>();
            int prepared = 0;
            foreach (string tree in StyleRules.ForCatalog(models, StyleSlot.Tree, 8).Where(IsSketchfab))
            {
                if (TreePrefab(tree, notes) is string prefab) trees[tree] = prefab;
                Breathe(ref prepared);
            }
            foreach (string model in models.Where(p => !animals.Contains(p)).Where(p => StyleRules.IsRealistic(p) && !heroClips.Contains(p) && p != hero && !IsMixamo(p) && !trees.ContainsKey(p)))
            {
                RealisticMaterial(model, wind.TryGetValue(model, out float w) ? w : 0f, notes);
                Breathe(ref prepared);
            }
            // Essai de Damien du 26 octobre 2026 : le paladin de Mixamo était tout blanc (ses textures restent dans son fichier) ; elles sont
            // sorties à côté de lui, puis chaque matériau reçoit les siennes.
            if (hero != null && StyleRules.IsRealistic(hero)) MixamoMaterials(hero, notes);
            // Personnages de Mixamo rangés chacun dans son dossier (PNJ, archer, rôdeur, Gardien ; demande de Damien du 26 octobre 2026).
            var characters = new List<(string Id, string Model, List<AnimationClip> Clips)>();
            foreach (KeyValuePair<string, IReadOnlyList<string>> folder in StyleRules.Characters(models))
            {
                foreach (string file in folder.Value) Legacy(file, true);
                string model = folder.Value.FirstOrDefault(f => Load(f) is GameObject g && HasBody(g));   // V2.68 : un corps réel (le paysan de « Pull Plant Idle » avait une taille nulle)
                if (model == null)
                {
                    notes.Add("Personnage « " + folder.Key + " » : aucun modèle avec un corps (sa peau et sa taille) dans son dossier.");
                    continue;
                }
                MixamoMaterials(model, notes);
                characters.Add((folder.Key, model, folder.Value.SelectMany(Clips).ToList()));
                // V2.12.3 : pas de Breathe ici, la liste garde des animations chargées (elles seraient détruites).
            }
            // Essai du 26 octobre 2026 : des buissons du MegaKit sortaient blancs (textures manquantes, ajoutées depuis) ; un modèle des packs
            // dont un matériau n'a pas de texture est réimporté, pour retrouver celles qui sont arrivées depuis.
            // Sous-lot V2.9.2 : pas les corps humains ni leurs bibliothèques d'animations (matériaux sans texture voulus : refaits par EdsHumans).
            // Sous-lot V2.11 : ni les scans de Fab (matériau fait par EdsWave5), ni les gestes de métier de Mixamo.
            foreach (string model in models.Where(p => !StyleRules.IsRealistic(p) && !animals.Contains(p) && !HumanFile(p) && !Wave5.IsTradeClip(p)
                && !p.StartsWith(Wave5.MegascansFolder, System.StringComparison.Ordinal) && Untextured(p)))
            {
                AssetDatabase.ImportAsset(model, ImportAssetOptions.ForceUpdate);
            }   // V2.12.3 : pas de Breathe ici, la liste des personnages garde des animations chargées

            // Le moulin de Sketchfab a ses ailes animées : animation « Legacy », jouée en boucle par le jeu.
            string mill = StyleRules.PropCandidates(models, StyleProp.Mill).FirstOrDefault();
            if (mill != null) Legacy(mill, false);

            if (!AssetDatabase.IsValidFolder(CatalogFolder)) AssetDatabase.CreateFolder(Root, "Resources");
            StyleCatalog catalog = AssetDatabase.LoadAssetAtPath<StyleCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<StyleCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            // V2.12.3 (essai de Damien du 9 novembre 2026) : le catalogue en cours de remplissage est marqué modifié tout de suite. Sinon un
            // déchargement des ressources inutilisées (Breathe) le détruisait avant SetDirty (MissingReferenceException, préparation
            // interrompue). Breathe n'est donc appelé qu'avant le chargement du catalogue.
            EditorUtility.SetDirty(catalog);
            catalog.Hero = Load(hero);
            catalog.Wolf = Load(wolf);
            catalog.Boar = Load(boar);
            catalog.Stag = Load(stag);
            catalog.Doe = Load(doe);
            catalog.Hare = Load(hare);
            catalog.Cat = Load(cat);
            catalog.Crow = Load(crow);
            catalog.Cow = Load(cow);
            catalog.Dog = Load(dog);
            catalog.Horse = Load(horse);
            catalog.Donkey = Load(donkey);
            catalog.Hen = Load(hen);
            catalog.Rooster = Load(rooster);
            catalog.Bear = Load(bear);
            catalog.Aurochs = Load(aurochs);   // V3.23
            // Sous-lot V2.9 : la rotation proposée pour un modèle connu (le sanglier de Hanabi_Map regarde de travers dans son fichier),
            // mise une seule fois : un réglage fait ensuite à la main est gardé.
            if (catalog.AnimalVersion < StyleCatalog.AnimalDefaults)
            {
                if (boar != null && StyleRules.ModelYaw(boar) != 0)
                {
                    catalog.BoarYaw = (float)StyleRules.ModelYaw(boar);
                    notes.Add("Sanglier : rotation de " + catalog.BoarYaw + "° (Boar Yaw) ; s'il marche de travers, la régler dans le catalogue.");
                }
                catalog.AnimalVersion = StyleCatalog.AnimalDefaults;
            }
            catalog.HeroClips = heroClips.SelectMany(Clips).ToArray();
            catalog.Trees = StyleRules.ForCatalog(models, StyleSlot.Tree, 8).Select(p => trees.TryGetValue(p, out string prefab) ? prefab : p).Select(Load)
                .Where(m => m != null).ToArray();
            // Essai réaliste 8 (point 3 de la demande de Damien du 28 octobre 2026) : prefabs des samples de Unity importés à la racine de
            // Assets (rochers de Viking Village, fougères, herbes et buissons du Book of the Dead, végétation du Terrain Sample) d'abord ;
            // ceux de Poly Haven complètent.
            List<string> prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Distinct().ToList();
            // Relecture indépendante : seuls les prefabs des exemples dont tous les matériaux se dessinent avec URP (pas une variante
            // faite pour HDRP, qui sortirait rose).
            List<string> samples = prefabs.Where(StyleRules.IsSample).Where(Renders).ToList();
            catalog.Rocks = StyleRules.MergeDecor(StyleRules.SampleDecor(samples, StyleSlot.Rock, 6), StyleRules.ForCatalog(models, StyleSlot.Rock, 6), 6)
                .Select(Load).Where(m => m != null).ToArray();
            catalog.Plants = StyleRules.MergeDecor(StyleRules.SampleDecor(samples, StyleSlot.Plant, 12), StyleRules.ForCatalog(models, StyleSlot.Plant, 16), 20)
                .Select(Load).Where(m => m != null).ToArray();
            catalog.Debris = StyleRules.ForCatalog(models, StyleSlot.Debris, 6).Select(Load).Where(m => m != null).ToArray();
            // Essai réaliste (demandes de Damien du 27 octobre 2026) : arbustes des haies, objets de la forge, ponton, herbe de l'Aube, moulin,
            // et le matériau de l'eau. L'échelle et la rotation réglées à la main sont gardées.
            catalog.Shrubs = StyleRules.MergeDecor(StyleRules.SampleDecor(samples, StyleSlot.Shrub, 4), StyleRules.ForCatalog(models, StyleSlot.Shrub, 6), 8)
                .Select(Load).Where(m => m != null).ToArray();
            int sampleDecor = new[] { StyleSlot.Rock, StyleSlot.Plant, StyleSlot.Shrub }.Sum(s => StyleRules.SampleDecor(samples, s, 99).Count);
            if (sampleDecor > 0) notes.Add("Décor des samples de Unity : " + StyleRules.SampleDecor(samples, StyleSlot.Rock, 6).Count + " rochers, "
                + StyleRules.SampleDecor(samples, StyleSlot.Plant, 12).Count + " plantes, " + StyleRules.SampleDecor(samples, StyleSlot.Shrub, 4).Count + " buissons.");
            catalog.Props = System.Enum.GetValues(typeof(StyleProp)).Cast<StyleProp>()
                .Select(kind =>
                {
                    PropLook old = (catalog.Props ?? new PropLook[0]).FirstOrDefault(o => o != null && o.Kind == kind);
                    return new PropLook
                    {
                        Kind = kind, Model = Load(StyleRules.PropCandidates(models, kind).FirstOrDefault()),
                        Scale = old != null && old.Scale > 0f ? old.Scale : 1f, Yaw = old != null ? old.Yaw : 0f,
                    };
                }).Where(p => p.Model != null).ToArray();
            catalog.Water = WaterMaterial(notes);
            // Essai réaliste 8 (point 3) : l'eau de lac des Production Ready Shaders, pour l'ordinateur.
            catalog.SampleWater = StyleRules.SampleWater(AssetDatabase.FindAssets("t:Material", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath)) is string lake
                ? AssetDatabase.LoadAssetAtPath<Material>(lake) : null;
            if (catalog.SampleWater != null) notes.Add("Eau du sample : " + catalog.SampleWater.name + " (ordinateur).");
            catalog.Grass = ShaderMaterial("EdS/Herbe", "Herbe", notes);
            // Les réglages faits à la main (hauteur, rotation) sont gardés d'une préparation à l'autre.
            catalog.Characters = characters.Select(c =>
            {
                CharacterLook old = (catalog.Characters ?? new CharacterLook[0]).FirstOrDefault(o => o != null && o.Id == c.Id);
                return new CharacterLook
                {
                    Id = c.Id, Model = Load(c.Model), Clips = c.Clips.ToArray(),
                    Height = old != null && old.Height > 0f ? old.Height : c.Id == "gardien" ? 2.7f : 1.8f, Yaw = old != null ? old.Yaw : 0f,
                };
            }).ToArray();
            catalog.Surfaces = new[] { StyleSurface.Stone, StyleSurface.Plaster, StyleSurface.Roof, StyleSurface.Wood, StyleSurface.Cobble, StyleSurface.Bark }
                .Select(kind =>
                {
                    SurfaceLook old = (catalog.Surfaces ?? new SurfaceLook[0]).FirstOrDefault(o => o != null && o.Kind == kind);
                    return new SurfaceLook
                    {
                        Kind = kind, Color = Texture2DAt(StyleRules.SurfaceTexture(textures, kind, false)),
                        Normal = Texture2DAt(StyleRules.SurfaceTexture(textures, kind, true)), Tile = old != null && old.Tile > 0.1f ? old.Tile : 2.5f,
                    };
                }).Where(l => l.Color != null).ToArray();
            // Sous-lot V2.12 : les sons médiévaux de Basic RPG Sounds (Asset Store, à la racine de Assets) en repli des sons choisis.
            List<string> storeSounds = AssetStore.MedievalSounds(AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath)).ToList();
            catalog.Hit = Sound(sounds, storeSounds, StyleSound.Hit);
            catalog.Block = Sound(sounds, storeSounds, StyleSound.Block);
            catalog.Parry = Sound(sounds, storeSounds, StyleSound.Parry);
            catalog.Death = Sound(sounds, storeSounds, StyleSound.Death);
            catalog.Potion = Sound(sounds, storeSounds, StyleSound.Potion);
            catalog.Gather = Sound(sounds, storeSounds, StyleSound.Gather);
            catalog.Craft = Sound(sounds, storeSounds, StyleSound.Craft);
            // Essai réaliste 7 : variantes des bruitages, musiques (dossier « Music ») et ambiances (dossier « Ambience »), importées pour
            // le téléphone et le PC modeste (V2.64 : sons placés dans le monde en mono).
            // Relecture de l'essai 7 : un seul passage d'import pour tous les sons (pas un par fichier).
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string path in sounds.Concat(storeSounds)) AudioImport(path);
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            catalog.SoundSets = System.Enum.GetValues(typeof(StyleSound)).Cast<StyleSound>()
                .Select(kind => new SoundSet { Kind = kind, Clips = AssetStore.PickSounds(sounds, storeSounds, kind, 6).Select(p => AssetDatabase.LoadAssetAtPath<AudioClip>(p)).Where(c => c != null).ToArray() })
                .Where(s => s.Clips.Length > 0).ToArray();
            catalog.Music = System.Enum.GetValues(typeof(StyleMusic)).Cast<StyleMusic>()
                .Select(kind => new MusicLook { Kind = kind, Clip = StyleRules.MusicFiles(sounds, kind).Select(p => AssetDatabase.LoadAssetAtPath<AudioClip>(p)).FirstOrDefault(c => c != null) })
                .Where(m => m.Clip != null).ToArray();
            catalog.Ambiences = System.Enum.GetValues(typeof(StyleAmbience)).Cast<StyleAmbience>()
                .Select(kind => new AmbienceLook { Kind = kind, Clip = StyleRules.AmbienceFiles(sounds, kind).Select(p => AssetDatabase.LoadAssetAtPath<AudioClip>(p)).FirstOrDefault(c => c != null) })
                .Where(a => a.Clip != null).ToArray();

            // Essai réaliste 8 (demande de Damien du 28 octobre 2026) : bâtiments de Sketchfab rangés par genre, mesurés une fois ici ;
            // terre battue des chemins et terre labourée des champs.
            catalog.Buildings = models.Where(p => TownModels.KindOfModel(p) != StyleBuilding.None).OrderBy(p => p, System.StringComparer.Ordinal)
                .Select(p => new BuildingLook { Kind = TownModels.KindOfModel(p), Model = Load(p), Size = Foot(Load(p)) })
                .Where(b => b.Model != null && b.Size.x > 0.01f && b.Size.y > 0.01f).ToArray();
            if (catalog.Buildings.Length > 0) notes.Add("Bâtiments de Sketchfab : " + catalog.Buildings.Length + " modèles (" + string.Join(", ",
                catalog.Buildings.GroupBy(b => b.Kind).Select(g => g.Key + " " + g.Count())) + ").");
            // V2.17 (décision de Damien du 9 novembre 2026 : « créer nous-mêmes les modèles 3D ») : bâtiments de l'atelier, chacun dédié à
            // son obstacle (« Assets/EdS/Modeles/Batiments/maison2/… »), ajoutés après ceux de Sketchfab.
            BuildingLook[] own = OwnBuildings(notes);
            if (own.Length > 0) catalog.Buildings = catalog.Buildings.Concat(own).ToArray();
            catalog.OwnDecor = OwnDecorPieces(notes);   // V2.25.2 : cailloux, touffe, accessoires de la carrière
            catalog.LotC = LotCPieces(notes);   // lot C (16 novembre 2026) : modèles Tripo reliés aux données (LotCModels)
            catalog.Caravans = CaravanPieces(notes);   // sous-lot V2.41.2 : modèles des caravanes (CaravanLooks), quand l'atelier les aura livrés
            catalog.Corruption = CorruptionPieces(notes);   // sous-lot V2.42.2 : modèles de la corruption (CorruptionLooks), quand l'atelier les aura livrés
            MinePieces(notes);   // chantier V2.47.2 : matières du kit de mine (Resources/Mines), kit fait le 22 novembre 2026
            CryptPieces(notes);   // chantier V2.48.2 : matières du kit de crypte (Resources/Crypte), kit fait le 22 novembre 2026
            DungeonCreaturePieces(notes);   // V3.18 : créatures des donjons (Resources/Donjons/Creatures), celles qui sont livrées
            VillagerPieces(notes);   // V3.24 : kit des villageois (Resources/Villageois) : avatar Humanoid et matière de chaque modèle
            GalleryPieces(notes);   // chantier V2.50b : matières du kit de galeries cristallines (Resources/Galeries), quand l'atelier l'aura livré
            SewerPieces(notes);   // chantier V2.49.2 : matières du kit d'égout (Resources/Egouts), quand l'atelier l'aura livré
            DrownedPieces(notes);   // chantier V2.50.1b : matières du kit de grotte noyée (Resources/Noyees), quand l'atelier l'aura livré
            LakePieces(notes);   // V3.15.2 : matières du kit du lac des Aubes et du feu de camp (Resources/Lac)
            HeroPieces(notes);   // V3.15.3 : matières du kit du héros (Resources/Heros : cape, masse, hache, marteau, rondache)
            CoteauxPieces(notes);   // V3.15.5 : matières du kit des coteaux, des hautes collines et de l'autel de l'Aube (Resources/Coteaux)
            EnversPieces(notes);   // chantier V2.51b : matières du kit de l'Envers (Resources/Envers)
            EnversLieuxPieces(notes);   // chantier V2.52b : kit des douze lieux de l'Envers et ses créatures (Resources/Envers2)
            AbbeyPieces(notes);   // V3.15.1 : matières du kit de l'abbaye en ruine (Resources/Abbaye)
            FortMinePieces(notes);   // V3.15.6 : matières du kit de la mine, du fort, des terres corrompues et des passages (Resources/FortMine)
            RatModel(notes);   // V2.49.2 : le rat animé de Tripo (Resources/Rats), sa marche en « Legacy » et sa matière
            CavePieces(notes);   // chantier V2.46 : matières du kit de grotte (Resources/Grotte, chargé par son nom en jeu)
            ValleyPieces(notes);   // V3.15.4 : matières du kit de la vallée, de la cascade et de la forêt (Resources/Vallee)
            IceFallPiece(notes);   // V3.23.17 : matière de la cascade de glace sculptée (Resources/Cascade)
            HomePieces(notes);   // V3.24.10 : matière des meubles de la maison à modèle propre (Resources/Maison : le Cadre des Vallons)
            catalog.Feasts = FeastPieces(notes);   // sous-lot F4 : modèles Tripo des fêtes d'Orsédia (FeastLooks)
            OwnTrees(catalog, notes);   // V2.25.4 : arbres de l'atelier (14 essences, LOD, imposteurs, saisons) et arbre millénaire
            // Intérieurs (demande de Damien du 28 octobre 2026 : « de beaux intérieurs bien détaillés ») : meubles et objets de Poly Haven
            // rangés dans « PolyHaven/Interieurs », reconnus par leur nom ; la rotation et l'échelle réglées à la main sont gardées.
            InteriorLook[] oldFurniture = catalog.Furniture ?? new InteriorLook[0];
            catalog.Furniture = models.Where(InteriorRules.IsInterior).Where(p => InteriorRules.PropOf(p) != InteriorProp.None).OrderBy(p => p, System.StringComparer.Ordinal)
                .Select(p =>
                {
                    InteriorLook old = oldFurniture.FirstOrDefault(o => o != null && o.Model != null && AssetDatabase.GetAssetPath(o.Model) == p);
                    return new InteriorLook
                    {
                        Kind = InteriorRules.PropOf(p), Model = Load(p), Yaw = old != null ? old.Yaw : (float)InteriorRules.DefaultYaw(InteriorRules.PropOf(p)),
                        Scale = old != null && old.Scale > 0f ? old.Scale : 1f,
                    };
                }).Where(f => f.Model != null).ToArray();
            // Sous-lot V2.12 : objets d'intérieur de l'Asset Store, en repli seulement (les sortes que les intérieurs de Damien n'ont pas).
            catalog.Furniture = EdsWave5.StoreFurniture(catalog.Furniture, oldFurniture, allPrefabs);
            if (catalog.Furniture.Length > 0) notes.Add("Intérieurs : " + catalog.Furniture.Length + " meubles et objets (" + string.Join(", ",
                catalog.Furniture.GroupBy(f => f.Kind).Select(g => g.Key + (g.Count() > 1 ? " ×" + g.Count() : ""))) + ").");
            // Essai réaliste 8 : effets de combat des packs de l'Asset Store importés à la racine de Assets (Matthew Guz, Hovl Studio,
            // Free Slash VFX), choisis par leur nom ; les réglages faits à la main (taille, rotation, durée) sont gardés.
            catalog.Vfx = System.Enum.GetValues(typeof(StyleVfx)).Cast<StyleVfx>()
                .Select(kind =>
                {
                    VfxLook old = (catalog.Vfx ?? new VfxLook[0]).FirstOrDefault(o => o != null && o.Kind == kind);
                    string path = StyleRules.VfxPrefab(prefabs, kind);
                    return new VfxLook
                    {
                        Kind = kind, Prefab = path != null ? AssetDatabase.LoadAssetAtPath<GameObject>(path) : null,
                        Scale = old != null && old.Scale > 0f ? old.Scale : 1f, Yaw = old != null ? old.Yaw : 0f,
                        Life = old != null && old.Life > 0.1f ? old.Life : 2.5f,
                    };
                }).Where(v => v.Prefab != null).ToArray();
            if (catalog.Vfx.Length > 0) notes.Add("Effets des packs : " + string.Join(", ", catalog.Vfx.Select(v => v.Kind + " (" + v.Prefab.name + ")")) + ".");
            int converted = UrpParticles(catalog.Vfx.Select(v => v.Prefab));
            if (converted > 0) notes.Add("Effets des packs : " + converted + " matériaux de particules passés au rendu URP (faits pour l'ancien rendu, ils sortaient roses).");
            catalog.RoadColor = Texture2DAt(StyleRules.GroundTexture(textures, StyleGround.Road, false));
            catalog.RoadNormal = Texture2DAt(StyleRules.GroundTexture(textures, StyleGround.Road, true));
            catalog.FieldColor = Texture2DAt(StyleRules.GroundTexture(textures, StyleGround.Field, false));
            catalog.FieldNormal = Texture2DAt(StyleRules.GroundTexture(textures, StyleGround.Field, true));
            // Essai réaliste 8 (point 3 : le terrain des samples) : herbe, terre et roche des couches de terrain du Terrain Sample d'abord,
            // sinon celles de Poly Haven (dossier « Ground »).
            List<string> layers = AssetDatabase.FindAssets("t:TerrainLayer", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Distinct().ToList();
            (catalog.SoilColor, catalog.SoilNormal) = Ground(textures, layers, StyleGround.Soil, notes);
            (catalog.RockColor, catalog.RockNormal) = Ground(textures, layers, StyleGround.Rock, notes);
            (catalog.GrassColor, catalog.GrassNormal) = Ground(textures, layers, StyleGround.Grass, notes);
            catalog.Sky = SkyMaterial(StyleRules.Sky(textures));
            if (catalog.AmbienceVersion < StyleCatalog.AmbienceDefaults)
            {
                catalog.ResetAmbience();
                notes.Add("Lumière et couleurs remises aux réglages de l'essai (version " + StyleCatalog.AmbienceDefaults + ").");
            }
            if (catalog.IndoorVersion < StyleCatalog.IndoorDefaults)
            {
                catalog.ResetIndoor();
                notes.Add("Lumière des intérieurs remise aux réglages de l'essai (version " + StyleCatalog.IndoorDefaults + ", V1.10 puis V2.13 : plus claire).");
            }
            catalog.Terrain = TerrainMaterial();
            // Sous-lot V2.9.2 (4e vague) : corps humains (Universal Base Characters, Universal Animation Library).
            string humans = EdsHumans.Prepare(models, textures, catalog, notes);
            // Sous-lot V2.11 (5e vague) : grand loup, Galeran, armes, Seuil, fournil, fêtes, gestes de métier, icônes de CraftPix.
            string wave5 = EdsWave5.Prepare(models, textures, catalog, notes);
            // Sous-lot V2.16 : personnages faits dans MakeHuman (Assets/Style/MakeHuman), s'il y en a.
            string made = EdsMakeHuman.Prepare(catalog, notes);
            // Sous-lot V2.12.7 (essai du 9 novembre 2026 : four et comptoir blancs, objets roses) : matières hors URP converties, matières
            // blanches texturées ou colorées, pour tout ce que le catalogue pose (EdsMaterialRepair).
            // V2.12.8 (essai de Claude du 9 novembre 2026, après-midi) : la réparation libère la mémoire tous les BreatheEvery modèles
            // (UnloadUnusedAssetsImmediate), ce qui décharge aussi le catalogue tenu ici (MissingReferenceException à SetDirty). Le catalogue est
            // donc enregistré avant, puis rechargé depuis le disque après.
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            string repaired = EdsMaterialRepair.Repair(catalog, notes);
            catalog = AssetDatabase.LoadAssetAtPath<StyleCatalog>(CatalogPath);
            if (catalog == null)
            {
                Debug.LogWarning("Essai de style : le catalogue " + CatalogPath + " est introuvable après la réparation des matières.");
                return false;
            }
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            PostProcessing(notes);
            catalog.PhonePipeline = RenderQuality(notes, catalog.SampleWater != null, out RenderPipelineAsset modest);
            catalog.ModestPipeline = modest;   // V2.53 : rendu du PC modeste
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();

            int found = new[] { catalog.Hit, catalog.Block, catalog.Parry, catalog.Death, catalog.Potion, catalog.Gather, catalog.Craft }.Count(c => c != null);
            int grounds = new[] { catalog.SoilColor, catalog.RockColor, catalog.GrassColor }.Count(t => t != null);
            // Sous-lot V2.9.3 : listes partagées avec le vérificateur d'essai (EssaiManifest).
            int voices = EssaiManifest.Voices.Count(k => catalog.Sound(k, 0) != null);
            int world = EssaiManifest.WorldSounds.Count(k => catalog.Sound(k, 0) != null);
            string report = "Héros : " + Name(hero) + " (" + catalog.HeroClips.Length + " animations à part)\nLoup : " + Name(wolf) + "\nSanglier : " + Name(boar)
                + "\nCerf : " + Name(stag) + ", biche : " + Name(doe) + ", lièvre : " + Name(hare) + ", chat : " + Name(cat)
                + "\nFerme : corbeau " + Name(crow) + ", vache " + Name(cow) + ", chien " + Name(dog) + ", cheval " + Name(horse)
                + "\nBasse-cour : âne " + Name(donkey) + ", poule " + Name(hen) + ", coq " + Name(rooster) + " ; ours : " + Name(bear)
                + "\n" + humans
                + "\n" + wave5
                + "\n" + made
                + "\n" + repaired
                + "\nVoix des bêtes, cloches et failles : " + voices + " sur " + EssaiManifest.Voices.Count + " (miaulement, ronron, hurlement, brame, lièvre, sanglier, tocsin, église, verre, miroir, bourdon)"
                + "\nPortail, pas, cris de la ferme, sabots et souffle des failles : " + world + " sur " + EssaiManifest.WorldSounds.Count
                + "\nArbres : " + catalog.Trees.Length + ", rochers : " + catalog.Rocks.Length + ", plantes : " + catalog.Plants.Length + ", bois mort : " + catalog.Debris.Length
                + "\nPersonnages : " + (catalog.Characters.Length == 0 ? "aucun" : string.Join(", ", catalog.Characters.Select(c => c.Id + " (" + c.Clips.Length + " animations)")))
                + "\nBâtiments : " + catalog.Surfaces.Length + " matières sur 6, arbustes des haies : " + catalog.Shrubs.Length
                + "\nObjets : " + (catalog.Props.Length == 0 ? "aucun" : string.Join(", ", catalog.Props.Select(p => PropName(p.Kind))))
                + "\nEau : " + (catalog.SampleWater != null ? "eau du sample (ordinateur)" : catalog.Water != null ? "vraie eau" : "eau simple") + ", herbe en brins : " + (catalog.Grass != null ? "oui" : "non")
                + ", rendu du téléphone : " + (catalog.PhonePipeline != null ? "oui" : "non")
                + ", rendu du PC modeste : " + (catalog.ModestPipeline != null ? "oui" : "non")
                + "\nSons : " + found + " sur 7, bruitages variés : " + catalog.SoundSets.Length + " sur " + System.Enum.GetValues(typeof(StyleSound)).Length
                + ", musiques : " + catalog.Music.Length + " sur 8, ambiances : " + catalog.Ambiences.Length + " sur 14"
                + "\nCiel : " + (catalog.Sky != null ? "oui" : "non") + ", sols : " + grounds + " sur 3"
                + (notes.Count > 0 ? "\n\n" + string.Join("\n", notes) : "")
                + "\n\n" + models.Count + " modèles, " + textures.Count + " textures et " + sounds.Count + " sons trouvés dans Assets/Style. Appuie sur Play."
                + "\nLumière, brume et couleurs se règlent pendant le jeu dans Assets/Style/Resources/StyleCatalog.";
            Debug.Log("Essai de style\n" + report);
            if (showReport) EditorUtility.DisplayDialog("Essai de style", report, "OK");
            return true;
        }

        /// <summary>Sous-lot V2.9.2 : un fichier des corps humains (corps, coiffure, bibliothèque d'animations, mannequin de Quaternius).</summary>
        private static bool HumanFile(string path) =>
            HumanLooks.BodyOf(path) != null || HumanLooks.HairOf(path) != null || HumanLooks.IsAnimationLibrary(path)
            || HumanWardrobe.IsWardrobePath(path)   // sous-lot V2.9.4 : les vêtements (matériaux refaits par EdsHumans)
            || StyleRules.Key(Path.GetFileNameWithoutExtension(path)).StartsWith("ual", System.StringComparison.Ordinal)
            || StyleRules.Key(Path.GetFileNameWithoutExtension(path)).StartsWith("mannequin", System.StringComparison.Ordinal);

        /// <summary>
        /// Animations « Legacy » (lues par le composant Animation), attente, marche et course en boucle. <paramref name="rename"/> : les
        /// animations prennent le nom du fichier (Mixamo les appelle toutes « mixamo.com »).
        /// </summary>
        internal static void Legacy(string path, bool rename)
        {
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) return;
            if (importer.animationType != ModelImporterAnimationType.Legacy || !importer.importAnimation)
            {
                importer.animationType = ModelImporterAnimationType.Legacy;
                importer.importAnimation = true;
                importer.SaveAndReimport();
            }
            ModelImporterClipAnimation[] clips = importer.clipAnimations != null && importer.clipAnimations.Length > 0
                ? importer.clipAnimations : importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;
            for (int i = 0; i < clips.Length; i++)
            {
                ModelImporterClipAnimation clip = clips[i];
                if (rename) clip.name = clips.Length == 1 ? StyleRules.ClipName(path) : StyleRules.ClipName(path) + " " + (i + 1);
                bool loop = StyleRules.Loops(clip.name);
                clip.loopTime = loop;
                clip.wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever;
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        /// <summary>
        /// Sous-lot V2.9 : une bête livrée avec sa texture à côté d'elle, d'un autre nom que celui de sa matière (« Rabbit_Pneshik_tex.png »
        /// pour la matière « Color_Forest » du lièvre) : un matériau URP Lit fait de cette texture (dans <c>Generated</c>) remplace ses
        /// matières. Seule une texture dont le nom commence par celui du modèle compte (le sanglier et le chat, rangés au même endroit,
        /// gardent leurs couleurs). Sans elle, rien ne change.
        /// </summary>
        private static void AnimalMaterial(string modelPath, List<string> notes)
        {
            if (!(AssetImporter.GetAtPath(modelPath) is ModelImporter importer)) return;
            string folder = Path.GetDirectoryName(modelPath).Replace('\\', '/');
            string stem = StyleRules.Key(Path.GetFileNameWithoutExtension(modelPath));
            string color = AssetDatabase.FindAssets("t:Texture2D", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .Where(p => Path.GetDirectoryName(p).Replace('\\', '/') == folder && StyleRules.IsColorMap(p)
                    && StyleRules.Key(Path.GetFileNameWithoutExtension(p)).StartsWith(stem, System.StringComparison.Ordinal))
                .OrderBy(p => p, System.StringComparer.Ordinal).FirstOrDefault();
            if (color == null)
            {
                // Une préparation d'avant V2.9 a pu relier ses matières à celles de Poly Haven (la texture du lièvre posée sur le sanglier) :
                // ces liens vers « Generated » sont retirés, la bête retrouve ses couleurs.
                List<AssetImporter.SourceAssetIdentifier> stale = importer.GetExternalObjectMap()
                    .Where(pair => pair.Value is Material && AssetDatabase.GetAssetPath(pair.Value).StartsWith(Generated + "/", System.StringComparison.Ordinal))
                    .Select(pair => pair.Key).ToList();
                foreach (AssetImporter.SourceAssetIdentifier key in stale) importer.RemoveRemap(key);
                if (stale.Count > 0)
                {
                    importer.SaveAndReimport();
                    notes.Add(Path.GetFileName(modelPath) + " : couleurs d'origine rendues (" + stale.Count + " matières).");
                }
                return;
            }
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            List<Material> embedded = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Material>().ToList();
            if (lit == null || embedded.Count == 0) return;
            string path = Generated + "/" + Path.GetFileNameWithoutExtension(modelPath) + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(lit);
                AssetDatabase.CreateAsset(material, path);
            }
            Configure(material, lit, null, 0f, Texture2DAt(color), null, false);
            foreach (Material m in embedded) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(m), material);
            importer.SaveAndReimport();
            notes.Add(Path.GetFileName(modelPath) + " : texture " + Path.GetFileName(color) + ".");
        }

        /// <summary>Sous-lot V2.17 : dossier des bâtiments de l'atelier (modèles faits pour le projet par script Blender, suivis par git).</summary>
        public const string OwnBuildingsFolder = "Assets/EdS/Modeles/Batiments";

        /// <summary>
        /// Sous-lot V2.17 : bâtiments de l'atelier (<see cref="OwnBuildingsFolder"/>/&lt;obstacle&gt;/&lt;nom&gt;.fbx), chacun dédié à
        /// l'obstacle de son dossier (<see cref="TownModels.OwnBuildingOf"/>) et mesuré comme ceux de Sketchfab (<see cref="Foot"/>). Leur
        /// matière est préparée (<see cref="OwnMaterial"/>). Sans dossier : rien, sans erreur. Peut se relancer sans risque.
        /// </summary>
        private static BuildingLook[] OwnBuildings(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(OwnBuildingsFolder)) return new BuildingLook[0];
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { OwnBuildingsFolder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => TownModels.OwnBuildingOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            var result = new List<BuildingLook>();
            foreach (string path in paths)
            {
                string id = TownModels.OwnBuildingOf(path);
                if (TownModels.OwnPartOf(path) != null) continue;   // V2.25 : roue et eau du moulin, rattachées plus bas
                if (result.Any(b => b.Building == id))
                {
                    notes.Add("Atelier : « " + id + " » a plusieurs modèles ; seul " + Path.GetFileName(result.First(b => b.Building == id).Model.name) + " est pris.");
                    continue;
                }
                OwnMaterial(path, notes);
                GameObject model = Load(path);
                Vector2 size = Foot(model, out Vector3 offset);
                if (model == null || size.x <= 0.01f || size.y <= 0.01f)
                {
                    notes.Add("Atelier : " + Path.GetFileName(path) + " sans maillage mesurable, ignoré.");
                    continue;
                }
                // Revue Codex de la PR #136 : le pivot est au sol (convention de l'atelier) ; une pièce enterrée (le cul-de-four) ne relève
                // pas le bâtiment : il est posé à son pivot (SpaceView.PlaceModel), et la hauteur de sa cheminée se compte depuis le pivot.
                if (offset.y < -0.1f) notes.Add("Atelier : " + model.name + " descend de " + (-offset.y).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                    + " m sous son pivot (partie enterrée, cachée par le sol).");
                offset.y = 0f;
                result.Add(new BuildingLook { Kind = StyleBuilding.House, Model = model, Size = size, Building = id, Offset = offset });
            }
            // V2.25 : pièces animées rangées à côté d'un bâtiment (« moulin_roue.fbx », « moulin_eau.fbx ») : la roue prend la matière
            // du bâtiment (même atlas) ; l'eau garde la sienne, remplacée dans le jeu par une eau qui défile (SpaceView.OwnParts).
            foreach (string path in paths.Where(p => TownModels.OwnPartOf(p) != null))
            {
                string id = TownModels.OwnBuildingOf(path), part = TownModels.OwnPartOf(path);
                BuildingLook owner = result.FirstOrDefault(b => b.Building == id);
                if (owner == null)
                {
                    notes.Add("Atelier : " + Path.GetFileName(path) + " sans bâtiment dans son dossier, ignoré.");
                    continue;
                }
                if (part == "roue") OwnMaterial(path, notes, owner.Model.name);
                GameObject piece = Load(path);
                if (part == "roue") owner.Wheel = piece;
                else owner.Water = piece;
                notes.Add("Atelier : " + id + " : " + part + " (" + Path.GetFileName(path) + ").");
            }
            if (result.Count > 0) notes.Add("Bâtiments de l'atelier : " + string.Join(", ", result.Select(b => b.Building + " (" + b.Model.name + ", "
                + b.Size.x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " × "
                + b.Size.y.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " m)")) + ".");
            return result.ToArray();
        }

        /// <summary>V2.25.2 : dossier des petits décors de l'atelier (un dossier par groupe, un atlas « &lt;groupe&gt;_couleur » par groupe).</summary>
        public const string OwnDecorFolder = "Assets/EdS/Modeles/Decor";

        /// <summary>
        /// V2.25.2 : petits décors de l'atelier (<see cref="OwnDecorFolder"/>/&lt;groupe&gt;/&lt;groupe&gt;_&lt;pièce&gt;.fbx), la matière de leur
        /// groupe préparée (<see cref="OwnMaterial"/>) ; posés par le jeu (cailloux et touffes des pierres du Seuil, accessoires de la
        /// carrière). Sans dossier : rien, sans erreur.
        /// </summary>
        private static GameObject[] OwnDecorPieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(OwnDecorFolder)) return new GameObject[0];
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { OwnDecorFolder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => AtelierDecor.OwnDecorOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            var result = new List<GameObject>();
            foreach (string path in paths)
            {
                // V2.30.2 : une pièce du Bourg a son propre atlas (« bourg_f01_palissade_couleur ») ; les autres, celui de leur groupe.
                string own = Path.GetFileNameWithoutExtension(path);
                string folder = Path.GetDirectoryName(path).Replace('\\', '/');
                bool ownMaps = (AssetDatabase.FindAssets(own + "_couleur t:Texture2D", new[] { folder }) ?? new string[0]).Length > 0;
                OwnMaterial(path, notes, ownMaps ? null : AtelierDecor.OwnDecorOf(path));
                GameObject model = Load(path);
                if (model != null) result.Add(model);
            }
            if (result.Count > 0) notes.Add("Décor de l'atelier : " + string.Join(", ", result.Select(m => m.name)) + ".");
            return result.ToArray();
        }

        /// <summary>
        /// Lot C (16 novembre 2026) : modèles Tripo du lot C (<see cref="LotCModels.Folder"/>/&lt;catégorie&gt;/&lt;code&gt;/&lt;code&gt;.fbx),
        /// chacun avec sa matière (« &lt;code&gt;_couleur », « &lt;code&gt;_normale », <see cref="OwnMaterial"/>). Sans dossier : rien, sans erreur.
        /// </summary>
        private static GameObject[] LotCPieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(LotCModels.Folder)) return new GameObject[0];
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { LotCModels.Folder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => LotCModels.CodeOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            // Relecture de la PR #196 : seuls les modèles reliés aux données entrent au catalogue ; ceux en attente (Pending) ne sont ni
            // chargés ni emportés dans le jeu construit (mémoire du téléphone), ils restent dans le dossier jusqu'à leur donnée.
            int waiting = paths.RemoveAll(p => LotCModels.Find(LotCModels.CodeOf(p))?.Linked != true);
            var result = new List<GameObject>();
            foreach (string path in paths)
            {
                OwnMaterial(path, notes);
                GameObject model = Load(path);
                if (model != null) result.Add(model);
            }
            if (result.Count > 0 || waiting > 0) notes.Add("Lot C : " + result.Count + " modèles Tripo reliés aux données (" + waiting + " en attente, non chargés).");
            return result.ToArray();
        }

        /// <summary>
        /// Sous-lot F4 : modèles Tripo des fêtes d'Orsédia (<see cref="FeastLooks.Folder"/>/&lt;code&gt;/&lt;code&gt;.fbx), chacun avec sa matière
        /// (« &lt;code&gt;_couleur », « &lt;code&gt;_normale », <see cref="OwnMaterial"/>), comme ceux du lot C. Sans dossier : rien, sans erreur.
        /// </summary>
        /// <summary>Sous-lot V2.41.2 : modèles des caravanes rangés dans <see cref="CaravanLooks.Folder"/>, reconnus par leur nom.</summary>
        private static GameObject[] CaravanPieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(CaravanLooks.Folder)) return new GameObject[0];
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { CaravanLooks.Folder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => CaravanLooks.NameOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            var result = new List<GameObject>();
            foreach (string path in paths)
            {
                OwnMaterial(path, notes);
                GameObject model = Load(path);
                if (model != null) result.Add(model);
            }
            if (result.Count > 0) notes.Add("Caravanes : " + result.Count + " modèles (" + string.Join(", ", result.Select(m => m.name)) + ").");
            return result.ToArray();
        }

        /// <summary>Sous-lot V2.42.2 : modèles de la corruption rangés dans <see cref="CorruptionLooks.Folder"/>, reconnus par leur nom.</summary>
        private static GameObject[] CorruptionPieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(CorruptionLooks.Folder)) return new GameObject[0];
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { CorruptionLooks.Folder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => CorruptionLooks.NameOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            var result = new List<GameObject>();
            foreach (string path in paths)
            {
                OwnMaterial(path, notes);
                GameObject model = Load(path);
                if (model != null) result.Add(model);
            }
            if (result.Count > 0) notes.Add("Corruption : " + result.Count + " modèles (" + string.Join(", ", result.Select(m => m.name)) + ").");
            return result.ToArray();
        }

        /// <summary>
        /// Chantier V2.46 : le kit de grotte (<see cref="CaveLooks.AssetFolder"/>, reconnu par <see cref="CaveLooks.NameOf"/>) : chaque modèle
        /// reçoit sa matière (« &lt;nom&gt;_couleur », « &lt;nom&gt;_normale », <see cref="OwnMaterial"/>) ; le jeu le charge par son nom
        /// (<c>Resources.Load</c>), sans passer par le catalogue. Sans dossier : rien, sans erreur.
        /// </summary>
        private static void CavePieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(CaveLooks.AssetFolder)) return;
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { CaveLooks.AssetFolder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => CaveLooks.NameOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            foreach (string path in paths) OwnMaterial(path, notes);
            if (paths.Count > 0) notes.Add("Grotte : " + paths.Count + " modèles du kit (" + string.Join(", ", paths.Select(CaveLooks.NameOf)) + ").");
        }

        /// <summary>
        /// Chantier V2.47.2 : le kit de mine (<see cref="MineLooks.AssetFolder"/>, reconnu par <see cref="MineLooks.NameOf"/>) : même traitement
        /// que le kit de grotte (<see cref="CavePieces"/>). Sans dossier : rien, sans erreur.
        /// </summary>
        private static void MinePieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(MineLooks.AssetFolder)) return;
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { MineLooks.AssetFolder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => MineLooks.NameOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            foreach (string path in paths) OwnMaterial(path, notes);
            if (paths.Count > 0) notes.Add("Mine : " + paths.Count + " modèles du kit (" + string.Join(", ", paths.Select(MineLooks.NameOf)) + ").");
        }

        /// <summary>
        /// Chantier V2.48.2 : le kit de crypte (<see cref="CryptLooks.AssetFolder"/>, reconnu par <see cref="CryptLooks.NameOf"/>) : même
        /// traitement que les kits de grotte et de mine. Sans dossier (kit pas encore généré) : rien, sans erreur.
        /// </summary>
        private static void CryptPieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(CryptLooks.AssetFolder)) return;
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { CryptLooks.AssetFolder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => CryptLooks.NameOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            foreach (string path in paths) OwnMaterial(path, notes);
            if (paths.Count > 0) notes.Add("Crypte : " + paths.Count + " modèles du kit (" + string.Join(", ", paths.Select(CryptLooks.NameOf)) + ").");
        }

        /// <summary>
        /// V3.15.1 : le kit de l'abbaye en ruine des Vallons (<see cref="AbbeyLooks.AssetFolder"/>, reconnu par <see cref="AbbeyLooks.NameOf"/>) :
        /// même traitement que les kits de crypte et d'égout. Sans dossier : rien, sans erreur (l'abbaye garde son habit d'avant).
        /// </summary>
        private static void AbbeyPieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(AbbeyLooks.AssetFolder)) return;
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { AbbeyLooks.AssetFolder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => AbbeyLooks.NameOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            foreach (string path in paths) OwnMaterial(path, notes);
            if (paths.Count > 0) notes.Add("Abbaye : " + paths.Count + " modèles du kit (" + string.Join(", ", paths.Select(AbbeyLooks.NameOf)) + ").");
        }

        /// <summary>
        /// Chantier V2.50b : le kit de galeries cristallines (<see cref="GalleryLooks.AssetFolder"/>, reconnu par <see cref="GalleryLooks.NameOf"/>) :
        /// même traitement que les kits de grotte, de mine, de crypte et d'égout. Sans dossier (kit pas encore généré) : rien, sans erreur.
        /// </summary>
        private static void GalleryPieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(GalleryLooks.AssetFolder)) return;
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { GalleryLooks.AssetFolder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => GalleryLooks.NameOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            foreach (string path in paths) OwnMaterial(path, notes);
            if (paths.Count > 0) notes.Add("Galeries : " + paths.Count + " modèles du kit (" + string.Join(", ", paths.Select(GalleryLooks.NameOf)) + ").");
            // Décision de Damien du 26 novembre 2026 : les créatures de cristal animées (marche « Legacy », comme le rat), quand l'atelier les aura livrées.
            foreach (string creature in GalleryLooks.CreatureModels)
            {
                string path = GalleryLooks.CreatureAssetFolder + "/" + creature + ".fbx";
                if (!(AssetImporter.GetAtPath(path) is ModelImporter)) continue;
                if (GalleryLooks.CreatureWalks(creature)) Legacy(path, false);   // les trois depuis V2.55 (golem : marche et attente faites dans Blender)
                OwnMaterial(path, notes);
                notes.Add("Galeries : créature " + creature + (GalleryLooks.CreatureWalks(creature) ? " (marche « Legacy »)." : " (statique)."));
            }
        }

        /// <summary>
        /// Chantier V2.49.2 : le kit d'égout (<see cref="SewerLooks.AssetFolder"/>, reconnu par <see cref="SewerLooks.NameOf"/>) : même
        /// traitement que les kits de grotte, de mine et de crypte. Sans dossier (kit pas encore généré) : rien, sans erreur.
        /// </summary>
        private static void SewerPieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(SewerLooks.AssetFolder)) return;
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { SewerLooks.AssetFolder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => SewerLooks.NameOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            foreach (string path in paths) OwnMaterial(path, notes);
            if (paths.Count > 0) notes.Add("Égouts : " + paths.Count + " modèles du kit (" + string.Join(", ", paths.Select(SewerLooks.NameOf)) + ").");
        }

        /// <summary>
        /// V3.18 : les créatures des donjons livrées (<see cref="DungeonCreatures.AssetFolder"/>, au nom de <see cref="DungeonCreatures.Models"/>) :
        /// animations « Legacy » et matière faite de leurs textures, comme le rat et les créatures de cristal. Sans dossier : rien, sans erreur.
        /// </summary>
        private static void DungeonCreaturePieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(DungeonCreatures.AssetFolder)) return;
            foreach (string creature in DungeonCreatures.Models)
            {
                string path = DungeonCreatures.AssetFolder + "/" + creature + ".fbx";
                if (!(AssetImporter.GetAtPath(path) is ModelImporter)) continue;
                Legacy(path, false);   // ses prises (attente, marche, attaque, mort) jouées par le composant Animation, comme le rat
                OwnMaterial(path, notes);
                notes.Add("Donjons : créature " + creature + " (animations « Legacy »).");
            }
        }

        /// <summary>
        /// V3.24 (décision de Damien du 19 décembre 2026) : les dix modèles du kit des villageois (<see cref="VillagerKit.AssetFolder"/>) :
        /// import Humanoid (avatar fait d'après le modèle : squelette aux noms de Mixamo, pose de repos en T ; aucune animation importée, le
        /// jeu leur donne celles des corps humains), puis leur matière d'après leurs textures « _couleur » et « _normale ». Un modèle dont
        /// Unity ne fait pas un avatar Humanoid est signalé : ses habitants gardent le personnage de leur métier. Sans dossier : rien.
        /// </summary>
        private static void VillagerPieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(VillagerKit.AssetFolder)) return;
            var ready = new List<string>();
            foreach (string villager in VillagerKit.Models)
            {
                string path = VillagerKit.AssetFolder + "/" + villager + ".fbx";
                if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) continue;
                if (importer.animationType != ModelImporterAnimationType.Human || importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel
                    || importer.importAnimation)
                {
                    importer.animationType = ModelImporterAnimationType.Human;
                    importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    importer.importAnimation = false;
                    importer.SaveAndReimport();
                }
                OwnMaterial(path, notes);
                if (AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().Any(a => a != null && a.isValid && a.isHuman)) ready.Add(villager);
                else notes.Add("Villageois : " + villager + " : Unity n'a pas fait d'avatar Humanoid de son squelette ; ses habitants gardent le personnage de leur métier.");
            }
            if (ready.Count > 0) notes.Add("Villageois : " + ready.Count + " modèles du kit (avatar Humanoid, animations des corps humains) : " + string.Join(", ", ready) + ".");
        }

        /// <summary>
        /// Chantier V2.51b : le kit de l'Envers (<see cref="EnversLook.AssetFolder"/>, reconnu par <see cref="EnversLook.NameOf"/>) : même
        /// traitement que le kit de grotte noyée. Sans dossier : rien, sans erreur (formes simples en repli).
        /// </summary>
        private static void EnversPieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(EnversLook.AssetFolder)) return;
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { EnversLook.AssetFolder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => EnversLook.NameOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            foreach (string path in paths) OwnMaterial(path, notes);
            if (paths.Count > 0) notes.Add("Envers : " + paths.Count + " modèles du kit (" + string.Join(", ", paths.Select(EnversLook.NameOf)) + ").");
        }

        /// <summary>
        /// Chantier V2.52b : le kit des douze lieux de l'Envers (<see cref="EnversLieux.AssetFolder"/>, reconnu par <see cref="EnversLieux.NameOf"/>) :
        /// même traitement que le kit de l'Envers ; ses créatures (<see cref="EnversLieux.CreatureAssetFolder"/>) comme celles des galeries : le
        /// chien de cendre a sa marche « Legacy », le spectre aussi depuis V2.55 (bras et robe qui ondulent). Sans dossier : rien, sans erreur (formes simples en repli).
        /// </summary>
        private static void EnversLieuxPieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(EnversLieux.AssetFolder)) return;
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { EnversLieux.AssetFolder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => EnversLieux.NameOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            foreach (string path in paths) OwnMaterial(path, notes);
            if (paths.Count > 0) notes.Add("Envers des lieux : " + paths.Count + " modèles du kit (" + string.Join(", ", paths.Select(EnversLieux.NameOf)) + ").");
            foreach (string creature in EnversLieux.CreatureModels)
            {
                string path = EnversLieux.CreatureAssetFolder + "/" + creature + ".fbx";
                if (!(AssetImporter.GetAtPath(path) is ModelImporter)) continue;
                if (EnversLieux.CreatureWalks(creature)) Legacy(path, false);
                OwnMaterial(path, notes);
                notes.Add("Envers des lieux : créature " + creature + (EnversLieux.CreatureWalks(creature) ? " (marche « Legacy »)." : " (statique, flotte)."));
            }
        }

        /// <summary>
        /// Chantier V2.50.1b : le kit de grotte noyée (<see cref="DrownedLooks.AssetFolder"/>, reconnu par <see cref="DrownedLooks.NameOf"/>) :
        /// même traitement que le kit d'égout. Sans dossier (kit pas encore généré) : rien, sans erreur.
        /// </summary>
        private static void DrownedPieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(DrownedLooks.AssetFolder)) return;
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { DrownedLooks.AssetFolder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => DrownedLooks.NameOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            foreach (string path in paths) OwnMaterial(path, notes);
            if (paths.Count > 0) notes.Add("Grottes noyées : " + paths.Count + " modèles du kit (" + string.Join(", ", paths.Select(DrownedLooks.NameOf)) + ").");
        }

        /// <summary>
        /// V2.49.2 : le rat animé (<see cref="SewerLooks.RatAssetFolder"/>, modèle Tripo du 25 novembre 2026, rig quadrupède et marche) :
        /// animations « Legacy » (la marche en boucle, jouée par le composant Animation comme les bêtes des packs), puis sa matière. Sans
        /// dossier : rien, sans erreur (les rats gardent le loup).
        /// </summary>
        private static void RatModel(List<string> notes)
        {
            string path = SewerLooks.RatAssetFolder + "/" + SewerLooks.RatModel + ".fbx";
            if (!(AssetImporter.GetAtPath(path) is ModelImporter)) return;
            Legacy(path, false);
            OwnMaterial(path, notes);
            notes.Add("Rats : modèle animé " + SewerLooks.RatModel + " (marche « Legacy »).");
        }

        private static GameObject[] FeastPieces(List<string> notes)
        {
            if (!AssetDatabase.IsValidFolder(FeastLooks.Folder)) return new GameObject[0];
            List<string> paths = (AssetDatabase.FindAssets("t:Model", new[] { FeastLooks.Folder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => FeastLooks.CodeOf(p) != null).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            var result = new List<GameObject>();
            foreach (string path in paths)
            {
                OwnMaterial(path, notes);
                GameObject model = Load(path);
                if (model != null) result.Add(model);
            }
            if (result.Count > 0) notes.Add("Fêtes : " + result.Count + " modèles Tripo (décorations de l'étal du forain).");
            return result.ToArray();
        }

        /// <summary>
        /// Sous-lot V2.17 : matière d'un bâtiment de l'atelier : la texture « &lt;nom&gt;_normale » en Normal map, un matériau URP Lit
        /// « Generated/&lt;nom&gt;.mat » (couleur « &lt;nom&gt;_couleur », relief, brillant 0,15), et chaque matière du FBX (une seule
        /// convenue) remappée vers lui, puis réimport. Relancé, le matériau est mis à jour et le remap déjà en place n'est pas refait.
        /// </summary>
        private static void OwnMaterial(string modelPath, List<string> notes, string textures = null)
        {
            if (!(AssetImporter.GetAtPath(modelPath) is ModelImporter importer)) return;
            string folder = Path.GetDirectoryName(modelPath).Replace('\\', '/');
            // V2.25 : une pièce (la roue du moulin) prend les textures et le matériau du bâtiment (<paramref name="textures"/>).
            string name = textures ?? Path.GetFileNameWithoutExtension(modelPath);
            List<string> maps = (AssetDatabase.FindAssets("t:Texture2D", new[] { folder }) ?? new string[0]).Select(AssetDatabase.GUIDToAssetPath)
                .Distinct().ToList();
            string color = maps.FirstOrDefault(p => string.Equals(Path.GetFileNameWithoutExtension(p), name + "_couleur", System.StringComparison.OrdinalIgnoreCase));
            string normal = maps.FirstOrDefault(p => string.Equals(Path.GetFileNameWithoutExtension(p), name + "_normale", System.StringComparison.OrdinalIgnoreCase));
            // V2.25.2 : carte d'émission (fissures et éclats des pierres du Seuil), allumée par le jeu d'après la lumière du monde.
            string emission = maps.FirstOrDefault(p => string.Equals(Path.GetFileNameWithoutExtension(p), name + "_emission", System.StringComparison.OrdinalIgnoreCase));
            if (color == null) notes.Add("Atelier : " + name + "_couleur introuvable à côté de " + Path.GetFileName(modelPath) + ".");
            OwnTexture(color, false);
            OwnTexture(normal, true);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null)
            {
                notes.Add("Rendu URP absent : matière de " + name + " laissée telle quelle.");
                return;
            }
            string ownPath = Generated + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(ownPath);
            if (material == null)
            {
                material = new Material(lit);
                AssetDatabase.CreateAsset(material, ownPath);
            }
            Configure(material, lit, null, 0f, Texture2DAt(color), Texture2DAt(normal), false);
            if (emission != null)
            {
                OwnTexture(emission, false);
                material.SetTexture("_EmissionMap", Texture2DAt(emission));
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.white * (float)AtelierDecor.SeuilGlowDay);
                notes.Add(name + " : émission " + Path.GetFileName(emission) + ".");
            }
            // V2.30.2 (relecture indépendante) : les pièces du Bourg sont répétées par centaines (palissade, pavés, maisons) : instanciées.
            if (name.StartsWith("bourg_", System.StringComparison.Ordinal)) material.enableInstancing = true;
            // V2.25.2 : les brins de la touffe sont en double face.
            if (AtelierDecor.DoubleSided(name)) material.SetFloat("_Cull", 0f);
            // Matières encore dans le FBX (première préparation) ; celles déjà remappées n'y sont plus, et leur remap reste en place.
            List<Material> embedded = (AssetDatabase.LoadAllAssetsAtPath(modelPath) ?? new Object[0]).OfType<Material>()
                .Where(m => AssetDatabase.GetAssetPath(m) == modelPath).ToList();
            if (embedded.Count > 1) notes.Add("Atelier : " + name + " a " + embedded.Count + " matières (une seule convenue) ; toutes prennent " + name + ".mat.");
            bool changed = false;
            foreach (Material m in embedded)
            {
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(m), material);
                changed = true;
            }
            // Relance après un « Generated » vidé : un remap qui pointait vers un matériau disparu est refait vers le nouveau.
            var map = importer.GetExternalObjectMap();
            if (map != null)
                foreach (var pair in map.ToList())
                    if (pair.Value == null || pair.Value != material && pair.Value is Material)
                    {
                        importer.AddRemap(pair.Key, material);
                        changed = true;
                    }
            if (changed) importer.SaveAndReimport();
        }

        /// <summary>
        /// Sous-lot V2.17 : import d'une texture de l'atelier (albédo .jpg ou .png en 4096, relief .png en 2048) : la carte de relief en
        /// Normal map ; taille d'origine gardée (jusqu'à <see cref="OwnTextureSize"/>, réglée par fichier) : le mode « PC modeste » réduit
        /// déjà les textures en global. Ne réimporte que si un réglage change.
        /// </summary>
        private static void OwnTexture(string path, bool normalMap)
        {
            if (path == null || !(AssetImporter.GetAtPath(path) is TextureImporter importer)) return;
            bool changed = false;
            if (normalMap && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                changed = true;
            }
            if (importer.maxTextureSize < OwnTextureSize)
            {
                importer.maxTextureSize = OwnTextureSize;
                changed = true;
            }
            // Kit du Bourg (25 novembre 2026) : la texture palette (32 × 32 px, une case de 4 px par teinte) reste nette et entière :
            // filtrage point, sans mipmaps (elles mêleraient les cases voisines au loin), sans compression, bords serrés.
            if (Path.GetFileNameWithoutExtension(path) == BourgKit.Palette
                && (importer.filterMode != FilterMode.Point || importer.mipmapEnabled || importer.textureCompression != TextureImporterCompression.Uncompressed
                    || importer.wrapMode != TextureWrapMode.Clamp))
            {
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.wrapMode = TextureWrapMode.Clamp;
                changed = true;
            }
            if (changed) importer.SaveAndReimport();
        }

        /// <summary>Sous-lot V2.17 : taille d'import des textures de l'atelier (celle de l'albédo, 4096).</summary>
        public const int OwnTextureSize = 4096;

        /// <summary>
        /// Essai réaliste 8 : pied d'un modèle de bâtiment (m, le long de x et de z) à l'échelle 1 : une copie posée le temps de la mesurer.
        /// </summary>
        private static Vector2 Foot(GameObject model) => Foot(model, out _);

        /// <summary>Sous-lot V2.17 : pied et, dans <paramref name="offset"/>, centre (x, z) et bas (y) des contours du modèle à l'échelle 1.</summary>
        private static Vector2 Foot(GameObject model, out Vector3 offset)
        {
            offset = Vector3.zero;
            if (model == null) return Vector2.zero;
            var copy = (GameObject)Object.Instantiate(model);
            try
            {
                Renderer[] renderers = copy.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) return Vector2.zero;
                Bounds b = renderers[0].bounds;
                foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
                offset = new Vector3(b.center.x, b.min.y, b.center.z);
                return new Vector2(b.size.x, b.size.z);
            }
            finally
            {
                Object.DestroyImmediate(copy);
            }
        }

        /// <summary>
        /// Essai réaliste 8 (point 6) : prefab réaliste de <paramref name="slot"/> d'un pack (<see cref="StyleRules.PackAnimal"/>) dont tous
        /// les matériaux se dessinent avec URP ; le modèle qu'il habille passe en animations « Legacy » (le jeu les joue lui-même). Rend le
        /// chemin du prefab, ou null.
        /// </summary>
        private static string PackAnimal(List<string> prefabs, StyleSlot slot, List<string> notes)
        {
            string path = PackAnimalCandidate(prefabs, slot, out string model);
            if (path == null) return null;
            if (model == null)
            {
                notes.Add("Prefab " + Path.GetFileName(path) + " : aucun modèle animé derrière lui, il n'est pas pris.");
                return null;
            }
            Legacy(model, false);
            notes.Add((slot == StyleSlot.Wolf ? "Loup" : "Sanglier") + " réaliste du pack : " + Path.GetFileName(path) + " (animations de " + Path.GetFileName(model) + ").");
            return path;
        }

        /// <summary>
        /// Sous-lot V2.9.3 (partagé avec le vérificateur d'essai, sans rien modifier) : prefab de pack que la préparation regarde pour
        /// <paramref name="slot"/> (seulement ceux qui se dessinent avec URP, <see cref="Renders"/>) et le modèle animé derrière lui
        /// (<paramref name="animated"/>, null s'il n'y en a pas : le prefab n'est alors pas pris). Null sans prefab.
        /// </summary>
        internal static string PackAnimalCandidate(List<string> prefabs, StyleSlot slot, out string animated)
        {
            animated = null;
            string path = StyleRules.PackAnimal(prefabs.Where(Renders), slot);
            if (path == null) return null;
            string model = AnimatedModel(Load(path));
            animated = model;
            return path;
        }

        /// <summary>
        /// Revue Codex de la PR #65 : modèle importé (FBX) animé derrière <paramref name="prefab"/>. Le modèle n'est pas toujours la source
        /// directe de la racine : le prefab peut le garder en enfant, ou être une variante d'un autre prefab. Chaque objet de la hiérarchie
        /// remonte sa chaîne de sources (16 pas au plus) jusqu'à un fichier lu par un <see cref="ModelImporter"/> ; celui qui porte un
        /// maillage animé passe devant (<see cref="StyleRules.AnimatedModel"/>). Rend son chemin, ou null.
        /// </summary>
        private static string AnimatedModel(GameObject prefab)
        {
            if (prefab == null) return null;
            var models = new List<(string Path, bool Skinned)>();
            var seen = new HashSet<string>();
            foreach (Transform part in prefab.GetComponentsInChildren<Transform>(true))
            {
                GameObject source = part.gameObject;
                for (int step = 0; step < 16 && source != null; step++)
                {
                    source = PrefabUtility.GetCorrespondingObjectFromSource(source);
                    if (source == null) break;
                    string file = AssetDatabase.GetAssetPath(source);
                    if (string.IsNullOrEmpty(file) || !(AssetImporter.GetAtPath(file) is ModelImporter)) continue;
                    if (seen.Add(file)) models.Add((file, HasBody(source)));   // V2.75 : un maillage animé avec un vrai corps (le loup pris pour un modèle vide restait invisible)
                    break;
                }
            }
            return StyleRules.AnimatedModel(models);
        }

        /// <summary>
        /// Essai réaliste 8 : couleur et relief du sol <paramref name="ground"/> : ceux de la couche de terrain d'un sample
        /// (<see cref="StyleRules.SampleGround"/>), sinon les textures du dossier « Ground » (Poly Haven).
        /// </summary>
        private static (Texture2D Color, Texture2D Normal) Ground(List<string> textures, List<string> layers, StyleGround ground, List<string> notes)
        {
            if (StyleRules.SampleGround(layers, ground) is string path && AssetDatabase.LoadAssetAtPath<TerrainLayer>(path) is TerrainLayer layer
                && layer.diffuseTexture != null)
            {
                notes.Add("Sol « " + ground + " » : couche " + Path.GetFileNameWithoutExtension(path) + " du sample.");
                return (layer.diffuseTexture, layer.normalMapTexture);
            }
            return (Texture2DAt(StyleRules.GroundTexture(textures, ground, false)), Texture2DAt(StyleRules.GroundTexture(textures, ground, true)));
        }

        /// <summary>
        /// Essai réaliste 8 : les effets de Hit Effects FREE et de Magic Effects FREE sont faits pour l'ancien rendu de Unity (shaders
        /// « Particles/Standard Unlit » et « Particles/Standard Surface ») et sortiraient roses avec URP. Les matériaux de leurs particules
        /// et de leurs traînées passent sur les shaders de particules d'URP, avec leur texture, leur couleur et leur mélange
        /// (<see cref="ParticleRules"/>), comme le convertisseur de Unity. Les Shader Graph de Free Slash VFX ne changent pas. Une deuxième
        /// préparation ne refait rien. Rend le nombre de matériaux convertis.
        /// </summary>
        private static int UrpParticles(IEnumerable<GameObject> prefabs)
        {
            var seen = new HashSet<Material>();
            int converted = 0;
            foreach (GameObject prefab in prefabs.Where(p => p != null))
                foreach (Renderer renderer in prefab.GetComponentsInChildren<Renderer>(true))
                {
                    var materials = new List<Material>(renderer.sharedMaterials ?? new Material[0]);
                    if (renderer is ParticleSystemRenderer particles) materials.Add(particles.trailMaterial);
                    foreach (Material material in materials)
                    {
                        if (material == null || !seen.Add(material) || material.shader == null || !ParticleRules.IsBuiltInParticle(material.shader.name)) continue;
                        Shader urp = Shader.Find(ParticleRules.UrpShader(material.shader.name)) ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
                        if (urp == null) return converted;
                        ToUrpParticle(material, urp);
                        converted++;
                    }
                }
            if (converted > 0) AssetDatabase.SaveAssets();
            return converted;
        }

        /// <summary>
        /// Un matériau de particules de l'ancien rendu passé sur <paramref name="urp"/> : texture et couleur (« _MainTex », « _Color » ou
        /// « _TintColor » des anciens shaders, doublée comme eux), mode de mélange, mode de couleur, mélange des images d'une planche, faces
        /// dessinées (les deux pour les anciens shaders), relief et brillance des particules éclairées. Les
        /// particules douces et le fondu près de la caméra sont coupés (ils demandent la profondeur de l'image) ; une distorsion (l'air qui
        /// ondule, qui demande l'image opaque) devient invisible plutôt qu'un disque gris.
        /// </summary>
        private static void ToUrpParticle(Material m, Shader urp)
        {
            string old = m.shader.name;
            Texture main = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
            Vector2 scale = m.HasProperty("_MainTex") ? m.GetTextureScale("_MainTex") : new Vector2(1f, 1f);
            Vector2 offset = m.HasProperty("_MainTex") ? m.GetTextureOffset("_MainTex") : Vector2.zero;
            Color color = new Color(1f, 1f, 1f, 1f);
            if (m.HasProperty("_Color")) color = m.GetColor("_Color");
            else if (m.HasProperty("_TintColor"))
            {
                Color tint = m.GetColor("_TintColor");
                color = new Color(tint.r * 2f, tint.g * 2f, tint.b * 2f, Mathf.Min(1f, tint.a * 2f));
            }
            double mode = m.HasProperty("_Mode") ? m.GetFloat("_Mode") : ParticleRules.LegacyMode(old);
            double colorMode = m.HasProperty("_ColorMode") ? m.GetFloat("_ColorMode") : 0;
            bool flipbook = m.HasProperty("_FlipbookMode") && m.GetFloat("_FlipbookMode") > 0.5f;
            bool distortion = m.HasProperty("_DistortionEnabled") && m.GetFloat("_DistortionEnabled") > 0.5f;
            bool emission = m.HasProperty("_EmissionEnabled") && m.GetFloat("_EmissionEnabled") > 0.5f;
            Color glow = emission && m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : new Color(0f, 0f, 0f, 1f);
            // Relecture indépendante de l'essai 8 : les anciens shaders de particules dessinent les deux faces sans le noter dans le
            // matériau (pas de « _Cull ») ; URP n'en dessinerait qu'une. Relief et brillance des particules éclairées gardés.
            float cull = m.HasProperty("_Cull") ? m.GetFloat("_Cull") : 0f;
            bool bump = m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null;
            float smoothness = m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : 0.5f;

            m.shader = urp;
            m.shaderKeywords = new string[0];
            m.SetTexture("_BaseMap", main);
            m.SetTextureScale("_BaseMap", scale);
            m.SetTextureOffset("_BaseMap", offset);
            ParticleBlend blend = distortion ? ParticleRules.Transparent(0) : ParticleRules.Blend(mode);
            m.SetColor("_BaseColor", distortion ? new Color(0f, 0f, 0f, 0f) : color);
            m.SetFloat("_Surface", blend.Surface);
            m.SetFloat("_Blend", blend.Blend);
            m.SetFloat("_AlphaClip", blend.AlphaClip ? 1f : 0f);
            m.SetFloat("_SrcBlend", blend.Src);
            m.SetFloat("_DstBlend", blend.Dst);
            m.SetFloat("_SrcBlendAlpha", blend.SrcAlpha);
            m.SetFloat("_DstBlendAlpha", blend.DstAlpha);
            m.SetFloat("_ZWrite", blend.ZWrite ? 1f : 0f);
            m.SetFloat("_Cull", cull);
            m.SetFloat("_Smoothness", smoothness);
            if (bump) m.EnableKeyword("_NORMALMAP");
            m.SetOverrideTag("RenderType", blend.Surface == 1 ? "Transparent" : blend.AlphaClip ? "TransparentCutout" : "Opaque");
            if (blend.Surface == 1) m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (blend.Keyword != null) m.EnableKeyword(blend.Keyword);
            (string colorKeyword, float x, float y) = ParticleRules.ColorMode(colorMode);
            m.SetFloat("_ColorMode", (float)colorMode);
            if (colorKeyword != null)
            {
                m.EnableKeyword(colorKeyword);
                m.SetVector("_BaseColorAddSubDiff", new Vector4(x, y, 0f, 0f));
            }
            m.SetFloat("_FlipbookBlending", flipbook ? 1f : 0f);
            if (flipbook) m.EnableKeyword("_FLIPBOOKBLENDING_ON");
            m.SetFloat("_SoftParticlesEnabled", 0f);
            m.SetFloat("_CameraFadingEnabled", 0f);
            m.SetFloat("_DistortionEnabled", 0f);
            if (emission)
            {
                m.SetColor("_EmissionColor", glow);
                m.EnableKeyword("_EMISSION");
            }
            m.renderQueue = blend.Queue;
            EditorUtility.SetDirty(m);
        }

        /// <summary>
        /// Sous-lot V2.68 : le prefab porte un maillage animé avec des sommets et une hauteur d'au moins 5 cm (<see cref="StyleRules.HasBody"/>),
        /// pas un rendu vide : le modèle d'un personnage est le premier fichier de son dossier qui en a un.
        /// </summary>
        private static bool HasBody(GameObject prefab)
        {
            foreach (SkinnedMeshRenderer skin in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin.sharedMesh == null) continue;
                Vector3 size = skin.sharedMesh.bounds.size, scale = skin.transform.lossyScale;
                float longest = Mathf.Max(Mathf.Abs(size.x * scale.x), Mathf.Max(Mathf.Abs(size.y * scale.y), Mathf.Abs(size.z * scale.z)));
                if (StyleRules.HasBody(skin.sharedMesh.vertexCount, longest)) return true;
            }
            return false;
        }

        /// <summary>
        /// Essai réaliste 8 (relecture indépendante) : le prefab se dessine-t-il avec le rendu du projet (tous ses matériaux sur un shader
        /// d'URP) ? Une variante faite pour HDRP ou pour l'ancien rendu sortirait rose.
        /// </summary>
        internal static bool Renders(string path) =>
            Load(path) is GameObject prefab && prefab.GetComponentsInChildren<Renderer>(true).Length > 0
            && prefab.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials ?? new Material[0])
                .All(m => m != null && UrpShader(m.shader));

        /// <summary>
        /// Revue Codex de la PR #65 : <c>Shader.isSupported</c> ne dit que si la carte graphique sait le dessiner, pas si le rendu du projet
        /// (URP) le prend. Un shader va avec URP s'il en fait partie (« Universal Render Pipeline/… ») ou si l'un de ses sous-shaders est
        /// marqué pour lui (« RenderPipeline » = « UniversalPipeline » : Shader Graph et shaders des exemples faits pour URP). « Standard »
        /// de l'ancien rendu, ou un shader de HDRP, ne l'est pas.
        /// </summary>
        private static bool UrpShader(Shader shader)
        {
            if (IsUrp(shader)) return true;
            if (shader == null || !shader.isSupported) return false;
            var pipeline = new UnityEngine.Rendering.ShaderTagId("RenderPipeline");
            for (int i = 0; i < shader.subshaderCount; i++)
                if (shader.FindSubshaderTagValue(i, pipeline).name == "UniversalPipeline") return true;
            return false;
        }

        /// <summary>Animations d'un fichier (sans les aperçus de l'éditeur).</summary>
        private static IEnumerable<AnimationClip> Clips(string path) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__"));

        /// <summary>Réglage d'import d'une texture : cartes de relief en « Normal map », ciel sans mipmaps et sans répétition.</summary>
        private static void Texture(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) return;
            bool changed = false;
            if (StyleRules.IsNormalMap(path) && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                changed = true;
            }
            // Intérieurs : la carte de métal des objets de Poly Haven est une donnée (0 ou 1), pas une couleur.
            if (InteriorRules.IsInterior(path) && StyleRules.IsMetalMap(path) && importer.sRGBTexture)
            {
                importer.sRGBTexture = false;
                changed = true;
            }
            if (StyleRules.IsSky(path) && (importer.mipmapEnabled || importer.wrapMode != TextureWrapMode.Clamp))
            {
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                changed = true;
            }
            changed |= PlatformSizes(importer, StyleRules.IsSky(path));
            if (changed) importer.SaveAndReimport();
        }

        /// <summary>
        /// Essai réaliste 4 (demande de Damien du 27 octobre 2026 : « deux packs de textures, un pour le PC et un pour le téléphone ») : un
        /// seul fichier, pleine taille sur ordinateur (le ciel jusqu'à 8k, le reste jusqu'à 2k), réduit par Unity à la construction pour
        /// Android (1k, le ciel 2k). Rend vrai si un réglage a changé.
        /// </summary>
        private static bool PlatformSizes(TextureImporter importer, bool sky)
        {
            bool changed = false;
            int desktop = sky ? 8192 : 2048, phone = sky ? 2048 : 1024;
            if (importer.maxTextureSize < desktop)
            {
                importer.maxTextureSize = desktop;
                changed = true;
            }
            TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
            if (!android.overridden || android.maxTextureSize != phone)
            {
                android.overridden = true;
                android.maxTextureSize = phone;
                importer.SetPlatformTextureSettings(android);
                changed = true;
            }
            return changed;
        }

        /// <summary>
        /// Matériau URP d'un modèle de Poly Haven ou de Sketchfab, d'après ses textures (dossier du modèle : couleur, relief, transparence) ;
        /// l'herbe et les feuilles reçoivent leur transparence (couleur et alpha réunis dans une texture de <c>Generated</c>), vues des deux
        /// côtés. Un modèle à plusieurs matières (le ponton : planches et pieux ; les arbres : écorce et feuilles) reçoit un matériau par
        /// matière, fait des textures qui lui correspondent (<see cref="StyleRules.MaterialTexture"/>, <see cref="StyleRules.AlphaFor"/>).
        /// Essai réaliste 4 : avec <paramref name="wind"/> positif (arbres, arbustes, plantes), le matériau prend le shader « EdS/Feuillage »
        /// (vent, contre-jour), s'il se compile ; sinon URP Lit.
        /// </summary>
        private static void RealisticMaterial(string modelPath, float wind, List<string> notes)
        {
            if (!(AssetImporter.GetAtPath(modelPath) is ModelImporter importer)) return;
            string folder = Path.GetDirectoryName(modelPath).Replace('\\', '/');
            List<string> maps = AssetDatabase.FindAssets("t:Texture2D", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .Where(p => !StyleRules.IsSky(p)).OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            maps = StyleRules.Highest(maps).ToList();
            string color = maps.FirstOrDefault(StyleRules.IsColorMap);
            if (color == null) return;
            string normal = maps.FirstOrDefault(StyleRules.IsNormalMap);
            string alpha = StyleRules.AlphaFor(color, maps) ?? (maps.Count(StyleRules.IsAlphaMap) == 1 ? maps.First(StyleRules.IsAlphaMap) : null);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null)
            {
                notes.Add("Rendu URP absent : matériaux de Poly Haven laissés tels quels.");
                return;
            }
            Shader leaves = Shader.Find("EdS/Feuillage");
            string name = Path.GetFileNameWithoutExtension(modelPath);
            // Essai du 27 octobre 2026 : le ponton a deux matières (planches, pieux) ; chacune prend les textures à son nom.
            List<Material> embeddedMaterials = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Material>().ToList();
            if (embeddedMaterials.Count > 1)
            {
                // Revue Codex de la PR #58 (2e tour) : la carte de transparence du modèle (toiles du moulin) découpe aussi les matières qui
                // prennent sa texture de couleur ; couleur et alpha réunis une seule fois pour toutes.
                Texture2D cutout = null;
                // Sous-lot V2.12.6 (essai du 9 novembre 2026 : tonneaux tout blancs à la forge) : un modèle de Poly Haven à pièces
                // (« wooden_barrels_01_barrel01_diff_1k ») relie à chaque matière les cartes de la pièce à son nom (PieceTextures).
                IReadOnlyDictionary<string, StylePieceMaps> pieces = PieceTextures.Link(modelPath, embeddedMaterials.Select(m => m.name), maps);
                foreach (Material embedded in embeddedMaterials)
                {
                    pieces.TryGetValue(embedded.name, out StylePieceMaps piece);
                    string own = piece?.Color ?? StyleRules.MaterialTexture(embedded.name, maps, false) ?? color;
                    string ownNormal = piece?.Normal ?? StyleRules.MaterialTexture(embedded.name, maps, true) ?? (own == color ? normal : null);
                    if (pieces.Count > 0 && piece == null) notes.Add(name + " : matière « " + embedded.name + " » sans pièce à son nom (couleur du modèle).");
                    // Transparence de même racine (feuilles), sinon celle du modèle pour les matières qui prennent sa couleur (toiles du moulin).
                    string ownAlpha = StyleRules.AlphaFor(own, maps) ?? (own == color ? alpha : null);
                    string path = Generated + "/" + name + " " + embedded.name + ".mat";
                    Material part = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (part == null)
                    {
                        part = new Material(lit);
                        AssetDatabase.CreateAsset(part, path);
                    }
                    // Couleur et alpha du modèle réunis une seule fois pour toutes les matières qui les partagent.
                    Texture2D partMap;
                    if (ownAlpha == null) partMap = Texture2DAt(own);
                    else if (own == color && ownAlpha == alpha)
                    {
                        if (cutout == null) cutout = WithAlpha(color, alpha, Generated + "/" + name + "_couleur_alpha.png", notes);
                        partMap = cutout;
                    }
                    else partMap = WithAlpha(own, ownAlpha, Generated + "/" + name + " " + embedded.name + "_couleur_alpha.png", notes);
                    Configure(part, lit, leaves, wind, partMap, Texture2DAt(ownNormal), ownAlpha != null);
                    if (piece?.Metal != null) Metal(part, Texture2DAt(piece.Metal));
                    else if (InteriorRules.IsInterior(modelPath)) Metal(part, Texture2DAt(StyleRules.MetalFor(own, maps)));
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(embedded), part);
                }
                importer.SaveAndReimport();
                return;
            }
            // Deuxième préparation d'un modèle à plusieurs matières (déjà reliées à leurs matériaux) : seuls le shader et le vent changent.
            List<Material> parts = AssetDatabase.FindAssets("t:Material", new[] { Generated }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetFileName(p).StartsWith(name + " ", System.StringComparison.Ordinal)).Select(p => AssetDatabase.LoadAssetAtPath<Material>(p))
                .Where(m => m != null).ToList();
            if (embeddedMaterials.Count == 0 && parts.Count > 1)
            {
                // Sous-lot V2.12.6 : les matières d'un modèle à pièces déjà reliées avant la V2.12.6 (restées blanches) reprennent les cartes
                // de leur pièce (nom du matériau : « <modèle> <matière> »).
                IReadOnlyDictionary<string, StylePieceMaps> linked = PieceTextures.Link(modelPath,
                    parts.Select(m => Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(m)).Substring(name.Length + 1)), maps);
                foreach (Material part in parts)
                {
                    Texture2D partMap = part.GetTexture("_BaseMap") as Texture2D;
                    Texture2D partNormal = part.GetTexture("_BumpMap") as Texture2D;
                    bool cut = part.GetFloat("_Cutoff") > 0f && partMap != null
                        && AssetDatabase.GetAssetPath(partMap).StartsWith(Generated + "/", System.StringComparison.Ordinal);
                    if (linked.TryGetValue(Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(part)).Substring(name.Length + 1), out StylePieceMaps piece)
                        && !cut && piece.Color != null)
                    {
                        partMap = Texture2DAt(piece.Color) ?? partMap;
                        partNormal = Texture2DAt(piece.Normal) ?? partNormal;
                    }
                    Configure(part, lit, leaves, wind, partMap, partNormal, cut);
                    if (piece?.Metal != null) Metal(part, Texture2DAt(piece.Metal));
                }
                return;
            }
            string materialPath = Generated + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(lit);
                AssetDatabase.CreateAsset(material, materialPath);
            }
            Texture2D baseMap = alpha != null ? WithAlpha(color, alpha, Generated + "/" + name + "_couleur_alpha.png", notes) : Texture2DAt(color);
            Configure(material, lit, leaves, wind, baseMap, Texture2DAt(normal), alpha != null);
            if (InteriorRules.IsInterior(modelPath)) Metal(material, Texture2DAt(StyleRules.MetalFor(color, maps)));
            foreach (Material embedded in embeddedMaterials)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(embedded), material);
            importer.SaveAndReimport();
        }

        /// <summary>
        /// V2.12.2 (essai de Damien du 9 novembre 2026) : la première préparation après la vague 5 et les packs de l'Asset Store faisait
        /// tomber Unity à court de mémoire (« System out of memory », dans <see cref="RealisticMaterial"/>) : les textures lues (rendues
        /// lisibles) et les modèles chargés s'accumulaient. Toutes les <see cref="BreatheEvery"/> pièces préparées, ce qui n'est plus
        /// référencé est libéré.
        /// </summary>
        internal const int BreatheEvery = 12;

        internal static void Breathe(ref int count)
        {
            count++;
            if (count % BreatheEvery != 0) return;
            EditorUtility.UnloadUnusedAssetsImmediate();
            System.GC.Collect();
        }

        /// <summary>
        /// Réglage d'un matériau réaliste : URP Lit, ou « EdS/Feuillage » pour ce que le vent fait bouger (<paramref name="wind"/> positif,
        /// shader compilé). <paramref name="alpha"/> : transparence découpée, vue des deux côtés, feuilles qui frémissent.
        /// </summary>
        private static void Configure(Material material, Shader lit, Shader leaves, float wind, Texture2D baseMap, Texture2D normal, bool alpha)
        {
            bool foliage = wind > 0f && leaves != null && leaves.isSupported;
            Shader shader = foliage ? leaves : lit;
            if (material.shader != shader) material.shader = shader;
            material.SetTexture("_BaseMap", baseMap);
            material.SetTexture("_MainTex", baseMap);
            material.SetFloat("_Smoothness", 0.15f);
            if (normal != null)
            {
                material.SetTexture("_BumpMap", normal);
                material.EnableKeyword("_NORMALMAP");
            }
            if (foliage)
            {
                material.SetFloat("_Wind", wind);
                material.SetFloat("_Flutter", alpha ? 1f : 0f);
                material.SetFloat("_Cutoff", alpha ? 0.45f : 0f);
                material.enableInstancing = true;
                material.renderQueue = 2450;
            }
            else if (alpha)
            {
                material.SetFloat("_AlphaClip", 1f);
                material.SetFloat("_Cutoff", 0.45f);
                material.EnableKeyword("_ALPHATEST_ON");
                material.SetFloat("_Cull", 0f);
                material.renderQueue = 2450;
            }
            EditorUtility.SetDirty(material);
        }

        /// <summary>
        /// Intérieurs : la carte de métal de Poly Haven (laiton des gobelets et des chandeliers, ferrures des coffres) devient la carte
        /// métallique d'URP ; un peu plus de brillant. Sans carte, rien ne change.
        /// </summary>
        private static void Metal(Material material, Texture2D metal)
        {
            if (metal == null || !material.HasProperty("_MetallicGlossMap")) return;
            material.SetTexture("_MetallicGlossMap", metal);
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetFloat("_Smoothness", 0.35f);
            EditorUtility.SetDirty(material);
        }

        /// <summary>
        /// Matériaux d'un modèle de Mixamo (le paladin, les personnages) : textures sorties du fichier dans « Textures » à côté de lui, puis
        /// modèle réimporté pour que Unity les relie ; un matériau resté sans texture reçoit un matériau d'URP fait de celles qui portent son
        /// nom (<see cref="StyleRules.MaterialTexture"/>), dans <c>Generated</c>. Revue Codex de la PR #57 (2e tour) : un matériau texturé
        /// mais resté sur un shader hors d'URP (il serait rose) est refait aussi, avec ses propres textures.
        /// </summary>
        private static void MixamoMaterials(string modelPath, List<string> notes)
        {
            if (!(AssetImporter.GetAtPath(modelPath) is ModelImporter importer)) return;
            EmbeddedTextures(modelPath, notes);
            if (Untextured(modelPath)) AssetDatabase.ImportAsset(modelPath, ImportAssetOptions.ForceUpdate);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) return;
            List<Material> redo = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Material>().Where(m => !HasTexture(m) || !IsUrp(m.shader)).ToList();
            if (redo.Count == 0) return;
            string folder = Path.GetDirectoryName(modelPath).Replace('\\', '/');
            List<string> textures = AssetDatabase.FindAssets("t:Texture2D", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Distinct().ToList();
            bool changed = false;
            foreach (Material embedded in redo)
            {
                // Ses propres textures si Unity les a reliées, sinon celles qui portent son nom.
                Texture2D color = OwnTexture(embedded, "_BaseMap", "_MainTex");
                if (color == null && StyleRules.MaterialTexture(embedded.name, textures, false) is string named) color = Texture2DAt(named);
                if (color == null) continue;
                Texture2D normal = OwnTexture(embedded, "_BumpMap");
                if (normal == null && StyleRules.MaterialTexture(embedded.name, textures, true) is string namedNormal) normal = Texture2DAt(namedNormal);
                string path = Generated + "/" + Path.GetFileNameWithoutExtension(modelPath) + " " + embedded.name + ".mat";
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(lit);
                    AssetDatabase.CreateAsset(material, path);
                }
                material.SetTexture("_BaseMap", color);
                material.SetTexture("_MainTex", color);
                if (normal != null)
                {
                    material.SetTexture("_BumpMap", normal);
                    material.EnableKeyword("_NORMALMAP");
                }
                material.SetFloat("_Smoothness", 0.25f);
                EditorUtility.SetDirty(material);
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(embedded), material);
                changed = true;
            }
            if (changed)
            {
                importer.SaveAndReimport();
                notes.Add("Matériaux de " + Path.GetFileName(modelPath) + " refaits avec leurs textures.");
            }
        }

        /// <summary>Un matériau du modèle est-il sans texture de couleur ?</summary>
        private static bool Untextured(string modelPath) => AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Material>().Any(m => !HasTexture(m));

        /// <summary>Shader d'URP, compilé pour ce rendu (un matériau Standard importé serait rose).</summary>
        private static bool IsUrp(Shader shader) =>
            shader != null && shader.isSupported && shader.name.StartsWith("Universal Render Pipeline/", System.StringComparison.Ordinal);

        /// <summary>Première texture 2D posée sur l'une des propriétés du matériau, ou null.</summary>
        private static Texture2D OwnTexture(Material m, params string[] properties)
        {
            foreach (string property in properties)
                if (m.HasProperty(property) && m.GetTexture(property) is Texture2D texture) return texture;
            return null;
        }

        private static bool HasTexture(Material m) =>
            m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null || m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null;

        /// <summary>
        /// Textures rangées dans le fichier d'un modèle (Mixamo les y met) : sorties une fois dans un dossier « Textures » à côté de lui,
        /// réglées comme les autres (cartes de relief).
        /// </summary>
        private static void EmbeddedTextures(string modelPath, List<string> notes)
        {
            if (!(AssetImporter.GetAtPath(modelPath) is ModelImporter importer)) return;
            string parent = Path.GetDirectoryName(modelPath).Replace('\\', '/');
            string folder = parent + "/Textures";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(parent, "Textures");
            if (AssetDatabase.FindAssets("t:Texture2D", new[] { folder }).Length == 0 && importer.ExtractTextures(folder))
            {
                AssetDatabase.Refresh();
                notes.Add("Textures de " + Path.GetFileName(modelPath) + " sorties dans " + folder + ".");
            }
            foreach (string texture in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath)) Texture(texture);
        }

        /// <summary>Texture de couleur avec la transparence d'une autre (même taille), écrite en PNG ; la couleur seule sinon.</summary>
        /// <summary>V2.62 : recette de la couleur et transparence réunies (à changer si sa façon de faire change : elle est alors refaite).</summary>
        private const string WithAlphaRecipe = "couleur et transparence v1 (alpha = rouge de la transparence, Cutout, PlatformSizes)";

        private static Texture2D WithAlpha(string colorPath, string alphaPath, string target, List<string> notes)
        {
            // V2.62 : déjà réunie d'après ces deux textures : rien à relire (chaque lecture les rend lisibles puis non lisibles : réimports).
            if (EdsTextureFreshness.UpToDate(target, WithAlphaRecipe, colorPath, alphaPath))
            {
                Unreadable(colorPath);
                Unreadable(alphaPath);
                return Texture2DAt(target);
            }
            Readable(colorPath);
            Readable(alphaPath);
            Texture2D color = Texture2DAt(colorPath), alpha = Texture2DAt(alphaPath);
            if (color == null || alpha == null || color.width != alpha.width || color.height != alpha.height)
            {
                notes.Add("Transparence non réunie pour " + Path.GetFileName(colorPath) + " (tailles différentes).");
                Unreadable(colorPath);   // V2.62 : la couleur sert seule en jeu, sans copie lisible en mémoire
                Unreadable(alphaPath);
                return Texture2DAt(colorPath);
            }
            Color32[] rgb = color.GetPixels32(), a = alpha.GetPixels32();
            int width = color.width, height = color.height;   // V2.62 : lus avant le réimport des sources
            Unreadable(colorPath);   // V2.62 : pixels lus, plus de copie gardée en mémoire
            Unreadable(alphaPath);
            for (int i = 0; i < rgb.Length; i++) rgb[i].a = a[i].r;
            var merged = new Texture2D(width, height, TextureFormat.RGBA32, true);
            merged.SetPixels32(rgb);
            merged.Apply();
            File.WriteAllBytes(target, merged.EncodeToPNG());
            Object.DestroyImmediate(merged);
            AssetDatabase.ImportAsset(target);
            if (AssetImporter.GetAtPath(target) is TextureImporter importer)
            {
                Cutout(importer);
                PlatformSizes(importer, false);
                importer.SaveAndReimport();
            }
            EdsTextureFreshness.Keep(target, WithAlphaRecipe, colorPath, alphaPath);   // V2.62 : empreinte des sources
            return Texture2DAt(target);
        }

        private static void Readable(string path)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter importer && !importer.isReadable)
            {
                importer.isReadable = true;
                importer.SaveAndReimport();
            }
        }

        /// <summary>
        /// V2.62 (essai automatique du 29 novembre 2026 : Unity réserve 2,5 Go sur un PC de 4 Go) : une texture lisible garde une copie de
        /// ses pixels en mémoire vive, en plus de celle de la carte graphique. Une fois ses pixels lus par la préparation, elle redevient non
        /// lisible : le jeu ne lit jamais les pixels de ces textures.
        /// </summary>
        private static void Unreadable(string path)
        {
            if (path != null && AssetImporter.GetAtPath(path) is TextureImporter importer && importer.isReadable)
            {
                importer.isReadable = false;
                importer.SaveAndReimport();
            }
        }

        /// <summary>Matériau de ciel panoramique (image HDR en latitude-longitude), ou null sans ciel.</summary>
        private static Material SkyMaterial(string skyPath)
        {
            Texture2D sky = Texture2DAt(skyPath);
            Shader shader = Shader.Find("Skybox/Panoramic");
            if (sky == null || shader == null) return null;
            string path = Generated + "/Ciel.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_MainTex", sky);
            material.SetFloat("_Mapping", 1f);     // latitude-longitude
            material.SetFloat("_ImageType", 0f);   // 360 degrés
            material.SetFloat("_Exposure", 1f);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Matériau du terrain d'URP (emporté dans le jeu construit par le catalogue), ou null sans URP.</summary>
        private static Material TerrainMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if (shader == null) return null;
            string path = Generated + "/Terrain.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }

        /// <summary>
        /// Effets d'image d'URP (couleurs, halo) : le renderer créé par <see cref="EdsProjectSetup"/> les a coupés (pas de données
        /// d'effets) ; ils sont rebranchés sur les données livrées avec URP.
        /// </summary>
        private static void PostProcessing(List<string> notes)
        {
            PostProcessData data = AssetDatabase.LoadAssetAtPath<PostProcessData>(PostProcessDataPath);
            if (data == null)
            {
                string found = AssetDatabase.FindAssets("t:PostProcessData", new[] { "Packages/com.unity.render-pipelines.universal" })
                    .Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
                if (found != null) data = AssetDatabase.LoadAssetAtPath<PostProcessData>(found);
            }
            foreach (string path in AssetDatabase.FindAssets("t:UniversalRendererData", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                UniversalRendererData renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
                if (renderer == null || renderer.postProcessData != null) continue;
                if (data == null)
                {
                    notes.Add("Effets d'image d'URP introuvables : couleurs de l'image sans retouche.");
                    return;
                }
                renderer.postProcessData = data;
                EditorUtility.SetDirty(renderer);
                notes.Add("Effets d'image activés dans " + Path.GetFileName(path) + ".");
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Texture à transparence découpée (feuilles, herbes) : bords propres, et des réductions de loin (mipmaps) qui gardent la même part
        /// de feuillage au seuil du shader, pour que les arbres ne se dégarnissent pas au loin. Rend vrai si un réglage a changé.
        /// </summary>
        private static bool Cutout(TextureImporter importer)
        {
            if (importer.alphaIsTransparency && importer.mipMapsPreserveCoverage && Mathf.Approximately(importer.alphaTestReferenceValue, 0.45f)) return false;
            importer.alphaIsTransparency = true;
            importer.mipMapsPreserveCoverage = true;
            importer.alphaTestReferenceValue = 0.45f;
            return true;
        }

        /// <summary>Fichier rangé dans un dossier « Sketchfab ».</summary>
        private static bool IsSketchfab(string path) => ("/" + path.Replace('\\', '/').ToLowerInvariant()).Contains("/sketchfab/");

        /// <summary>
        /// Essai réaliste 4 : arbre de Sketchfab exporté par Tree It (FBX 6.1 sans matière : une texture posée sur chaque pièce). Un modèle
        /// préparé est enregistré dans <c>Generated</c> : chaque pièce y reçoit son matériau « EdS/Feuillage » (écorce, ou feuillage à
        /// transparence découpée qui frémit), d'après son nom (<see cref="StyleRules.PartTextures"/>). Rend son chemin, ou null.
        /// </summary>
        private static string TreePrefab(string modelPath, List<string> notes)
        {
            GameObject model = Load(modelPath);
            Shader lit = Shader.Find("Universal Render Pipeline/Lit"), leaves = Shader.Find("EdS/Feuillage");
            if (model == null || lit == null) return null;
            string folder = Path.GetDirectoryName(modelPath).Replace('\\', '/');
            List<string> maps = AssetDatabase.FindAssets("t:Texture2D", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Distinct().ToList();
            foreach (string map in maps.Where(m => StyleRules.IsFoliage(m) && StyleRules.IsColorMap(m)))
                if (AssetImporter.GetAtPath(map) is TextureImporter importer && Cutout(importer)) importer.SaveAndReimport();
            string name = Path.GetFileNameWithoutExtension(modelPath);
            GameObject instance = Object.Instantiate(model);
            int dressed = 0;
            foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>())
            {
                if (!(StyleRules.PartTextures(renderer.gameObject.name, maps) is (string color, string normal))) continue;
                bool foliage = StyleRules.IsFoliage(color);
                string path = Generated + "/" + name + " " + Path.GetFileNameWithoutExtension(color) + ".mat";
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(lit);
                    AssetDatabase.CreateAsset(material, path);
                }
                // Revue Codex de la PR #59 : une opacité fournie à part (« oak_leaf_alpha.png ») est réunie à la couleur, que le shader découpe.
                string alpha = StyleRules.AlphaFor(color, maps);
                Texture2D baseMap = alpha != null
                    ? WithAlpha(color, alpha, Generated + "/" + name + " " + Path.GetFileNameWithoutExtension(color) + "_couleur_alpha.png", notes)
                    : Texture2DAt(color);
                Configure(material, lit, leaves, 0.25f, baseMap, Texture2DAt(normal), foliage || alpha != null);
                renderer.sharedMaterials = Enumerable.Repeat(material, Mathf.Max(1, renderer.sharedMaterials.Length)).ToArray();
                dressed++;
            }
            string prefabPath = Generated + "/" + name + " (arbre).prefab";
            PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
            Object.DestroyImmediate(instance);
            notes.Add("Arbre " + Path.GetFileName(modelPath) + " : " + dressed + " pièces habillées.");
            return dressed > 0 ? prefabPath : null;
        }

        /// <summary>Fichier rangé dans un dossier « Mixamo » (héros, personnages, leurs animations).</summary>
        private static bool IsMixamo(string path) => ("/" + path.Replace('\\', '/').ToLowerInvariant()).Contains("/mixamo/");

        /// <summary>
        /// Matériau de la vraie eau (shader « EdS/Eau » du dossier du jeu), créé une fois dans <c>Generated/Eau.mat</c> : ses réglages
        /// (couleurs, vagues, reflet) se changent ensuite à la main et sont gardés. Null si le shader ne se compile pas (eau simple).
        /// </summary>
        private static Material WaterMaterial(List<string> notes)
        {
            Shader shader = Shader.Find("EdS/Eau");
            if (shader == null || !shader.isSupported)
            {
                notes.Add("Shader de l'eau « EdS/Eau » indisponible : eau simple.");
                return null;
            }
            string path = Generated + "/Eau.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader) material.shader = shader;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// Matériau d'un shader du jeu (« EdS/Herbe »), créé une fois dans <c>Generated</c> ; ses réglages faits à la main sont gardés. Null
        /// si le shader ne se compile pas.
        /// </summary>
        private static Material ShaderMaterial(string shaderName, string file, List<string> notes)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null || !shader.isSupported)
            {
                notes.Add("Shader « " + shaderName + " » indisponible.");
                return null;
            }
            string path = Generated + "/" + file + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader) material.shader = shader;
            // Essai réaliste 5 : quand Claude change les réglages par défaut du shader (version « _Reglages »), le matériau les reprend une
            // fois ; les réglages faits ensuite à la main sont gardés.
            if (material.HasProperty("_Reglages") && material.GetFloat("_Reglages") < ShaderSettingsVersion)
            {
                material.CopyPropertiesFromMaterial(new Material(shader));
                material.SetFloat("_Reglages", ShaderSettingsVersion);
                notes.Add("Réglages de « " + file + " » remis à ceux de l'essai (version " + ShaderSettingsVersion + ").");
            }
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Version des réglages par défaut des shaders du jeu (essai réaliste 5 : herbe plus claire, fleurs, plaques sèches).</summary>
        private const float ShaderSettingsVersion = 5f;

        /// <summary>
        /// Essai réaliste 4 (demande de Damien du 27 octobre 2026 : « le maximum de réalisme », réglages différents pour le PC et le
        /// téléphone) : le rendu du projet devient celui de l'ordinateur (ombres fines sur 90 m en quatre cascades, ombres douces, lissage
        /// des bords, occlusion ambiante de l'écran) ; un rendu léger est créé pour le téléphone dans <c>Generated</c> (ombres sur 35 m,
        /// deux cascades, sans occlusion), choisi par le jeu au lancement sur Android. Rend ce rendu léger, ou null sans URP.
        /// </summary>
        private static RenderPipelineAsset RenderQuality(List<string> notes, bool sceneTextures, out RenderPipelineAsset modest)
        {
            modest = null;
            var pipelines = new[] { GraphicsSettings.defaultRenderPipeline, QualitySettings.renderPipeline }.OfType<UniversalRenderPipelineAsset>().Distinct()
                .Where(p => !AssetDatabase.GetAssetPath(p).StartsWith(Generated + "/", System.StringComparison.Ordinal)).ToList();   // V2.53 : jamais les rendus légers
            if (pipelines.Count == 0)
            {
                notes.Add("Rendu URP absent : réglages de l'image laissés tels quels.");
                return null;
            }
            foreach (UniversalRenderPipelineAsset pipeline in pipelines)
                Tune(pipeline, PerfRules.Render(DeviceTier.Full), sceneTextures);
            if (sceneTextures) notes.Add("Rendu de l'ordinateur : image et profondeur de la scène gardées pour l'eau du sample (reflets, lit vu par transparence).");
            int ssao = 0;
            foreach (string path in AssetDatabase.FindAssets("t:UniversalRendererData", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => !p.StartsWith(Generated + "/", System.StringComparison.Ordinal)))
                if (AmbientOcclusion(AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path))) ssao++;
            notes.Add("Rendu de l'ordinateur : ombres fines et douces, bords lissés" + (ssao > 0 ? ", occlusion ambiante ajoutée." : "."));

            string rendererPath = Generated + "/EdS_Renderer_Telephone.asset", pipelinePath = Generated + "/EdS_URP_Telephone.asset";
            UniversalRendererData phoneRenderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (phoneRenderer == null)
            {
                phoneRenderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(phoneRenderer, rendererPath);
            }
            UniversalRenderPipelineAsset phone = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (phone == null)
            {
                phone = UniversalRenderPipelineAsset.Create(phoneRenderer);
                AssetDatabase.CreateAsset(phone, pipelinePath);
            }
            PostProcessData data = AssetDatabase.LoadAssetAtPath<PostProcessData>(PostProcessDataPath);
            if (data != null && phoneRenderer.postProcessData == null)
            {
                phoneRenderer.postProcessData = data;
                EditorUtility.SetDirty(phoneRenderer);
            }
            Tune(phone, PerfRules.Render(DeviceTier.Phone), false);
            // V2.53 (audit des performances) : rendu du PC modeste, sur le renderer du téléphone (sans occlusion de l'écran) ; il garde
            // l'image et la profondeur de la scène (eau, failles) et les huit lumières par objet (intérieurs).
            string modestPath = Generated + "/EdS_URP_Modeste.asset";
            UniversalRenderPipelineAsset light = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(modestPath);
            if (light == null)
            {
                light = UniversalRenderPipelineAsset.Create(phoneRenderer);
                AssetDatabase.CreateAsset(light, modestPath);
            }
            Inherit(light, pipelines[0]);   // relecture de la PR #265 : échelle de rendu, HDR, étalonnage du rendu du projet
            Tune(light, PerfRules.Render(DeviceTier.Modest), true);
            notes.Add("Rendu du PC modeste : ombres sur 50 m, deux cascades, dures, sans occlusion de l'écran (EdS_URP_Modeste).");
            modest = light;
            AssetDatabase.SaveAssets();
            return phone;
        }

        /// <summary>
        /// V2.53 (relecture de la PR #265) : réglages de l'image repris du rendu du projet par le rendu du PC modeste (sans écart visuel autre
        /// que les ombres, le lissage et l'occlusion). Un réglage absent de cette version d'URP est ignoré.
        /// </summary>
        public static readonly string[] InheritedSettings =
        {
            "m_RenderScale", "m_SupportsHDR", "m_HDRColorBufferPrecision", "m_ColorGradingMode", "m_ColorGradingLutSize", "m_UpscalingFilter",
            "m_VolumeFrameworkUpdateMode",
        };

        /// <summary>Copie <see cref="InheritedSettings"/> de <paramref name="source"/> dans <paramref name="target"/>.</summary>
        private static void Inherit(UniversalRenderPipelineAsset target, UniversalRenderPipelineAsset source)
        {
            if (target == null || source == null) return;
            var from = new SerializedObject(source);
            var to = new SerializedObject(target);
            foreach (string name in InheritedSettings)
            {
                SerializedProperty property = from.FindProperty(name);
                if (property != null && to.FindProperty(name) != null) to.CopyFromSerializedProperty(property);
            }
            to.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }

        /// <summary>
        /// Réglages d'ombres, de lissage et de lumières d'un rendu URP (champs absents de cette version d'URP : ignorés). Essai réaliste 8 :
        /// <paramref name="sceneTextures"/> garde l'image et la profondeur de la scène, que l'eau des Production Ready Shaders lit (sinon
        /// ces deux réglages restent tels quels).
        /// </summary>
        private static void Tune(UniversalRenderPipelineAsset pipeline, RenderProfile profile, bool sceneTextures)
        {
            // V2.53 : valeurs tirées de PerfRules.Render (pures, testées).
            float shadowDistance = profile.ShadowDistance;
            int cascades = profile.Cascades, shadowResolution = profile.ShadowResolution, msaa = profile.Msaa, lightsPerObject = profile.LightsPerObject;
            bool softShadows = profile.SoftShadows;
            var so = new SerializedObject(pipeline);
            void Set(string name, System.Action<SerializedProperty> apply)
            {
                SerializedProperty property = so.FindProperty(name);
                if (property != null) apply(property);
            }
            Set("m_ShadowDistance", p => p.floatValue = shadowDistance);
            Set("m_ShadowCascadeCount", p => p.intValue = cascades);
            Set("m_MainLightShadowmapResolution", p => p.intValue = shadowResolution);
            Set("m_MainLightShadowsSupported", p => p.boolValue = true);
            Set("m_SoftShadowsSupported", p => p.boolValue = softShadows);
            Set("m_SoftShadowQuality", p => p.intValue = softShadows ? 3 : 1);
            Set("m_MSAA", p => p.intValue = msaa);
            Set("m_SupportsHDR", p => p.boolValue = true);
            Set("m_AdditionalLightsRenderingMode", p => p.intValue = 1);   // LightRenderingMode.PerPixel (1 ; PerVertex vaut 2)
            // V1.10 (essai 10 : « intérieur trop sombre ») : URP n'éclaire chaque objet que par ses 4 lumières d'appoint les plus fortes ;
            // une pièce en a jusqu'à 7 (feu, bougies, lanternes, jour des fenêtres) et son sol et ses murs sont chacun un seul objet :
            // trois lumières sur sept ne les touchaient pas. Huit sur ordinateur (le plafond d'URP en rendu Forward), quatre sur téléphone.
            Set("m_AdditionalLightsPerObjectLimit", p => p.intValue = lightsPerObject);
            // Seulement mis, jamais retirés (d'autres réglages du projet peuvent s'en servir).
            if (sceneTextures)
            {
                Set("m_RequireDepthTexture", p => p.boolValue = true);
                Set("m_RequireOpaqueTexture", p => p.boolValue = true);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
        }

        /// <summary>
        /// Ajoute l'occlusion ambiante de l'écran d'URP (coins et pieds des objets assombris) au renderer, s'il ne l'a pas : comme le bouton
        /// « Add Renderer Feature » de l'inspecteur (la fonction et son identifiant dans la liste du renderer). Rend vrai si elle a été ajoutée.
        /// </summary>
        private static bool AmbientOcclusion(UniversalRendererData renderer)
        {
            if (renderer == null) return false;
            System.Type type = typeof(UniversalRendererData).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion");
            if (type == null || renderer.rendererFeatures.Any(f => f != null && f.GetType() == type)) return false;
            var feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type);
            feature.name = "ScreenSpaceAmbientOcclusion";
            AssetDatabase.AddObjectToAsset(feature, renderer);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);
            var so = new SerializedObject(renderer);
            SerializedProperty features = so.FindProperty("m_RendererFeatures"), map = so.FindProperty("m_RendererFeatureMap");
            if (features == null || map == null) return false;
            features.arraySize++;
            features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(renderer);
            AssetDatabase.SaveAssets();
            return true;
        }

        private static string PropName(StyleProp kind)
        {
            switch (kind)
            {
                case StyleProp.FirePit: return "foyer";
                case StyleProp.Hammer: return "marteau";
                case StyleProp.Crate: return "caisse";
                case StyleProp.Barrel: return "tonneau";
                case StyleProp.Anvil: return "enclume";
                case StyleProp.Bridge: return "ponton";
                case StyleProp.Herb: return "herbe de l'Aube";
                case StyleProp.Mill: return "moulin";
                default: return kind.ToString();
            }
        }

        private static GameObject Load(string path) => path != null ? AssetDatabase.LoadAssetAtPath<GameObject>(path) : null;

        private static Texture2D Texture2DAt(string path) => path != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(path) : null;

        /// <summary>
        /// Essai réaliste 7 : réglage d'import d'un son pour le téléphone. Sous-lot V2.64 : la règle est dans <see cref="StyleRules.SoundImportOf"/>
        /// (musiques lues en continu depuis le disque, ambiances et longs enregistrements compressés en mémoire, bruitages décompressés ;
        /// tout sauf musiques et nappes d'ambiance en mono). À appeler entre <c>StartAssetEditing</c> et <c>StopAssetEditing</c>.
        /// </summary>
        private static void AudioImport(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is AudioImporter importer)) return;
            SoundImport wanted = StyleRules.SoundImportOf(path);
            AudioClipLoadType load = wanted.Load == SoundLoad.Streamed ? AudioClipLoadType.Streaming
                : wanted.Load == SoundLoad.Compressed ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            // Un réglage propre au téléphone (Android) masquerait celui-ci : il est retiré.
            bool android = importer.ContainsSampleSettingsOverride("Android");
            if (android) importer.ClearSampleSettingOverride("Android");
            if (!android && settings.loadType == load && settings.compressionFormat == AudioCompressionFormat.Vorbis
                && settings.quality == wanted.Quality && importer.forceToMono == wanted.Mono) return;
            settings.loadType = load;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = wanted.Quality;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = wanted.Mono;
            importer.SaveAndReimport();
        }

        private static AudioClip Sound(List<string> sounds, List<string> store, StyleSound sound) =>
            AssetStore.PickSound(sounds, store, sound) is string path ? AssetDatabase.LoadAssetAtPath<AudioClip>(path) : null;

        private static string Name(string path) => path != null ? System.IO.Path.GetFileName(path) : "aucun (forme simple)";
    }
}
