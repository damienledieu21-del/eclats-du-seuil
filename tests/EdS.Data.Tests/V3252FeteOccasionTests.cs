using System.Text.Json.Nodes;
using EdS.Data.Story;
using EdS.Domain.Time;
using EdS.World;
using static EdS.Data.Tests.V3252TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.25.2 (« un grand mariage au village », décisions de Damien du 28 décembre 2026) : histoire en version 21, fête d'occasion. Son jour se
/// calcule (ni Nuit Rouge, ni marché, ni attaque, ni orage), elle attend le joueur, se reporte, passe avant une grande fête pendant un jour du
/// monde ; places d'invités et journées selon des faits ; sauvegarde inchangée (seuls les jours retenus, dans <c>story.festivals</c>).
/// </summary>
[Trait("Category", "World")]
public sealed class V3252FeteOccasionTests
{
    /// <summary>Une date sans Nuit Rouge proche ni fête datée (juin 2027, avant les Feux du Seuil).</summary>
    private static readonly long Calm = Utc(2027, 5, 20);

    private static string First(StoryLoadResult r)
    {
        Assert.False(r.IsValid);
        return r.Report.Errors[0].Path;
    }

    private static JsonObject Last(JsonObject root, string list) => root["data"]![list]!.AsArray()[^1]!.AsObject();

    private static string Path(JsonObject root, string list) => $"$.data.{list}[{root["data"]![list]!.AsArray().Count - 1}]";

    private static void Refused(string suffix, string list, Action<JsonObject> change)
    {
        JsonObject root = Root();
        change(root);
        StoryLoadResult r = Read(root);
        Assert.False(r.IsValid);
        Assert.Contains(Path(root, list) + suffix, r.Report.Errors.Select(e => e.Path));
    }

    // ---- Format ------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Version_21_lue_la_20_encore_lue_telle_quelle()
    {
        Assert.Equal((21, 20, 32, 4), (StoryValidator.CurrentSchemaVersion, StoryValidator.Schema20, StoryValidator.MaxGuestPlaces, StoryValidator.MaxScheduleVariants));
        Festival f = Assert.Single(Book.Value.Occasions);
        Assert.Equal((Noce, Done, 14 * 60, 20 * 60, (int?)(14 * 60), (int?)(18 * 60)),
            (f.Id, f.Occasion!.Done, f.Occasion.CeremonyFrom, f.Occasion.CeremonyTo, f.Occasion.ClearFrom, f.Occasion.ClearTo));
        Assert.True(Book.Value.HasContestKey(Noce) && Book.Value.HasContestKey(Accord) && Book.Value.CanLearn(Done));
        Assert.All(Enumerable.Range(0, 112), day => Assert.False(f.OnDay(day)));
        Assert.Equal(new[] { "attaque_hameau", "incendie_champ", "revanche_de_la_bande" }, Book.Value.Troubles.Select(e => e.Id).OrderBy(x => x));
        Assert.Equal("festival.noces_du_bourg", Assert.Single(V11TestData.Book(V3252TestData.Zone.Value).Occasions).Id);   // V3.25.4 : livrée avec la quête
        // Chaque nouveauté demande la version 21, au chemin précis.
        JsonObject root = Root();
        root["schemaVersion"] = 20;
        string[] errors = Read(root).Report.Errors.Select(e => e.Path).ToArray();
        string npc = $"$.data.npcs[{root["data"]!["npcs"]!.AsArray().Count - 2}]", talk = Path(root, "dialogues") + ".nodes";
        Assert.Contains(npc + ".schedules", errors);
        Assert.Contains(talk + "[0].choices[1].effects[0].do", errors);
        Assert.Contains(talk + "[0].choices[2].conditions[0].if", errors);
        Assert.Contains(talk + "[1].choices[0].effects[0].do", errors);
        Assert.Contains(Path(root, "festivals") + ".occasion", errors);
    }

    [Fact]
    public void Places_selon_des_faits_refusees_avant_la_version_21()
    {
        JsonObject root = JsonNode.Parse(File.ReadAllText(EdS.Data.Json.StoryJsonReader.StoryPathIn(ScenarioTestData.DataDirectory)))!.AsObject();
        V257TestData.WithoutNoces(root);
        root["data"]!["festivals"]![0]!["guests"]![0]!["facts"] = new JsonArray("fact.met.pretre");
        root["schemaVersion"] = 20;
        Assert.Equal("$.data.festivals[0].guests[0].facts", First(Read(root)));
        root["schemaVersion"] = 21;
        Assert.True(Read(root).IsValid);
    }

