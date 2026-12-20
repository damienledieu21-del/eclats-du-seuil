using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Collections;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;

namespace EdS.Data.Dungeons
{
    /// <summary>V3.21 : genre d'un piège de donjon (l'affichage et les textes ; la mécanique est celle de son combattant).</summary>
    public enum TrapKind
    {
        /// <summary>Dalles à pointes : cercle autour du mécanisme, qui fait saigner.</summary>
        Spikes = 0,

        /// <summary>Fléchettes tirées d'une fente du mur : bande vers la cible.</summary>
        Darts = 1,

        /// <summary>Chute de pierres d'une voûte fendue : cercle qui étourdit un instant.</summary>
        Rocks = 2,

        /// <summary>Bouche de gaz : zone persistante qui brûle la gorge.</summary>
        Gas = 3,

        /// <summary>Lames qui balaient le couloir : cône.</summary>
        Blades = 4,

        /// <summary>Marée qui monte dans les grottes noyées : zone persistante d'eau froide, à marée haute seulement.</summary>
        Tide = 5,
    }

    /// <summary>V3.21 : comment on désarme un piège : une action sur le mécanisme, ou un levier à part.</summary>
    public enum DisarmKind
    {
        Action = 0,
        Lever = 1,
    }

    /// <summary>V3.21 : récompenses d'un réveil renforcé vaincu (objets, or en sous, expérience), données en entier ou pas du tout.</summary>
    public sealed class DungeonRewards
    {
        public IReadOnlyList<(string Item, int Count)> Items { get; }
        public long Money { get; }
        public long Xp { get; }

        internal DungeonRewards(IEnumerable<(string, int)> items, long money, long xp)
        {
            Items = Frozen.List(items, nameof(items));
            Money = money;
            Xp = xp;
        }
    }

    /// <summary>
    /// V3.21 : un donjon des Vallons (ses niveaux, son dernier chef) et son réveil renforcé (l'Érance, H4 du cadrage) :
    /// le sceau où il s'éveille, les récompenses du premier réveil vaincu et des suivants.
    /// </summary>
    public sealed class Dungeon
    {
        public string Id { get; }
        public string Name { get; }
        public IReadOnlyList<string> Zones { get; }
        public string ChiefZone { get; }
        public string Chief { get; }

        /// <summary>Fait de la première victoire sur le dernier chef : condition du réveil.</summary>
        public string ChiefFact { get; }

        public string SealZone { get; }
        public GroundVector Seal { get; }
        public DungeonRewards First { get; }
        public DungeonRewards Again { get; }

        /// <summary>Fait appris à la première victoire sur le réveil renforcé (« fact.erance.chapelle.vaincue »).</summary>
        public string EranceFact => "fact.erance." + Id + ".vaincue";

        /// <summary>V3.24.4 (version 2) : le mode héroïque de ce donjon (sa règle propre, sa pierre, ses paliers de temps), ou null : pas d'Héroïque.</summary>
        public DungeonHeroic? Heroic { get; }

        /// <summary>V3.24.4 : fait appris à la première course héroïque finie (« fact.heroique.chapelle.vaincu »).</summary>
        public string HeroicFact => "fact.heroique." + Id + ".vaincu";

        /// <summary>V3.24.4 : fait appris la première fois que le chef <paramref name="chief"/> tombe pendant une course héroïque (sa pièce d'apparence).</summary>
        public string HeroicChiefFact(string chief) => "fact.heroique." + Id + ".chef." + (chief ?? throw new ArgumentNullException(nameof(chief)));

        /// <summary>V3.24.4 : fait du palier de temps <paramref name="tier"/> atteint (« fact.heroique.chapelle.or ») ; un palier donne aussi ceux du dessous.</summary>
        public string HeroicTierFact(HeroicTier tier) => tier == HeroicTier.None
            ? throw new ArgumentOutOfRangeException(nameof(tier))
            : "fact.heroique." + Id + "." + DungeonValidator.TierNames[(int)tier - 1];

        internal Dungeon(string id, string name, IEnumerable<string> zones, string chiefZone, string chief, string chiefFact, string sealZone, GroundVector seal,
            DungeonRewards first, DungeonRewards again, DungeonHeroic? heroic = null)
        {
            Id = id;
            Name = name;
            Zones = Frozen.List(zones, nameof(zones));
            ChiefZone = chiefZone;
            Chief = chief;
            ChiefFact = chiefFact;
            SealZone = sealZone;
            Seal = seal;
            First = first;
            Again = again;
            Heroic = heroic;
        }
    }

