using System;
using System.Collections.Generic;
using System.Globalization;
using EdS.Data.Rumors;
using EdS.Data.Story;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>V3.30.1 : une bribe de conversation entre deux personnes : deux ou trois répliques, chacune par la première (0) ou la seconde (1).</summary>
    public sealed class RumorSnippet
    {
        public IReadOnlyList<(int Speaker, string Text)> Lines { get; }

        /// <summary>La piste qu'elle donne (<see cref="RumorLead.Key"/>), ou null.</summary>
        public string? Lead { get; }

        public RumorSnippet(IReadOnlyList<(int Speaker, string Text)> lines, string? lead)
        {
            Lines = lines ?? throw new ArgumentNullException(nameof(lines));
            Lead = lead;
        }
    }

    /// <summary>
    /// V3.30.1 : met une nouvelle en mots (textes à part, <c>texts/rumeurs_fr.json</c>). Fonctions pures : même nouvelle, mêmes personnes, même
    /// tour, mêmes mots ; d'un tour au suivant, jamais deux fois la même phrase d'une liste. Un danger ou une piste se dit tel quel.
    /// </summary>
    public sealed class RumorTeller
    {
        /// <summary>Longueur au plus d'une réplique (signes), et d'une ligne de bulle : au-delà, la bulle en prend deux.</summary>
        public const int MaxLine = 104, BubbleLine = 46;

        /// <summary>La réplique dans sa bulle, entre guillemets ; coupée en deux lignes à l'espace le plus près du milieu si elle est longue.</summary>
        public static string Bubble(string text)
        {
            if (text is null) throw new ArgumentNullException(nameof(text));
            string said = "«\u00a0" + text + "\u00a0»";
            if (said.Length <= BubbleLine) return said;
            int middle = said.Length / 2, best = -1;
            for (int i = 1; i < said.Length - 1; i++)
                if (said[i] == ' ' && !(said[i + 1] == '?' || said[i + 1] == '!' || said[i + 1] == ':' || said[i + 1] == ';') && (best < 0 || Math.Abs(i - middle) < Math.Abs(best - middle))) best = i;
            return best < 0 ? said : said.Substring(0, best) + "\n" + said.Substring(best + 1);
        }

        private readonly RumorsBook _book;
        private readonly TextCatalog _texts;
        private readonly Func<string, string> _game;
        private readonly Dictionary<string, string[]> _pools = new Dictionary<string, string[]>(StringComparer.Ordinal);

        /// <summary>Le héros est une femme : « l'aventurière », « la voilà ».</summary>
        public bool Female { get; set; }

        /// <param name="game">Textes du jeu (noms des PNJ, des créatures rares et des découvertes).</param>
        public RumorTeller(RumorsBook book, TextCatalog texts, Func<string, string> game)
        {
            _book = book ?? throw new ArgumentNullException(nameof(book));
            _texts = texts ?? throw new ArgumentNullException(nameof(texts));
            _game = game ?? throw new ArgumentNullException(nameof(game));
        }

        /// <summary>Le texte des rumeurs <paramref name="name"/> (« topic.ask »).</summary>
        public string Get(string name) => _texts.Get(RumorsValidator.TextPrefix + name);

        private string[] Pool(string name)
        {
            if (_pools.TryGetValue(name, out string[] pool)) return pool;
            var list = new List<string>();
            for (int i = 1; _texts.Has(RumorsValidator.TextPrefix + name + "." + i.ToString(CultureInfo.InvariantCulture)); i++)
                list.Add(Get(name + "." + i.ToString(CultureInfo.InvariantCulture)));
            if (list.Count == 0) list.Add(RumorsValidator.TextPrefix + name);   // jamais d'exception à l'affichage
            return _pools[name] = list.ToArray();
        }

        /// <summary>Une phrase de la liste <paramref name="name"/> : au tour suivant, toujours une autre, et toutes avant d'en redire une.</summary>
        public string Pick(string name, string key, int turn)
        {
            string[] pool = Pool(name);
            return pool[(StyleRules.Variant(key + "/" + name, pool.Length) + (turn & 0xFFFF)) % pool.Length];
        }

        // --- Morceaux ---------------------------------------------------------------------------------------------------------------

        private string Said(string text, RumorDeed? deed)
        {
            string h = Get(Female ? "hero.f" : "hero.m");
            text = text.Replace("{H}", Capital(h)).Replace("{h}", h).Replace("{le}", Get(Female ? "le.f" : "le.m"));
            if (deed is null) return text;
            if (text.IndexOf("{p}", StringComparison.Ordinal) >= 0) text = text.Replace("{p}", PlaceText(deed.Place));
            if (text.IndexOf("{x}", StringComparison.Ordinal) >= 0) text = text.Replace("{x}", deed.Name is null ? string.Empty : _game(deed.Name));
            return Capital(text);
        }

        private static string With(string text, string a, string b = "")
        {
            foreach (string stop in Stops) text = text.Replace(stop + "{0}", stop + Capital(a));   // après un point, une capitale
            return Capital(text.Replace("{0}", a).Replace("{1}", b));
        }

        private static readonly string[] Stops = { ". ", "? ", "! " };

        /// <summary>Première lettre en capitale (« {0} contre un » commence par un mot).</summary>
        public static string Capital(string text) => text.Length == 0 || !char.IsLower(text[0]) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);

        private string PlaceText(string? place) => _book.Place(place) is RumorPlace p ? _texts.Get(p.Text) : Get("place.village");

        /// <summary>Où la scène se passe, d'après cette version : le vrai lieu-dit, ou un autre où l'on va souvent.</summary>
        private string Where(RumorDeed deed, RumorShape shape)
        {
            if (shape.Where <= 0) return PlaceText(deed.Place);
            int n = _book.MistakenPlaces.Count, i = shape.Where % n;
            if (_book.MistakenPlaces[i].Place == deed.Place) i = (i + 1) % n;   // s'il se trompe, c'est pour de bon
            return _texts.Get(_book.MistakenPlaces[i].Text);
        }

        /// <summary>Ce qui a été battu, d'après cette version : « un loup », « une meute de dix loups », « un loup grand comme une vache ».</summary>
        public string Prey(RumorDeed deed, RumorShape shape)
        {
            if (deed is null) throw new ArgumentNullException(nameof(deed));
            if (shape.Size > 0) return _texts.Get(deed.Text + ".size" + shape.Size.ToString(CultureInfo.InvariantCulture));
            int n = RumorRules.Told(deed.Count, shape.Number);
            return n == 1 ? _texts.Get(deed.Text + ".one") : _texts.Get(deed.Text + (n >= 6 ? ".pack" : ".many")).Replace("{0}", Number(n));
        }

        /// <summary>Le fait, d'après cette version (une phrase).</summary>
        public string Claim(RumorDeed deed, RumorShape shape, string key, int turn)
        {
            if (deed is null) throw new ArgumentNullException(nameof(deed));
            if (deed.Form == RumorForm.Beast) return With(Said(Pick("claim", key, turn), deed), Prey(deed, shape), Where(deed, shape));
            return Said(Pick(deed.Text.Substring(RumorsValidator.TextPrefix.Length), key, turn), deed);
        }

        /// <summary>Ce qui s'y est brodé, ou null : ce qui a changé en dernier, sinon le plus gros.</summary>
        public string? Ornament(RumorDeed deed, RumorShape shape, string key, int turn)
        {
            if (deed is null) throw new ArgumentNullException(nameof(deed));
            if (deed.Truth != RumorTruth.Tale || shape.IsTrue) return null;
            string family = deed.Form == RumorForm.Work || deed.Form == RumorForm.Treat ? "orn.peace." : "orn.fight.";
            bool beast = deed.Form == RumorForm.Beast;   // le nombre et la taille sont déjà dans le fait
            RumorTwist twist = shape.Accent;
            if (beast && (twist == RumorTwist.Number || twist == RumorTwist.Size || twist == RumorTwist.Where)) twist = RumorTwist.None;
            if (twist == RumorTwist.None)
                twist = !beast && shape.Number > 0 ? RumorTwist.Number : !beast && shape.Size > 0 ? RumorTwist.Size : shape.Hero != 0 ? RumorTwist.Hero : shape.Who > 0 ? RumorTwist.Who : RumorTwist.None;
            switch (twist)
            {
                case RumorTwist.Number: return With(Pick(family + "number", key, turn), Number(RumorRules.Told(deed.Form == RumorForm.Foe ? 1 : 3, shape.Number)));
                case RumorTwist.Size: return Get(family + "size." + shape.Size.ToString(CultureInfo.InvariantCulture));
                case RumorTwist.Who: return Pick(family + "who", deed.Key, shape.Who);   // la même personne, tant que la version ne change pas
                case RumorTwist.Hero: return Pick(family + (shape.Hero > 0 ? "up" : "down"), key, turn);
                default: return null;
            }
        }

        /// <summary>Qui l'a apportée ici (« Achille », « un berger »).</summary>
        public string Carrier(RumorLink link)
        {
            if (link is null) throw new ArgumentNullException(nameof(link));
            if (!link.Carrier.StartsWith("npc.", StringComparison.Ordinal)) return Get("carrier." + link.Carrier);
            string name = _game(NpcName(link.Carrier));
            int comma = name.IndexOf(',');
            return comma > 0 ? name.Substring(0, comma) : name;
        }

        /// <summary>Clé du nom d'un PNJ (remplie par l'aventure ; sans elle, son identifiant).</summary>
        public Func<string, string> NpcName { get; set; } = id => id;

        // --- Conversations ----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Deux habitants se racontent la nouvelle <paramref name="told"/> : le fait, une broderie s'il y en a une (sinon une entame d'abord), et une
        /// réponse, qui cite la version d'avant quand une chasse a changé en route. <paramref name="turn"/> : conversations déjà tenues ici.
        /// </summary>
        public RumorSnippet Snippet(RumorTelling told, string key, int turn)
        {
            if (told is null) throw new ArgumentNullException(nameof(told));
            RumorDeed d = told.Deed;
            string claim = Claim(d, told.Shape, key, turn);
            string? ornament = Ornament(d, told.Shape, key, turn);
            string reply = Reply(told, key, turn);
            var lines = new List<(int, string)>(3);
            if (ornament is null) lines.Add((0, told.Fading ? Pick("old", key, turn) : Pick("open", key, turn)));
            lines.Add((0, claim));
            // Une chasse grossit dans le fait lui-même : on répond tout de suite. Ailleurs, c'est la broderie qui fait lever les yeux au ciel.
            if (ornament != null && d.Form != RumorForm.Beast) lines.Add((0, ornament));
            lines.Add((1, reply));
            if (ornament != null && d.Form == RumorForm.Beast) lines.Add((0, ornament));
            return new RumorSnippet(lines, null);
        }

        private string Reply(RumorTelling told, string key, int turn)
        {
            RumorDeed d = told.Deed;
            if (d.Truth == RumorTruth.Danger) return Pick("react.loss", key, turn);
            if (d.Form == RumorForm.Beast && told.Link is RumorLink from && _book.Relay(from.From) is RumorRelay before)
            {
                string was = Prey(d, told.Before);
                if (was != Prey(d, told.Shape)) return With(Pick("react.before", key, turn), Capital(_texts.Get(before.Text)), was);
            }
            if (told.Shape.Degree >= 2) return Pick("react.high", key, turn);
            return Pick(d.Form == RumorForm.Work || d.Form == RumorForm.Treat ? "react.peace.low" : "react.fight.low", key, turn);
        }

        /// <summary>La piste dite d'une traite : quoi, de quel côté, et quand si c'est compté. Jamais un point sur la carte.</summary>
        public string Lead(RumorLead lead, RumorRelay from, double x, double z, RumorWhen when) =>
            _texts.Get(lead.Text) + " " + Direction(from, x, z) + (WhenText(when) is string t ? " " + t : string.Empty);

        /// <summary>Deux habitants parlent d'une piste, ou d'un danger en cours.</summary>
        public RumorSnippet Snippet(RumorLead lead, RumorRelay from, double x, double z, RumorWhen when, string key, int turn)
        {
            if (lead is null) throw new ArgumentNullException(nameof(lead));
            var lines = new List<(int, string)>(3) { (0, _texts.Get(lead.Text)) };
            lines.Add((0, Direction(from, x, z) + (WhenText(when) is string t ? " " + t : string.Empty)));
            lines.Add((1, lead.Truth == RumorTruth.Danger ? Pick("react.loss", key, turn) : Pick("lead.react", key, turn)));
            return new RumorSnippet(lines, lead.Key);
        }

        private string? WhenText(RumorWhen when)
        {
            switch (when)
            {
                case RumorWhen.Dawn: return Get("lead.when.dawn");
                case RumorWhen.Day: return Get("lead.when.day");
                case RumorWhen.Dusk: return Get("lead.when.dusk");
                case RumorWhen.Night: return Get("lead.when.night");
                case RumorWhen.Today: return Get("lead.when.today");
                case RumorWhen.Tomorrow: return Get("lead.when.tomorrow");
                case RumorWhen.Now: return Get("lead.when.now");
                default: return null;
            }
        }

        /// <summary>Plus près que cela (m), « tout près d'ici ».</summary>
        public const double NearMeters = 90;

        private static readonly string[] Winds = { "n", "ne", "e", "se", "s", "so", "o", "no" };

        /// <summary>De quel côté est (<paramref name="x"/>, <paramref name="z"/>) vu de ce lieu : huit directions, sans distance.</summary>
        public string Direction(RumorRelay from, double x, double z)
        {
            if (from is null) throw new ArgumentNullException(nameof(from));
            double dx = x - from.X, dz = z - from.Z;
            if (dx * dx + dz * dz < NearMeters * NearMeters) return Get("lead.near");
            int wind = (int)Math.Round(Math.Atan2(dx, dz) / (Math.PI / 4));
            return With(Get("lead.dir"), Get("lead.to." + Winds[((wind % 8) + 8) % 8]));
        }

        // --- Le héros est là --------------------------------------------------------------------------------------------------------

        /// <summary>On le reconnaît : une question sur ce qu'on raconte de lui ici.</summary>
        public string Greeting(RumorTelling told, string key, int turn)
        {
            if (told is null) throw new ArgumentNullException(nameof(told));
            RumorDeed d = told.Deed;
            if (d.Form == RumorForm.Beast) return With(Pick("greet.beast", key, turn), Prey(d, told.Shape));
            string name = Said(_texts.Get(d.Text + ".short"), d);
            return With(Pick(d.Truth == RumorTruth.Danger ? "greet.loss" : "greet.deed", key, turn), Inside(name, _texts.Get(d.Text + ".short")));
        }

        /// <summary>Le nom court dans la phrase : sa première lettre comme au catalogue (« les noces », « Mâchefer »).</summary>
        private static string Inside(string said, string raw) => raw.Length > 0 && char.IsLower(raw[0]) && said.Length > 0 ? char.ToLowerInvariant(said[0]) + said.Substring(1) : said;

        /// <summary>On se tait quand il approche : l'un prévient, l'autre parle d'autre chose.</summary>
        public RumorSnippet Hush(string key, int turn) =>
            new RumorSnippet(new[] { (0, Said(Pick("hush", key, turn), null)), (1, Said(Pick("hush.after", key, turn), null)) }, null);

        /// <summary>La piste suivie jusqu'au bout : un mot de qui l'avait donnée. <paramref name="name"/> : ce qui a été trouvé.</summary>
        public string Thanks(string name, string key, int turn) => With(Pick("lead.done", key, turn), name ?? throw new ArgumentNullException(nameof(name)));

        /// <summary>Un nombre en lettres (de 0 à 100).</summary>
        public static string Number(int n)
        {
            if (n < 0 || n > 100) return n.ToString(CultureInfo.InvariantCulture);
            if (n == 100) return "cent";
            if (n < 17) return Small[n];
            if (n < 20) return "dix-" + Small[n - 10];
            int ten = n / 10, unit = n % 10;
            if (ten == 7 || ten == 9) return Tens[ten] + (ten == 7 && unit == 1 ? " et " : "-") + (unit < 7 ? Small[10 + unit] : "dix-" + Small[unit]);
            if (unit == 0) return ten == 8 ? "quatre-vingts" : Tens[ten];
            return Tens[ten] + (unit == 1 && ten != 8 ? " et " : "-") + Small[unit];
        }

        private static readonly string[] Small = { "zéro", "un", "deux", "trois", "quatre", "cinq", "six", "sept", "huit", "neuf", "dix", "onze", "douze", "treize", "quatorze",
            "quinze", "seize" };
        private static readonly string[] Tens = { "", "dix", "vingt", "trente", "quarante", "cinquante", "soixante", "soixante", "quatre-vingt", "quatre-vingt" };
    }
}
