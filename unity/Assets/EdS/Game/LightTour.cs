using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using EdS.Runtime;
using EdS.World;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.26.2 : les photos de contrôle de la place du Bourg (<see cref="LightViews"/>), en mode Jeu dans l'éditeur, le héros sur la place :
    /// <c>LightTour.Take("v3262-a")</c> les écrit dans <c>Logs/Vitrine/v3262-a/</c> du projet. L'heure et le temps ne sont forcés qu'à l'affichage
    /// (<see cref="LightTuning.ShowMinute"/>, <see cref="StyleWeather.Force"/>) et rendus à la fin ; la partie n'est ni modifiée ni enregistrée d'ici (elle
    /// continue de vivre et de s'enregistrer comme d'habitude : les passants sont ceux de l'heure du monde).
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class LightTour : MonoBehaviour
    {
        private static LightTour _running;

        private readonly List<Canvas> _hidden = new List<Canvas>();
        private Camera _camera;
        private LightView _view;
        private WeatherKind? _weatherBefore;
        private double? _minuteBefore;
        private Vector3 _place;
        private Quaternion _turn;
        private float _fov;
        private bool _posed;

        /// <summary>Une série est en cours.</summary>
        public static bool Running => _running != null;

        /// <summary>Le dossier de la dernière série finie, ou null.</summary>
        public static string LastFolder { get; private set; }

        /// <summary>Lance la série ; rend ce qui se passe (dossier, ou raison du refus).</summary>
        public static string Take(string label)
        {
            if (!Application.isEditor || !Application.isPlaying) return "Photos refusées : seulement en mode Jeu dans l'éditeur.";
            if (_running != null || DungeonTour.Running || CountryTour.Running) return "Photos refusées : une série est en cours.";
            Camera camera = StyleWorld.OutdoorCamera;
            if (camera == null || StyleWorld.Indoors || StyleWorld.Memory || StyleWorld.Envers) return "Photos refusées : le héros doit être dehors, dans les Vallons.";
            Vector3 at = camera.transform.position;
            if (!LightViews.Near(at.x, at.z)) return "Photos refusées : amener d'abord le héros sur la place du Bourg (-1090 ; -40).";
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "Vitrine", LightViews.Folder(label)));
            Directory.CreateDirectory(folder);
            _running = new GameObject("Photos de la place").AddComponent<LightTour>();
            _running._camera = camera;
            _running.StartCoroutine(_running.Shoot(folder));
            return "Photos en cours (environ 40 s) : " + folder;
        }

        private IEnumerator Shoot(string folder)
        {
            _weatherBefore = StyleWeather.Forced;
            _minuteBefore = LightTuning.Minute;
            _fov = _camera.fieldOfView;
            foreach (LightMoment moment in LightViews.Moments)
            {
                LightTuning.ShowMinute(moment.Minute);
                StyleWeather.Force(moment.Weather);
                Pose(LightViews.Views[0]);
                yield return new WaitForSecondsRealtime((float)moment.Settle);
                foreach (LightView view in LightViews.Views)
                {
                    Pose(view);
                    yield return new WaitForSecondsRealtime(0.6f);   // neige, herbe et images nettes autour de la nouvelle place
                    Hide();
                    yield return new WaitForEndOfFrame();
                    Save(Path.Combine(folder, moment.Id + "_" + view.Id + ".png"));
                    Show();
                }
            }
            LastFolder = folder;
            Debug.Log("Photos de la place : " + LightViews.Moments.Count * LightViews.Views.Count + " images dans " + folder);
            Destroy(gameObject);
        }

        private void Pose(LightView view)
        {
            _view = view;
            float ground = StyleWorld.StandHeight((float)view.X, (float)view.Z), target = StyleWorld.StandHeight((float)view.TargetX, (float)view.TargetZ);
            _place = new Vector3((float)view.X, ground + (float)view.Height, (float)view.Z);
            _turn = Quaternion.LookRotation(new Vector3((float)view.TargetX, target + (float)view.TargetHeight, (float)view.TargetZ) - _place, Vector3.up);
            _posed = true;
        }

        /// <summary>Après la caméra du jeu, qui se replace à chaque image.</summary>
        private void LateUpdate()
        {
            if (!_posed || _camera == null) return;
            _camera.transform.position = _place;
            _camera.transform.rotation = _turn;
            _camera.fieldOfView = (float)_view.Fov;
            HorizonView.Follow(_camera, true);
        }

        private static void Save(string path)
        {
            Texture2D shot = null;
            try
            {
                shot = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(path, shot.EncodeToPNG());
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogException(e);
            }
            finally
            {
                if (shot != null) Destroy(shot);
            }
        }

        /// <summary>Cache l'interface pour une image ; elle revient juste après.</summary>
        private void Hide()
        {
            foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (canvas.enabled)
                {
                    canvas.enabled = false;
                    _hidden.Add(canvas);
                }
        }

        private void Show()
        {
            foreach (Canvas canvas in _hidden) if (canvas != null) canvas.enabled = true;
            _hidden.Clear();
        }

        /// <summary>Fin de la série, ou sortie du mode Jeu en plein milieu : tout est rendu.</summary>
        private void OnDestroy()
        {
            Show();
            StyleWeather.Forced = _weatherBefore;
            LightTuning.ShowMinute(_minuteBefore ?? -1);
            if (_camera != null) _camera.fieldOfView = _fov;
            if (_running == this) _running = null;
        }
    }
}
