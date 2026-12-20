using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Allies;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.WorldBosses;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Simulation.Engine;
using EdS.Simulation.Randomness;

namespace EdS.World
{
    /// <summary>V3.23.3 : où en est l'entrée d'un compagnon de la troupe dans la session du personnage.</summary>
    public enum CompanionArrival
    {
        /// <summary>Rien à signaler (entré, ou essai à venir).</summary>
        Ready = 0,

        /// <summary>Sa dernière arrivée a été refusée (moteur ou Join) : nouvel essai plus tard.</summary>
        Refused = 1,

        /// <summary>Aucune place libre derrière le personnage pour son emprise : nouvel essai plus tard.</summary>
        NoPlace = 2,

        /// <summary>Trop d'essais manqués de suite : il n'entre plus dans cette session (il revient à la suivante).</summary>
        GaveUp = 3,
    }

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
            ForgetCompanionMisses(companionId);   // V3.23.3 : un mercenaire réengagé repart de zéro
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
        private readonly List<string> _companionOf = new List<string>();   // compagnon (« companion.aveline ») de chaque combattant ci-dessus
        private long _companionRetryTick = -1;
        // V3.23.3 : essais d'entrée manqués de suite, par compagnon, dans cette session (refus du moteur, de Join, ou aucune place libre),
        // le tick de son prochain essai et l'état montré ; oubliés à son arrivée admise, au changement de session, à un (r)engagement.
        // Lus par clé seulement (jamais parcourus) : l'ordre des essais suit celui de la troupe.
        private readonly Dictionary<string, int> _companionRefusals = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, long> _companionRetryAt = new Dictionary<string, long>(StringComparer.Ordinal);
        private readonly Dictionary<string, CompanionArrival> _companionArrival = new Dictionary<string, CompanionArrival>(StringComparer.Ordinal);
        private readonly List<string> _companionsStranded = new List<string>();

        /// <summary>V3.23 : nouvel essai d'entrée d'un compagnon refusé par le moteur (place prise) : une seconde plus tard (20 ticks).</summary>
        public const int CompanionRetryTicks = 20;

        /// <summary>
        /// V3.23.3 (essai en jeu du 14 décembre 2026 : Cendre refusée puis retentée sans fin, « cendre_v67 ») : chaque refus de suite double
        /// l'attente du nouvel essai (1 s, 2 s, 4 s…), jusqu'à une minute (1 200 ticks) ; une arrivée admise ou une session nouvelle la remet à 1 s.
        /// </summary>
        public const int CompanionRetryMaxTicks = 1200;

        /// <summary>
        /// V3.23.3 : essais manqués de suite au plus par compagnon dans une session ; au-delà, il n'y entre plus (il revient à la session suivante).
        /// Chaque essai prend une identité que le moteur ne rend jamais : sans borne, les essais vidaient la session de ses identités, et l'arène,
        /// le Grand Solitaire ou la corruption n'y trouvaient plus de place.
        /// </summary>
        public const int MaxCompanionRefusals = 16;

        /// <summary>V3.23.3 : attente avant un nouvel essai après <paramref name="refusals"/> refus de suite (1 s, doublée à chaque refus, 1 min au plus).</summary>
        public static int CompanionRetryDelay(int refusals)
        {
            long delay = CompanionRetryTicks;
            for (int k = 1; k < refusals && delay < CompanionRetryMaxTicks; k++) delay *= 2;
            return (int)Math.Min(delay, CompanionRetryMaxTicks);
        }

        /// <summary>V3.23.3 : essais d'entrée du compagnon <paramref name="companion"/> manqués de suite dans la session du personnage.</summary>
        public int CompanionRefusalsOf(string companion) => _companionRefusals.TryGetValue(companion, out int n) ? n : 0;

        /// <summary>V3.23.3 : où en est l'entrée du compagnon <paramref name="companion"/> dans la session du personnage (pour le panneau).</summary>
        public CompanionArrival CompanionArrivalOf(string companion) => _companionArrival.TryGetValue(companion, out CompanionArrival a) ? a : CompanionArrival.Ready;

