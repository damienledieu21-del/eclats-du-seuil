using System;
using System.Collections.Generic;
using System.Globalization;
using EdS.Data.Rumors;
using EdS.Simulation.Randomness;

namespace EdS.World
{
    /// <summary>V3.30.1 : ce qui change dans une nouvelle qui passe de bouche en bouche.</summary>
    public enum RumorTwist
    {
        None = 0,
        Number = 1,
        Size = 2,
        Where = 3,
        Who = 4,
        Hero = 5,
    }

    /// <summary>
    /// V3.30.1 : une version d'une nouvelle. Le sujet (le loup, Mâchefer, la noce) n'en fait pas partie : il ne change jamais, chaque maillon
    /// reste reconnaissable. Le nombre et la taille ne grossissent pas ensemble : qui dit « un seul, mais énorme » ne dit plus « dix ».
    /// </summary>
    public readonly struct RumorShape : IEquatable<RumorShape>
    {
        /// <summary>Degrés au plus du nombre et de la taille ; du héros, en plus ou en moins.</summary>
        public const int MaxStep = 3, MaxHero = 2;

        /// <summary>Nombre et taille : degrés de 0 (le vrai) à <see cref="MaxStep"/>.</summary>
        public int Number { get; }
        public int Size { get; }

        /// <summary>Lieu et compagnie : 0, le vrai (ou rien) ; sinon un tirage, réduit par qui parle à la longueur de ses listes.</summary>
        public int Where { get; }
        public int Who { get; }

        /// <summary>Le héros : plus grand (jusqu'à 2) ou plus maladroit (jusqu'à −2).</summary>
        public int Hero { get; }

        /// <summary>Ce qui a changé en dernier : c'est ce qu'on raconte d'abord.</summary>
        public RumorTwist Accent { get; }

        public RumorShape(int number, int size, int where, int who, int hero, RumorTwist accent)
        {
            Number = number;
            Size = size;
            Where = where;
            Who = who;
            Hero = hero;
            Accent = accent;
        }

        /// <summary>La vérité, sans rien de plus.</summary>
        public bool IsTrue => Number == 0 && Size == 0 && Where == 0 && Who == 0 && Hero == 0;

        /// <summary>De combien elle s'est éloignée du vrai.</summary>
        public int Degree => Number + Size + (Where > 0 ? 1 : 0) + (Who > 0 ? 1 : 0) + Math.Abs(Hero);

        public bool Equals(RumorShape o) => Number == o.Number && Size == o.Size && Where == o.Where && Who == o.Who && Hero == o.Hero && Accent == o.Accent;
        public override bool Equals(object? obj) => obj is RumorShape s && Equals(s);
        public override int GetHashCode() => unchecked(((((Number * 5 + Size) * 1031 + Where) * 1031 + Who) * 7 + Hero) * 7 + (int)Accent);
        public override string ToString() => $"nombre {Number}, taille {Size}, lieu {Where}, qui {Who}, héros {Hero} ({Accent})";
    }

    /// <summary>V3.30.1 : un fait du joueur dont on parle, daté du jour et de la minute du monde, à une place des Vallons.</summary>
    public sealed class RumorDeed
    {
        /// <summary>Clé stable (« noces@41 », « loup@12/870 ») : tous les tirages de sa vie en dépendent.</summary>
        public string Key { get; }

        /// <summary>Racine de ses textes (celle du fait au catalogue, ou de la famille de bêtes).</summary>
        public string Text { get; }
        public RumorForm Form { get; }
        public RumorTruth Truth { get; }
        public long Day { get; }
        public int Minute { get; }
        public int X { get; }
        public int Z { get; }

        /// <summary>Jours du monde pendant lesquels on en parle, depuis le fait.</summary>
        public int Days { get; }

        /// <summary>Le vrai nombre (bêtes battues) ; 1 pour les autres faits.</summary>
        public int Count { get; }

        /// <summary>Le lieu-dit du fait (zone), ou null.</summary>
        public string? Place { get; }

        /// <summary>Texte du jeu cité par le fait (le nom de la créature rare), ou null.</summary>
        public string? Name { get; }

