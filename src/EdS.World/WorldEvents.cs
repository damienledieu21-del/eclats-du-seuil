using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EdS.Data.Saves;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Simulation.Engine;
using EdS.Simulation.Randomness;

namespace EdS.World
{
    /// <summary>
    /// Sous-lot V2.5 : une occurrence d'un événement du monde, tirée pour une fenêtre de jours. Les minutes sont absolues : minutes du monde
    /// depuis minuit du jour 0 (<c>jour × 1 440 + minute</c>).
    /// </summary>
    public sealed class EventOccurrence
    {
        public WorldEventDefinition Event { get; }
        public long Window { get; }
        public long Day { get; }
        public WorldEventGroup Group { get; }
        public long AnnounceAt { get; }
        public long StartAt { get; }
        public long EndAt { get; }

        internal EventOccurrence(WorldEventDefinition e, long window, long day, int minute, WorldEventGroup group)
        {
            Event = e;
            Window = window;
            Day = day;
            Group = group;
            StartAt = checked(day * WorldClock.MinutesPerDay + minute);
            AnnounceAt = checked(StartAt - e.AnnounceMinutes);
            EndAt = checked(StartAt + e.DurationMinutes);
        }

        public override string ToString() => $"{Event.Id} jour {Day} {StartAt % WorldClock.MinutesPerDay / 60:00} h {StartAt % 60:00} ({Group.Id})";
    }

    /// <summary>
    /// Sous-lot V2.5 : calendrier des événements du monde, recalculé du temps du monde, sans horloge réelle ni état. Les jours du monde sont
    /// pris par fenêtres de <see cref="WorldEventDefinition.EveryDays"/> jours ; pour la fenêtre <c>k</c>, un <see cref="Pcg32"/> initialisé
    /// par l'empreinte FNV-1a de la clé <c>zone.vallons/event/attaque_hameau/k</c> tire, toujours dans le même ordre : la chance, le jour dans
    /// la fenêtre, la minute de départ, la variante. Un événement qui a son temps (<see cref="WorldEventDefinition.Weather"/>) n'a lieu que si le
    /// temps de la zone, au départ, en est un. La même partie a donc toujours les mêmes événements.
    /// </summary>
    public static class WorldEventSchedule
    {
        /// <summary>Fenêtres examinées au plus pour trouver l'occurrence précédente ou suivante.</summary>
        public const int MaxSearch = 400;

        public static string Key(string zone, string eventId, long window) =>
            zone + "/event/" + eventId + "/" + window.ToString(CultureInfo.InvariantCulture);

        /// <summary>Minute absolue d'une heure du monde.</summary>
        public static long Absolute(WorldTime time) => checked(time.Day * WorldClock.MinutesPerDay + time.Minute);

        /// <summary>Premier tick du monde dont l'heure est au moins la minute absolue <paramref name="minute"/>.</summary>
        public static long TickAt(WorldClock clock, long minute)
        {
            if (clock is null) throw new ArgumentNullException(nameof(clock));
            long since = checked(minute - clock.StartMinute);
            if (since <= 0) return 0;
            long num = checked(since * clock.DayLengthMs), den = checked(clock.TickMilliseconds * WorldClock.MinutesPerDay);
            return checked((num + den - 1) / den);
        }

        /// <summary>Occurrence de la fenêtre <paramref name="window"/>, ou null (pas de chance, avant le premier jour, pas son temps).</summary>
        /// <param name="weatherZone">Zone dont le temps compte (celle de l'histoire, comme pour les populations).</param>
        public static EventOccurrence? InWindow(string zone, string weatherZone, WorldEventDefinition e, long window)
        {
            if (e is null) throw new ArgumentNullException(nameof(e));
            if (window < 0) return null;
            var random = new Pcg32(Loot.Fnv1a(Key(zone, e.Id, window)), Loot.Fnv1a("event:" + e.Id));
            uint roll = random.NextBounded(100);
            uint offset = random.NextBounded((uint)e.EveryDays);
            uint spread = random.NextBounded(checked((uint)e.SpreadMinutes + 1));
            uint pick = random.NextBounded((uint)e.TotalWeight);
            if (roll >= (uint)e.ChancePercent) return null;
            // Sous-lot V2.41.1 : l'attaque d'une caravane a lieu le jour de la caravane, le premier de sa fenêtre (les tirages restent les mêmes).
            long day = checked(window * e.EveryDays + (e.Kind == WorldEventKind.Caravan ? 0 : offset));
            if (day < e.FirstDay) return null;
            int minute = checked(e.StartMinute + (int)spread);
            // Un départ après minuit (une faille à 1 h) se juge au temps de ce jour-là ; l'occurrence garde le jour de sa fenêtre.
            long at = checked(day * WorldClock.MinutesPerDay + minute);
            if (e.Weather is PopulationWeather w
                && !ZonePopulations.Fits(w, WorldWeather.At(weatherZone, at / WorldClock.MinutesPerDay, (int)(at % WorldClock.MinutesPerDay)).Kind)) return null;
            WorldEventGroup group = e.Groups[e.Groups.Count - 1];
            uint acc = 0;
            foreach (WorldEventGroup g in e.Groups)
            {
                acc = checked(acc + (uint)g.Weight);
                if (pick < acc) { group = g; break; }
            }
            return new EventOccurrence(e, window, day, minute, group);
        }

        /// <summary>
        /// Fenêtres dont l'occurrence peut toucher le jour <paramref name="day"/> : un départ a lieu au plus 1 j 12 h après le début de son
        /// jour (minute de départ et écart), s'annonce au plus 12 h avant et dure au plus 12 h : les jours de <c>day - 2</c> à <c>day + 1</c>
        /// suffisent (revue Codex de la PR #107, tour 2 : un départ après minuit appartient à la fenêtre précédente).
        /// </summary>
        private static IEnumerable<long> WindowsAround(WorldEventDefinition e, long day)
        {
            long first = Math.Max(0, day - 2) / e.EveryDays, last = Math.Max(0, day + 1) / e.EveryDays;
            for (long w = first; w <= last; w++) yield return w;
        }

        /// <summary>
        /// Occurrences en cours ou annoncées à la minute absolue <paramref name="now"/> (annonce ≤ maintenant &lt; fin), par départ croissant
        /// (deux peuvent se chevaucher : une faille de 1 h et l'annonce de la suivante).
        /// </summary>
        public static IReadOnlyList<EventOccurrence> AllAround(string zone, string weatherZone, WorldEventDefinition e, long now)
        {
            if (e is null) throw new ArgumentNullException(nameof(e));
            var list = new List<EventOccurrence>();
            foreach (long w in WindowsAround(e, Math.Max(0, now) / WorldClock.MinutesPerDay))
                if (InWindow(zone, weatherZone, e, w) is EventOccurrence o && o.AnnounceAt <= now && now < o.EndAt) list.Add(o);
            list.Sort((a, b) => a.StartAt.CompareTo(b.StartAt));
            return list;
        }

        /// <summary>Occurrence en cours ou annoncée à la minute absolue <paramref name="now"/>, la première par son départ, ou null.</summary>
        public static EventOccurrence? Around(string zone, string weatherZone, WorldEventDefinition e, long now)
        {
            IReadOnlyList<EventOccurrence> all = AllAround(zone, weatherZone, e, now);
            return all.Count > 0 ? all[0] : null;
        }

        /// <summary>Dernière occurrence finie à la minute absolue <paramref name="now"/> (fin ≤ maintenant), ou null.</summary>
        public static EventOccurrence? LastEnded(string zone, string weatherZone, WorldEventDefinition e, long now)
        {
            if (e is null) throw new ArgumentNullException(nameof(e));
            long window = checked(Math.Max(0, now / WorldClock.MinutesPerDay) / e.EveryDays + 1);
            // Revue Codex de la PR #107 (tour 2) : la fin la plus tardive, pas la fenêtre la plus récente (une faille de la fenêtre précédente
            // peut finir après celle d'une fenêtre plus récente) : la fenêtre trouvée et les deux d'avant sont comparées.
            EventOccurrence? best = null;
            long stopAt = -1;
            for (int i = 0; i < MaxSearch && window - i >= 0 && window - i >= stopAt; i++)
                if (InWindow(zone, weatherZone, e, window - i) is EventOccurrence o && o.EndAt <= now)
                {
                    if (best is null) stopAt = window - i - 2;
                    if (best is null || o.EndAt > best.EndAt) best = o;
                }
            return best;
        }

