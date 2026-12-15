using System.Collections.Generic;
using System.IO;
using System.Linq;
using System;
using EdS.Data.Json.Text;
using EdS.Data.Scenarios;
using EdS.Data.Validation;
using EdS.Domain.Combat;
using EdS.Domain.Space;

namespace EdS.Data.Json
{
    /// <summary>
    /// Adaptateur System.Text.Json pour les scénarios (<c>kind: "scenario"</c>). Il ne vérifie que la forme ;
    /// tout le reste est délégué au validateur commun <see cref="ScenarioValidator"/>.
    /// </summary>
    public static class ScenarioJsonReader
    {
        public static ScenarioLoadResult ReadFile(string path, GameData data) => ReadFile(path, data, area: false);

        /// <summary>
        /// Sous-lot V2.28c : <paramref name="area"/> vrai : le scénario est l'<b>aire</b> d'une zone à région, simulée par secteurs (jusqu'à
        /// <see cref="EdS.Domain.Space.SpaceLimits.MaxAreaObstacles"/> obstacles, chaque secteur vérifié par le validateur des zones). Faux :
        /// un scénario simulé d'un bloc (au plus 256 obstacles, refusé dès la validation sinon).
        /// </summary>
        public static ScenarioLoadResult ReadFile(string path, GameData data, bool area)
        {
            var report = new ValidationReport();
            return Read(JsonInput.ReadFile(path, report), data, report, area);
        }

        public static ScenarioLoadResult Read(string json, GameData data) => Read(json, data, area: false);

        /// <summary>Sous-lot V2.28c : voir <see cref="ReadFile(string, GameData, bool)"/>.</summary>
        public static ScenarioLoadResult Read(string json, GameData data, bool area)
        {
            var report = new ValidationReport();
            return Read(JsonInput.Utf8(json, report), data, report, area);
        }

        private static ScenarioLoadResult Read(byte[]? json, GameData data, ValidationReport report, bool area)
        {
            if (json is null) return ScenarioValidator.Validate(new ScenarioDocument(), data, report);
            var document = new ScenarioDocument();
            JsonHeader header = JsonInput.Parse(json, report, (input, element) => document.Data = ReadData(input, element, "$.data", data.Rules.Combat, area));
            document.SchemaVersion = header.SchemaVersion;
            document.Kind = header.Kind;
            document.ContentVersion = header.ContentVersion;
            return ScenarioValidator.Validate(document, data, report, area);
        }

