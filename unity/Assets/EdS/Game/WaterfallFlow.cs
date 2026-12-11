using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.15.4 : fait défiler vers le bas la texture de filets d'eau d'une chute (<see cref="WaterfallLooks.Scroll"/>, d'après un temps de
    /// flot : plusieurs chutes sur le même matériau donnent le même décalage) et l'assombrit la nuit (la nappe n'est pas éclairée).
    /// V3.15.7 (demande de Damien du 11 décembre 2026 : la chute gèle en hiver) : le taux de gel (<see cref="WaterfallLooks.Freeze"/>, d'après
    /// la glace de la saison montrée, <see cref="SeasonView"/> : 0 sans saison) ralentit le temps de flot (figé une fois gelé : aucun saut
    /// quand le gel change, le défilement reprend là où il était), teinte la nappe de glace bleu pâle et plus opaque (le matériau est
    /// partagé : la teinte n'est écrite qu'à un changement), et éteint brume, écume et grondement (posés seulement à un changement du gel).
    /// Aucune allocation par image. Le maillage de la nappe est détruit avec elle ; le matériau, partagé, reste. Affichage seulement.
    /// </summary>
    public sealed class WaterfallFlow : MonoBehaviour
    {
        internal Material Water;
        internal Mesh Sheet;

        /// <summary>V3.15.7 : brume et écume (null : sans), leur débit de plein été (bouffées par seconde), le grondement (null : sans) et son volume de base.</summary>
        internal ParticleSystem Mist, Foam;
        internal float MistRate, FoamRate, RumbleBase;
        internal AudioSource Rumble;

        /// <summary>Clarté de la nappe en pleine nuit (part de celle du jour).</summary>
        internal const float NightLight = 0.32f;

        private static readonly int MainTex = Shader.PropertyToID("_MainTex"), Intensity = Shader.PropertyToID("_Intensity"),
            Tint = Shader.PropertyToID("_Tint"), Opacity = Shader.PropertyToID("_Opacity");

        // Le temps de flot (s), commun à toutes les chutes (une avance par image) ; le gel appliqué au matériau partagé (-1 : rien d'écrit).
        private static double _flowTime;
        private static int _flowFrame = -1;
        private static float _tinted = -1f;

        private float _frozen = -1f;   // le gel appliqué aux particules et au son de cette chute (-1 : rien d'appliqué)

        /// <summary>Le taux de gel montré (0 : coule) d'après la glace de la saison montrée ; 0 sans saison.</summary>
        internal static float Frozen() => SeasonView.HasLook ? (float)WaterfallLooks.Freeze(SeasonView.Shown.Ice) : 0f;

        private void Update()
        {
            if (Water == null) return;
            float freeze = Frozen();
            if (_flowFrame != Time.frameCount)
            {
                _flowFrame = Time.frameCount;
                _flowTime += Time.deltaTime * WaterfallLooks.FlowSpeed(freeze);
            }
            Water.SetTextureOffset(MainTex, new Vector2(0f, (float)WaterfallLooks.Scroll(_flowTime)));
            Water.SetFloat(Intensity, Mathf.Lerp(1f, NightLight, StyleWorld.NightShare));
            if (_tinted != freeze)
            {
                _tinted = freeze;
                (double r, double g, double b, double mix, double opacity) = WaterfallLooks.Tint(freeze);
                Water.SetColor(Tint, new Color((float)r, (float)g, (float)b, (float)mix));
                Water.SetFloat(Opacity, (float)opacity);
            }
            if (_frozen == freeze) return;
            _frozen = freeze;
            float spray = (float)WaterfallLooks.Spray(freeze);
            if (Mist != null)
            {
                ParticleSystem.EmissionModule emission = Mist.emission;
                emission.rateOverTime = MistRate * spray;
            }
            if (Foam != null)
            {
                ParticleSystem.EmissionModule emission = Foam.emission;
                emission.rateOverTime = FoamRate * spray;
            }
            if (Rumble != null) SoundMixer.Retrack(Rumble, RumbleBase * (float)WaterfallLooks.Rumble(freeze));
        }

        private void OnDestroy()
        {
            if (Sheet != null) Destroy(Sheet);
        }
    }
}
