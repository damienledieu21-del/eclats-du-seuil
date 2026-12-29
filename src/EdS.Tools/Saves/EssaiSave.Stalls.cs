using EdS.Data.Saves;
using EdS.Data.Stalls;
using EdS.Runtime;
using EdS.World;

namespace EdS.Tools.Saves
{
    /// <summary>
    /// V3.24.6b : un lieu d'essai d'échoppe : l'échoppe louée (<see cref="Stall"/>), sa réputation de métier, les pièces de ta main au sac
    /// (sans marque, comptées), les pièces achetées (elles ne se posent pas), une pièce signée de ta main (ou rien), les pièces déjà posées et
    /// la commande acceptée (ou rien). <see cref="Rented"/> faux : aucune échoppe louée par le lieu (le prévôt).
    /// </summary>
    public sealed record StallEssai(string Place, string Stall, int Reputation, IReadOnlyList<(string Item, int Count)> Bag,
        (string Item, int Count)? Bought, (string Item, ItemQuality Quality)? Signed, (string Item, int Count)? Shelf, string? Order, bool Rented = true)
{
    /// <summary>V3.24.6d : pièces du sac prises aujourd'hui (poissons frais), parmi celles de ta main.</summary>
    public IReadOnlyList<(string Item, int Count)> Fresh { get; init; } = Array.Empty<(string, int)>();

    /// <summary>V3.24.6d : autres échoppes louées (vides), avec leur réputation de métier.</summary>
    public IReadOnlyList<(string Stall, int Reputation)> Others { get; init; } = Array.Empty<(string, int)>();

    /// <summary>V3.24.6d : commande croisée en cours, ou null.</summary>
    public string? Cross { get; init; }
}

    /// <summary>
    /// V3.24.6 (« une échoppe pour chaque métier ») : le lieu d'essai « etal », devant l'étal de la boulangerie du joueur au marché du Bourg,
    /// à 9 h 10 du monde (marché ouvert) : l'échoppe louée, quatre pains de campagne déjà posés, la réputation de métier à 290 (le palier
    /// « fournier » est à 300 : cinq pièces vendues en personne le passent), des pièces de ta main au sac (pains, croissants, brioches,
    /// miches, et une tarte renversée supérieure signée), deux brioches achetées chez Firmin (elles ne se posent pas : « de ta main : 4 » sur
    /// 6) et la commande « Le pain du hameau » acceptée, prête à livrer.
    /// V3.24.6b : les lieux « etal-forge » (la forge-armurerie : fers, pointes de flèche, ferrures, une serpe, deux
    /// pierres à aiguiser achetées, « Pointes pour les archers » à livrer), « etal-officine » (potions, tisanes, fébrifuges, onguents, deux potions
    /// achetées, « La trousse de la garde » à livrer) et « prevot » (devant le prévôt du marché, la boulangerie déjà louée à l'étal par une
    /// partie d'avant lui : on loue les deux autres étals auprès de lui, et il lit son registre).
    /// </summary>
    public static partial class EssaiSave
    {
        public const string StallPlace = "etal";

        /// <summary>L'échoppe du lieu et sa place (données de <c>stalls.json</c>), vérifiées par les tests.</summary>
        public const string StallOfPlace = "boulangerie";

        /// <summary>
        /// V3.24.6b : l'étal de la boulangerie, 6,5 m plus au nord qu'en V3.24.6 (−1 091 ; −24) : Huguet, le garçon d'écurie, se tient à
        /// l'écurie de l'auberge (−1 093,5 ; −24) de 5 h 30 à 21 h, à 2,5 m de l'ancienne place : derrière l'étal, F lui parlait au lieu
        /// d'ouvrir l'échoppe. Plus aucun PNJ à moins de 6 m.
        /// </summary>
        public const double StallX = -1091.5, StallZ = -17.5;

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

        /// <summary>V3.24.6b : lieux d'essai de la forge-armurerie, de l'officine et du prévôt du marché.</summary>
        public const string ForgeStallPlace = "etal-forge", OfficineStallPlace = "etal-officine", ProvostPlace = "prevot";

        /// <summary>V3.24.6b : places des deux étals et du prévôt (données de <c>stalls.json</c> et de l'histoire), vérifiées par les tests.</summary>
        public const double ForgeStallX = -1084.0, ForgeStallZ = -20.0, OfficineStallX = -1110.0, OfficineStallZ = -36.0, ProvostX = -1072.0, ProvostZ = -37.0;

        /// <summary>V3.24.6c : lieux d'essai de la menuiserie et de l'atelier de lapidaire, et la place de leurs étals (au nord du marché, dans le rang des deux autres).</summary>
        public const string JoineryStallPlace = "etal-menuiserie", LapidaryStallPlace = "etal-lapidaire";

