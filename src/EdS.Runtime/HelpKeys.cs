using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Runtime
{
    /// <summary>Une ligne de l'aide : touche (« Z Q S D », « Entrée ») et ce qu'elle fait (« Se déplacer »).</summary>
    public sealed class HelpKey
    {
        public string Key { get; }
        public string Action { get; }

        public HelpKey(string key, string action)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            Action = action ?? throw new ArgumentNullException(nameof(action));
        }

        public override string ToString() => Key + " : " + Action;
    }

    /// <summary>
    /// Essai réaliste 6 (essai de Damien du 27 octobre 2026 : « l'aide, tous ces petits détails ») : l'aide des touches en lignes
    /// (une touche, une action) pour la dalle de l'interface, au lieu d'un bloc de texte. Les touches de l'aventure viennent des textes
    /// du monde (<c>text.ui.help</c> : « F parler ou récolter · I inventaire · … »), découpés ici.
    /// </summary>
    public static class HelpKeys
    {
        private static readonly HelpKey[] Combat =
        {
            new HelpKey("Z Q S D", "Se déplacer"), new HelpKey("Clic droit", "Garde (maintenir)"), new HelpKey("Espace", "Parade parfaite"),
            new HelpKey("Ctrl", "Esquive"),   // décision de Damien du 14 novembre 2026
            new HelpKey("O puis 1 – 5", "Ordres au compagnon"), new HelpKey("Y", "Attaque à deux"),   // compagnons
            new HelpKey("1 – 6", "Compétences"), new HelpKey("R", "Ultime"), new HelpKey("Tab", "Cible suivante"), new HelpKey("A / E", "Tourner la vue"),
            new HelpKey("Molette", "Rapprocher la vue"), new HelpKey("C", "Vue derrière toi"),   // essai réaliste 9 : caméra façon World of Warcraft
        };

        /// <summary>Entraînement : combat, puis scénario suivant, build, recommencer, talents, pause, réseau, aide.</summary>
        public static IReadOnlyList<HelpKey> Training { get; } = Combat.Concat(new[]
        {
            new HelpKey("N", "Scène suivante"), new HelpKey("F1 – F5", "Build"), new HelpKey("Retour", "Recommencer"), new HelpKey("T", "Talents"),
            new HelpKey("Échap", "Pause et réglages"), new HelpKey("M", "Jeu en réseau"), new HelpKey("H", "Masquer l'aide"),
        }).ToList();

        /// <summary>Réseau : combat, puis l'allié visé par les soutiens, le menu et l'aide (pas de pause : le serveur mène le combat).</summary>
        public static IReadOnlyList<HelpKey> Network { get; } = Combat.Concat(new[]
        {
            new HelpKey("G", "Allié visé"), new HelpKey("M", "Menu réseau"), new HelpKey("H", "Masquer l'aide"),
        }).ToList();

        /// <summary>Sous-lot V2.66 : largeur du panneau d'aide (deux colonnes ; 400 avant V2.66, les libellés longs débordaient sur la colonne voisine).</summary>
        public const float PanelWidth = 640f;

        /// <summary>Sous-lot V2.66 : écart entre les deux colonnes du panneau d'aide.</summary>
        public const float ColumnStride = 306f;

        /// <summary>Sous-lot V2.66 : place d'un libellé, à droite de sa touche.</summary>
        public const float LabelWidth = 228f;

        /// <summary>Taille normale d'un libellé.</summary>
        public const float LabelSize = 17f;

        /// <summary>
        /// Sous-lot V2.66 (essai automatique du 29 novembre 2026 : « Parler, commercer… » écrit par-dessus « Personnage et équipement ») :
        /// taille et retour à la ligne d'un libellé pour qu'il tienne dans <see cref="LabelWidth"/>, sans déborder sur l'autre colonne.
        /// Estimation : un caractère fait la moitié de la taille de la police. Sur une ligne à 17, sinon plus petit ; si la ligne
        /// descendrait sous 14, deux lignes à 13 au plus (la hauteur d'une rangée, 30, tient deux lignes à 13).
        /// </summary>
        public static (float Size, bool Wrap) LabelFit(string action) => TextFit.Fit(action, LabelWidth, LabelSize, 14f, 13f);

        /// <summary>
        /// Aventure : combat, puis les touches des textes du monde (<paramref name="worldHelp"/>, éléments séparés par « · », la touche
        /// d'abord), la carte, les talents (essai réaliste 6, étape 2), les compétences (sous-lot V1.5), la pause, le réseau et l'aide. Un élément sans action est ignoré.
        /// Sous-lot V1.2 : I ouvre le personnage et ses 18 places d'équipement (texte du monde « I personnage et équipement ») ; filtres,
        /// rangement et échange se font à la souris ou au doigt, sans touche de plus.
        /// </summary>
        public static IReadOnlyList<HelpKey> Adventure(string worldHelp)
        {
            var list = new List<HelpKey>(Combat);
            foreach (HelpKey key in Parse(worldHelp)) list.Add(key);
            list.Add(new HelpKey("L ou M", "Carte"));   // V3.00 : M ouvre la carte, le menu du réseau passe sur F10
            list.Add(new HelpKey("T", "Talents"));
            list.Add(new HelpKey("B", "Choisir ses compétences"));   // sous-lot V1.5 : l'écran des compétences (K est l'atelier)
            list.Add(new HelpKey("U", "Monture (appeler ou renvoyer)"));   // sous-lot V2.28d (2b) : le cheval, donné à la fin du chapitre 1
            list.Add(new HelpKey("R (maison)", "Tourner le meuble à poser"));   // V2.53.3 : mode décoration
            list.Add(new HelpKey("F12", "Mode photo (hors combat)"));   // V3.24.3 : mode photo et cartes postales
            list.Add(new HelpKey("Alt (tenu)", "Curseur et toute l'interface"));   // V3.26.1 : l'interface effacée en promenade revient
            list.Add(new HelpKey("Échap", "Pause, réglages et quitter l'aventure"));
            list.Add(new HelpKey("F10", "Jeu en réseau"));
            list.Add(new HelpKey("H", "Masquer l'aide"));
            return list;
        }

        /// <summary>« F parler ou récolter · I inventaire » → (F, Parler ou récolter), (I, Inventaire).</summary>
        public static IReadOnlyList<HelpKey> Parse(string text)
        {
            var list = new List<HelpKey>();
            if (string.IsNullOrWhiteSpace(text)) return list;
            foreach (string raw in text.Split('·'))
            {
                string item = raw.Trim();
                int space = item.IndexOf(' ');
                if (space <= 0) continue;
                string key = item.Substring(0, space).Trim(), action = item.Substring(space + 1).Trim();
                if (action.Length == 0) continue;
                list.Add(new HelpKey(key, char.ToUpperInvariant(action[0]) + action.Substring(1)));
            }
            return list;
        }
    }
}
