using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Collections;
using EdS.Domain.Combat;
using EdS.Domain.Stats;

namespace EdS.Data.Items
{
    /// <summary>V3.20 (forge poussée) : un objet et sa quantité (matériau d'un palier d'amélioration).</summary>
    public sealed class ItemCount
    {
        public string Item { get; }
        public int Count { get; }

        internal ItemCount(string item, int count)
        {
            Item = item;
            Count = count;
        }
    }

    /// <summary>
    /// V3.20 (forge poussée) : un palier d'amélioration (+1 à +10) : chance de réussite de base, gain (part du bonus de base de l'objet,
    /// en pour cent), prix en cuivre pour un objet de niveau 1, niveaux perdus sur un échec (décision de Damien du 29 octobre 2026 : « au-delà
    /// de +7, un échec fait perdre un niveau » ; un échec ne casse jamais rien) et matériaux. Immuable.
    /// </summary>
    public sealed class UpgradeLevel
    {
        /// <summary>Niveau atteint par ce palier (1 pour +1).</summary>
        public int Level { get; }

        public int ChancePercent { get; }
        public int GainPercent { get; }
        public long Money { get; }
        public int FailLoses { get; }
        public IReadOnlyList<ItemCount> Materials { get; }

        internal UpgradeLevel(int level, int chancePercent, int gainPercent, long money, int failLoses, IEnumerable<ItemCount> materials)
        {
            Level = level;
            ChancePercent = chancePercent;
            GainPercent = gainPercent;
            Money = money;
            FailLoses = failLoses;
            Materials = Frozen.List(materials, nameof(materials));
        }
    }

    /// <summary>V3.20 : un objet qui fait monter la chance d'une amélioration (pour cent par exemplaire, exemplaires au plus par tentative).</summary>
    public sealed class UpgradeAid
    {
        public string Item { get; }
        public int ChancePercent { get; }
        public int Max { get; }

        internal UpgradeAid(string item, int chancePercent, int max)
        {
            Item = item;
            ChancePercent = chancePercent;
            Max = max;
        }
    }

    /// <summary>V3.20 : une pierre à sertir : l'objet (un matériau), son bonus aux statistiques, les sortes de place qui la prennent, le prix pour la retirer intacte.</summary>
    public sealed class GemDefinition
    {
        public string Item { get; }
        public GearBonus Bonus { get; }

        /// <summary>Sortes de place qui la reçoivent ; vide : toutes celles du combat.</summary>
        public IReadOnlyList<string> Slots { get; }

        public long RemoveMoney { get; }

        internal GemDefinition(string item, GearBonus bonus, IEnumerable<string> slots, long removeMoney)
        {
            Item = item;
            Bonus = bonus;
            Slots = Frozen.List(slots, nameof(slots));
            RemoveMoney = removeMoney;
        }

        /// <summary>Peut-elle être sertie sur un objet de la sorte de place <paramref name="kind"/> ?</summary>
        public bool FitsKind(string? kind) => Slots.Count == 0 || (kind != null && Slots.Contains(kind));
    }

    /// <summary>
    /// V3.20 : une rune : l'objet de la rune (un matériau, consommé à la gravure), le texte montré au joueur et l'effet de combat qu'elle
    /// donne gravée sur une pièce portée (source : l'identifiant de l'objet de la rune). Effets bornés par <c>combat.equipment</c> des règles,
    /// comme ceux des objets nommés : aucun changement du moteur.
    /// </summary>
    public sealed class RuneDefinition
    {
        public string Item { get; }
        public string Text { get; }
        public EquipmentEffect Effect { get; }

        internal RuneDefinition(string item, string text, EquipmentEffect effect)
        {
            Item = item;
            Text = text;
            Effect = effect;
        }
    }

    /// <summary>V3.20 : un accord de runes : quand toutes ses runes sont actives ensemble, un effet en plus (source « set.accord_… »).</summary>
    public sealed class RuneAccord
    {
        public string Id { get; }
        public string Name { get; }
        public IReadOnlyList<string> Runes { get; }
        public string Text { get; }
        public EquipmentEffect Effect { get; }

        internal RuneAccord(string id, string name, IEnumerable<string> runes, string text, EquipmentEffect effect)
        {
            Id = id;
            Name = name;
            Runes = Frozen.List(runes, nameof(runes));
            Text = text;
            Effect = effect;
        }
    }

    /// <summary>V3.20 : l'arme légendaire d'une classe (quête de forge des Vallons).</summary>
    public sealed class LegendaryWeapon
    {
        public string Class { get; }
        public string Item { get; }

        internal LegendaryWeapon(string @class, string item)
        {
            Class = @class;
            Item = item;
        }
    }

    /// <summary>
    /// V3.20 (forge poussée, chantier 28 du plan jusqu'à l'alpha ; décision de Damien du 29 octobre 2026 : « amélioration +1 à +10, un échec ne
    /// casse rien, au-delà de +7 un échec fait perdre un niveau, des ressources font monter la chance de 30 % de base jusqu'à 100 % ») :
    /// règles validées et immuables de la forge poussée du catalogue des objets (version 9) : améliorations, emplacements et pierres à
    /// sertir, runes et leurs accords, armes légendaires. <see cref="None"/> : un catalogue sans forge poussée (rien ne s'améliore).
    /// </summary>
    public sealed class ForgeRules
    {
        /// <summary>Aucune forge poussée : aucun palier, aucun emplacement, aucune pierre, aucune rune.</summary>
        public static ForgeRules None { get; } = new ForgeRules(Array.Empty<string>(), 0, 0, Array.Empty<UpgradeLevel>(), Array.Empty<UpgradeAid>(),
            new int[ItemValidator.RarityCount], 0, 0, 0, Array.Empty<GemDefinition>(), Array.Empty<string>(), 0, 0, Array.Empty<RuneDefinition>(),
            Array.Empty<RuneAccord>(), Array.Empty<LegendaryWeapon>());