        /// <summary>Prochaine occurrence qui commence à la minute absolue <paramref name="from"/> ou après, ou null.</summary>
        public static EventOccurrence? Next(string zone, string weatherZone, WorldEventDefinition e, long from)
        {
            if (e is null) throw new ArgumentNullException(nameof(e));
            // Revue Codex de la PR #107 (tour 2) : une occurrence de la fenêtre précédente peut partir après minuit, après le changement de
            // fenêtre : la recherche commence deux jours plus tôt et garde le départ le plus proche (la fenêtre trouvée et la suivante).
            long window = Math.Max(0, from / WorldClock.MinutesPerDay - 2) / e.EveryDays;
            EventOccurrence? best = null;
            long stopAt = long.MaxValue;
            for (int i = 0; i < MaxSearch && checked(window + i) <= stopAt; i++)
                if (InWindow(zone, weatherZone, e, checked(window + i)) is EventOccurrence o && o.StartAt >= from)
                {
                    if (best is null) stopAt = checked(window + i + 1);
                    if (best is null || o.StartAt < best.StartAt) best = o;
                }
            return best;
        }

        /// <summary>Occurrence du jour <paramref name="day"/>, ou null.</summary>
        public static EventOccurrence? OnDay(string zone, string weatherZone, WorldEventDefinition e, long day)
        {
            if (e is null) throw new ArgumentNullException(nameof(e));
            if (day < 0) return null;
            EventOccurrence? o = InWindow(zone, weatherZone, e, day / e.EveryDays);
            return o != null && o.Day == day ? o : null;
        }

        /// <summary>
        /// V3.25.2 : une occurrence de <paramref name="e"/>, de son annonce à sa fin, touche les minutes absolues [<paramref name="from"/>,
        /// <paramref name="to"/>), au plus un jour ; <paramref name="counts"/> : occurrences comptées (null : toutes).
        /// </summary>
        public static bool Touches(string zone, string weatherZone, WorldEventDefinition e, long from, long to, Func<EventOccurrence, bool>? counts = null)
        {
            if (e is null) throw new ArgumentNullException(nameof(e));
            if (to <= from || to - from > WorldClock.MinutesPerDay) throw new ArgumentOutOfRangeException(nameof(to));
            foreach (long w in WindowsAround(e, Math.Max(0, from) / WorldClock.MinutesPerDay))
                if (InWindow(zone, weatherZone, e, w) is EventOccurrence o && o.AnnounceAt < to && from < o.EndAt && counts?.Invoke(o) != false) return true;
            return false;
        }

        /// <summary>Clé du registre d'un personnage pour l'événement <paramref name="eventId"/> de la zone <paramref name="zone"/>.</summary>
        public static string RegistryKey(string zone, string eventId) => ZoneValidator.EventRegistryKey(zone, eventId);
    }

    /// <summary>Sous-lot V2.5 : ce qu'un événement du monde annonce à un tick.</summary>
    public enum WorldEventNoticeKind
    {
        /// <summary>Annonce à l'avance (« Des feux sur la crête… »).</summary>
        Announced = 0,

        /// <summary>Départ : la cloche du hameau, la faille qui s'ouvre, la meute qui sort du bois.</summary>
        Started = 1,

        /// <summary>Faille : une nouvelle vague d'échos (<see cref="WorldEventNotice.Wave"/>).</summary>
        Wave = 2,

        /// <summary>Réussi (le hameau défendu, la faille refermée).</summary>
        Won = 3,

        /// <summary>Manqué pendant que le personnage était dans la zone.</summary>
        Lost = 4,

        /// <summary>Manqué pendant que le personnage était ailleurs (annoncé à son retour).</summary>
        Missed = 5,

        /// <summary>Récompense de la première réussite donnée (<see cref="WorldEventNotice.Xp"/>, <see cref="WorldEventNotice.Money"/>, objets).</summary>
        Rewarded = 6,

        /// <summary>Récompense de la première réussite qui attend une place dans le sac (annoncé une fois par session).</summary>
        RewardWaiting = 7,

        /// <summary>Une réussite de plus : les remerciements, sans récompense (déjà donnée).</summary>
        Thanks = 8,

        /// <summary>Fin d'une chasse : les bêtes de l'événement s'en vont.</summary>
        Ended = 9,

        /// <summary>Sous-lot V2.6 : une faille restée ouverte laisse une cicatrice (<see cref="WorldEventNotice.Wave"/> : son palier).</summary>
        ScarBorn = 10,

        /// <summary>Sous-lot V2.6 : une cicatrice gagne un palier (avec les jours, ou une nouvelle faille restée ouverte à sa place).</summary>
        ScarGrew = 11,

        /// <summary>Sous-lot V2.6 : une faille refermée à sa place fait reculer la cicatrice d'un palier.</summary>
        ScarReceded = 12,

        /// <summary>Sous-lot V2.6 : une faille refermée efface une cicatrice du premier palier.</summary>
        ScarHealed = 13,

        /// <summary>Sous-lot V2.6 : une cicatrice purifiée (un éclat de Seuil) ; <see cref="WorldEventNotice.Xp"/> : l'expérience gagnée.</summary>
        ScarPurified = 14,

        /// <summary>Sous-lot V2.6 : des échos se lèvent autour d'une cicatrice (une fois quand ils reviennent).</summary>
        ScarStirs = 15,

        /// <summary>
        /// Sous-lot V2.6.1 : une cicatrice au palier de propagation en fait naître une au lieu voisin (<see cref="WorldEventNotice.Group"/> :
        /// la nouvelle ; <see cref="WorldEventNotice.From"/> : celle d'où vient le froid ; <see cref="WorldEventNotice.Day"/> : le jour de la
        /// propagation).
        /// </summary>
        ScarSpread = 16,

        /// <summary>
        /// Sous-lot V2.41.1 : la caravane attaquée est passée sans le joueur (ses gardes ont repoussé les bandits, tirage de
        /// <see cref="WorldEventDefinition.GuardsPercent"/>) : réglée sans issue.
        /// </summary>
        Escaped = 17,

        /// <summary>Sous-lot V2.41.3 : la caravane pillée laisse ses coffres au fort : la quête de reprise s'ouvre.</summary>
        RecoveryOpened = 18,

        /// <summary>Sous-lot V2.41.3 : un coffre repris au fort (<see cref="WorldEventNotice.Wave"/> : son rang).</summary>
        ChestRecovered = 19,

        /// <summary>
        /// Sous-lot V2.41.3 : tous les coffres repris : le contrecoup est annulé ; <see cref="WorldEventNotice.Xp"/> et
        /// <see cref="WorldEventNotice.Money"/> : la récompense donnée.
        /// </summary>
        Recovered = 20,
    }

    public sealed class WorldEventNotice
    {
        public WorldEventNoticeKind Kind { get; }
        public string Event { get; }
        public string Group { get; }
        public long Day { get; }
        public int Wave { get; }
        public long Xp { get; }
        public long Money { get; }
        public IReadOnlyList<(string Item, int Count)> Items { get; }

        /// <summary>Sous-lot V2.6.1 : variante d'où vient une propagation (<see cref="WorldEventNoticeKind.ScarSpread"/>), sinon vide.</summary>
        public string From { get; }

        internal WorldEventNotice(WorldEventNoticeKind kind, string ev, string group, long day, int wave = 0, long xp = 0, long money = 0,
            IReadOnlyList<(string, int)>? items = null, string spreadFrom = "")
        {
            From = spreadFrom;
            Kind = kind;
            Event = ev;
            Group = group;
            Day = day;
            Wave = wave;
            Xp = xp;
            Money = money;
            Items = items ?? Array.Empty<(string, int)>();
        }
    }

    /// <summary>Sous-lot V2.5 : où en est un événement suivi dans la session.</summary>
    public enum WorldEventPhase
    {
        Announced = 0,
        Running = 1,

        /// <summary>Fin passée : les créatures qui restent s'en vont dès qu'elles sont au calme.</summary>
        Ending = 2,
    }

    /// <summary>Sous-lot V2.5 : un événement suivi dans la session, pour l'affichage (annonce, faille, conséquences).</summary>
    public sealed class WorldEventView
    {
        public WorldEventDefinition Event { get; }
        public EventOccurrence Occurrence { get; }
        public WorldEventPhase Phase { get; }

        /// <summary>Faille ouverte (une faille, en cours, pas encore refermée) : sa place.</summary>
        public GroundVector? Rift { get; }

        /// <summary>Créatures de l'événement debout dans la zone.</summary>
        public IReadOnlyList<string> Creatures { get; }

        /// <summary>Ticks de la session (prochain tick simulé) du départ et de la fin.</summary>
        public long StartTick { get; }
        public long EndTick { get; }

        internal WorldEventView(WorldEventDefinition e, EventOccurrence o, WorldEventPhase phase, GroundVector? rift, IReadOnlyList<string> creatures, long startTick, long endTick)
        {
            Event = e;
            Occurrence = o;
            Phase = phase;
            Rift = rift;
            Creatures = creatures;
            StartTick = startTick;
            EndTick = endTick;
        }
    }

    /// <summary>Sous-lot V2.5 : refus de <see cref="WorldSession.CloseRift"/> (refus atomique : rien ne change).</summary>
    public enum RiftRefusal
    {
        None = 0,