    [Fact]
    public void Refus_au_chemin_precis()
    {
        void Fest(string suffix, Action<JsonObject> change) => Refused(suffix, "festivals", r => change(Last(r, "festivals")));
        static JsonObject Occasion(JsonObject f) => f["occasion"]!.AsObject();
        Fest(".occasion", f => f["weekday"] = 3);
        Fest(".occasion", f => f["date"] = new JsonObject { ["month"] = 6, ["day"] = 1, ["days"] = 7 });
        Fest(".occasion.done", f => Occasion(f).Remove("done"));
        Fest(".occasion.done", f => Occasion(f)["done"] = "fact.met.pretre");
        Fest(".occasion.ceremony", f => Occasion(f).Remove("ceremony"));
        Fest(".occasion.ceremony", f => Occasion(f)["ceremony"]!["from"] = "09:00");
        Fest(".occasion.ceremony.to", f => Occasion(f)["ceremony"]!["to"] = "13:00");
        Fest(".occasion.clear.from", f => Occasion(f)["clear"]!["from"] = "25:00");
        Fest(".guests[2].facts[0]", f => f["guests"]![2]!["facts"] = new JsonArray("fact.jamais.appris"));
        Fest(".guests[2].facts[0]", f => f["guests"]![2]!["facts"] = new JsonArray("pas un fait"));
        Fest(".guests[2].notFacts[0]", f => f["guests"]![2]!["notFacts"] = new JsonArray(Done));
        Fest(".guests[2].facts", f => f["guests"]![2]!["facts"] = new JsonArray());
        Fest(".guests[2].npc", f => f["guests"]![1]!.AsObject().Remove("notFacts"));   // la seconde place ne servirait jamais
        // Sans demande ou sans célébration, la fête n'aurait jamais lieu ou reviendrait sans fin.
        void Talk(string list, string suffix, Action<JsonArray> change) => Refused(suffix, list, r => change(Last(r, "dialogues")["nodes"]!.AsArray()));
        Talk("festivals", ".occasion", n => n[0]!["choices"]![1]!["effects"]!.AsArray().RemoveAt(0));
        Talk("festivals", ".occasion.done", n => n[1]!["choices"]![0]!["effects"]!.AsArray().RemoveAt(0));
        Talk("dialogues", ".nodes[1].choices[0].effects[0].id", n => n[1]!["choices"]![0]!["conditions"] = new JsonArray());
        Talk("dialogues", ".nodes[0].choices[1].effects[1].id", n => n[0]!["choices"]![1]!["effects"]![1]!["id"] = Done);   // réservé à celebrate
        Talk("dialogues", ".nodes[0].choices[1].effects[0].id", n => n[0]!["choices"]![1]!["effects"]![0]!["id"] = "festival.marche");
        Talk("dialogues", ".nodes[1].choices[0].effects[0].lane", n => n[1]!["choices"]![0]!["effects"]![0]!["lane"] = "x");
        Talk("dialogues", ".nodes[0].choices[2].conditions[0].id", n => n[0]!["choices"]![2]!["conditions"]![0]!["id"] = "festival.givre");
        Talk("dialogues", ".nodes[0].choices[2].conditions[0].id", n => n[0]!["choices"]![2]!["conditions"]![0]!["if"] = "contestOpen");
        // Journées selon des faits.
        void Day(string suffix, Action<JsonObject> change) => Refused(suffix, "npcs", r =>
        {
            JsonArray npcs = r["data"]!["npcs"]!.AsArray();
            npcs.RemoveAt(npcs.Count - 1);   // la mariée en dernier
            change(npcs[^1]!.AsObject());
        });
        Day(".schedules", n => n.Remove("schedule"));
        Day(".schedules[0]", n => n["schedules"]![0]!.AsObject().Remove("facts"));
        Day(".schedules[0].slots", n => n["schedules"]![0]!.AsObject().Remove("slots"));
        Day(".schedules[0].slots[1].at", n => n["schedules"]![0]!["slots"]![1]!["at"] = "05:00");
        Day(".schedules[0].slots[2].zone", n =>
        {
            Npc host = Book.Value.Npc("npc.aubergiste");   // une place valable de l'auberge : le PNJ ne dort pas ailleurs
            n["schedules"]![0]!["slots"]![2]!["zone"] = host.Zone;
            n["schedules"]![0]!["slots"]![2]!["position"] = new JsonArray(host.Position.X.Raw / 1e4, host.Position.Z.Raw / 1e4);
        });
        Day(".schedules", n => n["schedules"] = new JsonArray());
    }

    // ---- Règle du jour -----------------------------------------------------------------------------------------------------------

