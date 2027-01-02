using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace EdS.Data.Saves
{
    /// <summary>
    /// V3.30.1 (sauvegarde v50) : un petit fait du joueur que rien d'autre ne date (une chasse, un revers, une créature rare battue, le concours du
    /// lac) : ce que c'était, quand et où. Ses mots, sa durée et son lieu-dit viennent du catalogue des rumeurs.
    /// </summary>
    public sealed class SavedRumorMoment
    {
        /// <summary>Coordonnées (m) et nombre de bêtes au plus (bornes techniques).</summary>
        public const int MaxCoordinate = 4096, MaxCount = 100;

        /// <summary>Famille de bêtes ou fait du catalogue des rumeurs (« loup », « defaite »).</summary>
        public string Id { get; }

        /// <summary>Jour du monde et minute du jour.</summary>
        public long Day { get; }
        public int Minute { get; }

        public int X { get; }
        public int Z { get; }

        /// <summary>Bêtes battues (1 pour les autres faits).</summary>
        public int Count { get; }

        /// <summary>La créature rare nommée du fait, ou null.</summary>
        public string? Rare { get; }

        /// <summary>Clé du fait : un même fait n'arrive qu'une fois à une minute donnée (« loup@12/870 »).</summary>
        public string Key => Id + "@" + Day.ToString(CultureInfo.InvariantCulture) + "/" + Minute.ToString(CultureInfo.InvariantCulture);

        public SavedRumorMoment(string id, long day, int minute, int x, int z, int count = 1, string? rare = null)
        {
            if (!SavedRebuild.IsLocalId(id)) throw new ArgumentException($"Fait « {id} » hors du format des sauvegardes.", nameof(id));
            if (day < 0 || day > SavedEvent.MaxDay) throw new ArgumentOutOfRangeException(nameof(day), $"Jour hors de [0, {SavedEvent.MaxDay}].");
            if (minute < 0 || minute > SavedRumors.LastMinute) throw new ArgumentOutOfRangeException(nameof(minute), $"Minute hors de [0, {SavedRumors.LastMinute}].");
            if (x < -MaxCoordinate || x > MaxCoordinate) throw new ArgumentOutOfRangeException(nameof(x), $"Place hors de [−{MaxCoordinate}, {MaxCoordinate}].");
            if (z < -MaxCoordinate || z > MaxCoordinate) throw new ArgumentOutOfRangeException(nameof(z), $"Place hors de [−{MaxCoordinate}, {MaxCoordinate}].");
            if (count < 1 || count > MaxCount) throw new ArgumentOutOfRangeException(nameof(count), $"De 1 à {MaxCount} bêtes.");
            if (rare != null && !SavedRebuild.IsLocalId(rare)) throw new ArgumentException($"Créature rare « {rare} » hors du format des sauvegardes.", nameof(rare));
            Id = id;
            Day = day;
            Minute = minute;
            X = x;
            Z = z;
            Count = count;
            Rare = rare;
        }

        /// <summary>Même chasse, <paramref name="count"/> bêtes (100 au plus).</summary>
        public SavedRumorMoment WithCount(int count) => new SavedRumorMoment(Id, Day, Minute, X, Z, Math.Min(MaxCount, count), Rare);
    }

    /// <summary>V3.30.1 (sauvegarde v50) : le mot du joueur sur une rumeur : la vérité rétablie, ou un peu plus ; où et quand il l'a dit.</summary>
    public sealed class SavedRumorWord
    {
        /// <summary>Clé du fait (« noces@41 », « loup@12/870 ») et lieu des rumeurs.</summary>
        public string Deed { get; }
        public string Relay { get; }

        public long Day { get; }
        public int Minute { get; }
        public bool Boast { get; }

        public SavedRumorWord(string deed, string relay, long day, int minute, bool boast)
        {
            if (!SavedRumors.IsDeedKey(deed)) throw new ArgumentException($"Fait « {deed} » hors du format des sauvegardes.", nameof(deed));
            if (!SavedRebuild.IsLocalId(relay)) throw new ArgumentException($"Lieu « {relay} » hors du format des sauvegardes.", nameof(relay));
            if (day < 0 || day > SavedEvent.MaxDay) throw new ArgumentOutOfRangeException(nameof(day), $"Jour hors de [0, {SavedEvent.MaxDay}].");
            if (minute < 0 || minute > SavedRumors.LastMinute) throw new ArgumentOutOfRangeException(nameof(minute), $"Minute hors de [0, {SavedRumors.LastMinute}].");
            Deed = deed;
            Relay = relay;
            Day = day;
            Minute = minute;
            Boast = boast;
        }
    }

    /// <summary>V3.30.1 (sauvegarde v50) : une piste entendue : où, de qui (un PNJ, ou null : quelqu'un du lieu), et si on l'en a déjà remercié.</summary>
    public sealed class SavedRumorLead
    {
        /// <summary>Clé de la piste au catalogue (« treasure.coffre_du_gue », « rare.dame_grise »).</summary>
        public string Lead { get; }
        public string Relay { get; }
        public string? Npc { get; }

        /// <summary>Suivie jusqu'au bout, et on lui en a dit un mot : une seule fois.</summary>
        public bool Thanked { get; }

        public SavedRumorLead(string lead, string relay, string? npc = null, bool thanked = false)
        {
            if (!SavedRumors.IsLeadKey(lead)) throw new ArgumentException($"Piste « {lead} » hors du format des sauvegardes.", nameof(lead));
            if (!SavedRebuild.IsLocalId(relay)) throw new ArgumentException($"Lieu « {relay} » hors du format des sauvegardes.", nameof(relay));
            if (npc != null && !SavedRumors.IsNpcId(npc)) throw new ArgumentException($"PNJ « {npc} » hors du format des sauvegardes.", nameof(npc));
            Lead = lead;
            Relay = relay;
            Npc = npc;
            Thanked = thanked;
        }
    }

    /// <summary>
    /// V3.30.1 (sauvegarde v50, accord de Damien du 1er janvier 2027, 23 h 40 : les petits faits se gardent d'une partie à l'autre) : la mémoire des
    /// rumeurs du personnage, et rien de plus : les nouvelles elles-mêmes se recalculent. Immuable. Un identifiant bien formé que le catalogue n'a
    /// plus se lit ; l'aventure l'oublie (une partie n'est jamais perdue pour une rumeur).
    /// </summary>
    public sealed class SavedRumors
    {
        /// <summary>Bornes techniques, celles du catalogue (<c>RumorsValidator</c>) pour les pistes et les faits datés.</summary>
        public const int MaxMoments = 24, MaxWords = 32, MaxLeads = 128, MaxMinutes = 128, MaxStallDays = 8;

        /// <summary>Dernière minute du jour ; pour un fait daté : « on ne sait pas à quelle heure », il se sait au matin suivant.</summary>
        public const int LastMinute = 1439;

        public static readonly SavedRumors Empty = new SavedRumors(null, null, null, null, null);

        /// <summary>Petits faits, du plus ancien au dernier ; une clé (fait, jour, minute) n'y est qu'une fois.</summary>
        public IReadOnlyList<SavedRumorMoment> Moments { get; }

        /// <summary>Mots du joueur, du plus ancien au dernier.</summary>
        public IReadOnlyList<SavedRumorWord> Words { get; }

        /// <summary>Pistes entendues, dans l'ordre ; une piste n'y est qu'une fois.</summary>
        public IReadOnlyList<SavedRumorLead> Leads { get; }

        /// <summary>Minute des faits que la partie ne date que du jour (« noces@41 »), en ordre ordinal.</summary>
        public IReadOnlyList<KeyValuePair<string, int>> Minutes { get; }

        /// <summary>Jours du monde où le héros a vendu en personne à un étal, croissants (l'étal lui-même ne garde que la journée en cours).</summary>
        public IReadOnlyList<long> StallDays { get; }

        public bool IsEmpty => Moments.Count == 0 && Words.Count == 0 && Leads.Count == 0 && Minutes.Count == 0 && StallDays.Count == 0;

        /// <exception cref="ArgumentException">Liste au-delà de sa borne, doublon, jour d'étal qui recule, clé ou minute hors du format.</exception>
        public SavedRumors(IEnumerable<SavedRumorMoment>? moments, IEnumerable<SavedRumorWord>? words, IEnumerable<SavedRumorLead>? leads,
            IEnumerable<KeyValuePair<string, int>>? minutes, IEnumerable<long>? stallDays)
        {
            Moments = Bounded(moments, MaxMoments, "petits faits", nameof(moments));
            Words = Bounded(words, MaxWords, "mots du joueur", nameof(words));
            Leads = Bounded(leads, MaxLeads, "pistes", nameof(leads));
            Minutes = Bounded(minutes?.OrderBy(m => m.Key, StringComparer.Ordinal), MaxMinutes, "minutes de faits datés", nameof(minutes));
            StallDays = Bounded(stallDays, MaxStallDays, "jours d'étal", nameof(stallDays));
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (SavedRumorMoment m in Moments) if (!seen.Add(m.Key)) throw new ArgumentException($"Fait « {m.Key} » en double.", nameof(moments));
            seen.Clear();
            foreach (SavedRumorLead l in Leads) if (!seen.Add(l.Lead)) throw new ArgumentException($"Piste « {l.Lead} » en double.", nameof(leads));
            seen.Clear();
            foreach (KeyValuePair<string, int> m in Minutes)
            {
                if (!IsDatedDeed(m.Key)) throw new ArgumentException($"Fait daté « {m.Key} » hors du format des sauvegardes.", nameof(minutes));
                if (m.Value < 0 || m.Value > LastMinute) throw new ArgumentOutOfRangeException(nameof(minutes), $"Minute hors de [0, {LastMinute}] (« {m.Key} »).");
                if (!seen.Add(m.Key)) throw new ArgumentException($"Fait daté « {m.Key} » en double.", nameof(minutes));
            }
            for (int i = 0; i < StallDays.Count; i++)
            {
                if (StallDays[i] < 0 || StallDays[i] > SavedEvent.MaxDay) throw new ArgumentOutOfRangeException(nameof(stallDays), $"Jour hors de [0, {SavedEvent.MaxDay}].");
                if (i > 0 && StallDays[i] <= StallDays[i - 1]) throw new ArgumentException("Jours d'étal : croissants, sans doublon.", nameof(stallDays));
            }
        }

        private static IReadOnlyList<T> Bounded<T>(IEnumerable<T>? items, int most, string what, string name)
        {
            List<T> list = items?.ToList() ?? new List<T>();
            if (list.Count > most) throw new ArgumentException($"{list.Count} {what}, au plus {most}.", name);
            foreach (T item in list) if (item is null) throw new ArgumentNullException(name);
            return list.AsReadOnly();
        }

        /// <summary>« noces@41 » (fait daté du jour) ou « loup@12/870 » (petit fait, daté à la minute).</summary>
        public static bool IsDeedKey(string? key)
        {
            int at = key?.IndexOf('@') ?? -1;
            if (at < 0 || !SavedRebuild.IsLocalId(key!.Substring(0, at))) return false;
            string when = key.Substring(at + 1);
            int slash = when.IndexOf('/');
            return slash < 0 ? IsNumber(when, SavedEvent.MaxDay) : IsNumber(when.Substring(0, slash), SavedEvent.MaxDay) && IsNumber(when.Substring(slash + 1), LastMinute);
        }

        /// <summary>« noces@41 » : un fait que la partie ne date que du jour.</summary>
        public static bool IsDatedDeed(string? key) => IsDeedKey(key) && key!.IndexOf('/') < 0;

        /// <summary>« sorte.identifiant » (trésor, pierre, carte, énigme, chasse, cloche, créature rare, événement, concours).</summary>
        public static bool IsLeadKey(string? key)
        {
            int dot = key?.IndexOf('.') ?? -1;
            return dot > 0 && SavedRebuild.IsLocalId(key!.Substring(0, dot)) && SavedRebuild.IsLocalId(key.Substring(dot + 1));
        }

        public static bool IsNpcId(string? id) => id != null && id.StartsWith("npc.", StringComparison.Ordinal) && SavedRebuild.IsLocalId(id.Substring(4));

        /// <summary>Un entier écrit comme nous l'écrivons : ni signe, ni zéro en tête, ni dépassement.</summary>
        private static bool IsNumber(string text, long most) =>
            long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long n) && n <= most && n.ToString(CultureInfo.InvariantCulture) == text;

        /// <summary>La minute gardée du fait daté <paramref name="deed"/>, ou null.</summary>
        public int? MinuteOf(string deed)
        {
            for (int i = 0; i < Minutes.Count; i++) if (Minutes[i].Key == deed) return Minutes[i].Value;
            return null;
        }

        public SavedRumorLead? Lead(string key)
        {
            for (int i = 0; i < Leads.Count; i++) if (Leads[i].Lead == key) return Leads[i];
            return null;
        }

        /// <summary>Un petit fait de plus (le plus ancien s'oublie au-delà de <see cref="MaxMoments"/>) ; déjà gardé : le même, à jour, à la fin.</summary>
        public SavedRumors With(SavedRumorMoment moment)
        {
            if (moment is null) throw new ArgumentNullException(nameof(moment));
            List<SavedRumorMoment> next = Moments.Where(m => m.Key != moment.Key).Append(moment).ToList();
            return new SavedRumors(next.Skip(Math.Max(0, next.Count - MaxMoments)), Words, Leads, Minutes, StallDays);
        }

        /// <summary>Un mot de plus (le plus ancien s'oublie au-delà de <see cref="MaxWords"/>).</summary>
        public SavedRumors With(SavedRumorWord word)
        {
            if (word is null) throw new ArgumentNullException(nameof(word));
            return new SavedRumors(Moments, Words.Skip(Math.Max(0, Words.Count + 1 - MaxWords)).Append(word), Leads, Minutes, StallDays);
        }

        /// <summary>Une piste entendue, ou son nouvel état ; pleine (bien plus de pistes que le catalogue), la mémoire ne change pas.</summary>
        public SavedRumors With(SavedRumorLead lead)
        {
            if (lead is null) throw new ArgumentNullException(nameof(lead));
            bool known = Lead(lead.Lead) != null;
            if (!known && Leads.Count >= MaxLeads) return this;
            return new SavedRumors(Moments, Words, known ? Leads.Select(l => l.Lead == lead.Lead ? lead : l) : Leads.Append(lead), Minutes, StallDays);
        }
    }
}
