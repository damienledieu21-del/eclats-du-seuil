using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.26.5 : le sol « EdS/Sol » du dehors, sur ordinateur : la matière du terrain peint et du terrain de la région, ses images (calculées au lancement sur un
    /// fil de calcul, <see cref="GroundImages"/>), le plan de la place pavée (<see cref="GroundPlan"/>) et ce que les shaders lisent à chaque image. Sans le
    /// shader ou sur téléphone, <see cref="On"/> est faux et l'ancien sol reste : terrain d'URP, pavés posés dessus, nappe de neige. Affichage seulement.
    /// </summary>
    internal static class GroundSkin
    {
        private static readonly int NoiseId = Shader.PropertyToID("_EdsSolBruit"), CobbleId = Shader.PropertyToID("_EdsSolPaves"), TrackId = Shader.PropertyToID("_EdsSolTraces"),
            GrassId = Shader.PropertyToID("_EdsSolHerbe"), ForcesId = Shader.PropertyToID("_EdsSolForces"), SnowId = Shader.PropertyToID("_EdsSolNeige"),
            WaterId = Shader.PropertyToID("_EdsSolEau"), PlanId = Shader.PropertyToID("_Plan"), PlanPlaceId = Shader.PropertyToID("_PlanPlace"),
            TerrainId = Shader.PropertyToID("_Terrain"), KindId = Shader.PropertyToID("_Genre"), SizesId = Shader.PropertyToID("_Tailles");

        private static Task<byte[][]> _images;
        private static readonly Texture2D[] Textures = new Texture2D[3];
        private static bool _known, _on;

        /// <summary>Le nouveau sol est-il en place dans cette partie ? Lu une fois (machine, shader).</summary>
        internal static bool On
        {
            get
            {
                if (_known) return _on;
                _known = true;
                DeviceTier tier = Application.isMobilePlatform ? DeviceTier.Phone : DeviceQuality.Tier;
                if (!GroundLooks.Wanted(tier)) return _on = false;
                Material probe = StyleWorld.GameMaterial(GroundLooks.MaterialName, GroundLooks.ShaderName);
                _on = probe != null;
                if (probe != null) Object.Destroy(probe);
                else Debug.LogWarning("Sol : shader « " + GroundLooks.ShaderName + " » absent ou refusé par la carte graphique ; l'ancien sol reste.");
                return _on;
            }
        }

        // --- Images -------------------------------------------------------------------------------------------------------------------------------

        /// <summary>Lance le calcul des images (une fois) ; sans effet quand l'ancien sol reste.</summary>
        internal static void Prepare()
        {
            if (_images == null && On) _images = Task.Run(() => new[] { GroundImages.Noise(), GroundImages.Cobbles(), GroundImages.Tracks() });
        }

        /// <summary>Pose une image calculée, si l'une attend : une par image de l'écran, pas de saccade.</summary>
        private static void Upload()
        {
            Prepare();
            if (_images == null || !_images.IsCompleted) return;
            for (int i = 0; i < Textures.Length; i++)
            {
                if (Textures[i] != null) continue;
                if (_images.Status != TaskStatus.RanToCompletion)
                {
                    Debug.LogException(_images.Exception);   // jamais vu : refait sur le fil du jeu
                    _images = Task.FromResult(new[] { GroundImages.Noise(), GroundImages.Cobbles(), GroundImages.Tracks() });
                }
                int side = i == 0 ? GroundImages.NoiseSide : i == 1 ? GroundImages.CobbleSide : GroundImages.TrackSide;
                Textures[i] = Picture(i == 0 ? "Sol : bruit" : i == 1 ? "Sol : pavés" : "Sol : traces", side, _images.Result[i], true, i == 1 ? 6 : 2);
                Shader.SetGlobalTexture(i == 0 ? NoiseId : i == 1 ? CobbleId : TrackId, Textures[i]);
                return;
            }
        }

        private static Texture2D Picture(string name, int side, byte[] pixels, bool repeated, int aniso)
        {
            var texture = new Texture2D(side, side, TextureFormat.RGBA32, repeated, true)   // des nombres (espace Linéaire), pas des couleurs
            {
                name = name, wrapMode = repeated ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, filterMode = repeated ? FilterMode.Trilinear : FilterMode.Bilinear,
                anisoLevel = aniso, ignoreMipmapLimit = true,
            };
            texture.SetPixelData(pixels, 0);
            texture.Apply(repeated, true);
            return texture;
        }

        // --- Plan de la place -----------------------------------------------------------------------------------------------------------------------

        private static readonly Dictionary<string, Task<GroundPlan>> Plans = new Dictionary<string, Task<GroundPlan>>(System.StringComparer.Ordinal);

        /// <summary>Le plan de la place pavée de <paramref name="map"/>, en calcul ou fait ; null sans rue pavée, sans carte ou avec l'ancien sol.</summary>
        internal static Task<GroundPlan> PlanOf(AdventureMap map)
        {
            if (map == null || !On) return null;
            AdventureMap whole = map.Whole;
            bool paved = false;
            foreach (StyleRoad road in map.Roads) paved |= road.Paved;
            if (!paved) return null;
            // Pas l'empreinte entière : elle suit les places dégagées des PNJ, qui changent avec l'heure et ne comptent pas dans le plan.
            string key = GroundPlan.KeyOf(whole);
            if (Plans.TryGetValue(key, out Task<GroundPlan> plan)) return plan;
            if (Plans.Count >= 4) Plans.Clear();   // deux zones et leurs reflets : au-delà, tout est refait à la demande
            return Plans[key] = Task.Run(() => GroundPlan.For(whole));
        }

        // --- Matières -------------------------------------------------------------------------------------------------------------------------------

        private static readonly string[] Pictures = { "_Terre", "_Roche", "_Herbe", "_Chemin", "_Champ" };

        /// <summary>La matière du terrain peint <paramref name="data"/>, de coin (<paramref name="x0"/>, <paramref name="z0"/>) ; à son propriétaire (<see cref="Release"/>).</summary>
        internal static Material Terrain(TerrainData data, IReadOnlyList<TerrainLayer> layers, float x0, float z0)
        {
            Material material = On ? StyleWorld.GameMaterial(GroundLooks.MaterialName, GroundLooks.ShaderName) : null;
            if (material == null) return null;
            material.name = "Sol";
            Prepare();
            for (int i = 0; i < Pictures.Length && i < layers.Count; i++)
            {
                if (layers[i].diffuseTexture != null) material.SetTexture(Pictures[i], layers[i].diffuseTexture);
                if (layers[i].normalMapTexture != null) material.SetTexture(Pictures[i] + "Relief", layers[i].normalMapTexture);
            }
            float Size(int i) => i < layers.Count ? layers[i].tileSize.x : 5f;
            material.SetVector(SizesId, new Vector4(Size(0), Size(2), Size(3), Size(4)));
            material.SetVector(TerrainId, new Vector4(data.size.x, data.size.z, x0, z0));
            material.SetVector(KindId, new Vector4(0f, layers.Count > 3 ? 1f : 0f, 0f, 0f));
            Bind(material, data);
            return material;
        }

        /// <summary>Donne à la matière la peinture du terrain (à refaire quand elle vient d'être posée).</summary>
        internal static void Bind(Material material, TerrainData data)
        {
            if (!Ours(material)) return;
            Texture2D[] paint = data.alphamapTextures;
            if (paint == null) return;
            if (paint.Length > 0 && paint[0] != null) material.SetTexture("_Melange", paint[0]);
            if (paint.Length > 1 && paint[1] != null) material.SetTexture("_Melange2", paint[1]);
        }

        /// <summary>Donne à la matière du terrain le plan de sa place (fil du jeu, une fois calculé).</summary>
        internal static void SetPlan(Material material, GroundPlan plan)
        {
            if (!Ours(material) || plan == null || material.GetVector(PlanPlaceId).w > 0.5f) return;
            Texture2D picture = Picture("Sol : plan de la place", GroundPlan.Side, plan.Pixels, false, 0);
            Owned[material] = picture;
            material.SetTexture(PlanId, picture);
            material.SetVector(PlanPlaceId, new Vector4((float)plan.X0, (float)plan.Z0, (float)(1 / plan.Size), 1f));
            Vector4 at = material.GetVector(TerrainId);   // le coin du terrain, puis son écart à celui du plan
            material.SetVector(TerrainId, new Vector4(at.x, at.y, (float)(at.z - plan.X0), (float)(at.w - plan.Z0)));
        }

        private static readonly Dictionary<Material, Texture2D> Owned = new Dictionary<Material, Texture2D>();

        /// <summary>La matière du terrain de la région, au loin (à son propriétaire) ; null : l'ancienne reste.</summary>
        internal static Material Far(StyleCatalog catalog)
        {
            if (catalog == null || catalog.GrassColor == null || !On) return null;
            Material material = StyleWorld.GameMaterial(GroundLooks.MaterialName, GroundLooks.ShaderName);
            if (material == null) return null;
            material.name = "Sol de la région";
            Prepare();
            material.SetTexture("_Herbe", catalog.GrassColor);
            if (catalog.GrassNormal != null) material.SetTexture("_HerbeRelief", catalog.GrassNormal);
            if (catalog.RockColor != null) material.SetTexture("_Roche", catalog.RockColor);
            if (catalog.RockNormal != null) material.SetTexture("_RocheRelief", catalog.RockNormal);
            material.SetVector(SizesId, new Vector4(catalog.GroundTile, catalog.GroundTile, catalog.GroundTile, catalog.GroundTile));
            material.SetVector(KindId, new Vector4(1f, 0f, 0f, 0f));
            return material;
        }

        internal static bool Ours(Material material) => material != null && material.shader != null && material.shader.name == GroundLooks.ShaderName;

        /// <summary>Rend une matière faite ici, et son plan.</summary>
        internal static void Release(Material material)
        {
            if (!Ours(material)) return;
            if (Owned.TryGetValue(material, out Texture2D plan))
            {
                Owned.Remove(material);
                if (plan != null) Object.Destroy(plan);
            }
            Object.Destroy(material);
        }

        // --- À chaque image -------------------------------------------------------------------------------------------------------------------------

        /// <summary>Teinte d'herbe d'origine du catalogue : à cette valeur, l'herbe garde les couleurs de SolTeinte.hlsl.</summary>
        private static readonly Color PlainGrass = new Color(0.66f, 0.86f, 0.58f);

        /// <summary>À chaque image dehors : pose les images calculées, puis ce que « EdS/Sol » et « EdS/Herbe » lisent.</summary>
        internal static void Show()
        {
            if (!On) return;
            Upload();
            GroundSettings tuned = SolTuning.Current;
            StyleCatalog catalog = StyleCatalog.Loaded;
            Color tint = catalog != null ? catalog.GrassTint : PlainGrass;
            float Hue(float now, float plain) => (float)(LinearColor.ToLinear(now) / LinearColor.ToLinear(plain));
            Shader.SetGlobalVector(GrassId, new Vector4(Hue(tint.r, PlainGrass.r) * Of(tuned, 1, 1f), Hue(tint.g, PlainGrass.g) * Of(tuned, 2, 1f), Hue(tint.b, PlainGrass.b) * Of(tuned, 3, 1f),
                Of(tuned, 0, 1f)));
            Shader.SetGlobalVector(ForcesId, new Vector4(Of(tuned, 4, 1f), Of(tuned, 5, 1f), Of(tuned, 6, 1f), Of(tuned, 7, 1f)));
            Shader.SetGlobalVector(SnowId, new Vector4(Of(tuned, 8, 1f), Of(tuned, 9, 1f), Of(tuned, 10, 1f), Of(tuned, 11, 1f)));
            WeatherLook weather = StyleWorld.Weather;
            Shader.SetGlobalVector(WaterId, new Vector4(Of(tuned, 12, Mathf.Clamp01((float)weather.Wetness)), Mathf.Clamp01((float)weather.Rain), Time.time % 1000f, 0f));
        }

        private static float Of(GroundSettings tuned, int index, float game) => tuned != null ? (float)tuned.Of(index, game) : game;
    }

    /// <summary>
    /// V3.26.5 : réglage du sol en direct, en mode Jeu dans l'éditeur (console, menu ou réflexion), comme <see cref="FacadeTuning"/> : sans effet dans le jeu
    /// construit. <c>SolTuning.Set("herbe.taches", 0.5)</c>, <c>SolTuning.Set("mouille", 1)</c> (sol trempé sans pluie), <c>SolTuning.ResetAll()</c>. Vu à l'image suivante.
    /// </summary>
    public static class SolTuning
    {
        private static readonly GroundSettings Values = new GroundSettings();

        /// <summary>Les essais en cours ; null dans le jeu construit.</summary>
        internal static GroundSettings Current => Application.isEditor ? Values : null;

        /// <summary>Remplace une valeur ; rend ce qui a été fait, ou pourquoi rien ne l'a été.</summary>
        public static string Set(string name, double value)
        {
            if (!Application.isEditor) return "Réglage réservé à l'éditeur.";
            return Values.Set(name, value) ? name + " = " + value.ToString("0.####", CultureInfo.InvariantCulture)
                : "Nom ou nombre refusé : " + name + ". Noms : " + string.Join(", ", GroundSettings.Names) + ".";
        }

        /// <summary>Revient à la valeur du jeu pour ce nom.</summary>
        public static string Reset(string name) => Values.Reset(name) ? name + " : jeu" : "Nom inconnu : " + name;

        /// <summary>Revient à la valeur du jeu pour tout.</summary>
        public static string ResetAll()
        {
            Values.Clear();
            return "Sol : réglages du jeu.";
        }

        /// <summary>Tous les noms, et ce que les shaders lisent à cette image.</summary>
        public static string Names()
        {
            var text = new StringBuilder("Sol « " + (GroundSkin.On ? GroundLooks.ShaderName : "ancien") + " » : ");
            text.Append(string.Join(", ", GroundSettings.Names));
            foreach (string name in new[] { "_EdsSolHerbe", "_EdsSolForces", "_EdsSolNeige", "_EdsSolEau" })
            {
                Vector4 v = Shader.GetGlobalVector(name);
                text.Append('\n').Append(name).Append(" : ").Append(Text(v.x)).Append(' ').Append(Text(v.y)).Append(' ').Append(Text(v.z)).Append(' ').Append(Text(v.w));
            }
            return text.ToString();
        }

        private static string Text(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
