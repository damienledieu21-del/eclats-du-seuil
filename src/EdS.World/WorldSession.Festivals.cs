using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Domain.Time;

namespace EdS.World
{
    /// <summary>
    /// Sous-lot V2.10 (fêtes du bourg) : le calendrier (saison, jour de la semaine) et la fête en cours, recalculés du temps du monde (aucune
    /// horloge réelle, rien de sauvegardé sauf le dernier concours de chaque fête) ; les invités d'une fête se tiennent à leur place de fête,
    /// les PNJ de passage ne sont là que pendant leurs fêtes. Une fête ne bloque jamais rien : les quêtes, livraisons et boutiques de ses
    /// invités restent joignables à leur place de fête.
    /// </summary>
    public sealed partial class WorldSession
    {
        /// <summary>
        /// Saison du monde (« spring », « summer », « autumn », « winter ») : la saison réelle si l'hôte a fourni une date (saisons, 15 novembre
        /// 2026), sinon celle du jour du monde.
        /// </summary>
        public string Season => WorldCalendar.Seasons[SeasonIndex];

        /// <summary>Jour de la semaine du monde (0 à 6).</summary>
        public int Weekday => WorldCalendar.WeekdayOf(Zone.Time.Day);

        /// <summary>La fête qui bat son plein maintenant, ou null (sans histoire : jamais).</summary>
        /// <remarks>V3.25.2 : le jour d'une fête d'occasion, elle seule compte, à ses heures : les autres reprennent le lendemain.</remarks>
        public Festival? Festival => OccasionToday is Festival o ? (Zone.Time.Minute >= o.From && Zone.Time.Minute < o.To ? o : null)
            : Narrative?.Book.FestivalAt(Zone.Time.Day, Zone.Time.Minute, CivilDateOfDay(Zone.Time.Day));

        /// <summary>La fête du jour (à n'importe quelle heure), ou null : l'annonce du matin, l'affichage.</summary>
        public Festival? FestivalToday => FestivalOnDay(Zone.Time.Day);

        /// <summary>
        /// Fêtes aux vraies dates : la fête du calendrier au jour réel d'aujourd'hui (fête du calendrier seulement comprise), pour
        /// l'affichage ; null sans date fournie ou hors de toute fenêtre.
        /// </summary>
        public Festival? CalendarFestival => Narrative is Narrative n && CivilDateOfDay(Zone.Time.Day) is CivilDate d ? n.Book.CalendarFestivalOn(d) : null;

        /// <summary>Fêtes aux vraies dates : la fête du jour du monde <paramref name="day"/> (date réelle de ce jour si l'hôte l'a fournie), ou null.</summary>
        /// <remarks>V3.25.2 : une fête d'occasion d'abord.</remarks>
        public Festival? FestivalOnDay(long day) => OccasionOn(day) ?? Narrative?.Book.FestivalOn(day, CivilDateOfDay(day));

        /// <summary>Fêtes aux vraies dates : tour de la rotation des concours de la fête <paramref name="festival"/> aujourd'hui.</summary>
        public int FestivalRound(string festival) =>
            (Narrative ?? throw new InvalidOperationException("Partie sans histoire.")).Book.Festival(festival).RoundOn(Zone.Time.Day, CivilDateOfDay(Zone.Time.Day));

        int INarrativeWorld.FestivalRound(string festival) => FestivalRound(festival);

        string? INarrativeWorld.Festival => Festival?.Id;

