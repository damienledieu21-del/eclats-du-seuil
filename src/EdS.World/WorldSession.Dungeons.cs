using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Dungeons;
using EdS.Data.Items;
using EdS.Data.Saves;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Simulation.Engine;

namespace EdS.World
{
    /// <summary>V3.21 : motif d'un refus des donjons (rien n'a changé).</summary>
    public enum DungeonRefusal
    {
        None = 0,

        /// <summary>Piège, donjon ou sceau inconnu dans la zone de la partie, ou partie sans catalogue.</summary>
        Unknown,

        /// <summary>Personnage absent, mort ou vaincu.</summary>
        Unavailable,

        /// <summary>Hors de portée (du mécanisme, du levier, du sceau).</summary>
        OutOfReach,

        /// <summary>En plein combat (les pièges ne comptent pas).</summary>
        InCombat,

        /// <summary>Piège déjà désarmé, ou pas là (la marée est basse).</summary>
        NotArmed,

        /// <summary>Réveil : le dernier chef du donjon n'a jamais été vaincu.</summary>
        ChiefStanding,

        /// <summary>Réveil : déjà en cours (le sceau l'apaise), ou pas en cours (rien à apaiser).</summary>
        AlreadyAwake,

        /// <summary>Réveil : un réveil vaincu trop récent (jours du monde à attendre).</summary>
        TooSoon,

        /// <summary>Le registre du réveil du personnage est plein (donjons d'un autre catalogue gardés tels quels).</summary>
        RegistryFull,

        /// <summary>
        /// V3.24.4 : l'autre mode est en cours dans ce donjon (Héroïque et Érance, deux modes séparés, non cumulables : décision de Damien du
        /// 19 décembre 2026).
        /// </summary>
        OtherMode,

        /// <summary>V3.24.4 : apparence héroïque pas encore gagnée (collections).</summary>
        NotEarned,
    }

    /// <summary>V3.21 : ce qui vient de se passer dans un donjon (annonces à l'écran, au tick suivant).</summary>
    public enum DungeonNoticeKind
    {
        /// <summary>Un piège remarqué (son indice).</summary>
        TrapNoticed = 0,
        TrapDisarmed,

        /// <summary>La marée monte (pièges de marée là) ou descend.</summary>
        TideRose,
        TideFell,
        Awakened,
        Calmed,

        /// <summary>Le réveil renforcé est vaincu : récompenses données.</summary>
        EranceWon,

        /// <summary>Le réveil est vaincu mais les récompenses ne tiennent pas (sac ou bourse) : elles attendent.</summary>
        EranceRewardBlocked,

        /// <summary>V3.24.4 : une course héroïque commence (le chrono part).</summary>
        HeroicStarted,

        /// <summary>V3.24.4 : une course héroïque est abandonnée (à la pierre, ou par une course lancée ailleurs).</summary>
        HeroicAbandoned,

        /// <summary>V3.24.4 : une défaite arrête la course héroïque.</summary>
        HeroicLost,

        /// <summary>V3.24.4 : le dernier chef tombe : course finie (temps, palier, record).</summary>
        HeroicWon,

        /// <summary>V3.24.4 : un chef tombe pour la première fois en Héroïque (sa pièce d'apparence est gagnée par les collections).</summary>
        HeroicChief,

        /// <summary>V3.24.4 : « Pièges réveillés » : un piège désarmé se réarme.</summary>
        TrapRearmed,
    }

    public sealed class DungeonNotice
    {
        public DungeonNoticeKind Kind { get; }

        /// <summary>Piège ou donjon concerné.</summary>
        public string Id { get; }

        /// <summary>Clé de texte à montrer (nom, indice), ou null.</summary>
        public string? Text { get; }

        /// <summary>Rang du réveil (réveillé, vaincu), palier atteint d'une course héroïque finie (0 à 3) ; 0 sinon.</summary>
        public int Rank { get; }

        /// <summary>V3.24.4 : temps de la course héroïque finie ou perdue, en ticks du monde ; 0 sinon.</summary>
        public long Ticks { get; }

        /// <summary>V3.24.4 : la course finie bat le record du donjon (ou en pose un premier).</summary>
        public bool Record { get; }

        internal DungeonNotice(DungeonNoticeKind kind, string id, string? text, int rank = 0, long ticks = 0, bool record = false)
        {
            Kind = kind;
            Id = id;
            Text = text;
            Rank = rank;
            Ticks = ticks;
            Record = record;
        }
    }

