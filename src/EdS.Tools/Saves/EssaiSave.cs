using System.Globalization;
using System.Text;
using System.Text.Json;
using EdS.Data;
using EdS.Data.Allies;
using EdS.Data.Characters;
using EdS.Data.Json;
using EdS.Data.Items;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.Data.WorldBosses;
using EdS.Data.Zones;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.World;

namespace EdS.Tools.Saves
{
    /// <summary>
    /// Ce qu'un lieu d'essai donne à voir : son nom, sa place dans la zone (données : PNJ, poste de pêche, enclume, levier, lieu de l'histoire)
    /// et la distance maximale (m) à laquelle le point sûr de départ doit se trouver (3 m : la portée de la parole).
    /// </summary>
    public sealed record EssaiTarget(string What, double X, double Z, double MaxMeters);

    /// <summary>
    /// Lieu de départ d'une sauvegarde d'essai : zone et point sûr où la partie reprend (le jeu ne sauvegarde que le point sûr : la place de
    /// départ est celle du point sûr), ce qu'il y a à essayer à côté (<see cref="Target"/>), l'heure du monde si elle n'est pas celle par défaut
    /// (<see cref="Minute"/>), l'état de Brisecanne (<see cref="WithoutBrisecanne"/>), la condition qui ne tient pas à la sauvegarde
    /// (<see cref="Condition"/>), la quête déjà en cours, à sa première étape et suivie (<see cref="ActiveQuest"/>, V3.23.8), et les quêtes finies
    /// en plus de celles de tous les lieux, avec leurs effets (<see cref="AlsoDone"/>), et les faits de choix qu'elles supposent
    /// (<see cref="AlsoFacts"/>) (V3.23.8, relecture de la PR #379 : le lieu « runes » connaissait le fait du sentier sans la quête qui le pose ; les choix de
    /// dialogue qui posent ces faits sont rejoués avec leurs effets).
    /// </summary>
    public sealed record EssaiPlace(string Id, string Zone, string SafePoint, string Label, EssaiTarget? Target = null, int? Minute = null,
        bool WithoutBrisecanne = false, string? Condition = null, string? RevealFact = null, string? ActiveQuest = null,
        IReadOnlyList<string>? AlsoDone = null, IReadOnlyList<string>? AlsoFacts = null, string? ActiveStep = null, IReadOnlyList<string>? Rebuilt = null);

    /// <summary>Ce que la fabrication d'une sauvegarde d'essai a donné : le texte canonique de la sauvegarde et ce qu'elle contient.</summary>
    public sealed class EssaiSaveResult
    {
        public EssaiSaveResult(string text, WorldSave save, IReadOnlyList<string> summary)
        {
            Text = text;
            Save = save;
            Summary = summary;
        }

        /// <summary>Texte de la sauvegarde, tel que <see cref="SaveJsonReader.Write"/> l'écrit (forme canonique, celle du jeu).</summary>
        public string Text { get; }

        public WorldSave Save { get; }

        /// <summary>Résumé lisible du contenu (niveau, quêtes, compagnons, objets…).</summary>
        public IReadOnlyList<string> Summary { get; }
    }

    /// <summary>
    /// V3.23.2 (demande de Damien du 14 décembre 2026) : <b>sauvegarde d'essai avancée</b>, séparée de la vraie, pour essayer en jeu les
    /// nouveautés des Vallons. Outil seulement : aucune règle ni donnée ne change. La sauvegarde est fabriquée par les vraies API du jeu :
    /// <list type="number">
    /// <item>un personnage de départ (<see cref="PlayerCharacters.Create"/>, <see cref="Inventory.Outfit"/>), avec l'histoire des chapitres
    /// 1 à 4 rejouée depuis l'histoire livrée (quêtes finies, leurs faits, découvertes, confiance), l'expérience du plafond de niveau, la carte
    /// de la Guilde au rang E, les chefs vaincus (faits, clés de victoire, récompenses), les points sûrs découverts et l'heure du monde ;</item>
    /// <item>cette graine est écrite puis <b>chargée dans une vraie aventure</b> (<see cref="AdventureSession.Load(string, string, string)"/>) :
    /// la deuxième place de la troupe s'ouvre (<see cref="WorldSession.OpenSecondCompanionSlot"/>), les compagnons rencontrés rejoignent la troupe
    /// au pas suivant (règle de V3.23), les sacs et l'équipement passent par l'inventaire (<see cref="WorldSession.EquipBag"/>,
    /// <see cref="WorldSession.Equip"/>), les livres sont lus (<see cref="WorldSession.ReadBook"/>), les talents sont choisis à l'éditeur de
    /// talents (<see cref="AdventureSession.SetTalents"/>), les hauts faits se gagnent seuls ;</item>
    /// <item>l'aventure écrit sa sauvegarde (<see cref="AdventureSession.Save"/>) ; un lieu du dehors est rejoint par le voyage
    /// (<see cref="AdventureSession.Travel"/>), un intérieur (arène, crypte) en reprenant à son point sûr, puis la sauvegarde est rechargée
    /// et réécrite par une aventure neuve (elle doit donc être valide pour le vrai lecteur et le vrai chargement).</item>
    /// </list>
    /// Tout est déterministe : aucune horloge, aucun tirage hors des clés du jeu ; deux fabrications donnent le même texte.
    /// </summary>
    public static partial class EssaiSave
    {
        public const string DefaultPlace = "bourg";

        /// <summary>
        /// V3.23.8 (relecture de la PR #379) : le sentier des contrebandiers et les deux quêtes qui l'ouvrent (le déserteur aidé au chapitre 4),
        /// finis pour le lieu « runes » : sa récompense ne se touche plus une seconde fois. Déclaré avant <see cref="Places"/> (ordre
        /// d'initialisation des champs statiques).
        /// </summary>
        public static readonly IReadOnlyList<string> SentierQuests = new[] { "quest.v27.mot_de_passe", "quest.v27.remede_du_camp", "quest.v27.sentier_des_contrebandiers" };

        /// <summary>Lieux de départ possibles (<c>--lieu</c>) ; le premier est celui par défaut.</summary>
        /// <summary>V3.23.21 : le lieu du tableau des mercenaires, où une place de la troupe reste libre pour en engager un.</summary>
        public const string MercenaryPlace = "guilde";

        /// <summary>
        /// V3.23.22 (décision de Damien du 19 décembre 2026, écran « Troupe ») : le lieu de l'écran Troupe : troupe pleine (Gaspard et Cendre
        /// suivent), Brisecanne recruté attend, et le mercenaire <see cref="TroopMercenary"/>, engagé, attend aussi (paie retirée).
        /// </summary>
        public const string TroopPlace = "troupe", TroopMercenary = "companion.aveline";

        public static readonly IReadOnlyList<EssaiPlace> Places = new[]
        {
            new EssaiPlace("bourg", AdventureSession.ZoneId, "place_du_bourg", "place du Bourg d'Aube (Guilde et mercenaires, chapelle et sa crypte, forgeron de la ville)"),
            new EssaiPlace("village", AdventureSession.ZoneId, "place_du_village", "place du village (forge de Maëlle, étang du concours de pêche)"),
            new EssaiPlace("lac", AdventureSession.ZoneId, "pontons_du_lac", "pontons du grand lac (trou dans la glace, l'hiver)"),
            new EssaiPlace("arene", "zone.arene_du_camp", "gradins", "gradins de la Fosse, l'arène du camp"),
            new EssaiPlace("crypte", "zone.crypte_chapelle", "sous_la_dalle", "crypte de la chapelle, sous la dalle"),
            // V3.23.7 (demande de Damien du 15 décembre 2026) : un départ au plus près de chaque chose à essayer, au point sûr le plus proche.
            // V3.23.11 (décision de Damien du 15 décembre 2026, sauvegarde v40) : la sauvegarde garde maintenant une place exacte de reprise :
            // chaque lieu qui a une cible pose le héros à 2 à 3 m d'elle (Approach), face à elle ; le point sûr reste celui où la partie
            // reprend si la place ne va pas ; le jeu réécrit ensuite la place du héros à chaque sauvegarde (décision « Oui, place exacte »).
            new EssaiPlace("guilde", "zone.guilde", "salle_commune", "salle commune de la Maison de la Guilde (Bourg), devant la maîtresse de guilde : tableau des mercenaires",
                new EssaiTarget("maîtresse de guilde", 0, 3.1, 3)),
            new EssaiPlace("troupe", AdventureSession.ZoneId, "place_du_bourg", "place du Bourg d'Aube : troupe pleine (Gaspard et Cendre suivent, 2/2), Brisecanne et Aveline Dorne (mercenaire engagée) attendent : G ouvre la Troupe"),
            // V3.23.8 (essai du 15 décembre 2026) : le procès est déjà accepté auprès du capitaine, à l'étape « geole » : on arrive devant la cage
            // et l'on peut choisir le marché.
            new EssaiPlace("chenil", AdventureSession.ZoneId, "ferme_des_champs", "aux champs, devant le fermier : Brisecanne n'est PAS encore recruté (dressage à son dernier pas : lui parler)",
                new EssaiTarget("fermier", -66, -36, 3), WithoutBrisecanne: true,
                Condition: "le fermier est aux champs de 5 h 30 à 12 h et de 13 h à 19 h (il y est à 5 h 50) ; lui parler (à portée, 3 m) finit le dressage et Brisecanne rejoint la troupe"),
            new EssaiPlace("machefer", AdventureSession.ZoneId, "place_du_village", "devant la cage de Mâchefer (près du poste du capitaine) ; « Le procès de Mâchefer » est en cours, étape « geole » : lui parler (marché)",
                new EssaiTarget("Mâchefer (cage)", -5, -11, 3), ActiveQuest: ProcesQuest),
            new EssaiPlace("glace", AdventureSession.ZoneId, "pontons_du_lac", "sur la glace du grand lac, au trou de pêche (l'hiver)",
                new EssaiTarget("trou dans la glace", 160, -1000, 3),
                Condition: "la glace dépend de la DATE RÉELLE (heure de Paris), pas de la sauvegarde : praticable du 8 décembre à fin février ; hors de ces dates, la place sur la glace ne vaut pas et la partie reprend aux pontons du lac (à 206 m) ; appâts en sac"),
            new EssaiPlace("concours", AdventureSession.ZoneId, "place_du_village", "à l'étang du village, un jour de concours de pêche, concours ouvert : à 2 m du juge",
                new EssaiTarget("juge du concours", -1, -44, 2.25), Minute: 6 * 60 + 10,
                Condition: "jour 13 (concours tous les 7 jours à partir du jour 6), 6 h 10 du monde ; le concours dure de 6 h à 10 h, soit environ 29 min réelles (une minute du monde = 7,5 s)"),
            new EssaiPlace("ponton", AdventureSession.ZoneId, "place_du_village", "à l'étang du village, à 1,5 m du poste de pêche « ponton ouest » : pêcher tout de suite (appâts en sac)",
                new EssaiTarget("poste de pêche ponton ouest", -9, -54, 1.75)),
            new EssaiPlace("forge", "zone.forge", "enclume", "forge couverte de Maëlle, devant l'enclume : améliorer et sertir des gemmes (gemmes en sac)",
                new EssaiTarget("enclume", -0.05, -0.45, 3)),
            new EssaiPlace("runes", AdventureSession.ZoneId, "planque_des_contrebandiers", "dans les hautes pierres, devant Ysarn : graver les runes (runes en sac)",
                new EssaiTarget("Ysarn", 66, 50, 3), RevealFact: "fact.v27.sentier_revele",
                Condition: "ce point sûr est secret : la sauvegarde de ce lieu a fini la quête du sentier des contrebandiers (et les deux qui l'ouvrent), qui le révèle (fact.v27.sentier_revele) ; on grave partout dans les hautes pierres, pas à la forge",
                AlsoDone: SentierQuests),
            new EssaiPlace("cascade", AdventureSession.ZoneId, "pied_de_la_cascade", "devant l'entrée de la grotte de la cascade (donjon) : F pour entrer",
                new EssaiTarget("entrée de la grotte de la cascade", 600, 1076, 3)),
            new EssaiPlace("mine", AdventureSession.ZoneId, "bouche_de_la_mine", "devant l'entrée de la mine de la carrière (donjon) : F pour entrer",
                new EssaiTarget("entrée de la mine de la carrière", 1185, 360, 3)),
            new EssaiPlace("abbaye", AdventureSession.ZoneId, "parvis_de_l_abbaye", "devant l'escalier de la crypte de l'abbaye (donjon) : F pour entrer",
                new EssaiTarget("escalier de la crypte de l'abbaye", 1759, 146, 3)),
            new EssaiPlace("egouts", "zone.egouts_collecteur", "sous_la_bouche_du_marche", "égouts du marché (donjon), devant le levier du piège à fléchettes « fil des contrebandiers »",
                new EssaiTarget("levier du piège « fil des contrebandiers »", -21.5, 2.5, 3)),
            new EssaiPlace("galeries", AdventureSession.ZoneId, "lisiere_des_terres_grises", "devant l'entrée des galeries sous les pierres (donjon du Seuil) : F pour entrer",
                new EssaiTarget("entrée des galeries du Seuil", 1572, -606, 3)),
            new EssaiPlace("noyees", AdventureSession.ZoneId, "pontons_du_lac", "devant l'entrée des grottes noyées du lac (donjon, marée) : F pour entrer",
                new EssaiTarget("entrée des grottes noyées", 420, -846, 3)),
            new EssaiPlace("piege", "zone.mine_cristaux", "pied_des_echelles", "pied des échelles des cristaux (mine), devant le levier du piège à lames « cristaux tranchants »",
                new EssaiTarget("levier du piège « cristaux tranchants »", -3.5, 2.5, 3)),
            new EssaiPlace("enigme", AdventureSession.ZoneId, "camp_de_la_carriere", "aux ruines près du camp de la carrière, devant le premier levier de l'énigme des leviers (« lune »)",
                new EssaiTarget("premier levier de l'énigme (lune)", 20.5, -9, 3)),
            // V3.23.26 (décision de Damien du 19 décembre 2026) : le coffre des bergers, sous la neige d'hiver.
            new EssaiPlace(ShepherdsChestPlace, AdventureSession.ZoneId, "bergerie", "devant le coffre des bergers, près de la bergerie des collines : l'hiver, enfoui sous un dôme de neige ; F le dégage et l'ouvre",
                new EssaiTarget("coffre des bergers", -165, 1070, 3),
                Condition: "le coffre ne se montre et ne s'ouvre que l'HIVER, d'après la DATE RÉELLE (heure de Paris : 1er décembre à fin février) ; hors de l'hiver, rien n'est là (une fois ouvert, c'est un coffre ordinaire, vide)"),
            // V3.24.3 (décision de Damien du 19 décembre 2026, mode photo et cartes postales) : sur le point de vue « L'arbre millénaire »,
            // sans condition de moment, de saison ni de temps, à 18 m d'un point sûr.
            new EssaiPlace("photo", AdventureSession.ZoneId, "arbre_millenaire", "au pied de l'arbre millénaire (forêt des loups profonde), sur son point de vue : F12 (ou l'album, L) ouvre le mode photo ; cadrer l'arbre (au nord) et prendre la photo (Espace) : carte postale à l'album",
                new EssaiTarget("point de vue « L'arbre millénaire »", -843, 770, 3)),
            // V3.24.4 (décision de Damien du 19 décembre 2026, donjons héroïques) : dans la crypte de la chapelle, devant la pierre de l'Héroïque
            // (le sacristain est déjà vaincu dans la sauvegarde d'essai : une course peut partir).
            new EssaiPlace("heroique", "zone.crypte_chapelle", "sous_la_dalle", "crypte de la chapelle, devant la pierre de l'Héroïque (dans l'angle de l'entrée, à 10 m du sceau de l'Érance) : F lance une course héroïque (règle propre « Un seul compagnon » et règle de la semaine, chrono en haut de l'écran) ; F de nouveau l'abandonne",
                new EssaiTarget("pierre de l'Héroïque", -5, -2, 3)),
        }.Concat(ProcesPlaces()).Concat(BellPlaces()).Concat(SouvenirsPlaces()).Concat(MeteoPlaces()).Concat(StallPlaces()).Concat(MoonPlaces()).Concat(MemoryPlaces()).Concat(LetterPlaces()).Concat(RumorPlaces()).Concat(WeddingPlaces()).Concat(DynamicPlaces()).ToList();   // V3.23.14 : étapes du procès, Grand Solitaire, rares nommées ; V3.24.1 : cloches ; V3.24.2 : souvenirs ; V3.24.5 : orage, crue, incendie ; V3.24.6 : l'étal ; V3.24.7 : la Nuit Rouge ; V3.24.8 : Échos-souvenirs