        /// <summary>Aucune faille ouverte de cet événement.</summary>
        NoRift = 1,

        /// <summary>Le personnage n'est pas assez près (<see cref="WorldEvents.CloseRange"/>), ou n'est pas là.</summary>
        TooFar = 2,

        /// <summary>Des échos de la faille sont encore debout, attendent d'arriver, ou ont fui sans être vaincus.</summary>
        EchoesRemain = 3,

        /// <summary>Relecture de la PR #107 : toutes les vagues ne sont pas encore sorties (la faille n'a pas fini de cracher ses échos).</summary>
        WavesRemain = 4,
    }

    /// <summary>
    /// Sous-lot V2.5 : les événements du monde d'une session de zone (attaque du hameau, faille du Seuil, chasse de la meute). Tout se décide
    /// du temps du monde (<see cref="WorldEventSchedule"/>) et de l'état du moteur, tick après tick : la même partie donne les mêmes
    /// événements. Les créatures d'un événement prennent le modèle d'une population de la zone (réglée au niveau du joueur) et arrivent sous
    /// une identité nouvelle (<c>bandit_epee3_ev1</c>) ; elles ne prennent jamais les <see cref="ZonePopulations.QuestReserve"/> dernières
    /// places de combattants : la place d'une variante entière est réservée avant la première arrivée (sinon l'occurrence n'a pas lieu, réglée
    /// sans issue). Une occurrence est réglée une seule fois par personnage (registre de la sauvegarde, version 13).
    /// </summary>
    internal sealed class WorldEvents
    {
        /// <summary>Distance au plus entre le bord de l'emprise du personnage et le centre de la faille pour la refermer (provisoire).</summary>
        public static readonly Fixed CloseRange = Fixed.FromInt(3);

        private sealed class Slot
        {
            public WorldEventCreature Creature = null!;
            public Population Like = null!;
            public string? Current;
            public bool Dead;
            public bool Gone;
            public bool Hurt;
            public bool Leashing;

            /// <summary>Revue Codex de la PR #240 : a combattu un personnage (engagée contre lui, ou blessée par lui) au moins une fois.</summary>
            public bool Fought;

            /// <summary>Partie d'elle-même à la fin de l'événement (pas une victoire).</summary>
            public bool Withdrawn;

            public long? RetryAt;

            /// <summary>Sous-lot V2.6 : PV et dégâts, en pour cent de ceux du modèle (cicatrice du Seuil ; 100 sinon).</summary>
            public long Strength = 100;

            /// <summary>Relecture de la PR #110 : écho rôdeur d'une cicatrice.</summary>
            public bool Haunt;

            /// <summary>
            /// Sous-lot V2.28b (2c) : session de zone où joue <see cref="Current"/> (celle du secteur de l'événement au moment de son arrivée).
            /// Une autre session de ce secteur (réouverture) ne l'a pas : la créature y revient à sa place, après une place réservée.
            /// </summary>
            public Zone? Session;

            /// <summary>
            /// Sous-lot V2.28b (2c) : arrivée sans place réservée (secteur fermé au départ de l'occurrence, ou réouvert depuis) : elle réserve
            /// sa place dans la session de son secteur avant d'arriver, et n'en garde aucune avant.
            /// </summary>
            public bool NeedsPlace;

            /// <summary>
            /// Sous-lot V2.28b (2c), même règle que les chefs (décision de Damien du 14 novembre 2026, « AAA », 2, par analogie) : état emporté
            /// au renouvellement de la session (place, PV, ressources), gardé jusqu'à l'arrivée effective (ArrivedTick) et réutilisé à chaque
            /// nouvel essai, à la place libre la plus proche.
            /// </summary>
            public CombatantPlacement? CarryPlace;
            public CarriedState? CarryState;
        }

        /// <summary>Sous-lot V2.6 : échos rôdeurs d'une cicatrice (une place par écho rôdeur de la variante) et minute absolue de leur retour.</summary>
        private sealed class Haunt
        {
            public Slot?[] Slots = Array.Empty<Slot?>();
            public long[] ReadyAt = Array.Empty<long>();
            public bool Stirred;
        }

        /// <summary>Sous-lot V2.6 : échos rôdeurs par cicatrice (clé de la sauvegarde), dans l'ordre des clés.</summary>
        private readonly SortedDictionary<string, Haunt> _haunts = new SortedDictionary<string, Haunt>(StringComparer.Ordinal);

        private sealed class Run
        {
            public EventOccurrence Occurrence = null!;
            public bool Announced;
            public bool Started;
            public bool Ending;
            public bool Closed;
            public int WavesSpawned;

            /// <summary>Relecture de la PR #107 : pas de place à son départ : l'occurrence n'a pas eu lieu (ni départ, ni fin annoncés).</summary>
            public bool Refused;
            public long NextWaveTick;
            public readonly List<Slot> Slots = new List<Slot>();
        }

        private readonly ZoneDefinition _zone;
        private readonly string _weatherZone;
        private readonly Dictionary<string, Run?> _runs = new Dictionary<string, Run?>(StringComparer.Ordinal);
        private readonly Dictionary<string, Population> _byCreature = new Dictionary<string, Population>(StringComparer.Ordinal);
        private readonly HashSet<string> _waitingAnnounced = new HashSet<string>(StringComparer.Ordinal);
        private int _counter;
        private bool _opened;

        /// <summary>
        /// Relecture de la PR #110 : change dès qu'une créature d'événement ou un écho rôdeur arrive, tombe, part, ou qu'une occurrence
        /// commence ou finit (les vues des cicatrices ne sont recalculées que si elle change).
        /// </summary>
        public int Version { get; private set; }

        private void Changed() => Version = unchecked(Version + 1);

        /// <summary>Relecture de la PR #107 : jour de la dernière occurrence tentée par événement (une occurrence n'est tentée qu'une fois par session).</summary>
        private readonly Dictionary<string, long> _tried = new Dictionary<string, long>(StringComparer.Ordinal);
        private long _minuteSeen = -1;

        /// <summary>
        /// V3.24.5 : les événements que ce suivi fait vivre (créatures, failles), dans l'ordre de la zone : tous sauf l'incendie d'un champ,
        /// sans créature, que la partie suit à part (<c>WorldSession.Fire</c>).
        /// </summary>
        private readonly List<WorldEventDefinition> _list;

        public WorldEvents(ZoneDefinition zone, string weatherZone, Func<WorldEventDefinition, string?>? sectorOf = null)
        {
            _zone = zone;
            _weatherZone = weatherZone;
            _list = zone.Events.Where(e => e.Kind != WorldEventKind.Fire).ToList();
            foreach (WorldEventDefinition e in _list)
            {
                _runs[e.Id] = null;
                _sectors[e.Id] = sectorOf?.Invoke(e);
            }
        }

        /// <summary>
        /// Sous-lot V2.28b (2c), décision de Damien du 14 novembre 2026 (« AAA », 3) : secteur de simulation de chaque événement (celui de son
        /// lieu ; tous ses groupes y tiennent, vérifié par le validateur) ; null hors de l'hôte des secteurs (la session de la partie).
        /// </summary>
        private readonly Dictionary<string, string?> _sectors = new Dictionary<string, string?>(StringComparer.Ordinal);

        /// <summary>Sous-lot V2.28b (2c) : secteur de l'événement <paramref name="eventId"/> (null hors de l'hôte).</summary>
        public string? SectorOf(string eventId) => _sectors.TryGetValue(eventId, out string? s) ? s : null;

        /// <summary>Population modèle d'une créature d'événement, ou null.</summary>
        public Population? Of(string combatant) => _byCreature.TryGetValue(combatant, out Population p) ? p : null;

        /// <summary>Le PNJ <paramref name="npc"/> est réfugié (attaque en cours) : sa place de refuge, sinon null.</summary>
        public GroundVector? RefugeOf(string npc)
        {
            foreach (Run? run in _runs.Values)
                if (run is { Started: true } r && r.Occurrence.Event.Refuge is GroundVector refuge && !Settled(r) && r.Occurrence.Event.Villagers.Contains(npc))
                    return refuge;
            return null;
        }

        /// <summary>V3.25.2 : une attaque est en cours : commencée, ni repoussée, ni arrivée à sa fin (des bandits qui traînent après ne comptent plus).</summary>
        public bool RaidUnderway => _runs.Values.Any(r => r is { Started: true, Closed: false, Ending: false, Refused: false } && r.Occurrence.Event.Kind == WorldEventKind.Raid);

        private static bool Settled(Run r) => r.Closed || (r.Ending && r.Slots.All(s => s.Dead || s.Gone));

        /// <summary>
        /// Relecture de la PR #107 : places réservées et pas encore prises : créatures d'événement sans combattant (pas encore arrivées, place
        /// occupée, arrivée refusée, laisse). Chacune garde sa place jusqu'à son arrivée ou son abandon.
        /// </summary>
        internal int PendingPlaces => PendingIn(null, all: true);

