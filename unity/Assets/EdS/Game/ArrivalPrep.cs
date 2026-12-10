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
    /// (<see cref="MapWarmup"/>), puis son sol et son herbe, relus du disque ou calculés, sur d'autres (<see cref="SpaceView.PrepareGround"/>,
    /// <see cref="SpaceView.PrepareGrass"/>) et gardés en mémoire : la porte passée, le décor le reprend au lieu de l'attendre. Rien ne change dans la partie ; une préparation qui ne sert pas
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
        private StyleGrass.GrassPrep _grass;
        private string _groundOutcome;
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
            // V3.13 (défaut 1 de l'essai joué du 9 décembre 2026, soir : 12,8 s d'écran de chargement au voyage qui suivait la pose de la
            // ferrure) : un passage ouvert pendant la session change la carte de la suivante : son sol et son herbe se préparent d'avance,
            // une fois, sans porte proche.
            // Revue Codex de la PR #343 (2e tour) : une préparation par ensemble de passages (un autre passage ouvert la refait).
            if (door == null && near == null && !busy && adventure.PassageAwaitsHalt)
                door = _approach.Choose(adventure.CurrentZone, adventure.Opened, HaltKey + " " + string.Join(",", adventure.PassagesAwaitingHalt), false);
            // Revue Codex de la PR #327 : sans porte proche, chaque fenêtre voisine à portée, la plus proche d'abord (une déjà préparée
            // laisse sa place à la suivante : en longeant un bord, celle vers laquelle on marche vient aussi).
            if (door == null && near == null && !busy)
                foreach (string window in NextWindows(adventure))
                {
                    door = _approach.Choose(adventure.CurrentZone, adventure.Opened, window, false);
                    if (door != null || _approach.Pending) break;
                }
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
            _readyWindow = null;
        }

        private void Drop()
        {
            _ground?.Abandon();
            _ground = null;
            _grass?.Abandon();
            _grass = null;
            _groundOutcome = null;
            _map = null;
            _warm = null;
            _prepared = null;
        }

        private void Start(AdventureSession adventure, string door, IReadOnlyList<MapWarmup.Prepared> known)
        {
            Drop();
            _clock = Stopwatch.StartNew();
            _mapZone = adventure.CurrentZone;   // revue Codex de la PR #328 : la zone et la session de la carte préparée
            _mapOpened = adventure.Opened;
            _mapCenter = null;
            AdventureMap map;
            try
            {
                // V3.05 (6e partie) : « fenêtre sXX_YY » : la fenêtre voisine de l'aire, vers laquelle le personnage marche.
                bool window = door.StartsWith(WindowPrefix, StringComparison.Ordinal);
                bool halt = door.StartsWith(HaltKey, StringComparison.Ordinal);
                map = halt ? adventure.HaltMap()   // V3.13 : la prochaine session, au dernier point sûr
                    : window ? adventure.WindowMap(door.Substring(WindowPrefix.Length)) : adventure.ArrivalMap(door);
                // V3.05 (8e partie) (relecture indépendante de la PR #329) : derrière une porte, les cases du sol se préparent autour de
                // l'arrivée (autour du personnage pour une fenêtre voisine).
                if (!window && map != null && adventure.ArrivalPoint(door) is (double X, double Z) at) _mapCenter = new Vector2((float)at.X, (float)at.Z);
                // V3.13 (relecture indépendante) : la halte suivante, autour du dernier point sûr (là où elle s'ouvrira).
                if (halt && map != null && adventure.HaltPoint() is (double, double) point) _mapCenter = new Vector2((float)point.Item1, (float)point.Item2);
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
                // Le sol et l'herbe se préparent sur le fil du jeu (taches, routes, rivières, champs, place pavée de la carte) puis se
                // calculent sur des fils de calcul.
                try
                {
                    _ground = SpaceView.PrepareGround(_map, _prepared.Relief);
                    _grass = SpaceView.PrepareGrass(_map, _prepared.Relief);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    _ground?.Abandon();
                    _ground = null;
                    _grass?.Abandon();
                    _grass = null;
                    End("sol ou herbe en échec");
                    return;
                }
                FrameProbe.Lap("porte approchée : sol et herbe demandés");
                _groundOutcome = _ground == null ? "sol déjà prêt" : null;
                if (_ground == null && _grass == null)
                {
                    End("sol et herbe déjà prêts");
                    return;
                }
            }
            if (_ground != null && _ground.Done)
            {
                StyleWorld.GroundPrep ground = _ground;
                _ground = null;
                bool kept = ground.Keep();
                _groundOutcome = !kept ? "sol en échec" : ground.FromDisk ? "sol relu du disque" : "sol calculé";
            }
            if (_grass != null && _grass.Done && _ground == null && _groundOutcome != null)
            {
                StyleGrass.GrassPrep grass = _grass;
                _grass = null;
                bool kept = grass.Keep();
                End(_groundOutcome + ", " + (!kept ? "herbe en échec" : grass.FromDisk ? "herbe relue du disque" : "herbe calculée"));
            }
            else if (_grass == null && _ground == null && _groundOutcome != null) End(_groundOutcome + ", herbe déjà prête");
        }

        /// <summary>
        /// V3.05 (7e partie) : la carte de la dernière fenêtre voisine préparée (sol et herbe prêts), une seule fois, pour en construire le
        /// décor caché ; sinon null.
        /// </summary>
        /// <remarks>
        /// Revue Codex de la PR #328 : une fenêtre prête n'est rendue que dans la zone et la session où elle a été préparée (une préparation
        /// finie pendant ou après un changement de zone est jetée) ; une préparation suivante commencée à la même image ne l'efface pas.
        /// </remarks>
        public AdventureMap TakeReadyWindow(AdventureSession adventure, out Vector2? center)
        {
            AdventureMap map = _readyWindow;
            center = _readyCenter;
            _readyWindow = null;
            _readyCenter = null;
            if (map == null || adventure == null || adventure.CurrentZone != _readyZone || adventure.Opened != _readyOpened)
            {
                center = null;
                return null;
            }
            return map;
        }

        private AdventureMap _readyWindow;

        /// <summary>V3.05 (8e partie) : centre (mètres) des cases du sol de la préparation prête ou en cours ; null : autour du personnage.</summary>
        private Vector2? _readyCenter, _mapCenter;

        /// <summary>V3.05 (8e partie) : une fenêtre ou une arrivée prête attend d'être prise (essai des portes : attendre son décor caché).</summary>
        public bool WindowPending => _readyWindow != null;

        private string _readyZone, _mapZone;
        private int _readyOpened, _mapOpened;

        private void End(string outcome)
        {
            // V3.05 (8e partie) (portes sans écran) : le dehors ou le dessous derrière une porte (pas une pièce) aussi : son décor se
            // construit caché pendant l'approche, comme celui d'une fenêtre voisine.
            if (_map != null && Door != null && !outcome.Contains("échec")
                && (Door.StartsWith(WindowPrefix, StringComparison.Ordinal) || !_map.Indoor))
            {
                _readyWindow = _map;
                _readyCenter = _mapCenter;
                _readyZone = _mapZone;
                _readyOpened = _mapOpened;
            }
            _map = null;
            _groundOutcome = null;
            _approach.End();
            Outcome = outcome;
            Seconds = _clock != null ? _clock.Elapsed.TotalSeconds : 0;
            Debug.Log("Porte approchée : " + Door + " : " + outcome + " en " + Seconds.ToString("0.0") + " s (carte d'arrivée "
                + MapMs.ToString("0") + " ms sur le fil du jeu)");
        }

        /// <summary>V3.05 (6e partie) : préfixe des fenêtres voisines préparées (à la place d'un nom de porte).</summary>
        public const string WindowPrefix = "fenêtre ";

        /// <summary>
        /// V3.13 : la prochaine session préparée (après l'ouverture d'un passage), à la place d'un nom de porte, suivie des passages qui
        /// l'attendent.
        /// </summary>
        public const string HaltKey = "halte suivante";

        /// <summary>
        /// V3.05 (6e partie) (essai du 6 décembre 2026 : 5 s d'une seule image en marchant d'un secteur à l'autre) : les fenêtres voisines de
        /// l'aire où le personnage entrerait en faisant encore au plus <see cref="DoorApproach.ApproachMeters"/> m (au-delà de la marge gardée,
        /// <see cref="AdventureMap.WindowKeepMeters"/>) dans une des huit directions, la plus proche d'abord ; vide loin de tout bord ou hors
        /// d'une grande aire.
        /// </summary>
        private static List<string> NextWindows(AdventureSession adventure)
        {
            var found = new List<string>();
            string current = adventure.MapSector;
            if (current == null || !adventure.TryPlayerPosition(out double x, out double z)) return found;
            // De près à loin : la fenêtre dont le bord est le plus proche vient d'abord ; huit directions à chaque pas.
            for (double reach = 10; reach <= AdventureMap.WindowKeepMeters + DoorApproach.ApproachMeters; reach += 10)
                for (int i = 0; i < 8; i++)
                {
                    double angle = i * Math.PI / 4;
                    string sector = adventure.WindowSectorAt(x + reach * Math.Cos(angle), z + reach * Math.Sin(angle));
                    if (sector != null && sector != current && !found.Contains(WindowPrefix + sector)) found.Add(WindowPrefix + sector);
                }
            return found;
        }

        /// <summary>Porte de la zone en cours la plus proche du personnage, à moins de <see cref="DoorApproach.ApproachMeters"/> m, ou null.</summary>
        /// <summary>
        /// Porte la plus proche à moins de <see cref="DoorApproach.ApproachMeters"/> m, parmi celles qui ont quelque chose à préparer.
        /// V3.14.2 (essai joué du 10 décembre 2026) : une pièce (la forge, l'intérieur du moulin, à 14 et 16 m de la place du village)
        /// comptait comme porte proche : au village, la halte suivante (passage ouvert, V3.13) et les fenêtres voisines ne se préparaient
        /// jamais, et approcher une pièce jetait une préparation déjà faite.
        /// </summary>
        private static string NearestDoor(AdventureSession adventure)
        {
            if (!adventure.TryPlayerPosition(out double x, out double z)) return null;
            return DoorApproach.Nearest(adventure.Doors().Where(d => adventure.DoorPrepares(d.Id)).Select(d => (d.Id, d.X, d.Z)), x, z,
                DoorApproach.ApproachMeters);
        }
    }
}
