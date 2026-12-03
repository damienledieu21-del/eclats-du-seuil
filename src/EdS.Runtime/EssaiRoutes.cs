using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EdS.Data.Zones;

namespace EdS.Runtime
{
    /// <summary>Une étape d'un parcours d'essai : passer une porte (son identifiant dans la zone où l'on est) ou mesurer le lieu (son nom).</summary>
    public readonly struct EssaiStep
    {
        public EssaiStep(string door, string measure)
        {
            Door = door;
            Measure = measure;
        }

        /// <summary>Porte à passer, ou null.</summary>
        public string? Door { get; }

        /// <summary>Lieu à mesurer (nom lisible), ou null.</summary>
        public string? Measure { get; }

        public static EssaiStep Pass(string door) => new EssaiStep(door, null!);

        public static EssaiStep At(string place) => new EssaiStep(null!, place);
    }

    /// <summary>Mesures d'un arrêt : images par seconde moyennes et du 1 % le plus lent, image médiane et pire image (ms), saccades.</summary>
    public readonly struct EssaiMeasure
    {
        public EssaiMeasure(int frames, double average, double low, double medianMs, double worstMs, int hitches)
        {
            Frames = frames;
            Average = average;
            Low = low;
            MedianMs = medianMs;
            WorstMs = worstMs;
            Hitches = hitches;
        }

        public int Frames { get; }
        public double Average { get; }
        public double Low { get; }
        public double MedianMs { get; }
        public double WorstMs { get; }
        public int Hitches { get; }
    }

    /// <summary>
    /// Sous-lot V2.61 (essai automatique du 29 novembre 2026, demande de Damien : « fais tout toi-même ») : parcours de l'essai automatique
    /// des Vallons, joué par l'outil de l'éditeur (<c>EdsEssaiAuto</c>) en passant les portes du jeu, et calcul des mesures d'un arrêt.
    /// Rien ici ne touche le moteur : ce sont des listes de portes, vérifiées contre les zones livrées (<see cref="Check"/>).
    /// </summary>
    public static class EssaiRoutes
    {
        /// <summary>Parcours complet : Bourg, campagne et forêt, égouts, galeries, grottes noyées, marais, Envers, retour au Bourg.</summary>
        public const string Full = "complet";

        /// <summary>Parcours court des dessous : égouts, galeries, grottes noyées, retour au Bourg.</summary>
        public const string Underground = "dessous";

        /// <summary>
        /// V2.98 : parcours court des lieux sombres et du village (clarté de l'Envers et des dessous, saccades des premières recherches de
        /// chemin) : village, égouts, galeries, deux lieux de l'Envers, retour au Bourg.
        /// </summary>
        public const string Dark = "sombres";

        /// <summary>Zone de départ de tous les parcours (le héros doit être dehors).</summary>
        public const string Start = "zone.vallons";

        /// <summary>Saccade : image de plus de 100 ms.</summary>
        public const double HitchSeconds = 0.1;

        /// <summary>Attente avant de mesurer (s) : dehors, sous terre (un dessous se construit plus lentement sur un PC modeste).</summary>
        public const double SettleOutside = 25, SettleUnderground = 45;

        /// <summary>Durée d'une mesure (s) ; la capture est prise à mi-chemin.</summary>
        public const double MeasureSeconds = 20;

        /// <summary>Noms des parcours connus.</summary>
        public static IReadOnlyList<string> Names { get; } = new[] { Full, Underground, Dark };

        private static EssaiStep P(string door) => EssaiStep.Pass(door);

        private static EssaiStep M(string place) => EssaiStep.At(place);

        /// <summary>Le parcours <paramref name="name"/> (sans casse ni espaces autour ; inconnu ou vide : le parcours complet).</summary>
        public static IReadOnlyList<EssaiStep> Route(string? name)
        {
            string key = (name ?? "").Trim().ToLowerInvariant();
            return key == Underground ? UndergroundRoute : key == Dark ? DarkRoute : FullRoute;
        }