        /// <summary>Revue Codex de la PR #160 (1er tour) : une occurrence de l'événement <paramref name="eventId"/> est-elle en cours (pas encore réglée) ?</summary>
        internal bool Running(string eventId) => _runs.TryGetValue(eventId, out Run? r) && r != null;

        /// <summary>
        /// Sous-lot V2.28b (2c) : places réservées et pas encore prises dans la session du secteur <paramref name="sector"/> (événements et
        /// échos rôdeurs de ce secteur ; <paramref name="all"/> : de tous).
        /// </summary>
        internal int PendingIn(string? sector, bool all = false)
        {
            int n = 0;
            // Relecture indépendante de la PR #160 : des boucles, aucun délégué par appel.
            foreach (KeyValuePair<string, Run?> r in _runs)
                if (r.Value != null && (all || SectorOf(r.Key) == sector))
                    foreach (Slot s in r.Value.Slots)
                        if (Pending(s)) n = checked(n + 1);
            foreach (KeyValuePair<string, Haunt> h in _haunts)
                if (all || SectorOf(HauntEvent(h.Key)) == sector)
                    foreach (Slot? s in h.Value.Slots)
                        if (s != null && Pending(s)) n = checked(n + 1);
            return n;
        }

        /// <summary>Sous-lot V2.28b (2c) : événement d'une cicatrice (sa clé : « événement/variante », <see cref="WorldSession.ScarStates"/>).</summary>
        private string HauntEvent(string key) => _hauntEvents.TryGetValue(key, out string? id) ? id : string.Empty;

        private readonly Dictionary<string, string> _hauntEvents = new Dictionary<string, string>(StringComparer.Ordinal);

        // Sous-lot V2.28b (2c) : une arrivée sans place réservée (NeedsPlace) n'en garde aucune.
        private static bool Pending(Slot s) => s.Current is null && !s.Dead && !s.Gone && !s.NeedsPlace;

        /// <summary>Sous-lot V2.28b (2c) : une faille de l'événement <paramref name="eventId"/> est ouverte (quelle que soit sa variante).</summary>
        public bool RiftOpenAnywhere(string eventId) =>
            _runs.TryGetValue(eventId, out Run? r) && r is { Started: true, Closed: false, Ending: false, Refused: false } && r.Occurrence.Event.Kind == WorldEventKind.Rift;

        /// <summary>Sous-lot V2.6 : une faille de l'événement <paramref name="eventId"/> est ouverte à la variante <paramref name="group"/>.</summary>
        public bool RiftOpenAt(string eventId, string group) =>
            _runs.TryGetValue(eventId, out Run? r) && r is { Started: true, Closed: false, Ending: false, Refused: false } && r.Occurrence.Group.Id == group;

        /// <summary>Sous-lot V2.6 : échos rôdeurs de la cicatrice <paramref name="key"/> debout dans la zone.</summary>
        public IReadOnlyList<string> HauntsOf(string key) =>
            _haunts.TryGetValue(key, out Haunt? h) ? h.Slots.Where(s => s is { Dead: false, Gone: false } && s.Current != null).Select(s => s!.Current!).ToList() : (IReadOnlyList<string>)Array.Empty<string>();

        /// <summary>Sous-lot V2.6 : la cicatrice <paramref name="key"/> a des échos rôdeurs debout ou qui vont arriver (place réservée).</summary>
        public bool HauntsRemain(string key) => _haunts.TryGetValue(key, out Haunt? h) && h.Slots.Any(s => s is { Dead: false, Gone: false });

        public IReadOnlyList<WorldEventView> Views(Zone zone)
        {
            var list = new List<WorldEventView>();
            foreach (WorldEventDefinition e in _list)
            {
                if (!(_runs[e.Id] is Run r)) continue;
                var alive = r.Slots.Where(s => s.Current != null && !s.Dead && !s.Gone).Select(s => s.Current!).ToList();
                WorldEventPhase phase = r.Ending ? WorldEventPhase.Ending : r.Started ? WorldEventPhase.Running : WorldEventPhase.Announced;
                GroundVector? rift = e.Kind == WorldEventKind.Rift && r.Started && !r.Closed && !r.Ending ? r.Occurrence.Group.Position : null;
                list.Add(new WorldEventView(e, r.Occurrence, phase, rift, alive, SessionTick(zone, r.Occurrence.StartAt), SessionTick(zone, r.Occurrence.EndAt)));
            }
            return list;
        }

        private static long SessionTick(Zone zone, long minute) => checked(WorldEventSchedule.TickAt(zone.Clock, minute) - zone.StartWorldTick);

        /// <summary>
        /// Après un tick de la zone (et des populations) : annonces, départs, arrivées, vagues, laisses, issues ; les réglages passent par
        /// <paramref name="world"/> (registre, récompenses, faits).
        /// </summary>
        public IReadOnlyList<WorldEventNotice> Step(WorldSession world, Zone zone, int reserved)
        {
            // Relecture indépendante de la PR #160 : aucune allocation par tick (délégués faits une fois, lisant la session et les places du tick).
            _soloZone = zone;
            _soloReserved = reserved;
            return Step(world, zone, _soloSessionOf ??= _ => _soloZone, _soloReservedIn ??= _ => _soloReserved);
        }

        private Zone? _soloZone;
        private int _soloReserved;
        private Func<string?, Zone?>? _soloSessionOf;
        private Func<string?, int>? _soloReservedIn;

        /// <summary>
        /// Sous-lot V2.28b (2c) : chaque événement (et les échos rôdeurs de ses cicatrices) joue dans la session du secteur de son lieu
        /// (<paramref name="sessionOf"/>, null si ce secteur n'est pas ouvert), avec les places gardées de ce secteur (<paramref name="reservedIn"/>).
        /// Son déroulé (annonce, départ, vagues, fin, issue) suit le temps du monde, que son secteur soit ouvert ou non ; ses créatures n'y
        /// arrivent que quand il l'est. Les échéances sont en ticks du <b>monde</b> (horloge commune à toutes les sessions).
        /// </summary>
        public IReadOnlyList<WorldEventNotice> Step(WorldSession world, Zone zone, Func<string?, Zone?> sessionOf, Func<string?, int> reservedIn)
        {
            if (zone.Engine.IsFinished) return Array.Empty<WorldEventNotice>();
            var notices = new List<WorldEventNotice>();
            long nowTick = zone.WorldTick;   // tick du monde (toutes les sessions ouvertes sont au même)
            long now = WorldEventSchedule.Absolute(zone.Clock.At(nowTick));
            if (!_opened)
            {
                _opened = true;
                Open(world, now, notices);
            }
            bool minuteChanged = now != _minuteSeen;
            _minuteSeen = now;
            foreach (WorldEventDefinition e in _list)
            {
                Run? run = _runs[e.Id];
                if (run is null)
                {
                    if (!minuteChanged) continue;
                    // Revue Codex de la PR #107 (tour 2) : la première occurrence en cours ni réglée ni déjà tentée (deux peuvent se chevaucher).
                    EventOccurrence? o = null;
                    foreach (EventOccurrence c in WorldEventSchedule.AllAround(_zone.Id, _weatherZone, e, now))
                    {
                        if (e.Settles && world.EventEntry(e).Last >= c.Day) continue;   // déjà réglée pour ce personnage
                        // Relecture de la PR #107 : une occurrence n'est tentée qu'une fois par session (pas de place, registre plein : rien ne la relance).
                        if (_tried.TryGetValue(e.Id, out long tried) && tried >= c.Day) continue;
                        o = c;
                        break;
                    }
                    if (o is null) continue;
                    // V3.24.7 : une faille de la lune attend la date de l'hôte (elle peut arriver un peu après le chargement) avant d'être jugée.
                    if (e.RedNight && !world.MoonKnown) continue;
                    _tried[e.Id] = o.Day;
                    if (world.Level < e.MinLevel || !world.EventAllowed(e, o))   // V3.24.2 : faits du personnage (schéma 20), même règle ; V3.24.7 : la lune
                    {
                        // Choix de Damien du 7 novembre 2026 : sous le niveau minimum, l'occurrence n'a pas lieu pour ce personnage : ni annonce,
                        // ni arrivée, ni issue ; elle est seulement notée au registre (sans issue), pour ne jamais compter plus tard.
                        if (e.Settles) world.SettleEvent(e, o, EventOutcome.None, null, notices);
                        continue;
                    }
                    _runs[e.Id] = run = new Run { Occurrence = o };
                    Changed();
                }
                string? sector = SectorOf(e.Id);
                StepRun(world, sessionOf(sector), sector, run, now, nowTick, reservedIn(sector), notices);
                if (Settled(run) || (run.Ending && run.Slots.Count == 0))
                {
                    if (!run.Closed && e.Settles) Settle(world, run, notices);
                    else if (!e.Settles && !run.Refused) notices.Add(new WorldEventNotice(WorldEventNoticeKind.Ended, e.Id, run.Occurrence.Group.Id, run.Occurrence.Day));
                    _runs[e.Id] = null;
                    Changed();
                }
            }
            StepHaunts(world, sessionOf, reservedIn, now, nowTick, minuteChanged, notices);
            // Récompense due (sac plein à la réussite, ou dans une session précédente) : donnée dès qu'elle tient.
            foreach (WorldEventDefinition e in _list)
                if (e.Settles && world.EventEntry(e).Owed)
                {
                    if (world.GiveEventReward(e, notices)) _waitingAnnounced.Remove(e.Id);
                    else if (_waitingAnnounced.Add(e.Id)) notices.Add(new WorldEventNotice(WorldEventNoticeKind.RewardWaiting, e.Id, string.Empty, world.EventEntry(e).Last));
                }
            return notices;
        }