    [Fact]
    public void Regle_pure_trois_jours_possibles_puis_le_moins_gene()
    {
        const int F = OccasionRules.Fair, R = OccasionRules.Rain, T = OccasionRules.Trouble, N = OccasionRules.Never;
        Assert.Equal((3, 0, 1, 2, 3), (OccasionRules.Tries, F, R, T, N));
        static long? Next(long today, params int[] marks) => OccasionRules.Next(10, today, d => d - 11 < marks.Length ? marks[d - 11] : N);   // marks[0] : le jour 11
        Assert.Equal(11, Next(10, F));   // jamais avant le lendemain
        Assert.Equal(13, Next(10, R, T, F, F));   // un jour idéal parmi les trois premiers possibles
        Assert.Equal(11, Next(10, R, T, R, F));   // aucun : le moins gêné, le premier ; le quatrième, idéal, n'est pas attendu
        Assert.Equal(12, Next(10, T, R, T, F));   // l'orage plutôt que l'attaque
        Assert.Equal(11, Next(10, T, T, T, F));
        Assert.Equal(16, Next(10, N, R, N, N, T, F, F));   // les jours exclus ne comptent pas parmi les trois
        Assert.Equal(12, Next(10, N, T, N, N, T, N, T, F));
        Assert.Null(Next(10, N, N, N));
        // Le jour annoncé ne change pas en approchant, même si un jour idéal entre dans les trois suivants ; manqué, on cherche dès le lendemain.
        Assert.All(new long[] { 10, 11, 12 }, today => Assert.Equal(12, Next(today, T, R, T, F)));
        Assert.Equal(14, Next(13, T, R, T, F));
        Assert.Equal(20, OccasionRules.Next(10, 10, d => d == 14 || d == 20 ? F : N, d => d == 14));   // pris par une autre
        // Absent mille jours : calculé de même, sans rejouer tous les jours passés.
        int calls = 0;
        Assert.Equal(1000, OccasionRules.Next(0, 1000, _ => { calls++; return F; }));
        Assert.InRange(calls, 1, OccasionRules.Lookback + 1);
    }

    /// <summary>
    /// Référence indépendante, avec mémoire : jour après jour, on garde le jour annoncé jusqu'à ce qu'il passe, puis on compare les trois jours possibles
    /// suivants. La règle sans mémoire donne le même jour, vue de n'importe quand (rechargement, absence), sur des calendriers au hasard.
    /// </summary>
    [Fact]
    public void Propriete_sans_memoire_egale_a_la_recherche_jour_apres_jour()
    {
        var random = new Random(3252);
        for (int run = 0; run < 300; run++)
        {
            int[] marks = Enumerable.Range(0, 400).Select(_ => random.Next(100) is int x && x < 35 ? OccasionRules.Never : x < 60 ? OccasionRules.Trouble : x < 75 ? OccasionRules.Rain : OccasionRules.Fair).ToArray();
            int red = random.Next(20, 200);
            for (int d = red; d < red + 12; d++) marks[d] = OccasionRules.Never;   // une Nuit Rouge et sa veille
            long appointed = random.Next(0, 30), announced = -1;
            for (long today = appointed + 1; today < 260; today++)
            {
                if (announced < today)
                {
                    long[] three = Enumerable.Range((int)today, 100).Where(d => marks[d] < OccasionRules.Never).Take(3).Select(d => (long)d).ToArray();
                    announced = three.OrderBy(d => marks[d]).ThenBy(d => d).First();
                }
                Assert.Equal(announced, OccasionRules.Next(appointed, today, d => marks[d]));
            }
        }
    }

