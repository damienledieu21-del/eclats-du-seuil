using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.18 (décision de Damien du 11 décembre 2026 : au moins huit sortes de monstres par donjon, avec des créatures nouvelles) : manière de
    /// montrer une créature nouvelle des donjons tant que son modèle n'est pas fait.
    /// </summary>
    public enum DungeonFallback
    {
        /// <summary>Un corps humain (tenue d'après le premier mot de l'identifiant) ou le personnage de son dossier.</summary>
        Human = 0,

        /// <summary>Le loup, à la hauteur de l'espèce.</summary>
        Wolf = 1,

        /// <summary>Une boule de lumière faite par le code (feu follet, éclat vivant) : jamais un corps.</summary>
        Orb = 2,
    }

    /// <summary>Une espèce nouvelle des donjons (V3.18) : son nom, son rôle de combat, son rendu de repli et le nom de son modèle.</summary>
    public sealed class DungeonSpecies
    {
        public DungeonSpecies(string prefix, string name, string role, DungeonFallback fallback, double height, EchoKind echo, bool voiced, string model, bool made,
            (double R, double G, double B) tint)
        {
            Prefix = prefix;
            Name = name;
            Role = role;
            Fallback = fallback;
            Height = height;
            Echo = echo;
            Voiced = voiced;
            Model = model;
            Made = made;
            Tint = tint;
        }

        /// <summary>Début de l'identifiant de ses créatures (« chauve_souris » pour « chauve_souris_grotte2_v3 »).</summary>
        public string Prefix { get; }

        /// <summary>Nom affiché.</summary>
        public string Name { get; }

        /// <summary>Rôle de combat (une ligne, pour la documentation et les tests).</summary>
        public string Role { get; }

        public DungeonFallback Fallback { get; }

        /// <summary>Hauteur (m) de son modèle, ou du loup de repli.</summary>
        public double Height { get; }

        /// <summary>Rendu d'écho : un mort revenu (gris-bleu), une créature de l'Envers (faille, violet), ou aucun (bête, bandit).</summary>
        public EchoKind Echo { get; }

        /// <summary>A-t-elle la voix de son modèle de repli (grognement du loup) ? Seulement les chiens et les traqueurs.</summary>
        public bool Voiced { get; }

        /// <summary>Nom de son modèle dans <c>Resources/Donjons/Creatures/</c> : il est pris dès que le fichier existe, sans changer le code.</summary>
        public string Model { get; }

        /// <summary>Le modèle est-il livré dans le dépôt (V3.18 : le gisant relevé seulement ; V3.18.1 : tous, sauf le feu follet) ?</summary>
        public bool Made { get; }

        /// <summary>Teinte multipliée à la couleur du repli (loup) ou couleur de la boule de lumière.</summary>
        public (double R, double G, double B) Tint { get; }
    }

    /// <summary>
    /// V3.18 : les dix-neuf espèces nouvelles des donjons des Vallons. Tout part du début de l'identifiant du combattant : nom affiché, rendu de
    /// repli (corps humain, loup à la taille de l'espèce, boule de lumière), rendu d'écho, voix, et le nom du modèle qui la remplacera
    /// (<see cref="Folder"/>). Les espèces d'avant (loups-échos, ours, bandits, moines revenus, rats, araignées et golem de cristal) gardent
    /// leurs règles (<see cref="StyleRules"/>, <see cref="EchoLooks"/>, <see cref="DisplayNames"/>).
    /// </summary>
    public static class DungeonCreatures
    {
        /// <summary>Dossier des modèles des créatures des donjons dans Unity (<c>Resources/Donjons/Creatures/&lt;nom&gt;</c>).</summary>
        public const string Folder = "Donjons/Creatures/", AssetFolder = "Assets/EdS/Modeles/Resources/Donjons/Creatures";

        /// <summary>Hauteur (m) et lueur de la boule de lumière d'un feu follet ou d'un éclat vivant.</summary>
        public const double OrbSize = 0.5, OrbLift = 1.1, OrbLightRange = 4.0, OrbLightIntensity = 1.4;

        private static readonly (double, double, double) Plain = (1.0, 1.0, 1.0);

        /// <summary>Les espèces, dans l'ordre de la documentation (MONDE.md, section V3.18).</summary>
        public static readonly IReadOnlyList<DungeonSpecies> All = Array.AsReadOnly(new[]
        {
            new DungeonSpecies("chauve_souris", "Chauve-souris des cavernes", "essaim : petite, rapide, en groupe, morsure qui fait saigner", DungeonFallback.Wolf, 0.45, EchoKind.None, false, "chauve_souris", true, (0.45, 0.4, 0.42)),
            new DungeonSpecies("salamandre", "Salamandre des profondeurs", "embusquée : ne voit qu'à 4,5 m, bondit en ligne, morsure qui ralentit", DungeonFallback.Wolf, 0.85, EchoKind.None, false, "salamandre", true, (0.9, 0.85, 0.8)),
            new DungeonSpecies("crabe", "Crabe des roches", "blindé : lent, forte armure, pince qui fragilise, balayage en cône", DungeonFallback.Wolf, 0.5, EchoKind.None, false, "crabe_des_roches", true, (0.7, 0.5, 0.45)),
            new DungeonSpecies("crapaud", "Crapaud-buffle", "zone à distance : crachat, flaque d'acide qui reste au sol", DungeonFallback.Wolf, 0.45, EchoKind.None, false, "crapaud_buffle", true, (0.5, 0.65, 0.4)),
            new DungeonSpecies("molosse", "Molosse", "chasseur : flaire à 10 m, court vite, ruée en ligne, morsure qui fait saigner", DungeonFallback.Wolf, 0.8, EchoKind.None, true, "molosse", true, (0.55, 0.45, 0.4)),
            new DungeonSpecies("bandit_brute", "Brute", "élite de mêlée : masse, écrasement qui étourdit, bourrade qui repousse", DungeonFallback.Human, 1.95, EchoKind.None, true, "brute", true, Plain),
            new DungeonSpecies("bandit_alchimiste", "Alchimiste", "artilleur : fiole qui brûle, feu grégeois qui reste au sol", DungeonFallback.Human, 1.75, EchoKind.None, true, "alchimiste", true, Plain),
            new DungeonSpecies("noye_echo", "Noyé revenu", "contrôle : lent, étreinte et râle en cône qui ralentissent", DungeonFallback.Human, 1.8, EchoKind.Returned, true, "noye_revenu", true, Plain),
            new DungeonSpecies("mineur_echo", "Mineur revenu", "perceur : coup de pioche qui fragilise, percée en ligne", DungeonFallback.Human, 1.75, EchoKind.Returned, true, "mineur_revenu", true, Plain),
            new DungeonSpecies("gisant", "Gisant relevé", "garde lourd : statue lente et très blindée, fauchage en cône", DungeonFallback.Human, 1.95, EchoKind.None, false, "gisant_releve", true, Plain),
            new DungeonSpecies("moine_echo_chantre", "Chantre revenu", "soutien : à distance, son psaume protège tous ses alliés, sa plainte fragilise", DungeonFallback.Human, 1.75, EchoKind.Returned, true, "chantre_revenu", true, Plain),
            new DungeonSpecies("moine_echo_copiste", "Copiste revenu", "distance magique : encre noire, verset en ligne", DungeonFallback.Human, 1.75, EchoKind.Returned, true, "copiste_revenu", true, Plain),
            new DungeonSpecies("moine_echo_chapelain", "Chapelain revenu", "élite : crosse, glas en cercle qui étourdit", DungeonFallback.Human, 1.9, EchoKind.Returned, true, "chapelain_revenu", true, Plain),
            new DungeonSpecies("rampant", "Rampant de l'ossuaire", "embusqué en groupe : ne voit qu'à 4 m, griffures rapides qui font saigner", DungeonFallback.Wolf, 0.4, EchoKind.Returned, false, "rampant", true, (0.8, 0.8, 0.75)),
            new DungeonSpecies("fossoyeur_echo", "Fossoyeur revenu", "bousculeur : revers de pelle qui repousse, pelletée en cône qui fragilise", DungeonFallback.Human, 1.8, EchoKind.Returned, true, "fossoyeur_revenu", true, Plain),
            new DungeonSpecies("feu_follet", "Feu follet", "tireur fragile : garde ses distances, étincelle qui brûle, résiste à la magie", DungeonFallback.Orb, 0.5, EchoKind.None, false, "feu_follet", false, (0.55, 0.85, 1.0)),
            new DungeonSpecies("eclat_vivant", "Éclat vivant", "tourelle : dard et rayon en ligne, à distance", DungeonFallback.Orb, 0.6, EchoKind.None, false, "eclat_vivant", true, (0.75, 0.5, 1.0)),
            new DungeonSpecies("traqueur_envers", "Traqueur de l'Envers", "assassin : ne voit qu'à 5 m, très rapide, bond en ligne, lacération", DungeonFallback.Wolf, 0.9, EchoKind.Rift, true, "traqueur_de_l_envers", true, Plain),
            new DungeonSpecies("eveille_echo", "Éveillé perdu", "élite duelliste : taille, onde en cône qui fragilise, percée qui repousse", DungeonFallback.Human, 1.85, EchoKind.Rift, true, "eveille_perdu", true, Plain),
        });

        /// <summary>
        /// L'espèce nouvelle de la créature <paramref name="id"/> (vies suivantes comprises : « gisant_crypte2_v3 »), ou null : le plus long
        /// début d'identifiant qui convient, suivi d'un « _ », d'un chiffre ou de la fin (« crabe_noyees1 », jamais « crabes »).
        /// </summary>
        public static DungeonSpecies? SpeciesOf(string? id)
        {
            string key = (id ?? string.Empty).Trim().ToLowerInvariant();
            DungeonSpecies? best = null;
            foreach (DungeonSpecies s in All)
            {
                if (!key.StartsWith(s.Prefix, StringComparison.Ordinal)) continue;
                if (key.Length > s.Prefix.Length && key[s.Prefix.Length] != '_' && !char.IsDigit(key[s.Prefix.Length])) continue;
                if (best == null || s.Prefix.Length > best.Prefix.Length) best = s;
            }
            return best;
        }

        /// <summary>
        /// Ce qui prend son modèle par son nom dans <see cref="Folder"/> : l'espèce nouvelle de <paramref name="id"/>
        /// (<see cref="SpeciesOf"/>), sinon, depuis la V3.18.1, le chef de donjon dont c'est une forme (<see cref="DungeonChiefs"/> : seuls son
        /// modèle et sa hauteur servent), sinon null. C'est la question que pose le rendu ; les règles d'une espèce (nom, rôle, repli, rendu
        /// d'écho, voix) se demandent à <see cref="SpeciesOf"/>, qui ne rend jamais un chef.
        /// </summary>
        public static DungeonSpecies? Of(string? id) => SpeciesOf(id) ?? DungeonChiefs.Of(id)?.Look;

        /// <summary>Vrai pour une créature d'une espèce nouvelle des donjons (V3.18).</summary>
        public static bool IsNew(string? id) => SpeciesOf(id) != null;

        /// <summary>Vrai pour une créature montrée en boule de lumière sans son modèle (feu follet, éclat vivant).</summary>
        public static bool IsOrb(string? id) => SpeciesOf(id)?.Fallback == DungeonFallback.Orb;

        /// <summary>Nom du modèle de la créature ou du chef <paramref name="id"/> dans <see cref="Folder"/> (« Chefs/… » pour un chef), ou null.</summary>
        public static string? ModelOf(string? id) => Of(id)?.Model;

        /// <summary>Les modèles d'espèce livrés dans le dépôt (V3.18 : le gisant relevé ; V3.18.1 : tous, sauf le feu follet, boule de lumière).</summary>
        public static IReadOnlyList<string> MadeModels => All.Where(s => s.Made).Select(s => s.Model).ToList();

        /// <summary>
        /// Tous les noms de modèle attendus sous <see cref="AssetFolder"/> (un par espèce, puis, V3.18.1, un par chef : « Chefs/&lt;nom&gt; ») :
        /// un fichier de ce nom est pris par le rendu, et passé en « Legacy » par la préparation de l'éditeur.
        /// </summary>
        public static IReadOnlyList<string> Models => All.Select(s => s.Model).Concat(DungeonChiefs.All.Select(c => c.Look.Model)).ToList();
    }
}
