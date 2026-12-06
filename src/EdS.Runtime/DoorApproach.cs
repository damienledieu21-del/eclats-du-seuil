using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.05 (3e partie) : quand préparer la zone derrière une porte (l'affichage, <c>ArrivalPrep</c>, fait la préparation). Une porte à
    /// moins de <see cref="ApproachMeters"/> m se prépare une seule fois par session de zone ; une préparation à la fois (la suivante attend
    /// la fin de la précédente) ; rien pendant un changement de zone, un écran de chargement ou un combat. Une préparation en cours continue
    /// à travers un changement de zone (la porte passée, le décor la reprend) ; <see cref="Forget"/> l'abandonne (aventure quittée).
    /// </summary>
    public sealed class DoorApproach
    {
        /// <summary>Distance à une porte (m) à partir de laquelle la zone derrière se prépare.</summary>
        public const double ApproachMeters = 30;

        private string? _zone;
        private int _session = -1;
        private readonly HashSet<string> _tried = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Porte de la préparation en cours ou de la dernière, ou null.</summary>
        public string? Door { get; private set; }

        /// <summary>Zone et session où la préparation de <see cref="Door"/> a commencé.</summary>
        public string? StartZone { get; private set; }
        public int StartSession { get; private set; } = -1;

        /// <summary>La préparation de <see cref="Door"/> est-elle finie ?</summary>
        public bool Finished { get; private set; }

        /// <summary>Une préparation est-elle en cours ?</summary>
        public bool Pending => Door != null && !Finished;

        /// <summary>
        /// Recherche (deux fois par seconde) : la porte à préparer maintenant, ou null. <paramref name="near"/> : la porte la plus proche à
        /// moins de <see cref="ApproachMeters"/> m (<see cref="Nearest"/>), ou null. Une nouvelle zone ou session fait oublier les portes déjà
        /// préparées (elles se préparent de nouveau) sans arrêter la préparation en cours.
        /// </summary>
        public string? Choose(string zone, int session, string? near, bool busy)
        {
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            if (_zone != zone || _session != session)
            {
                _zone = zone;
                _session = session;
                _tried.Clear();
            }
            if (busy || near is null || Pending || !_tried.Add(near)) return null;
            Begin(zone, session, near);
            return near;
        }

        /// <summary>
        /// Essai des portes : faut-il (re)commencer la préparation de <paramref name="door"/> (une autre porte, ou la même dans une autre zone
        /// ou session) ? Si oui, elle est commencée (la précédente est abandonnée).
        /// </summary>
        public bool Require(string zone, int session, string door)
        {
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            if (door is null) throw new ArgumentNullException(nameof(door));
            if (Door == door && StartZone == zone && StartSession == session) return false;
            _tried.Add(door);
            Begin(zone, session, door);
            return true;
        }

        /// <summary>La préparation en cours est finie (prête, inutile ou en échec).</summary>
        public void End()
        {
            if (Door != null) Finished = true;
        }

        /// <summary>Oublie tout (aventure quittée) ; vrai si une préparation en cours est abandonnée.</summary>
        public bool Forget()
        {
            bool abandoned = Pending;
            _zone = null;
            _session = -1;
            _tried.Clear();
            Door = null;
            StartZone = null;
            StartSession = -1;
            Finished = false;
            return abandoned;
        }

        private void Begin(string zone, int session, string door)
        {
            Door = door;
            StartZone = zone;
            StartSession = session;
            Finished = false;
        }

        /// <summary>Porte de <paramref name="doors"/> la plus proche de (<paramref name="x"/>, <paramref name="z"/>), à moins de <paramref name="meters"/> m (bornes comprises), ou null ; à égalité, la première.</summary>
        public static string? Nearest(IEnumerable<(string Id, double X, double Z)> doors, double x, double z, double meters)
        {
            if (doors is null) throw new ArgumentNullException(nameof(doors));
            string? best = null;
            double bestSquared = meters * meters;
            foreach ((string Id, double X, double Z) door in doors)
            {
                double dx = door.X - x, dz = door.Z - z, squared = dx * dx + dz * dz;
                if (squared > bestSquared || best != null && squared == bestSquared) continue;
                bestSquared = squared;
                best = door.Id;
            }
            return best;
        }
    }
}
