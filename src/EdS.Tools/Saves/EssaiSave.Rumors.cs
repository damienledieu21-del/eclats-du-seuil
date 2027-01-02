using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EdS.Data.Chronicle;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Runtime;
using EdS.World;

namespace EdS.Tools.Saves
{
    /// <summary>
    /// V3.30.1 : lieu d'essai des rumeurs : la place du Bourg, à 19 h 20, quand la terrasse de l'auberge se remplit. Trois exploits de la chronique
    /// y sont datés d'avant-hier (Croc-Gris, Mâchefer livré, le gardien de la cascade) : on en parle déjà de la place aux hautes collines.
    /// </summary>
    public static partial class EssaiSave
    {
        public const string RumorPlace = "rumeurs";

        private static readonly string[] RumorDeeds = { "croc_gris", "machefer_livre", "gardien_de_la_grotte" };

        private static IReadOnlyList<EssaiPlace> RumorPlaces() => new[]
        {
            new EssaiPlace(RumorPlace, AdventureSession.ZoneId, "place_du_bourg", "place du Bourg d'Aube, à 19 h 20 : on parle de toi à la terrasse de l'auberge (trois exploits d'avant-hier) ; « Quoi de neuf ? » chez ceux que tu connais",
                Minute: 19 * 60 + 20),
        };

        /// <summary>La chronique de ce lieu, tenue depuis trois jours : tout ce qui était déjà fait, sans jour, puis les trois exploits d'avant-hier.</summary>
        private static SavedCharacter WithRumors(SavedCharacter hero, Loaded loaded, string? place)
        {
            if (place != RumorPlace) return hero;
            string dataDirectory = Path.GetDirectoryName(Path.GetDirectoryName(loaded.Builds)!)!;   // <données>/builds/bastion.json
            ChronicleBook book = ChronicleJsonReader.ReadFile(ChronicleJsonReader.PathIn(dataDirectory), loaded.Zones, null, loaded.Story).Book ?? throw new InvalidOperationException("Chronique refusée.");
            SavedChronicle done = ChronicleRules.Write(SavedChronicle.Empty, book, WorldDay - 3, f => hero.Story.Facts.Contains(f),
                q => hero.Story.Quests.TryGetValue(q, out QuestProgress? p) && p.IsDone, out _);
            foreach (string id in RumorDeeds) if (!done.Has(id)) throw new InvalidOperationException("Exploit absent de la partie d'essai : " + id);
            return hero.WithChronicle(new SavedChronicle(WorldDay - 3, done.Entries.Where(e => !RumorDeeds.Contains(e.Id))
                .Concat(done.Entries.Where(e => RumorDeeds.Contains(e.Id)).Select(e => new SavedChronicleEntry(e.Id, WorldDay - 2)))));
        }
    }
}