    /// <summary>V3.21 : un piège de la zone de la partie, tel qu'il est maintenant.</summary>
    public sealed class TrapState
    {
        public DungeonTrap Trap { get; }

        /// <summary>Le combattant du piège en ce moment (présent), ou null : désarmé, ou la marée est basse.</summary>
        public string? Combatant { get; }

        public bool Armed => Combatant != null;

        /// <summary>Désarmé (par le personnage, depuis l'ouverture de l'aventure).</summary>
        public bool Disarmed { get; }

        /// <summary>Remarqué (le personnage est passé à sa distance d'attention, ou il a frappé).</summary>
        public bool Noticed { get; }

        internal TrapState(DungeonTrap trap, string? combatant, bool disarmed, bool noticed)
        {
            Trap = trap;
            Combatant = combatant;
            Disarmed = disarmed;
            Noticed = noticed;
        }
    }

    /// <summary>
    /// V3.21 (donjons au max) : pièges, portes fermées et réveil renforcé dans une session.
    /// <list type="bullet">
    /// <item><b>Pièges</b> : chaque piège de la zone (catalogue <see cref="DungeonBook"/>) entre dans la session au premier tick comme un
    /// assaillant immortel de l'équipe des pièges (rien de nouveau dans le moteur : attaques annoncées au sol, altérations, dégâts), porté au
    /// niveau du lieu comme les créatures et, pendant un réveil renforcé, à sa force ; la marée n'est là qu'à marée haute. Désarmé (action sur
    /// le mécanisme ou levier), il quitte la session (commande <c>leave</c>) et reste désarmé tant que l'aventure est ouverte (l'ensemble
    /// donné par l'aventure, hors sauvegarde : un rechargement les réarme).</item>
    /// <item><b>Portes fermées</b> : une porte du catalogue reste fermée tant que la découverte qui l'ouvre n'est pas faite.</item>
    /// <item><b>Réveil renforcé</b> (l'Érance ; sauvegarde v37) : au sceau d'un donjon dont le dernier chef a été vaincu, la
    /// touche d'action l'éveille (rang suivant, force du rang) ; le dernier chef vaincu pendant le réveil donne ses récompenses (les premières
    /// une fois, puis celles des suivants), en entier ou pas du tout, et le réveil retombe ; un réveil vaincu en appelle un autre après
    /// <see cref="EranceRules.CooldownDays"/> jours du monde. La première victoire sur le chef reste au registre : rien ici ne la rend.</item>
    /// </list>
    /// Refus atomiques : refusée, une opération ne change rien.
    /// </summary>
    public sealed partial class WorldSession
    {
        private DungeonBook? _dungeons;
        private ISet<string> _disarmed = new HashSet<string>(StringComparer.Ordinal);
        private int _erancePercent = 100;
        private readonly Dictionary<string, string> _trapLives = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _trapNumbers = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly HashSet<string> _noticedTraps = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<DungeonNotice> _queuedDungeon = new List<DungeonNotice>();
        private readonly List<string> _chiefsDown = new List<string>();
        private static readonly IReadOnlyList<DungeonNotice> NoDungeonNotices = new DungeonNotice[0];
        private bool _eranceRewardPending, _eranceBlockedSaid;
        private TideLevel? _trapTide;
        private long _trapRetryTick;
        // Relecture indépendante de la PR #368 : l'état des pièges est demandé plusieurs fois par image (marques, indice, ligne d'état) ; il
        // est construit une fois par tick (et de nouveau après un changement : entrée, départ, désarmement, piège remarqué).
        private IReadOnlyList<TrapState>? _trapsShown;
        private long _trapsShownTick = -1;
        // Relecture indépendante de la PR #368 : récompenses du réveil en attente (sac plein) : réessayées seulement quand le sac, la bourse ou
        // le registre changent, ou toutes les EranceRetryTicks (filet), pas à chaque tick.
        private readonly long[] _eranceProbe = new long[EranceProbeFixed + 2 * MaxRewardItemsProbed];
        private long[]? _eranceBlockedProbe;
        private long _eranceRetryTick;
        private const int EranceProbeFixed = 4, MaxRewardItemsProbed = 16;

        /// <summary>Filet du réessai des récompenses du réveil en attente : au plus tard toutes les 5 s du jeu (100 ticks de 50 ms).</summary>
        public const int EranceRetryTicks = 100;

