// V3.29.2 : la rase campagne (arbres, haies, murets, rochers, meules), calcul seul, lu par Campagne.shader et, tel quel, par le rendu de contrôle hors de Unity
// (scripts/atelier/campagne/apercu.py) : rien d'URP ici, que les macros de textures ; pas de nombre sans point décimal.
#ifndef EDS_CAMPAGNE_INCLUDED
#define EDS_CAMPAGNE_INCLUDED

#include "FeuilleLumiere.hlsl"

TEXTURE2D(_EdsCampagneFeuilles); SAMPLER(sampler_EdsCampagneFeuilles);   // CountryImages : clarté, teinte, épaisseur, découpe de seize rameaux

// Posées par CountryView.
float4 _EdsCampagneEssences[13];   // CountryPalette : couleur de l'essence dans la saison, part de rameaux nus
float4 _EdsCampagneOeil;           // caméra (x, y, z), distance du relais entre les deux finesses (m)
float4 _EdsCampagneHeros;          // milieu du héros (x, y, z), rayon dégagé entre la caméra et lui (m)

// CountryMesh.Solid : au-delà, une pièce pleine (écorce, pierres, roche, foin) et non une feuille.
#define CAMPAGNE_PLEIN 512.0

// Taille d'une carte (0 : repliée, 1 : entière). De près et de loin se relaient carte par carte, chacune à son tirage ; ce qui passe entre la caméra et le héros
// (`coupe` : 1) ou tout contre la caméra se replie.
float CampagneTaille(float3 milieu, float tirage, float loin, float coupe)
{
    float relais = saturate((_EdsCampagneOeil.w - distance(milieu.xz, _EdsCampagneOeil.xz)) / (_EdsCampagneOeil.w * 0.3)) * 1.15;
    float taille = saturate((relais - tirage) * 7.0);
    taille = lerp(taille, 1.0 - taille, loin);
    float3 axe = _EdsCampagneHeros.xyz - _EdsCampagneOeil.xyz, vers = milieu - _EdsCampagneOeil.xyz;
    float t = saturate(dot(vers, axe) / max(dot(axe, axe), 0.01));
    float libre = smoothstep(_EdsCampagneHeros.w * 0.45, max(_EdsCampagneHeros.w, 0.01), length(vers - axe * t));
    libre = min(lerp(libre, 1.0, step(0.985, t)), smoothstep(0.5, 1.5, length(vers)));
    return taille * lerp(1.0, libre, coupe);
}

// Le vent : `poids` croît vers le bout des branches ; `temps` en secondes.
float3 CampagneVent(float3 milieu, float poids, float temps)
{
    float phase = dot(milieu.xz, float2(0.131, 0.217));
    float souffle = sin(temps * 1.1 + phase) * 0.6 + sin(temps * 2.5 + phase * 1.7) * 0.3;
    float frisson = sin(temps * 6.5 + dot(milieu, float3(1.7, 2.3, 1.1)));
    return float3(0.8 * souffle * 0.16 + frisson * 0.022, frisson * 0.012, 0.6 * souffle * 0.16 + frisson * 0.018) * poids;
}

// Où lire le rameau dans l'image ; l'hiver, chaque carte à son tour devient un rameau nu.
float2 CampagneRameau(float2 uv, float genre, float tirage)
{
    float rameau = floor(genre / 16.0 + 0.001), essence = genre - 16.0 * rameau;
    float nu = step(frac(tirage * 7.13 + 0.31), _EdsCampagneEssences[int(essence + 0.5)].a - 0.001);
    float dessous = rameau > 7.5 ? 10.0 : rameau > 2.5 ? 14.0 : rameau > 1.5 ? 13.0 : 12.0;
    rameau = lerp(rameau, dessous, nu);
    float rang = floor(rameau / 4.0 + 0.001);
    return (float2(rameau - 4.0 * rang, rang) + clamp(uv, 0.01, 0.99)) / 4.0;
}

