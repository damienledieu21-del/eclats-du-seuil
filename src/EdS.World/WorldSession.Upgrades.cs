using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EdS.Data.Items;
using EdS.Data.Saves;
using EdS.Simulation.Randomness;

namespace EdS.World
{
    /// <summary>V3.20 (forge poussée) : motif d'un refus de la forge poussée (rien n'a changé : ni la bourse, ni le sac, ni la pièce).</summary>
    public enum ForgeRefusal
    {
        None = 0,

        /// <summary>Pas au bon lieu (la forge de Maëlle pour améliorer et sertir ; les hautes pierres ou le cœur du Seuil pour graver).</summary>
        NotHere = 1,

        /// <summary>En plein combat : on forge hors combat.</summary>
        InCombat = 2,

        /// <summary>Aucune pièce à cette place (ou pierre absente à cet emplacement).</summary>
        NothingThere = 3,

        /// <summary>La pièce ne se forge pas (hors des places du combat : l'Éclat du Seuil, l'outil de métier, un matériau).</summary>
        NotForgeable = 4,

        /// <summary>La pièce est déjà au plus haut palier (+10).</summary>
        MaxLevel = 5,

        /// <summary>La bourse ne couvre pas le prix.</summary>
        NotEnoughMoney = 6,

        /// <summary>Il manque des matériaux, une pierre, une rune ou les aides demandées.</summary>
        MissingMaterials = 7,

        /// <summary>Aide inconnue, ou au-delà des exemplaires admis.</summary>
        BadAid = 8,

        /// <summary>
        /// Un échec ferait perdre un niveau (au-delà de +7) et le joueur ne l'a pas accepté : jamais de perte sans avertissement (rien ne change ;
        /// redemander avec l'acceptation).
        /// </summary>
        RiskNotAccepted = 9,

        /// <summary>Aucun emplacement libre sur la pièce.</summary>
        NoSocket = 10,

        /// <summary>Cet objet n'est pas une pierre à sertir, ou elle ne va pas à cette sorte de pièce.</summary>
        GemDoesNotFit = 11,

        /// <summary>Plus de place dans le sac pour la pierre retirée.</summary>
        BagFull = 12,

        /// <summary>La pièce ne prend pas de rune (place sans effets), ou cet objet n'est pas une rune.</summary>
        NoRuneSlot = 13,

        /// <summary>
        /// La pièce porte déjà une rune et le joueur n'a pas accepté qu'elle soit effacée (jamais de perte sans avertissement ; rien ne change).
        /// </summary>
        ReplaceNotAccepted = 14,

        /// <summary>La pièce ne porte pas de rune à effacer.</summary>
        NoRuneThere = 15,
    }

    /// <summary>V3.20 : ce que coûterait et risquerait la prochaine amélioration d'une pièce (aides comprises), sans rien changer.</summary>
    public sealed class UpgradePlan
    {
        /// <summary>Niveau actuel et niveau visé (actuel + 1).</summary>
        public int From { get; }
        public int To { get; }

        /// <summary>Chance de réussite, aides comprises (au plus 100 %), et chance de base du palier.</summary>
        public int ChancePercent { get; }
        public int BaseChancePercent { get; }

        public long Money { get; }

        /// <summary>Matériaux du palier, avec ce que le sac en a (copies de base).</summary>
        public IReadOnlyList<(string Item, int Count, int Have)> Materials { get; }

        /// <summary>Aides demandées (exemplaires), avec ce que le sac en a.</summary>
        public IReadOnlyList<(string Item, int Count, int Have)> Aids { get; }

        /// <summary>Niveau où retomberait la pièce sur un échec (le même s'il n'y a rien à perdre).</summary>
        public int OnFailure { get; }

        /// <summary>Un échec ferait perdre un niveau (et la chance n'est pas de 100 %).</summary>
        public bool Risky => OnFailure < From && ChancePercent < 100;

        /// <summary>Matériaux rendus sur un échec (arrondi vers le bas).</summary>
        public IReadOnlyList<(string Item, int Count)> Refund { get; }

        internal UpgradePlan(int from, int chance, int baseChance, long money, IReadOnlyList<(string, int, int)> materials, IReadOnlyList<(string, int, int)> aids,
            int onFailure, IReadOnlyList<(string, int)> refund)
        {
            From = from;
            To = from + 1;
            ChancePercent = chance;
            BaseChancePercent = baseChance;
            Money = money;
            Materials = materials;
            Aids = aids;
            OnFailure = onFailure;
            Refund = refund;
        }
    }