    /// <summary>V3.24.4 : palier de temps d'une course héroïque (le meilleur atteint), du plus lent au plus rapide.</summary>
    public enum HeroicTier
    {
        None = 0,
        Bronze = 1,
        Silver = 2,
        Gold = 3,
    }

    /// <summary>
    /// V3.24.4 : genre d'une règle de l'Héroïque (« la règle en plus ») : elle ne touche que ce qui existe déjà (soins hors du moteur, force des
    /// créatures donnée à la zone, pièges du monde, attention aux pièges, places de la troupe), jamais le moteur de combat.
    /// </summary>
    public enum HeroicRuleKind
    {
        /// <summary>« Sans soins » : ni potion, ni plat, ni repos hors combat dans le donjon.</summary>
        NoHeal = 0,

        /// <summary>« Ennemis enragés » : dégâts bruts des créatures, des chefs et des pièges du donjon portés à <see cref="HeroicRule.DamagePercent"/> % en plus.</summary>
        Enraged = 1,

        /// <summary>« Pièges réveillés » : un piège désarmé se réarme après <see cref="HeroicRule.RearmSeconds"/> s.</summary>
        TrapsAwake = 2,

        /// <summary>« Noir complet » : on ne remarque un piège qu'à <see cref="HeroicRule.NoticePercent"/> % de sa distance d'attention ; l'écran s'assombrit.</summary>
        Darkness = 3,

        /// <summary>« Un seul compagnon » : seul le premier compagnon de la troupe entre dans le donjon.</summary>
        OneCompanion = 4,
    }

    /// <summary>V3.24.4 : une règle de l'Héroïque, telle que l'écrivent les données (identifiant, genre, nom et texte, réglage de son genre).</summary>
    public sealed class HeroicRule
    {
        public string Id { get; }
        public HeroicRuleKind Kind { get; }
        public string Name { get; }
        public string Text { get; }

        /// <summary>« Ennemis enragés » : dégâts bruts en pour cent (au-dessus de 100) ; 100 pour les autres genres.</summary>
        public int DamagePercent { get; }

        /// <summary>« Pièges réveillés » : secondes avant qu'un piège désarmé se réarme ; 0 pour les autres genres.</summary>
        public int RearmSeconds { get; }

        /// <summary>« Noir complet » : distance d'attention des pièges en pour cent (au-dessous de 100) ; 100 pour les autres genres.</summary>
        public int NoticePercent { get; }

        internal HeroicRule(string id, HeroicRuleKind kind, string name, string text, int damagePercent, int rearmSeconds, int noticePercent)
        {
            Id = id;
            Kind = kind;
            Name = name;
            Text = text;
            DamagePercent = damagePercent;
            RearmSeconds = rearmSeconds;
            NoticePercent = noticePercent;
        }
    }

    /// <summary>
    /// V3.24.4 : les règles communes de l'Héroïque : force (pour cent des PV et des dégâts bruts, comme l'Érance, à son propre taux), les règles
    /// possibles, et celles que peut tirer la semaine du monde.
    /// </summary>
    public sealed class HeroicRules
    {
        public int Percent { get; }
        public IReadOnlyList<HeroicRule> Rules { get; }

        /// <summary>Les règles que la semaine peut tirer, dans l'ordre des données (au moins deux).</summary>
        public IReadOnlyList<string> Week { get; }

        internal HeroicRules(int percent, IEnumerable<HeroicRule> rules, IEnumerable<string> week)
        {
            Percent = percent;
            Rules = Frozen.List(rules, nameof(rules));
            Week = Frozen.List(week, nameof(week));
        }

        public HeroicRule? RuleOf(string id) => Rules.FirstOrDefault(r => r.Id == id);
    }

    /// <summary>
    /// V3.24.4 : l'Héroïque d'un donjon : sa règle propre (son identité), la pierre de l'Héroïque à côté du sceau (où l'on lance et abandonne une
    /// course), et les temps (secondes) des trois paliers : bronze, argent, or (de plus en plus courts).
    /// </summary>
    public sealed class DungeonHeroic
    {
        public string Rule { get; }
        public GroundVector Stone { get; }

        /// <summary>Temps des paliers en secondes : bronze, argent, or (décroissants).</summary>
        public IReadOnlyList<int> TierSeconds { get; }