        /// <summary>V3.23.3 : compagnons qui renoncent à entrer dans cette session à ce pas (borne des essais atteinte), pour les messages.</summary>
        public IReadOnlyList<string> CompanionsStranded => _companionsStranded;

        /// <summary>
        /// V3.23.3 : un essai d'entrée de <paramref name="companion"/> a manqué (<paramref name="why"/>) : l'attente de son prochain essai double
        /// (1 s à 1 min) ; à la borne, il renonce pour cette session. Les autres compagnons de la troupe n'attendent pas.
        /// </summary>
        private void CompanionMissed(string companion, CompanionArrival why)
        {
            int n = checked(CompanionRefusalsOf(companion) + 1);
            _companionRefusals[companion] = n;
            _companionRetryAt[companion] = checked(Zone.Engine.CurrentTick + CompanionRetryDelay(n));
            _companionArrival[companion] = n >= MaxCompanionRefusals ? CompanionArrival.GaveUp : why;
            if (n == MaxCompanionRefusals) _companionsStranded.Add(companion);
        }

        /// <summary>V3.23.3 : oublie les essais manqués de <paramref name="companion"/> (arrivé, ou renvoyé, ou engagé de nouveau).</summary>
        private void ForgetCompanionMisses(string companion)
        {
            _companionRefusals.Remove(companion);
            _companionRetryAt.Remove(companion);
            _companionArrival.Remove(companion);
        }

        /// <summary>V3.23 : distance de la place d'entrée d'un compagnon au personnage (2,5 m, derrière lui).</summary>
        public static readonly Fixed CompanionSpawnDistance = Fixed.FromRaw(25_000);

        /// <summary>
        /// V3.23 : la troupe entre dans les sessions de la partie (catalogue des compagnons). Sans lui, aucun compagnon ne combat (comme avant).
        /// </summary>
        public void UseCompanions(CompanionCatalog catalog)
        {
            _companionCatalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            IReadOnlyList<string> problems = CompanionRules.Check(catalog, _character.Companions);
            CompanionsProblem = problems.Count == 0 ? null : problems[0];
        }

        /// <summary>V3.23 : motif pour lequel la troupe ne s'accorde pas au catalogue (compagnon inconnu…) ; null : tout va bien.</summary>
        public string? CompanionsProblem { get; private set; }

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
        /// <summary>
        /// V3.23 (décisions de Damien du 13 décembre 2026, 1 h 34) : lieux de rencontre des compagnons de l'histoire et du dressage dans les
        /// Vallons, chacun par un fait de l'histoire : Gaspard (« Viens avec moi », après sa quête des traces), Cendre (au bout de la quête du
        /// louveteau), Brisecanne (au bout du dressage, au chenil de la ferme des champs).
        /// </summary>
        public static readonly IReadOnlyList<(string Companion, string Fact)> Meetings = new[]
        {
            ("companion.gaspard", "fact.v323.compagnon.gaspard"),
            ("companion.cendre", "fact.v323.compagnon.cendre"),
            ("companion.brisecanne", "fact.v323.compagnon.brisecanne"),
            // V3.23.27 : Sœur Albe (après le chapitre 5 et les herbes pour la chapelle), Renart (après l'histoire de son carnet et
            // le chapitre 5), Nyx (l'ancienne passeuse, aux hautes pierres une fois le Gardien du Seuil tombé).
            ("companion.albe", "fact.v32327.compagnon.albe"),
            ("companion.renart", "fact.v32327.compagnon.renart"),
            ("companion.nyx", "fact.v32327.compagnon.nyx"),
            // Réponses de Damien du 19 décembre 2026 (20 h) : Virevent chez Aymar le fauconnier, au château viticole, et Ronce chez Gontran le
            // meneur d'ours, au village des mineurs, chacun au bout d'un court dressage (comme Brisecanne).
            ("companion.virevent", "fact.v32327.compagnon.virevent"),
            ("companion.ronce", "fact.v32327.compagnon.ronce"),
        };