        /// <summary>
        /// V3.23.11 : distances voulues (m, de centre à centre) entre la place de départ et la cible, dans l'ordre d'essai : 2,5 m (puis 2,25,
        /// 2,75, 2 et 3 m) ; le poste de pêche « ponton » à 1,5 m, le juge du concours à 2 m.
        /// </summary>
        public static IReadOnlyList<double> ApproachMeters(EssaiPlace place) => place.Id switch
        {
            _ when place.Id.StartsWith(RarePrefix, StringComparison.Ordinal) => RareMeters,   // V3.23.14 : à 18 m de la rare
            EchoPlace => RareMeters,   // V3.23.26 : à 18 m de l'Écho de la brume
            StormPlace => RareMeters,   // V3.24.5 : à 18 m du Fils de l'Orage
            ShepherdsChestPlace => new[] { 1.5, 1.25, 1.75 },   // V3.23.26 : à portée de F (2 m) du coffre des bergers
            "ponton" => new[] { 1.5, 1.25, 1.75 },
            "concours" => new[] { 2.0, 1.75, 2.25 },
            _ => new[] { 2.5, 2.25, 2.75, 2.0, 3.0 },
        };

        /// <summary>
        /// V3.23.13 : distance (m) de la cible jusqu'où la vue doit être dégagée depuis la place de départ : 1 m (une porte, un levier, une
        /// enclume tiennent souvent à un mur) ; 1,5 m pour Mâchefer, dans la cage de la garde : ses barreaux (obstacles bas, à 1,1 à 1,3 m de lui)
        /// sont entre lui et le héros, qui lui parle depuis dehors.
        /// </summary>
        public static double ApproachView(EssaiPlace place) => place.Id == "machefer" ? 1.5 : 1.0;

        /// <summary>V3.23.11 : instant d'hiver (15 janvier 2027, midi à Paris) où la fabrication juge la place sur la glace (glace praticable).</summary>
        public static readonly long WinterProbe = ParisToUtc(new DateTime(2027, 1, 15, 12, 0, 0));

        /// <summary>V3.23.11 : seize directions (pas de 22,5°), composantes à 4 décimales (virgule fixe), en partant de l'est.</summary>
        internal static IReadOnlyList<(long X, long Z)> Directions()
        {
            long[] cos = { 10000, 9239, 7071, 3827 }, sin = { 0, 3827, 7071, 9239 };   // 0°, 22,5°, 45°, 67,5°
            var list = new List<(long, long)>();
            for (int k = 0; k < 16; k++)
            {
                long c = cos[k % 4], sn = sin[k % 4];
                list.Add((k / 4) switch { 0 => (c, sn), 1 => (-sn, c), 2 => (-c, -sn), _ => (sn, -c) });   // quart de tour par quart de tour
            }
            return list;
        }

        /// <summary>
        /// V3.23.11 : place de départ du lieu <paramref name="where"/> (qui a une cible) : la première, dans l'ordre fixe des distances
        /// (<see cref="ApproachMeters"/>) puis des seize directions (celles du côté du point sûr de reprise d'abord), qui est franchissable telle
        /// quelle au début de la session (<see cref="WorldSession.ResumePlaceFree"/>, passages saisonniers <paramref name="seasonalOpen"/>
        /// compris) et d'où la vue sur la cible est dégagée (aucun obstacle sur le segment jusqu'à 1 m d'elle) ; le regard va vers la cible.
        /// Déterministe (virgule fixe). Aucune place : la fabrication s'arrête.
        /// </summary>
        internal static SavedResumePosition Approach(EssaiPlace where, WorldSave save, ZoneDefinition zone, CharacterProgression progression,
            IEnumerable<string> seasonalOpen, EdS.Data.Dungeons.DungeonBook? dungeons = null)
        {
            EssaiTarget t = where.Target ?? throw new ArgumentException("Lieu sans cible.", nameof(where));
            var target = new GroundVector(Fixed.FromRaw((long)Math.Round(t.X * Fixed.Scale)), Fixed.FromRaw((long)Math.Round(t.Z * Fixed.Scale)));
            SafePoint home = zone.SafePoints.First(p => p.Id == where.SafePoint);
            long hx = checked(home.Position.X.Raw - target.X.Raw), hz = checked(home.Position.Z.Raw - target.Z.Raw);
            var open = new HashSet<string>(save.Consumed.Concat(seasonalOpen), StringComparer.Ordinal);
            var openObstacles = new HashSet<string>(zone.Passages.Where(p => open.Contains(zone.PassageKey(p.Id))).Select(p => p.Obstacle), StringComparer.Ordinal);
            var walls = new ObstacleIndex(zone.Setup.Space!.Obstacles.Where(o => !openObstacles.Contains(o.Id)).Select(o => new ConvexPolygon(o.Points)).ToArray());
            var order = Directions().Select((d, i) => (d, i)).OrderByDescending(x => checked(x.d.X * (hx / 10000) + x.d.Z * (hz / 10000))).ThenBy(x => x.i).Select(x => x.d).ToList();
            foreach (double meters in ApproachMeters(where))
            {
                long m = (long)Math.Round(meters * Fixed.Scale);
                foreach ((long dx, long dz) in order)
                {
                    var at = GroundVector.FromRaw(checked(target.X.Raw + dx * m / Fixed.Scale), checked(target.Z.Raw + dz * m / Fixed.Scale));
                    if (!WorldSession.ResumePlaceFree(save, zone, progression, at, AdventureSession.ZoneId, seasonalOpen, dungeons)) continue;   // hors de l'attention des pièges
                    long stop = m - (long)Math.Round(ApproachView(where) * Fixed.Scale);   // la vue jusqu'à 1 m de la cible (1,5 m : la cage, V3.23.13)
                    if (stop <= 0) continue;
                    var near = GroundVector.FromRaw(checked(at.X.Raw - dx * stop / Fixed.Scale), checked(at.Z.Raw - dz * stop / Fixed.Scale));
                    if (walls.AnyIntersectsSegment(at.X.Raw, at.Z.Raw, near.X.Raw, near.Z.Raw)) continue;
                    return new SavedResumePosition(at, SavedResumePosition.Toward(at, target)!.Value);
                }
            }
            throw new InvalidOperationException($"Aucune place franchissable à {string.Join(", ", ApproachMeters(where))} m de « {t.What} » (lieu « {where.Id} »).");
        }

        /// <summary>Jour du monde de la sauvegarde : un jour de concours de pêche (tous les 7 jours, le 6e), le 2e après le début.</summary>
        public const int WorldDay = 13;

        /// <summary>Heure du monde (minutes) : 5 h 50, dix minutes du monde (75 s) avant l'ouverture du concours du lac (6 h).</summary>
        public const int WorldMinute = 5 * 60 + 50;

        /// <summary>Bourse : de quoi engager les mercenaires, payer les dix épreuves de la Fosse et la forge poussée.</summary>
        public const long Money = 40_000;

