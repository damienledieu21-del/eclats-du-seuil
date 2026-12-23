using System.Collections.Generic;
using System.Globalization;

namespace EdS.Runtime
{
    /// <summary>Sous-lot V2.12.4 : la classe de la machine pour l'affichage.</summary>
    public enum DeviceTier
    {
        /// <summary>Un téléphone (Note8) : réglages allégés du sous-lot 11.8, ressources « jamais sur téléphone » écartées.</summary>
        Phone = 0,

        /// <summary>Un PC modeste (celui de Damien : 4 Go de RAM, GTX 470 à 1,2 Go) : textures réduites, ressources lourdes écartées.</summary>
        Modest = 1,

        /// <summary>Un PC assez fort : tout se montre, textures pleines.</summary>
        Full = 2,
    }

    /// <summary>
    /// Réglage « Qualité » (demande de Damien du 21 novembre 2026, remplace le choix des textures du sous-lot V2.12.4) : Automatique
    /// (détection de la machine, par défaut), ou un niveau forcé.
    /// </summary>
    public enum QualityChoice
    {
        Auto = 0,
        Low = 1,
        Medium = 2,
        High = 3,
    }

    /// <summary>Niveau d'affichage retenu : classe utilisée (chargement par cases, brume, images), ressources lourdes, limite de mipmaps.</summary>
    public readonly struct QualityLevel
    {
        public QualityLevel(DeviceTier tier, bool light, int mipLimit)
        {
            Tier = tier;
            Light = light;
            MipLimit = mipLimit;
        }

        /// <summary>Classe dont les réglages s'appliquent (<c>StreamingProfile.For</c>, distances des arbres, taille des images).</summary>
        public DeviceTier Tier { get; }

        /// <summary>Ressources « jamais sur téléphone » écartées ?</summary>
        public bool Light { get; }

        /// <summary>Limite de mipmaps des textures (0 pleine, 1 moitié, 2 quart).</summary>
        public int MipLimit { get; }

        /// <summary>Même classe et mêmes ressources lourdes (ce qui ne change qu'au lancement du jeu) ?</summary>
        public bool SameSession(QualityLevel other) => Tier == other.Tier && Light == other.Light;

        /// <summary>
        /// V2.99 : même niveau en tout, textures comprises. Depuis la V2.99, tout le réglage (textures aussi) ne compte qu'au lancement du jeu :
        /// changer la limite des textures en jeu figeait le PC de Damien 40 à 70 secondes (défaut 1 de l'essai du 3 décembre 2026).
        /// </summary>
        public bool Same(QualityLevel other) => SameSession(other) && MipLimit == other.MipLimit;
    }

    /// <summary>Essai du 23 décembre 2026 : réglage d'une image qui reste nette quelle que soit la qualité (<see cref="MachineTier.SharpOf"/>).</summary>
    public enum SharpImage
    {
        /// <summary>Image ordinaire : la limite de textures s'applique (ou l'image n'a pas de versions réduites).</summary>
        None = 0,

        /// <summary>Sans versions réduites, à sa taille exacte.</summary>
        Plain = 1,

        /// <summary>Versions réduites gardées, limite ignorée.</summary>
        Mips = 2,
    }

    /// <summary>
    /// Sous-lot V2.12.4 (essai de Damien du 9 novembre 2026 : « System out of memory » en sortant d'une maison, textures 2K/4K sur une GTX 470
    /// à 1224 Mo) : règle partagée, sans Unity, qui classe la machine et donne la limite de mipmaps des textures
    /// (<c>QualitySettings.globalTextureMipmapLimit</c> : 0 pleine, 1 moitié, 2 quart). Affichage seulement.
    /// </summary>
    public static class MachineTier
    {
        /// <summary>
        /// V2.87 (essai joué du 1er décembre 2026, défaut 12 : murs des maisons pixelisés en qualité « Basse ») : groupe de limite de
        /// textures des bâtiments et du décor du bourg. Au quart (limite 2), une texture de mur de 512 px tombait à 128 px. Les textures de
        /// ces dossiers de 1 024 px et plus perdent un cran de moins que les autres (<see cref="BuildingMipLimit"/>) ; celles d'au plus
        /// <see cref="BuildingSharpSize"/> px restent pleines (peu de mémoire). Les arbres et les peaux, les plus lourds, gardent la limite.
        /// </summary>
        public const string BuildingGroup = "EdS_Batiments";

