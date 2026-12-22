using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>
    /// Sous-lot V2.44.3 (l'hiver dans Unity, décisions de Damien du 20 novembre 2026) : règles portables de l'affichage de l'hiver, appliquées
    /// par Unity (<c>SnowCover</c>, <c>SpaceView</c>, <c>CellStreamView</c>) : quels modèles reçoivent la neige posée, quand son double se
    /// montre, et où l'eau gèle (seulement là où la glace est praticable : la bande du lac gelé, réponse de Damien du 20 novembre 2026 ; les
    /// rivières et le reste du lac restent libres). Affichage seulement.
    /// </summary>
    public static class WinterLook
    {
        /// <summary>Intervalle (s) entre deux recherches de nouveaux modèles à enneiger.</summary>
        public const float RescanSeconds = 2f;

        /// <summary>
        /// V2.89 (essai automatique du 1er décembre 2026 : une saccade de plus de 100 ms toutes les 2,0 s dehors, l'hiver) : temps (ms) que
        /// la recherche des modèles à enneiger prend au plus par image ; elle se poursuit aux images suivantes.
        /// </summary>
        public const double ScanBudgetMs = 1.5;

        /// <summary>Doubles de neige au plus (garde-fou de rendu sur mobile, à mesurer).</summary>
        public const int MaxOverlays = 6000;

        /// <summary>Nom des doubles de neige (ignorés par le fondu des obstacles qui cachent le joueur).</summary>
        public const string OverlayName = "Neige posée";

        /// <summary>File de rendu à partir de laquelle un matériau est découpé ou transparent (pas de neige posée).</summary>
        public const int CutoutQueue = 2450;

        /// <summary>Shaders qui ont leur propre neige ou n'en portent pas (feuillage, herbe, eau, effets, neige elle-même).</summary>
        public static IReadOnlyList<string> SkippedShaders { get; } =
            new[] { "EdS/Feuillage", "EdS/Herbe", "EdS/Eau", "EdS/Particule", "EdS/Annonce", "EdS/Echo", "EdS/Faille", "EdS/Neige", "EdS/Crue", "EdS/Berge", "EdS/CielOrage" };

        /// <summary>Identifiant d'obstacle d'eau où la glace est praticable (la bande du passage <c>glace_du_lac</c>).</summary>
        public const string WalkableIceTag = "glace_du_lac";

        /// <summary>
        /// V3.23.14 (essai du 17 décembre 2026, sauvegarde « glace » : le héros se tenait sur une eau liquide qui ondulait, aucune glace autour
        /// du trou) : la bande praticable est couverte d'une <b>nappe de glace</b> opaque, posée sur le sol affiché (le héros y marche), à
        /// <see cref="IceSheetLift"/> au-dessus de lui ; elle ne dépend plus du matériau de l'eau (gel par le shader). Mailles de
        /// <see cref="IceSheetStep"/> m qui suivent le relief. Le trou de pêche est dessiné au-dessus d'elle (<see cref="IceHoleLift"/>).
        /// </summary>
        public const double IceSheetLift = 0.02, IceHoleLift = 0.045, IceSheetStep = 2;

        /// <summary>Couleur de la nappe de glace (bleu très pâle, un peu de blanc de neige).</summary>
        public const double IceSheetR = 0.80, IceSheetG = 0.89, IceSheetB = 0.95;

        /// <summary>
        /// V3.23.14 : mailles de la nappe de glace sur le polygone <paramref name="polygon"/> (bande du lac) : carrés de <see cref="IceSheetStep"/>
        /// m de la boîte du polygone, rognés à elle, gardés si leur centre est dans le polygone (la bande est un rectangle : toutes les mailles
        /// de la boîte). Coins (x0, z0, x1, z1) en mètres, dans un ordre stable.
        /// </summary>
        public static IReadOnlyList<(double X0, double Z0, double X1, double Z1)> IceSheetCells(IReadOnlyList<(double X, double Z)> polygon)
        {
            if (polygon is null) throw new ArgumentNullException(nameof(polygon));
            var cells = new List<(double, double, double, double)>();
            if (polygon.Count < 3) return cells;
            double minX = double.MaxValue, minZ = double.MaxValue, maxX = double.MinValue, maxZ = double.MinValue;
            foreach ((double x, double z) in polygon)
            {
                minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                minZ = Math.Min(minZ, z); maxZ = Math.Max(maxZ, z);
            }
            for (double x = minX; x < maxX - 1e-9; x += IceSheetStep)
                for (double z = minZ; z < maxZ - 1e-9; z += IceSheetStep)
                {
                    double x1 = Math.Min(maxX, x + IceSheetStep), z1 = Math.Min(maxZ, z + IceSheetStep);
                    if (Inside((x + x1) / 2, (z + z1) / 2, polygon)) cells.Add((x, z, x1, z1));
                }
            return cells;
        }

        private static bool Inside(double x, double z, IReadOnlyList<(double X, double Z)> poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                if ((poly[i].Z > z) != (poly[j].Z > z) && x < (poly[j].X - poly[i].X) * (z - poly[i].Z) / (poly[j].Z - poly[i].Z) + poly[i].X) inside = !inside;
            return inside;
        }

        /// <summary>Revue Codex de la PR #232 : verdict sur un modèle ; un refus passager (modèle coupé, en fondu) est réexaminé plus tard.</summary>
        public enum Verdict
        {
            Accepted = 0,

            /// <summary>Refus passager : modèle coupé ou matériau découpé ou transparent (peut-être en fondu) ; réexaminé à la recherche suivante.</summary>
            Later = 1,

            /// <summary>Refus définitif : double de neige, ancêtre animé, aucun matériau, matériau absent ou shader qui a sa propre neige.</summary>
            Never = 2,
        }

        /// <summary>
        /// Comme <see cref="Accepts"/>, en distinguant le refus passager (<see cref="Verdict.Later"/> : coupé, file découpée ou transparente) du
        /// refus définitif (<see cref="Verdict.Never"/>).
        /// </summary>
        public static Verdict Judge(string name, bool enabled, bool animated, IReadOnlyList<(string Shader, int Queue)> materials)
        {
            if (materials is null) throw new ArgumentNullException(nameof(materials));
            if (animated || name == OverlayName || materials.Count == 0) return Verdict.Never;
            bool later = !enabled;
            for (int i = 0; i < materials.Count; i++)
            {
                (string shader, int queue) = materials[i];
                if (shader is null) return Verdict.Never;
                for (int k = 0; k < SkippedShaders.Count; k++)
                    if (shader == SkippedShaders[k]) return Verdict.Never;
                if (queue >= CutoutQueue) later = true;
            }
            return later ? Verdict.Later : Verdict.Accepted;
        }

        /// <summary>
        /// Revue Codex de la PR #232 : grille de la couche de neige posée sur le terrain du catalogue (un <c>Terrain</c> d'Unity, sans
        /// MeshRenderer) : pas en mètres pour un côté <paramref name="side"/>, au moins 2 m et au plus <see cref="TerrainSnowCells"/> cases
        /// par côté (moins de 65 536 sommets, maillage de 16 bits, compatible mobile).
        /// </summary>
        public static float TerrainSnowStep(float side) => Math.Max(2f, side / TerrainSnowCells);

        /// <summary>Cases au plus par côté de la couche de neige du terrain.</summary>
        public const int TerrainSnowCells = 200;

        /// <summary>
        /// Un modèle reçoit la neige posée : affiché, pas un double de neige, aucun ancêtre animé (bêtes, objets tenus, parties rigides d'un
        /// modèle animé), et chacun de ses matériaux opaque (file sous <see cref="CutoutQueue"/>) d'un shader qui n'a pas sa propre neige.
        /// </summary>
        public static bool Accepts(string name, bool enabled, bool animated, IReadOnlyList<(string Shader, int Queue)> materials)
        {
            if (materials is null) throw new ArgumentNullException(nameof(materials));
            if (!enabled || animated || name == OverlayName || materials.Count == 0) return false;
            for (int i = 0; i < materials.Count; i++)
            {
                (string shader, int queue) = materials[i];
                if (shader is null || queue >= CutoutQueue) return false;
                for (int k = 0; k < SkippedShaders.Count; k++)
                    if (shader == SkippedShaders[k]) return false;
            }
            return true;
        }

        /// <summary>
        /// Le double de neige se montre : il neige, le modèle est affiché et pas en fondu (son premier matériau est encore opaque ; un obstacle
        /// qui cache le joueur passe en transparent ou est coupé : sa neige le suit).
        /// </summary>
        public static bool OverlayShown(bool snowing, bool enabled, int firstQueue) => snowing && enabled && firstQueue < CutoutQueue;

        /// <summary>L'eau de l'obstacle <paramref name="obstacleId"/> gèle en hiver : seulement la bande praticable du lac.</summary>
        public static bool IceWater(string obstacleId) => obstacleId != null && obstacleId.IndexOf(WalkableIceTag, StringComparison.Ordinal) >= 0;
    }
}
