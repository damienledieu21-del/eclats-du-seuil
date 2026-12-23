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

// Hauteur (m) de la nappe au-dessus du sol : `pose` de près ; au loin, l'écart que Unity s'autorise en simplifiant le sol (`pixels`, SnowSheet), à
// `distance` m d'une caméra dont un pixel couvre `pixel` m à un mètre ; bornée.
float NeigeHauteur(float pose, float pixels, float distance, float pixel, float borne)
{
    return pose + min(borne, pixels * pixel * distance);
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
