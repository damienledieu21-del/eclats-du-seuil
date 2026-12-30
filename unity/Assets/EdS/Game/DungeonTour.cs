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
    /// écrit dans <c>Logs/Vitrine/apres/</c>, avec les places, les réglages et les noms de la tournée du 29 décembre 2026 (<see cref="DungeonTourPlan"/>). Le
    /// héros passe vraiment les portes, comme l'essai des portes (<see cref="DoorTrial"/>) : à lancer sur une sauvegarde d'essai.
    /// </summary>
    public sealed class DungeonTour : MonoBehaviour
    {
        private static DungeonTour _running;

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
            if (_running != null) return "Photos refusées : une tournée est en cours.";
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
            _running._adventure = adventure;
            _running._pass = pass;
            _running._zone = zone;
            DontDestroyOnLoad(_running.gameObject);
            _running.StartCoroutine(_running.Guard(_running.Walk(folder)));
            return "Photos en cours (environ 7 minutes) : " + folder;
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
            }
            LastFolder = folder;
            Debug.Log("Photos des dessous : " + _shots + " images dans " + folder);
            Destroy(gameObject);
        }

        /// <summary>Une image à part, sans interface (la caméra du jeu dessine dans une texture), puis tout est rendu.</summary>
        private void Shoot(Camera camera, Vector3 place, Quaternion turn, string path)
        {
            Vector3 position = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            RenderTexture target = camera.targetTexture, active = RenderTexture.active;
            RenderTexture shot = RenderTexture.GetTemporary(DungeonTourPlan.Width, DungeonTourPlan.Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var image = new Texture2D(DungeonTourPlan.Width, DungeonTourPlan.Height, TextureFormat.RGB24, false);
            try
            {
                camera.transform.position = place;
                camera.transform.rotation = turn;
                camera.targetTexture = shot;
                camera.Render();
                RenderTexture.active = shot;
                image.ReadPixels(new Rect(0f, 0f, DungeonTourPlan.Width, DungeonTourPlan.Height), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToJPG(90));
                _shots++;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogException(e);
            }
            finally
            {
                camera.targetTexture = target;
                camera.transform.position = position;
                camera.transform.rotation = rotation;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(shot);
                Destroy(image);
            }
        }

        private void OnDestroy()
        {
            DungeonMood.Eye = null;
            if (_running == this) _running = null;
        }
    }
}