        /// <summary>
        /// V3.23.10 (essai en jeu du 15 décembre 2026 : deux Gaspard au feu de camp, le compagnon et le PNJ « à son poste ») : les compagnons
        /// qui sont aussi un PNJ de l'histoire. Tant que le compagnon est actif et debout dans la troupe, le PNJ la suit : il n'est plus à son
        /// poste ; il se tient là où est le corps du compagnon (on lui parle là, ses quêtes continuent), et nulle part s'il n'est pas entré dans
        /// la session. Inactif (seconde place), tombé (jusqu'à la halte) ou renvoyé, il est de nouveau à son poste. Rien n'est sauvegardé.
        /// </summary>
        public static readonly IReadOnlyList<(string Companion, string Npc)> CompanionNpcs = new[]
        {
            ("companion.gaspard", "npc.gaspard"),
            ("companion.albe", "npc.albe"),   // V3.23.27 : chacun suit la troupe quand il y est actif (un seul corps)
            ("companion.renart", "npc.renart"),
            ("companion.nyx", "npc.nyx"),
        };

        /// <summary>V3.23.10 : compagnon de la troupe que le PNJ <paramref name="npc"/> suit en ce moment (actif et debout), ou null.</summary>
        public string? TroopCompanionOf(Npc npc)
        {
            if (npc is null) throw new ArgumentNullException(nameof(npc));
            if (_companionCatalog is null || CompanionsProblem != null) return null;
            SavedCompanions roster = _character.Companions;
            foreach ((string companion, string id) in CompanionNpcs)
                if (id == npc.Id && roster.Active.Contains(companion) && roster.Find(companion) is { Down: false }) return companion;
            return null;
        }

        /// <summary>V3.23.10 : le PNJ <paramref name="npc"/> suit la troupe (son compagnon est actif et debout).</summary>
        public bool NpcWithTroop(Npc npc) => TroopCompanionOf(npc) != null;

        /// <summary>V3.23.10 : place du corps du compagnon <paramref name="companion"/> dans la session du personnage, ou null s'il n'y est pas.</summary>
        private GroundVector? TroopBodyOf(string companion)
        {
            if (!ReferenceEquals(_companionZone, Zone) || Zone.IsOver) return null;
            int k = _companionOf.IndexOf(companion);
            if (k < 0) return null;
            CombatantView v = Zone.Engine.View(_companionsHere[k]);
            return v.IsPresent && !v.IsDead && v.Position is GroundVector at ? at : (GroundVector?)null;
        }

        /// <summary>V3.23.10 : place du PNJ <paramref name="npc"/> qui suit la troupe (le corps de son compagnon), ou null (pas dans la troupe, ou pas entré ici).</summary>
        private GroundVector? TroopPlaceOf(Npc npc) => TroopCompanionOf(npc) is string companion ? TroopBodyOf(companion) : null;

        private readonly List<string> _companionsJoined = new List<string>();

        /// <summary>V3.23 : compagnons rencontrés à ce pas (ils rejoignent la troupe), pour les messages de l'aventure.</summary>
        public IReadOnlyList<string> CompanionsJoined => _companionsJoined;

        /// <summary>
        /// V3.23 : un compagnon rencontré (fait de l'histoire connu, ni recruté, ni renvoyé) rejoint la troupe : recrutement par les règles
        /// (<see cref="CompanionRules.Recruit"/>, refus atomique : troupe complète, rien ne change ; nouvel essai une seconde plus tard).
        /// </summary>
        private void MeetCompanions()
        {
            _companionsJoined.Clear();
            if (_companionCatalog is null || Narrative is null || Zone.Engine.CurrentTick < _meetRetryTick) return;
            foreach ((string companion, string fact) in Meetings)
            {
                if (!Narrative.Knows(fact) || _character.Companions.Find(companion) != null || _character.Companions.FindFormer(companion) != null
                    || !_companionCatalog.TryGet(companion, out _)) continue;
                if (RecruitCompanion(_companionCatalog, companion, available: true) is null) _companionsJoined.Add(companion);
                else _meetRetryTick = checked(Zone.Engine.CurrentTick + CompanionRetryTicks);
            }
        }