        /// <summary>
        /// Prochaine fête à partir d'aujourd'hui (aujourd'hui compris si elle n'est pas finie), et son jour du monde ; null sans fête. Cherchée
        /// sur une année au plus : une année du jeu, ou une année réelle (en jours du monde) quand la date est fournie.
        /// </summary>
        public (Festival Festival, long Day)? NextFestival()
        {
            if (!(Narrative is Narrative n) || n.Book.Festivals.Count == 0) return null;
            // Relecture indépendante de la PR #174 : la semaine qui vient jour par jour (fêtes de la semaine, fête en cours), puis la prochaine
            // occurrence de chaque fête datée calculée directement (plus de recherche sur toute une année de jours du monde).
            (Festival Festival, long Day)? best = null;
            // V3.25.2 : le prochain jour d'une fête d'occasion est déjà calculé (au-delà de la semaine cherchée jour par jour).
            foreach (Festival o in n.Book.Occasions)
                if (OccasionDay(o.Id) is long at && (at > Zone.Time.Day || (at == Zone.Time.Day && Zone.Time.Minute < o.To)) && (best is null || at < best.Value.Day)) best = (o, at);
            long near = CivilUtcSeconds is null ? WorldCalendar.DaysPerYear : WorldCalendar.DaysPerWeek;
            for (long day = Zone.Time.Day; day <= Zone.Time.Day + near; day++)
                if (best != null && best.Value.Day <= day) break;
                else if (FestivalOnDay(day) is Festival f && (day > Zone.Time.Day || Zone.Time.Minute < f.To)) { best = (f, day); break; }
            if (CivilUtcSeconds is null || !(CivilDateOfDay(Zone.Time.Day) is CivilDate today)) return best;
            foreach (Festival f in n.Book.Festivals)
            {
                if (f.CalendarOnly || f.Weekday != null || f.Occasion != null) continue;
                if (!f.HasDate)
                {
                    // Revue Codex de la PR #174 (3e tour) : une fête annuelle sans date garde le calendrier du jeu, même quand l'heure civile est
                    // fournie : son prochain jour du monde, calculé directement dans l'année du jeu.
                    if (!(f.Season is int season) || !(f.Day is int d)) continue;
                    long today0 = Zone.Time.Day;
                    long next = checked(today0 - today0 % WorldCalendar.DaysPerYear + season * WorldCalendar.DaysPerSeason + d);
                    if (next < today0 || (next == today0 && Zone.Time.Minute >= f.To)) next = checked(next + WorldCalendar.DaysPerYear);
                    if ((best is null || next < best.Value.Day) && FestivalOnDay(next) == f) best = (f, next);
                    continue;
                }
                CivilDate start = f.StartIn(today.Year);
                if (start <= today) start = f.StartIn(today.Year + 1);
                if (!(FirstDayOn(start) is long day) || (best != null && best.Value.Day <= day)) continue;
                if (FestivalOnDay(day) == f) best = (f, day);
            }
            return best;
        }

        /// <summary>Premier jour du monde (à partir d'aujourd'hui) dont le jour réel est <paramref name="date"/> ou après, ou null.</summary>
        private long? FirstDayOn(CivilDate date)
        {
            if (!(CivilDateOfDay(Zone.Time.Day) is CivilDate today)) return null;
            // Revue Codex de la PR #174 (5e tour) : le décalage se calcule sur les durées exactes (pas sur un nombre entier de jours du monde
            // par jour réel, tronqué : 4 au lieu de 4,8 pour des journées de 5 h) ; la recherche ne rattrape plus qu'un arrondi.
            long length = Zone.Clock.DayLengthMs;
            long perReal = Math.Max(1, (86_400_000 + length - 1) / length);   // jours du monde par jour réel, arrondi au-dessus (8 pour 3 h)
            long realDays = date.DayNumber - today.DayNumber - 1;
            long day = Math.Max(Zone.Time.Day, checked(Zone.Time.Day + realDays * 86_400_000 / length));
            for (int guard = 0; guard < 4 * perReal + 4; guard++, day++)
                if (CivilDateOfDay(day) is CivilDate d && d >= date) return day;
            return null;
        }

        /// <summary>
        /// Sous-lot V2.10 : le PNJ <paramref name="npc"/> est de passage et sa fête n'a pas lieu maintenant : il n'est pas dans le monde (on ne
        /// lui parle pas, sa boutique est fermée, l'affichage le cache).
        /// </summary>
        public bool NpcAway(Npc npc)
        {
            if (npc is null) throw new ArgumentNullException(nameof(npc));
            // Sous-lot V2.14 : les marchands de passage du grand jour de marché sont sur la place de l'installation au démontage.
            if (AwaitsRebuild(npc.Id)) return true;   // V2.43.2b : PNJ d'un lieu pas encore reconstruit
            // V3.23 (histoire en schéma 18) : un PNJ présent sous conditions (Mâchefer dans la geôle jusqu'au verdict) ; sans histoire, absent.
            if (npc.Present.Count > 0 && !(Narrative is Narrative story && story.Allows(npc.Present))) return true;
            // V3.23.10 : un PNJ qui suit la troupe (Gaspard compagnon actif) n'est plus à son poste ; il n'est là que si son corps est entré ici.
            if (NpcWithTroop(npc) && TroopPlaceOf(npc) is null) return true;
            return npc.Festivals.Count > 0 && !(Festival is Festival f && npc.Festivals.Contains(f.Id)) && !AtMarket(npc.Festivals, false);
        }

        bool INarrativeWorld.NpcAway(Npc npc) => NpcAway(npc);

        /// <summary>Sous-lot V2.10 : place de fête du PNJ <paramref name="npc"/> si une fête bat son plein et qu'il y est invité, ou null.</summary>
        /// <remarks>Correctifs du 21 décembre 2026 : la Nuit Rouge passe avant la fête : plus d'invité sur la place jusqu'à l'aube.</remarks>
        private FestivalGuest? GuestNow(Npc npc) => Festival?.Guest(npc.Id, Knowing) is FestivalGuest guest && !RedNightHere ? guest : null;

