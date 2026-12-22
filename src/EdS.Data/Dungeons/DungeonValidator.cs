using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EdS.Data.Exploration;
using EdS.Data.Items;
using EdS.Data.Scenarios;
using EdS.Data.Story;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Combat;
using EdS.Domain.Numerics;
using EdS.Domain.Space;

namespace EdS.Data.Dungeons
{
    /// <summary>
    /// V3.21 (donjons au max) : validateur unique du catalogue des donjons (<c>kind: "dungeons"</c>, version 1), contre les zones reliées, les
    /// scénarios des pièges, le catalogue d'objets, les textes et l'exploration (énigmes qui ouvrent les portes fermées). Erreurs au chemin
    /// précis (<c>$.data.traps[3].disarm.position</c>). Ce qu'il prouve :
    /// <list type="bullet">
    /// <item>donjons : identifiants uniques, zones connues du dessous, chacune d'un seul donjon ; dernier chef pris dans les chefs de sa zone ;
    /// sceau du réveil dans un niveau du donjon, dégagé, à <see cref="SealDoorGap"/> m au moins des portes ; récompenses bornées, au moins une ;</item>
    /// <item>pièges : combattant « piege_&lt;id&gt; » de son scénario, de l'équipe <see cref="TrapTeam"/>, immortel (PV infinis), sans
    /// déclencheur ni cible ni compagnon, qui ne bouge pas (vitesse minimale, distance maximale à sa cible de <see cref="AssailantBehavior.MaxDistance"/>
    /// m, ni meute, ni cercle, ni fuite, ni errance) ; ses attaques sont toutes des zones annoncées (cercle ou zone persistante autour de lui,
    /// bande, cône ; jamais un coup dirigé ni un cercle posé sur la cible, qui le suivrait partout), de portée au plus <see cref="MaxReach"/> m
    /// et de dégâts bruts au plus <see cref="MaxTrapDamage"/>, sans charge ; son danger reste à <see cref="DoorGap"/> m au moins (de plus que sa
    /// portée) de chaque porte et de chaque point sûr ; la zone, ses créatures et tous ses pièges ensemble forment un combat valide pour le
    /// moteur (place libre, annonces évitables : <see cref="CombatSetup.Validate()"/>) ; désarmement sur le mécanisme (à
    /// <see cref="MaxActionGap"/> m au plus) ou par un levier hors de son danger ; marée seulement dans un niveau à marée ;</item>
    /// <item>portes fermées : porte connue de sa zone, découverte requise de l'exploration, faisable sans passer une porte fermée.</item>
    /// </list>
    /// </summary>
    public static class DungeonValidator
    {
        public const string Kind = "dungeons";

        /// <summary>
        /// Version 2 (V3.24.4, donjons héroïques : bloc <c>heroic</c> des règles communes et <c>heroic</c> facultatif d'un donjon) ; la version 1
        /// (V3.21) est encore lue, sans Héroïque.
        /// </summary>
        public const int CurrentSchemaVersion = 2;

        /// <summary>V3.24.4 : version où l'Héroïque entre dans le catalogue.</summary>
        public const int HeroicSince = 2;

        /// <summary>V3.24.4 : règles de l'Héroïque au plus ; temps d'un palier (s) ; réglages bornés de chaque genre de règle.</summary>
        public const int MaxHeroicRules = 8, MinTierSeconds = 30, MaxTierSeconds = 7200, MinEnragedPercent = 105, MaxEnragedPercent = 300,
            MinRearmSeconds = 5, MaxRearmSeconds = 600, MinNoticePercent = 20, MaxNoticePercent = 90;

        /// <summary>V3.24.4 : noms des paliers de temps dans les faits, dans l'ordre de <see cref="HeroicTier"/> (bronze, argent, or).</summary>
        public static readonly IReadOnlyList<string> TierNames = new[] { "bronze", "argent", "or" };

        /// <summary>V3.24.4 : genres des règles de l'Héroïque, dans l'ordre de <see cref="HeroicRuleKind"/>.</summary>
        public static readonly IReadOnlyList<string> HeroicRuleKinds = new[] { "noHeal", "enraged", "trapsAwake", "darkness", "oneCompanion" };

        /// <summary>V3.24.4 : la pierre de l'Héroïque est à cette distance au moins du sceau (deux touches d'action à des places distinctes).</summary>
        public static readonly Fixed StoneSealGap = Fixed.FromInt(5);

        /// <summary>
        /// Essai joué du 21 décembre 2026 (la pierre de la chapelle, au milieu des cierges, ne prenait jamais la touche d'action) : la pierre de
        /// l'Héroïque est à cette distance au moins de tout ce que l'exploration et les secrets donnent à toucher dans sa zone (trésor, pierre
        /// gravée, élément d'énigme, trace, cloche) : portée de 2 m, rayon du personnage (0,5 m), et 0,5 m de marge. Debout sur la pierre, rien
        /// de cela n'est donc à portée.
        /// </summary>
        public static readonly Fixed StoneTouchGap = Fixed.FromInt(3);

        /// <summary>
        /// La pierre est à cette distance au moins de la place où se désarme un piège (levier, mécanisme) : ils ne se touchent pas, et la
        /// touche d'action va au plus proche des deux.
        /// </summary>
        public static readonly Fixed StoneTrapGap = Fixed.FromInt(1);

        /// <summary>Comme <see cref="StoneTouchGap"/>, pour un Écho-souvenir, qui se regarde de plus loin (3 m).</summary>
        public static readonly Fixed StoneEchoGap = Fixed.FromInt(4);

        /// <summary>Équipe des pièges : en trêve avec toutes les équipes de leur zone (le monde l'ajoute), ennemie des personnages.</summary>
        public const string TrapTeam = "pieges";

        /// <summary>Début de l'identifiant du combattant d'un piège.</summary>
        public const string TrapPrefix = "piege_";

        public const int MaxDungeons = 16, MaxTraps = 96, MaxLocks = 32, MaxZonesPerDungeon = 8, MaxRanks = 5, MaxRewardItems = 8, MaxCooldownDays = 30;

        /// <summary>Force d'un rang du réveil, en pour cent : plus fort que la zone, borné (le validateur des zones borne le reste).</summary>
        public const int MinPercent = 110, MaxPercent = 400;

        /// <summary>Dégâts bruts d'une attaque de piège au niveau de base (portés ensuite au niveau du lieu comme ceux des créatures).</summary>
        public const long MaxTrapDamage = 40;

        public const long MaxMoney = 1_000_000, MaxXp = 100_000;

        public static readonly Fixed MaxReach = Fixed.FromInt(8);

