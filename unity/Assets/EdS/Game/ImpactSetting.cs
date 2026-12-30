using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.27.0 : réglage « Force des impacts : pleine / douce / aucune » de la pause, pleine par défaut. Gardé dans les préférences du joueur comme
    /// la luminosité, jamais dans la sauvegarde du personnage. Affichage seulement (<see cref="ImpactRules"/>).
    /// </summary>
    public static class ImpactSetting
    {
        private const string Key = "eds.impacts";
        private static int _strength = -1;

        public static ImpactStrength Strength
        {
            get
            {
                if (_strength < 0) _strength = (int)ImpactRules.StrengthOf(PlayerPrefs.GetInt(Key, 0));
                return (ImpactStrength)_strength;
            }
        }

        public static void Next()
        {
            _strength = (int)ImpactRules.Next(Strength);
            PlayerPrefs.SetInt(Key, _strength);
            PlayerPrefs.Save();
        }
    }
}
