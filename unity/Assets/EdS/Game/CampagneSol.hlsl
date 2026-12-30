// V3.29.2 : la teinte de la campagne sur le sol et sur l'herbe (parcelles, landes, creux, ombre des bosquets), la même pour Sol.shader et Herbe.shader. Calcul seul, lu tel
// quel par le rendu de contrôle hors de Unity (scripts/atelier/campagne/apercu.py).
#ifndef EDS_CAMPAGNE_SOL_INCLUDED
#define EDS_CAMPAGNE_SOL_INCLUDED

TEXTURE2D(_EdsCampagneTeinte);   // Countryside.Tint : facteurs / 4 à la racine carrée, part des taches du pré
float4 _EdsCampagnePlace;        // coin de l'image (x, z), 1 / largeur, 1 / profondeur ; 0 : pas de campagne, rien ne change
float _EdsCampagneForce;         // part montrée (0 à 1) : la teinte vient en fondu, une fois calculée

// Le facteur de couleur du pré au point du monde (rgb), et ce qui reste de ses taches (a) ; 1 partout sans campagne.
half4 CampagneSol(float2 monde)
{
    float2 uv = (monde - _EdsCampagnePlace.xy) * _EdsCampagnePlace.zw;
    half4 t = SAMPLE_TEXTURE2D_LOD(_EdsCampagneTeinte, sampler_LinearClamp, uv, 0.0);
    t.rgb = t.rgb * t.rgb * 4.0h;
    half dedans = half(step(max(abs(uv.x - 0.5), abs(uv.y - 0.5)), 0.4995) * step(0.0000001, _EdsCampagnePlace.z) * _EdsCampagneForce);
    return lerp(half4(1.0h, 1.0h, 1.0h, 1.0h), t, dedans);
}

// Les taches du pré se répètent tous les 67 m : au loin elles s'effacent, les nuances de la campagne, bien plus larges, prennent le relais.
half CampagneTaches(half part, float loin)
{
    return part * lerp(1.0h, 0.45h, half(saturate((loin - 60.0) / 160.0) * step(0.0000001, _EdsCampagnePlace.z) * _EdsCampagneForce));
}
#endif
