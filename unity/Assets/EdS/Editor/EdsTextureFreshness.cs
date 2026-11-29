using System;
using System.IO;
using System.Linq;

namespace EdS.Game.Editor
{
    /// <summary>
    /// V2.62 : une texture faite par la préparation (peau claire, couleur et transparence réunies) est-elle à jour ? Oui si elle existe et
    /// n'est pas plus ancienne que chacune de ses sources : la préparation n'a alors pas à relire les pixels des sources (les rendre
    /// lisibles puis non lisibles coûte deux réimports par texture).
    /// </summary>
    internal static class EdsTextureFreshness
    {
        public static bool UpToDate(string made, params string[] sources)
        {
            if (string.IsNullOrEmpty(made) || !File.Exists(made) || sources == null || sources.Length == 0) return false;
            if (sources.Any(s => string.IsNullOrEmpty(s) || !File.Exists(s))) return false;
            DateTime at = File.GetLastWriteTimeUtc(made);
            return sources.All(s => File.GetLastWriteTimeUtc(s) <= at);
        }
    }
}