        private void TrapsChanged() => _trapsShown = null;

        /// <summary>
        /// En plein combat pour un piège ou le sceau : un ennemi engagé à portée de combat, ou qui vise le personnage (la règle du repos) ; un
        /// ennemi calme (le chef qui attend dans sa salle) ne compte pas, ni un piège.
        /// </summary>
        private bool Fighting => FindThreat(CombatRange, CombatRange, false, out _, out _, out _);

        /// <summary>Portée du désarmement et du sceau (m, de bord à centre : rayon du personnage en plus).</summary>
        public static readonly Fixed DungeonReach = Fixed.FromInt(2);

        /// <summary>
        /// V3.21 : met en jeu le catalogue des donjons (null : aucun). <paramref name="disarmed"/> : les pièges désarmés depuis l'ouverture de
        /// l'aventure (partagé avec elle, la session y ajoute ceux qu'on désarme). <paramref name="erancePercent"/> : force du réveil renforcé
        /// de cette session (100 : aucun), pour ses pièges ; ses créatures et ses chefs l'ont déjà, par la zone donnée. Les pièges de la zone
        /// entrent tout de suite (avant le premier tick). V3.24.4 : <paramref name="disarmedAt"/>, le tick du monde où chaque piège a été
        /// désarmé (« Pièges réveillés »), partagé avec l'aventure comme <paramref name="disarmed"/>.
        /// </summary>
        public void UseDungeons(DungeonBook? book, ISet<string>? disarmed = null, int erancePercent = 100, IDictionary<string, long>? disarmedAt = null)
        {
            if (erancePercent < 100) throw new ArgumentOutOfRangeException(nameof(erancePercent));
            _dungeons = book;
            _disarmed = disarmed ?? new HashSet<string>(StringComparer.Ordinal);
            _disarmedAt = disarmedAt ?? new Dictionary<string, long>(StringComparer.Ordinal);
            _erancePercent = erancePercent;
            TrapsChanged();
            if (book is null || _host != null || !(Definition is ZoneDefinition zone)) return;
            _trapTide = Tide;
            foreach (DungeonTrap t in book.TrapsIn(zone.Id))
                if (!_disarmed.Contains(t.Id) && (!t.Tide || _trapTide == TideLevel.High)) JoinTrap(t);
        }

        public DungeonBook? DungeonBook => _dungeons;

        /// <summary>
        /// V3.23.11 (revue Codex de la PR #383) : <paramref name="at"/> est à la distance d'attention d'un piège de la zone
        /// <paramref name="zone"/> (de centre à centre, depuis la place du piège, là où il frappe), <b>armé ou non</b> : les désarmements ne
        /// sont pas sauvegardés (tout piège est réarmé au chargement) et la marée peut être haute à la reprise. Fonction pure ; sans catalogue
        /// des donjons : faux. Le levier d'un piège est en général hors de cette distance (on le désarme de loin).
        /// </summary>
        public static bool NearTrap(DungeonBook? book, string zone, GroundVector at)
        {
            if (book is null) return false;
            foreach (DungeonTrap t in book.TrapsIn(zone ?? throw new ArgumentNullException(nameof(zone))))
                if (Within(at, t.Position, t.Notice)) return true;
            return false;
        }

        /// <summary>Le donjon dont la zone de la partie est un niveau, ou null.</summary>
        public Dungeon? Dungeon => Definition is ZoneDefinition z ? _dungeons?.DungeonOfZone(z.Id) : null;

        /// <summary>Force du réveil renforcé de cette session (100 : aucun).</summary>
        public int ErancePercent => _erancePercent;

        /// <summary>V3.21 : annonces nées pendant le dernier tick (ou hors d'un tick), publiées au tick suivant.</summary>
        public IReadOnlyList<DungeonNotice> DungeonNotices { get; private set; } = NoDungeonNotices;

        /// <summary>Le combattant <paramref name="id"/> de la session est-il un piège ?</summary>
        public bool IsTrap(string id) => Zone.Engine.HasCombatant(id) && DungeonValidator.IsTrapTeam(Zone.Engine.View(id).Team);

