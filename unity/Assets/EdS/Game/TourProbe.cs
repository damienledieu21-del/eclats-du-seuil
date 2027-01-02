using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using EdS.Runtime;
using Unity.Profiling;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.28.2 : ce que partagent les tournées de photos (<see cref="DungeonTour"/>, <see cref="CountryTour"/>) : une image à part, sans interface ; et la vitesse d'un
    /// lieu (<see cref="TourSpeed"/>), mesurée avec la caméra du jeu, écrite au fur et à mesure dans <c>vitesse.txt</c>. Éditeur seulement.
    /// </summary>
    internal sealed class TourProbe : IDisposable
    {
        private readonly string _path, _tour;
        private readonly List<string> _lines = new List<string>();
        private readonly TourSpeed _speed = new TourSpeed();
        private ProfilerRecorder _draws, _triangles;
        private int _sync, _rate;
        private bool _free;

        internal TourProbe(string folder, string tour)
        {
            _path = Path.Combine(folder, "vitesse.txt");
            _tour = tour;
            _draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        }

        /// <summary>Mesure la vitesse ici, la vue du jeu (<paramref name="rig"/>) tournée vers <paramref name="yaw"/> ; elle le reste ensuite (<see cref="CameraRig.Steady"/>).</summary>
        internal IEnumerator Measure(CameraRig rig, float yaw, string place)
        {
            rig?.Steady(yaw);
            Free(true);
            yield return new WaitForSecondsRealtime((float)TourSpeed.Before);
            _speed.Clear();
            yield return null;
            while (!_speed.Done)
            {
                yield return null;
                _speed.Add(Time.unscaledDeltaTime, _draws.Valid ? _draws.LastValue : -1, _triangles.Valid ? _triangles.LastValue : -1);
            }
            Free(false);
            Note(_speed.Line(place));
        }

        /// <summary>Une ligne de plus dans <c>vitesse.txt</c>, et dans la console.</summary>
        internal void Note(string line)
        {
            _lines.Add(line);
            Debug.Log("Tournée : " + line);
            string machine = SystemInfo.processorType + " ; " + SystemInfo.graphicsDeviceName + " ; qualité « " + DeviceQuality.Tier + " » ; fenêtre " + Screen.width + " × " + Screen.height;
            try
            {
                File.WriteAllText(_path, TourSpeed.Report(_tour, machine, _lines));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogException(e);
            }
        }

        /// <summary>Pendant la mesure, l'image n'attend pas l'écran : sinon tout ce qui est rapide se lirait « 60 ».</summary>
        private void Free(bool on)
        {
            if (on == _free) return;
            _free = on;
            if (on)
            {
                _sync = QualitySettings.vSyncCount;
                _rate = Application.targetFrameRate;
            }
            QualitySettings.vSyncCount = on ? 0 : _sync;
            Application.targetFrameRate = on ? -1 : _rate;
        }

        public void Dispose()
        {
            Free(false);
            _draws.Dispose();
            _triangles.Dispose();
        }

        /// <summary>
        /// Une image à part, sans interface : la caméra du jeu dessine dans une texture, puis tout est rendu. JPEG ou PNG d'après le nom de <paramref name="path"/>. Vrai :
        /// écrite.
        /// </summary>
        internal static bool Shoot(Camera camera, Vector3 place, Quaternion turn, string path, int width, int height)
        {
            Vector3 position = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            RenderTexture target = camera.targetTexture, active = RenderTexture.active;
            RenderTexture shot = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.transform.position = place;
                camera.transform.rotation = turn;
                camera.targetTexture = shot;
                camera.Render();
                RenderTexture.active = shot;
                image.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, path.EndsWith(".png", StringComparison.Ordinal) ? image.EncodeToPNG() : image.EncodeToJPG(90));
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogException(e);
                return false;
            }
            finally
            {
                camera.targetTexture = target;
                camera.transform.position = position;
                camera.transform.rotation = rotation;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(shot);
                UnityEngine.Object.Destroy(image);
            }
        }

        /// <summary>
        /// Lacet (degrés) depuis le héros vers (<paramref name="x"/>, <paramref name="z"/>) ; jamais depuis la caméra, dont la place dépend du zoom et du côté laissés par
        /// le joueur : deux tournées mesurent la même vue.
        /// </summary>
        internal static float YawFrom(AdventureSession adventure, double x, double z) =>
            adventure.TryPlayerPosition(out double heroX, out double heroZ) ? Mathf.Atan2((float)(x - heroX), (float)(z - heroZ)) * Mathf.Rad2Deg : 0f;
    }
}