        /// <summary>Le danger d'un piège reste à cette distance de chaque porte et de chaque point sûr (m, en plus de sa portée).</summary>
        public static readonly Fixed DoorGap = Fixed.FromInt(4);

        /// <summary>Le mécanisme d'un piège (désarmement par action) est à cette distance au plus de son centre (m).</summary>
        public static readonly Fixed MaxActionGap = Fixed.FromInt(3);

        /// <summary>Un sceau d'Érance est à cette distance au moins de chaque porte (deux touches d'action à des places distinctes).</summary>
        public static readonly Fixed SealDoorGap = Fixed.FromInt(5);

        public static readonly Fixed MinNotice = Fixed.FromInt(2), MaxNotice = Fixed.FromInt(20);

        /// <summary>Dégagement d'une place (sceau, levier, mécanisme).</summary>
        public static readonly Fixed Clearance = Fixed.FromInt(1);

        /// <summary>Genres de pièges, dans l'ordre de <see cref="TrapKind"/>.</summary>
        public static readonly IReadOnlyList<string> TrapKinds = new[] { "pointes", "flechettes", "pierres", "gaz", "lames", "maree" };

        public static readonly IReadOnlyList<string> DisarmKinds = new[] { "action", "levier" };

        private static readonly Regex LocalId = new Regex(@"^[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant);
        private static readonly Regex TextKey = new Regex(@"^text(\.[a-z0-9_]+)+\z", RegexOptions.CultureInvariant);

        /// <summary>Nom de scénario d'un piège admis (« zones/crypte_chapelle_pieges ») : pas de chemin vers ailleurs.</summary>
        public static readonly Regex ScenarioName = new Regex(@"^zones/[a-z][a-z0-9_]*\z", RegexOptions.CultureInvariant);

        /// <summary>Le combattant <paramref name="team"/> est-il un piège (équipe <see cref="TrapTeam"/>) ?</summary>
        public static bool IsTrapTeam(string? team) => team == TrapTeam;

        /// <param name="zones">Les zones reliées (la zone de départ et celles où mènent ses portes).</param>
        /// <param name="scenarios">Les scénarios des pièges, lus, par nom (« zones/crypte_chapelle_pieges ») ; un nom absent est une erreur.</param>
        /// <param name="exploration">L'exploration (découvertes requises des portes fermées) ; null : leur clé n'est vérifiée que dans sa forme.</param>
        /// <param name="skipUnlinked">Données d'essai réduites : un donjon, un piège ou une porte fermée d'une zone non reliée est laissé de côté.</param>
        public static DungeonLoadResult Validate(DungeonDocument document, IReadOnlyList<ZoneDefinition> zones, ItemCatalog items, TextCatalog? texts,
            IReadOnlyDictionary<string, ScenarioLoadResult> scenarios, ExplorationBook? exploration, ValidationReport? report = null, bool skipUnlinked = false)
        {
            if (document is null) throw new ArgumentNullException(nameof(document));
            if (zones is null) throw new ArgumentNullException(nameof(zones));
            if (items is null) throw new ArgumentNullException(nameof(items));
            if (scenarios is null) throw new ArgumentNullException(nameof(scenarios));
            ValidationReport r = report ?? new ValidationReport();
            int version = document.SchemaVersion == 1 ? 1 : CurrentSchemaVersion;   // V3.24.4 : la version 1 est encore lue (sans Héroïque)
            if (!HeaderValidator.Validate(document.SchemaVersion, document.Kind, document.ContentVersion, Kind, version, r))
                return new DungeonLoadResult(r, null);
            if (!(document.Data is DungeonCatalogData d)) { Missing(r, "$.data", "données"); return new DungeonLoadResult(r, null); }
            var c = new Checker(r, zones, items, texts, scenarios, exploration, skipUnlinked);
            EranceRules? erance = c.Erance(d.Erance);
            HeroicRules? heroic = c.Heroic(d.Heroic, version);
            List<Dungeon> dungeons = c.Dungeons(d.Dungeons, version, heroic);
            List<DungeonTrap> traps = c.Traps(d.Traps);
            List<DoorLock> locks = c.Locks(d.Locks);
            c.CheckTogether(traps);
            c.CheckStones(dungeons, traps);
            if (!r.IsValid || !c.Ok || erance is null) return new DungeonLoadResult(r, null);
            return new DungeonLoadResult(r, new DungeonBook(version, document.ContentVersion!, erance, dungeons, traps, locks, heroic));
        }

        /// <summary>Portée du danger d'une attaque de piège depuis son centre (m), ou null pour une forme refusée aux pièges.</summary>
        public static Fixed? ReachOf(AssailantAttack a)
        {
            if (a is null) throw new ArgumentNullException(nameof(a));
            switch (a.Shape)
            {
                case AttackShape.Circle:
                case AttackShape.Persistent:
                    return a.Center == ShapeCenter.Self ? a.Radius : null;
                case AttackShape.Line:
                    return a.Range is Fixed range && a.Width is Fixed width ? checked(range + width / Fixed.FromInt(2)) : (Fixed?)null;
                case AttackShape.Cone:
                    return a.Range;
                default:
                    return null;
            }
        }

        /// <summary>
        /// La zone <paramref name="zone"/> avec ses pièges : ses combattants, puis <paramref name="traps"/> (présents dès le départ), et une
        /// trêve entre l'équipe des pièges et chaque autre équipe d'assaillants de la zone et des pièges ; rien d'autre ne change. Sert au
        /// validateur (combat complet valide) et au monde (trêves de la session).
        /// </summary>
        public static CombatSetup WithTraps(CombatSetup zone, IEnumerable<AssailantSetup> traps)
        {
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            List<AssailantSetup> list = (traps ?? throw new ArgumentNullException(nameof(traps))).ToList();
            return new CombatSetup(zone.Seed, zone.DurationMs, zone.Stats, zone.Damage, zone.Progression, zone.Combat, zone.Combatants.Concat(list), zone.Commands,
                zone.Data, zone.Space, zone.Zone, TrapTruces(zone, extraTeams: null));
        }

        /// <summary>
        /// Les trêves de <paramref name="zone"/>, plus une trêve entre les pièges et chaque équipe d'assaillants de la zone (ou de
        /// <paramref name="extraTeams"/> : équipes des créatures qui peuvent y entrer plus tard), jamais avec une équipe de personnages.
        /// </summary>
        public static IReadOnlyList<TeamTruce> TrapTruces(CombatSetup zone, IEnumerable<string>? extraTeams)
        {
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            var characters = new HashSet<string>(zone.Combatants.Where(c => !(c is AssailantSetup)).Select(c => c.Team), StringComparer.Ordinal);
            var teams = zone.Combatants.OfType<AssailantSetup>().Select(a => a.Team).Concat(extraTeams ?? Array.Empty<string>())
                .Where(t => t != TrapTeam && !characters.Contains(t)).Distinct(StringComparer.Ordinal).OrderBy(t => t, StringComparer.Ordinal).ToList();
            var truces = zone.Truces.ToList();
            foreach (string team in teams)
                if (!truces.Any(t => (t.A == TrapTeam && t.B == team) || (t.B == TrapTeam && t.A == team))) truces.Add(new TeamTruce(TrapTeam, team));
            return truces;
        }

        /// <summary>
        /// La zone <paramref name="zone"/> prête à recevoir ses pièges : une trêve entre les pièges et chaque équipe de ses créatures et de ses
        /// chefs ; la même zone si le catalogue n'y a aucun piège.
        /// </summary>
        public static ZoneDefinition Trapped(ZoneDefinition zone, DungeonBook? book)
        {
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            if (book is null || !book.TrapsIn(zone.Id).Any()) return zone;
            return zone.WithTruces(TrapTruces(zone.Setup, zone.Bosses.SelectMany(b => b.Forms).Select(f => f.Team)));
        }

        private static int IndexIn(IReadOnlyList<string> list, string value)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == value) return i;
            return -1;
        }

