using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.28.1 : les photos des quatorze dessous et de la chapelle, en mode Jeu dans l'éditeur, le héros dans les Vallons : <c>DungeonTour.Take("apres")</c> les
    /// écrit dans <c>Logs/Vitrine/apres/</c>, avec les places, les réglages et les noms de la tournée du 29 décembre 2026 (<see cref="DungeonTourPlan"/>).
    /// V3.28.2 : à chaque lieu, la vitesse se mesure d'abord, depuis la place du héros, caméra du jeu à son inclinaison de départ (<c>vitesse.txt</c>, <see cref="TourProbe"/>).
    /// Le héros passe vraiment les portes, comme l'essai des portes (<see cref="DoorTrial"/>) : à lancer sur une sauvegarde d'essai.
    /// </summary>
    public sealed class DungeonTour : MonoBehaviour
    {
        private static DungeonTour _running;

        private EdsGame _game;
        private TourProbe _probe;
        private AdventureSession _adventure;
        private MethodInfo _pass;
        private FieldInfo _zone;
        private int _shots;

        /// <summary>Une tournée est en cours.</summary>
        public static bool Running => _running != null;

        /// <summary>Le dossier de la dernière tournée finie, ou null.</summary>
        public static string LastFolder { get; private set; }

        /// <summary>Lance la tournée ; rend ce qui se passe (dossier, ou raison du refus).</summary>
        public static string Take(string label)
        {
            if (!Application.isEditor || !Application.isPlaying) return "Photos refusées : seulement en mode Jeu dans l'éditeur.";
            if (_running != null || CountryTour.Running) return "Photos refusées : une tournée est en cours.";
            EdsGame game = FindFirstObjectByType<EdsGame>();
            const BindingFlags inside = BindingFlags.Instance | BindingFlags.NonPublic;
            var adventure = game != null ? typeof(EdsGame).GetField("_adventure", inside)?.GetValue(game) as AdventureSession : null;
            if (adventure == null) return "Photos refusées : aucune partie ouverte.";
            MethodInfo pass = typeof(AdventureSession).GetMethods(inside).FirstOrDefault(m => m.Name == "Pass" && m.GetParameters().Length == 1);
            FieldInfo zone = typeof(AdventureSession).GetField("_zone", inside);
            if (pass == null || zone == null) return "Photos refusées : le code du jeu a changé (AdventureSession.Pass).";
            if (adventure.CurrentZone != DungeonTourPlan.Start) return "Photos refusées : le héros doit être dehors, dans les Vallons.";
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "Vitrine", LightViews.Folder(label)));
            Directory.CreateDirectory(folder);
            _running = new GameObject("Photos des dessous").AddComponent<DungeonTour>();
            _running._game = game;
            _running._probe = new TourProbe(folder, "Dessous des Vallons");
            _running._adventure = adventure;
            _running._pass = pass;
            _running._zone = zone;
            DontDestroyOnLoad(_running.gameObject);
            _running.StartCoroutine(_running.Guard(_running.Walk(folder)));
            return "Photos en cours (environ 8 minutes) : " + folder;
        }

        /// <summary>Suit <paramref name="walk"/> ; une erreur l'arrête, est écrite, et la tournée peut repartir (relecture indépendante de la PR #447).</summary>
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
                    DungeonMood.Eye = null;
                    Destroy(gameObject);
                    yield break;
                }
                yield return next;
            }
        }

        private IEnumerator Walk(string folder)
        {
            for (int step = 0; step < DungeonTourPlan.Steps.Count; step++)
            {
                (string id, bool photo) = DungeonTourPlan.Steps[step];
                var here = _zone.GetValue(_adventure) as EdS.Data.Zones.ZoneDefinition;
                EdS.Data.Zones.Door door = here?.DoorOf(id);
                if (door == null)
                {
                    Debug.LogWarning("Photos des dessous : porte « " + id + " » absente de " + (here?.Id ?? "?") + " ; la tournée s'arrête.");
                    break;
                }
                object passed = _pass.Invoke(_adventure, new object[] { door });
                if (passed is false)
                {
                    Debug.LogWarning("Photos des dessous : porte « " + id + " » refusée ; la tournée s'arrête.");
                    break;
                }
                yield return new WaitForSecondsRealtime((float)(photo ? DungeonTourPlan.Settle : DungeonTourPlan.Through));
                if (!photo) continue;
                Camera camera = Camera.main;
                if (camera == null) continue;
                string zone = _adventure.CurrentZone;
                // V3.28.2 : la vue du jeu, tournée vers le milieu du lieu, et non là où la souris l'avait laissée ; la vitesse se mesure dans cette vue.
                CameraRig rig = _game.TourCamera;
                Vector3 hero = StyleWorld.CaveHero ?? camera.transform.position;
                DungeonPlan around = _adventure.DungeonDecor;
                float look = around != null ? TourProbe.YawTo(hero, (float)around.X, (float)around.Z) : rig != null ? rig.Yaw : 0f;
                IEnumerator measure = _probe.Measure(rig, look, DungeonTourPlan.GameShot(step, zone));
                while (measure.MoveNext()) yield return measure.Current;
                yield return new WaitForEndOfFrame();
                Shoot(camera, camera.transform.position, camera.transform.rotation, Path.Combine(folder, DungeonTourPlan.GameShot(step, zone) + ".jpg"));
                foreach (MapPlace place in _adventure.Map.Places)
                {
                    DungeonPlan plan = _adventure.DungeonDecor;
                    DungeonShell shell = null;
                    if (plan != null) SpaceView.Dressed(plan, out shell);
                    foreach ((double x, double z, string suffix) in DungeonTourPlan.Views(place, shell))
                    {
                        var eye = new Vector3((float)x, (float)DungeonTourPlan.Eye, (float)z);
                        DungeonMood.Eye = eye;   // les lampes que l'on voit d'ici, pas celles que voit le héros resté à la porte
                        yield return new WaitForSecondsRealtime(1.5f);
                        for (int yaw = 0; yaw < DungeonTourPlan.Yaws.Count; yaw++)
                        {
                            yield return new WaitForEndOfFrame();
                            Shoot(camera, eye, Quaternion.Euler((float)DungeonTourPlan.Pitch, (float)DungeonTourPlan.Yaws[yaw], 0f), Path.Combine(folder, DungeonTourPlan.PlaceShot(step, zone, place.Id, yaw) + suffix + ".jpg"));
                        }
                    }
                }
                DungeonMood.Eye = null;
                rig?.Steady(null);
            }
            LastFolder = folder;
            Debug.Log("Photos des dessous : " + _shots + " images dans " + folder);
            Destroy(gameObject);
        }

        private void Shoot(Camera camera, Vector3 place, Quaternion turn, string path)
        {
            if (TourProbe.Shoot(camera, place, turn, path, DungeonTourPlan.Width, DungeonTourPlan.Height)) _shots++;
        }

        private void OnDestroy()
        {
            DungeonMood.Eye = null;
            _probe?.Dispose();
            if (_game != null) _game.TourCamera?.Steady(null);
            if (_running == this) _running = null;
        }
    }
}