    /// <summary>Sur deux ans de jours du monde et plusieurs dates réelles : le jour choisi est le premier qui convient, jamais une Nuit Rouge, une veille ou un marché.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("2027-01-05")]
    [InlineData("2027-05-20")]
    [InlineData("2026-12-30")]
    public void Propriete_un_jour_existe_toujours_et_respecte_les_regles(string? date)
    {
        long? utc = date is null ? null : DateTimeOffset.Parse(date + "T12:00:00Z").ToUnixTimeSeconds();
        WorldSession w = Open(3, 12 * 60, Hero(2), utc);
        var clock = new WorldClock(50);
        long now = w.Zone.WorldTick, total = 0, longest = 0;
        int[] marks = Enumerable.Range(0, 300).Select(d => w.OccasionMark(Noce, d)).ToArray();
        Assert.Contains(OccasionRules.Rain, marks);
        Assert.Contains(OccasionRules.Trouble, marks);
        for (int d = 4; d < 200; d++)
        {
            long at = OccasionRules.Next(d - 1, d, x => marks[x])!.Value;
            total += at - d + 1;
            longest = Math.Max(longest, at - d + 1);
            // Le moins gêné des trois premiers jours possibles.
            int[] three = Enumerable.Range(d, 60).Where(x => marks[x] < OccasionRules.Never).Take(OccasionRules.Tries).ToArray();
            Assert.Equal(three.OrderBy(x => marks[x]).ThenBy(x => x).First(), at);
            Assert.True(marks[at] < OccasionRules.Never);
            Assert.DoesNotContain(WorldCalendar.WeekdayOf(at), new[] { 2, 5 });
            if (marks[at] == OccasionRules.Fair)
            {
                for (int m = 14 * 60; m <= 18 * 60; m += 5) Assert.False(WorldSession.Shelters(WorldWeather.At("zone.vallons", at, m).Kind));
                foreach (var e in Book.Value.Troubles)
                    if (e.Fire is null || w.FireSeasonOn(e, at)) Assert.Null(WorldEventSchedule.OnDay("zone.vallons", "zone.vallons", e, at));
            }
            if (utc is long u)
                for (int m = 0; m < 29 * 60; m += 30)
                {
                    long real = u + (TickAt(at + m / 1440, m % 1440) - now) * 50 / 1000;
                    Assert.False(LunarCalendar.IsRedNight(real) || LunarCalendar.IsOmen(real), $"jour {at}, minute {m}");
                }
        }
        // Attente mesurée (jours du monde, 3 h réelles chacun) : 2,3 à 2,6 en moyenne ; au plus 7 sans Nuit Rouge, 16 avec elle et sa veille.
        Assert.InRange(total / 196.0, 1.0, 3.0);
        Assert.InRange(longest, 1, utc is null ? 7 : 16);
    }

    // ---- En jeu ------------------------------------------------------------------------------------------------------------------

    private static long FirstDay(long appointed, long? utc) => Open(appointed, 12 * 60, Hero(appointed), utc).OccasionDay(Noce)!.Value;

    private static void Choose(WorldSession w, int index)
    {
        Assert.Equal(DialogueRefusal.None, w.Choose(index, out _, out _));
    }

    private static DialogueView Talk(WorldSession w)
    {
        Assert.Equal(DialogueRefusal.None, w.Talk(Celebrant, out DialogueView? view));
        return view!;
    }

    [Fact]
    public void Demandee_par_dialogue_le_premier_jour_retenu_reste()
    {
        WorldSession w = Open(6, 12 * 60, Hero(), Calm);
        Assert.Null(w.OccasionDay(Noce));
        Assert.Null(w.OccasionToday);
        Assert.Throws<ArgumentException>(() => w.OccasionDay("festival.marche"));
        Assert.Equal(3, Talk(w).Options.Count);   // pas de cérémonie
        Choose(w, 0);
        Assert.Equal((6L, -1L), (w.Narrative!.ContestDay(Accord), w.Narrative.ContestDay(Noce)));
        Assert.Null(w.OccasionDay(Noce));   // l'accord ne fixe pas la fête
        Choose(w, 1);
        long day = w.OccasionDay(Noce)!.Value;
        Assert.True(day > 6);
        // Annoncée à son jour : le jour seul de la recherche, sans fête avant elle (la veille au soir).
        (Festival next0, long at) = Open(day - 1, 23 * 60 + 59, w.Save().Character!, Calm).NextFestival()!.Value;
        Assert.Equal((Noce, day), (next0.Id, at));
        // Redire la demande plus tard ne change rien ; la sauvegarde (format 48) garde les deux jours.
        WorldSession later = Reopen(w, Calm);
        Assert.Equal((6L, 6L, day), (later.Narrative!.ContestDay(Accord), later.Narrative.ContestDay(Noce), later.OccasionDay(Noce)));
        WorldSession next = Open(7, 12 * 60, later.Save().Character!, Calm);
        Talk(next);
        Choose(next, 1);
        Assert.Equal((6L, 6L), (next.Narrative!.ContestDay(Accord), next.Narrative.ContestDay(Noce)));
        Assert.Equal(EdS.Data.Saves.SaveValidator.CurrentSchemaVersion, 48);
    }

