using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EdS.Data.Equipment;
using EdS.Data.Saves;
using EdS.Data.Validation;
using EdS.Domain.Combat;
using EdS.Domain.Stats;

namespace EdS.Data.Items
{
    /// <summary>
    /// V3.20 (forge poussée, catalogue des objets en version 9) : validation du bloc <c>forge</c> du catalogue, appelée par le validateur unique
    /// du catalogue (<see cref="ItemValidator"/>), chemins précis sous <c>$.data.forge</c>. Améliorations : de 1 à
    /// <see cref="SaveValidator.MaxUpgrade"/> paliers, chance de 1 à 100 % qui ne monte jamais, gain de 1 à 100 % du bonus de base qui monte
    /// toujours, prix qui ne baisse jamais, perte d'un niveau au plus sur un échec et jamais au premier palier, matériaux connus ; aides
    /// connues. Emplacements : six valeurs croissantes, au plus <see cref="SaveValidator.MaxGems"/>. Pierres : matériaux connus, bonus bornés,
    /// sortes de place du combat. Runes : matériaux connus, effets jouables (bornes <c>combat.equipment</c> des règles, comme un objet nommé),
    /// accords de deux ou trois runes connues. Armes légendaires : une par classe connue, arme nommée et légendaire. Bornes globales : la forge
    /// ne pousse jamais l'équipement porté au-delà de la limite du combat (vérifié avec les autres parts par <see cref="ItemValidator"/>), et
    /// les sources d'effets d'un personnage restent sous <see cref="EquipmentEffect.MaxPerCharacter"/>.
    /// </summary>
    public static class ForgeValidator
    {
        /// <summary>Lieux, aides, sortes de pierres, runes, accords, runes d'un accord, armes légendaires et matériaux d'un palier, au plus.</summary>
        public const int MaxPlaces = 8, MaxAids = 8, MaxGemKinds = 64, MaxRunes = 64, MaxAccords = 16, MaxAccordRunes = 3, MaxLegendaries = 64, MaxMaterials = 8;

        /// <summary>Bonus d'une pierre sur une statistique, au plus ; quantité d'un matériau, au plus ; exemplaires d'une aide, au plus.</summary>
        public const int MaxGemBonus = 5_000, MaxMaterialCount = 999, MaxAidCount = 99;