        /// <summary>
        /// V2.93 (essai de Damien du 2 décembre 2026 : bêtes et objets blancs) : mémoire vidéo (Mo) à partir de laquelle les textures des
        /// bâtiments perdent un cran de moins. La V2.87 le faisait partout et gardait pleines celles d'au plus 512 px : la mémoire graphique
        /// du PC de Damien (GTX 470, 1,2 Go) est passée de 600 à 700 Mo à 925 à 975 Mo dans les essais automatiques.
        /// </summary>
        public const int SharpBuildingsVram = 2048;

        /// <summary>V2.87 : dossiers des bâtiments et du décor du bourg (modèles maison).</summary>
        public static readonly string[] BuildingFolders = { "Assets/EdS/Modeles/LotC/", "Assets/EdS/Modeles/Batiments/", "Assets/EdS/Modeles/Decor/" };

        /// <summary>V2.87 : la texture <paramref name="path"/> (chemin du projet, séparateurs quelconques) est-elle d'un bâtiment ou du décor du bourg ?</summary>
        public static bool IsBuildingTexture(string path)
        {
            string p = (path ?? "").Replace('\\', '/');
            foreach (string folder in BuildingFolders)
                if (p.StartsWith(folder, System.StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>
        /// Limite du groupe des bâtiments pour la limite globale <paramref name="globalLimit"/> : un cran de moins (V2.87) seulement sur un PC
        /// (<paramref name="phone"/> faux) d'au moins <see cref="SharpBuildingsVram"/> Mo de mémoire vidéo et de plus de <see cref="QuarterRam"/>
        /// Mo de mémoire système ; la limite globale sinon (V2.93 ; relecture indépendante de la PR #308 : un téléphone annonce sa mémoire
        /// partagée comme mémoire vidéo, et une mémoire inconnue, 0, n'est pas une preuve de place) ; jamais sous 0.
        /// </summary>
        public static int BuildingMipLimit(int globalLimit, int vram, int ram, bool phone) =>
            globalLimit <= 0 ? 0 : !phone && vram >= SharpBuildingsVram && ram > QuarterRam ? globalLimit - 1 : globalLimit;

        /// <summary>
        /// Réglage d'import d'une texture de bâtiment de côté <paramref name="side"/> px. V2.93 : aucune n'ignore plus la limite (V2.87 : celles
        /// d'au plus 512 px restaient pleines, même sur une carte de 1 Go) ; toutes vont dans le groupe <see cref="BuildingGroup"/>.
        /// </summary>
        public static (bool Ignore, string Group) BuildingImport(int side) => (false, BuildingGroup);

        /// <summary>
        /// Essai du 23 décembre 2026 (« images trop pixelisées » : le logo, la peinture du titre, l'enseigne d'un étal, réduits au quart comme le
        /// décor) : comment une image de l'interface échappe à la limite de textures. Une image vue à sa taille (<see cref="SharpImage.Plain"/> :
        /// peintures du titre) perd ses versions réduites : la limite n'a plus rien à couper, et elle prend un quart de mémoire de moins que
        /// pleine ; une image vue de loin ou en petit (<see cref="SharpImage.Mips"/> : logo, icônes, étals) les garde, et ignore la limite. Les autres
        /// images de l'interface n'ont déjà pas de versions réduites (<c>EdsInterfaceTextures</c>…) : rien à faire.
        /// </summary>
        public static SharpImage SharpOf(string path)
        {
            string p = (path ?? "").Replace('\\', '/');
            if (p.Contains("/Resources/EdsInterface/Titre/")) return SharpImage.Plain;
            return p.Contains("/Resources/EdsInterface/Logo/") || p.Contains("/Resources/EdsInterface/Icones/") || p.Contains("/Resources/EdsEtals/")
                ? SharpImage.Mips : SharpImage.None;
        }

        /// <summary>En dessous (Mo de mémoire vidéo) : PC modeste.</summary>
        public const int ModestVram = 3072;

        /// <summary>En dessous (Mo de mémoire système) : PC modeste.</summary>
        public const int ModestRam = 6144;

        /// <summary>Jusqu'à (Mo de mémoire vidéo, compris) : textures au quart sur un PC modeste.</summary>
        public const int QuarterVram = 1536;

        /// <summary>Jusqu'à (Mo de mémoire système, comprise) : textures au quart sur un PC modeste.</summary>
        public const int QuarterRam = 4096;

        /// <summary>
        /// Sous-lot V2.64 : l'éditeur est-il réglé pour le téléphone (Android, iOS) sur un PC modeste ? Les textures sont alors importées dans
        /// les formats du téléphone, que la carte graphique d'un PC ne lit pas : Unity les décompresse en mémoire (jusqu'à huit fois plus
        /// lourdes), de quoi saturer 4 Go. Une mémoire inconnue (0 ou moins) ne déclenche rien.
        /// </summary>
        public static bool PhoneTargetOnModestPc(bool phoneTarget, int ramMb) => phoneTarget && ramMb > 0 && ramMb < ModestRam;

        /// <summary>
        /// Classe de la machine. Une mémoire inconnue (0 ou moins, ce que Unity rend parfois) ne compte pas : une machine dont les deux
        /// mémoires sont inconnues est classée <see cref="DeviceTier.Full"/> (comme avant ce sous-lot).
        /// </summary>
        public static DeviceTier Detect(int vramMb, int ramMb, bool phone)
        {
            if (phone) return DeviceTier.Phone;
            bool lowVram = vramMb > 0 && vramMb < ModestVram;
            bool lowRam = ramMb > 0 && ramMb < ModestRam;
            return lowVram || lowRam ? DeviceTier.Modest : DeviceTier.Full;
        }

        /// <summary>
        /// Limite de mipmaps automatique : 0 sur téléphone (inchangé) et sur PC fort ; sur PC modeste, 2 (quart) si la mémoire vidéo est
        /// d'au plus 1536 Mo ou la mémoire système d'au plus 4096 Mo, sinon 1 (moitié).
        /// </summary>
        public static int AutoMipLimit(int vramMb, int ramMb, bool phone)
        {
            if (Detect(vramMb, ramMb, phone) != DeviceTier.Modest) return 0;
            bool quarter = (vramMb > 0 && vramMb <= QuarterVram) || (ramMb > 0 && ramMb <= QuarterRam);
            return quarter ? 2 : 1;
        }

        /// <summary>Les ressources « jamais sur téléphone » sont-elles écartées ? (téléphone ou PC modeste)</summary>
        public static bool Light(DeviceTier tier) => tier != DeviceTier.Full;

        /// <summary>
        /// Niveau retenu pour un réglage sur cette machine. Automatique : la détection (classe, ressources lourdes, limite automatique).
        /// Basse : comme un PC modeste aux textures au quart (un téléphone reste téléphone). Moyenne : chargement et brume d'un PC complet
        /// (un téléphone reste téléphone), textures à moitié, ressources lourdes écartées. Haute : tout, textures pleines.
        /// </summary>
        public static QualityLevel Level(QualityChoice choice, int vramMb, int ramMb, bool phone)
        {
            DeviceTier detected = Detect(vramMb, ramMb, phone);
            return choice switch
            {
                QualityChoice.Low => new QualityLevel(detected == DeviceTier.Phone ? DeviceTier.Phone : DeviceTier.Modest, true, 2),
                QualityChoice.Medium => new QualityLevel(detected == DeviceTier.Phone ? DeviceTier.Phone : DeviceTier.Full, true, 1),
                QualityChoice.High => new QualityLevel(DeviceTier.Full, false, 0),
                _ => new QualityLevel(detected, Light(detected), AutoMipLimit(vramMb, ramMb, phone)),
            };
        }

        /// <summary>Moyenne ou Haute forcée sur un téléphone ou un PC modeste : avertir que le jeu peut ralentir.</summary>
        public static bool Risky(QualityChoice choice, int vramMb, int ramMb, bool phone) =>
            choice >= QualityChoice.Medium && Detect(vramMb, ramMb, phone) != DeviceTier.Full;

        /// <summary>Réglage suivant au bouton : automatique, basse, moyenne, haute, puis automatique.</summary>
        public static QualityChoice Next(QualityChoice choice) => choice switch
        {
            QualityChoice.Auto => QualityChoice.Low,
            QualityChoice.Low => QualityChoice.Medium,
            QualityChoice.Medium => QualityChoice.High,
            _ => QualityChoice.Auto,
        };

        /// <summary>Réglage lu des préférences (valeur hors de la liste : Automatique).</summary>
        public static QualityChoice Choice(int stored) =>
            stored >= (int)QualityChoice.Auto && stored <= (int)QualityChoice.High ? (QualityChoice)stored : QualityChoice.Auto;

        /// <summary>Nom d'un réglage : automatique, basse, moyenne, haute.</summary>
        public static string ChoiceName(QualityChoice choice) => choice switch
        {
            QualityChoice.Low => "basse",
            QualityChoice.Medium => "moyenne",
            QualityChoice.High => "haute",
            _ => "automatique",
        };

        /// <summary>Nom d'une limite de mipmaps : pleine, moitié, quart.</summary>
        public static string LimitName(int limit) => limit <= 0 ? "pleine" : limit == 1 ? "moitié" : "quart";

        /// <summary>« textures pleines », « textures à moitié », « textures au quart ».</summary>
        public static string TexturesPhrase(int limit) => limit <= 0 ? "textures pleines" : limit == 1 ? "textures à moitié" : "textures au quart";

        /// <summary>Avertissement court en Moyenne ou Haute sur une petite machine.</summary>
        public const string SlowWarning = "peut ralentir sur cette machine";

        /// <summary>V2.99 : marque d'un réglage qui ne compte qu'au redémarrage du jeu (« relancement », mot rare : relecture de la PR #316).</summary>
        public const string RestartNote = "au redémarrage";

        /// <summary>
        /// Texte du bouton des réglages, court, sur une ligne (rangée de l'écran titre) : « Qualité : automatique », « Qualité : moyenne · au
        /// redémarrage ». V2.99 (défauts 1 et 2 de l'essai du 3 décembre 2026) : tout le réglage, textures comprises, ne compte qu'au lancement du jeu
        /// (<paramref name="session"/> : le niveau lu au lancement) ; l'explication et l'avertissement d'une petite machine sont dans <see cref="Hint"/>
        /// (« Qualité : moyenne · relancer le jeu · peut ralentir sur cette machine » tenait sur deux lignes, l'automatique était coupé au bord).
        /// </summary>
        public static string Label(QualityChoice choice, QualityLevel wanted, QualityLevel session, bool risky)
        {
            string text = "Qualité : " + ChoiceName(choice);
            return wanted.Same(session) ? text : text + " · " + RestartNote;
        }

        /// <summary>
        /// V2.99 : texte court de l'avertissement d'une petite machine, à côté du libellé du menu de pause (« Qualité : haute · peut ralentir »).
        /// </summary>
        public const string ShortSlowWarning = "peut ralentir";

        /// <summary>Libellé du menu de pause : celui de l'écran titre, avec l'avertissement court d'une petite machine.</summary>
        public static string PauseLabel(QualityChoice choice, QualityLevel wanted, QualityLevel session, bool risky) =>
            Label(choice, wanted, session, risky) + (risky ? " · " + ShortSlowWarning : "");

        /// <summary>
        /// V2.99 : aide sous le menu de l'écran titre quand la rangée de la qualité est choisie : ce que fait l'automatique sur cette machine, quand le
        /// réglage compte, l'avertissement d'une petite machine. Par exemple « Automatique : textures au quart sur cette machine. Clic ou Entrée :
        /// réglage suivant. »
        /// </summary>
        public static string Hint(QualityChoice choice, QualityLevel wanted, QualityLevel session, bool risky)
        {
            var parts = new List<string>();
            if (choice == QualityChoice.Auto) parts.Add("Automatique : " + TexturesPhrase(wanted.MipLimit) + " sur cette machine.");
            if (risky) parts.Add(char.ToUpperInvariant(SlowWarning[0]) + SlowWarning.Substring(1) + ".");
            parts.Add(wanted.Same(session) ? "Clic ou Entrée : réglage suivant." : "Le nouveau réglage compte au redémarrage du jeu.");
            return string.Join(" ", parts);
        }

        /// <summary>Nom d'une classe de machine.</summary>
        public static string TierName(DeviceTier tier) => tier == DeviceTier.Phone ? "téléphone" : tier == DeviceTier.Modest ? "PC modeste" : "PC complet";

        /// <summary>Ligne du vérificateur : classe détectée, mémoires, limite de textures appliquée (réglage Automatique).</summary>
        public static string Describe(int vramMb, int ramMb, bool phone, int applied) => Describe(vramMb, ramMb, phone, applied, QualityChoice.Auto);

        /// <summary>Ligne du vérificateur avec le réglage du joueur : un niveau forcé est dit, et les ressources lourdes suivent ce niveau.</summary>
        public static string Describe(int vramMb, int ramMb, bool phone, int applied, QualityChoice choice)
        {
            DeviceTier tier = Detect(vramMb, ramMb, phone);
            QualityLevel level = Level(choice, vramMb, ramMb, phone);
            string forced = choice == QualityChoice.Auto ? "" : " ; qualité forcée : " + ChoiceName(choice) + " (réglages d'un " + TierName(level.Tier) + ")"
                + (Risky(choice, vramMb, ramMb, phone) ? ", " + SlowWarning : "");
            string light = level.Light && !phone ? " ; ressources lourdes (« jamais sur téléphone ») écartées" : "";
            return TierName(tier) + " (mémoire vidéo " + Mb(vramMb) + ", mémoire " + Mb(ramMb) + ")" + forced + " ; textures : " + LimitName(applied)
                + " (limite de mipmaps " + applied.ToString(CultureInfo.InvariantCulture) + ")" + light;
        }

        private static string Mb(int mb) => mb > 0 ? mb.ToString(CultureInfo.InvariantCulture) + " Mo" : "inconnue";
    }
}