        private static void Missing(ValidationReport report, string path, string what)
        {
            if (!report.HasErrorAtOrAbove(path)) report.Add(path, ValidationCode.MissingField, $"champ obligatoire absent ({what}).");
        }

        private sealed class Checker
        {
            private readonly ValidationReport _r;
            private readonly IReadOnlyList<ZoneDefinition> _zones;
            private readonly ItemCatalog _items;
            private readonly TextCatalog? _texts;
            private readonly IReadOnlyDictionary<string, ScenarioLoadResult> _scenarios;
            private readonly ExplorationBook? _exploration;
            private readonly bool _skip;
            private readonly Dictionary<string, string> _zoneOwner = new Dictionary<string, string>(StringComparer.Ordinal);
            private readonly List<(DungeonTrap Trap, string Path)> _trapPaths = new List<(DungeonTrap, string)>();

            public bool Ok { get; private set; } = true;

            public Checker(ValidationReport r, IReadOnlyList<ZoneDefinition> zones, ItemCatalog items, TextCatalog? texts,
                IReadOnlyDictionary<string, ScenarioLoadResult> scenarios, ExplorationBook? exploration, bool skip)
            {
                _r = r;
                _zones = zones;
                _items = items;
                _texts = texts;
                _scenarios = scenarios;
                _exploration = exploration;
                _skip = skip;
            }

            private void Error(string path, ValidationCode code, string message)
            {
                _r.Add(path, code, message);
                Ok = false;
            }

            private void Need(string path, string what)
            {
                Missing(_r, path, what);
                Ok = false;
            }

            private bool Linked(string? zone) => zone != null && _zones.Any(z => z.Id == zone);

            private string? Id(string? id, string path, HashSet<string> seen, string what)
            {
                if (id is null) { Need(path, "identifiant"); return null; }
                if (id.Length > 48 || !LocalId.IsMatch(id)) { Error(path, ValidationCode.InvalidValue, $"identifiant « {id} » invalide : minuscules, chiffres et « _ », 48 caractères au plus."); return null; }
                if (!seen.Add(id)) { Error(path, ValidationCode.DuplicateId, $"« {id} » déjà donné parmi les {what}."); return null; }
                return id;
            }

            private string? Text(string? key, string path, string what)
            {
                if (key is null) { Need(path, what); return null; }
                if (key.Length > 200 || !TextKey.IsMatch(key)) { Error(path, ValidationCode.InvalidValue, $"clé de texte « {key} » mal formée : « text.… »."); return null; }
                if (_texts != null && !_texts.Has(key)) { Error(path, ValidationCode.UnknownReference, $"texte « {key} » absent des textes."); return null; }
                return key;
            }

            private ZoneDefinition? Zone(string? id, string path)
            {
                if (id is null) { Need(path, "zone"); return null; }
                ZoneDefinition? zone = _zones.FirstOrDefault(z => z.Id == id);
                if (zone is null) Error(path, ValidationCode.UnknownReference, $"zone « {id} » inconnue (zones reliées : {string.Join(", ", _zones.Select(z => z.Id))}).");
                return zone;
            }

            private GroundVector? Place(PointData? p, string path, ZoneDefinition? zone, string who)
            {
                if (p?.X is null || p.Z is null) { Need(path, $"place {who} [x, z]"); return null; }
                var at = new GroundVector(p.X.Value, p.Z.Value);
                if (zone?.Setup.Space is CombatSpace space && ZoneValidator.Clear(at, Clearance, space, who) is string why)
                { Error(path, ValidationCode.InvalidValue, why); return null; }
                return at;
            }

            private static long Distance2(GroundVector a, GroundVector b)
            {
                long dx = checked(a.X.Raw - b.X.Raw), dz = checked(a.Z.Raw - b.Z.Raw);
                return checked(dx * dx + dz * dz);
            }

            private static bool Closer(GroundVector a, GroundVector b, Fixed meters) => Distance2(a, b) < checked(meters.Raw * meters.Raw);

            private DungeonRewards? Rewards(Exploration.ExplorationRewardsData? x, string path)
            {
                if (x is null) { Need(path, "récompenses"); return null; }
                bool good = true;
                var items = new List<(string, int)>();
                if (x.Items != null)
                {
                    if (x.Items.Count > MaxRewardItems) { Error(path + ".items", ValidationCode.LimitExceeded, $"au plus {MaxRewardItems} objets."); good = false; }
                    else
                        for (int i = 0; i < x.Items.Count; i++)
                        {
                            string p = $"{path}.items[{i}]";
                            if (x.Items[i]?.Item is not string item || !_items.TryGetItem(item, out ItemDefinition def)) { Error(p + ".item", ValidationCode.UnknownReference, $"objet inconnu « {x.Items[i]?.Item} »."); good = false; }
                            else if (x.Items[i]!.Count is not int count || count < 1 || count > def.Stack) { Error(p + ".count", ValidationCode.OutOfRange, $"quantité hors de [1, {def.Stack}]."); good = false; }
                            else if (items.Any(t => t.Item1 == item)) { Error(p + ".item", ValidationCode.DuplicateId, $"objet « {item} » déjà donné."); good = false; }
                            else items.Add((item, count));
                        }
                }
                long money = x.Money ?? 0, xp = x.Xp ?? 0;
                if (money < 0 || money > MaxMoney) { Error(path + ".money", ValidationCode.OutOfRange, $"or hors de [0, {MaxMoney}] sous."); good = false; }
                if (xp < 0 || xp > MaxXp) { Error(path + ".xp", ValidationCode.OutOfRange, $"expérience hors de [0, {MaxXp}]."); good = false; }
                if (!good) return null;
                if (items.Count == 0 && money == 0 && xp == 0) { Error(path, ValidationCode.InvalidValue, "au moins une récompense (objet, or ou expérience)."); return null; }
                return new DungeonRewards(items, money, xp);
            }

