// V3.26.5 : la couleur de l'herbe, la même pour le sol (Sol.shader) et pour les touffes (Herbe.shader) : une touffe a la teinte du pré à son pied. Calcul seul, lu
// tel quel par le rendu de contrôle hors de Unity (scripts/atelier/sol/apercu.py) : rien d'URP ici, que les macros de textures ; pas de nombre sans point décimal.
#ifndef EDS_SOL_TEINTE_INCLUDED
#define EDS_SOL_TEINTE_INCLUDED

// Posées par GroundSkin.
TEXTURE2D(_EdsSolBruit); SAMPLER(sampler_EdsSolBruit);   // GroundImages.Noise : deux nuages, un grain, des touffes ; moyenne 0,5
half4 _EdsSolHerbe;    // rgb : teinte de l'herbe (1 : celle d'ici) ; a : force des taches (sèches, sombres)

// Mètres d'une répétition du bruit : grandes taches du pré, taches moyennes.
#define SOL_GRAND 67.0
#define SOL_MOYEN 19.0

// `grand`, `moyen` : le bruit à ces deux échelles ; `ombre` : à l'abri des murs (0 à 1). Lumière (espace Linéaire).
half3 SolHerbe(half4 grand, half4 moyen, half ombre)
{
    half sec = saturate((grand.r - 0.5h) * 2.6h + (moyen.g - 0.5h) * 1.5h - ombre * 0.4h);
    half gras = saturate((grand.g - 0.5h) * 2.4h + (moyen.r - 0.5h) * 1.3h + ombre * 0.30h);
    half3 c = half3(0.074h, 0.106h, 0.031h);
    c = lerp(c, half3(0.038h, 0.068h, 0.021h), saturate(gras * 0.95h * _EdsSolHerbe.a));
    c = lerp(c, half3(0.150h, 0.140h, 0.058h), saturate(sec * 0.75h * _EdsSolHerbe.a));
    return c * _EdsSolHerbe.rgb;
}
#endif
