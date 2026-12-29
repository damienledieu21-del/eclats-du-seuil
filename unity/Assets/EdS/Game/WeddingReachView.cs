using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.25.7 : « Thibaut pose la main sur le banc, un instant. » Debout, dans sa pose calme, le bras droit va vers les places vides : après l'animation de
    /// chaque image, le haut du bras tourne jusqu'à ce que la main soit sur la ligne de <see cref="Target"/>. Aucun clip, aucun obstacle ; en douceur.
    /// </summary>
    public sealed class WeddingReachView : MonoBehaviour
    {
        private const float Seconds = 0.35f;

        private Transform _arm, _hand;
        private Vector3 _to;
        private float _weight;

        /// <summary>Ce que la main vise, ou null : le bras revient.</summary>
        public Vector3? Target { get; set; }

        /// <summary>Null sans squelette humain : il se tient seulement devant le banc.</summary>
        public static WeddingReachView Wear(GameObject body)
        {
            Animator animator = body != null ? body.GetComponentInChildren<Animator>() : null;
            if (animator == null || !animator.isHuman) return null;
            Transform arm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm), hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (arm == null || hand == null) return null;
            WeddingReachView view = body.AddComponent<WeddingReachView>();
            view._arm = arm;
            view._hand = hand;
            return view;
        }

        private void LateUpdate()
        {
            if (Target.HasValue) _to = Target.Value;
            _weight = Mathf.MoveTowards(_weight, Target.HasValue ? 1f : 0f, Time.deltaTime / Seconds);
            if (_weight <= 0f || _arm == null || _hand == null) return;
            Vector3 now = _hand.position - _arm.position, wanted = _to - _arm.position;
            if (now.sqrMagnitude < 1e-6f || wanted.sqrMagnitude < 1e-6f) return;
            _arm.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(now, wanted), _weight * _weight * (3f - 2f * _weight)) * _arm.rotation;
        }
    }
}
