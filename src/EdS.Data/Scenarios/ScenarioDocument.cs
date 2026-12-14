using System.Collections.Generic;
using EdS.Domain.Numerics;

namespace EdS.Data.Scenarios
{
    // Modèle brut d'un fichier de scénario (ex. scenarios/mannequin.json), avant validation.
    // Un champ absent reste null ; c'est le validateur commun qui le signale.

    public sealed class ScenarioDocument
    {
        public int? SchemaVersion { get; set; }
        public string? Kind { get; set; }
        public string? ContentVersion { get; set; }
        public ScenarioData? Data { get; set; }
    }

    public sealed class ScenarioData
    {
        public long? Seed { get; set; }
        public long? DurationMs { get; set; }

        /// <summary>Sous-lot 11.4 (schéma 5) : espace d'un combat positionné ; absent pour un combat sans positions.</summary>
        public SpaceData? Space { get; set; }

        /// <summary>Sous-lot 12.1 (schéma 10) : simulation d'une zone du monde (sans fin quand une équipe tombe) ; absent : combat fermé.</summary>
        public bool? Zone { get; set; }

        /// <summary>
        /// Sous-lot V2.4 (schéma 16) : trêves entre équipes de créatures, chacune une paire <c>[équipe, équipe]</c> ; absent : aucune (toute
        /// autre équipe est ennemie).
        /// </summary>
        public List<List<string?>?>? Truces { get; set; }

        public List<CombatantData?>? Combatants { get; set; }
        public List<CommandData?>? Commands { get; set; }

        /// <summary>Champs effectivement présents dans le fichier.</summary>
        public HashSet<string> Present { get; } = new HashSet<string>();
    }

    /// <summary>Sous-lot 11.4 : point ou direction <c>[x, z]</c>, en mètres.</summary>
    public sealed class PointData
    {
        public Fixed? X { get; set; }
        public Fixed? Z { get; set; }
    }

    /// <summary>Sous-lot 11.4 (schéma 5) : aire praticable et obstacles.</summary>
    public sealed class SpaceData
    {
        public BoundsData? Bounds { get; set; }

        /// <summary>Obstacles convexes ; facultatif, aucun par défaut.</summary>
        public List<ObstacleData?>? Obstacles { get; set; }
    }

    public sealed class BoundsData
    {
        public PointData? Min { get; set; }
        public PointData? Max { get; set; }
    }

    public sealed class ObstacleData
    {
        public string? Id { get; set; }
        public List<PointData?>? Points { get; set; }

        /// <summary>Sous-lot 11.9 (schéma 9) : obstacle bas, qui arrête la marche mais pas la vue ; facultatif, faux par défaut.</summary>
        public bool? Low { get; set; }
    }

    public sealed class CombatantData
    {
        public string? Id { get; set; }

        /// <summary>« character », « dummy » ou « assailant ».</summary>
        public string? Type { get; set; }

        public string? Team { get; set; }
        public int? Initiative { get; set; }

        // Personnage
        public string? Class { get; set; }
        public BuildData? Build { get; set; }

        /// <summary>Sous-lot 12.3 (schéma 11) : bonus d'équipement d'un personnage par identifiant (« armor »…) ; facultatif.</summary>
        public List<KeyValuePair<string, int?>>? Gear { get; set; }

        /// <summary>Sous-lot 12.6 (schéma 12) : objets de soin emportés par un personnage ; facultatif.</summary>
        public List<ConsumableData?>? Consumables { get; set; }

        /// <summary>Sous-lot V1.2 (schéma 13) : garde du bouclier porté par un personnage ; facultative (absente : celle des règles).</summary>
        public ShieldData? Shield { get; set; }

        /// <summary>Sous-lot V2.28d (2) (schéma 22) : monture d'un personnage (<c>mount</c> : <c>speed</c> en m/s) ; facultative.</summary>
        public MountData? Mount { get; set; }

        /// <summary>Sous-lot V1.3 (schéma 14) : effets de l'équipement porté par un personnage (objets nommés, ensembles) ; facultatifs.</summary>
        public List<Equipment.EquipmentEffectData?>? Equipment { get; set; }

        // Mannequin et assaillant
        public Fixed? Armor { get; set; }
        public Fixed? MagicResistance { get; set; }