    /// <summary>
    /// V3.20 : une entrée du journal de la forge (la session) : la clé du tirage et son résultat, pour retrouver et rejouer chaque tirage
    /// (déterminisme : la même clé donne toujours le même tirage).
    /// </summary>
    public sealed class ForgeLogEntry
    {
        public string Key { get; }
        public string Item { get; }
        public int From { get; }
        public int To { get; }
        public int ChancePercent { get; }

        /// <summary>Tirage de 0 à 99 : réussite s'il est sous la chance.</summary>
        public int Roll { get; }

        public bool Success => Roll < ChancePercent;

        internal ForgeLogEntry(string key, string item, int from, int to, int chance, int roll)
        {
            Key = key;
            Item = item;
            From = from;
            To = to;
            ChancePercent = chance;
            Roll = roll;
        }

        public override string ToString() =>
            string.Format(CultureInfo.InvariantCulture, "{0} {1} +{2}→+{3} tirage {4} chance {5}", Key, Item, From, To, Roll, ChancePercent);
    }

    /// <summary>
    /// V3.20 (forge poussée, chantier 28 du plan jusqu'à l'alpha) : améliorer une pièce de +1 à +10, sertir et retirer des pierres, graver et
    /// effacer une rune, hors du moteur de combat (comme l'usure et la réparation : le travail prend effet à la prochaine entrée dans une zone,
    /// le combat en cours garde l'équipement d'entrée). Chaque opération est atomique : la bourse, le sac et la pièce changent ensemble, ou
    /// rien (refus <see cref="ForgeRefusal"/>). Une pièce se désigne par sa place portée (<c>slot</c>) ou, slot null, par sa place dans le
    /// sac. <b>Améliorer</b> (décision de Damien du 29 octobre 2026) : un échec ne casse rien ; au-delà de +7 un échec fait perdre un niveau,
    /// et seulement si le joueur l'a accepté (<see cref="ForgeRefusal.RiskNotAccepted"/> sinon) ; des aides montent la chance jusqu'à 100 %.
    /// Le tirage se fait par <see cref="Pcg32"/> sur une clé stable (personnage, objet, niveau, jour du monde, compteur des tirages de
    /// l'atelier gardé dans la sauvegarde), comme la qualité d'une fabrication, et entre au journal de la forge (<see cref="ForgeLog"/>).
    /// </summary>
    public sealed partial class WorldSession
    {
        /// <summary>Entrées du journal de la forge gardées au plus (les plus anciennes partent).</summary>
        public const int MaxForgeLog = 64;

        private readonly List<ForgeLogEntry> _forgeLog = new List<ForgeLogEntry>();

        /// <summary>V3.20 : tirages des améliorations de cette session, du plus ancien au plus récent (au plus <see cref="MaxForgeLog"/>).</summary>
        public IReadOnlyList<ForgeLogEntry> ForgeLog => _forgeLog.AsReadOnly();

        /// <summary>
        /// V3.20 (revue Codex de la PR #367) : l'instance travaillée par la dernière opération réussie de la forge poussée (amélioration, pierre
        /// sertie ou retirée, rune gravée ou effacée), telle qu'elle est maintenant dans l'inventaire ; null avant la première. L'écran la suit par
        /// son identité (<see cref="Inventory.Locate"/>) : jamais un autre exemplaire du même objet, même quand des places du sac ont bougé.
        /// </summary>
        public ItemStack? LastWorked { get; private set; }

        /// <summary>V3.20 : règles de la forge poussée du catalogue.</summary>
        public ForgeRules Forge => _items.Forge;

        /// <summary>V3.20 : clé du tirage d'une amélioration (<c>bastion/upgrade/item.epee_de_garde/7/day/3/12</c>).</summary>
        public static string UpgradeKey(string character, string item, int from, long day, long counter) =>
            (character ?? throw new ArgumentNullException(nameof(character))) + "/upgrade/" + (item ?? throw new ArgumentNullException(nameof(item))) + "/"
            + from.ToString(CultureInfo.InvariantCulture) + "/day/" + day.ToString(CultureInfo.InvariantCulture) + "/" + counter.ToString(CultureInfo.InvariantCulture);

