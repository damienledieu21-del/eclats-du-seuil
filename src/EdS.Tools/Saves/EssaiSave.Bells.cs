using EdS.Data.Exploration;
using EdS.Data.Saves;
using EdS.Runtime;
using EdS.World;

namespace EdS.Tools.Saves
{
    /// <summary>
    /// V3.24.1 (les sept cloches des Sept Couronnes) : deux lieux d'essai devant la cloche des Vents, au-dessus de la cascade : « cloches »
    /// (aucune cloche sonnée : la première, son son, l'indice, la chanson du colporteur lue) et « cloches-six » (les six autres déjà sonnées :
    /// la septième réveille le Cerf d'Aube et ouvre la salle cachée des hautes pierres).
    /// </summary>
    public static partial class EssaiSave
    {
        public const string BellsPlace = "cloches", BellsSixPlace = "cloches-six";

        /// <summary>La cloche devant laquelle partent les deux lieux : celle des Vents, au-dessus de la chute (dehors, sans gardien ni énigme).</summary>
        public const string BellOfPlaces = "cloche_des_vents";

        /// <summary>Place de la cloche des Vents (donnée de <c>exploration.json</c>), vérifiée par les tests.</summary>
        public const double BellX = 604, BellZ = 1097;

        internal static IEnumerable<EssaiPlace> BellPlaces() => new[]
        {
            new EssaiPlace(BellsPlace, AdventureSession.ZoneId, "pied_de_la_cascade",
                "au-dessus de la cascade, devant la cloche des Vents (aucune cloche sonnée) : F pour la sonner ; la chanson du colporteur (livres) dit où sont les autres",
                new EssaiTarget("cloche des Vents", BellX, BellZ, 3)),
            new EssaiPlace(BellsSixPlace, AdventureSession.ZoneId, "pied_de_la_cascade",
                "au-dessus de la cascade, devant la cloche des Vents, les six autres déjà sonnées : F la sonne, le Cerf d'Aube descend aux hautes pierres (voyage : planque des contrebandiers) et la salle des Sept Couronnes s'ouvre",
                new EssaiTarget("cloche des Vents", BellX, BellZ, 3)),
        };

        /// <summary>La sauvegarde avec toutes les cloches du catalogue sonnées sauf celle du lieu (découvertes faites, sauvegarde v42).</summary>
        internal static WorldSave WithSixBells(WorldSave saved, WorldSession world)
        {
            ExplorationBook book = world.ExplorationBook ?? throw new InvalidOperationException("Aucun catalogue de l'exploration.");
            SavedCharacter hero = saved.Character ?? throw new InvalidOperationException("Sauvegarde d'essai sans personnage.");
            SavedExploration done = hero.Exploration;
            foreach (Bell b in book.Bells)
                if (b.Id != BellOfPlaces) done = done.WithDone(b.Key);
            if (book.BellOf(BellOfPlaces) is null || done.Done.Count(k => k.StartsWith("bell.", StringComparison.Ordinal)) != book.Bells.Count - 1)
                throw new InvalidOperationException("Les cloches du catalogue ne sont pas celles du lieu « cloches-six ».");
            return new WorldSave(saved.Zone, saved.WorldTick, saved.Sessions, saved.Consumed, hero.WithExploration(done), saved.Migrated, saved.Sectors, saved.Resume);
        }
    }
}
