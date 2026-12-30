using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>
    /// Essai réaliste 9 (Damien, 29 octobre 2026 : « je n'aime pas les vues de caméra », « elle bouge mal » ; style choisi : World of
    /// Warcraft) : règles de la caméra, sans Unity. La caméra tourne autour du personnage (orientation, inclinaison, distance réglées
    /// séparément), ne tourne jamais toute seule ; la molette rapproche ou éloigne d'une part de la distance, du très près au loin ; la
    /// souris l'oriente et l'incline. Angles en degrés, distances en mètres.
    /// </summary>
    public static class CameraRules
    {
        /// <summary>Distance la plus proche (presque à l'épaule) et la plus lointaine.</summary>
        public const double MinDistance = 1.6, MaxDistance = 24.0;

        /// <summary>Distance la plus lointaine dans une pièce (intérieurs) : la caméra reste dans la maison.</summary>
        public const double IndoorMaxDistance = 8.0;

        /// <summary>V3.28.0 : distance de départ dans un dessous (m) : la salle autour du héros, pas vue de dehors.</summary>
        public const double DungeonDistance = 5.5;

        /// <summary>Inclinaison : un peu par en dessous (on lève les yeux) jusqu'à presque à la verticale.</summary>
        public const double MinPitch = -10.0, MaxPitch = 80.0;

        /// <summary>Réglage de départ : derrière le personnage, un peu au-dessus.</summary>
        public const double DefaultPitch = 22.0, DefaultDistance = 8.0;

        /// <summary>Part de la distance gagnée ou perdue par cran de molette (15 %).</summary>
        public const double ZoomStep = 0.85;

        /// <summary>Hauteur minimale de la caméra au-dessus du sol où l'on marche.</summary>
        public const double GroundClearance = 0.35;

        /// <summary>Sensibilité de la souris : de la moitié au double.</summary>
        public const double MinSensitivity = 0.5, MaxSensitivity = 2.0;

        /// <summary>Degrés par seconde des touches qui tournent la vue (A / E), tenues.</summary>
        public const double TurnSpeed = 110.0;

        /// <summary>Distance après <paramref name="notches"/> crans de molette (positif : plus près), bornée.</summary>
        public static double Zoom(double distance, double notches, bool indoors)
        {
            if (double.IsNaN(distance) || double.IsNaN(notches)) return DefaultDistance;
            return Clamp(distance * Math.Pow(ZoomStep, notches), MinDistance, indoors ? IndoorMaxDistance : MaxDistance);
        }

        /// <summary>
        /// Rapprochement au doigt (pincement) : <paramref name="viewDelta"/> de 1 couvre toute la plage, de la plus lointaine à la plus
        /// proche (positif : plus près).
        /// </summary>
        public static double Pinch(double distance, double viewDelta, bool indoors) =>
            Zoom(distance, viewDelta * Math.Log(MinDistance / MaxDistance) / Math.Log(ZoomStep), indoors);

        /// <summary>
        /// Inclinaison après un mouvement vertical de la souris (<paramref name="mouseY"/> positif : souris vers le haut, on lève les yeux,
        /// la caméra descend), selon la sensibilité ; inversée sur demande.
        /// </summary>
        public static double Tilt(double pitch, double mouseY, double sensitivity, bool invert)
        {
            if (double.IsNaN(pitch)) return DefaultPitch;
            if (double.IsNaN(mouseY)) return Clamp(pitch, MinPitch, MaxPitch);
            return Clamp(pitch - mouseY * 2.0 * Sensitivity(sensitivity) * (invert ? -1 : 1), MinPitch, MaxPitch);
        }

        /// <summary>Inclinaison après <paramref name="degrees"/> degrés demandés au doigt (positif : la caméra monte), bornée.</summary>
        public static double Incline(double pitch, double degrees) =>
            double.IsNaN(pitch) ? DefaultPitch : double.IsNaN(degrees) ? Clamp(pitch, MinPitch, MaxPitch) : Clamp(pitch + degrees, MinPitch, MaxPitch);

        /// <summary>Sensibilité bornée (1 si elle n'est pas un nombre).</summary>
        public static double Sensitivity(double sensitivity) =>
            double.IsNaN(sensitivity) ? 1.0 : Clamp(sensitivity, MinSensitivity, MaxSensitivity);

        /// <summary>Hauteur du point visé au-dessus des pieds : la tête de près (1,6 m), la poitrine de loin (1,2 m).</summary>
        public static double TargetHeight(double distance) =>
            1.6 - 0.4 * Clamp((distance - MinDistance) / (MaxDistance - MinDistance), 0, 1);

        /// <summary>
        /// Distance réellement tenue : par en dessous, la caméra se rapproche pour rester au-dessus du sol (<see cref="GroundClearance"/>),
        /// comme dans World of Warcraft quand la caméra touche le sol.
        /// </summary>
        public static double GroundSafeDistance(double distance, double pitch, double targetHeight)
        {
            if (pitch >= 0) return distance;
            double drop = Math.Sin(-pitch * Math.PI / 180.0);
            double room = targetHeight - GroundClearance;
            if (drop <= 1e-9) return distance;   // relecture : à peine sous l'horizontale, aucune contrainte
            if (room <= 0) return Math.Min(distance, MinDistance);
            return Math.Max(Math.Min(distance, MinDistance), Math.Min(distance, room / drop));
        }

        /// <summary>Position de la caméra par rapport au point visé (x vers l'est, y vers le haut, z vers le nord).</summary>
        public static (double X, double Y, double Z) Offset(double yaw, double pitch, double distance)
        {
            double y = yaw * Math.PI / 180.0, p = pitch * Math.PI / 180.0;
            double flat = Math.Cos(p) * distance;
            return (-Math.Sin(y) * flat, Math.Sin(p) * distance, -Math.Cos(y) * flat);
        }

        /// <summary>
        /// Vue « derrière le personnage » (0 à 1) : 1 quand la caméra est basse (inclinaison de 15° et moins), 0 quand elle est haute (70° et
        /// plus). Au-delà de la moitié, reculer marche à reculons (le personnage garde son orientation), comme dans World of Warcraft.
        /// </summary>
        public static double Behind(double pitch) => Clamp((70.0 - pitch) / 55.0, 0, 1);

        /// <summary>
        /// Sous-lot V2.12.6 (essai du 9 novembre 2026 : « la caméra traverse les maisons du bourg ») : rayon de la caméra contre les murs (son
        /// plan proche est à 0,1 m, champ de 50°), plancher technique de la distance (5 cm ; revue Codex de la PR #128 : la distance libre
        /// prime, un mur réel plus proche le fait passer dessous) et vitesse de retour (par seconde) une fois le mur passé.
        /// </summary>
        public const double CollisionRadius = 0.3, CollisionMinDistance = 0.05, CollisionReturnSpeed = 4.0;

        /// <summary>
        /// V2.96 (essai joué du 2 décembre 2026, défaut 19 : la caméra passe dans le héros près des murs des ruines, se colle tout près
        /// face à lui ; à la forge, le bouclier bouche la moitié de l'écran) : distance (m) en deçà de laquelle un mur derrière le héros fait
        /// monter la caméra au-dessus de lui (<see cref="RaisedPitch"/>), pas de l'inclinaison essayée (degrés), inclinaison la plus haute.
        /// </summary>
        public const double CrowdedDistance = 2.4, RaiseStep = 8.0, RaiseMax = 50.0;

        /// <summary>
        /// V2.99 (défauts 12 et 13 de l'essai du 3 décembre 2026 : le héros reculé contre le mur d'une maison, la vue montait jusqu'à 74° et
        /// regardait droit en bas à un mètre de sa tête ; sous l'auvent de la forge, elle montait très haut) : la vue monte au plus de
        /// <see cref="RaiseMax"/>° (50°), et seulement si la montée laisse au moins <see cref="RaisedRoom"/> m (1,2 m) à la caméra ; sinon elle
        /// garde l'inclinaison du joueur, et le corps du héros, presque sur la caméra, ne se dessine plus (<see cref="HideBodyWithin"/>).
        /// </summary>
        public const double RaisedRoom = 1.2;

        /// <summary>V2.99 : distance (m) de la caméra au point visé en deçà de laquelle le corps du héros ne se dessine plus (son ombre reste).</summary>
        public const double HideBodyWithin = 0.9;

        /// <summary>
        /// V2.96 (défaut 19) : inclinaison à montrer quand la distance libre <paramref name="clearAt"/>(inclinaison) est trop courte pour
        /// <paramref name="wanted"/> m (au plus <see cref="CrowdedDistance"/>) : la caméra monte par pas de <see cref="RaiseStep"/>° jusqu'à
        /// <see cref="RaiseMax"/>°, et garde la première inclinaison qui laisse assez de place, sinon celle qui en laisse le plus (un quart de
        /// mètre de mieux au moins). L'inclinaison choisie par le joueur reste la sienne : seule la vue monte.
        /// </summary>
        public static double RaisedPitch(double pitch, double wanted, Func<double, double> clearAt)
        {
            if (clearAt is null) throw new ArgumentNullException(nameof(clearAt));
            double need = Math.Min(wanted, CrowdedDistance), best = pitch, bestClear = clearAt(pitch);
            if (!(bestClear < need)) return pitch;
            for (double p = pitch + RaiseStep; p <= RaiseMax + 1e-9; p += RaiseStep)
            {
                double c = clearAt(p);
                if (c > bestClear + 0.25)
                {
                    best = p;
                    bestClear = c;
                }
                if (bestClear >= need) break;
            }
            // V2.99 : une montée qui laisse moins de RaisedRoom ne montre que le haut de la tête : la vue reste.
            return bestClear >= Math.Min(need, RaisedRoom) ? best : pitch;
        }

        /// <summary>
        /// V3.16 (défaut 8 de l'essai complet du 10 décembre 2026 : « au pied du moulin, la caméra se colle au mur : pendant tout un combat, le
        /// loup n'est jamais visible » ; « près des bâtiments, la caméra descend au ras du sol ») : pas (degrés) et écart le plus grand dont la
        /// vue tourne autour du héros quand un mur derrière lui la colle à sa tête et que la montée (<see cref="RaisedPitch"/>) ne suffit pas.
        /// </summary>
        public const double SwingStep = 15.0, SwingMax = 60.0;

        /// <summary>
        /// V3.16 : écart d'orientation (degrés, signé) à ajouter à la vue quand la distance libre <paramref name="clearAt"/>(orientation) est
        /// trop courte pour <paramref name="wanted"/> m (au plus <see cref="CrowdedDistance"/>) : la vue essaie +15°, −15°, +30°, −30°… jusqu'à
        /// <see cref="SwingMax"/>, et garde le premier écart qui laisse assez de place, sinon celui qui en laisse le plus (un quart de mètre de
        /// mieux au moins), s'il laisse au moins <see cref="RaisedRoom"/> ; 0 sinon. L'orientation choisie par le joueur reste la sienne.
        /// </summary>
        public static double SwingYaw(double yaw, double wanted, Func<double, double> clearAt)
        {
            if (clearAt is null) throw new ArgumentNullException(nameof(clearAt));
            double need = Math.Min(wanted, CrowdedDistance), best = 0, bestClear = clearAt(Wrap(yaw));
            if (!(bestClear < need)) return 0;
            for (double step = SwingStep; step <= SwingMax + 1e-9; step += SwingStep)
                for (int side = 0; side < 2; side++)
                {
                    double offset = side == 0 ? step : -step;
                    double c = clearAt(Wrap(yaw + offset));
                    if (c > bestClear + 0.25)
                    {
                        best = offset;
                        bestClear = c;
                    }
                    if (bestClear >= need) return best;
                }
            return bestClear >= Math.Min(need, RaisedRoom) ? best : 0;
        }

        /// <summary>V2.99 (défauts 12 et 13) : le corps du héros se dessine-t-il, la caméra étant à <paramref name="distance"/> m du point visé ?</summary>
        public static bool BodyShown(double distance) => !(distance < HideBodyWithin);

        /// <summary>
        /// V2.99 (relecture indépendante de la PR #316 : une caméra qui oscille autour de 0,9 m faisait clignoter le corps) : écart (m) au-delà de
        /// <see cref="HideBodyWithin"/> avant que le corps effacé ne revienne.
        /// </summary>
        public const double ShowBodyAgainMargin = 0.15;

        /// <summary>
        /// V2.99 : comme <see cref="BodyShown(double)"/>, avec une hystérésis : un corps dessiné s'efface en deçà de <see cref="HideBodyWithin"/> ;
        /// effacé (<paramref name="shown"/> faux), il ne revient qu'au-delà de <see cref="HideBodyWithin"/> + <see cref="ShowBodyAgainMargin"/>.
        /// </summary>
        public static bool BodyShown(double distance, bool shown) =>
            shown ? BodyShown(distance) : !(distance <= HideBodyWithin + ShowBodyAgainMargin);

        /// <summary>
        /// V2.99 (défaut 14 de l'essai du 3 décembre 2026 : un villageois entre la caméra et le héros le cachait ; seuls les décors s'effaçaient) :
        /// marge (m) ajoutée au rayon d'un passant autour de la ligne caméra–héros, et distance (m) au héros en deçà de laquelle un passant reste
        /// toujours dessiné (celui à qui l'on parle, qui marche à côté).
        /// </summary>
        public const double PasserMargin = 0.35, PasserKeptNear = 1.2;

        /// <summary>V2.99 (relecture indépendante de la PR #316 : deux rayons différents) : rayon (m) du corps d'un passant, PNJ comme habitant.</summary>
        public const double PasserRadius = 0.35;

        /// <summary>
        /// V2.99 (défaut 14) : un passant (corps vertical de rayon <paramref name="radius"/> m en (<paramref name="x"/>, <paramref name="z"/>), haut
        /// jusqu'à <paramref name="top"/>) cache-t-il le héros (point visé (<paramref name="heroX"/>, <paramref name="heroY"/>, <paramref name="heroZ"/>))
        /// à la caméra (<paramref name="cameraX"/>, <paramref name="cameraY"/>, <paramref name="cameraZ"/>) ? Vu de dessus : assez près de la ligne qui
        /// va de l'une à l'autre, entre les deux, et pas tout contre le héros ; relecture indépendante de la PR #316 : et la ligne passe à sa hauteur
        /// (une caméra haute voit par-dessus la tête d'un passant proche d'elle).
        /// </summary>
        public static bool HidesHero(double cameraX, double cameraY, double cameraZ, double heroX, double heroY, double heroZ, double x, double z,
            double radius, double top) => HidesHero(cameraX, cameraY, cameraZ, heroX, heroY, heroZ, x, z, radius, top, PasserKeptNear);

        /// <summary>
        /// V3.27.1 (essai joué du 29 décembre 2026 : Cendre, qui suit le héros, se tenait entre la caméra et lui) : distance (m) au héros en deçà de laquelle un
        /// compagnon reste dessiné. Bien moins qu'un passant : il marche dans ses pas, on ne lui parle pas pour autant.
        /// </summary>
        public const double CompanionKeptNear = 0.45;

        /// <summary>V3.27.1 : temps (s) avant qu'un compagnon effacé ne revienne : au bord de la ligne de vue, il ne clignote pas.</summary>
        public const float CompanionReturn = 0.35f;

        /// <summary>
        /// V3.27.1 : ce qui reste de l'effacement d'un compagnon : <see cref="CompanionReturn"/> tant qu'il cache le héros (<paramref name="hides"/>), puis il
        /// s'écoule ; effacé tant qu'il en reste.
        /// </summary>
        public static float CompanionHold(bool hides, float left, float seconds) =>
            hides ? CompanionReturn : Math.Max(0f, (left > 0f ? left : 0f) - (seconds > 0f ? seconds : 0f));

        /// <summary>V3.27.1 : la même question, qui est à moins de <paramref name="keptNear"/> m du héros restant toujours dessiné.</summary>
        public static bool HidesHero(double cameraX, double cameraY, double cameraZ, double heroX, double heroY, double heroZ, double x, double z,
            double radius, double top, double keptNear)
        {
            double sx = heroX - cameraX, sz = heroZ - cameraZ, length2 = sx * sx + sz * sz;
            double hx = x - heroX, hz = z - heroZ;
            if (hx * hx + hz * hz < keptNear * keptNear) return false;
            if (length2 < 1e-6) return false;
            double t = ((x - cameraX) * sx + (z - cameraZ) * sz) / length2;
            if (t <= 0.0 || t >= 1.0) return false;
            if (cameraY + t * (heroY - cameraY) > top) return false;   // la ligne passe au-dessus de sa tête
            double px = cameraX + t * sx - x, pz = cameraZ + t * sz - z, reach = radius + PasserMargin;
            return px * px + pz * pz < reach * reach;
        }

        /// <summary>
        /// Revue Codex de la PR #128 : la caméra reste devant le mur réel le plus proche sur son rayon, à au moins un dixième de sa distance
        /// et au plus <see cref="WallGap"/> m de lui (jamais dans un bâtiment).
        /// </summary>
        public const double WallGap = 0.1;

        /// <summary>
        /// V2.90 (essai joué du 1er décembre 2026, défaut 14 : la caméra passe dans les murs, les rochers et les troncs) : hauteur (m) au-dessous
        /// de laquelle un obstacle n'arrête pas la caméra (elle passe au-dessus d'un muret, d'une barrière, d'une souche).
        /// </summary>
        public const double MinBlockHeight = 1.5;

        /// <summary>
        /// V2.90 : part de sa boîte qu'un obstacle doit remplir pour en recevoir une (un long mur en biais n'en reçoit pas). Limite connue
        /// (relecture indépendante de la PR #304) : un bloc compact tourné de 30° ou plus remplit moins que cela (0,54 à 30°, 0,5 à 45°) et
        /// n'arrête pas la caméra.
        /// </summary>
        public const double MinBoxFill = 0.55;

        /// <summary>V2.90 (relecture indépendante de la PR #304) : côté (m) au-dessous duquel un obstacle n'arrête pas la caméra (poteau, piquet).</summary>
        public const double MinBlockSide = 0.8;

        /// <summary>
        /// V2.90 : la boîte qui arrête la caméra pour un obstacle du décor de contour <paramref name="points"/> (au sol) et de sommet
        /// <paramref name="top"/> m ; null s'il est trop bas (<see cref="MinBlockHeight"/>), dégénéré, ou s'il remplit mal sa boîte
        /// (<see cref="MinBoxFill"/> : une boîte autour d'un long mur en biais arrêterait la caméra bien loin du mur).
        /// </summary>
        public static CameraBox? FootprintBox(IReadOnlyList<(double X, double Z)> points, double top)
        {
            if (points == null || points.Count < 3 || !Finite(top) || top < MinBlockHeight) return null;
            double minX = double.MaxValue, minZ = double.MaxValue, maxX = double.MinValue, maxZ = double.MinValue, twice = 0;
            for (int i = 0; i < points.Count; i++)
            {
                (double x, double z) = points[i];
                if (!Finite(x) || !Finite(z)) return null;
                (double nx, double nz) = points[(i + 1) % points.Count];
                twice += x * nz - nx * z;
                minX = Math.Min(minX, x);
                minZ = Math.Min(minZ, z);
                maxX = Math.Max(maxX, x);
                maxZ = Math.Max(maxZ, z);
            }
            double box = (maxX - minX) * (maxZ - minZ);
            if (box <= 1e-6 || Math.Abs(twice) / 2 < MinBoxFill * box || Math.Max(maxX - minX, maxZ - minZ) < MinBlockSide) return null;
            return new CameraBox(minX, 0, minZ, maxX, top, maxZ);
        }

        /// <summary>
        /// Sous-lot V2.12.6 : distance libre derrière le point visé <paramref name="target"/>, dans la direction <paramref name="direction"/>
        /// (celle de <see cref="Offset"/> pour une distance de 1), contre les boîtes des bâtiments <paramref name="boxes"/> élargies du rayon
        /// de la caméra : la caméra se tient devant le premier mur qu'elle rencontrerait, au moins à <see cref="CollisionMinDistance"/> mais
        /// toujours devant le mur réel (<see cref="WallGap"/> ; jamais dans un bâtiment). <see cref="MaxDistance"/> si rien
        /// ne gêne. Une boîte qui contient déjà le point visé ne compte
        /// pas (le fondu du décor s'en charge). Un seul rayon par image, sans allocation ni moteur physique.
        /// </summary>
        public static double ClearDistance((double X, double Y, double Z) target, (double X, double Y, double Z) direction, IReadOnlyList<CameraBox>? boxes)
        {
            double best = MaxDistance;
            if (boxes == null || !Finite(target.X) || !Finite(target.Y) || !Finite(target.Z) || !Finite(direction.X) || !Finite(direction.Y)
                || !Finite(direction.Z)) return best;
            double r = CollisionRadius, wall = double.MaxValue;
            for (int i = 0; i < boxes.Count; i++)
            {
                CameraBox b = boxes[i];
                // Relecture de la PR #128 : seul un point visé dans la boîte réelle (on est dans la maison) l'ignore ; dos au mur, dans la
                // seule marge du rayon, la boîte compte (la caméra reste au plus près, sans traverser le mur).
                if (target.X >= b.MinX && target.X <= b.MaxX && target.Y >= b.MinY && target.Y <= b.MaxY && target.Z >= b.MinZ && target.Z <= b.MaxZ) continue;
                double x0 = b.MinX - r, y0 = b.MinY - r, z0 = b.MinZ - r, x1 = b.MaxX + r, y1 = b.MaxY + r, z1 = b.MaxZ + r;
                double t0 = 0, t1 = best;
                if (target.X >= x0 && target.X <= x1 && target.Y >= y0 && target.Y <= y1 && target.Z >= z0 && target.Z <= z1)
                {
                    // Dans la marge : seul un rayon qui va vers le mur compte (le long du mur ou à l'opposé, rien ne gêne).
                    double u0 = 0, u1 = MaxDistance;
                    if (Slab(target.X, direction.X, b.MinX, b.MaxX, ref u0, ref u1) && Slab(target.Y, direction.Y, b.MinY, b.MaxY, ref u0, ref u1)
                        && Slab(target.Z, direction.Z, b.MinZ, b.MaxZ, ref u0, ref u1))
                    {
                        best = Math.Min(best, Math.Max(0, u0 - r));
                        wall = Math.Min(wall, u0);
                    }
                    continue;
                }
                if (!Slab(target.X, direction.X, x0, x1, ref t0, ref t1) || !Slab(target.Y, direction.Y, y0, y1, ref t0, ref t1)
                    || !Slab(target.Z, direction.Z, z0, z1, ref t0, ref t1)) continue;
                if (t0 < best) best = t0;
                // Entrée dans la boîte réelle (le rayon touche la marge, pas forcément le mur : alors rien de plus).
                double w0 = 0, w1 = MaxDistance;
                if (Slab(target.X, direction.X, b.MinX, b.MaxX, ref w0, ref w1) && Slab(target.Y, direction.Y, b.MinY, b.MaxY, ref w0, ref w1)
                    && Slab(target.Z, direction.Z, b.MinZ, b.MaxZ, ref w0, ref w1))
                    wall = Math.Min(wall, w0);
            }
            // Revue Codex de la PR #128 : le plancher technique ne pousse jamais la caméra jusqu'au mur réel.
            return Math.Min(Math.Max(CollisionMinDistance, best), wall - Math.Min(WallGap, wall * 0.1));
        }

        private static bool Finite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        private static bool Slab(double start, double delta, double lo, double hi, ref double t0, ref double t1)
        {
            if (Math.Abs(delta) < 1e-9) return start >= lo && start <= hi;
            double u = (lo - start) / delta, v = (hi - start) / delta;
            if (u > v) (u, v) = (v, u);
            if (u > t0) t0 = u;
            if (v < t1) t1 = v;
            return t0 <= t1;
        }

        /// <summary>
        /// Sous-lot V2.12.6 : distance libre affichée. Un mur qui se rapproche la ramène tout de suite (on ne voit jamais l'intérieur d'un
        /// mur) ; un mur qui s'éloigne la laisse revenir en douceur (<see cref="CollisionReturnSpeed"/>), sans à-coup.
        /// </summary>
        public static double SettleClear(double shown, double clear, double deltaTime)
        {
            if (double.IsNaN(clear)) return double.IsNaN(shown) ? MaxDistance : shown;
            if (double.IsNaN(shown) || clear <= shown) return clear;
            double dt = double.IsNaN(deltaTime) || deltaTime < 0 ? 0 : deltaTime;
            return shown + (clear - shown) * (1.0 - Math.Exp(-CollisionReturnSpeed * dt));
        }

        /// <summary>
        /// Sous-lot V2.24 (revue Codex de la PR #144, accord de Damien : « Ok pour corriger la caméra ») : pas (m) des points du rayon de la
        /// caméra comparés au sol affiché, et nombre de demi-pas pour affiner le premier point sous le sol.
        /// </summary>
        public const double TerrainStep = 0.5;

        private const int TerrainRefine = 6;

        /// <summary>
        /// Sous-lot V2.24 : vitesse (par seconde) à laquelle la caméra se rapproche quand une colline passe entre elle et le personnage :
        /// rapide mais sans saut (le relief, lui, peut changer d'un coup quand une crête croise le rayon) ; elle revient ensuite à
        /// <see cref="CollisionReturnSpeed"/>.
        /// </summary>
        public const double TerrainApproachSpeed = 14.0;

        /// <summary>
        /// Sous-lot V2.24 (revue Codex de la PR #144) : distance libre derrière le point visé <paramref name="target"/>, dans la direction
        /// <paramref name="direction"/> (celle de <see cref="Offset"/> pour une distance de 1), contre le sol affiché <paramref name="ground"/>
        /// (hauteur en x, z ; le relief des Vallons, les collines hors de l'aire) : tous les points du rayon jusqu'à la distance rendue restent
        /// au moins à <see cref="GroundClearance"/> au-dessus du sol (rien ne cache le personnage, la caméra n'est jamais sous une colline).
        /// <paramref name="limit"/> (au plus <see cref="MaxDistance"/>) si rien ne gêne, ou sans sol, ou si le point visé est lui-même trop
        /// bas (rien à protéger). Points tous les <see cref="TerrainStep"/> m, premier point gênant affiné par dichotomie ; sans allocation
        /// (un délégué gardé par l'appelant).
        /// </summary>
        public static double TerrainClearDistance((double X, double Y, double Z) target, (double X, double Y, double Z) direction,
            Func<double, double, double>? ground, double limit = MaxDistance)
        {
            double max = Finite(limit) ? Clamp(limit, 0, MaxDistance) : MaxDistance;
            if (ground == null || !Finite(target.X) || !Finite(target.Y) || !Finite(target.Z) || !Finite(direction.X) || !Finite(direction.Y)
                || !Finite(direction.Z)) return max;
            if (!Clears(target, direction, 0, ground)) return max;
            double ok = 0;
            for (double s = TerrainStep; ; s += TerrainStep)
            {
                double at = Math.Min(s, max);
                if (!Clears(target, direction, at, ground))
                {
                    double bad = at;
                    for (int i = 0; i < TerrainRefine; i++)
                    {
                        double mid = (ok + bad) / 2;
                        if (Clears(target, direction, mid, ground)) ok = mid;
                        else bad = mid;
                    }
                    return Math.Max(CollisionMinDistance, ok);
                }
                ok = at;
                if (at >= max) return max;
            }
        }

        private static bool Clears((double X, double Y, double Z) target, (double X, double Y, double Z) direction, double s, Func<double, double, double> ground)
        {
            double h = ground(target.X + direction.X * s, target.Z + direction.Z * s);
            return !Finite(h) || target.Y + direction.Y * s >= h + GroundClearance;
        }

        /// <summary>
        /// Sous-lot V2.24 : distance libre affichée contre le relief : elle se rapproche vite (<see cref="TerrainApproachSpeed"/>) et revient
        /// en douceur (<see cref="CollisionReturnSpeed"/>), sans saut ; <see cref="AboveGround"/> garde la caméra hors du sol pendant le
        /// rapprochement.
        /// </summary>
        public static double SettleTerrain(double shown, double clear, double deltaTime)
        {
            if (double.IsNaN(clear)) return double.IsNaN(shown) ? MaxDistance : shown;
            if (double.IsNaN(shown)) return clear;
            double dt = double.IsNaN(deltaTime) || deltaTime < 0 ? 0 : deltaTime;
            double speed = clear < shown ? TerrainApproachSpeed : CollisionReturnSpeed;
            return shown + (clear - shown) * (1.0 - Math.Exp(-speed * dt));
        }

        /// <summary>
        /// Sous-lot V2.24 : hauteur de la caméra gardée au moins à <see cref="GroundClearance"/> au-dessus du sol affiché sous elle
        /// (<paramref name="groundY"/>) : continue (elle suit le sol), jamais sous une colline, même pendant un rapprochement.
        /// </summary>
        public static double AboveGround(double cameraY, double groundY) =>
            !Finite(groundY) ? cameraY : Math.Max(cameraY, groundY + GroundClearance);

        /// <summary>Angle ramené dans [0, 360[.</summary>
        public static double Wrap(double degrees)
        {
            if (double.IsNaN(degrees) || double.IsInfinity(degrees)) return 0;
            double d = degrees % 360.0;
            return d < 0 ? d + 360.0 : d;
        }

        private static double Clamp(double v, double min, double max) => v < min ? min : v > max ? max : v;
    }

    /// <summary>Sous-lot V2.12.6 : boîte alignée d'un bâtiment (mètres, y vers le haut) contre laquelle la caméra s'arrête.</summary>
    public readonly struct CameraBox
    {
        public CameraBox(double minX, double minY, double minZ, double maxX, double maxY, double maxZ)
        {
            MinX = Math.Min(minX, maxX);
            MinY = Math.Min(minY, maxY);
            MinZ = Math.Min(minZ, maxZ);
            MaxX = Math.Max(minX, maxX);
            MaxY = Math.Max(minY, maxY);
            MaxZ = Math.Max(minZ, maxZ);
        }

        public double MinX { get; }
        public double MinY { get; }
        public double MinZ { get; }
        public double MaxX { get; }
        public double MaxY { get; }
        public double MaxZ { get; }
    }
}
