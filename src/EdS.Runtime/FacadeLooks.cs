using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>V3.26.3 : les trois sortes d'images des façades (<see cref="FacadeLooks.KindOf"/>), chacune avec son réglage d'import.</summary>
    public enum FacadeImage
    {
        /// <summary>Pas une image des façades.</summary>
        None = 0,

        /// <summary>« &lt;modèle&gt;_masque » : lueur, vitres, reliefs ; 1 024 px, compressée, avec réductions, hors de la limite de textures.</summary>
        Mask = 1,

        /// <summary>« &lt;modèle&gt;_matieres » : un canal, lue au pixel près : ni réduction, ni filtre, ni compression.</summary>
        Matter = 2,

        /// <summary>« facade_detail » : bois, enduit, pierre, tuile ; 512 px, répétée, sans compression (quatre canaux sans rapport entre eux).</summary>
        Detail = 3,
    }

    /// <summary>
    /// V3.26.3 (« place vitrine », accord de Damien du 29 décembre 2026) : les façades des bâtiments de l'atelier : lesquelles ont leurs images
    /// (<c>scripts/atelier/facades/</c>), combien de leurs fenêtres sont allumées à chaque heure, et la force du détail vu de près. Affichage seulement, sans
    /// Unity, sans hasard : la même heure donne les mêmes fenêtres.
    /// </summary>
    public static class FacadeLooks
    {
        /// <summary>Dossier des images dans le projet, et le même pour <c>Resources.Load</c>.</summary>
        public const string AssetFolder = "Assets/EdS/Modeles/Resources/Facades", ResourceFolder = "Facades/";

        /// <summary>Nom de l'image de détail, commune à tous les bâtiments.</summary>
        public const string DetailName = "facade_detail";

        private const string MaskEnd = "_masque", MatterEnd = "_matieres";

        /// <summary>
        /// Les modèles qui ont leurs images, et le nombre de fenêtres trouvées (<c>scripts/atelier/facades/fenetres.json</c>, vérifié par les tests) : bâtiments
        /// habités ou couverts, pas la carrière, les étals, le puits, les ruines ni les palissades.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, int> Windows = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["auberge_vallons"] = 28,
            ["boulangerie_firmin"] = 11,
            ["chapelle_vallons"] = 14,
            ["epicerie_vallons"] = 23,
            ["grange_vallons"] = 0,
            ["guilde_vallons"] = 25,
            ["herboristerie_sauge"] = 5,
            ["maison10_vallons"] = 4,
            ["maison3_vallons"] = 13,
            ["maison8_vallons"] = 4,
            ["maison9_vallons"] = 4,
            ["maison_rosalie_vallons"] = 15,
            ["mercerie_vallons"] = 4,   // V3.26.4 : ses deux vitrines ouvertes, une seule boutique, comptent pour une
            ["moulin_vallons"] = 4,
            ["tour_vallons"] = 0,
        };

        /// <summary>Ce modèle a-t-il ses images de façade ?</summary>
        public static bool Has(string? model) => model != null && Windows.ContainsKey(model);

        /// <summary>Chemin de <c>Resources.Load</c> du masque de <paramref name="model"/>.</summary>
        public static string MaskOf(string model) => ResourceFolder + model + MaskEnd;

        /// <summary>Chemin de <c>Resources.Load</c> des matières de <paramref name="model"/>.</summary>
        public static string MatterOf(string model) => ResourceFolder + model + MatterEnd;

        /// <summary>Chemin de <c>Resources.Load</c> du détail.</summary>
        public const string DetailPath = ResourceFolder + DetailName;

        /// <summary>La sorte de l'image <paramref name="path"/> (chemin du projet) : <see cref="FacadeImage.None"/> hors du dossier des façades.</summary>
        public static FacadeImage KindOf(string? path)
        {
            string p = (path ?? "").Replace('\\', '/');
            if (!p.StartsWith(AssetFolder + "/", StringComparison.Ordinal) || !p.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return FacadeImage.None;
            string name = p.Substring(AssetFolder.Length + 1, p.Length - AssetFolder.Length - 5);
            return name == DetailName ? FacadeImage.Detail
                : name.EndsWith(MaskEnd, StringComparison.Ordinal) ? FacadeImage.Mask
                : name.EndsWith(MatterEnd, StringComparison.Ordinal) ? FacadeImage.Matter : FacadeImage.None;
        }

        // --- Fenêtres -----------------------------------------------------------------------------------------------------------------------

        /// <summary>Part des fenêtres allumées un soir de noces : le Bourg veille.</summary>
        public const double PartyShare = 0.95;

        private static readonly (double Minute, double Share)[] Evening =
        {
            (0, 0.42), (90, 0.2), (180, 0.1), (270, 0.1), (330, 0.32), (390, 0.45), (720, 0.45), (1140, 0.72), (1290, 0.78), (1350, 0.66), (1440, 0.42),
        };

        /// <summary>
        /// Part (0 à 1) des fenêtres allumées à la minute du jour <paramref name="minute"/> : les trois quarts au souper, puis elles s'éteignent une à une ; une
        /// sur dix au cœur de la nuit ; les lève-tôt avant l'aube. Leur force, elle, suit les lanternes (<see cref="DayCycle.Lamps"/> : aucune le jour, sauf
        /// gros temps). <paramref name="party"/> : les noces du soir.
        /// </summary>
        public static double LitShare(double minute, bool party = false)
        {
            if (double.IsNaN(minute) || double.IsInfinity(minute)) minute = 0;
            minute %= WorldMinutes;
            if (minute < 0) minute += WorldMinutes;
            int i = 0;
            while (i < Evening.Length - 2 && Evening[i + 1].Minute <= minute) i++;
            (double m0, double s0) = Evening[i];
            (double m1, double s1) = Evening[i + 1];
            double share = s0 + (s1 - s0) * (minute - m0) / (m1 - m0);
            return party ? Math.Max(share, PartyShare) : share;
        }

        private const double WorldMinutes = 1440;

        /// <summary>Part des fenêtres de ce modèle qui restent allumées toute la nuit : l'auberge veille, l'herboriste ne ferme jamais, le fournil travaille.</summary>
        public static double FloorOf(string? model) => model switch
        {
            "auberge_vallons" => 0.85,
            "herboristerie_sauge" => 0.6,
            "boulangerie_firmin" => 0.3,
            _ => 0,
        };

        /// <summary>
        /// Rang (0 à 255, écrit dans l'image des matières) de la fenêtre <paramref name="window"/> d'un modèle : place de son empreinte
        /// (<see cref="StyleRules.Variant"/> de « modèle/numéro ») parmi les siennes, étalée. Elle s'allume quand la part dépasse son rang.
        /// </summary>
        public static int RankOf(string model, int window)
        {
            if (model is null) throw new ArgumentNullException(nameof(model));
            int count = Windows.TryGetValue(model, out int n) ? n : 0;
            if (window < 0 || window >= count) throw new ArgumentOutOfRangeException(nameof(window));
            int before = 0, mine = StyleRules.Variant(model + "/" + window, int.MaxValue);
            for (int i = 0; i < count; i++)
            {
                int other = StyleRules.Variant(model + "/" + i, int.MaxValue);
                if (other < mine || other == mine && i < window) before++;
            }
            return (int)Math.Round((before + 0.5) / count * 255, MidpointRounding.ToEven);
        }

        // --- Détail de près ----------------------------------------------------------------------------------------------------------------

        /// <summary>Force du détail d'après la machine : aucun sur téléphone (le calcul de près est alors sauté).</summary>
        public static double Detail(DeviceTier tier) => tier == DeviceTier.Phone ? 0 : 1;

        /// <summary>Côté (px) des couleurs cuites des bâtiments, tel que l'atelier les livre.</summary>
        public const int BakedSize = 2048;

        /// <summary>Demi-largeur (part d'image) du mélange flou au bord de deux matières, pour des textures réduites de <paramref name="limit"/> crans.</summary>
        public static double Blur(int limit) => 1.25 * (1 << Math.Max(0, Math.Min(4, limit))) / BakedSize;
    }

    /// <summary>
    /// V3.26.3 : les réglages des façades montrés à chaque image, remplaçables par leur nom en direct dans l'éditeur (<c>FacadeTuning</c>), comme
    /// <see cref="LightOverrides"/> pour la lumière. Une valeur jamais essayée garde celle du jeu.
    /// </summary>
    public sealed class FacadeSettings
    {
        /// <summary>« detail » : force du bois, de l'enduit, de la pierre et des tuiles ; « nettete » : bords nets (0 à 1) ; « debut », « fin » : mètres où
        /// le détail commence à s'effacer et où il n'y en a plus ; « fenetres.force » : fois la lumière des fenêtres ; « fenetres.part » : part allumée.</summary>
        public static readonly IReadOnlyList<string> Names = new[] { "detail", "nettete", "debut", "fin", "fenetres.force", "fenetres.part" };

        private static readonly double[] Most = { 3, 1, 200, 300, 10, 1 };

        private readonly double?[] _values = new double?[6];

        /// <summary>Remplace une valeur (ramenée dans ses bornes) ; faux, et rien ne change, pour un nom inconnu ou un nombre invalide.</summary>
        public bool Set(string? name, double value)
        {
            int i = IndexOf(name);
            if (i < 0 || double.IsNaN(value) || double.IsInfinity(value)) return false;
            _values[i] = Math.Max(0, Math.Min(Most[i], value));
            return true;
        }

        /// <summary>Revient à la valeur du jeu ; faux pour un nom inconnu.</summary>
        public bool Reset(string? name)
        {
            int i = IndexOf(name);
            if (i < 0) return false;
            _values[i] = null;
            return true;
        }

        public void Clear() => Array.Clear(_values, 0, _values.Length);

        /// <summary>La valeur essayée, ou celle du jeu.</summary>
        public double Of(int index, double game) => _values[index] ?? game;

        private static int IndexOf(string? name)
        {
            for (int i = 0; i < Names.Count; i++)
                if (Names[i] == name) return i;
            return -1;
        }
    }
}
