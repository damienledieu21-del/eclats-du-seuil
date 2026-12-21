using System.Collections.Generic;
using EdS.Data.Zones;
using EdS.Runtime;
using EdS.World;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Rendu de la météo (21 décembre 2026) : le seau plein pend par son anse à la main gauche du héros (celle des pâtisseries tenues) et se
    /// balance à la marche ; jeté, il bascule devant lui et l'eau part en gerbe jusqu'à la case, qui fume.
    /// </summary>
    public sealed partial class MeteoView
    {
        private BucketCarry _bucket;
        private GameObject _bucketWater;
        private readonly List<Mesh> _bucketMeshes = new List<Mesh>();
        private bool _carried;
        private float _throwing = -1f;   // secondes depuis le jet (-1 : aucun)
        private int _drops;
        private float _dropDebt;
        private Vector3 _target;
        private AudioSource _splash;

        /// <summary>Le héros porte le seau plein à l'écran (dehors, près du champ) : sa main gauche est prise, aucune pâtisserie n'y est montrée.</summary>
        public bool CarriesBucket => _carried;

        private void SyncBucket(FieldFire live, Transform player, float deltaTime)
        {
            bool full = live != null && live.Bucket && player != null;
            if (full && !_carried)
            {
                if (_bucket == null) MakeBucket();
                _bucket.Follow(player);
                _bucketWater.SetActive(true);
                _throwing = -1f;
                Splash(player.position, 0.55f, 1.15f);   // le seau puisé
            }
            else if (!full && _carried && player != null && _watch.Run != null && !_watch.Run.Bucket && Doused(player.position, out _target))
            {
                _throwing = 0f;
                _drops = Particles.Budget.Water * 7 / 10;
                _dropDebt = 0f;
                Splash(player.position, 1f, 0.75f);
            }
            _carried = full;
            if (_bucket == null) return;
            if (full && !_bucket.Follows(player)) _bucket.Follow(player);   // corps refait (tenue, zone) pendant qu'il le porte
            bool shown = full || _throwing >= 0f && player != null;
            if (_bucket.gameObject.activeSelf != shown) _bucket.gameObject.SetActive(shown);
            if (_throwing < 0f) { _bucket.Forward = 0f; _bucket.Tilt = 0f; return; }
            float before = _throwing;
            _throwing += deltaTime;
            float t = _throwing / (float)MeteoLooks.ThrowSeconds;
            (double forward, double tilt) = MeteoLooks.Throw(t);
            _bucket.Forward = (float)forward;
            _bucket.Tilt = (float)tilt;
            if (_drops > 0 && t > 0.25f)
            {
                _bucketWater.SetActive(false);
                Pour(deltaTime);
            }
            if (before < 0.6f && _throwing >= 0.6f)
                for (int k = 0; k < 10; k++)
                    Particles.Puff(_target + new Vector3(Particles.Range(-1.6f, 1.6f), 0.3f, Particles.Range(-1.6f, 1.6f)), new Color(0.92f, 0.93f, 0.94f, 0.6f), 1f, 1.6f, 3f);
            if (_throwing > 0.9f) _throwing = -1f;
        }

        /// <summary>La gerbe : toute l'eau part en un quart de seconde, en éventail vers la case, et retombe dessus.</summary>
        private void Pour(float deltaTime)
        {
            _dropDebt = Mathf.Min(24f, _dropDebt + Particles.Budget.Water * 2.8f * deltaTime);
            Vector3 from = _bucket.transform.position + _bucket.Heading * 0.25f + Vector3.down * 0.2f;
            Vector3 toward = _target - from;
            float drop = Mathf.Max(0f, -toward.y);
            toward.y = 0f;
            float distance = Mathf.Max(0.5f, toward.magnitude);
            Vector3 ahead = toward / distance, side = new Vector3(ahead.z, 0f, -ahead.x);
            for (; _dropDebt >= 1f && _drops > 0; _dropDebt -= 1f, _drops--)
            {
                (double flat, double up) = MeteoLooks.Splash(distance * Particles.Range(0.55f, 1.15f), drop);
                Vector3 velocity = ahead * (float)flat + side * (float)flat * Particles.Range(-0.3f, 0.3f) + Vector3.up * (float)up * Particles.Range(0.7f, 1.2f);
                Particles.Drop(from + side * Particles.Range(-0.1f, 0.1f), velocity, Particles.Range(0.1f, 0.3f));
            }
        }

        /// <summary>La case éteinte la plus proche du héros : celle qu'il vient d'arroser.</summary>
        private bool Doused(Vector3 at, out Vector3 center)
        {
            center = at;
            float best = float.MaxValue;
            foreach (Cell c in _cells)
            {
                if (c.State != FireCellState.Doused) continue;
                float dx = c.Center.x - at.x, dz = c.Center.z - at.z, d = dx * dx + dz * dz;
                if (d >= best) continue;
                best = d;
                center = c.Center;
            }
            return best < 144f;
        }

        private void MakeBucket()
        {
            var holder = new GameObject("Seau du héros");
            holder.transform.SetParent(_root.transform, false);
            Transform look = BucketLook(holder.transform, _bucketMeshes, out _bucketWater);
            look.localPosition = Vector3.down * (float)MeteoLooks.BucketHang;   // le haut de l'anse dans la main
            _bucket = holder.AddComponent<BucketCarry>();
        }

        /// <summary>Le seau, son pied à l'origine : bois du catalogue, cercles et anse de fer, et son eau (à part, cachée quand il est vide).</summary>
        private static Transform BucketLook(Transform parent, List<Mesh> owned, out GameObject water)
        {
            var holder = new GameObject("seau").transform;
            holder.SetParent(parent, false);
            (StyleMesh wood, StyleMesh iron, StyleMesh surface) = MeteoLooks.Bucket();
            Shape("douves", wood, Surface(StyleSurface.Wood, new Color(0.42f, 0.29f, 0.17f)), holder, owned);
            Shape("ferrures", iron, MaterialFor(new Color(0.14f, 0.14f, 0.15f)), holder, owned);
            Material wet = MaterialFor(new Color(0.09f, 0.17f, 0.2f));
            wet.SetFloat("_Smoothness", 0.92f);
            water = Shape("eau", surface, wet, holder, owned);
            return holder;
        }

        private void Splash(Vector3 at, float volume, float pitch)
        {
            AudioClip clip = SoundMixer.Synth(StyleSound.StepWater, 1);
            if (clip == null || !SoundMixer.TryStart(StyleSound.StepWater, clip.length)) return;
            if (_splash == null)
            {
                var go = new GameObject("Eau du seau (son)");
                go.transform.SetParent(_root.transform, false);
                _splash = go.AddComponent<AudioSource>();
                _splash.playOnAwake = false;
                _splash.spatialBlend = 0.8f;
                _splash.dopplerLevel = 0f;
                _splash.rolloffMode = AudioRolloffMode.Linear;
                _splash.minDistance = 4f;
                _splash.maxDistance = 30f;
            }
            _splash.transform.position = at + Vector3.up;
            _splash.pitch = pitch;
            _splash.PlayOneShot(clip, volume * SoundMixer.Gain(SoundBus.Effects));
        }

        private void ForgetBucket()
        {
            foreach (Mesh m in _bucketMeshes) if (m != null) Object.Destroy(m);
            _bucketMeshes.Clear();
        }
    }

    /// <summary>
    /// Rendu de la météo (21 décembre 2026) : le seau pendu à la main du héros. Après l'animation de l'image (<c>LateUpdate</c>), son anse suit
    /// la main, il reste d'aplomb et se balance un peu avec la marche ; pendant le jet, il part devant et bascule.
    /// </summary>
    public sealed class BucketCarry : MonoBehaviour
    {
        private Transform _player, _hand;
        private Vector3 _last;
        private float _swing;
        private bool _placed;

        internal float Forward, Tilt;

        /// <summary>Direction du héros, à plat.</summary>
        internal Vector3 Heading { get; private set; }

        internal bool Follows(Transform player) => _player == player;

        internal void Follow(Transform player)
        {
            _player = player;
            _hand = Hand(player);
            _placed = false;
        }

        /// <summary>La main gauche du corps (mêmes noms d'os que <c>GearLook</c>) ; null pour un corps simple.</summary>
        private static Transform Hand(Transform player)
        {
            foreach (Transform t in player.GetComponentsInChildren<Transform>())
            {
                string n = t.name ?? "", low = n.ToLowerInvariant();
                if (n.EndsWith("LeftHand", System.StringComparison.Ordinal) || low == "hand.l" || low == "hand_l" || low.EndsWith(":hand_l", System.StringComparison.Ordinal)) return t;
            }
            return null;
        }

        private void LateUpdate()
        {
            if (_player == null) return;
            Vector3 heading = _player.forward;
            heading.y = 0f;
            Heading = heading = heading.sqrMagnitude > 0.001f ? heading.normalized : Vector3.forward;
            var side = new Vector3(-heading.z, 0f, heading.x);   // la gauche du héros
            Vector3 grip = _hand != null ? _hand.position + side * 0.07f : _player.position + side * 0.42f + Vector3.up * 0.82f;
            float dt = Time.deltaTime;
            if (!_placed || dt <= 0f) _last = grip;
            float speed = dt > 0f ? Vector3.Dot(grip - _last, heading) / dt : 0f;
            _last = grip;
            _placed = true;
            _swing = Mathf.Lerp(_swing, Mathf.Clamp(speed * 3f, -14f, 14f), Mathf.Clamp01(dt * 6f));
            transform.position = grip + heading * Forward + Vector3.up * Forward * 0.35f;
            transform.rotation = Quaternion.LookRotation(heading, Vector3.up) * Quaternion.Euler(_swing + Tilt, 0f, 0f);
        }
    }
}