        /// <summary>Temps joué par l'aventure pendant la fabrication (compagnons qui rejoignent, hauts faits) : 3 s, soit 60 ticks.</summary>
        public const double SettleSeconds = 3;

        /// <summary>Quête du dressage de Brisecanne et le fait de sa rencontre (lieu « chenil » : à son dernier pas, pas encore finie).</summary>
        public const string DressageQuest = "quest.v323.dressage_de_brisecanne", DressageLastStep = "retour", BrisecanneFact = "fact.v323.compagnon.brisecanne";

        /// <summary>Fait du choix « aider Colin le déserteur » (chapitre 4), qui ouvre la suite des contrebandiers.</summary>
        public const string DeserterHelped = "fact.ch4.deserteur.aide";

        /// <summary>Quête du procès de Mâchefer : en cours, à sa première étape (« geole »), pour le lieu « machefer » (V3.23.8).</summary>
        public const string ProcesQuest = "quest.v323.proces_de_machefer";

        /// <summary>
        /// Quêtes finies : le parcours des chapitres 1 à 4 (quêtes principales et toutes leurs quêtes secondaires : V3.23.8, essai du 15 décembre
        /// 2026, la tour silencieuse et les autres manquaient, et le capitaine offrait encore la tour de guet), et les quêtes qui ouvrent ce qu'il
        /// y a à essayer. Les quêtes des suites (V2.57, V2.7, V3.20…) ne sont pas finies : elles restent à essayer.
        /// </summary>
        public static readonly IReadOnlyList<string> DoneQuests = new[]
        {
            "quest.reveil", "quest.traces_sous_le_moulin", "quest.bourg_d_aube", "quest.champs_et_hameau", "quest.tour_et_camp",
            // Chapitre 1.
            "quest.chat_de_rosalie", "quest.puits_du_moulin", "quest.garde_de_nuit", "quest.pain_du_matin", "quest.ferrure_de_rechange", "quest.premier_contrat",
            "quest.peaux_pour_l_auberge", "quest.bete_blanche", "quest.registres_de_l_archiviste", "quest.fleches_perdues", "quest.champignons_de_sauge",
            // Chapitre 2.
            "quest.apprentie_de_maelle", "quest.dette_a_l_auberge", "quest.cloches_de_la_chapelle", "quest.derniere_lanterne", "quest.puits_qui_murmure",
            "quest.herbes_pour_la_chapelle",
            // Chapitre 3.
            "quest.sangliers_des_champs", "quest.lettre_au_fond_du_lac", "quest.vergers_pilles", "quest.potions_du_hameau", "quest.pont_des_vallons",
            // Chapitre 4.
            "quest.tour_silencieuse", "quest.deserteur", "quest.prime_du_borgne", "quest.marchand_qui_en_savait_trop",
            // Ce qu'il y a à essayer.
            "quest.passages_de_la_vallee", "quest.le_cheval_de_la_ferme", "quest.epreuve_rang_f", "quest.epreuve_rang_e",
            DressageQuest, "quest.v323.le_louveteau", "quest.compagnons.lien_au_feu",
        };

        /// <summary>
        /// Faits des dialogues et des chefs que les quêtes finies supposent : Mâchefer livré au capitaine (ouvre « Le procès de Mâchefer »), les
        /// trois rencontres des compagnons (V3.23), le premier recrutement, les chefs vaincus (Croc-Gris, chef des bandits : ouvre la Fosse ;
        /// le sacristain de la crypte de la chapelle et le gardien de la grotte : leur réveil renforcé « Érance » peut s'éveiller).
        /// </summary>
        public static readonly IReadOnlyList<string> ExtraFacts = new[]
        {
            "fact.ch4.chef.livre", "fact.ch4.chef.decide", "fact.ch4.capitaine.chef",
            // V3.23.8 (revue Codex de la PR #382) : le déserteur fini suppose un choix ; « aidé » (confiance d'Aubine +1, bandits +50, rejoués
            // avec le choix) garde jouable la suite des contrebandiers (mot de passe, remède, sentier), qui reste à essayer.
            DeserterHelped, "fact.ch4.deserteur.decide",
            // V3.23.8 (revue Codex de la PR #382) : de même, chaque quête finie dont un choix de dialogue pose l'objectif a son choix
            // (test V3238ProcesEssaiTests.Chaque_quete_finie_a_le_choix_qui_pose_son_objectif) : Aldric gardé secret (Aldric +1),
            // la lettre de Guérin gardée (elle reste au sac : la montrer à Albe reste à jouer), le carnet de Renart caché chez Josse.
            "fact.ch1.aldric.secret", "fact.ch3.lettre.gardee", "fact.ch4.carnet.cache",
            "fact.met.capitaine", "fact.met.thibaut", "fact.met.doyen", "fact.met.maelle",
            StoryValidator.CompanionRecruitedFact,
            "fact.v323.compagnon.gaspard", "fact.v323.compagnon.cendre", BrisecanneFact,
            "fact.croc_gris.vaincu", "fact.chef_des_bandits.vaincu", "fact.sacristain.apaise", "fact.gardien_de_la_grotte.vaincu",
        };

        /// <summary>Chefs vaincus : zone, chef (clé de victoire au registre, récompenses de la première victoire données).</summary>
        public static readonly IReadOnlyList<(string Zone, string Chief)> BeatenChiefs = new[]
        {
            (AdventureSession.ZoneId, "croc_gris"), (AdventureSession.ZoneId, "chef_des_bandits"),
            ("zone.crypte_chapelle", "sacristain"), ("zone.grotte_cascade", "gardien_de_la_grotte"),
        };

        /// <summary>Quêtes finies du lieu : sans le dressage de Brisecanne pour le lieu « chenil ».</summary>
        internal static IReadOnlyList<string> DoneFor(bool withoutBrisecanne, IReadOnlyList<string>? alsoDone = null) =>
            (withoutBrisecanne ? DoneQuests.Where(q => q != DressageQuest) : DoneQuests).Concat(alsoDone ?? Array.Empty<string>()).ToList();

        /// <summary>Faits supposés du lieu : sans la rencontre de Brisecanne pour le lieu « chenil ».</summary>
        internal static IReadOnlyList<string> FactsFor(bool withoutBrisecanne) => withoutBrisecanne ? ExtraFacts.Where(f => f != BrisecanneFact).ToList() : ExtraFacts;

        /// <summary>Passages ouverts par un dialogue (le raccourci du moulin, chez Maëlle) : les autres suivent les quêtes finies.</summary>
        public static readonly IReadOnlyList<string> OpenedPassages = new[] { "moulin" };

        /// <summary>Sacs portés, les quatre places de sac (48 places en plus des 24 du sac de base ; avec les récompenses des quêtes des chapitres 1 à 4, sept restent libres pour les butins, V3.23.8).</summary>
        public static readonly IReadOnlyList<string> Bags = new[] { "item.sac_du_guetteur", "item.sac_de_cuir_rivete", "item.besace_de_toile", "item.sac_des_profondeurs" };

        /// <summary>
        /// Équipement porté, par place : pièces « très rares » de niveau 14 à 20 (sans l'arme légendaire Veille-Aube ni les récompenses de la
        /// Fosse, laissées à gagner). L'arme est déjà poussée (+7, un grenat taillé, une rune d'aube) pour essayer tout de suite les paliers
        /// risqués (+8 à +10) ; le reste est à +0, à améliorer.
        /// </summary>
        public static readonly IReadOnlyList<(string Slot, ItemStack Stack)> Worn = new[]
        {
            ("weapon", new ItemStack("item.lame_de_la_tour", 1, upgrade: 7, gems: new[] { "item.grenat_taille" }, rune: "item.rune_d_aube")),
            ("shield", new ItemStack("item.pavois_des_hautes_pierres", 1)),
            ("head", new ItemStack("item.heaume_de_la_tour", 1)),
            ("shoulders", new ItemStack("item.mantelet_du_capitaine", 1)),
            ("cloak", new ItemStack("item.cape_du_seuil", 1)),
            ("chest", new ItemStack("item.plastron_de_la_tour", 1)),
            ("bracers", new ItemStack("item.brassards_de_garde", 1)),
            ("hands", new ItemStack("item.gantelets_de_la_tour", 1)),
            ("belt", new ItemStack("item.ceinture_du_capitaine", 1)),
            ("legs", new ItemStack("item.cuissards_de_la_tour", 1)),
            ("feet", new ItemStack("item.solerets_de_fer", 1)),
            ("neck", new ItemStack("item.medaillon_du_capitaine", 1)),
            ("ring_1", new ItemStack("item.anneau_du_seuil", 1)),
            ("ring_2", new ItemStack("item.chevaliere_du_bourg", 1)),
            ("relic_1", new ItemStack("item.relique_de_l_ordre", 1)),
            ("relic_2", new ItemStack("item.dent_de_loup", 1)),
            ("tool", new ItemStack("item.marteau_de_forge", 1)),
        };

        /// <summary>Le sac : matériaux de forge, pierres, runes, 2 Éclats d'Érance, appâts, potions, bonus, bois pour les réparations.</summary>
        public static readonly IReadOnlyList<(string Item, int Count)> Bag = new[]
        {
            ("item.eclat_d_erance", 2),
            ("item.ver_de_terre", 40), ("item.mouche_de_mai", 30),
            ("item.potion_de_soin", 5), ("item.potion_de_soin", 5), ("item.remede_de_l_aube", 3),
            ("item.pierre_a_aiguiser", 5), ("item.elixir_de_vigueur", 5), ("item.elixir_de_garde", 5),
            ("item.minerai_de_fer", 50), ("item.ferrure", 5), ("item.ferrure", 5), ("item.flux_de_forge", 12),
            ("item.aile_de_chauve_souris", 10), ("item.pince_de_crabe", 10), ("item.glande_de_crapaud", 10), ("item.peau_de_salamandre", 10),
            ("item.acier_d_aube", 10), ("item.griffe_d_ours", 10), ("item.eclat_de_seuil", 20), ("item.braise_du_seuil", 6),
            ("item.grenat_taille", 3), ("item.jaspe_taille", 3), ("item.hematite_taillee", 3), ("item.saphir_du_lac_taille", 2),
            ("item.ambre_taille", 2), ("item.perle_de_brume_polie", 2), ("item.grenat_brut", 3), ("item.hematite_brute", 3),
            ("item.rune_du_rempart", 1), ("item.rune_de_seve", 1), ("item.rune_du_souffle", 1), ("item.rune_du_marteau", 1),
            ("item.rune_d_echo", 1), ("item.rune_de_braise", 1),
            ("item.planche", 12), ("item.bois", 8),
        };

        /// <summary>Bestiaire : créatures déjà vaincues pendant les chapitres 1 à 4 (victoires par espèce) ; les hauts faits suivent seuls.</summary>
        public static readonly IReadOnlyList<KeyValuePair<string, long>> Bestiary = new[]
        {
            new KeyValuePair<string, long>("species.loup", 64), new KeyValuePair<string, long>("species.sanglier", 27),
            new KeyValuePair<string, long>("species.ours", 6), new KeyValuePair<string, long>("species.bandit", 41),
            new KeyValuePair<string, long>("species.archer_bandit", 18), new KeyValuePair<string, long>("species.bandit_brute", 7),
            new KeyValuePair<string, long>("species.rodeur", 9), new KeyValuePair<string, long>("species.echo", 14),
            new KeyValuePair<string, long>("species.loup_echo", 8), new KeyValuePair<string, long>("species.chauve_souris", 22),
            new KeyValuePair<string, long>("species.rat", 15), new KeyValuePair<string, long>("species.rat_geant", 4),
            new KeyValuePair<string, long>("species.moine_echo", 11), new KeyValuePair<string, long>("species.gisant", 5),
        };

