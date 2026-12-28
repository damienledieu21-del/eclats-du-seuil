using System;
using EdS.Data.Moon;
using EdS.Data.Story;
using EdS.Data.Zones;
using EdS.Domain.Space;
using EdS.Domain.Time;

namespace EdS.World
{
    /// <summary>
    /// V3.24.7 (« Nuits de lune fendue », décision 1 de Damien du 19 décembre 2026 : la nuit de lune fendue est la Nuit Rouge du sujet 32, une
    /// fois par mois réel, annoncée la veille et au calendrier) : la lune de la session, recalculée de la date fournie par l'hôte (jamais
    /// d'horloge lue ; sans date : une lune ordinaire, rien ne déborde) et du temps du monde. Une nuit de lune fendue : les créatures de la
    /// Nuit Rouge arrivent, tous les Échos de la brume sortent, les failles de la lune s'ouvrent, les marchands ferment (sauf ceux qui restent
    /// ouverts) et le colporteur de l'Envers ouvre ; les villageois parlent à travers la porte (condition d'histoire <c>moon</c>). Les points
    /// sûrs restent sûrs ; rien ne bloque une quête ; rien n'est sauvegardé (le registre des événements, déjà là, note les failles).
    /// </summary>
    public sealed partial class WorldSession
    {
        private MoonBook? _moon;

        /// <summary>Le catalogue de la lune en jeu (null : aucun ; la lune reste ordinaire).</summary>
        public MoonBook? Moon => _moon;

        /// <summary>Met en jeu le catalogue de la lune (null : aucun). Les créatures et les failles sont déjà dans la zone (<see cref="MoonBook.ApplyTo"/>).</summary>
        public void UseMoon(MoonBook? book)
        {
            if (ReferenceEquals(book, _moon)) return;
            _moon = book;
            _moonNight = null;
            _moonSeen = null;
        }

        /// <summary>
        /// Relecture indépendante de la PR #416 : la session joue dans le monde du catalogue (sa zone, ou un intérieur dont l'histoire est
        /// celle de cette zone) : la Nuit Rouge y ferme les boutiques et y fait sortir les Échos ; ailleurs, rien ne change.
        /// </summary>
        internal bool MoonHere => _moon != null && (_storyZone ?? Definition?.Id) == _moon.ZoneId;

        /// <summary>La lune peut être jugée : catalogue en jeu et date fournie par l'hôte.</summary>
        internal bool MoonKnown => _moon != null && CivilUtcSeconds != null;

        /// <summary>Instant UTC projeté maintenant (le dernier fourni, avancé des ticks du monde joués depuis), ou null sans date fournie.</summary>
        public long? CivilUtcNow => CivilUtcSeconds is long utc ? MoonRules.UtcAtTick(utc, _civilTick, Zone.Clock.TickMilliseconds, Zone.WorldTick) : (long?)null;

        /// <summary>La lune maintenant ; ordinaire sans catalogue ou sans date fournie.</summary>
        public MoonSky MoonSky => _moon != null && CivilUtcNow is long now ? MoonRules.SkyAt(now, RedNightAt(Zone.Time)) : MoonSky.Ordinary;

        /// <summary>La nuit du monde en cours est de lune fendue.</summary>
        public bool RedNightNow => MoonSky == MoonSky.Red;

        /// <summary>Phase de la lune fendue maintenant (affichage, calendrier), ou null sans date fournie.</summary>
        public MoonPhase? MoonPhaseNow => CivilUtcNow is long now ? LunarCalendar.PhaseAt(now) : (MoonPhase?)null;

        /// <summary>La Nuit Rouge en cours, sinon la prochaine (calendrier) ; null sans catalogue ou sans date fournie.</summary>
        public RedNight? NextRedNight => _moon != null && CivilUtcNow is long now ? LunarCalendar.NextRedNight(now) : null;

        /// <summary>
        /// Relecture indépendante de la PR #416 : verdict de la nuit du monde en cours, gardé jusqu'à son aube (null : pas encore jugée).
        /// L'hôte resynchronise la date toutes les 30 s (<c>SeasonView</c>) ; si le monde ne tourne pas pendant ce temps (pause, arrière-plan),
        /// la nuit projetée glisse : sans ce verdict gardé, une nuit de lune fendue pourrait cesser en pleine nuit (ciel, boutiques, colporteur,
        /// créatures) ou commencer au milieu. Déterministe (la même suite de dates aux mêmes ticks donne les mêmes verdicts) ; hors sauvegarde
        /// (sauvegarde inchangée) : il suit le personnage d'une session à l'autre (<see cref="CarryMoonNight"/>) et seul un rechargement l'efface, la
        /// partie reprise jugeant alors sa nuit avec la date fournie à la reprise, comme à l'ouverture.
        /// </summary>
        private MoonNight? _moonNight;

