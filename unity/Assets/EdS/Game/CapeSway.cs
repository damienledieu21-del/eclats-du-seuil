using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.15.3 : la cape du héros (kit du héros) se lève vers l'arrière quand il avance et frémit à l'arrêt (<see cref="HeroKit.CloakLift"/>,
    /// <see cref="HeroKit.CloakTilt"/>) : une rotation autour du col, d'après l'allure mesurée du corps. Décor seulement (temps de l'image) ;
    /// pas posé sur téléphone (<see cref="HeroKit.CloakSways"/>). En pause, le jeu met l'échelle du temps à 0 : <c>Time.deltaTime</c> vaut
    /// alors 0 et <c>Time.time</c> ne coule plus ; <c>LateUpdate</c> sort aussitôt et la cape garde sa pose.
    /// </summary>
    public sealed class CapeSway : MonoBehaviour
    {
        private Transform _body;
        private Quaternion _rest;
        private Vector3 _last;
        private double _lift;

        /// <summary>Retient la pose au repos de la cape (après sa mise en place) et le corps <paramref name="body"/> dont elle suit l'allure.</summary>
        public void Begin(Transform body)
        {
            _body = body;
            _rest = transform.localRotation;
            _last = body != null ? body.position : Vector3.zero;
            _lift = 0;
        }

        private void LateUpdate()
        {
            if (_body == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;   // en pause (échelle du temps à 0) : rien ne bouge
            // L'allure vers l'avant seulement : à reculons ou de côté, la cape retombe.
            Vector3 moved = _body.position - _last;
            _last = _body.position;
            moved.y = 0f;
            double speed = Vector3.Dot(moved, _body.forward) / dt;
            _lift += (HeroKit.CloakLift(speed) - _lift) * HeroKit.CloakFollow(dt);
            transform.localRotation = _rest * Quaternion.Euler((float)HeroKit.CloakTilt(_lift, Time.time), 0f, 0f);
        }
    }
}