        /// <summary>
        /// Début de la session : pour chaque événement à issue, une première ligne du registre (aucune occurrence passée ne compte pour un
        /// personnage qui découvre l'événement) ; sinon, la dernière occurrence finie et pas encore réglée est manquée (le personnage était
        /// ailleurs). Une seule, la plus récente.
        /// </summary>
        private void Open(WorldSession world, long now, List<WorldEventNotice> notices)
        {
            foreach (WorldEventDefinition e in _list)
            {
                if (!e.Settles) continue;
                EventOccurrence? last = WorldEventSchedule.LastEnded(_zone.Id, _weatherZone, e, now);
                if (!world.HasEventEntry(e))
                {
                    world.SetEventEntry(e, new SavedEvent(WorldEventSchedule.RegistryKey(_zone.Id, e.Id), 0, 0, last?.Day ?? -1, EventOutcome.None));
                    continue;
                }
                // Choix de Damien du 7 novembre 2026 : sous le niveau minimum, pas de pillage pendant l'absence (notée sans issue).
                // V3.24.7 : une faille de la lune manquée ne compte jamais comme perdue (ni avis, ni échec : la Nuit Rouge ne punit pas l'absent).
                if (last != null && last.Day > world.EventEntry(e).Last && NeverLost(e)) world.SettleEvent(e, last, EventOutcome.None, null, notices);
                else if (last != null && last.Day > world.EventEntry(e).Last)
                    world.SettleEvent(e, last, world.Level < e.MinLevel || !world.EventAllowed(e, last) ? EventOutcome.None : EventOutcome.Lost, WorldEventNoticeKind.Missed, notices);
            }
        }

        private void StepRun(WorldSession world, Zone? zone, string? sector, Run run, long now, long nowTick, int reserved, List<WorldEventNotice> notices)
        {
            // Sous-lot V2.28b (2c) : session du secteur de l'événement (null : secteur fermé ; finie : renouvelée au tick suivant).
            Zone? live = zone != null && !zone.Engine.IsFinished ? zone : null;
            EventOccurrence o = run.Occurrence;
            WorldEventDefinition e = o.Event;
            long tickMs = _zone.Setup.Combat.TickMilliseconds;
            if (!run.Announced && !run.Started && now < o.StartAt)
            {
                run.Announced = true;
                if (e.AnnounceMinutes > 0) notices.Add(new WorldEventNotice(WorldEventNoticeKind.Announced, e.Id, o.Group.Id, o.Day));
            }
            // Revue Codex de la PR #403 : les conditions du personnage sont revues au départ. Une occurrence annoncée qui ne lui est plus
            // permise (la revanche de la bande, son lieutenant vaincu entre l'annonce et le départ) n'a pas lieu : réglée sans issue (ni
            // attaque, ni pillage, ni récompense), comme sous le niveau minimum. Un événement sans condition de faits reste permis (le niveau
            // ne baisse jamais) : rien ne change pour lui.
            if (!run.Started && now >= o.StartAt && (world.Level < e.MinLevel || !world.EventAllowed(e, o)))
            {
                run.Started = true;
                run.Announced = true;
                run.Ending = true;
                run.Refused = true;
                Changed();
                if (e.Settles) world.SettleEvent(e, o, EventOutcome.None, null, notices);
                run.Closed = true;
                return;
            }
            if (!run.Started && now >= o.StartAt)
            {
                run.Started = true;
                run.Announced = true;
                Changed();
                // Sous-lot V2.28b (2c) : secteur fermé : l'occurrence a lieu quand même ; ses créatures réservent leur place à leur arrivée.
                if (live != null && !Reserve(live, sector, reserved, o.Group.Creatures.Count))
                {
                    // Plus de place hors de la réserve des quêtes : l'occurrence n'a pas lieu, réglée sans issue (ni victoire ni pillage).
                    run.Ending = true;
                    run.Refused = true;
                    if (e.Settles) world.SettleEvent(e, o, EventOutcome.None, null, notices);
                    run.Closed = true;
                    return;
                }
                notices.Add(new WorldEventNotice(WorldEventNoticeKind.Started, e.Id, o.Group.Id, o.Day, 1));
                AddWave(run, world, live is null);
                run.WavesSpawned = 1;
                run.NextWaveTick = checked(nowTick + e.WaveMs / tickMs);
            }
            if (!run.Started) return;
            if (!run.Ending && now >= o.EndAt) run.Ending = true;
            // Faille : vague suivante, à son heure ou dès que toute la vague précédente est vaincue, si la faille est encore ouverte et qu'il
            // reste de la place hors de la réserve (sinon la vague ne sort pas : elle compte comme sortie).
            if (e.Kind == WorldEventKind.Rift && !run.Closed && !run.Ending && run.WavesSpawned < e.Waves
                && (nowTick >= run.NextWaveTick || run.Slots.All(s => s.Dead)))
            {
                run.WavesSpawned++;
                run.NextWaveTick = checked(nowTick + e.WaveMs / tickMs);
                if (live is null || Reserve(live, sector, reserved, o.Group.Creatures.Count))
                {
                    AddWave(run, world, live is null);
                    notices.Add(new WorldEventNotice(WorldEventNoticeKind.Wave, e.Id, o.Group.Id, o.Day, run.WavesSpawned));
                }
            }
            foreach (Slot s in run.Slots) StepSlot(live, zone, sector, s, nowTick, tickMs, reserved, run.Ending);
            // Attaque : plus aucun assaillant debout (vaincus, ou enfuis faute de place pour revenir), même après la fin si le combat a continué.
            // Sous-lot V2.41.1 : l'attaque d'une caravane se défend de même.
            if ((e.Kind == WorldEventKind.Raid || e.Kind == WorldEventKind.Caravan) && run.Slots.All(s => s.Dead || (s.Gone && !s.Withdrawn)) && (!run.Ending || run.Slots.Any(s => s.Dead && s.Hurt)))
            {
                run.Closed = true;
                if (run.Slots.Any(s => s.Hurt)) world.SettleEvent(e, o, EventOutcome.Won, null, notices);
                else world.SettleEvent(e, o, EventOutcome.None, null, notices);
                return;
            }
            if (run.Ending && live != null)
                foreach (Slot s in run.Slots)
                    if (s.Current != null && !s.Dead && !s.Gone && !s.Leashing && ReferenceEquals(s.Session, live))
                    {
                        CombatantView v = live.Engine.View(s.Current);
                        if (v.IsPresent && !HeldByPlayer(live.Engine, v) && TryLeave(live, s.Current)) s.Gone = s.Withdrawn = true;
                    }
        }

        /// <summary>Retenue par un combat contre un personnage : une fin d'événement ne coupe jamais ce combat.</summary>
        private static bool HeldByPlayer(CombatEngine engine, CombatantView v) =>
            v.Engaged && v.CurrentTarget is string target && engine.View(target).Kind == CombatantKind.Character;

        private void AddWave(Run run, WorldSession world, bool needsPlace = false)
        {
            // Sous-lot V2.6 : une faille qui s'ouvre sur une cicatrice crache des échos plus forts (palier de la cicatrice à cette vague).
            long strength = world.ScarStrength(run.Occurrence.Event, run.Occurrence.Group.Id);
            // V3.24.2 (schéma 20) : plus fortes quand le personnage connaît le fait (la revanche de la bande, au verdict « parjure »).
            if (run.Occurrence.Event.StrongerFact is string sf && world.KnowsEventFact(sf)) strength = checked(strength * run.Occurrence.Event.StrongerPercent / 100);
            foreach (WorldEventCreature c in run.Occurrence.Group.Creatures)
                run.Slots.Add(new Slot { Creature = c, Like = world.PopulationFor(c.Like), RetryAt = -1, Strength = strength, NeedsPlace = needsPlace });
        }

