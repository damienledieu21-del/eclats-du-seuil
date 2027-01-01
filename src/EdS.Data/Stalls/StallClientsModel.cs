using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.Validation;

namespace EdS.Data.Stalls
{
    // V3.30.0 (clients de l'étal qui négocient, décision de Damien du 1er janvier 2027) : bloc « clients » de stalls.json, version 6.

    public sealed class StallClientsData
    {
        public int? HagglePercent { get; set; }
        public int? Seconds { get; set; }
        public int? DiscountPercent { get; set; }
        public int? PremiumPercent { get; set; }
        public int? RegularPercent { get; set; }
        public List<StallRegularData?>? Regulars { get; set; }
    }

    public sealed class StallRegularData
    {
        public string? Id { get; set; }
        public string? Name { get; set; }
        public string? Temper { get; set; }
        public string? Look { get; set; }
    }

    /// <summary>V3.30.0 : caractère d'un client de l'étal. Il règle s'il marchande vers le bas ou vers le haut, et comment il finit.</summary>
    public enum StallTemper
    {
        /// <summary>Pressé : demande un peu moins, tranche vite.</summary>
        Hurried = 0,

        /// <summary>Radin : demande le plus gros rabais.</summary>
        Stingy = 1,

        /// <summary>Bavard : ne repart jamais sans sa pièce.</summary>
        Talkative = 2,

        /// <summary>Fidèle (un habitué seulement) : paie volontiers un peu plus.</summary>
        Loyal = 3,

        /// <summary>Difficile sur la qualité.</summary>
        Picky = 4,

        /// <summary>Généreux : arrondit vers le haut.</summary>
        Generous = 5,

        /// <summary>Enfant avec trois sous.</summary>
        Child = 6,

        /// <summary>Connaisseur : paie la marque et la belle pièce.</summary>
        Connoisseur = 7,
    }

    /// <summary>V3.30.0 : un habitué des échoppes du joueur : un habitant nommé, toujours du même caractère et de la même allure.</summary>
    public sealed class StallRegular
    {
        public string Id { get; }

        /// <summary>Clé du nom (« Pernelle, la lavandière » : le nom court s'arrête à la virgule).</summary>
        public string Name { get; }

        public StallTemper Temper { get; }

        /// <summary>Allure (<see cref="StallClientsValidator.Looks"/>) : le modèle du kit des villageois, pour l'affichage.</summary>
        public string Look { get; }

        internal StallRegular(string id, string name, StallTemper temper, string look)
        {
            Id = id;
            Name = name;
            Temper = temper;
            Look = look;
        }
    }

    /// <summary>V3.30.0 : réglages des clients qui négocient, communs aux échoppes (immuable).</summary>
    public sealed class StallClientBook
    {
        /// <summary>Part des clients servis en personne qui marchandent (pour cent).</summary>
        public int HagglePercent { get; }

        /// <summary>Un marchandage laissé sans réponse se finit tout seul, au prix affiché, après tant de secondes de jeu.</summary>
        public int Seconds { get; }

        /// <summary>Rabais et supplément au plus (pour cent du prix affiché ; décision de Damien : 15 et 10).</summary>
        public int DiscountPercent { get; }

        public int PremiumPercent { get; }

        /// <summary>Chance qu'un client soit l'un des habitués qui aiment la pièce voulue (pour cent), s'il en reste un aujourd'hui.</summary>
        public int RegularPercent { get; }

        public IReadOnlyList<StallRegular> Regulars { get; }

        internal StallClientBook(int haggle, int seconds, int discount, int premium, int regular, IEnumerable<StallRegular> regulars)
        {
            HagglePercent = haggle;
            Seconds = seconds;
            DiscountPercent = discount;
            PremiumPercent = premium;
            RegularPercent = regular;
            Regulars = regulars.ToList().AsReadOnly();
        }

        /// <summary>L'habitué <paramref name="id"/>, ou null.</summary>
        public StallRegular? Regular(string? id)
        {
            for (int i = 0; i < Regulars.Count; i++) if (Regulars[i].Id == id) return Regulars[i];
            return null;
        }
    }

    /// <summary>V3.30.0 : contrôle du bloc « clients » (version 6), appelé par le validateur unique <see cref="StallsValidator"/>.</summary>
    public static class StallClientsValidator
    {
        /// <summary>Bornes : les deux premières sont la décision de Damien du 1er janvier 2027 (jamais plus de 15 % de moins ni de 10 % de plus).</summary>
        public const int MaxDiscountPercent = 15, MaxPremiumPercent = 10, MaxHagglePercent = 50, MinSeconds = 10, MaxSeconds = 120, MaxRegulars = SavedStalls.MaxRegulars;

        /// <summary>Caractères (<see cref="StallTemper"/>) tels qu'écrits dans les données et dans les clés de textes.</summary>
        public static readonly IReadOnlyList<string> Tempers = new[] { "hurried", "stingy", "talkative", "loyal", "picky", "generous", "child", "connoisseur" };

