using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using EdS.Runtime;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace EdS.Game
{
    /// <summary>
    /// V3.05 (3e partie) : zone suivante préparée en approchant d'une porte (essai des portes du jeu construit du 6 décembre 2026 : 2,4 à
    /// 9,6 s pour revenir dans les Vallons ou entrer dans l'Envers, surtout l'attente du sol d'un coin pas encore visité). Quand le
    /// personnage est à moins de <see cref="ApproachMeters"/> m d'une porte vers une grande aire (Vallons, Envers), la carte d'arrivée est
    /// faite (<see cref="AdventureSession.ArrivalMap"/>, sur le fil du jeu), son relief, son Bourg et ses champs sur un fil de calcul
    /// (<see cref="MapWarmup"/>), puis son sol, relu du disque ou calculé, sur un autre (<see cref="SpaceView.PrepareGround"/>) et gardé en
    /// mémoire : la porte passée, le décor le reprend au lieu de l'attendre. Rien ne change dans la partie ; une préparation qui ne sert pas
    /// (porte non passée, carte un peu différente à l'arrivée) est simplement perdue.
    /// </summary>
    public sealed class ArrivalPrep
    {
        /// <summary>Distance à une porte (m) à partir de laquelle la zone derrière se prépare.</summary>
        public const double ApproachMeters = 30;

        /// <summary>Intervalle entre deux recherches de la porte la plus proche (s).</summary>
        private const float LookSeconds = 0.5f;

        private float _nextLook;
        private string _zone;
        private int _session = -1;
        private readonly HashSet<string> _tried = new HashSet<string>(StringComparer.Ordinal);

        private string _door;
        private string _startZone;
        private int _startSession = -1;
        private Stopwatch _clock;
        private AdventureMap _map;
        private Task<MapWarmup.Prepared> _warm;
        private StyleWorld.GroundPrep _ground;
        private MapWarmup.Prepared _prepared;

        /// <summary>Dernière porte préparée (ou en préparation), ou null.</summary>
        public string Door => _door;

        /// <summary>La préparation de <see cref="Door"/> est-elle finie (prête, inutile ou en échec) ?</summary>
        public bool Finished { get; private set; }

        /// <summary>Durée de la dernière préparation finie (s), et ce qu'elle a donné (journal, essai des portes).</summary>
        public double Seconds { get; private set; }
        public string Outcome { get; private set; }

        /// <summary>Temps passé sur le fil du jeu pour la carte d'arrivée de la dernière préparation (ms).</summary>
        public double MapMs { get; private set; }

        /// <summary>
        /// Une image : avance la préparation en cours ; deux fois par seconde, hors <paramref name="busy"/> (changement de zone, écran de
        /// chargement, combat), prépare la porte la plus proche si elle ne l'a pas encore été dans cette session.
        /// </summary>
        public void Tick(AdventureSession adventure, IReadOnlyList<MapWarmup.Prepared> known, bool busy)
        {
            Advance();
            if (adventure == null) return;
            if (_zone != adventure.CurrentZone || _session != adventure.Opened)
            {
                // Nouvelle zone ou nouvelle session : ses portes se préparent de nouveau (une préparation en cours continue).
                _zone = adventure.CurrentZone;
                _session = adventure.Opened;
                _tried.Clear();
            }
            if (busy || Time.unscaledTime < _nextLook) return;
            _nextLook = Time.unscaledTime + LookSeconds;
            string near = NearestDoor(adventure, ApproachMeters);
            // Relecture indépendante de la PR #324 : une préparation à la fois (la précédente finit d'abord).
            if (near != null && (_door == null || Finished) && _tried.Add(near)) Start(adventure, near, known);
        }

        /// <summary>
        /// Essai des portes : prépare <paramref name="door"/> si ce n'est pas déjà fait et dit si c'est fini (prête, inutile ou en échec).
        /// </summary>
        public bool ReadyFor(AdventureSession adventure, string door, IReadOnlyList<MapWarmup.Prepared> known)
        {
            if (_door != door || _startZone != adventure.CurrentZone || _startSession != adventure.Opened)
            {
                _tried.Add(door);
                Start(adventure, door, known);
            }
            Advance();
            return Finished;
        }

        /// <summary>Relief, Bourg et champs de la carte d'arrivée préparés (une seule fois), à garder avec les cartes connues ; sinon null.</summary>
        public MapWarmup.Prepared TakePrepared()
        {
            MapWarmup.Prepared prepared = _prepared;
            _prepared = null;
            return prepared;
        }

        /// <summary>Oublie tout (aventure quittée) : une préparation en cours est abandonnée.</summary>
        public void Forget()
        {
            _zone = null;
            _session = -1;
            _tried.Clear();
            _ground?.Abandon();
            _door = null;
            _startZone = null;
            _startSession = -1;
            _map = null;
            _warm = null;
            _ground = null;
            _prepared = null;
            Finished = false;
        }

        private void Start(AdventureSession adventure, string door, IReadOnlyList<MapWarmup.Prepared> known)
        {
            _door = door;
            _startZone = adventure.CurrentZone;
            _startSession = adventure.Opened;
            _clock = Stopwatch.StartNew();
            _warm = null;
            _ground?.Abandon();
            _ground = null;
            _prepared = null;
            Finished = false;
            AdventureMap map;
            try
            {
                map = adventure.ArrivalMap(door);
            }
            catch (Exception e)
            {
                Debug.LogWarning("Porte approchée : " + door + " : carte d'arrivée en échec (" + e.Message + ")");
                map = null;
            }
            MapMs = _clock.Elapsed.TotalMilliseconds;
            FrameProbe.Lap("porte approchée : carte d'arrivée");
            if (map == null)
            {
                End("rien à préparer");
                return;
            }
            _map = map;
            MapWarmup.Prepared[] earlier = known != null ? known.ToArray() : Array.Empty<MapWarmup.Prepared>();
            _warm = Task.Run(() => MapWarmup.Prepare(map, earlier));
        }

        private void Advance()
        {
            if (_warm != null && _warm.IsCompleted)
            {
                Task<MapWarmup.Prepared> warm = _warm;
                _warm = null;
                if (warm.Status != TaskStatus.RanToCompletion)
                {
                    End("carte en échec (" + warm.Exception?.GetBaseException().Message + ")");
                    return;
                }
                _prepared = warm.Result;
                // Le sol se prépare sur le fil du jeu (taches, routes, rivières de la carte) puis se calcule sur un fil de calcul.
                try
                {
                    _ground = SpaceView.PrepareGround(_map, _prepared.Relief);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    End("sol en échec");
                    return;
                }
                FrameProbe.Lap("porte approchée : sol demandé");
                if (_ground == null) End("sol déjà prêt");
            }
            if (_ground != null && _ground.Done)
            {
                StyleWorld.GroundPrep ground = _ground;
                _ground = null;
                bool kept = ground.Keep();
                End(!kept ? "sol en échec" : ground.FromDisk ? "sol relu du disque" : "sol calculé");
            }
        }

        private void End(string outcome)
        {
            _map = null;
            Finished = true;
            Outcome = outcome;
            Seconds = _clock != null ? _clock.Elapsed.TotalSeconds : 0;
            Debug.Log("Porte approchée : " + _door + " : " + outcome + " en " + Seconds.ToString("0.0") + " s (carte d'arrivée "
                + MapMs.ToString("0") + " ms sur le fil du jeu)");
        }

        /// <summary>Porte de la zone en cours la plus proche du personnage, à moins de <paramref name="meters"/> m, ou null.</summary>
        private static string NearestDoor(AdventureSession adventure, double meters)
        {
            if (!adventure.TryPlayerPosition(out double x, out double z)) return null;
            string best = null;
            double bestSquared = meters * meters;
            foreach (WorldMarker door in adventure.Doors())
            {
                double dx = door.X - x, dz = door.Z - z, squared = dx * dx + dz * dz;
                if (squared > bestSquared) continue;
                bestSquared = squared;
                best = door.Id;
            }
            return best;
        }
    }
}