            // --- Réveil renforcé ---------------------------------------------------------------------------------------------------

            public EranceRules? Erance(EranceRulesData? x)
            {
                const string path = "$.data.erance";
                if (x is null) { Need(path, "règles du réveil renforcé"); return null; }
                if (x.Percents is null) { Need(path + ".percents", "force de chaque rang"); return null; }
                if (x.Percents.Count < 1 || x.Percents.Count > MaxRanks) { Error(path + ".percents", ValidationCode.OutOfRange, $"de 1 à {MaxRanks} rangs."); return null; }
                var percents = new List<int>();
                for (int i = 0; i < x.Percents.Count; i++)
                {
                    string p = $"{path}.percents[{i}]";
                    if (x.Percents[i] is not int v) { Need(p, "force du rang"); return null; }
                    if (v < MinPercent || v > MaxPercent) { Error(p, ValidationCode.OutOfRange, $"force hors de [{MinPercent}, {MaxPercent}] %."); return null; }
                    if (percents.Count > 0 && v <= percents[percents.Count - 1]) { Error(p, ValidationCode.InvalidValue, "chaque rang plus fort que le précédent."); return null; }
                    percents.Add(v);
                }
                if (x.CooldownDays is null) { Need(path + ".cooldownDays", "jours entre deux réveils"); return null; }
                if (x.CooldownDays < 0 || x.CooldownDays > MaxCooldownDays) { Error(path + ".cooldownDays", ValidationCode.OutOfRange, $"jours hors de [0, {MaxCooldownDays}]."); return null; }
                return new EranceRules(percents, x.CooldownDays.Value);
            }

            // --- Héroïque (V3.24.4, version 2) ---------------------------------------------------------------------------------

            /// <summary>
            /// Règles communes de l'Héroïque : facultatives ; inconnues en version 1. Force dans [<see cref="MinPercent"/>,
            /// <see cref="MaxPercent"/>] % ; de 2 à <see cref="MaxHeroicRules"/> règles d'identifiants uniques, chacune d'un genre connu avec le
            /// réglage de son genre et lui seul ; règles de la semaine : au moins deux règles connues, sans doublon.
            /// </summary>
            public HeroicRules? Heroic(HeroicRulesData? x, int version)
            {
                const string path = "$.data.heroic";
                if (x is null) return null;
                if (version < HeroicSince) { Error(path, ValidationCode.UnknownField, $"champ inconnu en version {version} (Héroïque : version {HeroicSince})."); return null; }
                bool good = true;
                if (x.Percent is null) { Need(path + ".percent", "force de l'Héroïque"); good = false; }
                else if (x.Percent < MinPercent || x.Percent > MaxPercent) { Error(path + ".percent", ValidationCode.OutOfRange, $"force hors de [{MinPercent}, {MaxPercent}] %."); good = false; }
                var rules = new List<HeroicRule>();
                if (x.Rules is null) { Need(path + ".rules", "règles de l'Héroïque"); good = false; }
                else if (x.Rules.Count < 2 || x.Rules.Count > MaxHeroicRules) { Error(path + ".rules", ValidationCode.OutOfRange, $"de 2 à {MaxHeroicRules} règles."); good = false; }
                else
                {
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    for (int i = 0; i < x.Rules.Count; i++)
                    {
                        string p = $"{path}.rules[{i}]";
                        if (x.Rules[i] is not HeroicRuleData rd) { Need(p, "règle"); good = false; continue; }
                        if (Rule(rd, p, seen) is HeroicRule rule) rules.Add(rule);
                        else good = false;
                    }
                }
                var week = new List<string>();
                if (x.Week is null) { Need(path + ".week", "règles de la semaine"); good = false; }
                else if (x.Week.Count < 2 || x.Week.Count > MaxHeroicRules) { Error(path + ".week", ValidationCode.OutOfRange, $"de 2 à {MaxHeroicRules} règles de la semaine."); good = false; }
                else
                    for (int i = 0; i < x.Week.Count; i++)
                    {
                        string p = $"{path}.week[{i}]";
                        string? id = x.Week[i];
                        if (id is null) { Need(p, "règle de la semaine"); good = false; }
                        else if (week.Contains(id)) { Error(p, ValidationCode.DuplicateId, $"règle « {id} » déjà tirable."); good = false; }
                        else if (good && !rules.Any(r => r.Id == id)) { Error(p, ValidationCode.UnknownReference, $"règle « {id} » inconnue des règles de l'Héroïque."); good = false; }
                        else week.Add(id);
                    }
                return good ? new HeroicRules(x.Percent!.Value, rules, week) : null;
            }

            private HeroicRule? Rule(HeroicRuleData x, string p, HashSet<string> seen)
            {
                string? id = Id(x.Id, p + ".id", seen, "règles de l'Héroïque");
                string? name = Text(x.Name, p + ".name", "nom de la règle");
                string? text = Text(x.Text, p + ".text", "texte de la règle");
                HeroicRuleKind? kind = null;
                if (x.Kind is null) Need(p + ".kind", "genre de la règle");
                else if (IndexIn(HeroicRuleKinds, x.Kind) is int k && k >= 0) kind = (HeroicRuleKind)k;
                else Error(p + ".kind", ValidationCode.InvalidValue, $"genre « {x.Kind} » inconnu : {string.Join(", ", HeroicRuleKinds)}.");
                if (kind is null) return null;
                bool good = true;
                // Chaque genre a son réglage, et seulement le sien (un réglage d'un autre genre serait sans effet : refusé).
                void Setting(int? value, string field, HeroicRuleKind owner, int min, int max, string what)
                {
                    if (kind == owner)
                    {
                        if (value is null) { Need(p + "." + field, what); good = false; }
                        else if (value < min || value > max) { Error(p + "." + field, ValidationCode.OutOfRange, $"{what} hors de [{min}, {max}]."); good = false; }
                    }
                    else if (value != null) { Error(p + "." + field, ValidationCode.InvalidValue, $"« {field} » ne vaut que pour le genre « {HeroicRuleKinds[(int)owner]} »."); good = false; }
                }
                Setting(x.DamagePercent, "damagePercent", HeroicRuleKind.Enraged, MinEnragedPercent, MaxEnragedPercent, "dégâts en pour cent");
                Setting(x.RearmSeconds, "rearmSeconds", HeroicRuleKind.TrapsAwake, MinRearmSeconds, MaxRearmSeconds, "secondes avant le réarmement");
                Setting(x.NoticePercent, "noticePercent", HeroicRuleKind.Darkness, MinNoticePercent, MaxNoticePercent, "attention aux pièges en pour cent");
                if (!good || id is null || name is null || text is null) return null;
                return new HeroicRule(id, kind.Value, name, text, x.DamagePercent ?? 100, x.RearmSeconds ?? 0, x.NoticePercent ?? 100);
            }