        /// <summary>Résistance aux altérations (schéma 2, lot 7.2, D12) ; facultative, 0 par défaut.</summary>
        public Fixed? StatusResistance { get; set; }

        // Assaillant
        /// <summary>Sous-lot 11.1 (schéma 4) : PV d'un assaillant mortel ; absent : PV infinis (entraînement, A21).</summary>
        public long? Health { get; set; }

        public string? Target { get; set; }
        public long? FirstAttackMs { get; set; }
        public long? IntervalMs { get; set; }
        public List<AttackData?>? Attacks { get; set; }

        /// <summary>Déclencheurs d'un assaillant (lot 7.3, Q4) ; facultatifs.</summary>
        public List<Triggers.TriggerData?>? Triggers { get; set; }

        // Sous-lot 11.4 (schéma 5) : place de départ dans un combat positionné.
        public PointData? Position { get; set; }

        /// <summary>Orientation de départ ; facultative, vers le nord ([0, 1]) par défaut.</summary>
        public PointData? Facing { get; set; }

        public Fixed? Radius { get; set; }

        /// <summary>Vitesse propre d'un assaillant, en m/s ; facultative (celle des règles sinon).</summary>
        public Fixed? Speed { get; set; }

        /// <summary>Sous-lot 11.4d (schéma 7) : instant d'arrivée en cours de combat, en ms ; absent : présent dès le départ.</summary>
        public long? ArrivalMs { get; set; }

        /// <summary>Sous-lot V2.26 (schéma 18) : état de combat emporté d'un autre secteur, pour un combattant qui arrive en route ; facultatif.</summary>
        public CarriedData? Carried { get; set; }

        /// <summary>Sous-lot 11.5 (schéma 8) : comportement d'un assaillant dans un combat positionné ; facultatif.</summary>
        public BehaviorData? Behavior { get; set; }

        /// <summary>Compagnons (schéma 21) : ce qui fait de l'assaillant un compagnon.</summary>
        public CompanionData? Companion { get; set; }

        /// <summary>V3.23.5 (schéma 27) : part des dégâts reçus des compagnons, en % ; absent : 100.</summary>
        public int? CompanionDamagePercent { get; set; }

        /// <summary>V3.23.5 (schéma 27) : à l'écart des bêtes (ni ennemi des créatures, ni allié de leur meute) ; absent : faux.</summary>
        public bool? Aloof { get; set; }

        /// <summary>Champs effectivement présents dans le fichier, pour refuser ceux qui ne conviennent pas au type.</summary>
        public HashSet<string> Present { get; } = new HashSet<string>();
    }

    /// <summary>Compagnons (schéma 21) : Éveillé, jauge, distances, gains et attaque à deux d'un compagnon (voir <c>CompanionSetup</c>).</summary>
    public sealed class CompanionData
    {
        public string? Owner { get; set; }
        public long? Bond { get; set; }
        public Domain.Numerics.Fixed? FollowDistance { get; set; }
        public Domain.Numerics.Fixed? Leash { get; set; }
        public long? BondWindowMs { get; set; }
        public long? CoordinatedGain { get; set; }
        public long? ProtectGain { get; set; }
        public DuoData? Duo { get; set; }
    }

    /// <summary>Compagnons (schéma 21) : attaque à deux (voir <c>CompanionDuo</c>).</summary>
    public sealed class DuoData
    {
        public string? Id { get; set; }
        public long? RawDamage { get; set; }
        public string? DamageType { get; set; }
        public long? TelegraphMs { get; set; }
        public long? RecoveryMs { get; set; }
        public Domain.Numerics.Fixed? Range { get; set; }
    }

    public sealed class BuildData
    {
        public int? Level { get; set; }

        /// <summary>Attributs par identifiant (« force »…), dans l'ordre du fichier.</summary>
        public List<KeyValuePair<string, int?>>? Attributes { get; set; }

        /// <summary>Rang par identifiant de talent, dans l'ordre du fichier.</summary>
        public List<KeyValuePair<string, int?>>? Talents { get; set; }

        public List<string?>? ActiveSkills { get; set; }