        /// <summary>
        /// Les pièges de la zone de la partie, dans l'ordre du catalogue. Sans piège dans la zone (les Vallons…) : rien n'est alloué ; sinon,
        /// le même état tout le tick (reconstruit après un changement).
        /// </summary>
        public IReadOnlyList<TrapState> Traps
        {
            get
            {
                if (_dungeons is null || !(Definition is ZoneDefinition zone)) return Array.Empty<TrapState>();
                IReadOnlyList<DungeonTrap> traps = _dungeons.TrapsIn(zone.Id);
                if (traps.Count == 0) return Array.Empty<TrapState>();
                long tick = Zone.Engine.CurrentTick;
                if (_trapsShown != null && _trapsShownTick == tick) return _trapsShown;
                var list = new TrapState[traps.Count];
                for (int i = 0; i < list.Length; i++)
                {
                    DungeonTrap t = traps[i];
                    list[i] = new TrapState(t, _trapLives.TryGetValue(t.Id, out string c) && TrapPresent(c) ? c : null, _disarmed.Contains(t.Id), _noticedTraps.Contains(t.Id));
                }
                _trapsShown = Array.AsReadOnly(list);
                _trapsShownTick = tick;
                return _trapsShown;
            }
        }

        /// <summary>Le combattant du piège est là, ou arrive à ce tick (entré avant le premier tick de la session), et n'est pas parti.</summary>
        private bool TrapPresent(string combatant) =>
            Zone.Engine.HasCombatant(combatant) && Zone.Engine.View(combatant) is CombatantView v && !v.HasLeft
            && (v.IsPresent || (v.ArrivalTick is long t && t >= Zone.Engine.CurrentTick));

        /// <summary>Le combattant du piège <paramref name="t"/> : son modèle porté au niveau du lieu et à la force du réveil, arrivé maintenant.</summary>
        private AssailantSetup TrapSetup(DungeonTrap t, string id)
        {
            AssailantSetup a = t.Template;
            if (Definition?.Scaling is ZoneScaling s)
                a = s.Scale(a, s.BaseLevel, s.CreatureLevel(Definition.MinLevelAt(t.Position), EnteredLevel));
            long percent = TrapPercent;   // V3.24.4 : la force de l'Érance, ou celle de la course héroïque (dégâts : « Ennemis enragés »)
            if (percent > 100) a = ZoneScaling.Strengthen(a, percent);
            return a.Copy(id, null, a.Attacks, a.Health, a.Placement, checked(Zone.Engine.CurrentTick * Zone.Engine.TickMilliseconds), a.Behavior, null, null);
        }

        /// <summary>Fait entrer le piège (identité nouvelle à chaque vie) ; refusé (place prise, file pleine) : réessayé une seconde plus tard.</summary>
        private bool JoinTrap(DungeonTrap t)
        {
            int number = _trapNumbers.TryGetValue(t.Id, out int n) ? n + 1 : 1;
            string id = number == 1 ? t.CombatantId : $"{t.CombatantId}_v{number}";
            while (Zone.Engine.HasCombatant(id)) id = $"{t.CombatantId}_v{number = checked(number + 1)}";
            try
            {
                Zone.Engine.Join(TrapSetup(t, id));
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException)
            {
                _trapRetryTick = checked(Zone.Engine.CurrentTick + Math.Max(1, 1000 / Zone.Engine.TickMilliseconds));
                return false;
            }
            _trapNumbers[t.Id] = number;
            _trapLives[t.Id] = id;
            TrapsChanged();
            return true;
        }

        private void LeaveTrap(DungeonTrap t)
        {
            if (!_trapLives.TryGetValue(t.Id, out string c)) return;
            if (TrapPresent(c))
                try { Zone.Leave(c); }
                catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { return; }
            _trapLives.Remove(t.Id);
            TrapsChanged();
        }

