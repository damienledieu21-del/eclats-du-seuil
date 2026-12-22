using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Rendu de la météo (21 décembre 2026) : la foudre sur une pierre levée : un trait brisé qui tombe du ciel et ses branches
    /// (<see cref="MeteoLooks.Bolt"/>), un cœur blanc dans un halo bleuté, deux éclats de lumière, des étincelles et une fumée à l'impact.
    /// </summary>
    public sealed partial class MeteoView
    {
        private readonly List<LineRenderer> _bolt = new List<LineRenderer>();
        private Material _boltCore, _boltHalo;
        private Light _flash;
        private float _sinceStrike = float.MaxValue;
        private (double X, double Z) _lastStrike;
        private bool _hadStrike;
        private long _lastStrikeMinute = -1;

        private void SyncBolt(AdventureSession a, bool outside, float deltaTime)
        {
            (double X, double Z)? strike = outside ? a.StoneStrike : null;
            long minute = a.World.Zone.Time.Day * 1440L + a.World.Zone.Time.Minute;
            // Relecture indépendante de la PR #409 : comparaison champ par champ (aucune boîte par image).
            if (strike.HasValue && (minute != _lastStrikeMinute || !_hadStrike || strike.Value.X != _lastStrike.X || strike.Value.Z != _lastStrike.Z))
            {
                _lastStrikeMinute = minute;
                _lastStrike = strike.Value;
                _hadStrike = true;
                Strike(StyleWorld.OnGround(new Vector3((float)_lastStrike.X, 0f, (float)_lastStrike.Z)), minute);
            }
            if (_flash == null || _sinceStrike > MeteoLooks.BoltSeconds) return;
            _sinceStrike += deltaTime;
            float flash = (float)MeteoLooks.BoltFlash(_sinceStrike);
            bool shown = flash > 0f;
            _flash.enabled = shown;
            _flash.intensity = 9f * flash;
            for (int i = 0; i < _bolt.Count; i++) _bolt[i].enabled = shown;
            if (_boltCore != null) _boltCore.SetFloat("_Opacity", flash);
            if (_boltHalo != null) _boltHalo.SetFloat("_Opacity", flash * 0.3f);
        }

        private void Strike(Vector3 ground, long seed)
        {
            if (_flash == null) MakeBolt();
            Vector3 top = ground + Vector3.up * (float)MeteoLooks.StrikeTop;
            _flash.transform.position = top + Vector3.up * 2f;
            IReadOnlyList<IReadOnlyList<(double X, double Y, double Z)>> lines = MeteoLooks.Bolt(seed);
            for (int i = 0; i < _bolt.Count; i++)
            {
                IReadOnlyList<(double X, double Y, double Z)> line = lines[i / 2];
                var points = new Vector3[line.Count];
                for (int k = 0; k < points.Length; k++) points[k] = top + new Vector3((float)line[k].X, (float)line[k].Y, (float)line[k].Z);
                _bolt[i].positionCount = points.Length;
                _bolt[i].SetPositions(points);
            }
            _sinceStrike = 0f;
            for (int k = 0; k < 22; k++) Particles.Ember(top + new Vector3(Particles.Range(-0.4f, 0.4f), 0f, Particles.Range(-0.4f, 0.4f)), 4f);
            for (int k = 0; k < 6; k++) Particles.Puff(top, new Color(0.7f, 0.72f, 0.78f, 0.5f), 0.9f, 1.4f, 3f);
        }

        private void MakeBolt()
        {
            _flash = new GameObject("Éclat de la foudre").AddComponent<Light>();
            _flash.transform.SetParent(_root.transform, false);
            _flash.type = LightType.Point;
            _flash.shadows = LightShadows.None;
            _flash.color = new Color(0.82f, 0.89f, 1f);
            _flash.range = 70f;
            // Matière additive du feu de camp, sans image : blanche au cœur, bleutée autour.
            Material template = null;
            template = WorldMarkers.FireMaterial(ref template, "lueur", "Foudre");
            if (template == null) return;   // projet non préparé : l'éclat de lumière seul
            template.SetTexture("_MainTex", Texture2D.whiteTexture);
            _boltCore = template;
            _boltCore.SetColor("_Tint", new Color(0.95f, 0.97f, 1f, 1f));
            _boltHalo = new Material(template) { name = "Halo de la foudre" };
            _boltHalo.SetColor("_Tint", new Color(0.4f, 0.58f, 1f, 1f));
            for (int i = 0; i <= MeteoLooks.BoltBranches; i++)
                for (int halo = 0; halo < 2; halo++)
                {
                    var go = new GameObject((i == 0 ? "Éclair" : "Branche " + i) + (halo == 1 ? " (halo)" : ""));
                    go.transform.SetParent(_root.transform, false);
                    LineRenderer line = go.AddComponent<LineRenderer>();
                    line.useWorldSpace = true;
                    line.sharedMaterial = halo == 1 ? _boltHalo : _boltCore;
                    line.widthMultiplier = (i == 0 ? 0.2f : 0.09f) * (halo == 1 ? 6f : 1f);
                    line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    line.receiveShadows = false;
                    line.enabled = false;
                    _bolt.Add(line);
                }
        }

        private void ForgetBolt()
        {
            if (_boltCore != null) Object.Destroy(_boltCore);
            if (_boltHalo != null) Object.Destroy(_boltHalo);
            _boltCore = _boltHalo = null;
            _bolt.Clear();
        }
    }
}
