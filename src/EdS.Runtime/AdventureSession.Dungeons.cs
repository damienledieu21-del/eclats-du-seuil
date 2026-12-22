using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Dungeons;
using EdS.Data.Saves;
using EdS.Data.Zones;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>V3.21 : état du sceau de l'Érance d'un donjon, pour l'affichage.</summary>
    public enum SealState
    {
        /// <summary>Le dernier chef n'a jamais été vaincu : le sceau dort.</summary>
        Sleeping = 0,

        /// <summary>Le réveil peut s'éveiller (touche d'action).</summary>
        Ready,

        /// <summary>Le réveil est en cours (rang affiché).</summary>
        Awake,

        /// <summary>Un réveil vaincu trop récent : le sceau se recharge.</summary>
        Resting,
    }

    /// <summary>V3.21 : le sceau de l'Érance de la zone de la partie, tel qu'il est maintenant.</summary>
    public sealed class SealView
    {
        public string Dungeon { get; }
        public string Name { get; }
        public double X { get; }
        public double Z { get; }
        public SealState State { get; }

        /// <summary>Rang du réveil en cours (<see cref="SealState.Awake"/>), ou du prochain.</summary>
        public int Rank { get; }

        public SealView(string dungeon, string name, double x, double z, SealState state, int rank)
        {
            Dungeon = dungeon;
            Name = name;
            X = x;
            Z = z;
            State = state;
            Rank = rank;
        }
    }

    /// <summary>
    /// V3.21 (donjons au max) : pièges, portes fermées et réveil renforcé dans l'aventure : touche d'action (désarmer, tirer un levier,
    /// éveiller ou apaiser l'Érance), indications et ligne d'état, annonces, sessions renforcées. Les pièges désarmés le restent tant que
    /// l'aventure est ouverte (hors sauvegarde) ; un réveil éveillé rouvre la session au point sûr, renforcée.
    /// </summary>
    public sealed partial class AdventureSession
    {
        private readonly DungeonBook? _dungeonBook;
        private readonly HashSet<string> _disarmed = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>V3.24.4 : tick du monde du désarmement de chaque piège (« Pièges réveillés »), partagé avec les sessions comme <see cref="_disarmed"/>.</summary>
        private readonly Dictionary<string, long> _disarmedAt = new Dictionary<string, long>(StringComparer.Ordinal);

        /// <summary>V3.21 : le catalogue des donjons (null : aucun).</summary>
        public DungeonBook? Dungeons => _dungeonBook;

        /// <summary>
        /// V3.21 : force du réveil renforcé pour une session de <paramref name="zone"/> d'après <paramref name="character"/> (100 : aucun
        /// réveil en cours dans son donjon).
        /// </summary>
        public static int ErancePercent(DungeonBook? book, string zone, SavedCharacter? character)
        {
            if (book is null || character is null || !(book.DungeonOfZone(zone) is Dungeon d)) return 100;
            return character.Erance.Of(d.Id)?.Active is int rank ? book.Erance.PercentOf(rank) : 100;
        }

        /// <summary>
        /// V3.21 : <paramref name="zone"/> renforcée par un réveil en cours (V3.24.4 : ou par une course héroïque, « Ennemis enragés » sur les
        /// dégâts) et prête pour ses pièges (trêves).
        /// </summary>
        private ZoneDefinition Dungeoned(ZoneDefinition zone, WorldSave save)
        {
            if (_dungeonBook is null) return zone;
            (long health, long damage) = DungeonPercents(_dungeonBook, zone.Id, save.Character);
            return DungeonValidator.Trapped(health > 100 || damage > 100 ? zone.Awakened(health, damage) : zone, _dungeonBook);
        }

        private void UseDungeonBook(WorldSession world) =>
            world.UseDungeons(_dungeonBook, _disarmed, world.Definition is ZoneDefinition z ? ErancePercent(_dungeonBook, z.Id, world.Character) : 100, _disarmedAt);

        /// <summary>Les pièges de la zone (armés ou non, remarqués ou non).</summary>
        public IReadOnlyList<TrapState> Traps => World.Traps;

        /// <summary>Piège armé dont le mécanisme ou le levier est à portée (pour le désarmer), le plus proche ; ou null.</summary>
        public TrapState? TrapInReach
        {
            get
            {
                if (_dungeonBook is null || World.IsDefeated || !(Me is GroundVector p)) return null;
                TrapState? best = null;
                long bestD = long.MaxValue;
                Fixed reach = checked(WorldSession.DungeonReach + WorldSession.CharacterRadius);
                foreach (TrapState t in World.Traps)
                {
                    if (!t.Armed || !Within(p, t.Trap.Disarm.Position, reach)) continue;
                    long d = Distance2(p, t.Trap.Disarm.Position);
                    if (d < bestD) { best = t; bestD = d; }
                }
                return best;
            }
        }

        /// <summary>Le sceau de l'Érance de la zone, s'il y est, avec son état ; ou null.</summary>
        public SealView? Seal
        {
            get
            {
                if (!(World.Dungeon is Dungeon d) || World.Definition?.Id != d.SealZone || _dungeonBook is null) return null;
                SavedEranceEntry? e = World.EranceOf(d);
                SealState state = !World.ChiefBeaten(d) ? SealState.Sleeping
                    : e?.Active != null ? SealState.Awake
                    : World.WorldDay < World.EranceReadyDay(d) ? SealState.Resting : SealState.Ready;
                int rank = e?.Active ?? _dungeonBook.Erance.RankAfter(e?.Wins ?? 0);
                return new SealView(d.Id, Text(d.Name), d.Seal.X.Raw / 10000.0, d.Seal.Z.Raw / 10000.0, state, rank);
            }
        }

        /// <summary>V3.21 : marques des donjons à dessiner autour de (<paramref name="x"/>, <paramref name="z"/>) (pièges, mécanismes, leviers, sceau).</summary>
        public IReadOnlyList<DungeonMark> DungeonMarks(double x, double z) =>
            _dungeonBook is null ? Array.Empty<DungeonMark>() : DungeonLooks.Marks(World.Traps, Seal, x, z, HeroicStone);   // V3.24.4 : la pierre de l'Héroïque

        /// <summary>Rang du réveil renforcé de la session (0 : aucun).</summary>
        public int EranceRank => World.Dungeon is Dungeon d ? World.EranceRankOf(d) : 0;

        /// <summary>
        /// La touche d'action va aux donjons (mécanisme, levier, sceau, pierre de l'Héroïque) : c'est ce qu'il y a de plus proche
        /// (<see cref="NearestAction"/> ; essai du 21 décembre 2026 : un élément d'énigme plus près passe avant).
        /// </summary>
        public bool DungeonInReach => NearestAction?.IsDiscovery == false;

        /// <summary>Indication de la touche d'action pour les donjons, ou null.</summary>
        public string? DungeonHint
        {
            get
            {
                ActionTarget? target = Nearest;
                if (target?.Subject is TrapState t)
                    return string.Format(Text(t.Trap.Disarm.Kind == DisarmKind.Lever ? "text.ui.v321.trap.lever_hint" : "text.ui.v321.trap.disarm_hint"), Text(t.Trap.Disarm.Name));
                if (target?.Kind == ActionKind.HeroicStone) return HeroicHint;   // V3.24.4 : lancer ou abandonner une course héroïque
                if (target?.Kind == ActionKind.Seal && Seal is SealView s)
                    return s.State switch
                    {
                        SealState.Ready => string.Format(Text("text.ui.v321.seal.awaken_hint"), s.Rank),
                        SealState.Awake => string.Format(Text("text.ui.v321.seal.calm_hint"), s.Rank),
                        SealState.Resting => Text("text.ui.v321.seal.resting_hint"),
                        _ => Text("text.ui.v321.seal.sleeping_hint"),
                    };
                return null;
            }
        }

        /// <summary>
        /// Ligne d'état des donjons : le réveil en cours (« Érance · rang 2 : créatures et chefs à 170 % »), ou l'indice d'un piège armé et
        /// remarqué tout près ; null sinon.
        /// </summary>
        public string? DungeonStatus
        {
            get
            {
                if (_dungeonBook is null || World.IsDefeated) return null;
                if (Me is GroundVector p)
                    foreach (TrapState t in World.Traps)
                        if (t.Armed && t.Noticed && Within(p, t.Trap.Position, World.TrapNotice(t.Trap))) return Text(t.Trap.Clue);   // V3.24.4 : « Noir complet »
                if (EranceRank > 0) return string.Format(Text("text.ui.v321.erance.status"), EranceRank, World.ErancePercent);
                return null;
            }
        }

        /// <summary>
        /// La touche d'action dans un donjon, sur ce qui est le plus proche (<see cref="NearestAction"/>, comme l'indication) : désarmer le
        /// piège, lancer ou abandonner une course à la pierre, éveiller ou apaiser l'Érance au sceau.
        /// </summary>
        public bool InteractDungeon()
        {
            ForgetNearest();
            ActionTarget? target = NearestAction;
            if (target?.Subject is TrapState t)
            {
                DungeonRefusal r = World.Disarm(t.Trap.Id);
                if (r == DungeonRefusal.InCombat) Say("text.ui.v321.trap.in_combat");
                else if (r != DungeonRefusal.None) Say("text.ui.v321.trap.cannot");
                else _dirty = true;
                return r == DungeonRefusal.None;
            }
            if (target?.Kind == ActionKind.HeroicStone) return InteractHeroic((Dungeon)target.Subject);   // V3.24.4 : la pierre de l'Héroïque
            if (target?.Kind != ActionKind.Seal || !(target.Subject is Dungeon d)) return false;
            if (World.EranceRankOf(d) > 0)
            {
                DungeonRefusal calm = World.Calm();
                if (calm == DungeonRefusal.InCombat) Say("text.ui.v321.seal.in_combat");
                if (calm != DungeonRefusal.None) return false;
                ReopenRenewed("text.ui.v321.erance.calmed", Text(d.Name));
                return true;
            }
            DungeonRefusal awake = World.Awaken();
            switch (awake)
            {
                case DungeonRefusal.None:
                    ReopenRenewed("text.ui.v321.erance.awakened", Text(d.Name), World.EranceRankOf(d));
                    return true;
                case DungeonRefusal.ChiefStanding: Say("text.ui.v321.seal.sleeping", Text(d.Name)); break;
                case DungeonRefusal.TooSoon: Say("text.ui.v321.seal.resting", World.EranceReadyDay(d) - World.WorldDay); break;
                case DungeonRefusal.InCombat: Say("text.ui.v321.seal.in_combat"); break;
                case DungeonRefusal.OtherMode: Say("text.ui.v3244.seal.other_mode", Text(d.Name)); break;   // V3.24.4 : une course héroïque est en cours
                default: Say("text.ui.v321.seal.cannot"); break;
            }
            return false;
        }

        /// <summary>Sauvegarde, puis rouvre la session au dernier point sûr (le réveil vaut pour elle), avec un message.</summary>
        private void ReopenRenewed(string message, params object[] args)
        {
            WorldSave save = World.Save();
            Write(save);
            (string? at, GroundVector? place) = WorldSession.SafeArrival(save, _zone, _progression, World.LastSafePoint, ZoneId, _arrivalRings, ClosedAt(save, _zone));
            Open(save, at, null, place);
            Say(message, args);
        }

        /// <summary>Annonce d'un donjon (au tick où la session la publie).</summary>
        private void DungeonNoticeSaid(DungeonNotice n)
        {
            if (HeroicNoticeSaid(n)) return;   // V3.24.4 : annonces de l'Héroïque
            switch (n.Kind)
            {
                case DungeonNoticeKind.TrapNoticed: if (n.Text != null) Say("text.ui.v321.trap.noticed", Text(n.Text)); break;
                case DungeonNoticeKind.TrapDisarmed: if (n.Text != null) Say("text.ui.v321.trap.disarmed", Text(n.Text)); break;
                case DungeonNoticeKind.TideRose: Say("text.ui.v321.tide.rose"); break;
                case DungeonNoticeKind.TideFell: Say("text.ui.v321.tide.fell"); break;
                case DungeonNoticeKind.EranceWon:
                    _dirty = true;
                    Say("text.ui.v321.erance.won", n.Text is string w ? Text(w) : n.Id, n.Rank);
                    break;
                case DungeonNoticeKind.EranceRewardBlocked: Say("text.ui.v321.erance.blocked"); break;
            }
        }
    }
}