        /// <summary>
        /// Place pour <paramref name="count"/> créatures de plus, hors de la réserve des quêtes, des places gardées (formes de chef) et des
        /// places déjà réservées par les créatures d'événement qui n'ont pas encore de combattant (<see cref="PendingPlaces"/>).
        /// </summary>
        private bool Reserve(Zone zone, string? sector, int reserved, int count)
        {
            // Sous-lot V2.28b (2c) : les places déjà réservées dans cette session (celles de son secteur ; hors de l'hôte : toutes).
            int pending = PendingIn(sector, all: sector is null);
            return Fits(zone.Engine.PlacesTaken, pending, reserved, count, zone.Setup.Combat.MaxCombatants)
                // Sous-lot V2.26 : places recyclées, identités bornées par la session.
                && checked(pending + reserved + count) <= zone.Engine.IdentitiesLeft;
        }

        /// <summary>Relecture de la PR #107 : la règle de place, en nombres (testée seule).</summary>
        internal static bool Fits(int combatants, int pending, int reserved, int count, int max) =>
            checked(combatants + pending + reserved + ZonePopulations.QuestReserve + count) <= max;

        /// <param name="zone">Session du secteur où la créature peut jouer à ce tick (null : secteur fermé, ou session finie).</param>
        /// <param name="held">Session que l'hôte tient pour ce secteur, même finie (null : secteur fermé).</param>
        private void StepSlot(Zone? zone, Zone? held, string? sector, Slot s, long now, long tickMs, int reserved, bool ending)
        {
            if (s.Dead || s.Gone) return;
            // Revue Codex de la PR #160 (1er tour) : la créature jouait dans une session que l'hôte ne tient plus (secteur fermé, ou fermé
            // puis rouvert : une vraie réouverture). Relever : sa mort (et qui l'a blessée) est lue sur cette session ; remplacer : sinon elle
            // n'y est plus, en attente sans place ; elle reviendra à sa place, PV pleins, à l'ouverture. L'occurrence avance au temps du monde
            // (à son échéance, une créature absente s'en va) et finit avec son issue normale. Une session finie encore tenue (renouvelée au
            // tick suivant) est laissée au renouvellement (Renew), qui la relève de même.
            if (s.Current != null && s.Session != null && !ReferenceEquals(s.Session, held)) Release(s);
            // Relecture de la PR #107 : après la fin, aucune arrivée : une créature qui n'est pas là ne viendra plus.
            if (ending && s.Current is null)
            {
                s.Gone = s.Withdrawn = true;
                return;
            }
            // Sous-lot V2.28b (2c) : secteur fermé (ou session finie, renouvelée au tick suivant) : rien n'arrive ni n'est relevé.
            if (zone is null) return;
            CombatEngine engine = zone.Engine;
            long sessionTick = engine.CurrentTick;   // les faits du moteur (arrivée attendue) sont en ticks de sa session
            if (s.Current is string id)
            {
                CombatantView v = engine.View(id);
                if (v.HurtByCharacter || HeldByPlayer(engine, v)) s.Fought = true;
                // Sous-lot V2.28b (2c) : arrivée effective (fait du moteur) : l'état emporté est consommé, même si elle est déjà morte.
                if (s.CarryPlace != null && v.ArrivedTick != null)
                {
                    s.CarryPlace = null;
                    s.CarryState = null;
                }
                bool refused = !v.IsPresent && !v.HasLeft && !v.IsDead && v.ArrivalTick is long at && at < sessionTick;
                if (v.IsDead)
                {
                    Changed();
                    s.Dead = true;
                    s.Hurt |= v.HurtByCharacter;
                    return;
                }
                if (v.HasLeft || refused)
                {
                    Changed();
                    // Revue Codex de la PR #110 (tour 2) : un écho rôdeur qui a fui (laisse) ne revient pas une seconde plus tard : il est
                    // parti, et revient après le délai des rôdeurs (StepHaunts) ; une arrivée refusée réessaie comme les autres.
                    if (s.Haunt && v.HasLeft && !ending)
                    {
                        s.Leashing = false;
                        s.Gone = true;
                        return;
                    }
                    // Laisse (ou arrivée refusée) : une vie calme revient à sa place une seconde plus tard, si une nouvelle place se réserve
                    // maintenant (relecture de la PR #107 : avant tout retour) ; sinon elle a pris la fuite. Après la fin, elle est partie.
                    // Sous-lot V2.28b (2c) : une créature emportée dont l'arrivée est refusée garde son état emporté pour le nouvel essai ; une
                    // laisse l'efface (elle revient à sa place, comme une vie calme).
                    s.Leashing = false;
                    if (v.HasLeft)
                    {
                        s.CarryPlace = null;
                        s.CarryState = null;
                    }
                    if (ending || !Reserve(zone, sector, reserved, 1))
                    {
                        s.Gone = true;
                        s.Withdrawn = ending;
                        return;
                    }
                    s.Current = null;
                    s.RetryAt = checked(now + Math.Max(1, 1000 / tickMs));
                    return;
                }
                if (!s.Leashing && v.IsPresent && v.Engaged && v.CurrentTarget is string target && engine.View(target) is CombatantView t
                    && t.IsPresent && !t.IsDead && v.Position is GroundVector a && v.Radius is Fixed ra && t.Position is GroundVector b && t.Radius is Fixed rb
                    && ZonePopulations.Beyond(a, ra, b, rb, s.Like.LeashRange) && TryLeave(zone, id))
                    s.Leashing = true;
                return;
            }
            // Sa place est déjà réservée (vague, ou retour réservé ci-dessus) : l'arrivée n'en prend pas d'autre.
            if ((s.RetryAt ?? -1) > now) return;
            // Sous-lot V2.28b (2c) : sans place réservée (secteur fermé au départ, ou rouvert depuis) : elle la réserve d'abord ; sinon elle
            // attend la seconde suivante (aucune exception, aucun essai qui prendrait la place d'une autre).
            if (s.NeedsPlace)
            {
                if (!Reserve(zone, sector, reserved, 1))
                {
                    s.RetryAt = checked(now + Math.Max(1, 1000 / tickMs));
                    return;
                }
                s.NeedsPlace = false;
            }
            Join(zone, s, now, tickMs);
        }

        /// <summary>
        /// Revue Codex de la PR #160 (1er tour) : relève la créature sur la session qu'elle quitte (morte : vaincue, blessée ou non par le
        /// personnage), puis, vivante, la remet en attente sans place (elle reviendra à sa place, PV pleins). Son identité n'est plus celle
        /// d'une créature d'événement.
        /// </summary>
        private void Release(Slot s)
        {
            string id = s.Current!;
            CombatantView v = s.Session!.Engine.View(id);
            _byCreature.Remove(id);
            s.Current = null;
            s.Session = null;
            s.Leashing = false;
            s.CarryPlace = null;
            s.CarryState = null;
            if (v.IsDead)
            {
                s.Dead = true;
                s.Hurt |= v.HurtByCharacter;
            }
            else
            {
                s.NeedsPlace = true;
                s.RetryAt = -1;
            }
            Changed();
        }

