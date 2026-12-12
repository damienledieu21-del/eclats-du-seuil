using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Runtime
{
    /// <summary>Un chef d'un donjon des Vallons qui a son propre modèle (V3.18.1) : toutes ses formes prennent le même.</summary>
    public sealed class DungeonChief
    {
        public DungeonChief(string prefix, string name, string place, string model, double height, bool biped, string signature)
        {
            Prefix = prefix;
            Name = name;
            Place = place;
            Model = model;
            Height = height;
            Biped = biped;
            Signature = signature;
            // Ce que le rendu lit (comme pour une espèce) : le nom du modèle sous le dossier des créatures et sa hauteur. Le repli « corps
            // humain » veut dire ici « rien de particulier » : sans le fichier, le chef garde son rendu d'avant, quel qu'il soit.
            Look = new DungeonSpecies(prefix, name, "chef : " + place, DungeonFallback.Human, height, EchoKind.None, true, DungeonChiefs.Subfolder + model, true, (1.0, 1.0, 1.0));
        }

        /// <summary>Identifiant de sa première forme (« moine_echo_abbe ») : ses autres formes et ses vies suivantes le prolongent par « _ ».</summary>
        public string Prefix { get; }

        /// <summary>Nom du chef (documentation et tests ; le nom affiché reste celui de <see cref="DisplayNames"/>).</summary>
        public string Name { get; }

        /// <summary>Son donjon.</summary>
        public string Place { get; }

        /// <summary>Nom de son modèle (fichier <c>Resources/Donjons/Creatures/Chefs/&lt;nom&gt;.fbx</c>).</summary>
        public string Model { get; }

        /// <summary>Hauteur (m) de son modèle.</summary>
        public double Height { get; }

        /// <summary>Vrai pour un corps debout (squelette bipède de Tripo), faux pour une bête à quatre pattes.</summary>
        public bool Biped { get; }

        /// <summary>Ce qui le fait reconnaître de loin (fiche de l'atelier).</summary>
        public string Signature { get; }

        /// <summary>Le chef vu par le rendu des modèles des donjons (<see cref="DungeonCreatures.Of"/>) : seuls son modèle et sa hauteur servent.</summary>
        public DungeonSpecies Look { get; }
    }

    /// <summary>
    /// V3.18.1 (décision de Damien du 12 décembre 2026 : « les modèles propres des chefs des donjons ») : les chefs des sept donjons des
    /// Vallons et le nom de leur modèle. Affichage seulement : aucune règle, aucune donnée de combat, aucun nom affiché, aucun rendu d'écho,
    /// aucune voix ne change. Un chef prend son modèle par son nom, par le même chemin que les espèces (<see cref="DungeonCreatures.Of"/>) ;
    /// sans le fichier, il garde son rendu d'avant (ours, loup-écho, bandit, moine revenu). Le veilleur des éclats a le sien depuis la
    /// V2.50b (<see cref="GalleryLooks.WatcherModel"/>) : il n'est pas ici.
    /// </summary>
    public static class DungeonChiefs
    {
        /// <summary>Sous-dossier des chefs dans celui des créatures des donjons (<c>Resources/Donjons/Creatures/Chefs/&lt;nom&gt;</c>).</summary>
        public const string Subfolder = "Chefs/";

        /// <summary>Dossier des modèles des chefs dans Unity.</summary>
        public const string AssetFolder = DungeonCreatures.AssetFolder + "/Chefs";

        /// <summary>Le chef qui a déjà son modèle ailleurs (V2.50b) : treize chefs de donjon en tout, douze ici.</summary>
        public const string WatcherPrefix = "loup_echo_veilleur_eclats";

        /// <summary>Les chefs, dans l'ordre des donjons (MONDE.md, section V3.18.1).</summary>
        public static readonly IReadOnlyList<DungeonChief> All = Array.AsReadOnly(new[]
        {
            new DungeonChief("ours_gardien_grotte", "Gardien de la grotte", "Grotte de la cascade", "gardien_de_la_grotte", 1.9, false, "dos bossu couvert de mousse et de petits cristaux bleus, œil blanc"),
            new DungeonChief("bandit_chef_mine", "Chef des pilleurs", "Mines de la carrière, galeries", "chef_des_pilleurs", 2.0, true, "cuirasse cabossée sur gambison rouge, fourrure de loup, lanterne de mineur à la ceinture"),
            new DungeonChief("ours_bete_des_eboulis", "Bête des éboulis", "Mines de la carrière, filons", "bete_des_eboulis", 2.0, false, "cuirasse de roche et de gravats sur le dos et le front, veines de minerai roux"),
            new DungeonChief("loup_echo_gardien_cristaux", "Gardien des cristaux", "Mines de la carrière, cœur de cristal", "gardien_des_cristaux", 1.4, false, "crête de hauts cristaux bleu pâle le long de l'échine"),
            new DungeonChief("moine_echo_gardien_ossuaire", "Gardien de l'ossuaire", "Crypte de l'abbaye, ossuaire", "gardien_de_l_ossuaire", 2.1, true, "armure d'ossements : cage thoracique en plastron, crânes aux épaules"),
            new DungeonChief("moine_echo_abbe", "Abbé sans repos", "Crypte de l'abbaye, tombeau", "abbe_sans_repos", 2.05, true, "mitre fendue blanc et or, chasuble pourpre brodée d'or, croix pectorale"),
            new DungeonChief("moine_echo_sacristain", "Sacristain", "Crypte de la chapelle", "sacristain", 1.8, true, "grand trousseau de clés, éteignoir et cierges à la ceinture"),
            new DungeonChief("bandit_chef_egout", "Passeur des contrebandiers", "Égouts du Bourg, collecteur", "passeur_des_contrebandiers", 1.9, true, "chapeau ciré à large bord, cuissardes, rouleau de corde dans le dos"),
            new DungeonChief("loup_echo_bete_citerne", "Bête de la citerne", "Égouts du Bourg, citerne", "bete_de_la_citerne", 1.35, false, "collier de fer rompu et chaîne, poil trempé verdâtre"),
            new DungeonChief("ours_cristal_eclats", "Ours des éclats", "Galeries du Seuil", "ours_des_eclats", 2.0, false, "gros éclats violets jaillissant du dos et des épaules, demi-masque de cristal"),
            new DungeonChief("bandit_chef_noyees", "Capitaine des pilleurs", "Grottes noyées, bassins", "capitaine_des_pilleurs", 1.9, true, "manteau de mer bleu passé, écharpe rouge, épaulière couverte de bernacles"),
            new DungeonChief("loup_echo_epave", "Écho de l'épave", "Grottes noyées, épaves", "echo_de_l_epave", 1.35, false, "filet de pêche, varech et bernacles sur le dos"),
        });

        /// <summary>
        /// Le chef dont <paramref name="id"/> est une forme ou une vie (« moine_echo_abbe_courrouce », « ours_gardien_grotte_furieux_v2 »), ou
        /// null : l'identifiant de sa première forme, seul ou suivi d'un « _ » (jamais « loup_echo_epave1 », une créature ordinaire).
        /// </summary>
        public static DungeonChief? Of(string? id)
        {
            string key = (id ?? string.Empty).Trim().ToLowerInvariant();
            DungeonChief? best = null;
            foreach (DungeonChief c in All)
            {
                if (!key.StartsWith(c.Prefix, StringComparison.Ordinal)) continue;
                if (key.Length > c.Prefix.Length && key[c.Prefix.Length] != '_') continue;
                if (best == null || c.Prefix.Length > best.Prefix.Length) best = c;
            }
            return best;
        }

        /// <summary>Nom du modèle du chef <paramref name="id"/>, ou null pour tout autre combattant.</summary>
        public static string? ModelOf(string? id) => Of(id)?.Model;

        /// <summary>Tous les noms de modèle attendus (un par chef).</summary>
        public static IReadOnlyList<string> Models => All.Select(c => c.Model).ToList();
    }
}
