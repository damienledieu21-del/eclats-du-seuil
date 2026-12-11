using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.15.2 : une barque amarrée se balance sur l'eau (<see cref="LakeLooks.Bob"/> : quelques centimètres, un ou deux degrés de roulis),
    /// chacune à son rythme. Décor seulement (temps de l'image) ; arrêté en pause (le temps du jeu ne coule pas).
    /// </summary>
    public sealed class BoatBob : MonoBehaviour
    {
        private string _id;
        private Vector3 _rest;
        private Quaternion _heading;

        /// <summary>Retient la pose au repos de la barque <paramref name="id"/> (après sa mise en place).</summary>
        public void Begin(string id)
        {
            _id = id;
            _rest = transform.position;
            _heading = transform.rotation;
        }

        private void Update()
        {
            if (_id == null) return;
            var bob = LakeLooks.Bob(_id, Time.time);
            // La longueur de la barque est son axe X : roulis autour de X, tangage autour de Z.
            transform.position = _rest + Vector3.up * (float)bob.Height;
            transform.rotation = _heading * Quaternion.Euler((float)bob.Roll, 0f, (float)bob.Pitch);
        }
    }
}