        private static readonly IReadOnlyList<EssaiStep> DarkRoute = new[]
        {
            P("porte_moulin_interieur"), P("sortie"), M("Village — moulin et pont"),
            P("porte_egouts_marche"), M("Égouts — collecteur"),
            P("echelle_de_la_citerne"), P("echelle"), P("deversoir"),
            P("porte_galeries_seuil"), M("Galeries — galeries du Seuil"),
            P("faille_des_eclats"), P("faille"), P("sortie"),
            P("faille_envers_des_terres_corrompues"), M("Envers — faille des terres corrompues"),
            P("faille_vallons_des_terres_corrompues"),
            P("faille_envers_du_village"), M("Envers — village"),
            P("faille_vallons_du_village"),
            P("porte_egouts_marche"), P("bouche_du_marche"), M("Bourg — retour (fin)"),
        };

        private static readonly IReadOnlyList<EssaiStep> UndergroundRoute = new[]
        {
            P("porte_egouts_marche"), M("Égouts — collecteur"),
            P("echelle_de_la_citerne"), M("Égouts — citerne"),
            P("echelle"), P("deversoir"),
            P("porte_galeries_seuil"), M("Galeries — galeries du Seuil"),
            P("faille_des_eclats"), M("Galeries — galeries des éclats (veilleur)"),
            P("faille"), P("sortie"),
            P("porte_grottes_noyees"), M("Grottes noyées — bassins"),
            P("siphon"), M("Grottes noyées — épaves"),
            P("siphon"), P("roselieres"),
            P("porte_egouts_marche"), P("bouche_du_marche"), M("Bourg — retour (fin)"),
        };

        private static readonly IReadOnlyList<EssaiStep> FullRoute = new[]
        {
            P("porte_egouts_marche"), P("bouche_du_marche"), M("Bourg — bouche d'égout du marché"),
            // V2.96 (essai joué du 2 décembre 2026, défaut 21 : pont près du moulin sans eau dessous) : au village, devant le moulin, près du pont.
            P("porte_moulin_interieur"), P("sortie"), M("Village — moulin et pont"),
            P("porte_moulin_a_foulon"), P("sortie"), M("Campagne — moulin à foulon (vallée)"),
            P("porte_grotte_cascade"), P("sortie"), M("Forêt — grotte de la cascade"),
            P("porte_relais_du_pont"), P("sortie"), M("Campagne — relais du pont (route)"),
            P("porte_egouts_marche"), M("Égouts — collecteur"),
            P("echelle_de_la_citerne"), M("Égouts — citerne"),
            P("echelle"), P("deversoir"), M("Campagne — déversoir des égouts"),
            P("porte_galeries_seuil"), M("Galeries — galeries du Seuil"),
            P("faille_des_eclats"), M("Galeries — galeries des éclats (veilleur)"),
            P("faille"), P("sortie"), M("Campagne — entrée des galeries (nord des pierres levées)"),
            P("porte_grottes_noyees"), M("Grottes noyées — bassins"),
            P("siphon"), M("Grottes noyées — épaves"),
            P("siphon"), P("roselieres"), M("Marais — roselières"),
            P("faille_envers_des_terres_corrompues"), M("Envers — faille des terres corrompues"),
            P("faille_vallons_des_terres_corrompues"),
            P("faille_envers_du_village"), M("Envers — village"),
            P("faille_vallons_du_village"),
            P("faille_envers_de_la_foret"), M("Envers — forêt"),
            P("faille_vallons_de_la_foret"),
            P("faille_envers_de_l_abbaye"), M("Envers — abbaye"),
            P("faille_vallons_de_l_abbaye"),
            P("porte_egouts_marche"), P("bouche_du_marche"), M("Bourg — retour (fin)"),
        };

