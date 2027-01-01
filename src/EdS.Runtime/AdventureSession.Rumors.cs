using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EdS.Data.Chronicle;
using EdS.Data.Exploration;
using EdS.Data.Rares;
using EdS.Data.Rumors;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.Zones;
using EdS.Domain.Space;
using EdS.World;
using Discovery = EdS.Data.Exploration.Discovery;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.30.1 (« les villageois se souviennent », décisions de Damien du 1er janvier 2027) : ce qu'on raconte du joueur, pour l'affichage. Comme
    /// les habitants (<see cref="VillageLife"/>), les rumeurs ne changent rien à la partie : ni sauvegarde, ni réputation, ni récompense ; le
    /// moteur et le serveur ne les connaissent pas, chaque joueur a les siennes.
    /// <list type="bullet">
    /// <item><b>Datés par la sauvegarde</b>, donc retrouvés au chargement : les entrées de la chronique, l'issue des événements, les concours de
    /// pâtisserie ; d'un étal, seulement la journée en cours (les précédentes : de la session). Sans leur minute (la sauvegarde n'a que le jour) : au chargement, ils se savent au matin suivant.</item>
    /// <item><b>De la session seulement</b> : les bêtes battues, les revers, les créatures rares, le concours du lac, les mots du joueur, les
    /// pistes entendues.</item>
    /// </list>
    /// </summary>
    public sealed partial class AdventureSession
    {
        /// <summary>Faits de la session gardés au plus ; mots du joueur au plus ; une chasse reprise avant cela (minutes du monde) est la même.</summary>
        public const int MaxRumorDeeds = 24, MaxRumorWords = 32, SameHuntMinutes = 90;

        /// <summary>Nouvelles proposées au plus par un PNJ ; réponses d'un dialogue au plus avec « Quoi de neuf ? » (touches 1 à 8).</summary>
        public const int MaxRumorTopics = 3, MaxAnswersWithRumors = 8;

        /// <summary>Une bribe sur tant donne la piste du jour, s'il y en a une (un danger en cours passe toujours d'abord).</summary>
        public const int LeadEvery = 3;

        /// <summary>Un habitant sur tant ne reconnaît pas le héros ce jour-là.</summary>
        public const int UnawareOneIn = 4;

        private RumorsBook? _rumorsBook;
        private RumorTeller? _rumorTeller;
        private RumorRoads? _rumorRoads;
        private readonly List<RumorDeed> _rumorMoments = new List<RumorDeed>();
        private readonly List<RumorWord> _rumorWords = new List<RumorWord>();
        private readonly Dictionary<string, (string Teller, string Relay)> _leadsHeard = new Dictionary<string, (string Teller, string Relay)>(StringComparer.Ordinal);
        private readonly HashSet<string> _leadsThanked = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _deedMinutes = new Dictionary<string, int>(StringComparer.Ordinal);
        private long _lastHuntAt = -1;

        public RumorsBook? RumorsBook => _rumorsBook;

        /// <summary>Met les rumeurs et leurs textes en jeu ; null : aucune.</summary>
        public void UseRumorsBook(RumorsBook? book, TextCatalog? texts)
        {
            _rumorsBook = texts is null ? null : book;
            _rumorTeller = _rumorsBook is null ? null : new RumorTeller(_rumorsBook, texts!, Text) { NpcName = id => _story.HasNpc(id) ? _story.Npc(id).Name : id };
            _rumorRoads = _rumorsBook is null ? null : new RumorRoads(_rumorsBook);
            _rumorDeeds = (null, null, null, null, -1, -1, Array.Empty<RumorDeed>());
        }

        private long RumorNow => WorldEventSchedule.Absolute(World.Zone.Time);

        // --- Les faits --------------------------------------------------------------------------------------------------------------

        private (WorldSession? World, SavedChronicle? Chronicle, IReadOnlyList<SavedEvent>? Events, SavedStalls? Stalls, long Day, long Story, IReadOnlyList<RumorDeed> Deeds) _rumorDeeds =
            (null, null, null, null, -1, -1, Array.Empty<RumorDeed>());

        /// <summary>
        /// Les faits dont on parle encore (ou dont on va parler), les plus récents d'abord. Refaits seulement quand la chronique, les événements, les
        /// étals, l'histoire ou le jour changent.
        /// </summary>
        public IReadOnlyList<RumorDeed> RumorDeeds()
        {
            if (!(_rumorsBook is RumorsBook book) || World is null) return Array.Empty<RumorDeed>();
            long day = World.Zone.Time.Day, story = World.Narrative?.Revision ?? 0;
            var seen = _rumorDeeds;
            if (ReferenceEquals(seen.World, World) && ReferenceEquals(seen.Chronicle, World.ChronicleState) && ReferenceEquals(seen.Events, World.EventRegistry)
                && ReferenceEquals(seen.Stalls, World.StallsState) && seen.Day == day && seen.Story == story) return seen.Deeds;
            bool live = seen.World != null;   // au premier relevé d'une partie chargée, la minute d'un fait du jour n'est pas connue
            var deeds = new List<RumorDeed>();
            foreach (SavedStall s in World.StallsState.Rented) if (s.Sold > 0) _stallDays.Add(s.Day);   // la sauvegarde l'oublie dès le lendemain
            _stallDays.RemoveWhere(d => d > day || d + StallMemoryDays < day);
            foreach ((RumorDeedEntry e, long on) in book.Deeds.SelectMany(DatesOf))
            {
                if (on < 0 || on > day || day >= on + e.Days) continue;
                string key = e.Id + "@" + on.ToString(CultureInfo.InvariantCulture);
                if (!_deedMinutes.TryGetValue(key, out int minute))
                    _deedMinutes[key] = minute = live && on == day ? World.Zone.Time.Minute : WorldClock.MinutesPerDay - 1;
                deeds.Add(new RumorDeed(key, e.Text, e.Form, e.Truth, on, minute, e.X, e.Z, e.Days, 1, PlaceOf(e.X, e.Z)));
            }
            deeds.AddRange(_rumorMoments.Where(m => day < m.Day + m.Days));
            IReadOnlyList<RumorDeed> sorted = deeds.OrderByDescending(d => d.At).ThenBy(d => d.Key, StringComparer.Ordinal).ToList();
            _rumorDeeds = (World, World.ChronicleState, World.EventRegistry, World.StallsState, day, story, sorted);
            _rumorVersion++;
            return sorted;
        }

        private int _rumorVersion;

        /// <summary>
        /// Jours du monde où le héros a vendu en personne à un étal, vus pendant la session : la sauvegarde ne garde que la journée en cours
        /// (<c>SavedStall.Sold</c> repart de zéro chaque jour). Bornés à une semaine, au-delà de ce qu'on en parle.
        /// </summary>
        private readonly SortedSet<long> _stallDays = new SortedSet<long>();
        private const int StallMemoryDays = 7;

        /// <summary>Le fait et chacun de ses jours connus : un seul, sauf l'étal (une nouvelle par journée tenue).</summary>
        private IEnumerable<(RumorDeedEntry Entry, long Day)> DatesOf(RumorDeedEntry e)
        {
            if (e.Moment != RumorMoment.Stall) return new[] { (e, DayOf(e)) };
            return _stallDays.Select(d => (e, d));
        }

        /// <summary>Le jour du monde du fait, d'après la sauvegarde ; −1 : pas fait, ou sans date.</summary>
        private long DayOf(RumorDeedEntry e)
        {
            if (e.Chronicle != null)
            {
                foreach (SavedChronicleEntry c in World.ChronicleState.Entries) if (c.Id == e.Chronicle) return c.Day ?? -1;
                return -1;
            }
            if (e.Event != null)
            {
                string key = WorldEventSchedule.RegistryKey(StoryZoneId, e.Event);
                foreach (SavedEvent s in World.EventRegistry)
                    if (s.Id == key) return e.Won ? (s.Outcome == EventOutcome.Won ? s.Last : -1) : s.LostDay;
                return -1;
            }
            if (e.Contest != null) return World.Narrative?.ContestDay(e.Contest) ?? -1;
            return -1;   // un moment : de la session
        }

        private string StoryZoneId => _rumorZone ??= _zones.FirstOrDefault(z => !z.Indoor && z.Places.Any(p => p.Id == "ville_du_bourg"))?.Id ?? _zones[0].Id;
        private string? _rumorZone;

        /// <summary>Le plus petit lieu-dit des rumeurs qui contient ce point, sinon le plus proche ; null sans zone.</summary>
        private string? PlaceOf(double x, double z)
        {
            if (!(_zones.FirstOrDefault(o => o.Id == StoryZoneId) is ZoneDefinition zone) || _rumorsBook is null) return null;
            string? best = null, near = null;
            double least = double.MaxValue, closest = double.MaxValue;
            foreach (Place p in zone.Places)
            {
                if (_rumorsBook.Place(p.Id) is null) continue;
                double x0 = Meters(p.Min.X), z0 = Meters(p.Min.Z), x1 = Meters(p.Max.X), z1 = Meters(p.Max.Z), area = (x1 - x0) * (z1 - z0);
                double dx = Math.Max(0, Math.Max(x0 - x, x - x1)), dz = Math.Max(0, Math.Max(z0 - z, z - z1)), away = dx * dx + dz * dz;
                if (away <= 0 && area < least)
                {
                    least = area;
                    best = p.Id;
                }
                if (away >= closest) continue;
                closest = away;
                near = p.Id;
            }
            return best ?? near;
        }

        private void AddMoment(RumorDeed deed)
        {
            _rumorMoments.Add(deed);
            if (_rumorMoments.Count > MaxRumorDeeds) _rumorMoments.RemoveAt(0);
            _rumorDeeds = (_rumorDeeds.World, null, null, null, -1, -1, _rumorDeeds.Deeds);
        }

        private SavedCollections? _huntSeen;
        private WorldSession? _huntWorld;

        /// <summary>
        /// Chaque tick : une bête battue, un revers, une créature rare. Sans rien de neuf, trois comparaisons. Dehors seulement : dans un donjon,
        /// personne ne voit (la chronique dira la fin de son chef).
        /// </summary>
        private void RumorsObserve(WorldSession world, bool defeated)
        {
            if (!(_rumorsBook is RumorsBook book)) return;
            RumorDeeds();   // relève la minute des faits datés du jour
            bool outside = world.InStoryZone && !_zone.Indoor;
            SavedCollections now = world.CollectionsState;
            if (!ReferenceEquals(world, _huntWorld))
            {
                _huntWorld = world;
                _huntSeen = now;
            }
            else if (!ReferenceEquals(now, _huntSeen))
            {
                SavedCollections before = _huntSeen!;
                _huntSeen = now;
                if (outside && !ReferenceEquals(before.Bestiary, now.Bestiary))
                    foreach (RumorBeast beast in book.Beasts)
                    {
                        long won = 0;
                        for (int i = 0; i < beast.Species.Count; i++) won += now.WinsOf(beast.Species[i]) - before.WinsOf(beast.Species[i]);
                        if (won > 0) Hunted(beast, (int)Math.Min(won, 100));
                    }
            }
            foreach (RareNotice n in world.RareNotices)
                if (outside && _rares?.ById(n.Rare) is NamedRare rare) Happened(RumorMoment.Rare, rare.Name);
            if (defeated && outside) Happened(RumorMoment.Defeat, null);
        }

        private (int X, int Z) RumorHere()
        {
            GroundVector? at = World.Zone.Engine.View(World.CombatantId).Position;   // tombé aussi
            return at is GroundVector p ? ((int)Math.Round(Meters(p.X)), (int)Math.Round(Meters(p.Z))) : (0, 0);
        }

        private void Hunted(RumorBeast beast, int count)
        {
            long now = RumorNow;
            (int x, int z) = RumorHere();
            string? place = PlaceOf(x, z);
            int last = _rumorMoments.Count - 1;
            if (last >= 0 && _rumorMoments[last] is RumorDeed hunt && hunt.Text == beast.Text && hunt.Place == place && now - _lastHuntAt <= SameHuntMinutes)
            {
                _rumorMoments.RemoveAt(last);
                AddMoment(hunt.WithCount(Math.Min(100, hunt.Count + count)));
            }
            else
            {
                WorldTime t = World.Zone.Time;
                AddMoment(new RumorDeed(MomentKey(beast.Id, t), beast.Text, RumorForm.Beast, RumorTruth.Tale, t.Day, t.Minute, x, z, beast.Days, count, place));
            }
            _lastHuntAt = now;
        }

        private static string MomentKey(string id, WorldTime t) =>
            id + "@" + t.Day.ToString(CultureInfo.InvariantCulture) + "/" + t.Minute.ToString(CultureInfo.InvariantCulture);

        private void Happened(RumorMoment moment, string? name)
        {
            if (!(_rumorsBook?.Deeds.FirstOrDefault(d => d.Moment == moment) is RumorDeedEntry e)) return;
            WorldTime t = World.Zone.Time;
            bool lake = moment == RumorMoment.LakeWon || moment == RumorMoment.LakeLost;
            (int x, int z) = lake ? (e.X, e.Z) : RumorHere();
            AddMoment(new RumorDeed(MomentKey(e.Id, t), e.Text, e.Form, e.Truth, t.Day, t.Minute, x, z, e.Days, 1, PlaceOf(x, z), name));
        }

        // --- Où l'on est, ce qu'on y dit ----------------------------------------------------------------------------------------------

        /// <summary>Le lieu de (<paramref name="x"/>, <paramref name="z"/>) dans la zone en cours : dehors par sa place, dans un intérieur par la maison.</summary>
        public RumorRelay? RumorRelayAt(double x, double z) => _rumorsBook is null || World is null ? null
            : World.InStoryZone && !_zone.Indoor ? RumorRules.RelayAt(_rumorsBook, x, z) : RumorRules.RelayIn(_rumorsBook, _zone.Id);

        private readonly Dictionary<string, (long Minute, int Version, IReadOnlyList<RumorTelling> Told)> _rumorTold =
            new Dictionary<string, (long, int, IReadOnlyList<RumorTelling>)>(StringComparer.Ordinal);

        /// <summary>Ce qu'on raconte du héros à ce lieu en ce moment, le plus frais d'abord, ce qui s'éteint à la fin (gardé une minute du monde).</summary>
        public IReadOnlyList<RumorTelling> RumorsAt(RumorRelay relay)
        {
            if (relay is null) throw new ArgumentNullException(nameof(relay));
            if (_rumorRoads is null) return Array.Empty<RumorTelling>();
            IReadOnlyList<RumorDeed> deeds = RumorDeeds();
            long now = RumorNow;
            if (_rumorTold.TryGetValue(relay.Id, out var kept) && kept.Minute == now && kept.Version == _rumorVersion) return kept.Told;
            var told = new List<RumorTelling>();
            foreach (RumorDeed d in deeds)
            {
                // Le même fait de deux jours (l'étal tenu hier et avant-hier) : on ne raconte ici que le plus récent arrivé.
                if (d.Form != RumorForm.Beast && told.Any(o => o.Deed.Text == d.Text && o.Deed.Name == d.Name && o.Deed.Place == d.Place)) continue;
                if (_rumorRoads.At(d, relay, now, _rumorWords) is RumorTelling t) told.Add(t);
            }
            IReadOnlyList<RumorTelling> sorted = told.Count == 0 ? (IReadOnlyList<RumorTelling>)Array.Empty<RumorTelling>() : told.OrderBy(t => t.Fading ? 1 : 0).ToList();
            _rumorTold[relay.Id] = (now, _rumorVersion, sorted);
            return sorted;
        }

        private (string Relay, long Slot, object? Exploration, long Story, RumorLead? Lead, RumorWhen When) _leadKept;

        /// <summary>
        /// La piste vraie du jour à ce lieu, et quand elle vaut, ou null. Un danger en cours d'abord ; sinon une seule par lieu et par jour du
        /// monde, parmi celles que ce joueur n'a pas suivies jusqu'au bout et que son niveau, l'histoire, la saison et le temps lui ouvrent
        /// (<see cref="WorldSession.LeadOpens"/>). Revue toutes les dix minutes du monde.
        /// </summary>
        public (RumorLead Lead, RumorWhen When)? LeadAt(RumorRelay relay)
        {
            if (relay is null) throw new ArgumentNullException(nameof(relay));
            if (!(_rumorsBook is RumorsBook book)) return null;
            foreach (RumorLead l in book.Leads)   // un danger : jugé à l'instant, jamais gardé
                if (l.Truth == RumorTruth.Danger && l.From.Contains(relay.Id) && World.LeadOpens(l) is RumorWhen now && now != RumorWhen.Closed) return (l, now);
            long slot = RumorNow / 10;
            var k = _leadKept;
            long story = World.Narrative?.Revision ?? 0;
            if (k.Relay != relay.Id || k.Slot != slot || !ReferenceEquals(k.Exploration, World.ExplorationState) || k.Story != story)
            {
                RumorLead? best = null;
                RumorWhen when = RumorWhen.Closed;
                int least = int.MaxValue;
                string day = RareRules.Occasion(World.Zone.Time).ToString(CultureInfo.InvariantCulture) + "/" + relay.Id + "/";
                foreach (RumorLead l in book.Leads)
                {
                    if (l.Truth == RumorTruth.Danger || !l.From.Contains(relay.Id)) continue;
                    int rank = StyleRules.Variant(day + l.Key, int.MaxValue);
                    if (rank >= least || !(World.LeadOpens(l) is RumorWhen open) || open == RumorWhen.Closed) continue;
                    least = rank;
                    best = l;
                    when = open;
                }
                _leadKept = k = (relay.Id, slot, World.ExplorationState, story, best, when);
            }
            return k.Lead is null ? ((RumorLead, RumorWhen)?)null : (k.Lead, k.When);
        }

        /// <summary>
        /// Où mène la piste (m), pour en dire le côté : la place de la découverte (le premier signe d'une chasse), celle où vient la créature rare,
        /// le juge du concours ; sinon (un danger) le milieu de son lieu-dit.
        /// </summary>
        public (double X, double Z) LeadTo(RumorLead lead)
        {
            if (lead is null) throw new ArgumentNullException(nameof(lead));
            if (_exploration?.Of(lead.Key) is Discovery d)
            {
                GroundVector p = d is Hunt h && h.Steps.Count > 0 ? h.Steps[0].Position : d.Position;
                return (Meters(p.X), Meters(p.Z));
            }
            ZoneDefinition? zone = _zones.FirstOrDefault(z => z.Id == StoryZoneId);
            if (lead.Kind == "rare" && _rares?.ById(lead.Target) is NamedRare rare
                && zone?.Populations.FirstOrDefault(p => p.Creature == rare.Creature)?.Template.Placement?.Position is GroundVector den)
                return (Meters(den.X), Meters(den.Z));
            if (lead.Kind == "contest" && _fishingBook?.Contest is EdS.Data.Fishing.FishingContest contest && contest.Id == lead.Target) return (Meters(contest.Judge.X), Meters(contest.Judge.Z));
            Place? place = zone?.Places.FirstOrDefault(p => p.Id == lead.Place);
            return place is null ? (0, 0) : ((Meters(place.Min.X) + Meters(place.Max.X)) / 2, (Meters(place.Min.Z) + Meters(place.Max.Z)) / 2);
        }

        private RumorTeller Teller
        {
            get
            {
                _rumorTeller!.Female = World.Look is SavedLook look && HeroLooks.ToHumanLook(look).Female;
                return _rumorTeller;
            }
        }

        // --- À l'oreille ------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// On ne parle pas par-dessus cela : un combat, un dialogue, une fenêtre ouverte (boutique, guilde, étal, table de cartes, arène, chronique), une
        /// scène, une cérémonie, une épreuve, la Nuit Rouge, un héros tombé. Les fenêtres que l'affichage ouvre seul (sac, carte, pause…) : à lui
        /// de le dire.
        /// </summary>
        public bool RumorsSilent => _rumorsBook is null || World is null || World.IsDefeated || MustContinue || Dialogue != null || InScene || EchoScene != null || RedNight
            || Shop != null || GuildOpen || FeastStallOpen || ArenaOpen || CardTable != null || StallOpen != null || ChronicleOpen || WeddingNow is WeddingScene w && w.Ceremony || World.ArenaNow != null || World.InCombat;

        /// <summary>
        /// La bribe que deux personnes échangent à cette place, au tour donné : une nouvelle du héros, ou (une fois sur <see cref="LeadEvery"/>, et
        /// un danger toujours) la piste du jour ; null s'il n'y a rien à dire ici.
        /// </summary>
        public RumorSnippet? RumorTalk(string first, string second, double x, double z, int turn)
        {
            if (!(RumorRelayAt(x, z) is RumorRelay relay)) return null;
            string key = string.CompareOrdinal(first, second) <= 0 ? first + "|" + second : second + "|" + first;
            IReadOnlyList<RumorTelling> told = RumorsAt(relay);
            if (LeadAt(relay) is (RumorLead lead, RumorWhen when) && (lead.Truth == RumorTruth.Danger || told.Count == 0 || turn % LeadEvery == LeadEvery - 1))
            {
                (double lx, double lz) = LeadTo(lead);
                return Teller.Snippet(lead, relay, lx, lz, when, key, turn);
            }
            return told.Count == 0 ? null : Teller.Snippet(told[turn % told.Count], key, turn);
        }

        /// <summary>Comment ils se taisent quand le héros approche.</summary>
        public RumorSnippet RumorHush(string speaker, int turn) => Teller.Hush(speaker, turn);

        /// <summary>Le héros a entendu la piste <paramref name="lead"/> de <paramref name="teller"/> : s'il la suit jusqu'au bout, on lui en dira un mot (session).</summary>
        public void HearLead(string lead, string teller)
        {
            if (_rumorsBook is null || lead is null || _leadsHeard.ContainsKey(lead) || !(Me is GroundVector me) || !(RumorRelayAt(Meters(me.X), Meters(me.Z)) is RumorRelay relay)) return;
            _leadsHeard[lead] = (teller ?? string.Empty, relay.Id);
        }

        private bool LeadFollowed(string key)
        {
            if (!(_rumorsBook?.Leads.FirstOrDefault(l => l.Key == key) is RumorLead lead)) return false;
            return lead.Kind == "rare" ? _rares?.ById(lead.Target) is NamedRare r && World.RareSlain(r) : _exploration?.Of(key) != null && World.Discovered(key);
        }

        private string LeadName(string key) => key.StartsWith("rare.", StringComparison.Ordinal) ? RareName(key.Substring(5))
            : _exploration?.Of(key) is Discovery d ? Text(d is Treasure t ? t.Name : d is Puzzle p ? p.Name : d is Hunt h ? h.Name : d is EngravedStone s ? s.Name : key) : key;

        /// <summary>
        /// La piste suivie jusqu'au bout dont cette personne a encore un mot à dire : celle même qui l'avait donnée, ou (pour une bribe surprise
        /// dehors) quelqu'un du même lieu ; null sinon.
        /// </summary>
        private string? LeadOwed(string speaker, string relay)
        {
            if (_leadsHeard.Count == 0) return null;
            foreach (KeyValuePair<string, (string Teller, string Relay)> h in _leadsHeard)
            {
                bool person = h.Value.Teller.StartsWith("npc.", StringComparison.Ordinal);
                if ((person ? h.Value.Teller == speaker : h.Value.Relay == relay) && !_leadsThanked.Contains(h.Key) && LeadFollowed(h.Key)) return h.Key;
            }
            return null;
        }

        /// <summary>Ce mot, une seule fois.</summary>
        private string? LeadThanks(string speaker, string relay, int turn)
        {
            if (!(LeadOwed(speaker, relay) is string key)) return null;
            _leadsThanked.Add(key);
            return Teller.Thanks(LeadName(key), speaker, turn);
        }

        /// <summary>
        /// Le salut de quelqu'un qui a entendu parler du héros (ou dont il a suivi la piste) ; null : il salue comme d'habitude. Trois habitants
        /// sur quatre le reconnaissent, là où l'on parle de lui.
        /// </summary>
        public string? RumorGreeting(string speaker, double x, double z, int turn)
        {
            if (speaker is null || !(RumorRelayAt(x, z) is RumorRelay relay)) return null;
            if (LeadThanks(speaker, relay.Id, turn) is string thanks) return thanks;
            IReadOnlyList<RumorTelling> told = RumorsAt(relay);
            if (told.Count == 0 || StyleRules.Variant(speaker + "/" + World.Zone.Time.Day.ToString(CultureInfo.InvariantCulture), UnawareOneIn) == 0) return null;
            return Teller.Greeting(told[turn % told.Count], speaker, turn);
        }

        /// <summary>On parle de lui ici : les têtes se tournent de plus loin.</summary>
        public bool RumorKnownAt(double x, double z) => RumorRelayAt(x, z) is RumorRelay relay && RumorsAt(relay).Count > 0;

        /// <summary>
        /// Point d'entrée pour qui veut faire parler quelqu'un (les clients d'un étal, V3.30.0) : <b>une réplique de rumeur pour cet habitant,
        /// ici, maintenant, ou rien</b>. <paramref name="speaker"/> : un identifiant stable (« client/boulangerie/1234 ») ; (<paramref name="x"/>,
        /// <paramref name="z"/>) : sa place, en mètres, dans la zone en cours. La même personne redit la même chose pendant la même heure du
        /// monde ; une ou deux phrases courtes, sans guillemets, au plus <see cref="RumorTeller.MaxLine"/> signes. Rien ne change dans la partie : à appeler
        /// aussi souvent qu'on veut, mais de préférence une fois par personne.
        /// </summary>
        public string? RumorLine(string speaker, double x, double z)
        {
            if (string.IsNullOrEmpty(speaker) || !(RumorRelayAt(x, z) is RumorRelay relay)) return null;
            IReadOnlyList<RumorTelling> told = RumorsAt(relay);
            if (told.Count == 0) return null;
            int hour = (int)(RumorNow / 60 % 10_000);
            RumorTelling t = told[StyleRules.Variant(speaker + "/nouvelle/" + hour.ToString(CultureInfo.InvariantCulture), told.Count)];
            string claim = Teller.Claim(t.Deed, t.Shape, speaker, hour);
            string? ornament = Teller.Ornament(t.Deed, t.Shape, speaker, hour);
            return ornament is null || claim.Length + 1 + ornament.Length > RumorTeller.MaxLine ? claim : claim + " " + ornament;
        }

        private (long Minute, WorldSession? World, IReadOnlyList<(string Id, double X, double Z)> People) _rumorPeople = (-1, null, Array.Empty<(string, double, double)>());

        /// <summary>
        /// Les PNJ de la pièce en cours quand on y raconte les nouvelles (la salle de l'auberge), à leur place ; vide ailleurs : dehors, ce sont les
        /// habitants qui parlent. Gardé une minute du monde.
        /// </summary>
        public IReadOnlyList<(string Id, double X, double Z)> RumorPeople()
        {
            if (_rumorsBook is null || World is null || !_zone.Indoor || RumorRules.RelayIn(_rumorsBook, _zone.Id) is null) return Array.Empty<(string, double, double)>();
            long now = RumorNow;
            if (_rumorPeople.Minute != now || !ReferenceEquals(_rumorPeople.World, World))
            {
                var people = new List<(string, double, double)>();
                foreach (Npc n in _story.Npcs)
                {
                    if (!World.NpcHere(n)) continue;
                    GroundVector at = World.NpcPosition(n);
                    people.Add((n.Id, Meters(at.X), Meters(at.Z)));
                }
                _rumorPeople = (now, World, people);
            }
            return _rumorPeople.People;
        }

        // --- « Quoi de neuf ? » -------------------------------------------------------------------------------------------------------

        /// <summary>Le dialogue et le nœud où « Quoi de neuf ? » est proposé, ce qu'il y a à dire, et où l'on en est.</summary>
        private sealed class RumorTopic
        {
            public EdS.World.Narrative? Story;   // les dialogues se comptent depuis le chargement de chaque zone
            public long Dialogue = -1;
            public string Node = string.Empty;
            public RumorRelay? Relay;
            public IReadOnlyList<RumorTelling> Told = Array.Empty<RumorTelling>();
            public RumorLead? Lead;
            public RumorWhen When;

            /// <summary>Il a un mot à dire d'une piste qu'il avait donnée.</summary>
            public bool Owed;

            /// <summary>Pas ouvert ; un mot de la piste suivie ; puis la nouvelle de ce rang (la piste en dernier).</summary>
            public const int Shut = -1, Thanks = -2;
            public int Page = Shut;

            /// <summary>Ce que dit le PNJ ; le joueur a déjà dit son mot sur cette nouvelle.</summary>
            public string? Said;
            public bool Answered;
        }

        private RumorTopic _topic = new RumorTopic();
        private int _topicTurn;

        /// <summary>
        /// Suit le dialogue ouvert : à son premier nœud, relève ce que ce PNJ sait. Jamais à la place d'une étape de
        /// quête (<see cref="EdS.World.Narrative.OpenedAtLeisure"/>) ; rien pendant le réveil du début, dans le souvenir, ni pour qui n'est d'aucun
        /// lieu.
        /// </summary>
        private bool TopicReady()
        {
            if (_rumorsBook is null || !(World.Narrative is EdS.World.Narrative story) || !(story.Open is DialogueView d)) return false;
            if (_topic.Dialogue != story.Opened || !ReferenceEquals(_topic.Story, story))
            {
                // Une étape de quête, un concours, une première rencontre : le PNJ a mieux à dire (OpenedAtLeisure) ; la Nuit Rouge, derrière sa porte, aussi.
                RumorRelay? relay = InScene || RedNight || !story.OpenedAtLeisure || story.CurrentStep(StoryConversions.Opening) != null || !(Me is GroundVector me)
                    ? null : RumorRelayAt(Meters(me.X), Meters(me.Z));
                IReadOnlyList<RumorTelling> told = relay is null ? Array.Empty<RumorTelling>() : (IReadOnlyList<RumorTelling>)RumorsAt(relay).Take(MaxRumorTopics).ToList();
                (RumorLead? lead, RumorWhen when) = relay != null && LeadAt(relay) is (RumorLead l, RumorWhen w) ? (l, w) : ((RumorLead?)null, RumorWhen.Closed);
                _topic = new RumorTopic { Story = story, Dialogue = story.Opened, Node = d.Node, Relay = relay, Told = told, Lead = lead, When = when,
                    Owed = relay != null && LeadOwed(d.Npc, relay.Id) != null };
            }
            return d.Node == _topic.Node && _topic.Relay != null && (TopicPages > 0 || _topic.Owed || _topic.Page == RumorTopic.Thanks);
        }

        /// <summary>« Quoi de neuf ? » s'ajoute après <paramref name="others"/> réponses : jamais au-delà de ce que les touches et la fenêtre prennent.</summary>
        private bool TopicOffered(int others) => others < MaxAnswersWithRumors && TopicReady() && _topic.Page == RumorTopic.Shut;

        private IReadOnlyList<string> WithTopic(List<string> answers)
        {
            if (TopicOffered(answers.Count)) answers.Add(Teller.Get("topic.ask"));
            return answers;
        }

        private int TopicPages => _topic.Told.Count + (_topic.Lead is null ? 0 : 1);

        private void OpenTopic(int page)
        {
            string npc = Dialogue!.Npc;
            int turn = _topicTurn++;
            string said;
            if (page == 0 && LeadThanks(npc, _topic.Relay!.Id, turn) is string thanks)
            {
                _topic.Page = RumorTopic.Thanks;   // puis les nouvelles
                _topic.Said = thanks;
                _topic.Owed = false;
                return;
            }
            if (page < _topic.Told.Count)
            {
                RumorTelling t = _topic.Told[page];
                string? ornament = Teller.Ornament(t.Deed, t.Shape, npc, turn);
                said = Teller.Pick("topic.intro", npc, turn) + " « " + Teller.Claim(t.Deed, t.Shape, npc, turn) + (ornament is null ? string.Empty : " " + ornament) + " »";
                if (t.Link != null && t.Link.Carrier != npc) said += " " + RumorTeller.Capital(Teller.Pick("topic.source", npc, turn).Replace("{0}", Teller.Carrier(t.Link)));
            }
            else
            {
                (double x, double z) = LeadTo(_topic.Lead!);
                said = Teller.Pick("lead.open", npc, turn) + " « " + Teller.Lead(_topic.Lead!, _topic.Relay!, x, z, _topic.When) + " »";
                HearLead(_topic.Lead!.Key, npc);
            }
            _topic.Page = page;
            _topic.Said = said;
            _topic.Answered = false;
        }

        /// <summary>Ce que dit le PNJ quand on lui a demandé les nouvelles, ou null.</summary>
        private string? TopicText => _topic.Page != RumorTopic.Shut && TopicReady() ? _topic.Said : null;

        /// <summary>Les réponses pendant les nouvelles, ou null : rétablir la vérité, en rajouter (un fait qui se raconte), la suite, revenir.</summary>
        private IReadOnlyList<(string Label, Func<DialogueRefusal> Do)>? TopicMenu
        {
            get
            {
                if (_topic.Page == RumorTopic.Shut || !TopicReady()) return null;
                var list = new List<(string, Func<DialogueRefusal>)>();
                int page = _topic.Page;
                if (page >= 0 && page < _topic.Told.Count && !_topic.Answered && _topic.Told[page].Deed.Truth == RumorTruth.Tale)
                {
                    RumorTelling t = _topic.Told[page];
                    if (!t.Shape.IsTrue) list.Add((Teller.Get("topic.truth"), () => Did(() => SayOfRumor(t, false))));
                    list.Add((Teller.Get("topic.boast"), () => Did(() => SayOfRumor(t, true))));
                }
                int next = page < 0 ? 0 : page + 1;
                if (next < TopicPages) list.Add((Teller.Get("topic.next"), () => Did(() => OpenTopic(next))));
                list.Add((Teller.Get("topic.back"), () => Did(() => _topic.Page = RumorTopic.Shut)));
                return list;
            }
        }

        /// <summary>
        /// Le mot du joueur sur une nouvelle, là où il la dit : la vérité, ou un peu plus. Il part avec les prochains porteurs et s'oublie en quelques
        /// jours (<see cref="RumorRules.WordDays"/>). Session seulement ; faux pour un danger : il ne se déforme pas.
        /// </summary>
        public bool SayOfRumor(RumorTelling told, bool boast)
        {
            if (told is null) throw new ArgumentNullException(nameof(told));
            if (told.Deed.Truth != RumorTruth.Tale) return false;
            _rumorWords.Add(new RumorWord(told.Deed.Key, told.Relay.Id, RumorNow, boast));
            if (_rumorWords.Count > MaxRumorWords) _rumorWords.RemoveAt(0);
            _rumorVersion++;
            if (_topic.Page >= 0)
            {
                _topic.Said = Teller.Pick(boast ? "reply.boast" : "reply.truth", DialogueNpc ?? string.Empty, _topicTurn++);
                _topic.Answered = true;
            }
            return true;
        }
    }
}
