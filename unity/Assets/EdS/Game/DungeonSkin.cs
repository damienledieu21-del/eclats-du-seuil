using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.28.0 : la peau des dessous (« EdS/Dessous ») : la matière d'un thème, ses images (calculées sur un fil de calcul, <see cref="DungeonImages"/>), les
    /// maillages de l'enveloppe (<see cref="DungeonShell"/>) prêts à poser, et ce que le shader lit à chaque image. Sans le shader, <see cref="On"/> est faux
    /// et l'ancienne boîte reste. Affichage seulement.
    /// </summary>
    internal static class DungeonSkin
    {
        internal const string ShaderName = "EdS/Dessous", MaterialName = "EdsDessous";

        /// <summary>
        /// Couche de l'enveloppe : sa lumière est cuite, les lumières fixes d'un dessous (lanternes, bougies, cristaux) l'ignorent et gardent leur place pour
        /// les objets et les personnages ; seules la lanterne du héros et les lumières qui bougent l'éclairent encore.
        /// </summary>
        internal const int Layer = 30;

        private static readonly int DessousId = Shader.PropertyToID("_EdsDessous"), DayId = Shader.PropertyToID("_EdsDessousJour"), BackId = Shader.PropertyToID("_EdsDessousFond");

        private static bool _known, _on;

        /// <summary>Le shader est-il là et pris par la carte graphique ? Lu une fois.</summary>
        internal static bool On
        {
            get
            {
                if (_known) return _on;
                _known = true;
                Material probe = StyleWorld.GameMaterial(MaterialName, ShaderName);
                _on = probe != null;
                if (probe != null) Object.Destroy(probe);
                else Debug.LogWarning("Dessous : shader « " + ShaderName + " » absent ou refusé par la carte graphique ; l'ancienne grotte reste.");
                return _on;
            }
        }

        // --- Calcul -----------------------------------------------------------------------------------------------------------------------------------

        /// <summary>Un morceau, déjà dans les types d'Unity : il ne reste qu'à le donner à un maillage.</summary>
        internal sealed class Piece
        {
            internal ShellPiece Source;
            internal Vector3[] Positions, Normals;
            internal Vector4[] Tangents, Uv0, Uv1, Uv2;
            internal Color32[] Colors;
        }

        /// <summary>L'enveloppe et ses morceaux, puis les images qui manquent : tout ce qui se calcule sans Unity.</summary>
        internal sealed class Made
        {
            internal DungeonShell Shell;
            internal List<Piece> Pieces;
            internal readonly List<(DungeonPicture Picture, byte[] Pixels)> Pictures = new List<(DungeonPicture, byte[])>();
        }

        /// <summary>Calcule l'enveloppe de <paramref name="plan"/> sur un fil de calcul (fil du jeu : l'appel seulement).</summary>
        internal static Task<Made> Prepare(DungeonPlan plan)
        {
            var wanted = new List<DungeonPicture>();
            foreach (DungeonPicture p in PicturesOf(DungeonStyle.Of(plan.Theme)))
                if (!wanted.Contains(p) && !(Textures.TryGetValue(p, out Texture2D known) && known != null)) wanted.Add(p);
            return Task.Run(() => Compute(plan, wanted));
        }

        /// <summary>Le même calcul, sur le fil de l'appel (fin forcée d'une construction).</summary>
        internal static Made Compute(DungeonPlan plan, IReadOnlyList<DungeonPicture> wanted)
        {
            var made = new Made { Shell = DungeonShell.Build(plan), Pieces = new List<Piece>() };
            foreach (ShellPiece s in made.Shell.Pieces)
            {
                int n = s.VertexCount;
                var p = new Piece
                {
                    Source = s, Positions = new Vector3[n], Normals = new Vector3[n], Tangents = new Vector4[n], Uv0 = new Vector4[n], Uv1 = new Vector4[n], Uv2 = new Vector4[n], Colors = new Color32[n],
                };
                for (int i = 0, a = 0, b = 0; i < n; i++, a += 3, b += 4)
                {
                    p.Positions[i] = new Vector3(s.Positions[a], s.Positions[a + 1], s.Positions[a + 2]);
                    p.Normals[i] = new Vector3(s.Normals[a], s.Normals[a + 1], s.Normals[a + 2]);
                    p.Tangents[i] = new Vector4(s.Tangents[b], s.Tangents[b + 1], s.Tangents[b + 2], s.Tangents[b + 3]);
                    p.Colors[i] = new Color32(s.Colors[b], s.Colors[b + 1], s.Colors[b + 2], s.Colors[b + 3]);
                    p.Uv0[i] = new Vector4(s.Uv0[b], s.Uv0[b + 1], s.Uv0[b + 2], s.Uv0[b + 3]);
                    p.Uv1[i] = new Vector4(s.Uv1[b], s.Uv1[b + 1], s.Uv1[b + 2], s.Uv1[b + 3]);
                    p.Uv2[i] = new Vector4(s.Uv2[b], s.Uv2[b + 1], s.Uv2[b + 2], s.Uv2[b + 3]);
                }
                made.Pieces.Add(p);
            }
            foreach (DungeonPicture picture in wanted) made.Pictures.Add((picture, DungeonImages.Pixels(picture)));
            return made;
        }

        internal static IEnumerable<DungeonPicture> PicturesOf(DungeonStyle style)
        {
            yield return style.Wall.Picture;
            yield return style.Floor.Picture;
            yield return DungeonStyle.Wood.Picture;
        }

        /// <summary>Le maillage d'un morceau (à son décor, qui le détruit).</summary>
        internal static Mesh MeshOf(Piece p)
        {
            var mesh = new Mesh();
            int n = p.Positions.Length;
            if (n > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(p.Positions, 0, n);
            mesh.SetNormals(p.Normals, 0, n);
            mesh.tangents = p.Tangents;
            mesh.SetColors(p.Colors, 0, n);
            mesh.SetUVs(0, p.Uv0, 0, n);
            mesh.SetUVs(1, p.Uv1, 0, n);
            mesh.SetUVs(2, p.Uv2, 0, n);
            mesh.SetTriangles(p.Source.Triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);   // plus de copie en mémoire vive
            return mesh;
        }

        // --- Images et matière --------------------------------------------------------------------------------------------------------------------------

        private static readonly Dictionary<DungeonPicture, Texture2D> Textures = new Dictionary<DungeonPicture, Texture2D>();

        /// <summary>Les images des deux derniers dessous (et le bois) sont gardées : l'étage d'à côté est souvent du même thème.</summary>
        private const int KeptPictures = 5;

        private static readonly List<DungeonPicture> Order = new List<DungeonPicture>();

        /// <summary>Pose une image calculée (fil du jeu).</summary>
        internal static void Upload(DungeonPicture picture, byte[] pixels)
        {
            if (Textures.TryGetValue(picture, out Texture2D known) && known != null) return;
            int side = DungeonImages.SideOf(picture);
            var texture = new Texture2D(side, side, TextureFormat.RGBA32, true, true)   // des nombres (espace Linéaire), pas des couleurs
            {
                name = "Dessous : " + picture, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 6, ignoreMipmapLimit = true,
            };
            texture.SetPixelData(pixels, 0);
            texture.Apply(true, true);
            Textures[picture] = texture;
        }

        private static Texture2D Use(DungeonPicture picture)
        {
            Order.Remove(picture);
            Order.Add(picture);
            return Textures.TryGetValue(picture, out Texture2D t) ? t : null;
        }

        /// <summary>Rend les images qu'aucun des deux derniers dessous n'emploie.</summary>
        private static void Trim()
        {
            while (Order.Count > KeptPictures)
            {
                if (Textures.TryGetValue(Order[0], out Texture2D old) && old != null) Object.Destroy(old);
                Textures.Remove(Order[0]);
                Order.RemoveAt(0);
            }
        }

        private static Vector4 Light((double R, double G, double B) screen, double w) =>
            new Vector4((float)LinearColor.ToLinear(screen.R), (float)LinearColor.ToLinear(screen.G), (float)LinearColor.ToLinear(screen.B), (float)w);

        /// <summary>La matière d'un thème (à son décor, qui la détruit) ; null : le shader manque.</summary>
        internal static Material MaterialOf(DungeonStyle style)
        {
            Material m = On ? StyleWorld.GameMaterial(MaterialName, ShaderName) : null;
            if (m == null) return null;
            m.name = "Enveloppe du dessous (" + style.Theme + ")";
            Matter(m, "_Bois", DungeonStyle.Wood);
            Matter(m, "_Paroi", style.Wall);
            Matter(m, "_Sol", style.Floor);
            Trim();
            m.SetVector("_Fer", Light(DungeonStyle.Iron, 0));
            m.SetVector("_Salissure", Light(style.Dirt, 0));
            m.SetVector("_Lueur", Light(style.Glow, 0) * (float)style.GlowPower);
            m.SetVector("_Genre", new Vector4((int)style.Theme, 0f, 0f, 0f));
            return m;
        }

        private static void Matter(Material m, string name, DungeonMatter matter)
        {
            Texture2D picture = Use(matter.Picture);
            if (picture != null) m.SetTexture(name, picture);
            m.SetVector(name + "Creux", Light(matter.Dark, 1 / matter.Meters));
            m.SetVector(name + "Plein", Light(matter.Light, matter.Relief));
            m.SetVector(name + "Marque", Light(matter.Mark, matter.Shine));
        }

        // --- À chaque image -----------------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Ce que le shader lit : la lumière cuite et son vacillement, le jour des portes (<paramref name="daylight"/>, 0 à 1), la lumière de fond. Dans le
        /// « Noir complet », la lumière cuite est presque éteinte : la lanterne du héros reste seule.
        /// </summary>
        internal static void Show(float daylight)
        {
            DungeonSettings tuned = DessousTuning.Current;
            float dark = StyleWorld.HeroicDark ? (float)DungeonSettings.HeroicDark : 1f;
            Shader.SetGlobalVector(DessousId, new Vector4(Of(tuned, 0) * dark, Of(tuned, 1), Of(tuned, 2), Time.time % 1000f));
            float day = Mathf.Clamp01(daylight) * Of(tuned, 3) * dark;
            (double r, double g, double b) = DungeonSettings.Daylight;
            Shader.SetGlobalVector(DayId, new Vector4((float)LinearColor.ToLinear(r) * day, (float)LinearColor.ToLinear(g) * day, (float)LinearColor.ToLinear(b) * day, Of(tuned, 4) * Mathf.Lerp(1f, dark, 0.7f)));
            Shader.SetGlobalVector(BackId, new Vector4(Of(tuned, 5), Of(tuned, 6), Of(tuned, 7), Of(tuned, 8)));
        }

        private static float Of(DungeonSettings tuned, int index) => (float)(tuned != null ? tuned.Of(index) : DungeonSettings.Game(index));
    }

    /// <summary>
    /// V3.28.0 : réglage en direct de l'enveloppe des dessous, dans l'éditeur seulement (console, script d'essai) ; rien n'est gardé, rien n'est lu dans le jeu
    /// construit. <c>DessousTuning.Set("lumiere", 1.3)</c>, <c>Reset("lumiere")</c>, <c>ResetAll()</c>, <c>Names()</c>.
    /// </summary>
    public static class DessousTuning
    {
        private static readonly DungeonSettings Values = new DungeonSettings();

        /// <summary>Les essais en cours ; null dans le jeu construit.</summary>
        internal static DungeonSettings Current => Application.isEditor ? Values : null;

        /// <summary>Remplace une valeur ; rend ce qui a été fait, ou pourquoi rien ne l'a été.</summary>
        public static string Set(string name, double value)
        {
            if (!Application.isEditor) return "Réglage réservé à l'éditeur.";
            return Values.Set(name, value) ? name + " = " + value.ToString("0.####", CultureInfo.InvariantCulture)
                : "Nom ou nombre refusé : " + name + ". Noms : " + string.Join(", ", DungeonSettings.Names) + ".";
        }

        /// <summary>Revient à la valeur du jeu pour ce nom.</summary>
        public static string Reset(string name) => Values.Reset(name) ? name + " : jeu" : "Nom inconnu : " + name;

        /// <summary>Revient à la valeur du jeu pour tout.</summary>
        public static string ResetAll()
        {
            Values.Clear();
            return "Dessous : réglages du jeu.";
        }

        /// <summary>Tous les noms, leur valeur en cours et celle du jeu.</summary>
        public static string Names()
        {
            var text = new StringBuilder("Dessous « " + (DungeonSkin.On ? DungeonSkin.ShaderName : "ancien") + " » : ");
            for (int i = 0; i < DungeonSettings.Names.Count; i++)
                text.Append('\n').Append(DungeonSettings.Names[i]).Append(" = ").Append(Values.Of(i).ToString("0.###", CultureInfo.InvariantCulture)).Append(" (jeu : ")
                    .Append(DungeonSettings.Game(i).ToString("0.###", CultureInfo.InvariantCulture)).Append(')');
            return text.ToString();
        }
    }
}
