using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using EdS.Domain.Builds;
using EdS.Domain.Combat;
using EdS.Domain.Space;
using EdS.Domain.Numerics;
using EdS.Domain.Stats;
using EdS.Simulation.Combat;
using EdS.Simulation.Randomness;

namespace EdS.Simulation.Engine
{
    /// <summary>
    /// Moteur de combat : horloge logique en ticks, file d'événements ordonnée, commandes validées atomiquement,
    /// coûts, recharges, temps global de recharge, dégâts directs, régénération d'endurance (lot 5) ; garde, parade
    /// parfaite, Charges de rempart, Résonance, Fragilité, rupture de garde et assaillant d'entraînement (lot 6) ; altérations
    /// génériques définies en données (lot 7.2) : DOT, contrôles, modificateurs et immunités, voir <see cref="StatusDefinition"/>.
    /// Aucune lecture de l'horloge système, aucun flottant, aucun état partagé entre combats : tout l'état appartient
    /// à l'instance. Même combat (règles, participants, commandes, graine) = même journal, octet par octet.
    /// <para>Ordre d'un tick (A10) : expirations → commandes (initiative décroissante, puis identifiant) → déplacement (combat positionné
    /// seulement, sous-lot 11.4a, voir CombatEngine.Movement.cs) → résolution des actions et dégâts → effets périodiques (entretien de la
    /// garde) → régénération → morts et fin de combat.</para>
    /// <para>Budgets (lot 7.1) : chaque traitement élémentaire (une échéance, le retrait d'une commande, une commande, une
    /// action complète avec toutes ses cibles, le passage d'un combattant dans une phase balayée) calcule son coût exact
    /// en travail, lignes et places de file à partir de l'état courant, puis le <b>réserve avant toute mutation</b>. Si la
    /// réserve dépasse un budget, le combat s'arrête proprement sans que ce traitement ait rien modifié. Voir
    /// docs/LIMITES_LOT_7.md pour le modèle de coût et les limites d'atomicité restantes (débordement numérique).</para>
    /// </summary>
    public sealed partial class CombatEngine
    {
        /// <summary>Version du moteur, inscrite au journal : un rejeu exige la même version.</summary>
        public const string Version = "0.40.0";   // V3.23.9 : un compagnon ne prend jamais de lui-même un ennemi aux PV infinis (piège, mannequin) ; 0.39.0 (V3.23.5) : à l'écart des bêtes (aloof), part des dégâts des compagnons (companionDamagePercent) ; 0.38.0 (V3.23) : anneau, cercle en disques, route d'un ennemi (Grand Solitaire) ; 0.37.0 : repos hors combat (commandes rest et restEnd) ; 0.36.0 : neige ; 0.35.0 : réconfort

        public const string LogFormat = "eds-combat-log";

        /// <summary>
        /// Version du format du journal. 2 (correctif 6.1) : <c>stateApplied</c> et <c>stateExpired</c> portent
        /// <c>instance</c> et <c>generation</c> ; nouvel événement <c>stateRemoved</c>. 3 (lot 7.2) : toutes les lignes d'état portent
        /// <c>category</c> et <c>source</c> ; nouveaux événements <c>stateBlocked</c> et <c>dotDamage</c> ; <c>attackStarted</c> porte
        /// <c>applies</c> (liste des altérations) au lieu de <c>appliesFragility</c> ; garde interrompue (<c>guardStopped</c>, raison
        /// <c>interrupted</c>) ; motifs de refus et de saut issus des altérations. 4 (lot 7.3) : chaque ligne de jeu porte <c>eid</c>
        /// (identité de l'effet) et <c>cause</c> (eid du parent, null pour l'effet racine) ; l'effet racine porte <c>root</c> ; un effet
        /// de profondeur ≥ 1 porte <c>depth</c> et <c>trigger</c>. Les diagnostics n'en portent aucun. 5 (sous-lot 8.1) : la ligne
        /// <c>combatant</c> porte <c>statusResistance</c> et <c>rules</c> (règles effectives d'un personnage, null sinon) ;
        /// <c>guardBroken</c> porte <c>rampartChargesSpent</c>. 6 (sous-lot 8.2) : <c>damage</c> et <c>dotDamage</c> portent
        /// <c>absorbed</c> et <c>absorbedBy</c> (boucliers consommés) ; <c>stateApplied</c> d'un bouclier porte <c>absorb</c> ;
        /// <c>stateRemoved</c> peut avoir la raison <c>depleted</c> ; <c>stateBlocked</c> la raison <c>empty</c> ; <c>combatantSummary</c>
        /// porte <c>damageAbsorbed</c> ; les règles effectives (<c>rules</c>) portent <c>shield.potencyDealt</c>. 7 (sous-lot 8.3) :
        /// <c>damage</c> et <c>dotDamage</c> portent <c>transferred</c> ; ligne <c>damageTransferred</c> (part transférée au protecteur,
        /// non notifiée) ; <c>stateApplied</c> d'une protection porte <c>redirectRatio</c> ; raisons <c>notApplicable</c> (stateBlocked) et
        /// <c>sourceDied</c> (stateRemoved) ; <c>combatantSummary</c> porte <c>damageTransferred</c> et <c>damageRedirected</c> ; les règles
        /// effectives portent <c>protection.redirectRatio</c> et <c>protection.redirectThroughGuard</c>. 8 (sous-lot 8.4) : les règles
        /// effectives portent <c>guard.noUpkeep</c> ; <c>rampartChargeCost</c> de <c>skillCast</c> donne les Charges réellement dépensées
        /// (toutes les Charges détenues pour une compétence qui les dépense toutes, comme Contrecoup). 9 (sous-lot 11.1) : un assaillant de
        /// l'en-tête peut porter <c>health</c> (PV de départ et maximaux d'un assaillant mortel) ; sa ligne <c>combatant</c> porte alors ses
        /// PV, et il meurt à 0 PV (<c>died</c>, une fois) : ses tours suivants sont abandonnés sans ligne, la victoire peut revenir aux
        /// joueurs (<c>combatEnded</c>, <c>teamDefeated</c>). 10 (sous-lot 11.4a) : combat positionné. Le scénario de l'en-tête peut porter
        /// <c>space</c> (aire et obstacles), chaque combattant <c>position</c>, <c>facing</c>, <c>radius</c> et, pour un assaillant, <c>speed</c>,
        /// et les commandes <c>move</c> (avec <c>direction</c>) et <c>stop</c> ; la ligne <c>combatant</c> porte alors position, orientation,
        /// rayon et vitesse ; nouvelles lignes <c>moveStarted</c> et <c>moveStopped</c> (commandes acceptées), <c>moved</c> (phase
        /// <c>movement</c>, une par tick où quelque chose bouge, sans eid), raison de refus <c>notMoving</c> et position finale sur
        /// <c>combatantSummary</c>. Un combat sans espace écrit
        /// exactement les mêmes lignes qu'au format 9. 11 (sous-lot 11.4b) : portées et ligne de vue d'un combat positionné ; raisons de
        /// refus <c>targetOutOfRange</c> et <c>noLineOfSight</c> (<c>commandRejected</c>) et raison <c>outOfRange</c> d'une réaction
        /// annulée (<c>reactionCancelled</c>) ; les cibles d'une compétence de groupe, d'une application de groupe et d'une réaction
        /// sont limitées à leur rayon ou à leur portée, et une protection hors de portée ne transfère rien. Lignes et champs inchangés :
        /// un combat sans espace écrit exactement les mêmes lignes qu'au format 10. 12 (sous-lot 11.4c) : attaques annoncées et garde de
        /// face d'un combat positionné. L'en-tête peut porter la forme d'une attaque (<c>shape</c>, <c>telegraphMs</c>, <c>range</c>,
        /// <c>radius</c>, <c>angle</c>, <c>width</c>, <c>center</c>, <c>persistentMs</c>, <c>tickMs</c>, <c>guardable</c>, <c>parryable</c>)
        /// et des commandes <c>select</c> ; <c>attackStarted</c> d'une attaque qui a une forme décrit la forme verrouillée et son tick
        /// d'impact ; nouvelles lignes <c>attackLanded</c> (impact ou impulsion d'une zone, avec ses cibles), <c>attackCancelled</c>
        /// (diagnostic) et <c>targetSelected</c> ; défense <c>behind</c> (coup venu de dos) ; raisons de saut <c>targetOutOfRange</c> et
        /// <c>noLineOfSight</c> (<c>attackSkipped</c>). Un combat sans espace écrit exactement les mêmes lignes qu'au format 11. 13 (sous-lot
        /// 11.4d) : combattants qui arrivent et partent. L'en-tête peut porter <c>arrivalMs</c> sur un combattant et des commandes
        /// <c>leave</c> ; nouvelles lignes <c>combatantJoined</c> (phase <c>setup</c>, mêmes champs que <c>combatant</c>), <c>arrivalRefused</c>,
        /// <c>combatantLeft</c> et <c>leaveCancelled</c> (diagnostics sauf <c>combatantJoined</c> et <c>combatantLeft</c>) ; raisons
        /// <c>actorAbsent</c>, <c>targetAbsent</c>, <c>bearerAbsent</c>, <c>alreadyLeaving</c>, <c>left</c> et <c>sourceLeft</c> ;
        /// <c>presence</c>, <c>arrivedTick</c> et <c>leftTick</c> sur <c>combatantSummary</c> d'un combattant arrivé en cours de route ou parti.
        /// Un combat sans arrivée ni départ écrit exactement les mêmes lignes qu'au format 12. 14 (sous-lot 11.5) : comportements des
        /// ennemis. L'en-tête peut porter <c>behavior</c> sur un assaillant et <c>charge</c> sur une attaque ; nouvelles lignes <c>engaged</c>
        /// et <c>charged</c> (diagnostics) ; raisons <c>notEngaged</c> et <c>noTarget</c> (<c>attackSkipped</c>). Un combat sans comportement
        /// ni charge écrit exactement les mêmes lignes qu'au format 13. 15 (sous-lot 11.9, essai de Damien du 22 octobre 2026) : l'en-tête
        /// peut porter <c>low</c> sur un obstacle, <c>push</c> et <c>holdPosition</c> sur une attaque, <c>pack</c> sur un comportement ;
        /// nouvelles lignes <c>pushed</c> et <c>pushBlocked</c> (diagnostics) ; un étourdissement encore là à l'impact annule l'attaque
        /// annoncée (<c>attackCancelled</c>, raison du contrôle). Un combat sans ces champs ni contrôle pendant une annonce écrit exactement
        /// les mêmes lignes qu'au format 14. 16 (sous-lot 12.1) : l'en-tête peut porter <c>zone: true</c> (simulation d'une zone du monde,
        /// sans fin quand une équipe tombe : pas de <c>teamDefeated</c>, seulement <c>durationReached</c>). Un combat fermé écrit exactement les
        /// mêmes lignes qu'au format 15. 17 (sous-lot 12.3) : un personnage de l'en-tête peut porter <c>gear</c> (bonus de l'équipement porté,
        /// champs non nuls seulement), compté dans ses statistiques. Un combat sans équipement écrit exactement les mêmes lignes qu'au format 16.
        /// 18 (sous-lot 12.6) : un personnage de l'en-tête peut porter <c>consumables</c> (objets de soin : <c>id</c>, <c>heal</c>,
        /// <c>charges</c>, <c>cooldownMs</c>), une commande <c>consume</c> son <c>item</c> ; nouvelle ligne <c>consumed</c> (observable) ; raisons
        /// <c>itemNotCarried</c>, <c>noCharges</c>, <c>consumableCooldown</c>, <c>healthFull</c> ; <c>healed</c> et <c>consumablesUsed</c> au
        /// bilan d'un personnage qui emporte des objets de soin. Sans objet de soin, un combat écrit exactement les mêmes lignes qu'au format 17.
        /// 19 (sous-lot V1.2) : un personnage de l'en-tête peut porter <c>shield</c> (garde du bouclier porté : <c>damageReduction</c>,
        /// <c>costPerBlock</c>, <c>parryWindowMs</c>), qui remplace pour lui les valeurs de base de la garde et de la parade ; ses règles
        /// effectives (<c>rules</c> de la ligne <c>combatant</c>) en tiennent compte. Sans bouclier, un combat écrit exactement les mêmes lignes
        /// qu'au format 18. 20 (sous-lot V1.3) : un personnage de l'en-tête peut porter <c>equipment</c> (effets de l'équipement porté :
        /// <c>id</c> de la source, <c>modifiers</c>, <c>triggers</c>), qui s'ajoutent à ceux de son build : déclencheurs d'origine
        /// <c>equipment</c> (identité <c>source/indice@porteur#0</c>) et modificateurs dans ses règles effectives ; nouvelle condition
        /// <c>targetStunned</c> des modificateurs (cible de l'impact étourdie). Sans effet d'équipement, un combat écrit exactement les mêmes
        /// lignes qu'au format 19. 21 (sous-lot V1.8d, effet immédiat des bonus) : commande <c>gear</c> (« bonus modifié ») d'un personnage, avec son
        /// <c>gear</c> (nouveau bonus d'équipement total, champs non nuls seulement), traitée au début de son tick (nouvelle phase <c>gear</c>, après les arrivées) ; nouvelle
        /// ligne <c>gearChanged</c> (<c>gear</c>, <c>maxHealth</c>, <c>health</c>, <c>maxEndurance</c>, <c>endurance</c>) ; raison de refus
        /// <c>maxHealthTooLow</c>. Sans bonus modifié, un combat écrit exactement les mêmes lignes qu'au format 20. 22 (sous-lot V2.4, animaux
        /// paisibles et bêtes qui se battent) : le comportement d'un assaillant de l'en-tête peut porter <c>flee</c> (bête qui fuit) ; les dégâts
        /// directs d'une créature sur une créature d'une autre équipe sont réduits par <c>combat.infighting.damageReduction</c> des règles (même
        /// ligne <c>damage</c>) ; une créature ne vise une créature ennemie qu'à sa distance d'engagement ; le scénario de l'en-tête peut porter
        /// <c>truces</c> (trêves entre équipes de créatures). Sans bête qui fuit ni créatures de deux équipes, un combat écrit exactement les
        /// mêmes lignes qu'au format 21. 23 (sous-lot V2.4.1, bêtes qui se promènent) : le comportement d'un assaillant de l'en-tête peut
        /// porter <c>wander</c> (errance hors combat : <c>style</c>, <c>radius</c>, <c>pace</c>, <c>legMs</c>, <c>pauseMs</c>, <c>group</c>,
        /// <c>lead</c>, <c>spacing</c>, <c>points</c>) ; une bête qui erre marche sans être engagée (lignes <c>moved</c>), et une bête engagée
        /// qui erre se désengage au calme (nouvelle ligne <c>calmed</c>, diagnostic : <c>actor</c>). Sans bête qui erre, un combat écrit
        /// exactement les mêmes lignes qu'au format 22. 24 (sous-lot V2.8, recherche de chemin) : l'en-tête d'un combat positionné porte
        /// <c>navigation</c> (<c>queriesPerTick</c>, <c>maxExpanded</c>) ; un ennemi à comportement dont la ligne droite est barrée par le décor
        /// contourne (lignes <c>moved</c> différentes), ou attend s'il n'a aucun chemin. Ligne droite libre partout : mêmes lignes
        /// d'événements qu'au format 23. 25 (sous-lot V2.26, secteurs de simulation) : un combattant qui arrive en route peut porter <c>carried</c>
        /// dans l'en-tête (état emporté d'un autre secteur : <c>health</c>, <c>endurance</c>, <c>enduranceRegenMs</c>, <c>resonance</c>,
        /// <c>rampartCharges</c>, <c>globalCooldownMs</c>, <c>cooldowns</c>, <c>consumableCooldownMs</c>), appliqué à son arrivée (sa ligne
        /// <c>combatantJoined</c> écrit ses PV et ressources d'arrivée) ; dans une zone, une arrivée sans place libre est refusée
        /// (<c>arrivalRefused</c>, raison <c>full</c> ; un mort ou un parti libère sa place, l'identité n'est jamais réutilisée) ; coordonnées
        /// jusqu'à ±4 096 m et 256 obstacles. Sans état emporté ni arrivée sans place : mêmes lignes d'événements qu'au format 24. 26 (esquive,
        /// décision de Damien du 14 novembre 2026, qui revient sur L11-D4) : commande <c>dodge</c> (en-tête : <c>action</c> <c>dodge</c>,
        /// <c>direction</c> facultative) ; nouvelles lignes <c>dodgeStarted</c> (<c>actor</c>, <c>command</c>, <c>direction</c>, <c>endurance</c>,
        /// <c>endTick</c>, <c>invulnerableUntilTick</c>, <c>readyTick</c>) et <c>evaded</c> (<c>source</c>, <c>target</c>, <c>skill</c>,
        /// <c>attack</c> : impact ou application esquivé) ; nouveaux refus <c>actorCannotDodge</c>, <c>dodgeCooldown</c>, <c>dodgeBlocked</c> ;
        /// <c>pushBlocked</c> de raison <c>evaded</c>. Sans esquive : mêmes lignes d'événements qu'au format 25. 27 (compagnons, décisions de
        /// Damien du 14 novembre 2026) : un assaillant de l'en-tête peut porter <c>companion</c> (<c>owner</c>, <c>bond</c>, <c>followDistance</c>,
        /// <c>leash</c>, <c>bondWindowMs</c>, <c>coordinatedGain</c>, <c>protectGain</c>, <c>duo</c> facultatif), et les commandes <c>order</c>
        /// (<c>companion</c>, <c>order</c>, <c>target</c>) et <c>duo</c> (<c>companion</c>, <c>target</c>) ; nouvelles lignes <c>orderGiven</c>,
        /// <c>orderEnded</c>, <c>bondGained</c> (phase <c>endOfTick</c>), <c>duoStarted</c>, <c>duoLanded</c> et <c>duoCancelled</c> ; raisons
        /// <c>recalled</c> et <c>duo</c> (<c>attackSkipped</c>, <c>attackCancelled</c>, <c>duoCancelled</c>), <c>ownerDead</c> et <c>ownerAbsent</c>
        /// (<c>orderEnded</c>) ; refus <c>companionDead</c>, <c>companionAbsent</c>, <c>companion</c> suivi du motif d'un contrôle (<c>companionStunned</c>…),
        /// <c>targetNotEnemy</c>, <c>bondNotFull</c>, <c>duoInProgress</c>, <c>globalCooldown</c>, <c>targetOutOfRange</c>. Sans compagnon : mêmes lignes d'événements qu'au format 26. 28 (sous-lot
        /// V2.28d (2), monture) : un personnage peut avoir une monture (en-tête : <c>mount</c> avec <c>speed</c>) et arriver en selle
        /// (<c>carried.mounted</c>) ; commandes <c>mount</c> et <c>dismount</c> ; nouvelles lignes <c>mounted</c> (<c>actor</c>, <c>command</c>,
        /// <c>speed</c>) et <c>dismounted</c> (<c>actor</c>, <c>command</c>) ; nouveaux refus <c>actorCannotMount</c>, <c>alreadyMounted</c>,
        /// <c>dodgeActive</c>, <c>enemyNear</c>, <c>notMounted</c> et <c>mounted</c> (compétence, garde, parade, esquive, soin ou attaque à deux en
        /// selle ; un ordre à un compagnon reste possible). Sans monture : mêmes lignes d'événements qu'au format 27. 29 (sous-lot F7,
        /// réconfort d'un plat de fête, décision de Damien du 19 novembre 2026) : commandes <c>comfort</c> et <c>comfortEnd</c> ; nouvelles
        /// lignes <c>comforted</c> (<c>actor</c>, <c>command</c>, <c>factor</c>) et <c>comfortEnded</c> (<c>actor</c>, <c>command</c>) ;
        /// nouveaux refus <c>actorCannotComfort</c>, <c>alreadyComforted</c>, <c>notComforted</c> ; réconforté et à pied, le pas est multiplié
        /// par <see cref="CombatRules.ComfortSpeedFactor"/> (1,1). Sans réconfort : mêmes lignes d'événements qu'au format 28. 30 (sous-lot
        /// V2.44.2, neige, décision de Damien du 20 novembre 2026) : commandes <c>snow</c> et <c>snowEnd</c> ; nouvelles lignes <c>snowbound</c>
        /// (<c>actor</c>, <c>command</c>, <c>factor</c>) et <c>snowEnded</c> (<c>actor</c>, <c>command</c>) ; nouveaux refus
        /// <c>actorCannotSnow</c>, <c>alreadySnowbound</c>, <c>notSnowbound</c> ; dans la neige, le pas (à pied ou en selle) est multiplié par
        /// <see cref="CombatRules.SnowSpeedFactor"/> (0,9). Sans neige : mêmes lignes d'événements qu'au format 29. 31 (V3.16, repos hors
        /// combat, décision de Damien du 11 décembre 2026) : commandes <c>rest</c> et <c>restEnd</c> ; nouvelles lignes <c>rested</c>
        /// (<c>actor</c>, <c>command</c>, <c>perMille</c>), <c>restEnded</c> (<c>actor</c>, <c>command</c>) et, en phase
        /// <c>regeneration</c>, <c>healthRegenerated</c> (<c>actor</c>, <c>amount</c>, <c>health</c>) à chaque seconde pleine de repos d'un
        /// personnage vivant et blessé ; nouveaux refus <c>actorCannotRest</c>, <c>alreadyRested</c>, <c>notRested</c>. Sans repos : mêmes
        /// lignes d'événements qu'au format 30. 32 (V3.23, le Grand Solitaire à l'écran) : forme <c>ring</c> (anneau : <c>attackStarted</c> écrit
        /// <c>radius</c> et <c>innerRadius</c>) ; cercle en disques (<c>attackStarted</c> écrit <c>radius</c> et <c>discs</c> : centre et tick
        /// d'impact de chaque disque ; <c>attackLanded</c> et <c>attackCancelled</c> écrivent <c>disc</c>, son rang) ; route d'un ennemi
        /// (<c>behavior.route</c> dans l'en-tête). Sans anneau, disques ni route : mêmes lignes d'événements qu'au format 31. Un journal d'un
        /// autre format est refusé au rejeu.
        /// </summary>
        public const int LogFormatVersion = 33;

        // Identifiants stables du journal.
        public const string Resonance = "resonance";
        public const string RampartCharges = "rampartCharges";
        public const string EnduranceResource = "endurance";

        private sealed class Fighter
        {
            public CombatantSetup Setup = null!;
            public CharacterSetup? Character;
            public AssailantSetup? Assailant;
            public DerivedStats Stats = null!;

            /// <summary>
            /// Sous-lot V1.8d : bonus d'équipement en vigueur (personnage) : celui de l'en-tête, puis celui du dernier « bonus modifié »
            /// accepté ; <see cref="GearBonus.None"/> hors personnage. <see cref="Stats"/> est toujours calculé avec lui.
            /// </summary>
            public GearBonus Gear = GearBonus.None;

            /// <summary>
            /// Sous-lot V1.8d : variation cumulée des PV manquants (maximum − PV) due aux bonus modifiés (règle proportionnelle, signée) :
            /// sans elle, les PV manquants d'un vivant sont exactement ses dégâts subis moins ses soins (contrôle de l'instantané).
            /// </summary>
            public long GearHealthShift;

            /// <summary>
            /// Sous-lot V2.26 : PV manquants emportés d'un autre secteur (maximum − PV emportés), notés à la création et comptés une fois arrivé ;
            /// 0 sans état emporté.
            /// Les PV manquants d'un vivant arrivé avec un état sont ses dégâts subis moins ses soins plus cette valeur (contrôle de l'instantané).
            /// </summary>
            public long CarriedHealthShift;

            /// <summary>Sous-lot 8.1 : règles effectives (règles de base et modificateurs X1, évaluation des X2) ; neutres hors personnage.</summary>
            public CombatantRules Rules = null!;
            public readonly Dictionary<string, DerivedStats> AttackStats = new Dictionary<string, DerivedStats>(StringComparer.Ordinal);
            public int NextAttack;
            public HashSet<string> Castable = new HashSet<string>(StringComparer.Ordinal);
            public long? Health;
            public long? MaxHealth;
            public long Endurance;
            public long MaxEndurance;

            /// <summary>Premier tick compté pour la régénération (dernière dépense + délai) ; null = rien à régénérer.</summary>
            public long? RegenFromTick;
            public long RegenGranted;

            public long GlobalCooldownReadyTick;
            public readonly Dictionary<string, long> CooldownReadyTick = new Dictionary<string, long>(StringComparer.Ordinal);

            public bool Guarding;

            /// <summary>
            /// Entretien dû depuis le début du combat, en points entiers (M01), et son reliquat en unités brutes × ms (moins de
            /// 1000 × échelle). Sous-lot 8.2 : cumulé tick par tick au taux du moment (renforcements compris) ; à taux constant, égal à
            /// ⌊ coût/s × ticks gardés × durée du tick / 1000 ⌋ comme avant.
            /// </summary>
            public long GuardUpkeepDue;
            public long GuardUpkeepRemainder;

            /// <summary>Entretien déjà payé depuis le début du combat : le reliquat fractionnaire n'est jamais perdu (M01).</summary>
            public long GuardUpkeepPaid;

            public bool ParryOpen;
            public long ParryStartTick;
            public long ParryEndTick;             // fenêtre [début, fin[
            public bool ParrySucceeded;
            public long ParryRecoveryUntilTick;   // nouvelle parade refusée tant que tick < valeur

