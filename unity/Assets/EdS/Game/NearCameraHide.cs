using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdS.Game
{
    /// <summary>
    /// V2.99 (défauts 12 et 13 de l'essai du 3 décembre 2026 : contre un mur, la caméra finissait dans le héros ou au-dessus de sa tête, qui
    /// remplissait l'écran) : quand la caméra est presque sur le point visé (<see cref="CameraRules.BodyShown"/>), le corps du héros et ce qu'il
    /// porte ne se dessinent plus, leur ombre reste ; tout revient comme avant dès qu'elle s'éloigne, ou quand le corps change. Seul le mode
    /// d'ombre (ou l'arrêt du dessin, pour une pièce sans ombre) est touché : jamais <c>enabled</c>, que d'autres règlent (le souvenir de Galeran).
    /// </summary>
    internal sealed class NearCameraHide
    {
        private readonly List<Renderer> _scan = new List<Renderer>();
        private readonly List<Renderer> _hidden = new List<Renderer>();
        private readonly List<ShadowCastingMode> _modes = new List<ShadowCastingMode>();
        private Transform _body;
        private float _rescanAt;

        /// <summary>À chaque image, après la caméra : <paramref name="shown"/> faux cache le corps <paramref name="body"/>.</summary>
        public void Update(Transform body, bool shown, float now)
        {
            if (body != _body)
            {
                Restore();
                _body = body;
            }
            if (shown || body == null)
            {
                Restore();
                return;
            }
            // Une pièce ajoutée pendant qu'il est caché (arme, bouclier, vêtement) est cachée à son tour, deux fois par seconde.
            if (_hidden.Count > 0 && now < _rescanAt) return;
            _rescanAt = now + 0.5f;
            body.GetComponentsInChildren(true, _scan);
            for (int i = 0; i < _scan.Count; i++)
            {
                Renderer r = _scan[i];
                if (r == null || _hidden.Contains(r)) continue;
                _hidden.Add(r);
                _modes.Add(r.shadowCastingMode);
                if (r.shadowCastingMode == ShadowCastingMode.Off) r.forceRenderingOff = true;
                else r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
            _scan.Clear();
        }

        /// <summary>Rend à chaque pièce cachée son dessin et son ombre d'avant.</summary>
        public void Restore()
        {
            for (int i = 0; i < _hidden.Count; i++)
            {
                Renderer r = _hidden[i];
                if (r == null) continue;
                if (_modes[i] == ShadowCastingMode.Off) r.forceRenderingOff = false;
                else r.shadowCastingMode = _modes[i];
            }
            _hidden.Clear();
            _modes.Clear();
        }
    }
}
