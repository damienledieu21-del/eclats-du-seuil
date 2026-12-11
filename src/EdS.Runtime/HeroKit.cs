using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.15.3 (décision de Damien du 10 décembre 2026 : « modèles Tripo… du héros (cape, armes) ») : le kit du héros. Cinq modèles de
    /// l'atelier (cape, masse, hache, marteau, rondache), générés par Tripo et finis dans Blender (<c>scripts/atelier/heros</c>), rangés dans
    /// <c>Resources/Heros</c> ; chacun a une version légère pour le téléphone. Règles pures de leur pose : quel modèle pour quel objet
    /// porté, quelle version pour quelle machine, place de la cape au col, balancement de la cape d'après l'allure, place de la rondache
    /// sur l'avant-bras. Sans son modèle, chaque pièce garde l'habit d'avant (modèles de la 5e vague, bouclier du paladin, formes simples).
    /// Affichage seulement : aucune règle de jeu, aucune statistique.
    /// </summary>
    public static class HeroKit
    {
        /// <summary>Dossier des modèles dans Resources (« Heros/&lt;nom&gt; »).</summary>
        public const string Folder = "Heros/";

        /// <summary>Dossier des modèles dans le projet Unity (matières posées par « Préparer l'essai de style »).</summary>
        public const string AssetFolder = "Assets/EdS/Modeles/Resources/Heros";

        public const string CloakModel = "cape_heros", MaceModel = "masse_heros", AxeModel = "hache_heros", HammerModel = "marteau_heros",
            RoundShieldModel = "rondache_heros";

        /// <summary>Suffixe de la version légère d'un modèle (mêmes textures, 40 % des triangles) : celle du téléphone.</summary>
        public const string LightSuffix = "_leger";

        /// <summary>Les cinq modèles du kit.</summary>
        public static readonly IReadOnlyList<string> Models = new[] { CloakModel, MaceModel, AxeModel, HammerModel, RoundShieldModel };

        /// <summary>
        /// Taille d'un modèle fini (m), mesurée par l'atelier (<c>scripts/atelier/heros/mesures.json</c>) : largeur, épaisseur (d'avant en
        /// arrière) et hauteur. Tripo ne respecte pas les proportions demandées : seule la hauteur est celle de la fiche.
        /// </summary>
        public static (double Width, double Depth, double Height) SizeOf(string model) => Base(model) switch
        {
            CloakModel => (0.614, 0.269, 1.15),
            MaceModel => (0.22, 0.224, 0.75),
            AxeModel => (0.09, 0.264, 0.72),
            HammerModel => (0.143, 0.373, 0.8),
            RoundShieldModel => (0.62, 0.109, 0.62),
            _ => (0, 0, 0),
        };

        /// <summary>Triangles d'un modèle fini (version pleine, version légère), mesurés par l'atelier.</summary>
        public static (int Full, int Light) TrianglesOf(string model) => Base(model) switch
        {
            CloakModel => (4052, 1620),
            MaceModel => (3000, 1200),
            AxeModel => (2998, 1198),
            HammerModel => (2988, 1194),
            RoundShieldModel => (2990, 1196),
            _ => (0, 0),
        };

        /// <summary>Le modèle sans le suffixe de sa version légère (son nom de textures et de matière) ; l'entrée elle-même sinon.</summary>
        public static string Base(string? model)
        {
            string name = model ?? string.Empty;
            return name.EndsWith(LightSuffix, StringComparison.Ordinal) ? name.Substring(0, name.Length - LightSuffix.Length) : name;
        }

        /// <summary>
        /// Nom du modèle du kit (version légère comprise : « masse_heros_leger ») pour un fichier .fbx posé directement dans
        /// <see cref="AssetFolder"/> ; null pour tout autre fichier (texture, autre dossier, sous-dossier, nom inconnu).
        /// </summary>
        public static string? NameOf(string? path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string p = path!.Replace('\\', '/');
            string prefix = AssetFolder + "/";
            if (!p.StartsWith(prefix, StringComparison.Ordinal) || !p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) return null;
            string name = p.Substring(prefix.Length, p.Length - prefix.Length - 4);
            if (name.IndexOf('/') >= 0) return null;
            foreach (string model in Models)
                if (name == model || name == model + LightSuffix) return name;
            return null;
        }

        /// <summary>Modèle de l'arme portée : masse (et fléau), hache, marteau ; null pour l'épée (celle du paladin ou de la 5e vague) ou sans arme.</summary>
        public static string? WeaponModel(WeaponLook look) => look switch
        {
            WeaponLook.Mace => MaceModel,
            WeaponLook.Axe => AxeModel,
            WeaponLook.Hammer => HammerModel,
            _ => null,
        };

        /// <summary>Modèle du bouclier porté : la rondache pour les boucliers ronds (rondaches, targe) ; null pour l'écu et le pavois (habit d'avant).</summary>
        public static string? ShieldModel(ShieldLook look) => look == ShieldLook.Round ? RoundShieldModel : null;

        /// <summary>Le téléphone prend la version légère (environ 1 200 triangles par pièce au lieu de 3 000), les autres machines la pleine.</summary>
        public static bool Light(DeviceTier tier) => tier == DeviceTier.Phone;

        /// <summary>Chemin dans Resources du modèle <paramref name="model"/> pour la machine <paramref name="tier"/>.</summary>
        public static string ResourceFor(string model, DeviceTier tier)
        {
            if (model is null) throw new ArgumentNullException(nameof(model));
            return Folder + Base(model) + (Light(tier) ? LightSuffix : string.Empty);
        }

        /// <summary>
        /// Triangles du héros tout équipé du kit (cape, une arme, rondache) sur la machine <paramref name="tier"/> : au plus 10 042 sur PC,
        /// 4 016 sur téléphone (la plus lourde des trois armes comptée).
        /// </summary>
        public static int TriangleBudget(DeviceTier tier)
        {
            int Of(string model) => Light(tier) ? TrianglesOf(model).Light : TrianglesOf(model).Full;
            return Of(CloakModel) + Math.Max(Of(MaceModel), Math.Max(Of(AxeModel), Of(HammerModel))) + Of(RoundShieldModel);
        }

        // --- Armes ------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Part de la hauteur de l'arme entre le pommeau et la prise (le pivot du modèle, mis dans la main) : fiches de l'atelier
        /// (<c>modeles.json</c>, « prise »).
        /// </summary>
        public static double GripOf(string model) => Base(model) switch
        {
            MaceModel => 0.17,
            AxeModel => 0.17,
            HammerModel => 0.16,
            _ => 0,
        };

        /// <summary>
        /// Lacet de l'arme dans la main (degrés, autour du manche) : 0, le fer de la hache et la table du marteau vers l'avant du modèle
        /// (+Z), comme les armes de la 5e vague dressées dans la main.
        /// </summary>
        public const double WeaponYaw = 0;

        /// <summary>Place de la prise sur le flanc droit du corps simple (capsule de 2 m centrée à 1 m), sans main.</summary>
        public static (double X, double Y, double Z) SimpleGrip => (0.55, -0.2, 0.15);

        // --- Cape -------------------------------------------------------------------------------------------------------------------

        /// <summary>Hauteur du col d'un corps de référence (m, pieds au sol) : la cape de 1,15 m y descend jusqu'à mi-mollet (0,35 m).</summary>
        public const double CollarHeight = 1.5;

        /// <summary>Bornes de l'échelle de la cape (un corps plus petit ou plus grand que la référence).</summary>
        public const double CloakScaleMin = 0.75, CloakScaleMax = 1.3;

        /// <summary>
        /// Échelle de la cape pour un corps dont le col est à <paramref name="collarHeight"/> du sol : en proportion de la référence, bornée
        /// (un os mal reconnu ne donne ni mouchoir ni tente) ; 1 pour une hauteur inconnue (nulle, négative ou non finie).
        /// </summary>
        public static double CloakScale(double collarHeight)
        {
            if (double.IsNaN(collarHeight) || double.IsInfinity(collarHeight) || collarHeight <= 0) return 1;
            return Math.Min(CloakScaleMax, Math.Max(CloakScaleMin, collarHeight / CollarHeight));
        }

        /// <summary>Recul du col de la cape derrière l'axe du cou (m, à l'échelle 1) : le drap passe derrière les omoplates.</summary>
        public const double CloakBack = 0.03;

        /// <summary>Hauteur du col au-dessus de l'os du haut du dos, quand le corps n'a pas d'os du cou (m, à l'échelle 1).</summary>
        public const double CollarAboveBack = 0.17;

        /// <summary>Place du col de la cape sur le corps simple (capsule de 2 m centrée à 1 m, rayon 0,5 m) : en haut du dos.</summary>
        public static (double X, double Y, double Z) SimpleCollar => (0, 0.55, -0.42);

        /// <summary>La cape se balance (PC) ; sur téléphone elle reste immobile (aucun script par image).</summary>
        public static bool CloakSways(DeviceTier tier) => tier != DeviceTier.Phone;

        /// <summary>Levée de la cape vers l'arrière par mètre par seconde d'allure (degrés) et levée au plus (course, monture).</summary>
        public const double CloakLiftPerSpeed = 4.5, CloakLiftMax = 24;

        /// <summary>Frémissement de la cape (degrés) : à l'arrêt, et en plus à pleine levée ; sa période à l'arrêt (s).</summary>
        public const double CloakFlutterIdle = 0.6, CloakFlutterRun = 1.6, CloakFlutterPeriod = 2.8;

        /// <summary>
        /// Levée de la cape (degrés autour de l'axe des épaules, depuis le col ; positif : l'ourlet part vers l'arrière) pour un corps qui
        /// avance à <paramref name="speed"/> m/s : proportionnelle à l'allure, plafonnée. Jamais négative (la cape ne traverse pas le dos).
        /// </summary>
        public static double CloakLift(double speed)
        {
            if (double.IsNaN(speed) || speed <= 0) return 0;
            return Math.Min(CloakLiftMax, speed * CloakLiftPerSpeed);
        }

        /// <summary>
        /// Inclinaison de la cape à l'instant <paramref name="seconds"/> pour une levée lissée <paramref name="lift"/> (degrés) : la levée,
        /// plus un frémissement vers l'arrière seulement (deux ondes de périodes différentes, plus ample et plus rapide en course). Entre 0 et
        /// <see cref="CloakLiftMax"/> + <see cref="CloakFlutterIdle"/> + <see cref="CloakFlutterRun"/>.
        /// </summary>
        public static double CloakTilt(double lift, double seconds)
        {
            double l = double.IsNaN(lift) ? 0 : Math.Min(CloakLiftMax, Math.Max(0, lift));
            double run = l / CloakLiftMax;
            double amplitude = CloakFlutterIdle + CloakFlutterRun * run;
            double pace = 2 * Math.PI / CloakFlutterPeriod * (1 + 2 * run);
            double t = double.IsNaN(seconds) || double.IsInfinity(seconds) ? 0 : seconds;
            double wave = 0.65 * Math.Sin(t * pace) + 0.35 * Math.Sin(t * pace * 2.3 + 1.1);
            return l + amplitude * (1 + wave) / 2;
        }

        /// <summary>
        /// Lissage de la levée : part du chemin faite vers la levée voulue en <paramref name="deltaSeconds"/> (la cape monte et retombe en
        /// un tiers de seconde environ), entre 0 et 1 quelle que soit la durée de l'image.
        /// </summary>
        public static double CloakFollow(double deltaSeconds)
        {
            if (double.IsNaN(deltaSeconds) || deltaSeconds <= 0) return 0;
            return 1 - Math.Exp(-deltaSeconds / 0.3);
        }

        // --- Rondache ---------------------------------------------------------------------------------------------------------------

        /// <summary>Place du centre de la rondache le long de l'avant-bras (part de sa longueur, depuis le coude).</summary>
        public const double ShieldAlong = 0.55;

        /// <summary>Écart du dos de la rondache à l'os de l'avant-bras (m, à l'échelle 1) : l'épaisseur du bras.</summary>
        public const double ShieldApart = 0.05;

        /// <summary>Longueur d'un avant-bras de référence (m) et bornes de l'échelle de la rondache.</summary>
        public const double ForearmLength = 0.27, ShieldScaleMin = 0.75, ShieldScaleMax = 1.3;

        /// <summary>Échelle de la rondache pour un avant-bras de <paramref name="forearm"/> m : en proportion, bornée ; 1 pour une longueur inconnue.</summary>
        public static double ShieldScale(double forearm)
        {
            if (double.IsNaN(forearm) || double.IsInfinity(forearm) || forearm <= 0) return 1;
            return Math.Min(ShieldScaleMax, Math.Max(ShieldScaleMin, forearm / ForearmLength));
        }

        /// <summary>Place de la rondache au bras gauche du corps simple (celle du bouclier de repli) ; sa face vers la gauche.</summary>
        public static (double X, double Y, double Z) SimpleShield => (-0.52, 0, 0.25);

        // --- Matière ----------------------------------------------------------------------------------------------------------------

        /// <summary>Modèles livrés avec un masque de métal et de lissé « &lt;nom&gt;_metal.png » (l'acier) : tous sauf la cape, en laine.</summary>
        public static bool HasMetal(string model) => Base(model) != CloakModel && SizeOf(model).Height > 0;

        /// <summary>Lissé au plus de l'acier (facteur du lissé lu dans l'alpha du masque) : un acier usé, pas un miroir.</summary>
        public const double MetalSmoothness = 0.8;

        // --- Rareté -----------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Part de la teinte de la rareté mêlée à la matière d'une pièce du kit : rien pour un objet commun ; la cape (laine) se teint
        /// davantage que l'acier d'une arme ou le bois peint de la rondache, qui gardent leur matière.
        /// </summary>
        public static double RarityTint(string model, bool common) => common ? 0 : Base(model) == CloakModel ? 0.45 : 0.3;
    }
}
