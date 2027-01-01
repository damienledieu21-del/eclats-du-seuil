using System;
using System.Linq;
using EdS.Data.Exploration;
using EdS.Data.Rares;
using EdS.Data.Rumors;
using EdS.Data.Saves;
using EdS.Data.Zones;

namespace EdS.World
{
    /// <summary>V3.30.1 : quand une piste vraie s'ouvre.</summary>
    public enum RumorWhen
    {
        /// <summary>La piste ne vaut pas aujourd'hui (ou plus, ou pas encore) : on n'en parle pas.</summary>
        Closed = 0,

        /// <summary>À toute heure.</summary>
        Always = 1,

        Dawn = 2,
        Day = 3,
        Dusk = 4,
        Night = 5,

        /// <summary>Un événement : aujourd'hui, demain, ou en ce moment même.</summary>
        Today = 6,
        Tomorrow = 7,
        Now = 8,
    }

    /// <summary>
    /// V3.30.1 (décision de Damien du 1er janvier 2027 : « certaines rumeurs mènent à quelque chose de vrai que le joueur n'a pas encore
    /// trouvé ») : ce que la partie sait d'une piste (lecture seule), et la mémoire des rumeurs du personnage (sauvegarde v50), que le moteur
    /// garde sans la lire : elle n'est qu'à l'affichage.
    /// </summary>
    public sealed partial class WorldSession
    {
        /// <summary>V3.30.1 (sauvegarde v50) : ce que les rumeurs retiennent du personnage.</summary>
        public SavedRumors RumorsState => _character.Rumors;

        /// <summary>V3.30.1 : garde la mémoire des rumeurs <paramref name="rumors"/> ; rien d'autre ne change dans la partie.</summary>
        public void KeepRumors(SavedRumors rumors) => _character = _character.WithRumors(rumors);

        /// <summary>Pas (minutes du monde) du regard vers la fin de l'occasion en cours ; deux pas de suite au moins : le temps d'y aller.</summary>
        private const int LeadStep = 10;

        /// <summary>
        /// La piste <paramref name="lead"/> est vraie pour ce personnage, et quand : ce qu'elle montre n'est pas encore trouvé (ni vaincu), son
        /// niveau, ses faits et ses passages l'ouvrent, et ce qui demande un moment, un temps, une saison ou un tirage l'aura d'ici la fin de la nuit (occasion
        /// du jour, de 5 h à 5 h). Seulement dans la zone de l'histoire, ou un de ses intérieurs.
        /// </summary>
        public RumorWhen LeadOpens(RumorLead lead)
        {
            if (lead is null) throw new ArgumentNullException(nameof(lead));
            if (_storyZone is null || Level < lead.Level) return RumorWhen.Closed;
            foreach (string f in lead.Facts) if (!KnowsRareFact(f)) return RumorWhen.Closed;
            foreach (string p in lead.Passages) if (!Registered(_storyZone + "/passage/" + p)) return RumorWhen.Closed;   // ZoneDefinition.PassageKey, d'un intérieur aussi
            WorldTime now = Zone.Time;
            switch (lead.Kind)
            {
                case "event" when Definition?.EventOf(lead.Target)?.Kind == WorldEventKind.Fire:
                    return FireSaid(lead.Target);
                case "event":
                    foreach (WorldEventView v in WorldEvents)
                        if (v.Event.Id == lead.Target && v.Phase != WorldEventPhase.Ending) return v.Phase == WorldEventPhase.Announced ? RumorWhen.Today : RumorWhen.Now;
                    return RumorWhen.Closed;
                case "contest":
                    if (!(FishingContestNow is FishingContestView c) || c.Contest.Id != lead.Target || c.Claimed) return RumorWhen.Closed;
                    if (c.Today && !c.Over) return c.Open ? RumorWhen.Now : RumorWhen.Today;
                    return c.NextDay == now.Day + 1 ? RumorWhen.Tomorrow : RumorWhen.Closed;
                case "rare":
                {
                    if (!(_rares?.ById(lead.Target) is NamedRare rare) || rare.Zone != _storyZone || RareSlain(rare) || !RareUnlocked(rare)) return RumorWhen.Closed;
                    if (!RareRules.InSeason(rare.When, SeasonIndex)) return RumorWhen.Closed;
                    bool timed = rare.When.Phases.Count > 0 || rare.When.Weather.Count > 0;
                    // Qui vient aussi à l'aube (la Dame grise, décision de Damien du 1er janvier 2027) : on regarde jusqu'au bout de la prochaine ; à
                    // 5 h commence une autre occasion, qui a son propre tirage.
                    int dawn = timed && (rare.When.Phases.Count == 0 || rare.When.Phases.Contains(Discoveries.PhaseId(DayPhase.Dawn))) ? DawnMinutes : 0;
                    long asked = -1;
                    bool comes = false;
                    return Ahead(now, timed, t =>
                    {
                        long occasion = RareRules.Occasion(t);
                        if (occasion != asked)
                        {
                            asked = occasion;
                            comes = RareRules.Rolls(rare.Zone, occasion, rare) && !Registered(RareRules.Key(rare.Zone, occasion, rare.Creature));
                        }
                        return comes && RareRules.Moment(rare.When, t.Phase, WorldWeather.At(rare.Zone, t).Kind, SeasonIndex, sheltered: false);
                    }, dawn);
                }
                default:
                {
                    if (!(_exploration?.Of(lead.Key) is Discovery d) || d.Zone != _storyZone || Discovered(d.Key)) return RumorWhen.Closed;
                    DiscoveryConditions when = d.Conditions;
                    bool timed = when.Phases.Count > 0 || when.Weather.Count > 0;
                    return Ahead(now, timed, t => Discoveries.Hold(when, t.Phase, WorldWeather.At(d.Zone, t).Kind, SeasonIndex, false, _character.Exploration));
                }
            }
        }

