using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.16 (défaut 17 de l'essai complet du 10 décembre 2026 : « depuis la lisière des terres grises, la fin du sol et un plan d'eau se
    /// voient à l'horizon ») : le terrain affiché s'arrêtait au bord de la région (4 × 3 km), alors que la vue d'un PC complet porte à 6 km :
    /// au-delà du bord, rien jusqu'au panorama de l'horizon, et le vide sous la ligne d'horizon se lisait comme une étendue d'eau. Le
    /// <b>tablier</b> prolonge le sol tout autour de la région : un anneau de quadrilatères entre le bord (à la hauteur du relief, aux mêmes
    /// points que le terrain lointain, un peu plus bas pour ne jamais le couvrir) et un rectangle plus large de <c>reach</c> mètres, à une
    /// hauteur commune qui monte doucement vers le pied du panorama ; la brume l'efface au loin. Maillage pur (positions, normales, coordonnées
    /// de texture au même pavage que le terrain, <see cref="TerrainPatch.UvTile"/>, indices), sans Unity, testé. Affichage seulement.
    /// </summary>
    public sealed class WorldApron
    {
        /// <summary>Le tablier passe sous le bord du terrain de ce nombre de mètres (jamais par-dessus le sol de la région).</summary>
        public const double Sink = 0.3;

        /// <summary>Le tablier part de ce nombre de mètres à l'intérieur du bord (recouvrement, aucune fente au raccord).</summary>
        public const double Overlap = 2.0;

        /// <summary>Montée (m) du bord extérieur au-dessus de la hauteur moyenne du bord de la région.</summary>
        public const double OuterRise = 12.0;

        /// <summary>Portée (m) au-delà de la vue de la machine : le bord extérieur reste derrière la brume, d'où que l'on regarde.</summary>
        public const double BeyondView = 600.0;

        public float[] Positions { get; }
        public float[] Normals { get; }
        public float[] Uvs { get; }
        public int[] Indices { get; }
        public int VertexCount => Positions.Length / 3;

        /// <summary>
        /// Tablier autour du rectangle [<paramref name="minX"/>, <paramref name="maxX"/>] × [<paramref name="minZ"/>, <paramref name="maxZ"/>]
        /// (mètres), points du bord tous les <paramref name="step"/> m depuis le coin sud-ouest (le pas du terrain lointain), hauteurs du relief
        /// <paramref name="height"/>, bord extérieur à <paramref name="reach"/> m.
        /// </summary>
        public WorldApron(double minX, double minZ, double maxX, double maxZ, double step, Func<double, double, double> height, double reach)
        {
            if (height is null) throw new ArgumentNullException(nameof(height));
            if (!(maxX > minX) || !(maxZ > minZ) || double.IsInfinity(maxX - minX) || double.IsInfinity(maxZ - minZ))
                throw new ArgumentException("rectangle vide ou infini.");
            if (!(step > 0) || double.IsInfinity(step)) throw new ArgumentOutOfRangeException(nameof(step));
            if (!(reach > 0) || double.IsInfinity(reach)) throw new ArgumentOutOfRangeException(nameof(reach));
            List<(double X, double Z)> ring = Ring(minX, minZ, maxX, maxZ, step);
            int n = ring.Count;
            var inner = new double[n];
            double sum = 0;
            for (int i = 0; i < n; i++)
            {
                double h = height(ring[i].X, ring[i].Z);
                if (double.IsNaN(h) || double.IsInfinity(h)) h = 0;
                inner[i] = h - Sink;
                sum += h;
            }
            double outer = sum / n + OuterRise;
            double cx = (minX + maxX) / 2, cz = (minZ + maxZ) / 2;
            double hx = (maxX - minX) / 2, hz = (maxZ - minZ) / 2;
            var pos = new List<float>(n * 6);
            var uv = new List<float>(n * 4);
            for (int i = 0; i < n; i++)
            {
                (double x, double z) = ring[i];
                // Le point intérieur recule de Overlap vers le centre ; l'extérieur suit la même direction depuis le centre, jusqu'au grand rectangle.
                double ix = x - Math.Sign(x - cx) * (Math.Abs(x - cx) >= hx - 1e-9 ? Overlap : 0);
                double iz = z - Math.Sign(z - cz) * (Math.Abs(z - cz) >= hz - 1e-9 ? Overlap : 0);
                double ox = cx + (x - cx) * (hx + reach) / hx, oz = cz + (z - cz) * (hz + reach) / hz;
                pos.Add((float)ix); pos.Add((float)inner[i]); pos.Add((float)iz);
                pos.Add((float)ox); pos.Add((float)outer); pos.Add((float)oz);
                uv.Add((float)(ix / TerrainPatch.UvTile)); uv.Add((float)(iz / TerrainPatch.UvTile));   // même pavage que le terrain
                uv.Add((float)(ox / TerrainPatch.UvTile)); uv.Add((float)(oz / TerrainPatch.UvTile));
            }
            var tri = new List<int>(n * 6);
            for (int i = 0; i < n; i++)
            {
                int a = 2 * i, b = 2 * i + 1, c = 2 * ((i + 1) % n), d = 2 * ((i + 1) % n) + 1;
                // Anneau parcouru dans le sens inverse des aiguilles d'une montre vu d'en haut (x vers l'est, z vers le nord) ; Unity montre les
                // faces dont les sommets tournent dans le sens des aiguilles d'une montre vus de la caméra : (a, c, b) et (c, d, b), vues d'en haut.
                tri.Add(a); tri.Add(c); tri.Add(b);
                tri.Add(c); tri.Add(d); tri.Add(b);
            }
            Positions = pos.ToArray();
            Uvs = uv.ToArray();
            Indices = tri.ToArray();
            Normals = new float[Positions.Length];
            for (int i = 0; i < VertexCount; i++) Normals[3 * i + 1] = 1f;   // un sol presque plat : normales vers le haut
        }

        /// <summary>Portée du tablier pour une vue de <paramref name="viewMeters"/> m (<see cref="StreamingProfile.ViewMeters"/>).</summary>
        public static double ReachFor(double viewMeters) => Math.Max(1000.0, viewMeters + BeyondView);

        /// <summary>
        /// Points du bord du rectangle, tous les <paramref name="step"/> m depuis chaque coin, sans doublon, dans le sens inverse des
        /// aiguilles d'une montre vu d'en haut (x vers l'est, z vers le nord) en partant du coin sud-ouest.
        /// </summary>
        public static List<(double X, double Z)> Ring(double minX, double minZ, double maxX, double maxZ, double step)
        {
            var ring = new List<(double X, double Z)>();
            void Side(double x0, double z0, double x1, double z1)
            {
                double length = Math.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));
                int parts = Math.Max(1, (int)Math.Ceiling(length / step - 1e-9));
                for (int k = 0; k < parts; k++)
                {
                    double t = Math.Min(1.0, k * step / length);
                    ring.Add((x0 + (x1 - x0) * t, z0 + (z1 - z0) * t));
                }
            }
            Side(minX, minZ, maxX, minZ);   // sud, vers l'est
            Side(maxX, minZ, maxX, maxZ);   // est, vers le nord
            Side(maxX, maxZ, minX, maxZ);   // nord, vers l'ouest
            Side(minX, maxZ, minX, minZ);   // ouest, vers le sud
            return ring;
        }
    }
}