            /// <summary>
            /// Esquive (décision de Damien du 14 novembre 2026) : tick du début de la dernière esquive, null s'il n'y en a pas eu. Le bond, la
            /// fenêtre d'invulnérabilité et la recharge s'en déduisent (<c>combat.dodge</c>), voir CombatEngine.Dodge.cs.
            /// </summary>
            public long? DodgeStartTick;

            /// <summary>Esquive : direction unitaire du dernier bond (longueur <c>Planar.Unit</c>).</summary>
            public long DodgeDirectionX, DodgeDirectionZ;

            /// <summary>Sous-lot V2.28d (2) : en selle (vitesse de sa monture, aucune action de combat) ; personnage qui a une monture seulement.</summary>
            public bool Mounted;

            /// <summary>Relecture de la PR #180 : tick où il est monté en selle (commande mount acceptée, ou arrivée en selle) ; null à pied.</summary>
            public long? MountedTick;

            /// <summary>
            /// Sous-lot F7 : réconforté par un plat de fête (commande <c>comfort</c>, jusqu'à <c>comfortEnd</c>) : à pied, il marche
            /// <see cref="CombatRules.ComfortSpeedFactor"/> fois plus vite ; personnage seulement. Le monde ne l'envoie que hors combat.
            /// </summary>
            public bool Comforted;

            /// <summary>
            /// Sous-lot V2.44.2 : dans la neige hors des chemins (commande <c>snow</c>, jusqu'à <c>snowEnd</c>) : son pas est multiplié par
            /// <see cref="CombatRules.SnowSpeedFactor"/> ; personnage seulement. Le monde ne l'envoie que hors combat.
            /// </summary>
            public bool Snowbound;

            /// <summary>
            /// V3.16 (décision de Damien du 11 décembre 2026) : tick où le personnage s'est mis au repos (commande <c>rest</c> acceptée), null
            /// hors repos. Au repos, vivant et blessé, il regagne <see cref="CombatRules.RestHealthPerMille"/> pour mille de ses PV maximaux à
            /// chaque seconde pleine depuis ce tick (phase « regeneration »). Le monde ne l'envoie que hors combat.
            /// </summary>
            public long? RestedTick;

            /// <summary>
            /// V3.23 (moteur 0.38.0, instantané au format 13) : route d'un ennemi (<c>behavior.route</c>) : rang du point visé (le nombre de
            /// points : route finie) et tick de son arrivée au point visé s'il y attend, null sinon.
            /// </summary>
            public int RouteIndex;
            public long? RouteArrivedTick;

            /// <summary>
            /// Altérations actives (lot 7.2), une instance par clé : (altération, source) pour un cumul par source, (altération) sinon ;
            /// voir <see cref="StatusInstance"/>.
            /// </summary>
            public readonly Dictionary<StatusKey, StatusInstance> Statuses = new Dictionary<StatusKey, StatusInstance>();

            public int Resonance;
            public int RampartCharges;

            /// <summary>Sous-lot 12.6 : charges restantes de chaque objet de soin emporté (personnage).</summary>
            public readonly SortedDictionary<string, int> ConsumableCharges = new SortedDictionary<string, int>(StringComparer.Ordinal);

            /// <summary>Sous-lot 12.6 : tick à partir duquel un objet de soin peut de nouveau servir (recharge partagée) ; 0 au départ.</summary>
            public long ConsumableReadyTick;

            /// <summary>Numéro du prochain tour d'un assaillant (racine <c>assailantTurn:&lt;id&gt;:&lt;n&gt;</c>), sauts compris.</summary>
            public long NextTurn;

            /// <summary>Sous-lot 8.6 : tick du prochain tour programmé d'un assaillant ; null s'il n'y en a plus avant la fin (vue du pilote).</summary>
            public long? NextAttackTick;

            /// <summary>
            /// Lot 7.3 (A6) : provenance du premier effet qui a amené les points de vie à 0 (impact ou tick de DOT), cause = cet effet ;
            /// la ligne <c>died</c> et les retraits qui en découlent en héritent.
            /// </summary>
            public Provenance? LethalCause;

            /// <summary>Lot 7.3 : déclencheurs permanents (talents, compétences équipées, assaillant), triés (§5.4).</summary>
            public List<TriggerSlot> Triggers = null!;

            public Pcg32 Random = null!;
            public bool IsDead;

            /// <summary>
            /// Sous-lot 11.4d : présence dans le combat. Un combattant qui arrive en cours de route attend (<see cref="Presence.Pending"/>)
            /// jusqu'au tick de son arrivée ; un départ (commande <c>leave</c>) le rend absent pour la suite. Un absent ne coûte rien, n'agit
            /// pas, n'est ni ciblé, ni solide, ni compté dans un groupe.
            /// </summary>
            public Presence Presence;

            /// <summary>Tick d'arrivée (arrivé en cours de combat) et tick de départ ; null sinon.</summary>
            public long? ArrivedTick;
            public long? LeftTick;

            /// <summary>Départ accepté pendant ce tick (numéro de la commande <c>leave</c>), effectif en fin de tick ; null sinon.</summary>
            public int? LeaveCommand;

            public bool Absent => Presence != Presence.Present;

            /// <summary>Sous-lot 11.5 : un ennemi qui a un comportement s'est engagé (il approche et attaque) ; vrai d'emblée sans <c>aggroRange</c>.</summary>
            public bool Engaged;

            /// <summary>
            /// Revue Codex de la PR #33 (13e tour) : a annoncé une attaque dont l'impact tombe après la fin du combat (jamais mis en file) ; un
            /// ennemi à comportement reste arrêté jusqu'à la fin, comme pendant toute annonce.
            /// </summary>
            public bool AnnouncedToEnd;

            /// <summary>
            /// Revue Codex de la PR #33 (16e tour) : tick de l'engagement (0 pour un ennemi engagé d'emblée) ; null tant qu'il ne l'est pas. Ses
            /// pas autonomes partent de là.
            /// </summary>
            public long? EngagedTick;

            /// <summary>Revue Codex de la PR #33 (17e tour) : une charge l'a réellement porté (ligne <c>charged</c>) ; sa place n'est plus bornée par ses pas.</summary>
            public bool Charged;

            /// <summary>
            /// Sous-lot 11.5 (revue Codex de la PR #33) : a reçu un impact ou un tick de DOT, même entièrement absorbé ou transféré ; un ennemi
            /// en attente s'engage alors (raison <c>hit</c>).
            /// </summary>
            public bool Struck;

            /// <summary>
            /// Sous-lot 11.5 (revue Codex de la PR #33, tour 6) : a reçu une provocation, même expirée ou retirée avant la phase d'engagement
            /// (provocation d'un tick, source partie) ; un ennemi en attente s'engage alors (raison <c>taunt</c>).
            /// </summary>
            public bool Taunted;

            /// <summary>
            /// Sous-lot V2.4 (bêtes qui se battent) : a reçu un impact ou un tick de DOT d'un personnage, même entièrement absorbé ou paré. Le
            /// monde ne donne expérience, butin et objectifs que pour une créature qu'un personnage a frappée : un sanglier tué par des loups
            /// ne compte pas. Hors journal ; dans l'instantané (format 5).
            /// </summary>
            public bool HurtByCharacter;

            /// <summary>
            /// Relecture de la PR #104 : ennemi à comportement qui a remarqué un joueur (voir <c>Notices</c>) ; seul il vise un joueur au-delà de
            /// sa distance d'engagement. Vrai d'emblée sans distance d'engagement. Hors journal ; dans l'instantané (format 5).
            /// </summary>
            public bool Noticed;

            /// <summary>
            /// Sous-lot V2.4.1 : bête engagée qui erre, au calme depuis ce tick (aucun ennemi à sa distance d'engagement, voir <c>Quiet</c>) ;
            /// null sinon. Au bout de <c>combat.wander.calmMs</c>, elle se désengage. Dans l'instantané (format 6).
            /// </summary>
            public long? QuietSince;

            /// <summary>
            /// Sous-lot V2.4.1 : nombre de fois qu'elle s'est calmée (désengagée). Après un calme, seul un nouveau coup reçu (<see cref="Struck"/>,
            /// remis à faux) l'engage pour « hit » : les dégâts déjà subis ne comptent plus. Dans l'instantané (format 6).
            /// </summary>
            public long Calms;

            /// <summary>
            /// Relecture de la PR #111 : frappée par un personnage depuis son dernier calme (comme <see cref="HurtByCharacter"/> tant qu'elle ne
            /// s'est jamais calmée). Un calme la remet à faux, pas <see cref="HurtByCharacter"/> (le crédit du joueur reste) : une bête calmée
            /// puis réengagée contre une bête ne « remarque » pas d'emblée un joueur au loin. Dans l'instantané (format 6).
            /// </summary>
            public bool CharacterHitSinceCalm;

            public AssailantBehavior? Behavior => Assailant?.Behavior;

            /// <summary>Compagnons : état d'un compagnon (ordre, jauge de lien, attaque à deux) ; null pour tout autre combattant.</summary>
            public CompanionState? Companion;

            /// <summary>Hors du combat : mort ou absent. Remplace « mort » partout où un combattant ne doit plus compter.</summary>
            public bool Out => IsDead || Presence != Presence.Present;

            /// <summary>Sous-lot 11.4 : état spatial dans un combat positionné ; null sinon.</summary>
            public Body? Body;
            public readonly CombatantResult Result = new CombatantResult();

            public string Id => Setup.Id;
            public string Team => Setup.Team;

            /// <summary>V2.97 : numéro de son équipe dans le combat (réponses d'hostilité gardées par paire).</summary>
            public int TeamIndex;
        }

        /// <summary>Sous-lot 11.4d : présence d'un combattant (voir <see cref="Fighter.Presence"/>).</summary>
        private enum Presence
        {
            Present = 0,
            Pending = 1,
            Left = 2,
            Refused = 3,
        }

        /// <summary>Clé d'une instance d'altération sur une cible : la source n'y figure que pour un cumul par source (DOT, A13).</summary>
        private readonly struct StatusKey : IEquatable<StatusKey>
        {
            public readonly string State;
            public readonly string? Source;

            public StatusKey(string state, string? source)
            {
                State = state;
                Source = source;
            }

            public bool Equals(StatusKey other) => string.Equals(State, other.State, StringComparison.Ordinal) && string.Equals(Source, other.Source, StringComparison.Ordinal);
            public override bool Equals(object? obj) => obj is StatusKey other && Equals(other);
            public override int GetHashCode() => unchecked(StringComparer.Ordinal.GetHashCode(State) * 31 + (Source is null ? 0 : StringComparer.Ordinal.GetHashCode(Source)));
        }

        /// <summary>
        /// Instance d'un état temporaire (correctif 6.1, M02). <see cref="Id"/> est unique dans le combat et jamais réutilisé ;
        /// <see cref="Generation"/> augmente à chaque renouvellement. Une échéance programmée porte le couple (instance,
        /// génération) en vigueur au moment où elle a été programmée : elle n'agit que si ce couple est toujours celui de
        /// l'état actif. Une échéance périmée (renouvellement, retrait à la mort, réapplication après expiration) ne
        /// déclenche donc jamais de transition, et un état non cumulable expire exactement une fois.
        /// </summary>
        private sealed class StatusInstance
        {
            public long Id;
            public int Generation;
            public StatusDefinition Definition = null!;
            public StatusKey Key;

            /// <summary>Combattant qui porte l'instance.</summary>
            public Fighter Owner = null!;

            /// <summary>Combattant qui a posé (ou renouvelé en dernier) l'instance ; null pour une rupture de garde par l'entretien.</summary>
            public string? Source;

            /// <summary>
            /// Hors DOT : actif tant que tick &lt; UntilTick, retiré en phase 1 du tick UntilTick. DOT : fin de l'instance ; le dernier
            /// tick est le premier dont le suivant dépasserait cette fin, et il expire l'instance en phase 4 après ses dégâts.
            /// </summary>
            public long UntilTick;

            /// <summary>DOT : puissance figée par tick (puissance de la source × coefficient), la plus forte conservée au renouvellement.</summary>
            public Fixed Power;

            /// <summary>DOT : tick du prochain tick de dégâts (cadence d'origine, jamais décalée par un renouvellement, D4).</summary>
            public long NextTick;

            /// <summary>Sous-lot 8.2 (X4), bouclier : valeur restante ; épuisé à 0, retiré en fin de tick (<c>depleted</c>).</summary>
            public long Absorb;

            /// <summary>Sous-lot 8.2 : provenance de l'effet qui a épuisé le bouclier (cause de son retrait) ; null tant qu'il reste une valeur.</summary>
            public Provenance? DepletedBy;

            /// <summary>
            /// Sous-lot 8.3 : rang de la dernière application acceptée (nouvelle ou renouvellement), unique dans le combat : la provocation
            /// et la protection les plus récentes l'emportent.
            /// </summary>
            public long AppliedSeq;

            /// <summary>
            /// Lot 7.3 (A1, A2) : provenance de la dernière application acceptée, cause = son <c>stateApplied</c>, avec l'instance et la
            /// génération courantes. Un renouvellement la remplace ; un refus n'y touche pas. Ticks de DOT, expiration et état accordé
            /// la lisent au moment où ils agissent (A3 à A5).
            /// </summary>
            public Provenance Origin = null!;

            /// <summary>Lot 7.3 : déclencheurs portés par l'instance (identité : numéro d'instance) ; null si l'altération n'en a pas.</summary>
            public TriggerSlot[]? Slots;

            public string State => Definition.Id;
        }

        private abstract class Scheduled { }

        private sealed class CommandItem : Scheduled
        {
            public int Index;
            public CombatCommand Command = null!;
        }

        /// <summary>Sous-lot 11.4d : arrivée d'un combattant au début d'un tick (phase <c>setup</c>).</summary>
        private sealed class ArrivalItem : Scheduled
        {
            public Fighter Fighter = null!;
        }

        private sealed class AssailantTurn : Scheduled
        {
            public Fighter Fighter = null!;
            public long Turn;
        }

        private sealed class CooldownExpiry : Scheduled
        {
            public Fighter Fighter = null!;
            public string Skill = null!;
        }

        private sealed class StateExpiry : Scheduled
        {
            public Fighter Fighter = null!;
            public StatusKey Key;
            public long Instance;
            public int Generation;
        }

        /// <summary>Tick d'un DOT (lot 7.2) : un seul élément par instance, qui se reprogramme lui-même en phase 4.</summary>
        private sealed class DotTick : Scheduled
        {
            public Fighter Fighter = null!;
            public StatusKey Key;
            public long Instance;
        }

        private sealed class ParryWindowEnd : Scheduled
        {
            public Fighter Fighter = null!;
            public long StartTick;

            /// <summary>Provenance héritée de la commande <c>parry</c> qui a ouvert la fenêtre, cause = <c>parryStarted</c>.</summary>
            public Provenance Origin = null!;
        }

        private sealed class PendingAction
        {
            public Fighter Actor = null!;
            public SkillDefinition? Skill;
            public SkillCombatDefinition? Combat;
            public AssailantAttack? Attack;
            public Fighter? Target;

            /// <summary>Provenance des conséquences de l'action (impacts, gains), cause = <c>skillCast</c> ou <c>attackStarted</c>.</summary>
            public Provenance Origin = null!;

            /// <summary>Faux pour une action qui dépense de la Résonance : pas de génération récursive (A5).</summary>
            public bool GeneratesResonance = true;

            /// <summary>Sous-lot 8.4 (X8) : Charges dépensées au lancement, pour le coefficient par Charge de la compétence.</summary>
            public int ChargesSpent;

            /// <summary>Lot 7.3 : frappe d'une réaction (effet <c>strike</c>), au rang du déclencheur ; ni compétence ni attaque.</summary>
            public TriggerEffect? Strike;
            public int StrikeRank = 1;

            /// <summary>Compagnons : impact d'une attaque à deux (ses coups ne remplissent pas la jauge de lien).</summary>
            public bool Duo;

            public SkillTargeting Targeting => Combat?.Targeting ?? Attack?.Targeting ?? SkillTargeting.Enemy;

            /// <summary>Sous-lot 11.4b : portée ou rayon de la compétence ; les attaques d'assaillant n'en ont pas encore (11.4c).</summary>
            public Fixed? Range => Combat?.Range;
            public bool Unblockable => Combat?.Unblockable ?? Attack?.Unblockable ?? Strike!.Unblockable;

            /// <summary>Sous-lot 11.4c : défenses admises par l'impact (une attaque d'assaillant les déclare ; compétences et frappes : non imparables).</summary>
            public bool Parryable => Attack?.Parryable ?? !Unblockable;
            public bool Guardable => Attack?.Guardable ?? !Unblockable;

            /// <summary>Sous-lot 11.4c : origine du coup pour le bouclier quand ce n'est pas l'acteur (zone : son origine verrouillée).</summary>
            public long? FromX, FromZ;
            public IReadOnlyList<StatusApplication> Applies => Combat?.Applies ?? Attack?.Applies ?? (IReadOnlyList<StatusApplication>)Array.Empty<StatusApplication>();

            /// <summary>Sous-lot 8.3 (X5) : l'action inflige-t-elle des dégâts directs ? Faux pour une compétence de soutien.</summary>
            public bool Damaging => Combat?.HasDamage ?? true;

            /// <summary>Sous-lot 8.3 : applications portées sur chaque cible de l'action (sans cible propre).</summary>
            public IEnumerable<StatusApplication> TargetApplies => Applies.Where(a => a.Target == ApplicationTarget.Targets);
            public DamageType DamageType => Combat?.DamageType ?? Attack?.DamageType ?? Strike!.DamageType!.Value;
        }

        /// <summary>Un budget du tick ou la capacité de la file serait dépassé par le traitement suivant (lot 7.1).</summary>
        private sealed class BudgetExceeded : Exception
        {
            public string Reason { get; }
            public long Limit { get; }

            public BudgetExceeded(string reason, long limit)
            {
                Reason = reason;
                Limit = limit;
            }
        }

        /// <summary>
        /// Coût d'un traitement (lot 7.1) : unités de travail, lignes de simulation comptées, places de file prises.
        /// Une opération (retrait de la file, impact, application ou retrait d'état, passage d'un combattant) vaut une
        /// unité ; une ligne vaut une unité et une ligne ; une mise en file vaut une unité et une place.
        /// </summary>
        private readonly struct Cost
        {
            public readonly long Work;
            public readonly long Events;
            public readonly long Queue;

            public Cost(long work, long events, long queue)
            {
                Work = work;
                Events = events;
                Queue = queue;
            }

            public static readonly Cost None = new Cost(0, 0, 0);
            public static readonly Cost Op = new Cost(1, 0, 0);
            public static readonly Cost Line = new Cost(1, 1, 0);
            public static readonly Cost Enqueue = new Cost(1, 0, 1);

            public static Cost operator +(Cost a, Cost b) =>
                new Cost(checked(a.Work + b.Work), checked(a.Events + b.Events), checked(a.Queue + b.Queue));

            public static Cost operator *(long k, Cost c) => new Cost(checked(k * c.Work), checked(k * c.Events), checked(k * c.Queue));

            public Cost If(bool condition) => condition ? this : None;

            /// <summary>Majorant composante par composante (lot 7.3, réservation majorée d'une réaction).</summary>
            public static Cost Max(Cost a, Cost b) => new Cost(Math.Max(a.Work, b.Work), Math.Max(a.Events, b.Events), Math.Max(a.Queue, b.Queue));
        }

        private readonly CombatSetup _setup;
        private readonly CombatRules _rules;
        private readonly ICombatLog _log;
        private readonly List<Fighter> _fighters;          // ordre du scénario
        private readonly List<Fighter> _fightersById;      // ordre ordinal des identifiants
        private readonly Dictionary<string, Fighter> _byId;
        private readonly EventQueue<Scheduled> _queue = new EventQueue<Scheduled>();
        private readonly long _tickMs;
        private readonly long _durationTicks;
        private readonly long _globalCooldownTicks;
        private readonly long _regenDelayTicks;
        private readonly CombatantRules _baseRules;
        private readonly StatusCatalog _statuses;
        private readonly Dictionary<string, int> _statusOrder = new Dictionary<string, int>(StringComparer.Ordinal);
        private long _sequence;
        private long _lastEid;
        private long _lastStatusInstance;
        private long _lastApplication;

        /// <summary>Sous-lot 8.3 : le catalogue contient-il une protection ? (majorant des frappes de réaction, ligne de transfert)</summary>
        private readonly bool _hasProtections;
        private long _eventsThisTick;
        private long _workThisTick;
        private bool _countEvents;

        // Réserve du traitement en cours (lot 7.1) : le travail et les lignes ne peuvent pas dépasser ces valeurs, ni les
        // mises en file ce nombre. Hors traitement, la réserve est vide : toute consommation non réservée est une erreur.
        private long _scopeWork;
        private long _scopeEvents;
        private long _scopeEnqueues;

        private long _peakWork;
        private long _peakEvents;
        private long _peakPending;

        public long CurrentTick { get; private set; }

        /// <summary>Travail consommé par le dernier tick simulé (lot 7.1, diagnostic hors journal).</summary>
        public long LastTickWork { get; private set; }

        /// <summary>Lignes de simulation comptées au dernier tick simulé (lot 7.1, diagnostic hors journal).</summary>
        public long LastTickEvents { get; private set; }
        public bool IsFinished => Result != null;
        public CombatResult? Result { get; private set; }

        /// <exception cref="CombatSetupException">Le combat est invalide (voir <see cref="CombatSetup.Validate"/>).</exception>
        public CombatEngine(CombatSetup setup, ICombatLog log) : this(setup, log, queueBound: true) { }

        /// <summary>Réservé aux tests : <paramref name="queueBound"/> faux omet le majorant de saturation (correctif 7.2) pour
        /// exercer l'arrêt <c>queueLimitExceeded</c>, devenu un filet de sécurité inatteignable pour un combat validé.</summary>
        internal CombatEngine(CombatSetup setup, ICombatLog log, bool queueBound) : this(setup, log, queueBound, numericLimits: true) { }

        /// <summary>Réservé aux tests (correctif 7.3.1) : <paramref name="numericLimits"/> faux omet le précontrôle numérique pour
        /// exercer l'arrêt <c>overflow</c> et vérifier qu'aucun impact n'est appliqué à moitié.</summary>
        internal CombatEngine(CombatSetup setup, ICombatLog log, bool queueBound, bool numericLimits) : this(setup, log, queueBound, numericLimits, null) { }

        /// <summary>
        /// Sous-lot 11.4d : avec <paramref name="snapshot"/>, le moteur est reconstruit dans l'état de l'instantané (voir
        /// <see cref="Restore"/>) : rien n'est mis en file ni écrit au journal à la construction.
        /// </summary>
        private CombatEngine(CombatSetup setup, ICombatLog log, bool queueBound, bool numericLimits, CombatSnapshot? snapshot)
        {
            _setup = setup ?? throw new ArgumentNullException(nameof(setup));
            _log = log ?? throw new ArgumentNullException(nameof(log));
            var violations = setup.Validate(queueBound, numericLimits);
            if (violations.Count > 0) throw new CombatSetupException(violations);
            // Sous-lot V2.28c : un espace simulé garde au plus 256 obstacles (l'aire d'une zone, qui peut en avoir plus, est simulée par secteurs).
            if (setup.Space is CombatSpace space && space.Obstacles.Count > SpaceLimits.MaxObstacles)
                throw new CombatSetupException(new[] { new EdS.Domain.RuleViolation(EdS.Domain.RuleViolationKind.LimitExceeded,
                    $"{space.Obstacles.Count} obstacles dans un espace simulé, au plus {SpaceLimits.MaxObstacles} (une aire plus grande se simule par secteurs).", "space.obstacles") });

            _rules = setup.Combat;
            _tickMs = _rules.TickMilliseconds;
            _durationTicks = setup.DurationMs / _tickMs;
            _globalCooldownTicks = _rules.GlobalCooldownMs / _tickMs;
            _regenDelayTicks = _rules.EnduranceRegenDelayMs / _tickMs;
            _baseRules = CombatantRules.For(_rules, ModifierSet.Empty);
            _statuses = _rules.Statuses;
            for (int i = 0; i < _statuses.Definitions.Count; i++) _statusOrder[_statuses.Definitions[i].Id] = i;
            _hasProtections = _statuses.Definitions.Any(d => d.IsProtection);

            _fighters = setup.Combatants.Select(CreateFighter).ToList();
            _fightersById = _fighters.OrderBy(f => f.Id, StringComparer.Ordinal).ToList();
            _byId = _fighters.ToDictionary(f => f.Id, StringComparer.Ordinal);
            LinkCompanions();   // compagnons
            BuildTriggerIndex();
            InitSpace();
            if (snapshot != null)
            {
                LoadSnapshot(snapshot);
                return;
            }

            // Sous-lot 11.4d : une arrivée par combattant qui arrive en cours de combat, dans l'ordre du scénario.
            foreach (Fighter f in _fighters)
                if (f.Setup.ArrivalMs is long arrivalMs) Schedule(arrivalMs / _tickMs, CombatPhase.Setup, new ArrivalItem { Fighter = f });
            for (int i = 0; i < setup.Commands.Count; i++)
            {
                CombatCommand command = setup.Commands[i];
                Schedule(command.AtMs / _tickMs, PhaseOf(command), new CommandItem { Index = i, Command = command });
            }
            foreach (Fighter f in _fighters)
                if (!f.Absent && f.Assailant is { } assailant && assailant.FirstAttackMs / _tickMs < _durationTicks)
                {
                    f.NextAttackTick = assailant.FirstAttackMs / _tickMs;
                    Schedule(f.NextAttackTick.Value, CombatPhase.Commands, new AssailantTurn { Fighter = f, Turn = f.NextTurn++ });
                }
            for (int i = 0; i < setup.Commands.Count; i++) CountSubmitted(setup.Commands[i]);

            _log.Append(CombatLogHeader.Write(setup));
            foreach (Fighter f in _fighters)
                if (!f.Absent) LogCombatant(f);
        }