        /// <summary>V3.20 : on peut améliorer et sertir ici (hors combat, à la forge de Maëlle ou sa forge couverte).</summary>
        public ForgeRefusal CanForgeHere() => InCombat ? ForgeRefusal.InCombat : Forge.Places.Any(AtWorkshop) ? ForgeRefusal.None : ForgeRefusal.NotHere;

        /// <summary>V3.20 : on peut graver et effacer une rune ici (hors combat, chez Ysarn dans les hautes pierres ou au cœur du Seuil).</summary>
        public ForgeRefusal CanEngraveHere() => InCombat ? ForgeRefusal.InCombat : Forge.RunePlaces.Any(AtWorkshop) ? ForgeRefusal.None : ForgeRefusal.NotHere;

        /// <summary>V3.20 : la pièce portée à <paramref name="slot"/>, ou (slot null) celle de la place <paramref name="place"/> du sac ; null s'il n'y a rien.</summary>
        public ItemStack? PieceAt(string? slot, int place) =>
            slot != null ? Inventory.WornInstanceAt(slot) : place >= 0 && place < Inventory.Stacks.Count ? Inventory.Stacks[place] : null;

        /// <summary>
        /// V3.20 : la prochaine amélioration de la pièce, avec les aides <paramref name="aids"/> (objet → exemplaires) ; null si la pièce manque,
        /// ne se forge pas ou est au plus haut palier. Rien ne change.
        /// </summary>
        public UpgradePlan? PlanUpgrade(string? slot, int place, IReadOnlyDictionary<string, int>? aids = null) =>
            PieceAt(slot, place) is ItemStack piece ? Plan(piece, aids, out _) : null;

        private UpgradePlan? Plan(ItemStack piece, IReadOnlyDictionary<string, int>? aids, out ForgeRefusal refusal)
        {
            refusal = ForgeRefusal.None;
            if (!_items.TryGetItem(piece.Item, out ItemDefinition item) || !_items.Forgeable(item)) { refusal = ForgeRefusal.NotForgeable; return null; }
            if (piece.Upgrade >= Forge.MaxLevel) { refusal = ForgeRefusal.MaxLevel; return null; }
            UpgradeLevel level = Forge.Level(piece.Upgrade + 1);
            int chance = level.ChancePercent;
            var asked = new List<(string, int, int)>();
            foreach (KeyValuePair<string, int> a in (aids ?? new Dictionary<string, int>()).Where(a => a.Value != 0).OrderBy(a => a.Key, StringComparer.Ordinal))
            {
                if (!Forge.TryGetAid(a.Key, out UpgradeAid aid) || a.Value < 0 || a.Value > aid.Max) refusal = ForgeRefusal.BadAid;
                else chance = Math.Min(100, checked(chance + aid.ChancePercent * a.Value));
                asked.Add((a.Key, a.Value, Inventory.BaseAvailable(a.Key)));
            }
            var materials = level.Materials.Select(m => (m.Item, m.Count, Inventory.BaseAvailable(m.Item))).ToList();
            var refund = level.Materials.Select(m => (m.Item, m.Count * Forge.FailRefundPercent / 100)).Where(m => m.Item2 > 0).ToList();
            return new UpgradePlan(piece.Upgrade, chance, level.ChancePercent, Forge.UpgradeMoney(level.Level, item.RequiredLevel), materials, asked,
                Math.Max(0, piece.Upgrade - level.FailLoses), refund);
        }

