using System;
using System.Collections.Generic;
using EdS.Data.Items;
using EdS.Data.Json.Text;
using EdS.Data.Validation;

namespace EdS.Data.Json
{
    /// <summary>
    /// Sous-lot 12.3 : lecture stricte du catalogue des objets (<c>kind: "items"</c>, <c>data/v0/world/items.json</c>). Elle ne vérifie que
    /// la forme ; le reste va au validateur unique <see cref="ItemValidator"/>, contre les données du jeu.
    /// </summary>
    public static class ItemJsonReader
    {
        /// <summary>Chemin du catalogue dans un dossier de données (<c>data/v0</c>).</summary>
        public static string PathIn(string dataDirectory) => System.IO.Path.Combine(dataDirectory, "world", "items.json");

        public static ItemCatalogLoadResult ReadFile(string path, GameData data)
        {
            var report = new ValidationReport();
            return Read(JsonInput.ReadFile(path, report), data, report);
        }

        public static ItemCatalogLoadResult Read(string json, GameData data)
        {
            var report = new ValidationReport();
            return Read(JsonInput.Utf8(json, report), data, report);
        }

        private static ItemCatalogLoadResult Read(byte[]? json, GameData data, ValidationReport report) =>
            ItemValidator.Validate(ReadDocument(json, report), data, report);

        /// <summary>Document lu sans validation (tests : document retouché en objets publics, puis validé ; relecture de la PR #83).</summary>
        internal static ItemCatalogDocument ReadDocument(byte[]? json, ValidationReport report)
        {
            var document = new ItemCatalogDocument();
            if (json is null) return document;
            JsonHeader header = JsonInput.Parse(json, report, (input, element) => document.Data = ReadData(input, element, "$.data"));
            document.SchemaVersion = header.SchemaVersion;
            document.Kind = header.Kind;
            document.ContentVersion = header.ContentVersion;
            return document;
        }