        /// <summary>Simule un combat complet et renvoie son résultat.</summary>
        public static CombatResult Run(CombatSetup setup, ICombatLog log)
        {
            var engine = new CombatEngine(setup, log);
            while (engine.Step()) { }
            return engine.Result!;
        }

        private Fighter CreateFighter(CombatantSetup setup)
        {
            var f = new Fighter { Setup = setup, Random = new Pcg32(unchecked((ulong)_setup.Seed), StreamOf(setup.Id)), Body = CreateBody(setup),
                Presence = setup.ArrivalMs is null ? Presence.Present : Presence.Pending,
                Engaged = setup is AssailantSetup { Behavior: { AggroRange: null } } };   // sous-lot 11.5 : sans distance d'engagement, engagé d'emblée
            if (f.Engaged) f.EngagedTick = 0;
            f.Noticed = f.Engaged;   // relecture de la PR #104 : engagé d'emblée, il a « remarqué » tout le monde
            f.Result.Id = setup.Id;
            f.Result.Team = setup.Team;
            f.TeamIndex = TeamIndexOf(setup.Team);   // V2.97
            switch (setup)
            {
                case CharacterSetup character:
                    f.Character = character;
                    // Sous-lot 8.1 : mêmes fonctions que la validation (précontrôle) : modificateurs agrégés, statistiques, règles.
                    ModifierSet modifiers = ModifierSet.For(character);
                    f.Gear = character.Gear;
                    f.Stats = CombatantStats.ForCharacter(_setup.Stats, character.Build, modifiers, character.Gear);
                    f.Rules = CombatantRules.For(_rules, modifiers, character.Shield);   // sous-lot V1.2 : garde du bouclier porté
                    f.MaxHealth = f.Stats.MaxHealth.RoundToInt(RoundingMode.Floor);
                    f.Health = f.MaxHealth;
                    f.MaxEndurance = f.Stats.MaxEndurance.RoundToInt(RoundingMode.Floor);
                    f.Endurance = f.MaxEndurance;
                    foreach (ConsumableSetup consumable in character.Consumables) f.ConsumableCharges[consumable.Id] = consumable.Charges;   // sous-lot 12.6
                    foreach (string skill in character.Build.ActiveSkills) f.Castable.Add(skill);
                    if (character.Build.Ultimate != null) f.Castable.Add(character.Build.Ultimate);
                    break;
                case DummySetup dummy:
                    f.Rules = _baseRules;
                    f.Stats = CombatantStats.ForDefenses(_setup.Stats, dummy.Armor, dummy.MagicResistance, dummy.StatusResistance);
                    break;
                case AssailantSetup assailant:
                    f.Assailant = assailant;
                    f.Rules = _baseRules;
                    // Sous-lot 11.1 : un assaillant mortel a des PV ; sans PV (null), il reste l'assaillant d'entraînement (A21).
                    f.MaxHealth = assailant.Health;
                    f.Health = assailant.Health;
                    f.Stats = CombatantStats.ForDefenses(_setup.Stats, assailant.Armor, assailant.MagicResistance, assailant.StatusResistance);
                    foreach (AssailantAttack attack in assailant.Attacks)
                        f.AttackStats[attack.Id] = CombatantStats.ForAssailantAttack(_setup.Stats, attack.RawDamage);
                    break;
            }
            // Sous-lot V2.26 : PV manquants emportés, notés dès la création (un absent ne reçoit aucun bonus modifié avant son arrivée : son
            // maximum à l'arrivée est celui-ci) ; ils ne comptent qu'une fois le combattant arrivé (ApplyCarried, contrôle de l'instantané).
            if (setup.Carried?.Health is long carriedHealth && f.MaxHealth is long carriedMax) f.CarriedHealthShift = checked(carriedMax - carriedHealth);
            return f;
        }

        /// <summary>Flux PCG32 propre à chaque combattant (FNV-1a 64 de son identifiant) : ajouter un combattant ne décale pas les tirages des autres.</summary>
        internal static ulong StreamOf(string id)
        {
            ulong hash = 14695981039346656037UL;
            foreach (byte b in Encoding.UTF8.GetBytes(id))
                unchecked { hash = (hash ^ b) * 1099511628211UL; }
            return hash;
        }

        /// <summary>Avance d'un tick. Renvoie faux quand le combat est terminé.</summary>
        public bool Step()
        {
            if (IsFinished) return false;
            long tick = CurrentTick;
            _eventsThisTick = 0;
            _workThisTick = 0;
            _dealtThisTick.Clear();   // V3.23 : relevé des dégâts du tick qui commence
            _impactsThisTick.Clear();   // V3.27.0 : et de ses impacts
            _scopeWork = _scopeEvents = _scopeEnqueues = 0;
            _countEvents = true;
            try
            {
                RunArrivals(tick);   // sous-lot 11.4d : combattants qui arrivent à ce tick
                RunGear(tick);       // sous-lot V1.8d : bonus modifiés, après toutes les arrivées
                RunExpirations(tick);
                RunEngagements(tick);   // sous-lot 11.5 : ennemis qui s'engagent
                RunCompanionOrders(tick);   // compagnons : « cibler » et « revenir » qui prennent fin
                List<PendingAction> actions = RunCommands(tick);
                RunMovement(tick);   // sous-lot 11.4 : combat positionné seulement
                RunResolution(tick, actions);
                RunPeriodic(tick);
                RunRegeneration(tick);
                RunEndOfTick(tick);
                CloseScope();
            }
            catch (BudgetExceeded e)
            {
                Abort(tick, e.Reason, e.Limit);
            }
            catch (OverflowException)
            {
                Abort(tick, "overflow", null);
            }
            RecordTickPeaks();
            LastTickWork = _workThisTick;
            LastTickEvents = _eventsThisTick;
            if (!IsFinished) CurrentTick++;
            return !IsFinished;
        }

        // --- Phase 1 : expirations ---------------------------------------------------------------

        private void RunExpirations(long tick)
        {
            while (_queue.TryPeek(tick, CombatPhase.Expirations, out Scheduled item))
            {
                if (ProcessTriggerItem(tick, CombatPhase.Expirations, item)) continue;
                ReserveAndDequeue(Cost.Op + ExpirationCost(tick, item));
                Charge(1);
                switch (item)
                {
                    case CooldownExpiry expiry:
                        if (!expiry.Fighter.Absent && expiry.Fighter.CooldownReadyTick.TryGetValue(expiry.Skill, out long ready) && ready == tick)
                            Emit(tick, CombatPhase.Expirations, "cooldownReady", Provenance.NewRoot($"cooldown:{expiry.Fighter.Id}:{expiry.Skill}:{tick}", expiry.Fighter.Id),
                                w => w.Field("actor", expiry.Fighter.Id).Field("skill", expiry.Skill));
                        break;
                    case ParryWindowEnd end:
                        CloseParryWindow(tick, end);
                        break;
                    case StateExpiry state:
                        ExpireState(tick, state);
                        break;
                }
            }
        }

        /// <summary>
        /// Coût exact d'une échéance hors retrait : une ligne si elle agit, rien si elle est périmée ; une expiration d'altération
        /// ajoute le retrait de l'état et l'application éventuelle de l'état accordé (<see cref="StatusDefinition.GrantsOnExpiry"/>).
        /// </summary>
        private Cost ExpirationCost(long tick, Scheduled item) => item switch
        {
            // Sous-lot 11.4d : un parti n'annonce plus ses recharges.
            CooldownExpiry e => Cost.Line.If(!e.Fighter.Absent && e.Fighter.CooldownReadyTick.TryGetValue(e.Skill, out long ready) && ready == tick),
            ParryWindowEnd e => Cost.Line.If(e.Fighter.ParryOpen && e.Fighter.ParryStartTick == e.StartTick),
            StateExpiry e => IsCurrent(e, out StatusInstance? status) ? EndStatusCost(tick, status) : Cost.None,
            _ => Cost.None,
        };

        private static bool IsCurrent(StateExpiry expiry, out StatusInstance status) =>
            expiry.Fighter.Statuses.TryGetValue(expiry.Key, out status!) && status.Id == expiry.Instance && status.Generation == expiry.Generation;

        private void CloseParryWindow(long tick, ParryWindowEnd end)
        {
            Fighter f = end.Fighter;
            if (!f.ParryOpen || f.ParryStartTick != end.StartTick) return;   // fenêtre déjà fermée (rupture, mort)
            f.ParryOpen = false;
            long? recoveryUntil = null;
            if (!f.ParrySucceeded)
            {
                f.ParryRecoveryUntilTick = checked(tick + f.Rules.ParryFailureRecoveryMs / _tickMs);
                recoveryUntil = f.ParryRecoveryUntilTick;
                f.Result.FailedParries++;
            }
            Emit(tick, CombatPhase.Expirations, "parryEnded", end.Origin, w => w
                .Field("actor", f.Id).Field("outcome", f.ParrySucceeded ? "success" : "failed").Field("recoveryUntilTick", recoveryUntil));
        }

        private void ExpireState(long tick, StateExpiry expiry)
        {
            // Échéance périmée : état renouvelé (autre génération), retiré, ou remplacé par une nouvelle instance.
            if (!IsCurrent(expiry, out StatusInstance? status)) return;
            EndStatus(tick, CombatPhase.Expirations, expiry.Fighter, status);
        }

        // --- Phase 2 : commandes -----------------------------------------------------------------

        private List<PendingAction> RunCommands(long tick)
        {
            var batch = new List<(Fighter Actor, int Index, Scheduled Item)>();
            while (_queue.TryPeek(tick, CombatPhase.Commands, out Scheduled item))
            {
                ReserveAndDequeue(Cost.Op);
                Charge(1);
                if (item is CommandItem command) batch.Add((_byId[command.Command.Actor], command.Index, item));
                else batch.Add((((AssailantTurn)item).Fighter, -1, item));   // le tour d'un assaillant passe avant ses éventuelles commandes
            }

            var actions = new List<PendingAction>();
            // Tri stable : initiative décroissante, identifiant ordinal, puis ordre du scénario.
            foreach (var entry in batch
                .OrderByDescending(c => c.Actor.Setup.Initiative)
                .ThenBy(c => c.Actor.Id, StringComparer.Ordinal)
                .ThenBy(c => c.Index))
            {
                Reserve(entry.Item is CommandItem planned ? CommandCost(tick, planned) : AssailantTurnCost(tick, entry.Actor));
                PendingAction? action = entry.Item is CommandItem command ? Execute(tick, command) : AssailantAttacks(tick, (AssailantTurn)entry.Item);
                if (action != null) actions.Add(action);
            }
            DrainTriggers(tick, CombatPhase.Commands);
            return actions;
        }

        /// <summary>Coût exact d'une commande, calculé avec les mêmes contrôles que son exécution, sans rien modifier.</summary>
        private Cost CommandCost(long tick, CommandItem item)
        {
            Fighter actor = _byId[item.Command.Actor];
            switch (item.Command.Action)
            {
                case CombatAction.GuardStart:
                case CombatAction.GuardStop:
                case CombatAction.Move:   // sous-lot 11.4 : moveStarted, moveStopped ou refus
                case CombatAction.Stop:
                case CombatAction.Select:   // sous-lot 11.4c : targetSelected ou refus
                    return Cost.Line;
                case CombatAction.Leave:    // sous-lot 11.4d : départ noté sans ligne (effectif en fin de tick) ou refus
                    return Cost.Line.If(CheckLeave(actor) != null);
                case CombatAction.Consume:   // sous-lot 12.6 : consumed ou refus
                    return Cost.Line;
                case CombatAction.Dodge:   // esquive : dodgeStarted ou refus
                case CombatAction.Order:   // compagnons : orderGiven ou refus
                case CombatAction.Duo:     // compagnons : duoStarted ou refus
                case CombatAction.Mount:   // sous-lot V2.28d (2) : mounted ou refus
                case CombatAction.Dismount:   // dismounted ou refus
                case CombatAction.Comfort:    // sous-lot F7 : comforted ou refus
                case CombatAction.ComfortEnd: // comfortEnded ou refus
                case CombatAction.Snow:       // sous-lot V2.44.2 : snowbound ou refus
                case CombatAction.SnowEnd:    // snowEnded ou refus
                case CombatAction.Rest:       // V3.16 : rested ou refus
                case CombatAction.RestEnd:    // restEnded ou refus
                    return Cost.Line;
                case CombatAction.Parry:
                    return CheckParry(tick, actor) is null ? Cost.Enqueue + Cost.Line : Cost.Line;
                default:
                    var (skill, target, resonanceCost) = CastContext(item, actor);
                    if (CheckSkill(tick, actor, skill, target, resonanceCost) != null) return Cost.Line;
                    SkillCombatDefinition combat = skill!.Combat!;
                    return Cost.Enqueue.If(actor.Rules.CooldownMs(skill, combat) / _tickMs > 0) + Observable(TriggerEvent.SkillCast) + GainCost(actor, combat.RampartChargeGain)
                        + GainCost(actor, combat.ResonanceGain);   // sous-lot 8.4
            }
        }

        /// <summary>
        /// Coût exact du tour d'un assaillant : prochain tour s'il tombe avant la fin, et une ligne (<c>attackSkipped</c>, diagnostic,
        /// ou <c>attackStarted</c>, observable).
        /// </summary>
        private Cost AssailantTurnCost(long tick, Fighter assailant)
        {
            if (assailant.Out) return Cost.None;   // sous-lot 11.1 : tour périmé, abandonné sans ligne (voir AssailantAttacks) ; 11.4d : parti
            AssailantSetup setup = assailant.Assailant!;
            AssailantAttack attack = setup.Attacks[assailant.NextAttack];
            Fighter? target = attack.Targeting == SkillTargeting.Enemy ? SingleTarget(assailant) : null;
            bool skipped = BlockReason(assailant, StatusBlocks.AssailantAttacks) != null || CompanionIdle(tick, assailant) != null || IdleReason(assailant, attack, target) != null
                || (target is { Out: true } && UsesTarget(attack)) || DirectedReach(assailant, attack, target) != null;
            // Sous-lot 11.4c : une attaque annoncée (ou une zone) programme son impact, s'il tombe avant la fin.
            bool impact = !skipped && Deferred(attack) && ImpactTickOf(tick, attack) < _durationTicks;
            // V3.23 : un cercle en disques programme un impact par disque qui tombe avant la fin.
            long impacts = !impact ? 0 : attack.Discs.Count == 0 ? 1
                : attack.Discs.Count(d => checked(ImpactTickOf(tick, attack) + d.DelayMs / _tickMs) < _durationTicks);
            return Cost.Enqueue.If(checked(tick + setup.IntervalMs / _tickMs) < _durationTicks) + (skipped ? Cost.Line : Observable(TriggerEvent.SkillCast))
                + impacts * Cost.Enqueue;
        }

        private (SkillDefinition? Skill, Fighter? Target, int ResonanceCost) CastContext(CommandItem item, Fighter actor)
        {
            CombatCommand command = item.Command;
            Fighter? target = command.Target != null ? _byId[command.Target] : null;
            SkillDefinition? skill = null;
            actor.Character?.Class.TryGetSkill(command.Skill!, out skill);
            bool isUltimate = skill != null && actor.Character?.Build.Ultimate == skill.Id;
            return (skill, target, isUltimate ? _rules.UltimateResonanceCost : 0);
        }

        /// <summary>Valide une commande sans rien modifier, puis seulement l'applique (refus atomique).</summary>
        private PendingAction? Execute(long tick, CommandItem item)
        {
            CombatCommand command = item.Command;
            Fighter actor = _byId[command.Actor];
            Provenance root = Provenance.NewRoot($"command:{item.Index}", actor.Id);
            switch (command.Action)
            {
                case CombatAction.GuardStart:
                    if (Reject(tick, item, actor, CheckGuardStart(tick, actor))) return null;
                    actor.Guarding = true;
                    Emit(tick, CombatPhase.Commands, "guardStarted", root, w => w.Field("actor", actor.Id).Field("command", item.Index).Field("endurance", actor.Endurance));
                    return null;

                case CombatAction.GuardStop:
                    if (Reject(tick, item, actor, CheckAlive(actor) ?? (actor.Guarding ? null : "guardNotActive"))) return null;
                    actor.Guarding = false;
                    ResumeRegeneration(actor, tick);
                    Emit(tick, CombatPhase.Commands, "guardStopped", root, w => w.Field("actor", actor.Id).Field("command", item.Index).Field("endurance", actor.Endurance));
                    return null;

                case CombatAction.Parry:
                    if (Reject(tick, item, actor, CheckParry(tick, actor))) return null;
                    actor.ParryOpen = true;
                    actor.ParryStartTick = tick;
                    actor.ParryEndTick = checked(tick + actor.Rules.ParryWindowMs / _tickMs);   // ≥ 1 tick (CombatantRules)
                    actor.ParrySucceeded = false;
                    var end = new ParryWindowEnd { Fighter = actor, StartTick = tick };
                    Schedule(actor.ParryEndTick, CombatPhase.Expirations, end);
                    long started = Emit(tick, CombatPhase.Commands, "parryStarted", root, w => w
                        .Field("actor", actor.Id).Field("command", item.Index).Field("windowEndTick", actor.ParryEndTick).Field("guarding", actor.Guarding));
                    end.Origin = root.CausedBy(started);
                    return null;

                // Sous-lot 11.4 : intention de déplacement, appliquée par la phase « movement » de ce tick.
                case CombatAction.Move:
                    if (Reject(tick, item, actor, CheckMove(actor))) return null;
                    StartMoving(tick, item, actor, root);
                    return null;

                case CombatAction.Stop:
                    if (Reject(tick, item, actor, CheckMove(actor) ?? (actor.Body!.Moving ? null : "notMoving"))) return null;
                    StopMoving(tick, item, actor, root);
                    return null;

                // Sous-lot 11.4c : sélection de cible (oriente la garde). Un personnage vivant sélectionne un combattant vivant, ou rien.
                case CombatAction.Select:
                {
                    Fighter? selected = command.Target is null ? null : _byId[command.Target];
                    if (Reject(tick, item, actor, CheckAlive(actor) ?? (selected is { Out: true } ? OutReason(selected, "target") : null))) return null;
                    actor.Body!.Selected = selected;
                    Emit(tick, CombatPhase.Commands, "targetSelected", root, w => w.Field("actor", actor.Id).Field("command", item.Index).Field("target", selected?.Id));
                    return null;
                }

                // Sous-lot 11.4d : départ noté ; il prend effet en fin de tick, après les morts (RunDepartures).
                case CombatAction.Leave:
                    if (Reject(tick, item, actor, CheckLeave(actor))) return null;
                    actor.LeaveCommand = item.Index;
                    return null;

                // Esquive (décision de Damien du 14/11/2026) : contrôles sans rien modifier, puis endurance, recharge et invulnérabilité ; le
                // bond lui-même avance dans la phase « movement » de ce tick et des suivants.
                // Compagnons : ordre simple et attaque à deux, contrôlés sans rien modifier, puis appliqués.
                case CombatAction.Order:
                    if (Reject(tick, item, actor, CheckOrder(actor, command))) return null;
                    GiveOrder(tick, item, actor, root);
                    return null;
                case CombatAction.Duo:
                    if (Reject(tick, item, actor, CheckDuo(tick, actor, command))) return null;
                    StartDuo(tick, item, actor, root);
                    return null;

                case CombatAction.Dodge:
                {
                    if (Reject(tick, item, actor, CheckDodge(tick, actor, command.Direction, out long dodgeX, out long dodgeZ))) return null;
                    StartDodge(tick, item, actor, root, dodgeX, dodgeZ);
                    return null;
                }

                // Sous-lot V2.28d (2) : monter en selle (hors combat) ou descendre ; la vitesse change dès la phase « movement » de ce tick.
                case CombatAction.Mount:
                    if (Reject(tick, item, actor, CheckMount(tick, actor))) return null;
                    actor.Mounted = true;
                    actor.MountedTick = tick;
                    Emit(tick, CombatPhase.Commands, "mounted", root, w => w.Field("actor", actor.Id).Field("command", item.Index).Field("speed", actor.Character!.Mount!.Speed));
                    return null;

                case CombatAction.Dismount:
                    if (Reject(tick, item, actor, actor.Out ? OutReason(actor, "actor") : actor.Mounted ? null : "notMounted")) return null;
                    actor.Mounted = false;
                    actor.MountedTick = null;
                    Emit(tick, CombatPhase.Commands, "dismounted", root, w => w.Field("actor", actor.Id).Field("command", item.Index));
                    return null;

                // Sous-lot F7 : réconfort d'un plat de fête (le monde l'envoie hors combat) ; la marche change dès la phase « movement » de ce tick.
                case CombatAction.Comfort:
                    if (Reject(tick, item, actor, actor.Out ? OutReason(actor, "actor") : actor.Character is null || !_spatial ? "actorCannotComfort"
                        : actor.Comforted ? "alreadyComforted" : null)) return null;
                    actor.Comforted = true;
                    Emit(tick, CombatPhase.Commands, "comforted", root, w => w.Field("actor", actor.Id).Field("command", item.Index).Field("factor", _rules.ComfortSpeedFactor));
                    return null;

                case CombatAction.ComfortEnd:
                    if (Reject(tick, item, actor, actor.Comforted ? null : "notComforted")) return null;
                    actor.Comforted = false;
                    Emit(tick, CombatPhase.Commands, "comfortEnded", root, w => w.Field("actor", actor.Id).Field("command", item.Index));
                    return null;

                // Sous-lot V2.44.2 : marche dans la neige hors des chemins (le monde l'envoie hors combat) ; le pas change dès la phase « movement ».
                case CombatAction.Snow:
                    if (Reject(tick, item, actor, actor.Out ? OutReason(actor, "actor") : actor.Character is null || !_spatial ? "actorCannotSnow"
                        : actor.Snowbound ? "alreadySnowbound" : null)) return null;
                    actor.Snowbound = true;
                    Emit(tick, CombatPhase.Commands, "snowbound", root, w => w.Field("actor", actor.Id).Field("command", item.Index).Field("factor", _rules.SnowSpeedFactor));
                    return null;

                case CombatAction.SnowEnd:
                    if (Reject(tick, item, actor, actor.Snowbound ? null : "notSnowbound")) return null;
                    actor.Snowbound = false;
                    Emit(tick, CombatPhase.Commands, "snowEnded", root, w => w.Field("actor", actor.Id).Field("command", item.Index));
                    return null;

                // V3.16 : repos hors combat (le monde l'envoie après combat.rest.delayMs sans coup ni ennemi engagé) ; les PV remontent à chaque
                // seconde pleine depuis ce tick, en phase « regeneration ».
                case CombatAction.Rest:
                    if (Reject(tick, item, actor, actor.Out ? OutReason(actor, "actor") : actor.Character is null || !_spatial ? "actorCannotRest"
                        : actor.RestedTick != null ? "alreadyRested" : null)) return null;
                    actor.RestedTick = tick;
                    Emit(tick, CombatPhase.Commands, "rested", root, w => w.Field("actor", actor.Id).Field("command", item.Index).Field("perMille", _rules.RestHealthPerMille));
                    return null;

                case CombatAction.RestEnd:
                    if (Reject(tick, item, actor, actor.RestedTick != null ? null : "notRested")) return null;
                    actor.RestedTick = null;
                    Emit(tick, CombatPhase.Commands, "restEnded", root, w => w.Field("actor", actor.Id).Field("command", item.Index));
                    return null;

                // Sous-lot 12.6 : soin d'un objet emporté, immédiat ; la recharge partagée démarre.
                case CombatAction.Consume:
                {
                    ConsumableSetup? consumable = actor.Character?.Consumables.FirstOrDefault(c => c.Id == command.Item);
                    if (Reject(tick, item, actor, CheckConsume(tick, actor, consumable))) return null;
                    long healed = Math.Min(consumable!.Heal, checked(actor.MaxHealth!.Value - actor.Health!.Value));
                    actor.Health = checked(actor.Health.Value + healed);
                    actor.Result.Healed = checked(actor.Result.Healed + healed);
                    int left = actor.ConsumableCharges[consumable.Id] - 1;
                    actor.ConsumableCharges[consumable.Id] = left;
                    actor.ConsumableReadyTick = checked(tick + consumable.CooldownMs / _tickMs);
                    Emit(tick, CombatPhase.Commands, "consumed", root, w => w.Field("actor", actor.Id).Field("command", item.Index).Field("item", consumable.Id)
                        .Field("healed", healed).Field("health", actor.Health).Field("charges", left).Field("readyTick", actor.ConsumableReadyTick));
                    return null;
                }

                default:
                    return CastSkill(tick, item, actor, root);
            }
        }

        /// <summary>Sous-lot 11.4d : motif d'un combattant hors du combat, mort d'abord (<c>actorDead</c>), puis absent (<c>actorAbsent</c>).</summary>
        private static string OutReason(Fighter f, string role) => f.IsDead ? role + "Dead" : role + "Absent";

