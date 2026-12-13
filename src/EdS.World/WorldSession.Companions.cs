using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Allies;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Simulation.Engine;
using EdS.Simulation.Randomness;

namespace EdS.World
{
    /// <summary>
    /// Compagnons (décisions de Damien du 14 novembre 2026) : la troupe du personnage dans la partie. Recruter un compagnon et ouvrir la
    /// deuxième place passent par les règles pures (<see cref="CompanionRules"/>) ; un refus rend son motif et ne change rien (atomique).
    /// Le premier recrutement apprend le fait <see cref="StoryValidator.CompanionRecruitedFact"/>, qui ouvre la quête de lien au feu.
    /// </summary>
    public sealed partial class WorldSession
    {
        /// <summary>La troupe du personnage (compagnons recrutés, places, compagnons actifs).</summary>
        public SavedCompanions Companions => _character.Companions;

        /// <summary>
        /// Recruter le compagnon <paramref name="companionId"/> : un mercenaire selon le rang de Guilde et la bourse (sa paie est retirée), un
        /// héros ou une bête si l'histoire l'a amené (<paramref name="available"/>). Le trait d'un mercenaire est tiré par un Pcg32
        /// initialisé par la clé du recrutement (personnage, compagnon, temps du monde). Rend null, ou le motif du refus (rien ne change alors).
        /// </summary>
        public string? RecruitCompanion(CompanionCatalog catalog, string companionId, bool available, List<StoryEvent>? events = null)
        {
            if (catalog is null) throw new ArgumentNullException(nameof(catalog));
            // Revue Codex de la PR #172 : le trait est tiré par un Pcg32 injecté, initialisé par la clé stable du recrutement (personnage,
            // compagnon, temps du monde), comme les autres tirages du monde (Loot, Guild, Workshop).
            string key = string.Concat(_character.Id, "/", companionId, "/", Zone.WorldTick.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var random = new Pcg32(Loot.Fnv1a(key), Loot.Fnv1a("companion:trait"));
            var context = new RecruitContext(available, Narrative?.GuildRankId, _character.Money, random.NextBounded);
            RosterResult result = CompanionRules.Recruit(catalog, _character.Companions, companionId, context);
            if (!result.Accepted) return result.Reason;
            _character = _character.WithCompanions(result.Roster).WithMoney(checked(_character.Money - result.Cost));
            NoteRecruitedCompanions(events);
            return null;
        }

        /// <summary>
        /// Ouvrir la deuxième place : la quête de lien finie (lue dans l'histoire de la partie) et le niveau minimum doux atteint. Rend null,
        /// ou le motif du refus (rien ne change alors).
        /// </summary>
        public string? OpenSecondCompanionSlot(CompanionCatalog catalog)
        {
            if (catalog is null) throw new ArgumentNullException(nameof(catalog));
            SavedStory story = Narrative?.ToSaved() ?? _character.Story;
            RosterResult result = CompanionRules.OpenSecondSlot(catalog, _character.Companions, Level, story);
            if (!result.Accepted) return result.Reason;
            _character = _character.WithCompanions(result.Roster);
            return null;
        }

        private void NoteRecruitedCompanions(List<StoryEvent>? events = null)
        {
            if (Narrative is null || _character.Companions.Recruited.Count == 0) return;
            Narrative.Learn(StoryValidator.CompanionRecruitedFact, events ?? new List<StoryEvent>());
        }

        // --- V3.23 (chantier 29 du plan alpha) : la troupe dans la partie -------------------------------------------------------------

        private CompanionCatalog? _companionCatalog;
        private Zone? _companionZone;
        private readonly List<string> _companionsHere = new List<string>();
        private long _companionRetryTick = -1;

        /// <summary>V3.23 : nouvel essai d'entrée d'un compagnon refusé par le moteur (place prise) : une seconde plus tard (20 ticks).</summary>
        public const int CompanionRetryTicks = 20;

        /// <summary>V3.23 : distance de la place d'entrée d'un compagnon au personnage (2,5 m, derrière lui).</summary>
        public static readonly Fixed CompanionSpawnDistance = Fixed.FromRaw(25_000);

        /// <summary>
        /// V3.23 : la troupe entre dans les sessions de la partie (catalogue des compagnons). Sans lui, aucun compagnon ne combat (comme avant).
        /// </summary>
        public void UseCompanions(CompanionCatalog catalog) => _companionCatalog = catalog ?? throw new ArgumentNullException(nameof(catalog));

        /// <summary>Le catalogue des compagnons en jeu, ou null.</summary>
        public CompanionCatalog? CompanionCatalog => _companionCatalog;

        /// <summary>V3.23 : identifiants de combattant des compagnons de la troupe présents dans la session du personnage.</summary>
        public IReadOnlyList<string> CompanionsHere => _companionsHere;

        /// <summary>
        /// V3.23 : à chaque pas, la troupe suit le personnage. Les compagnons actifs et debout entrent dans la session du personnage, à
        /// 2,5 m derrière lui (place libre la plus proche ; une entrée refusée est retentée une seconde plus tard) ; ils y suivent, combattent
        /// et obéissent aux ordres (commandes du moteur, <c>RealtimeCombat</c>). Le personnage change de secteur : ils quittent l'ancien et
        /// entrent dans le nouveau. Un compagnon tombé est « hors combat » dans la troupe jusqu'à la prochaine halte (<see cref="CampCompanions"/>) ;
        /// sa jauge de lien est gardée dans la troupe dès qu'elle change. Rien n'est tiré au sort ; aucune clé de mort au registre.
        /// </summary>
        private void StepCompanions()
        {
            if (_companionCatalog is null) return;
            if (!ReferenceEquals(_companionZone, Zone))
            {
                if (_companionZone != null && !_companionZone.IsOver)
                    foreach (string id in _companionsHere)
                    {
                        CombatantView old = _companionZone.Engine.View(id);
                        if (old.IsPresent && !old.IsDead) Dismiss(_companionZone, id);
                    }
                _companionsHere.Clear();
                _companionZone = Zone;
                _companionRetryTick = -1;
            }
            if (Zone.IsOver) return;
            // Ce que le moteur dit de chacun : tombé (hors combat dans la troupe), jauge de lien.
            SavedCompanions roster = _character.Companions;
            List<(string, int, bool)>? outcomes = null;
            for (int k = _companionsHere.Count - 1; k >= 0; k--)
            {
                string id = _companionsHere[k];
                CombatantView v = Zone.Engine.View(id);
                SavedCompanion? saved = roster.Find("companion." + id);
                bool gone = v.IsDead || v.HasLeft;
                if (saved != null && (v.IsDead || (v.IsPresent && v.CompanionBond != saved.Bond)))
                    (outcomes ??= new List<(string, int, bool)>()).Add((saved.Id, v.CompanionBond, v.IsDead));
                if (gone) _companionsHere.RemoveAt(k);
            }
            if (outcomes != null) _character = _character.WithCompanions(CompanionRules.AfterCombat(roster, outcomes));
            CombatantView me = Zone.Engine.View(CombatantId);
            if (!me.IsPresent || me.IsDead || !(me.Position is GroundVector at) || Zone.Engine.CurrentTick < _companionRetryTick) return;
            IReadOnlyList<SavedCompanion> fighters;
            try { fighters = CompanionRules.Fighters(_companionCatalog, _character.Companions, worldBoss: false); }
            catch (ArgumentException) { return; }
            var missing = fighters.Where(c => !_companionsHere.Contains(CompanionRules.CombatantId(c.Id))).ToList();
            if (missing.Count == 0) return;
            // Une seule entrée par pas : derrière le personnage (selon son regard), à la place libre la plus proche.
            SavedCompanion next = missing[0];
            string combatant = CompanionRules.CombatantId(next.Id);
            if (Zone.Engine.CombatantIds.Contains(combatant) || Zone.Engine.IdentitiesLeft <= checked(ReservedPlaces + ZonePopulations.QuestReserve + 1))
            {
                _companionRetryTick = checked(Zone.Engine.CurrentTick + CompanionRetryTicks);
                return;
            }
            GroundVector look = me.Facing ?? new GroundVector(Fixed.One, Fixed.Zero);
            GroundVector behind = GroundVector.FromRaw(checked(at.X.Raw - IntMath.MulDiv(look.X.Raw, CompanionSpawnDistance.Raw, Fixed.One.Raw, RoundingMode.Floor)),
                checked(at.Z.Raw - IntMath.MulDiv(look.Z.Raw, CompanionSpawnDistance.Raw, Fixed.One.Raw, RoundingMode.Floor)));
            var single = new SavedCompanions(_character.Companions.Slots, _character.Companions.Recruited, new[] { next.Id }, _character.Companions.Former);
            try
            {
                AssailantSetup setup = CompanionRules.Combatants(_companionCatalog, single, Level, CombatantId, me.Team, false, _ =>
                    {
                        Fixed radius = Fixed.FromRaw(4_000);
                        GroundVector spot = SectorWorld.FreeSpotOf(Zone, behind, radius, character: false) ?? behind;
                        return new CombatantPlacement(spot, radius, look);
                    }, checked(Zone.Engine.CurrentTick * Zone.Engine.TickMilliseconds))[0];
                Zone.Engine.Join(setup);
                Zone.Transient(setup.Id);   // aucune clé de mort au registre : un compagnon tombé se relève à la halte
                _companionsHere.Add(setup.Id);
            }
            catch (Exception x) when (x is ArgumentException || x is InvalidOperationException)
            {
                _companionRetryTick = checked(Zone.Engine.CurrentTick + CompanionRetryTicks);   // place prise, règles : refus atomique, nouvel essai
            }
        }

        /// <summary>V3.23 : halte au feu de camp : les compagnons tombés se relèvent, les actifs gagnent le lien d'une halte.</summary>
        public void CampCompanions()
        {
            if (_companionCatalog is null || _character.Companions.Recruited.Count == 0) return;
            _character = _character.WithCompanions(CompanionRules.Camp(_companionCatalog, _character.Companions));
        }

        /// <summary>
        /// V3.23 : mercenaires de la Guilde qu'on peut engager (catalogue, ordre des données) : chacun avec son prix, le rang demandé et l'état
        /// (déjà dans la troupe, rang trop bas, bourse trop maigre).
        /// </summary>
        public IReadOnlyList<(CompanionSheet Sheet, string? Refusal)> GuildMercenaries()
        {
            var list = new List<(CompanionSheet, string?)>();
            if (_companionCatalog is null) return list;
            foreach (CompanionSheet sheet in _companionCatalog.Companions)
            {
                if (sheet.Kind != CompanionKind.Mercenary) continue;
                string? refusal = null;
                if (_character.Companions.Find(sheet.Id) != null) refusal = "alreadyRecruited";
                else if (_character.Companions.Recruited.Count >= SavedCompanions.MaxRecruited) refusal = "rosterFull";
                else if (EdS.Data.Guild.GuildRanks.IndexOf(Narrative?.GuildRankId) < 0
                    || EdS.Data.Guild.GuildRanks.IndexOf(Narrative?.GuildRankId) < EdS.Data.Guild.GuildRanks.IndexOf(sheet.Recruit.GuildRank)) refusal = "guildRankTooLow";
                else if (_character.Money < sheet.Recruit.Price) refusal = "notEnoughMoney";
                list.Add((sheet, refusal));
            }
            return list;
        }

        /// <summary>V3.23 : engage le mercenaire <paramref name="companionId"/> à la Guilde (paie retirée) ; null, ou le motif du refus.</summary>
        public string? HireMercenary(string companionId)
        {
            if (_companionCatalog is null) return "unknownCompanion";
            if (!_companionCatalog.TryGet(companionId, out CompanionSheet sheet) || sheet.Kind != CompanionKind.Mercenary) return "unknownCompanion";
            return RecruitCompanion(_companionCatalog, companionId, available: false);
        }

        /// <summary>V3.23 : renvoie le mercenaire <paramref name="companionId"/> (il quitte la session) ; null, ou le motif du refus.</summary>
        public string? DismissMercenary(string companionId)
        {
            if (_companionCatalog is null) return "unknownCompanion";
            RosterResult result = CompanionRules.Dismiss(_companionCatalog, _character.Companions, companionId);
            if (!result.Accepted) return result.Reason;
            _character = _character.WithCompanions(result.Roster);
            string combatant = CompanionRules.CombatantId(companionId);
            if (_companionsHere.Remove(combatant))
            {
                CombatantView v = Zone.Engine.View(combatant);
                if (v.IsPresent && !v.IsDead) Dismiss(Zone, combatant);
            }
            return null;
        }
    }
}
