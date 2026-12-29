using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Runtime;
using EdS.World;

namespace EdS.Tools.Saves
{
    /// <summary>
    /// V3.25.4 (« Des noces au Bourg », docs/PLAN_MARIAGE.md) : un lieu d'essai par scène, de l'offre de Dame Brunehilde au dernier mot aux mariés.
    /// Le jour de la noce (<see cref="WeddingStage.Today"/> et <see cref="WeddingStage.Done"/>) est le premier jour sans rien qui gêne, dès celui des autres lieux
    /// (<see cref="WorldSession.OccasionMark"/>) : la sauvegarde retient la demande de la veille. Outil seulement.
    /// </summary>
    public static partial class EssaiSave
    {
        public const string WeddingQuest = "quest.v325.noces_au_bourg", WeddingFeast = "festival.noces_du_bourg", WeddingAccord = WeddingFeast + ".accord";

        public const string WeddingOfferPlace = "noces-offre", WeddingPriestPlace = "noces-anselme", WeddingWitnessPlace = "noces-temoin", WeddingAldricPlace = "noces-aldric",
            WeddingThibautPlace = "noces-thibaut", WeddingProvostPlace = "noces-prevot", WeddingReadyPlace = "noces-pret", WeddingMorningPlace = "noces-matin",
            WeddingVowsPlace = "noces-voeux", WeddingOtherVowsPlace = "noces-voeux-lui", WeddingFeastPlace = "noces-fete", WeddingFarewellPlace = "noces-adieu",
            WeddingRunPlace = "noces-course", WeddingMorrowPlace = "noces-lendemain";   // V3.25.6

        /// <summary>Où en est la noce d'un lieu : l'accord d'Anselme seulement, aujourd'hui (pas encore célébrée), célébrée aujourd'hui, ou célébrée hier (V3.25.6).</summary>
        internal enum WeddingStage { None, Accord, Today, Done, Morrow }

        private const string W = "fact.v325.noces.";

        /// <summary>Places des mariés et des invités, le jour de la noce (données de <c>story.json</c>, vérifiées par les tests).</summary>
        public const double AnselmeX = -1104.4, AnselmeZ = -38.8, MathurinX = -1095.6, MathurinZ = -32.8, GroomX = -1091.6, GroomZ = -39.2;

        internal static WeddingStage WeddingOf(string place) => place switch
        {
            WeddingWitnessPlace or WeddingAldricPlace or WeddingThibautPlace or WeddingProvostPlace or WeddingReadyPlace => WeddingStage.Accord,
            WeddingMorningPlace or WeddingVowsPlace or WeddingOtherVowsPlace or WeddingRunPlace => WeddingStage.Today,
            WeddingFeastPlace or WeddingFarewellPlace => WeddingStage.Done,
            WeddingMorrowPlace => WeddingStage.Morrow,
            _ => WeddingStage.None,
        };