        /// <summary>Sous-lot 11.4d : un combattant présent et vivant peut partir, une fois par tick.</summary>
        private static string? CheckLeave(Fighter actor)
        {
            if (actor.Out) return OutReason(actor, "actor");
            if (actor.LeaveCommand != null) return "alreadyLeaving";
            return null;
        }

        private PendingAction? CastSkill(long tick, CommandItem item, Fighter actor, Provenance root)
        {
            CombatCommand command = item.Command;
            var (skill, target, resonanceCost) = CastContext(item, actor);

            if (Reject(tick, item, actor, CheckSkill(tick, actor, skill, target, resonanceCost))) return null;

            SkillCombatDefinition combat = skill!.Combat!;
            if (combat.EnduranceCost > 0) SpendEndurance(actor, combat.EnduranceCost, tick);
            actor.Resonance -= resonanceCost;
            // Sous-lot 8.4 (X8) : toutes les Charges détenues (au moins le coût, vérifié par CheckSkill) ou exactement le coût.
            int chargesSpent = combat.RampartChargesSpent(actor.RampartCharges);
            actor.RampartCharges -= chargesSpent;
            actor.GlobalCooldownReadyTick = checked(tick + _globalCooldownTicks);
            long cooldownTicks = actor.Rules.CooldownMs(skill, combat) / _tickMs;
            long readyTick = checked(tick + cooldownTicks);
            if (cooldownTicks > 0)
            {
                actor.CooldownReadyTick[skill.Id] = readyTick;
                Schedule(readyTick, CombatPhase.Expirations, new CooldownExpiry { Fighter = actor, Skill = skill.Id });
            }
            actor.Result.SkillsCast++;
            // Sous-lot 8.6 (X10) : la compétence de l'emplacement d'ultime, même à coût de Résonance nul (revue Codex de la PR #10).
            if (actor.Character?.Build.Ultimate == skill.Id) actor.Result.UltimatesCast++;
            long cast = Emit(tick, CombatPhase.Commands, "skillCast", root, new ObservedEvent { Kind = TriggerEvent.SkillCast, Source = actor.Id, Target = command.Target, Skill = skill.Id }, w => w
                .Field("actor", actor.Id).Field("skill", skill.Id).Field("target", command.Target).Field("command", item.Index)
                .Field("enduranceCost", combat.EnduranceCost).Field("endurance", actor.Endurance)
                .Field("resonanceCost", resonanceCost).Field("resonance", actor.Resonance)
                .Field("rampartChargeCost", chargesSpent).Field("rampartCharges", actor.RampartCharges)
                .Field("cooldownReadyTick", readyTick).Field("globalCooldownReadyTick", actor.GlobalCooldownReadyTick));
            Provenance consequences = root.CausedBy(cast);
            Gain(tick, CombatPhase.Commands, actor, RampartCharges, combat.RampartChargeGain, "skill", consequences);
            Gain(tick, CombatPhase.Commands, actor, Resonance, combat.ResonanceGain, "skill", consequences);   // sous-lot 8.4 (Provocation)
            return new PendingAction { Actor = actor, Skill = skill, Combat = combat, Target = target, GeneratesResonance = resonanceCost == 0, Origin = consequences,
                ChargesSpent = chargesSpent };
        }

        private bool Reject(long tick, CommandItem item, Fighter actor, string? reason) => Reject(tick, CombatPhase.Commands, item, actor, reason);

        /// <summary>Sous-lot V1.8d : refus d'une commande dans sa phase (<c>setup</c> pour un bonus modifié).</summary>
        private bool Reject(long tick, CombatPhase phase, CommandItem item, Fighter actor, string? reason)
        {
            if (reason is null) return false;
            CombatCommand command = item.Command;
            actor.Result.CommandsRejected++;
            EmitDiagnostic(tick, phase, "commandRejected", w => w
                .Field("actor", actor.Id).Field("action", CombatActionIds.Of(command.Action)).Field("skill", command.Skill)
                .Field("target", command.Target).Field("command", item.Index).Field("reason", reason));
            return true;
        }

        private static string? CheckAlive(Fighter actor)
        {
            if (actor.Out) return OutReason(actor, "actor");
            if (actor.Character is null) return "actorCannotAct";
            return null;
        }

        /// <summary>
        /// Sous-lot V1.3 : le combattant est-il étourdi, c'est-à-dire porte-t-il une altération active qui bloque ses compétences ou ses
        /// attaques d'assaillant (condition <c>targetStunned</c> des modificateurs) ? Lecture seule, sans ligne ni coût.
        /// </summary>
        private static bool Stunned(Fighter f)
        {
            foreach (StatusInstance status in f.Statuses.Values)
                if ((status.Definition.Blocks & (StatusBlocks.Skills | StatusBlocks.AssailantAttacks)) != 0) return true;
            return false;
        }

        /// <summary>
        /// Lot 7.2 (D11) : motif de refus d'une action bloquée par une altération active, juste après les motifs de mort ; si
        /// plusieurs altérations bloquent l'action, la première dans l'ordre du catalogue l'emporte (étourdissement avant rupture).
        /// </summary>
        private string? BlockReason(Fighter f, StatusBlocks action)
        {
            StatusDefinition? first = null;
            foreach (StatusInstance status in f.Statuses.Values)
                if ((status.Definition.Blocks & action) != 0 && (first is null || _statusOrder[status.State] < _statusOrder[first.Id]))
                    first = status.Definition;
            return first?.BlockReason;
        }

        /// <summary>
        /// Sous-lot 12.6 : motif de refus d'un soin, dans un ordre fixe : mort ou absent, pas un personnage, objet non emporté, bloqué comme
        /// une compétence (étourdissement), charges épuisées, recharge partagée, PV déjà pleins.
        /// </summary>
        private string? CheckConsume(long tick, Fighter actor, ConsumableSetup? consumable)
        {
            if (CheckAlive(actor) is { } reason) return reason;
            if (actor.Mounted) return "mounted";   // sous-lot V2.28d (2) : on descend pour combattre
            if (consumable is null) return "itemNotCarried";
            if (BlockReason(actor, StatusBlocks.Skills) is { } blocked) return blocked;
            if (actor.ConsumableCharges[consumable.Id] <= 0) return "noCharges";
            if (tick < actor.ConsumableReadyTick) return "consumableCooldown";
            if (actor.Health >= actor.MaxHealth) return "healthFull";
            return null;
        }

        private string? CheckGuardStart(long tick, Fighter actor)
        {
            if (CheckAlive(actor) is { } reason) return reason;
            if (actor.Mounted) return "mounted";   // sous-lot V2.28d (2)
            if (BlockReason(actor, StatusBlocks.Guard) is { } blocked) return blocked;
            if (actor.Guarding) return "guardAlreadyActive";
            return null;
        }

        private string? CheckParry(long tick, Fighter actor)
        {
            if (CheckAlive(actor) is { } reason) return reason;
            if (actor.Mounted) return "mounted";   // sous-lot V2.28d (2)
            if (BlockReason(actor, StatusBlocks.Parry) is { } blocked) return blocked;
            if (actor.ParryOpen) return "parryActive";
            if (tick < actor.ParryRecoveryUntilTick) return "parryRecovery";
            return null;
        }

        /// <summary>Motif de refus d'une compétence, dans un ordre fixe et documenté ; null si la commande est acceptée.</summary>
        private string? CheckSkill(long tick, Fighter actor, SkillDefinition? skill, Fighter? target, int resonanceCost)
        {
            if (CheckAlive(actor) is { } reason) return reason;
            if (actor.Mounted) return "mounted";   // sous-lot V2.28d (2)
            if (BlockReason(actor, StatusBlocks.Skills) is { } blocked) return blocked;
            if (skill is null || !actor.Castable.Contains(skill.Id)) return "skillNotEquipped";
            if (skill.Combat is not { } combat) return "skillNotImplemented";
            if (actor.Guarding) return "guardActive";
            if (tick < actor.GlobalCooldownReadyTick) return "globalCooldown";
            if (actor.CooldownReadyTick.TryGetValue(skill.Id, out long ready) && tick < ready) return "cooldown";
            switch (combat.Targeting)
            {
                case SkillTargeting.Enemy:
                    if (target is null) return "targetRequired";
                    if (target.Team == actor.Team) return "targetNotEnemy";
                    if (target.Out) return OutReason(target, "target");
                    if (CheckReach(actor, target, combat) is { } farEnemy) return farEnemy;   // sous-lot 11.4b
                    break;
                // Sous-lot 8.3 (X5) : un allié désigné, le lanceur compris ; un hostile ou un mort est refusé.
                case SkillTargeting.Ally:
                    if (target is null) return "targetRequired";
                    if (target.Team != actor.Team) return "targetNotAlly";
                    if (target.Out) return OutReason(target, "target");
                    if (CheckReach(actor, target, combat) is { } farAlly) return farAlly;   // sous-lot 11.4b
                    break;
                default:   // tous les ennemis, soi, tous les alliés : aucune cible désignée
                    if (target != null) return "targetNotAllowed";
                    break;
            }
            if (actor.Endurance < combat.EnduranceCost) return "insufficientEndurance";
            if (actor.Resonance < resonanceCost) return "insufficientResonance";
            if (actor.RampartCharges < combat.RampartChargeCost) return "insufficientRampartCharges";
            return null;
        }

        /// <summary>Tour d'un assaillant : attaque suivante de sa liste, puis tour suivant programmé.</summary>
        private PendingAction? AssailantAttacks(long tick, AssailantTurn turn)
        {
            Fighter assailant = turn.Fighter;
            // Sous-lot 11.1 : la mort arrête les tours. Le tour déjà programmé est périmé, comme une échéance d'état retiré : il n'agit
            // pas, n'écrit rien et ne programme pas de suivant.
            if (assailant.Out) return null;
            AssailantSetup setup = assailant.Assailant!;
            AssailantAttack attack = setup.Attacks[assailant.NextAttack];
            assailant.NextAttack = (assailant.NextAttack + 1) % setup.Attacks.Count;
            long next = checked(tick + setup.IntervalMs / _tickMs);
            assailant.NextAttackTick = next < _durationTicks ? next : (long?)null;
            if (next < _durationTicks) Schedule(next, CombatPhase.Commands, new AssailantTurn { Fighter = assailant, Turn = assailant.NextTurn++ });

            Fighter? target = attack.Targeting == SkillTargeting.Enemy ? SingleTarget(assailant) : null;
            // Lot 7.2 : un assaillant sous contrôle saute son attaque ; l'attaque suivante de sa liste et sa cadence ne changent pas.
            if (BlockReason(assailant, StatusBlocks.AssailantAttacks) is { } blocked)
            {
                EmitDiagnostic(tick, CombatPhase.Commands, "attackSkipped", w => w
                    .Field("actor", assailant.Id).Field("attack", attack.Id).Field("target", target?.Id).Field("reason", blocked));
                return null;
            }
            // Compagnons : en revenant, ou pendant une attaque à deux, il saute son attaque.
            if (CompanionIdle(tick, assailant) is { } waiting)
            {
                EmitDiagnostic(tick, CombatPhase.Commands, "attackSkipped", w => w
                    .Field("actor", assailant.Id).Field("attack", attack.Id).Field("target", target?.Id).Field("reason", waiting));
                return null;
            }
            // Sous-lot 11.5 : un ennemi qui a un comportement attend d'être engagé, et n'attaque pas sans cible.
            if (IdleReason(assailant, attack, target) is { } idle)
            {
                EmitDiagnostic(tick, CombatPhase.Commands, "attackSkipped", w => w
                    .Field("actor", assailant.Id).Field("attack", attack.Id).Field("target", target?.Id).Field("reason", idle));
                return null;
            }
            if (target is { Out: true })
            {
                // Revue Codex de la PR #31 : une zone centrée sur l'assaillant ne dépend pas de sa cible ; elle part sans elle.
                if (!UsesTarget(attack)) target = null;
                else
                {
                    string reason = OutReason(target, "target");   // sous-lot 11.4d : cible absente (pas encore arrivée, ou partie)
                    EmitDiagnostic(tick, CombatPhase.Commands, "attackSkipped", w => w
                        .Field("actor", assailant.Id).Field("attack", attack.Id).Field("target", target.Id).Field("reason", reason));
                    return null;
                }
            }
            // Sous-lot 11.4c : un coup dirigé exige sa cible à portée et en vue, au tour de l'assaillant.
            if (DirectedReach(assailant, attack, target) is { } unreachable)
            {
                EmitDiagnostic(tick, CombatPhase.Commands, "attackSkipped", w => w
                    .Field("actor", assailant.Id).Field("attack", attack.Id).Field("target", target!.Id).Field("reason", unreachable));
                return null;
            }
            bool deferred = Deferred(attack);
            long impactTick = ImpactTickOf(tick, attack);
            AttackZone? zone = attack.IsZone ? LockZone(assailant, attack, target) : null;
            var discs = attack.Discs.Count > 0 ? LockDiscs(assailant, attack, target) : null;   // V3.23 : cercle en disques
            Provenance root = Provenance.NewRoot($"assailantTurn:{assailant.Id}:{turn.Turn}", assailant.Id);
            long started = Emit(tick, CombatPhase.Commands, "attackStarted", root, new ObservedEvent { Kind = TriggerEvent.SkillCast, Source = assailant.Id, Target = target?.Id, Skill = attack.Id }, w =>
            {
                w.Field("actor", assailant.Id).Field("attack", attack.Id).Field("target", target?.Id)
                    .Field("rawDamage", attack.RawDamage).Field("unblockable", attack.Unblockable).Names("applies", attack.Applies.Select(a => a.Status));
                if (attack.Shape != null) WriteForm(w, attack, zone, impactTick, discs);
            });
            Provenance origin = root.CausedBy(started);
            if (!deferred) return new PendingAction { Actor = assailant, Attack = attack, Target = target, GeneratesResonance = false, Origin = origin };
            if (impactTick < _durationTicks && discs != null)
            {
                // V3.23 : un impact par disque, chacun à son tick (ceux qui tombent après la fin ne sont pas programmés).
                for (int k = 0; k < discs.Count; k++)
                {
                    long at = checked(impactTick + discs[k].DelayTicks);
                    if (at >= _durationTicks) continue;
                    var disc = new AttackImpact { Assailant = assailant, Attack = attack, Zone = discs[k].Zone, ImpactTick = at, Origin = origin, Disc = k };
                    Schedule(at, CombatPhase.Resolution, disc);
                    _announced.Add(disc);
                }
            }
            else if (impactTick < _durationTicks)
            {
                var impact = new AttackImpact { Assailant = assailant, Attack = attack, Target = zone is null ? target : null, Zone = zone, ImpactTick = impactTick, Origin = origin };
                Schedule(impactTick, CombatPhase.Resolution, impact);
                _announced.Add(impact);
            }
            // Revue Codex de la PR #33 (13e tour) : annonce jusqu'à la fin ; sous-lot 11.9 : seulement pour une attaque qui arrête l'ennemi.
            else if (attack.HoldPosition) assailant.AnnouncedToEnd = true;
            return null;
        }

        /// <summary>
        /// Sous-lot 8.3 (X7) : cible des attaques à cible unique d'un assaillant : la source de sa provocation la plus récente (dernière
        /// application ou renouvellement), sinon la cible du scénario. Une provocation est retirée à la mort de sa source : la source
        /// retenue est toujours vivante.
        /// </summary>
        /// <param name="engaging">Relecture de la PR #104 : cible au moment de son engagement (comme un engagé : un joueur au loin seulement
        /// s'il l'a remarqué).</param>
        private Fighter? SingleTarget(Fighter assailant, bool engaging = false, bool? noticed = null)
        {
            StatusInstance? taunt = null;
            foreach (StatusInstance status in assailant.Statuses.Values)
                if (status.Definition.IsTaunt && (taunt is null || status.AppliedSeq > taunt.AppliedSeq)) taunt = status;
            if (taunt != null) return _byId[taunt.Source!];
            if (assailant.Companion != null) return CompanionTarget(assailant);   // compagnons : selon l'ordre reçu
            AssailantSetup setup = assailant.Assailant!;
            Fighter? scripted = setup.Target is null ? null : _byId[setup.Target];
            if (scripted != null && Isolated(assailant, scripted)) scripted = null;   // V3.23.5 : défense en profondeur (la validation le refuse)
            // Sous-lot 11.5 : un ennemi qui a un comportement vise sa cible de scénario si elle est là et vivante, sinon l'ennemi le plus proche.
            if (setup.Behavior is null) return scripted;
            return scripted is { Out: false } ? scripted : Nearest(assailant, engaging, noticed);
        }

        /// <summary>
        /// Sous-lot V2.4 (bêtes qui se battent) : <paramref name="a"/> et <paramref name="b"/> sont ennemis : équipes différentes, pas en trêve
        /// (<see cref="CombatSetup.Truces"/>). Sans trêve, exactement « équipes différentes », comme avant.
        /// </summary>
        private bool Enemies(Fighter a, Fighter b)
        {
            // V3.23.5 (moteur 0.39.0) : un assaillant « à l'écart des bêtes » (forme d'un boss du monde) et une créature ne sont jamais ennemis.
            if (Aloof(a, b) || Aloof(b, a)) return false;
            // V2.97 (village à 15 images/s : la recherche de la cible de chaque bête demandait l'hostilité de chaque paire de combattants,
            // une recherche par nom d'équipe à chaque fois) : la réponse de la règle (CombatSetup.Hostile, fixe pour un combat) est gardée
            // par paire d'équipes numérotées.
            int n = _teamNames.Count;
            if (_hostility.Length != n * n) _hostility = new sbyte[checked(n * n)];
            int k = a.TeamIndex * n + b.TeamIndex;
            sbyte known = _hostility[k];
            if (known == 0)
            {
                known = _setup.Hostile(a.Team, b.Team) ? (sbyte)1 : (sbyte)2;
                _hostility[k] = known;
            }
            return known == 1;
        }

        /// <summary>V2.97 : numéro de l'équipe <paramref name="team"/> dans ce combat (dans l'ordre d'apparition).</summary>
        private int TeamIndexOf(string team)
        {
            if (!_teamIndex.TryGetValue(team, out int index))
            {
                index = _teamNames.Count;
                _teamIndex[team] = index;
                _teamNames.Add(team);
            }
            return index;
        }

        private readonly Dictionary<string, int> _teamIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<string> _teamNames = new List<string>();
        private sbyte[] _hostility = Array.Empty<sbyte>();   // V2.97 : 0 pas encore demandé, 1 ennemies, 2 non

        /// <summary>V3.23.5 : <paramref name="a"/> est à l'écart des bêtes et <paramref name="b"/> est une créature (assaillant sans compagnon).</summary>
        private static bool Aloof(Fighter a, Fighter b) => a.Assailant is { Aloof: true } && b.Assailant is { Companion: null };

        /// <summary>
        /// V3.23.5 (revue Codex de la PR #377) : deux combattants distincts tenus à l'écart l'un de l'autre (un assaillant à l'écart des bêtes et
        /// une créature) : jamais une cible l'un de l'autre, jamais un dégât (défense en profondeur, en plus de la validation des cibles).
        /// </summary>
        private static bool Isolated(Fighter a, Fighter b) => !ReferenceEquals(a, b) && (Aloof(a, b) || Aloof(b, a));

        /// <summary>
        /// V3.23.5 : alliés pour les effets de groupe (soutiens à tous les alliés, déclencheurs d'allié, encerclement) : même équipe, et jamais
        /// un assaillant à l'écart des bêtes avec une créature (il n'appelle ni n'aide la meute de son équipe).
        /// </summary>
        private static bool Allied(Fighter a, Fighter b) => ReferenceEquals(a, b) || (a.Team == b.Team && !Aloof(a, b) && !Aloof(b, a));

        /// <summary>
        /// V3.23.5 (moteur 0.39.0, décision de Damien du 14 décembre 2026) : dégâts d'un compagnon <paramref name="source"/> sur un assaillant
        /// qui n'en reçoit qu'une part (<see cref="AssailantSetup.CompanionDamagePercent"/>), arrondis par défaut ; sinon le montant tel quel.
        /// </summary>
        private static long CompanionShare(Fighter? source, Fighter target, long amount)
        {
            if (source?.Assailant?.Companion is null || !(target.Assailant is { } a) || a.CompanionDamagePercent >= AssailantSetup.FullCompanionDamage) return amount;
            return IntMath.MulDiv(amount, a.CompanionDamagePercent, AssailantSetup.FullCompanionDamage, RoundingMode.Floor);
        }

        /// <summary>
        /// Relecture de la PR #104 : dégâts d'un impact ou d'un tick de DOT de <paramref name="source"/> sur <paramref name="target"/>, ramenés
        /// pour qu'une créature n'en tue jamais une autre (créatures d'équipes ennemies) : la cible garde au moins 1 PV (0 dégât à 1 PV).
        /// V3.23.5 (revue Codex de la PR #377) : entre un assaillant à l'écart des bêtes et une créature, aucun dégât (aucun chemin n'y échappe,
        /// même une cible imposée). Sinon, le montant tel quel.
        /// </summary>
        private long InfightingCap(Fighter? source, Fighter target, long amount)
        {
            if (source != null && Isolated(source, target)) return 0;
            if (source?.Assailant is null || target.Assailant is null || !Enemies(source, target) || target.Health is not long health) return amount;
            if (source.Companion != null || target.Companion != null) return amount;   // compagnons : un compagnon n'est pas une bête entre bêtes
            return Math.Min(amount, Math.Max(0, health - 1));
        }

        /// <summary>
        /// Sous-lot 8.3 (X5) : cibles d'une action, dans l'ordre de leurs identifiants pour un ciblage de groupe : la cible désignée
        /// (ennemi ou allié), le lanceur lui-même, ou tous les ennemis ou tous les alliés vivants (le lanceur compris). Sous-lot 11.4b :
        /// dans un combat positionné, un ciblage de groupe ne garde que les combattants dans le rayon de la compétence au moment de
        /// l'impact (la cible désignée, elle, a été contrôlée au lancement).
        /// </summary>
        private IReadOnlyList<Fighter> ActionTargets(PendingAction action) => action.Targeting switch
        {
            // V3.23.5 (revue Codex de la PR #377) : jamais une cible tenue à l'écart de l'acteur (ni coup, ni altération).
            SkillTargeting.Enemy or SkillTargeting.Ally => Isolated(action.Actor, action.Target!) ? Array.Empty<Fighter>() : new[] { action.Target! },
            SkillTargeting.Self => new[] { action.Actor },
            SkillTargeting.AllAllies => WithinArea(action.Actor, _fightersById.Where(f => Allied(f, action.Actor) && !f.Out).ToArray(), action.Range),
            _ => WithinArea(action.Actor, _fightersById.Where(f => Enemies(f, action.Actor) && !f.Out).ToArray(), action.Range),
        };

        /// <summary>
        /// Sous-lot 8.3 (X5) : cibles d'une application à cible propre, relatives à l'acteur, dans l'ordre de leurs identifiants.
        /// Sous-lot 11.4b : une application de groupe à rayon ne garde que les combattants dans ce rayon autour de l'acteur.
        /// </summary>
        private IReadOnlyList<Fighter> OwnTargets(Fighter actor, StatusApplication application) => application.Target switch
        {
            ApplicationTarget.Self => new[] { actor },
            ApplicationTarget.AllAllies => WithinArea(actor, _fightersById.Where(f => Allied(f, actor) && !f.Out).ToArray(), application.Range),
            _ => WithinArea(actor, _fightersById.Where(f => Enemies(f, actor) && !f.Out).ToArray(), application.Range),
        };

        /// <summary>Postures (garde, parade) d'une cible laissées par les étapes déjà comptées d'une même action : coût exact des suivantes.</summary>
        private sealed class Postures : Dictionary<Fighter, (bool Guarding, bool ParryOpen)>
        {
            public (bool Guarding, bool ParryOpen) Of(Fighter f) => TryGetValue(f, out var p) ? p : (f.Guarding, f.ParryOpen);
        }

        private void RunResolution(long tick, List<PendingAction> actions)
        {
            foreach (PendingAction action in actions)
                ResolveAction(tick, action, ActionTargets(action), Cost.None, dequeue: false, null);
            ResolveDuos(tick);   // compagnons : impacts des attaques à deux de ce tick
            // Lot 7.3 : puis les notifications et réactions de la phase, dans l'ordre de la file (réactions reportées du tick
            // précédent d'abord, puis celles de ce tick). Sous-lot 11.4c : les impacts des attaques annoncées y sont, à leur rang.
            DrainTriggers(tick, CombatPhase.Resolution);
        }

