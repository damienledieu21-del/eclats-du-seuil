using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.28.0 : les réglages de l'enveloppe des dessous que l'éditeur peut changer en direct (<c>DessousTuning</c>), leur valeur dans le jeu et leurs
    /// bornes. Sans Unity.
    /// </summary>
    public sealed class DungeonSettings
    {
        private static readonly (string Name, double Game, double Least, double Most)[] All =
        {
            ("lumiere", 1.0, 0, 4),        // force de la lumière cuite
            ("relief", 1.0, 0, 3),         // relief des matières
            ("humidite", 1.0, 0, 2),
            ("jour", 1.0, 0, 4),           // jour qui entre par les portes
            ("lueurs", 1.0, 0, 4),         // cristaux, algues, joints du Seuil
            ("ambiance", 0.10, 0, 2),      // part de la lumière d'ambiance (DungeonGlow.Around, faite pour les personnages ; 0,35 de CaveLooks.Ambient avant la V3.28.2)
            ("fond", 0.10, 0, 2),          // part de la lumière principale (CaveLooks.FillIntensity)
            ("ombre", 0.45, 0, 1),         // ombre portée au sol sur la lumière cuite
            ("vacillement", 0.05, 0, 0.5), // des flammes
        };

        private readonly double?[] _set = new double?[All.Length];

        public static IReadOnlyList<string> Names { get; } = Array.ConvertAll(All, a => a.Name);

        /// <summary>Le jour vu au fond d'une bouche, en plein midi (couleur d'écran).</summary>
        public static readonly (double R, double G, double B) Daylight = (0.80, 0.88, 1.0);

        /// <summary>Part de la lumière cuite qui reste dans le « Noir complet » d'une course héroïque.</summary>
        public const double HeroicDark = 0.12;

        /// <summary>Valeur du jeu au rang <paramref name="index"/> de <see cref="Names"/>.</summary>
        public static double Game(int index) => All[index].Game;

        /// <summary>Valeur en cours : l'essai, sinon celle du jeu.</summary>
        public double Of(int index) => _set[index] ?? All[index].Game;

        /// <summary>Pose un essai ; faux : nom inconnu, ou nombre refusé (ni fini, ni dans les bornes).</summary>
        public bool Set(string name, double value)
        {
            int i = IndexOf(name);
            if (i < 0 || double.IsNaN(value) || value < All[i].Least || value > All[i].Most) return false;
            _set[i] = value;
            return true;
        }

        public bool Reset(string name)
        {
            int i = IndexOf(name);
            if (i < 0) return false;
            _set[i] = null;
            return true;
        }

        public void Clear() => Array.Clear(_set, 0, _set.Length);

        private static int IndexOf(string name) => Array.FindIndex(All, a => a.Name == name);
    }
}