        private long _meetRetryTick = -1;

        private void StepCompanions()
        {
            MeetCompanions();
            _companionsStranded.Clear();
            // Relecture indépendante de la PR #373 : l'attente au repli est recalculée à chaque pas, donc vidée avant toute sortie
            // (zone finie, troupe en défaut) : après la victoire ou la défaite, plus personne n'attend au repli.
            _companionsAtFallback.Clear();
            _companionFallback = null;
            if (_companionCatalog is null) return;
            DismissDoomed();   // revue Codex de la PR #370 : départs différés (compagnon renvoyé avant d'arriver), même sans boss du monde
            if (!ReferenceEquals(_companionZone, Zone))
            {
                // Revue Codex de la PR #370 : au passage ou au renouvellement, Follow a déjà changé de session : ce que l'ancienne a vu à son
                // dernier tick (compagnon tombé, lien gagné) est relevé avant d'oublier le suivi, sinon un tombé revenait debout sans halte.
                if (_companionZone != null) RecordCompanionOutcomes(_companionZone);
                if (_companionZone != null && !_companionZone.IsOver)
                    foreach (string id in _companionsHere) Dismiss(_companionZone, id);   // attendu : départ différé
                _companionsHere.Clear();
                _companionOf.Clear();
                _companionZone = Zone;
                _companionRetryTick = -1;
                _companionRefusals.Clear();
                _companionRetryAt.Clear();
                _companionArrival.Clear();
            }
            if (Zone.IsOver) return;
            // Ce que le moteur dit de chacun : tombé (hors combat dans la troupe), jauge de lien.
            RecordCompanionOutcomes(Zone);
            for (int k = _companionsHere.Count - 1; k >= 0; k--)
            {
                string id = _companionsHere[k];
                CombatantView v = Zone.Engine.View(id);
                bool gone = v.IsDead || v.HasLeft;
                // Revue Codex de la PR #370 : une arrivée refusée par le moteur (place prise au début du tick, présence « refused ») n'est
                // plus attendue : elle quitte le suivi et l'entrée est retentée une seconde plus tard (identité nouvelle, « aveline_v2 »).
                // Une arrivée attendue (tick d'arrivée pas encore passé) reste suivie.
                bool refused = !v.IsPresent && !v.IsDead && !v.HasLeft && v.ArrivalTick is long due && due < Zone.Engine.CurrentTick;
                if (v.IsPresent && v.ArrivedTick != null) ForgetCompanionMisses(_companionOf[k]);   // V3.23.3 : arrivé : l'attente repart d'une seconde
                // V3.23.3 : l'attente de ce compagnon double à chaque refus de suite (une identité est prise à chaque essai, jamais rendue).
                if (refused) CompanionMissed(_companionOf[k], CompanionArrival.Refused);
                if (gone || refused)
                {
                    _companionsHere.RemoveAt(k);
                    _companionOf.RemoveAt(k);
                }
            }
            IReadOnlyList<SavedCompanion> fighters;
            // Relecture indépendante de la PR #370 : la troupe est vérifiée contre le catalogue au chargement (UseCompanions) ; une troupe
            // qui ne s'accorde pas n'y entre pas (motif gardé dans CompanionsProblem), au lieu d'une exception avalée à chaque pas.
            if (CompanionsProblem != null) return;
            fighters = CompanionRules.Fighters(_companionCatalog, _character.Companions, worldBoss: false);
            // V3.24.4 : « Un seul compagnon » (course héroïque ; partout tant qu'elle dure, décision de Damien du 20 décembre 2026) : seul le
            // premier compagnon de la troupe (la première place active, qu'il soit debout ou non) peut entrer ; les autres, déjà là, partent
            // (départ programmé) et attendent. Relecture indépendante de la PR #407 : le premier de la troupe, pas le premier debout.
            if (HeroicRuleNow(EdS.Data.Dungeons.HeroicRuleKind.OneCompanion) != null && _character.Companions.Active.Count > 1)
            {
                string first = _character.Companions.Active[0];
                for (int k = _companionsHere.Count - 1; k >= 0; k--)
                {
                    if (_companionOf[k] == first) continue;
                    Dismiss(Zone, _companionsHere[k]);
                    _companionsHere.RemoveAt(k);
                    _companionOf.RemoveAt(k);
                }
                fighters = fighters.Where(c => c.Id == first).ToList();
            }
            // Revue Codex de la PR #370 : contre un boss du monde engagé dans cette session, un seul compagnon au combat (CADRAGE.md,
            // WorldBossCompanions.Assign) ; les autres attendent au point de repli de l'événement : déjà entrés, ils partent (départ
            // programmé) ; ils reviennent quand le boss n'est plus engagé ici.
            if (WorldBossFightHere() is WorldBossDefinition boss)
            {
                (IReadOnlyList<string> inCombat, IReadOnlyList<string> atFallback) = WorldBossCompanions.Assign(boss, fighters.Select(c => c.Id).ToList());
                // V3.23.12 (décision de Damien du 15 décembre 2026, « le héros doit s'impliquer » ; essai en jeu du même jour : Gaspard l'avait
                // abattu seul, le héros immobile) : tant que le personnage n'a pas frappé le boss lui-même pendant cette occurrence, aucun
                // compagnon ne le combat : tous attendent au point de repli (le plus sûr : ils ne restent pas non plus pour se défendre, un héros
                // absent ne gagne jamais) ; le premier revient au combat dès ce premier coup.
                if (!HeroStruckWorldBoss(boss.Id))
                {
                    atFallback = inCombat.Concat(atFallback).ToList();
                    inCombat = Array.Empty<string>();
                }
                _companionsAtFallback.AddRange(atFallback);
                if (atFallback.Count > 0) _companionFallback = boss.Fallback;
                for (int k = _companionsHere.Count - 1; k >= 0; k--)
                {
                    if (inCombat.Contains(_companionOf[k])) continue;
                    Dismiss(Zone, _companionsHere[k]);
                    _companionsHere.RemoveAt(k);
                    _companionOf.RemoveAt(k);
                }
                fighters = fighters.Where(c => inCombat.Contains(c.Id)).ToList();
            }
            CombatantView me = Zone.Engine.View(CombatantId);
            if (!me.IsPresent || me.IsDead || !(me.Position is GroundVector at) || Zone.Engine.CurrentTick < _companionRetryTick) return;
            // V3.23.3 (relecture indépendante de la PR #376) : chacun son attente ; un compagnon qui attend (ou a renoncé) laisse passer le suivant.
            long now = Zone.Engine.CurrentTick;
            SavedCompanion? next = null;
            foreach (SavedCompanion c in fighters)
                if (!_companionOf.Contains(c.Id) && CompanionRefusalsOf(c.Id) < MaxCompanionRefusals
                    && !(_companionRetryAt.TryGetValue(c.Id, out long due) && now < due)) { next = c; break; }
            if (next is null) return;
            // Revue Codex de la PR #370 : tant qu'une entrée renvoyée de ce compagnon n'est pas partie, il n'entre pas une seconde fois.
            string member = CompanionRules.CombatantId(next.Id);
            if (_worldBossDoomed.Exists(d => ReferenceEquals(d.Item1, Zone) && (d.Item2 == member || d.Item2.StartsWith(member + "_v", StringComparison.Ordinal))))
                return;
            // Une seule entrée par pas : derrière le personnage (selon son regard), à la place libre la plus proche. Relecture indépendante de
            // la PR #370 : un compagnon qui revient dans une session où il a déjà été (secteur revisité, mercenaire renvoyé puis réengagé)
            // prend une identité nouvelle (« aveline_v2 », comme les formes du Grand Solitaire) : le moteur ne réutilise jamais une identité.
            string combatant = CompanionRules.CombatantId(next.Id);
            for (int n = 2; Zone.Engine.CombatantIds.Contains(combatant); n++) combatant = $"{CompanionRules.CombatantId(next.Id)}_v{n}";
            if (Zone.Engine.IdentitiesLeft <= checked(ReservedPlaces + ZonePopulations.QuestReserve + 1) || !CompanionSheetOf(next.Id, out CompanionSheet sheet))
            {
                _companionRetryTick = checked(Zone.Engine.CurrentTick + CompanionRetryTicks);
                return;
            }
            GroundVector look = me.Facing ?? new GroundVector(Fixed.One, Fixed.Zero);
            GroundVector behind = GroundVector.FromRaw(checked(at.X.Raw - IntMath.MulDiv(look.X.Raw, CompanionSpawnDistance.Raw, Fixed.One.Raw, RoundingMode.Floor)),
                checked(at.Z.Raw - IntMath.MulDiv(look.Z.Raw, CompanionSpawnDistance.Raw, Fixed.One.Raw, RoundingMode.Floor)));
            // V3.23.3 (essai en jeu du 14 décembre 2026) : la place libre se cherchait pour une emprise de 0,4 m, mais le compagnon entre avec
            // celle de son stade (Cendre, loup dressé : 0,6 m) : à l'arrêt, Gaspard (0,5 m) à 1 m de cette place la rendait occupée pour le
            // moteur, qui refusait l'arrivée (« occupied ») ; la même place était reprise à chaque essai, sous une identité nouvelle, sans fin.
            // La place est cherchée pour l'emprise réelle ; sans place libre, aucun essai (aucune identité prise), nouvel essai plus tard.
            Fixed radius = sheet.StageAt(CompanionRules.LevelOf(Level)).Radius;
            // Sans place, l'essai compte comme manqué (même attente doublée, même borne), sans prendre d'identité.
            if (!(SectorWorld.FreeSpotOf(Zone, behind, radius, character: false) is GroundVector spot))
            {
                CompanionMissed(next.Id, CompanionArrival.NoPlace);
                return;
            }
            try
            {
                AssailantSetup setup = CompanionCombat.Build(_companionCatalog, sheet, CompanionRules.LevelOf(Level), combatant, CombatantId, me.Team, next.Bond,
                    new CombatantPlacement(spot, radius, look), checked(Zone.Engine.CurrentTick * Zone.Engine.TickMilliseconds));
                Zone.Engine.Join(setup);
                Zone.Transient(setup.Id);   // aucune clé de mort au registre : un compagnon tombé se relève à la halte
                _companionsHere.Add(setup.Id);
                _companionOf.Add(next.Id);
            }
            catch (Exception x) when (x is ArgumentException || x is InvalidOperationException)
            {
                // Refus atomique de Join (ses contrôles précèdent tout ajout : aucune identité prise) : compté comme un refus du moteur.
                CompanionMissed(next.Id, CompanionArrival.Refused);
            }
        }