        /// <summary>
        /// Résout une action sur ses cibles. A5 : une attaque directe réussie rapporte de la Résonance une seule fois, quel que soit le
        /// nombre de cibles ; sous-lot 8.3 : une compétence de soutien n'a pas d'impact direct, donc pas de Résonance. Lot 7.1 : l'action
        /// entière (toutes ses cibles, et sous-lot 8.3 ses applications à cible propre) est réservée avant le premier impact, avec
        /// <paramref name="prefix"/> (sous-lot 11.4c : retrait de l'impact de la file, ligne <c>attackLanded</c> et impulsion suivante,
        /// faits par <paramref name="afterReserve"/>). Les cibles d'impact étant distinctes, l'impact sur l'une ne change pas le coût prévu
        /// pour les suivantes ; les postures qu'une étape laisse à une cible sont reportées sur les étapes suivantes (Postures).
        /// </summary>
        private void ResolveAction(long tick, PendingAction action, IReadOnlyList<Fighter> targets, Cost prefix, bool dequeue, System.Action? afterReserve,
            System.Action? afterResolve = null)
        {
            bool damaging = action.Damaging;
            // Esquive (décision de Damien du 14 novembre 2026, vers 23 h 58) : un coup esquivé ne donne aucune Résonance ; il en faut au moins un
            // qui porte.
            bool resonance = damaging && targets.Any(t => !Evades(tick, action.Actor, t)) && action.Actor.Character != null && action.GeneratesResonance;
            var postures = new Postures();
            Cost cost = prefix + (resonance ? GainCost(action.Actor, action.Actor.Rules.ResonancePerDirectHit) : Cost.None);
            foreach (Fighter target in targets)
                cost += damaging ? HitCost(tick, action, target, postures) : SupportCost(tick, action, target, postures);
            // Esquive : une application de groupe hostile ne touche pas un ennemi invulnérable (sans ligne).
            var own = action.Applies.Where(a => a.Target != ApplicationTarget.Targets)
                .Select(a => (Application: a, Targets: (IReadOnlyList<Fighter>)OwnTargets(action.Actor, a).Where(t => !Evades(tick, action.Actor, t)).ToArray())).ToList();
            foreach (var (application, ownTargets) in own)
                foreach (Fighter target in ownTargets) cost += ApplicationCost(tick, action, application, target, postures);
            TraceReservation(dequeue ? "impact" : "action", tick, cost, removing: dequeue ? 1 : 0);
            if (dequeue) ReserveAndDequeue(cost);
            else Reserve(cost);
            afterReserve?.Invoke();
            foreach (Fighter target in targets)
            {
                if (damaging) Hit(tick, action, target);
                else Support(tick, action, target);
            }
            if (resonance) Gain(tick, CombatPhase.Resolution, action.Actor, Resonance, action.Actor.Rules.ResonancePerDirectHit, "directHit", action.Origin);
            foreach (var (application, ownTargets) in own)
                foreach (Fighter target in ownTargets) Apply(tick, CombatPhase.Resolution, action, application, target, action.Origin);
            afterResolve?.Invoke();   // sous-lot 11.5 : la charge, après ses coups, dans la même réservation
        }

        /// <summary>
        /// Coût exact d'un impact, déduit de l'état de la cible avant l'impact, avec les mêmes branches que <see cref="Hit"/> :
        /// défense, puis chaque altération portée dans l'ordre, avec l'état de garde et de parade laissé par les étapes précédentes
        /// (une rupture de garde ou un étourdissement change ce que les suivantes interrompent).
        /// </summary>
        private Cost HitCost(long tick, PendingAction action, Fighter target, Postures? postures = null)
        {
            // Esquive : un impact d'un ennemi pendant l'invulnérabilité de la cible n'écrit que « evaded » (et ne change aucune posture).
            if (Evades(tick, action.Actor, target)) return Cost.Op + Cost.Line;
            Cost cost = Cost.Op + Observable(TriggerEvent.HitDealt, TriggerEvent.HitTaken);   // impact, ligne « damage »
            // Sous-lot 8.3 (X6) : une protection active sur la cible transfère une part de l'impact : ligne « damageTransferred », non
            // notifiée, même si la part est nulle (le coût ne dépend jamais du montant des dégâts).
            cost += Cost.Line.If(TransferringProtection(tick, action.Actor, target) != null);   // esquive : pas vers un protecteur invulnérable
            bool guarding = target.Guarding, parryOpen = target.ParryOpen;
            Defense applicable = DefenseOf(action, target, target.ParryOpen, target.Guarding);
            bool parried = false;
            if (applicable == Defense.Parry)
            {
                parried = true;
                if (!target.ParrySucceeded)
                    cost += Observable(TriggerEvent.PerfectParry) + GainCost(target, _rules.RampartChargesPerParry) + GainCost(target, _rules.ResonancePerPerfectParry);
            }
            else if (applicable == Defense.Guard)
            {
                if (GuardBreaksOnBlock(target))
                {
                    cost += BreakGuardCost(tick, target, action.Actor.Id, impact: true);
                    guarding = parryOpen = false;
                }
                else cost += Observable(TriggerEvent.Block) + GainCost(target, _rules.ResonancePerBlock);
            }
            foreach (StatusApplication application in action.TargetApplies)
            {
                StatusDefinition definition = _statuses[application.Status];
                if (parried)
                {
                    cost += Cost.Line;   // stateBlocked « parried »
                    continue;
                }
                StatusPlan plan = Plan(tick, target, definition, action.Actor.Id, null, action.Actor, shieldAmount: ShieldAmount(action.Actor, definition, application.Coefficient));
                cost += ApplyCost(plan, definition, guarding, parryOpen);
                if (plan.Applies)
                {
                    if ((definition.Interrupts & StatusInterrupts.Guard) != 0) guarding = false;
                    if ((definition.Interrupts & StatusInterrupts.Parry) != 0) parryOpen = false;
                }
            }
            if (postures != null) postures[target] = (guarding, parryOpen);
            return cost;
        }

        /// <summary>
        /// Sous-lot 8.3 (X5) : coût exact d'une compétence de soutien sur une cible : ni impact ni défense, chaque application portée
        /// dans l'ordre, avec les postures laissées par les précédentes.
        /// </summary>
        private Cost SupportCost(long tick, PendingAction action, Fighter target, Postures postures)
        {
            if (Evades(tick, action.Actor, target)) return Cost.Line;   // esquive : une application hostile ciblée est esquivée
            Cost cost = Cost.None;
            foreach (StatusApplication application in action.TargetApplies) cost += ApplicationCost(tick, action, application, target, postures);
            return cost;
        }

        /// <summary>Coût exact d'une application de l'action sur une cible (refus ou application et interruptions), postures reportées.</summary>
        private Cost ApplicationCost(long tick, PendingAction action, StatusApplication application, Fighter target, Postures postures)
        {
            StatusDefinition definition = _statuses[application.Status];
            var (guarding, parryOpen) = postures.Of(target);
            StatusPlan plan = Plan(tick, target, definition, action.Actor.Id, null, action.Actor, shieldAmount: ShieldAmount(action.Actor, definition, application.Coefficient));
            Cost cost = ApplyCost(plan, definition, guarding, parryOpen);
            if (plan.Applies)
            {
                if ((definition.Interrupts & StatusInterrupts.Guard) != 0) guarding = false;
                if ((definition.Interrupts & StatusInterrupts.Parry) != 0) parryOpen = false;
            }
            postures[target] = (guarding, parryOpen);
            return cost;
        }

        /// <summary>Sous-lot 8.3 (X5) : compétence de soutien sur une cible : ses applications, dans l'ordre, causées par le lancer.</summary>
        private void Support(long tick, PendingAction action, Fighter target)
        {
            if (Evades(tick, action.Actor, target))
            {
                Evaded(tick, CombatPhase.Resolution, action, target);
                return;
            }
            foreach (StatusApplication application in action.TargetApplies) Apply(tick, CombatPhase.Resolution, action, application, target, action.Origin);
        }

        /// <summary>Application d'une altération portée par une action : source et auteur = l'acteur ; DOT à sa puissance, bouclier à ses PV max.</summary>
        private void Apply(long tick, CombatPhase phase, PendingAction action, StatusApplication application, Fighter target, Provenance origin)
        {
            StatusDefinition definition = _statuses[application.Status];
            Fixed power = definition.IsDot ? DotPower(AttackerStats(action), definition, application) : Fixed.Zero;
            ApplyStatus(tick, phase, target, definition, action.Actor.Id, power, origin, dealer: action.Actor,
                shieldAmount: ShieldAmount(action.Actor, definition, application.Coefficient));
        }

        /// <summary>
        /// Somme des bonus de dégâts directs reçus des altérations actives (catégorie « altération », A19) : chaque définition compte
        /// une fois, même portée par plusieurs sources, ce qui garde le majorant du précontrôle (somme du catalogue).
        /// </summary>
        private Fixed DamageTakenIncrease(Fighter target)
        {
            Fixed total = Fixed.Zero;
            HashSet<string>? seen = null;
            foreach (StatusInstance status in target.Statuses.Values)
                if (status.Definition.DamageTakenIncrease != Fixed.Zero && (seen ??= new HashSet<string>(StringComparer.Ordinal)).Add(status.State))
                    total += status.Definition.DamageTakenIncrease;
            return total;
        }

        private void Hit(long tick, PendingAction action, Fighter target) => Hit(tick, CombatPhase.Resolution, action, target);

        private void Hit(long tick, CombatPhase phase, PendingAction action, Fighter target)
        {
            Charge(1);
            if (Evades(tick, action.Actor, target))
            {
                Evaded(tick, phase, action, target);
                return;
            }
            target.Struck = true;
            Fighter actor = action.Actor;
            Provenance origin = action.Origin;
            long? parryEid = null, blockEid = null;
            bool critical = action.Combat != null && CriticalRoll.Roll(actor.Random, actor.Stats);   // l'assaillant ne critique jamais (aucun tirage)
            Fixed increase = DamageTakenIncrease(target);
            bool fragile = increase != Fixed.Zero;
            DamageBonuses bonuses = fragile ? DamageBonuses.None.Add(BonusCategory.Alteration, increase) : DamageBonuses.None;
            // Sous-lot 8.2 (X3) : dégâts infligés des renforcements actifs de l'attaquant, même catégorie « altération ».
            Fixed buffDealt = BuffSum(actor, ModifierField.DamageDealt);
            if (buffDealt != Fixed.Zero) bonuses = bonuses.Add(BonusCategory.Alteration, buffDealt);

            // Défense de la cible : parade (prioritaire) ou garde ; jamais les deux. Un impact imparable ignore l'une et l'autre. Sous-lot
            // 11.4c : seulement contre un coup venu de l'arc frontal, et seulement les défenses que l'attaque admet.
            string defense = "none";
            Fixed mitigation = Fixed.Zero;
            bool parryReward = false, blockReward = false;
            Defense applicable = DefenseOf(action, target, target.ParryOpen, target.Guarding);
            if (applicable == Defense.Ignored)
            {
                defense = "unblockable";
            }
            else if (applicable == Defense.Behind)
            {
                defense = "behind";
            }
            else if (applicable == Defense.Parry)
            {
                defense = "parry";
                mitigation = _rules.ParryDamageReduction;
                if (!target.ParrySucceeded)
                {
                    target.ParrySucceeded = true;   // récompense une seule fois par tentative
                    target.Result.PerfectParries++;
                    parryReward = true;
                    parryEid = Emit(tick, phase, "parrySucceeded", origin, HitObserved(TriggerEvent.PerfectParry, action, target, HitDefense.Parry), w => w.Field("actor", target.Id).Field("source", actor.Id));
                }
            }
            else if (applicable == Defense.Guard)
            {
                if (GuardBreaksOnBlock(target))
                {
                    BreakGuard(tick, phase, target, "insufficientEndurance", actor.Id, origin, impact: true);
                    defense = "guardBroken";
                }
                else
                {
                    // Sous-lot 8.1 (guard.noUpkeepBreak) : sans endurance suffisante, la garde tient ; le combattant paie ce qui lui
                    // reste et la réduction est ramenée à guard.reductionAtZeroEndurance. Ligne « blocked » normale, coût réellement payé.
                    bool weakened = target.Endurance < target.Rules.GuardCostPerBlock;
                    long blockCost = weakened ? target.Endurance : target.Rules.GuardCostPerBlock;
                    if (!weakened || blockCost > 0) SpendEndurance(target, blockCost, tick);   // garde affaiblie sans endurance : pas une dépense
                    target.Result.Blocks++;
                    defense = "guard";
                    mitigation = weakened ? target.Rules.GuardReductionAtZeroEndurance : target.Rules.GuardDamageReduction;
                    blockReward = true;
                    blockEid = Emit(tick, phase, "blocked", origin, HitObserved(TriggerEvent.Block, action, target, HitDefense.Guard), w => w
                        .Field("actor", target.Id).Field("source", actor.Id).Field("enduranceCost", blockCost).Field("endurance", target.Endurance));
                }
            }

            // Sous-lot 8.1 (X1, X2, B2) : modificateurs de dégâts lus au calcul des dégâts, sur l'état courant (après la défense de cet
            // impact, avant ses gains), sans ligne ni notification. Dégâts subis du défenseur : réduction totale multiplicative
            // plafonnée à 85 %, hors parade ; dégâts infligés de l'attaquant : catégorie talent. Sans modificateur, rien ne change.
            // Sous-lot 8.2 (X3) : réduction temporaire des renforcements actifs du défenseur, sous le même plafond total.
            if (defense != "parry")
                mitigation = target.Rules.TotalReduction(mitigation,
                    target.Rules.DamageTakenAt(target.Guarding, target.RampartCharges, target.Resonance, BuffSum(target, ModifierField.DamageTaken)));
            // Sous-lot V2.4 (bêtes qui se battent, règles en schéma 15) : une créature qui frappe une créature d'une autre équipe frappe moins
            // fort (combat.infighting.damageReduction), réduction combinée aux autres comme un modificateur de dégâts subis (B2, même plafond).
            // Jamais sur un impact paré (une créature ne pare pas) ; sans créature des deux côtés, rien ne change.
            if (defense != "parry" && actor.Assailant != null && target.Assailant != null && actor.Companion is null && target.Companion is null
                && _rules.InfightingDamageReduction != Fixed.Zero)
                mitigation = target.Rules.TotalReduction(mitigation, Fixed.Zero - _rules.InfightingDamageReduction);
            // Sous-lot V1.3 : condition targetStunned, lue sur l'état de la cible de cet impact (sans ligne, sans coût).
            Fixed dealt = actor.Rules.DamageDealtAt(actor.Guarding, actor.RampartCharges, actor.Resonance, Stunned(target));
            if (dealt != Fixed.Zero) bonuses = bonuses.Add(BonusCategory.Talent, dealt);

            DerivedStats attacker = AttackerStats(action);
            DamageInput input = action.Combat is { } combat
                ? new DamageInput(attacker, target.Stats, combat.PowerType, combat.DamageType, actor.Rules.Coefficient(action.Skill!, combat, action.ChargesSpent), bonuses, critical, mitigation)
                : action.Attack is { } attack
                    ? new DamageInput(attacker, target.Stats, CombatantStats.PowerOf(attack.DamageType), attack.DamageType, Fixed.One, bonuses, false, mitigation)
                    // Lot 7.3 : frappe de réaction, sans critique ni tirage (Q6, Q7), puissance du porteur.
                    : new DamageInput(attacker, target.Stats, action.Strike!.PowerType!.Value, action.Strike.DamageType!.Value,
                        action.Strike.Coefficient!.Value.At(action.StrikeRank), bonuses, false, mitigation);
            long amount = DamageCalculator.Compute(input, _setup.Damage).FinalDamage;
            // Sous-lot 8.6 (X10) : dégâts atténués par la défense de cet impact (garde, parade, réductions de dégâts subis) = montant sans
            // réduction − montant ; même tirage critique, mêmes bonus. Hors journal ; préparé avant toute affectation.
            long mitigated = checked(target.Result.DamageMitigated + Unmitigated(input, mitigation, amount));
            // Relecture de la PR #104 : une bête ne tue jamais une autre bête (combat entre créatures de deux équipes) : le coup s'arrête à 1 PV
            // (après le calcul des dégâts atténués : ce n'est pas une réduction). Les bêtes se blessent ; c'est au joueur d'achever. Aucune mort
            // sans le joueur, donc aucune vie de la session usée par la prédation.
            amount = CompanionShare(actor, target, amount);   // V3.23.5 : un boss du monde ne reçoit que la moitié des coups des compagnons
            amount = InfightingCap(actor, target, amount);

            // Correctif 7.3.1 (A73-M01) : nouvelles valeurs préparées et vérifiées avant toute affectation ; un débordement arrête
            // le combat sans impact à moitié appliqué. Sous-lot 8.2 (X4) : les boucliers absorbent après la défense, avant les PV.
            // Sous-lot 8.3 (X6) : une protection active transfère d'abord sa part au protecteur ; les boucliers de la cible absorbent le reste.
            Transfer transfer = PlanTransfer(tick, actor, target, amount);
            Absorption absorption = PlanAbsorption(target, amount - transfer.Amount);
            DamageUpdate update = PrepareDamage(target, actor, amount, absorption.Total, transfer.Amount);
            TransferUpdate received = PrepareTransfer(transfer);
            long overkill = update.Overkill;
            // Sous-lot V2.4 (revue Codex de la PR #104, tour 2) : avec les autres affectations de l'impact, après les calculs vérifiés.
            // Compagnons : le coup d'un compagnon compte comme celui d'un personnage (butin, expérience, objectifs).
            if (actor.Character != null || actor.Companion != null) target.HurtByCharacter = target.CharacterHitSinceCalm = true;   // V2.4.1 : depuis son dernier calme
            if (!action.Duo) NoteCompanionHit(tick, actor, target);   // compagnons : coordination et protection (pas l'attaque à deux), versées en fin de tick
            target.Health = update.Health;
            target.Result.DamageTaken = update.Taken;
            target.Result.DamageAbsorbed = update.Absorbed;
            target.Result.DamageTransferred = update.Transferred;
            target.Result.DamageMitigated = mitigated;
            long counted = checked(update.Dealt!.Value - actor.Result.DamageDealt);
            NoteDealt(actor, target, counted);
            _impactsThisTick.Add(new ImpactNote(actor.Id, target.Id, counted, defense == "parry" ? ImpactDefense.Parry
                : defense == "guard" ? ImpactDefense.Guard : defense == "guardBroken" ? ImpactDefense.GuardBroken : defense == "behind" ? ImpactDefense.Behind : ImpactDefense.None,
                critical, Falls(target), _spatial ? action.FromX ?? actor.Body!.X : (long?)null, _spatial ? action.FromZ ?? actor.Body!.Z : (long?)null));
            actor.Result.DamageDealt = update.Dealt!.Value;
            actor.Result.Hits = update.Hits;
            if (critical) actor.Result.CriticalHits++;
            ApplyAbsorption(absorption);
            ApplyTransfer(transfer, received);
            // Sous-lot 11.4c : un coup de dos est observé comme un coup sans défense (le vocabulaire des filtres ne change pas).
            ObservedEvent hit = HitObserved(TriggerEvent.HitDealt, action, target, TriggerIds.Defenses[defense == "behind" ? "none" : defense]);
            hit.Also = TriggerEvent.HitTaken;
            long damage = Emit(tick, phase, "damage", origin, hit, w =>
            {
                w.Field("source", actor.Id).Field("target", target.Id).Field("skill", action.Skill?.Id).Field("attack", action.Attack?.Id)
                    .Field("critical", critical).Field("fragile", fragile).Field("defense", defense).Field("amount", amount);
                WriteAbsorption(w, absorption);
                w.Field("transferred", transfer.Amount);
                w.Field("overkill", overkill).Field("health", target.Health).Field("damageTaken", target.Result.DamageTaken);
            });
            Provenance impact = origin.CausedBy(damage);
            NoteDepleted(absorption, impact);
            NoteLethal(target, impact);
            EmitTransfer(tick, phase, actor.Id, target, transfer, received, impact);

            if (parryReward)
            {
                Provenance parried = origin.CausedBy(parryEid!.Value).WithSource(target.Id);
                Gain(tick, phase, target, RampartCharges, _rules.RampartChargesPerParry, "perfectParry", parried);
                Gain(tick, phase, target, Resonance, _rules.ResonancePerPerfectParry, "perfectParry", parried);
            }
            if (blockReward) Gain(tick, phase, target, Resonance, _rules.ResonancePerBlock, "block", origin.CausedBy(blockEid!.Value).WithSource(target.Id));

            // Lot 7.2 : altérations portées, après les dégâts, dans l'ordre de la liste. Un DOT fige sa puissance maintenant.
            // Correctif 7.2 : un impact paré (parade parfaite, réussie à cet impact ou plus tôt dans la même fenêtre) n'applique
            // aucune altération (stateBlocked « parried ») ; un impact bloqué par la garde ou imparable les applique.
            foreach (StatusApplication application in action.TargetApplies)
            {
                StatusDefinition definition = _statuses[application.Status];
                if (defense == "parry")
                {
                    EmitDiagnostic(tick, phase, "stateBlocked", w => w
                        .Field("combatant", target.Id).Field("state", definition.Id).Field("category", StatusIds.Of(definition.Category))
                        .Field("source", actor.Id).Field("reason", "parried"));
                    continue;
                }
                Fixed power = definition.IsDot ? DotPower(attacker, definition, application) : Fixed.Zero;
                ApplyStatus(tick, phase, target, definition, actor.Id, power, impact, dealer: actor,
                    shieldAmount: ShieldAmount(actor, definition, application.Coefficient));
            }
        }

        /// <summary>Esquive : ligne <c>evaded</c> d'un impact ou d'une application esquivé (ni dégâts, ni altération, ni gain).</summary>
        private void Evaded(long tick, CombatPhase phase, PendingAction action, Fighter target) =>
            Emit(tick, phase, "evaded", action.Origin, w => w.Field("source", action.Actor.Id).Field("target", target.Id)
                .Field("skill", action.Skill?.Id).Field("attack", action.Attack?.Id));

        /// <summary>Sous-lot 8.6 (X10) : part d'un impact retirée par sa réduction (garde, parade, dégâts subis) ; 0 sans réduction.</summary>
        private long Unmitigated(DamageInput input, Fixed mitigation, long amount)
        {
            if (mitigation == Fixed.Zero) return 0;
            var raw = new DamageInput(input.Attacker, input.Defender, input.PowerType, input.DamageType, input.SkillCoefficient, input.Bonuses, input.IsCritical);
            return Math.Max(0, checked(DamageCalculator.Compute(raw, _setup.Damage).FinalDamage - amount));
        }

        /// <summary>Instantané d'un impact (§1.4) : auteur, cible, compétence ou attaque, type de dégâts, défense.</summary>
        private static ObservedEvent HitObserved(TriggerEvent kind, PendingAction action, Fighter target, HitDefense defense) => new ObservedEvent
        {
            Kind = kind,
            Source = action.Actor.Id,
            Target = target.Id,
            Skill = action.Skill?.Id ?? action.Attack?.Id,
            DamageType = action.DamageType,
            Defense = defense,
        };

        /// <summary>Statistiques offensives d'une action : celles du personnage, ou celles de l'attaque d'assaillant (dégâts bruts).</summary>
        private static DerivedStats AttackerStats(PendingAction action) =>
            action.Attack != null ? action.Actor.AttackStats[action.Attack.Id] : action.Actor.Stats;

        /// <summary>
        /// Puissance figée d'un DOT (A12) : puissance du type de l'altération (physique pour un saignement, magique pour une brûlure ;
        /// dégâts bruts pour un assaillant) × coefficient de l'application, arrondie à 4 décimales. Sans critique ni bonus (décision 4).
        /// </summary>
        private static Fixed DotPower(DerivedStats attacker, StatusDefinition definition, StatusApplication application) =>
            attacker.GetPower(CombatantStats.PowerOf(definition.DamageType!.Value)) * application.Coefficient!.Value;

        // --- Altérations (lot 7.2) ----------------------------------------------------------------

        /// <summary>Issue d'une application, calculée sans rien modifier ; sert au coût réservé et à l'exécution.</summary>
        private enum StatusOutcome { New, Renew, Immune, Resisted, Active, NotLonger, Empty, NotApplicable }

        private readonly struct StatusPlan
        {
            public readonly StatusOutcome Outcome;
            public readonly StatusKey Key;
            public readonly StatusInstance? Existing;
            public readonly long DurationTicks;

            public StatusPlan(StatusOutcome outcome, StatusKey key, StatusInstance? existing, long durationTicks)
            {
                Outcome = outcome;
                Key = key;
                Existing = existing;
                DurationTicks = durationTicks;
            }

            public bool Applies => Outcome == StatusOutcome.New || Outcome == StatusOutcome.Renew;

            public string Reason => Outcome switch
            {
                StatusOutcome.Immune => "immune",
                StatusOutcome.Resisted => "resisted",
                StatusOutcome.Active => "active",
                StatusOutcome.Empty => "empty",
                StatusOutcome.NotApplicable => "notApplicable",
                _ => "notLonger",
            };
        }