    [Fact]
    public void Le_jour_venu_places_ceremonie_voeux_puis_bal_et_plus_jamais()
    {
        long day = FirstDay(6, Calm);
        WorldSession morning = Open(day, 9 * 60, Hero(6), Calm);
        Assert.Equal(Noce, morning.OccasionToday!.Id);
        Assert.Null(morning.Festival);   // pas encore 10 h
        Assert.True(morning.NpcAway(Npc(Guest)));
        WorldSession early = Open(day, 11 * 60, Hero(6), Calm);
        Assert.Equal(Noce, early.Festival!.Id);
        Assert.False(early.CeremonyOpen(Noce));   // pas encore 14 h
        Assert.False(early.NpcAway(Npc(Guest)));
        Assert.Equal("attente", early.NpcActivity(Npc(Bride)));
        WorldSession w = Open(day, 15 * 60, Hero(6), Calm);
        Assert.True(w.CeremonyOpen(Noce));
        Assert.False(w.CeremonyOpen("festival.marche"));
        Assert.Equal(4, Talk(w).Options.Count);
        Choose(w, 2);
        // Interrompue, elle reprend au début, sans rien perdre ni payer.
        WorldSession back = Reopen(w, Calm);
        Assert.Equal((0L, true), (back.Money, back.CeremonyOpen(Noce)));
        Choose(w, 0);
        Assert.True(w.Narrative!.Knows(Done));
        Assert.Equal((100L, day, day), (w.Money, w.Narrative.ContestDay(Noce), w.OccasionDay(Noce)!.Value));
        Assert.False(w.CeremonyOpen(Noce));
        Choose(w, 3);   // au revoir
        Assert.Equal((Noce, "bal"), (w.Festival!.Id, w.NpcActivity(Npc(Bride))));
        Assert.Equal((-20.0, -12.0), At(w, Bride));
        foreach (int minute in new[] { 15 * 60 + 5, 22 * 60 + 30 })
        {
            WorldSession evening = Open(day, minute, w.Save().Character!, Calm);
            Assert.Equal((Noce, "bal"), (evening.Festival!.Id, evening.NpcActivity(Npc(Bride))));
        }
        for (long d = day + 1; d < day + 40; d++) Assert.Null(Open(d, 15 * 60, w.Save().Character!, Calm).OccasionToday);
        // Leur journée d'après : seulement une fois mariés.
        Assert.Equal("feu", Open(day + 1, 19 * 60, w.Save().Character!, Calm).NpcActivity(Npc(Bride)));
        Assert.Equal("maison", Open(day + 1, 19 * 60, Hero(), Calm).NpcActivity(Npc(Bride)));
    }

    private static (double, double) At(WorldSession w, string npc)
    {
        var p = w.NpcPosition(Npc(npc));
        return (p.X.Raw / 1e4, p.Z.Raw / 1e4);
    }

    [Fact]
    public void Joueur_absent_plusieurs_jours_la_noce_se_reporte_et_reste_possible()
    {
        long appointed = 6, day = FirstDay(appointed, Calm);
        var seen = new List<long>();
        for (int k = 0; k < 6; k++)
        {
            // Le lendemain, une autre date : jamais la même, toujours à venir, et la cérémonie s'y ouvre.
            seen.Add(day);
            Assert.True(Open(day, 15 * 60, Hero(appointed), Calm).CeremonyOpen(Noce));
            WorldSession after = Open(day + 1, 12 * 60, Hero(appointed), Calm);
            long next = after.OccasionDay(Noce)!.Value;
            Assert.True(next > day);
            // Pareil vu de chaque jour entre les deux.
            for (long d = day + 1; d <= next; d++) Assert.Equal(next, Open(d, 8 * 60, Hero(appointed), Calm).OccasionDay(Noce));
            day = next;
        }
        Assert.Equal(seen.Count, seen.Distinct().Count());
        Assert.NotNull(Open(2_800, 12 * 60, Hero(appointed), Calm).OccasionDay(Noce));
    }

    [Fact]
    public void Rechargee_a_chaque_instant_la_meme_fete()
    {
        long day = FirstDay(6, Calm);
        WorldSession w = Open(day - 1, 23 * 60 + 50, Hero(6), Calm);
        for (int i = 0; i < 40; i++)
        {
            WorldSession r = Reopen(w, w.CivilUtcNow);
            Assert.Equal((w.OccasionDay(Noce), w.Festival?.Id, w.CeremonyOpen(Noce), w.NpcActivity(Npc(Bride)), w.NpcAway(Npc(Guest))),
                (r.OccasionDay(Noce), r.Festival?.Id, r.CeremonyOpen(Noce), r.NpcActivity(Npc(Bride)), r.NpcAway(Npc(Guest))));
            w = Open(day, i * 36, Hero(6), Calm);
        }
    }