        /// <summary>Allures possibles d'un habitué (modèles du kit des villageois), les deux dernières pour un enfant.</summary>
        public static readonly IReadOnlyList<string> Looks = new[] { "paysan", "paysanne", "fermier", "marchande", "vieil_homme", "vieille_femme", "garcon", "fillette" };

        private static readonly Regex TextKey = new Regex(@"^text(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);

        internal static StallClientBook? Validate(ValidationReport r, StallClientsData d, string path, TextCatalog? texts)
        {
            int haggle = Number(r, d.HagglePercent, path + ".hagglePercent", "part des clients qui marchandent", 0, MaxHagglePercent);
            int seconds = Number(r, d.Seconds, path + ".seconds", "durée d'un marchandage (s)", MinSeconds, MaxSeconds);
            int discount = Number(r, d.DiscountPercent, path + ".discountPercent", "rabais au plus (pour cent)", 0, MaxDiscountPercent);
            int premium = Number(r, d.PremiumPercent, path + ".premiumPercent", "supplément au plus (pour cent)", 0, MaxPremiumPercent);
            int regular = Number(r, d.RegularPercent, path + ".regularPercent", "chance d'un habitué (pour cent)", 0, 100);
            var regulars = new List<StallRegular>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (d.Regulars is null) Missing(r, path + ".regulars", "habitués");
            else if (d.Regulars.Count > MaxRegulars) r.Add(path + ".regulars", ValidationCode.OutOfRange, $"au plus {MaxRegulars} habitués.");
            else
                for (int i = 0; i < d.Regulars.Count; i++)
                {
                    string p = $"{path}.regulars[{i}]";
                    if (!(d.Regulars[i] is StallRegularData x)) { Missing(r, p, "habitué"); continue; }
                    bool ok = true;
                    void Refuse(string at, ValidationCode code, string why) { r.Add(at, code, why); ok = false; }
                    if (x.Id is null) { Missing(r, p + ".id", "identifiant"); ok = false; }
                    else if (!SavedRebuild.IsLocalId(x.Id)) Refuse(p + ".id", ValidationCode.InvalidValue, $"habitué « {x.Id} » mal formé.");
                    else if (!ids.Add(x.Id)) Refuse(p + ".id", ValidationCode.DuplicateId, $"habitué « {x.Id} » en double.");
                    if (x.Name is null) { Missing(r, p + ".name", "nom"); ok = false; }
                    else if (x.Name.Length > 200 || !TextKey.IsMatch(x.Name)) Refuse(p + ".name", ValidationCode.InvalidValue, $"clé de texte « {x.Name} » mal formée : « text.… ».");
                    else if (texts != null && !texts.Has(x.Name)) Refuse(p + ".name", ValidationCode.UnknownReference, $"texte « {x.Name} » inconnu.");
                    int temper = -1;
                    if (x.Temper is null) { Missing(r, p + ".temper", "caractère"); ok = false; }
                    else if ((temper = IndexOf(Tempers, x.Temper)) < 0) Refuse(p + ".temper", ValidationCode.UnknownReference, $"caractère « {x.Temper} » inconnu : {string.Join(", ", Tempers)}.");
                    if (x.Look is null) { Missing(r, p + ".look", "allure"); ok = false; }
                    else if (IndexOf(Looks, x.Look) < 0) Refuse(p + ".look", ValidationCode.UnknownReference, $"allure « {x.Look} » inconnue : {string.Join(", ", Looks)}.");
                    else if (temper >= 0 && (temper == (int)StallTemper.Child) != (x.Look == "garcon" || x.Look == "fillette"))
                        Refuse(p + ".look", ValidationCode.InvalidValue, "un enfant a l'allure et le caractère d'un enfant, lui seul.");
                    if (ok) regulars.Add(new StallRegular(x.Id!, x.Name!, (StallTemper)temper, x.Look!));
                }
            return r.IsValid ? new StallClientBook(haggle, seconds, discount, premium, regular, regulars) : null;
        }

        private static int IndexOf(IReadOnlyList<string> names, string name)
        {
            for (int i = 0; i < names.Count; i++) if (names[i] == name) return i;
            return -1;
        }

        private static int Number(ValidationReport r, int? value, string path, string what, int min, int max)
        {
            if (value is null) { Missing(r, path, what); return 0; }
            if (value < min || value > max) { r.Add(path, ValidationCode.OutOfRange, $"{what} : de {min} à {max}."); return 0; }
            return value.Value;
        }

        private static void Missing(ValidationReport r, string path, string what)
        {
            if (!r.HasErrorAtOrAbove(path)) r.Add(path, ValidationCode.MissingField, $"champ obligatoire absent ({what}).");
        }
    }
}