        /// <summary>
        /// V3.20 : améliore la pièce d'un palier, avec les aides <paramref name="aids"/>. Conditions : hors combat, à la forge, une pièce qui se
        /// forge sous le plus haut palier, aides admises, matériaux, aides et or suffisants ; si un échec ferait perdre un niveau,
        /// <paramref name="acceptLoss"/> doit être vrai. Tout ou rien. Le tirage réussit si <c>NextBounded(100) &lt; chance</c> : la pièce monte
        /// d'un niveau ; sinon elle garde son niveau (ou en perd un au-delà de +7), et la moitié des matériaux revient (vers le bas). L'or et
        /// les aides sont pris dans les deux cas ; le compteur des tirages avance.
        /// </summary>
        public ForgeRefusal Upgrade(string? slot, int place, IReadOnlyDictionary<string, int>? aids, bool acceptLoss, out ForgeLogEntry? done)
        {
            done = null;
            ForgeRefusal here = CanForgeHere();
            if (here != ForgeRefusal.None) return here;
            if (PieceAt(slot, place) is not ItemStack piece) return ForgeRefusal.NothingThere;
            UpgradePlan? plan = Plan(piece, aids, out ForgeRefusal refusal);
            if (plan is null || refusal != ForgeRefusal.None) return refusal;
            // Ce que le sac doit donner : matériaux et aides, additionnés (un même objet peut être les deux, l'éclat de Seuil).
            var needed = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach ((string item, int count, int _) in plan.Materials.Concat(plan.Aids)) needed[item] = checked((needed.TryGetValue(item, out int n) ? n : 0) + count);
            if (needed.Any(x => Inventory.BaseAvailable(x.Key) < x.Value)) return ForgeRefusal.MissingMaterials;
            if (!Coins.TryAdd(Money, -plan.Money, out long left)) return ForgeRefusal.NotEnoughMoney;
            if (plan.Risky && !acceptLoss) return ForgeRefusal.RiskNotAccepted;

            string key = UpgradeKey(_character.Id, piece.Item, piece.Upgrade, Zone.Time.Day, _character.Crafts);
            var random = new Pcg32(Loot.Fnv1a(key), Loot.Fnv1a("upgrade:" + piece.Item));
            int roll = (int)random.NextBounded(100);
            bool success = roll < plan.ChancePercent;
            Inventory trial = Inventory.Clone();
            foreach (KeyValuePair<string, int> x in needed)
                if (trial.Remove(x.Key, x.Value) != InventoryRefusal.None) return ForgeRefusal.MissingMaterials;
            if (!success)
                foreach ((string item, int count) in plan.Refund)
                    if (trial.Add(item, count) != InventoryRefusal.None) return ForgeRefusal.BagFull;   // jamais : la même quantité vient d'être prise
            int to = success ? plan.To : plan.OnFailure;
            ItemStack after = piece.WithUpgrade(to);
            if (_items.CheckInstance(after) is string problem) throw new InvalidOperationException(problem);
            if (!trial.Replace(piece, after)) return ForgeRefusal.NothingThere;
            Inventory.CopyFrom(trial);
            _entryPieces = Track(_entryPieces, new[] { (piece, after) });
            LastWorked = after;
            _character = _character.WithMoney(left).WithCrafts(Math.Min(SavedCharacter.MaxCrafts, checked(_character.Crafts + 1)));
            done = new ForgeLogEntry(key, piece.Item, piece.Upgrade, to, plan.ChancePercent, roll);
            _forgeLog.Add(done);
            if (_forgeLog.Count > MaxForgeLog) _forgeLog.RemoveAt(0);
            return ForgeRefusal.None;
        }

        /// <summary>
        /// V3.20 : sertit la pierre <paramref name="gem"/> (une copie de base du sac) dans le premier emplacement libre de la pièce, contre
        /// <see cref="ForgeRules.SocketMoney"/>. Hors combat, à la forge ; un emplacement libre ; une pierre connue qui va à cette sorte de
        /// pièce. Tout ou rien.
        /// </summary>
        public ForgeRefusal Socket(string? slot, int place, string gem, out long paid)
        {
            paid = 0;
            ForgeRefusal here = CanForgeHere();
            if (here != ForgeRefusal.None) return here;
            if (PieceAt(slot, place) is not ItemStack piece) return ForgeRefusal.NothingThere;
            if (!_items.TryGetItem(piece.Item, out ItemDefinition item) || !_items.Forgeable(item)) return ForgeRefusal.NotForgeable;
            if (piece.Gems.Count >= _items.Sockets(item, piece.Quality)) return ForgeRefusal.NoSocket;
            if (!Forge.TryGetGem(gem, out GemDefinition g) || !g.FitsKind(item.Slot)) return ForgeRefusal.GemDoesNotFit;
            if (Inventory.BaseAvailable(gem) < 1) return ForgeRefusal.MissingMaterials;
            if (!Coins.TryAdd(Money, -Forge.SocketMoney, out long left)) return ForgeRefusal.NotEnoughMoney;
            ItemStack after = piece.WithGems(piece.Gems.Concat(new[] { gem }));
            return Commit(piece, after, new[] { (gem, 1) }, null, left, Forge.SocketMoney, ref paid);
        }