        /// <summary>
        /// Suit <paramref name="route"/> depuis <see cref="Start"/> à travers <paramref name="zones"/> (porte par porte, d'après les données) :
        /// la liste des problèmes (porte absente de la zone où l'on est, zone ou porte d'arrivée inconnue, parcours qui ne finit pas dans les
        /// Vallons) ; vide si le parcours est jouable.
        /// </summary>
        public static IReadOnlyList<string> Check(IReadOnlyList<EssaiStep> route, IReadOnlyList<ZoneDefinition> zones)
        {
            if (route is null) throw new ArgumentNullException(nameof(route));
            if (zones is null) throw new ArgumentNullException(nameof(zones));
            var problems = new List<string>();
            string here = Start;
            for (int i = 0; i < route.Count; i++)
            {
                if (route[i].Door is null) continue;
                ZoneDefinition? zone = zones.FirstOrDefault(z => z.Id == here);
                if (zone is null)
                {
                    problems.Add($"étape {i} : zone {here} inconnue");
                    return problems;
                }
                Door? door = zone.DoorOf(route[i].Door!);
                if (door is null)
                {
                    problems.Add($"étape {i} : porte {route[i].Door} absente de {here}");
                    return problems;
                }
                ZoneDefinition? target = zones.FirstOrDefault(z => z.Id == door.To);
                if (target is null || target.DoorOf(door.ToDoor) is null)
                {
                    problems.Add($"étape {i} : arrivée {door.To}/{door.ToDoor} introuvable");
                    return problems;
                }
                here = target.Id;
            }
            if (here != Start) problems.Add($"le parcours finit dans {here}, pas dans les Vallons");
            if (route.Count == 0 || route[route.Count - 1].Measure is null) problems.Add("le parcours ne finit pas par une mesure");
            return problems;
        }

        /// <summary>
        /// Mesures d'un arrêt à partir des durées d'image (s) : moyenne (images / temps total), 1 % le plus lent (même calcul sur le 1 % des
        /// images les plus longues, au moins une), médiane, pire image, saccades (&gt; <see cref="HitchSeconds"/>). Vide : tout à zéro.
        /// Les durées négatives ou non finies sont écartées.
        /// </summary>
        public static EssaiMeasure Measure(IEnumerable<double> frameSeconds)
        {
            if (frameSeconds is null) throw new ArgumentNullException(nameof(frameSeconds));
            double[] f = frameSeconds.Where(x => x >= 0 && !double.IsNaN(x) && !double.IsInfinity(x)).OrderBy(x => x).ToArray();
            if (f.Length == 0) return new EssaiMeasure(0, 0, 0, 0, 0, 0);
            double total = f.Sum();
            int lowCount = Math.Max(1, f.Length / 100);
            double lowTotal = f.Skip(f.Length - lowCount).Sum();
            return new EssaiMeasure(f.Length,
                total > 0 ? f.Length / total : 0,
                lowTotal > 0 ? lowCount / lowTotal : 0,
                f[f.Length / 2] * 1000,
                f[f.Length - 1] * 1000,
                f.Count(x => x > HitchSeconds));
        }

        /// <summary>Ligne du rapport (séparée par des tabulations, virgule décimale française).</summary>
        public static string ReportLine(string place, EssaiMeasure m, int errors, string shot)
        {
            if (m.Frames == 0) return place + "\taucune image mesurée (Unity n'a rien dessiné pendant la mesure)\t\t\t\t\t" + errors + "\t" + shot;
            // Culture invariante puis virgule : aucune culture « fr-FR » à charger (globalisation réduite sur téléphone et IL2CPP).
            static string N(double v, string format) => v.ToString(format, CultureInfo.InvariantCulture).Replace('.', ',');
            return string.Join("\t", place, N(m.Average, "0.0"), N(m.Low, "0.0"), N(m.MedianMs, "0"), N(m.WorstMs, "0"),
                m.Hitches.ToString(CultureInfo.InvariantCulture), errors.ToString(CultureInfo.InvariantCulture), shot);
        }