        /// <summary>Carte de la Guilde : rang E (Lame), les deux épreuves faites ; tous les mercenaires s'engagent (rangs G, F, E).</summary>
        public static SavedGuildCard GuildCard() => new SavedGuildCard("e", 460, 14,
            new[] { "title.guilde.recrue", "title.guilde.eclaireur", "title.guilde.lame" }, "title.guilde.lame");

        /// <summary>Tick du monde du jour <paramref name="day"/> à la minute <paramref name="minute"/> (horloge du jeu, 3 h par jour).</summary>
        public static long TickAt(int day, int minute)
        {
            var clock = new WorldClock(50);
            long minutes = checked((long)day * WorldClock.MinutesPerDay + minute - clock.StartMinute);
            if (minutes < 0) throw new ArgumentOutOfRangeException(nameof(minute), "Avant le début du monde.");
            long ms = checked(minutes * clock.DayLengthMs / WorldClock.MinutesPerDay);
            if (ms % clock.TickMilliseconds != 0) throw new ArgumentException("Minute hors de la grille des ticks.");
            return ms / clock.TickMilliseconds;
        }

        public static EssaiPlace PlaceOf(string id) =>
            Places.FirstOrDefault(p => p.Id == id) ?? throw new ArgumentException($"Lieu « {id} » inconnu (lieux : {string.Join(", ", Places.Select(p => p.Id))}).", nameof(id));

