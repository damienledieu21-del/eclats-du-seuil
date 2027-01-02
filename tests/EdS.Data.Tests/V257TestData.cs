using System;
using System.Linq;
using System.Text.Json.Nodes;

namespace EdS.Data.Tests;

/// <summary>
/// V2.57 : l'histoire livrée sans ce qui vient des quêtes et dialogues des Vallons (quêtes « quest.v257 », entrées, nœuds, réponses et
/// répliques « v257 », conditions <c>season</c>, <c>corruptionAtLeast</c> et <c>corruptionBelow</c> de la version 17) : pour les essais
/// des versions plus anciennes, et ceux des données réduites (sans les dessous ni l'Envers).
/// </summary>
internal static class V257TestData
{
    private static bool New(JsonNode? x)
    {
        string json = x!.ToJsonString();
        return json.Contains("v257", StringComparison.Ordinal) || json.Contains("v323", StringComparison.Ordinal) || json.Contains("v3242", StringComparison.Ordinal) || json.Contains("v325", StringComparison.Ordinal)
            || json.Contains("\"if\":\"season\"", StringComparison.Ordinal) || json.Contains("\"if\":\"moon\"", StringComparison.Ordinal)
            || json.Contains("\"if\":\"corruptionAtLeast\"", StringComparison.Ordinal) || json.Contains("\"if\":\"corruptionBelow\"", StringComparison.Ordinal);
    }

    private static void RemoveAll(JsonArray a, Func<JsonNode?, bool> f)
    {
        foreach (JsonNode? x in a.Where(f).ToList()) a.Remove(x);
    }

    /// <summary>
    /// V3.25.4 : l'histoire livrée sans les noces du Bourg (quête, fête d'occasion, entrées, nœuds, répliques, journées selon des faits), et sans
    /// les conditions qui citent leurs faits : pour la noce d'essai des tests (<c>V3252TestData</c>).
    /// </summary>
    public static void WithoutNoces(JsonNode root)
    {
        JsonNode data = root["data"]!;
        static bool Wedding(JsonNode? x)
        {
            string json = x!.ToJsonString();
            return json.Contains("v3254", StringComparison.Ordinal) || json.Contains("v3256", StringComparison.Ordinal) || json.Contains("noces_au_bourg", StringComparison.Ordinal);
        }
        RemoveAll(data["quests"]!.AsArray(), Wedding);
        RemoveAll(data["festivals"]!.AsArray(), Wedding);
        foreach (JsonNode? n in data["npcs"]!.AsArray()) n!.AsObject().Remove("schedules");
        foreach (JsonNode? dialogue in data["dialogues"]!.AsArray())
        {
            RemoveAll(dialogue!["entries"]!.AsArray(), Wedding);
            RemoveAll(dialogue["nodes"]!.AsArray(), n => ((string)n!["id"]!).StartsWith("v3254_", StringComparison.Ordinal) || (string)n["id"]! == "v3256_noces");
            foreach (JsonNode? n in dialogue["nodes"]!.AsArray())
                if (n!["choices"] is JsonArray choices) RemoveAll(choices, c => c!.ToJsonString().Contains("text.v3256.", StringComparison.Ordinal));   // V3.25.6 : « Et depuis les noces ? »
            foreach (JsonNode? n in dialogue["nodes"]!.AsArray())
                if (n!["lines"] is JsonArray lines)
                {
                    RemoveAll(lines, Wedding);
                    foreach (JsonNode? l in lines) RemoveAll(l!["conditions"]!.AsArray(), c => ((string?)c!["id"] ?? "").StartsWith("fact.v325.noces.", StringComparison.Ordinal));
                }
        }
    }

    /// <summary>
    /// V3.25.4 : les échoppes du dossier copié <paramref name="dataDirectory"/> sans la grande commande des noces, quand l'histoire réduite n'a plus
    /// la quête qui l'ouvre : l'aventure refuse, à raison, une commande que rien n'ouvre.
    /// </summary>
    public static void StallsWithoutNoces(string dataDirectory)
    {
        ChronicleWithoutNoces(dataDirectory);   // V3.25.6
        string path = EdS.Data.Json.StallsJsonReader.PathIn(dataDirectory);
        if (!System.IO.File.Exists(path)) return;
        JsonObject stalls = JsonNode.Parse(System.IO.File.ReadAllText(path))!.AsObject();
        V3246EchoppesTests.WithoutGrand(stalls);
        System.IO.File.WriteAllText(path, stalls.ToJsonString());
    }

    /// <summary>V3.25.6 : la chronique livrée sans l'entrée ni les traces des noces (une histoire réduite n'a plus leur fête).</summary>
    public static void ChronicleWithoutNoces(JsonNode chronicle)
    {
        RemoveAll(chronicle["data"]!["entries"]!.AsArray(), e => (string?)e!["id"] == "noces");
        RemoveAll(chronicle["data"]!["marks"]!.AsArray(), m => m!["notFestival"] != null);
    }

    /// <summary>La même, dans le dossier copié <paramref name="dataDirectory"/>.</summary>
    public static void ChronicleWithoutNoces(string dataDirectory)
    {
        string path = EdS.Data.Json.ChronicleJsonReader.PathIn(dataDirectory);
        if (!System.IO.File.Exists(path)) return;
        JsonObject chronicle = JsonNode.Parse(System.IO.File.ReadAllText(path))!.AsObject();
        ChronicleWithoutNoces(chronicle);
        System.IO.File.WriteAllText(path, chronicle.ToJsonString());
        System.IO.File.Delete(EdS.Data.Json.RumorsJsonReader.PathIn(dataDirectory));   // V3.30.1 : les rumeurs citent toute la chronique ; une histoire réduite n'en a pas
    }

