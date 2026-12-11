using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.15.4 : fait défiler vers le bas la texture de filets d'eau d'une chute (<see cref="WaterfallLooks.Scroll"/>, d'après l'heure de
    /// l'affichage : plusieurs chutes sur le même matériau donnent le même décalage) et l'assombrit la nuit (la nappe n'est pas éclairée).
    /// Aucune allocation par image. Le maillage de la nappe est détruit avec elle ; le matériau, partagé, reste. Affichage seulement.
    /// </summary>
    public sealed class WaterfallFlow : MonoBehaviour
    {
        internal Material Water;
        internal Mesh Sheet;

        /// <summary>Clarté de la nappe en pleine nuit (part de celle du jour).</summary>
        internal const float NightLight = 0.32f;

        private static readonly int MainTex = Shader.PropertyToID("_MainTex"), Intensity = Shader.PropertyToID("_Intensity");

        private void Update()
        {
            if (Water == null) return;
            Water.SetTextureOffset(MainTex, new Vector2(0f, (float)WaterfallLooks.Scroll(Time.time)));
            Water.SetFloat(Intensity, Mathf.Lerp(1f, NightLight, StyleWorld.NightShare));
        }

        private void OnDestroy()
        {
            if (Sheet != null) Destroy(Sheet);
        }
    }
}
