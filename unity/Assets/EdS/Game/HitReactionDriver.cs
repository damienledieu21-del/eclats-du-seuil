using UnityEngine;

namespace EdS.Game
{
    /// <summary>V3.27.0 : pose les réactions après les animations de l'image (<c>LateUpdate</c>).</summary>
    public sealed class HitReactionDriver : MonoBehaviour
    {
        internal HitReactions Owner;

        private void LateUpdate() => Owner?.Pose();
    }
}