            /// <summary>
            /// L'Héroïque d'un donjon : sa règle (une des règles communes), la pierre (dans la zone du sceau, dégagée, à <see cref="SealDoorGap"/> m
            /// au moins des portes et à <see cref="StoneSealGap"/> m du sceau), les paliers (secondes dans [<see cref="MinTierSeconds"/>,
            /// <see cref="MaxTierSeconds"/>], bronze plus long que l'argent, plus long que l'or).
            /// </summary>
            private DungeonHeroic? DungeonHeroic(DungeonHeroicData x, string p, HeroicRules? rules, string? sealZone, GroundVector? seal)
            {
                bool good = true;
                string? rule = null;
                if (x.Rule is null) { Need(p + ".rule", "règle propre du donjon"); good = false; }
                else if (rules?.RuleOf(x.Rule) is null) { Error(p + ".rule", ValidationCode.UnknownReference, $"règle « {x.Rule} » inconnue des règles de l'Héroïque."); good = false; }
                else rule = x.Rule;
                GroundVector? stone = null;
                ZoneDefinition? zone = sealZone is null ? null : _zones.FirstOrDefault(z => z.Id == sealZone);
                if (Place(x.Stone, p + ".stone", zone, "de la pierre de l'Héroïque") is GroundVector at && zone != null && seal is GroundVector s)
                {
                    if (zone.Doors.FirstOrDefault(dr => Closer(at, dr.Position, SealDoorGap)) is Door near)
                        Error(p + ".stone", ValidationCode.InvalidValue, $"pierre à moins de {SealDoorGap} m de la porte « {near.Id} ».");
                    else if (Closer(at, s, StoneSealGap))
                        Error(p + ".stone", ValidationCode.InvalidValue, $"pierre à moins de {StoneSealGap} m du sceau (deux touches d'action à des places distinctes).");
                    else stone = at;
                }
                if (stone is null) good = false;
                var seconds = new List<int>();
                if (x.Tiers is null) { Need(p + ".tiers", "temps des paliers"); good = false; }
                else
                {
                    (int? Value, string Field)[] tiers = { (x.Tiers.Bronze, "bronze"), (x.Tiers.Silver, "silver"), (x.Tiers.Gold, "gold") };
                    foreach ((int? value, string field) in tiers)
                    {
                        string tp = p + ".tiers." + field;
                        if (value is null) { Need(tp, "temps du palier"); good = false; }
                        else if (value < MinTierSeconds || value > MaxTierSeconds) { Error(tp, ValidationCode.OutOfRange, $"temps hors de [{MinTierSeconds}, {MaxTierSeconds}] s."); good = false; }
                        else if (seconds.Count > 0 && value >= seconds[seconds.Count - 1]) { Error(tp, ValidationCode.InvalidValue, "chaque palier plus court que le précédent (bronze, argent, or)."); good = false; }
                        else seconds.Add(value.Value);
                    }
                }
                return good ? new DungeonHeroic(rule!, stone!.Value, seconds) : null;
            }

            /// <summary>
            /// La pierre de l'Héroïque hors du danger de chaque piège de sa zone (à <see cref="DoorGap"/> m de plus que sa portée), et à
            /// distance de tout ce qui prend la même touche d'action (<see cref="Touchables"/>).
            /// </summary>
            public void CheckStones(List<Dungeon> dungeons, List<DungeonTrap> traps)
            {
                for (int i = 0; i < dungeons.Count; i++)
                {
                    if (!(dungeons[i].Heroic is DungeonHeroic h)) continue;
                    foreach ((string what, GroundVector at, Fixed gap) in Touchables(dungeons[i].SealZone, traps))
                        if (Closer(h.Stone, at, gap))
                        {
                            Error(_dungeonPaths.TryGetValue(dungeons[i].Id, out string sp) ? sp + ".heroic.stone" : "$.data.dungeons", ValidationCode.InvalidValue,
                                $"pierre de l'Héroïque à moins de {gap} m : {what} (même touche d'action).");
                            break;
                        }
                    foreach (DungeonTrap t in traps.Where(t => t.Zone == dungeons[i].SealZone))
                        if (Closer(h.Stone, t.Position, checked(t.Reach + DoorGap)))
                        {
                            Error(_dungeonPaths.TryGetValue(dungeons[i].Id, out string dp) ? dp + ".heroic.stone" : "$.data.dungeons", ValidationCode.InvalidValue,
                                $"pierre de l'Héroïque à moins de {DoorGap} m du danger du piège « {t.Id} ».");
                            break;
                        }
                }
            }

            /// <summary>
            /// Ce qui prend la touche d'action dans <paramref name="zone"/>, avec la distance à garder : pièges, exploration (si elle est donnée),
            /// secrets. Le sceau et les portes ont leur propre distance (<see cref="StoneSealGap"/>, <see cref="SealDoorGap"/>).
            /// </summary>
            private IEnumerable<(string What, GroundVector At, Fixed Gap)> Touchables(string zone, List<DungeonTrap> traps)
            {
                foreach (DungeonTrap t in traps.Where(t => t.Zone == zone)) yield return ($"la place où se désarme le piège « {t.Id} »", t.Disarm.Position, StoneTrapGap);
                foreach (ZoneSecret s in _zones.Where(z => z.Id == zone).SelectMany(z => z.Secrets)) yield return ($"le secret « {s.Id} »", s.Position, StoneTouchGap);
                if (_exploration is null) yield break;
                foreach (Treasure t in _exploration.Treasures.Where(t => t.Zone == zone)) yield return ($"le trésor « {t.Id} »", t.Position, StoneTouchGap);
                foreach (EngravedStone s in _exploration.Stones.Where(s => s.Zone == zone)) yield return ($"la pierre gravée « {s.Id} »", s.Position, StoneTouchGap);
                foreach (Puzzle z in _exploration.Puzzles.Where(z => z.Zone == zone))
                    foreach (PuzzleElement e in z.Elements) yield return ($"l'élément « {e.Id} » de l'énigme « {z.Id} »", e.Position, StoneTouchGap);
                foreach (Hunt h in _exploration.Hunts.Where(h => h.Zone == zone))
                    foreach (HuntStep step in h.Steps.Append(h.Den)) yield return ($"la piste « {h.Id} »", step.Position, StoneTouchGap);
                foreach (Bell b in _exploration.Bells.Where(b => b.Zone == zone)) yield return ($"la cloche « {b.Id} »", b.Position, StoneTouchGap);
                foreach (EchoMemory e in _exploration.Echoes.Where(e => e.Zone == zone)) yield return ($"l'Écho « {e.Id} »", e.Position, StoneEchoGap);
            }

