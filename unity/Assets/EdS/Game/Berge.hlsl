// V3.29.1 : la terre des rives et des chemins lointains, calcul seul, lu par Berge.shader et, tel quel, par le rendu de contrôle hors de Unity
// (scripts/atelier/rives/apercu.py) : rien d'URP ici ; pas de nombre sans point décimal.
#ifndef EDS_BERGE_INCLUDED
#define EDS_BERGE_INCLUDED

float BergeHasard(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
float BergeBruit(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(BergeHasard(i), BergeHasard(i + float2(1.0, 0.0)), f.x), lerp(BergeHasard(i + float2(0.0, 1.0)), BergeHasard(i + float2(1.0, 1.0)), f.x), f.y);
}

half BergeGrain(float2 p) { return half(BergeBruit(p * 3.3) * 0.55 + BergeBruit(p * 11.0) * 0.45); }

// Opacité : celle du maillage (EdS.Runtime/ShoreLooks, PathLooks), dont un grain fin ronge le bord ; rien sous 0,25, tout à 0,75.
// `ronge` : 1 sur la terre ; bien moins sur le voile des hauts-fonds, où ce grain ferait de l'écume.
half BergeOpacite(half alpha, half grain, half ronge)
{
    return smoothstep(0.25h, 0.75h, alpha + (grain - 0.5h) * 0.9h * ronge * (1.0h - abs(2.0h * alpha - 1.0h)));
}

// Couleur : celle du maillage, avec le relief de la photo de terre (`photo`, divisée par sa moyenne : 1 au milieu), et des graviers clairs par endroits.
half3 BergeTeinte(float2 p, half3 couleur, half3 photo, half grain, half ronge)
{
    half3 c = couleur * lerp(half3(1.0h, 1.0h, 1.0h), photo, 0.75h * ronge);
    half gravier = smoothstep(0.70h, 0.86h, half(BergeBruit(p * 17.0))) * smoothstep(0.45h, 0.70h, half(BergeBruit(p * 0.8 + 31.0)));
    return lerp(c, max(couleur * 1.45h, half3(0.095h, 0.084h, 0.064h)) * (0.75h + 0.5h * grain), gravier * 0.7h * ronge);
}
#endif