        public const double JoineryStallX = -1099.0, JoineryStallZ = -14.5, LapidaryStallX = -1077.0, LapidaryStallZ = -13.5;

        /// <summary>V3.24.6d : lieux d'essai de la poissonnerie, du comptoir de minerai (rue du Marché) et des commandes croisées (devant le prévôt).</summary>
        public const string FishStallPlace = "etal-poissonnerie", OreStallPlace = "etal-comptoir", CrossPlace = "commande-croisee";

        public const double FishStallX = -1064.5, FishStallZ = -40.5, OreStallX = -1055.5, OreStallZ = -40.5;

        /// <summary>Les lieux d'essai d'échoppe (V3.24.6 à V3.24.6d), dans l'ordre.</summary>
        public static readonly IReadOnlyList<StallEssai> StallEssais = new[]
        {
            new StallEssai(StallPlace, StallOfPlace, StallReputation, StallBag, ("item.brioche_doree", StallBought),
                ("item.tarte_renversee_aux_pommes", ItemQuality.Superior), StallShelf, "pain_du_hameau"),
            new StallEssai(ForgeStallPlace, "forge_armurerie", StallReputation,
                new[] { ("item.fer_a_cheval", 4), ("item.pointes_de_fleche", 4), ("item.ferrure", 3), ("item.serpe", 1) },
                ("item.pierre_a_aiguiser", 2), null, ("item.fer_a_cheval", 2), "pointes_des_archers"),
            new StallEssai(OfficineStallPlace, "officine", StallReputation,
                new[] { ("item.potion_de_soin", 4), ("item.tisane_de_sauge", 6), ("item.febrifuge_de_lune", 2), ("item.onguent_des_simples", 3) },
                ("item.potion_de_soin", 2), null, ("item.tisane_de_sauge", 3), "potions_de_la_garde"),
            // V3.24.6c : la menuiserie et l'atelier de lapidaire.
            new StallEssai(JoineryStallPlace, "menuiserie", StallReputation,
                new[] { ("item.caisse_de_marche", 4), ("item.ecuelle_de_bois", 6), ("item.cheval_de_bois", 3), ("item.meuble_chaise", 1) },
                ("item.planche", 3), null, ("item.ecuelle_de_bois", 2), "caisses_de_l_epicerie"),
            new StallEssai(LapidaryStallPlace, "lapidaire", StallReputation,
                new[] { ("item.mortier_de_pierre", 4), ("item.pendentif_de_cristal", 2), ("item.rune_porte_bonheur", 2), ("item.dalle_gravee", 1) },
                ("item.pierre_taillee", 2), null, ("item.mortier_de_pierre", 1), "mortiers_de_l_herboriste"),
            // V3.24.6d : la poissonnerie (des poissons du jour et d'hier) et le comptoir de minerai.
            new StallEssai(FishStallPlace, "poissonnerie", StallReputation,
                new[] { ("item.truite", 5), ("item.gardon", 6), ("item.perche", 3), ("item.poisson_fume", 3) },
                ("item.gardon", 2), null, ("item.perche", 2), "table_de_l_auberge") { Fresh = new[] { ("item.truite", 5), ("item.gardon", 4) } },
            new StallEssai(OreStallPlace, "comptoir", StallReputation,
                new[] { ("item.minerai_de_fer", 10), ("item.lingot_de_fer", 2), ("item.cristal_de_roche", 3), ("item.minerai_de_cuivre", 4) },
                ("item.minerai_d_argent", 2), null, ("item.minerai_de_fer", 5), "outils_des_mineurs"),
            // V3.24.6d : devant le prévôt, les noces du Bourg à livrer (pièce montée, lit, alliances), et tous les métiers au palier maximal sauf
            // la boulangerie, à qui il manque dix points : la livraison donne le titre et l'enseigne de maître artisan.
            new StallEssai(CrossPlace, "boulangerie", 690,
                new[] { ("item.piece_montee", 1), ("item.meuble_lit", 1), ("item.alliance_au_cristal", 2) }, null, null, null, null)
            {
                Cross = "noces_du_bourg",
                Others = new[] { ("forge_armurerie", 700), ("officine", 700), ("menuiserie", 700), ("lapidaire", 700), ("poissonnerie", 700), ("comptoir", 700) },
            },
            // V3.25.4 : la grande commande des noces, aucune échoppe louée : deux pièces de ta main, la troisième à commander à l'artisan.
            new StallEssai(WeddingProvostPlace, "boulangerie", 0, new[] { ("item.alliance_au_cristal", 2), ("item.meuble_banc", 2) }, null, null, null, null, false),
            // Le prévôt : la boulangerie louée à l'étal par une partie d'avant lui (le repli), vide ; les autres étals à louer auprès de lui.
            new StallEssai(ProvostPlace, StallOfPlace, 120, Array.Empty<(string, int)>(), null, null, null, null),
        };