        internal DungeonHeroic(string rule, GroundVector stone, IEnumerable<int> tierSeconds)
        {
            Rule = rule;
            Stone = stone;
            TierSeconds = Frozen.List(tierSeconds, nameof(tierSeconds));
        }

        /// <summary>Temps du palier <paramref name="tier"/> en millisecondes.</summary>
        public long TierMs(HeroicTier tier) => tier == HeroicTier.None ? throw new ArgumentOutOfRangeException(nameof(tier)) : checked(TierSeconds[(int)tier - 1] * 1000L);

        /// <summary>Le meilleur palier atteint par une course de <paramref name="ms"/> millisecondes (au plus le temps du palier : atteint).</summary>
        public HeroicTier TierOf(long ms)
        {
            if (ms < 0) throw new ArgumentOutOfRangeException(nameof(ms));
            for (HeroicTier t = HeroicTier.Gold; t >= HeroicTier.Bronze; t--)
                if (ms <= TierMs(t)) return t;
            return HeroicTier.None;
        }
    }

    /// <summary>V3.21 : désarmement d'un piège : sur le mécanisme (action) ou par un levier, à sa place.</summary>
    public sealed class TrapDisarm
    {
        public DisarmKind Kind { get; }
        public GroundVector Position { get; }
        public string Name { get; }

        internal TrapDisarm(DisarmKind kind, GroundVector position, string name)
        {
            Kind = kind;
            Position = position;
            Name = name;
        }
    }

    /// <summary>
    /// V3.21 : un piège de donjon. C'est un combattant du moteur, sans rien de nouveau : un assaillant immortel de l'équipe
    /// <see cref="DungeonValidator.TrapTeam"/>, qui ne bouge pas et frappe par des attaques annoncées au sol (cercle, bande, cône, zone
    /// persistante) : visible à l'annonce, évitable (le validateur du moteur le prouve), aux dégâts fixés par les données et portés au niveau du
    /// lieu comme ceux des créatures. Le monde le fait entrer dans la session de sa zone (<see cref="CombatantId"/>), et sortir quand on le
    /// désarme (ou, pour la marée, à marée basse).
    /// </summary>
    public sealed class DungeonTrap
    {
        public string Id { get; }
        public string Zone { get; }
        public TrapKind Kind { get; }
        public string Name { get; }
        public string Clue { get; }

        /// <summary>Distance (m, de centre à centre) en deçà de laquelle on le remarque (indice, mécanisme montré).</summary>
        public Fixed Notice { get; }

        /// <summary>Le combattant du piège, tel que l'écrit son scénario (niveau de base de la zone).</summary>
        public AssailantSetup Template { get; }

        public TrapDisarm Disarm { get; }

        /// <summary>Marée : là seulement quand la marée est haute.</summary>
        public bool Tide { get; }

        /// <summary>Portée de son danger depuis son centre (m) : la plus grande de ses formes.</summary>
        public Fixed Reach { get; }

        public GroundVector Position => Template.Placement!.Position;

        /// <summary>Identifiant du combattant de sa première vie (« piege_dalles_de_l_ossuaire »).</summary>
        public string CombatantId => Template.Id;

        internal DungeonTrap(string id, string zone, TrapKind kind, string name, string clue, Fixed notice, AssailantSetup template, TrapDisarm disarm, bool tide, Fixed reach)
        {
            Id = id;
            Zone = zone;
            Kind = kind;
            Name = name;
            Clue = clue;
            Notice = notice;
            Template = template;
            Disarm = disarm;
            Tide = tide;
            Reach = reach;
        }

        public static string KindId(TrapKind kind) => DungeonValidator.TrapKinds[(int)kind];
    }

    /// <summary>V3.21 : une porte fermée tant qu'une découverte n'est pas faite (raccourci, salle secrète ouverts par une énigme).</summary>
    public sealed class DoorLock
    {
        public string Zone { get; }
        public string Door { get; }
        public string Requires { get; }
        public string Text { get; }

        internal DoorLock(string zone, string door, string requires, string text)
        {
            Zone = zone;
            Door = door;
            Requires = requires;
            Text = text;
        }
    }

    /// <summary>
    /// V3.21 : règles du réveil renforcé : force de chaque rang (pour cent des PV et des dégâts bruts des créatures, des chefs et des pièges ;
    /// le rang 1 au premier réveil, puis un rang de plus par réveil vaincu, jusqu'au dernier) et jours du monde à attendre après un réveil
    /// vaincu avant le suivant.
    /// </summary>
    public sealed class EranceRules
    {
        public IReadOnlyList<int> Percents { get; }
        public int CooldownDays { get; }
        public int MaxRank => Percents.Count;

