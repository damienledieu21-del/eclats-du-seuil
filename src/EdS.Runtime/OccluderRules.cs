using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>
    /// V1.10 (essai 10 de Damien sous Unity, 5 novembre 2026 : « les murs ne passent pas en fondu », « la caméra passe dans les poutres ») :
    /// règles, sans Unity, du décor qui cache le joueur. Un décor qui se trouve entre la caméra et le corps du joueur (pieds, milieu ou tête,
    /// et plus seulement la tête) devient transparent (<see cref="FadeAlpha"/>) au lieu de s'abaisser ou de disparaître d'un coup ; un décor
    /// « au-dessus » (poutres d'une pièce, toit sous lequel on se tient) disparaît en fondu dès que la caméra arrive à sa hauteur, pour
    /// qu'elle ne passe jamais dedans. Affichage seulement : rien de cela ne touche au moteur.
    /// </summary>
    public static class OccluderRules
    {
        /// <summary>Opacité d'un décor qui cache le joueur : assez pour deviner le mur, assez peu pour voir le personnage.</summary>
        public const double FadeAlpha = 0.25;

        /// <summary>Marge (m) sous un décor au-dessus : la caméra qui arrive à moins de cette hauteur sous lui le fait disparaître.</summary>
        public const double OverheadMargin = 0.35;

        /// <summary>Vitesse du fondu, en opacité par seconde (un quart de seconde de l'opaque au transparent).</summary>
        public const double FadeSpeed = 4.0;

        /// <summary>Sous cette opacité, le décor n'est plus dessiné du tout.</summary>
        public const double HiddenBelow = 0.02;

        /// <summary>
        /// Points du corps regardés, en mètres au-dessus du milieu du corps affiché (les pieds plus 1 m) : bas des jambes, milieu, tête.
        /// Avant V1.10, seule la tête comptait : un mur qui cachait les jambes et le buste restait opaque.
        /// </summary>
        public static IReadOnlyList<double> BodyPoints => Body;

        // Revue Codex de la PR #97 : un tableau parcouru par indice (un foreach sur IReadOnlyList allouerait son énumérateur à chaque appel).
        private static readonly double[] Body = { -0.7, 0.0, 1.0 };

        /// <summary>Hystérésis (m) du décor au-dessus : la caméra doit redescendre de plus que cela pour le faire revenir (pas d'oscillation).</summary>
        public const double OverheadHysteresis = 0.1;

        /// <summary>La caméra (à la hauteur <paramref name="cameraY"/>) est-elle à hauteur d'un décor au-dessus dont le bas est <paramref name="bottom"/> ?</summary>
        public static bool Overhead(double cameraY, double bottom) => cameraY > bottom - OverheadMargin;

        /// <summary>
        /// Même question, avec hystérésis (relecture de la PR #97) : déjà à sa hauteur (<paramref name="wasAtHeight"/>), la caméra le reste
        /// tant qu'elle ne redescend pas de plus de <see cref="OverheadHysteresis"/> sous le seuil d'entrée.
        /// </summary>
        public static bool Overhead(double cameraY, double bottom, bool wasAtHeight) =>
            wasAtHeight ? cameraY > bottom - OverheadMargin - OverheadHysteresis : Overhead(cameraY, bottom);

        /// <summary>Le segment [<paramref name="a"/>, <paramref name="b"/>] traverse-t-il la boîte alignée [<paramref name="min"/>, <paramref name="max"/>] ? (méthode des dalles)</summary>
        public static bool SegmentHitsBox((double X, double Y, double Z) a, (double X, double Y, double Z) b, (double X, double Y, double Z) min,
            (double X, double Y, double Z) max)
        {
            // Revue Codex de la PR #97 : sans aucune allocation (appelé jusqu'à trois fois par décor et par image) : un axe à la fois.
            double t0 = 0, t1 = 1;
            return Slab(a.X, b.X - a.X, min.X, max.X, ref t0, ref t1) && Slab(a.Y, b.Y - a.Y, min.Y, max.Y, ref t0, ref t1)
                && Slab(a.Z, b.Z - a.Z, min.Z, max.Z, ref t0, ref t1);
        }

        /// <summary>Une dalle de la méthode des dalles : resserre [t0, t1] sur l'axe ; false si le segment la manque.</summary>
        private static bool Slab(double start, double delta, double lo, double hi, ref double t0, ref double t1)
        {
            if (Math.Abs(delta) < 1e-9) return start >= lo && start <= hi;
            double u = (lo - start) / delta, v = (hi - start) / delta;
            if (u > v) (u, v) = (v, u);
            t0 = Math.Max(t0, u);
            t1 = Math.Min(t1, v);
            return t0 <= t1;
        }

        /// <summary>
        /// Le décor (boîte [<paramref name="min"/>, <paramref name="max"/>]) cache-t-il le joueur, vu de <paramref name="camera"/> : est-il
        /// entre la caméra et l'un des points du corps (<see cref="BodyPoints"/>, au-dessus du milieu du corps <paramref name="player"/>) ?
        /// </summary>
        public static bool MasksBody((double X, double Y, double Z) camera, (double X, double Y, double Z) player, (double X, double Y, double Z) min,
            (double X, double Y, double Z) max)
        {
            for (int i = 0; i < Body.Length; i++)
                if (SegmentHitsBox(camera, (player.X, player.Y + Body[i], player.Z), min, max)) return true;
            return false;
        }

        /// <summary>
        /// V2.53 (audit des performances) : boîte qui contient tous les segments de <see cref="MasksBody"/> (caméra et points du corps).
        /// Un décor dont la boîte ne la touche pas ne peut pas cacher le joueur : un seul test par décor au lieu de trois segments
        /// (des milliers de décors par image dans le Bourg).
        /// </summary>
        public static ((double X, double Y, double Z) Min, (double X, double Y, double Z) Max) Reach((double X, double Y, double Z) camera,
            (double X, double Y, double Z) player)
        {
            double low = player.Y + Body[0], high = player.Y + Body[Body.Length - 1];
            return ((Math.Min(camera.X, player.X), Math.Min(camera.Y, low), Math.Min(camera.Z, player.Z)),
                (Math.Max(camera.X, player.X), Math.Max(camera.Y, high), Math.Max(camera.Z, player.Z)));
        }

        /// <summary>Deux boîtes alignées se touchent-elles (bords compris) ?</summary>
        public static bool Overlap((double X, double Y, double Z) aMin, (double X, double Y, double Z) aMax, (double X, double Y, double Z) bMin,
            (double X, double Y, double Z) bMax) =>
            aMin.X <= bMax.X && aMax.X >= bMin.X && aMin.Y <= bMax.Y && aMax.Y >= bMin.Y && aMin.Z <= bMax.Z && aMax.Z >= bMin.Z;

        /// <summary>
        /// V3.00 (essai sur le PC du 3 décembre 2026 : au combat du réveil, la caméra se posait sur le toit du porche d'une maison près du
        /// moulin ; le toit remplissait le bas de l'écran et cachait le loup) : marge (m) autour de ce que l'on voit d'un modèle (porche,
        /// avant-toit, enseigne compris) dans laquelle la caméra le fait passer en transparence.
        /// </summary>
        public const double ShellMargin = 0.4;

        /// <summary>
        /// V3.00 : la caméra (<paramref name="camera"/>) est-elle dans ce que l'on voit d'un modèle (<paramref name="min"/> –
        /// <paramref name="max"/>, élargi de <see cref="ShellMargin"/>) ? Alors il passe en transparence, comme un décor qui cache le joueur :
        /// une caméra posée sur un toit en appentis, ou contre un avant-toit, ne voit plus que lui.
        /// </summary>
        public static bool CameraInside((double X, double Y, double Z) camera, (double X, double Y, double Z) min, (double X, double Y, double Z) max) =>
            camera.X >= min.X - ShellMargin && camera.X <= max.X + ShellMargin && camera.Y >= min.Y - ShellMargin && camera.Y <= max.Y + ShellMargin
            && camera.Z >= min.Z - ShellMargin && camera.Z <= max.Z + ShellMargin;

        /// <summary>
        /// Opacité visée : 0 pour un décor au-dessus atteint par la caméra (ou un toit sous lequel on se tient), <see cref="FadeAlpha"/> pour
        /// un décor qui cache le joueur, 1 sinon.
        /// </summary>
        public static double Target(bool masks, bool hidden) => hidden ? 0 : masks ? FadeAlpha : 1;

        /// <summary>Opacité après <paramref name="deltaTime"/> secondes, en allant vers <paramref name="target"/> à <see cref="FadeSpeed"/>.</summary>
        public static double Step(double current, double target, double deltaTime)
        {
            if (double.IsNaN(current)) current = 1;
            double step = Math.Max(0, deltaTime) * FadeSpeed;
            double next = current < target ? Math.Min(target, current + step) : Math.Max(target, current - step);
            return Math.Max(0, Math.Min(1, next));
        }

        /// <summary>Le décor est-il encore dessiné à l'opacité <paramref name="alpha"/> ?</summary>
        public static bool Shown(double alpha) => alpha > HiddenBelow;

        /// <summary>Le décor est-il en train de passer en transparence (matériaux transparents à mettre) ?</summary>
        public static bool Clear(double alpha) => alpha < 0.999;

        // --- V3.23.25 : feuillage et grands arbres plus effacés -------------------------------------------------------------------------

        /// <summary>
        /// V3.23.25 (essai automatique du 19 décembre 2026, « Marais — roselières » : un saule entre la caméra et le héros, passé à 25 %,
        /// couvrait encore près de la moitié de l'écran ; ses feuilles en couches, sans écriture de profondeur, s'additionnent presque jusqu'au
        /// plein) : distance (m) de la caméra au décor sous laquelle il est « tout près » (il remplit l'écran) : opacité la plus basse.
        /// </summary>
        public const double NearDistance = 3.0;

        /// <summary>V3.23.25 : distance (m) au-delà de laquelle un feuillage ou un arbre garde son opacité de loin.</summary>
        public const double FarDistance = 10.0;

        /// <summary>V3.23.25 : opacité d'un feuillage (feuilles, aiguilles, branches fines) loin de la caméra ; tout près, il disparaît (0).</summary>
        public const double FoliageFarAlpha = 0.06;

        /// <summary>V3.23.25 : opacité d'un arbre dont feuilles et tronc partagent une matière (modèle d'une pièce), tout près de la caméra.</summary>
        public const double PlantNearAlpha = 0.08;

        /// <summary>V3.23.25 : même arbre, loin de la caméra (on devine encore sa silhouette et son tronc).</summary>
        public const double PlantFarAlpha = 0.15;

        /// <summary>
        /// V3.23.25 : temps (s) pendant lequel un décor qui vient de cacher le héros reste effacé (un décor au bord de la ligne de vue ne
        /// clignote plus d'une image à l'autre).
        /// </summary>
        public const double MaskHold = 0.3;

        /// <summary>V3.23.25 : vitesse du retour au plein (par seconde : une demi-seconde), plus douce que l'effacement (<see cref="FadeSpeed"/>).</summary>
        public const double ReturnSpeed = 2.0;

        private static readonly string[] FoliageWords = { "leaf", "leaves", "foliage", "feuill", "needle", "aiguille", "twig", "brindille", "branch", "rameau" };
        // Relecture indépendante de la PR #397 : seulement des mots sûrs (« wood », « bois » nomment souvent l'atlas entier d'un arbre d'une
        // pièce, « stem » se trouve dans « system »).
        private static readonly string[] BarkWords = { "bark", "ecorce", "écorce", "trunk", "tronc" };

        /// <summary>
        /// V3.23.25 : genre d'une matière d'un décor qui peut cacher le héros. Hors d'un arbre ou d'une plante déclaré
        /// (<paramref name="plant"/>) : toujours <see cref="FadeKind.Solid"/> (relecture indépendante de la PR #397 : mousse ou lierre sur un
        /// rocher ou un mur, « rock_leaf_moss », restent à 25 %). Dans une plante : un nom de feuillage (matière ou texture : « leaf »,
        /// « feuill », « needle », « twig », « branch »…, ou « …_Feuillage » de l'atelier) ou une matière découpée par la transparence
        /// (<paramref name="alphaClip"/>) fait un <see cref="FadeKind.Foliage"/> ; une écorce (« bark », « ecorce », « trunk », « tronc »)
        /// reste <see cref="FadeKind.Solid"/> (on devine le tronc) ; le reste (feuilles et tronc dans une seule matière, atlas « Wood »
        /// compris) est <see cref="FadeKind.Plant"/>.
        /// </summary>
        public static FadeKind KindOf(string? material, string? texture, bool alphaClip, bool plant)
        {
            if (!plant) return FadeKind.Solid;
            if (alphaClip || Has(material, FoliageWords) || Has(texture, FoliageWords)) return FadeKind.Foliage;
            if (Has(material, BarkWords) || Has(texture, BarkWords)) return FadeKind.Solid;
            return FadeKind.Plant;
        }

        private static bool Has(string? name, string[] words)
        {
            if (string.IsNullOrEmpty(name)) return false;
            for (int i = 0; i < words.Length; i++)
                if (name!.IndexOf(words[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>
        /// V3.23.25 : opacité d'une matière du genre <paramref name="kind"/> quand son décor cache le héros, la caméra à
        /// <paramref name="distance"/> m du décor. Solide (murs, rochers, troncs) : <see cref="FadeAlpha"/>, inchangé (25 %, retenu par
        /// Damien). Feuillage : de 0 (tout près : il disparaît) à <see cref="FoliageFarAlpha"/> (loin). Arbre d'une seule matière : de
        /// <see cref="PlantNearAlpha"/> à <see cref="PlantFarAlpha"/>. Entre <see cref="NearDistance"/> et <see cref="FarDistance"/>, linéaire.
        /// </summary>
        public static double FadeAlphaFor(FadeKind kind, double distance)
        {
            if (kind == FadeKind.Solid) return FadeAlpha;
            double s = double.IsNaN(distance) ? 0 : Math.Max(0, Math.Min(1, (distance - NearDistance) / (FarDistance - NearDistance)));
            return kind == FadeKind.Foliage ? FoliageFarAlpha * s : PlantNearAlpha + (PlantFarAlpha - PlantNearAlpha) * s;
        }

        /// <summary>
        /// V3.23.25 : opacité affichée d'une matière : <paramref name="floor"/> (son opacité effacée, <see cref="FadeAlphaFor"/>, ou 0 pour
        /// un décor au-dessus) mélangée au plein selon l'avancée <paramref name="progress"/> (1 : plein, 0 : tout effacé).
        /// </summary>
        public static double Mix(double progress, double floor)
        {
            double p = double.IsNaN(progress) ? 1 : Math.Max(0, Math.Min(1, progress));
            double f = double.IsNaN(floor) ? FadeAlpha : Math.Max(0, Math.Min(1, floor));
            return f + (1 - f) * p;
        }

        /// <summary>
        /// V3.23.25 : avancée du fondu (1 : plein, 0 : effacé) après <paramref name="deltaTime"/> s : vers 0 à <see cref="FadeSpeed"/> tant
        /// que le décor cache le héros (<paramref name="masked"/>), vers 1 à <see cref="ReturnSpeed"/> sinon (retour progressif).
        /// </summary>
        public static double Advance(double progress, bool masked, double deltaTime)
        {
            double p = double.IsNaN(progress) ? 1 : Math.Max(0, Math.Min(1, progress));
            double dt = Math.Max(0, deltaTime);
            return masked ? Math.Max(0, p - dt * FadeSpeed) : Math.Min(1, p + dt * ReturnSpeed);
        }

        /// <summary>
        /// V3.23.25 : temps de maintien restant (s) après <paramref name="deltaTime"/> : <see cref="MaskHold"/> quand le décor cache le héros
        /// cette image, sinon le temps d'avant moins <paramref name="deltaTime"/> (jamais sous 0). Le décor reste effacé tant qu'il en reste
        /// (<see cref="Held"/>).
        /// </summary>
        public static double Hold(bool masksNow, double held, double deltaTime) =>
            masksNow ? MaskHold : Math.Max(0, (double.IsNaN(held) ? 0 : held) - Math.Max(0, deltaTime));

        /// <summary>V3.23.25 : le décor compte-t-il encore comme cachant le héros (il le cache, ou son maintien n'est pas fini) ?</summary>
        public static bool Held(bool masksNow, double held) => masksNow || held > 0;

        /// <summary>V3.23.25 : distance (m) d'un point à une boîte alignée (0 dedans).</summary>
        public static double DistanceToBox((double X, double Y, double Z) point, (double X, double Y, double Z) min, (double X, double Y, double Z) max)
        {
            double dx = Math.Max(0, Math.Max(min.X - point.X, point.X - max.X));
            double dy = Math.Max(0, Math.Max(min.Y - point.Y, point.Y - max.Y));
            double dz = Math.Max(0, Math.Max(min.Z - point.Z, point.Z - max.Z));
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }

    /// <summary>V3.23.25 : genre d'une matière d'un décor qui passe en fondu (<see cref="OccluderRules.KindOf"/>).</summary>
    public enum FadeKind
    {
        /// <summary>Mur, rocher, tronc, écorce : 25 % (on le devine).</summary>
        Solid = 0,

        /// <summary>Arbre ou plante dont feuilles et tronc partagent une matière : plus effacé qu'un mur.</summary>
        Plant = 1,

        /// <summary>Feuilles, aiguilles, branches fines : presque effacées, absentes tout près de la caméra.</summary>
        Foliage = 2,
    }
}
