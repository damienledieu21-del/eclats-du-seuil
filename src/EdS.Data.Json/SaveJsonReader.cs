using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using EdS.Data.Items;
using EdS.Data.Json.Text;
using EdS.Data.Saves;
using EdS.Data.Validation;
using EdS.Domain.Space;

namespace EdS.Data.Json
{
    /// <summary>
    /// Sous-lot 12.1 : lecture stricte et écriture canonique des sauvegardes du monde (<c>kind: "save"</c>). La lecture ne vérifie que la
    /// forme ; le reste est délégué au validateur unique <see cref="SaveValidator"/>. L'écriture donne toujours le même texte pour la même
    /// sauvegarde (une ligne par champ, événements dans l'ordre ordinal), relu à l'identique.
    /// </summary>
    public static class SaveJsonReader
    {
        /// <summary>Version des valeurs d'une sauvegarde écrite par ce programme.</summary>
        public const string ContentVersion = "0.1.0-provisoire";

        /// <summary>Taille maximale d'un fichier de sauvegarde lu (enveloppe de la tranche : 100 000 événements de 200 caractères au plus).</summary>
        public const long MaxBytes = 32L * 1024 * 1024;

        public static SaveLoadResult ReadFile(string path)
        {
            var report = new ValidationReport();
            return Read(JsonInput.ReadFile(path, report, MaxBytes), report);
        }

        /// <summary>
        /// Le fichier annonce-t-il un format plus récent que celui que ce programme lit (<c>schemaVersion</c> au-delà de
        /// <see cref="SaveValidator.CurrentSchemaVersion"/>) ? Faux s'il est illisible au point de ne pas le dire (fichier abîmé).
        /// </summary>
        public static bool IsNewer(string path)
        {
            var report = new ValidationReport();
            byte[]? json = JsonInput.ReadFile(path, report, MaxBytes);
            return json != null && JsonInput.Parse(json, report, (input, element) => { }, MaxBytes).SchemaVersion > SaveValidator.CurrentSchemaVersion;
        }

        public static SaveLoadResult Read(string json)
        {
            var report = new ValidationReport();
            return Read(JsonInput.Utf8(json, report, MaxBytes), report);
        }

