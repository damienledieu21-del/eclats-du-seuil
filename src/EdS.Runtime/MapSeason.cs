using System;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.27.1 (essai joué du 29 décembre 2026 : l'hiver blanc autour du héros, et la petite carte vert vif) : la teinte de la saison sur une carte peinte
    /// (<see cref="MapPainter"/>). Les pixels peints ne sont pas recalculés : l'herbe et les feuillages prennent la teinte de la saison, la neige se pose sur ce
    /// qui la garde (l'herbe d'abord, les toits, les rochers et les chemins moins), l'eau reste l'eau ; ombres et relief restent lisibles. Une fois par saison,
    /// et à chaque cran de neige (<see cref="Steps"/>) : jamais à l'heure ni au temps qu'il fait. Affichage seulement, sans Unity.
    /// </summary>
    public readonly struct MapSeason : IEquatable<MapSeason>
    {
        /// <summary>Crans de neige entre rien et le plein hiver : la carte n'est reteintée que d'un cran à l'autre.</summary>
        public const int Steps = 4;

        /// <summary>Sans saison (rien ne change).</summary>
        public static readonly MapSeason None = default;

        /// <summary>Part du blanc que prend, au plus fort de l'hiver, l'herbe, puis le reste (toits, rochers, chemins).</summary>
        public const double OnGrass = 0.93, OnRest = 0.5;

        // Neige au soleil et à l'ombre (0 à 1).
        private static readonly double[] Lit = { 0.92, 0.94, 0.97 }, Shaded = { 0.56, 0.63, 0.75 };

        private readonly int _season, _snow, _pass, _line;

        private MapSeason(int season, int snow, int pass, int line)
        {
            _season = season;
            _snow = snow;
            _pass = pass;
            _line = line;
        }

        /// <summary>La saison <paramref name="look"/> (celle du dehors, <see cref="AdventureSession.SeasonOutside"/>), au cran près.</summary>
        public static MapSeason Of(SeasonLook look) => new MapSeason(1 + look.Season, Step(look.Snow), Step(look.PassSnow), Step(look.PassSnow) > 0 ? (int)Math.Round(look.SnowLine) : 0);

        private static int Step(float snow) => (int)Math.Round(Math.Max(0f, Math.Min(1f, snow / SeasonLook.WinterSnow)) * Steps);

        /// <summary>Neige de la plaine (0 à 1 : le plein hiver).</summary>
        public double Snow => _snow / (double)Steps;

        /// <summary>Rien à changer sur la carte : ni neige, ni teinte.</summary>
        public bool Plain => _season == 0 || _snow == 0 && _pass == 0 && _season != 3;

        /// <summary>La neige du col dépasse celle de la plaine : il faut le relief pour la poser.</summary>
        public bool ByHeight => _pass > _snow;

        /// <summary>Ce qui distingue deux cartes teintées (pour ne pas confondre leurs images).</summary>
        public string Key => FormattableString.Invariant($"{_season}/{_snow}/{_pass}/{_line}");

        /// <summary>Neige à la hauteur <paramref name="height"/> (m) : celle de la plaine, ou celle du col au-dessus de sa limite.</summary>
        public double SnowAt(double height)
        {
            double pass = _pass / (double)Steps * Math.Max(0, Math.Min(1, (height - _line + SeasonLook.SnowBand) / SeasonLook.SnowBand));
            return Math.Max(Snow, pass);
        }

        /// <summary>La carte peinte <paramref name="pixels"/>, teintée sur place, la neige du col posée d'après le relief de la région.</summary>
        public byte[] Over(byte[] pixels, AdventureMap map, int width, int height, double margin)
        {
            if (map is null) throw new ArgumentNullException(nameof(map));
            GroundRelief? relief = ByHeight && map.Region != null && !map.Underground && !map.Indoor && !map.Envers ? GroundRelief.For(map.Whole) : null;
            if (relief is null) Apply(pixels, map, width, height, margin);
            else Apply(pixels, map, width, height, margin, (x, z) => relief.Height(x, z));
            return pixels;
        }

        /// <summary>
        /// Teinte sur place les pixels RVBA de la carte <paramref name="map"/> (lignes du sud au nord, marge <paramref name="margin"/> comprise). Rien pour une pièce, un
        /// dessous ou l'Envers. <paramref name="relief"/> : la hauteur du sol, lue sur une grille lâche, ou null (la neige de la plaine partout).
        /// </summary>
        public void Apply(byte[] pixels, AdventureMap map, int width, int height, double margin, Func<double, double, double>? relief = null)
        {
            if (pixels is null) throw new ArgumentNullException(nameof(pixels));
            if (map is null) throw new ArgumentNullException(nameof(map));
            if (pixels.Length != checked(width * height * 4)) throw new ArgumentException("Image d'une autre taille.", nameof(pixels));
            if (Plain || map.Indoor || map.Underground || map.Envers) return;
            // Neige lue sur une grille de Cells cases, lissée entre elles : la limite du col suit les pentes sans relire le relief à chaque point.
            const int Cells = 64;
            double[,]? snow = ByHeight && relief != null ? new double[Cells + 1, Cells + 1] : null;
            if (snow != null)
                for (int j = 0; j <= Cells; j++)
                    for (int i = 0; i <= Cells; i++)
                        snow[i, j] = SnowAt(relief!(map.MinX - margin + (map.Width + 2 * margin) * i / Cells, map.MinZ - margin + (map.Depth + 2 * margin) * j / Cells));
            for (int row = 0; row < height; row++)
            {
                double v = (row + 0.5) / height * Cells;
                int j = Math.Min(Cells - 1, (int)v);
                for (int col = 0; col < width; col++)
                {
                    double here = Snow;
                    if (snow != null)
                    {
                        double u = (col + 0.5) / width * Cells;
                        int i = Math.Min(Cells - 1, (int)u);
                        double fu = u - i, fv = v - j;
                        here = (snow[i, j] * (1 - fu) + snow[i + 1, j] * fu) * (1 - fv) + (snow[i, j + 1] * (1 - fu) + snow[i + 1, j + 1] * fu) * fv;
                    }
                    int at = (row * width + col) * 4;
                    (pixels[at], pixels[at + 1], pixels[at + 2]) = Tint(pixels[at], pixels[at + 1], pixels[at + 2], here);
                }
            }
        }

        /// <summary>Un point de la carte sous <paramref name="snow"/> (0 à 1) de neige.</summary>
        public (byte R, byte G, byte B) Tint(byte r, byte g, byte b, double snow)
        {
            double cr = r / 255.0, cg = g / 255.0, cb = b / 255.0;
            if (cb > cg && cb > 1.4 * cr) return (r, g, b);   // l'eau (et les étoffes bleues) ; l'ardoise, grise, prend la neige
            double grass = Math.Max(0, Math.Min(1, (cg - Math.Max(cr, cb)) / 0.055)), luma = 0.3 * cr + 0.59 * cg + 0.11 * cb;
            if (_season == 3)   // automne : l'herbe et les feuilles roussissent
            {
                cr += (Math.Min(1, luma * 1.28) - cr) * 0.5 * grass;
                cg += (luma * 0.92 - cg) * 0.5 * grass;
                cb += (luma * 0.5 - cb) * 0.5 * grass;
            }
            double cover = snow * (OnRest + (OnGrass - OnRest) * grass), light = Math.Max(0, Math.Min(1, (luma - 0.1) / 0.32));
            return (Byte(cr + (Shaded[0] + (Lit[0] - Shaded[0]) * light - cr) * cover), Byte(cg + (Shaded[1] + (Lit[1] - Shaded[1]) * light - cg) * cover),
                Byte(cb + (Shaded[2] + (Lit[2] - Shaded[2]) * light - cb) * cover));
        }

        private static byte Byte(double c) => (byte)Math.Max(0, Math.Min(255, Math.Round(c * 255)));

        public bool Equals(MapSeason o) => _season == o._season && _snow == o._snow && _pass == o._pass && _line == o._line;

        public override bool Equals(object? obj) => obj is MapSeason s && Equals(s);

        public override int GetHashCode() => _season + 8 * (_snow + 8 * (_pass + 8 * _line));
    }
}
