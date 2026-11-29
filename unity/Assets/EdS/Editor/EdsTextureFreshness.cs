using System.IO;
using System.Linq;
using EdS.Runtime;

namespace EdS.Game.Editor
{
    /// <summary>
    /// V2.62 : une texture faite par la préparation (peau claire, couleur et transparence réunies) est-elle à jour ? Oui si elle existe et
    /// que son empreinte (<see cref="TextureStamp"/> : recette, chemin, taille et date de chaque source), gardée à côté dans
    /// <c>&lt;texture&gt;.empreinte.txt</c>, est la même qu'aujourd'hui : la préparation n'a alors pas à relire les pixels des sources (les
    /// rendre lisibles puis non lisibles coûte deux réimports par texture). <see cref="Keep"/> l'écrit après avoir fait la texture.
    /// </summary>
    internal static class EdsTextureFreshness
    {
        public static bool UpToDate(string made, string recipe, params string[] sources)
        {
            string expected = Stamp(recipe, sources);
            if (expected == null || string.IsNullOrEmpty(made) || !File.Exists(made) || !File.Exists(StampPath(made))) return false;
            return TextureStamp.UpToDate(File.ReadAllText(StampPath(made)), expected);
        }

        public static void Keep(string made, string recipe, params string[] sources)
        {
            string stamp = Stamp(recipe, sources);
            if (stamp != null && !string.IsNullOrEmpty(made)) File.WriteAllText(StampPath(made), stamp);
        }

        private static string StampPath(string made) => made + ".empreinte.txt";

        private static string Stamp(string recipe, string[] sources)
        {
            if (sources == null || sources.Length == 0 || sources.Any(s => string.IsNullOrEmpty(s) || !File.Exists(s))) return null;
            return TextureStamp.Of(recipe, sources.Select(s => new TextureStamp.Source(s, new FileInfo(s).Length, File.GetLastWriteTimeUtc(s).Ticks)));
        }
    }
}