        internal static IEnumerable<EssaiPlace> WeddingPlaces()
        {
            string[] hers = { "fact.v325.brunehilde.d_abord" }, his = { "fact.v325.capitaine.d_abord" };
            string[] thibaut = { W + "temoin.thibaut" }, aldric = { W + "temoin.aldric" };
            string[] hands = { W + "piece_montee.main", W + "alliances.main" };
            string[] extras = { W + "fers", W + "elixirs", W + "poissons", W + "lanternes" };
            EssaiPlace At(string id, string zone, string safe, string label, EssaiTarget target, int minute, string? step, params string[][] facts) =>
                new EssaiPlace(id, zone, safe, label, target, Minute: minute, ActiveQuest: step is null ? null : WeddingQuest, ActiveStep: step,
                    AlsoDone: id == WeddingMorrowPlace ? new[] { ProcesQuest, LetterQuest, WeddingQuest } : new[] { ProcesQuest, LetterQuest }, AlsoFacts: LetterFacts(facts.SelectMany(f => f).ToArray()),
                    Condition: WeddingOf(id) is WeddingStage.Today or WeddingStage.Done ? "le jour de la noce est choisi sans date réelle : si la Nuit Rouge ou sa veille tombe au moment de l'essai, la noce est remise (règle du jeu)" : null);
            string[] over = { "accord", "temoin", "aldric_prevenu", "thibaut_prevenu", "piece_montee", "alliances", "bancs", "annoncees", "maries", "mot.solennel", "adieu" };
            string[] met = { "capitaine", "maitresse_guilde", "pretre", "thibaut", "archer_garde", "habitant", "veuve", "aubergiste", "boulanger", "odile", "maelle", "lison", "intendant_guilde", "archiviste" };
            string town = "place_du_bourg", outside = AdventureSession.ZoneId;
            return new[]
            {
                At(WeddingOfferPlace, "zone.guilde", "salle_commune", "à la Maison de la Guilde, à 19 h 30, devant Dame Brunehilde au coin du feu : elle propose « Des noces au Bourg »",
                    new EssaiTarget("Dame Brunehilde (au coin du feu)", -4.6, 0, 3), 19 * 60 + 30, null, hers),
                At(WeddingPriestPlace, "zone.chapelle", "choeur", "à la chapelle du Bourg, à 10 h, devant frère Anselme : lui demander de les marier",
                    new EssaiTarget("frère Anselme", -2, 4.6, 3), 10 * 60, "anselme", hers),
                At(WeddingWitnessPlace, outside, "place_du_village", "au poste du capitaine, à 10 h : choisir son témoin, Aldric ou Thibaut",
                    new EssaiTarget("capitaine Bérenger", -2, -8, 3), 10 * 60, "temoin", hers),
                At(WeddingAldricPlace, outside, "place_du_village", "au gué, à 10 h, devant Aldric : lui annoncer qu'il est le témoin",
                    new EssaiTarget("Aldric", 1, -3, 3), 10 * 60, "aldric", hers, aldric),
                At(WeddingThibautPlace, outside, "hameau_de_la_carriere", "aux rochers au sud du camp, à 10 h, devant Thibaut : lui demander d'être le témoin",
                    new EssaiTarget("Thibaut (guet)", 118, 56, 3), 10 * 60, "thibaut", hers, thibaut),
                At(WeddingProvostPlace, outside, town, "devant le prévôt du marché, à 9 h 10 : « [Grande commande] » ; deux alliances et deux bancs de ta main au sac, la pièce montée à commander à l'artisan",
                    new EssaiTarget("prévôt du marché", ProvostX, ProvostZ, 3), 9 * 60 + 10, "gateau", hers, thibaut),
                At(WeddingReadyPlace, "zone.chapelle", "choeur", "à la chapelle, à 10 h, devant frère Anselme, tout est prêt : il choisit le jour (il est dans le journal)",
                    new EssaiTarget("frère Anselme", -2, 4.6, 3), 10 * 60, "annoncer", hers, thibaut, hands),
                At(WeddingMorningPlace, outside, town, "le matin des noces, à 11 h, devant frère Anselme, sur le parvis : les invités sont là, la cérémonie commence à 14 h",
                    new EssaiTarget("frère Anselme (parvis)", AnselmeX, AnselmeZ, 3), 11 * 60, "jour", hers, thibaut, hands, extras),
                At(WeddingVowsPlace, outside, town, "le jour des noces, à 14 h 10, devant frère Anselme : la cérémonie ; Thibaut est témoin, alliances et pièce montée de ta main",
                    new EssaiTarget("frère Anselme (parvis)", AnselmeX, AnselmeZ, 3), 14 * 60 + 10, "jour", hers, thibaut, hands, extras),
                At(WeddingOtherVowsPlace, outside, town, "le jour des noces, à 14 h 10, l'autre chemin : la lettre donnée d'abord au capitaine, Aldric est témoin, rien de ta main, aucun embellissement",
                    new EssaiTarget("frère Anselme (parvis)", AnselmeX, AnselmeZ, 3), 14 * 60 + 10, "jour", his, aldric),
                At(WeddingFeastPlace, outside, town, "la fête, à 17 h, devant Mathurin et son tonneau : le toast, la pièce montée (Firmin), le bal (Rosalie), le buffet (Aldric) et tous les invités",
                    new EssaiTarget("Mathurin (tonneau)", MathurinX, MathurinZ, 3), 17 * 60, "fete", hers, thibaut, hands, extras, new[] { W + "mot.drole" }),
                At(WeddingFarewellPlace, outside, town, "la fin de la fête, à 22 h, devant les mariés : le dernier mot (celui de la cérémonie était solennel)",
                    new EssaiTarget("capitaine Bérenger (marié)", GroomX, GroomZ, 3), 22 * 60, "fete", his, aldric, hands, new[] { W + "mot.solennel" }),
                // V3.25.6 : la course héroïque en cours (frère Anselme prévient, et commence quand même) ; le lendemain, à la table des mariés.
                At(WeddingRunPlace, outside, town, "le jour des noces, à 14 h 10, une course héroïque en cours (crypte de la chapelle) : frère Anselme prévient, et la cérémonie peut commencer quand même",
                    new EssaiTarget("frère Anselme (parvis)", AnselmeX, AnselmeZ, 3), 14 * 60 + 10, "jour", hers, thibaut, hands, extras),
                At(WeddingMorrowPlace, "zone.auberge", "coin_du_feu", "le lendemain des noces, à 12 h 40, à l'auberge, devant les mariés qui déjeunent ensemble : le titre et le banc gagnés ; dehors, le banc des noces, les fers de la guilde, la Chronique et les habitants",
                    new EssaiTarget("Dame Brunehilde (à table)", -2, -3.2, 3), 12 * 60 + 40, null, hers, thibaut, hands, extras, over.Select(f => W + f).Concat(met.Select(n => "fact.met." + n)).ToArray()),
            };
        }