        /// <summary>
        /// V3.23 : ce que le moteur de <paramref name="zone"/> dit des compagnons suivis (tombé : hors combat dans la troupe ; jauge de lien
        /// changée), reporté dans la troupe du personnage. Un tombé ne l'est qu'une fois (il quitte le suivi au même pas, ou le suivi est oublié).
        /// </summary>
        private void RecordCompanionOutcomes(Zone zone)
        {
            SavedCompanions roster = _character.Companions;
            List<(string, int, bool)>? outcomes = null;
            for (int k = 0; k < _companionsHere.Count; k++)
            {
                CombatantView v = zone.Engine.View(_companionsHere[k]);
                SavedCompanion? saved = roster.Find(_companionOf[k]);
                if (saved != null && (v.IsDead || (v.IsPresent && v.CompanionBond != saved.Bond)))
                    (outcomes ??= new List<(string, int, bool)>()).Add((saved.Id, v.CompanionBond, v.IsDead));
            }
            if (outcomes != null) _character = _character.WithCompanions(CompanionRules.AfterCombat(roster, outcomes));
        }

        private readonly List<string> _companionsAtFallback = new List<string>();
        private GroundVector? _companionFallback;

        /// <summary>V3.23 : compagnons de la troupe qui attendent au point de repli du boss du monde engagé ici (vide sinon).</summary>
        public IReadOnlyList<string> CompanionsAtFallback => _companionsAtFallback;

