using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Essai réaliste 8 (relecture indépendante) : un effet de pack posé par <see cref="Effects"/>. Les auras en boucle (cercle magique,
    /// soin, renforcement) ne s'arrêtent pas seules : à la fin de leur durée, elles cessent d'émettre, et l'effet s'éteint
    /// <see cref="Fade"/> secondes plus tard, une fois ses dernières particules éteintes, au lieu de disparaître d'un coup.
    /// V3.27.0 : il ne se détruit plus : il dort, prêt pour le coup suivant (un effet neuf à chaque coup coûtait une copie du modèle, la recherche
    /// de ses systèmes et leur destruction, en plein combat).
    /// </summary>
    public sealed class PackEffect : MonoBehaviour
    {
        /// <summary>Temps (s) laissé aux dernières particules pour s'éteindre.</summary>
        public const float Fade = 1.5f;

        private float _left;
        private bool _stopping;
        private ParticleSystem[] _systems;
        private Vector3 _own;

        /// <summary>Il dort : libre pour un autre coup.</summary>
        public bool Free => !gameObject.activeSelf;

        /// <summary>Instant du dernier départ : le plus ancien est repris quand tous servent.</summary>
        public float Started { get; private set; }

        /// <summary>
        /// Le joue en <paramref name="at"/>, tourné de <paramref name="yaw"/> degrés, à <paramref name="scale"/> fois sa taille ;
        /// <paramref name="life"/> : durée (s) avant qu'il cesse d'émettre (au moins 0,3 s).
        /// </summary>
        public void Begin(Vector3 at, float yaw, float scale, float life)
        {
            if (_systems == null)
            {
                _systems = GetComponentsInChildren<ParticleSystem>(true);
                _own = transform.localScale;
            }
            else gameObject.SetActive(false);   // rallumé plus bas, il repart du début, comme une copie neuve
            _left = Mathf.Max(0.3f, life);
            _stopping = false;
            Started = Time.time;
            transform.position = at;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            transform.localScale = _own * scale;
            gameObject.SetActive(true);
        }

        private void Update()
        {
            _left -= Time.deltaTime;
            if (_left > 0f) return;
            if (_stopping)
            {
                gameObject.SetActive(false);
                return;
            }
            _stopping = true;
            _left = Fade;
            foreach (ParticleSystem system in _systems)
                if (system != null) system.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
