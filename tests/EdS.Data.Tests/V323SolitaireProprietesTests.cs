using System.Text.RegularExpressions;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.WorldBosses;
using EdS.Domain.Space;
using EdS.Simulation.Randomness;
using EdS.World;
using static EdS.Data.Tests.ScenarioTestData;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// Revue Codex de la PR #370 : propriétés de la reprise d'une occurrence du Grand Solitaire. Des occurrences produites par l'événement pas à
/// pas (temps, dégâts, joueurs, engagement et marche de la forme tirés par un <c>Pcg32</c> à graine fixe) : chaque état intermédiaire
/// sauvegardé se relit, n'a aucun défaut (<see cref="WorldBossSaves.Problem"/>) et, repris, continue exactement comme l'original ; des
/// mutations ciblées de chaque champ sont soit refusées à la lecture (au champ), soit rejouées depuis les signes, soit reprises et menées
/// jusqu'au bout sans exception.
/// </summary>
[Trait("Category", "World")]
public class V323SolitaireProprietesTests
{
    private static WorldBossDefinition Boss => GrandSolitaireMondeTests.Boss;

    private static readonly string[] Players = { "bastion", "lyra", "oswin" };

    /// <summary>Une suite d'opérations tirées (graine fixe), appliquée à un événement.</summary>
    private sealed record Op(long Ms, int Kind, long Amount, int Who, int PlayersNow);

    private static List<Op> Ops(ulong seed, WorldBossEvent e)
    {
        var random = new Pcg32(seed);
        var ops = new List<Op>();
        long t = e.NowMs;
        long end = checked(e.LimitAtMs + 40L * 60 * 1000);
        while (t < end && ops.Count < 900)
        {
            t = checked(t + 1 + random.NextBounded(20_000));
            ops.Add(new Op(t, (int)random.NextBounded(10), 1 + random.NextBounded(30), (int)random.NextBounded(3), (int)random.NextBounded(120)));
        }
        return ops;
    }

    private static void Apply(WorldBossEvent e, Op op)
    {
        e.Advance(op.Ms);
        switch (op.Kind)
        {
            case 0:
                e.Damage(Players[op.Who], op.Amount);
                break;
            case 2:
                e.SetPlayers(op.PlayersNow);
                break;
            case 3:
                if (e.Stage is WorldBossStage.Roaming or WorldBossStage.Announced or WorldBossStage.Assault && !e.Engaged) e.Engage();
                break;
            case 4:
                if (e.Engaged)
                {
                    // La forme avance d'un point de sa marche d'assaut (ou reste sur place) : comme la session qui la suit.
                    IReadOnlyList<(GroundVector At, bool Objective)> ahead = e.AssaultAhead();
                    e.Follow(ahead.Count > 0 ? ahead[0].At : e.Position);
                }
                break;
            case 5:
                e.Disengage();
                break;
        }
        Touch(e);
    }

    /// <summary>Ce que la session lit de l'événement à chaque pas (dont l'objectif visé pendant l'assaut).</summary>
    private static void Touch(WorldBossEvent e)
    {
        _ = e.AssaultAhead();
        _ = e.RemainingMs;
        _ = e.PhaseNow;
        if (e.Stage == WorldBossStage.Assault) _ = e.Target!.Objectives[e.ObjectivesDestroyed];
    }

    private static WorldBossEvent Fresh(bool shared, long fromWindow = -1)
    {
        WorldBossOccurrence occ = GrandSolitaireMondeTests.FirstOccurrence(fromWindow);
        return new WorldBossEvent(Boss, WorldBossMemory.None, occ, Array.Empty<GroundVector>(), shared);
    }

