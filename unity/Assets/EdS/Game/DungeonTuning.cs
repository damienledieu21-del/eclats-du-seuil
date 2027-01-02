using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.28.1 : réglages en direct des objets et de l'ambiance des dessous (éditeur, mode Jeu) : <c>EdS.Game.DungeonTuning.Set("fond", 0.8)</c>. Noms : « fond »
    /// (lumière sans source sur les objets), « dessous » et « dessus » (sa part sur les faces du bas et du haut), « lueurs » (flammes, halos, brume). Rien n'est
    /// sauvegardé.
    /// </summary>
    public static class DungeonTuning
    {
        public static float Fill { get; private set; } = 1f;
        public static float Under { get; private set; } = 0.16f;
        public static float Over { get; private set; } = 0.42f;
        public static float Glints { get; private set; } = 1f;

        /// <summary>Change un réglage ; rend ce qui vaut maintenant.</summary>
        public static string Set(string name, double value)
        {
            float v = Mathf.Clamp((float)value, 0f, 4f);
            switch (name)
            {
                case "fond": Fill = v; break;
                case "dessous": Under = v; break;
                case "dessus": Over = v; break;
                case "lueurs": Glints = v; break;
                default: return "Réglage inconnu : " + name + " (fond, dessous, dessus, lueurs).";
            }
            return State;
        }

        /// <summary>Les réglages du jeu.</summary>
        public static string Reset()
        {
            Fill = 1f;
            Under = 0.16f;
            Over = 0.42f;
            Glints = 1f;
            return State;
        }

        public static string State => "fond " + Fill.ToString("0.00") + ", dessous " + Under.ToString("0.00") + ", dessus " + Over.ToString("0.00") + ", lueurs " + Glints.ToString("0.00");
    }
}