// La couleur d'une feuille : `image` : le rameau lu ; `essence` : sa couleur ; `propre` : la teinte de l'arbre (0,5 : rien) ; `fleurs` : 1 pour la bruyère et le genêt.
half3 CampagneFeuille(half4 image, half3 essence, half3 propre, half fleurs)
{
    half3 c = lerp(essence, lerp(half3(0.052h, 0.066h, 0.028h), essence, smoothstep(0.34h, 0.72h, image.g)), fleurs);
    c *= 1.0h + (image.g - 0.5h) * half3(0.95h, 0.40h, -0.45h) * (1.0h - fleurs);
    return c * (propre * propre * 4.0h) * (0.16h + 1.68h * image.r);
}

// Écorce, pierres sèches, roche, foin : la couleur du sommet et un grain ; `grain`, `gros` : le bruit du sol (GroundImages.Noise) ; `pave` : ses pavés ; `haut` : face au ciel.
half3 CampagnePlein(half3 couleur, float matiere, half4 grain, half4 gros, half4 pave, half haut)
{
    half3 c = couleur * couleur;
    half3 ecorce = c * (0.50h + 1.00h * grain.r) * (0.80h + 0.40h * gros.g);
    // Le bouleau : des marques noires sur l'écorce blanche.
    ecorce *= lerp(1.0h, 0.22h, step(0.36h, c.r) * smoothstep(0.60h, 0.68h, grain.a));
    half3 roche = c * (0.62h + 0.42h * gros.r + 0.34h * grain.b);
    // Lichens et mousse sur le dessus.
    half mousse = saturate(haut * 1.3h - 0.45h + (gros.a - 0.5h) * 1.4h);
    roche = lerp(roche, half3(0.092h, 0.104h, 0.045h) * (0.7h + 0.6h * grain.g), mousse * 0.62h);
    half3 pierres = c * (0.66h + 0.58h * frac(pave.a * 7.0h)) * (0.78h + 0.44h * grain.b) * lerp(0.42h, 1.0h, smoothstep(0.08h, 0.40h, pave.b));
    pierres = lerp(pierres, half3(0.092h, 0.104h, 0.045h), mousse * 0.40h);
    half3 foin = c * (0.55h + 0.90h * grain.b) * (0.85h + 0.30h * gros.r);
    return matiere < 0.5 ? ecorce : matiere < 1.5 ? pierres : matiere < 2.5 ? roche : foin;
}

// La neige : ce qui regarde le ciel en est couvert, le reste givré, comme sur les arbres de l'atelier (Feuillage.shader).
half3 CampagneNeige(half3 teinte, half haut, half neige)
{
    half clarte = dot(teinte, half3(0.3h, 0.59h, 0.11h));
    half3 givre = lerp(teinte, clarte * half3(0.64h, 0.7h, 0.78h) + 0.10h, saturate(neige * 0.7h));
    return lerp(givre, half3(0.78h, 0.8h, 0.82h), saturate(neige * saturate(haut * 1.5h - 0.35h)));
}

// `ouvert` : part du ciel que voit ce point ; `ombre` : ce que la carte d'ombres laisse passer ; `traverse` : épaisseur de la feuille (0 : une pièce pleine).
half3 CampagneEclaire(half3 teinte, half3 normale, half3 vue, half3 vers, half3 soleil, half ombre, half3 ciel, half ouvert, half traverse, half feuille)
{
    half face = dot(normale, vers);
    half3 direct = soleil * (ombre * lerp(saturate(face), FeuilleFace(face), feuille) * lerp(1.0h, 0.42h + 0.58h * ouvert, feuille));
    half3 lumiere = teinte * (direct + lerp(ciel, FeuilleCiel(ciel), feuille) * (0.25h + 0.75h * ouvert));
    return lumiere + FeuilleTraverse(teinte, saturate(dot(-vue, vers)), face) * soleil * (ombre * traverse * feuille * (0.3h + 0.7h * ouvert));
}
#endif
