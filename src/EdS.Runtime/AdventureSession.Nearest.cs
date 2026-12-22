using EdS.Data.Dungeons;
using EdS.Data.Exploration;
using EdS.Domain.Space;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>
    /// Essai joué du 21 décembre 2026 : ce que la touche d'action peut toucher parmi les découvertes et les donjons. L'ordre des genres est
    /// celui qui départage deux cibles à la même distance (l'ordre d'avant : l'exploration, puis les donjons) : ne pas le changer sans raison.
    /// </summary>
    public enum ActionKind
    {
        Treasure = 0,
        EngravedStone,
        PuzzleElement,
        Trace,
        Bell,
        Echo,

        /// <summary>Mécanisme ou levier d'un piège.</summary>
        Trap,

        /// <summary>Pierre de l'Héroïque.</summary>
        HeroicStone,

        /// <summary>Sceau de l'Érance.</summary>
        Seal,
    }

    /// <summary>Pourquoi les PNJ qui suivent la troupe se taisent (<see cref="AdventureSession.Silence"/>).</summary>
    public enum TroopSilence
    {
        /// <summary>Ils répondent.</summary>
        None = 0,

        /// <summary>En plein combat.</summary>
        Combat,

        /// <summary>Le héros porte un seau plein vers l'incendie.</summary>
        Bucket,

        /// <summary>Une course héroïque, dans son donjon.</summary>
        Heroic,
    }

    /// <summary>La cible de la touche d'action : son genre, son identifiant (dans son catalogue) et sa place.</summary>
    public sealed class ActionTarget
    {
        public ActionKind Kind { get; }
        public string Id { get; }
        public GroundVector Position { get; }

        /// <summary>L'objet du catalogue (trésor, pierre, élément d'énigme…), pour l'indication et pour l'action.</summary>
        internal object Subject { get; }

        /// <summary>Une découverte de l'exploration (faux : un donjon).</summary>
        public bool IsDiscovery => Kind <= ActionKind.Echo;

        internal ActionTarget(ActionKind kind, string id, GroundVector position, object subject)
        {
            Kind = kind;
            Id = id;
            Position = position;
            Subject = subject;
        }
    }

    /// <summary>
    /// Essai joué du 21 décembre 2026 (la pierre de l'Héroïque de la chapelle, au milieu des cierges, ne prenait jamais la touche d'action) :
    /// entre une découverte, un piège, le sceau et la pierre, tous à portée, c'est le plus proche du personnage qui gagne. Un seul choix
    /// (<see cref="NearestAction"/>) sert à l'indication affichée (<see cref="ExplorationHint"/>, <see cref="DungeonHint"/>) et à ce que fait
    /// la touche (<see cref="InteractDiscovery"/>, <see cref="InteractDungeon"/>) : elles ne peuvent pas se contredire.
    /// </summary>
    public sealed partial class AdventureSession
    {
        /// <summary>
        /// La cible de la touche d'action parmi les découvertes et les donjons à portée : la plus proche (de centre à centre) ; à la même
        /// distance, le premier genre de <see cref="ActionKind"/>. Null : aucune à portée (ou personnage vaincu).
        /// </summary>
        public ActionTarget? NearestAction
        {
            get
            {
                if (World.IsDefeated || !(Me is GroundVector p)) return null;
                ActionTarget? best = null;
                long bestD = long.MaxValue;
                void Offer(ActionKind kind, string id, GroundVector at, object subject)
                {
                    long d = Distance2(p, at);
                    if (d >= bestD) return;   // à égalité, le premier proposé reste
                    best = new ActionTarget(kind, id, at, subject);
                    bestD = d;
                }
                if (_exploration != null)
                {
                    if (World.TreasureInReach is Treasure t) Offer(ActionKind.Treasure, t.Id, t.Position, t);
                    if (World.StoneInReach is EngravedStone s) Offer(ActionKind.EngravedStone, s.Id, s.Position, s);
                    if (World.PuzzleElementInReach is (Puzzle z, PuzzleElement e)) Offer(ActionKind.PuzzleElement, z.Id + "/" + e.Id, e.Position, (z, e));
                    if (World.TraceInReach is (Hunt h, int stage, HuntStep step)) Offer(ActionKind.Trace, h.Id, step.Position, (h, stage));
                    if (World.BellInReach is Bell b) Offer(ActionKind.Bell, b.Id, b.Position, b);
                    if (World.EchoInReach is EchoMemory echo) Offer(ActionKind.Echo, echo.Id, echo.Position, echo);
                }
                if (_dungeonBook != null)
                {
                    if (TrapInReach is TrapState trap) Offer(ActionKind.Trap, trap.Trap.Id, trap.Trap.Disarm.Position, trap);
                    if (World.HeroicStoneInReach is Dungeon stone && stone.Heroic is DungeonHeroic heroic) Offer(ActionKind.HeroicStone, stone.Id, heroic.Stone, stone);
                    if (World.SealInReach is Dungeon seal) Offer(ActionKind.Seal, seal.Id, seal.Seal, seal);
                }
                return best;
            }
        }

        /// <summary>
        /// <see cref="NearestAction"/> gardé pour un tick de la session (l'indication est lue à chaque image) ; refait dès que la touche
        /// d'action ou la fouille a changé quelque chose (<see cref="ForgetNearest"/>).
        /// </summary>
        private ActionTarget? Nearest
        {
            get
            {
                long tick = World.Zone.Engine.CurrentTick;
                if (!ReferenceEquals(_nearest.World, World) || _nearest.Tick != tick) _nearest = (World, tick, NearestAction);
                return _nearest.Target;
            }
        }

        private (WorldSession? World, long Tick, ActionTarget? Target) _nearest;

        /// <summary>La touche d'action a changé quelque chose : le choix et les lignes de l'exploration sont à refaire.</summary>
        private void ForgetNearest()
        {
            _nearest = default;
            _explorationLines = default;
            _talk = default;
        }
    }
}