        /// <summary>
        /// Sous-lot V2.66 (essai du 29 novembre 2026 arrêté : « le héros doit être dehors ») : portes à passer, dans l'ordre, pour revenir de
        /// <paramref name="from"/> à <see cref="Start"/> par le plus court chemin (portes dans l'ordre des données : résultat stable) ; vide
        /// si l'on y est déjà, null si aucun chemin ou zone inconnue. Une porte dont l'arrivée manque n'est jamais prise.
        /// </summary>
        public static IReadOnlyList<string>? WayBack(string from, IReadOnlyList<ZoneDefinition> zones)
        {
            if (from is null) throw new ArgumentNullException(nameof(from));
            if (zones is null) throw new ArgumentNullException(nameof(zones));
            if (from == Start) return Array.Empty<string>();
            var byId = new Dictionary<string, ZoneDefinition>();
            foreach (ZoneDefinition z in zones) if (!byId.ContainsKey(z.Id)) byId[z.Id] = z;
            if (!byId.ContainsKey(from)) return null;
            var previous = new Dictionary<string, (string Zone, string Door)>();
            var queue = new Queue<string>();
            queue.Enqueue(from);
            previous[from] = (null!, null!);
            while (queue.Count > 0)
            {
                string here = queue.Dequeue();
                foreach (Door door in byId[here].Doors)
                {
                    if (previous.ContainsKey(door.To) || !byId.TryGetValue(door.To, out ZoneDefinition? target) || target.DoorOf(door.ToDoor) is null) continue;
                    previous[door.To] = (here, door.Id);
                    if (door.To == Start)
                    {
                        var path = new List<string>();
                        for (string at = Start; at != from; at = previous[at].Zone) path.Add(previous[at].Door);
                        path.Reverse();
                        return path;
                    }
                    queue.Enqueue(door.To);
                }
            }
            return null;
        }

        /// <summary>
        /// V2.76 (essai joué du 30 novembre 2026, saccades dehors) : rythme des saccades, d'après l'instant (secondes) de chacune : intervalle
        /// le plus court, médian et le plus long entre deux saccades consécutives. Un intervalle presque constant trahit une cause périodique.
        /// Null avec moins de deux saccades ; les instants doivent être finis et croissants.
        /// </summary>
        public static string? HitchRhythm(IReadOnlyList<double> times)
        {
            if (times == null) throw new ArgumentNullException(nameof(times));
            if (times.Count < 2) return null;
            var gaps = new List<double>();
            for (int k = 1; k < times.Count; k++)
            {
                double gap = times[k] - times[k - 1];
                if (double.IsNaN(gap) || double.IsInfinity(gap) || gap < 0) throw new ArgumentException("instants non croissants ou non finis", nameof(times));
                gaps.Add(gap);
            }
            gaps.Sort();
            string F(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
            return "   rythme des saccades : intervalle " + F(gaps[0]) + " s au plus court, " + F(gaps[gaps.Count / 2]) + " s médian, " + F(gaps[gaps.Count - 1]) + " s au plus long";
        }

        /// <summary>
        /// Sous-lot V2.66 (à-coups dehors : une dizaine d'images de plus de 100 ms par mesure) : ligne de diagnostic sous une mesure, pour
        /// savoir si les saccades viennent du ramassage de la mémoire C# (GC) ; null s'il n'y a ni saccade ni ramassage.
        /// </summary>
        public static string? HitchLine(int hitches, int hitchesWithGc, int collections)
        {
            if (hitches < 0 || hitchesWithGc < 0 || collections < 0 || hitchesWithGc > hitches)
                throw new ArgumentOutOfRangeException(nameof(hitchesWithGc), "comptes incohérents");
            if (hitches == 0 && collections == 0) return null;
            return "   saccades : " + hitches.ToString(CultureInfo.InvariantCulture) + ", dont " + hitchesWithGc.ToString(CultureInfo.InvariantCulture)
                + " pendant un ramassage de la mémoire (GC) · ramassages pendant la mesure : " + collections.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>En-tête des colonnes du rapport.</summary>
        public const string ReportHeader = "lieu\timages/s moy\timages/s 1 % bas\timage médiane ms\tpire image ms\tsaccades >100 ms\terreurs console\tcapture";
    }
}