        /// <summary>V3.21, à chaque tick : marée des pièges, pièges remarqués, réveil vaincu ; publie les annonces gardées.</summary>
        private void StepDungeons(List<StoryEvent> story)
        {
            if (_dungeons != null && _host is null && Definition is ZoneDefinition zone)
            {
                TideLevel tide = Tide;
                bool turned = _trapTide != tide;
                _trapTide = tide;
                GroundVector? me = Standing();
                HeroicRule? awake = HeroicRuleNow(HeroicRuleKind.TrapsAwake);   // V3.24.4 : la règle vaut partout tant que la course dure
                foreach (DungeonTrap t in _dungeons.TrapsIn(zone.Id))
                {
                    if (awake != null && _disarmed.Contains(t.Id)) Rearm(t, awake);   // V3.24.4 : « Pièges réveillés »
                    bool wanted = !_disarmed.Contains(t.Id) && (!t.Tide || tide == TideLevel.High);
                    bool here = _trapLives.TryGetValue(t.Id, out string c) && TrapPresent(c);
                    if (wanted && !here && (turned || Zone.Engine.CurrentTick >= _trapRetryTick))
                    {
                        if (JoinTrap(t) && t.Tide && turned) _queuedDungeon.Add(new DungeonNotice(DungeonNoticeKind.TideRose, t.Id, t.Name));
                    }
                    else if (!wanted && here)
                    {
                        LeaveTrap(t);
                        if (t.Tide && turned) _queuedDungeon.Add(new DungeonNotice(DungeonNoticeKind.TideFell, t.Id, t.Name));
                    }
                    if (me is GroundVector p && !_noticedTraps.Contains(t.Id) && Within(p, t.Position, TrapNotice(t)))   // V3.24.4 : « Noir complet »
                    {
                        _noticedTraps.Add(t.Id);
                        TrapsChanged();
                        if (!_disarmed.Contains(t.Id)) _queuedDungeon.Add(new DungeonNotice(DungeonNoticeKind.TrapNoticed, t.Id, t.Clue));
                    }
                }
            }
            if (_chiefsDown.Count > 0)
            {
                if (Dungeon is Dungeon d && Definition?.Id == d.ChiefZone && _chiefsDown.Contains(d.Chief) && EranceRankOf(d) > 0) _eranceRewardPending = true;
                HeroicChiefsDown(story);   // V3.24.4 : pièces d'apparence, course finie
                _chiefsDown.Clear();
            }
            if (_eranceRewardPending) GiveEranceRewards(story);
            if (_queuedDungeon.Count == 0) { DungeonNotices = NoDungeonNotices; return; }
            DungeonNotices = _queuedDungeon.ToArray();
            _queuedDungeon.Clear();
        }

        /// <summary>Le piège <paramref name="trap"/> de la zone, s'il est armé maintenant et qu'on peut le désarmer d'ici (rien ne change).</summary>
        public DungeonRefusal CanDisarm(string trap)
        {
            if (_dungeons?.TrapOf(trap) is not DungeonTrap t || Definition?.Id != t.Zone) return DungeonRefusal.Unknown;
            if (!(Standing() is GroundVector p)) return DungeonRefusal.Unavailable;
            if (_disarmed.Contains(t.Id) || !(_trapLives.TryGetValue(t.Id, out string c) && TrapPresent(c))) return DungeonRefusal.NotArmed;
            if (!Within(p, t.Disarm.Position, checked(DungeonReach + CharacterRadius))) return DungeonRefusal.OutOfReach;
            if (Fighting) return DungeonRefusal.InCombat;
            return DungeonRefusal.None;
        }

        /// <summary>Désarme le piège <paramref name="trap"/> (il quitte la session et reste désarmé tant que l'aventure est ouverte).</summary>
        public DungeonRefusal Disarm(string trap)
        {
            DungeonRefusal refusal = CanDisarm(trap);
            if (refusal != DungeonRefusal.None) return refusal;
            DungeonTrap t = _dungeons!.TrapOf(trap)!;
            string c = _trapLives[t.Id];
            try { Zone.Leave(c); }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { return DungeonRefusal.NotArmed; }   // départ déjà noté ce tick
            _trapLives.Remove(t.Id);
            _disarmed.Add(t.Id);
            _disarmedAt[t.Id] = SectorsTick;   // V3.24.4 : « Pièges réveillés » compte d'ici (tick du monde, gardé d'une session à l'autre)
            _noticedTraps.Add(t.Id);
            TrapsChanged();
            _queuedDungeon.Add(new DungeonNotice(DungeonNoticeKind.TrapDisarmed, t.Id, t.Name));
            return DungeonRefusal.None;
        }

        /// <summary>V3.21 : la porte <paramref name="door"/> de la zone est fermée (la découverte qui l'ouvre n'est pas faite) ; null sinon.</summary>
        public DoorLock? LockedDoor(string door) =>
            Definition is ZoneDefinition zone && _dungeons?.LockOf(zone.Id, door) is DoorLock l && !Discovered(l.Requires) ? l : null;

        // --- Réveil renforcé ---------------------------------------------------------------------------------------------------------

        /// <summary>État du réveil du personnage pour <paramref name="dungeon"/>, ou null (jamais éveillé).</summary>
        public SavedEranceEntry? EranceOf(Dungeon dungeon) => _character.Erance.Of((dungeon ?? throw new ArgumentNullException(nameof(dungeon))).Id);

