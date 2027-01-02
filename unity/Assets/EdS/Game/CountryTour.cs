using System;
using System.Collections;
using System.IO;
using System.Reflection;
using EdS.Runtime;
using EdS.World;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.28.2 : les photos de la campagne des Vallons, en mode Jeu dans l'éditeur : <c>CountryTour.Take("campagne", true)</c> les écrit dans
    /// <c>Logs/Vitrine/campagne/</c>, aux places et aux noms de <see cref="CountryTourPlan"/>, temps clair, 11 h 30, avec la vitesse à chaque point sûr
    /// (<c>vitesse.txt</c>). Le héros voyage vraiment d'un point sûr à l'autre, et la partie s'enregistre à chaque voyage : à lancer sur une sauvegarde d'essai qui connaît les
    /// sept points sûrs. L'heure, le temps, la date d'été et la vue ne sont forcés que pendant la tournée.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class CountryTour : MonoBehaviour
    {
        private static CountryTour _running;

        private EdsGame _game;
        private MethodInfo _travel;
        private TourProbe _probe;
        private WeatherKind? _weatherBefore;
        private double? _minuteBefore;
        private long? _dateBefore;
        private bool _summer, _posed, _forced;
        private Vector3 _place;
        private Quaternion _turn;
        private int _shots;

        /// <summary>Une tournée est en cours.</summary>
        public static bool Running => _running != null;

        /// <summary>Le dossier de la dernière tournée finie, ou null.</summary>
        public static string LastFolder { get; private set; }

        /// <summary>Lance la tournée ; <paramref name="summer"/> : en été, quelle que soit la date. Rend ce qui se passe (dossier, ou raison du refus).</summary>
        public static string Take(string label, bool summer)
        {
            if (!Application.isEditor || !Application.isPlaying) return "Photos refusées : seulement en mode Jeu dans l'éditeur.";
            if (_running != null || DungeonTour.Running || LightTour.Running) return "Photos refusées : une tournée est en cours.";
            EdsGame game = FindFirstObjectByType<EdsGame>();
            AdventureSession adventure = game != null ? game.TourAdventure : null;
            if (adventure == null) return "Photos refusées : aucune partie ouverte.";
            if (adventure.CurrentZone != CountryTourPlan.Zone) return "Photos refusées : le héros doit être dehors, dans les Vallons.";
            MethodInfo travel = typeof(AdventureSession).GetMethod("Travel", new[] { typeof(string), typeof(string) });
            if (travel == null) return "Photos refusées : le code du jeu a changé (AdventureSession.Travel).";
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "Vitrine", LightViews.Folder(label)));
            Directory.CreateDirectory(folder);
            _running = new GameObject("Photos de la campagne").AddComponent<CountryTour>();
            DontDestroyOnLoad(_running.gameObject);
            _running._game = game;
            _running._travel = travel;
            _running._summer = summer;
            _running._probe = new TourProbe(folder, "Campagne des Vallons" + (summer ? ", en été" : string.Empty) + ", 11 h 30, temps clair");
            _running.StartCoroutine(_running.Guard(_running.Walk(folder)));
            return "Photos en cours (5 à 10 minutes) : " + folder;
        }

        /// <summary>Suit <paramref name="walk"/> ; une erreur l'arrête, est écrite, et la tournée peut repartir.</summary>
        private IEnumerator Guard(IEnumerator walk)
        {
            while (true)
            {
                object next;
                try
                {
                    if (!walk.MoveNext()) yield break;
                    next = walk.Current;
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    Destroy(gameObject);
                    yield break;
                }
                yield return next;
            }
        }

        private IEnumerator Walk(string folder)
        {
            _weatherBefore = StyleWeather.Forced;
            _minuteBefore = LightTuning.Minute;
            _dateBefore = SeasonView.TrialUtc;
            _forced = true;
            if (_summer) SeasonView.SetTrialUtc(CountryTourPlan.SummerUtc);
            LightTuning.ShowMinute(CountryTourPlan.Minute);
            StyleWeather.Force(CountryTourPlan.Weather);
            foreach (CountryStop stop in CountryTourPlan.Stops)
            {
                _posed = false;   // la caméra du jeu, pendant le voyage et la mesure
                TravelRefusal refusal = Go(stop.SafePoint);
                if (refusal == TravelRefusal.AlreadyHere)   // à quelques mètres du point sûr, le voyage ne replace pas le héros : un détour, pour mesurer toujours de la même place
                {
                    Go(CountryTourPlan.Detour(stop.SafePoint));
                    foreach (object wait in Settle(CountryTourPlan.ShotLeast, CountryTourPlan.ArriveMost)) yield return wait;
                    refusal = Go(stop.SafePoint);
                }
                if (refusal != TravelRefusal.None)
                {
                    _probe.Note(stop.SafePoint + " : voyage refusé (" + refusal + ") ; ses photos manquent");
                    continue;
                }
                foreach (object wait in Settle(CountryTourPlan.ArriveLeast, CountryTourPlan.ArriveMost)) yield return wait;
                Camera camera = Camera.main;
                if (camera == null) continue;
                LightView first = stop.Shots[0];
                IEnumerator measure = _probe.Measure(_game.TourCamera, TourProbe.YawFrom(_game.TourAdventure, first.TargetX, first.TargetZ), stop.SafePoint);
                while (measure.MoveNext()) yield return measure.Current;
                foreach (LightView view in stop.Shots)
                {
                    Pose(view);
                    foreach (object wait in Settle(CountryTourPlan.ShotLeast, CountryTourPlan.ShotMost)) yield return wait;
                    yield return new WaitForEndOfFrame();
                    camera = Camera.main;
                    if (camera != null && TourProbe.Shoot(camera, _place, _turn, Path.Combine(folder, view.Id + ".png"), CountryTourPlan.Width, CountryTourPlan.Height)) _shots++;
                }
            }
            LastFolder = folder;
            Debug.Log("Photos de la campagne : " + _shots + " images dans " + folder);
            Destroy(gameObject);
        }

        private TravelRefusal Go(string safePoint) => (TravelRefusal)_travel.Invoke(_game.TourAdventure, new object[] { CountryTourPlan.Zone, safePoint });

        /// <summary>Attend que le monde soit posé autour de la caméra : rien en attente pendant une demi-seconde, entre <paramref name="least"/> et <paramref name="most"/> s.</summary>
        private IEnumerable Settle(double least, double most)
        {
            float from = Time.realtimeSinceStartup, calm = from;
            while (true)
            {
                yield return null;
                float now = Time.realtimeSinceStartup;
                Hold();   // autour de la photo, pas du héros
                if (_game.PoseMore(Time.unscaledDeltaTime)) calm = now;
                if (now - from >= most || now - from >= least && now - calm >= 0.5f) yield break;
            }
        }

        private void Pose(LightView view)
        {
            float ground = StyleWorld.StandHeight((float)view.X, (float)view.Z), target = StyleWorld.StandHeight((float)view.TargetX, (float)view.TargetZ);
            _place = new Vector3((float)view.X, ground + (float)view.Height, (float)view.Z);
            _turn = Quaternion.LookRotation(new Vector3((float)view.TargetX, target + (float)view.TargetHeight, (float)view.TargetZ) - _place, Vector3.up);
            _posed = true;
        }

        /// <summary>Après la caméra du jeu, qui se replace à chaque image : ce qui se pose autour de la caméra se pose autour de la photo.</summary>
        private void LateUpdate() => Hold();

        private void Hold()
        {
            Camera camera = _posed ? Camera.main : null;
            if (camera == null) return;
            camera.transform.position = _place;
            camera.transform.rotation = _turn;
            camera.fieldOfView = (float)CountryTourPlan.Fov;
            HorizonView.Follow(camera, true);
        }

        /// <summary>Fin de la tournée, erreur, ou sortie du mode Jeu en plein milieu : tout est rendu.</summary>
        private void OnDestroy()
        {
            _posed = false;
            _probe?.Dispose();
            if (_game != null) _game.TourCamera?.Steady(null);
            if (_forced)
            {
                StyleWeather.Forced = _weatherBefore;
                LightTuning.ShowMinute(_minuteBefore ?? -1);
                if (_summer) SeasonView.SetTrialUtc(_dateBefore);
            }
            if (_running == this) _running = null;
        }
    }
}