        /// <summary>Lieux où l'on fait améliorer et sertir (la forge de Maëlle, sa forge couverte comprise).</summary>
        public IReadOnlyList<string> Places { get; }

        public int MoneyPerLevelPercent { get; }
        public int FailRefundPercent { get; }

        /// <summary>Paliers, dans l'ordre : <c>Levels[0]</c> mène à +1.</summary>
        public IReadOnlyList<UpgradeLevel> Levels { get; }

        /// <summary>Niveau d'amélioration le plus haut (+10 livré ; 0 sans forge poussée).</summary>
        public int MaxLevel => Levels.Count;

        public IReadOnlyList<UpgradeAid> Aids { get; }

        /// <summary>Emplacements de pierres par rareté (indice : <see cref="ItemRarity"/>).</summary>
        public IReadOnlyList<int> RaritySockets { get; }

        public int MasterworkSockets { get; }
        public int MaxSockets { get; }

        /// <summary>Prix de la pose d'une pierre, en cuivre.</summary>
        public long SocketMoney { get; }

        public IReadOnlyList<GemDefinition> Gems { get; }

        /// <summary>Lieux où l'on grave une rune (chez le graveur des hautes pierres, au cœur du Seuil).</summary>
        public IReadOnlyList<string> RunePlaces { get; }

        /// <summary>Prix d'une gravure, en cuivre.</summary>
        public long RuneMoney { get; }

        /// <summary>Runes actives au plus sur tout l'équipement porté (les suivantes, dans l'ordre des places, restent sans effet).</summary>
        public int MaxActiveRunes { get; }

        public IReadOnlyList<RuneDefinition> Runes { get; }
        public IReadOnlyList<RuneAccord> Accords { get; }
        public IReadOnlyList<LegendaryWeapon> Legendaries { get; }

        private readonly Dictionary<string, GemDefinition> _gems;
        private readonly Dictionary<string, RuneDefinition> _runes;
        private readonly Dictionary<string, UpgradeAid> _aids;

        internal ForgeRules(IEnumerable<string> places, int moneyPerLevelPercent, int failRefundPercent, IEnumerable<UpgradeLevel> levels, IEnumerable<UpgradeAid> aids,
            IEnumerable<int> raritySockets, int masterworkSockets, int maxSockets, long socketMoney, IEnumerable<GemDefinition> gems, IEnumerable<string> runePlaces,
            long runeMoney, int maxActiveRunes, IEnumerable<RuneDefinition> runes, IEnumerable<RuneAccord> accords, IEnumerable<LegendaryWeapon> legendaries)
        {
            Places = Frozen.List(places, nameof(places));
            MoneyPerLevelPercent = moneyPerLevelPercent;
            FailRefundPercent = failRefundPercent;
            Levels = Frozen.List(levels, nameof(levels));
            Aids = Frozen.List(aids, nameof(aids));
            RaritySockets = Frozen.List(raritySockets, nameof(raritySockets));
            MasterworkSockets = masterworkSockets;
            MaxSockets = maxSockets;
            SocketMoney = socketMoney;
            Gems = Frozen.List(gems, nameof(gems));
            RunePlaces = Frozen.List(runePlaces, nameof(runePlaces));
            RuneMoney = runeMoney;
            MaxActiveRunes = maxActiveRunes;
            Runes = Frozen.List(runes, nameof(runes));
            Accords = Frozen.List(accords, nameof(accords));
            Legendaries = Frozen.List(legendaries, nameof(legendaries));
            _gems = Gems.ToDictionary(g => g.Item, StringComparer.Ordinal);
            _runes = Runes.ToDictionary(r => r.Item, StringComparer.Ordinal);
            _aids = Aids.ToDictionary(a => a.Item, StringComparer.Ordinal);
        }

        public bool TryGetGem(string? item, out GemDefinition gem) => _gems.TryGetValue(item ?? string.Empty, out gem!);

        public bool TryGetRune(string? item, out RuneDefinition rune) => _runes.TryGetValue(item ?? string.Empty, out rune!);

        public bool TryGetAid(string? item, out UpgradeAid aid) => _aids.TryGetValue(item ?? string.Empty, out aid!);

        /// <summary>Palier qui mène au niveau <paramref name="level"/> (1 à <see cref="MaxLevel"/>).</summary>
        public UpgradeLevel Level(int level) =>
            level >= 1 && level <= MaxLevel ? Levels[level - 1] : throw new ArgumentOutOfRangeException(nameof(level), level, $"Palier de 1 à {MaxLevel}.");

        /// <summary>
        /// Prix en cuivre du palier <paramref name="level"/> pour un objet de niveau requis <paramref name="requiredLevel"/> :
        /// <c>⌈money × (100 + moneyPerLevelPercent × (niveau − 1)) / 100⌉</c>. Arithmétique vérifiée.
        /// </summary>
        public long UpgradeMoney(int level, int requiredLevel)
        {
            UpgradeLevel l = Level(level);
            long factor = checked(100L + MoneyPerLevelPercent * (long)Math.Max(0, requiredLevel - 1));
            long numerator = checked(l.Money * factor);
            return numerator / 100 + (numerator % 100 == 0 ? 0 : 1);
        }

        /// <summary>Arme légendaire de la classe <paramref name="classId"/>, ou null.</summary>
        public string? LegendaryOf(string? classId) => Legendaries.FirstOrDefault(l => l.Class == classId)?.Item;
    }
}