        /// <summary>
        /// Décide d'une application (cycle de vie, lot 7.2), dans cet ordre : immunité active (<c>immune</c>) ; durée réduite à
        /// 0 tick par la résistance (<c>resisted</c>, D7) ; nouvelle instance si la clé est libre ; sinon le mode de cumul :
        /// <c>refresh</c> et <c>perSourceKeepStronger</c> renouvellent, <c>keepLonger</c> renouvelle seulement si la nouvelle fin est
        /// plus tardive (<c>notLonger</c> sinon), <c>ignore</c> refuse (<c>active</c>). <paramref name="excluding"/> est une instance
        /// en cours de retrait, ignorée (expiration qui accorde un état). Sous-lot 8.2 : un bouclier de valeur nulle
        /// (<paramref name="shieldAmount"/>, source sans PV max ou coefficient nul) est refusé (<c>empty</c>), juste après l'immunité.
        /// </summary>
        private StatusPlan Plan(long tick, Fighter target, StatusDefinition definition, string? source, StatusInstance? excluding,
            Fighter? dealer, long shortenMs = 0, long shieldAmount = 0)
        {
            var key = new StatusKey(definition.Id, definition.Stacking == StatusStacking.PerSourceKeepStronger ? source : null);
            target.Statuses.TryGetValue(key, out StatusInstance? existing);
            if (existing == excluding) existing = null;
            // Sous-lot 8.3 (X6, X7) : une provocation ne vise qu'un assaillant, posée par un de ses ennemis vivants ; une protection, un
            // allié personnage autre que sa source vivante. Sinon : refus « notApplicable », avant tout autre motif.
            if (definition.IsSourceBound && !SourceFits(target, definition, source)) return new StatusPlan(StatusOutcome.NotApplicable, key, existing, 0);
            foreach (StatusInstance status in target.Statuses.Values)
                if (status != excluding && status.Definition.ImmuneTo.Contains(definition.Id))
                    return new StatusPlan(StatusOutcome.Immune, key, existing, 0);
            if (definition.IsShield && shieldAmount <= 0) return new StatusPlan(StatusOutcome.Empty, key, existing, 0);
            long ticks = DurationTicks(definition, target, dealer, shortenMs);
            if (ticks == 0) return new StatusPlan(StatusOutcome.Resisted, key, existing, 0);
            if (existing is null) return new StatusPlan(StatusOutcome.New, key, null, ticks);
            return definition.Stacking switch
            {
                StatusStacking.Ignore => new StatusPlan(StatusOutcome.Active, key, existing, ticks),
                StatusStacking.KeepLonger when checked(tick + ticks) <= existing.UntilTick => new StatusPlan(StatusOutcome.NotLonger, key, existing, ticks),
                _ => new StatusPlan(StatusOutcome.Renew, key, existing, ticks),
            };
        }

        /// <summary>Sous-lot 8.3 : la source d'une provocation ou d'une protection convient-elle à sa cible ?</summary>
        private bool SourceFits(Fighter target, StatusDefinition definition, string? source)
        {
            if (source is null || !_byId.TryGetValue(source, out Fighter? from) || from.Out) return false;
            return definition.IsTaunt
                ? target.Assailant != null && from.Team != target.Team
                : target.Character != null && from != target && from.Team == target.Team;
        }

        /// <summary>
        /// Durée en ticks d'une application (A14, A23) : durée de base, réduite pour un contrôle à résistance <c>duration</c> par le
        /// facteur r = K / (K + résistance aux altérations effective), calculé en <c>Fixed</c> arrondi vers le bas, puis
        /// ⌊ ticks × r ⌋. Ticks de base ≤ 86 400 000 et r brut ≤ 10⁴ : produit &lt; 10¹², sans débordement.
        /// <para>Sous-lot 8.1 : la durée de base reçoit d'abord, en ms, <c>status.&lt;id&gt;.durationDealt</c> de l'auteur d'une
        /// application directe (<paramref name="dealer"/>, null pour une rupture de garde ou un état accordé), <c>durationTaken</c> de la
        /// cible et le raccourci de rupture (<c>guard.breakShortenPerCharge</c>) ; le total est écrêté dans [1 tick, 24 h] (une période au
        /// moins pour un DOT), ce qui garde la borne ci-dessus. Les ajouts sont des multiples du tick (et de la période d'un DOT, par
        /// validation) et 24 h est un multiple du tick ; un DOT écrêté à 24 h peut ne plus être un multiple de sa période, et sa fin est
        /// alors ramenée au dernier tick périodique couvert (<see cref="DotEffectiveEnd"/>). Seule la résistance peut donner 0 tick
        /// (<c>resisted</c>).</para>
        /// </summary>
        private long DurationTicks(StatusDefinition definition, Fighter target, Fighter? dealer, long shortenMs)
        {
            long durationMs = definition.DurationMs;
            long adjust = checked(target.Rules.DurationTakenMs(definition.Id) + (dealer?.Rules.DurationDealtMs(definition.Id) ?? 0) - shortenMs);
            // Sous-lot 8.1 : durée modifiée écrêtée dans [1 tick (une période pour un DOT), 24 h] : un modificateur raccourcit, il
            // n'annule jamais (seule la résistance peut ramener une application à 0 tick, « resisted »).
            if (adjust != 0)
                durationMs = Math.Max(definition.IsDot ? definition.PeriodMs : _tickMs, Math.Min(CombatRules.AbsoluteMaxDurationMs, checked(durationMs + adjust)));
            long baseTicks = durationMs / _tickMs;
            if (definition.Resistance != StatusResistanceMode.Duration) return baseTicks;
            long constantRaw = checked(_setup.Stats.StatusResistanceConstant * Fixed.Scale);
            long factorRaw = IntMath.MulDiv(Fixed.Scale, constantRaw, checked(constantRaw + target.Stats.StatusResistance.Raw), RoundingMode.Floor);
            return IntMath.MulDiv(baseTicks, factorRaw, Fixed.Scale, RoundingMode.Floor);
        }

        /// <summary>
        /// Coût exact d'une application planifiée : refusée, une ligne <c>stateBlocked</c> ; sinon l'application (1), l'échéance ou le
        /// premier tick mis en file (sauf renouvellement d'un DOT, dont l'élément de file existe déjà), la ligne <c>stateApplied</c>,
        /// et une ligne par posture interrompue encore active.
        /// </summary>
        private Cost ApplyCost(StatusPlan plan, StatusDefinition definition, bool guarding, bool parryOpen)
        {
            if (!plan.Applies) return Cost.Line;
            bool requeue = !(definition.IsDot && plan.Outcome == StatusOutcome.Renew);
            return Cost.Op + Cost.Enqueue.If(requeue) + Observable(TriggerEvent.StateApplied)
                + Cost.Line.If(guarding && (definition.Interrupts & StatusInterrupts.Guard) != 0)
                + Cost.Line.If(parryOpen && (definition.Interrupts & StatusInterrupts.Parry) != 0);
        }

        /// <summary>
        /// Applique une altération (lot 7.2) selon <see cref="Plan"/>. Une instance nouvelle reçoit un identifiant jamais réutilisé ;
        /// un renouvellement garde l'instance et passe à la génération suivante, ce qui périme l'échéance précédente (M02). Un DOT
        /// renouvelé garde sa cadence et la plus forte puissance de sa source ; sa fin est repoussée (D4, décision 11). Les postures
        /// interrompues (garde, parade) le sont après la ligne <c>stateApplied</c>.
        /// </summary>
        private void ApplyStatus(long tick, CombatPhase phase, Fighter target, StatusDefinition definition, string? source, Fixed power,
            Provenance origin, StatusInstance? excluding = null, Fighter? dealer = null, long shortenMs = 0, long shieldAmount = 0)
        {
            StatusPlan plan = Plan(tick, target, definition, source, excluding, dealer, shortenMs, shieldAmount);
            if (!plan.Applies)
            {
                EmitDiagnostic(tick, phase, "stateBlocked", w => w
                    .Field("combatant", target.Id).Field("state", definition.Id).Field("category", StatusIds.Of(definition.Category))
                    .Field("source", source).Field("reason", plan.Reason));
                return;
            }
            Charge(1);
            if (definition.IsTaunt && target.Assailant != null) target.Taunted = true;   // revue Codex de la PR #33 (17e tour) : mémoire d'un assaillant seulement
            bool renewed = plan.Outcome == StatusOutcome.Renew;
            StatusInstance status = plan.Existing ?? new StatusInstance { Id = checked(++_lastStatusInstance), Definition = definition, Key = plan.Key, Owner = target };
            if (!renewed)
            {
                target.Statuses[plan.Key] = status;
                status.Slots = StatusSlots(target, status);
            }
            status.Generation = checked(status.Generation + 1);
            status.Source = source;
            status.AppliedSeq = checked(++_lastApplication);   // sous-lot 8.3 : la provocation ou la protection la plus récente l'emporte
            if (definition.IsDot)
            {
                status.Power = renewed ? Fixed.Max(status.Power, power) : power;
                if (!renewed)
                {
                    status.NextTick = checked(tick + definition.PeriodMs / _tickMs);
                    Schedule(status.NextTick, CombatPhase.Periodic, new DotTick { Fighter = target, Key = plan.Key, Instance = status.Id });
                }
                status.UntilTick = DotEffectiveEnd(status.NextTick, checked(tick + plan.DurationTicks), definition);
            }
            else
            {
                status.UntilTick = checked(tick + plan.DurationTicks);
                Schedule(status.UntilTick, CombatPhase.Expirations,
                    new StateExpiry { Fighter = target, Key = plan.Key, Instance = status.Id, Generation = status.Generation });
                // Sous-lot 8.2 (X4, A7) : un bouclier par source ; un renouvellement garde la plus forte des valeurs (restante ou nouvelle)
                // et repart de maintenant + durée. Un bouclier épuisé non encore retiré repart ainsi de la nouvelle valeur.
                if (definition.IsShield)
                {
                    status.Absorb = renewed ? Math.Max(status.Absorb, shieldAmount) : shieldAmount;
                    status.DepletedBy = null;
                }
            }
            Provenance applying = origin.WithSource(source);
            long applied = Emit(tick, phase, "stateApplied", applying, StateObserved(TriggerEvent.StateApplied, target, status, renewed), w =>
            {
                StateFields(w, target, status).Field("untilTick", status.UntilTick).Field("renewed", renewed);
                if (definition.IsDot) w.Field("power", status.Power).Field("nextTick", status.NextTick);
                if (definition.IsShield) w.Field("absorb", status.Absorb);
                if (definition.IsProtection) w.Field("redirectRatio", _byId[status.Source!].Rules.RedirectRatio(definition));
                if (definition.MovementSpeedModifier != Fixed.Zero) w.Field("movementSpeedModifier", definition.MovementSpeedModifier);
            });
            status.Origin = applying.CausedBy(applied).ForInstance(status.Id, status.Generation);

            if ((definition.Interrupts & StatusInterrupts.Guard) != 0 && target.Guarding)
            {
                target.Guarding = false;
                ResumeRegeneration(target, tick);
                Emit(tick, phase, "guardStopped", status.Origin, w => w
                    .Field("actor", target.Id).Field("command", (long?)null).Field("endurance", target.Endurance)
                    .Field("reason", "interrupted").Field("state", definition.Id));
            }
            if ((definition.Interrupts & StatusInterrupts.Parry) != 0 && target.ParryOpen)
            {
                target.ParryOpen = false;
                Emit(tick, phase, "parryEnded", status.Origin, w => w
                    .Field("actor", target.Id).Field("outcome", target.ParrySucceeded ? "success" : "interrupted").Field("recoveryUntilTick", (long?)null));
            }
        }

        /// <summary>
        /// Correctif 7.2 : fin effective d'un DOT, alignée sur sa cadence. C'est le dernier tick périodique (à partir du prochain
        /// tick programmé, de période en période) qui ne dépasse pas la fin demandée (application + durée) ; l'instance inflige ses
        /// derniers dégâts et expire à ce tick, en phase périodique. Une nouvelle application a toujours une fin alignée (durée
        /// multiple de la période) ; un renouvellement hors cadence voit sa fin ramenée au dernier tick qu'elle couvre.
        /// <c>stateApplied</c> journalise cette fin effective (<c>untilTick</c>) et le prochain tick (<c>nextTick</c>).
        /// </summary>
        private long DotEffectiveEnd(long nextTick, long requestedEnd, StatusDefinition definition)
        {
            long period = definition.PeriodMs / _tickMs;
            return checked(nextTick + (requestedEnd - nextTick) / period * period);
        }

        /// <summary>Instantané d'une ligne d'état (§1.4) : porteur (cible), source, altération, catégorie, instance, renouvellement.</summary>
        private static ObservedEvent StateObserved(TriggerEvent kind, Fighter target, StatusInstance status, bool renewed = false) => new ObservedEvent
        {
            Kind = kind,
            Source = status.Source,
            Target = target.Id,
            State = status.State,
            Category = status.Definition.Category,
            Instance = status.Id,
            DamageType = status.Definition.DamageType,
            Renewed = renewed,
        };

        /// <summary>Champs communs des lignes d'état (format 3) : cible, altération, catégorie, source, instance, génération.</summary>
        private static JsonLineWriter StateFields(JsonLineWriter w, Fighter target, StatusInstance status) => w
            .Field("combatant", target.Id).Field("state", status.State).Field("category", StatusIds.Of(status.Definition.Category))
            .Field("source", status.Source).Field("instance", status.Id).Field("generation", status.Generation);

        /// <summary>Coût de la fin d'une instance par expiration : retrait (1), ligne <c>stateExpired</c>, état accordé éventuel.</summary>
        private Cost EndStatusCost(long tick, StatusInstance status)
        {
            Cost cost = Cost.Op + Observable(TriggerEvent.StateExpired);
            Fighter target = status.Owner;
            if (status.Definition.GrantsOnExpiry is { } granted)
            {
                StatusDefinition definition = _statuses[granted];
                cost += ApplyCost(Plan(tick, target, definition, status.Source, status, null), definition, target.Guarding, target.ParryOpen);
            }
            return cost;
        }

        /// <summary>
        /// Fin d'une instance par expiration (phase 1, ou phase 4 pour le dernier tick d'un DOT) : retrait, ligne <c>stateExpired</c>,
        /// reprise de la régénération si l'altération la bloquait, puis l'état accordé (<c>stun</c> → <c>stunImmunity</c>, A14),
        /// avec la même source. Profondeur 1 : un état accordé n'accorde rien (validé dans le catalogue).
        /// </summary>
        private void EndStatus(long tick, CombatPhase phase, Fighter target, StatusInstance status)
        {
            target.Statuses.Remove(status.Key);
            Charge(1);
            long expired = Emit(tick, phase, "stateExpired", status.Origin, StateObserved(TriggerEvent.StateExpired, target, status), w => StateFields(w, target, status));
            if ((status.Definition.Blocks & StatusBlocks.Regeneration) != 0) ResumeRegeneration(target, tick);
            if (status.Definition.GrantsOnExpiry is { } granted)
                ApplyStatus(tick, phase, target, _statuses[granted], status.Source, Fixed.Zero, status.Origin.CausedBy(expired));
        }

        /// <summary>
        /// Réduction de garde d'un blocage à cet instant : affaiblie (<c>guard.reductionAtZeroEndurance</c>) quand la garde tient sans
        /// pouvoir payer le blocage (<c>guard.noUpkeepBreak</c>), pleine sinon. Même condition que le traitement d'un impact bloqué.
        /// </summary>
        private static Fixed GuardReductionNow(Fighter f) =>
            f.Rules.GuardNoUpkeepBreak && f.Endurance < f.Rules.GuardCostPerBlock ? f.Rules.GuardReductionAtZeroEndurance : f.Rules.GuardDamageReduction;

        /// <summary>Sous-lot 8.1 : la garde se brise-t-elle sur ce blocage ? Endurance insuffisante, sauf avec <c>guard.noUpkeepBreak</c>.</summary>
        private static bool GuardBreaksOnBlock(Fighter target) => target.Endurance < target.Rules.GuardCostPerBlock && !target.Rules.GuardNoUpkeepBreak;

        /// <summary>
        /// Sous-lot 8.1 (<c>guard.breakShortenPerCharge</c>) : Charges consommées par une rupture <b>par impact</b> (toutes, si le
        /// combattant a ce modificateur ; aucune sinon, ni pour l'entretien) ; lues avant la rupture, à l'identique pour le coût.
        /// </summary>
        private static int ChargesSpentByBreak(Fighter f, bool impact) => impact && f.Rules.GuardBreakShortenPerChargeMs > 0 ? f.RampartCharges : 0;

        private Cost BreakGuardCost(long tick, Fighter f, string? source, bool impact)
        {
            StatusDefinition definition = _statuses[_rules.GuardBreakStatus];
            long shortenMs = checked(ChargesSpentByBreak(f, impact) * f.Rules.GuardBreakShortenPerChargeMs);
            return Observable(TriggerEvent.GuardBroken) + Cost.Line.If(f.ParryOpen) + ApplyCost(Plan(tick, f, definition, source, null, null, shortenMs), definition, false, false);
        }

        /// <summary>
        /// Rupture de garde (A1, A19) : fin de la garde et de toute fenêtre de parade, puis l'altération de rupture
        /// (<c>combat.guard.breakStatus</c>) : ni garde ni parade ni régénération pendant sa durée. Sous-lot 8.1 : une rupture par
        /// impact consomme les Charges selon <see cref="ChargesSpentByBreak"/> (champ <c>rampartChargesSpent</c>) et raccourcit
        /// l'altération de <c>guard.breakShortenPerCharge</c> par Charge consommée.
        /// </summary>
        private void BreakGuard(long tick, CombatPhase phase, Fighter f, string reason, string? source, Provenance origin, bool impact)
        {
            int spent = ChargesSpentByBreak(f, impact);
            long shortenMs = checked(spent * f.Rules.GuardBreakShortenPerChargeMs);
            f.Guarding = false;
            f.RampartCharges -= spent;
            f.Result.GuardBreaks++;
            long broken = Emit(tick, phase, "guardBroken", origin, new ObservedEvent { Kind = TriggerEvent.GuardBroken, Source = source, Target = f.Id }, w => w
                .Field("actor", f.Id).Field("reason", reason).Field("endurance", f.Endurance).Field("rampartChargesSpent", spent));
            Provenance consequences = origin.CausedBy(broken);
            if (f.ParryOpen)
            {
                f.ParryOpen = false;
                Emit(tick, phase, "parryEnded", consequences, w => w
                    .Field("actor", f.Id).Field("outcome", f.ParrySucceeded ? "success" : "interrupted").Field("recoveryUntilTick", (long?)null));
            }
            ApplyStatus(tick, phase, f, _statuses[_rules.GuardBreakStatus], source, Fixed.Zero, consequences, shortenMs: shortenMs);
        }

        // --- Ressources --------------------------------------------------------------------------

        /// <summary>
        /// Coût d'un gain : une ligne s'il a lieu (montant positif, personnage), même si tout est perdu au plafond, et sa notification
        /// pour un gain naturel. Lot 7.3 (Q8) : un gain produit par une réaction <c>gainResource</c> est journalisé mais ne notifie
        /// pas <c>onResourceGained</c>, quelle que soit la profondeur.
        /// </summary>
        private Cost GainCost(Fighter f, long amount, bool observable = true) =>
            (observable ? Observable(TriggerEvent.ResourceGained) : Cost.Line).If(amount > 0 && f.Character != null);

        /// <summary>
        /// Gain plafonné d'une ressource (A4, A5) ; l'excédent est perdu et journalisé. Un gain ne déclenche jamais d'autre gain par
        /// les règles de base. Lot 7.3 : l'endurance n'est gagnée ainsi que par une réaction ; <paramref name="observable"/> faux pour
        /// un gain de réaction (Q8) : journalisé, jamais notifié.
        /// </summary>
        private void Gain(long tick, CombatPhase phase, Fighter f, string resource, long amount, string source, Provenance origin, bool observable = true)
        {
            if (amount <= 0 || f.Character is null) return;
            long before, max;
            TriggerResource kind;
            switch (resource)
            {
                case Resonance:
                    (before, max, kind) = (f.Resonance, _rules.ResonanceMax, TriggerResource.Resonance);
                    break;
                case RampartCharges:
                    (before, max, kind) = (f.RampartCharges, f.Rules.RampartChargesMax, TriggerResource.RampartCharges);
                    break;
                default:
                    (before, max, kind) = (f.Endurance, f.MaxEndurance, TriggerResource.Endurance);
                    break;
            }
            long after = Math.Min(max, checked(before + amount));
            switch (kind)
            {
                case TriggerResource.Resonance: f.Resonance = (int)after; break;
                case TriggerResource.RampartCharges: f.RampartCharges = (int)after; break;
                default: f.Endurance = after; break;
            }
            Emit(tick, phase, "resourceGained", origin, observable ? new ObservedEvent { Kind = TriggerEvent.ResourceGained, Source = f.Id, Resource = kind } : null, w => w
                .Field("actor", f.Id).Field("resource", resource).Field("source", source)
                .Field("amount", after - before).Field("wasted", before + amount - after).Field("value", after));
        }

        private void SpendEndurance(Fighter f, long amount, long tick)
        {
            f.Endurance -= amount;
            f.RegenFromTick = checked(tick + _regenDelayTicks);
            f.RegenGranted = 0;
        }

        /// <summary>
        /// Revue du 8.3 : retrait en fin de tick (bouclier épuisé, provocation ou protection dont la source meurt) d'une altération qui
        /// bloquait la régénération : comme à son expiration, rien n'est accordé au titre des ticks suspendus. Le retrait suit la phase de
        /// régénération du tick, restée bloquée : la reprise compte à partir du tick suivant.
        /// </summary>
        private static void ResumeAfterEndOfTickRemoval(Fighter owner, StatusInstance status, long tick)
        {
            if ((status.Definition.Blocks & StatusBlocks.Regeneration) != 0) ResumeRegeneration(owner, checked(tick + 1));
        }

        /// <summary>
        /// Fin d'une garde ou d'une rupture : la régénération reprend dès qu'une seconde complète s'est écoulée depuis la
        /// dernière dépense, mais aucun point n'est accordé au titre des ticks suspendus.
        /// </summary>
        private static void ResumeRegeneration(Fighter f, long tick)
        {
            if (f.RegenFromTick is long from && from < tick)
            {
                f.RegenFromTick = tick;
                f.RegenGranted = 0;
            }
        }

        // --- Phases 4 et 5 : effets périodiques, régénération ------------------------------------

        /// <summary>
        /// A1 : entretien de la garde. Un tick est gardé si la garde est active à cette phase (une garde prise puis quittée
        /// dans le même tick ne compte pas ; prise, quittée et reprise, elle compte une fois). L'entretien dû est
        /// ⌊ coût/s × ticks gardés depuis le début du combat × durée du tick / 1000 ⌋ : cumulé sur toutes les gardes du
        /// combat, il ne dépend que du nombre de ticks réellement gardés, quelle que soit leur répartition (M01).
        /// S'il ne peut être payé, la garde est brisée et ce tick n'est pas compté : le reliquat reste dû.
        /// <para>Sous-lot 8.1 : coût/s effectif du combattant (décimal, à 4 décimales, même arrondi par défaut). Avec
        /// <c>guard.noUpkeepBreak</c>, un entretien impayable ne brise pas la garde : le combattant paie ce qui lui reste, le tick est
        /// compté et le reste du dû est abandonné (ligne « guardUpkeep » avec le montant réellement payé, éventuellement 0).</para>
        /// </summary>
        private void RunPeriodic(long tick)
        {
            // Lot 7.2 : ticks de DOT d'abord, dans l'ordre de la file (ordre de programmation), puis l'entretien des gardes.
            while (_queue.TryPeek(tick, CombatPhase.Periodic, out Scheduled item))
            {
                if (ProcessTriggerItem(tick, CombatPhase.Periodic, item)) continue;
                var dot = (DotTick)item;
                ReserveAndDequeue(Cost.Op + DotTickCost(tick, dot));
                Charge(1);
                RunDotTick(tick, dot);
            }

            foreach (Fighter f in _fightersById)
            {
                if (f.Absent) continue;   // sous-lot 11.4d : un absent ne coûte rien
                if (!f.Guarding || f.IsDead)
                {
                    Reserve(Cost.Op);
                    Charge(1);
                    continue;
                }
                var (due, remainder) = UpkeepAfterTick(f);
                long amount = due - f.GuardUpkeepPaid;
                bool shortfall = amount > 0 && f.Endurance < amount;
                bool breaks = shortfall && !f.Rules.GuardNoUpkeepBreak;
                Reserve(Cost.Op + (breaks ? BreakGuardCost(tick, f, null, impact: false) : Cost.Line.If(amount > 0)));
                Charge(1);
                Provenance upkeep = Provenance.NewRoot($"periodic:{f.Id}:{f.Id}:{tick}", f.Id);
                if (breaks)
                {
                    BreakGuard(tick, CombatPhase.Periodic, f, "upkeep", null, upkeep, impact: false);
                    continue;
                }
                f.GuardUpkeepDue = due;
                f.GuardUpkeepRemainder = remainder;
                f.Result.GuardTicks++;   // sous-lot 8.6 (X10) : tick gardé (non brisé par l'entretien)
                if (amount <= 0) continue;
                long paid = shortfall ? f.Endurance : amount;
                if (paid > 0) SpendEndurance(f, paid, tick);   // rien à payer : pas une dépense (le délai de régénération ne repart pas)
                f.GuardUpkeepPaid = due;
                Emit(tick, CombatPhase.Periodic, "guardUpkeep", upkeep, w => w.Field("actor", f.Id).Field("amount", paid).Field("endurance", f.Endurance));
            }
            DrainTriggers(tick, CombatPhase.Periodic);
        }

        /// <summary>
        /// Entretien dû si ce tick est gardé, sans rien modifier : l'entretien dû et son reliquat avancent du coût/s effectif du moment
        /// × durée du tick (unités brutes × ms), le reliquat passant en points entiers par 1000 × échelle. À coût constant, l'entretien dû
        /// après n ticks gardés vaut exactement ⌊ coût/s × n × durée du tick / 1000 ⌋ (calcul des lots 7 et 8.1). Sous-lot 8.2 (X3) : le
        /// coût/s comprend les renforcements actifs du porteur (<c>guard.upkeepPerSecond</c>, écrêté à 0). Sans débordement : coût/s brut
        /// &lt; 2,2·10¹³, × durée du tick ≤ 1000 ms ; l'entretien dû cumulé ≤ coût/s × 24 h.
        /// </summary>
        private (long Due, long Remainder) UpkeepAfterTick(Fighter f)
        {
            const long unit = 1000 * Fixed.Scale;
            // Sous-lot 8.4 : un renforcement actif à guard.noUpkeep (Bastion absolu) annule l'entretien tant qu'il dure.
            Fixed rate = f.Rules.GuardUpkeepPerSecondWith(BuffSum(f, ModifierField.GuardUpkeepPerSecond), BuffSum(f, ModifierField.GuardNoUpkeep) > Fixed.Zero);
            long total = checked(f.GuardUpkeepRemainder + checked(rate.Raw * _tickMs));
            return (checked(f.GuardUpkeepDue + total / unit), total % unit);
        }