        private static readonly Regex PlaceName = new Regex(@"^[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant);

        internal static ForgeRules? Validate(ItemForgeData? f, Dictionary<string, ItemDefinition> items, List<EquipmentPlace> places, IEnumerable<string> setIds,
            GameData data, ValidationReport report)
        {
            const string root = "$.data.forge";
            if (f is null)
            {
                Missing(report, root, "forge poussée : places, upgrade, sockets, gems, runes, legendaries");
                return null;
            }
            int before = report.Errors.Count;
            List<string> forgePlaces = Places(f.Places, root + ".places", report);
            var combatKinds = new HashSet<string>(places.Where(p => p.Group == PlaceGroup.Combat).Select(p => p.Accepts), StringComparer.Ordinal);

            // Améliorations.
            int perLevel = 0, refund = 0;
            var levels = new List<UpgradeLevel>();
            var aids = new List<UpgradeAid>();
            if (f.Upgrade is not UpgradeData u) Missing(report, root + ".upgrade", "améliorations : levels, aids, moneyPerLevelPercent, failRefundPercent");
            else
            {
                string up = root + ".upgrade";
                perLevel = Percent(u.MoneyPerLevelPercent, up + ".moneyPerLevelPercent", "hausse du prix par niveau requis", report);
                refund = Percent(u.FailRefundPercent, up + ".failRefundPercent", "part des matériaux rendue après un échec", report);
                if (u.Levels is null) Missing(report, up + ".levels", "paliers +1, +2…");
                else if (u.Levels.Count < 1 || u.Levels.Count > SaveValidator.MaxUpgrade)
                    report.Add(up + ".levels", ValidationCode.OutOfRange, $"{u.Levels.Count} paliers, de 1 à {SaveValidator.MaxUpgrade}.");
                else
                {
                    UpgradeLevel? previous = null;
                    for (int i = 0; i < u.Levels.Count; i++)
                    {
                        string lp = $"{up}.levels[{i}]";
                        if (u.Levels[i] is not UpgradeLevelData l) { Missing(report, lp, "palier"); continue; }
                        int errors = report.Errors.Count;
                        int chance = Bounded(l.ChancePercent, lp + ".chancePercent", 1, 100, "chance de réussite en pour cent", report);
                        int gain = Bounded(l.GainPercent, lp + ".gainPercent", 1, ItemValidator.MaxQualityPercent, "part du bonus de base ajoutée", report);
                        int money = Bounded(l.Money, lp + ".money", 0, int.MaxValue, "prix en cuivre pour un objet de niveau 1", report);
                        int loses = Bounded(l.FailLoses, lp + ".failLoses", 0, 1, "niveaux perdus sur un échec (0 ou 1)", report);
                        if (i == 0 && loses > 0) report.Add(lp + ".failLoses", ValidationCode.InvalidValue, "le premier palier ne fait rien perdre (aucun niveau à perdre).");
                        if (previous != null && report.Errors.Count == errors)
                        {
                            if (chance > previous.ChancePercent) report.Add(lp + ".chancePercent", ValidationCode.InvalidValue, "un palier plus haut n'est jamais plus sûr.");
                            if (gain <= previous.GainPercent) report.Add(lp + ".gainPercent", ValidationCode.InvalidValue, "chaque palier donne plus que le précédent.");
                            if (money < previous.Money) report.Add(lp + ".money", ValidationCode.InvalidValue, "un palier plus haut ne coûte jamais moins.");
                            if (loses < previous.FailLoses) report.Add(lp + ".failLoses", ValidationCode.InvalidValue, "un palier plus haut n'est jamais moins risqué.");
                        }
                        var materials = new List<ItemCount>();
                        if (l.Materials is null) Missing(report, lp + ".materials", "matériaux, éventuellement aucun");
                        else
                        {
                            var seen = new HashSet<string>(StringComparer.Ordinal);
                            for (int k = 0; k < l.Materials.Count; k++)
                            {
                                string mp = $"{lp}.materials[{k}]";
                                if (l.Materials[k] is not ItemCountData m) { Missing(report, mp, "matériau"); continue; }
                                string? item = KnownItem(m.Item, mp + ".item", items, report, t => t.Type != ItemType.Equipment, "un matériau (pas un équipement)");
                                int count = Bounded(m.Count, mp + ".count", 1, MaxMaterialCount, "quantité", report);
                                if (item != null && !seen.Add(item)) report.Add(mp + ".item", ValidationCode.DuplicateId, $"« {item} » déjà demandé par ce palier.");
                                else if (item != null && count > 0) materials.Add(new ItemCount(item, count));
                            }
                        }
                        if (report.Errors.Count == errors)
                        {
                            previous = new UpgradeLevel(i + 1, chance, gain, money, loses, materials);
                            levels.Add(previous);
                        }
                    }
                }
                if (u.Aids is null) Missing(report, up + ".aids", "aides, éventuellement aucune");
                else
                {
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    for (int i = 0; i < u.Aids.Count; i++)
                    {
                        string ap = $"{up}.aids[{i}]";
                        if (u.Aids[i] is not UpgradeAidData a) { Missing(report, ap, "aide"); continue; }
                        int errors = report.Errors.Count;
                        string? item = KnownItem(a.Item, ap + ".item", items, report, t => t.Type != ItemType.Equipment, "un matériau ou un objet à consommer");
                        int chance = Bounded(a.ChancePercent, ap + ".chancePercent", 1, 100, "chance en plus par exemplaire", report);
                        int max = Bounded(a.Max, ap + ".max", 1, MaxAidCount, "exemplaires au plus par tentative", report);
                        if (item != null && !seen.Add(item)) report.Add(ap + ".item", ValidationCode.DuplicateId, $"aide « {item} » déjà décrite.");
                        if (report.Errors.Count == errors) aids.Add(new UpgradeAid(item!, chance, max));
                    }
                }
            }

            // Emplacements et pierres.
            var raritySockets = new int[ItemValidator.RarityCount];
            int masterworkSockets = 0, maxSockets = 0;
            long socketMoney = 0;
            if (f.Sockets is not SocketsData s) Missing(report, root + ".sockets", "emplacements : rarity, masterwork, max, money");
            else
            {
                string sp = root + ".sockets";
                maxSockets = Bounded(s.Max, sp + ".max", 0, SaveValidator.MaxGems, "emplacements au plus sur un objet", report);
                masterworkSockets = Bounded(s.Masterwork, sp + ".masterwork", 0, SaveValidator.MaxGems, "emplacements en plus pour un chef-d'œuvre", report);
                socketMoney = Bounded(s.Money, sp + ".money", 0, int.MaxValue, "prix de la pose d'une pierre, en cuivre", report);
                if (s.Rarity is null) Missing(report, sp + ".rarity", "emplacements de chaque rareté, six valeurs");
                else if (s.Rarity.Count != ItemValidator.RarityCount)
                    report.Add(sp + ".rarity", ValidationCode.InvalidValue, $"{s.Rarity.Count} valeurs, {ItemValidator.RarityCount} attendues (commune à mythique).");
                else
                    for (int i = 0; i < ItemValidator.RarityCount; i++)
                    {
                        string rp = $"{sp}.rarity[{i}]";
                        int n = Bounded(s.Rarity[i], rp, 0, maxSockets, "emplacements (au plus max)", report);
                        if (i > 0 && s.Rarity[i - 1] is int lower && s.Rarity[i] is int v && v < lower)
                            report.Add(rp, ValidationCode.InvalidValue, "une rareté plus haute n'a jamais moins d'emplacements.");
                        raritySockets[i] = n;
                    }
            }
            var gems = new List<GemDefinition>();
            if (f.Gems is null) Missing(report, root + ".gems", "pierres à sertir, éventuellement aucune");
            else
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < f.Gems.Count; i++)
                {
                    string gp = $"{root}.gems[{i}]";
                    if (f.Gems[i] is not GemData g) { Missing(report, gp, "pierre"); continue; }
                    int errors = report.Errors.Count;
                    bool ok = true;
                    string? item = KnownItem(g.Item, gp + ".item", items, report, t => t.Type == ItemType.Material, "un matériau");
                    if (item != null && !seen.Add(item)) report.Add(gp + ".item", ValidationCode.DuplicateId, $"pierre « {item} » déjà décrite.");
                    int[] values = new int[GearBonus.Fields.Count];
                    if (g.Bonus is null) Missing(report, gp + ".bonus", "bonus aux statistiques");
                    else
                    {
                        values = ItemValidator.CheckBonusMap(g.Bonus, gp + ".bonus", report, ref ok);
                        for (int k = 0; k < values.Length; k++)
                            if (values[k] > MaxGemBonus) report.Add($"{gp}.bonus.{GearBonus.Fields[k]}", ValidationCode.OutOfRange, $"bonus d'une pierre hors de [0, {MaxGemBonus}].");
                        if (values.All(v => v == 0)) report.Add(gp + ".bonus", ValidationCode.InvalidValue, "une pierre donne au moins un bonus.");
                    }
                    var kinds = new List<string>();
                    for (int k = 0; g.Slots != null && k < g.Slots.Count; k++)
                    {
                        string kp = $"{gp}.slots[{k}]";
                        if (g.Slots[k] is not string kind) Missing(report, kp, "sorte de place");
                        else if (!combatKinds.Contains(kind)) report.Add(kp, ValidationCode.UnknownReference, $"sorte de place « {kind} » inconnue ou hors du combat.");
                        else if (kinds.Contains(kind)) report.Add(kp, ValidationCode.DuplicateId, $"sorte « {kind} » donnée deux fois.");
                        else kinds.Add(kind);
                    }
                    int remove = Bounded(g.RemoveMoney, gp + ".removeMoney", 0, int.MaxValue, "prix pour la retirer intacte, en cuivre", report);
                    if (report.Errors.Count == errors && ok) gems.Add(new GemDefinition(item!, GearBonus.FromValues(values), kinds, remove));
                }
            }