        /// <summary>Fabrique la sauvegarde d'essai (dossiers <c>data/v0</c> et <c>scenarios</c>), au lieu <paramref name="place"/>.</summary>
        /// <param name="nowUtcSeconds">V3.23.11 : instant réel (UTC) pour le résumé seulement (la glace est-elle praticable aujourd'hui ?) ;
        /// le texte de la sauvegarde n'en dépend pas.</param>
        public static EssaiSaveResult Build(string dataDirectory, string scenariosDirectory, string place = DefaultPlace, long? nowUtcSeconds = null)
        {
            EssaiPlace where = PlaceOf(place);
            // V3.23.21 (essai du 19 décembre 2026 : « --lieu rare-heraut_sans_visage » refusé, « il manque le fait fact.chef.vaincu ») : le lieu
            // d'une rare nommée pose lui-même les faits qu'elle demande (rejoués avec les choix de dialogue qui les posent) ; seule la saison
            // réelle, qui ne tient pas à la sauvegarde, peut encore refuser.
            if (where.Id.StartsWith(RarePrefix, StringComparison.Ordinal))
                where = where with { AlsoFacts = (where.AlsoFacts ?? Array.Empty<string>()).Concat(RareFacts(dataDirectory, where.Id.Substring(RarePrefix.Length))).Distinct(StringComparer.Ordinal).ToList() };
            string work = Path.Combine(Path.GetTempPath(), "eds-essai-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            try
            {
                Loaded loaded = Loaded.From(dataDirectory, scenariosDirectory);
                string seedPath = Path.Combine(work, "graine.json");
                File.WriteAllText(seedPath, SaveJsonReader.Write(Seed(loaded, where)), new UTF8Encoding(false));

                // 1. La graine dans une vraie aventure, au Bourg.
                AdventureSession adventure = AdventureSession.Load(dataDirectory, scenariosDirectory, seedPath);
                WorldSession world = adventure.World;
                CompanionCatalog companions = world.CompanionCatalog ?? throw new InvalidOperationException("Aucun catalogue des compagnons.");
                Need(world.OpenSecondCompanionSlot(companions), "deuxième place de la troupe");
                adventure.Advance(1);   // le personnage entre dans la session au premier tick (avant, il est « absent » pour l'équipement)
                if (world.GearCombatHolder is string holder) throw new InvalidOperationException("Personnage tenu en combat : " + holder);
                Outfit(world, loaded.Items);
                foreach (string book in BooksOf(loaded))
                {
                    Need(Refused(world.Inventory.Add(book, 1)), "livre " + book);
                    CollectionRefusal read = world.ReadBook(book);
                    if (read != CollectionRefusal.None) throw new InvalidOperationException($"Livre {book} non lu : {read}.");
                }
                GiveQuestItems(world, loaded.Story, where.WithoutBrisecanne, where.AlsoDone, where.ActiveQuest, where.ActiveStep);
                Need(SpendTalents(adventure, loaded), "talents");
                adventure.Advance(SettleSeconds - 1);   // les compagnons rencontrés rejoignent la troupe ; hauts faits et trophées
                foreach ((string companion, string meetingFact) in WorldSession.Meetings)
                {
                    // V3.23.27 : seuls les compagnons dont la partie d'essai a le fait de la rencontre (Gaspard, Cendre, Brisecanne) ; Albe,
                    // Renart et Nyx restent à rencontrer dans les Vallons.
                    if (!ExtraFacts.Contains(meetingFact)) continue;
                    if (where.WithoutBrisecanne && companion == "companion.brisecanne")
                    {
                        if (world.Companions.Find(companion) != null) throw new InvalidOperationException("Brisecanne a rejoint la troupe : le lieu « chenil » le veut pas encore recruté.");
                        continue;
                    }
                    if (world.Companions.Find(companion) is null) throw new InvalidOperationException($"Le compagnon {companion} n'a pas rejoint la troupe.");
                }
                (long Day, int Passed) stallDay = default;
                if (StallEssaiOf(where.Id) is StallEssai stallEssai)
                {
                    // V3.24.6 : les pièces de ta main (et deux brioches achetées) au sac ; le jour et les clients déjà passés à l'heure du lieu.
                    // V3.24.6b : de même à la forge-armurerie et à l'officine ; devant le prévôt, la boulangerie louée (repli d'une partie d'avant).
                    StockStallBag(world, stallEssai);
                    stallDay = StallDay(world, stallEssai);
                }
                if (where.Id == TroopPlace)
                {
                    // V3.23.22 : un mercenaire engagé par les règles (rang de Guilde, paie retirée) ; les places sont prises : il attend.
                    Need(world.RecruitCompanion(companions, TroopMercenary, available: false), "mercenaire " + TroopMercenary);
                    if (world.Companions.Active.Contains(TroopMercenary)) throw new InvalidOperationException("Le mercenaire du lieu « troupe » tient une place.");
                }
                adventure.Save();

                // V3.23.14 : lieux calculés à la fabrication : le Grand Solitaire (heure réelle) et les rares nommées.
                SolitairePlan? solitaire = null;
                RarePlan? rarePlan = null;
                EchoPlan? echoPlan = null;   // V3.23.26
                if (IsDynamic(where.Id))
                {
                    long realNow = nowUtcSeconds ?? throw new ArgumentException($"Le lieu « {where.Id} » demande l'heure réelle de la fabrication.", nameof(nowUtcSeconds));
                    ZoneDefinition vallons = loaded.Zones[0];
                    WorldSave seed = Read(seedPath);
                    if (where.Id == SolitairePlace)
                    {
                        WorldBossDefinition boss = world.WorldBosses?.Bosses.FirstOrDefault() ?? throw new InvalidOperationException("Aucun boss du monde dans les données.");
                        solitaire = PlanSolitaire(boss, checked(realNow * 1000));
                        where = where with
                        {
                            SafePoint = NearestSafePoint(vallons, seed, solitaire.Target),
                            Target = new EssaiTarget(solitaire.Signs ? "point d'émergence du Grand Solitaire (" + solitaire.Site + ")" : "le Grand Solitaire",
                                solitaire.Target.X.Raw / 1e4, solitaire.Target.Z.Raw / 1e4, 30),
                        };
                    }
                    else if (where.Id == EchoPlace)
                    {
                        // V3.23.26 : un matin de brume où un Écho de la brume vient, à la saison réelle de la fabrication.
                        echoPlan = PlanEcho(world.Seasons, vallons, realNow);
                        where = where with
                        {
                            SafePoint = NearestSafePoint(vallons, seed, echoPlan.Target),
                            Target = new EssaiTarget("Écho de la brume (" + echoPlan.Creature + ")", echoPlan.Target.X.Raw / 1e4, echoPlan.Target.Z.Raw / 1e4, 30),
                        };
                    }
                    else
                    {
                        rarePlan = PlanRare(where.Id == StormPlace ? StormRare : where.Id.Substring(RarePrefix.Length), world.RaresBook ?? throw new InvalidOperationException("Aucune rare nommée dans les données."),
                            loaded.Zones, world, realNow);
                        where = where with
                        {
                            Zone = rarePlan.Zone.Id,
                            SafePoint = rarePlan.Zone.Id == AdventureSession.ZoneId ? NearestSafePoint(vallons, seed, rarePlan.Target) : rarePlan.SafePoint,
                            Target = new EssaiTarget(adventure.Text(rarePlan.Rare.Name) + " (" + rarePlan.Rare.Creature + ")", rarePlan.Target.X.Raw / 1e4, rarePlan.Target.Z.Raw / 1e4, 30),
                        };
                    }
                }

                // V3.24.5 : la crue et l'incendie : le jour et l'heure du monde où ils ont lieu (date de printemps ou d'été pour les juger).
                MeteoPlan? meteoPlan = where.Id == FloodPlace ? PlanFlood(world.Seasons) : where.Id == FirePlace ? PlanFire(loaded.Zones[0]) : null;

                // 2. Le lieu de départ : voyage pour un lieu du dehors, point sûr de l'intérieur sinon.
                string savePath = Path.Combine(work, "essai.json");
                if (where.Zone == AdventureSession.ZoneId && where.SafePoint != "place_du_bourg")
                {
                    TravelRefusal travel = adventure.Travel(where.Zone, where.SafePoint);
                    if (travel != TravelRefusal.None) throw new InvalidOperationException($"Voyage vers {where.SafePoint} refusé : {travel}.");
                    adventure.Save();
                }
                WorldSave saved = Read(seedPath);   // l'aventure écrit là où elle a été chargée
                if (where.Id == MercenaryPlace)
                {
                    // V3.23.21 (essai du 19 décembre 2026 : « Engager » au tableau de la Guilde, Gaspard et Cendre tenaient les deux places) :
                    // au lieu des mercenaires, une place reste libre pour en engager un ; le dernier actif attend dans la troupe (toujours recruté).
                    SavedCharacter hero = saved.Character ?? throw new InvalidOperationException("Sauvegarde d'essai sans personnage.");
                    SavedCompanions troop = hero.Companions;
                    if (troop.Active.Count >= troop.Slots && troop.Active.Count > 0)
                        saved = new WorldSave(saved.Zone, saved.WorldTick, saved.Sessions, saved.Consumed,
                            hero.WithCompanions(new SavedCompanions(troop.Slots, troop.Recruited, troop.Active.Take(troop.Slots - 1), troop.Former)),
                            saved.Migrated, saved.Sectors, saved.Resume);
                }
                if (where.Id == BellsSixPlace) saved = WithSixBells(saved, world);   // V3.24.1 : six cloches sonnées, la septième devant soi
                if (where.Id == MemoriesTwelvePlace) saved = WithTwelveEchoes(saved, world);   // V3.24.8 : les douze Échos regardés, le treizième devant soi
                if (StallEssaiOf(where.Id) is StallEssai stallSaved) saved = WithStall(saved, stallSaved, stallDay.Day, stallDay.Passed);   // V3.24.6 : la boulangerie louée, garnie, une commande ; V3.24.6b : forge, officine, prévôt
                if (where.Zone != AdventureSession.ZoneId)
                    saved = new WorldSave(where.Zone, saved.WorldTick, saved.Sessions, saved.Consumed, saved.Character, false, saved.Sectors,
                        new SavedResume(where.SafePoint));
                if (rarePlan != null) saved = WithTick(saved, rarePlan.Tick);   // V3.23.14 : le moment du monde où la rare vient
                if (echoPlan != null) saved = WithTick(saved, echoPlan.Tick);   // V3.23.26 : le matin de brume où l'Écho vient
                if (WeddingOf(where.Id) is var stage && stage != WeddingStage.None) saved = WithWedding(saved, world, stage, where.Id == WeddingRunPlace);   // V3.25.4 : les jours retenus par la noce
                if (meteoPlan != null) saved = WithTick(saved, meteoPlan.Tick);   // V3.24.5 : le jour de crue, ou trois minutes avant le feu
                File.WriteAllText(savePath, SaveJsonReader.Write(saved), new UTF8Encoding(false));

                // 3. Rechargée et réécrite par une aventure neuve (vrai lecteur, vrai chargement, point sûr pris).
                AdventureSession again = AdventureSession.Load(dataDirectory, scenariosDirectory, savePath);
                if (again.World.Definition?.Id != where.Zone) throw new InvalidOperationException($"La partie reprend dans {again.World.Definition?.Id}, pas dans {where.Zone}.");
                again.Save();
                WorldSave final = Read(savePath);
                ZoneDefinition zone = loaded.Zones.First(z => z.Id == where.Zone);
                // V3.23.11 (sauvegarde v40) : la place exacte à 1,5 à 3 m de la cible (ApproachMeters), face à elle, choisie par l'outil.
                IReadOnlyList<string> seasonal = where.Id == "glace" ? WorldSession.SeasonalOpenKeys(zone, again.World.Seasons, WinterProbe) : Array.Empty<string>();
                if (where.Id == "glace" && seasonal.Count == 0) throw new InvalidOperationException("La glace du lac n'est pas un passage saisonnier ouvert l'hiver.");
                SavedResumePosition? spot;
                if (solitaire != null)
                {
                    // V3.23.14 : places autour du Grand Solitaire qui ne changent pas sa venue ; puis, d'après une partie chargée à la première,
                    // la première loin des créatures hostiles (pas de combat avec elles au départ, si possible).
                    List<SavedResumePosition> spots = SolitaireSpots(solitaire, where.SafePoint, final, zone, loaded.Progression, again.World.DungeonBook);
                    File.WriteAllText(savePath, SaveJsonReader.Write(final.WithResume(final.Resume!.WithPosition(spots[0]))), new UTF8Encoding(false));
                    AdventureSession probe = AdventureSession.LoadAt(dataDirectory, scenariosDirectory, savePath, nowUtcSeconds!.Value);
                    probe.Advance(1);
                    spot = AwayFromCreatures(spots, Hostiles(probe));
                }
                else spot = where.Target is null ? null : Approach(where, final, zone, loaded.Progression, seasonal, again.World.DungeonBook);
                // V3.23.11 (décision « Oui, place exacte ») : le jeu écrit aussi sa place ; un lieu sans cible part de son point sûr (place retirée).
                final = final.WithResume(final.Resume!.WithPosition(spot));
                string text = SaveJsonReader.Write(final);
                File.WriteAllText(savePath, text, new UTF8Encoding(false));
                // Rechargée telle qu'écrite : à la place exacte (la glace : un jour d'hiver), sinon exactement au point sûr du lieu (V3.23.7).
                AdventureSession check = where.Id == "glace" ? AdventureSession.LoadAt(dataDirectory, scenariosDirectory, savePath, WinterProbe)
                    : where.Id == FloodPlace ? AdventureSession.LoadAt(dataDirectory, scenariosDirectory, savePath, SpringProbe)   // V3.24.5
                    : where.Id == FirePlace ? AdventureSession.LoadAt(dataDirectory, scenariosDirectory, savePath, SummerProbe)
                    : IsDynamic(where.Id) ? AdventureSession.LoadAt(dataDirectory, scenariosDirectory, savePath, nowUtcSeconds!.Value)
                    : AdventureSession.Load(dataDirectory, scenariosDirectory, savePath);
                if (check.World.LastSafePoint != where.SafePoint)
                    throw new InvalidOperationException($"La partie reprend au point sûr {check.World.LastSafePoint}, pas à {where.SafePoint}.");
                if (spot != null && !Equals(check.ResumedAtPlace, spot.Facing))
                    throw new InvalidOperationException($"La place {spot} de « {where.Id} » n'est pas prise au chargement.");
                if (spot is null)
                {
                    (string? arrivedAt, GroundVector? moved) = WorldSession.ResumeArrival(final, zone, loaded.Progression, loaded.Story, AdventureSession.ZoneId);
                    if (arrivedAt != where.SafePoint || moved != null)
                        throw new InvalidOperationException($"Le point sûr « {where.SafePoint} » n'est pas franchissable tel quel (arrivée : {arrivedAt ?? "entrée de la zone"}, déplacée : {moved}).");
                }
                var summary = Summarize(final, again, loaded, where, zone).ToList();
                if (solitaire != null) summary.InsertRange(3, SolitaireCheck(check, solitaire, nowUtcSeconds!.Value));
                if (rarePlan != null) summary.InsertRange(3, RareCheck(check, rarePlan));
                if (echoPlan != null) summary.InsertRange(3, EchoCheck(check, echoPlan));
                if (meteoPlan != null) summary.InsertRange(3, where.Id == FloodPlace ? FloodCheck(check, meteoPlan) : FireCheck(check, meteoPlan));
                if (where.Id == MoonPlace && nowUtcSeconds is long moonNow) summary.Insert(where.Target is null ? 2 : 3, MoonLine(moonNow));   // V3.24.7
                if (where.Id == "glace" && nowUtcSeconds is long now)
                    summary.Insert(where.Target is null ? 2 : 3, WorldSession.SeasonalOpenKeys(zone, again.World.Seasons, now).Count > 0
                        ? $"Glace à la date réelle ({ParisText(now * 1000)}) : PRATICABLE, le héros reprend sur la glace, au trou."
                        : $"Glace à la date réelle ({ParisText(now * 1000)}) : PAS PRATICABLE (praticable du 8 décembre à fin février) : la partie reprendra aux pontons du lac, à 206 m.");
                return new EssaiSaveResult(text, final, summary);
            }
            finally
            {
                try { Directory.Delete(work, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        /// <summary>V3.23.21 : les faits que demande la rare nommée <paramref name="rare"/> (<c>when.facts</c> de <c>rares.json</c>) ; vide si elle n'en demande pas.</summary>
        public static IReadOnlyList<string> RareFacts(string dataDirectory, string rare)
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(RaresJsonReader.PathIn(dataDirectory)));
            foreach (JsonElement r in doc.RootElement.GetProperty("data").GetProperty("rares").EnumerateArray())
            {
                if (r.GetProperty("id").GetString() != rare) continue;
                if (!r.TryGetProperty("when", out JsonElement when) || !when.TryGetProperty("facts", out JsonElement facts)) return Array.Empty<string>();
                return facts.EnumerateArray().Select(f => f.GetString() ?? "").Where(f => f.Length > 0).ToList();
            }
            return Array.Empty<string>();
        }

        private static WorldSave Read(string path)
        {
            SaveLoadResult read = SaveJsonReader.ReadFile(path);
            return read.Save ?? throw new InvalidDataException("Sauvegarde d'essai refusée par le lecteur : " + read.Report);
        }

        private static void Need(string? refusal, string what)
        {
            if (refusal != null) throw new InvalidOperationException($"Refusé ({what}) : {refusal}");
        }

        // --- La graine ---------------------------------------------------------------------------------------------------------------

        /// <summary>Données du jeu lues comme l'aventure les lit (ce dont la graine a besoin).</summary>
        internal sealed class Loaded
        {
            public CharacterProgression Progression { get; private set; } = null!;
            public ItemCatalog Items { get; private set; } = null!;
            public IReadOnlyList<ZoneDefinition> Zones { get; private set; } = null!;
            public StoryBook Story { get; private set; } = null!;
            public IReadOnlyList<string> RebuildSafePoints { get; private set; } = Array.Empty<string>();
            public string Builds { get; private set; } = "";

            public static Loaded From(string dataDirectory, string scenariosDirectory)
            {
                GameDataLoadResult data = GameDataLoader.Load(dataDirectory);
                GameData game = data.Data ?? throw new InvalidDataException("Données refusées : " + string.Join(" ; ", data.Failures.Select(f => $"{f.Path} : {f.Report}")));
                CharacterProgression progression = ProgressionJsonReader.ReadFile(ProgressionJsonReader.PathIn(dataDirectory), game).Progression
                    ?? throw new InvalidDataException("Progression refusée.");
                ItemCatalog items = ItemJsonReader.ReadFile(ItemJsonReader.PathIn(dataDirectory), game).Catalog ?? throw new InvalidDataException("Objets refusés.");
                WorldZonesLoadResult zones = ZoneJsonReader.ReadLinked(dataDirectory, AdventureSession.ZoneId, scenariosDirectory, game, items);
                if (!zones.IsValid) throw new InvalidDataException($"Zones refusées : {zones.Report}");
                TextCatalog texts = StoryJsonReader.ReadTextsFile(StoryJsonReader.TextsPathIn(dataDirectory)).Texts ?? throw new InvalidDataException("Textes refusés.");
                StoryLoadResult story = StoryJsonReader.ReadStoryFile(StoryJsonReader.StoryPathIn(dataDirectory), texts, zones.Zones[0], items,
                    zones.Zones.Skip(1).ToList(), progression.LevelCap, RebuildJsonReader.DeclaredFacts(RebuildJsonReader.PathIn(dataDirectory))
                        .Concat(RaresJsonReader.DeclaredFacts(RaresJsonReader.PathIn(dataDirectory)))
                        .Concat(ArenaJsonReader.DeclaredFacts(ArenaJsonReader.PathIn(dataDirectory)))
                    .Concat(StallsJsonReader.DeclaredFacts(StallsJsonReader.PathIn(dataDirectory)))   // V3.25.3 : les pièces d'une grande commande
                    .ToList());
                StoryBook book = story.Story ?? throw new InvalidDataException("Histoire refusée : " + story.Report);
                return new Loaded
                {
                    Progression = progression, Items = items, Zones = zones.Zones, Story = book,
                    RebuildSafePoints = RebuildSafePointsIn(RebuildJsonReader.PathIn(dataDirectory)),
                    Builds = Path.Combine(dataDirectory, "builds", "bastion.json"),
                };
            }

            /// <summary>Points sûrs des lieux à reconstruire (ils n'existent qu'une fois le lieu reconstruit) : jamais découverts d'avance.</summary>
            private static IReadOnlyList<string> RebuildSafePointsIn(string path)
            {
                if (!File.Exists(path)) return Array.Empty<string>();
                using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
                var found = new List<string>();
                void Walk(JsonElement e)
                {
                    if (e.ValueKind == JsonValueKind.Object)
                        foreach (JsonProperty p in e.EnumerateObject())
                        {
                            if (p.Name == "safePoints" && p.Value.ValueKind == JsonValueKind.Array)
                                found.AddRange(p.Value.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!));
                            else Walk(p.Value);
                        }
                    else if (e.ValueKind == JsonValueKind.Array)
                        foreach (JsonElement x in e.EnumerateArray()) Walk(x);
                }
                Walk(doc.RootElement);
                return found.Distinct(StringComparer.Ordinal).ToList();
            }
        }

        /// <summary>
        /// L'histoire rejouée : les quêtes <see cref="DoneQuests"/> finies (leurs étapes et leurs effets : faits, découvertes, confiance,
        /// réputation avec ses factions liées ; les objectifs « fait » sont connus ; la réputation d'une quête finie, principale ou secondaire,
        /// comme <c>Narrative.QuestFinished</c>), les faits <see cref="ExtraFacts"/> et les choix de dialogue qui les posent (relecture
        /// indépendante de la PR #374 : leurs effets de réputation, de confiance et de découverte, par exemple Mâchefer livré : garde +80), et
        /// les quêtes que ces effets commencent et qui ne sont pas finies, à leur première étape (le chapitre 5, « Le Seuil »).
        /// Un choix de dialogue n'est rejoué que si tous les faits qu'il pose sont connus (« Mâchefer abattu » ne l'est pas).
        /// </summary>
        internal static SavedStory StoryOf(StoryBook book, bool withoutBrisecanne = false, string? revealFact = null, string? activeQuest = null,
            IReadOnlyList<string>? alsoDone = null, IReadOnlyList<string>? alsoFacts = null, string? activeStep = null)
        {
            var facts = new SortedSet<string>(FactsFor(withoutBrisecanne).Concat(alsoFacts ?? Array.Empty<string>()), StringComparer.Ordinal);
            if (revealFact != null) facts.Add(revealFact);
            var discoveries = new SortedSet<string>(StringComparer.Ordinal);
            var trust = new SortedDictionary<string, int>(StringComparer.Ordinal);
            var reputation = new SortedDictionary<string, int>(StringComparer.Ordinal);
            var quests = new SortedDictionary<string, QuestProgress>(StringComparer.Ordinal);
            var started = new List<string>();
            foreach (string id in DoneFor(withoutBrisecanne, alsoDone))
            {
                Quest q = book.Quest(id);
                quests[id] = new QuestProgress(QuestProgress.Done);
                foreach (QuestStep step in q.Steps)
                {
                    if (step.Objective.Kind == ObjectiveKind.Fact) facts.Add(step.Objective.Id);
                    Apply(step.Effects);
                }
                Apply(q.Effects);
                foreach (ReputationChange c in book.Reputation.Act(q.Category == QuestCategory.Main ? Reputations.QuestMain : Reputations.QuestSide))
                    Change(c.Faction, c.Value);
            }
            // Revue Codex de la PR #382 : les faits propres au lieu choisissent aussi les choix rejoués.
            var extra = new HashSet<string>(FactsFor(withoutBrisecanne).Concat(alsoFacts ?? Array.Empty<string>()), StringComparer.Ordinal);
            foreach (DialogueNode node in book.Dialogues.SelectMany(d => d.Nodes))
                foreach (DialogueChoice choice in node.Choices)
                {
                    var sets = choice.Effects.Where(e => e.Kind == EffectKind.SetFact).Select(e => e.Id).ToList();
                    if (sets.Count == 0 || !sets.Any(extra.Contains) || !sets.All(facts.Contains)) continue;
                    Apply(choice.Effects.Where(e => e.Kind == EffectKind.Reputation || e.Kind == EffectKind.Trust || e.Kind == EffectKind.Discover));
                    break;   // V3.23.8 : une seule réponse par nœud (deux réponses qui posent les mêmes faits ne comptent qu'une fois)
                }
            foreach (string id in started.Where(s => !quests.ContainsKey(s)).Distinct(StringComparer.Ordinal).ToList())
                quests[id] = new QuestProgress(book.Quest(id).Steps[0].Id);
            string? tracked = started.FirstOrDefault(s => !quests[s].IsDone);
            if (withoutBrisecanne)
            {
                // Lieu « chenil » : le chien a été mené sur la piste (vergers) et rappelé (champs) ; il reste à le ramener au fermier.
                quests[DressageQuest] = new QuestProgress(DressageLastStep);
                tracked = DressageQuest;
            }
            if (activeQuest != null)
            {
                // V3.23.8 : quête déjà acceptée (lieu « machefer » : le procès, à l'étape « geole »), suivie.
                Quest active = book.Quest(activeQuest);
                // V3.23.14 : ou à une étape plus loin (lieux « proces-… ») : les étapes d'avant sont faites (leurs faits objectifs et leurs
                // effets : faits, découvertes, confiance, réputation ; leurs objets : ActiveStepItems).
                int at = activeStep is null ? 0 : active.Steps.Select((st, i) => (st, i)).First(x => x.st.Id == activeStep).i;
                for (int i = 0; i < at; i++)
                {
                    if (active.Steps[i].Objective.Kind == ObjectiveKind.Fact) facts.Add(active.Steps[i].Objective.Id);
                    Apply(active.Steps[i].Effects);
                }
                quests[activeQuest] = new QuestProgress(active.Steps[at].Id);
                tracked = activeQuest;
            }
            // V3.23.21 (essai de Damien du 18 décembre 2026 : à chaque reprise d'une sauvegarde d'essai, « Un souvenir remonte » revenait,
            // puis son texte de repli) : une scène commencée par l'histoire rejouée (le souvenir de la Rupture, posé par l'étape de la meute)
            // est vécue, comme pour un joueur arrivé au chapitre 5 : son fait de fin est connu, elle n'est plus proposée.
            foreach (Scene scene in book.Scenes)
                if (facts.Contains(scene.Start)) facts.Add(scene.End);
            return new SavedStory(facts, quests, trust, discoveries, tracked, GuildCard(), reputation: reputation);

            void Apply(IEnumerable<StoryEffect> effects)
            {
                foreach (StoryEffect e in effects)
                    switch (e.Kind)
                    {
                        case EffectKind.SetFact: facts.Add(e.Id); break;
                        case EffectKind.Discover: discoveries.Add(e.Id); break;
                        case EffectKind.StartQuest: started.Add(e.Id); break;
                        case EffectKind.Trust:
                            trust[e.Id] = (int)Math.Max(-SaveValidator.MaxTrust, Math.Min(SaveValidator.MaxTrust, (trust.TryGetValue(e.Id, out int t) ? t : 0) + e.Value));
                            break;
                        case EffectKind.Reputation:   // comme Narrative.ReputationEffect : la faction, puis ses factions liées (part en pour cent)
                            int real = Change(e.Id, e.Value);
                            foreach (ReputationChange link in book.Reputation.LinksOf(e.Id))
                                if (checked((long)real * link.Value) / 100 is long part && part != 0) Change(link.Faction, part);
                            break;
                    }
            }

            int Change(string faction, long delta)
            {
                if (!Reputations.IsFaction(faction) || delta == 0) return 0;
                int before = reputation.TryGetValue(faction, out int r) ? r : 0;
                int after = Reputations.Clamp(checked(before + delta));
                if (after == 0) reputation.Remove(faction);
                else reputation[faction] = after;
                return after - before;
            }
        }

        /// <summary>
        /// Relecture indépendante de la PR #374 : objets que les quêtes finies laissent au personnage : leurs dons (<c>giveItem</c>, étapes et
        /// fin) moins ce que leurs objectifs reprennent (<c>deliver</c>, <c>takeItem</c>), au moins 0 ; et la première récompense au choix d'une
        /// quête qui en a. Les objets donnés par un dialogue puis livrés (lettres, chat de Rosalie, bourses) ne restent pas : ils ne comptent pas.
        /// </summary>
        public static IReadOnlyList<(string Item, int Count)> QuestItems(StoryBook book, bool withoutBrisecanne = false, IReadOnlyList<string>? alsoDone = null)
        {
            var net = new SortedDictionary<string, long>(StringComparer.Ordinal);
            void Add(string item, long n) => net[item] = (net.TryGetValue(item, out long v) ? v : 0) + n;
            foreach (Quest q in DoneFor(withoutBrisecanne, alsoDone).Select(book.Quest))
            {
                foreach (StoryEffect e in q.Steps.SelectMany(st => st.Effects).Concat(q.Effects))
                    if (e.Kind == EffectKind.GiveItem) Add(e.Id, e.Value);
                    else if (e.Kind == EffectKind.TakeItem) Add(e.Id, -e.Value);
                foreach (QuestStep st in q.Steps.Where(st => st.Objective.Kind == ObjectiveKind.Deliver)) Add(st.Objective.Id, -st.Objective.Value);
                if (q.RewardChoices.Count > 0) Add(q.RewardChoices[0].Item, q.RewardChoices[0].Count);
            }
            return net.Where(n => n.Value > 0).Select(n => (n.Key, (int)n.Value)).ToList();
        }

        /// <summary>
        /// V3.23.14 : objets que les étapes déjà faites de la quête en cours ont laissés (donnés moins livrés), pour un lieu « proces-… » (la
        /// bourse des fermes et la lettre au sceau à l'étape « bourse »).
        /// </summary>
        public static IReadOnlyList<(string Item, int Count)> ActiveStepItems(StoryBook book, string? activeQuest, string? activeStep)
        {
            if (activeQuest is null || activeStep is null) return Array.Empty<(string, int)>();
            Quest q = book.Quest(activeQuest);
            var net = new SortedDictionary<string, long>(StringComparer.Ordinal);
            foreach (QuestStep st in q.Steps.TakeWhile(st => st.Id != activeStep))
            {
                foreach (StoryEffect e in st.Effects)
                    if (e.Kind == EffectKind.GiveItem) net[e.Id] = (net.TryGetValue(e.Id, out long v) ? v : 0) + e.Value;
                    else if (e.Kind == EffectKind.TakeItem) net[e.Id] = (net.TryGetValue(e.Id, out long v) ? v : 0) - e.Value;
                if (st.Objective.Kind == ObjectiveKind.Deliver) net[st.Objective.Id] = (net.TryGetValue(st.Objective.Id, out long d) ? d : 0) - st.Objective.Value;
            }
            return net.Where(n => n.Value > 0).Select(n => (n.Key, (int)n.Value)).ToList();
        }

        /// <summary>Livres reçus des quêtes finies (récompenses <c>giveItem</c> « item.livre_… ») : lus pendant la fabrication.</summary>
        internal static IReadOnlyList<string> BooksOf(Loaded loaded) =>
            DoneQuests.Select(loaded.Story.Quest).SelectMany(q => q.Effects.Concat(q.Steps.SelectMany(s => s.Effects)))
                .Where(e => e.Kind == EffectKind.GiveItem && e.Id.StartsWith("item.livre_", StringComparison.Ordinal))
                .Select(e => e.Id).Distinct(StringComparer.Ordinal).ToList();

        internal static WorldSave Seed(Loaded loaded, EssaiPlace? place = null)
        {
            ZoneDefinition vallons = loaded.Zones[0];
            SavedCharacter hero = Inventory.Outfit(PlayerCharacters.Create(AdventureSession.PlayerId, AdventureSession.PlayerClass, loaded.Progression), loaded.Items)
                .WithXp(loaded.Progression.XpToLevel[loaded.Progression.LevelCap - 1])
                .WithStory(StoryOf(loaded.Story, place?.WithoutBrisecanne ?? false, place?.RevealFact, place?.ActiveQuest, place?.AlsoDone, place?.AlsoFacts, place?.ActiveStep))
                .WithMoney(Money)
                .WithCollections(new SavedCollections(Bestiary));
            // V3.24.2 : les lieux déjà reconstruits du lieu d'essai (la tour du hameau, debout après l'exil).
            if (place?.Rebuilt is IReadOnlyList<string> rebuilt)
                hero = hero.WithRebuilds(new SavedRebuilds(rebuilt.Select(site => new SavedRebuild(site, 0, null, true))));
            // Partie commencée après la V1.8 (barre des compétences à places) : sans cette clé, l'expérience serait convertie des anciens seuils.
            var consumed = new SortedSet<string>(StringComparer.Ordinal) { PlayerCharacters.PlacesKey };
            foreach (string passage in OpenedPassages) consumed.Add(vallons.PassageKey(passage));
            var hidden = new HashSet<string>(loaded.Story.Reputation.Hidden.Select(h => h.SafePoint), StringComparer.Ordinal);
            foreach (SafePoint s in vallons.SafePoints)
                if (!hidden.Contains(s.Id) && !loaded.RebuildSafePoints.Contains(s.Id)) consumed.Add(vallons.SafePointKey(s.Id));
            // Lieu « runes » : le point sûr secret où l'on part est découvert (le voyage n'y mène que découvert) et son fait connu.
            if (place?.RevealFact != null && place.Zone == vallons.Id) consumed.Add(vallons.SafePointKey(place.SafePoint));
            foreach ((string zoneId, string chief) in BeatenChiefs)
            {
                ZoneDefinition zone = loaded.Zones.First(z => z.Id == zoneId);
                Boss boss = zone.Chiefs.Concat(zone.Boss is null ? Array.Empty<Boss>() : new[] { zone.Boss }).First(b => b.Id == chief);
                consumed.Add(zone.VictoryKeyOf(boss));
                // Un donjon dont le chef est vaincu a été parcouru : son arrivée est découverte (la dalle de la chapelle n'est plus cachée).
                if (zone.Id != vallons.Id && !zone.Indoor) consumed.Add(zone.SafePointKey(zone.Entry.Id));
            }
            // Récompenses des chefs vaincus, dans le sac (comme à leur première victoire).
            var rewards = BeatenChiefs.SelectMany(c =>
            {
                ZoneDefinition zone = loaded.Zones.First(z => z.Id == c.Zone);
                return zone.Chiefs.Concat(zone.Boss is null ? Array.Empty<Boss>() : new[] { zone.Boss }).First(b => b.Id == c.Chief).Rewards;
            }).Select(r => new ItemStack(r.Item, r.Count));
            hero = hero.WithItems(hero.Inventory.Concat(rewards), hero.EquipmentInstances);
            hero = WithRumors(hero, loaded, place?.Id);   // V3.30.1
            long tick = TickAt(WorldDay, place?.Minute ?? WorldMinute);   // la fabrication joue ensuite 3 s (moins d'une minute du monde, 7,5 s)
            return new WorldSave(AdventureSession.ZoneId, tick, 0, consumed, hero).WithResume(new SavedResume("place_du_bourg"));
        }

        // --- Dans l'aventure ---------------------------------------------------------------------------------------------------------

        /// <summary>Sacs, équipement porté et sac garni, par l'inventaire du monde (refus : la fabrication s'arrête).</summary>
        private static void Outfit(WorldSession world, ItemCatalog items)
        {
            Inventory inventory = world.Inventory;
            foreach (string bag in Bags)
            {
                Need(Refused(inventory.Add(bag, 1)), "sac " + bag);
                Need(Refused(world.EquipBag(PlaceOf(inventory, bag))), "porter " + bag);
            }
            foreach ((string slot, ItemStack stack) in Worn)
            {
                Need(Refused(inventory.Add(stack)), "objet " + stack.Item);
                Need(Refused(world.EquipTo(PlaceOf(inventory, stack.Item), slot)), $"porter {stack.Item} ({slot})");
            }
            // L'épée et l'écu du novice, remplacés, restent dans le sac (le jeu les garde : ils ne se jettent pas).
            foreach ((string item, int count) in Bag) Need(Refused(inventory.Add(new ItemStack(item, count))), $"objet {item} ×{count}");
        }

        /// <summary>Les objets des quêtes finies (<see cref="QuestItems"/>) qui ne sont pas déjà dans le sac, portés ou en sac porté.</summary>
        private static void GiveQuestItems(WorldSession world, StoryBook book, bool withoutBrisecanne, IReadOnlyList<string>? alsoDone,
            string? activeQuest = null, string? activeStep = null)
        {
            Inventory inventory = world.Inventory;
            foreach ((string item, int count) in QuestItems(book, withoutBrisecanne, alsoDone).Concat(ActiveStepItems(book, activeQuest, activeStep)))
            {
                int have = inventory.Count(item) + inventory.Bags.Count(b => b == item) + inventory.Places().Count(p => inventory.WornAt(p) == item);
                if (have < count) Need(Refused(inventory.Add(item, count - have)), $"objet de quête {item} ×{count - have}");
            }
        }

        private static string? Refused(InventoryRefusal r) => r == InventoryRefusal.None ? null : r.ToString();

        private static int PlaceOf(Inventory inventory, string item)
        {
            for (int i = inventory.Stacks.Count - 1; i >= 0; i--) if (inventory.Stacks[i].Item == item) return i;
            throw new InvalidOperationException($"{item} absent du sac.");
        }

        /// <summary>
        /// Talents : les points du niveau dépensés à l'éditeur de talents, dans l'ordre du build de référence « Rempart » (données
        /// <c>builds/bastion.json</c>, rang par rang, chaque ajout jugé par l'éditeur), puis gardés par l'aventure.
        /// </summary>
        private static string? SpendTalents(AdventureSession adventure, Loaded loaded)
        {
            TalentEditor editor = adventure.CreateTalentEditor();
            foreach ((string talent, int rank) in ReferenceTalents(loaded.Builds))
                for (int r = editor.Rank(talent); r < rank && editor.PointsRemaining > 0 && editor.WhyNotAdd(talent) is null; r++)
                    editor.Add(talent);
            // Points restants : n'importe quel talent encore permis, dans l'ordre des arbres.
            bool added = true;
            while (editor.PointsRemaining > 0 && added)
            {
                added = false;
                foreach (string talent in editor.Trees.SelectMany(t => t.Talents).Select(t => t.Id))
                    if (editor.PointsRemaining > 0 && editor.WhyNotAdd(talent) is null) { editor.Add(talent); added = true; }
            }
            return adventure.SetTalents(editor.Build);
        }

        internal static IReadOnlyList<(string Talent, int Rank)> ReferenceTalents(string buildsPath)
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(buildsPath));
            JsonElement build = doc.RootElement.GetProperty("data").GetProperty("builds").EnumerateArray()
                .First(b => b.GetProperty("id").GetString() == "build.bastion.rempart").GetProperty("build");
            return build.GetProperty("talents").EnumerateObject().Select(p => (p.Name, p.Value.GetInt32())).ToList();
        }