        /// <summary>V3.23 : point de repli de l'événement du boss du monde engagé ici, où attendent les compagnons qui ne combattent pas (null sinon).</summary>
        public GroundVector? CompanionFallback => _companionFallback;

        /// <summary>V3.23 : le boss du monde dont une forme combat dans cette session (null sinon).</summary>
        private WorldBossDefinition? WorldBossFightHere()
        {
            for (int i = 0; i < _worldBossForms.Length; i++)
                if (_worldBossForms[i] is BossFormSlot f && ReferenceEquals(f.Session, Zone) && _worldBossEvents[i] is WorldBossEvent e) return e.Boss;
            return null;
        }

        internal void SetCompanionsForTest(SavedCompanions roster) => _character = _character.WithCompanions(roster);

        /// <summary>Tests (V3.23.3) : un essai d'entrée de <paramref name="companion"/> manqué (<paramref name="why"/>) dans la session du personnage.</summary>
        internal void MissCompanionForTest(string companion, CompanionArrival why)
        {
            _companionZone ??= Zone;
            CompanionMissed(companion, why);
        }

        /// <summary>Tests (revue Codex de la PR #370) : suit le combattant <paramref name="combatant"/> comme compagnon <paramref name="companion"/>.</summary>
        internal void TrackCompanionForTest(string combatant, string companion)
        {
            _companionZone = Zone;
            _companionsHere.Add(combatant);
            _companionOf.Add(companion);
        }