    public static void WithoutQuetes(JsonNode root) => WithoutQuetesIn(root["data"]!);

    /// <summary>
    /// Correctifs du 21 décembre 2026 : les portes de la Nuit Rouge (<c>homes</c> de <c>moon.json</c>, <paramref name="moon"/>) des PNJ qu'une
    /// histoire réduite <paramref name="story"/> n'a plus : l'aventure refuse la porte d'un PNJ inconnu.
    /// </summary>
    public static void WithoutHomesOfAbsent(JsonNode moon, JsonNode story)
    {
        var known = story["data"]!["npcs"]!.AsArray().Select(n => n!["id"]!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
        RemoveAll(moon["data"]!["homes"]!.AsArray(), h => !known.Contains(h!["npc"]!.GetValue<string>()));
    }

    /// <summary>
    /// V3.24.6b, V3.24.6c : sans le prévôt du marché, les commis des échoppes, sœur Hildegarde et l'intendant du château, ni leurs dialogues :
    /// l'histoire en revient à 64 PNJ et dialogues au plus (au-delà, il faut la version 19). Pour les tests qui relisent l'histoire dans une
    /// version d'avant.
    /// </summary>
    public static void WithoutEchoppes(JsonNode root) => WithoutEchoppesIn(root["data"]!);

    public static void WithoutEchoppesIn(JsonNode data)
    {
        RemoveAll(data["npcs"]!.AsArray(), n => ((string)n!["id"]!).StartsWith("npc.v3246", StringComparison.Ordinal));
        RemoveAll(data["dialogues"]!.AsArray(), x => ((string)x!["id"]!).StartsWith("dialogue.v3246", StringComparison.Ordinal));
    }

    public static void WithoutQuetesIn(JsonNode data)
    {
        RemoveAll(data["quests"]!.AsArray(), q => ((string)q!["id"]!).StartsWith("quest.v257.", StringComparison.Ordinal) || ((string)q!["id"]!).StartsWith("quest.v325.", StringComparison.Ordinal)
            || ((string)q!["id"]!).StartsWith("quest.v323.", StringComparison.Ordinal) || ((string)q!["id"]!).StartsWith("quest.v32327.", StringComparison.Ordinal) || ((string)q!["id"]!).StartsWith("quest.v3242.", StringComparison.Ordinal));
        // V3.24.2 : le guetteur de la tour du hameau reste (le chantier le nomme) ; ses répliques « v3242 » partent avec les autres.
        // V3.23 : Mâchefer dans la geôle (PNJ présent sous conditions, histoire en schéma 18) et son dialogue.
        RemoveAll(data["npcs"]!.AsArray(), n => (string)n!["id"]! is "npc.machefer" or "npc.nyx" or "npc.fauconnier" or "npc.meneur_d_ours");   // V3.23.27 : Nyx aussi, présente sous conditions
        RemoveAll(data["dialogues"]!.AsArray(), x => (string)x!["id"]! is "dialogue.machefer" or "dialogue.nyx" or "dialogue.fauconnier" or "dialogue.meneur_d_ours");
        // V3.24.7 : la lune (histoire en schéma 19) : le colporteur de l'Envers reste (son étal le nomme), sans sa présence sous condition de
        // lune (schéma 18 et 19) ; les répliques de la lune partent avec les autres (New).
        foreach (JsonNode? n in data["npcs"]!.AsArray().Where(n => (string)n!["id"]! == "npc.colporteur_envers")) n!.AsObject().Remove("present");
        RemoveAll(data["discoveries"]!.AsArray(), x => ((string)x!["id"]!).StartsWith("discovery.v257.", StringComparison.Ordinal) || ((string)x!["id"]!).StartsWith("discovery.v325.", StringComparison.Ordinal)
            || ((string)x!["id"]!).StartsWith("discovery.v323.", StringComparison.Ordinal) || ((string)x!["id"]!).StartsWith("discovery.v3242.", StringComparison.Ordinal));
        // V3.25.4 : la noce (histoire en schéma 21) : sa fête d'occasion et les journées selon des faits.
        if (data["festivals"] is JsonArray festivals) RemoveAll(festivals, f => f!["occasion"] != null);
        foreach (JsonNode? n in data["npcs"]!.AsArray()) n!.AsObject().Remove("schedules");
        foreach (JsonNode? dialogue in data["dialogues"]!.AsArray())
        {
            RemoveAll(dialogue!["entries"]!.AsArray(), New);
            RemoveAll(dialogue["nodes"]!.AsArray(), n => ((string)n!["id"]!).StartsWith("v257_", StringComparison.Ordinal) || ((string)n!["id"]!).StartsWith("v325", StringComparison.Ordinal)
                || ((string)n!["id"]!).StartsWith("v323_", StringComparison.Ordinal) || ((string)n!["id"]!).StartsWith("v32327_", StringComparison.Ordinal) || ((string)n!["id"]!).StartsWith("v3242_", StringComparison.Ordinal));
            foreach (JsonNode? n in dialogue["nodes"]!.AsArray())
            {
                if (n!["lines"] is JsonArray lines)
                {
                    RemoveAll(lines, New);
                    if (lines.Count == 0) n.AsObject().Remove("lines");
                }
                RemoveAll(n["choices"]!.AsArray(), New);
            }
        }
    }
}