            private readonly Dictionary<string, string> _dungeonPaths = new Dictionary<string, string>(StringComparer.Ordinal);

            // --- Donjons -----------------------------------------------------------------------------------------------------------

            public List<Dungeon> Dungeons(List<DungeonData?>? list, int version, HeroicRules? heroic)
            {
                var result = new List<Dungeon>();
                const string path = "$.data.dungeons";
                if (list is null) { Need(path, "donjons"); return result; }
                if (list.Count > MaxDungeons) { Error(path, ValidationCode.LimitExceeded, $"{list.Count} donjons, au plus {MaxDungeons}."); return result; }
                var seen = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < list.Count; i++)
                {
                    string p = $"{path}[{i}]";
                    DungeonData? x = list[i];
                    if (x is null) { Need(p, "donjon"); continue; }
                    if (_skip && x.Zones != null && x.Zones.Any(z => !Linked(z))) continue;   // données d'essai réduites
                    string? id = Id(x.Id, p + ".id", seen, "donjons");
                    string? name = Text(x.Name, p + ".name", "nom du donjon");
                    var zones = new List<string>();
                    if (x.Zones is null) Need(p + ".zones", "niveaux du donjon");
                    else if (x.Zones.Count < 1 || x.Zones.Count > MaxZonesPerDungeon) Error(p + ".zones", ValidationCode.OutOfRange, $"de 1 à {MaxZonesPerDungeon} niveaux.");
                    else
                        for (int j = 0; j < x.Zones.Count; j++)
                        {
                            string zp = $"{p}.zones[{j}]";
                            ZoneDefinition? z = Zone(x.Zones[j], zp);
                            if (z is null) continue;
                            if (!z.Underground) { Error(zp, ValidationCode.InvalidValue, $"« {z.Id} » n'est pas un dessous (floor « dessous »)."); continue; }
                            if (zones.Contains(z.Id) || _zoneOwner.ContainsKey(z.Id)) { Error(zp, ValidationCode.DuplicateId, $"« {z.Id} » déjà un niveau d'un donjon."); continue; }
                            zones.Add(z.Id);
                            if (id != null) _zoneOwner[z.Id] = id;
                        }
                    string? chiefZone = null, chief = null, chiefFact = null;
                    bool skipped = false;
                    if (x.Chief is null) Need(p + ".chief", "dernier chef");
                    else if (Zone(x.Chief.Zone, p + ".chief.zone") is ZoneDefinition cz)
                    {
                        if (!zones.Contains(cz.Id)) Error(p + ".chief.zone", ValidationCode.InvalidValue, "le dernier chef est dans un niveau du donjon.");
                        else if (x.Chief.Id is null) Need(p + ".chief.id", "chef");
                        else if (!(cz.Bosses.FirstOrDefault(b => b.Id == x.Chief.Id) is Boss b))
                        {
                            // Données d'essai réduites (un chef retiré de sa zone) : le donjon est laissé de côté (ni sceau ni réveil), ses pièges restent.
                            if (_skip) skipped = true;
                            else Error(p + ".chief.id", ValidationCode.UnknownReference, $"chef « {x.Chief.Id} » inconnu de {cz.Id}.");
                        }
                        else { chiefZone = cz.Id; chief = b.Id; chiefFact = b.Fact; }
                    }
                    string? sealZone = null;
                    GroundVector? seal = null;
                    if (x.Seal is null) Need(p + ".seal", "sceau du réveil");
                    else if (Zone(x.Seal.Zone, p + ".seal.zone") is ZoneDefinition sz)
                    {
                        if (!zones.Contains(sz.Id)) Error(p + ".seal.zone", ValidationCode.InvalidValue, "le sceau est dans un niveau du donjon.");
                        else if (Place(x.Seal.Position, p + ".seal.position", sz, "du sceau") is GroundVector at)
                        {
                            if (sz.Doors.FirstOrDefault(dr => Closer(at, dr.Position, SealDoorGap)) is Door near)
                                Error(p + ".seal.position", ValidationCode.InvalidValue, $"sceau à moins de {SealDoorGap} m de la porte « {near.Id} ».");
                            else { sealZone = sz.Id; seal = at; }
                        }
                    }
                    DungeonRewards? first = Rewards(x.First, p + ".first"), again = Rewards(x.Again, p + ".again");
                    // V3.24.4 (version 2) : l'Héroïque du donjon, facultatif ; il demande les règles communes.
                    DungeonHeroic? hero = null;
                    bool heroOk = true;
                    if (x.Heroic != null)
                    {
                        if (version < HeroicSince) { Error(p + ".heroic", ValidationCode.UnknownField, $"champ inconnu en version {version} (Héroïque : version {HeroicSince})."); heroOk = false; }
                        else if (heroic is null) { Error(p + ".heroic", ValidationCode.InvalidValue, "un donjon héroïque demande les règles communes de l'Héroïque ($.data.heroic)."); heroOk = false; }
                        else heroOk = (hero = DungeonHeroic(x.Heroic, p + ".heroic", heroic, sealZone, seal)) != null;
                    }
                    if (skipped) continue;
                    if (id != null && name != null && zones.Count == (x.Zones?.Count ?? -1) && chief != null && seal is GroundVector s && first != null && again != null && heroOk)
                    {
                        result.Add(new Dungeon(id, name, zones, chiefZone!, chief, chiefFact!, sealZone!, s, first, again, hero));
                        _dungeonPaths[id] = p;
                    }
                }
                return result;
            }

            // --- Pièges ------------------------------------------------------------------------------------------------------------

