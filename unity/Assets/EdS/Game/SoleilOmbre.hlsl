// V3.29.0 (campagne des Vallons : « un fil bleu-noir descend des collines lointaines ») : le soleil avec son ombre portée, comme les matières d'URP le lisent.
//
// Au-delà des cascades d'ombre, URP lit une cinquième matrice, vide sauf une case : la profondeur cherchée dans la carte d'ombre y est le z du MONDE du point
// (MainLightShadowCasterPass : « no-op WorldToShadow matrix », m22 = 1). GetMainLight(coord) seul prend alors tout point dont le z est entre 0 et 1 m pour un point
// de la carte, et le met à l'ombre dès que le coin de la carte porte une ombre : un trait sombre le long de z = 0, d'un bout à l'autre du monde. Les matières d'URP
// l'effacent par le fondu de la fin des ombres (GetMainLightShadowFade) ; nos shaders l'oubliaient. Ce fondu adoucit aussi la fin des ombres sur le sol et l'herbe.
#ifndef EDS_SOLEIL_OMBRE_INCLUDED
#define EDS_SOLEIL_OMBRE_INCLUDED

Light EdsSoleil(float3 positionWS)
{
    Light soleil = GetMainLight(TransformWorldToShadowCoord(positionWS));
    soleil.shadowAttenuation = lerp(soleil.shadowAttenuation, half(1.0), GetMainLightShadowFade(positionWS));
    return soleil;
}
#endif