        /// <summary>Rang du réveil en cours dans <paramref name="dungeon"/> (0 : aucun).</summary>
        public int EranceRankOf(Dungeon dungeon) => EranceOf(dungeon)?.Active ?? 0;

        /// <summary>Le dernier chef du donjon a été vaincu une fois (clé de victoire au registre du monde).</summary>
        public bool ChiefBeaten(Dungeon dungeon) => Registered($"{(dungeon ?? throw new ArgumentNullException(nameof(dungeon))).ChiefZone}/boss/{dungeon.Chief}");

        /// <summary>Jour du monde où un nouveau réveil sera possible (aujourd'hui ou avant : maintenant).</summary>
        public long EranceReadyDay(Dungeon dungeon) =>
            EranceOf(dungeon)?.Day is long day && _dungeons != null ? checked(day + _dungeons.Erance.CooldownDays) : 0;

        /// <summary>Jour du monde maintenant.</summary>
        public long WorldDay => Zone.Clock.At(Zone.WorldTick).Day;

        /// <summary>Le sceau du donjon de la zone, s'il est dans cette zone et à portée du personnage, ou null.</summary>
        public Dungeon? SealInReach
        {
            get
            {
                if (!(Dungeon is Dungeon d) || Definition?.Id != d.SealZone || !(Standing() is GroundVector p)) return null;
                return Within(p, d.Seal, checked(DungeonReach + CharacterRadius)) ? d : null;
            }
        }

        /// <summary>Le réveil du donjon peut-il s'éveiller (au sceau) maintenant ? Rien ne change.</summary>
        public DungeonRefusal CanAwaken()
        {
            if (!(Dungeon is Dungeon d) || _dungeons is null || Definition?.Id != d.SealZone) return DungeonRefusal.Unknown;
            if (!(Standing() is GroundVector)) return DungeonRefusal.Unavailable;
            if (SealInReach is null) return DungeonRefusal.OutOfReach;
            if (!ChiefBeaten(d)) return DungeonRefusal.ChiefStanding;
            if (EranceRankOf(d) > 0) return DungeonRefusal.AlreadyAwake;
            if (HeroicRun?.Dungeon == d.Id) return DungeonRefusal.OtherMode;   // V3.24.4 : deux modes séparés, non cumulables
            if (WorldDay < EranceReadyDay(d)) return DungeonRefusal.TooSoon;
            if (Fighting) return DungeonRefusal.InCombat;
            if (!_character.Erance.RoomFor(d.Id)) return DungeonRefusal.RegistryFull;
            return DungeonRefusal.None;
        }

        /// <summary>
        /// Éveille le réveil renforcé du donjon (rang : un de plus par réveil vaincu, jusqu'au dernier). Il vaut pour les sessions qui
        /// s'ouvrent ensuite (l'aventure rouvre aussitôt celle-ci) ; les pièges désarmés se réarment.
        /// </summary>
        public DungeonRefusal Awaken()
        {
            DungeonRefusal refusal = CanAwaken();
            if (refusal != DungeonRefusal.None) return refusal;
            Dungeon d = Dungeon!;
            int rank = _dungeons!.Erance.RankAfter(EranceOf(d)?.Wins ?? 0);
            _character = _character.WithErance(_character.Erance.WithAwakened(d.Id, rank));
            foreach (DungeonTrap t in _dungeons.Traps.Where(t => d.Zones.Contains(t.Zone))) _disarmed.Remove(t.Id);
            _queuedDungeon.Add(new DungeonNotice(DungeonNoticeKind.Awakened, d.Id, d.Name, rank));
            return DungeonRefusal.None;
        }

        /// <summary>Apaise au sceau le réveil en cours, sans récompense (on pourra l'éveiller de nouveau) ; rien ne change sinon.</summary>
        public DungeonRefusal Calm()
        {
            if (!(Dungeon is Dungeon d) || Definition?.Id != d.SealZone) return DungeonRefusal.Unknown;
            if (!(Standing() is GroundVector)) return DungeonRefusal.Unavailable;
            if (SealInReach is null) return DungeonRefusal.OutOfReach;
            if (EranceRankOf(d) == 0) return DungeonRefusal.AlreadyAwake;
            if (Fighting) return DungeonRefusal.InCombat;
            _character = _character.WithErance(_character.Erance.WithCalmed(d.Id));
            _eranceRewardPending = false;
            _queuedDungeon.Add(new DungeonNotice(DungeonNoticeKind.Calmed, d.Id, d.Name));
            return DungeonRefusal.None;
        }