            public List<DungeonTrap> Traps(List<TrapData?>? list)
            {
                var result = new List<DungeonTrap>();
                const string path = "$.data.traps";
                if (list is null) return result;
                if (list.Count > MaxTraps) { Error(path, ValidationCode.LimitExceeded, $"{list.Count} pièges, au plus {MaxTraps}."); return result; }
                var seen = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < list.Count; i++)
                {
                    string p = $"{path}[{i}]";
                    TrapData? x = list[i];
                    if (x is null) { Need(p, "piège"); continue; }
                    if (_skip && x.Zone != null && !Linked(x.Zone)) continue;
                    if (Trap(x, p, seen) is DungeonTrap t)
                    {
                        result.Add(t);
                        _trapPaths.Add((t, p));
                    }
                }
                return result;
            }

            private DungeonTrap? Trap(TrapData x, string p, HashSet<string> seen)
            {
                string? id = Id(x.Id, p + ".id", seen, "pièges");
                ZoneDefinition? zone = Zone(x.Zone, p + ".zone");
                if (zone != null && !_zoneOwner.ContainsKey(zone.Id)) { Error(p + ".zone", ValidationCode.InvalidValue, $"« {zone.Id} » n'est le niveau d'aucun donjon."); zone = null; }
                TrapKind? kind = null;
                if (x.Kind is null) Need(p + ".kind", "genre du piège");
                else if (IndexIn(TrapKinds, x.Kind) is int k && k >= 0) kind = (TrapKind)k;
                else Error(p + ".kind", ValidationCode.InvalidValue, $"genre « {x.Kind} » inconnu : {string.Join(", ", TrapKinds)}.");
                string? name = Text(x.Name, p + ".name", "nom du piège");
                string? clue = Text(x.Clue, p + ".clue", "indice du piège");
                Fixed? notice = null;
                if (x.Notice is null) Need(p + ".notice", "distance où on le remarque");
                else if (x.Notice < MinNotice || x.Notice > MaxNotice) Error(p + ".notice", ValidationCode.OutOfRange, $"distance hors de [{MinNotice}, {MaxNotice}] m.");
                else notice = x.Notice;
                bool tide = x.Tide == true;
                if (tide != (kind == TrapKind.Tide) && kind != null) Error(p + ".tide", ValidationCode.InvalidValue, "la marée (tide) est le piège « maree », et lui seul.");
                if (tide && zone != null && !zone.Doors.Any(d => d.Water?.Tide == true))
                    Error(p + ".tide", ValidationCode.InvalidValue, $"« {zone.Id} » n'a pas de marée (aucune porte noyée à marée haute).");
                AssailantSetup? template = id is null ? null : Combatant(x.Scenario, TrapPrefix + id, p, zone);
                Fixed? reach = template is null ? null : Reach(template, p);
                TrapDisarm? disarm = null;
                if (x.Disarm is null) Need(p + ".disarm", "désarmement");
                else
                {
                    string dp = p + ".disarm";
                    DisarmKind? dk = null;
                    if (x.Disarm.Kind is null) Need(dp + ".kind", "action ou levier");
                    else if (IndexIn(DisarmKinds, x.Disarm.Kind) is int j && j >= 0) dk = (DisarmKind)j;
                    else Error(dp + ".kind", ValidationCode.InvalidValue, $"« {x.Disarm.Kind} » inconnu : {string.Join(", ", DisarmKinds)}.");
                    string? dn = Text(x.Disarm.Name, dp + ".name", "nom du mécanisme ou du levier");
                    if (Place(x.Disarm.Position, dp + ".position", zone, "du mécanisme") is GroundVector at && dk != null && dn != null && template != null && reach is Fixed rr)
                    {
                        GroundVector center = template.Placement!.Position;
                        if (dk == DisarmKind.Action && !Closer(center, at, checked(MaxActionGap + Fixed.FromRatio(1, 1000))))
                            Error(dp + ".position", ValidationCode.InvalidValue, $"mécanisme à plus de {MaxActionGap} m du piège.");
                        else if (dk == DisarmKind.Lever && Closer(center, at, checked(rr + Clearance)))
                            Error(dp + ".position", ValidationCode.InvalidValue, $"levier dans le danger du piège (à moins de {rr} + {Clearance} m).");
                        else disarm = new TrapDisarm(dk.Value, at, dn);
                    }
                }
                if (zone != null && template != null && reach is Fixed r2)
                {
                    GroundVector at = template.Placement!.Position;
                    Fixed gap = checked(r2 + DoorGap);
                    if (zone.Doors.FirstOrDefault(d => Closer(at, d.Position, gap)) is Door near)
                    { Error(p + ".scenario", ValidationCode.InvalidValue, $"danger du piège à moins de {DoorGap} m de la porte « {near.Id} »."); return null; }
                    if (zone.SafePoints.FirstOrDefault(s => Closer(at, s.Position, gap)) is SafePoint safe)
                    { Error(p + ".scenario", ValidationCode.InvalidValue, $"danger du piège à moins de {DoorGap} m du point sûr « {safe.Id} »."); return null; }
                }
                if (id is null || zone is null || kind is null || name is null || clue is null || notice is null || template is null || reach is null || disarm is null) return null;
                return new DungeonTrap(id, zone.Id, kind.Value, name, clue, notice.Value, template, disarm, tide, reach.Value);
            }

            private AssailantSetup? Combatant(string? scenario, string combatant, string p, ZoneDefinition? zone)
            {
                if (scenario is null) { Need(p + ".scenario", "scénario du piège"); return null; }
                if (!ScenarioName.IsMatch(scenario)) { Error(p + ".scenario", ValidationCode.InvalidValue, $"scénario « {scenario} » : « zones/<nom> »."); return null; }
                if (!_scenarios.TryGetValue(scenario, out ScenarioLoadResult loaded)) { Error(p + ".scenario", ValidationCode.UnknownReference, $"scénario « {scenario} » introuvable."); return null; }
                if (!(loaded.Setup is CombatSetup setup)) { Error(p + ".scenario", ValidationCode.InvalidValue, $"scénario « {scenario} » refusé : {loaded.Report}"); return null; }
                if (!(setup.Combatants.FirstOrDefault(c => c.Id == combatant) is AssailantSetup a))
                { Error(p + ".scenario", ValidationCode.UnknownReference, $"le scénario « {scenario} » n'a pas d'assaillant « {combatant} »."); return null; }
                string w = $"{p} (combattant « {combatant} »)";
                bool good = true;
                void Bad(string why) { Error(p + ".scenario", ValidationCode.InvalidValue, $"{w} : {why}"); good = false; }
                if (a.Team != TrapTeam) Bad($"équipe « {a.Team} » : un piège est de l'équipe « {TrapTeam} ».");
                if (a.Health != null) Bad("un piège est immortel (PV absents).");
                if (a.Triggers.Count > 0 || a.Target != null || a.Companion != null || a.Carried != null) Bad("ni déclencheur, ni cible, ni compagnon, ni état emporté.");
                if (!(a.Placement is CombatantPlacement place)) Bad("un piège a sa place.");
                else if (place.Speed != SpaceLimits.MinSpeed) Bad($"un piège ne bouge pas (vitesse {SpaceLimits.MinSpeed} m/s).");
                if (!(a.Behavior is AssailantBehavior b)) Bad("un piège a un comportement (distance d'engagement facultative).");
                else if (b.MaxRange != AssailantBehavior.MaxDistance || b.MinRange != Fixed.Zero || b.Encircle || b.Pack || b.Flee || b.Wander != null)
                    Bad($"un piège ne s'approche ni ne recule (maxRange {AssailantBehavior.MaxDistance}, minRange 0), sans meute, cercle, fuite ni errance.");
                if (good && zone != null && setup.Space is CombatSpace own && zone.Setup.Space is CombatSpace real && (own.Min != real.Min || own.Max != real.Max))
                    Bad($"l'aire du scénario n'est pas celle de {zone.Id}.");
                return good ? a : null;
            }

            private Fixed? Reach(AssailantSetup a, string p)
            {
                Fixed reach = Fixed.Zero;
                for (int i = 0; i < a.Attacks.Count; i++)
                {
                    AssailantAttack x = a.Attacks[i];
                    string w = $"{p} (attaque « {x.Id} »)";
                    if (!(ReachOf(x) is Fixed r)) { Error(p + ".scenario", ValidationCode.InvalidValue, $"{w} : une zone annoncée autour du piège (cercle ou zone persistante centrés sur lui, bande, cône)."); return null; }
                    if (r > MaxReach) { Error(p + ".scenario", ValidationCode.OutOfRange, $"{w} : portée {r} m, au plus {MaxReach} m."); return null; }
                    if (x.RawDamage < 1 || x.RawDamage > MaxTrapDamage) { Error(p + ".scenario", ValidationCode.OutOfRange, $"{w} : dégâts bruts hors de [1, {MaxTrapDamage}]."); return null; }
                    if (x.Charge) { Error(p + ".scenario", ValidationCode.InvalidValue, $"{w} : un piège ne charge pas."); return null; }
                    if (r > reach) reach = r;
                }
                if (a.Attacks.Count == 0) { Error(p + ".scenario", ValidationCode.InvalidValue, $"{p} : un piège a au moins une attaque."); return null; }
                return reach;
            }

            /// <summary>Chaque zone, ses créatures et tous ses pièges ensemble : un combat que le moteur accepte (place, annonces évitables).</summary>
            public void CheckTogether(List<DungeonTrap> traps)
            {
                foreach (IGrouping<string, DungeonTrap> group in traps.GroupBy(t => t.Zone))
                {
                    ZoneDefinition zone = _zones.First(z => z.Id == group.Key);
                    CombatSetup setup = WithTraps(zone.Setup, group.Select(t => t.Template));
                    IReadOnlyList<EdS.Domain.RuleViolation> violations = setup.Validate();
                    if (violations.Count > 0)
                    {
                        string p = _trapPaths.First(t => t.Trap.Zone == group.Key).Path;
                        Error(p + ".scenario", ValidationCode.InvalidValue,
                            $"{group.Key} et ses pièges refusés par le moteur : {string.Join(" ; ", violations.Take(3).Select(v => $"{string.Join(", ", v.Fields)} : {v.Message}"))}");
                    }
                }
            }

            // --- Portes fermées ----------------------------------------------------------------------------------------------------

            public List<DoorLock> Locks(List<DoorLockData?>? list)
            {
                var result = new List<DoorLock>();
                const string path = "$.data.locks";
                if (list is null) return result;
                if (list.Count > MaxLocks) { Error(path, ValidationCode.LimitExceeded, $"{list.Count} portes fermées, au plus {MaxLocks}."); return result; }
                for (int i = 0; i < list.Count; i++)
                {
                    string p = $"{path}[{i}]";
                    DoorLockData? x = list[i];
                    if (x is null) { Need(p, "porte fermée"); continue; }
                    if (_skip && x.Zone != null && !Linked(x.Zone)) continue;
                    ZoneDefinition? zone = Zone(x.Zone, p + ".zone");
                    Door? door = null;
                    if (zone != null)
                    {
                        if (x.Door is null) Need(p + ".door", "porte");
                        else if (!(zone.Doors.FirstOrDefault(d => d.Id == x.Door) is Door found)) Error(p + ".door", ValidationCode.UnknownReference, $"porte « {x.Door} » inconnue de {zone.Id}.");
                        else if (result.Any(l => l.Zone == zone.Id && l.Door == found.Id)) Error(p + ".door", ValidationCode.DuplicateId, $"porte « {found.Id} » déjà fermée.");
                        else door = found;
                    }
                    string? requires = null;
                    if (x.Requires is null) Need(p + ".requires", "découverte qui l'ouvre");
                    else if (!ExplorationValidator.IsKey(x.Requires)) Error(p + ".requires", ValidationCode.InvalidValue, $"clé « {x.Requires} » mal formée (« puzzle.… »…).");
                    else if (_exploration != null && _exploration.Of(x.Requires) is null) Error(p + ".requires", ValidationCode.UnknownReference, $"découverte « {x.Requires} » inconnue de l'exploration.");
                    else requires = x.Requires;
                    string? text = Text(x.Text, p + ".text", "message de la porte fermée");
                    if (zone != null && door != null && requires != null && text != null) result.Add(new DoorLock(zone.Id, door.Id, requires, text));
                }
                // Faisable : la zone de chaque découverte requise se rejoint depuis la zone de départ sans passer une porte fermée.
                if (_exploration != null && result.Count > 0 && _zones.Count > 0)
                {
                    var reached = new HashSet<string>(StringComparer.Ordinal) { _zones[0].Id };
                    var queue = new Queue<ZoneDefinition>();
                    queue.Enqueue(_zones[0]);
                    while (queue.Count > 0)
                    {
                        ZoneDefinition z = queue.Dequeue();
                        foreach (Door d in z.Doors)
                        {
                            if (result.Any(l => l.Zone == z.Id && l.Door == d.Id)) continue;
                            if (_zones.FirstOrDefault(n => n.Id == d.To) is ZoneDefinition next && reached.Add(next.Id)) queue.Enqueue(next);
                        }
                    }
                    for (int i = 0; i < result.Count; i++)
                        if (_exploration.Of(result[i].Requires) is EdS.Data.Exploration.Discovery need && !reached.Contains(need.Zone))
                            Error($"{path}[{i}].requires", ValidationCode.InvalidValue, $"« {need.Key} » ({need.Zone}) ne se rejoint qu'en passant une porte fermée.");
                }
                return result;
            }
        }
    }
}
