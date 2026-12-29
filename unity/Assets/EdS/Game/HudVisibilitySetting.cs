using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.26.1 (décision de Damien du 29 décembre 2026) : réglage « Interface : discrète / toujours visible » de la pause, discrète par défaut.
    /// Gardé dans les préférences du joueur comme la luminosité, jamais dans la sauvegarde du personnage. Affichage seulement
    /// (<see cref="EdS.Runtime.HudPresence"/>).
    /// </summary>
    public static class HudVisibilitySetting
    {
        private const string Key = "eds.interface.toujours";
        private static int _always = -1;

        /// <summary>Vrai : toute l'interface reste affichée, comme avant la V3.26.1.</summary>
        public static bool Always
        {
            get
            {
                if (_always < 0) _always = PlayerPrefs.GetInt(Key, 0) == 1 ? 1 : 0;
                return _always == 1;
            }
        }

        public static void Toggle()
        {
            _always = Always ? 0 : 1;
            PlayerPrefs.SetInt(Key, _always);
            PlayerPrefs.Save();
        }
    }
}