        /// <summary>Dernière nuit jugée hors de la nuit en cours (début de la nuit, instant fourni, tick de l'instant), sa Nuit Rouge et sa veille.</summary>
        private (long From, long Utc, long Tick, RedNight? Red, RedNight? Eve)? _moonSeen;

        /// <summary>Verdict gardé de la nuit du monde en cours (ou de la dernière jugée), pour la session suivante ; null : aucun.</summary>
        public MoonNight? MoonNightKept => _moonNight;

        /// <summary>
        /// Le verdict de la nuit gardé par la session précédente (porte, voyage) passe à celle-ci : la nuit en cours reste ce qu'elle était
        /// jusqu'à l'aube. Sans catalogue ou sans verdict : rien.
        /// </summary>
        public void CarryMoonNight(MoonNight? kept)
        {
            if (_moon is null || !(kept is MoonNight night)) return;
            _moonNight = night;
        }

        /// <summary>
        /// La Nuit Rouge que touche la nuit du monde de <paramref name="time"/> (catalogue en jeu, date fournie) ; null hors de la nuit du monde
        /// ou une nuit ordinaire. La nuit en cours est jugée une fois et son verdict gardé jusqu'à l'aube (<see cref="_moonNight"/>).
        /// </summary>
        internal RedNight? RedNightOf(WorldTime time) => NightVerdict(time)?.Red;

        /// <summary>
        /// Décision de Damien du 21 décembre 2026 : la Nuit Rouge dont la nuit du monde de <paramref name="time"/> touche la veille (et pas la
        /// Nuit Rouge elle-même), ou null ; même verdict gardé que <see cref="RedNightOf"/>.
        /// </summary>
        internal RedNight? EveNightOf(WorldTime time) => NightVerdict(time)?.Eve;

        /// <summary>
        /// Le verdict de la nuit du monde de <paramref name="time"/> (Nuit Rouge et veille, jugées ensemble) ; null hors de la nuit, sans
        /// catalogue ou sans date. La nuit en cours est jugée une fois et son verdict gardé jusqu'à l'aube (<see cref="_moonNight"/>).
        /// </summary>
        private MoonNight? NightVerdict(WorldTime time)
        {
            if (_moon is null || !(CivilUtcSeconds is long utc)) return null;
            if (!(MoonRules.NightOf(time) is (long from, long to))) return null;
            if (_moonNight is MoonNight kept && kept.From == from) return kept;
            RedNight? red, eve;
            if (_moonSeen is { } seen && seen.From == from && seen.Utc == utc && seen.Tick == _civilTick) (red, eve) = (seen.Red, seen.Eve);
            else
            {
                red = MoonRules.RedNightTouched(Zone.Clock, utc, _civilTick, time);
                eve = red is null ? MoonRules.EveTouched(Zone.Clock, utc, _civilTick, time) : null;
                _moonSeen = (from, utc, _civilTick, red, eve);
            }
            var verdict = new MoonNight(from, to, red, eve);
            // La nuit en cours : jugée une fois, gardée jusqu'à l'aube.
            if (MoonRules.NightOf(Zone.Time) is (long now, _) && now == from) _moonNight = verdict;
            return verdict;
        }

        /// <summary>
        /// Décision de Damien du 21 décembre 2026 : la nuit du monde en cours est la veille d'une Nuit Rouge (elle en touche les 24 h réelles
        /// d'avant, sans toucher la Nuit Rouge) ; verdict gardé jusqu'à l'aube ; faux sans catalogue, sans date ou hors de la nuit.
        /// </summary>
        public bool EveNightNow => CivilUtcNow != null && EveNightOf(Zone.Time) != null;

        /// <summary>La nuit du monde de <paramref name="time"/> est de lune fendue (catalogue en jeu, date fournie) ; hors de la nuit du monde : faux.</summary>
        internal bool RedNightAt(WorldTime time) => RedNightOf(time) != null;

        /// <summary>La Nuit Rouge de la nuit du monde en cours si elle est de lune fendue (les signes : une fois par Nuit Rouge), sinon null.</summary>
        public RedNight? RedNightTonight => CivilUtcNow is null ? null : RedNightOf(Zone.Time);

        /// <summary>La nuit du monde de la minute absolue <paramref name="minute"/> est de lune fendue.</summary>
        private bool RedNightAtMinute(long minute) =>
            minute >= 0 && RedNightAt(new WorldTime(minute / WorldClock.MinutesPerDay, (int)(minute % WorldClock.MinutesPerDay)));