        private static bool IsCurrent(DotTick dot, out StatusInstance status) =>
            dot.Fighter.Statuses.TryGetValue(dot.Key, out status!) && status.Id == dot.Instance;

        /// <summary>Nouvelles valeurs d'un impact ou d'un tick de DOT, calculées sans rien modifier.</summary>
        private readonly struct DamageUpdate
        {
            public readonly long? Health;
            public readonly long Overkill;
            public readonly long Taken;
            public readonly long Absorbed;
            public readonly long Transferred;
            public readonly long? Dealt;
            public readonly long Hits;

            public DamageUpdate(long? health, long overkill, long taken, long absorbed, long transferred, long? dealt, long hits)
            {
                Health = health;
                Overkill = overkill;
                Taken = taken;
                Absorbed = absorbed;
                Transferred = transferred;
                Dealt = dealt;
                Hits = hits;
            }
        }

        /// <summary>
        /// Correctif 7.3.1 (A73-M01) : prépare dans des variables locales, avec opérations vérifiées, les PV de la cible, ses dégâts
        /// subis et les dégâts infligés de la source (et son compteur de coups, pour un impact direct). Toutes les opérations qui
        /// peuvent déborder sont faites ici ; l'appelant n'affecte qu'ensuite. Un débordement (configuration hors du précontrôle)
        /// arrête donc le combat (<c>overflow</c>) avant toute mutation de l'impact : ni PV, ni compteur, ni ligne partiels.
        /// <para>Sous-lot 8.2 (X4) : <paramref name="absorbed"/> (0 ≤ absorbé ≤ montant) est retenu par les boucliers de la cible : seul le
        /// reste atteint ses PV et ses dégâts subis ; les dégâts infligés de la source comptent le montant entier.</para>
        /// </summary>
        private static DamageUpdate PrepareDamage(Fighter target, Fighter? source, long amount, long absorbed, long transferred = 0)
        {
            long lost = checked(amount - transferred - absorbed);
            long? health = target.Health;
            long overkill = 0;
            if (health is long current)
            {
                overkill = Math.Max(0, checked(lost - current));
                health = Math.Max(0, checked(current - lost));
            }
            long taken = checked(target.Result.DamageTaken + lost);
            long totalAbsorbed = checked(target.Result.DamageAbsorbed + absorbed);
            long totalTransferred = checked(target.Result.DamageTransferred + transferred);
            long? dealt = source is null ? (long?)null : checked(source.Result.DamageDealt + amount);
            long hits = source is null ? 0 : checked(source.Result.Hits + 1);
            return new DamageUpdate(health, overkill, taken, totalAbsorbed, totalTransferred, dealt, hits);
        }

        // --- Protections et transferts (sous-lot 8.3) ---------------------------------------------

        /// <summary>
        /// Sous-lot 8.3 (X6) : protection en vigueur sur un combattant : la plus récemment appliquée (ou renouvelée) ; null sans
        /// protection. Sa source, retirée à sa mort avec elle, est toujours vivante. Sous-lot 11.4b : dans un combat positionné, une
        /// protection à portée ne compte que si son protecteur est à portée du protégé (bords des emprises) ; hors de portée, elle reste
        /// posée sans rien transférer, et la plus récente des protections à portée l'emporte.
        /// </summary>
        private StatusInstance? ActiveProtection(Fighter target)
        {
            StatusInstance? best = null;
            foreach (StatusInstance status in target.Statuses.Values)
                if (status.Definition.IsProtection && (best is null || status.AppliedSeq > best.AppliedSeq)
                    && InReach(target, _byId[status.Source!], status.Definition.Range))
                    best = status;
            return best;
        }

        /// <summary>Transfert planifié d'un impact ou d'un tick de DOT vers le protecteur, sans rien modifier.</summary>
        private readonly struct Transfer
        {
            public readonly StatusInstance? Protection;
            public readonly Fighter? Protector;
            public readonly Fixed Ratio;

            /// <summary>Part transférée, ⌊ montant × part ⌋ ; le protégé garde le reste (conservation à l'arrondi près).</summary>
            public readonly long Amount;

            /// <summary>Le transfert passe par la garde du protecteur (protection.redirectThroughGuard, protecteur en garde).</summary>
            public readonly bool Guarded;

            /// <summary>Part reçue par le protecteur après sa garde éventuelle, avant ses boucliers.</summary>
            public readonly long Taken;

            public readonly Absorption Absorption;

            public Transfer(StatusInstance protection, Fighter protector, Fixed ratio, long amount, bool guarded, long taken, Absorption absorption)
            {
                Protection = protection;
                Protector = protector;
                Ratio = ratio;
                Amount = amount;
                Guarded = guarded;
                Taken = taken;
                Absorption = absorption;
            }
        }

        /// <summary>
        /// Sous-lot 8.3 (X6) : part d'un montant de dégâts transférée par la protection en vigueur sur la cible : ⌊ montant × part ⌋, la
        /// part effective étant celle de la définition plus le <c>protection.redirectRatio</c> du protecteur, écrêtée dans [0, 1]. Le
        /// protecteur la reçoit sans ses modificateurs de dégâts subis ; avec <c>protection.redirectThroughGuard</c> et en garde, réduite
        /// par sa réduction de garde effective (sans coût, sans ligne ni notification de blocage) ; puis ses boucliers absorbent. Jamais
        /// retransférée. Revue du 8.3 : la réduction effective est celle d'un blocage au même instant, donc la réduction à 0 d'endurance
        /// quand la garde tient sans pouvoir payer un blocage (<c>guard.noUpkeepBreak</c>) ; sans ce drapeau, un transfert ne paie rien
        /// et ne brise pas la garde : réduction pleine.
        /// </summary>
        private Transfer PlanTransfer(long tick, Fighter? source, Fighter target, long amount)
        {
            if (TransferringProtection(tick, source, target) is not { } protection) return default;
            Fighter protector = _byId[protection.Source!];
            Fixed ratio = protector.Rules.RedirectRatio(protection.Definition);
            long part = amount <= 0 ? 0 : (Fixed.FromInt(amount) * ratio).RoundToInt(RoundingMode.Floor);
            bool guarded = protector.Rules.ProtectionRedirectThroughGuard && protector.Guarding;
            long taken = guarded ? (Fixed.FromInt(part) * (Fixed.One - GuardReductionNow(protector))).RoundToInt(RoundingMode.Floor) : part;
            return new Transfer(protection, protector, ratio, part, guarded, taken, PlanAbsorption(protector, taken));
        }

        /// <summary>Nouvelles valeurs du protecteur après un transfert, préparées et vérifiées avant toute affectation (A73-M01).</summary>
        private readonly struct TransferUpdate
        {
            public readonly long? Health;
            public readonly long Overkill;
            public readonly long Taken;
            public readonly long Absorbed;
            public readonly long Redirected;

            public TransferUpdate(long? health, long overkill, long taken, long absorbed, long redirected)
            {
                Health = health;
                Overkill = overkill;
                Taken = taken;
                Absorbed = absorbed;
                Redirected = redirected;
            }
        }

        private static TransferUpdate PrepareTransfer(Transfer transfer)
        {
            if (transfer.Protector is not { } protector) return default;
            long lost = checked(transfer.Taken - transfer.Absorption.Total);
            long? health = protector.Health;
            long overkill = 0;
            if (health is long current)
            {
                overkill = Math.Max(0, checked(lost - current));
                health = Math.Max(0, checked(current - lost));
            }
            return new TransferUpdate(health, overkill, checked(protector.Result.DamageTaken + lost),
                checked(protector.Result.DamageAbsorbed + transfer.Absorption.Total), checked(protector.Result.DamageRedirected + transfer.Amount));
        }

        private static void ApplyTransfer(Transfer transfer, TransferUpdate update)
        {
            if (transfer.Protector is not { } protector) return;
            protector.Health = update.Health;
            protector.Result.DamageTaken = update.Taken;
            protector.Result.DamageAbsorbed = update.Absorbed;
            protector.Result.DamageRedirected = update.Redirected;
            ApplyAbsorption(transfer.Absorption);
        }

        /// <summary>
        /// Ligne <c>damageTransferred</c> (format 7), causée par la ligne de dégâts du protégé, jamais notifiée (A1–A12 : ni réaction ni
        /// retransfert) : source des dégâts, protégé, protecteur, protection, part, part après la garde, absorption par les boucliers du
        /// protecteur, puis ses PV. Écrite dès qu'une protection est en vigueur, même pour une part nulle.
        /// </summary>
        private void EmitTransfer(long tick, CombatPhase phase, string? source, Fighter target, Transfer transfer, TransferUpdate update, Provenance cause)
        {
            if (transfer.Protector is not { } protector) return;
            StatusInstance protection = transfer.Protection!;
            Provenance transferred = cause.WithSource(protector.Id);
            long eid = Emit(tick, phase, "damageTransferred", transferred, w =>
            {
                w.Field("source", source).Field("protected", target.Id).Field("target", protector.Id).Field("state", protection.State)
                    .Field("instance", protection.Id).Field("ratio", transfer.Ratio).Field("amount", transfer.Amount)
                    .Field("defense", transfer.Guarded ? "guard" : "none").Field("taken", transfer.Taken);
                WriteAbsorption(w, transfer.Absorption);
                w.Field("overkill", update.Overkill).Field("health", protector.Health).Field("damageTaken", protector.Result.DamageTaken);
            });
            Provenance received = transferred.CausedBy(eid);
            NoteDepleted(transfer.Absorption, received);
            NoteLethal(protector, received);
        }


        // --- Renforcements et boucliers (sous-lot 8.2) ---------------------------------------------

        /// <summary>
        /// Sous-lot 8.2 (X3) : somme d'un champ des modificateurs des renforcements actifs d'un combattant (une instance au plus par
        /// définition : pas de cumul par source). Addition exacte, indépendante de l'ordre.
        /// </summary>
        private static Fixed BuffSum(Fighter f, ModifierField field)
        {
            Fixed total = Fixed.Zero;
            foreach (StatusInstance status in f.Statuses.Values)
                if (status.Definition.IsBuff) total += status.Definition.ModifierSum(field);
            return total;
        }

        /// <summary>Sous-lot 8.2 (X4) : valeur d'un bouclier posé par <paramref name="source"/> (0 hors bouclier ; voir <see cref="Shields.Value"/>).</summary>
        private static long ShieldAmount(Fighter source, StatusDefinition definition, Fixed? coefficient) =>
            definition.IsShield && coefficient is { } c ? Shields.Value(source.MaxHealth, c, source.Rules.ShieldPotencyDealt) : 0;

        /// <summary>Absorption planifiée d'un montant de dégâts : boucliers consommés, dans l'ordre, et part prise à chacun.</summary>
        private readonly struct Absorption
        {
            public readonly long Total;
            public readonly List<(StatusInstance Shield, long Taken)>? Takes;

            public Absorption(long total, List<(StatusInstance, long)>? takes)
            {
                Total = total;
                Takes = takes;
            }
        }

        /// <summary>
        /// Sous-lot 8.2 (X4, A6, A7) : absorption d'un impact ou d'un tick de DOT par les boucliers de la cible, sans rien modifier. Les
        /// boucliers non épuisés sont consommés dans l'ordre de leur création (numéro d'instance croissant : FIFO, un renouvellement
        /// garde sa place), chacun jusqu'à sa valeur restante ; le reste du montant atteint les PV.
        /// </summary>
        private static Absorption PlanAbsorption(Fighter target, long amount)
        {
            if (amount <= 0 || !HasAbsorb(target)) return default;   // chemin courant sans bouclier : ni tri ni allocation
            List<(StatusInstance, long)>? takes = null;
            long left = amount;
            foreach (StatusInstance shield in target.Statuses.Values.Where(x => x.Definition.IsShield && x.Absorb > 0).OrderBy(x => x.Id))
            {
                long taken = Math.Min(left, shield.Absorb);
                (takes ??= new List<(StatusInstance, long)>()).Add((shield, taken));
                left -= taken;
                if (left == 0) break;
            }
            return new Absorption(amount - left, takes);
        }

        private static bool HasAbsorb(Fighter target)
        {
            foreach (StatusInstance status in target.Statuses.Values)
                if (status.Definition.IsShield && status.Absorb > 0) return true;
            return false;
        }

        private static void ApplyAbsorption(Absorption absorption)
        {
            if (absorption.Takes is null) return;
            foreach (var (shield, taken) in absorption.Takes) shield.Absorb -= taken;
        }

        /// <summary>Un bouclier épuisé retient l'effet qui l'a épuisé : cause de son retrait en fin de tick.</summary>
        private static void NoteDepleted(Absorption absorption, Provenance effect)
        {
            if (absorption.Takes is null) return;
            foreach (var (shield, _) in absorption.Takes)
                if (shield.Absorb == 0 && shield.DepletedBy is null) shield.DepletedBy = effect;
        }

        /// <summary>
        /// Champs <c>absorbed</c> (total) et <c>absorbedBy</c> (format 6) : pour chaque bouclier consommé, son instance, son altération,
        /// sa source, la part absorbée et la valeur restante. Liste vide sans bouclier.
        /// </summary>
        private static void WriteAbsorption(JsonLineWriter w, Absorption absorption)
        {
            w.Field("absorbed", absorption.Total).Name("absorbedBy").BeginArray();
            if (absorption.Takes != null)
                foreach (var (shield, taken) in absorption.Takes)
                    w.BeginObject().Field("instance", shield.Id).Field("state", shield.State).Field("source", shield.Source)
                        .Field("amount", taken).Field("remaining", shield.Absorb).EndObject();
            w.EndArray();
        }

        /// <summary>
        /// Esquive (relecture indépendante de la PR #164) : protection qui transfère vraiment un coup de <paramref name="source"/> à ce tick :
        /// celle de <see cref="ActiveProtection"/>, sauf si son protecteur est invulnérable (esquive) face à cette source (ennemi du protecteur,
        /// ou source inconnue) ; la cible prend alors tout le coup, sans ligne <c>damageTransferred</c>. Même réponse pour le coût et l'effet.
        /// </summary>
        private StatusInstance? TransferringProtection(long tick, Fighter? source, Fighter target)
        {
            if (ActiveProtection(target) is not { } protection) return null;
            Fighter protector = _byId[protection.Source!];
            if (Invulnerable(protector, tick) && (source is null || (!ReferenceEquals(source, protector) && Enemies(source, protector)))) return null;
            return protection;
        }

        private Fighter? SourceOf(StatusInstance status) =>
            status.Source != null && _byId.TryGetValue(status.Source, out Fighter? s) ? s : null;

        /// <summary>Le tick en cours est-il le dernier de l'instance (le suivant dépasserait sa fin) ?</summary>
        private static bool IsLastDotTick(long tick, StatusInstance status) => tick >= status.UntilTick;

        /// <summary>
        /// Coût exact d'un tick de DOT hors retrait de la file : périmé (instance retirée à la mort), rien ; sinon l'impact (1) et la
        /// ligne <c>dotDamage</c>, puis soit le tick suivant mis en file, soit la fin de l'instance (retrait, ligne, état accordé).
        /// </summary>
        private Cost DotTickCost(long tick, DotTick dot)
        {
            if (!IsCurrent(dot, out StatusInstance? status)) return Cost.None;
            return Cost.Op + Observable(TriggerEvent.DotTick) + Cost.Line.If(TransferringProtection(tick, SourceOf(status), dot.Fighter) != null)   // 8.3 : transfert
                + (IsLastDotTick(tick, status) ? EndStatusCost(tick, status) : Cost.Enqueue);
        }

        /// <summary>
        /// Tick de DOT (A12, décisions 1, 2, 4) : dégâts = puissance figée réduite par la défense <b>actuelle</b> de la cible pour le
        /// type de l'altération (armure pour un saignement, résistance magique pour une brûlure), sans critique, ni garde, ni parade,
        /// ni Fragilité (dégâts directs seulement), ni Résonance, ni compteur de coups. Sous-lot 8.1 : réduits par les modificateurs de
        /// dégâts subis de la cible (<c>damageTaken</c>, plafond de 85 %), pas par ceux de dégâts infligés de la source. Crédités à la source même morte. Le dernier
        /// tick inflige ses dégâts puis expire l'instance dans la même étape : 6 s / 2 s donnent exactement 3 ticks.
        /// </summary>
        private void RunDotTick(long tick, DotTick dot)
        {
            if (!IsCurrent(dot, out StatusInstance? status)) return;
            Charge(1);
            Fighter target = dot.Fighter;
            target.Struck = true;
            StatusDefinition definition = status.Definition;
            // Sous-lot 8.1 : modificateurs de dégâts subis de la cible, lus sur son état au tick (réduction ≤ 85 %, sans garde ni
            // parade, A12). Sans modificateur, aucune réduction.
            // Sous-lot 8.2 (X3) : renforcements actifs de la cible compris, sous le même plafond total.
            Fixed mitigation = target.Rules.TotalReduction(Fixed.Zero,
                target.Rules.DamageTakenAt(target.Guarding, target.RampartCharges, target.Resonance, BuffSum(target, ModifierField.DamageTaken)));
            long amount = DamageCalculator.ComputePeriodic(status.Power, target.Stats, definition.DamageType!.Value,
                definition.Resistance == StatusResistanceMode.Defense, _setup.Damage, mitigation);
            // Sous-lot 8.6 (X10) : part retirée par les réductions de dégâts subis, préparée avant toute affectation.
            long mitigated = mitigation == Fixed.Zero ? target.Result.DamageMitigated : checked(target.Result.DamageMitigated + Math.Max(0, checked(
                DamageCalculator.ComputePeriodic(status.Power, target.Stats, definition.DamageType!.Value, definition.Resistance == StatusResistanceMode.Defense,
                    _setup.Damage, Fixed.Zero) - amount)));
            // Correctif 7.3.1 (A73-M01) : PV et compteurs préparés et vérifiés avant toute affectation (voir PrepareDamage). Sous-lot 8.2
            // (A6) : les boucliers de la cible absorbent aussi les DOT.
            Fighter? source = status.Source != null && _byId.TryGetValue(status.Source, out Fighter? s) ? s : null;
            amount = CompanionShare(source, target, amount);   // V3.23.5 : part reçue des compagnons
            amount = InfightingCap(source, target, amount);   // relecture de la PR #104 : jamais mortel entre bêtes
            // Sous-lot 8.3 (X6) : une protection transfère aussi sa part d'un tick de DOT.
            Transfer transfer = PlanTransfer(tick, source, target, amount);
            Absorption absorption = PlanAbsorption(target, amount - transfer.Amount);
            DamageUpdate update = PrepareDamage(target, source, amount, absorption.Total, transfer.Amount);
            TransferUpdate received = PrepareTransfer(transfer);
            long overkill = update.Overkill;
            if (source?.Character != null) target.HurtByCharacter = target.CharacterHitSinceCalm = true;   // sous-lot V2.4 (V2.4.1 : depuis le calme) (revue Codex de la PR #104, tour 2 : avec les affectations)
            target.Health = update.Health;
            target.Result.DamageTaken = update.Taken;
            target.Result.DamageAbsorbed = update.Absorbed;
            target.Result.DamageTransferred = update.Transferred;
            target.Result.DamageMitigated = mitigated;
            if (source != null)
            {
                NoteDealt(source, target, checked(update.Dealt!.Value - source.Result.DamageDealt));
                source.Result.DamageDealt = update.Dealt!.Value;
            }
            ApplyAbsorption(absorption);
            ApplyTransfer(transfer, received);
            ObservedEvent dotObserved = StateObserved(TriggerEvent.DotTick, target, status);
            long dotEid = Emit(tick, CombatPhase.Periodic, "dotDamage", status.Origin, dotObserved, w =>
            {
                w.Field("source", status.Source).Field("target", target.Id).Field("state", status.State).Field("instance", status.Id)
                    .Field("amount", amount);
                WriteAbsorption(w, absorption);
                w.Field("transferred", transfer.Amount);
                w.Field("overkill", overkill).Field("health", target.Health).Field("damageTaken", target.Result.DamageTaken);
            });
            Provenance dotImpact = status.Origin.CausedBy(dotEid);
            NoteDepleted(absorption, dotImpact);
            NoteLethal(target, dotImpact);
            EmitTransfer(tick, CombatPhase.Periodic, status.Source, target, transfer, received, dotImpact);
            if (IsLastDotTick(tick, status))
            {
                EndStatus(tick, CombatPhase.Periodic, target, status);
                return;
            }
            status.NextTick = checked(tick + definition.PeriodMs / _tickMs);
            Schedule(status.NextTick, CombatPhase.Periodic, new DotTick { Fighter = target, Key = status.Key, Instance = status.Id });
        }

        /// <summary>
        /// A3 : la régénération démarre après un délai complet sans dépense. Le tick t compte comme régénéré s'il commence
        /// au moins <c>délai</c> après la dernière dépense ; le total accordé est
        /// ⌊ régénération/s × ticks régénérés × durée du tick / 1000 ⌋, sans dérive ni flottant, plafonné au maximum.
        /// A1 : suspendue pendant la garde et sous une altération qui bloque la régénération (rupture de garde).
        /// </summary>
        private void RunRegeneration(long tick)
        {
            foreach (Fighter f in _fightersById)
            {
                if (f.Absent) continue;   // sous-lot 11.4d : un absent ne coûte rien
                long regenTicks = f.RegenFromTick is long from ? tick - from + 1 : 0;
                bool eligible = f.Character != null && !f.IsDead && f.RegenFromTick != null && !f.Guarding
                    && BlockReason(f, StatusBlocks.Regeneration) is null && regenTicks > 0;
                // Sous-lot 8.1 : régénération/s effective du combattant (décimale), même arrondi par défaut.
                long target = eligible
                    ? IntMath.MulDiv(f.Rules.EnduranceRegenPerSecond.Raw, checked(regenTicks * _tickMs), 1000 * Fixed.Scale, RoundingMode.Floor)
                    : 0;
                long gain = eligible ? Math.Min(target - f.RegenGranted, f.MaxEndurance - f.Endurance) : 0;
                long healed = RestHeal(tick, f);   // V3.16 : repos hors combat
                Reserve(Cost.Op + Cost.Line.If(gain > 0) + Cost.Line.If(healed > 0));
                Charge(1);
                if (eligible)
                {
                    f.RegenGranted = target;
                    if (gain > 0)
                    {
                        f.Endurance += gain;
                        Emit(tick, CombatPhase.Regeneration, "enduranceRegenerated", Provenance.NewRoot($"regeneration:{f.Id}:{tick}", f.Id), w => w.Field("actor", f.Id).Field("amount", gain).Field("endurance", f.Endurance));
                    }
                    if (f.Endurance >= f.MaxEndurance) f.RegenFromTick = null;   // plein : plus rien à régénérer jusqu'à la prochaine dépense
                }
                if (healed > 0)
                {
                    f.Health = checked(f.Health!.Value + healed);
                    f.Result.Healed = checked(f.Result.Healed + healed);
                    Emit(tick, CombatPhase.Regeneration, "healthRegenerated", Provenance.NewRoot($"rest:{f.Id}:{tick}", f.Id),
                        w => w.Field("actor", f.Id).Field("amount", healed).Field("health", f.Health));
                }
            }
            DrainTriggers(tick, CombatPhase.Regeneration);
        }

        /// <summary>
        /// V3.16 (décision de Damien du 11 décembre 2026) : PV regagnés au repos par <paramref name="f"/> à ce tick, sans rien modifier :
        /// au tick qui termine chaque seconde pleine depuis sa mise au repos (le tick de la commande compte comme le premier),
        /// ⌊ PV maximaux × <see cref="CombatRules.RestHealthPerMille"/> / 1000 ⌋, au moins 1, sans dépasser le maximum ; 0 hors repos, mort,
        /// absent ou PV pleins. Revue Codex de la PR #362 : 0 aussi pour un personnage dont la mort est décidée à ce tick (0 PV, cause mortelle
        /// posée : un coup ou un dégât périodique de ce tick) ; la régénération précède le relevé des morts (fin de tick), et le soin l'y ferait
        /// échapper, vivant avec une cause mortelle.
        /// </summary>
        private long RestHeal(long tick, Fighter f)
        {
            if (!(f.RestedTick is long since) || f.IsDead || f.Absent || f.LethalCause != null || !(f.Health is long health) || health <= 0
                || !(f.MaxHealth is long max) || health >= max) return 0;
            long elapsedMs = checked((tick - since + 1) * _tickMs);
            if (elapsedMs <= 0 || elapsedMs / 1000 == (elapsedMs - _tickMs) / 1000) return 0;   // pas de seconde pleine franchie à ce tick
            long amount = Math.Max(1, IntMath.MulDiv(max, _rules.RestHealthPerMille, 1000, RoundingMode.Floor));
            return Math.Min(amount, max - health);
        }

        // --- Phase 6 : morts et fin de combat ----------------------------------------------------