        internal static ItemCatalogData? ReadData(JsonInput input, JsonElement element, string path)
        {
            var d = new ItemCatalogData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["slots"] = (v, p) => d.Slots = input.ReadLimitedList(v, p, ItemValidator.MaxSlots, n => $"{n} places, au plus {ItemValidator.MaxSlots}.",
                    (e, ip) => ReadSlot(input, e, ip)),   // sous-lot V1.2 (version 3) : des objets
                ["inventorySize"] = (v, p) => d.InventorySize = input.Int32(v, p),
                ["bagSlots"] = (v, p) => d.BagSlots = input.Int32(v, p),   // V3.17 (version 9) : sacs portés
                ["starting"] = (v, p) => d.Starting = input.ReadLimitedList(v, p, ItemValidator.MaxStarting, n => $"{n} objets de départ, au plus {ItemValidator.MaxStarting}.",
                    (e, ip) => ReadStarting(input, e, ip)),
                ["items"] = (v, p) => d.Items = input.ReadLimitedList(v, p, ItemValidator.MaxItems, n => $"{n} objets, au plus {ItemValidator.MaxItems}.",
                    (e, ip) => ReadItem(input, e, ip)),
                ["loot"] = (v, p) => d.Loot = input.ReadLimitedList(v, p, ItemValidator.MaxLootTables, n => $"{n} tables, au plus {ItemValidator.MaxLootTables}.",
                    (e, ip) => ReadTable(input, e, ip)),
                ["sets"] = (v, p) => d.Sets = input.ReadLimitedList(v, p, ItemValidator.MaxSets, n => $"{n} ensembles, au plus {ItemValidator.MaxSets}.",
                    (e, ip) => ReadSet(input, e, ip)),   // sous-lot V1.3 (version 4)
                ["properties"] = (v, p) => d.Properties = ReadProperties(input, v, p),
                ["quality"] = (v, p) =>   // sous-lot V1.4 (version 5)
                {
                    var q = new QualityData();
                    if (input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["superior"] = (qv, qp) => q.Superior = input.Int32(qv, qp),
                        ["masterwork"] = (qv, qp) => q.Masterwork = input.Int32(qv, qp),
                    })) d.Quality = q;
                },
                ["wear"] = (v, p) =>
                {
                    var w = new WearData();
                    if (input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["max"] = (wv, wp) => w.Max = input.Int32(wv, wp),
                        ["perFullHealth"] = (wv, wp) => w.PerFullHealth = input.Int32(wv, wp),
                        ["levelResistPercent"] = (wv, wp) => w.LevelResistPercent = input.Int32(wv, wp),   // sous-lot V1.8 (version 6)
                        ["rarityResistPercent"] = (wv, wp) =>
                        {
                            if (!input.RequireKind(wv, JsonValueKind.Array, wp, "six pourcentages")) return;
                            if (wv.GetArrayLength() != ItemValidator.RarityCount)
                            {
                                input.Report.Add(wp, ValidationCode.InvalidValue, $"{wv.GetArrayLength()} valeurs, {ItemValidator.RarityCount} attendues (commune à mythique).");
                                return;
                            }
                            var list = new List<int?>();
                            int i = 0;
                            foreach (JsonElement e in wv.EnumerateArray()) list.Add(input.Int32(e, $"{wp}[{i++}]"));
                            w.RarityResistPercent = list;
                        },
                    })) d.Wear = w;
                },
                ["boons"] = (v, p) =>   // sous-lot V1.8c (version 7)
                {
                    var b = new BoonsData();
                    if (input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["normalMinutes"] = (bv, bp) => b.NormalMinutes = input.Int32(bv, bp),
                        ["superiorMinutes"] = (bv, bp) => b.SuperiorMinutes = input.Int32(bv, bp),
                        ["masterworkMinutes"] = (bv, bp) => b.MasterworkMinutes = input.Int32(bv, bp),
                    })) d.Boons = b;
                },
                ["forge"] = (v, p) => d.Forge = ReadForge(input, v, p),   // V3.20 (version 9) : forge poussée
            });
            return ok ? d : null;
        }

        /// <summary>V3.20 (version 9) : la forge poussée (améliorations, pierres, runes, armes légendaires), forme seulement.</summary>
        private static ItemForgeData? ReadForge(JsonInput input, JsonElement element, string path)
        {
            var f = new ItemForgeData();
            List<string?>? Names(JsonElement v, string p, int max) =>
                input.ReadLimitedList(v, p, max, n => $"{n} valeurs, au plus {max}.", (e, ip) => input.Text(e, ip));
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["places"] = (v, p) => f.Places = Names(v, p, ForgeValidator.MaxPlaces),
                ["upgrade"] = (v, p) =>
                {
                    var u = new UpgradeData();
                    if (input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["moneyPerLevelPercent"] = (uv, up) => u.MoneyPerLevelPercent = input.Int32(uv, up),
                        ["failRefundPercent"] = (uv, up) => u.FailRefundPercent = input.Int32(uv, up),
                        ["levels"] = (uv, up) => u.Levels = input.ReadLimitedList(uv, up, Saves.SaveValidator.MaxUpgrade,
                            n => $"{n} paliers, au plus {Saves.SaveValidator.MaxUpgrade}.", (e, ip) => ReadUpgradeLevel(input, e, ip)),
                        ["aids"] = (uv, up) => u.Aids = input.ReadLimitedList(uv, up, ForgeValidator.MaxAids, n => $"{n} aides, au plus {ForgeValidator.MaxAids}.",
                            (e, ip) =>
                            {
                                var a = new UpgradeAidData();
                                return input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                                {
                                    ["item"] = (av, ap) => a.Item = input.Text(av, ap),
                                    ["chancePercent"] = (av, ap) => a.ChancePercent = input.Int32(av, ap),
                                    ["max"] = (av, ap) => a.Max = input.Int32(av, ap),
                                }) ? a : null;
                            }),
                    })) f.Upgrade = u;
                },
                ["sockets"] = (v, p) =>
                {
                    var s = new SocketsData();
                    if (input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["rarity"] = (sv, sp) =>
                        {
                            if (!input.RequireKind(sv, JsonValueKind.Array, sp, "six nombres d'emplacements")) return;
                            if (sv.GetArrayLength() != ItemValidator.RarityCount)
                            {
                                input.Report.Add(sp, ValidationCode.InvalidValue, $"{sv.GetArrayLength()} valeurs, {ItemValidator.RarityCount} attendues (commune à mythique).");
                                return;
                            }
                            var list = new List<int?>();
                            int i = 0;
                            foreach (JsonElement e in sv.EnumerateArray()) list.Add(input.Int32(e, $"{sp}[{i++}]"));
                            s.Rarity = list;
                        },
                        ["masterwork"] = (sv, sp) => s.Masterwork = input.Int32(sv, sp),
                        ["max"] = (sv, sp) => s.Max = input.Int32(sv, sp),
                        ["money"] = (sv, sp) => s.Money = input.Int32(sv, sp),
                    })) f.Sockets = s;
                },
                ["gems"] = (v, p) => f.Gems = input.ReadLimitedList(v, p, ForgeValidator.MaxGemKinds, n => $"{n} pierres, au plus {ForgeValidator.MaxGemKinds}.",
                    (e, ip) =>
                    {
                        var g = new GemData();
                        return input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["item"] = (gv, gp) => g.Item = input.Text(gv, gp),
                            ["bonus"] = (gv, gp) => g.Bonus = ScenarioJsonReader.ReadIntegerMap(input, gv, gp),
                            ["slots"] = (gv, gp) => g.Slots = Names(gv, gp, ItemValidator.MaxSlots),
                            ["removeMoney"] = (gv, gp) => g.RemoveMoney = input.Int32(gv, gp),
                        }) ? g : null;
                    }),
                ["runes"] = (v, p) =>
                {
                    var r = new RunesData();
                    if (input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["places"] = (rv, rp) => r.Places = Names(rv, rp, ForgeValidator.MaxPlaces),
                        ["money"] = (rv, rp) => r.Money = input.Int32(rv, rp),
                        ["maxActive"] = (rv, rp) => r.MaxActive = input.Int32(rv, rp),
                        ["list"] = (rv, rp) => r.List = input.ReadLimitedList(rv, rp, ForgeValidator.MaxRunes, n => $"{n} runes, au plus {ForgeValidator.MaxRunes}.",
                            (e, ip) =>
                            {
                                var rune = new RuneData();
                                return input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                                {
                                    ["item"] = (xv, xp) => rune.Item = input.Text(xv, xp),
                                    ["effects"] = (xv, xp) => rune.Effects = EquipmentEffectJsonReader.Read(input, xv, xp, withId: false),
                                }) ? rune : null;
                            }),
                        ["accords"] = (rv, rp) => r.Accords = input.ReadLimitedList(rv, rp, ForgeValidator.MaxAccords, n => $"{n} accords, au plus {ForgeValidator.MaxAccords}.",
                            (e, ip) =>
                            {
                                var a = new AccordData();
                                return input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                                {
                                    ["id"] = (xv, xp) => a.Id = input.Text(xv, xp),
                                    ["name"] = (xv, xp) => a.Name = input.Text(xv, xp),
                                    ["runes"] = (xv, xp) => a.Runes = Names(xv, xp, ForgeValidator.MaxAccordRunes),
                                    ["effects"] = (xv, xp) => a.Effects = EquipmentEffectJsonReader.Read(input, xv, xp, withId: false),
                                }) ? a : null;
                            }),
                    })) f.Runes = r;
                },
                ["legendaries"] = (v, p) => f.Legendaries = input.ReadLimitedList(v, p, ForgeValidator.MaxLegendaries,
                    n => $"{n} armes légendaires, au plus {ForgeValidator.MaxLegendaries}.", (e, ip) =>
                    {
                        var l = new LegendaryData();
                        return input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["class"] = (lv, lp) => l.Class = input.Text(lv, lp),
                            ["item"] = (lv, lp) => l.Item = input.Text(lv, lp),
                        }) ? l : null;
                    }),
            });
            return ok ? f : null;
        }

        /// <summary>V3.20 : un palier d'amélioration.</summary>
        private static UpgradeLevelData? ReadUpgradeLevel(JsonInput input, JsonElement element, string path)
        {
            var l = new UpgradeLevelData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["chancePercent"] = (v, p) => l.ChancePercent = input.Int32(v, p),
                ["gainPercent"] = (v, p) => l.GainPercent = input.Int32(v, p),
                ["money"] = (v, p) => l.Money = input.Int32(v, p),
                ["failLoses"] = (v, p) => l.FailLoses = input.Int32(v, p),
                ["materials"] = (v, p) => l.Materials = input.ReadLimitedList(v, p, ForgeValidator.MaxMaterials,
                    n => $"{n} matériaux, au plus {ForgeValidator.MaxMaterials}.", (e, ip) =>
                    {
                        var m = new ItemCountData();
                        return input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["item"] = (mv, mp) => m.Item = input.Text(mv, mp),
                            ["count"] = (mv, mp) => m.Count = input.Int32(mv, mp),
                        }) ? m : null;
                    }),
            });
            return ok ? l : null;
        }

        /// <summary>Sous-lot V1.3 : un ensemble.</summary>
        private static SetData? ReadSet(JsonInput input, JsonElement element, string path)
        {
            var set = new SetData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => set.Id = input.Text(v, p),
                ["name"] = (v, p) => set.Name = input.Text(v, p),
                ["bonuses"] = (v, p) => set.Bonuses = input.ReadLimitedList(v, p, ItemValidator.MaxSetBonuses, n => $"{n} paliers, au plus {ItemValidator.MaxSetBonuses}.",
                    (e, ip) => ReadSetBonus(input, e, ip)),
            });
            return ok ? set : null;
        }

        private static SetBonusData? ReadSetBonus(JsonInput input, JsonElement element, string path)
        {
            var b = new SetBonusData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["pieces"] = (v, p) => b.Pieces = input.Int32(v, p),
                ["text"] = (v, p) => b.Text = input.Text(v, p),
                ["bonus"] = (v, p) => b.Bonus = ScenarioJsonReader.ReadIntegerMap(input, v, p),
                ["effects"] = (v, p) => b.Effects = EquipmentEffectJsonReader.Read(input, v, p, withId: false, withText: false),
            });
            return ok ? b : null;
        }

        /// <summary>Sous-lot V1.3 : tables des propriétés tirées.</summary>
        private static PropertyTablesData? ReadProperties(JsonInput input, JsonElement element, string path)
        {
            var t = new PropertyTablesData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["rarities"] = (v, p) => t.Rarities = input.ReadLimitedList(v, p, 16, n => $"{n} raretés, au plus 16.", (e, ip) =>
                {
                    var r = new RarityRollData();
                    bool rok = input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["rarity"] = (rv, rp) => r.Rarity = input.Text(rv, rp),
                        ["count"] = (rv, rp) => r.Count = input.Int32(rv, rp),
                        ["scalePercent"] = (rv, rp) => r.ScalePercent = input.Int32(rv, rp),
                    });
                    return rok ? r : null;
                }),
                ["list"] = (v, p) => t.List = input.ReadLimitedList(v, p, ItemValidator.MaxProperties, n => $"{n} propriétés, au plus {ItemValidator.MaxProperties}.",
                    (e, ip) =>
                    {
                        var d = new PropertyData();
                        bool dok = input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["id"] = (pv, pp) => d.Id = input.Text(pv, pp),
                            ["name"] = (pv, pp) => d.Name = input.Text(pv, pp),
                            ["stat"] = (pv, pp) => d.Stat = input.Text(pv, pp),
                            ["min"] = (pv, pp) => d.Min = input.Int32(pv, pp),
                            ["max"] = (pv, pp) => d.Max = input.Int32(pv, pp),
                            ["minPerLevel"] = (pv, pp) => d.MinPerLevel = input.Int32(pv, pp),
                            ["maxPerLevel"] = (pv, pp) => d.MaxPerLevel = input.Int32(pv, pp),
                            ["slots"] = (pv, pp) => d.Slots = input.ReadLimitedList(pv, pp, ItemValidator.MaxSlots, n => $"{n} sortes, au plus {ItemValidator.MaxSlots}.",
                                (se, sp) => input.Text(se, sp)),
                        });
                        return dok ? d : null;
                    }),
            });
            return ok ? t : null;
        }

        private static ItemData? ReadItem(JsonInput input, JsonElement element, string path)
        {
            var item = new ItemData();
            Action<JsonElement, string> Track(string name, Action<JsonElement, string> read) => (v, p) =>
            {
                item.Present.Add(name);
                read(v, p);
            };
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => item.Id = input.Text(v, p),
                ["name"] = (v, p) => item.Name = input.Text(v, p),
                ["type"] = (v, p) => item.Type = input.Text(v, p),
                ["rarity"] = (v, p) => item.Rarity = input.Text(v, p),
                ["stack"] = Track("stack", (v, p) => item.Stack = input.Int32(v, p)),
                ["slot"] = Track("slot", (v, p) => item.Slot = input.Text(v, p)),
                ["requiredLevel"] = Track("requiredLevel", (v, p) => item.RequiredLevel = input.Int32(v, p)),
                ["bonus"] = Track("bonus", (v, p) => item.Bonus = ScenarioJsonReader.ReadIntegerMap(input, v, p)),
                ["heal"] = Track("heal", (v, p) => item.Heal = input.Int64(v, p)),               // sous-lot 12.6 (version 2)
                ["cooldownMs"] = Track("cooldownMs", (v, p) => item.CooldownMs = input.Int64(v, p)),
                ["guard"] = Track("guard", (v, p) => item.Guard = ReadGuard(input, v, p)),   // sous-lot V1.2 (version 3)
                ["icon"] = (v, p) => item.Icon = input.Text(v, p),
                ["fits"] = Track("fits", (v, p) => item.Fits = input.ReadLimitedList(v, p, ItemValidator.MaxFits, n => $"{n} arbres, au plus {ItemValidator.MaxFits}.",
                    (e, ip) => input.Text(e, ip))),
                ["named"] = Track("named", (v, p) => item.Named = input.Boolean(v, p)),   // sous-lot V1.3 (version 4)
                ["set"] = Track("set", (v, p) => item.Set = input.Text(v, p)),
                ["effects"] = Track("effects", (v, p) => item.Effects = EquipmentEffectJsonReader.Read(input, v, p, withId: false)),
                ["boon"] = Track("boon", (v, p) => item.Boon = input.Text(v, p)),   // sous-lot V1.8c (version 7)
                ["quality"] = Track("quality", (v, p) => item.Quality = input.Text(v, p)),
                ["craftQuality"] = Track("craftQuality", (v, p) => item.CraftQuality = input.Boolean(v, p)),   // concours de pâtisserie (version 8)
                ["bag"] = Track("bag", (v, p) => item.Bag = input.Int32(v, p)),   // V3.17 (version 9) : sac
            });
            return ok ? item : null;
        }

        /// <summary>Sous-lot V1.2 : une place d'équipement.</summary>
        private static SlotData? ReadSlot(JsonInput input, JsonElement element, string path)
        {
            var slot = new SlotData();
            Action<JsonElement, string> Track(string name, Action<JsonElement, string> read) => (v, p) =>
            {
                slot.Present.Add(name);
                read(v, p);
            };
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => slot.Id = input.Text(v, p),
                ["accepts"] = Track("accepts", (v, p) => slot.Accepts = input.Text(v, p)),
                ["group"] = Track("group", (v, p) => slot.Group = input.Text(v, p)),
                ["required"] = Track("required", (v, p) => slot.Required = input.Boolean(v, p)),
                ["requiredBy"] = Track("requiredBy", (v, p) => slot.RequiredBy = input.ReadLimitedList(v, p, 64, n => $"{n} classes, au plus 64.", (e, ip) => input.Text(e, ip))),
                ["guard"] = Track("guard", (v, p) => slot.Guard = input.Boolean(v, p)),
                ["effects"] = Track("effects", (v, p) => slot.Effects = input.Boolean(v, p)),   // sous-lot V1.3 (version 4)
            });
            return ok ? slot : null;
        }

        /// <summary>Sous-lot V1.2 : un objet de départ.</summary>
        private static StartingItemData? ReadStarting(JsonInput input, JsonElement element, string path)
        {
            var s = new StartingItemData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["item"] = (v, p) => s.Item = input.Text(v, p),
                ["class"] = (v, p) => s.Class = input.Text(v, p),
            });
            return ok ? s : null;
        }

        /// <summary>Sous-lot V1.2 : la garde d'un bouclier.</summary>
        private static ItemGuardData? ReadGuard(JsonInput input, JsonElement element, string path)
        {
            var g = new ItemGuardData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                [EdS.Domain.Combat.ShieldGuard.DamageReductionId] = (v, p) => g.DamageReduction = input.Decimal(v, p),
                [EdS.Domain.Combat.ShieldGuard.CostPerBlockId] = (v, p) => g.CostPerBlock = input.Int32(v, p),
                [EdS.Domain.Combat.ShieldGuard.ParryWindowMsId] = (v, p) => g.ParryWindowMs = input.Int64(v, p),
            });
            return ok ? g : null;
        }

        private static LootTableData? ReadTable(JsonInput input, JsonElement element, string path)
        {
            var table = new LootTableData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => table.Id = input.Text(v, p),
                ["drops"] = (v, p) => table.Drops = input.ReadLimitedList(v, p, ItemValidator.MaxDrops, n => $"{n} objets, au plus {ItemValidator.MaxDrops}.",
                    (e, ip) => ReadDrop(input, e, ip)),
            });
            return ok ? table : null;
        }

        private static LootDropData? ReadDrop(JsonInput input, JsonElement element, string path)
        {
            var drop = new LootDropData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["item"] = (v, p) => drop.Item = input.Text(v, p),
                ["count"] = (v, p) => drop.Count = input.Int32(v, p),
                ["chancePercent"] = (v, p) => drop.ChancePercent = input.Int32(v, p),
            });
            return ok ? drop : null;
        }
    }
}