        /// <summary>
        /// V3.24.7 : l'occurrence <paramref name="o"/> de l'événement <paramref name="e"/> a lieu pour le personnage : ses faits (V3.24.2) et,
        /// pour une faille de la lune, une nuit de lune fendue à son départ.
        /// </summary>
        public bool EventAllowed(WorldEventDefinition e, EventOccurrence o)
        {
            if (o is null) throw new ArgumentNullException(nameof(o));
            return EventAllowed(e) && (!e.RedNight || RedNightAtMinute(o.StartAt));
        }

        /// <summary>
        /// La nuit de lune fendue, tous les marchands ferment sauf ceux qui restent ouverts (l'auberge) et le colporteur de l'Envers ; hors
        /// d'elle, le colporteur n'est pas là. Sans catalogue : rien ne change.
        /// </summary>
        public bool MoonClosed(string merchant)
        {
            if (merchant is null) throw new ArgumentNullException(nameof(merchant));
            if (_moon is null) return false;
            // Relecture indépendante de la PR #416 : seulement dans le monde du catalogue (sa zone et ses intérieurs) ; ailleurs, la Nuit
            // Rouge ne ferme rien, et le colporteur de l'Envers n'y est jamais.
            if (!MoonHere) return merchant == _moon.Peddler;
            return RedNightNow ? _moon.ClosedOnRedNight(merchant) : merchant == _moon.Peddler;
        }

        /// <summary>
        /// Correctifs du 21 décembre 2026 : il fait une nuit de lune fendue là où joue la session (le monde du catalogue) : elle passe avant
        /// la fête et avant la journée des habitants (la place se vide, les invités et le forain rentrent).
        /// </summary>
        public bool RedNightHere => MoonHere && RedNightNow;

        /// <summary>Activité d'un PNJ rentré la Nuit Rouge (texte « text.activity.maison », celle des soirs ordinaires chez soi).</summary>
        public const string RedNightActivity = "maison";

        /// <summary>
        /// La porte où le PNJ <paramref name="npc"/> est rentré maintenant (<see cref="MoonBook.Homes"/>), ou null : pas une nuit de lune fendue,
        /// pas de porte au catalogue (la garde, l'aubergiste, le colporteur), ou il est déjà à l'abri dans une autre zone (un intérieur).
        /// </summary>
        private GroundVector? RedNightHome(Npc npc) =>
            RedNightHere && (npc.ZoneAt(Zone.Time.Minute, Knowing) ?? _moon!.ZoneId) == _moon!.ZoneId ? _moon.HomeOf(npc.Id) : null;

        /// <summary>
        /// Le PNJ <paramref name="npc"/> est rentré chez lui pour la Nuit Rouge, derrière sa porte : l'affichage le cache une fois arrivé, on lui
        /// parle toujours, à travers la porte, à <see cref="NpcPosition"/>. Faux pendant une attaque (au refuge), avec la troupe, ou tant que le
        /// dialogue ouvert avant 22 h le retient.
        /// </summary>
        public bool NpcBehindDoor(Npc npc)
        {
            if (npc is null) throw new ArgumentNullException(nameof(npc));
            return RedNightHome(npc) is GroundVector home && TroopPlaceOf(npc) is null && NpcHere(npc) && NpcPosition(npc).Equals(home);
        }

        /// <summary>Phrase du dialogue ouvert derrière une porte : le dialogue (<see cref="Narrative.Opened"/>), son nœud d'ouverture, la phrase.</summary>
        private (long Dialogue, string Node, DoorWords Words)? _doorWords;

        /// <summary>
        /// Décision de Damien du 22 décembre 2026 : ce que dit d'abord, derrière sa porte, le PNJ du dialogue ouvert pendant la Nuit Rouge, tant que
        /// ce dialogue est à son nœud d'ouverture ; null sinon. Jugé à l'ouverture (<see cref="Talk"/>) : l'aube ne change pas un texte déjà à
        /// l'écran. Affichage seulement : le nœud, ses réponses et leurs effets ne changent pas. Rien n'est sauvegardé.
        /// </summary>
        public DoorWords? DoorWords =>
            _doorWords is { } w && Narrative is { } story && story.Opened == w.Dialogue && story.Open is DialogueView open && open.Node == w.Node ? w.Words : null;

        /// <summary>
        /// Les nuits de lune fendue, tous les Échos de la brume sortent (sans brume ni tirage du jour), à la nuit du monde <paramref name="time"/>,
        /// dans le monde du catalogue seulement.
        /// </summary>
        private bool MoonEchoesOut(WorldTime time) => _moon?.MistEchoes == true && MoonHere && RedNightAt(time);
    }
}
