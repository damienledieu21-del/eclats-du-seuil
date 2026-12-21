using System;
using EdS.Data.Moon;
using EdS.Data.Zones;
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
        public void UseMoon(MoonBook? book) => _moon = book;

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

        /// <summary>Dernière nuit du monde jugée (jour, minute, instant fourni, tick de l'instant) et son verdict : il ne change qu'une fois par minute du monde.</summary>
        private (long Day, int Minute, long Utc, long Tick, bool Red)? _moonSeen;

        /// <summary>
        /// La nuit du monde de <paramref name="time"/> est de lune fendue (catalogue en jeu, date fournie) ; hors de la nuit du monde : faux.
        /// </summary>
        internal bool RedNightAt(WorldTime time)
        {
            if (_moon is null || !(CivilUtcSeconds is long utc)) return false;
            if (_moonSeen is { } seen && seen.Day == time.Day && seen.Minute == time.Minute && seen.Utc == utc && seen.Tick == _civilTick) return seen.Red;
            bool red = MoonRules.RedNightAt(Zone.Clock, utc, _civilTick, time);
            _moonSeen = (time.Day, time.Minute, utc, _civilTick, red);
            return red;
        }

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
            return RedNightNow ? _moon.ClosedOnRedNight(merchant) : merchant == _moon.Peddler;
        }

        /// <summary>Les nuits de lune fendue, tous les Échos de la brume sortent (sans brume ni tirage du jour), à la nuit du monde <paramref name="time"/>.</summary>
        private bool MoonEchoesOut(WorldTime time) => _moon?.MistEchoes == true && RedNightAt(time);
    }
}