    [Fact]
    public void Nuit_Rouge_jamais_choisie_et_noce_remise_si_la_date_a_saute()
    {
        long day = FirstDay(6, Calm);
        // La partie reprend le matin même, mais la date réelle a sauté à la veille ou au jour d'une Nuit Rouge.
        RedNight red = LunarCalendar.RedNightOf(2027, 6);
        foreach (long utc in new[] { red.StartUtc - 3 * 3600, red.StartUtc + 60, red.StartUtc - 20 * 3600 })
        {
            WorldSession w = Open(day, 15 * 60, Hero(6), utc);
            Assert.Null(w.OccasionToday);
            Assert.False(w.CeremonyOpen(Noce));
            Assert.True(w.OccasionDay(Noce) > day);
        }
        // En pleine journée, l'heure resynchronisée par l'hôte ne fait pas cesser la fête ; la porte non plus.
        WorldSession held = Open(day, 15 * 60, Hero(6), Calm);
        Assert.True(held.CeremonyOpen(Noce));
        held.SetCivilTime(red.StartUtc - 20 * 3600);
        Assert.True(held.CeremonyOpen(Noce));
        WorldSession door = Open(day, 15 * 60 + 5, Hero(6), red.StartUtc - 20 * 3600);
        door.CarryOccasionDays(held.OccasionDaysKept);
        Assert.True(door.CeremonyOpen(Noce));
        // La Nuit Rouge passe avant la fête : personne sur la place, pas de cérémonie.
        WorldSession night = Open(day, 22 * 60 + 30, Hero(6), red.StartUtc + 600);
        night.CarryOccasionDays(held.OccasionDaysKept);
        Assert.True(night.RedNightHere);
        Assert.NotEqual("attente", night.NpcActivity(Npc(Bride)));
        Assert.False(night.CeremonyOpen(Noce));
    }

    [Fact]
    public void Sans_date_ni_lune_repli_sur_le_calendrier_du_jeu_sans_prendre_une_fete_d_un_jour()
    {
        for (long appointed = 0; appointed < 224; appointed += 9)   // deux années du jeu, de proche en proche
        {
            WorldSession w = Open(appointed, 12 * 60, Hero(appointed));
            Assert.Null(w.CivilUtcSeconds);
            for (long d = appointed; d < appointed + 40; d++)
            {
                bool feast = Book.Value.Festivals.Any(f => f.OnDay(d));
                Assert.Equal(feast, w.OccasionMark(Noce, d) == OccasionRules.Never);   // sans date : ni Nuit Rouge, ni rien d'autre d'interdit
            }
            long day = w.OccasionDay(Noce)!.Value;
            Assert.True(day > appointed);
            Assert.DoesNotContain(Book.Value.Festivals, f => f.OnDay(day));
            Assert.Equal(Noce, Open(day, 12 * 60, Hero(appointed)).Festival!.Id);
        }
        // La date devient connue en cours de partie : le jour est jugé de nouveau.
        WorldSession late = Open(6, 12 * 60, Hero(6));
        _ = late.OccasionDay(Noce);
        late.SetCivilTime(LunarCalendar.RedNightOf(2027, 6).StartUtc - 23 * 3600);
        Assert.Equal(Open(6, 12 * 60, Hero(6), LunarCalendar.RedNightOf(2027, 6).StartUtc - 23 * 3600).OccasionDay(Noce), late.OccasionDay(Noce));
    }

    [Fact]
    public void Passe_avant_le_Givre_un_seul_jour_du_monde()
    {
        long givre = Utc(2027, 12, 20);
        // Le jour réel de l'ouverture est projeté : la noce tombe pendant le Givre (14 jours réels, 112 jours du monde).
        long day = FirstDay(6, givre);
        WorldSession w = Open(day, 15 * 60, Hero(6), givre);
        Assert.Equal((Noce, Noce), (w.Festival!.Id, w.FestivalToday!.Id));
        Assert.Equal((2027L, new CivilDate(2027, 12, 20).DayNumber), w.FeastDay("festival.givre"));   // l'édition et le jour de la grande fête ne bougent pas
        foreach (long other in new[] { day - 1, day + 1 })
        {
            WorldSession o = Open(other, 15 * 60, Hero(6).WithStory(new EdS.Data.Saves.SavedStory(new[] { Done }, festivals: new Dictionary<string, long> { [Noce] = day })), givre);
            Assert.Equal("festival.givre", o.Festival!.Id);
        }
        Assert.Equal("festival.givre", Open(day, 15 * 60, Hero(), givre).Festival!.Id);   // sans noce demandée
    }

