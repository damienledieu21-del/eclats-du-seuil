// La nappe de neige du sol : calcul seul, lu tel quel par Neige.shader et par le rendu de contrôle hors de Unity (scripts/apercu_rendu.py) : ne rien y
// mettre qui dépende d'URP, ni nombre sans point décimal. Essai du 23 décembre 2026 (« la neige trouée sur la place du Bourg »).
#ifndef EDS_NEIGE_SOL_INCLUDED
#define EDS_NEIGE_SOL_INCLUDED

float NeigeHasard(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

float NeigeBruit(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(NeigeHasard(i), NeigeHasard(i + float2(1.0, 0.0)), f.x), lerp(NeigeHasard(i + float2(0.0, 1.0)), NeigeHasard(i + float2(1.0, 1.0)), f.x), f.y);
}

// Hauteur (m) de la nappe au-dessus du sol (SnowSheet.LiftAt) : `pose` jusqu'à 28 m ; au-delà, elle monte avec la distance, au moins de l'écart que Unity
// s'autorise en simplifiant le sol (`pixels`, d'une caméra dont un pixel couvre `pixel` m à un mètre), de `borne` m au plus. `sol` : hauteur du sol ;
// l'eau est à -0,3 m et le fond de son lit à -1 m : rien ne s'y lève, la neige ne passe jamais au-dessus de l'eau mince du bord (le fossé du Bourg,
// plus profond, est à sec).
float NeigeHauteur(float pose, float pixels, float distance, float pixel, float borne, float sol)
{
    float sec = max(smoothstep(-0.3, -0.12, sol), 1.0 - smoothstep(-1.15, -1.02, sol));
    return (pose + min(borne, max(0.0, distance - 28.0) * max(0.0035, pixels * pixel))) * sec;
}

// Part de neige gardée sur un chemin de terre battue : `chemin` (0 à 1, peinture du sol, floue sur ses bords). On y marche : la neige y est tassée, plus
// mince par endroits, avec un bord fondu et irrégulier ; elle ne disparaît jamais.
float NeigeTassee(float2 p, float chemin)
{
    float grain = NeigeBruit(p * 0.9) * 0.55 + NeigeBruit(p * 3.7) * 0.45;
    float trace = smoothstep(0.2, 0.95, chemin + (grain - 0.5) * 0.7);
    return 1.0 - trace * lerp(0.2, 0.62, smoothstep(0.35, 0.8, grain));
}
#endif
