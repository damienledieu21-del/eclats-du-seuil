namespace EdS.Game
{
    /// <summary>
    /// V2.90 (essai du 1er décembre 2026 : chaque entrée dans les Vallons recalculait le sol, 38 à 50 s sur le PC de Damien) : les grilles
    /// (hauteurs, mélange des textures) des deux derniers sols calculés, par clé (signature de la carte, aire, résolutions). Environ 24 Mo par
    /// sol sur PC. Une clé nulle n'est jamais gardée.
    /// </summary>
    public static class GroundCache
    {
        private const int Kept = 2;
        private static readonly string[] Keys = new string[Kept];
        private static readonly float[][,] Heights = new float[Kept][,];
        private static readonly float[][,,] Maps = new float[Kept][,,];
        private static int _next;

        public static bool TryGet(string key, out float[,] heights, out float[,,] maps)
        {
            for (int i = 0; key != null && i < Kept; i++)
                if (Keys[i] == key)
                {
                    heights = Heights[i];
                    maps = Maps[i];
                    return true;
                }
            heights = null;
            maps = null;
            return false;
        }

        /// <summary>Relecture indépendante de la PR #304 : oublie les sols gardés (fin de l'aventure, changement de qualité).</summary>
        public static void Clear()
        {
            for (int i = 0; i < Kept; i++)
            {
                Keys[i] = null;
                Heights[i] = null;
                Maps[i] = null;
            }
            StyleGrass.ClearCache();
        }

        public static void Keep(string key, float[,] heights, float[,,] maps)
        {
            if (key == null || heights == null || maps == null) return;
            Keys[_next] = key;
            Heights[_next] = heights;
            Maps[_next] = maps;
            _next = (_next + 1) % Kept;
        }
    }
}