    [Fact]
    public void Attaque_incendie_et_orage_evites_oublies_dans_l_ordre()
    {
        WorldSession w = Open(6, 12 * 60, Hero(6), Calm);
        long raid = Enumerable.Range(6, 200).First(d => WorldEventSchedule.OnDay("zone.vallons", "zone.vallons", Book.Value.Troubles.First(e => e.Id == "attaque_hameau"), d) != null
            && w.OccasionMark(Noce, d) != OccasionRules.Never);
        Assert.Equal(OccasionRules.Trouble, w.OccasionMark(Noce, raid));
        // Décision de Damien du 29 décembre 2026 : sans jour idéal parmi les trois premiers possibles, l'attaque ou l'orage est accepté, jamais le reste.
        var accepted = new HashSet<int>();
        for (long appointed = 6; appointed < 90; appointed++)
        {
            long at = w.OccasionMark(Noce, appointed) >= 0 ? OccasionRules.Next(appointed, appointed, d => w.OccasionMark(Noce, d))!.Value : 0;
            accepted.Add(w.OccasionMark(Noce, at));
        }
        Assert.Equal(new[] { OccasionRules.Fair, OccasionRules.Rain, OccasionRules.Trouble }, accepted.OrderBy(x => x));
        // Un jour d'orage ou d'attaque choisi se joue comme un autre : la fête bat son plein, la cérémonie s'ouvre.
        foreach (int mark in new[] { OccasionRules.Rain, OccasionRules.Trouble })
        {
            long appointed = Enumerable.Range(6, 84).First(a => w.OccasionMark(Noce, OccasionRules.Next(a, a, d => w.OccasionMark(Noce, d))!.Value) == mark);
            long at = Open(appointed, 12 * 60, Hero(appointed), Calm).OccasionDay(Noce)!.Value;
            WorldSession v = Open(at, 19 * 60, Hero(appointed), Calm);
            Assert.Equal(Noce, v.Festival?.Id);
            Assert.Equal(!Underway(v), v.CeremonyOpen(Noce));
        }
    }

    private static bool Underway(WorldSession w) =>
        w.FieldFireNow != null || w.WorldEvents.Any(v => v.Event.Kind == EdS.Data.Zones.WorldEventKind.Raid && v.Phase == WorldEventPhase.Running);

    /// <summary>Relecture indépendante de la PR #433 : l'incendie ne compte qu'à sa saison, à une date réelle connue.</summary>
    [Fact]
    public void L_incendie_ne_gene_qu_en_ete()
    {
        var fire = Book.Value.Troubles.Single(e => e.Id == "incendie_champ");
        long day = Enumerable.Range(6, 300).First(d => WorldEventSchedule.OnDay("zone.vallons", "zone.vallons", fire, d) != null
            && Book.Value.Troubles.All(e => e == fire || !WorldEventSchedule.Touches("zone.vallons", "zone.vallons", e, d * 1440L, d * 1440L + 1440))
            && !Book.Value.Festivals.Any(f => f.OnDay(d)));
        Assert.Equal(OccasionRules.Trouble, Open(day, 60, Hero(), Utc(2027, 7, 12)).OccasionMark(Noce, day));
        Assert.True(Open(day, 60, Hero(), Utc(2027, 1, 20)).OccasionMark(Noce, day) < OccasionRules.Trouble);
        Assert.True(Open(day, 60, Hero()).OccasionMark(Noce, day) < OccasionRules.Trouble);   // sans date : pas d'incendie
    }

    /// <summary>
    /// Relecture indépendante de la PR #433 : un fait appris le jour même (le verdict de Mâchefer ouvre la revanche, Brisaille vaincu la ferme) ne
    /// déplace pas la noce, ni en jeu, ni après un rechargement ; vrai de chaque jour, choisi ou non.
    /// </summary>
    [Fact]
    public void Un_fait_appris_le_jour_meme_ne_deplace_pas_la_noce()
    {
        string[][] learned = { new[] { "fact.v323.machefer.verdict" }, new[] { "fact.v323.machefer.verdict", "fact.rare.brisaille.vaincu" } };
        for (long day = 7; day < 40; day++)
        {
            WorldSession w = Open(day, 11 * 60, Hero(6), Calm);
            (long? at, string? fest) = (w.OccasionDay(Noce), w.Festival?.Id);
            foreach (string[] facts in learned)
            {
                foreach (string f in facts) w.Narrative!.LearnQueued(f);
                w.Step();
                Assert.Equal((at, fest), (w.OccasionDay(Noce), w.Festival?.Id));
                WorldSession r = Reopen(w, Calm);
                Assert.True(r.Narrative!.Knows(facts[0]));
                Assert.Equal((at, fest), (r.OccasionDay(Noce), r.Festival?.Id));
            }
        }
    }