        // --- Résumé ------------------------------------------------------------------------------------------------------------------

        private static IReadOnlyList<string> Summarize(WorldSave save, AdventureSession adventure, Loaded loaded, EssaiPlace where, ZoneDefinition zone)
        {
            SavedCharacter c = save.Character!;
            WorldSession w = adventure.World;
            WorldTime time = new WorldClock(50).At(save.WorldTick);
            var lines = new List<string>
            {
                $"Zone : {save.Zone}, reprise : {save.Resume}",
                $"Niveau : {w.Level} (plafond des données : {loaded.Progression.LevelCap}), expérience {c.Xp}, bourse {c.Money} cuivre",
                $"Heure du monde : {time} (concours de pêche du lac ce jour-là, de 6 h à 10 h du monde ; une minute du monde dure 7,5 s)",
                $"Quêtes finies : {c.Story.Quests.Count(q => q.Value.IsDone)} ; en cours : {string.Join(", ", c.Story.Quests.Where(q => !q.Value.IsDone).Select(q => q.Key))}",
                $"Faits : {c.Story.Facts.Count}, découvertes : {c.Story.Discoveries.Count}, Guilde : rang {c.Story.Guild?.Rank} ({c.Story.Guild?.Points} points)",
                $"Troupe : {c.Companions.Slots} places, recrutés {string.Join(", ", c.Companions.Recruited.Select(r => r.Id))}, actifs {string.Join(", ", c.Companions.Active)}",
                $"Talents : {c.Talents.Values.Sum()} points ; compétences {string.Join(", ", c.ActiveSkills)} ; ultime {c.Ultimate}",
                $"Porté : {string.Join(", ", c.Equipment.Select(e => e.Key + "=" + (c.EquipmentInstances.TryGetValue(e.Key, out ItemStack? i) ? i.ToString() : e.Value)))}",
                $"Sacs : {string.Join(", ", c.Bags)} ; sac : {c.Inventory.Count} places occupées",
                $"Collections : {c.Collections.Bestiary.Count} espèces, {c.Collections.Exploits.Count} hauts faits, {c.Collections.Books.Count} livres, {c.Collections.Trophies.Count} trophées",
                $"Registre : {save.Consumed.Count} clés (passages, points sûrs, chefs vaincus)",
            };
            SafePoint start = zone.SafePoints.First(p => p.Id == where.SafePoint);
            double sx = start.Position.X.Raw / 1e4, sz = start.Position.Z.Raw / 1e4;
            if (save.Resume?.Position is SavedResumePosition exact)   // V3.23.11 : place exacte et regard
            {
                sx = exact.At.X.Raw / 1e4;
                sz = exact.At.Z.Raw / 1e4;
            }
            lines.Insert(1, $"Lieu « {where.Id} » : {where.Label} ; départ en ({F(sx)} ; {F(sz)})"
                + (save.Resume?.Position is SavedResumePosition p ? $", regard ({p.Facing.X} ; {p.Facing.Z}) vers la cible ; point sûr de repli : {where.SafePoint}" : ", au point sûr"));
            if (where.Target is EssaiTarget t)
                lines.Insert(2, $"À voir : {t.What} en ({F(t.X)} ; {F(t.Z)}), à {F(Math.Sqrt((t.X - sx) * (t.X - sx) + (t.Z - sz) * (t.Z - sz)))} m du départ (dx {F(t.X - sx)}, dz {F(t.Z - sz)})");
            if (where.Condition != null) lines.Insert(where.Target is null ? 2 : 3, "Condition : " + where.Condition);
            if (w.WorldBosses?.Bosses.Count > 0)
                lines.Add("Grand Solitaire : réglé par le temps serveur (heure réelle), pas par la sauvegarde ; prochaines venues : eds essai-sauvegarde --solitaire");
            return lines;
        }

