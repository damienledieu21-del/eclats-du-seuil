using EdS.Runtime;
using UnityEngine;
using QualityLevel = EdS.Runtime.QualityLevel;

namespace EdS.Game
{
    /// <summary>
    /// Sous-lot V2.12.4 (essai de Damien du 9 novembre 2026 : « System out of memory » sur sa GTX 470 à 1224 Mo) : classe de la machine
    /// (<see cref="MachineTier"/>) d'après la mémoire vidéo et la mémoire système, et limite des textures (mipmaps). Sur un PC modeste, les
    /// ressources « jamais sur téléphone » sont écartées comme sur téléphone (<see cref="Light"/>). Affichage seulement.
    /// Demande de Damien du 21 novembre 2026 : réglage « Qualité » (Automatique, Basse, Moyenne, Haute ; Automatique par défaut,
    /// <c>PlayerPrefs</c> <c>eds.qualite</c>) qui force le niveau à la place de la détection. La classe (chargement par cases, brume, images) et
    /// les ressources lourdes sont lues une fois au lancement et changent en relançant le jeu. V2.99 (défaut 1 de l'essai du 3 décembre 2026 : chaque
    /// cran figeait le jeu 40 à 70 s, et les clics faits pendant le gel dépassaient le réglage voulu) : les textures aussi ne changent qu'au lancement.
    /// </summary>
    public static class DeviceQuality
    {
        private const string ChoiceKey = "eds.qualite";
        private static bool _known;
        private static QualityLevel _session;

        /// <summary>Mémoire vidéo (Mo) rapportée par Unity.</summary>
        public static int Vram => SystemInfo.graphicsMemorySize;

        /// <summary>Mémoire système (Mo) rapportée par Unity.</summary>
        public static int Ram => SystemInfo.systemMemorySize;

        /// <summary>Classe détectée de cette machine (sans le réglage du joueur).</summary>
        public static DeviceTier Detected => MachineTier.Detect(Vram, Ram, Application.isMobilePlatform);

        /// <summary>Réglage du joueur (préférences ; Automatique par défaut).</summary>
        public static QualityChoice Choice => MachineTier.Choice(PlayerPrefs.GetInt(ChoiceKey, 0));

        /// <summary>Niveau qui correspond au réglage actuel sur cette machine.</summary>
        public static QualityLevel Wanted => MachineTier.Level(Choice, Vram, Ram, Application.isMobilePlatform);

        /// <summary>Niveau de cette partie : figé à la première lecture (au lancement) ; un changement de réglage compte en relançant le jeu.</summary>
        public static QualityLevel Session
        {
            get
            {
                if (!_known)
                {
                    _session = Wanted;
                    _known = true;
                }
                return _session;
            }
        }

        /// <summary>Classe dont les réglages s'appliquent dans cette partie (détectée, ou forcée par le réglage au lancement).</summary>
        public static DeviceTier Tier => Session.Tier;

        /// <summary>
        /// V2.63 : quantités du décor de cette partie (<see cref="PerfRules.Scene"/>). Un téléphone reste un téléphone même au réglage
        /// « Haute » (comme avant : les allègements du téléphone suivaient <c>Application.isMobilePlatform</c>) ; un ordinateur suit la classe
        /// de la partie (PC modeste détecté ou réglage « Basse » : allégé ; « Moyenne » ou « Haute » : complet).
        /// </summary>
        public static SceneLoad Scene => PerfRules.Scene(Application.isMobilePlatform ? DeviceTier.Phone : Tier);

        /// <summary>Ressources « jamais sur téléphone » écartées dans cette partie (téléphone, PC modeste, Basse ou Moyenne).</summary>
        public static bool Light => Session.Light;

        /// <summary>Limite de mipmaps de cette partie (lue au lancement ; V2.99 : un nouveau réglage compte au prochain lancement).</summary>
        public static int Limit => Session.MipLimit;

        /// <summary>Moyenne ou Haute forcée sur un téléphone ou un PC modeste.</summary>
        public static bool Risky => MachineTier.Risky(Choice, Vram, Ram, Application.isMobilePlatform);

        /// <summary>Applique la limite des textures de cette partie (au démarrage seulement depuis la V2.99).</summary>
        public static void Apply()
        {
            GroundSkin.Prepare();   // V3.26.5 : les images du sol se calculent pendant que le jeu s'ouvre
            GroundCache.Clear();   // V2.90 : résolutions et densités changent avec la qualité
            _ = Session;   // fige le niveau de la partie avant tout changement de réglage
            if (QualitySettings.globalTextureMipmapLimit != Limit) QualitySettings.globalTextureMipmapLimit = Limit;
            // V3.02 (1/n) : chargement progressif des mipmaps, avant la lecture du catalogue (StyleCatalog.BeginLoad) : les textures marquées par
            // l'éditeur (EdsTextureStreaming) ne sont d'abord lues qu'en petit, puis montées d'après la distance, dans le budget.
            QualitySettings.streamingMipmapsActive = true;
            QualitySettings.streamingMipmapsAddAllCameras = true;
            QualitySettings.streamingMipmapsMemoryBudget = TextureStreaming.BudgetMb(Vram, Application.isMobilePlatform);
            QualitySettings.streamingMipmapsMaxLevelReduction = TextureStreaming.StartupReduction;
            // V2.87 (défaut 12 de l'essai du 1er décembre 2026) : les textures des bâtiments perdent un cran de moins (le groupe est créé et
            // rempli par l'éditeur, EdsBuildingTextures ; absent, rien ne change). V2.93 : seulement sur un PC avec 2 Go de mémoire vidéo et plus de 4 Go de mémoire.
            if (!TextureMipmapLimitGroups.HasGroup(MachineTier.BuildingGroup)) return;
            TextureMipmapLimitSettings buildings = QualitySettings.GetTextureMipmapLimitSettings(MachineTier.BuildingGroup);
            buildings.limitBiasMode = TextureMipmapLimitBiasMode.OverrideGlobalLimit;
            buildings.limitBias = MachineTier.BuildingMipLimit(Limit, Vram, Ram, Application.isMobilePlatform);
            QualitySettings.SetTextureMipmapLimitSettings(MachineTier.BuildingGroup, buildings);
        }

        /// <summary>
        /// Passe au réglage suivant (automatique, basse, moyenne, haute) et le sauvegarde. V2.99 : rien n'est rechargé (plus de gel) ; le réglage
        /// compte au prochain lancement, et le bouton le dit (« au redémarrage »).
        /// </summary>
        public static void Cycle()
        {
            _ = Session;   // fige le niveau de la partie avant le changement
            PlayerPrefs.SetInt(ChoiceKey, (int)MachineTier.Next(Choice));
            PlayerPrefs.Save();
        }

        /// <summary>Texte court de la rangée de l'écran titre (« Qualité : moyenne · au redémarrage »).</summary>
        public static string Label => MachineTier.Label(Choice, Wanted, Session, Risky);

        /// <summary>V2.99 : texte du bouton du menu de pause, avec l'avertissement court d'une petite machine.</summary>
        public static string PauseLabel => MachineTier.PauseLabel(Choice, Wanted, Session, Risky);

        /// <summary>V2.99 : aide sous le menu de l'écran titre (automatique, prochain lancement, petite machine).</summary>
        public static string Hint => MachineTier.Hint(Choice, Wanted, Session, Risky);
    }
}