        /// <summary>
        /// Phase 6 (lot 7.3, §5.4) : point fixe. Relevé des morts, puis notifications et réactions de la phase, puis nouveau relevé,
        /// jusqu'à ce que la phase soit vide ; la fin de combat est évaluée ensuite. Sans déclencheur, un seul relevé (inchangé).
        /// </summary>
        private void RunEndOfTick(long tick)
        {
            // Sous-lot 11.4d (revue Codex de la PR #32) : les départs du tick n'ont lieu qu'une fois le point fixe des morts atteint (morts et
            // réactions à ces morts) ; leurs retraits d'états peuvent à leur tour provoquer des réactions et des morts, d'où le nouveau tour.
            while (true)
            {
                do ScanDeaths(tick);
                while (DrainTriggers(tick, CombatPhase.EndOfTick) > 0);
                if (!_fightersById.Any(f => f.LeaveCommand != null)) break;
                RunDepartures(tick);
            }

            RunBond(tick);   // compagnons : gains de lien du tick

            // Sous-lot 11.4d : une équipe compte tant qu'elle a un combattant présent vivant ou une arrivée encore attendue. Compagnons : un
            // compagnon ne la garde pas seul en vie.
            var aliveTeams = _fighters.Where(f => !f.IsDead && f.Companion is null && (f.Presence == Presence.Present || f.Presence == Presence.Pending))
                .Select(f => f.Team).Distinct(StringComparer.Ordinal).ToList();
            // Sous-lot 12.1 : une zone ne s'arrête pas quand une équipe tombe (ARCHITECTURE_MONDE.md, section 4), seulement au bout de sa durée.
            if (aliveTeams.Count <= 1 && !_setup.Zone)
                Finish(tick, CombatEndReason.TeamDefeated, null, aliveTeams.Count == 1 ? aliveTeams[0] : null);
            else if (tick >= _durationTicks - 1)
                Finish(tick, CombatEndReason.DurationReached, null, null);
        }

        private void ScanDeaths(long tick)
        {
            foreach (Fighter f in _fightersById)
            {
                if (f.Absent) continue;   // sous-lot 11.4d : un absent ne coûte rien
                bool dies = !f.IsDead && f.Health == 0;
                // Sous-lot 8.2 (X4) : un bouclier épuisé est retiré ici, en fin de tick (raison depleted), dans l'ordre des instances ; chez un
                // mort, il l'est avec les autres états (raison death).
                List<StatusInstance>? depleted = dies || f.IsDead ? null : Depleted(f);
                // Sous-lot 8.3 : à sa mort, ses provocations et protections posées sur les autres sont retirées (raison sourceDied).
                List<StatusInstance> bound = dies ? BoundTo(f) : new List<StatusInstance>();
                Cost scan = Cost.Op + (dies ? Observable(TriggerEvent.Death) + checked(f.Statuses.Count + bound.Count) * (Cost.Op + Observable(TriggerEvent.StateRemoved))
                    : (depleted?.Count ?? 0) * (Cost.Op + Observable(TriggerEvent.StateRemoved)));
                if (depleted != null) TraceReservation("depleted", tick, scan, removing: 0);
                Reserve(scan);
                Charge(1);
                if (depleted != null)
                    foreach (StatusInstance shield in depleted)
                    {
                        f.Statuses.Remove(shield.Key);
                        Charge(1);
                        ResumeAfterEndOfTickRemoval(f, shield, tick);
                        Provenance cause = shield.DepletedBy ?? shield.Origin;
                        Emit(tick, CombatPhase.EndOfTick, "stateRemoved", cause, StateObserved(TriggerEvent.StateRemoved, f, shield),
                            w => StateFields(w, f, shield).Field("reason", "depleted"));
                    }
                if (!dies) continue;
                f.IsDead = true;
                f.Result.DeathTick = tick;   // sous-lot 8.6 (X10)
                f.Guarding = false;
                f.ParryOpen = false;
                f.Snowbound = false;         // V2.44.2 (relecture indépendante de la PR #229) : la neige ne reste pas posée sur un mort
                f.RestedTick = null;         // V3.16 : un mort ne se repose pas
                f.NextAttackTick = null;     // sous-lot 11.1 : un assaillant mort n'a plus de tour (vue du pilote, télégraphie)
                if (f.Body != null) f.Body.Moving = false;   // sous-lot 11.4 : un mort ne marche plus et n'est plus solide pour personne
                // A6 : provenance de l'effet mortel ; sans effet mortel (points de vie nuls dès le départ), racine propre.
                Provenance lethal = f.LethalCause ?? Provenance.NewRoot($"endOfTick:{f.Id}:{tick}", null);
                long died = Emit(tick, CombatPhase.EndOfTick, "died", lethal,
                    new ObservedEvent { Kind = TriggerEvent.Death, Source = lethal.Source, Target = f.Id }, w => w.Field("combatant", f.Id));
                // M02 : la mort retire les états actifs (ordre ordinal de l'altération, puis de la source) ; leurs échéances et
                // ticks deviennent périmés ; aucun état n'est accordé sur un retrait. Lot 7.3 : leurs déclencheurs disparaissent.
                foreach (StatusInstance status in f.Statuses.Values
                    .OrderBy(x => x.State, StringComparer.Ordinal).ThenBy(x => x.Source ?? string.Empty, StringComparer.Ordinal).ToList())
                {
                    f.Statuses.Remove(status.Key);
                    Charge(1);
                    Emit(tick, CombatPhase.EndOfTick, "stateRemoved", lethal.CausedBy(died), StateObserved(TriggerEvent.StateRemoved, f, status),
                        w => StateFields(w, f, status).Field("reason", "death"));
                }
                foreach (StatusInstance status in bound)
                {
                    status.Owner.Statuses.Remove(status.Key);
                    Charge(1);
                    ResumeAfterEndOfTickRemoval(status.Owner, status, tick);
                    Emit(tick, CombatPhase.EndOfTick, "stateRemoved", lethal.CausedBy(died), StateObserved(TriggerEvent.StateRemoved, status.Owner, status),
                        w => StateFields(w, status.Owner, status).Field("reason", "sourceDied"));
                }
            }
        }

        /// <summary>
        /// Sous-lot 8.3 : provocations et protections dont <paramref name="source"/> est la source, sur les autres combattants vivants, par
        /// identifiant de porteur puis par altération (ordre ordinal).
        /// </summary>
        private List<StatusInstance> BoundTo(Fighter source)
        {
            var bound = new List<StatusInstance>();
            foreach (Fighter f in _fightersById)
            {
                if (f == source || f.Out) continue;
                foreach (StatusInstance status in f.Statuses.Values.Where(x => x.Definition.IsSourceBound && x.Source == source.Id).OrderBy(x => x.State, StringComparer.Ordinal))
                    bound.Add(status);
            }
            return bound;
        }

        /// <summary>Sous-lot 8.2 : boucliers épuisés d'un combattant (valeur 0), par numéro d'instance ; null s'il n'y en a pas.</summary>
        private static List<StatusInstance>? Depleted(Fighter f)
        {
            List<StatusInstance>? depleted = null;
            foreach (StatusInstance status in f.Statuses.Values)
                if (status.Definition.IsShield && status.Absorb == 0) (depleted ??= new List<StatusInstance>()).Add(status);
            depleted?.Sort((a, b) => a.Id.CompareTo(b.Id));
            return depleted;
        }

        private void Abort(long tick, string reason, long? limit)
        {
            _countEvents = false;
            EmitDiagnostic(tick, CombatPhase.EndOfTick, "simulationAborted", w => w.Field("reason", reason).Field("limit", limit));
            Finish(tick, CombatEndReason.Aborted, reason, null);
        }

        /// <summary>
        /// Fin du combat : résumé de chaque combattant. Charges et Résonance appartiennent à cette instance de combat :
        /// elles sont remises à zéro ici et chaque combat repart de zéro (A4).
        /// </summary>
        private void Finish(long tick, CombatEndReason reason, string? abortReason, string? winner)
        {
            _countEvents = false;
            foreach (Fighter f in _fighters)
            {
                bool character = f.Character != null;
                f.Result.Health = f.Health;
                f.Result.MaxHealth = f.MaxHealth;
                f.Result.Endurance = character ? f.Endurance : (long?)null;
                f.Result.Resonance = character ? f.Resonance : (int?)null;
                f.Result.RampartCharges = character ? f.RampartCharges : (int?)null;
                f.Result.IsDead = f.IsDead;
                if (f.Body is { } body) f.Result.Position = Domain.Space.GroundVector.FromRaw(body.X, body.Z);   // sous-lot 11.4
                bool carries = f.Character is { Consumables: { Count: > 0 } };
                if (carries)
                    f.Result.ConsumablesUsed = f.Character!.Consumables.Where(c => f.ConsumableCharges[c.Id] < c.Charges)
                        .OrderBy(c => c.Id, StringComparer.Ordinal).ToDictionary(c => c.Id, c => c.Charges - f.ConsumableCharges[c.Id], StringComparer.Ordinal);
                CombatantResult r = f.Result;
                Body? placed = f.Body;
                string? presence = PresenceId(f);
                f.Result.Presence = presence;
                EmitDiagnostic(tick, CombatPhase.EndOfTick, "combatantSummary", w =>
                {
                    w.Field("combatant", r.Id).Field("team", r.Team).Field("damageDealt", r.DamageDealt).Field("damageTaken", r.DamageTaken)
                        .Field("damageAbsorbed", r.DamageAbsorbed).Field("damageTransferred", r.DamageTransferred).Field("damageRedirected", r.DamageRedirected)
                        .Field("hits", r.Hits).Field("criticalHits", r.CriticalHits).Field("skillsCast", r.SkillsCast)
                        .Field("commandsRejected", r.CommandsRejected).Field("blocks", r.Blocks).Field("perfectParries", r.PerfectParries)
                        .Field("failedParries", r.FailedParries).Field("guardBreaks", r.GuardBreaks)
                        .Field("health", r.Health).Field("endurance", r.Endurance)
                        .Field("resonance", r.Resonance).Field("rampartCharges", r.RampartCharges).Field("dead", r.IsDead);
                    if (placed != null) WriteVector(w, "position", placed.X, placed.Z);   // sous-lot 11.4 (format 10) : combat positionné
                    // Sous-lot 11.4d (format 13) : présence, seulement pour un combattant arrivé en cours de route ou parti.
                    if (presence != null) w.Field("presence", presence).Field("arrivedTick", r.ArrivedTick).Field("leftTick", r.LeftTick);
                    // Sous-lot 12.6 (format 18) : soins et charges utilisées, seulement pour un personnage qui emporte des objets de soin.
                    if (carries)
                    {
                        w.Field("healed", r.Healed).Name("consumablesUsed").BeginObject();
                        foreach (var used in r.ConsumablesUsed) w.Field(used.Key, used.Value);
                        w.EndObject();
                    }
                });
                f.Resonance = 0;
                f.RampartCharges = 0;
            }
            long durationMs = checked((tick + 1) * _tickMs);
            string reasonId = reason switch
            {
                CombatEndReason.DurationReached => "durationReached",
                CombatEndReason.TeamDefeated => "teamDefeated",
                _ => "aborted",
            };
            EmitDiagnostic(tick, CombatPhase.EndOfTick, "combatEnded", w => w
                .Field("reason", reasonId).Field("winner", winner).Field("ticks", tick + 1).Field("durationMs", durationMs)
                .Field("deferredDropped", _deferredPending));
            RecordTickPeaks();
            Result = new CombatResult(reason, abortReason, tick, durationMs, winner, _fighters.Select(f => f.Result).ToArray(),
                new CombatLoadPeaks(_peakWork, _peakEvents, _peakPending));
        }

        // --- Journal -----------------------------------------------------------------------------

        private void LogCombatant(Fighter f) => EmitDiagnostic(0, CombatPhase.Setup, "combatant", w => CombatantFields(w, f));

        /// <summary>Champs d'un combattant (ligne <c>combatant</c> au départ ; sous-lot 11.4d, ligne <c>combatantJoined</c> à son arrivée).</summary>
        private static void CombatantFields(JsonLineWriter w, Fighter f)
        {
            DerivedStats s = f.Stats;
            bool character = f.Character != null;
            string type = character ? "character" : f.Assailant != null ? "assailant" : "dummy";
            {
                w.Field("combatant", f.Id).Field("team", f.Team).Field("type", type)
                    .Field("initiative", f.Setup.Initiative).Field("health", f.Health).Field("maxHealth", f.MaxHealth)
                    .Field("endurance", character ? f.Endurance : (long?)null).Field("maxEndurance", character ? f.MaxEndurance : (long?)null)
                    .Field("resonance", character ? f.Resonance : (long?)null).Field("rampartCharges", character ? f.RampartCharges : (long?)null)
                    .Field("physicalPower", s.PhysicalPower).Field("agilePower", s.AgilePower).Field("magicPower", s.MagicPower)
                    .Field("armor", s.Armor).Field("magicResistance", s.MagicResistance).Field("statusResistance", s.StatusResistance)
                    .Field("criticalChanceBasisPoints", s.CriticalChanceBasisPoints).Field("criticalMultiplier", s.CriticalMultiplier);
                w.Name("rules");
                if (character) WriteRules(w, f);
                else w.Value((string?)null);
                // Sous-lot 11.4 (format 10) : place de départ, seulement dans un combat positionné.
                if (f.Body is { } body)
                {
                    WriteVector(w, "position", body.X, body.Z);
                    WriteVector(w, "facing", body.FacingX, body.FacingZ);
                    w.Field("radius", Fixed.FromRaw(body.Radius)).Field("speed", Fixed.FromRaw(body.Speed));
                }
            }
        }

        /// <summary>
        /// Sous-lot 8.1 (format 5) : règles effectives d'un personnage. Valeurs résultantes des clés de règle scalaires (les clés de
        /// statistiques, <c>endurance.max</c>, <c>maxHealth</c> et <c>statusResistance</c>, sont dans les champs du combattant) ; puis
        /// chaque clé paramétrée visée par un modificateur actif, dans l'ordre ordinal (coefficient et recharge effectifs pour une
        /// compétence, ajout en ms pour une durée d'altération) ; puis les modificateurs conditionnels agrégés (<c>conditional</c>).
        /// </summary>
        private static void WriteRules(JsonLineWriter w, Fighter f)
        {
            CombatantRules r = f.Rules;
            w.BeginObject()
                .Field("guard.damageReduction", r.GuardDamageReduction).Field("guard.upkeepPerSecond", r.GuardUpkeepPerSecond)
                .Field("guard.costPerBlock", r.GuardCostPerBlock).Field("guard.noUpkeepBreak", r.GuardNoUpkeepBreak).Field("guard.noUpkeep", r.GuardNoUpkeep)
                .Field("guard.reductionAtZeroEndurance", r.GuardReductionAtZeroEndurance).Field("guard.breakShortenPerCharge", r.GuardBreakShortenPerChargeMs)
                .Field("parry.windowMs", r.ParryWindowMs).Field("parry.failureRecoveryMs", r.ParryFailureRecoveryMs)
                .Field("rampartCharges.max", r.RampartChargesMax).Field("resonance.perDirectHit", r.ResonancePerDirectHit)
                .Field("endurance.regenPerSecond", r.EnduranceRegenPerSecond)
                .Field("damageDealt", r.DamageDealt).Field("damageTaken", r.DamageTaken).Field("shield.potencyDealt", r.ShieldPotencyDealt)
                .Field("protection.redirectRatio", r.ProtectionRedirectRatio).Field("protection.redirectThroughGuard", r.ProtectionRedirectThroughGuard);
            foreach (ModifierKey key in r.Modifiers.Keys)
            {
                switch (key.Field)
                {
                    case ModifierField.StatusDurationDealt:
                        w.Field(key.ToString(), r.DurationDealtMs(key.Parameter!));
                        break;
                    case ModifierField.StatusDurationTaken:
                        w.Field(key.ToString(), r.DurationTakenMs(key.Parameter!));
                        break;
                    case ModifierField.SkillCoefficient when f.Character!.Class.TryGetSkill(key.Parameter!, out SkillDefinition skill) && skill.Combat is { } combat:
                        w.Field(key.ToString(), r.Coefficient(skill, combat));
                        break;
                    case ModifierField.SkillCooldownMs when f.Character!.Class.TryGetSkill(key.Parameter!, out SkillDefinition skill) && skill.Combat is { } combat:
                        w.Field(key.ToString(), r.CooldownMs(skill, combat));
                        break;
                }
            }
            w.Name("conditional").BeginArray();
            foreach (ConditionalModifier c in r.Modifiers.Conditional)
            {
                w.BeginObject().Field("key", ModifierKeys.Specs[(int)c.Field].Name);
                w.Name("conditions").BeginArray();
                foreach (ModifierCondition condition in ModifierKeys.Of(c.Conditions)) w.Value(ModifierKeys.Of(condition));
                w.EndArray().Field("value", c.Value).EndObject();
            }
            w.EndArray().EndObject();
        }

        private static string PhaseId(CombatPhase phase) => phase switch
        {
            CombatPhase.Setup => "setup",
            CombatPhase.Gear => "gear",
            CombatPhase.Expirations => "expirations",
            CombatPhase.Commands => "commands",
            CombatPhase.Movement => "movement",
            CombatPhase.Resolution => "resolution",
            CombatPhase.Periodic => "periodic",
            CombatPhase.Regeneration => "regeneration",
            _ => "endOfTick",
        };

        // --- Budgets (lot 7.1) ---------------------------------------------------------------------

        /// <summary>
        /// Réserve le coût exact du traitement suivant, avant toute mutation. Ordre de vérification fixe : travail, file,
        /// lignes ; l'arrêt porte la raison du premier budget qui échoue.
        /// </summary>
        private void Reserve(Cost cost) => Reserve(cost, cost);

        /// <summary>
        /// Lot 7.3 : réservation majorée. Les budgets sont vérifiés contre <paramref name="bound"/> (coût maximal du traitement
        /// entier, par exemple une réaction et tous ses effets), mais seule la partie exacte <paramref name="exact"/> est ouverte ;
        /// les réservations exactes suivantes du même traitement tiennent alors toujours dans les budgets.
        /// </summary>
        private void Reserve(Cost exact, Cost bound) => Reserve(exact, bound, removing: 0);

        /// <summary>
        /// Correctif 7.3.1 (A73-M04) : traitement d'un événement programmé, en tête de la file. Réserve son coût, puis le retire. Le
        /// retrait est certain dès que la réservation passe (aucune mutation ne la précède) : la place qu'il libère est créditée au
        /// contrôle de capacité, qui porte sur l'occupation nette (file − 1 + insertions) et non sur le nombre d'insertions. Seul point
        /// de retrait des événements programmés : expirations, commandes, ticks de DOT, notifications et réactions.
        /// </summary>
        private Scheduled ReserveAndDequeue(Cost exact, Cost bound)
        {
            Reserve(exact, bound, removing: 1);
            return _queue.Dequeue();
        }

        private Scheduled ReserveAndDequeue(Cost cost) => ReserveAndDequeue(cost, cost);

        /// <summary>Occupation de la file après le retrait certain de <paramref name="removing"/> élément(s) en tête.</summary>
        private long OccupancyAfter(int removing) => _queue.Count - removing;

        private void Reserve(Cost exact, Cost bound, int removing)
        {
            CloseScope();
            if (checked(_workThisTick + bound.Work) > _rules.MaxWorkPerTick) throw new BudgetExceeded("workBudgetExceeded", _rules.MaxWorkPerTick);
            if (checked(OccupancyAfter(removing) + bound.Queue) > _rules.MaxPendingEvents) throw new BudgetExceeded("queueLimitExceeded", _rules.MaxPendingEvents);
            if (checked(_eventsThisTick + bound.Events) > _rules.MaxEventsPerTick) throw new BudgetExceeded("eventBudgetExceeded", _rules.MaxEventsPerTick);
            Cost cost = exact;
            _scopeWork = _workThisTick + cost.Work;
            _scopeEvents = _eventsThisTick + cost.Events;
            _scopeEnqueues = cost.Queue;
        }

        /// <summary>
        /// Termine le traitement réservé. Un dépassement de la réserve lève aussitôt une erreur (voir <see cref="Charge"/>) ;
        /// en Debug, une réserve non entièrement consommée en lève une aussi, ce qui vérifie l'exactitude des coûts prévus
        /// sur toute la suite de tests.
        /// </summary>
        private void CloseScope()
        {
#if DEBUG
            if (_workThisTick != _scopeWork || _eventsThisTick != _scopeEvents || _scopeEnqueues != 0)
                throw new InvalidOperationException(
                    $"Coût réservé inexact : travail {_workThisTick}/{_scopeWork}, lignes {_eventsThisTick}/{_scopeEvents}, mises en file restantes {_scopeEnqueues}.");
#endif
            _scopeWork = _workThisTick;
            _scopeEvents = _eventsThisTick;
            _scopeEnqueues = 0;
        }

        private void Charge(long work)
        {
            if (!_countEvents) return;
            _workThisTick += work;
            if (_workThisTick > _scopeWork)
                throw new InvalidOperationException($"Travail consommé au-delà de la réserve ({_workThisTick} > {_scopeWork}).");
        }

        /// <summary>Met un élément en file ; pendant un tick, cela coûte une unité de travail et une place réservées.</summary>
        private void Schedule(long tick, CombatPhase phase, Scheduled item)
        {
            if (_countEvents)
            {
                Charge(1);
                if (--_scopeEnqueues < 0) throw new InvalidOperationException("Mise en file non réservée.");
            }
            _queue.Enqueue(tick, phase, item);
            if (_queue.Count > _peakPending) _peakPending = _queue.Count;
        }

        private void RecordTickPeaks()
        {
            if (_workThisTick > _peakWork) _peakWork = _workThisTick;
            if (_eventsThisTick > _peakEvents) _peakEvents = _eventsThisTick;
        }

        /// <summary>
        /// Lot 7.3 (A6) : retient le premier effet qui amène les points de vie d'un combattant vivant à 0 ; la mort, constatée en
        /// phase 6, en hérite. Les impacts suivants du même tick sur un combattant déjà à 0 ne changent rien.
        /// </summary>
        private static void NoteLethal(Fighter target, Provenance impact)
        {
            if (Falls(target)) target.LethalCause = impact;
        }

        /// <summary>L'effet qui vient d'être compté est-il celui qui fait tomber <paramref name="target"/> ?</summary>
        private static bool Falls(Fighter target) => target.Health == 0 && !target.IsDead && target.LethalCause is null;

        /// <summary>
        /// Écrit une ligne de jeu (lot 7.3) : un effet, avec son identité <c>eid</c> (compteur du combat, dans l'ordre de création,
        /// distinct de <c>seq</c>) et sa provenance compacte : <c>cause</c> toujours (null pour l'effet racine), <c>root</c> sur l'effet
        /// racine seulement, <c>depth</c> et <c>trigger</c> à partir de la profondeur 1. Renvoie l'eid, cause de ses conséquences.
        /// </summary>
        private long Emit(long tick, CombatPhase phase, string kind, Provenance origin, Action<JsonLineWriter> fields) =>
            Emit(tick, phase, kind, origin, null, fields);

        /// <summary>
        /// Variante pour un effet observable (lot 7.3) : après la ligne, l'instantané reçoit l'eid et la provenance, et sa notification
        /// est mise en file en fin de la phase courante si son type a un abonné possible (coût réservé par <see cref="Observable"/>).
        /// </summary>
        private long Emit(long tick, CombatPhase phase, string kind, Provenance origin, ObservedEvent? observed, Action<JsonLineWriter> fields)
        {
            long eid = checked(++_lastEid);   // revue Codex de la PR #32 (6e tour) : aucun débordement silencieux
            WriteLine(tick, phase, kind, w =>
            {
                w.Field("eid", eid).Field("cause", origin.Cause);
                if (origin.Cause is null) w.Field("root", origin.Root);
                if (origin.Depth > 0) w.Field("depth", origin.Depth).Field("trigger", origin.Trigger);
                if (_deferredFrom is long from) w.Field("deferredFromTick", from);
                fields(w);
            });
            if (observed != null && Subscribed(observed))
            {
                observed.Eid = eid;
                observed.Tick = tick;
                observed.Phase = phase;
                observed.Provenance = origin;
                observed.Candidates = Candidates(observed);
                Schedule(tick, phase, new NotifyItem { Event = observed });
            }
            return eid;
        }

        /// <summary>
        /// Écrit un diagnostic ou une ligne d'enveloppe (lot 7.3, §1.1) : ni eid ni provenance, jamais présenté à un abonné. Une
        /// méthode distincte de <see cref="Emit"/> garantit qu'aucun diagnostic ne devient un effet observable.
        /// </summary>
        private void EmitDiagnostic(long tick, CombatPhase phase, string kind, Action<JsonLineWriter> fields) => WriteLine(tick, phase, kind, fields);

        private void WriteLine(long tick, CombatPhase phase, string kind, Action<JsonLineWriter> fields)
        {
            if (_countEvents)
            {
                Charge(1);
                if (++_eventsThisTick > _scopeEvents)
                    throw new InvalidOperationException($"Ligne écrite au-delà de la réserve ({_eventsThisTick} > {_scopeEvents}).");
            }
            var w = new JsonLineWriter().BeginObject()
                .Field("tick", tick).Field("seq", checked(_sequence++)).Field("phase", PhaseId(phase)).Field("event", kind);
            fields(w);
            _log.Append(w.EndObject().ToString());
        }
    }
}
