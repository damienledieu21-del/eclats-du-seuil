using System;
using EdS.Data.Items;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>
    /// V2.87 (essai joué du 1er décembre 2026, défaut 10 : le héros portait une armure de plaques et un heaume alors que l'équipement était
    /// « Gambison » et rien sur la tête) : la famille de vêtements montrée pour chaque partie du corps du héros, d'après les pièces
    /// d'armure portées. Trois familles du pack de vêtements : <c>peasant</c> (étoffe, ou rien de porté), <c>ranger</c> (cuir, gambison,
    /// brigandine) et <c>knight</c> (mailles, fer, plaques). Affichage seulement : rien ne revient vers le moteur.
    /// </summary>
    public sealed class WornArmor : IEquatable<WornArmor>
    {
        public const string Cloth = "peasant";
        public const string Leather = "ranger";
        public const string Metal = "knight";

        public WornArmor(string body, string arms, string legs, string feet, string head, string shoulders)
        {
            Body = body;
            Arms = arms;
            Legs = legs;
            Feet = feet;
            Head = head;
            Shoulders = shoulders;
        }

        /// <summary>Haut du corps (place <c>chest</c>).</summary>
        public string Body { get; }

        /// <summary>Bras : la plus lourde des places <c>bracers</c> et <c>hands</c>.</summary>
        public string Arms { get; }

        public string Legs { get; }
        public string Feet { get; }

        /// <summary>Coiffe : vide (tête nue), <see cref="Leather"/> (coiffe de cuir : capuche) ou <see cref="Metal"/> (casque, heaume).</summary>
        public string Head { get; }

        /// <summary>Épaulières : vide (aucune), sinon leur famille.</summary>
        public string Shoulders { get; }

        /// <summary>
        /// Revue Codex de la PR #301 : identifiants des pièces dont cette armure a été calculée (places de <see cref="HeroArmor.Places"/>),
        /// comparés à chaque image avant tout calcul (aucune allocation tant que rien ne change) ; null : construite à la main.
        /// </summary>
        internal string?[]? Sources { get; set; }

        /// <summary>Rien de porté : le héros en simple étoffe, tête nue.</summary>
        public static readonly WornArmor None = new WornArmor(Cloth, Cloth, Cloth, Cloth, "", "");

        public bool Equals(WornArmor? other) => other is not null && Body == other.Body && Arms == other.Arms && Legs == other.Legs && Feet == other.Feet
            && Head == other.Head && Shoulders == other.Shoulders;

        public override bool Equals(object? obj) => Equals(obj as WornArmor);

        public override int GetHashCode() => (Body + "|" + Arms + "|" + Legs + "|" + Feet + "|" + Head + "|" + Shoulders).GetHashCode();
    }

    /// <summary>V2.87 : ce que le corps du héros montre des pièces d'armure portées (<see cref="WornArmor"/>).</summary>
    public static class HeroArmor
    {
        // Relecture indépendante de la PR #301 : des mots entiers de l'identifiant (« gantelets_de_fer » : gantelets, de, fer), pas des
        // morceaux (« fer » ne doit pas classer un futur « referent »).
        private static readonly string[] MetalWords =
            { "mailles", "fer", "plastron", "plaques", "spalieres", "solerets", "cuissards", "gantelets", "heaume", "casque", "tour", "garde", "capitaine",
              "harnois", "armure" };   // V3.23.27 : le harnois de reflux et l'armure de la rive retrouvée (grottes noyées)

        private static readonly string[] LeatherWords =
            { "cuir", "gambison", "brigandine", "veneur", "cloutes", "renard", "duel", "cuirasse", "mantelet" };

        /// <summary>
        /// Famille d'une pièce d'après les mots de son identifiant : le veneur (cuir) d'abord, puis fer, mailles et plaques
        /// (<see cref="WornArmor.Metal"/>), puis cuir et étoffes rembourrées (<see cref="WornArmor.Leather"/>), sinon étoffe
        /// (<see cref="WornArmor.Cloth"/>).
        /// </summary>
        public static string FamilyOf(string itemId)
        {
            if (itemId is null) throw new ArgumentNullException(nameof(itemId));
            string[] words = itemId.ToLowerInvariant().Split('.', '_');
            if (Array.IndexOf(words, "veneur") >= 0) return WornArmor.Leather;   // la cuirasse et les spalières du veneur sont de cuir
            foreach (string w in MetalWords)
                if (Array.IndexOf(words, w) >= 0) return WornArmor.Metal;
            foreach (string w in LeatherWords)
                if (Array.IndexOf(words, w) >= 0) return WornArmor.Leather;
            return WornArmor.Cloth;
        }

        /// <summary>Revue Codex de la PR #301 : places d'armure lues, dans l'ordre des sources d'une <see cref="WornArmor"/>.</summary>
        internal static readonly string[] Places = { "chest", "bracers", "hands", "legs", "feet", "head", "shoulders" };

        /// <summary>La plus lourde de deux familles (étoffe, cuir, métal).</summary>
        public static string Heavier(string a, string b) => Rank(a) >= Rank(b) ? a : b;

        private static int Rank(string family) => family == WornArmor.Metal ? 2 : family == WornArmor.Leather ? 1 : 0;

        /// <summary>
        /// Ce que montre le héros pour l'équipement porté de <paramref name="inventory"/>. Rend <paramref name="previous"/> lui-même s'il
        /// montre déjà la même chose (appelé à chaque image : rien n'est alloué tant que rien ne change).
        /// </summary>
        public static WornArmor For(Inventory inventory, WornArmor? previous = null)
        {
            if (inventory is null) throw new ArgumentNullException(nameof(inventory));
            // Revue Codex de la PR #301 : les mêmes pièces portées que la dernière fois : rien n'est recalculé ni alloué.
            if (previous?.Sources is string?[] seen)
            {
                bool same = true;
                for (int i = 0; i < Places.Length && same; i++) same = string.Equals(seen[i], inventory.WornAt(Places[i]), StringComparison.Ordinal);
                if (same) return previous;
            }
            var worn = new string?[Places.Length];
            for (int i = 0; i < Places.Length; i++) worn[i] = inventory.WornAt(Places[i]);
            string Family(int i) => worn[i] is string id ? FamilyOf(id) : WornArmor.Cloth;
            string body = Family(0), arms = Heavier(Family(1), Family(2)), legs = Family(3), feet = Family(4);
            string head = worn[5] is string h ? FamilyOf(h) == WornArmor.Metal ? WornArmor.Metal : WornArmor.Leather : "";
            string shoulders = worn[6] is string s ? FamilyOf(s) : "";
            if (previous != null && previous.Body == body && previous.Arms == arms && previous.Legs == legs && previous.Feet == feet && previous.Head == head
                && previous.Shoulders == shoulders)
            {
                previous.Sources = worn;   // autres pièces, même allure : le même objet (pas de rhabillage)
                return previous;
            }
            return new WornArmor(body, arms, legs, feet, head, shoulders) { Sources = worn };
        }
    }
}