        /// <summary>Le chef <paramref name="boss"/> de la zone vient de tomber, le personnage présent (appelé par le tick des chefs).</summary>
        internal void ChiefDown(string boss) => _chiefsDown.Add(boss);

        /// <summary>Récompenses du réveil vaincu, en entier ou pas du tout ; sinon elles attendent (annoncé une fois), le réveil reste en cours.</summary>
        private void GiveEranceRewards(List<StoryEvent> story)
        {
            if (!(Dungeon is Dungeon d) || !(EranceOf(d) is SavedEranceEntry e) || e.Active is not int rank) { _eranceRewardPending = false; return; }
            DungeonRewards rewards = e.Wins == 0 ? d.First : d.Again;
            // Déjà refusé : rien de ce qui décide (sac, bourse, registre) n'a changé, et le filet n'est pas échu : on n'essaie pas de nouveau.
            bool probed = ProbeEranceRoom(rewards);
            if (_eranceBlockedProbe != null && probed && Zone.Engine.CurrentTick < _eranceRetryTick && SameProbe(_eranceBlockedProbe)) return;
            Inventory trial = Inventory.Clone();
            bool room = RegistryRoom - 1 >= DeathReserve;
            foreach ((string item, int count) in rewards.Items)
                if (trial.Add(item, count) != InventoryRefusal.None) room = false;
            long money = checked(_character.Money + rewards.Money);
            if (!room || !Coins.IsValid(money))
            {
                if (!_eranceBlockedSaid) _queuedDungeon.Add(new DungeonNotice(DungeonNoticeKind.EranceRewardBlocked, d.Id, d.Name, rank));
                _eranceBlockedSaid = true;
                _eranceBlockedProbe = probed ? (long[])_eranceProbe.Clone() : null;
                _eranceRetryTick = checked(Zone.Engine.CurrentTick + EranceRetryTicks);
                return;
            }
            Inventory.CopyFrom(trial);
            long xp = Math.Min(SaveValidator.MaxXp, checked(_character.Xp + rewards.Xp));
            _character = _character.WithMoney(money).WithXp(xp).WithErance(_character.Erance.WithWon(d.Id, WorldDay));
            if (e.Wins == 0)
            {
                if (Narrative != null) Narrative.Learn(d.EranceFact, story);
                else if (!_pendingFacts.Contains(d.EranceFact)) _pendingFacts.Add(d.EranceFact);
            }
            _eranceRewardPending = false;
            _eranceBlockedSaid = false;
            _eranceBlockedProbe = null;
            _collectionsDirty = true;
            _queuedDungeon.Add(new DungeonNotice(DungeonNoticeKind.EranceWon, d.Id, d.Name, rank));
        }
            /// <summary>
        /// Ce qui décide si les récompenses <paramref name="rewards"/> tiennent : places du sac, piles, nombre et piles de chaque objet donné,
        /// bourse, place au registre ; dans <see cref="_eranceProbe"/>. Faux (rien de sûr) si la récompense a trop d'objets pour la sonde.
        /// </summary>
        private bool ProbeEranceRoom(DungeonRewards rewards)
        {
            if (rewards.Items.Count > MaxRewardItemsProbed) return false;
            Array.Clear(_eranceProbe, 0, _eranceProbe.Length);
            _eranceProbe[0] = Inventory.Capacity;
            _eranceProbe[1] = Inventory.Stacks.Count;
            _eranceProbe[2] = _character.Money;
            _eranceProbe[3] = RegistryRoom;
            for (int i = 0; i < rewards.Items.Count; i++)
            {
                string item = rewards.Items[i].Item;
                long count = 0, stacks = 0;
                foreach (ItemStack st in Inventory.Stacks)
                    if (st.Item == item) { count = checked(count + st.Count); stacks++; }
                _eranceProbe[EranceProbeFixed + 2 * i] = count;
                _eranceProbe[EranceProbeFixed + 2 * i + 1] = stacks;
            }
            return true;
        }

        private bool SameProbe(long[] before)
        {
            for (int i = 0; i < before.Length; i++)
                if (before[i] != _eranceProbe[i]) return false;
            return true;
        }
}
}
