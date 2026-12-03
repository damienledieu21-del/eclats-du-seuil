using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>
    /// V2.98 (essai automatique du 3 décembre 2026 : deux araignées de cristal côte à côte, leurs noms et leurs barres de vie l'un sur
    /// l'autre) : place des étiquettes posées au-dessus des combattants à une image, sans Unity. Chaque étiquette garde un rectangle
    /// (<c>width</c> × <c>height</c>, centré sur x, bas en y, y croissant vers le bas de l'écran) ; une étiquette qui chevaucherait une
    /// étiquette déjà posée monte juste au-dessus d'elle. L'ordre des poses (celui des combattants) décide laquelle monte.
    /// </summary>
    public sealed class LabelStack
    {
        /// <summary>Passes au plus pour trouver une place libre (au-delà, l'étiquette reste où la dernière passe l'a mise).</summary>
        public const int MaxPasses = 8;

        private readonly List<float> _x = new List<float>(), _y = new List<float>();

        /// <summary>Étiquettes posées depuis <see cref="Clear"/>.</summary>
        public int Count => _x.Count;

        /// <summary>Début d'une image : plus aucune étiquette posée.</summary>
        public void Clear()
        {
            _x.Clear();
            _y.Clear();
        }

        /// <summary>
        /// Hauteur où poser une étiquette en (<paramref name="x"/>, <paramref name="y"/>) : <paramref name="y"/> si elle ne chevauche
        /// aucune étiquette posée (moins de <paramref name="width"/> d'écart en x et de <paramref name="height"/> en y), sinon juste
        /// au-dessus de celle qu'elle chevauche, autant de fois qu'il le faut (au plus <see cref="MaxPasses"/> passes). Ne pose rien
        /// (<see cref="Keep"/> le fait).
        /// </summary>
        public float Unstacked(float x, float y, float width, float height)
        {
            if (!(width > 0f) || !(height > 0f)) throw new ArgumentOutOfRangeException(nameof(width), "largeur et hauteur positives");
            for (int pass = 0; pass < MaxPasses; pass++)
            {
                bool moved = false;
                for (int i = 0; i < _x.Count; i++)
                {
                    if (Math.Abs(_x[i] - x) >= width || Math.Abs(_y[i] - y) >= height) continue;
                    y = _y[i] - height;
                    moved = true;
                }
                if (!moved) break;
            }
            return y;
        }

        /// <summary>Garde l'étiquette posée en (<paramref name="x"/>, <paramref name="y"/>) pour les suivantes de la même image.</summary>
        public void Keep(float x, float y)
        {
            _x.Add(x);
            _y.Add(y);
        }
    }
}
