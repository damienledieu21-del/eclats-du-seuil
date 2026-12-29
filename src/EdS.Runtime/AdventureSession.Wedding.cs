using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Story;
using EdS.Domain.Space;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>V3.25.5 : la noce telle que l'affichage la montre (<see cref="WeddingLooks"/>). Lecture seule de l'histoire et du monde.</summary>
    public sealed partial class AdventureSession
    {
        private WeddingScene? _weddingScene;
        private (Narrative? Story, long Revision, bool Here, string? Npc, string? Node) _weddingOf;

        /// <summary>
        /// La noce à montrer maintenant, ou null : seulement le jour retenu, de 10 h à minuit, dehors, dans la zone de l'histoire, hors Nuit Rouge et hors
        /// souvenir. Recalculée de l'histoire (jamais retenue) : le lendemain, un jour remis ou une partie rechargée ailleurs n'en gardent rien. La même
        /// référence tant que rien ne change.
        /// </summary>
        public WeddingScene? WeddingNow
        {
            get
            {
                // Lu plusieurs fois par image : d'abord la fête d'occasion du jour (jugée une fois par jour du monde), presque toujours absente.
                Narrative? n = World.Narrative;
                if (n is null || World.OccasionToday?.Id != WeddingLooks.Feast || !World.InStoryZone || InEnvers || Indoors || World.Festival is null || World.RedNightHere || WeddingScreened())
                {
                    _weddingScene = null;
                    _weddingOf = default;
                    return null;
                }
                string? npc = n.OpenNpc, node = npc == WeddingLooks.Priest ? n.OpenNode : null;
                var of = (n, n.Revision, true, npc, node);
                if (_weddingScene != null && _weddingOf.Equals(of)) return _weddingScene;
                _weddingOf = of;
                WeddingMoment moment = WeddingLooks.MomentOf(n.Knows(WeddingLooks.Married), node);
                return _weddingScene = new WeddingScene(moment, node ?? string.Empty, n.Knows, n.IsDone(WeddingLooks.BellQuest), npc == WeddingLooks.Baker);
            }
        }

        private IReadOnlyList<FilmWall>? _filmWalls;
        private bool _filmBell;

        /// <summary>
        /// V3.25.7 : ce qui peut cacher un visage à la caméra de la cérémonie : bâtiments, puits et étals du Bourg près du parvis, panneau de la chronique et
        /// décor des noces. Calculé une fois.
        /// </summary>
        public IReadOnlyList<FilmWall> WeddingWalls(bool bell)
        {
            if (_filmWalls != null && _filmBell == bell) return _filmWalls;
            var more = new List<FilmWall>();
            const double reach = 32;
            foreach (MapObstacle o in WeddingObstacles())
                if (o.Points.Any(p => Math.Abs(p.X - WeddingLooks.ArchX) < reach && Math.Abs(p.Z - WeddingLooks.ArchZ) < reach))
                    more.Add(new FilmWall(o.Id, o.Points, o.Id.StartsWith("etal", StringComparison.Ordinal) ? 2.6 : o.Id == "puits" ? 2.6 : 8));
            void Box(string id, GroundVector at, GroundVector facing, double deep, double wide, double height)
            {
                double x = Meters(at.X), z = Meters(at.Z), fx = Meters(facing.X), fz = Meters(facing.Z);
                (double X, double Z) P(double f, double s) => (x + fx * f - fz * s, z + fz * f + fx * s);
                more.Add(new FilmWall(id, new[] { P(-deep, -wide), P(deep, -wide), P(deep, wide), P(-deep, wide) }, height));
            }
            if (StallsBook != null) foreach (EdS.Data.Stalls.ArtisanStall s in StallsBook.Stalls) Box("etal_" + s.Id, s.At, s.Facing, 1.05, 1.5, 2.9);
            if (ChronicleBook != null) Box("panneau_chronique", ChronicleBook.Board.At, ChronicleBook.Board.Facing, 0.28, 1.1, 2.25);
            _filmBell = bell;
            return _filmWalls = WeddingFilm.Scenery(bell, more);
        }

        private readonly struct MapObstacle
        {
            public MapObstacle(string id, IReadOnlyList<(double X, double Z)> points)
            {
                Id = id;
                Points = points;
            }

            public readonly string Id;
            public readonly IReadOnlyList<(double X, double Z)> Points;
        }

        private IEnumerable<MapObstacle> WeddingObstacles() =>
            RegionMap is null ? Array.Empty<MapObstacle>() : RegionMap.Whole.Obstacles.Select(o => new MapObstacle(o.Id, o.Points.Select(p => (Meters(p.X), Meters(p.Z))).ToList()));

        private (object? Zone, bool Scene) _weddingZone;

        /// <summary>Un souvenir se joue dans cette zone (cherché une fois par zone).</summary>
        private bool WeddingScreened()
        {
            if (!ReferenceEquals(_weddingZone.Zone, _zone)) _weddingZone = (_zone, InScene);
            return _weddingZone.Scene;
        }

        private Narrative? _weddingKnower;
        private Func<string, bool>? _weddingKnows, _weddingKnew;

        /// <summary>Pose de l'invité <paramref name="npc"/> dont le corps est montré en <paramref name="shownX"/> ; null : pas d'invité ici (absent, avec la troupe, pas de noce).</summary>
        public WeddingPose? WeddingPoseOf(string npc, double shownX)
        {
            if (!(WeddingNow is WeddingScene scene) || !(World.Festival is Festival feast) || !(World.Narrative is Narrative n) || !_story.HasNpc(npc) || feast.Guest(npc) is null) return null;
            Npc who = _story.Npc(npc);
            if (World.NpcWithTroop(who) || !World.NpcHere(who) || World.NpcBehindDoor(who)) return null;
            EdS.Domain.Space.GroundVector at = World.NpcPosition(who);
            if (!ReferenceEquals(_weddingKnower, n))
            {
                _weddingKnower = n;   // deux fonctions gardées : cette pose se relit à chaque image pour le cortège
                _weddingKnows = n.Knows;
                _weddingKnew = f => f != WeddingLooks.Married && n.Knows(f);
            }
            if (!(feast.Guest(npc, _weddingKnows!) is FestivalGuest now)) return null;
            FestivalGuest held = feast.Guest(npc, _weddingKnew!) ?? now;
            // Celui qui parle au héros garde sa place d'avant jusqu'à la fin du dialogue (frère Anselme) ; retenu ailleurs : sa place du monde, sans mise en scène.
            if (!now.Position.Equals(at) && !held.Position.Equals(at)) return null;
            return WeddingLooks.PoseOf(scene, npc, now.Activity, Meters(at.X), Meters(at.Z), Meters(held.Position.X), Meters(held.Position.Z), shownX);
        }
    }
}