        /// <summary>
        /// Les jours retenus par la noce du lieu <paramref name="stage"/>, dans la sauvegarde : l'accord d'Anselme ce jour même ; ou la noce aujourd'hui, au
        /// premier jour où rien ne la gêne (heure du lieu gardée), demandée la veille ou déjà célébrée ; le lendemain (<see cref="WeddingStage.Morrow"/>), un jour de plus. Au lieu <see cref="WeddingRunPlace"/>,
        /// <paramref name="run"/> met une course héroïque en cours.
        /// </summary>
        internal static WorldSave WithWedding(WorldSave saved, WorldSession world, WeddingStage stage, bool run = false)
        {
            SavedCharacter hero = saved.Character ?? throw new InvalidOperationException("Sauvegarde d'essai sans personnage.");
            long today = world.Zone.Time.Day, day = today;
            if (stage != WeddingStage.Accord)
                for (int i = 0; world.OccasionMark(WeddingFeast, day) != OccasionRules.Fair; day++)
                    if (++i > OccasionRules.Horizon) throw new InvalidOperationException("Aucun jour calme pour la noce d'essai.");
            var held = new Dictionary<string, long> { [WeddingAccord] = stage == WeddingStage.Accord ? today : day - 3 };
            if (stage != WeddingStage.Accord) held[WeddingFeast] = stage is WeddingStage.Done or WeddingStage.Morrow ? day : day - 1;
            if (stage == WeddingStage.Morrow) day++;
            if (run) hero = hero.WithHeroic(SavedHeroic.Empty.WithRun(new SavedHeroicRun("chapelle", "sans_soins", 0)));
            long perDay = TickAt(WorldDay + 1, 0) - TickAt(WorldDay, 0);
            return WithTick(new WorldSave(saved.Zone, saved.WorldTick, saved.Sessions, saved.Consumed, hero.WithStory(hero.Story.WithFestivals(held)), saved.Migrated, saved.Sectors, saved.Resume),
                checked(saved.WorldTick + (day - today) * perDay));
        }
    }
}
