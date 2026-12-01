using System;
using System.Globalization;
using System.Text;

namespace EdS.Runtime
{
    /// <summary>
    /// V2.89 (essais automatiques du 29 novembre au 1er décembre 2026 : dehors, une image de plus de 100 ms environ toutes les 2,0 s, cause
    /// inconnue) : relevé des étapes d'une image du jeu. Unity pose une étape à la fin de chaque grand morceau de la boucle (<see cref="Lap"/>),
    /// puis, au début de l'image suivante, <see cref="Close"/> rend la ligne à écrire si l'image a dépassé <see cref="HitchSeconds"/> : durée,
    /// étapes les plus longues, et le reste (rendu, éditeur, ramassage de la mémoire). Aucune allocation tant qu'il n'y a pas de saccade.
    /// Mesure seulement.
    /// </summary>
    public sealed class HitchLog
    {
        /// <summary>Durée (s) au-delà de laquelle une image est une saccade (celle de l'essai automatique).</summary>
        public const double HitchSeconds = EssaiRoutes.HitchSeconds;

        /// <summary>Étapes gardées par image au plus (les suivantes sont ajoutées à la dernière).</summary>
        public const int MaxLaps = 48;

        /// <summary>Étapes nommées dans une ligne au plus (les plus longues).</summary>
        public const int Shown = 6;

        private readonly string[] _names = new string[MaxLaps];
        private readonly double[] _ms = new double[MaxLaps];
        private int _count;

        /// <summary>Étapes posées dans l'image en cours.</summary>
        public int Count => _count;

        /// <summary>Ajoute l'étape <paramref name="name"/>, qui a duré <paramref name="ms"/> ms (une étape déjà posée dans l'image s'additionne).</summary>
        public void Lap(string name, double ms)
        {
            if (name is null) throw new ArgumentNullException(nameof(name));
            if (ms < 0 || double.IsNaN(ms)) ms = 0;
            for (int i = 0; i < _count; i++)
                if (ReferenceEquals(_names[i], name) || _names[i] == name)
                {
                    _ms[i] += ms;
                    return;
                }
            if (_count == MaxLaps)
            {
                _ms[MaxLaps - 1] += ms;
                return;
            }
            _names[_count] = name;
            _ms[_count++] = ms;
        }

        /// <summary>
        /// Clôt l'image dont les étapes sont posées : elle a duré <paramref name="frameSeconds"/> s (de son début au début de la suivante) ;
        /// <paramref name="collections"/> : ramassages de la mémoire pendant cette image ; <paramref name="place"/> : le lieu. Rend la ligne de
        /// la saccade, ou null pour une image ordinaire. Les étapes sont remises à zéro dans les deux cas.
        /// </summary>
        public string? Close(double frameSeconds, int collections, string place, string when)
        {
            try
            {
                if (frameSeconds <= HitchSeconds) return null;
                double total = 0;
                for (int i = 0; i < _count; i++) total += _ms[i];
                double frameMs = frameSeconds * 1000.0;
                var line = new StringBuilder();
                line.Append(when).Append(" · ").Append(place ?? "").Append(" · image ").Append(Ms(frameMs)).Append(" ms · jeu ")
                    .Append(Ms(total)).Append(" ms · reste (rendu, éditeur, autre) ").Append(Ms(Math.Max(0, frameMs - total))).Append(" ms");
                if (collections > 0) line.Append(" · ramassages de la mémoire : ").Append(collections.ToString(CultureInfo.InvariantCulture));
                var used = new bool[_count];
                for (int n = 0; n < Shown && n < _count; n++)
                {
                    int best = -1;
                    for (int i = 0; i < _count; i++)
                        if (!used[i] && (best < 0 || _ms[i] > _ms[best])) best = i;
                    if (best < 0 || _ms[best] < 0.5) break;
                    used[best] = true;
                    line.Append(n == 0 ? " · " : ", ").Append(_names[best]).Append(' ').Append(Ms(_ms[best]));
                }
                return line.ToString();
            }
            finally
            {
                _count = 0;
            }
        }

        private static string Ms(double ms) => ms.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