        /// <summary>Ultime équipée ; null si absente ou null dans le fichier.</summary>
        public string? Ultimate { get; set; }

        public List<string?>? PassiveSkills { get; set; }
    }

    public sealed class AttackData
    {
        public string? Id { get; set; }
        public long? RawDamage { get; set; }

        /// <summary>« physique » ou « magique ».</summary>
        public string? DamageType { get; set; }

        /// <summary>« enemy » ou « allEnemies ».</summary>
        public string? Targeting { get; set; }

        public bool? Unblockable { get; set; }

        /// <summary>Altérations appliquées à chaque cible touchée (schéma 2, lot 7.2 ; remplace <c>appliesFragility</c>).</summary>
        public List<Classes.StatusApplicationData?>? Applies { get; set; }

        // Sous-lot 11.4c (schéma 6) : forme, annonce, dimensions et défenses, tous facultatifs.

        /// <summary>« target », « cone », « circle », « line » ou « persistent » ; absente : attaque historique.</summary>
        public string? Shape { get; set; }
        public long? TelegraphMs { get; set; }
        public Domain.Numerics.Fixed? Range { get; set; }
        public Domain.Numerics.Fixed? Radius { get; set; }
        public int? Angle { get; set; }
        public Domain.Numerics.Fixed? Width { get; set; }

        /// <summary>« target » ou « self ».</summary>
        public string? Center { get; set; }
        public long? PersistentMs { get; set; }
        public long? TickMs { get; set; }
        public bool? Guardable { get; set; }
        public bool? Parryable { get; set; }

        /// <summary>Sous-lot 11.5 (schéma 8) : charge d'une bande ; facultatif, faux par défaut.</summary>
        public bool? Charge { get; set; }

        /// <summary>Sous-lot 11.9 (schéma 9) : poussée d'une bande (m) ; facultative.</summary>
        public Domain.Numerics.Fixed? Push { get; set; }

        /// <summary>Sous-lot 11.9 (schéma 9) : l'ennemi s'arrête pendant l'annonce ; facultatif, vrai par défaut.</summary>
        public bool? HoldPosition { get; set; }

        /// <summary>V3.23 (schéma 26) : rayon intérieur d'un anneau (<c>shape: "ring"</c>).</summary>
        public Domain.Numerics.Fixed? InnerRadius { get; set; }

        /// <summary>V3.23 (schéma 26) : disques d'un cercle frappé en plusieurs disques.</summary>
        public List<DiscData?>? Discs { get; set; }
    }

    /// <summary>Sous-lot 11.5 : comportement d'un assaillant (distances en mètres).</summary>
    /// <summary>V3.23 (schéma 26) : un disque d'un cercle en disques : <c>offset</c> [en avant, à droite] (m), <c>delayMs</c> facultatif.</summary>
    public sealed class DiscData
    {
        public PointData? Offset { get; set; }
        public long? DelayMs { get; set; }
    }

    /// <summary>V3.23 (schéma 26) : un point de route : <c>at</c> [x, z], <c>waitMs</c> facultatif.</summary>
    public sealed class RoutePointData
    {
        public PointData? At { get; set; }
        public long? WaitMs { get; set; }
    }

    public sealed class BehaviorData
    {
        public Domain.Numerics.Fixed? MaxRange { get; set; }
        public Domain.Numerics.Fixed? MinRange { get; set; }
        public Domain.Numerics.Fixed? AggroRange { get; set; }
        public bool? Encircle { get; set; }

        /// <summary>Sous-lot 11.9 (schéma 9) : entraîné par l'engagement de sa meute ; facultatif, vrai par défaut.</summary>
        public bool? Pack { get; set; }

        /// <summary>Sous-lot V2.4 (schéma 16) : bête qui fuit (cerf, lièvre) ; facultatif, faux par défaut.</summary>
        public bool? Flee { get; set; }

        /// <summary>Sous-lot V2.4.1 (schéma 17) : errance hors combat ; facultative.</summary>
        public WanderData? Wander { get; set; }

        /// <summary>V3.23 (schéma 26) : route suivie point après point.</summary>
        public List<RoutePointData?>? Route { get; set; }
    }