        /// <summary>
        /// L'incendie <paramref name="id"/>, que la partie suit à part (<c>WorldSession.Fire</c>, absent de <see cref="WorldEvents"/>) : en cours, ou
        /// annoncé par la fumée, aux mêmes conditions que son départ (saison, niveau, faits, pas encore réglé).
        /// </summary>
        private RumorWhen FireSaid(string id)
        {
            if (_fire is FieldFire run) return run.Event.Id == id && run.Outcome is null ? RumorWhen.Now : RumorWhen.Closed;
            if (!(Definition is ZoneDefinition zone) || !InStoryZone || !(zone.EventOf(id) is WorldEventDefinition e)) return RumorWhen.Closed;
            long now = WorldEventSchedule.Absolute(Zone.Time), settled = HasEventEntry(e) ? EventEntry(e).Last : -1;
            foreach (EventOccurrence o in WorldEventSchedule.AllAround(zone.Id, _storyZone ?? zone.Id, e, now))
                if (now < o.StartAt && o.Day > settled && FireFor(e, o)) return RumorWhen.Today;
            return RumorWhen.Closed;
        }

        /// <summary>Durée de l'aube (minutes du monde, de 5 h à 7 h).</summary>
        private const int DawnMinutes = 2 * 60;

        /// <summary>
        /// Le premier moment, d'ici la fin de l'occasion (et <paramref name="beyond"/> minutes de plus), où <paramref name="holds"/> tient deux pas de
        /// suite.
        /// </summary>
        private static RumorWhen Ahead(WorldTime now, bool timed, Func<WorldTime, bool> holds, int beyond = 0)
        {
            if (!timed) return holds(now) ? RumorWhen.Always : RumorWhen.Closed;
            long from = checked(now.Day * WorldClock.MinutesPerDay + now.Minute);
            long end = checked((RareRules.Occasion(now) + 1) * WorldClock.MinutesPerDay + RareRules.OccasionStartMinute + beyond);
            bool before = false;
            for (long m = from; m < end; m += LeadStep)
            {
                var t = new WorldTime(m / WorldClock.MinutesPerDay, (int)(m % WorldClock.MinutesPerDay));
                bool here = holds(t);
                if (here && before)
                    return t.Phase == DayPhase.Dawn ? RumorWhen.Dawn : t.Phase == DayPhase.Day ? RumorWhen.Day : t.Phase == DayPhase.Dusk ? RumorWhen.Dusk : RumorWhen.Night;
                before = here;
            }
            return RumorWhen.Closed;
        }
    }
}