        public RumorDeed(string key, string text, RumorForm form, RumorTruth truth, long day, int minute, int x, int z, int days, int count = 1, string? place = null,
            string? name = null)
        {
            if (day < 0) throw new ArgumentOutOfRangeException(nameof(day));
            if (minute < 0 || minute >= WorldClock.MinutesPerDay) throw new ArgumentOutOfRangeException(nameof(minute));
            if (days < 1) throw new ArgumentOutOfRangeException(nameof(days));
            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count));
            Key = key ?? throw new ArgumentNullException(nameof(key));
            Text = text ?? throw new ArgumentNullException(nameof(text));
            Form = form;
            Truth = truth;
            Day = day;
            Minute = minute;
            X = x;
            Z = z;
            Days = days;
            Count = count;
            Place = place;
            Name = name;
        }

        /// <summary>Le moment du fait, en minutes du monde depuis le premier jour.</summary>
        public long At => checked(Day * WorldClock.MinutesPerDay + Minute);

        /// <summary>Même fait, <paramref name="count"/> bêtes (la chasse continue).</summary>
        public RumorDeed WithCount(int count) => new RumorDeed(Key, Text, Form, Truth, Day, Minute, X, Z, Days, count, Place, Name);
    }

    /// <summary>
    /// V3.30.1 : le mot du joueur sur une rumeur, à un endroit et à une minute du monde : la vérité rétablie, ou une exagération de plus. Il court
    /// comme la rumeur, avec les prochains départs, et s'oublie <see cref="RumorRules.WordDays"/> jours après son arrivée. Gardé par la sauvegarde (version 50).
    /// </summary>
    public readonly struct RumorWord
    {
        public RumorWord(string deed, string relay, long at, bool boast)
        {
            Deed = deed;
            Relay = relay;
            At = at;
            Boast = boast;
        }

        public string Deed { get; }
        public string Relay { get; }
        public long At { get; }
        public bool Boast { get; }
    }

    /// <summary>V3.30.1 : une nouvelle telle qu'on la dit à un endroit, à un moment.</summary>
    public sealed class RumorTelling
    {
        public RumorDeed Deed { get; }
        public RumorRelay Relay { get; }
        public RumorShape Shape { get; }

        /// <summary>D'où elle est venue (null : on l'a su ici d'abord), par qui, et ce qu'on y disait.</summary>
        public RumorLink? Link { get; }
        public RumorShape Before { get; }

        /// <summary>Minute du monde où elle est arrivée ici.</summary>
        public long Arrived { get; }

        /// <summary>On n'en parle presque plus.</summary>
        public bool Fading { get; }

        internal RumorTelling(RumorDeed deed, RumorRelay relay, RumorShape shape, RumorLink? link, RumorShape before, long arrived, bool fading)
        {
            Deed = deed;
            Relay = relay;
            Shape = shape;
            Link = link;
            Before = before;
            Arrived = arrived;
            Fading = fading;
        }
    }

    /// <summary>
    /// V3.30.1 (« les villageois se souviennent », décisions de Damien du 1er janvier 2027) : règles pures et déterministes du voyage d'une
    /// nouvelle. Rien n'est simulé ni gardé : du fait (sa clé, son jour, sa place) et de la minute du monde, on recalcule où elle est arrivée, par
    /// qui, et ce qu'elle est devenue.
    /// <list type="bullet">
    /// <item><b>Source</b> : le lieu le plus proche du fait. On le sait au pas d'un marcheur (<see cref="MetersPerMinute"/>) ; un fait de la nuit
    /// s'apprend au matin (<see cref="Morning"/>).</item>
    /// <item><b>Trajet</b> : par ceux qui font le chemin chaque jour (<see cref="RumorLink"/>, à leur heure), le premier arrivé (<see cref="Roads"/>).
    /// Le chemin ne dépend que de la source : la version d'un lieu ne change pas selon l'heure du fait.</item>
    /// <item><b>Déformation</b> : à chaque porteur, une seule chose change (<see cref="Pass"/>), tirée par un <see cref="Pcg32"/> sur la clé du fait
    /// et du lien, selon son caractère, et plus fort sur une longue route ; puis l'endroit la redit à sa façon tous les
    /// <see cref="RetellDays"/> jours (deux fois au plus).</item>
    /// <item><b>Danger et trésor</b> : jamais déformés (<see cref="ShapeAt"/> rend la vérité, quoi qu'il arrive).</item>
    /// </list>
    /// </summary>
    public static class RumorRules
    {
        /// <summary>Pas d'un témoin (m par minute du monde, celui des habitants) ; heure où l'on sort le matin et où l'on rentre (minutes).</summary>
        public const int MetersPerMinute = 8, Morning = 5 * 60 + 30, Evening = 22 * 60;

        /// <summary>Un porteur ne repart pas avec une nouvelle apprise à l'instant (minutes) ; longue route (minutes), où elle grossit d'un degré de plus.</summary>
        public const int LearnMinutes = 5, LongRoad = 150;

        /// <summary>Jours au bout desquels un endroit redit la nouvelle à sa façon ; redites au plus ; jours d'effet d'un mot du joueur.</summary>
        public const int RetellDays = 2, MaxRetells = 2, WordDays = 3;

        /// <summary>Chance, en pour cent, qu'un conteur change ce que son caractère lui fait changer (sinon, autre chose).</summary>
        public const int TemperPercent = 75;

        /// <summary>Chance, en pour cent, qu'un porteur fidèle change tout de même quelque chose, d'un degré.</summary>
        public const int PlainPercent = 20;

        /// <summary>Le lieu où l'on se tient (zone des lieux) : le premier du catalogue dont le rayon le contient, ou null.</summary>
        public static RumorRelay? RelayAt(RumorsBook book, double x, double z)
        {
            if (book is null) throw new ArgumentNullException(nameof(book));
            for (int i = 0; i < book.Relays.Count; i++)   // demandé souvent : sans énumérateur
            {
                RumorRelay r = book.Relays[i];
                if ((r.X - x) * (r.X - x) + (r.Z - z) * (r.Z - z) <= (double)r.Radius * r.Radius) return r;
            }
            return null;
        }

        /// <summary>Le lieu dont <paramref name="zone"/> est un intérieur, ou null.</summary>
        public static RumorRelay? RelayIn(RumorsBook book, string zone)
        {
            if (book is null) throw new ArgumentNullException(nameof(book));
            for (int k = 0; k < book.Relays.Count; k++)
                for (int i = 0; i < book.Relays[k].Interiors.Count; i++) if (book.Relays[k].Interiors[i] == zone) return book.Relays[k];
            return null;
        }

        /// <summary>Le lieu le plus proche de la place d'un fait : ses premiers témoins (à égalité, le premier du catalogue).</summary>
        public static RumorRelay Origin(RumorsBook book, int x, int z)
        {
            if (book is null) throw new ArgumentNullException(nameof(book));
            RumorRelay best = book.Relays[0];
            long least = long.MaxValue;
            foreach (RumorRelay r in book.Relays)
            {
                long d = Distance2(r.X - x, r.Z - z);
                if (d >= least) continue;
                least = d;
                best = r;
            }
            return best;
        }

        private static long Distance2(long dx, long dz) => checked(dx * dx + dz * dz);

        private static int Root(long square)
        {
            long r = (long)Math.Sqrt(square);
            while (r * r > square) r--;
            while ((r + 1) * (r + 1) <= square) r++;
            return checked((int)r);
        }

        /// <summary>Minute du monde où le lieu <paramref name="origin"/> apprend le fait.</summary>
        public static long Known(RumorDeed deed, RumorRelay origin)
        {
            if (deed is null) throw new ArgumentNullException(nameof(deed));
            if (origin is null) throw new ArgumentNullException(nameof(origin));
            int away = Math.Max(0, Root(Distance2(origin.X - deed.X, origin.Z - deed.Z)) - origin.Radius);
            long at = checked(deed.At + LearnMinutes + away / MetersPerMinute);
            int minute = (int)(at % WorldClock.MinutesPerDay);
            if (minute < Morning) return at - minute + Morning;
            return minute < Evening ? at : at - minute + WorldClock.MinutesPerDay + Morning;
        }

        /// <summary>
        /// Par quel lien la nouvelle partie de <paramref name="origin"/> arrive à chaque lieu : le premier porteur arrivé, pour une nouvelle sue à
        /// <see cref="RoadFrom"/> (attente des départs comprise ; liens du catalogue dans l'ordre à égalité). Une heure fixe : le chemin, donc la
        /// version de chaque lieu, ne dépend que de la source. La source n'y est pas.
        /// </summary>
        public static IReadOnlyDictionary<string, RumorLink> Roads(RumorsBook book, RumorRelay origin)
        {
            if (book is null) throw new ArgumentNullException(nameof(book));
            if (origin is null) throw new ArgumentNullException(nameof(origin));
            var road = new Dictionary<string, RumorLink>(StringComparer.Ordinal);
            var known = new Dictionary<string, long>(StringComparer.Ordinal) { [origin.Id] = RoadFrom };
            var done = new HashSet<string>(StringComparer.Ordinal);
            while (true)
            {
                string? at = null;
                foreach (RumorRelay r in book.Relays)
                    if (!done.Contains(r.Id) && known.TryGetValue(r.Id, out long d) && (at is null || d < known[at])) at = r.Id;
                if (at is null) return road;
                done.Add(at);
                foreach (RumorLink l in book.Links)
                {
                    if (l.From != at) continue;
                    long there = Carried(l, known[at]);
                    if (known.TryGetValue(l.To, out long already) && already <= there) continue;
                    known[l.To] = there;
                    road[l.To] = l;
                }
            }
        }

        /// <summary>Heure (minutes) où l'on suppose la nouvelle sue pour tracer ses chemins : midi.</summary>
        public const int RoadFrom = 12 * 60;

        /// <summary>Le prochain départ du porteur à partir de <paramref name="at"/>, puis la route.</summary>
        private static long Carried(RumorLink link, long at)
        {
            long ready = checked(at + LearnMinutes), day = ready - ready % WorldClock.MinutesPerDay, leave = day + link.Leave;
            return checked((leave >= ready ? leave : leave + WorldClock.MinutesPerDay) + link.Minutes);
        }

        /// <summary>Ce que le porteur de caractère <paramref name="temper"/> fait d'une version, pour un fait qui se raconte (jamais un danger ni un trésor).</summary>
        public static RumorShape Pass(RumorShape shape, RumorForm form, RumorTemper temper, bool longRoad, Pcg32 random)
        {
            if (random is null) throw new ArgumentNullException(nameof(random));
            RumorTwist[] allowed = Allowed(form);
            if (allowed.Length == 0) return shape;
            if (temper == RumorTemper.Plain && random.NextBounded(100) >= PlainPercent) return shape;
            RumorTwist twist = Favourite(temper, random);
            if (random.NextBounded(100) >= TemperPercent || Array.IndexOf(allowed, twist) < 0) twist = allowed[random.NextBounded((uint)allowed.Length)];
            int step = (temper == RumorTemper.Boaster || temper == RumorTemper.Storyteller ? 2 : 1) + (longRoad && temper != RumorTemper.Plain ? 1 : 0);
            int draw = 1 + (int)random.NextBounded(1000);
            switch (twist)
            {
                case RumorTwist.Number: return new RumorShape(Math.Min(RumorShape.MaxStep, shape.Number + step), 0, shape.Where, shape.Who, shape.Hero, twist);
                case RumorTwist.Size: return new RumorShape(0, Math.Min(RumorShape.MaxStep, shape.Size + step), shape.Where, shape.Who, shape.Hero, twist);
                case RumorTwist.Where: return new RumorShape(shape.Number, shape.Size, draw, shape.Who, shape.Hero, twist);
                case RumorTwist.Who: return new RumorShape(shape.Number, shape.Size, shape.Where, draw, shape.Hero, twist);
                default:
                    int toward = temper == RumorTemper.Jealous ? -1 : temper == RumorTemper.Muddled && draw % 2 == 0 ? -1 : 1;
                    return new RumorShape(shape.Number, shape.Size, shape.Where, shape.Who, Math.Max(-RumorShape.MaxHero, Math.Min(RumorShape.MaxHero, shape.Hero + toward * step)),
                        twist);
            }
        }

        /// <summary>Ce qui peut changer dans cette sorte de récit. L'endroit d'un adversaire à nom ne change pas : il mène à un lieu dangereux.</summary>
        public static RumorTwist[] Allowed(RumorForm form)
        {
            switch (form)
            {
                case RumorForm.Beast: return BeastTwists;
                case RumorForm.Foe:
                case RumorForm.Treat: return FoeTwists;
                case RumorForm.Work: return WorkTwists;
                default: return Array.Empty<RumorTwist>();
            }
        }

        private static readonly RumorTwist[] BeastTwists = { RumorTwist.Number, RumorTwist.Size, RumorTwist.Where, RumorTwist.Who, RumorTwist.Hero };
        private static readonly RumorTwist[] FoeTwists = { RumorTwist.Number, RumorTwist.Size, RumorTwist.Who, RumorTwist.Hero };
        private static readonly RumorTwist[] WorkTwists = { RumorTwist.Number, RumorTwist.Who, RumorTwist.Hero };

        private static RumorTwist Favourite(RumorTemper temper, Pcg32 random)
        {
            switch (temper)
            {
                case RumorTemper.Boaster: return RumorTwist.Number;
                case RumorTemper.Storyteller: return RumorTwist.Size;
                case RumorTemper.Muddled: return random.NextBounded(2) == 0 ? RumorTwist.Where : RumorTwist.Who;
                case RumorTemper.Plain: return RumorTwist.Who;
                default: return RumorTwist.Hero;
            }
        }

        /// <summary>
        /// Le nombre raconté pour un vrai nombre et un degré : le vrai ; puis le double et un peu ; puis dix au moins ; puis trente au moins. Cent au plus,
        /// et toujours un nombre rond au-dessus de dix.
        /// </summary>
        public static int Told(int count, int step)
        {
            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count));
            if (step <= 0) return count;
            long n = step == 1 ? Math.Max(3, 2L * count + 1) : step == 2 ? Math.Max(10, 4L * count) : Math.Max(30, 10L * count);
            if (n <= 10) return (int)n;
            foreach (int round in Rounds) if (n <= round) return round;
            return 100;
        }

        private static readonly int[] Rounds = { 12, 15, 20, 30, 40, 50, 60, 80, 100 };

        private static RumorShape Hop(RumorDeed deed, RumorShape shape, RumorTemper temper, bool longRoad, string step) =>
            Pass(shape, deed.Form, temper, longRoad, new Pcg32(Loot.Fnv1a("rumeur/" + deed.Key + "/" + step), Stream));

        private static readonly ulong Stream = Loot.Fnv1a("rumors");

        /// <summary>
        /// La nouvelle telle qu'on la dit au lieu <paramref name="relay"/> à la minute du monde <paramref name="now"/>, ou null : pas encore arrivée,
        /// ou oubliée (<see cref="RumorDeed.Days"/> jours après le fait). <paramref name="words"/> : les mots du joueur, du plus ancien au dernier.
        /// </summary>
        public static RumorTelling? At(RumorsBook book, RumorDeed deed, RumorRelay relay, long now, IReadOnlyList<RumorWord>? words = null)
        {
            if (deed is null) throw new ArgumentNullException(nameof(deed));
            if (relay is null) throw new ArgumentNullException(nameof(relay));
            RumorRelay origin = Origin(book, deed.X, deed.Z);
            return At(book, deed, relay, now, words, Roads(book, origin), origin);
        }

        internal static RumorTelling? At(RumorsBook book, RumorDeed deed, RumorRelay relay, long now, IReadOnlyList<RumorWord>? words, IReadOnlyDictionary<string, RumorLink> roads,
            RumorRelay origin)
        {
            long life = checked((long)deed.Days * WorldClock.MinutesPerDay);
            if (now < deed.At || now >= deed.At + life) return null;
            var path = new List<RumorLink>();
            for (string at = relay.Id; at != origin.Id;)
            {
                if (!roads.TryGetValue(at, out RumorLink l)) return null;
                path.Add(l);
                at = l.From;
            }
            path.Reverse();
            var arrivals = new long[path.Count + 1];
            arrivals[0] = Known(deed, origin);
            for (int i = 0; i < path.Count; i++) arrivals[i + 1] = Carried(path[i], arrivals[i]);
            long arrived = arrivals[path.Count];
            if (now < arrived) return null;

            RumorShape shape = default, before = default;
            long since = arrived;   // depuis quand on dit ici cette version : un mot arrivé d'ailleurs remet les redites à zéro
            if (deed.Truth == RumorTruth.Tale)   // jamais un danger ni un trésor
                for (int i = 0; i <= path.Count; i++)
                {
                    string at = i == 0 ? origin.Id : path[i - 1].To;
                    if (i > 0)
                    {
                        before = shape;
                        shape = Hop(deed, shape, path[i - 1].Temper, path[i - 1].Minutes >= LongRoad, path[i - 1].From + ">" + at);
                    }
                    if (Word(words, deed.Key, at, path, i, now) is (RumorWord w, long heard))
                    {
                        shape = w.Boast ? Bigger(shape, deed.Form) : default;
                        since = Math.Max(arrived, heard);
                        if (i == path.Count) break;   // dit ici même : il tient ses trois jours, sans redite
                    }
                    if (i == path.Count)
                        for (int k = 1; k <= Math.Min(MaxRetells, (now - since) / (RetellDays * (long)WorldClock.MinutesPerDay)); k++)
                            shape = Hop(deed, shape, relay.Temper, false, at + "/redite" + k.ToString(CultureInfo.InvariantCulture));
                }
            return new RumorTelling(deed, relay, shape, path.Count == 0 ? null : path[path.Count - 1], before, arrived, (now - deed.At) * 10 >= life * 7);
        }

        /// <summary>
        /// Le dernier mot du joueur sur ce fait, dit au lieu <paramref name="relay"/> (le <paramref name="step"/>-ième du chemin) et arrivé au bout du
        /// chemin à la minute <paramref name="now"/>, avec son arrivée ; null : aucun, pas encore arrivé, ou oublié (<see cref="WordDays"/> jours après
        /// son arrivée). Revue Codex de la PR #453 : il part de sa propre minute avec les prochains départs, comme une nouvelle toute fraîche, et
        /// n'attend jamais aussi longtemps que la nouvelle d'origine a pu attendre son porteur.
        /// </summary>
        private static (RumorWord Word, long Heard)? Word(IReadOnlyList<RumorWord>? words, string deed, string relay, List<RumorLink> path, int step, long now)
        {
            if (words is null) return null;
            for (int i = words.Count - 1; i >= 0; i--)
            {
                if (words[i].Deed != deed || words[i].Relay != relay || words[i].At > now) continue;
                long at = words[i].At;
                for (int k = step; k < path.Count; k++) at = Carried(path[k], at);
                if (at > now) continue;   // encore en route : on en est au mot d'avant
                return now < checked(at + WordDays * (long)WorldClock.MinutesPerDay) ? (words[i], at) : ((RumorWord, long)?)null;
            }
            return null;
        }

        /// <summary>Le joueur en rajoute : un nombre de plus (ou une taille, si c'est elle qu'on racontait), et un héros plus grand.</summary>
        private static RumorShape Bigger(RumorShape s, RumorForm form)
        {
            if (Allowed(form).Length == 0) return s;
            bool size = s.Size > 0;
            return new RumorShape(size ? 0 : Math.Min(RumorShape.MaxStep, s.Number + 1), size ? Math.Min(RumorShape.MaxStep, s.Size + 1) : 0, s.Where, s.Who,
                Math.Min(RumorShape.MaxHero, Math.Max(0, s.Hero) + 1), size ? RumorTwist.Size : RumorTwist.Number);
        }
    }

    /// <summary>V3.30.1 : les chemins des nouvelles, gardés par source (le catalogue ne change pas) : rien n'est recalculé d'une minute à l'autre.</summary>
    public sealed class RumorRoads
    {
        private readonly RumorsBook _book;
        private readonly Dictionary<string, IReadOnlyDictionary<string, RumorLink>> _roads = new Dictionary<string, IReadOnlyDictionary<string, RumorLink>>(StringComparer.Ordinal);

        public RumorRoads(RumorsBook book) => _book = book ?? throw new ArgumentNullException(nameof(book));

        /// <summary>Comme <see cref="RumorRules.At(RumorsBook, RumorDeed, RumorRelay, long, IReadOnlyList{RumorWord}?)"/>.</summary>
        public RumorTelling? At(RumorDeed deed, RumorRelay relay, long now, IReadOnlyList<RumorWord>? words = null)
        {
            if (deed is null) throw new ArgumentNullException(nameof(deed));
            if (relay is null) throw new ArgumentNullException(nameof(relay));
            RumorRelay origin = RumorRules.Origin(_book, deed.X, deed.Z);
            if (!_roads.TryGetValue(origin.Id, out IReadOnlyDictionary<string, RumorLink> roads)) _roads[origin.Id] = roads = RumorRules.Roads(_book, origin);
            return RumorRules.At(_book, deed, relay, now, words, roads, origin);
        }
    }
}