    /// <summary>Sous-lot V2.4.1 (schéma 17) : errance d'une bête (voir <c>WanderBehavior</c>).</summary>
    public sealed class WanderData
    {
        public string? Style { get; set; }
        public Domain.Numerics.Fixed? Radius { get; set; }
        public Domain.Numerics.Fixed? Pace { get; set; }
        public long? LegMs { get; set; }

        /// <summary>Pause [min, max] en millisecondes (exactement deux entiers).</summary>
        public long[]? PauseMs { get; set; }
        public string? Group { get; set; }
        public bool? Lead { get; set; }
        public Domain.Numerics.Fixed? Spacing { get; set; }
        public long? Points { get; set; }
    }

    public sealed class CommandData
    {
        public long? AtMs { get; set; }
        public string? Actor { get; set; }

        /// <summary>Compétence lancée ; absente pour une garde ou une parade.</summary>
        public string? Skill { get; set; }

        /// <summary>« guardStart », « guardStop », « parry », « move », « stop » ou « select » (sous-lot 11.4c) ; absente pour une compétence.</summary>
        public string? Action { get; set; }

        /// <summary>Cible ; null si absente ou null (compétence de zone).</summary>
        public string? Target { get; set; }

        /// <summary>Sous-lot 11.4 : direction d'un « move ».</summary>
        public PointData? Direction { get; set; }

        /// <summary>Sous-lot 11.9 : « move » à reculons (l'orientation ne suit pas la marche).</summary>
        public bool? Backward { get; set; }

        /// <summary>Sous-lot 12.6 (schéma 12) : objet de soin d'un « consume ».</summary>
        public string? Item { get; set; }

        /// <summary>Sous-lot V1.8d (schéma 15) : nouveau bonus d'équipement (total) d'un « gear » (bonus modifié), champs absents à 0.</summary>
        public List<KeyValuePair<string, int?>>? Gear { get; set; }

        /// <summary>Compagnons (schéma 21) : compagnon d'un ordre ou d'une attaque à deux.</summary>
        public string? Companion { get; set; }

        /// <summary>Compagnons (schéma 21) : ordre (follow, wait, target, protect, return).</summary>
        public string? Order { get; set; }

        /// <summary>Champs effectivement présents dans le fichier.</summary>
        public HashSet<string> Present { get; } = new HashSet<string>();
    }

    /// <summary>Sous-lot V1.2 : garde d'un bouclier telle que lue (part bloquée, coût d'un blocage, fenêtre de parade en ms).</summary>
    public sealed class ShieldData
    {
        public Fixed? DamageReduction { get; set; }
        public int? CostPerBlock { get; set; }
        public long? ParryWindowMs { get; set; }
    }

    /// <summary>
    /// Sous-lot V2.26 (schéma 18) : état emporté (<c>carried</c>) : <c>health</c>, <c>endurance</c>, <c>enduranceRegenMs</c>, <c>resonance</c>,
    /// <c>rampartCharges</c>, <c>globalCooldownMs</c>, <c>cooldowns</c> (compétence → ms restantes), <c>consumableCooldownMs</c> ; tous facultatifs.
    /// </summary>
    public sealed class CarriedData
    {
        public long? Health { get; set; }
        public long? Endurance { get; set; }
        public long? EnduranceRegenMs { get; set; }
        public int? Resonance { get; set; }
        public int? RampartCharges { get; set; }
        public long? GlobalCooldownMs { get; set; }
        public List<KeyValuePair<string, int?>>? Cooldowns { get; set; }
        public long? ConsumableCooldownMs { get; set; }

        /// <summary>Sous-lot V2.28d (2) (schéma 22) : arrivée en selle ; facultatif (faux).</summary>
        public bool? Mounted { get; set; }
    }

    /// <summary>Sous-lot V2.28d (2) (schéma 22) : monture d'un personnage ; <c>speed</c> obligatoire (m/s).</summary>
    public sealed class MountData
    {
        public Fixed? Speed { get; set; }
    }

    /// <summary>Sous-lot 12.6 : objet de soin emporté (identifiant, soin, charges, recharge partagée en ms).</summary>
    public sealed class ConsumableData
    {
        public string? Id { get; set; }
        public long? Heal { get; set; }
        public int? Charges { get; set; }
        public long? CooldownMs { get; set; }
    }
}