        /// <summary>Lieux reconstruits (version 28) : le chantier d'un lieu.</summary>
        private static SavedRebuildData? ReadRebuild(JsonInput input, JsonElement element, string path)
        {
            var r = new SavedRebuildData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["stage"] = (v, p) => r.Stage = input.Int32(v, p),
                ["done"] = (v, p) => r.Done = input.Boolean(v, p),   // revue Codex de la PR #221 : reconstruit pour toujours
                ["since"] = (v, p) => r.Since = input.Int64(v, p),   // V3.24.2 (version 43) : chantier qui avance seul
                ["given"] = (v, p) =>
                {
                    if (!input.RequireKind(v, JsonValueKind.Object, p, "objet « besoin : quantité »")) return;
                    var list = new List<KeyValuePair<string, long?>>();
                    foreach (JsonProperty property in input.UniqueProperties(v, p))
                    {
                        if (list.Count >= SavedRebuild.MaxNeeds) { input.Report.Add(p, ValidationCode.LimitExceeded, $"au plus {SavedRebuild.MaxNeeds} besoins."); return; }
                        list.Add(new KeyValuePair<string, long?>(property.Name, input.Int64(property.Value, p + "." + property.Name)));
                    }
                    r.Given = list;
                },
            }) ? r : null;
        }

        /// <summary>Les 12 fêtes d'Orsédia (version 27) : le portefeuille d'une fête.</summary>
        private static SavedFeastData? ReadFeast(JsonInput input, JsonElement element, string path)
        {
            var w = new SavedFeastData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["coins"] = (v, p) => w.Coins = input.Int64(v, p),
                ["edition"] = (v, p) => w.Edition = input.Int64(v, p),
                ["done"] = (v, p) =>
                {
                    if (!input.RequireKind(v, JsonValueKind.Object, p, "objet « activité : jour »")) return;
                    var list = new List<KeyValuePair<string, long?>>();
                    foreach (JsonProperty property in input.UniqueProperties(v, p))
                    {
                        if (list.Count >= SavedFeast.MaxDone) { input.Report.Add(p, ValidationCode.LimitExceeded, $"au plus {SavedFeast.MaxDone} activités."); return; }
                        list.Add(new KeyValuePair<string, long?>(property.Name, input.Int64(property.Value, p + "." + property.Name)));
                    }
                    w.Done = list;
                },
                ["wins"] = (v, p) => w.Wins = input.Int64(v, p),
                ["bought"] = (v, p) => w.Bought = input.Int64(v, p),
                ["editions"] = (v, p) =>
                {
                    if (!input.RequireKind(v, JsonValueKind.Array, p, "tableau")) return;
                    if (v.GetArrayLength() > SavedFeast.KeptEditions) { input.Report.Add(p, ValidationCode.LimitExceeded, $"au plus {SavedFeast.KeptEditions} éditions."); return; }
                    var list = new List<long?>();
                    int k = 0;
                    foreach (JsonElement e in v.EnumerateArray()) list.Add(input.Int64(e, p + "[" + (k++).ToString(CultureInfo.InvariantCulture) + "]"));
                    w.Editions = list;
                },
                ["owned"] = (v, p) =>
                {
                    if (!input.RequireKind(v, JsonValueKind.Array, p, "tableau")) return;
                    if (v.GetArrayLength() > SavedFeast.MaxOwned) { input.Report.Add(p, ValidationCode.LimitExceeded, $"au plus {SavedFeast.MaxOwned} achats."); return; }
                    var list = new List<string?>();
                    int k = 0;
                    foreach (JsonElement e in v.EnumerateArray()) list.Add(input.Text(e, p + "[" + (k++).ToString(CultureInfo.InvariantCulture) + "]"));
                    w.Owned = list;
                },
                ["dishes"] = (v, p) => w.Dishes = input.Int32(v, p),
            }) ? w : null;
        }

        private static SaveLoadResult Read(byte[]? json, ValidationReport report)
        {
            var document = new SaveDocument();
            if (json is null) return SaveValidator.Validate(document, report);
            JsonHeader header = JsonInput.Parse(json, report, (input, element) => document.Data = ReadData(input, element, "$.data"), MaxBytes);
            document.SchemaVersion = header.SchemaVersion;
            document.Kind = header.Kind;
            document.ContentVersion = header.ContentVersion;
            return SaveValidator.Validate(document, report);
        }

        internal static SaveData? ReadData(JsonInput input, JsonElement element, string path)   // interne : tests en objets publics
        {
            var data = new SaveData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["zone"] = (v, p) => data.Zone = input.Text(v, p),
                ["worldTick"] = (v, p) => data.WorldTick = input.Int64(v, p),
                ["sessions"] = (v, p) => data.Sessions = input.Int64(v, p),
                ["consumed"] = (v, p) => data.Consumed = input.ReadLimitedList(v, p, SaveValidator.MaxConsumed,
                    n => $"{n} événements consommés, au plus {SaveValidator.MaxConsumed}.", (e, ip) => input.Text(e, ip)),
                ["sectors"] = (v, p) =>   // sous-lot V2.26 (version 18)
                {
                    if (!input.RequireKind(v, JsonValueKind.Object, p, "objet")) return;
                    // Relecture indépendante de la PR #151 : comme une liste trop longue (ReadLimitedList), un objet de plus de MaxSectors secteurs
                    // donne une seule erreur de volume, sans analyser ses éléments, et la lecture échoue (jamais de troncature silencieuse).
                    int count = v.EnumerateObject().Count;
                    if (count > SaveValidator.MaxSectors)
                    {
                        input.Report.Add(p, ValidationCode.LimitExceeded, $"{count} secteurs, au plus {SaveValidator.MaxSectors}.");
                        return;
                    }
                    data.Sectors = new List<KeyValuePair<string, long?>>();
                    foreach (JsonProperty property in input.UniqueProperties(v, p))
                        data.Sectors.Add(new KeyValuePair<string, long?>(property.Name, input.Int64(property.Value, p + "." + property.Name)));
                },
                ["resume"] = (v, p) =>   // sous-lot V2.28 (version 19) : dernier point sûr approché et son secteur
                {
                    var resume = new ResumeData();
                    if (input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["safePoint"] = (e, ip) => resume.SafePoint = input.Text(e, ip),
                        ["sector"] = (e, ip) => resume.Sector = input.Text(e, ip),
                        ["position"] = (e, ip) =>   // V3.23.11 (version 40) : place exacte et regard
                        {
                            var position = new ResumePositionData();
                            if (input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                            {
                                ["at"] = (f, fp) => position.At = ReadPair(input, f, fp),
                                ["facing"] = (f, fp) => position.Facing = ReadPair(input, f, fp),
                            })) resume.Position = position;
                        },
                    })) data.Resume = resume;
                },
                ["character"] = (v, p) =>   // sous-lot 12.2 (version 2) : null ou le personnage
                {
                    data.HasCharacter = true;
                    if (v.ValueKind != JsonValueKind.Null) data.Character = ReadCharacter(input, v, p);
                },
            });
            return ok ? data : null;
        }

        /// <summary>
        /// V3.23.11 : paire <c>[x, z]</c> de nombres décimaux. Un tableau d'une autre longueur est refusé ici (une seule erreur, au chemin du
        /// tableau, sans lire ses éléments) et rendu comme deux éléments illisibles, que le validateur ne signale pas une seconde fois.
        /// </summary>
        private static List<EdS.Domain.Numerics.Fixed?>? ReadPair(JsonInput input, JsonElement element, string path)
        {
            if (!input.RequireKind(element, JsonValueKind.Array, path, "tableau")) return null;
            int length = element.GetArrayLength();
            if (length != 2)
            {
                input.Report.Add(path, ValidationCode.OutOfRange, $"{length} nombres, deux attendus ([x, z]).");
                return new List<EdS.Domain.Numerics.Fixed?> { null, null };
            }
            var list = new List<EdS.Domain.Numerics.Fixed?>();
            int k = 0;
            foreach (JsonElement e in element.EnumerateArray())
                list.Add(input.Decimal(e, path + "[" + (k++).ToString(CultureInfo.InvariantCulture) + "]"));
            return list;
        }

        private static CharacterData? ReadCharacter(JsonInput input, JsonElement element, string path)
        {
            var c = new CharacterData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => c.Id = input.Text(v, p),
                ["class"] = (v, p) => c.Class = input.Text(v, p),
                ["xp"] = (v, p) => c.Xp = input.Int64(v, p),
                ["talents"] = (v, p) => c.Talents = ScenarioJsonReader.ReadIntegerMap(input, v, p),
                ["activeSkills"] = (v, p) => c.ActiveSkills = input.ReadLimitedList(v, p, SaveValidator.MaxSkills, n => $"{n} compétences, au plus {SaveValidator.MaxSkills}.", (e, ip) => input.Text(e, ip)),
                ["ultimate"] = (v, p) =>
                {
                    c.HasUltimate = true;
                    c.Ultimate = input.NullableText(v, p);
                },
                ["passiveSkills"] = (v, p) => c.PassiveSkills = input.ReadLimitedList(v, p, SaveValidator.MaxSkills, n => $"{n} compétences, au plus {SaveValidator.MaxSkills}.", (e, ip) => input.Text(e, ip)),
                ["inventory"] = (v, p) =>   // sous-lot 12.3 (version 3)
                {
                    c.Present.Add("inventory");
                    c.Inventory = input.ReadLimitedList(v, p, SaveValidator.MaxInventory, n => $"{n} places, au plus {SaveValidator.MaxInventory}.",
                        (e, ip) => ReadStack(input, e, ip));
                },
                ["equipment"] = (v, p) =>
                {
                    c.Present.Add("equipment");
                    c.Equipment = ReadEquipment(input, v, p, out List<KeyValuePair<string, ItemStackData>>? instances);
                    c.EquipmentInstances = instances;
                },
                ["professions"] = (v, p) =>   // sous-lot 12.6 (version 5)
                {
                    c.Present.Add("professions");
                    if (!input.RequireKind(v, JsonValueKind.Object, p, "objet « métier : expérience »")) return;
                    var list = new List<KeyValuePair<string, long?>>();
                    foreach (JsonProperty property in input.UniqueProperties(v, p))
                    {
                        if (list.Count >= SaveValidator.MaxProfessions) { input.Report.Add(p, ValidationCode.LimitExceeded, $"au plus {SaveValidator.MaxProfessions} métiers."); return; }
                        list.Add(new KeyValuePair<string, long?>(property.Name, input.Int64(property.Value, p + "." + property.Name)));
                    }
                    c.Professions = list;
                },
                ["story"] = (v, p) =>   // sous-lot 12.5 (version 4)
                {
                    c.Present.Add("story");
                    c.Story = ReadStory(input, v, p);
                },
                ["money"] = (v, p) =>   // sous-lot V1.1 (version 6) : bourse en pièces de cuivre
                {
                    c.Present.Add("money");
                    c.Money = input.Int64(v, p);
                },
                ["crafts"] = (v, p) =>   // sous-lot V1.4 (version 11) : fabrications tentées
                {
                    c.Present.Add("crafts");
                    c.Crafts = input.Int64(v, p);
                },
                ["boons"] = (v, p) =>   // sous-lot V1.8c (version 12) : bonus actifs
                {
                    c.Present.Add("boons");
                    c.Boons = input.ReadLimitedList(v, p, BoonKinds.Count, n => $"{n} bonus, au plus {BoonKinds.Count} (un par place).", (e, ip) =>
                    {
                        var b = new BoonData();
                        bool bok = input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["kind"] = (bv, bp) => b.Kind = input.Text(bv, bp),
                            ["item"] = (bv, bp) => b.Item = input.Text(bv, bp),
                            ["ticks"] = (bv, bp) => b.Ticks = input.Int32(bv, bp),
                        });
                        return bok ? b : null;
                    });
                },
                ["events"] = (v, p) =>   // sous-lot V2.5 (version 13) : registre des événements du monde
                {
                    c.Present.Add("events");
                    c.Events = input.ReadLimitedList(v, p, SavedEvent.MaxEntries, n => $"{n} lignes, au plus {SavedEvent.MaxEntries}.", (e, ip) =>
                    {
                        var ev = new SavedEventData();
                        bool eok = input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["id"] = (ev2, ep) => ev.Id = input.Text(ev2, ep),
                            ["won"] = (ev2, ep) => ev.Won = input.Int64(ev2, ep),
                            ["lost"] = (ev2, ep) => ev.Lost = input.Int64(ev2, ep),
                            ["last"] = (ev2, ep) => ev.Last = input.Int64(ev2, ep),
                            ["outcome"] = (ev2, ep) => ev.Outcome = input.Text(ev2, ep),
                            ["owed"] = (ev2, ep) => ev.Owed = input.Boolean(ev2, ep),
                            ["lostDay"] = (ev2, ep) => ev.LostDay = input.Int64(ev2, ep),
                            ["recovered"] = (ev2, ep) => ev.Recovered = input.Int64(ev2, ep),   // version 31 (sous-lot V2.41.3)
                            ["recoveredOnce"] = (ev2, ep) => ev.RecoveredOnce = input.Boolean(ev2, ep),
                        });
                        return eok ? ev : null;
                    });
                },
                ["scars"] = (v, p) =>   // sous-lot V2.6 (version 14) : cicatrices des failles restées ouvertes
                {
                    c.Present.Add("scars");
                    c.Scars = input.ReadLimitedList(v, p, SavedScar.MaxEntries, n => $"{n} cicatrices, au plus {SavedScar.MaxEntries}.", (e, ip) =>
                    {
                        var sc = new SavedScarData();
                        bool sok = input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["id"] = (ev2, ep) => sc.Id = input.Text(ev2, ep),
                            ["stage"] = (ev2, ep) => sc.Stage = input.Int32(ev2, ep),
                            ["since"] = (ev2, ep) => sc.Since = input.Int64(ev2, ep),
                            ["born"] = (ev2, ep) => sc.Born = input.Int64(ev2, ep),
                        });
                        return sok ? sc : null;
                    });
                },
                ["stock"] = (v, p) =>   // sous-lot V2.10 (version 16) : stock des marchands, facultatif
                {
                    c.Present.Add("stock");
                    c.Stock = input.ReadLimitedList(v, p, SavedStock.MaxEntries, n => $"{n} lignes de stock, au plus {SavedStock.MaxEntries}.", (e, ip) =>
                    {
                        var sk = new SavedStockData();
                        bool kok = input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["id"] = (ev2, ep) => sk.Id = input.Text(ev2, ep),
                            ["bought"] = (ev2, ep) => sk.Bought = input.Int32(ev2, ep),
                            ["resold"] = (ev2, ep) => sk.Resold = input.Int32(ev2, ep),
                            ["day"] = (ev2, ep) => sk.Day = input.Int64(ev2, ep),
                        });
                        return kok ? sk : null;
                    });
                },
                ["explored"] = (v, p) =>   // sous-lot V2.29 (2) (version 23) : cases explorées par zone, facultatives
                {
                    c.Present.Add("explored");
                    if (!input.RequireKind(v, JsonValueKind.Object, p, "objet « zone : cases explorées »")) return;
                    var map = new Dictionary<string, string?>(StringComparer.Ordinal);
                    foreach (JsonProperty property in input.UniqueProperties(v, p))
                    {
                        if (map.Count >= SaveValidator.MaxExploredZones) { input.Report.Add(p, ValidationCode.LimitExceeded, $"au plus {SaveValidator.MaxExploredZones} zones."); return; }
                        map[property.Name] = input.Text(property.Value, p + "." + property.Name);
                    }
                    c.Explored = map;
                },
                ["feasts"] = (v, p) =>   // les 12 fêtes d'Orsédia (version 27), facultatif
                {
                    c.Present.Add("feasts");
                    var fd = new SavedFeastsData();
                    bool fok = input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["shown"] = (e2, p2) => { fd.Present.Add("shown"); fd.Shown = input.Text(e2, p2); },
                        ["wallets"] = (e2, p2) =>
                        {
                            if (!input.RequireKind(e2, JsonValueKind.Object, p2, "objet « fête : portefeuille »")) return;
                            var list = new List<KeyValuePair<string, SavedFeastData?>>();
                            foreach (JsonProperty property in input.UniqueProperties(e2, p2))
                            {
                                if (list.Count >= SavedFeasts.MaxEntries) { input.Report.Add(p2, ValidationCode.LimitExceeded, $"au plus {SavedFeasts.MaxEntries} fêtes."); return; }
                                list.Add(new KeyValuePair<string, SavedFeastData?>(property.Name, ReadFeast(input, property.Value, p2 + "." + property.Name)));
                            }
                            fd.Wallets = list;
                        },
                    });
                    if (fok) c.Feasts = fd;
                },
                ["rebuilds"] = (v, p) =>   // lieux reconstruits (version 28), facultatif
                {
                    c.Present.Add("rebuilds");
                    if (!input.RequireKind(v, JsonValueKind.Object, p, "objet « lieu : chantier »")) return;
                    var list = new List<KeyValuePair<string, SavedRebuildData?>>();
                    foreach (JsonProperty property in input.UniqueProperties(v, p))
                    {
                        if (list.Count >= SavedRebuilds.MaxEntries) { input.Report.Add(p, ValidationCode.LimitExceeded, $"au plus {SavedRebuilds.MaxEntries} chantiers."); return; }
                        list.Add(new KeyValuePair<string, SavedRebuildData?>(property.Name, ReadRebuild(input, property.Value, p + "." + property.Name)));
                    }
                    c.Rebuilds = list;
                },
                ["corruption"] = (v, p) =>   // sous-lot V2.42.1 : autels purifiés (version 32), facultatif
                {
                    c.Present.Add("corruption");
                    if (!input.RequireKind(v, JsonValueKind.Object, p, "objet « terre : jour »")) return;
                    var list = new List<KeyValuePair<string, long?>>();
                    foreach (JsonProperty property in input.UniqueProperties(v, p))
                    {
                        if (list.Count >= SavedCorruption.MaxEntries) { input.Report.Add(p, ValidationCode.LimitExceeded, $"au plus {SavedCorruption.MaxEntries} autels."); return; }
                        list.Add(new KeyValuePair<string, long?>(property.Name, input.Int64(property.Value, p + "." + property.Name)));
                    }
                    c.Corruption = list;
                },
                ["collections"] = (v, p) =>   // V3.17 (version 34) : bestiaire, hauts faits, livres, trophées, titre affiché ; facultatif
                {
                    c.Present.Add("collections");
                    var cd = new SavedCollectionsData();
                    if (input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["bestiary"] = (e, ep) =>
                        {
                            cd.Present.Add("bestiary");
                            if (!input.RequireKind(e, JsonValueKind.Object, ep, "objet « espèce : victoires »")) return;
                            var list = new List<KeyValuePair<string, long?>>();
                            foreach (JsonProperty property in input.UniqueProperties(e, ep))
                            {
                                if (list.Count >= SavedCollections.MaxSpecies) { input.Report.Add(ep, ValidationCode.LimitExceeded, $"au plus {SavedCollections.MaxSpecies} espèces."); return; }
                                list.Add(new KeyValuePair<string, long?>(property.Name, input.Int64(property.Value, ep + "." + property.Name)));
                            }
                            cd.Bestiary = list;
                        },
                        ["exploits"] = (e, ep) => cd.Exploits = input.ReadLimitedList(e, ep, SavedCollections.MaxExploits,
                            n => $"{n} hauts faits, au plus {SavedCollections.MaxExploits}.", (q, qp) => input.Text(q, qp)),
                        ["books"] = (e, ep) => cd.Books = input.ReadLimitedList(e, ep, SavedCollections.MaxBooks,
                            n => $"{n} livres, au plus {SavedCollections.MaxBooks}.", (q, qp) => input.Text(q, qp)),
                        ["trophies"] = (e, ep) => cd.Trophies = input.ReadLimitedList(e, ep, SavedCollections.MaxTrophies,
                            n => $"{n} trophées, au plus {SavedCollections.MaxTrophies}.", (q, qp) => input.Text(q, qp)),
                        ["shown"] = (e, ep) => { cd.Present.Add("shown"); cd.Shown = input.Text(e, ep); },
                    })) c.Collections = cd;
                },
                ["bags"] = (v, p) =>   // V3.17 (version 34) : sacs portés, facultatif
                {
                    c.Present.Add("bags");
                    c.Bags = input.ReadLimitedList(v, p, ItemValidator.MaxBagSlots, n => $"{n} sacs, au plus {ItemValidator.MaxBagSlots}.", (q, qp) => input.Text(q, qp));
                },
                ["exploration"] = (v, p) =>   // V3.19 : exploration récompensée (version 35), facultative
                {
                    c.Present.Add("exploration");
                    var x = new SavedExplorationData();
                    if (input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["done"] = (e, ep) => x.Done = input.ReadLimitedList(e, ep, SavedExploration.MaxDone,
                            n => $"{n} découvertes, au plus {SavedExploration.MaxDone}.", (de, dp) => input.Text(de, dp)),
                        ["hunts"] = (e, ep) =>
                        {
                            if (!input.RequireKind(e, JsonValueKind.Object, ep, "objet « chasse : étape »")) return;
                            var list = new List<KeyValuePair<string, int?>>();
                            foreach (JsonProperty property in input.UniqueProperties(e, ep))
                            {
                                if (list.Count >= SavedExploration.MaxHunts) { input.Report.Add(ep, ValidationCode.LimitExceeded, $"au plus {SavedExploration.MaxHunts} chasses."); return; }
                                list.Add(new KeyValuePair<string, int?>(property.Name, input.Int32(property.Value, ep + "." + property.Name)));
                            }
                            x.Hunts = list;
                        },
                        // V3.24.3 (version 44) : cartes postales de l'album, facultatives (la version est vérifiée par le validateur).
                        ["postcards"] = (e, ep) => x.Postcards = input.ReadLimitedList(e, ep, SavedExploration.MaxPostcards,
                            n => $"{n} cartes postales, au plus {SavedExploration.MaxPostcards}.", (de, dp) => input.Text(de, dp)),
                    })) c.Exploration = x;
                },
                ["erance"] = (v, p) =>   // V3.21 : réveil renforcé des donjons (version 37), facultatif
                {
                    c.Present.Add("erance");
                    if (!input.RequireKind(v, JsonValueKind.Object, p, "objet « donjon : réveil »")) return;
                    var list = new List<KeyValuePair<string, SavedEranceData?>>();
                    foreach (JsonProperty property in input.UniqueProperties(v, p))
                    {
                        if (list.Count >= SavedErance.MaxEntries) { input.Report.Add(p, ValidationCode.LimitExceeded, $"au plus {SavedErance.MaxEntries} donjons."); return; }
                        string ep = p + "." + property.Name;
                        var e = new SavedEranceData();
                        list.Add(new KeyValuePair<string, SavedEranceData?>(property.Name, input.ReadFields(property.Value, ep, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["wins"] = (w, wp) => e.Wins = input.Int32(w, wp),
                            ["day"] = (w, wp) => e.Day = input.Int64(w, wp),
                            ["active"] = (w, wp) => e.Active = input.Int32(w, wp),
                        }) ? e : null));
                    }
                    c.Erance = list;
                },
                ["arena"] = (v, p) =>   // V3.22 : arène du camp (version 38), facultative
                {
                    c.Present.Add("arena");
                    var x = new SavedArenaData();
                    List<KeyValuePair<string, long?>>? Map(JsonElement e, string ep)
                    {
                        if (!input.RequireKind(e, JsonValueKind.Object, ep, "objet « épreuve : nombre »")) return null;
                        var list = new List<KeyValuePair<string, long?>>();
                        foreach (JsonProperty property in input.UniqueProperties(e, ep))
                        {
                            if (list.Count >= SavedArena.MaxChallenges) { input.Report.Add(ep, ValidationCode.LimitExceeded, $"au plus {SavedArena.MaxChallenges} épreuves."); return null; }
                            list.Add(new KeyValuePair<string, long?>(property.Name, input.Int64(property.Value, ep + "." + property.Name)));
                        }
                        return list;
                    }
                    if (input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["cleared"] = (e, ep) => x.Cleared = input.ReadLimitedList(e, ep, SavedArena.MaxChallenges,
                            n => $"{n} épreuves, au plus {SavedArena.MaxChallenges}.", (de, dp) => input.Text(de, dp)),
                        ["best"] = (e, ep) => x.Best = Map(e, ep),
                        ["wins"] = (e, ep) => x.Wins = Map(e, ep),
                        ["paid"] = (e, ep) => x.Paid = Map(e, ep),
                        ["owed"] = (e, ep) => x.Owed = input.ReadLimitedList(e, ep, SavedArena.MaxChallenges,
                            n => $"{n} épreuves, au plus {SavedArena.MaxChallenges}.", (de, dp) => input.Text(de, dp)),
                    })) c.Arena = x;
                },
                ["worldBosses"] = (v, p) =>   // V3.23 : boss du monde (version 39), facultatif
                {
                    c.Present.Add("worldBosses");
                    c.WorldBosses = ReadWorldBosses(input, v, p);
                },
                ["chronicle"] = (v, p) =>   // V3.24.2 : chronique du Bourg (version 43), facultative
                {
                    c.Present.Add("chronicle");
                    c.Chronicle = ReadChronicle(input, v, p);
                },
                ["heroic"] = (v, p) =>   // V3.24.4 : Héroïque des donjons (version 45), facultatif
                {
                    c.Present.Add("heroic");
                    c.Heroic = ReadHeroic(input, v, p);
                },
                ["stalls"] = (v, p) =>   // V3.24.6 : échoppes (version 46), facultatives
                {
                    c.Present.Add("stalls");
                    c.Stalls = ReadStalls(input, v, p, c.StallFreshPaths, c.StallRegularPaths);
                },
                ["rumors"] = (v, p) =>   // V3.30.1 : mémoire des rumeurs (version 50), facultative
                {
                    c.Present.Add("rumors");
                    c.Rumors = ReadRumors(input, v, p);
                },
                ["home"] = (v, p) =>   // maison du joueur (version 29), facultative
                {
                    c.Present.Add("home");
                    var h = new SavedHomeData();
                    if (input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["stage"] = (e, ep) => h.Stage = input.Int32(e, ep),
                        ["given"] = (e, ep) =>
                        {
                            if (!input.RequireKind(e, JsonValueKind.Object, ep, "objet « besoin : quantité »")) return;
                            var list = new List<KeyValuePair<string, long?>>();
                            foreach (JsonProperty property in input.UniqueProperties(e, ep))
                            {
                                if (list.Count >= SavedRebuild.MaxNeeds) { input.Report.Add(ep, ValidationCode.LimitExceeded, $"au plus {SavedRebuild.MaxNeeds} besoins."); return; }
                                list.Add(new KeyValuePair<string, long?>(property.Name, input.Int64(property.Value, ep + "." + property.Name)));
                            }
                            h.Given = list;
                        },
                        ["placed"] = (e, ep) => h.Placed = input.ReadLimitedList(e, ep, SavedHome.MaxPieces, n => $"{n} meubles, au plus {SavedHome.MaxPieces}.",
                            (q, qp) =>
                            {
                                var x = new SavedPieceData();
                                return input.ReadFields(q, qp, new Dictionary<string, Action<JsonElement, string>>
                                {
                                    ["piece"] = (f, fp) => x.Piece = input.Text(f, fp),
                                    ["x"] = (f, fp) => x.X = input.Int32(f, fp),
                                    ["z"] = (f, fp) => x.Z = input.Int32(f, fp),
                                    ["turn"] = (f, fp) => x.Turn = input.Int32(f, fp),
                                }) ? x : null;
                            }),
                        ["chest"] = (e, ep) => h.Chest = input.ReadLimitedList(e, ep, SavedHome.MaxChest, n => $"{n} places, au plus {SavedHome.MaxChest}.",
                            (q, qp) => ReadStack(input, q, qp)),
                    })) c.Home = h;
                },
                ["cards"] = (v, p) =>   // cartes à la taverne (version 25), facultatif
                {
                    c.Present.Add("cards");
                    var cd = new SavedCardsData();
                    bool cok = input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["secret"] = (ev2, ep) => cd.Secret = input.Text(ev2, ep),
                        ["seats"] = (ev2, ep) => cd.Seats = input.Int64(ev2, ep),   // décision de Damien du 16 novembre 2026
                        ["wins"] = (ev2, ep) => cd.Wins = input.Int64(ev2, ep),
                        ["deck"] = (ev2, ep) => cd.Deck = input.Boolean(ev2, ep),
                        ["day"] = (ev2, ep) => cd.Day = input.Int64(ev2, ep),
                        ["played"] = (ev2, ep) =>
                        {
                            if (!input.RequireKind(ev2, JsonValueKind.Object, ep, "objet « PNJ : parties du jour »")) return;
                            var map = new Dictionary<string, int?>(StringComparer.Ordinal);
                            foreach (JsonProperty property in input.UniqueProperties(ev2, ep))
                            {
                                if (map.Count >= SavedCards.MaxOpponents) { input.Report.Add(ep, ValidationCode.LimitExceeded, $"au plus {SavedCards.MaxOpponents} adversaires."); return; }
                                map[property.Name] = input.Int32(property.Value, ep + "." + property.Name);
                            }
                            cd.Played = map;
                        },
                        ["gained"] = (ev2, ep) => cd.Gained = input.Int32(ev2, ep),
                        ["shown"] = (ev2, ep) =>   // titre actif (version 26)
                        {
                            cd.Present.Add("shown");
                            cd.Shown = input.Boolean(ev2, ep);
                        },
                        ["game"] = (ev2, ep) =>
                        {
                            cd.Present.Add("game");
                            var g = new SavedCardGameData();
                            bool gok = input.ReadFields(ev2, ep, new Dictionary<string, Action<JsonElement, string>>
                            {
                                ["npc"] = (e3, p3) => g.Npc = input.Text(e3, p3),
                                ["style"] = (e3, p3) => g.Style = input.Int32(e3, p3),
                                ["day"] = (e3, p3) => g.Day = input.Int64(e3, p3),
                                ["game"] = (e3, p3) => g.Game = input.Int32(e3, p3),
                                ["stake"] = (e3, p3) => g.Stake = input.Int32(e3, p3),
                                ["moves"] = (e3, p3) =>
                                {
                                    if (!input.RequireKind(e3, JsonValueKind.Array, p3, "tableau")) return;
                                    int length = e3.GetArrayLength();
                                    if (length >= SavedCards.HandSize) { input.Report.Add(p3, ValidationCode.LimitExceeded, $"{length} places jouées, au plus {SavedCards.HandSize - 1}."); return; }
                                    var moves = new List<int?>();
                                    int k = 0;
                                    foreach (JsonElement m in e3.EnumerateArray()) moves.Add(input.Int32(m, p3 + "[" + (k++).ToString(CultureInfo.InvariantCulture) + "]"));
                                    g.Moves = moves;
                                },
                            });
                            if (gok) cd.Game = g;
                        },
                    });
                    if (cok) c.Cards = cd;
                },
                ["mount"] = (v, p) =>   // sous-lot V2.28d (2b) (version 22) : la monture, facultative
                {
                    c.Present.Add("mount");
                    c.Mount = input.Text(v, p);
                },
                ["companions"] = (v, p) =>   // compagnons (version 20) : la troupe du personnage, facultative
                {
                    c.Present.Add("companions");
                    var cp = new SavedCompanionsData();
                    bool cok = input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["slots"] = (ev2, ep) => cp.Slots = input.Int32(ev2, ep),
                        ["recruited"] = (ev2, ep) => cp.Recruited = input.ReadLimitedList(ev2, ep, SavedCompanions.MaxRecruited,
                            n => $"{n} compagnons, au plus {SavedCompanions.MaxRecruited}.", (e, ip) =>
                            {
                                var r = new SavedCompanionData();
                                bool rok = input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                                {
                                    ["id"] = (ev3, ep3) => r.Id = input.Text(ev3, ep3),
                                    ["bond"] = (ev3, ep3) => r.Bond = input.Int32(ev3, ep3),
                                    ["approval"] = (ev3, ep3) => r.Approval = input.Int32(ev3, ep3),
                                    ["trait"] = (ev3, ep3) => r.Trait = input.NullableText(ev3, ep3),
                                    ["down"] = (ev3, ep3) => r.Down = input.Boolean(ev3, ep3),
                                });
                                return rok ? r : null;
                            }),
                        ["active"] = (ev2, ep) => cp.Active = input.ReadLimitedList(ev2, ep, SavedCompanions.MaxSlots,
                            n => $"{n} compagnons actifs, au plus {SavedCompanions.MaxSlots}.", (e, ip) => input.Text(e, ip)),
                        // Décision de Damien du 15 novembre 2026 : anciens mercenaires (estime et trait gardés), facultatif.
                        ["former"] = (ev2, ep) => cp.Former = input.ReadLimitedList(ev2, ep, SavedCompanions.MaxRecruited,
                            n => $"{n} anciens mercenaires, au plus {SavedCompanions.MaxRecruited}.", (e, ip) =>
                            {
                                var r = new SavedCompanionData();
                                bool rok = input.ReadFields(e, ip, new Dictionary<string, Action<JsonElement, string>>
                                {
                                    ["id"] = (ev3, ep3) => r.Id = input.Text(ev3, ep3),
                                    ["approval"] = (ev3, ep3) => r.Approval = input.Int32(ev3, ep3),
                                    ["trait"] = (ev3, ep3) => r.Trait = input.NullableText(ev3, ep3),
                                });
                                return rok ? r : null;
                            }),
                    });
                    if (cok) c.Companions = cp;
                },
                ["look"] = (v, p) =>   // sous-lot V2.16 (version 17) : aspect du héros, facultatif
                {
                    c.Present.Add("look");
                    var lk = new SavedLookData();
                    bool lok = input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["body"] = (ev2, ep) => lk.Body = input.Text(ev2, ep),
                        ["hair"] = (ev2, ep) => lk.Hair = input.Int32(ev2, ep),
                        ["beard"] = (ev2, ep) => lk.Beard = input.Boolean(ev2, ep),
                        ["dark"] = (ev2, ep) => lk.Dark = input.Boolean(ev2, ep),
                        ["hairTone"] = (ev2, ep) => lk.HairTone = input.Int32(ev2, ep),
                        ["palette"] = (ev2, ep) => lk.Palette = input.Int32(ev2, ep),
                    });
                    if (lok) c.Look = lk;
                },
                ["fishing"] = (v, p) =>   // pêche et carnet (version 21), facultatif
                {
                    c.Present.Add("fishing");
                    var fd = new SavedFishingData();
                    bool fok = input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["casts"] = (ev2, ep) => fd.Casts = input.Int64(ev2, ep),
                        ["log"] = (ev2, ep) => fd.Log = input.ReadLimitedList(ev2, ep, SavedFishing.MaxLog, n => $"{n} espèces, au plus {SavedFishing.MaxLog}.", (e3, ip3) =>
                        {
                            var cd = new SavedCatchData();
                            return input.ReadFields(e3, ip3, new Dictionary<string, Action<JsonElement, string>>
                            {
                                ["fish"] = (e4, p4) => cd.Fish = input.Text(e4, p4),
                                ["count"] = (e4, p4) => cd.Count = input.Int64(e4, p4),
                                ["best"] = (e4, p4) => cd.Best = input.Int32(e4, p4),
                            }) ? cd : null;
                        }),
                    });
                    if (fok) c.Fishing = fd;
                },
            });
            return ok ? c : null;
        }

        private static StoryStateData? ReadStory(JsonInput input, JsonElement element, string path)
        {
            var st = new StoryStateData();
            List<string?>? Ids(JsonElement v, string p) => input.ReadLimitedList(v, p, SaveValidator.MaxStoryEntries,
                n => $"{n} entrées, au plus {SaveValidator.MaxStoryEntries}.", (e, ip) => input.Text(e, ip));
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["facts"] = (v, p) => st.Facts = Ids(v, p),
                ["discoveries"] = (v, p) => st.Discoveries = Ids(v, p),
                ["tracked"] = (v, p) =>   // sous-lot V1.6 (version 8)
                {
                    st.HasTracked = true;
                    st.Tracked = input.NullableText(v, p);
                },
                ["trust"] = (v, p) => st.Trust = ScenarioJsonReader.ReadIntegerMap(input, v, p),
                ["reputation"] = (v, p) => st.Reputation = ScenarioJsonReader.ReadIntegerMap(input, v, p),   // sous-lot V2.7 (version 15)
                ["festivals"] = (v, p) => st.Festivals = ScenarioJsonReader.ReadIntegerMap(input, v, p),   // sous-lot V2.10 (version 16)
                ["hunted"] = (v, p) => st.Hunted = input.ReadLimitedList(v, p, SavedStory.MaxHunted,   // relecture de la PR #79 (version 10)
                    n => $"{n} créatures, au plus {SavedStory.MaxHunted}.", (e, ip) => input.Text(e, ip)),
                ["guild"] = (v, p) =>   // sous-lot V1.7 (version 10) : carte d'aventurier
                {
                    st.HasGuild = true;
                    st.Guild = v.ValueKind == JsonValueKind.Null ? null : ReadGuild(input, v, p);
                },
                ["quests"] = (v, p) =>
                {
                    if (!input.RequireKind(v, JsonValueKind.Object, p, "objet « quête : avancement »")) return;
                    var quests = new List<(string, QuestProgressData?)>();
                    foreach (JsonProperty property in input.UniqueProperties(v, p))
                    {
                        if (quests.Count >= SaveValidator.MaxStoryEntries) { input.Report.Add(p, ValidationCode.LimitExceeded, $"au plus {SaveValidator.MaxStoryEntries} quêtes."); return; }
                        var q = new QuestProgressData();
                        bool qok = input.ReadFields(property.Value, p + "." + property.Name, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["step"] = (qv, qp) => q.Step = input.Text(qv, qp),
                            ["progress"] = (qv, qp) => q.Progress = input.Int64(qv, qp),
                        });
                        quests.Add((property.Name, qok ? q : null));
                    }
                    st.Quests = quests;
                },
            });
            return ok ? st : null;
        }

        /// <summary>Sous-lot V1.7 : carte d'aventurier (<c>story.guild</c>, version 10).</summary>
        private static GuildCardData? ReadGuild(JsonInput input, JsonElement element, string path)
        {
            var g = new GuildCardData();
            List<string?>? Ids(JsonElement v, string p, int max) => input.ReadLimitedList(v, p, max, n => $"{n} entrées, au plus {max}.", (e, ip) => input.Text(e, ip));
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["rank"] = (v, p) => g.Rank = input.Text(v, p),
                ["points"] = (v, p) => g.Points = input.Int64(v, p),
                ["contracts"] = (v, p) => g.Contracts = input.Int64(v, p),
                ["titles"] = (v, p) => g.Titles = Ids(v, p, SavedGuildCard.MaxTitles),
                ["title"] = (v, p) =>
                {
                    g.HasTitle = true;
                    g.Title = input.NullableText(v, p);
                },
                ["active"] = (v, p) =>
                {
                    if (!input.RequireKind(v, JsonValueKind.Object, p, "objet « contrat : avancement »")) return;
                    var list = new List<KeyValuePair<string, long?>>();
                    foreach (JsonProperty property in input.UniqueProperties(v, p))
                    {
                        if (list.Count >= SavedGuildCard.MaxActive) { input.Report.Add(p, ValidationCode.LimitExceeded, $"au plus {SavedGuildCard.MaxActive} contrats en cours."); return; }
                        list.Add(new KeyValuePair<string, long?>(property.Name, input.Int64(property.Value, p + "." + property.Name)));
                    }
                    g.Active = list;
                },
                ["day"] = (v, p) => g.Day = input.Int64(v, p),
                ["taken"] = (v, p) => g.Taken = Ids(v, p, SavedGuildCard.MaxTaken),
            });
            return ok ? g : null;
        }

        /// <summary>
        /// Une place de l'inventaire (<c>item</c>, <c>count</c>) ; sous-lot V1.3 (version 9) : instance d'objet, avec <c>properties</c>
        /// facultatif ; sous-lot V1.4 (version 11) : <c>quality</c>, <c>signedBy</c> et <c>wear</c>, facultatifs. Avec
        /// <paramref name="withCount"/> faux (objet porté sous sa forme d'instance), pas de <c>count</c>.
        /// </summary>
        private static ItemStackData? ReadStack(JsonInput input, JsonElement element, string path, bool withCount = true)
        {
            var stack = new ItemStackData();
            var fields = new Dictionary<string, Action<JsonElement, string>>
            {
                ["item"] = (v, p) => stack.Item = input.Text(v, p),
                ["properties"] = (v, p) => stack.Properties = input.ReadLimitedList(v, p, SaveValidator.MaxProperties,
                    n => $"{n} propriétés, au plus {SaveValidator.MaxProperties}.", (e, ip) => ReadProperty(input, e, ip)),
                // Sous-lot V1.4 (version 11) : qualité de fabrication, signature d'un chef-d'œuvre, usure.
                ["quality"] = (v, p) =>
                {
                    stack.Present.Add("quality");
                    stack.Quality = input.Text(v, p);
                },
                ["signedBy"] = (v, p) =>
                {
                    stack.Present.Add("signedBy");
                    stack.SignedBy = input.Text(v, p);
                },
                ["wear"] = (v, p) =>
                {
                    stack.Present.Add("wear");
                    stack.Wear = input.Int32(v, p);
                },
                // V3.20 (version 36, forge poussée) : amélioration, pierres serties, rune gravée.
                ["upgrade"] = (v, p) =>
                {
                    stack.Present.Add("upgrade");
                    stack.Upgrade = input.Int32(v, p);
                },
                ["gems"] = (v, p) =>
                {
                    stack.Present.Add("gems");
                    stack.Gems = input.ReadLimitedList(v, p, SaveValidator.MaxGems, n => $"{n} pierres, au plus {SaveValidator.MaxGems}.", (e, ip) => input.Text(e, ip));
                },
                ["rune"] = (v, p) =>
                {
                    stack.Present.Add("rune");
                    stack.Rune = input.Text(v, p);
                },
            };
            if (withCount) fields["count"] = (v, p) => stack.Count = input.Int32(v, p);
            bool ok = input.ReadFields(element, path, fields);
            return ok ? stack : null;
        }

        private static PropertyRollData? ReadProperty(JsonInput input, JsonElement element, string path)
        {
            var r = new PropertyRollData();
            bool ok = input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => r.Id = input.Text(v, p),
                ["value"] = (v, p) => r.Value = input.Int32(v, p),
            });
            return ok ? r : null;
        }

        /// <summary>
        /// Objet porté par emplacement : l'identifiant de l'objet, ou (sous-lot V1.3, version 9) son instance <c>{ "item": …, "properties": […] }</c>,
        /// gardée à part dans <paramref name="instances"/>.
        /// </summary>
        private static List<KeyValuePair<string, string?>>? ReadEquipment(JsonInput input, JsonElement element, string path,
            out List<KeyValuePair<string, ItemStackData>>? instances)
        {
            instances = null;
            if (!input.RequireKind(element, JsonValueKind.Object, path, "objet « emplacement : objet »")) return null;
            var map = new List<KeyValuePair<string, string?>>();
            foreach (JsonProperty property in input.UniqueProperties(element, path))
            {
                if (map.Count >= SaveValidator.MaxEquipment) { input.Report.Add(path, ValidationCode.LimitExceeded, $"au plus {SaveValidator.MaxEquipment} emplacements."); return null; }
                string p = path + "." + property.Name;
                if (property.Value.ValueKind == JsonValueKind.Object)
                {
                    ItemStackData? instance = ReadStack(input, property.Value, p, withCount: false);
                    map.Add(new KeyValuePair<string, string?>(property.Name, instance?.Item));
                    if (instance != null) (instances ??= new List<KeyValuePair<string, ItemStackData>>()).Add(new KeyValuePair<string, ItemStackData>(property.Name, instance));
                }
                else map.Add(new KeyValuePair<string, string?>(property.Name, input.Text(property.Value, p)));
            }
            return map;
        }
        /// <summary>Sous-lot V1.7 : la carte d'aventurier sur une ligne, dans l'ordre des champs du schéma.</summary>
        private static string Guild(SavedGuildCard g)
        {
            string List(IEnumerable<string> ids) => "[" + string.Join(", ", ids.Select(Quoted)) + "]";
            return "{\"rank\": " + Quoted(g.Rank) + ", \"points\": " + g.Points.ToString(CultureInfo.InvariantCulture)
                + ", \"contracts\": " + g.Contracts.ToString(CultureInfo.InvariantCulture) + ", \"titles\": " + List(g.Titles)
                + ", \"title\": " + (g.Title is null ? "null" : Quoted(g.Title))
                + ", \"active\": {" + string.Join(", ", g.Active.Select(a => Quoted(a.Key) + ": " + a.Value.ToString(CultureInfo.InvariantCulture))) + "}"
                + ", \"day\": " + g.Day.ToString(CultureInfo.InvariantCulture) + ", \"taken\": " + List(g.Taken) + "}";
        }


        /// <summary>Sous-lot V1.3 : propriétés tirées d'une instance, sur une ligne : <c>[{"id": "property.…", "value": 12}, …]</c>.</summary>
        private static string Properties(IReadOnlyList<RolledProperty> properties)
        {
            if (properties.Any(r => !SaveValidator.IsPropertyId(r.Id) || r.Value < 1 || r.Value > SaveValidator.MaxPropertyValue))
                throw new ArgumentException("Propriétés tirées hors du format des sauvegardes.", nameof(properties));
            return "[" + string.Join(", ", properties.Select(r => "{\"id\": " + Quoted(r.Id) + ", \"value\": " + r.Value.ToString(CultureInfo.InvariantCulture) + "}")) + "]";
        }
        // Identifiants écrits sans échappement : le format de SaveValidator.IsDataId, exigé aussi à la lecture (revue Codex de la PR #43).
        /// <summary>
        /// V3.23 (version 39) : <c>worldBosses</c> : <c>occurrences</c> (occurrences en cours, état capturé de l'événement ; place et chemin dans ±4 096 m, revue Codex de la PR #370) et
        /// <c>damages</c> (objectifs brisés à réparer, « boss.cible.objectif »). Une forme invalide est signalée au chemin, rien n'est gardé.
        /// </summary>
        private static SavedWorldBosses? ReadWorldBosses(JsonInput input, JsonElement v, string p)
        {
            var occurrences = new List<SavedWorldBossOccurrence>();
            var damages = new List<SavedWorldBossDamage>();
            int errors = input.Report.Errors.Count;
            bool read = input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
            {
                ["occurrences"] = (e, ep) => input.ReadLimitedList(e, ep, SavedWorldBosses.MaxOccurrences,
                    n => $"{n} occurrences, au plus {SavedWorldBosses.MaxOccurrences}.", (o, op) =>
                    {
                        if (ReadOccurrence(input, o, op) is SavedWorldBossOccurrence x) occurrences.Add(x);
                        return "";
                    }),
                ["damages"] = (e, ep) => input.ReadLimitedList(e, ep, SavedWorldBosses.MaxDamages,
                    n => $"{n} dégâts, au plus {SavedWorldBosses.MaxDamages}.", (d, dp) =>
                    {
                        string? text = input.Text(d, dp);
                        string[] parts = text?.Split('.') ?? Array.Empty<string>();
                        if (text != null && parts.Length != 3) input.Report.Add(dp, ValidationCode.InvalidValue, "dégât « boss.cible.objectif » attendu.");
                        else if (text != null)
                        {
                            try { damages.Add(new SavedWorldBossDamage(parts[0], parts[1], parts[2])); }
                            catch (ArgumentException x) { input.Report.Add(dp, ValidationCode.InvalidValue, x.Message); }
                        }
                        return text;
                    }),
            });
            if (!read || input.Report.Errors.Count != errors) return null;
            try { return new SavedWorldBosses(occurrences, damages); }
            catch (ArgumentException x) { input.Report.Add(p, ValidationCode.InvalidValue, x.Message); return null; }
        }

        /// <summary>
        /// V3.24.6 (version 46) : <c>stalls</c> : <c>made</c> (pièces de ta main : <c>{ "item", "quality"?, "count" }</c>, qualité « superior »
        /// ou absente) et <c>rented</c> (échoppes louées, par identifiant), chacun facultatif mais jamais vide. Une forme invalide est signalée au
        /// chemin, rien n'est gardé. V3.24.6d (version 48) : pièces fraîches (<c>fresh</c> et <c>day</c> d'une pièce de ta main, <c>day</c>
        /// d'une case) et <c>cross</c> (commandes croisées) ; leurs chemins vont dans <paramref name="version48"/> (refusés avant la version 48).
        /// V3.30.0 (version 49) : <c>regulars</c> d'une échoppe (habitués), dont les chemins vont dans <paramref name="version49"/>.
        /// </summary>
        private static SavedStalls? ReadStalls(JsonInput input, JsonElement v, string p, List<string> version48, List<string> version49)
        {
            SavedCrossOrders? cross = null;
            var made = new List<SavedMade>();
            var rented = new List<SavedStall>();
            int errors = input.Report.Errors.Count;
            bool read = input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
            {
                ["made"] = (e, ep) =>
                {
                    List<string?>? list = input.ReadLimitedList(e, ep, SavedStalls.MaxMadeEntries, n => $"{n} entrées, au plus {SavedStalls.MaxMadeEntries}.", (o, op) =>
                    {
                        string? item = null, quality = null;
                        int? count = null, fresh = null;
                        long? freshDay = null;
                        if (!input.ReadFields(o, op, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["item"] = (x, xp) => item = input.Text(x, xp),
                            ["quality"] = (x, xp) => quality = input.Text(x, xp),
                            ["count"] = (x, xp) => count = input.Int32(x, xp),
                            ["fresh"] = (x, xp) =>
                            {
                                version48.Add(xp);
                                fresh = input.Int32(x, xp);
                                if (fresh < 1) input.Report.Add(xp, ValidationCode.InvalidValue, "« fresh » est absent sans pièce fraîche.");
                            },
                            ["day"] = (x, xp) =>
                            {
                                version48.Add(xp);
                                freshDay = input.Int64(x, xp);
                                if (freshDay < 0) input.Report.Add(xp, ValidationCode.InvalidValue, "jour de la prise négatif.");
                            },
                        })) return "";
                        if (fresh != null && freshDay is null) { StallMissing(input, op + ".day", "jour de la prise"); return ""; }
                        if (freshDay != null && fresh is null) { StallMissing(input, op + ".fresh", "pièces fraîches"); return ""; }
                        if (item is null) { StallMissing(input, op + ".item", "objet"); return ""; }
                        if (count is null) { StallMissing(input, op + ".count", "quantité"); return ""; }
                        if (!(StallQuality(input, quality, op + ".quality", allowMasterwork: false) is ItemQuality q)) return "";
                        try { made.Add(new SavedMade(item, q, count.Value, fresh ?? 0, freshDay ?? -1)); }
                        catch (ArgumentException x) { input.Report.Add(op, ValidationCode.InvalidValue, x.Message); }
                        return item;
                    });
                    if (list != null && list.Count == 0) input.Report.Add(ep, ValidationCode.InvalidValue, "aucune pièce : le champ est absent quand il n'y en a pas.");
                },
                ["rented"] = (e, ep) =>
                {
                    if (!input.RequireKind(e, JsonValueKind.Object, ep, "objet « échoppe : état »")) return;
                    int count = 0;
                    foreach (JsonProperty stall in input.UniqueProperties(e, ep))
                    {
                        if (++count > SavedStalls.MaxStalls) { input.Report.Add(ep, ValidationCode.LimitExceeded, $"au plus {SavedStalls.MaxStalls} échoppes."); return; }
                        if (ReadStall(input, stall.Name, stall.Value, ep + "." + stall.Name, version48, version49) is SavedStall s) rented.Add(s);
                    }
                    if (count == 0) input.Report.Add(ep, ValidationCode.InvalidValue, "aucune échoppe : le champ est absent quand il n'y en a pas.");
                },
                ["cross"] = (e, ep) =>
                {
                    version48.Add(ep);
                    SavedStallOrder? order = null;
                    long? taken = null;
                    int? done = null;
                    if (!input.ReadFields(e, ep, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["order"] = (x, xp) => order = ReadStallOrder(input, x, xp),
                        ["taken"] = (x, xp) => taken = input.Int64(x, xp),
                        ["done"] = (x, xp) =>
                        {
                            done = input.Int32(x, xp);
                            if (done < 1) input.Report.Add(xp, ValidationCode.InvalidValue, "« done » est absent tant qu'aucune commande croisée n'a été livrée.");
                        },
                    })) return;
                    if (taken is null) { StallMissing(input, ep + ".taken", "jour où la commande croisée a été prise"); return; }
                    if (taken < 0) { input.Report.Add(ep + ".taken", ValidationCode.InvalidValue, "jour négatif."); return; }
                    try { cross = new SavedCrossOrders(order, taken.Value, done ?? 0); }
                    catch (ArgumentException x) { input.Report.Add(ep, ValidationCode.InvalidValue, x.Message); }
                },
            });
            if (!read || input.Report.Errors.Count != errors) return null;
            try { return new SavedStalls(made, rented, cross); }
            catch (ArgumentException x) { input.Report.Add(p, ValidationCode.InvalidValue, x.Message); return null; }
        }

        private static SavedStall? ReadStall(JsonInput input, string id, JsonElement v, string p, List<string> version48, List<string> version49)
        {
            int? reputation = null, served = null, sold = null, clerk = null, orders = null;
            long? day = null, earned = null, taken = null;
            bool? held = null;
            SavedStallOrder? order = null;
            var slots = new List<SavedStallSlot>();
            bool hasSlots = false;
            var feasts = new List<KeyValuePair<string, long>>();
            var regulars = new List<SavedRegular>();
            int errors = input.Report.Errors.Count;
            bool read = input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
            {
                ["regulars"] = (x, xp) =>   // V3.30.0 (version 49)
                {
                    version49.Add(xp);
                    if (!input.RequireKind(x, JsonValueKind.Object, xp, "objet « habitué : dernier passage »")) return;
                    int count = 0;
                    foreach (JsonProperty r in input.UniqueProperties(x, xp))
                    {
                        if (++count > SavedStalls.MaxRegulars) { input.Report.Add(xp, ValidationCode.LimitExceeded, $"au plus {SavedStalls.MaxRegulars} habitués."); return; }
                        if (ReadRegular(input, r.Name, r.Value, xp + "." + r.Name) is SavedRegular known) regulars.Add(known);
                    }
                    if (count == 0) input.Report.Add(xp, ValidationCode.InvalidValue, "aucun habitué : le champ est absent quand il n'y en a pas.");
                },
                ["reputation"] = (x, xp) => reputation = input.Int32(x, xp),
                ["day"] = (x, xp) => day = input.Int64(x, xp),
                ["served"] = (x, xp) => served = input.Int32(x, xp),
                ["sold"] = (x, xp) => sold = input.Int32(x, xp),
                ["clerk"] = (x, xp) => clerk = input.Int32(x, xp),
                ["earned"] = (x, xp) => earned = input.Int64(x, xp),
                ["held"] = (x, xp) =>
                {
                    held = input.Boolean(x, xp);
                    if (held == false) input.Report.Add(xp, ValidationCode.InvalidValue, "« held » s'écrit seulement vrai (absent : jour pas encore tenu).");
                },
                ["slots"] = (x, xp) =>
                {
                    hasSlots = true;
                    input.ReadLimitedList(x, xp, SavedStalls.MaxSlots, n => $"{n} cases, au plus {SavedStalls.MaxSlots}.", (o, op) =>
                    {
                        string? item = null, quality = null;
                        int? count = null;
                        long? freshDay = null;
                        bool? signed = null;
                        if (!input.ReadFields(o, op, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["item"] = (y, yp) => item = input.Text(y, yp),
                            ["quality"] = (y, yp) => quality = input.Text(y, yp),
                            ["signed"] = (y, yp) =>
                            {
                                signed = input.Boolean(y, yp);
                                if (signed == false) input.Report.Add(yp, ValidationCode.InvalidValue, "« signed » s'écrit seulement vrai (absent : sans marque).");
                            },
                            ["count"] = (y, yp) => count = input.Int32(y, yp),
                            ["day"] = (y, yp) =>
                            {
                                version48.Add(yp);
                                freshDay = input.Int64(y, yp);
                                if (freshDay < 0) input.Report.Add(yp, ValidationCode.InvalidValue, "« day » (jour de la prise) est absent pour une pièce sans fraîcheur.");
                            },
                        })) return "";
                        if (item is null) { StallMissing(input, op + ".item", "objet"); return ""; }
                        if (count is null) { StallMissing(input, op + ".count", "quantité"); return ""; }
                        if (!(StallQuality(input, quality, op + ".quality", allowMasterwork: true) is ItemQuality q)) return "";
                        try { slots.Add(new SavedStallSlot(item, q, signed == true, count.Value, freshDay ?? -1)); }
                        catch (ArgumentException ex) { input.Report.Add(op, ValidationCode.InvalidValue, ex.Message); }
                        return item;
                    });
                },
                ["order"] = (x, xp) => order = ReadStallOrder(input, x, xp),
                ["taken"] = (x, xp) => taken = input.Int64(x, xp),
                ["orders"] = (x, xp) => orders = input.Int32(x, xp),
                ["feasts"] = (x, xp) =>
                {
                    if (!input.RequireKind(x, JsonValueKind.Object, xp, "objet « fête : édition »")) return;
                    foreach (JsonProperty f in input.UniqueProperties(x, xp))
                        if (input.Int64(f.Value, xp + "." + f.Name) is long edition) feasts.Add(new KeyValuePair<string, long>(f.Name, edition));
                    if (feasts.Count == 0 && input.Report.Errors.Count == errors) input.Report.Add(xp, ValidationCode.InvalidValue, "aucune fête : le champ est absent quand il n'y en a pas.");
                },
            });
            if (!read) return null;
            foreach ((string field, bool present) in new[] { ("reputation", reputation != null), ("day", day != null), ("served", served != null), ("sold", sold != null),
                         ("clerk", clerk != null), ("earned", earned != null), ("slots", hasSlots) })
                if (!present) StallMissing(input, p + "." + field, "état de l'échoppe");
            if (taken == -1) input.Report.Add(p + ".taken", ValidationCode.InvalidValue, "« taken » est absent tant qu'aucune commande n'a été prise.");
            if (orders == 0) input.Report.Add(p + ".orders", ValidationCode.InvalidValue, "« orders » est absent tant qu'aucune commande n'a été livrée.");
            if (input.Report.Errors.Count != errors) return null;
            try
            {
                return new SavedStall(id, reputation!.Value, slots, day!.Value, served!.Value, sold!.Value, clerk!.Value, earned!.Value, held == true, order,
                    taken ?? -1, orders ?? 0, feasts, regulars);
            }
            catch (ArgumentException ex) { input.Report.Add(p, ValidationCode.InvalidValue, ex.Message); return null; }
        }

        /// <summary>V3.30.0 (version 49) : dernier passage d'un habitué (<c>{ "day", "item", "deal"? }</c>, prix affiché : absent), ou null (refusé au chemin).</summary>
        private static SavedRegular? ReadRegular(JsonInput input, string id, JsonElement x, string xp)
        {
            long? day = null;
            string? item = null, deal = null;
            if (!input.ReadFields(x, xp, new Dictionary<string, Action<JsonElement, string>>
            {
                ["day"] = (y, yp) => day = input.Int64(y, yp),
                ["item"] = (y, yp) => item = input.Text(y, yp),
                ["deal"] = (y, yp) => deal = input.Text(y, yp),
            })) return null;
            if (day is null) { StallMissing(input, xp + ".day", "jour du passage"); return null; }
            if (item is null) { StallMissing(input, xp + ".item", "pièce"); return null; }
            int kind = deal is null ? 0 : SavedRegular.DealNames.ToList().IndexOf(deal);
            if (kind < 0 || deal == SavedRegular.DealNames[0])
            {
                input.Report.Add(xp + ".deal", ValidationCode.InvalidValue, $"passage « {deal} » : « less », « more » ou « refused » (prix affiché : absent).");
                return null;
            }
            try { return new SavedRegular(id, day.Value, item, (StallDeal)kind); }
            catch (ArgumentException ex) { input.Report.Add(xp, ValidationCode.InvalidValue, ex.Message); return null; }
        }

        /// <summary>V3.24.6 : commande acceptée (<c>{ "id", "due" }</c>), ou null (refusée au chemin) ; V3.24.6d : aussi d'une commande croisée.</summary>
        private static SavedStallOrder? ReadStallOrder(JsonInput input, JsonElement x, string xp)
        {
            string? oid = null;
            long? due = null;
            if (!input.ReadFields(x, xp, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (y, yp) => oid = input.Text(y, yp),
                ["due"] = (y, yp) => due = input.Int64(y, yp),
            })) return null;
            if (oid is null) { StallMissing(input, xp + ".id", "commande"); return null; }
            if (due is null) { StallMissing(input, xp + ".due", "dernier jour"); return null; }
            try { return new SavedStallOrder(oid, due.Value); }
            catch (ArgumentException ex) { input.Report.Add(xp, ValidationCode.InvalidValue, ex.Message); return null; }
        }

        /// <summary>V3.24.6 : qualité écrite d'une pièce de l'échoppe (absente : normale), ou null (refusée au chemin).</summary>
        private static ItemQuality? StallQuality(JsonInput input, string? quality, string path, bool allowMasterwork)
        {
            if (quality is null) return ItemQuality.Normal;
            if (quality == "superior") return ItemQuality.Superior;
            if (quality == "masterwork" && allowMasterwork) return ItemQuality.Masterwork;
            input.Report.Add(path, ValidationCode.InvalidValue, $"qualité « {quality} » : « superior »{(allowMasterwork ? " ou « masterwork »" : "")} (normale : absente).");
            return null;
        }

        private static void StallMissing(JsonInput input, string path, string what) =>
            input.Report.Add(path, ValidationCode.MissingField, $"champ obligatoire absent ({what}).");

        /// <summary>
        /// V3.24.2 (version 43) : <c>chronicle</c> : <c>since</c> (jour du monde où la chronique a commencé d'être tenue) et <c>entries</c>
        /// (<c>{ "id": …, "day": jour }</c>, <c>day</c> facultatif), dans l'ordre d'écriture. Une forme invalide est signalée au chemin, rien n'est gardé.
        /// </summary>
        private static SavedChronicle? ReadChronicle(JsonInput input, JsonElement v, string p)
        {
            long? since = null;
            var entries = new List<SavedChronicleEntry>();
            int errors = input.Report.Errors.Count;
            bool read = input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
            {
                ["since"] = (e, ep) => since = input.Int64(e, ep),
                ["entries"] = (e, ep) => input.ReadLimitedList(e, ep, SavedChronicle.MaxEntries,
                    n => $"{n} entrées, au plus {SavedChronicle.MaxEntries}.", (o, op) =>
                    {
                        string? id = null;
                        long? day = null;
                        bool hasId = false;
                        if (!input.ReadFields(o, op, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["id"] = (x, xp) => { hasId = true; id = input.Text(x, xp); },
                            ["day"] = (x, xp) => day = input.Int64(x, xp),
                        })) return "";
                        if (!hasId) { input.Report.Add(op + ".id", ValidationCode.MissingField, "champ obligatoire absent (entrée)."); return ""; }
                        if (id is null) return "";
                        try { entries.Add(new SavedChronicleEntry(id, day)); }
                        catch (ArgumentException x) { input.Report.Add(op, ValidationCode.InvalidValue, x.Message); }
                        return id;
                    }),
            });
            if (!read || input.Report.Errors.Count != errors) return null;
            try { return new SavedChronicle(since, entries); }
            catch (ArgumentException x) { input.Report.Add(p, ValidationCode.InvalidValue, x.Message); return null; }
        }

        /// <summary>
        /// V3.30.1 (version 50) : <c>rumors</c> : <c>moments</c>, <c>words</c>, <c>leads</c>, <c>minutes</c> et <c>stallDays</c>, chacun facultatif mais
        /// jamais vide (<see cref="SavedRumors"/>). Une forme invalide est signalée au chemin, rien n'est gardé.
        /// </summary>
        private static SavedRumors? ReadRumors(JsonInput input, JsonElement v, string p)
        {
            var moments = new List<SavedRumorMoment>();
            var words = new List<SavedRumorWord>();
            var leads = new List<SavedRumorLead>();
            var minutes = new List<KeyValuePair<string, int>>();
            var stallDays = new List<long>();
            int errors = input.Report.Errors.Count;
            void Missing(string at, string what) => input.Report.Add(at, ValidationCode.MissingField, $"champ obligatoire absent ({what}).");
            void Empty(string at) => input.Report.Add(at, ValidationCode.InvalidValue, "vide : le champ est absent quand il n'y a rien.");
            bool? Flag(JsonElement x, string xp)
            {
                if (x.ValueKind == JsonValueKind.True) return true;
                input.Report.Add(xp, ValidationCode.InvalidValue, "« true », ou champ absent.");
                return null;
            }
            bool read = input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
            {
                ["moments"] = (e, ep) =>
                {
                    List<string?>? list = input.ReadLimitedList(e, ep, SavedRumors.MaxMoments, n => $"{n} petits faits, au plus {SavedRumors.MaxMoments}.", (o, op) =>
                    {
                        string? id = null, rare = null;
                        long? day = null;
                        int? minute = null, x = null, z = null, count = null;
                        int before = input.Report.Errors.Count;
                        if (!input.ReadFields(o, op, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["id"] = (y, yp) => id = input.Text(y, yp),
                            ["day"] = (y, yp) => day = input.Int64(y, yp),
                            ["minute"] = (y, yp) => minute = input.Int32(y, yp),
                            ["x"] = (y, yp) => x = input.Int32(y, yp),
                            ["z"] = (y, yp) => z = input.Int32(y, yp),
                            ["count"] = (y, yp) => count = input.Int32(y, yp),
                            ["rare"] = (y, yp) => rare = input.Text(y, yp),
                        }) || input.Report.Errors.Count != before) return "";
                        if (id is null) Missing(op + ".id", "fait");
                        if (day is null) Missing(op + ".day", "jour");
                        if (minute is null) Missing(op + ".minute", "minute");
                        if (x is null) Missing(op + ".x", "place");
                        if (z is null) Missing(op + ".z", "place");
                        if (input.Report.Errors.Count != before) return "";
                        try
                        {
                            var moment = new SavedRumorMoment(id!, day!.Value, minute!.Value, x!.Value, z!.Value, count ?? 1, rare);
                            if (moments.Any(m => m.Key == moment.Key)) input.Report.Add(op, ValidationCode.DuplicateId, $"fait « {moment.Key} » en double.");
                            else moments.Add(moment);
                        }
                        catch (ArgumentException a) { input.Report.Add(op, ValidationCode.InvalidValue, a.Message); }
                        return "";
                    });
                    if (list != null && list.Count == 0) Empty(ep);
                },
                ["words"] = (e, ep) =>
                {
                    List<string?>? list = input.ReadLimitedList(e, ep, SavedRumors.MaxWords, n => $"{n} mots du joueur, au plus {SavedRumors.MaxWords}.", (o, op) =>
                    {
                        string? deed = null, relay = null;
                        long? day = null;
                        int? minute = null;
                        bool? boast = null;
                        int before = input.Report.Errors.Count;
                        if (!input.ReadFields(o, op, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["deed"] = (y, yp) => deed = input.Text(y, yp),
                            ["relay"] = (y, yp) => relay = input.Text(y, yp),
                            ["day"] = (y, yp) => day = input.Int64(y, yp),
                            ["minute"] = (y, yp) => minute = input.Int32(y, yp),
                            ["boast"] = (y, yp) => boast = Flag(y, yp),
                        }) || input.Report.Errors.Count != before) return "";
                        if (deed is null) Missing(op + ".deed", "fait");
                        if (relay is null) Missing(op + ".relay", "lieu");
                        if (day is null) Missing(op + ".day", "jour");
                        if (minute is null) Missing(op + ".minute", "minute");
                        if (input.Report.Errors.Count != before) return "";
                        try { words.Add(new SavedRumorWord(deed!, relay!, day!.Value, minute!.Value, boast == true)); }
                        catch (ArgumentException a) { input.Report.Add(op, ValidationCode.InvalidValue, a.Message); }
                        return "";
                    });
                    if (list != null && list.Count == 0) Empty(ep);
                },
                ["leads"] = (e, ep) =>
                {
                    if (!input.RequireKind(e, JsonValueKind.Object, ep, "objet « piste : où et de qui »")) return;
                    int count = 0;
                    foreach (JsonProperty lead in input.UniqueProperties(e, ep))
                    {
                        if (++count > SavedRumors.MaxLeads) { input.Report.Add(ep, ValidationCode.LimitExceeded, $"au plus {SavedRumors.MaxLeads} pistes."); return; }
                        string op = ep + "." + lead.Name;
                        string? relay = null, npc = null;
                        bool? thanked = null;
                        int before = input.Report.Errors.Count;
                        if (!input.ReadFields(lead.Value, op, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["relay"] = (y, yp) => relay = input.Text(y, yp),
                            ["npc"] = (y, yp) => npc = input.Text(y, yp),
                            ["thanked"] = (y, yp) => thanked = Flag(y, yp),
                        }) || input.Report.Errors.Count != before) continue;
                        if (relay is null) { Missing(op + ".relay", "lieu"); continue; }
                        try { leads.Add(new SavedRumorLead(lead.Name, relay, npc, thanked == true)); }
                        catch (ArgumentException a) { input.Report.Add(op, ValidationCode.InvalidValue, a.Message); }
                    }
                    if (count == 0) Empty(ep);
                },
                ["minutes"] = (e, ep) =>
                {
                    if (!input.RequireKind(e, JsonValueKind.Object, ep, "objet « fait daté : minute »")) return;
                    int count = 0;
                    foreach (JsonProperty deed in input.UniqueProperties(e, ep))
                    {
                        if (++count > SavedRumors.MaxMinutes) { input.Report.Add(ep, ValidationCode.LimitExceeded, $"au plus {SavedRumors.MaxMinutes} faits datés."); return; }
                        string dp = ep + "." + deed.Name;
                        if (!SavedRumors.IsDatedDeed(deed.Name)) input.Report.Add(dp, ValidationCode.InvalidValue, "fait daté mal formé (« fait@jour »).");
                        else if (input.Int32(deed.Value, dp) is int minute)
                        {
                            if (minute < 0 || minute > SavedRumors.LastMinute) input.Report.Add(dp, ValidationCode.OutOfRange, $"{minute} hors de [0, {SavedRumors.LastMinute}].");
                            else minutes.Add(new KeyValuePair<string, int>(deed.Name, minute));
                        }
                    }
                    if (count == 0) Empty(ep);
                },
                ["stallDays"] = (e, ep) =>
                {
                    List<string?>? list = input.ReadLimitedList(e, ep, SavedRumors.MaxStallDays, n => $"{n} jours d'étal, au plus {SavedRumors.MaxStallDays}.", (o, op) =>
                    {
                        if (!(input.Int64(o, op) is long day)) return "";
                        if (day < 0 || day > SavedEvent.MaxDay) input.Report.Add(op, ValidationCode.OutOfRange, $"{day} hors de [0, {SavedEvent.MaxDay}].");
                        else if (stallDays.Count > 0 && day <= stallDays[stallDays.Count - 1]) input.Report.Add(op, ValidationCode.InvalidValue, "jours croissants, sans doublon.");
                        else stallDays.Add(day);
                        return "";
                    });
                    if (list != null && list.Count == 0) Empty(ep);
                },
            });
            if (!read || input.Report.Errors.Count != errors) return null;
            try { return new SavedRumors(moments, words, leads, minutes, stallDays); }
            catch (ArgumentException x) { input.Report.Add(p, ValidationCode.InvalidValue, x.Message); return null; }
        }

        /// <summary>V3.30.1 (version 50) : <c>rumors</c> sur une ligne ; les champs vides et les valeurs par défaut ne s'écrivent pas.</summary>
        private static void WriteRumors(StringBuilder b, SavedRumors rumors)
        {
            string N(long n) => n.ToString(CultureInfo.InvariantCulture);
            var parts = new List<string>();
            if (rumors.Moments.Count > 0)
                parts.Add("\"moments\": [" + string.Join(", ", rumors.Moments.Select(m => "{\"id\": \"" + m.Id + "\", \"day\": " + N(m.Day) + ", \"minute\": " + N(m.Minute)
                    + ", \"x\": " + N(m.X) + ", \"z\": " + N(m.Z) + (m.Count == 1 ? "" : ", \"count\": " + N(m.Count)) + (m.Rare is null ? "" : ", \"rare\": \"" + m.Rare + "\"") + "}")) + "]");
            if (rumors.Words.Count > 0)
                parts.Add("\"words\": [" + string.Join(", ", rumors.Words.Select(w => "{\"deed\": \"" + w.Deed + "\", \"relay\": \"" + w.Relay + "\", \"day\": " + N(w.Day)
                    + ", \"minute\": " + N(w.Minute) + (w.Boast ? ", \"boast\": true" : "") + "}")) + "]");
            if (rumors.Leads.Count > 0)
                parts.Add("\"leads\": {" + string.Join(", ", rumors.Leads.Select(l => "\"" + l.Lead + "\": {\"relay\": \"" + l.Relay + "\"" + (l.Npc is null ? "" : ", \"npc\": \"" + l.Npc + "\"")
                    + (l.Thanked ? ", \"thanked\": true" : "") + "}")) + "}");
            if (rumors.Minutes.Count > 0) parts.Add("\"minutes\": {" + string.Join(", ", rumors.Minutes.Select(m => "\"" + m.Key + "\": " + N(m.Value))) + "}");
            if (rumors.StallDays.Count > 0) parts.Add("\"stallDays\": [" + string.Join(", ", rumors.StallDays.Select(N)) + "]");
            b.Append("      \"rumors\": {").Append(string.Join(", ", parts)).Append("},\n");
        }

        /// <summary>
        /// V3.24.4 (version 45) : <c>heroic</c> : <c>records</c> (<c>{ "&lt;donjon&gt;": { "best": ticks, "wins": n } }</c>), <c>run</c>
        /// (<c>{ "dungeon": …, "rule": …, "ticks": t }</c>) et <c>worn</c> (apparences portées), tous facultatifs. Une forme invalide est
        /// signalée au chemin, rien n'est gardé.
        /// </summary>
        private static SavedHeroic? ReadHeroic(JsonInput input, JsonElement v, string p)
        {
            var records = new List<SavedHeroicRecord>();
            SavedHeroicRun? run = null;
            var worn = new List<string>();
            int errors = input.Report.Errors.Count;
            bool read = input.ReadFields(v, p, new Dictionary<string, Action<JsonElement, string>>
            {
                ["records"] = (e, ep) =>
                {
                    if (!input.RequireKind(e, JsonValueKind.Object, ep, "objet « donjon : record »")) return;
                    foreach (JsonProperty property in input.UniqueProperties(e, ep))
                    {
                        if (records.Count >= SavedHeroic.MaxRecords) { input.Report.Add(ep, ValidationCode.LimitExceeded, $"au plus {SavedHeroic.MaxRecords} records."); return; }
                        string rp = ep + "." + property.Name;
                        long? best = null;
                        int? wins = null;
                        if (!input.ReadFields(property.Value, rp, new Dictionary<string, Action<JsonElement, string>>
                        {
                            ["best"] = (x, xp) => best = input.Int64(x, xp),
                            ["wins"] = (x, xp) => wins = input.Int32(x, xp),
                        })) continue;
                        if (best is null) { input.Report.Add(rp + ".best", ValidationCode.MissingField, "champ obligatoire absent (meilleur temps)."); continue; }
                        if (wins is null) { input.Report.Add(rp + ".wins", ValidationCode.MissingField, "champ obligatoire absent (courses finies)."); continue; }
                        try { records.Add(new SavedHeroicRecord(property.Name, best.Value, wins.Value)); }
                        catch (ArgumentException x) { input.Report.Add(rp, ValidationCode.InvalidValue, x.Message); }
                    }
                },
                ["run"] = (e, ep) =>
                {
                    string? dungeon = null, rule = null;
                    long? ticks = null;
                    if (!input.ReadFields(e, ep, new Dictionary<string, Action<JsonElement, string>>
                    {
                        ["dungeon"] = (x, xp) => dungeon = input.Text(x, xp),
                        ["rule"] = (x, xp) => rule = input.Text(x, xp),
                        ["ticks"] = (x, xp) => ticks = input.Int64(x, xp),
                    })) return;
                    if (dungeon is null) { input.Report.Add(ep + ".dungeon", ValidationCode.MissingField, "champ obligatoire absent (donjon)."); return; }
                    if (rule is null) { input.Report.Add(ep + ".rule", ValidationCode.MissingField, "champ obligatoire absent (règle de la semaine)."); return; }
                    if (ticks is null) { input.Report.Add(ep + ".ticks", ValidationCode.MissingField, "champ obligatoire absent (temps couru)."); return; }
                    try { run = new SavedHeroicRun(dungeon, rule, ticks.Value); }
                    catch (ArgumentException x) { input.Report.Add(ep, ValidationCode.InvalidValue, x.Message); }
                },
                ["worn"] = (e, ep) => input.ReadLimitedList(e, ep, SavedHeroic.MaxWorn, n => $"{n} apparences portées, au plus {SavedHeroic.MaxWorn}.", (x, xp) =>
                {
                    string? look = input.Text(x, xp);
                    if (look != null) worn.Add(look);
                    return look;
                }),
            });
            if (!read || input.Report.Errors.Count != errors) return null;
            try { return new SavedHeroic(records, run, worn); }
            catch (ArgumentException x) { input.Report.Add(p, ValidationCode.InvalidValue, x.Message); return null; }
        }

        private static readonly string[] OccurrenceFields =
        {
            "boss", "window", "signsStartMs", "memory", "nowMs", "gridMs", "stage", "outcome", "site", "at", "path", "destroyed", "objectiveSince",
            "health", "maxHealth", "plate", "players", "shared", "contributions", "streams",
        };

        private static SavedWorldBossOccurrence? ReadOccurrence(JsonInput input, JsonElement o, string op)
        {
            var n = new Dictionary<string, long?>(StringComparer.Ordinal);
            string? boss = null, site = null, target = null;
            bool? shared = null;
            long[]? memory = null, at = null;
            var path = new List<KeyValuePair<long, long>>();
            var contributions = new List<KeyValuePair<string, long>>();
            var own = new List<KeyValuePair<string, long>>();   // V3.23.12 (version 41), facultatif
            var streams = new List<KeyValuePair<ulong, ulong>>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            int errors = input.Report.Errors.Count;
            long[]? Pair(JsonElement e, string ep, int count, bool spatial = false)
            {
                if (!input.RequireKind(e, JsonValueKind.Array, ep, $"liste de {count} entiers")) return null;
                if (e.GetArrayLength() != count) { input.Report.Add(ep, ValidationCode.InvalidValue, $"{count} entiers attendus."); return null; }
                var r = new long[count];
                int k = 0;
                foreach (JsonElement x in e.EnumerateArray())
                {
                    if (!(input.Int64(x, $"{ep}[{k}]") is long l)) return null;
                    // Revue Codex de la PR #370 : une place ou un point de chemin hors de l'espace (±4 096 m, SpaceLimits) est refusé au
                    // chemin précis, avant toute arithmétique (sinon : débordement au premier pas de la partie reprise).
                    if (spatial && (l < -SavedWorldBossOccurrence.MaxCoordinateRaw || l > SavedWorldBossOccurrence.MaxCoordinateRaw))
                    {
                        input.Report.Add($"{ep}[{k}]", ValidationCode.OutOfRange, $"coordonnée hors de ±{SpaceLimits.MaxCoordinateMeters} m (unités brutes de 1/10 000 m).");
                        return null;
                    }
                    r[k++] = l;
                }
                return r;
            }
            var fields = new Dictionary<string, Action<JsonElement, string>>(StringComparer.Ordinal);
            foreach (string name in new[] { "window", "signsStartMs", "nowMs", "gridMs", "stage", "outcome", "destroyed", "objectiveSince", "health", "maxHealth", "plate", "players" })
            {
                string f = name;
                fields[f] = (e, ep) => { seen.Add(f); n[f] = input.Int64(e, ep); };
            }
            fields["boss"] = (e, ep) => { seen.Add("boss"); boss = input.Text(e, ep); };
            fields["site"] = (e, ep) => { seen.Add("site"); site = input.Text(e, ep); };
            fields["target"] = (e, ep) => target = input.Text(e, ep);
            fields["shared"] = (e, ep) => { seen.Add("shared"); shared = input.Boolean(e, ep); };
            fields["memory"] = (e, ep) => { seen.Add("memory"); memory = Pair(e, ep, 4); };
            fields["at"] = (e, ep) => { seen.Add("at"); at = Pair(e, ep, 2, spatial: true); };
            fields["path"] = (e, ep) =>
            {
                seen.Add("path");
                input.ReadLimitedList(e, ep, SavedWorldBossOccurrence.MaxPath, c => $"{c} points, au plus {SavedWorldBossOccurrence.MaxPath}.", (q, qp) =>
                {
                    if (Pair(q, qp, 2, spatial: true) is long[] xz) path.Add(new KeyValuePair<long, long>(xz[0], xz[1]));
                    return "";
                });
            };
            fields["contributions"] = (e, ep) =>
            {
                seen.Add("contributions");
                if (!input.RequireKind(e, JsonValueKind.Object, ep, "objet « joueur : participation »")) return;
                foreach (JsonProperty property in input.UniqueProperties(e, ep))
                {
                    if (contributions.Count >= SavedWorldBossOccurrence.MaxContributors) { input.Report.Add(ep, ValidationCode.LimitExceeded, "trop de participants."); return; }
                    if (input.Int64(property.Value, ep + "." + property.Name) is long amount) contributions.Add(new KeyValuePair<string, long>(property.Name, amount));
                }
            };
            fields["own"] = (e, ep) =>   // V3.23.12 (version 41) : dégâts portés par chaque joueur lui-même
            {
                if (!input.RequireKind(e, JsonValueKind.Object, ep, "objet « joueur : dégâts portés lui-même »")) return;
                foreach (JsonProperty property in input.UniqueProperties(e, ep))
                {
                    if (own.Count >= SavedWorldBossOccurrence.MaxContributors) { input.Report.Add(ep, ValidationCode.LimitExceeded, "trop de joueurs."); return; }
                    if (input.Int64(property.Value, ep + "." + property.Name) is long amount) own.Add(new KeyValuePair<string, long>(property.Name, amount));
                }
            };
            fields["streams"] = (e, ep) =>
            {
                seen.Add("streams");
                input.ReadLimitedList(e, ep, 3, c => $"{c} flux, trois attendus.", (q, qp) =>
                {
                    string? text = input.Text(q, qp);
                    string[] parts = text?.Split(':') ?? Array.Empty<string>();
                    if (text != null && (parts.Length != 2 || !ulong.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out ulong state)
                        || !ulong.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out ulong increment) || (increment & 1UL) == 0))
                        input.Report.Add(qp, ValidationCode.InvalidValue, "flux « état:incrément » attendu (entiers décimaux, incrément impair).");
                    else if (text != null) streams.Add(new KeyValuePair<ulong, ulong>(ulong.Parse(parts[0], CultureInfo.InvariantCulture), ulong.Parse(parts[1], CultureInfo.InvariantCulture)));
                    return text;
                });
            };
            if (!input.ReadFields(o, op, fields)) return null;
            foreach (string required in OccurrenceFields)
                if (!seen.Contains(required)) input.Report.Add(op + "." + required, ValidationCode.MissingField, $"champ « {required} » manquant.");
            if (input.Report.Errors.Count != errors) return null;
            // Revue Codex de la PR #370 : chaque nombre dans ses bornes, au chemin précis, avant toute arithmétique (temps serveur au plus 2⁵⁰ ms :
            // les échéances calculées restent représentables), puis l'ordre des temps.
            bool Bound(string path, long value, long min, long max)
            {
                if (value >= min && value <= max) return true;
                input.Report.Add(path, ValidationCode.OutOfRange, $"{value} hors de [{min}, {max}].");
                return false;
            }
            const long T = SavedWorldBossOccurrence.MaxTimeMs;
            foreach ((string f, long min, long max) in new[]
            {
                ("window", 0L, SavedWorldBossOccurrence.MaxWindow), ("signsStartMs", 0L, T), ("nowMs", 0L, T), ("gridMs", 0L, T), ("stage", 0L, 6L),
                ("outcome", 0L, 2L), ("destroyed", 0L, 64L), ("objectiveSince", -1L, T), ("health", 0L, SavedWorldBossOccurrence.MaxBossHealth),
                ("maxHealth", 0L, SavedWorldBossOccurrence.MaxBossHealth), ("plate", 0L, 16L), ("players", 0L, SavedWorldBossOccurrence.MaxPlayers),
            })
                Bound($"{op}.{f}", n[f]!.Value, min, max);
            Bound($"{op}.memory[0]", memory![0], 0, SavedWorldBossOccurrence.MaxCount);
            Bound($"{op}.memory[1]", memory[1], 0, SavedWorldBossOccurrence.MaxCount);
            Bound($"{op}.memory[2]", memory[2], -1, SavedWorldBossOccurrence.MaxWindow);
            Bound($"{op}.memory[3]", memory[3], 0, 2);
            foreach (KeyValuePair<string, long> c in contributions) Bound($"{op}.contributions.{c.Key}", c.Value, 0, SavedWorldBossOccurrence.MaxContribution);
            foreach (KeyValuePair<string, long> c in own) Bound($"{op}.own.{c.Key}", c.Value, 0, SavedWorldBossOccurrence.MaxContribution);
            if (input.Report.Errors.Count != errors) return null;
            long now = n["nowMs"]!.Value;
            if (n["signsStartMs"]!.Value > now) input.Report.Add(op + ".signsStartMs", ValidationCode.InvalidValue, "début des signes après « nowMs ».");
            if (n["gridMs"]!.Value > now) input.Report.Add(op + ".gridMs", ValidationCode.InvalidValue, "grille après « nowMs ».");
            if (n["objectiveSince"]!.Value > now) input.Report.Add(op + ".objectiveSince", ValidationCode.InvalidValue, "charge commencée après « nowMs ».");
            if (n["health"]!.Value > n["maxHealth"]!.Value) input.Report.Add(op + ".health", ValidationCode.InvalidValue, "vie au-delà de « maxHealth ».");
            if (input.Report.Errors.Count != errors) return null;
            try
            {
                var occurrence = new SavedWorldBossOccurrence(boss!, n["window"]!.Value, n["signsStartMs"]!.Value, memory![0], memory[1], memory[2], checked((int)memory[3]),
                    n["nowMs"]!.Value, n["gridMs"]!.Value, checked((int)n["stage"]!.Value), checked((int)n["outcome"]!.Value), site!, at![0], at[1], target, path,
                    checked((int)n["destroyed"]!.Value), n["objectiveSince"]!.Value, n["health"]!.Value, n["maxHealth"]!.Value, checked((int)n["plate"]!.Value),
                    checked((int)n["players"]!.Value), shared!.Value, contributions, streams, own);
                // Revue Codex de la PR #370 : un état que l'événement ne peut pas atteindre est refusé au champ fautif.
                if (occurrence.Inconsistency() is { } bad)
                {
                    input.Report.Add(op + "." + bad.Field, ValidationCode.InvalidValue, bad.Message);
                    return null;
                }
                return occurrence;
            }
            catch (Exception x) when (x is ArgumentException || x is OverflowException || x is InvalidOperationException)
            {
                input.Report.Add(op, ValidationCode.InvalidValue, x.Message);
                return null;
            }
        }

        /// <summary>
        /// V3.24.6 (version 46) : <c>stalls</c> sur une ligne : pièces de ta main (ordre ordinal), puis échoppes louées (ordre ordinal), chacune
        /// avec sa réputation, sa journée en cours, ses cases, sa commande acceptée et ses fêtes ; les champs par défaut ne s'écrivent pas.
        /// </summary>
        private static void WriteStalls(StringBuilder b, SavedStalls stalls)
        {
            var parts = new List<string>();
            if (stalls.Made.Count > 0)
                parts.Add("\"made\": [" + string.Join(", ", stalls.Made.Select(m => "{\"item\": \"" + m.Item + "\""
                    + (m.Quality == ItemQuality.Normal ? "" : ", \"quality\": \"" + SaveValidator.QualityId(m.Quality) + "\"")
                    + ", \"count\": " + m.Count.ToString(CultureInfo.InvariantCulture)
                    + (m.Fresh > 0 ? ", \"fresh\": " + m.Fresh.ToString(CultureInfo.InvariantCulture) + ", \"day\": " + m.FreshDay.ToString(CultureInfo.InvariantCulture) : "")
                    + "}")) + "]");
            if (stalls.Rented.Count > 0)
                parts.Add("\"rented\": {" + string.Join(", ", stalls.Rented.Select(s =>
                {
                    var f = new List<string>
                    {
                        "\"reputation\": " + s.Reputation.ToString(CultureInfo.InvariantCulture),
                        "\"day\": " + s.Day.ToString(CultureInfo.InvariantCulture),
                        "\"served\": " + s.Served.ToString(CultureInfo.InvariantCulture),
                        "\"sold\": " + s.Sold.ToString(CultureInfo.InvariantCulture),
                        "\"clerk\": " + s.Clerk.ToString(CultureInfo.InvariantCulture),
                        "\"earned\": " + s.Earned.ToString(CultureInfo.InvariantCulture),
                    };
                    if (s.Held) f.Add("\"held\": true");
                    f.Add("\"slots\": [" + string.Join(", ", s.Slots.Select(x => "{\"item\": \"" + x.Item + "\""
                        + (x.Quality == ItemQuality.Normal ? "" : ", \"quality\": \"" + SaveValidator.QualityId(x.Quality) + "\"")
                        + (x.Signed ? ", \"signed\": true" : "") + ", \"count\": " + x.Count.ToString(CultureInfo.InvariantCulture)
                        + (x.FreshDay >= 0 ? ", \"day\": " + x.FreshDay.ToString(CultureInfo.InvariantCulture) : "") + "}")) + "]");
                    if (s.Order is SavedStallOrder o)
                        f.Add("\"order\": {\"id\": \"" + o.Id + "\", \"due\": " + o.Due.ToString(CultureInfo.InvariantCulture) + "}");
                    if (s.Taken >= 0) f.Add("\"taken\": " + s.Taken.ToString(CultureInfo.InvariantCulture));
                    if (s.Orders > 0) f.Add("\"orders\": " + s.Orders.ToString(CultureInfo.InvariantCulture));
                    if (s.Feasts.Count > 0)
                        f.Add("\"feasts\": {" + string.Join(", ", s.Feasts.OrderBy(e => e.Key, StringComparer.Ordinal)
                            .Select(e => "\"" + e.Key + "\": " + e.Value.ToString(CultureInfo.InvariantCulture))) + "}");
                    if (s.Regulars.Count > 0)   // V3.30.0 (version 49)
                        f.Add("\"regulars\": {" + string.Join(", ", s.Regulars.Select(r => "\"" + r.Id + "\": {\"day\": " + r.Day.ToString(CultureInfo.InvariantCulture)
                            + ", \"item\": \"" + r.Item + "\"" + (r.Deal == StallDeal.Posted ? "" : ", \"deal\": \"" + SavedRegular.DealNames[(int)r.Deal] + "\"") + "}")) + "}");
                    return "\"" + s.Id + "\": {" + string.Join(", ", f) + "}";
                })) + "}");
            if (!stalls.Cross.IsEmpty)   // V3.24.6d (version 48)
            {
                var x = new List<string>();
                if (stalls.Cross.Order is SavedStallOrder c)
                    x.Add("\"order\": {\"id\": \"" + c.Id + "\", \"due\": " + c.Due.ToString(CultureInfo.InvariantCulture) + "}");
                x.Add("\"taken\": " + stalls.Cross.Taken.ToString(CultureInfo.InvariantCulture));
                if (stalls.Cross.Done > 0) x.Add("\"done\": " + stalls.Cross.Done.ToString(CultureInfo.InvariantCulture));
                parts.Add("\"cross\": {" + string.Join(", ", x) + "}");
            }
            b.Append("      \"stalls\": {").Append(string.Join(", ", parts)).Append("},\n");
        }

        private static void WriteWorldBosses(StringBuilder b, SavedWorldBosses w)
        {
            string N(long x) => x.ToString(CultureInfo.InvariantCulture);
            var parts = new List<string>();
            if (w.Occurrences.Count > 0)
            {
                var items = w.Occurrences.Select(o =>
                {
                    var f = new List<string>
                    {
                        "\"boss\": " + Quoted(o.Boss), "\"window\": " + N(o.Window), "\"signsStartMs\": " + N(o.SignsStartMs),
                        "\"memory\": [" + N(o.MemoryWins) + ", " + N(o.MemoryLosses) + ", " + N(o.MemoryLastWindow) + ", " + N(o.MemoryOutcome) + "]",
                        "\"nowMs\": " + N(o.NowMs), "\"gridMs\": " + N(o.GridMs), "\"stage\": " + N(o.Stage), "\"outcome\": " + N(o.Outcome),
                        "\"site\": " + Quoted(o.Site), "\"at\": [" + N(o.X) + ", " + N(o.Z) + "]",
                    };
                    if (o.Target != null) f.Add("\"target\": " + Quoted(o.Target));
                    f.Add("\"path\": [" + string.Join(", ", o.Path.Select(q => "[" + N(q.Key) + ", " + N(q.Value) + "]")) + "]");
                    f.Add("\"destroyed\": " + N(o.Destroyed));
                    f.Add("\"objectiveSince\": " + N(o.ObjectiveSince));
                    f.Add("\"health\": " + N(o.Health));
                    f.Add("\"maxHealth\": " + N(o.MaxHealth));
                    f.Add("\"plate\": " + N(o.Plate));
                    f.Add("\"players\": " + N(o.Players));
                    f.Add("\"shared\": " + (o.Shared ? "true" : "false"));
                    f.Add("\"contributions\": {" + string.Join(", ", o.Contributions.Select(c => Quoted(c.Key) + ": " + N(c.Value))) + "}");
                    // V3.23.12 (version 41) : écrit seulement s'il y en a (une sauvegarde sans coup du héros reste celle d'avant).
                    if (o.Own.Count > 0) f.Add("\"own\": {" + string.Join(", ", o.Own.Select(c => Quoted(c.Key) + ": " + N(c.Value))) + "}");
                    f.Add("\"streams\": [" + string.Join(", ", o.Streams.Select(s => "\"" + s.Key.ToString(CultureInfo.InvariantCulture) + ":"
                        + s.Value.ToString(CultureInfo.InvariantCulture) + "\"")) + "]");
                    return "{" + string.Join(", ", f) + "}";
                });
                parts.Add("\"occurrences\": [" + string.Join(", ", items) + "]");
            }
            if (w.Damages.Count > 0) parts.Add("\"damages\": [" + string.Join(", ", w.Damages.Select(d => Quoted(d.Key))) + "]");
            b.Append("      \"worldBosses\": {").Append(string.Join(", ", parts)).Append("},\n");
        }

        private static string Quoted(string id) =>
            SaveValidator.IsDataId(id) ? "\"" + id + "\"" : throw new ArgumentException($"Identifiant « {id} » hors du format des sauvegardes.", nameof(id));

        /// <summary>Texte canonique d'une sauvegarde (UTF-8, fins de ligne « \n », dernière ligne terminée).</summary>
        public static string Write(WorldSave save)
        {
            if (save is null) throw new ArgumentNullException(nameof(save));
            // Les identifiants et les clés sont déjà validés (ASCII sans guillemet ni barre oblique inverse) : aucun échappement nécessaire.
            if (!SaveValidator.IsZoneId(save.Zone) || save.Consumed.Any(k => !SaveValidator.IsEventKey(k)))
                throw new ArgumentException("Sauvegarde invalide : identifiant de zone ou clé d'événement hors du format.", nameof(save));
            // Revue Codex de la PR #42 : mêmes bornes qu'à la lecture, pour ne jamais écrire une sauvegarde qui ne se relirait pas.
            if (save.WorldTick < 0 || save.WorldTick > SaveValidator.MaxWorldTick || save.Sessions < 0 || save.Sessions > SaveValidator.MaxWorldTick
                || save.Consumed.Count > SaveValidator.MaxConsumed)
                throw new ArgumentException($"Sauvegarde invalide : temps du monde ou sessions hors de [0, {SaveValidator.MaxWorldTick}], ou plus de {SaveValidator.MaxConsumed} événements.", nameof(save));
            var b = new StringBuilder();
            b.Append("{\n");
            b.Append("  \"schemaVersion\": ").Append(SaveValidator.CurrentSchemaVersion.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            b.Append("  \"kind\": \"").Append(SaveValidator.Kind).Append("\",\n");
            b.Append("  \"contentVersion\": \"").Append(ContentVersion).Append("\",\n");
            b.Append("  \"data\": {\n");
            b.Append("    \"zone\": \"").Append(save.Zone).Append("\",\n");
            b.Append("    \"worldTick\": ").Append(save.WorldTick.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            b.Append("    \"sessions\": ").Append(save.Sessions.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            WriteCharacter(b, save.Character);
            if (save.Sectors.Count > 0)   // sous-lot V2.26 (version 18) : seulement s'il y en a
            {
                b.Append("    \"sectors\": {\n");
                int k = 0;
                foreach (KeyValuePair<string, long> s in save.Sectors)
                    b.Append("      \"").Append(s.Key).Append("\": ").Append(s.Value.ToString(CultureInfo.InvariantCulture)).Append(++k < save.Sectors.Count ? ",\n" : "\n");
                b.Append("    },\n");
            }
            if (save.Resume is SavedResume resume)   // sous-lot V2.28 (version 19) : identifiants déjà validés (aucun échappement nécessaire)
            {
                b.Append("    \"resume\": {\n      \"safePoint\": \"").Append(resume.SafePoint).Append('"');
                if (resume.Sector != null) b.Append(",\n      \"sector\": \"").Append(resume.Sector).Append('"');
                if (resume.Position is SavedResumePosition at)   // V3.23.11 (version 40) : place exacte et regard (virgule fixe, forme canonique)
                    b.Append(",\n      \"position\": { \"at\": [").Append(at.At.X.ToString()).Append(", ").Append(at.At.Z.ToString())
                        .Append("], \"facing\": [").Append(at.Facing.X.ToString()).Append(", ").Append(at.Facing.Z.ToString()).Append("] }");
                b.Append("\n    },\n");
            }
            if (save.Consumed.Count == 0) b.Append("    \"consumed\": []\n");
            else
            {
                b.Append("    \"consumed\": [\n");
                for (int i = 0; i < save.Consumed.Count; i++)
                    b.Append("      \"").Append(save.Consumed[i]).Append(i + 1 < save.Consumed.Count ? "\",\n" : "\"\n");
                b.Append("    ]\n");
            }
            b.Append("  }\n}\n");
            string text = b.ToString();
            // Revue Codex de la PR #43 : ce qui est écrit doit se relire (bornes du personnage comprises : expérience, rangs, identifiants),
            // sinon une sauvegarde valide serait remplacée par un fichier illisible.
            SaveLoadResult check = Read(text);
            if (!check.IsValid)
                throw new ArgumentException($"Sauvegarde invalide : {check.Report.Errors[0].Path} : {check.Report.Errors[0].Message}", nameof(save));
            return text;
        }

        private static void WriteCharacter(StringBuilder b, SavedCharacter? c)
        {
            if (c is null)
            {
                b.Append("    \"character\": null,\n");
                return;
            }
            string List(IEnumerable<string> ids) => "[" + string.Join(", ", ids.Select(Quoted)) + "]";
            b.Append("    \"character\": {\n");
            b.Append("      \"id\": ").Append(Quoted(c.Id)).Append(",\n");
            b.Append("      \"class\": ").Append(Quoted(c.ClassId)).Append(",\n");
            b.Append("      \"xp\": ").Append(c.Xp.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            b.Append("      \"talents\": {").Append(string.Join(", ", c.Talents.OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => Quoted(t.Key) + ": " + t.Value.ToString(CultureInfo.InvariantCulture)))).Append("},\n");
            b.Append("      \"activeSkills\": ").Append(List(c.ActiveSkills)).Append(",\n");
            b.Append("      \"ultimate\": ").Append(c.Ultimate is null ? "null" : Quoted(c.Ultimate)).Append(",\n");
            b.Append("      \"passiveSkills\": ").Append(List(c.PassiveSkills)).Append(",\n");
            // Sous-lot 12.3 (version 3) : une place occupée par ligne, dans l'ordre ; équipement dans l'ordre ordinal des emplacements.
            if (c.Inventory.Count == 0) b.Append("      \"inventory\": [],\n");
            else
            {
                b.Append("      \"inventory\": [\n");
                for (int i = 0; i < c.Inventory.Count; i++)
                {
                    ItemStack stack = c.Inventory[i];
                    if (!SaveValidator.IsItemId(stack.Item)) throw new ArgumentException($"Objet « {stack.Item} » hors du format des sauvegardes.", nameof(c));
                    b.Append("        {\"item\": ").Append(Quoted(stack.Item)).Append(", \"count\": ").Append(stack.Count.ToString(CultureInfo.InvariantCulture));
                    b.Append(InstanceFields(stack));   // sous-lot V1.3 (version 9) : propriétés ; V1.4 (version 11) : qualité, usure
                    b.Append(i + 1 < c.Inventory.Count ? "},\n" : "}\n");
                }
                b.Append("      ],\n");
            }
            if (c.Equipment.Any(e => !SaveValidator.IsItemId(e.Value) || !SaveValidator.IsDataId(e.Key)))
                throw new ArgumentException("Équipement hors du format des sauvegardes.", nameof(c));
            // Sous-lot V1.3 (version 9) : un objet porté aux propriétés tirées s'écrit sous sa forme d'instance ; sous-lot V1.4 (version 11) :
            // de même pour une qualité de fabrication ou une usure entamée.
            b.Append("      \"equipment\": {").Append(string.Join(", ", c.Equipment.Select(e => Quoted(e.Key) + ": "
                + (c.EquipmentInstances.TryGetValue(e.Key, out ItemStack? worn)
                    ? "{\"item\": " + Quoted(e.Value) + InstanceFields(worn) + "}"
                    : Quoted(e.Value))))).Append("},\n");
            // Sous-lot 12.5 (version 4) : état narratif, sur une ligne par rubrique, dans l'ordre ordinal.
            SavedStory st = c.Story;
            if (st.Facts.Concat(st.Discoveries).Concat(st.Quests.Keys).Concat(st.Trust.Keys).Any(id => !SaveValidator.IsStoryId(id))
                || (st.Tracked != null && !SaveValidator.IsStoryId(st.Tracked))
                || st.Quests.Values.Any(q => !SaveValidator.IsDataId(q.Step) || q.Progress < 0 || q.Progress > SaveValidator.MaxProgress)
                || st.Trust.Values.Any(t => t < -SaveValidator.MaxTrust || t > SaveValidator.MaxTrust)
                || st.Reputation.Any(r => !EdS.Data.Story.Reputations.IsFaction(r.Key) || r.Value < EdS.Data.Story.Reputations.Min || r.Value > EdS.Data.Story.Reputations.Max)
                || st.Festivals.Count > SavedStory.MaxFestivals)
                throw new ArgumentException("Histoire hors du format des sauvegardes.", nameof(c));
            b.Append("      \"story\": {\n");
            b.Append("        \"facts\": ").Append(List(st.Facts)).Append(",\n");
            b.Append("        \"quests\": {").Append(string.Join(", ", st.Quests.Select(q => Quoted(q.Key) + ": {\"step\": " + Quoted(q.Value.Step)
                + ", \"progress\": " + q.Value.Progress.ToString(CultureInfo.InvariantCulture) + "}"))).Append("},\n");
            b.Append("        \"trust\": {").Append(string.Join(", ", st.Trust.Select(t => Quoted(t.Key) + ": " + t.Value.ToString(CultureInfo.InvariantCulture)))).Append("},\n");
            // Sous-lot V2.7 (version 15) : réputation auprès des factions, sur une ligne, dans l'ordre ordinal.
            b.Append("        \"reputation\": {").Append(string.Join(", ", st.Reputation.Select(t => Quoted(t.Key) + ": " + t.Value.ToString(CultureInfo.InvariantCulture)))).Append("},\n");
            // Sous-lot V2.10 (version 16) : concours des fêtes, sur une ligne, absent s'il n'y en a aucun.
            if (st.Festivals.Count > 0)
                b.Append("        \"festivals\": {").Append(string.Join(", ", st.Festivals.Select(t => Quoted(t.Key) + ": " + t.Value.ToString(CultureInfo.InvariantCulture)))).Append("},\n");
            b.Append("        \"discoveries\": ").Append(List(st.Discoveries)).Append(",\n");
            // Sous-lot V1.6 (version 8) : quête suivie, ou null.
            b.Append("        \"tracked\": ").Append(st.Tracked is null ? "null" : Quoted(st.Tracked)).Append(st.Guild is null && st.Hunted.Count == 0 ? "\n" : ",\n");
            // Sous-lot V1.7 (version 10) : créatures rares déjà vaincues (absent s'il n'y en a aucune), puis la carte d'aventurier, sur une ligne
            // chacune ; la carte est absente tant que le personnage n'est pas inscrit.
            if (st.Hunted.Count > 0)
            {
                if (st.Hunted.Count > SavedStory.MaxHunted || st.Hunted.Any(h => h.Length > 64 || !SaveValidator.IsDataId(h)))
                    throw new ArgumentException("Créatures rares hors du format des sauvegardes.", nameof(c));
                b.Append("        \"hunted\": ").Append(List(st.Hunted)).Append(st.Guild is null ? "\n" : ",\n");
            }
            if (st.Guild is SavedGuildCard g) b.Append("        \"guild\": ").Append(Guild(g)).Append("\n");
            b.Append("      },\n");
            // Sous-lot 12.6 (version 5) : expérience des métiers, sur une ligne.
            if (c.Professions.Any(p => !SaveValidator.IsDataId(p.Key) || p.Value < 1 || p.Value > SaveValidator.MaxXp))
                throw new ArgumentException("Métiers hors du format des sauvegardes.", nameof(c));
            b.Append("      \"professions\": {").Append(string.Join(", ", c.Professions.Select(p => Quoted(p.Key) + ": " + p.Value.ToString(CultureInfo.InvariantCulture)))).Append("},\n");
            // Sous-lot V1.1 (version 6) : bourse en pièces de cuivre, un seul nombre.
            if (!Coins.IsValid(c.Money)) throw new ArgumentException($"Bourse hors de [0, {Coins.Max}] cuivre.", nameof(c));
            b.Append("      \"money\": ").Append(c.Money.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            if (c.Mount != null) b.Append("      \"mount\": \"").Append(c.Mount).Append("\",\n");   // sous-lot V2.28d (2b) (version 22) : identifiant déjà validé
            if (c.Explored.Count > 0)   // sous-lot V2.29 (2) (version 23) : zones et chaînes déjà validées (aucun échappement nécessaire)
                b.Append("      \"explored\": {").Append(string.Join(", ", c.Explored.Select(e => "\"" + e.Key + "\": \"" + e.Value + "\""))).Append("},\n");
            if (c.Cards is SavedCards cards)   // cartes à la taverne (version 25) : état déjà validé à la construction (PNJ au format, aucun échappement)
            {
                string Num(long n) => n.ToString(CultureInfo.InvariantCulture);
                b.Append("      \"cards\": {\"secret\": \"").Append(SavedCards.SecretText(cards.Secret)).Append("\", \"seats\": ").Append(Num(cards.Seats)).Append(", \"wins\": ").Append(Num(cards.Wins))
                    .Append(", \"deck\": ").Append(cards.DeckGiven ? "true" : "false").Append(", \"day\": ").Append(Num(cards.Day))
                    .Append(", \"played\": {").Append(string.Join(", ", cards.Played.Select(e => "\"" + e.Key + "\": " + Num(e.Value)))).Append('}')
                    .Append(", \"gained\": ").Append(Num(cards.Gained));
                if (cards.Shown) b.Append(", \"shown\": true");   // titre actif (version 26) : écrit seulement quand il est affiché
                if (cards.Game is SavedCardGame cg)
                    b.Append(", \"game\": {\"npc\": \"").Append(cg.Npc).Append("\", \"style\": ").Append(Num(cg.Style)).Append(", \"day\": ").Append(Num(cg.Day))
                        .Append(", \"game\": ").Append(Num(cg.Game)).Append(", \"stake\": ").Append(Num(cg.Stake))
                        .Append(", \"moves\": [").Append(string.Join(", ", cg.Moves.Select(m => Num(m)))).Append("]}");
                b.Append("},\n");
            }
            if (!c.Feasts.IsEmpty)   // les 12 fêtes d'Orsédia (version 27) : état déjà validé à la construction (identifiants au format, aucun échappement)
            {
                string N(long n) => n.ToString(CultureInfo.InvariantCulture);
                b.Append("      \"feasts\": {");
                if (c.Feasts.Shown != null) b.Append("\"shown\": \"").Append(c.Feasts.Shown).Append("\", ");
                b.Append("\"wallets\": {").Append(string.Join(", ", c.Feasts.Entries.Values.Select(f =>
                {
                    var w = new StringBuilder();
                    w.Append('"').Append(f.Festival).Append("\": {\"coins\": ").Append(N(f.Coins));
                    if (f.Edition is long ed)
                        w.Append(", \"edition\": ").Append(N(ed)).Append(", \"done\": {").Append(string.Join(", ", f.Done.Select(d => "\"" + d.Key + "\": " + N(d.Value)))).Append('}');
                    w.Append(", \"wins\": ").Append(N(f.Wins)).Append(", \"bought\": ").Append(N(f.Bought))
                        .Append(", \"editions\": [").Append(string.Join(", ", f.Editions.Select(N))).Append(']')
                        .Append(", \"owned\": [").Append(string.Join(", ", f.Owned.Select(o => "\"" + o + "\""))).Append(']')
                        .Append(", \"dishes\": ").Append(N(f.Dishes)).Append('}');
                    return w.ToString();
                }))).Append("}},\n");
            }
            if (!c.Rebuilds.IsEmpty)   // lieux reconstruits (version 28) : état déjà validé à la construction (identifiants au format, aucun échappement)
            {
                b.Append("      \"rebuilds\": {").Append(string.Join(", ", c.Rebuilds.Entries.Select(r => "\"" + r.Site + "\": {\"stage\": "
                    + r.Stage.ToString(CultureInfo.InvariantCulture) + ", \"given\": {"
                    + string.Join(", ", r.Given.Select(g => "\"" + g.Key + "\": " + g.Value.ToString(CultureInfo.InvariantCulture))) + "}"
                    + (r.Done ? ", \"done\": true" : "")
                    + (r.Since is long since ? ", \"since\": " + since.ToString(CultureInfo.InvariantCulture) : "") + "}"))).Append("},\n");
            }
            if (c.Home is SavedHome home)   // maison du joueur (version 29) : état déjà validé à la construction (identifiants au format)
            {
                string N(long n) => n.ToString(CultureInfo.InvariantCulture);
                b.Append("      \"home\": {\"stage\": ").Append(N(home.Stage))
                    .Append(", \"given\": {").Append(string.Join(", ", home.Given.Select(g => "\"" + g.Key + "\": " + N(g.Value)))).Append('}')
                    .Append(", \"placed\": [").Append(string.Join(", ", home.Placed.Select(x => "{\"piece\": \"" + x.Piece + "\", \"x\": " + N(x.X)
                        + ", \"z\": " + N(x.Z) + ", \"turn\": " + N(x.Turn) + "}"))).Append(']')
                    .Append(", \"chest\": [").Append(string.Join(", ", home.Chest.Select(st => "{\"item\": " + Quoted(st.Item) + ", \"count\": " + N(st.Count)
                        + InstanceFields(st) + "}"))).Append("]},\n");
            }
            if (!c.Corruption.IsEmpty)   // sous-lot V2.42.1 (version 32) : état déjà validé à la construction (terres au format)
                b.Append("      \"corruption\": {").Append(string.Join(", ", c.Corruption.Purified.Select(e => "\"" + e.Key + "\": "
                    + e.Value.ToString(CultureInfo.InvariantCulture)))).Append("},\n");
            if (!c.Collections.IsEmpty)   // V3.17 (version 34) : état déjà validé à la construction (identifiants au format, aucun échappement)
            {
                SavedCollections k = c.Collections;
                var parts = new List<string>();
                if (k.Bestiary.Count > 0)
                    parts.Add("\"bestiary\": {" + string.Join(", ", k.Bestiary.Select(e => "\"" + e.Key + "\": " + e.Value.ToString(CultureInfo.InvariantCulture))) + "}");
                if (k.Exploits.Count > 0) parts.Add("\"exploits\": [" + string.Join(", ", k.Exploits.Select(x => "\"" + x + "\"")) + "]");
                if (k.Books.Count > 0) parts.Add("\"books\": [" + string.Join(", ", k.Books.Select(x => "\"" + x + "\"")) + "]");
                if (k.Trophies.Count > 0) parts.Add("\"trophies\": [" + string.Join(", ", k.Trophies.Select(x => "\"" + x + "\"")) + "]");
                if (k.Shown != null) parts.Add("\"shown\": \"" + k.Shown + "\"");
                b.Append("      \"collections\": {").Append(string.Join(", ", parts)).Append("},\n");
            }
            if (c.Bags.Count > 0)   // V3.17 (version 34) : sacs portés, dans l'ordre de leurs places
                b.Append("      \"bags\": [").Append(string.Join(", ", c.Bags.Select(Quoted))).Append("],\n");
            if (!c.Exploration.IsEmpty)   // V3.19 (version 35) : état déjà validé à la construction (clés au format)
            {
                var parts = new List<string>();
                if (c.Exploration.Done.Count > 0) parts.Add("\"done\": [" + string.Join(", ", c.Exploration.Done.Select(k => "\"" + k + "\"")) + "]");
                if (c.Exploration.Hunts.Count > 0)
                    parts.Add("\"hunts\": {" + string.Join(", ", c.Exploration.Hunts.Select(h => "\"" + h.Key + "\": " + h.Value.ToString(CultureInfo.InvariantCulture))) + "}");
                if (c.Exploration.Postcards.Count > 0)   // V3.24.3 (version 44) : cartes postales de l'album
                    parts.Add("\"postcards\": [" + string.Join(", ", c.Exploration.Postcards.Select(k => "\"" + k + "\"")) + "]");
                b.Append("      \"exploration\": {").Append(string.Join(", ", parts)).Append("},\n");
            }
            if (!c.Erance.IsEmpty)   // V3.21 (version 37) : état déjà validé à la construction
            {
                b.Append("      \"erance\": {").Append(string.Join(", ", c.Erance.Entries.Select(e =>
                {
                    var parts = new List<string>();
                    if (e.Wins > 0) parts.Add("\"wins\": " + e.Wins.ToString(CultureInfo.InvariantCulture));
                    if (e.Day is long day) parts.Add("\"day\": " + day.ToString(CultureInfo.InvariantCulture));
                    if (e.Active is int rank) parts.Add("\"active\": " + rank.ToString(CultureInfo.InvariantCulture));
                    return "\"" + e.Dungeon + "\": {" + string.Join(", ", parts) + "}";
                }))).Append("},\n");
            }
            if (!c.Arena.IsEmpty)   // V3.22 (version 38) : état déjà validé à la construction
            {
                string Pairs(IReadOnlyList<KeyValuePair<string, long>> list) =>
                    "{" + string.Join(", ", list.Select(e => "\"" + e.Key + "\": " + e.Value.ToString(CultureInfo.InvariantCulture))) + "}";
                var parts = new List<string> { "\"cleared\": [" + string.Join(", ", c.Arena.Cleared.Select(k => "\"" + k + "\"")) + "]" };
                if (c.Arena.Best.Count > 0) parts.Add("\"best\": " + Pairs(c.Arena.Best));
                if (c.Arena.Wins.Count > 0) parts.Add("\"wins\": " + Pairs(c.Arena.Wins));
                if (c.Arena.Paid.Count > 0) parts.Add("\"paid\": " + Pairs(c.Arena.Paid));
                if (c.Arena.Owed.Count > 0) parts.Add("\"owed\": [" + string.Join(", ", c.Arena.Owed.Select(k => "\"" + k + "\"")) + "]");
                b.Append("      \"arena\": {").Append(string.Join(", ", parts)).Append("},\n");
            }
            if (!c.WorldBosses.IsEmpty) WriteWorldBosses(b, c.WorldBosses);   // V3.23 (version 39)
            // V3.24.2 (version 43) : écrite dès sa première entrée, déjà validée à la construction. Écart voulu avec SavedChronicle.IsEmpty
            // (relecture indépendante de la PR #403) : une chronique commencée mais encore sans entrée (seulement « since ») n'est pas écrite :
            // rien à garder, elle recommence au premier tick de la reprise, et les sauvegardes d'une partie sans exploit restent celles d'avant.
            if (c.Chronicle.Entries.Count > 0)
            {
                var parts = new List<string>();
                if (c.Chronicle.Since is long since) parts.Add("\"since\": " + since.ToString(CultureInfo.InvariantCulture));
                parts.Add("\"entries\": [" + string.Join(", ", c.Chronicle.Entries.Select(e => "{\"id\": \"" + e.Id + "\""
                    + (e.Day is long d ? ", \"day\": " + d.ToString(CultureInfo.InvariantCulture) : "") + "}")) + "]");
                b.Append("      \"chronicle\": {").Append(string.Join(", ", parts)).Append("},\n");
            }
            if (!c.Heroic.IsEmpty)   // V3.24.4 (version 45) : déjà validé à la construction
            {
                var parts = new List<string>();
                if (c.Heroic.Records.Count > 0)
                    parts.Add("\"records\": {" + string.Join(", ", c.Heroic.Records.Select(r => "\"" + r.Dungeon + "\": {\"best\": "
                        + r.Best.ToString(CultureInfo.InvariantCulture) + ", \"wins\": " + r.Wins.ToString(CultureInfo.InvariantCulture) + "}")) + "}");
                if (c.Heroic.Run is SavedHeroicRun run)
                    parts.Add("\"run\": {\"dungeon\": \"" + run.Dungeon + "\", \"rule\": \"" + run.Rule + "\", \"ticks\": " + run.Ticks.ToString(CultureInfo.InvariantCulture) + "}");
                if (c.Heroic.Worn.Count > 0) parts.Add("\"worn\": [" + string.Join(", ", c.Heroic.Worn.Select(Quoted)) + "]");
                b.Append("      \"heroic\": {").Append(string.Join(", ", parts)).Append("},\n");
            }
            if (!c.Stalls.IsEmpty) WriteStalls(b, c.Stalls);   // V3.24.6 (version 46) : déjà validées à la construction
            if (!c.Rumors.IsEmpty) WriteRumors(b, c.Rumors);   // V3.30.1 (version 50) : de même
            // Sous-lot V1.4 (version 11) : fabrications tentées, un seul nombre.
            if (c.Crafts < 0 || c.Crafts > SavedCharacter.MaxCrafts) throw new ArgumentException($"Fabrications hors de [0, {SavedCharacter.MaxCrafts}].", nameof(c));
            b.Append("      \"crafts\": ").Append(c.Crafts.ToString(CultureInfo.InvariantCulture)).Append(",\n");
            // Sous-lot V1.8c (version 12) : bonus actifs, sur une ligne, dans l'ordre des places.
            if (c.Boons.Any(x => !SaveValidator.IsItemId(x.Item) || x.Ticks < 1 || x.Ticks > BoonKinds.MaxTicks))
                throw new ArgumentException("Bonus actifs hors du format des sauvegardes.", nameof(c));
            b.Append("      \"boons\": [").Append(string.Join(", ", c.Boons.Select(x => "{\"kind\": \"" + BoonKinds.Id(x.Kind) + "\", \"item\": " + Quoted(x.Item)
                + ", \"ticks\": " + x.Ticks.ToString(CultureInfo.InvariantCulture) + "}"))).Append("],\n");
            // Sous-lot V2.5 (version 13) : registre des événements du monde, une ligne par événement, rangé par identifiant.
            if (c.Events.Count == 0) b.Append("      \"events\": [],\n");
            else
            {
                b.Append("      \"events\": [\n");
                for (int i = 0; i < c.Events.Count; i++)
                {
                    SavedEvent e = c.Events[i];
                    if (!SaveValidator.IsEventKey(e.Id) || e.Id.Length > SavedEvent.MaxKeyLength) throw new ArgumentException($"Événement « {e.Id} » hors du format des sauvegardes.", nameof(c));
                    b.Append("        {\"id\": \"").Append(e.Id).Append('"').Append(", \"won\": ").Append(e.Won.ToString(CultureInfo.InvariantCulture))
                        .Append(", \"lost\": ").Append(e.Lost.ToString(CultureInfo.InvariantCulture)).Append(", \"last\": ").Append(e.Last.ToString(CultureInfo.InvariantCulture))
                        .Append(", \"outcome\": \"").Append(SavedEvent.OutcomeNames[(int)e.Outcome]).Append('"').Append(e.Owed ? ", \"owed\": true" : "")
                        .Append(e.LostDay >= 0 ? ", \"lostDay\": " + e.LostDay.ToString(CultureInfo.InvariantCulture) : "")
                        .Append(e.Recovered > 0 ? ", \"recovered\": " + e.Recovered.ToString(CultureInfo.InvariantCulture) : "")
                        .Append(e.RecoveredOnce ? ", \"recoveredOnce\": true" : "")
                        .Append(i + 1 < c.Events.Count ? "},\n" : "}\n");
                }
                b.Append("      ],\n");
            }
            // Sous-lot V2.6 (version 14) : cicatrices des failles restées ouvertes, rangées par identifiant.
            bool companions = !c.Companions.IsEmpty;   // compagnons (version 20) : la troupe, absente quand vide
            bool fishing = c.Fishing.Casts > 0 || c.Fishing.Log.Count > 0;   // pêche et carnet (version 21) : absente tant que le personnage n'a pas pêché
            string afterScars = c.Stock.Count == 0 && c.Look == null && !companions && !fishing ? "\n" : ",\n";
            if (c.Scars.Count == 0) b.Append("      \"scars\": []").Append(afterScars);
            else
            {
                b.Append("      \"scars\": [\n");
                for (int i = 0; i < c.Scars.Count; i++)
                {
                    SavedScar x = c.Scars[i];
                    if (!SaveValidator.IsEventKey(x.Id) || x.Id.Length > SavedEvent.MaxKeyLength) throw new ArgumentException($"Cicatrice « {x.Id} » hors du format des sauvegardes.", nameof(c));
                    b.Append("        {\"id\": \"").Append(x.Id).Append("\", \"stage\": ").Append(x.Stage.ToString(CultureInfo.InvariantCulture))
                        .Append(", \"since\": ").Append(x.Since.ToString(CultureInfo.InvariantCulture)).Append(", \"born\": ").Append(x.Born.ToString(CultureInfo.InvariantCulture))
                        .Append(i + 1 < c.Scars.Count ? "},\n" : "}\n");
                }
                b.Append("      ]").Append(afterScars);
            }
            // Sous-lot V2.10 (version 16) : stock des marchands, une ligne par objet, rangé par identifiant ; absent quand tout est plein.
            if (c.Stock.Count > 0)
            {
                b.Append("      \"stock\": [\n");
                for (int i = 0; i < c.Stock.Count; i++)
                {
                    SavedStock x = c.Stock[i];
                    if (!SavedStock.IsKey(x.Id)) throw new ArgumentException($"Ligne de stock « {x.Id} » hors du format des sauvegardes.", nameof(c));
                    b.Append("        {\"id\": \"").Append(x.Id).Append("\", \"bought\": ").Append(x.Bought.ToString(CultureInfo.InvariantCulture))
                        .Append(", \"resold\": ").Append(x.Resold.ToString(CultureInfo.InvariantCulture)).Append(", \"day\": ").Append(x.Day.ToString(CultureInfo.InvariantCulture))
                        .Append(i + 1 < c.Stock.Count ? "},\n" : "}\n");
                }
                b.Append("      ]").Append(c.Look == null && !companions && !fishing ? "\n" : ",\n");
            }
            // Sous-lot V2.16 (version 17) : aspect du héros, absent tant que le joueur n'a rien choisi.
            if (c.Look != null)
            {
                SavedLook l = c.Look;
                b.Append("      \"look\": {\"body\": \"").Append(l.Body).Append("\", \"hair\": ").Append(l.Hair.ToString(CultureInfo.InvariantCulture))
                    .Append(", \"beard\": ").Append(l.Beard ? "true" : "false").Append(", \"dark\": ").Append(l.DarkSkin ? "true" : "false")
                    .Append(", \"hairTone\": ").Append(l.HairTone.ToString(CultureInfo.InvariantCulture)).Append(", \"palette\": ").Append(l.Palette.ToString(CultureInfo.InvariantCulture))
                    .Append(companions || fishing ? "},\n" : "}\n");
            }
            // Compagnons (version 20) : la troupe (places, recrutés rangés par identifiant, actifs dans l'ordre des places).
            if (companions)
            {
                SavedCompanions t = c.Companions;
                b.Append("      \"companions\": {\"slots\": ").Append(t.Slots.ToString(CultureInfo.InvariantCulture)).Append(", \"recruited\": [");
                for (int i = 0; i < t.Recruited.Count; i++)
                {
                    SavedCompanion r = t.Recruited[i];
                    b.Append(i == 0 ? "\n" : ",\n").Append("        {\"id\": \"").Append(r.Id).Append("\", \"bond\": ").Append(r.Bond.ToString(CultureInfo.InvariantCulture))
                        .Append(", \"approval\": ").Append(r.Approval.ToString(CultureInfo.InvariantCulture))
                        .Append(", \"trait\": ").Append(r.Trait is null ? "null" : "\"" + r.Trait + "\"").Append(", \"down\": ").Append(r.Down ? "true" : "false").Append('}');
                }
                b.Append(t.Recruited.Count == 0 ? "]" : "\n      ]").Append(", \"active\": [")
                    .Append(string.Join(", ", t.Active.Select(a => "\"" + a + "\""))).Append(']');
                // Anciens mercenaires (décision de Damien du 15 novembre 2026) : écrits seulement s'il y en a.
                if (t.Former.Count > 0)
                {
                    b.Append(", \"former\": [");
                    for (int i = 0; i < t.Former.Count; i++)
                    {
                        SavedCompanion f = t.Former[i];
                        b.Append(i == 0 ? "\n" : ",\n").Append("        {\"id\": \"").Append(f.Id).Append("\", \"approval\": ").Append(f.Approval.ToString(CultureInfo.InvariantCulture))
                            .Append(", \"trait\": ").Append(f.Trait is null ? "null" : "\"" + f.Trait + "\"").Append('}');
                    }
                    b.Append("\n      ]");
                }
                b.Append(fishing ? "},\n" : "}\n");
            }
            if (fishing)
            {
                b.Append("      \"fishing\": {\"casts\": ").Append(c.Fishing.Casts.ToString(CultureInfo.InvariantCulture)).Append(", \"log\": [");
                for (int i = 0; i < c.Fishing.Log.Count; i++)
                {
                    SavedCatch x = c.Fishing.Log[i];
                    if (!SavedFishing.IsFish(x.Fish)) throw new ArgumentException($"Poisson « {x.Fish} » hors du format des sauvegardes.", nameof(c));
                    b.Append(i == 0 ? "\n" : ",\n").Append("        {\"fish\": \"").Append(x.Fish).Append("\", \"count\": ").Append(x.Count.ToString(CultureInfo.InvariantCulture))
                        .Append(", \"best\": ").Append(x.BestCm.ToString(CultureInfo.InvariantCulture)).Append('}');
                }
                b.Append(c.Fishing.Log.Count == 0 ? "]}\n" : "\n      ]}\n");
            }
            b.Append("    },\n");
        }

        /// <summary>
        /// Champs d'une instance après son objet (et sa quantité) : <c>properties</c> (sous-lot V1.3), puis <c>quality</c>, <c>signedBy</c> et
        /// <c>wear</c> (sous-lot V1.4), seulement ceux qui diffèrent de l'objet de base ; vide pour un objet de base.
        /// </summary>
        private static string InstanceFields(ItemStack stack)
        {
            var b = new StringBuilder();
            if (stack.IsRolled) b.Append(", \"properties\": ").Append(Properties(stack.Properties));
            if (stack.Quality != ItemQuality.Normal) b.Append(", \"quality\": \"").Append(SaveValidator.QualityId(stack.Quality)).Append('"');
            // Concours de pâtisserie (version 24) : la signature s'écrit aussi hors chef-d'œuvre (marque du pâtissier).
            if (stack.SignedBy is string signer)
            {
                if (!SaveValidator.IsCharacterId(signer)) throw new ArgumentException($"Signature « {signer} » hors du format des sauvegardes.", nameof(stack));
                b.Append(", \"signedBy\": \"").Append(signer).Append('"');
            }
            if (stack.Wear is int wear)
            {
                if (wear < 0 || wear > SaveValidator.MaxWear) throw new ArgumentException($"Usure hors de [0, {SaveValidator.MaxWear}].", nameof(stack));
                b.Append(", \"wear\": ").Append(wear.ToString(CultureInfo.InvariantCulture));
            }
            // V3.20 (version 36, forge poussée) : seulement ce qui diffère de l'objet de base.
            if (stack.Upgrade > 0) b.Append(", \"upgrade\": ").Append(stack.Upgrade.ToString(CultureInfo.InvariantCulture));
            if (stack.Gems.Count > 0)
            {
                foreach (string gem in stack.Gems)
                    if (!SaveValidator.IsItemId(gem)) throw new ArgumentException($"Pierre « {gem} » hors du format des sauvegardes.", nameof(stack));
                b.Append(", \"gems\": [").Append(string.Join(", ", stack.Gems.Select(g => "\"" + g + "\""))).Append(']');
            }
            if (stack.Rune is string rune)
            {
                if (!SaveValidator.IsItemId(rune)) throw new ArgumentException($"Rune « {rune} » hors du format des sauvegardes.", nameof(stack));
                b.Append(", \"rune\": \"").Append(rune).Append('"');
            }
            return b.ToString();
        }
    }
}
