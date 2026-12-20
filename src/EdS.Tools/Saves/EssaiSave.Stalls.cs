using EdS.Data.Saves;
using EdS.Data.Stalls;
using EdS.Runtime;
using EdS.World;

namespace EdS.Tools.Saves
{
    /// <summary>
    /// V3.24.6 (« une échoppe pour chaque métier ») : le lieu d'essai « etal », devant l'étal de la boulangerie du joueur au marché du Bourg,
    /// à 9 h 10 du monde (marché ouvert) : l'échoppe louée, quatre pains de campagne déjà posés, la réputation de métier à 290 (le palier
    /// « fournier » est à 300 : cinq pièces vendues en personne le passent), des pièces de ta main au sac (pains, croissants, brioches,
    /// miches, et une tarte renversée supérieure signée), deux brioches achetées chez Firmin (elles ne se posent pas : « de ta main : 4 » sur
    /// 6) et la commande « Le pain du hameau » acceptée, prête à livrer.
    /// </summary>
    public static partial class EssaiSave
    {
        public const string StallPlace = "etal";

        /// <summary>L'échoppe du lieu et sa place (données de <c>stalls.json</c>), vérifiées par les tests.</summary>
        public const string StallOfPlace = "boulangerie";

        public const double StallX = -1091.0, StallZ = -24.0;

        /// <summary>Réputation de métier du lieu : dix sous le palier « fournier ».</summary>
        public const int StallReputation = 290;

        /// <summary>Pièces de ta main au sac (sans marque), et pièces déjà posées à l'étal.</summary>
        public static readonly IReadOnlyList<(string Item, int Count)> StallBag = new[]
        {
            ("item.pain_de_campagne", 6), ("item.croissant_au_beurre", 6), ("item.brioche_doree", 4), ("item.miche_de_seigle", 6),
        };

        /// <summary>Brioches achetées chez Firmin, au sac avec celles de ta main : elles ne se posent pas.</summary>
        public const int StallBought = 2;

        public static readonly (string Item, int Count) StallShelf = ("item.pain_de_campagne", 4);

        internal static IEnumerable<EssaiPlace> StallPlaces() => new[]
        {
            new EssaiPlace(StallPlace, AdventureSession.ZoneId, "place_du_bourg",
                "au marché du Bourg, derrière l'étal de ta boulangerie (louée, 4 pains posés, réputation 290 / 300 pour « fournier ») : F ouvre l'échoppe ; "
                + "poser les pièces de ta main, héler les passants, livrer « Le pain du hameau » ; deux brioches achetées au sac ne se posent pas",
                new EssaiTarget("étal de ta boulangerie", StallX, StallZ, 3), Minute: 9 * 60 + 10),
        };

        /// <summary>Étape 1 (aventure vivante) : les pièces de ta main et la pièce achetée au sac.</summary>
        internal static void StockStallBag(WorldSession world)
        {
            foreach ((string item, int count) in StallBag) Need(Refused(world.Inventory.Add(item, count)), "pièce de ta main " + item);
            Need(Refused(world.Inventory.Add(new ItemStack("item.tarte_renversee_aux_pommes", 1, null, ItemQuality.Superior, world.Character.Id))), "tarte signée");
            Need(Refused(world.Inventory.Add("item.brioche_doree", StallBought)), "brioches achetées");
        }

        /// <summary>Étape 1 : jour du monde et clients déjà passés à l'heure du lieu (ils ne repassent pas au chargement).</summary>
        internal static (long Day, int Passed) StallDay(WorldSession world)
        {
            ArtisanStall stall = world.StallsBook?.Stall(StallOfPlace) ?? throw new InvalidOperationException("Aucune boulangerie dans stalls.json.");
            int minute = world.Zone.Time.Minute;
            return (world.WorldDay, world.StallCustomers(stall).Count(c => c.Minute <= minute));
        }

        /// <summary>Étape 2 : la sauvegarde avec la boulangerie louée, ses pains posés, ses pièces de ta main et la commande acceptée (v45).</summary>
        internal static WorldSave WithStall(WorldSave saved, long day, int passed)
        {
            SavedCharacter hero = saved.Character ?? throw new InvalidOperationException("Sauvegarde d'essai sans personnage.");
            var made = StallBag.Select(b => new SavedMade(b.Item, ItemQuality.Normal, b.Count)).ToList();
            var stall = new SavedStall(StallOfPlace, StallReputation, new[] { new SavedStallSlot(StallShelf.Item, ItemQuality.Normal, false, StallShelf.Count) },
                day, passed, 0, 0, 0, false, new SavedStallOrder("pain_du_hameau", day + 2), day);
            return new WorldSave(saved.Zone, saved.WorldTick, saved.Sessions, saved.Consumed, hero.WithStalls(new SavedStalls(made, new[] { stall })),
                saved.Migrated, saved.Sectors, saved.Resume);
        }
    }
}