        /// <summary>
        /// V3.20 : retire la pierre de l'emplacement <paramref name="index"/> de la pièce. <paramref name="keep"/> vrai : la pierre revient
        /// intacte dans le sac contre son prix (<see cref="GemDefinition.RemoveMoney"/>), s'il y a la place ; faux : elle est brisée, sans rien
        /// payer (proposition de V3.20, à valider par Damien). Hors combat, à la forge. Tout ou rien.
        /// </summary>
        public ForgeRefusal Unsocket(string? slot, int place, int index, bool keep, out long paid)
        {
            paid = 0;
            ForgeRefusal here = CanForgeHere();
            if (here != ForgeRefusal.None) return here;
            if (PieceAt(slot, place) is not ItemStack piece) return ForgeRefusal.NothingThere;
            if (index < 0 || index >= piece.Gems.Count) return ForgeRefusal.NothingThere;
            string gem = piece.Gems[index];
            long price = keep && Forge.TryGetGem(gem, out GemDefinition g) ? g.RemoveMoney : 0;
            if (!Coins.TryAdd(Money, -price, out long left)) return ForgeRefusal.NotEnoughMoney;
            ItemStack after = piece.WithGems(piece.Gems.Where((_, k) => k != index));
            return Commit(piece, after, null, keep ? gem : null, left, price, ref paid);
        }

        /// <summary>
        /// V3.20 : grave la rune <paramref name="rune"/> (une copie de base du sac, consommée) sur la pièce, contre
        /// <see cref="ForgeRules.RuneMoney"/>. Hors combat, chez le graveur (hautes pierres) ou au cœur du Seuil ; une pièce qui prend une rune ;
        /// si elle en porte déjà une, <paramref name="replace"/> doit être vrai (l'ancienne est effacée, perdue). Tout ou rien.
        /// </summary>
        public ForgeRefusal Engrave(string? slot, int place, string rune, bool replace, out long paid)
        {
            paid = 0;
            ForgeRefusal here = CanEngraveHere();
            if (here != ForgeRefusal.None) return here;
            if (PieceAt(slot, place) is not ItemStack piece) return ForgeRefusal.NothingThere;
            if (!_items.TryGetItem(piece.Item, out ItemDefinition item) || !_items.TakesRune(item) || !Forge.TryGetRune(rune, out _)) return ForgeRefusal.NoRuneSlot;
            if (Inventory.BaseAvailable(rune) < 1) return ForgeRefusal.MissingMaterials;
            if (!Coins.TryAdd(Money, -Forge.RuneMoney, out long left)) return ForgeRefusal.NotEnoughMoney;
            if (piece.Rune != null && !replace) return ForgeRefusal.ReplaceNotAccepted;
            return Commit(piece, piece.WithRune(rune), new[] { (rune, 1) }, null, left, Forge.RuneMoney, ref paid);
        }

        /// <summary>V3.20 : efface la rune de la pièce (elle est perdue), sans rien payer ; hors combat, chez le graveur ou au cœur du Seuil.</summary>
        public ForgeRefusal Erase(string? slot, int place)
        {
            ForgeRefusal here = CanEngraveHere();
            if (here != ForgeRefusal.None) return here;
            if (PieceAt(slot, place) is not ItemStack piece) return ForgeRefusal.NothingThere;
            if (piece.Rune is null) return ForgeRefusal.NoRuneThere;
            long paid = 0;
            return Commit(piece, piece.WithRune(null), null, null, Money, 0, ref paid);
        }

        /// <summary>
        /// Termine une opération de la forge poussée sur une copie de l'inventaire : prend <paramref name="take"/>, remplace la pièce, range
        /// <paramref name="give"/> ; puis, seulement si tout a réussi, garde l'inventaire, la bourse et la pièce suivie. Tout ou rien.
        /// </summary>
        private ForgeRefusal Commit(ItemStack piece, ItemStack after, IEnumerable<(string Item, int Count)>? take, string? give, long left, long price, ref long paid)
        {
            if (_items.CheckInstance(after) is string problem) throw new InvalidOperationException(problem);
            Inventory trial = Inventory.Clone();
            foreach ((string item, int count) in take ?? Array.Empty<(string, int)>())
                if (trial.Remove(item, count) != InventoryRefusal.None) return ForgeRefusal.MissingMaterials;
            if (!trial.Replace(piece, after)) return ForgeRefusal.NothingThere;
            if (give != null && trial.Add(give, 1) != InventoryRefusal.None) return ForgeRefusal.BagFull;
            Inventory.CopyFrom(trial);
            _entryPieces = Track(_entryPieces, new[] { (piece, after) });
            LastWorked = after;
            _character = _character.WithMoney(left);
            paid = price;
            return ForgeRefusal.None;
        }
    }
}