        private static string F(double v) => Math.Round(v, 2).ToString("0.##", CultureInfo.InvariantCulture);

        // --- Grand Solitaire : prochaines apparitions en temps réel --------------------------------------------------------------------

        /// <summary>
        /// Les <paramref name="count"/> prochaines occurrences du boss du monde à partir de l'instant UTC <paramref name="fromUtcSeconds"/>,
        /// d'après la vraie planification (<see cref="WorldBossSchedule.InWindow"/>, fenêtres de 6 h, une chance sur deux) : début des signes et
        /// apparition, en ms depuis l'époque Unix ; <c>Ongoing</c> : l'occurrence a déjà commencé à cet instant et dure encore (signes, limite et
        /// assaut, <see cref="WorldBossSchedule.LongestMs"/>) : la rejoindre maintenant la trouve en cours. Le Grand Solitaire suit le temps
        /// serveur (l'heure réelle fournie par l'hôte), jamais l'heure du monde de la sauvegarde : une sauvegarde ne peut pas le faire venir plus
        /// tôt sans changer les règles.
        /// </summary>
        public static IReadOnlyList<(long SignsMs, long AppearMs, bool Ongoing)> NextWorldBoss(WorldBossDefinition boss, long fromUtcSeconds, int count)
        {
            if (boss is null) throw new ArgumentNullException(nameof(boss));
            var found = new List<(long, long, bool)>();
            long from = checked(fromUtcSeconds * 1000);
            long first = WorldBossSchedule.WindowOf(boss, from);
            for (long window = Math.Max(0, first - 1); found.Count < count && window < first + 10_000; window++)
                if (WorldBossSchedule.InWindow(boss, window) is WorldBossOccurrence o && checked(o.SignsStartMs + WorldBossSchedule.LongestMs(boss)) > from)
                    found.Add((o.SignsStartMs, checked(o.SignsStartMs + boss.SignsMs), o.SignsStartMs <= from));
            return found;
        }

        // --- Ligne de commande -------------------------------------------------------------------------------------------------------

        public static readonly string Usage = "Usage : eds essai-sauvegarde <sortie.json> [--lieu " + string.Join("|", Places.Select(p => p.Id)) + "] [--ecraser] [--data D] [--scenarios S]\n"
            + "        eds essai-sauvegarde --solitaire [--depuis AAAA-MM-JJTHH:MM] [--nombre N] [--data D] [--scenarios S]\n"
            + "  --heure AAAA-MM-JJTHH:MM[:SS] : instant réel (heure de Paris) pris pour la fabrication (par défaut : maintenant) : lieux « solitaire », « rare-… », « echos » et « orage »\n"
            + "Lieux (sauvegarde v40 : un lieu qui a une cible part d'une place exacte, face à elle, à 2,5 m ; 1,5 m du poste du ponton, 2 m du juge et de l'enclume ;\n"
            + "  bourg, village, lac, arene, crypte : au point sûr ; heure du monde : jour 13, 5 h 50, sauf concours) :\n"
            + string.Join("\n", Places.Select(p => $"  {p.Id,-9} {p.Label}"));