            // Runes et accords.
            List<string> runePlaces = new List<string>();
            long runeMoney = 0;
            int maxActive = 0;
            var runes = new List<RuneDefinition>();
            var accords = new List<RuneAccord>();
            if (f.Runes is not RunesData r) Missing(report, root + ".runes", "runes : places, money, maxActive, list, accords");
            else
            {
                string rp = root + ".runes";
                runePlaces = Places(r.Places, rp + ".places", report);
                runeMoney = Bounded(r.Money, rp + ".money", 0, int.MaxValue, "prix d'une gravure, en cuivre", report);
                maxActive = Bounded(r.MaxActive, rp + ".maxActive", 0, MaxRunes, "runes actives au plus", report);
                CombatRules rules = data.Rules.Combat;
                if (r.List is null) Missing(report, rp + ".list", "runes, éventuellement aucune");
                else
                {
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    for (int i = 0; i < r.List.Count; i++)
                    {
                        string lp = $"{rp}.list[{i}]";
                        if (r.List[i] is not RuneData rune) { Missing(report, lp, "rune"); continue; }
                        int errors = report.Errors.Count;
                        string? item = KnownItem(rune.Item, lp + ".item", items, report, t => t.Type == ItemType.Material, "un matériau");
                        if (item != null && !seen.Add(item)) report.Add(lp + ".item", ValidationCode.DuplicateId, $"rune « {item} » déjà décrite.");
                        if (item != null && gems.Any(g => g.Item == item)) report.Add(lp + ".item", ValidationCode.InvalidValue, $"« {item} » est déjà une pierre à sertir.");
                        EquipmentEffect? effect = Effect(rune.Effects, lp + ".effects", item, rules, report);
                        if (report.Errors.Count == errors && effect != null) runes.Add(new RuneDefinition(item!, rune.Effects!.Text!, effect));
                    }
                }
                if (r.Accords is null) Missing(report, rp + ".accords", "accords, éventuellement aucun");
                else
                {
                    var ids = new HashSet<string>(setIds, StringComparer.Ordinal);
                    for (int i = 0; i < r.Accords.Count; i++)
                    {
                        string ap = $"{rp}.accords[{i}]";
                        if (r.Accords[i] is not AccordData a) { Missing(report, ap, "accord"); continue; }
                        int errors = report.Errors.Count;
                        if (a.Id is null) Missing(report, ap + ".id", "identifiant « set.accord_… »");
                        else if (!ItemValidator.IsSetId(a.Id) || !a.Id.StartsWith("set.accord_", StringComparison.Ordinal))
                            report.Add(ap + ".id", ValidationCode.InvalidValue, "identifiant invalide : « set.accord_ » puis minuscules, chiffres et « _ ».");
                        else if (!ids.Add(a.Id)) report.Add(ap + ".id", ValidationCode.DuplicateId, $"« {a.Id} » déjà pris (ensemble ou accord).");
                        if (string.IsNullOrWhiteSpace(a.Name)) Missing(report, ap + ".name", "nom affiché");
                        var members = new List<string>();
                        if (a.Runes is null) Missing(report, ap + ".runes", "deux ou trois runes");
                        else if (a.Runes.Count < 2 || a.Runes.Count > MaxAccordRunes)
                            report.Add(ap + ".runes", ValidationCode.OutOfRange, $"{a.Runes.Count} runes, de 2 à {MaxAccordRunes}.");
                        else
                            for (int k = 0; k < a.Runes.Count; k++)
                            {
                                string kp = $"{ap}.runes[{k}]";
                                if (a.Runes[k] is not string id) Missing(report, kp, "rune");
                                else if (runes.All(x => x.Item != id)) report.Add(kp, ValidationCode.UnknownReference, $"rune « {id} » inconnue (runes.list).");
                                else if (members.Contains(id)) report.Add(kp, ValidationCode.DuplicateId, $"rune « {id} » donnée deux fois.");
                                else members.Add(id);
                            }
                        if (members.Count > maxActive && report.Errors.Count == errors)
                            report.Add(ap + ".runes", ValidationCode.InvalidValue, $"{members.Count} runes : jamais actives ensemble (au plus {maxActive}, runes.maxActive).");
                        if (accords.Any(x => x.Runes.OrderBy(y => y, StringComparer.Ordinal).SequenceEqual(members.OrderBy(y => y, StringComparer.Ordinal))))
                            report.Add(ap + ".runes", ValidationCode.DuplicateId, "un autre accord a déjà ces runes.");
                        EquipmentEffect? effect = Effect(a.Effects, ap + ".effects", a.Id, rules, report);
                        if (report.Errors.Count == errors && effect != null) accords.Add(new RuneAccord(a.Id!, a.Name!, members, a.Effects!.Text!, effect));
                    }
                }
                // Les sources d'effets d'un personnage (objets nommés des places du combat, paliers d'ensemble, runes actives, accords) restent
                // dans la limite du combat (EquipmentEffect.MaxPerCharacter) : sinon un personnage bien équipé ne pourrait plus entrer en combat.
                int combatPlaces = places.Count(p => p.Group == PlaceGroup.Combat);
                int sources = checked(combatPlaces + ItemValidator.MaxSetBonuses * setIds.Count() + maxActive + accords.Count);
                if (sources > EquipmentEffect.MaxPerCharacter)
                    report.Add(rp + ".maxActive", ValidationCode.LimitExceeded,
                        $"jusqu'à {sources} sources d'effets ({combatPlaces} places, {setIds.Count()} ensembles, {maxActive} runes, {accords.Count} accords), au plus {EquipmentEffect.MaxPerCharacter}.");
            }