        /// <summary>Le lieu d'essai d'échoppe <paramref name="place"/>, ou null.</summary>
        public static StallEssai? StallEssaiOf(string place) => StallEssais.FirstOrDefault(e => e.Place == place);

        internal static IEnumerable<EssaiPlace> StallPlaces() => new[]
        {
            new EssaiPlace(StallPlace, AdventureSession.ZoneId, "place_du_bourg",
                "au marché du Bourg, derrière l'étal de ta boulangerie (louée, 4 pains posés, réputation 290 / 300 pour « fournier ») : F ouvre l'échoppe ; "
                + "poser les pièces de ta main, héler les passants, livrer « Le pain du hameau » ; deux brioches achetées au sac ne se posent pas",
                new EssaiTarget("étal de ta boulangerie", StallX, StallZ, 3), Minute: 9 * 60 + 10),
            new EssaiPlace(ForgeStallPlace, AdventureSession.ZoneId, "place_du_bourg",
                "au nord du marché du Bourg, derrière l'étal de ta forge-armurerie (louée, 2 fers posés, réputation 290 / 300 pour « forgeron du marché ») : "
                + "F ouvre l'échoppe ; poser fers, pointes, ferrures et la serpe, héler les passants, livrer « Pointes pour "
                + "les archers » ; deux pierres à aiguiser achetées au sac ne se posent pas ; Perrot vend en ton absence",
                new EssaiTarget("étal de ta forge-armurerie", ForgeStallX, ForgeStallZ, 3), Minute: 9 * 60 + 10),
            new EssaiPlace(OfficineStallPlace, AdventureSession.ZoneId, "place_du_bourg",
                "à l'ouest du marché du Bourg, entre l'auberge et la chapelle, derrière l'étal de ton officine (louée, 3 tisanes posées, réputation 290 / 300 "
                + "pour « herboriste du marché ») : F ouvre l'échoppe ; poser potions, tisanes, fébrifuges et onguents, livrer « La trousse de la garde » ; "
                + "deux potions achetées au sac ne se posent pas ; Mélisse vend en ton absence",
                new EssaiTarget("étal de ton officine", OfficineStallX, OfficineStallZ, 3), Minute: 9 * 60 + 10),
            new EssaiPlace(JoineryStallPlace, AdventureSession.ZoneId, "place_du_bourg",
                "au nord du marché du Bourg, derrière l'auberge, derrière l'étal de ta menuiserie (louée, 2 écuelles posées, réputation 290 / 300 pour « menuisier du "
                + "marché ») : F ouvre l'échoppe ; poser caisses, écuelles, chevaux de bois et la chaise, livrer « les caisses de l'épicerie » ; trois planches "
                + "achetées au sac ne se posent pas ; Guillemette vend en ton absence",
                new EssaiTarget("étal de ta menuiserie", JoineryStallX, JoineryStallZ, 3), Minute: 9 * 60 + 10),
            new EssaiPlace(LapidaryStallPlace, AdventureSession.ZoneId, "place_du_bourg",
                "au nord-est du marché du Bourg, derrière l'étal de ton atelier de lapidaire (loué, 1 mortier posé, réputation 290 / 300 pour « lapidaire du marché ») : "
                + "F ouvre l'échoppe ; poser mortiers, pendentifs, runes porte-bonheur et la dalle, livrer « les mortiers de Sauge » ; deux pierres taillées achetées "
                + "au sac ne se posent pas ; Odon vend en ton absence",
                new EssaiTarget("étal de ton atelier de lapidaire", LapidaryStallX, LapidaryStallZ, 3), Minute: 9 * 60 + 10),
            new EssaiPlace(FishStallPlace, AdventureSession.ZoneId, "place_du_bourg",
                "rue du Marché, à l'est de la place, derrière l'étal de ta poissonnerie (louée, 2 perches d'hier posées, réputation 290 / 300 pour « poissonnier du "
                + "marché ») : F ouvre l'échoppe ; les truites et 4 gardons sont du jour (moitié plus chers) ; livrer « la table de l'auberge » ; deux gardons "
                + "d'ailleurs au sac ne se posent pas ; Nicolin vend en ton absence",
                new EssaiTarget("étal de ta poissonnerie", FishStallX, FishStallZ, 3), Minute: 9 * 60 + 10),
            new EssaiPlace(OreStallPlace, AdventureSession.ZoneId, "place_du_bourg",
                "rue du Marché, derrière l'étal de ton comptoir de minerai (loué, 5 minerais posés, réputation 290 / 300 pour « fondeur du marché ») : F ouvre "
                + "l'échoppe ; poser fer, cuivre, cristaux et lingots, livrer « les pics des mineurs » ; deux minerais d'argent trouvés au sac ne se posent pas ; Berthe "
                + "vend en ton absence",
                new EssaiTarget("étal de ton comptoir de minerai", OreStallX, OreStallZ, 3), Minute: 9 * 60 + 10),
            new EssaiPlace(CrossPlace, AdventureSession.ZoneId, "place_du_bourg",
                "devant Maître Eudes, les sept échoppes louées, « les noces du Bourg » en cours et prêtes (pièce montée, lit, deux alliances de ta main) : F lui parle, "
                + "« [Commande croisée] Livrer » : 1 500 cuivre, la boulangerie passe au palier maximal, et avec elle le titre et l'enseigne « Maître artisan des Vallons »",
                new EssaiTarget("prévôt du marché", ProvostX, ProvostZ, 3), Minute: 9 * 60 + 10),
            new EssaiPlace(ProvostPlace, AdventureSession.ZoneId, "place_du_bourg",
                "au bout est du marché du Bourg, à l'entrée de la rue du Marché, devant Maître Eudes, le prévôt du marché : F lui parle ; "
                + "« Louer un étal… » pour les échoppes pas encore louées (200 cuivre chacune), « Mon registre… » pour la boulangerie, déjà louée à l'étal par une partie d'avant lui (le repli) ; "
                + "les paliers et les commis dans son dialogue",
                new EssaiTarget("prévôt du marché", ProvostX, ProvostZ, 3), Minute: 9 * 60 + 10),
        };