        private bool CompanionSheetOf(string companion, out CompanionSheet sheet) => _companionCatalog!.TryGet(companion, out sheet);

        /// <summary>V3.23 : compagnon (« companion.aveline ») du combattant <paramref name="combatant"/> de la troupe (« aveline_v2 »), ou null.</summary>
        public string? CompanionOfCombatant(string combatant)
        {
            int k = _companionsHere.IndexOf(combatant);
            return k < 0 ? null : _companionOf[k];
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
                else if (NoFreeCompanionPlace) refusal = NoFreeSlot;
                else if (EdS.Data.Guild.GuildRanks.IndexOf(Narrative?.GuildRankId) < 0
                    || EdS.Data.Guild.GuildRanks.IndexOf(Narrative?.GuildRankId) < EdS.Data.Guild.GuildRanks.IndexOf(sheet.Recruit.GuildRank)) refusal = "guildRankTooLow";
                else if (_character.Money < sheet.Recruit.Price) refusal = "notEnoughMoney";
                list.Add((sheet, refusal));
            }
            return list;
        }

        /// <summary>
        /// V3.23.21 (essai en jeu du 19 décembre 2026, sauvegarde d'essai « guilde » : « Engager » ne faisait rien de visible, Gaspard et
        /// Cendre occupaient les deux places) : motif du refus d'engager un mercenaire quand toutes les places de la troupe sont prises.
        /// </summary>
        public const string NoFreeSlot = "noFreeSlot";

        /// <summary>
        /// V3.23.21 : toutes les places de la troupe (<see cref="SavedCompanions.Slots"/>, un compagnon puis deux : décision de Damien du
        /// 14 novembre 2026) sont prises par des compagnons actifs. Un mercenaire engagé n'aurait pas de place : il ne suivrait pas, alors que
        /// sa paie serait retirée. V3.23.22 : l'écran « Troupe » (<see cref="WaitCompanion"/>) libère une place ; le motif y renvoie.
        /// </summary>
        public bool NoFreeCompanionPlace => _character.Companions.Active.Count >= _character.Companions.Slots;

        /// <summary>
        /// V3.23 : engage le mercenaire <paramref name="companionId"/> à la Guilde (paie retirée) ; null, ou le motif du refus. V3.23.21 :
        /// refusé sans rien changer (<see cref="NoFreeSlot"/>) si toutes les places de la troupe sont prises (il suit dès l'engagement,
        /// comme la Guilde le promet, ou il n'est pas engagé).
        /// </summary>
        public string? HireMercenary(string companionId)
        {
            if (_companionCatalog is null) return "unknownCompanion";
            if (!_companionCatalog.TryGet(companionId, out CompanionSheet sheet) || sheet.Kind != CompanionKind.Mercenary) return "unknownCompanion";
            if (_character.Companions.Find(companionId) is null && _character.Companions.Recruited.Count < SavedCompanions.MaxRecruited && NoFreeCompanionPlace)
                return NoFreeSlot;
            return RecruitCompanion(_companionCatalog, companionId, available: false);
        }

        /// <summary>V3.23 : renvoie le mercenaire <paramref name="companionId"/> (il quitte la session) ; null, ou le motif du refus.</summary>
        public string? DismissMercenary(string companionId)
        {
            if (_companionCatalog is null) return "unknownCompanion";
            RosterResult result = CompanionRules.Dismiss(_companionCatalog, _character.Companions, companionId);
            if (!result.Accepted) return result.Reason;
            _character = _character.WithCompanions(result.Roster);
            ForgetCompanionMisses(companionId);   // V3.23.3 : renvoyé, il repart de zéro s'il est réengagé
            LeaveSession(companionId);
            return null;
        }

        /// <summary>Le compagnon <paramref name="companionId"/> quitte la session du personnage s'il y est (renvoyé, ou en attente).</summary>
        private void LeaveSession(string companionId)
        {
            int here = _companionOf.IndexOf(companionId);
            if (here < 0) return;
            string combatant = _companionsHere[here];
            _companionsHere.RemoveAt(here);
            _companionOf.RemoveAt(here);
            // Revue Codex de la PR #370 : renvoyé avant son tick d'arrivée, il part dès qu'il arrive (départ différé, DismissDoomed).
            Dismiss(Zone, combatant);
        }

        /// <summary>V3.23.22 : motif du refus de la Troupe pendant un combat (on ne change pas qui suit au milieu d'un combat).</summary>
        public const string TroopInCombat = "inCombat";

        /// <summary>
        /// V3.23.22 (décision de Damien du 19 décembre 2026, 0 h 45 : écran « Troupe ») : le compagnon recruté <paramref name="companionId"/>
        /// (héros, bête ou mercenaire engagé) suit le héros, dans la limite des places (<see cref="CompanionRules.Follow"/>) ; il entre dans
        /// la session au pas suivant, derrière le personnage. Refusé sans rien changer pendant un combat (<see cref="TroopInCombat"/>) ;
        /// null, ou le motif du refus.
        /// </summary>
        public string? FollowCompanion(string companionId)
        {
            if (_companionCatalog is null || !_companionCatalog.TryGet(companionId, out _)) return "unknownCompanion";
            if (InCombat) return TroopInCombat;
            RosterResult result = CompanionRules.Follow(_character.Companions, companionId);
            if (!result.Accepted) return result.Reason;
            _character = _character.WithCompanions(result.Roster);
            ForgetCompanionMisses(companionId);   // il repart de zéro : premier essai d'entrée tout de suite
            return null;
        }

        /// <summary>
        /// V3.23.22 : le compagnon recruté <paramref name="companionId"/> attend : il reste dans la troupe (lien, estime, trait gardés), sa
        /// place se libère et il quitte la session du personnage (comme un renvoi, sans quitter la troupe) ; un PNJ de l'histoire (Gaspard)
        /// retourne à son poste. Refusé sans rien changer pendant un combat ; null, ou le motif du refus.
        /// </summary>
        public string? WaitCompanion(string companionId)
        {
            if (_companionCatalog is null || !_companionCatalog.TryGet(companionId, out _)) return "unknownCompanion";
            if (InCombat) return TroopInCombat;
            RosterResult result = CompanionRules.Wait(_character.Companions, companionId);
            if (!result.Accepted) return result.Reason;
            _character = _character.WithCompanions(result.Roster);
            ForgetCompanionMisses(companionId);
            LeaveSession(companionId);
            return null;
        }
    }
}