        internal EranceRules(IEnumerable<int> percents, int cooldownDays)
        {
            Percents = Frozen.List(percents, nameof(percents));
            CooldownDays = cooldownDays;
        }

        /// <summary>Rang du prochain réveil après <paramref name="wins"/> réveils vaincus (de 1 à <see cref="MaxRank"/>).</summary>
        public int RankAfter(int wins) => Math.Min(MaxRank, Math.Max(0, wins) + 1);

        /// <summary>Force du rang <paramref name="rank"/> (ramené dans [1, <see cref="MaxRank"/>]), en pour cent.</summary>
        public int PercentOf(int rank) => Percents[Math.Min(MaxRank, Math.Max(1, rank)) - 1];
    }

    /// <summary>V3.21 : le catalogue des donjons validé (<see cref="DungeonValidator"/>) : donjons et réveil renforcé, pièges, portes fermées.</summary>
    public sealed class DungeonBook
    {
        public int SchemaVersion { get; }
        public string ContentVersion { get; }
        public EranceRules Erance { get; }

        /// <summary>V3.24.4 (version 2) : règles communes de l'Héroïque, ou null (catalogue en version 1, ou sans Héroïque).</summary>
        public HeroicRules? Heroic { get; }

        public IReadOnlyList<Dungeon> Dungeons { get; }
        public IReadOnlyList<DungeonTrap> Traps { get; }
        public IReadOnlyList<DoorLock> Locks { get; }

        internal DungeonBook(int schemaVersion, string contentVersion, EranceRules erance, IEnumerable<Dungeon> dungeons, IEnumerable<DungeonTrap> traps, IEnumerable<DoorLock> locks,
            HeroicRules? heroic = null)
        {
            SchemaVersion = schemaVersion;
            ContentVersion = contentVersion;
            Erance = erance;
            Heroic = heroic;
            Dungeons = Frozen.List(dungeons, nameof(dungeons));
            Traps = Frozen.List(traps, nameof(traps));
            Locks = Frozen.List(locks, nameof(locks));
            // Relecture indépendante de la PR #368 : les pièges d'une zone sont demandés plusieurs fois par image ; rangés une fois ici.
            foreach (IGrouping<string, DungeonTrap> g in Traps.GroupBy(t => t.Zone, StringComparer.Ordinal))
                _trapsByZone[g.Key] = g.ToList().AsReadOnly();
            foreach (Dungeon d in Dungeons)
                foreach (string z in d.Zones)
                    if (!_dungeonByZone.ContainsKey(z)) _dungeonByZone[z] = d;
        }

        private readonly Dictionary<string, IReadOnlyList<DungeonTrap>> _trapsByZone = new Dictionary<string, IReadOnlyList<DungeonTrap>>(StringComparer.Ordinal);
        private readonly Dictionary<string, Dungeon> _dungeonByZone = new Dictionary<string, Dungeon>(StringComparer.Ordinal);
        private static readonly DungeonTrap[] NoTraps = new DungeonTrap[0];

        public Dungeon? DungeonOf(string id) => Dungeons.FirstOrDefault(d => d.Id == id);

        /// <summary>Le donjon dont <paramref name="zone"/> est un niveau, ou null.</summary>
        public Dungeon? DungeonOfZone(string zone) => zone != null && _dungeonByZone.TryGetValue(zone, out Dungeon d) ? d : null;

        /// <summary>Les pièges de <paramref name="zone"/>, dans l'ordre du catalogue (sans allocation : liste rangée à la construction).</summary>
        public IReadOnlyList<DungeonTrap> TrapsIn(string zone) => zone != null && _trapsByZone.TryGetValue(zone, out IReadOnlyList<DungeonTrap> list) ? list : NoTraps;

        public DungeonTrap? TrapOf(string id) => Traps.FirstOrDefault(t => t.Id == id);

        public DoorLock? LockOf(string zone, string door) => Locks.FirstOrDefault(l => l.Zone == zone && l.Door == door);
    }

    public sealed class DungeonLoadResult
    {
        public Validation.ValidationReport Report { get; }
        public DungeonBook? Book { get; }
        public bool IsValid => Book != null;

        internal DungeonLoadResult(Validation.ValidationReport report, DungeonBook? book)
        {
            Report = report;
            Book = book;
        }
    }
}
