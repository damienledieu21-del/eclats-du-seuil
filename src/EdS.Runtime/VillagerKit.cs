using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Runtime
{
    /// <summary>Un modèle du kit des villageois (V3.24) : sa fiche (V01 à V10), son identifiant d'habitant et sa taille finie.</summary>
    public sealed class VillagerModel
    {
        public VillagerModel(string code, string name, double height, bool female, bool child)
        {
            Code = code;
            Name = name;
            Height = height;
            Female = female;
            Child = child;
        }

        /// <summary>Code de la fiche de l'atelier (« V01 »), <c>scripts/atelier/villageois/modeles.json</c>.</summary>
        public string Code { get; }

        /// <summary>Nom du modèle dans le kit (« vieil_homme »).</summary>
        public string Name { get; }

        /// <summary>
        /// Nom du fichier (« villageois_vieil_homme ») : <c>Resources/Villageois/&lt;fichier&gt;.fbx</c>, ses textures <c>_couleur</c> et
        /// <c>_normale</c>, et sa matière préparée (le préfixe la distingue d'une autre matière nommée « paysan »).
        /// </summary>
        public string File => VillagerKit.FilePrefix + Name;

        /// <summary>
        /// Identifiant d'habitant (<see cref="VillageLife.ModelOf"/>) : « habitant » suivi du nom sans ses tirets bas (« habitantvieilhomme »).
        /// </summary>
        public string Id => VillagerKit.IdOf(Name);

        /// <summary>Taille du modèle fini (m), celle que l'habitant a dans le jeu (au petit écart près de chacun).</summary>
        public double Height { get; }

        public bool Female { get; }

        public bool Child { get; }
    }

    /// <summary>
    /// V3.24 (décision de Damien du 19 décembre 2026, 20 h 33 : kit Tripo des villageois, 560 crédits au plus) : les dix modèles des habitants
    /// des Vallons (<see cref="VillageLife.ModelOf"/>), faits par Tripo avec un squelette humanoïde aux noms de Mixamo, finis dans Blender
    /// (<c>scripts/atelier/villageois/</c>) et rangés dans <c>Resources/Villageois</c>. Unity en fait un avatar Humanoid : ils jouent les
    /// animations humaines du jeu (attente, marche, parler, saluer, danser, gestes des métiers). Sans le fichier, sans ses matières ou sans
    /// ces animations, l'habitant garde son repli : le personnage de son métier, comme avant.
    /// </summary>
    public static class VillagerKit
    {
        /// <summary>Dossier des modèles dans Unity (<c>Resources/Villageois/&lt;nom&gt;</c>).</summary>
        public const string Folder = "Villageois/", AssetFolder = "Assets/EdS/Modeles/Resources/Villageois";

        /// <summary>Préfixe des identifiants d'habitant du kit.</summary>
        public const string Prefix = "habitant";

        /// <summary>Préfixe des fichiers du kit.</summary>
        public const string FilePrefix = "villageois_";

        /// <summary>
        /// Rotation ajoutée au modèle dans son corps (degrés) : aucune. L'atelier tourne l'avant vers −Y dans Blender, soit +Z dans Unity,
        /// comme les créatures des donjons ; les corps humains de Quaternius, eux, demandent un demi-tour (<see cref="HumanLooks.BodyYaw"/>).
        /// </summary>
        public const double Yaw = 0.0;

        /// <summary>Les dix modèles, dans l'ordre des fiches (tailles finies de <c>scripts/atelier/villageois/modeles.json</c>).</summary>
        public static IReadOnlyList<VillagerModel> All { get; } = new[]
        {
            new VillagerModel("V01", "paysan", 1.78, false, false),
            new VillagerModel("V02", "paysanne", 1.66, true, false),
            new VillagerModel("V03", "vieil_homme", 1.70, false, false),
            new VillagerModel("V04", "vieille_femme", 1.58, true, false),
            new VillagerModel("V05", "garcon", 1.30, false, true),
            new VillagerModel("V06", "fillette", 1.24, true, true),
            new VillagerModel("V07", "boulanger", 1.76, false, false),
            new VillagerModel("V08", "forgeron", 1.84, false, false),
            new VillagerModel("V09", "marchande", 1.68, true, false),
            new VillagerModel("V10", "fermier", 1.80, false, false),
        };

        /// <summary>Noms des fichiers des modèles (préparation de l'éditeur).</summary>
        public static IEnumerable<string> Models => All.Select(m => m.File);

        /// <summary>Identifiant d'habitant d'un nom de modèle : « habitant » suivi du nom sans ses tirets bas.</summary>
        public static string IdOf(string name) => Prefix + (name ?? string.Empty).Replace("_", string.Empty);

        /// <summary>Le modèle du kit de cet identifiant d'habitant (« habitantpaysanne »), ou null.</summary>
        public static VillagerModel? Of(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (VillagerModel m in All)
                if (string.Equals(m.Id, id, StringComparison.Ordinal)) return m;
            return null;
        }

        /// <summary>
        /// Revue Codex de la PR #406 : la tenue de métier de l'habitant (forge, commerce, champs…), qui choisit ses gestes de travail
        /// (<see cref="HumanLooks.WorkClip"/>) : la même que celle que son corps humain de repli recevait (<see cref="HumanLooks.For"/> avec
        /// son identifiant et son personnage <see cref="Resident.Character"/>). Le forgeron frappe, le boulanger et la marchande rangent
        /// leur étal, les paysans récoltent.
        /// </summary>
        public static HumanOutfit OutfitOf(Resident resident) =>
            HumanLooks.OutfitOf(StyleRules.CharacterOf(resident.Id ?? string.Empty), StyleRules.CharacterOf(resident.Character ?? string.Empty));

        /// <summary>Chemin de <c>Resources.Load</c> du modèle.</summary>
        public static string ResourceOf(VillagerModel model) => Folder + model.File;

        /// <summary>
        /// Hauteur à donner au modèle dans le corps de l'habitant, dont l'échelle (<see cref="Resident.Scale"/> : enfant 0,72, ancien 0,96)
        /// s'applique ensuite : le modèle, déjà à la taille d'un enfant ou d'un ancien, n'est pas rapetissé une seconde fois.
        /// </summary>
        public static double FitHeight(VillagerModel model, double residentScale) =>
            model.Height / (residentScale > 0.1 ? residentScale : 1.0);
    }
}