        /// <summary>
        /// Lit le contenu d'un scénario ; sert aussi pour le scénario recopié dans l'en-tête d'un journal. Lot 7.1 : les
        /// tableaux de combattants et de commandes sont comparés aux limites configurées <b>avant</b> la construction de
        /// leurs éléments ; un tableau trop long donne une seule erreur, avec le même message que l'admission du domaine.
        /// </summary>
        internal static ScenarioData? ReadData(JsonInput input, JsonElement element, string path, CombatRules limits, bool area = false)
        {
            var data = new ScenarioData();
            // Sous-lot V2.26 (recyclage des places) : une session de zone complétée peut compter plus d'identités que de places (jusqu'à la
            // borne technique) ; un combat fermé garde la limite d'avant. La validation du combat juge ensuite selon le mode.
            bool zoneMode = element.ValueKind == JsonValueKind.Object
                && element.EnumerateObject().Any(property => property.Name == "zone" && property.Value.ValueKind == JsonValueKind.True);
            int maxCombatants = zoneMode ? Math.Max(limits.MaxCombatants, CombatRules.MaxSessionCombatants) : limits.MaxCombatants;
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["seed"] = (v, p) => data.Seed = input.Int64(v, p),
                ["durationMs"] = (v, p) => data.DurationMs = input.Int64(v, p),
                ["zone"] = (v, p) => data.Zone = input.Boolean(v, p),   // sous-lot 12.1 (schéma 10)
                // Sous-lot V2.4 (schéma 16) : trêves entre équipes de créatures, paires [équipe, équipe].
                ["truces"] = (v, p) => data.Truces = input.ReadLimitedList(v, p, CombatSetup.MaxTruces,
                    n => $"{n} trêves, au plus {CombatSetup.MaxTruces}.", (e, ip) => input.ReadLimitedList(e, ip, 2,
                        n => $"{n} équipes, une trêve en lie deux.", (t, tp) => input.Text(t, tp))),
                ["space"] = (v, p) =>   // sous-lot 11.4 (schéma 5)
                {
                    data.Present.Add("space");
                    data.Space = ReadSpace(input, v, p, zoneMode && area);
                },
                ["combatants"] = (v, p) => data.Combatants = input.ReadLimitedList(v, p, maxCombatants,
                    n => zoneMode ? $"{n} combattants dans la session de zone, au plus {maxCombatants} (borne technique)."
                        : $"{n} combattants, au plus {maxCombatants} (combat.limits.maxCombatants).", (e, ip) => ReadCombatant(input, e, ip)),
                ["commands"] = (v, p) => data.Commands = input.ReadLimitedList(v, p, limits.MaxCommands,
                    n => $"{n} commandes, au plus {limits.MaxCommands} (combat.limits.maxCommands).", (e, ip) => ReadCommand(input, e, ip)),
            });
            return ok ? data : null;
        }

        private static CombatantData? ReadCombatant(JsonInput input, JsonElement element, string path)
        {
            var c = new CombatantData();
            Action<JsonElement, string> Track(string name, Action<JsonElement, string> read) => (v, p) =>
            {
                c.Present.Add(name);
                read(v, p);
            };
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => c.Id = input.Text(v, p),
                ["type"] = (v, p) => c.Type = input.Text(v, p),
                ["team"] = (v, p) => c.Team = input.Text(v, p),
                ["initiative"] = (v, p) => c.Initiative = input.Int32(v, p),
                ["class"] = Track("class", (v, p) => c.Class = input.Text(v, p)),
                ["build"] = Track("build", (v, p) => c.Build = ReadBuild(input, v, p)),
                ["gear"] = Track("gear", (v, p) => c.Gear = ReadIntegerMap(input, v, p)),   // sous-lot 12.3 (schéma 11)
                ["consumables"] = Track("consumables", (v, p) => c.Consumables = input.ReadLimitedList(v, p, CombatSetup.MaxConsumables,   // 12.6 (schéma 12)
                    n => $"{n} objets de soin, au plus {CombatSetup.MaxConsumables}.", (e, ip) => ReadConsumable(input, e, ip))),
                ["shield"] = Track("shield", (v, p) => c.Shield = ReadShield(input, v, p)),   // sous-lot V1.2 (schéma 13)
                ["mount"] = Track("mount", (v, p) => c.Mount = ReadMount(input, v, p)),   // sous-lot V2.28d (2) (schéma 22)
                ["equipment"] = Track("equipment", (v, p) => c.Equipment = input.ReadLimitedList(v, p, EquipmentEffect.MaxPerCharacter,   // V1.3 (schéma 14)
                    n => $"{n} sources d'effets, au plus {EquipmentEffect.MaxPerCharacter}.", (e, ip) => EquipmentEffectJsonReader.Read(input, e, ip, withId: true))),
                ["armor"] = Track("armor", (v, p) => c.Armor = input.Decimal(v, p)),
                ["magicResistance"] = Track("magicResistance", (v, p) => c.MagicResistance = input.Decimal(v, p)),
                ["statusResistance"] = Track("statusResistance", (v, p) => c.StatusResistance = input.Decimal(v, p)),
                ["health"] = Track("health", (v, p) => c.Health = input.Int64(v, p)),   // sous-lot 11.1 (schéma 4)
                ["target"] = Track("target", (v, p) => c.Target = input.NullableText(v, p)),
                ["firstAttackMs"] = Track("firstAttackMs", (v, p) => c.FirstAttackMs = input.Int64(v, p)),
                ["intervalMs"] = Track("intervalMs", (v, p) => c.IntervalMs = input.Int64(v, p)),
                ["attacks"] = Track("attacks", (v, p) => c.Attacks = input.ReadList(v, p, (e, ip) => ReadAttack(input, e, ip))),
                ["triggers"] = Track("triggers", (v, p) => c.Triggers = TriggerJsonReader.ReadList(input, v, p)),
                // Sous-lot 11.4 (schéma 5) : place de départ.
                ["position"] = Track("position", (v, p) => c.Position = ReadPoint(input, v, p)),
                ["facing"] = Track("facing", (v, p) => c.Facing = ReadPoint(input, v, p)),
                ["radius"] = Track("radius", (v, p) => c.Radius = input.Decimal(v, p)),
                ["speed"] = Track("speed", (v, p) => c.Speed = input.Decimal(v, p)),
                ["arrivalMs"] = Track("arrivalMs", (v, p) => c.ArrivalMs = input.Int64(v, p)),   // sous-lot 11.4d (schéma 7)
                ["behavior"] = Track("behavior", (v, p) => c.Behavior = ReadBehavior(input, v, p)),   // sous-lot 11.5 (schéma 8)
                ["carried"] = Track("carried", (v, p) => c.Carried = ReadCarried(input, v, p)),   // sous-lot V2.26 (schéma 18)
                ["companion"] = Track("companion", (v, p) => c.Companion = ReadCompanion(input, v, p)),   // compagnons (schéma 21)
                ["companionDamagePercent"] = Track("companionDamagePercent", (v, p) => c.CompanionDamagePercent = input.Int32(v, p)),   // V3.23.5 (schéma 27)
                ["aloof"] = Track("aloof", (v, p) => c.Aloof = input.Boolean(v, p)),   // V3.23.5 (schéma 27)
            });
            return ok ? c : null;
        }

        /// <summary>Sous-lot V2.26 (schéma 18) : état emporté d'un autre secteur.</summary>
        private static CarriedData? ReadCarried(JsonInput input, JsonElement element, string path)
        {
            var c = new CarriedData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["health"] = (v, p) => c.Health = input.Int64(v, p),
                ["endurance"] = (v, p) => c.Endurance = input.Int64(v, p),
                ["enduranceRegenMs"] = (v, p) => c.EnduranceRegenMs = input.Int64(v, p),
                ["resonance"] = (v, p) => c.Resonance = input.Int32(v, p),
                ["rampartCharges"] = (v, p) => c.RampartCharges = input.Int32(v, p),
                ["globalCooldownMs"] = (v, p) => c.GlobalCooldownMs = input.Int64(v, p),
                ["cooldowns"] = (v, p) => c.Cooldowns = ReadIntegerMap(input, v, p),
                ["consumableCooldownMs"] = (v, p) => c.ConsumableCooldownMs = input.Int64(v, p),
                ["mounted"] = (v, p) => c.Mounted = input.Boolean(v, p),   // sous-lot V2.28d (2) (schéma 22)
            });
            return ok ? c : null;
        }

        /// <summary>Compagnons (schéma 21) : ce qui fait d'un assaillant un compagnon.</summary>
        private static CompanionData? ReadCompanion(JsonInput input, JsonElement element, string path)
        {
            var c = new CompanionData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["owner"] = (v, p) => c.Owner = input.Text(v, p),
                ["bond"] = (v, p) => c.Bond = input.Int64(v, p),
                ["followDistance"] = (v, p) => c.FollowDistance = input.Decimal(v, p),
                ["leash"] = (v, p) => c.Leash = input.Decimal(v, p),
                ["bondWindowMs"] = (v, p) => c.BondWindowMs = input.Int64(v, p),
                ["coordinatedGain"] = (v, p) => c.CoordinatedGain = input.Int64(v, p),
                ["protectGain"] = (v, p) => c.ProtectGain = input.Int64(v, p),
                ["duo"] = (v, p) => c.Duo = ReadDuo(input, v, p),
            });
            return ok ? c : null;
        }

        /// <summary>Compagnons (schéma 21) : attaque à deux.</summary>
        private static DuoData? ReadDuo(JsonInput input, JsonElement element, string path)
        {
            var d = new DuoData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => d.Id = input.Text(v, p),
                ["rawDamage"] = (v, p) => d.RawDamage = input.Int64(v, p),
                ["damageType"] = (v, p) => d.DamageType = input.Text(v, p),
                ["telegraphMs"] = (v, p) => d.TelegraphMs = input.Int64(v, p),
                ["recoveryMs"] = (v, p) => d.RecoveryMs = input.Int64(v, p),
                ["range"] = (v, p) => d.Range = input.Decimal(v, p),
            });
            return ok ? d : null;
        }

        /// <summary>Sous-lot 11.5 : comportement d'un assaillant.</summary>
        private static BehaviorData? ReadBehavior(JsonInput input, JsonElement element, string path)
        {
            var b = new BehaviorData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["maxRange"] = (v, p) => b.MaxRange = input.Decimal(v, p),
                ["minRange"] = (v, p) => b.MinRange = input.Decimal(v, p),
                ["aggroRange"] = (v, p) => b.AggroRange = input.Decimal(v, p),
                ["encircle"] = (v, p) => b.Encircle = input.Boolean(v, p),
                ["pack"] = (v, p) => b.Pack = input.Boolean(v, p),   // sous-lot 11.9 (schéma 9)
                ["flee"] = (v, p) => b.Flee = input.Boolean(v, p),   // sous-lot V2.4 (schéma 16)
                ["wander"] = (v, p) => b.Wander = ReadWander(input, v, p),   // sous-lot V2.4.1 (schéma 17)
                ["route"] = (v, p) => b.Route = input.ReadLimitedList(v, p, Domain.Combat.RoutePoint.MaxPoints, n => $"{n} points, au plus {Domain.Combat.RoutePoint.MaxPoints}.", (e, ip) =>
                {
                    var r = new RoutePointData();
                    return input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["at"] = (v2, p2) => r.At = ReadPoint(input, v2, p2),
                        ["waitMs"] = (v2, p2) => r.WaitMs = input.Int64(v2, p2),
                    }) ? r : null;
                }),   // V3.23 (schéma 26)
            });
            return ok ? b : null;
        }

        /// <summary>Sous-lot V2.4.1 : errance d'une bête.</summary>
        private static WanderData? ReadWander(JsonInput input, JsonElement element, string path)
        {
            var w = new WanderData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["style"] = (v, p) => w.Style = input.Text(v, p),
                ["radius"] = (v, p) => w.Radius = input.Decimal(v, p),
                ["pace"] = (v, p) => w.Pace = input.Decimal(v, p),
                ["legMs"] = (v, p) => w.LegMs = input.Int64(v, p),
                ["pauseMs"] = (v, p) => w.PauseMs = ReadPair(input, v, p),
                ["group"] = (v, p) => w.Group = input.Text(v, p),
                ["lead"] = (v, p) => w.Lead = input.Boolean(v, p),
                ["spacing"] = (v, p) => w.Spacing = input.Decimal(v, p),
                ["points"] = (v, p) => w.Points = input.Int64(v, p),
            });
            return ok ? w : null;
        }

        /// <summary>Sous-lot V2.4.1 : tableau d'exactement deux entiers <c>[min, max]</c>.</summary>
        private static long[]? ReadPair(JsonInput input, JsonElement element, string path)
        {
            if (!input.RequireKind(element, JsonValueKind.Array, path, "tableau [min, max]")) return null;
            IReadOnlyList<JsonElement> items = element.EnumerateArray();
            if (items.Count != 2)
            {
                input.Report.Add(path, ValidationCode.WrongType, $"tableau de deux entiers [min, max] attendu ({items.Count} valeur(s)).", input.LineOf(path));
                return null;
            }
            long? min = input.Int64(items[0], path + "[0]"), max = input.Int64(items[1], path + "[1]");
            return min is long a && max is long b ? new[] { a, b } : null;
        }

        /// <summary>Sous-lot 11.4 : point ou direction, tableau d'exactement deux nombres <c>[x, z]</c>.</summary>
        internal static PointData? ReadPoint(JsonInput input, JsonElement element, string path)
        {
            if (!input.RequireKind(element, JsonValueKind.Array, path, "tableau [x, z]")) return null;
            IReadOnlyList<JsonElement> items = element.EnumerateArray();
            if (items.Count != 2)
            {
                input.Report.Add(path, ValidationCode.WrongType, $"tableau de deux nombres [x, z] attendu ({items.Count} valeur(s)).", input.LineOf(path));
                return null;
            }
            // Une coordonnée invalide est signalée sur le point lui-même : un seul message, pas de « champ absent » en plus.
            var point = new PointData { X = input.Decimal(items[0], path), Z = input.Decimal(items[1], path) };
            return point.X is null || point.Z is null ? null : point;
        }

        private static SpaceData? ReadSpace(JsonInput input, JsonElement element, string path, bool areaMode)
        {
            var space = new SpaceData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["bounds"] = (v, p) => space.Bounds = ReadBounds(input, v, p),
                // Sous-lot V2.28c (schéma 19) : l'aire d'une zone à région peut en avoir jusqu'à 4 096 (simulée par secteurs) ; tout scénario simulé
                // d'un bloc (un combat, une zone lue seule, une zone sans région, l'en-tête d'un journal) au plus 256.
                ["obstacles"] = (v, p) => space.Obstacles = input.ReadLimitedList(v, p, areaMode ? SpaceLimits.MaxAreaObstacles : SpaceLimits.MaxObstacles,
                    n => $"{n} obstacles, au plus {(areaMode ? SpaceLimits.MaxAreaObstacles : SpaceLimits.MaxObstacles)}.", (e, ip) => ReadObstacle(input, e, ip)),
            });
            return ok ? space : null;
        }

        private static BoundsData? ReadBounds(JsonInput input, JsonElement element, string path)
        {
            var bounds = new BoundsData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["min"] = (v, p) => bounds.Min = ReadPoint(input, v, p),
                ["max"] = (v, p) => bounds.Max = ReadPoint(input, v, p),
            });
            return ok ? bounds : null;
        }

        private static ObstacleData? ReadObstacle(JsonInput input, JsonElement element, string path)
        {
            var obstacle = new ObstacleData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => obstacle.Id = input.Text(v, p),
                ["points"] = (v, p) => obstacle.Points = input.ReadLimitedList(v, p, SpaceLimits.MaxVertices,
                    n => $"{n} sommets, au plus {SpaceLimits.MaxVertices}.", (e, ip) => ReadPoint(input, e, ip)),
                ["low"] = (v, p) => obstacle.Low = input.Boolean(v, p),   // sous-lot 11.9 (schéma 9)
            });
            return ok ? obstacle : null;
        }

        internal static BuildData? ReadBuild(JsonInput input, JsonElement element, string path)
        {
            var b = new BuildData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["level"] = (v, p) => b.Level = input.Int32(v, p),
                ["attributes"] = (v, p) => b.Attributes = ReadIntegerMap(input, v, p),
                ["talents"] = (v, p) => b.Talents = ReadIntegerMap(input, v, p),
                ["activeSkills"] = (v, p) => b.ActiveSkills = input.ReadList(v, p, (e, ip) => input.Text(e, ip)),
                ["ultimate"] = (v, p) => b.Ultimate = input.NullableText(v, p),
                ["passiveSkills"] = (v, p) => b.PassiveSkills = input.ReadList(v, p, (e, ip) => input.Text(e, ip)),
            });
            return ok ? b : null;
        }

        /// <summary>Objet « identifiant → entier » dont les clés sont libres (attributs, talents) ; ordre du fichier conservé.</summary>
        internal static List<KeyValuePair<string, int?>>? ReadIntegerMap(JsonInput input, JsonElement element, string path)
        {
            if (!input.RequireKind(element, JsonValueKind.Object, path, "objet")) return null;
            var map = new List<KeyValuePair<string, int?>>();
            foreach (JsonProperty property in input.UniqueProperties(element, path))
                map.Add(new KeyValuePair<string, int?>(property.Name, input.Int32(property.Value, path + "." + property.Name)));
            return map;
        }

        private static AttackData? ReadAttack(JsonInput input, JsonElement element, string path)
        {
            var a = new AttackData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => a.Id = input.Text(v, p),
                ["rawDamage"] = (v, p) => a.RawDamage = input.Int64(v, p),
                ["damageType"] = (v, p) => a.DamageType = input.Text(v, p),
                ["targeting"] = (v, p) => a.Targeting = input.Text(v, p),
                ["unblockable"] = (v, p) => a.Unblockable = input.Boolean(v, p),
                ["applies"] = (v, p) => a.Applies = input.ReadList(v, p, (e, ip) => ClassJsonReader.ReadApplication(input, e, ip)),
                // Sous-lot 11.4c (schéma 6) : forme, annonce, dimensions et défenses.
                ["shape"] = (v, p) => a.Shape = input.Text(v, p),
                ["telegraphMs"] = (v, p) => a.TelegraphMs = input.Int64(v, p),
                ["range"] = (v, p) => a.Range = input.Decimal(v, p),
                ["radius"] = (v, p) => a.Radius = input.Decimal(v, p),
                ["angle"] = (v, p) => a.Angle = input.Int32(v, p),
                ["width"] = (v, p) => a.Width = input.Decimal(v, p),
                ["center"] = (v, p) => a.Center = input.Text(v, p),
                ["persistentMs"] = (v, p) => a.PersistentMs = input.Int64(v, p),
                ["tickMs"] = (v, p) => a.TickMs = input.Int64(v, p),
                ["guardable"] = (v, p) => a.Guardable = input.Boolean(v, p),
                ["parryable"] = (v, p) => a.Parryable = input.Boolean(v, p),
                ["charge"] = (v, p) => a.Charge = input.Boolean(v, p),   // sous-lot 11.5 (schéma 8)
                ["push"] = (v, p) => a.Push = input.Decimal(v, p),   // sous-lot 11.9 (schéma 9)
                ["holdPosition"] = (v, p) => a.HoldPosition = input.Boolean(v, p),
                ["innerRadius"] = (v, p) => a.InnerRadius = input.Decimal(v, p),   // V3.23 (schéma 26) : l'anneau
                ["discs"] = (v, p) => a.Discs = input.ReadLimitedList(v, p, Domain.Combat.AttackDisc.MaxDiscs, n => $"{n} disques, au plus {Domain.Combat.AttackDisc.MaxDiscs}.", (e, ip) =>
                {
                    var d = new DiscData();
                    return input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["offset"] = (v2, p2) => d.Offset = ReadPoint(input, v2, p2),
                        ["delayMs"] = (v2, p2) => d.DelayMs = input.Int64(v2, p2),
                    }) ? d : null;
                }),
            });
            return ok ? a : null;
        }

        private static CommandData? ReadCommand(JsonInput input, JsonElement element, string path)
        {
            var c = new CommandData();
            Action<JsonElement, string> Track(string name, Action<JsonElement, string> read) => (v, p) =>
            {
                c.Present.Add(name);
                read(v, p);
            };
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["atMs"] = (v, p) => c.AtMs = input.Int64(v, p),
                ["actor"] = (v, p) => c.Actor = input.Text(v, p),
                ["skill"] = Track("skill", (v, p) => c.Skill = input.Text(v, p)),
                ["action"] = Track("action", (v, p) => c.Action = input.Text(v, p)),
                ["target"] = Track("target", (v, p) => c.Target = input.NullableText(v, p)),
                ["direction"] = Track("direction", (v, p) => c.Direction = ReadPoint(input, v, p)),   // sous-lot 11.4
                ["backward"] = Track("backward", (v, p) => c.Backward = input.Boolean(v, p)),       // sous-lot 11.9 (schéma 9)
                ["item"] = Track("item", (v, p) => c.Item = input.Text(v, p)),                     // sous-lot 12.6 (schéma 12)
                ["gear"] = Track("gear", (v, p) => c.Gear = ReadIntegerMap(input, v, p)),          // sous-lot V1.8d (schéma 15)
                ["companion"] = Track("companion", (v, p) => c.Companion = input.Text(v, p)),      // compagnons (schéma 21)
                ["order"] = Track("order", (v, p) => c.Order = input.Text(v, p)),                  // compagnons (schéma 21)
            });
            return ok ? c : null;
        }

        /// <summary>Sous-lot V2.28d (2) (schéma 22) : monture d'un personnage.</summary>
        private static MountData? ReadMount(JsonInput input, JsonElement element, string path)
        {
            var m = new MountData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["speed"] = (v, p) => m.Speed = input.Decimal(v, p),
            });
            return ok ? m : null;
        }

        /// <summary>Sous-lot V1.2 : garde du bouclier porté par un personnage.</summary>
        private static ShieldData? ReadShield(JsonInput input, JsonElement element, string path)
        {
            var s = new ShieldData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                [ShieldGuard.DamageReductionId] = (v, p) => s.DamageReduction = input.Decimal(v, p),
                [ShieldGuard.CostPerBlockId] = (v, p) => s.CostPerBlock = input.Int32(v, p),
                [ShieldGuard.ParryWindowMsId] = (v, p) => s.ParryWindowMs = input.Int64(v, p),
            });
            return ok ? s : null;
        }

        private static ConsumableData? ReadConsumable(JsonInput input, JsonElement element, string path)
        {
            var c = new ConsumableData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => c.Id = input.Text(v, p),
                ["heal"] = (v, p) => c.Heal = input.Int64(v, p),
                ["charges"] = (v, p) => c.Charges = input.Int32(v, p),
                ["cooldownMs"] = (v, p) => c.CooldownMs = input.Int64(v, p),
            });
            return ok ? c : null;
        }
    }
}