        private void Join(Zone zone, Slot s, long now, long tickMs)
        {
            CombatEngine engine = zone.Engine;
            AssailantSetup t = s.Strength > 100 ? ZoneScaling.Strengthen(s.Like.Template, s.Strength) : s.Like.Template;
            CombatantPlacement model = t.Placement!;
            var place = new CombatantPlacement(s.Creature.Position, model.Radius, model.Facing, model.Speed);
            // Sous-lot V2.28b (2c) : une créature emportée arrive à la place libre la plus proche de la sienne (règle d'arrivée ; une
            // créature : le personnage lui est solide), avec son état emporté.
            if (s.CarryPlace is CombatantPlacement carried)
            {
                if (SectorWorld.FreeSpotOf(zone, carried.Position, carried.Radius, character: false) is not GroundVector free)
                {
                    s.RetryAt = checked(now + Math.Max(1, 1000 / tickMs));
                    return;
                }
                place = new CombatantPlacement(free, carried.Radius, carried.Facing, model.Speed);
            }
            else if (Occupied(engine, place))
            {
                s.RetryAt = checked(now + Math.Max(1, 1000 / tickMs));
                return;
            }
            var taken = new HashSet<string>(engine.CombatantIds, StringComparer.Ordinal);
            string id;
            do id = $"{s.Like.Creature}_ev{_counter = checked(_counter + 1)}"; while (taken.Contains(id));
            // Revue Codex de la PR #159 (4e tour) : références adaptées aux combattants de la session par la règle unique
            // (CombatantReferences.Adapt) ; une créature liée à une cible absente ne vient pas (aucun nouvel essai sans fin).
            // Sous-lot V2.4.1 : elle n'erre pas (elle attend à sa place, comme en V2.5 : la faille, l'attaque, la chasse ne changent pas).
            if (CombatantReferences.Adapt(t.Copy(id, t.Target, t.Attacks, t.Health, place, checked(engine.CurrentTick * tickMs), t.Behavior?.WithoutWander(),
                s.CarryPlace != null ? s.CarryState : null, null), taken.Contains) is not AssailantSetup setup)
            {
                s.Gone = true;
                s.RetryAt = null;
                Changed();
                return;
            }
            try
            {
                engine.Join(setup);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
            {
                s.RetryAt = checked(now + Math.Max(1, 1000 / tickMs));
                return;
            }
            s.Current = id;
            s.Session = zone;
            s.RetryAt = null;
            _byCreature[id] = s.Like;
            // Relecture de la PR #110 : un écho rôdeur revient sans fin : sa mort n'est pas inscrite au registre (borné).
            if (Transient(s)) zone.Transient(id);
            Changed();
        }

        private static bool Occupied(CombatEngine engine, CombatantPlacement place)
        {
            foreach (string id in engine.CombatantIds)
            {
                CombatantView v = engine.View(id);
                if (!v.IsPresent || v.IsDead || v.Position is not GroundVector p || v.Radius is not Fixed r) continue;
                if (!ZonePopulations.Beyond(p, r, place.Position, place.Radius, Fixed.Zero)) return true;
            }
            return false;
        }

        private static bool TryLeave(Zone zone, string combatant)
        {
            try
            {
                zone.Leave(combatant);
                return true;
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException)
            {
                return false;
            }
        }

        /// <summary>
        /// Sous-lot V2.6 : échos qui rôdent autour des cicatrices. À partir de <see cref="WorldEventScar.HauntStage"/>, une cicatrice garde
        /// autour d'elle un écho rôdeur de plus par palier (au plus les <c>haunts</c> de sa variante), plus forts selon son palier ; un écho
        /// vaincu ou enfui revient <see cref="WorldEventScar.HauntRespawnMinutes"/> minutes du monde plus tard. Même règle de place que les
        /// événements (réserve des quêtes, places gardées), réservée avant l'arrivée ; sans place, il attend la minute suivante. Pendant qu'une
        /// faille est ouverte à sa place, aucun ne se lève. Une cicatrice effacée laisse partir les siens dès qu'ils sont au calme.
        /// </summary>
        private void StepHaunts(WorldSession world, Func<string?, Zone?> sessionOf, Func<string?, int> reservedIn, long now, long nowTick, bool minuteChanged,
            List<WorldEventNotice> notices)
        {
            long tickMs = _zone.Setup.Combat.TickMilliseconds;
            var live = new HashSet<string>(StringComparer.Ordinal);
            foreach ((string key, WorldEventDefinition e, WorldEventGroup g, int stage) in world.ScarStates())
            {
                live.Add(key);
                _hauntEvents[key] = e.Id;
                // Sous-lot V2.28b (2c) : les échos rôdeurs jouent dans la session du secteur de l'événement (null : secteur fermé).
                string? sector = SectorOf(e.Id);
                Zone? held = sessionOf(sector);
                Zone? zone = held != null && !held.Engine.IsFinished ? held : null;
                int reserved = reservedIn(sector);
                WorldEventScar rule = e.Scar!;
                if (g.Haunts.Count == 0) continue;
                if (!_haunts.TryGetValue(key, out Haunt? h))
                    _haunts[key] = h = new Haunt { Slots = new Slot?[g.Haunts.Count], ReadyAt = new long[g.Haunts.Count] };
                int want = RiftOpenAt(e.Id, g.Id) ? 0 : rule.HauntsAt(stage, g.Haunts.Count);
                long strength = rule.StrengthAt(stage);
                bool rose = false, any = false;
                for (int i = 0; i < h.Slots.Length; i++)
                {
                    if (h.Slots[i] is Slot s)
                    {
                        // Relecture de la PR #110 : un écho de trop (la cicatrice a reculé, une faille s'ouvre à sa place) ou plus fort que son
                        // palier s'en va dès qu'il ne se bat plus contre un personnage ; il revient à la minute suivante s'il est encore voulu.
                        bool surplus = i >= want || s.Strength > strength;
                        StepSlot(zone, held, sector, s, nowTick, tickMs, reserved, surplus);
                        if (surplus && Withdraw(zone, s)) h.ReadyAt[i] = now;
                        else if (s.Dead || s.Gone) h.ReadyAt[i] = checked(now + rule.HauntRespawnMinutes);
                        if (s.Dead || s.Gone) h.Slots[i] = null;
                        else any = true;
                        continue;
                    }
                    if (i >= want || !minuteChanged || now < h.ReadyAt[i] || zone is null || !Reserve(zone, sector, reserved, 1)) continue;
                    WorldEventCreature c = g.Haunts[i];
                    h.Slots[i] = new Slot { Creature = c, Like = world.PopulationFor(c.Like), RetryAt = -1, Strength = strength, Haunt = true };
                    rose = any = true;
                    Changed();
                }
                // Une annonce quand ils se lèvent (une fois, puis de nouveau après qu'ils ont tous été vaincus).
                if (rose && !h.Stirred) notices.Add(new WorldEventNotice(WorldEventNoticeKind.ScarStirs, e.Id, g.Id, now / WorldClock.MinutesPerDay, stage));
                h.Stirred = any;
            }
            // Cicatrices effacées (purifiées, guéries) : leurs échos s'en vont dès qu'ils ne se battent plus contre un personnage.
            foreach (KeyValuePair<string, Haunt> pair in _haunts)
            {
                if (live.Contains(pair.Key)) continue;
                string? sector = SectorOf(HauntEvent(pair.Key));
                Zone? held = sessionOf(sector);
                Zone? zone = held != null && !held.Engine.IsFinished ? held : null;
                int reserved = reservedIn(sector);
                for (int i = 0; i < pair.Value.Slots.Length; i++)
                {
                    if (!(pair.Value.Slots[i] is Slot s)) continue;
                    StepSlot(zone, held, sector, s, nowTick, tickMs, reserved, true);
                    Withdraw(zone, s);
                    if (s.Dead || s.Gone) pair.Value.Slots[i] = null;
                }
                pair.Value.Stirred = false;
            }
        }

        /// <summary>
        /// Relecture de la PR #110 : un écho rôdeur qui n'est plus voulu part s'il est au calme (pas encore arrivé : il ne viendra pas) ; vrai
        /// s'il est parti ainsi (pas vaincu).
        /// </summary>
        private bool Withdraw(Zone? zone, Slot s)
        {
            if (s.Dead || s.Gone) return s.Withdrawn;
            if (s.Current is null)
            {
                s.Gone = s.Withdrawn = true;
                Changed();
                return true;
            }
            // Sous-lot V2.28b (2c) : secteur fermé ou session remplacée : il n'y joue plus ; il part avec elle.
            if (zone is null || !ReferenceEquals(s.Session, zone)) return false;
            CombatantView v = zone.Engine.View(s.Current);
            if (!v.IsPresent || HeldByPlayer(zone.Engine, v) || !TryLeave(zone, s.Current)) return false;
            s.Gone = s.Withdrawn = true;
            Changed();
            return true;
        }

        /// <summary>Sous-lot V2.28b (2c) : créatures d'événement et échos rôdeurs du secteur <paramref name="sector"/>, dans l'ordre stable des événements et des clés.</summary>
        private IEnumerable<Slot> SlotsOf(string sector)
        {
            foreach (WorldEventDefinition e in _list)
                if (SectorOf(e.Id) == sector && _runs[e.Id] is Run r)
                    foreach (Slot s in r.Slots) yield return s;
            foreach (KeyValuePair<string, Haunt> h in _haunts)
                if (SectorOf(HauntEvent(h.Key)) == sector)
                    foreach (Slot? s in h.Value.Slots)
                        if (s != null) yield return s;
        }

        /// <summary>
        /// Sous-lot V2.28b (2c) : créatures qui arriveront dans la session qui naît en renouvelant <paramref name="renewing"/> (borne exacte
        /// du registre) : celles de ce secteur présentes et vivantes dans la session qui finit, que <see cref="Renew"/> y emporte.
        /// </summary>
        internal int JoinsAtBirth(string sector, Zone renewing)
        {
            int n = 0;
            foreach (Slot s in SlotsOf(sector))
                if (!s.Dead && !s.Gone && s.Current != null && ReferenceEquals(s.Session, renewing)
                    && renewing.Engine.View(s.Current) is { IsPresent: true, IsDead: false } v
                    // Revue Codex de la PR #160 (2e tour) : seules les morts qui inscrivent une clé (règle unique ; un écho rôdeur n'en inscrit pas).
                    && Zone.KeyedDeath(v.MaxHealth != null, Transient(s))) n++;
            return n;
        }

        /// <summary>Revue Codex de la PR #160 (2e tour) : la créature est transitoire (écho rôdeur : sa mort n'inscrit aucune clé, elle revient sans fin).</summary>
        private static bool Transient(Slot s) => s.Haunt;

        /// <summary>
        /// Sous-lot V2.28b (2c), même règle que les chefs (décision de Damien du 14 novembre 2026, « AAA », 2, par analogie) : la session de
        /// <paramref name="sector"/> est renouvelée (<paramref name="old"/> remplacée par <paramref name="fresh"/>, avant son premier tick) :
        /// chaque créature d'événement ou écho rôdeur présent et vivant y arrive tel quel (place libre la plus proche, PV et ressources
        /// emportés, gardés jusqu'à son arrivée effective) ; les autres (partis, en attente) arrivent ensuite comme d'habitude. En deux temps :
        /// les arrivées sont faites sur la session qui naît (seule touchée ; si quelque chose lève, l'hôte la jette et rien n'a changé), puis
        /// l'action rendue les adopte, sans rien qui puisse lever.
        /// </summary>
        internal Action Renew(string sector, Zone fresh, Zone old)
        {
            var adopt = new List<(Slot S, string? Id, CombatantPlacement? Place, CarriedState? State, bool Reset)>();
            // Relecture indépendante de la PR #160 (relever, propager, remplacer) : la session qui finit n'est plus relue par Step ; une
            // créature morte à son dernier tick est relevée ici (morte, blessée ou non par le personnage) avant tout remplacement : l'issue de
            // l'événement la compte au tick suivant, elle ne revient pas vivante.
            var fallen = new List<(Slot S, bool Hurt)>();
            CombatEngine to = fresh.Engine;
            int counter = _counter;   // identités prises ici ; adoptées ensuite
            long tickMs = _zone.Setup.Combat.TickMilliseconds;
            foreach (Slot s in SlotsOf(sector))
            {
                if (s.Dead || s.Gone) continue;
                if (s.Current is null)
                {
                    // En attente d'arriver : elle arrivera dans la session nouvelle (sa place réservée y compte), avec son état emporté s'il y en a.
                    adopt.Add((s, null, s.CarryPlace, s.CarryState, false));
                    continue;
                }
                if (!ReferenceEquals(s.Session, old)) continue;   // une session déjà remplacée : traitée par StepSlot
                CombatantView v = old.Engine.View(s.Current);
                if (v.IsDead)
                {
                    fallen.Add((s, v.HurtByCharacter));
                    continue;
                }
                if (!v.IsPresent || !(v.Position is GroundVector at) || !(v.Radius is Fixed radius))
                {
                    adopt.Add((s, null, null, null, true));   // partie ou pas encore là : elle revient à sa place après une place réservée
                    continue;
                }
                CarriedState carried = old.Engine.Carried(s.Current);
                var place = new CombatantPlacement(at, radius, v.Facing);
                CarriedState? state = carried.IsEmpty ? null : carried;
                string? id = null;
                if (SectorWorld.FreeSpotOf(fresh, at, radius, character: false) is GroundVector free)
                {
                    AssailantSetup t = s.Strength > 100 ? ZoneScaling.Strengthen(s.Like.Template, s.Strength) : s.Like.Template;
                    var taken = new HashSet<string>(to.CombatantIds, StringComparer.Ordinal);
                    string candidate;
                    do candidate = $"{s.Like.Creature}_ev{counter = checked(counter + 1)}"; while (taken.Contains(candidate));
                    if (CombatantReferences.Adapt(t.Copy(candidate, t.Target, t.Attacks, t.Health, new CombatantPlacement(free, radius, v.Facing, t.Placement!.Speed),
                        checked(to.CurrentTick * tickMs), t.Behavior?.WithoutWander(), state, null), taken.Contains) is AssailantSetup setup)
                    {
                        try
                        {
                            to.Join(setup);
                            id = candidate;
                        }
                        catch (Exception e) when (e is ArgumentException || e is InvalidOperationException)
                        {
                        }
                    }
                }
                adopt.Add((s, id, place, state, false));
            }
            return () =>
            {
                _counter = counter;
                // Relecture indépendante de la PR #160 : les identités de la session qui finit ne sont plus celles de créatures d'événement
                // (identités uniques : compteur commun à toutes les sessions).
                foreach (string gone in old.Engine.CombatantIds) _byCreature.Remove(gone);
                foreach ((Slot s, bool hurt) in fallen)
                {
                    s.Dead = true;
                    s.Hurt |= hurt;
                    s.Leashing = false;
                    s.CarryPlace = null;
                    s.CarryState = null;
                }
                foreach ((Slot s, string? id, CombatantPlacement? place, CarriedState? state, bool reset) in adopt)
                {
                    s.Leashing = false;
                    if (reset)
                    {
                        s.Current = null;
                        s.Session = null;
                        s.CarryPlace = null;
                        s.CarryState = null;
                        s.NeedsPlace = true;
                        s.RetryAt = -1;
                        continue;
                    }
                    s.CarryPlace = place;
                    s.CarryState = state;
                    if (id != null)
                    {
                        s.Current = id;
                        s.Session = fresh;
                        s.RetryAt = null;
                        _byCreature[id] = s.Like;
                        if (Transient(s)) fresh.Transient(id);
                    }
                    else if (s.Current != null)
                    {
                        // Pas de place libre à 8 m, ou refus du moteur : nouvel essai à chaque seconde, avec son état emporté (sa place compte
                        // parmi les places réservées de la session nouvelle).
                        s.Current = null;
                        s.Session = null;
                        s.RetryAt = -1;
                    }
                }
                Changed();
            };
        }

        /// <summary>
        /// V3.24.7 : événement jamais perdu (les failles de la lune, <see cref="WorldEventDefinition.RedNight"/>) : une occurrence manquée ou
        /// finie sans réussite est notée sans issue, au chargement comme en session continue. Les autres événements ne changent pas.
        /// </summary>
        private static bool NeverLost(WorldEventDefinition e) => e.RedNight;

        /// <summary>
        /// Règle en échec une occurrence finie (sans issue pour un événement jamais perdu, <see cref="NeverLost"/>). Revue Codex de la PR #240 : une attaque de caravane où le joueur n'a combattu aucun bandit
        /// (resté ailleurs, secteur fermé ou non) est réglée comme une absence (<see cref="WorldEventNoticeKind.Missed"/>) : les gardes tirent
        /// leur issue ; s'il les a combattus et perdu, la caravane est pillée (décision de Damien du 21 novembre 2026).
        /// </summary>
        private static void Settle(WorldSession world, Run run, List<WorldEventNotice> notices)
        {
            // Revue Codex de la PR #416 : une faille de la lune finie sans être refermée, en session continue, est réglée sans issue (ni
            // échec compté, ni avis d'échec, ni fait d'échec), comme au rattrapage du chargement : la Nuit Rouge ne punit pas l'absent.
            if (NeverLost(run.Occurrence.Event))
            {
                world.SettleEvent(run.Occurrence.Event, run.Occurrence, EventOutcome.None, null, notices);
                return;
            }
            bool absent = run.Occurrence.Event.Kind == WorldEventKind.Caravan && !run.Slots.Any(s => s.Fought || s.Hurt);
            world.SettleEvent(run.Occurrence.Event, run.Occurrence, EventOutcome.Lost, absent ? WorldEventNoticeKind.Missed : WorldEventNoticeKind.Lost, notices);
        }

        /// <summary>
        /// Referme la faille de l'événement <paramref name="eventId"/> : le personnage est à <see cref="CloseRange"/> de son centre, et aucun
        /// écho de la faille n'est debout ni n'attend d'arriver. Les vagues suivantes n'ont pas lieu ; l'occurrence est réussie. Refus atomique.
        /// </summary>
        public RiftRefusal CloseRift(WorldSession world, Zone zone, string eventId, string character, List<WorldEventNotice> notices)
        {
            if (!_runs.TryGetValue(eventId, out Run? run) || !(run is { Started: true, Closed: false, Ending: false } r) || r.Occurrence.Event.Kind != WorldEventKind.Rift
                || !(r.Occurrence.Group.Position is GroundVector rift)) return RiftRefusal.NoRift;
            CombatantView me = zone.Engine.View(character);
            if (!me.IsPresent || me.IsDead || !(me.Position is GroundVector p) || !(me.Radius is Fixed radius)
                || ZonePopulations.Beyond(p, radius, rift, Fixed.Zero, CloseRange)) return RiftRefusal.TooFar;
            // Relecture de la PR #107 : toutes les vagues sorties, et chaque écho vaincu (un écho enfui ne l'est pas).
            if (r.Slots.Any(s => !s.Dead)) return RiftRefusal.EchoesRemain;
            if (r.WavesSpawned < r.Occurrence.Event.Waves) return RiftRefusal.WavesRemain;
            r.Closed = true;
            world.SettleEvent(r.Occurrence.Event, r.Occurrence, EventOutcome.Won, null, notices);
            _runs[eventId] = null;
            Changed();
            return RiftRefusal.None;
        }
    }
}