            // Armes légendaires.
            var legendaries = new List<LegendaryWeapon>();
            if (f.Legendaries is null) Missing(report, root + ".legendaries", "armes légendaires, éventuellement aucune");
            else
            {
                var classes = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < f.Legendaries.Count; i++)
                {
                    string lp = $"{root}.legendaries[{i}]";
                    if (f.Legendaries[i] is not LegendaryData l) { Missing(report, lp, "arme légendaire"); continue; }
                    int errors = report.Errors.Count;
                    if (l.Class is null) Missing(report, lp + ".class", "classe");
                    else if (!data.TryGetClass(l.Class, out _)) report.Add(lp + ".class", ValidationCode.UnknownReference, $"classe « {l.Class} » inconnue.");
                    else if (!classes.Add(l.Class)) report.Add(lp + ".class", ValidationCode.DuplicateId, $"classe « {l.Class} » déjà pourvue.");
                    string? item = KnownItem(l.Item, lp + ".item", items, report,
                        t => t.Type == ItemType.Equipment && t.Named && t.Rarity == ItemRarity.Legendary && places.Any(p => p.Accepts == t.Slot && p.Id == "weapon"),
                        "une arme nommée légendaire (place « weapon »)");
                    if (report.Errors.Count == errors) legendaries.Add(new LegendaryWeapon(l.Class!, item!));
                }
            }
            if (report.Errors.Count > before) return null;
            return new ForgeRules(forgePlaces, perLevel, refund, levels, aids, raritySockets, masterworkSockets, maxSockets, socketMoney, gems, runePlaces, runeMoney,
                maxActive, runes, accords, legendaries);
        }

        /// <summary>Effet d'une rune ou d'un accord : forme, texte obligatoire, puis jouabilité contre les règles (source : <paramref name="source"/>).</summary>
        private static EquipmentEffect? Effect(EquipmentEffectData? e, string path, string? source, CombatRules rules, ValidationReport report)
        {
            if (e is null) { Missing(report, path, "effet : text, modifiers, triggers"); return null; }
            int before = report.Errors.Count;
            if (string.IsNullOrWhiteSpace(e.Text)) Missing(report, path + ".text", "texte montré au joueur");
            EquipmentEffectShape.Check(e, path, withId: false, report);
            if (report.Errors.Count > before || source is null) return null;
            EquipmentEffect effect = EquipmentEffectShape.Build(e, source);
            return EquipmentEffectShape.Report(effect.Check(rules, path), report) ? effect : null;
        }

        private static List<string> Places(List<string?>? list, string path, ValidationReport report)
        {
            var result = new List<string>();
            if (list is null) { Missing(report, path, "lieux"); return result; }
            if (list.Count < 1 || list.Count > MaxPlaces) report.Add(path, ValidationCode.OutOfRange, $"{list.Count} lieux, de 1 à {MaxPlaces}.");
            for (int i = 0; i < list.Count; i++)
            {
                string p = $"{path}[{i}]";
                if (list[i] is not string place) Missing(report, p, "lieu");
                else if (!PlaceName.IsMatch(place) || place.Length > 64) report.Add(p, ValidationCode.InvalidValue, $"lieu « {place} » invalide.");
                else if (result.Contains(place)) report.Add(p, ValidationCode.DuplicateId, $"lieu « {place} » donné deux fois.");
                else result.Add(place);
            }
            return result;
        }

        private static string? KnownItem(string? id, string path, Dictionary<string, ItemDefinition> items, ValidationReport report, Func<ItemDefinition, bool> accept,
            string expected)
        {
            if (id is null) { Missing(report, path, "identifiant d'objet"); return null; }
            if (!items.TryGetValue(id, out ItemDefinition item)) { report.Add(path, ValidationCode.UnknownReference, $"objet « {id} » absent du catalogue."); return null; }
            if (!accept(item)) { report.Add(path, ValidationCode.InvalidValue, $"« {id} » doit être {expected}."); return null; }
            return id;
        }

        private static int Percent(int? value, string path, string what, ValidationReport report) => Bounded(value, path, 0, 100, what + " (pour cent)", report);

        private static int Bounded(int? value, string path, int min, int max, string what, ValidationReport report)
        {
            if (value is not int v) { Missing(report, path, what); return 0; }
            if (v < min || v > max) { report.Add(path, ValidationCode.OutOfRange, $"{what} hors de [{min}, {max}]."); return Math.Max(min, Math.Min(max, v)); }
            return v;
        }

        private static void Missing(ValidationReport report, string path, string what)
        {
            if (!report.HasErrorAtOrAbove(path)) report.Add(path, ValidationCode.MissingField, $"champ obligatoire absent ({what}).");
        }
    }
}