        /// <summary>Étape 1 (aventure vivante) : les pièces de ta main, la pièce achetée et la pièce signée au sac.</summary>
        internal static void StockStallBag(WorldSession world, StallEssai essai)
        {
            foreach ((string item, int count) in essai.Bag) Need(Refused(world.Inventory.Add(item, count)), "pièce de ta main " + item);
            if (essai.Signed is (string signed, ItemQuality quality))
                Need(Refused(world.Inventory.Add(new ItemStack(signed, 1, null, quality, world.Character.Id))), "pièce signée " + signed);
            if (essai.Bought is (string bought, int n)) Need(Refused(world.Inventory.Add(bought, n)), "pièces achetées " + bought);
        }

        /// <summary>Étape 1 : jour du monde et clients déjà passés à l'heure du lieu (ils ne repassent pas au chargement).</summary>
        internal static (long Day, int Passed) StallDay(WorldSession world, StallEssai essai)
        {
            ArtisanStall stall = world.StallsBook?.Stall(essai.Stall) ?? throw new InvalidOperationException($"Aucune échoppe « {essai.Stall} » dans stalls.json.");
            int minute = world.Zone.Time.Minute;
            return (world.WorldDay, world.StallCustomers(stall).Count(c => c.Minute <= minute));
        }

        /// <summary>Étape 2 : la sauvegarde avec l'échoppe louée, ses pièces posées, ses pièces de ta main et la commande acceptée (v46).</summary>
        internal static WorldSave WithStall(WorldSave saved, StallEssai essai, long day, int passed)
        {
            SavedCharacter hero = saved.Character ?? throw new InvalidOperationException("Sauvegarde d'essai sans personnage.");
            var made = essai.Bag.Select(b =>
            {
                int fresh = essai.Fresh.Where(f => f.Item == b.Item).Sum(f => f.Count);   // V3.24.6d : les poissons du jour
                return new SavedMade(b.Item, ItemQuality.Normal, b.Count, fresh, fresh > 0 ? day : -1);
            }).ToList();
            // V3.24.6d : les autres échoppes louées (vides, leurs clients d'avant déjà passés) et la commande croisée en cours.
            IEnumerable<SavedStall> others = essai.Others.Select(o => new SavedStall(o.Stall, o.Reputation, Array.Empty<SavedStallSlot>(), day, 0, 0, 0, 0, false));
            SavedCrossOrders? cross = essai.Cross is string id ? new SavedCrossOrders(new SavedStallOrder(id, day + 3), day, 0) : null;
            var shelf = essai.Shelf is (string item, int count) ? new[] { new SavedStallSlot(item, ItemQuality.Normal, false, count) } : Array.Empty<SavedStallSlot>();
            var stall = new SavedStall(essai.Stall, essai.Reputation, shelf, day, passed, 0, 0, 0, false,
                essai.Order is string order ? new SavedStallOrder(order, day + 2) : null, essai.Order is null ? -1 : day);
            return new WorldSave(saved.Zone, saved.WorldTick, saved.Sessions, saved.Consumed,
                hero.WithStalls(new SavedStalls(made, essai.Rented ? new[] { stall }.Concat(others) : others, cross)), saved.Migrated, saved.Sectors, saved.Resume);
        }
    }
}
