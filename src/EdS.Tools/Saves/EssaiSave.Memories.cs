using EdS.Data.Exploration;
using EdS.Data.Saves;
using EdS.Runtime;
using EdS.World;

namespace EdS.Tools.Saves
{
    /// <summary>
    /// V3.24.8 (les Échos qui racontent) : deux lieux d'essai : « echos-souvenirs » (au crépuscule, sur la crête des cairns, devant l'Écho
    /// « Les douze » : aucun Écho regardé ; F ouvre la scène, page par page) et « echos-douze » (la nuit, près de l'abbaye, devant la pierre de
    /// la reine, les douze autres Échos déjà regardés : le treizième se montre ; F ouvre « La dernière nuit de la reine », puis Ysarn, aux
    /// hautes pierres, propose la quête « Le nom gratté », et la tombe sans nom se montre aux coteaux).
    /// </summary>
    public static partial class EssaiSave
    {
        public const string MemoriesPlace = "echos-souvenirs", MemoriesTwelvePlace = "echos-douze";

        /// <summary>L'Écho du premier lieu (crête des cairns, au crépuscule) et celui du second (le treizième, la nuit, à la pierre de la reine).</summary>
        public const string MemoryOfPlace = "les_douze", SecretMemory = "la_derniere_nuit";

        /// <summary>Places des deux Échos (données de <c>exploration.json</c>), vérifiées par les tests.</summary>
        public const double MemoryX = 182, MemoryZ = 1226, SecretX = 1775, SecretZ = 103;

        internal static IEnumerable<EssaiPlace> MemoryPlaces() => new[]
        {
            new EssaiPlace(MemoriesPlace, AdventureSession.ZoneId, "pied_de_la_cascade",
                "sur la crête des cairns, au crépuscule (20 h), devant l'Écho « Les douze » (aucun Écho regardé) : F ouvre la scène, F ou Espace passent les pages, Échap referme ; le carnet (L, « Carnet ») compte les Échos et garde le livre des Échos",
                new EssaiTarget("Écho « Les douze »", MemoryX, MemoryZ, 3), Minute: 20 * 60),
            new EssaiPlace(MemoriesTwelvePlace, AdventureSession.ZoneId, "parvis_de_l_abbaye",
                "la nuit (23 h), devant la pierre de la reine, près de l'abbaye, les douze autres Échos déjà regardés : le treizième se montre ; F ouvre « La dernière nuit de la reine » ; ensuite Ysarn (hautes pierres) propose « Le nom gratté » et la tombe sans nom se montre au bout d'un rang des coteaux",
                new EssaiTarget("Écho « La dernière nuit de la reine »", SecretX, SecretZ, 3), Minute: 23 * 60),
        };

        /// <summary>La sauvegarde avec tous les Échos du catalogue regardés sauf le secret (découvertes faites, sauvegarde v47).</summary>
        internal static WorldSave WithTwelveEchoes(WorldSave saved, WorldSession world)
        {
            ExplorationBook book = world.ExplorationBook ?? throw new InvalidOperationException("Aucun catalogue de l'exploration.");
            SavedCharacter hero = saved.Character ?? throw new InvalidOperationException("Sauvegarde d'essai sans personnage.");
            if (!(book.EchoOf(SecretMemory) is EchoMemory secret) || !secret.Secret)
                throw new InvalidOperationException("Le treizième Écho du catalogue n'est pas celui du lieu « echos-douze ».");
            SavedExploration done = hero.Exploration;
            foreach (EchoMemory e in book.Echoes)
                if (!e.Secret) done = done.WithDone(e.Key);
            return new WorldSave(saved.Zone, saved.WorldTick, saved.Sessions, saved.Consumed, hero.WithExploration(done), saved.Migrated, saved.Sectors, saved.Resume);
        }
    }
}