        /// <summary>
        /// <c>eds essai-sauvegarde &lt;sortie.json&gt; [--lieu L] [--ecraser]</c> : écrit la sauvegarde d'essai et sa copie de secours identique
        /// (<c>.bak</c>) ; refuse d'écraser un fichier existant (la sortie ou sa copie) sans <c>--ecraser</c> (relecture indépendante de la PR
        /// #374 : la vraie partie de Damien ne doit jamais être remplacée par mégarde) ; chaque fichier est écrit à côté (<c>.tmp</c>) puis mis
        /// à sa place. <c>--solitaire</c> : prochaines venues du Grand Solitaire (heure de Paris). Toute erreur (données, écriture) donne un
        /// message et le code 1.
        /// </summary>
        public static int Run(IReadOnlyList<string> args, TextWriter output, TextWriter error)
        {
            string? path = null, lieu = DefaultPlace, since = null, heure = null;
            string data = Path.Combine("data", "v0"), scenarios = "scenarios";
            bool solitaire = false, overwrite = false;
            int count = 8;
            for (int i = 0; i < args.Count; i++)
            {
                bool hasValue = i + 1 < args.Count && !args[i + 1].StartsWith("--", StringComparison.Ordinal);
                switch (args[i])
                {
                    case "--lieu" when hasValue: lieu = args[++i]; break;
                    case "--data" when hasValue: data = args[++i]; break;
                    case "--scenarios" when hasValue: scenarios = args[++i]; break;
                    case "--depuis" when hasValue: since = args[++i]; break;
                    case "--heure" when hasValue: heure = args[++i]; break;   // V3.23.14 : instant réel de la fabrication (heure de Paris)
                    case "--nombre" when hasValue && int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n >= 1 && n <= 100:
                        count = n;
                        i++;
                        break;
                    case "--solitaire": solitaire = true; break;
                    case "--ecraser": overwrite = true; break;
                    default:
                        if (args[i].StartsWith("--", StringComparison.Ordinal) || path != null)
                        {
                            error.WriteLine($"Option inconnue, en double ou sans valeur : {args[i]}");
                            error.WriteLine(Usage);
                            return 1;
                        }
                        path = args[i];
                        break;
                }
            }
            if (!Directory.Exists(data) || !Directory.Exists(scenarios))
            {
                error.WriteLine($"Dossier introuvable : {(Directory.Exists(data) ? scenarios : data)}. Lancer la commande depuis la racine du dépôt, "
                    + "ou donner les dossiers : --data <dépôt>/data/v0 --scenarios <dépôt>/scenarios.");
                return 1;
            }
            if (solitaire)
            {
                if (path != null)
                {
                    error.WriteLine($"--solitaire n'écrit pas de sauvegarde : « {path} » est de trop (le retirer, ou retirer --solitaire).");
                    return 1;
                }
                return Guarded(() => RunSolitaire(data, scenarios, since, count, output, error), "Prochaines venues du Grand Solitaire impossibles", error);
            }
            if (path is null || Places.All(p => p.Id != lieu))
            {
                if (path != null) error.WriteLine($"Lieu « {lieu} » inconnu : {string.Join(", ", Places.Select(p => p.Id))}.");
                error.WriteLine(Usage);
                return 1;
            }
            string backup = SaveStore.BackupPath(path);
            if (!overwrite && (File.Exists(path) || File.Exists(backup)))
            {
                error.WriteLine($"« {(File.Exists(path) ? path : backup)} » existe déjà : rien n'est écrit. Choisir un autre fichier, ou ajouter --ecraser "
                    + "(jamais sur la vraie partie sans l'avoir copiée).");
                return 1;
            }
            long fabrication = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (heure != null)
            {
                if (!DateTime.TryParseExact(heure, "yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime at)
                    && !DateTime.TryParseExact(heure, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out at))
                {
                    error.WriteLine("--heure : date attendue sous la forme AAAA-MM-JJTHH:MM[:SS] (heure de Paris).");
                    return 1;
                }
                fabrication = ParisToUtc(at);
            }
            return Guarded(() =>
            {
                EssaiSaveResult result = Build(data, scenarios, lieu!, fabrication);
                string? folder = Path.GetDirectoryName(Path.GetFullPath(path));
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                byte[] bytes = new UTF8Encoding(false).GetBytes(result.Text);
                WritePair(path, backup, bytes);   // copie de secours identique : le jeu reprend la même partie si l'une manque
                output.WriteLine($"Sauvegarde d'essai écrite : {path} (et {backup}), lieu « {lieu} ».");
                foreach (string line in result.Summary) output.WriteLine("  " + line);
                return 0;
            }, "Sauvegarde d'essai impossible", error);
        }

        /// <summary>Suffixe de la copie de l'ancien fichier principal, gardée pendant le remplacement (<see cref="WritePair"/>).</summary>
        public const string KeptSuffix = ".avant.tmp";

        /// <summary>
        /// Revue Codex de la PR #374 : écrit la sauvegarde <paramref name="path"/> et sa copie de secours <paramref name="backup"/>, tout ou
        /// rien. Les deux fichiers temporaires (<c>.tmp</c>, vidés sur le disque) sont préparés <b>avant</b> tout remplacement ; l'ancien
        /// principal est copié à côté (<see cref="KeptSuffix"/>) jusqu'au bout ; si la copie de secours ne peut pas être mise à sa place, le
        /// principal est restauré (ou retiré s'il n'existait pas) et l'erreur remonte. Les temporaires ne restent jamais.
        /// </summary>
        internal static void WritePair(string path, string backup, byte[] bytes)
        {
            string mainTemp = SaveStore.TemporaryPath(path), backupTemp = SaveStore.TemporaryPath(backup), kept = path + KeptSuffix;
            try
            {
                WriteFlushed(mainTemp, bytes);
                WriteFlushed(backupTemp, bytes);
                bool hadMain = File.Exists(path);
                if (hadMain) File.Copy(path, kept, true);
                File.Move(mainTemp, path, true);
                try
                {
                    File.Move(backupTemp, backup, true);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    if (hadMain) File.Copy(kept, path, true);   // l'ancien principal, octet pour octet
                    else File.Delete(path);
                    throw;
                }
            }
            finally
            {
                foreach (string temp in new[] { mainTemp, backupTemp, kept })
                    try { if (File.Exists(temp)) File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        private static void WriteFlushed(string path, byte[] bytes)
        {
            using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }

        /// <summary>Lance <paramref name="run"/> ; une erreur de données ou d'écriture devient un message clair et le code 1.</summary>
        private static int Guarded(Func<int> run, string what, TextWriter error)
        {
            try
            {
                return run();
            }
            catch (Exception e) when (e is InvalidDataException || e is InvalidOperationException || e is IOException || e is ArgumentException
                || e is UnauthorizedAccessException || e is KeyNotFoundException || e is JsonException)
            {
                string kind = e is UnauthorizedAccessException ? "accès refusé" : e is IOException ? "lecture ou écriture" : e is JsonException ? "JSON illisible"
                    : e is KeyNotFoundException ? "donnée attendue absente" : "données";
                error.WriteLine($"{what} ({kind}) : {e.Message}");
                if (e is not UnauthorizedAccessException && e is not IOException)
                    error.WriteLine("Vérifier que --data et --scenarios désignent bien data/v0 et scenarios du dépôt.");
                return 1;
            }
        }

        private static int RunSolitaire(string data, string scenarios, string? since, int count, TextWriter output, TextWriter error)
        {
            long from;
            if (since is null) from = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            else if (DateTime.TryParseExact(since, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime local))
                from = ParisToUtc(local);
            else
            {
                error.WriteLine("--depuis : date attendue sous la forme AAAA-MM-JJTHH:MM (heure de Paris).");
                return 1;
            }
            GameDataLoadResult loaded = GameDataLoader.Load(data);
            if (loaded.Data is null)
            {
                foreach (var (p, report) in loaded.Failures) error.WriteLine($"{p} : {report}");
                return 1;
            }
            ItemCatalog? items = ItemJsonReader.ReadFile(ItemJsonReader.PathIn(data), loaded.Data).Catalog;
            WorldZonesLoadResult zones = items is null ? null! : ZoneJsonReader.ReadLinked(data, AdventureSession.ZoneId, scenarios, loaded.Data, items);
            TextCatalog? texts = StoryJsonReader.ReadTextsFile(StoryJsonReader.TextsPathIn(data)).Texts;
            if (items is null || !zones.IsValid || texts is null)
            {
                error.WriteLine("Données refusées (objets, zones ou textes).");
                return 1;
            }
            WorldBossLoadResult bosses = WorldBossJsonReader.ReadFile(WorldBossJsonReader.PathIn(data), texts, zones.Zones[0], items, scenarios, loaded.Data);
            if (bosses.Book is null)
            {
                error.WriteLine("Boss du monde refusés : " + bosses.Report);
                return 1;
            }
            foreach (WorldBossDefinition boss in bosses.Book.Bosses)
            {
                output.WriteLine($"{boss.Id} : prochaines venues (heure de Paris, temps réel) : les signes, puis 3 min après son apparition ; il reste environ une heure (60 min pour l'arrêter, puis l'assaut) ; jouer dans les Vallons (dehors) pendant ce temps :");
                foreach ((long signs, long appear, bool ongoing) in NextWorldBoss(boss, from, count))
                    output.WriteLine($"  {(ongoing ? "EN COURS : " : "")}signes {ParisText(signs)}, apparition {ParisText(appear)}");
            }
            return 0;
        }

        private static readonly string[] DayNames = { "dimanche", "lundi", "mardi", "mercredi", "jeudi", "vendredi", "samedi" };
        private static readonly string[] MonthNames = { "janvier", "février", "mars", "avril", "mai", "juin", "juillet", "août", "septembre", "octobre", "novembre", "décembre" };

        /// <summary>
        /// Instant UTC (s) d'une heure de Paris (heure d'hiver UTC+1, d'été UTC+2, changements de <see cref="EdS.Domain.Time.ParisTime"/>).
        /// Relecture indépendante de la PR #374, règle des cas limites : une heure qui existe deux fois (fin octobre, de 2 h à 3 h) est prise
        /// au <b>premier passage</b> (heure d'été) ; une heure qui n'existe pas (fin mars, de 2 h à 3 h) est <b>décalée d'une heure</b>, comme
        /// l'horloge (2 h 30 devient 3 h 30, heure d'été).
        /// </summary>
        public static long ParisToUtc(DateTime local)
        {
            long seconds = new DateTimeOffset(DateTime.SpecifyKind(local, DateTimeKind.Utc)).ToUnixTimeSeconds();
            long summer = seconds - 7200;
            if (EdS.Domain.Time.ParisTime.OffsetMinutes(summer) == 120) return summer;   // heure d'été, ou premier passage d'une heure en double
            return seconds - 3600;   // heure d'hiver ; heure inexistante : décalage d'hiver, l'instant d'après le saut (une heure plus tard, heure d'été)
        }

        /// <summary>« lundi 14 décembre 2026, 20 h 05 » (heure de Paris), sans base de fuseaux ni culture du système.</summary>
        public static string ParisText(long utcMs)
        {
            EdS.Domain.Time.CivilMoment local = EdS.Domain.Time.ParisTime.ToLocal(utcMs / 1000);
            EdS.Domain.Time.CivilDate d = local.Date;
            string day = DayNames[(int)new DateTime(d.Year, d.Month, d.Day, 0, 0, 0, DateTimeKind.Utc).DayOfWeek];
            return string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3}, {4:00} h {5:00}", day, d.Day, MonthNames[d.Month - 1], d.Year, local.Minute / 60, local.Minute % 60);
        }
    }
}
