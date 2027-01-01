using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.28.2 : la vitesse d'un lieu, mesurée par une tournée de photos (<c>DungeonTour</c>, <c>CountryTour</c>) depuis la place du héros, caméra du jeu : images par
    /// seconde en moyenne, pire image, dessins et triangles quand Unity les donne. Sans Unity.
    /// </summary>
    public sealed class TourSpeed
    {
        /// <summary>Durée (s) d'une mesure, et attente (s) avant elle : la caméra glisse jusqu'à sa place.</summary>
        public const double Seconds = 2, Before = 1;

        private double _time, _worst, _draws, _triangles;
        private int _frames, _counted;

        public int Frames => _frames;

        /// <summary>La mesure est-elle finie ?</summary>
        public bool Done => _time >= Seconds;

        public double Average => _time > 0 ? _frames / _time : 0;

        /// <summary>La plus longue image (ms).</summary>
        public double Worst => _worst * 1000;

        public void Clear()
        {
            _time = _worst = _draws = _triangles = 0;
            _frames = _counted = 0;
        }

        /// <summary>Une image de <paramref name="seconds"/> s ; <paramref name="draws"/> et <paramref name="triangles"/> : négatifs quand Unity ne les donne pas.</summary>
        public void Add(double seconds, long draws, long triangles)
        {
            if (double.IsNaN(seconds) || seconds <= 0) return;
            _frames++;
            _time += seconds;
            _worst = Math.Max(_worst, seconds);
            if (draws <= 0 && triangles <= 0) return;
            _counted++;
            _draws += Math.Max(0, draws);
            _triangles += Math.Max(0, triangles);
        }

        /// <summary>« mine_galeries : 41,3 images/s ; pire image 38 ms ; 312 dessins ; 184 000 triangles ».</summary>
        public string Line(string place)
        {
            if (_frames == 0) return place + " : pas mesuré";
            var text = new StringBuilder(place).Append(" : ").Append(Number(Average, "0.0")).Append(" images/s ; pire image ").Append(Number(Worst, "0")).Append(" ms ; ");
            if (_counted == 0) return text.Append("dessins et triangles non donnés par Unity").ToString();
            return text.Append(Number(_draws / _counted, "0")).Append(" dessins ; ").Append(Number(_triangles / _counted, "#,0").Replace(',', ' ')).Append(" triangles").ToString();
        }

        private static string Number(double value, string format)
        {
            string text = value.ToString(format, CultureInfo.InvariantCulture);
            return format == "0.0" ? text.Replace('.', ',') : text;
        }

        /// <summary>Le fichier <c>vitesse.txt</c> d'une tournée : ce qui a été mesuré, et comment.</summary>
        public static string Report(string tour, string machine, IReadOnlyList<string> lines)
        {
            if (lines == null) throw new ArgumentNullException(nameof(lines));
            var text = new StringBuilder(tour).Append('\n').Append(machine)
                .Append("\nDepuis la place du héros, caméra du jeu à son inclinaison et à sa distance de départ, ")
                .Append(Seconds.ToString("0", CultureInfo.InvariantCulture)).Append(" s par lieu, sans attente de l'écran. Dans l'éditeur : plus lent que le jeu construit ; à comparer entre elles.\n\n");
            foreach (string line in lines) text.Append(line).Append('\n');
            return text.ToString();
        }
    }
}
