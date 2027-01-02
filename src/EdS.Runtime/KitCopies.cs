using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.28.2 : les matières refaites pour les objets des dessous, une par matière d'origine <b>et par modèle</b> : le réglage vient du modèle (<see cref="PropMatter"/>). Les
    /// modèles du lot C ont chacun leur matière, mais sans eux un filon de cuivre et un filon d'argent sont le même rocher du catalogue, à la même matière : rangée
    /// par matière seule, la copie du premier aurait servi au second. Sans Unity (<typeparamref name="T"/> : sa matière).
    /// </summary>
    public sealed class KitCopies<T> where T : class
    {
        private readonly Dictionary<(T Source, string Model), T?> _made = new Dictionary<(T, string), T?>();

        /// <summary>
        /// La copie de <paramref name="source"/> pour <paramref name="model"/>, faite une fois par <paramref name="make"/> et confiée à <paramref name="own"/> ; null : garder
        /// l'ancienne (refus retenu aussi).
        /// </summary>
        public T? Of(T source, string model, Func<T, string, T?> make, Action<T> own)
        {
            if (_made.TryGetValue((source, model), out T? known)) return known;
            T? copy = make(source, model);
            _made[(source, model)] = copy;
            if (copy != null) own(copy);
            return copy;
        }
    }
}
