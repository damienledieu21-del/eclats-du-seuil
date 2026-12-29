using System;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>Un ennemi à montrer sur la carte (en vue seulement : la carte ne montre pas ce que le Bastion ne voit pas).</summary>
    public struct MapEnemy
    {
        public float X, Z;
        public bool Boss;

        public MapEnemy(float x, float z, bool boss)
        {
            X = x;
            Z = z;
            Boss = boss;
        }
    }

    /// <summary>
    /// Essai réaliste 6 (essai de Damien du 27 octobre 2026 : « la mini Map […] ça fait vraiment schéma ») : texture de la carte peinte
    /// d'une zone (<see cref="MapPainter"/>), calculée hors de l'image en cours (tâche de fond : le jeu ne se fige pas) puis envoyée à la
    /// carte graphique ; partagée par la petite carte et la grande (L). Null tant qu'elle se calcule. Essai réaliste 6, étape 2 : l'ancienne
    /// carte en IMGUI (MiniMap, plan du cœur) est retirée ; une autre carte (nouvelle session, ou nouvelle aventure) refait l'image.
    /// </summary>
    public static class PaintedMap
    {
        /// <summary>
        /// Sous-lot V2.28c, relecture indépendante de la PR #166 : images gardées selon les règles du cœur (<see cref="MapImages"/>, testées) :
        /// l'aire entière en priorité, la fenêtre précédente montrée jusqu'à ce que la nouvelle soit prête, les calculs oubliés annulés.
        /// </summary>
        private static MapImages _images;

        private static int _painting;

        /// <summary>V3.11.2 : une image de la carte est en train de se peindre (relevé des saccades, <see cref="FrameProbe"/>).</summary>
        public static bool Painting => System.Threading.Volatile.Read(ref _painting) > 0;

        private static MapImages Images
        {
            get
            {
                if (_images == null)
                {
                    // V3.14.5 (essai complet du 10 décembre 2026, défaut 16 : petite carte noire pendant les minutes du calcul) : l'image d'une
                    // aire entière est relue du cache du jeu si elle y est (MapImageCache), sinon peinte puis gardée pour la fois suivante.
                    // Chemin et version lus ici, sur le fil du jeu (l'API de Unity n'est pas permise dans la tâche de fond).
                    string cache = System.IO.Path.Combine(Application.persistentDataPath, "cache", "cartes");
                    // Identifiant de la construction du jeu : une carte peinte par une autre construction (un autre peintre) n'est jamais relue.
                    // Dans l'éditeur (pas d'identifiant, le code change sans construction), pas de cache.
                    string version = Application.isEditor || string.IsNullOrEmpty(Application.buildGUID) ? null : Application.buildGUID;
                    // V3.10 (chantier des performances, défaut 6) : la carte se peint en priorité basse (LowPriority) : le rendu passe avant.
                    // V3.11.2 (défaut 8 de l'essai joué du 9 décembre 2026) : sur un seul fil, celui qui est en priorité basse (les fils du
                    // partage gardaient la priorité normale) ; Painting compte les calculs en cours, pour le relevé des saccades.
                    _images = new MapImages((map, width, height, cancel) =>
                    {
                        MapSeason season = _season;   // V3.27.1 : celle de la demande, lue sur le fil du jeu
                        return System.Threading.Tasks.Task.Run(() =>
                        {
                            byte[] Seasoned(byte[] painted)
                            {
                                // V3.27.1 : la teinte vient après la peinture et après le cache, qui gardent l'image sans saison : un centième de seconde.
                                if (map.Region != null && season.ByHeight)
                                {
                                    GroundRelief relief = GroundRelief.For(map.Whole);
                                    season.Apply(painted, map, width, height, MapPainter.Margin, (x, z) => relief.Height(x, z));
                                }
                                else season.Apply(painted, map, width, height, MapPainter.Margin);
                                return painted;
                            }
                            bool whole = version != null && ReferenceEquals(map.Whole, map);
                            string key = whole ? MapImageCache.Key(map, width, height, version) : null;
                            if (whole && MapImageCache.TryLoad(cache, key, width * height * 4, out byte[] kept)) return Seasoned(kept);
                            System.Threading.Interlocked.Increment(ref _painting);
                            try
                            {
                                byte[] pixels = LowPriority.Run(() => MapPainter.Paint(map, width, height, MapPainter.Margin, cancel, 1));
                                if (whole && !cancel.IsCancellationRequested) MapImageCache.Save(cache, key, pixels);
                                return Seasoned(pixels);
                            }
                            finally
                            {
                                System.Threading.Interlocked.Decrement(ref _painting);
                            }
                        }, cancel);
                    },
                        DeviceQuality.Tier == DeviceTier.Phone || DeviceQuality.Tier == DeviceTier.Modest ? 1024 : 2048);   // V2.80
                    _images.Evicted += e =>
                    {
                        if (e.Tag is Texture2D t) UnityEngine.Object.Destroy(t);
                    };
                }
                return _images;
            }
        }

        private static MapSeason _season;

        /// <summary>
        /// V3.27.1 (essai joué du 29 décembre 2026 : la petite carte vert vif sous la neige) : la saison du dehors. Les images ne sont refaites que si elle change
        /// (une saison, un cran de neige) ; celles d'avant restent montrées jusque-là.
        /// </summary>
        public static void Season(MapSeason season)
        {
            if (season.Equals(_season)) return;
            _season = season;
            _images?.Restyle();
        }

        /// <summary>Texture de l'image <paramref name="e"/>, faite une fois ses pixels prêts (puis les pixels sont libérés).</summary>
        private static Texture2D Texture(MapImages.Entry e)
        {
            if (e == null) return null;
            var before = e.Tag as Texture2D;
            if (before != null && e.Pixels == null) return before;   // V3.27.1 : ou celle d'avant, le temps que la nouvelle saison se teinte
            if (e.Error != null && !e.ErrorReported)
            {
                e.ErrorReported = true;   // V2.80 : le calcul de la carte a échoué ; sans cela, la carte restait noire sans un mot
                Debug.LogError("Carte peinte : le calcul a échoué : " + e.Error);
            }
            if (e.Pixels == null) return null;
            var texture = new Texture2D(e.Width, e.Height, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.LoadRawTextureData(e.Pixels);
            texture.Apply(false, true);   // relecture des Vallons agrandis : pas de copie de l'image gardée en mémoire
            Debug.Log("Carte peinte prête : " + e.Width + " x " + e.Height + " (à " + Time.realtimeSinceStartup.ToString("0") + " s)");
            e.Release(texture);
            if (before != null) UnityEngine.Object.Destroy(before);
            return texture;
        }

        /// <summary>Texture de la carte <paramref name="map"/>, ou null si elle n'est pas encore prête (la grande carte).</summary>
        public static Texture2D For(AdventureMap map)
        {
            if (map == null) return null;
            return Texture(Images.For(map));
        }

        /// <summary>V2.80 (relecture) : le calcul de la carte <paramref name="map"/> a échoué (l'image restera vide) : la carte le dit.</summary>
        public static bool Failed(AdventureMap map) => map != null && Images.For(map).Error != null;

        /// <summary>
        /// Sous-lot V2.28c : texture à montrer pour <paramref name="map"/> (la petite carte) : la sienne, sinon, pendant qu'elle se peint, la
        /// fenêtre précédente ou l'aire entière ; <paramref name="shown"/> est la carte de l'image rendue (pour la placer).
        /// </summary>
        public static Texture2D Shown(AdventureMap map, out AdventureMap shown)
        {
            shown = map;
            if (map == null) return null;
            MapImages.Entry e = Images.Shown(map);
            if (e == null) return null;
            shown = e.Source;
            return Texture(e);
        }

        /// <summary>
        /// Partie de l'image (coordonnées de texture, origine en bas à gauche) centrée sur (<paramref name="x"/>, <paramref name="z"/>) et
        /// large de <paramref name="radius"/> mètres de chaque côté.
        /// </summary>
        public static Rect Window(AdventureMap map, double x, double z, double radius)
        {
            (double u, double v) = MapPainter.ToImage(map, x, z);
            double w = 2 * radius / (map.Width + 2 * MapPainter.Margin), h = 2 * radius / (map.Depth + 2 * MapPainter.Margin);
            return new Rect((float)(u - w / 2), (float)(1 - v - h / 2), (float)w, (float)h);
        }

        /// <summary>Partie de l'image qui couvre l'aire seule (sans la marge de forêt), pour la grande carte.</summary>
        public static Rect Area(AdventureMap map)
        {
            double m = MapPainter.Margin, w = map.Width + 2 * m, d = map.Depth + 2 * m;
            return new Rect((float)(m / w), (float)(m / d), (float)(map.Width / w), (float)(map.Depth / d));
        }

        /// <summary>Oublie les cartes (nouvelle aventure).</summary>
        public static void Forget()
        {
            _images?.Clear();
        }
    }
}