    /// <summary>Relecture indépendante de la PR #433 : pas de cérémonie tant qu'une attaque ou un incendie est en cours ; possible avant et après.</summary>
    [Theory]
    [InlineData("attaque_hameau", "2027-05-20")]
    [InlineData("incendie_champ", "2027-07-12")]
    public void Pas_de_ceremonie_pendant_une_attaque_ou_un_incendie(string id, string date)
    {
        // Une noce d'essai dont la cérémonie peut commencer de 10 h à 23 h 59, tombée ce jour-là (verdict du jour donné, comme porté d'une session à l'autre).
        long utc = DateTimeOffset.Parse(date + "T12:00:00Z").ToUnixTimeSeconds();
        JsonObject root = Root();
        Last(root, "festivals")["occasion"]!["ceremony"] = new JsonObject { ["from"] = "10:00", ["to"] = "23:59" };
        StoryBook story = Read(root).Story!;
        var trouble = story.Troubles.Single(e => e.Id == id);
        EventOccurrence o = Enumerable.Range(20, 200).Select(d => WorldEventSchedule.OnDay("zone.vallons", "zone.vallons", trouble, d)).First(x => x != null)!;
        var hero = Hero(6).WithXp(V11TestData.Progression.XpToLevel[11]);
        WorldSession On(long minute)
        {
            WorldSession w = Open(o.Day, (int)(minute - o.Day * 1440), hero, utc, story);
            w.CarryOccasionDays(new WorldSession.OccasionDays(o.Day, 3, new long[] { 6 }, new long?[] { o.Day }));
            w.Step();
            Assert.Equal(Noce, w.Festival!.Id);
            return w;
        }
        WorldSession game = On(o.StartAt - 2);
        Assert.False(Underway(game));
        Assert.True(game.CeremonyOpen(Noce));   // annoncé seulement
        for (int i = 0; i < 1200 && !Underway(game); i++) game.Step();
        Assert.True(Underway(game));
        Assert.Equal(Noce, game.Festival!.Id);
        Assert.False(game.CeremonyOpen(Noce));
        Assert.Equal((-1L, 6L), (game.Narrative!.ContestDay(Accord), game.Narrative.ContestDay(Noce)));   // rien de perdu : elle attend
        if (o.EndAt + 5 < o.Day * 1440 + 1439)
        {
            // Fini avant la nuit (l'incendie) : la cérémonie s'ouvre le jour même.
            WorldSession after = On(o.EndAt + 5);
            Assert.False(Underway(after));
            Assert.True(after.CeremonyOpen(Noce));
        }
        // Sinon, ou si le joueur ne vient plus : le lendemain, la noce a un nouveau jour, et la cérémonie s'y ouvre.
        long again = Open(o.Day + 1, 12 * 60, Hero(6), utc, story).OccasionDay(Noce)!.Value;
        Assert.True(again > o.Day);
        Assert.Contains(Enumerable.Range(10, 13), h => Open(again, h * 60, Hero(6), utc, story).CeremonyOpen(Noce));
    }

    /// <summary>Relecture indépendante de la PR #433 : la mariée, dont la place change aux vœux, garde la sienne tant que son dialogue est ouvert.</summary>
    [Fact]
    public void Dialogue_ouvert_avec_la_mariee_elle_garde_sa_place_puis_en_change()
    {
        WorldSession w = Open(FirstDay(6, Calm), 15 * 60, Hero(6), Calm);
        Assert.Equal(DialogueRefusal.None, w.Talk(Bride, out _));
        Choose(w, 2);
        Choose(w, 0);
        Assert.True(w.Narrative!.Knows(Done));
        for (int i = 0; i < 20; i++) w.Step();
        Assert.Equal(("attente", (-18.0, -14.0)), (w.NpcActivity(Npc(Bride)), At(w, Bride)));
        Choose(w, 3);
        Assert.Equal(("bal", (-20.0, -12.0)), (w.NpcActivity(Npc(Bride)), At(w, Bride)));
        WorldSession r = Reopen(w, Calm);
        Assert.Equal(("bal", (-20.0, -12.0)), (r.NpcActivity(Npc(Bride)), At(r, Bride)));
    }

    [Fact]
    public void Sauvegarde_ancienne_fait_seul_ou_fete_disparue_rien_ne_bloque()
    {
        // Mariés sans jour gardé (sauvegarde retouchée) : la fête est finie.
        WorldSession w = Open(40, 15 * 60, Hero(null, done: true), Calm);
        Assert.Null(w.OccasionDay(Noce));
        // Une histoire sans la noce oublie ses jours, sans refuser la partie.
        WorldSession old = Open(Open(8, 12 * 60, Hero(6), Calm).Save(), Calm, V11TestData.Book(V3252TestData.Zone.Value));
        Assert.Equal(-1, old.Narrative!.ContestDay(Noce));
        Assert.Null(old.OccasionToday);
    }
}