    private static string Json(SavedWorldBossOccurrence o)
    {
        SavedCharacter hero = PlayerCharacters.Create("bastion", "class.bastion", Progression).WithWorldBosses(new SavedWorldBosses(new[] { o }, Array.Empty<SavedWorldBossDamage>()));
        return SaveJsonReader.Write(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey }, hero));
    }

    private static SavedWorldBossOccurrence? Read(string json, out SaveLoadResult result)
    {
        result = SaveJsonReader.Read(json);
        return result.IsValid ? Assert.Single(result.Save!.Character!.WorldBosses.Occurrences) : null;
    }

    [Theory]
    [InlineData(1UL, true)]
    [InlineData(2UL, false)]
    [InlineData(3UL, true)]
    [InlineData(4UL, false)]
    public void Chaque_etat_produit_se_relit_sans_defaut_et_reprend_a_l_identique(ulong seed, bool shared)
    {
        WorldBossEvent e = Fresh(shared, (long)seed * 3);
        List<Op> ops = Ops(seed, e);
        var checkpoints = new List<(int Index, string Json)>();
        var stages = new HashSet<WorldBossStage>();
        for (int k = 0; k < ops.Count; k++)
        {
            Apply(e, ops[k]);
            stages.Add(e.Stage);
            SavedWorldBossOccurrence saved = WorldBossSaves.ToSaved(e);
            string json = Json(saved);
            SavedWorldBossOccurrence? read = Read(json, out SaveLoadResult result);
            Assert.True(read != null, $"pas {k} ({e.Stage}) : {result.Report}");
            Assert.Null(WorldBossSaves.Problem(Boss, read!));
            Assert.Equal(json, Json(read!));
            // Point de reprise hors engagement : l'engagement (la forme dans la session) n'est pas gardé, la reprise le dégage.
            if (k % 23 == 0 && !e.Engaged) checkpoints.Add((k, json));
        }
        Assert.Contains(WorldBossStage.Assault, stages);
        Assert.NotEmpty(checkpoints);
        string final = Json(WorldBossSaves.ToSaved(e));
        // Reprise : depuis chaque point de reprise, les mêmes opérations donnent le même état final, octet par octet.
        foreach ((int index, string json) in checkpoints)
        {
            WorldBossEvent r = WorldBossSaves.FromSaved(Boss, Read(json, out _)!)!;
            Assert.NotNull(r);
            for (int k = index + 1; k < ops.Count; k++) Apply(r, ops[k]);
            Assert.Equal(final, Json(WorldBossSaves.ToSaved(r)));
        }
    }

    private static string Set(string json, string field, string value) =>
        Regex.Replace(json, $"\"{field}\": (-?[0-9]+|null|\"[^\"]*\"|\\[[^\"]*?\\](?=, \"))", $"\"{field}\": {value}");

    private static long Field(string json, string field) => long.Parse(Regex.Match(json, $"\"{field}\": (-?[0-9]+)").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);

    [Theory]
    [InlineData(5UL, true)]
    [InlineData(6UL, false)]
    public void Mutations_refusees_au_champ_ou_rejouees_ou_menees_au_bout_sans_exception(ulong seed, bool shared)
    {
        WorldBossEvent e = Fresh(shared, (long)seed * 5);
        List<Op> ops = Ops(seed, e);
        string[] numbers = { "window", "signsStartMs", "nowMs", "gridMs", "stage", "outcome", "destroyed", "objectiveSince", "health", "maxHealth", "plate", "players" };
        int refused = 0, replayed = 0, resumed = 0;
        string[] targets = Boss.Targets.Select(t => "\"" + t.Id + "\"").Append("null").ToArray();
        for (int k = 0; k < ops.Count; k += 17)
        {
            WorldBossEvent probe = Fresh(shared, (long)seed * 5);
            for (int j = 0; j <= k; j++) Apply(probe, ops[j]);
            string json = Json(WorldBossSaves.ToSaved(probe));
            var mutants = new List<string>();
            foreach (string f in numbers)
            {
                long v = Field(json, f);
                foreach (long w in new[] { v - 1, v + 1, v + 1000, v - 1000, 0, -1, 1, 2, 3, 4, 5, 6, 64 })
                    if (w != v) mutants.Add(Set(json, f, w.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            }
            foreach (string t in targets) mutants.Add(json.Contains("\"target\": ", StringComparison.Ordinal) ? Set(json, "target", t) : json.Replace("\"path\": ", $"\"target\": {t}, \"path\": "));
            mutants.Add(Set(json, "path", "[]"));
            mutants.Add(Set(json, "path", "[[0, 0]]"));
            mutants.Add(Set(json, "path", $"[[{Boss.Sites[0].Position.X.Raw}, {Boss.Sites[0].Position.Z.Raw}]]"));
            foreach (string m in mutants.Where(m => m != json))
            {
                SavedWorldBossOccurrence? o = Read(m, out SaveLoadResult result);
                if (o is null)
                {
                    // Refusée : au champ d'une occurrence.
                    Assert.Contains(result.Report.Errors, x => x.Path.StartsWith("$.data.character.worldBosses.occurrences[0]", StringComparison.Ordinal));
                    refused++;
                    continue;
                }
                WorldBossEvent? r = WorldBossSaves.FromSaved(Boss, o);
                if (r is null)
                {
                    Assert.NotNull(WorldBossSaves.Problem(Boss, o));
                    replayed++;
                    continue;
                }
                resumed++;
                Touch(r);
                for (int j = k + 1; j < ops.Count; j++)
                    if (ops[j].Ms >= r.NowMs) Apply(r, ops[j]);
                r.Advance(checked(r.NowMs + 3L * 3600 * 1000));
                Touch(r);
            }
        }
        Assert.True(refused > 0 && replayed > 0 && resumed > 0, $"{refused} refusées, {replayed} rejouées, {resumed} reprises");
    }

    [Fact]
    public void Assaut_sans_objectif_restant_rejoue_au_lieu_de_lire_hors_de_la_liste()
    {
        // Le cas de la revue : à l'assaut, tous les objectifs détruits, chemin vide et charge commencée : jamais repris.
        WorldBossEvent e = Fresh(shared: true);
        long t = e.NowMs;
        while (!(e.Stage == WorldBossStage.Assault && WorldBossSaves.ToSaved(e).ObjectiveSince >= 0))
        {
            Assert.True(e.Stage <= WorldBossStage.Assault, "l'assaut n'a pas commencé de charge");
            e.Advance(t += 1000);
        }
        SavedWorldBossOccurrence o = WorldBossSaves.ToSaved(e);
        Assert.Equal(3, o.Stage);
        Assert.Empty(o.Path);
        Assert.True(o.ObjectiveSince >= 0);
        int all = Boss.Target(o.Target!).Objectives.Count;
        string json = Json(o);
        SavedWorldBossOccurrence bad = Read(Regex.Replace(json, "\"destroyed\": [0-9]+", $"\"destroyed\": {all}"), out _)!;
        Assert.NotNull(bad);
        Assert.Equal("destroyed : plus aucun objectif pendant l'assaut.", WorldBossSaves.Problem(Boss, bad));
        Assert.Null(WorldBossSaves.FromSaved(Boss, bad));
        // Au champ exact pour ce que la ligne seule permet de juger : charge commencée avec un chemin.
        Assert.Contains("$.data.character.worldBosses.occurrences[0].objectiveSince",
            SaveJsonReader.Read(Regex.Replace(json, "\"path\": \\[\\]", "\"path\": [[0, 0]]")).Report.Errors.Select(x => x.Path));
    }
}
