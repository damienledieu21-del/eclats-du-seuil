using System;
using System.Collections.Generic;
using EdS.Data.Json.Text;
using EdS.Data.Rumors;
using EdS.Data.Validation;

namespace EdS.Data.Json
{
    /// <summary>
    /// V3.30.1 : lecture stricte du catalogue des rumeurs (<c>kind: "rumors"</c>, <c>data/v0/world/rumors.json</c>). La forme seulement (champ
    /// inconnu ou en double, mauvais type, listes bornées avant lecture) ; le reste va au validateur unique <see cref="RumorsValidator"/>. Ses
    /// textes sont à part (<c>texts/rumeurs_fr.json</c>, même forme que les textes du jeu).
    /// </summary>
    public static class RumorsJsonReader
    {
        public static string PathIn(string dataDirectory) => System.IO.Path.Combine(dataDirectory, "world", "rumors.json");

        /// <summary>Les textes des rumeurs, à part de ceux du jeu.</summary>
        public static string TextsPathIn(string dataDirectory, string language = "fr") => StoryJsonReader.TextsPathIn(dataDirectory, "rumeurs_" + language);

        public static RumorsLoadResult ReadFile(string path, RumorsReferences references)
        {
            var report = new ValidationReport();
            return RumorsValidator.Validate(ReadDocument(JsonInput.ReadFile(path, report), report), references, report);
        }

        public static RumorsLoadResult Read(string json, RumorsReferences references)
        {
            var report = new ValidationReport();
            return RumorsValidator.Validate(ReadDocument(JsonInput.Utf8(json, report), report), references, report);
        }

        private static RumorsDocument ReadDocument(byte[]? json, ValidationReport report)
        {
            var document = new RumorsDocument();
            if (json is null) return document;
            JsonHeader header = JsonInput.Parse(json, report, (input, element) =>
            {
                var d = new RumorsData();
                List<T?>? Lines<T>(JsonElement v, string p, int max, Func<JsonElement, string, T?> read) where T : class =>
                    input.ReadLimitedList(v, p, max, n => $"{n} lignes, au plus {max}.", (e, ip) => read(e, ip));
                bool ok = input.ReadFields(element, "$.data", new Dictionary<string, Action<JsonElement, string>>
                {
                    ["relays"] = (v, p) => d.Relays = Lines(v, p, RumorsValidator.MaxRelays, (e, ip) => Relay(input, e, ip)),
                    ["links"] = (v, p) => d.Links = Lines(v, p, RumorsValidator.MaxLinks, (e, ip) => Link(input, e, ip)),
                    ["places"] = (v, p) => d.Places = Lines(v, p, RumorsValidator.MaxPlaces, (e, ip) => Place(input, e, ip)),
                    ["beasts"] = (v, p) => d.Beasts = Lines(v, p, RumorsValidator.MaxBeasts, (e, ip) => Beast(input, e, ip)),
                    ["deeds"] = (v, p) => d.Deeds = Lines(v, p, RumorsValidator.MaxDeeds, (e, ip) => Deed(input, e, ip)),
                    ["leads"] = (v, p) => d.Leads = Lines(v, p, RumorsValidator.MaxLeads, (e, ip) => Lead(input, e, ip)),
                });
                document.Data = ok ? d : null;
            });
            document.SchemaVersion = header.SchemaVersion;
            document.Kind = header.Kind;
            document.ContentVersion = header.ContentVersion;
            return document;
        }

        private static List<string?>? Names(JsonInput input, JsonElement v, string p) =>
            input.ReadLimitedList(v, p, RumorsValidator.MaxNames, n => $"{n} noms, au plus {RumorsValidator.MaxNames}.", (e, ip) => input.Text(e, ip));

        private static RumorRelayData? Relay(JsonInput input, JsonElement element, string path)
        {
            var x = new RumorRelayData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["x"] = (v, p) => x.X = input.Int32(v, p),
                ["z"] = (v, p) => x.Z = input.Int32(v, p),
                ["radius"] = (v, p) => x.Radius = input.Int32(v, p),
                ["temper"] = (v, p) => x.Temper = input.Text(v, p),
                ["interiors"] = (v, p) => x.Interiors = Names(input, v, p),
            }) ? x : null;
        }

        private static RumorLinkData? Link(JsonInput input, JsonElement element, string path)
        {
            var x = new RumorLinkData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["from"] = (v, p) => x.From = input.Text(v, p),
                ["to"] = (v, p) => x.To = input.Text(v, p),
                ["carrier"] = (v, p) => x.Carrier = input.Text(v, p),
                ["temper"] = (v, p) => x.Temper = input.Text(v, p),
                ["leave"] = (v, p) => x.Leave = input.Int32(v, p),
                ["minutes"] = (v, p) => x.Minutes = input.Int32(v, p),
            }) ? x : null;
        }

        private static RumorPlaceData? Place(JsonInput input, JsonElement element, string path)
        {
            var x = new RumorPlaceData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["place"] = (v, p) => x.Place = input.Text(v, p),
                ["mistaken"] = (v, p) => x.Mistaken = input.Boolean(v, p),
            }) ? x : null;
        }

        private static RumorBeastData? Beast(JsonInput input, JsonElement element, string path)
        {
            var x = new RumorBeastData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["species"] = (v, p) => x.Species = Names(input, v, p),
                ["days"] = (v, p) => x.Days = input.Int32(v, p),
            }) ? x : null;
        }

        private static RumorDeedData? Deed(JsonInput input, JsonElement element, string path)
        {
            var x = new RumorDeedData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["id"] = (v, p) => x.Id = input.Text(v, p),
                ["chronicle"] = (v, p) => x.Chronicle = input.Text(v, p),
                ["event"] = (v, p) => x.Event = input.Text(v, p),
                ["outcome"] = (v, p) => x.Outcome = input.Text(v, p),
                ["contest"] = (v, p) => x.Contest = input.Text(v, p),
                ["moment"] = (v, p) => x.Moment = input.Text(v, p),
                ["form"] = (v, p) => x.Form = input.Text(v, p),
                ["truth"] = (v, p) => x.Truth = input.Text(v, p),
                ["x"] = (v, p) => x.X = input.Int32(v, p),
                ["z"] = (v, p) => x.Z = input.Int32(v, p),
                ["days"] = (v, p) => x.Days = input.Int32(v, p),
            }) ? x : null;
        }

        private static RumorLeadData? Lead(JsonInput input, JsonElement element, string path)
        {
            var x = new RumorLeadData();
            return input.ReadFields(element, path, new Dictionary<string, Action<JsonElement, string>>
            {
                ["key"] = (v, p) => x.Key = input.Text(v, p),
                ["place"] = (v, p) => x.Place = input.Text(v, p),
                ["level"] = (v, p) => x.Level = input.Int32(v, p),
                ["from"] = (v, p) => x.From = Names(input, v, p),
                ["facts"] = (v, p) => x.Facts = Names(input, v, p),
                ["passages"] = (v, p) => x.Passages = Names(input, v, p),
            }) ? x : null;
        }
    }
}