        /// <summary>Sous-lot V2.10 : le personnage a déjà concouru à la fête <paramref name="festival"/> aujourd'hui.</summary>
        public bool Contested(string festival) => Narrative is Narrative n && !ContestOpen(festival, n.ContestDay(festival));

        /// <summary>
        /// Relecture indépendante de la PR #174 (option prudente, question posée à Damien) : un concours par jour du monde pour une fête du
        /// calendrier du jeu, comme avant ; pour une fête datée dont la date réelle est connue, <b>un seul concours par occurrence</b> de la
        /// fête (ses 7 à 14 jours réels) et par personnage.
        /// </summary>
        public bool ContestOpen(string festival, long lastDay) => ContestOpen(festival, festival, lastDay);

        /// <summary>Schéma 16 (décision de Damien du 16 novembre 2026) : le concours de clé <paramref name="key"/> (fête ou « fête.piste ») de la fête <paramref name="festival"/>.</summary>
        public bool ContestOpen(string festival, string key, long lastDay)
        {
            if (lastDay < 0) return true;
            if (Narrative is Narrative n && n.Book.Festivals.FirstOrDefault(f => f.Id == festival) is Festival f && f.HasDate
                && CivilDateOfDay(Zone.Time.Day) is CivilDate today && f.OccurrenceOf(today) is CivilDate start)
            {
                // Revue Codex de la PR #174 : l'occurrence réelle du dernier concours, gardée au registre, fait foi ; sans elle (registre plein),
                // le jour du monde du dernier concours, projeté depuis l'instant fourni.
                if (ContestKey(key) is string registry && _character.Events.FirstOrDefault(x => x.Id == registry) is SavedEvent held)
                    return held.Last != start.DayNumber;
                return !(CivilDateOfDay(lastDay) is CivilDate then) || f.OccurrenceOf(then) != start;
            }
            return lastDay != Zone.Time.Day;
        }

        bool INarrativeWorld.ContestOpen(string festival, string key, long lastDay) => ContestOpen(festival, key, lastDay);

        /// <summary>Concours de pâtisserie : le personnage signe ce qu'il fabrique de son identifiant (comme à la forge).</summary>
        string? INarrativeWorld.CharacterId => _character.Id;

        /// <summary>V2.56.1 : identifiant du personnage, celui dont il signe ses pièces (pâtisserie tenue en main) ; lecture seule.</summary>
        public string SignerId => _character.Id;

        /// <summary>Clé de la ligne du registre des événements qui garde l'occurrence réelle du dernier concours d'une fête (« zone.…/festival.… »).</summary>
        private string? ContestKey(string festival) => Definition is null ? null : $"{Definition.Id}/{festival}";

        /// <summary>
        /// Revue Codex de la PR #174 : garde l'occurrence réelle (jour de son début) du concours que le personnage vient de faire, pour une fête
        /// datée dont la date réelle est connue ; registre plein : rien n'est gardé (le jour du monde du concours sert alors). Ne lève pas.
        /// </summary>
        public void ContestHeld(string festival) => ContestHeld(festival, festival);

        void INarrativeWorld.ContestHeld(string festival, string key, List<StoryEvent> events)
        {
            ContestHeld(festival, key);
            FeastContest(festival, key, events);   // les 12 fêtes d'Orsédia (F3) : un concours lié à une activité de fête rapporte sa monnaie
        }

        /// <summary>Schéma 16 : le personnage vient de concourir au concours de clé <paramref name="key"/> (fête ou « fête.piste ») de la fête <paramref name="festival"/>.</summary>
        public void ContestHeld(string festival, string contest)
        {
            if (!(Narrative is Narrative n) || !(n.Book.Festivals.FirstOrDefault(f => f.Id == festival) is Festival f) || !f.HasDate) return;
            if (!(CivilDateOfDay(Zone.Time.Day) is CivilDate today) || !(f.OccurrenceOf(today) is CivilDate start)) return;
            if (!(ContestKey(contest) is string key) || key.Length > SavedEvent.MaxKeyLength || !EdS.Data.Saves.SaveValidator.IsEventKey(key) || start.DayNumber < 0 || start.DayNumber > SavedEvent.MaxDay) return;
            bool has = _character.Events.Any(x => x.Id == key);
            if (!has && _character.Events.Count >= SavedEvent.MaxEntries) return;
            var entry = new SavedEvent(key, 0, 0, start.DayNumber, EventOutcome.None);
            _character = _character.WithEvents(_character.Events.Where(x => x.Id != key).Concat(new[] { entry }));
        }
    }
}
