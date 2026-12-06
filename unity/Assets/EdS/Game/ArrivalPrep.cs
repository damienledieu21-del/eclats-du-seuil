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
    /// personnage est à moins de <see cref="DoorApproach.ApproachMeters"/> m d'une porte vers une grande aire (Vallons, Envers), la carte d'arrivée est
    /// faite (<see cref="AdventureSession.ArrivalMap"/>, sur le fil du jeu), son relief, son Bourg et ses champs sur un fil de calcul
    /// (<see cref="MapWarmup"/>), puis son sol, relu du disque ou calculé, sur un autre (<see cref="SpaceView.PrepareGround"/>) et gardé en
    /// mémoire : la porte passée, le décor le reprend au lieu de l'attendre. Rien ne change dans la partie ; une préparation qui ne sert pas
    /// (porte non passée, carte un peu différente à l'arrivée) est simplement perdue.
    /// </summary>
    public sealed class ArrivalPrep
    {
        /// <summary>Intervalle entre deux recherches de la porte la plus proche (s).</summary>
        private const float LookSeconds = 0.5f;

        private float _nextLook;
        private readonly DoorApproach _approach = new DoorApproach();
        private Stopwatch _clock;
        private AdventureMap _map;
        private Task<MapWarmup.Prepared> _warm;
        private StyleWorld.GroundPrep _ground;
        private MapWarmup.Prepared _prepared;

        /// <summary>Dernière porte préparée (ou en préparation), ou null.</summary>
        public string Door => _approach.Door;

        /// <summary>La préparation de <see cref="Door"/> est-elle finie (prête, inutile ou en échec) ?</summary>
        public bool Finished => _approach.Finished;

        /// <summary>Durée de la dernière préparation finie (s), et ce qu'elle a donné (journal, essai des portes).</summary>
        public double Seconds { get; private set; }
        public string Outcome { get; private set; }

        /// <summary>Temps passé sur le fil du jeu pour la carte d'arrivée de la dernière préparation (ms).</summary>
        public double MapMs { get; private set; }

        /// <summary>
        /// Une image : avance la préparation en cours ; deux fois par seconde, prépare la porte la plus proche si <see cref="DoorApproach"/>
        /// le veut (une fois par session, une à la fois, pas pendant <paramref name="busy"/> : changement de zone, écran de chargement, combat).
        /// </summary>
        public void Tick(AdventureSession adventure, IReadOnlyList<MapWarmup.Prepared> known, bool busy)
        {
            Advance();
            if (adventure == null || Time.unscaledTime < _nextLook) return;
            _nextLook = Time.unscaledTime + LookSeconds;
            string near = busy ? null : NearestDoor(adventure);
            string door = _approach.Choose(adventure.CurrentZone, adventure.Opened, near, busy);
            if (door != null) Start(adventure, door, known);
        }

        /// <summary>
        /// Essai des portes : prépare <paramref name="door"/> si ce n'est pas déjà fait et dit si c'est fini (prête, inutile ou en échec).
        /// </summary>
        public bool ReadyFor(AdventureSession adventure, string door, IReadOnlyList<MapWarmup.Prepared> known)
        {
            if (_approach.Require(adventure.CurrentZone, adventure.Opened, door)) Start(adventure, door, known);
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
            _approach.Forget();
            Drop();
        }

        private void Drop()
        {
            _ground?.Abandon();
            _ground = null;
            _map = null;
            _warm = null;
            _prepared = null;
        }

        private void Start(AdventureSession adventure, string door, IReadOnlyList<MapWarmup.Prepared> known)
        {
            Drop();
            _clock = Stopwatch.StartNew();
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
            _approach.End();
            Outcome = outcome;
            Seconds = _clock != null ? _clock.Elapsed.TotalSeconds : 0;
            Debug.Log("Porte approchée : " + Door + " : " + outcome + " en " + Seconds.ToString("0.0") + " s (carte d'arrivée "
                + MapMs.ToString("0") + " ms sur le fil du jeu)");
        }

        /// <summary>Porte de la zone en cours la plus proche du personnage, à moins de <see cref="DoorApproach.ApproachMeters"/> m, ou null.</summary>
        private static string NearestDoor(AdventureSession adventure)
        {
            if (!adventure.TryPlayerPosition(out double x, out double z)) return null;
            return DoorApproach.Nearest(adventure.Doors().Select(d => (d.Id, d.X, d.Z)), x, z, DoorApproach.ApproachMeters);
        }
    }
}
