// V3.28.1 : flammes, halos, braises, poussières, gouttes et jour des dessous (« EdS/Lueurs »), tous dans un seul maillage : le processeur ne calcule rien, la carte
// fait tout bouger d'après l'heure et un tirage par élément. Lu tel quel par l'aperçu hors de Unity (scripts/atelier/dessous_objets/apercu.py).
#ifndef EDS_LUEURS_INCLUDED
#define EDS_LUEURS_INCLUDED

// Genres (DungeonGlint, dans le même ordre).
#define LUEUR_FLAMME 0.0
#define LUEUR_HALO 1.0
#define LUEUR_BRAISE 2.0
#define LUEUR_POUSSIERE 3.0
#define LUEUR_GOUTTE 4.0
#define LUEUR_JOUR 5.0
#define LUEUR_ECLAT 6.0
#define LUEUR_BRUME 7.0
#define LUEUR_FUMEE 8.0
#define LUEUR_RIDEAU 9.0

float4 _EdsLueurs;   // force des flammes et de leurs halos, force du jour des portes, force de la brume et de la poussière, force de tout

float LueurHasard(float a) { return frac(sin(a * 12.9898 + 4.1414) * 43758.5453); }

float LueurBruit(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = LueurHasard(i.x + i.y * 57.0), b = LueurHasard(i.x + 1.0 + i.y * 57.0), c = LueurHasard(i.x + (i.y + 1.0) * 57.0), d = LueurHasard(i.x + 1.0 + (i.y + 1.0) * 57.0);
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

// Une flamme vacille : doux la plupart du temps, un creux de temps en temps. Le même calcul que DungeonGlow.Flicker (les lumières le suivent).
float LueurVacille(float graine, float temps)
{
    float t = temps + graine * 37.0;
    return 0.90 + 0.055 * sin(t * 7.3) + 0.035 * sin(t * 13.1 + 1.7) + 0.05 * sin(t * 2.1 + graine * 9.0) - 0.10 * saturate(sin(t * 0.83) * 6.0 - 5.2);
}

/// Place du coin dans le monde, et force de l'élément à cet instant. coin : −1 à 1 ; genre et graine ; taille : largeur, hauteur, course (m) et base (m) ;
/// axe : direction du rai de jour (longueur comprise). droite et haut : axes de la caméra.
float3 LueurPlace(float3 centre, float2 coin, float genre, float graine, float4 taille, float3 axe, float3 oeil, float3 droite, float3 haut, float temps, out float force)
{
    force = 1.0;
    float3 vers = normalize(oeil - centre);
    float3 cote = normalize(cross(float3(0.0, 1.0, 0.0), float3(vers.x, 0.0, vers.z) + float3(1e-4, 0.0, 0.0)));
    if (genre < 0.5)   // flamme : debout, tournée vers l'œil autour de la verticale ; le pied reste en place
    {
        float v = LueurVacille(graine, temps), monte = coin.y * 0.5 + 0.5;
        force = v * _EdsLueurs.x;
        return centre + cote * (coin.x * taille.x * 0.5 + monte * monte * taille.x * 0.35 * sin(temps * 3.1 + graine * 20.0)) + float3(0.0, 1.0, 0.0) * ((monte - 0.18) * taille.y * (0.72 + 0.31 * v)) + vers * 0.02;
    }
    if (genre < 1.5)   // halo : face à l'œil, assez en avant (V3.28.2) pour passer devant le poteau ou le mur qui porte la lampe ; il s'efface tout près de l'œil
    {
        force = LueurVacille(graine, temps) * _EdsLueurs.x * saturate(distance(oeil, centre) - 0.5);
        return centre + (droite * coin.x + haut * coin.y) * taille.x * 0.5 + vers * min(0.40, taille.x * 0.45);
    }
    if (genre < 2.5)   // braise qui s'envole
    {
        float vie = frac(temps * (0.22 + 0.2 * graine) + graine * 7.0), tirage = LueurHasard(floor(temps * (0.22 + 0.2 * graine) + graine * 7.0) + graine * 91.0);
        force = saturate(1.0 - vie) * step(0.45, tirage) * _EdsLueurs.x;
        float3 vol = float3(sin(vie * 9.0 + graine * 40.0) * 0.10 * vie, vie * taille.z, cos(vie * 7.0 + tirage * 30.0) * 0.10 * vie);
        return centre + vol + (droite * coin.x + haut * coin.y) * taille.x * (1.0 - 0.6 * vie);
    }
    if (genre < 3.5)   // poussière : elle flotte dans sa boule et ne se voit que par moments
    {
        float3 flotte = float3(sin(temps * 0.13 + graine * 61.0) + 0.4 * sin(temps * 0.37 + graine * 17.0), 0.7 * sin(temps * 0.17 + graine * 83.0), cos(temps * 0.11 + graine * 29.0) + 0.4 * cos(temps * 0.31 + graine * 43.0)) * taille.z * 0.5;
        force = (0.35 + 0.65 * saturate(sin(temps * 0.6 + graine * 50.0))) * _EdsLueurs.z;
        return centre + flotte + (droite * coin.x + haut * coin.y) * taille.x;
    }
    if (genre < 4.5)   // goutte : elle perle, tombe, et recommence plus tard
    {
        float duree = 3.0 + 6.0 * graine, age = frac(temps / duree + graine * 5.0) * duree, chute = max(age - 0.6, 0.0), tombe = 4.9 * chute * chute;
        force = step(tombe, taille.z) * 0.9;
        return centre + float3(0.0, -min(tombe, taille.z), 0.0) + cote * (coin.x * taille.x) + float3(0.0, 1.0, 0.0) * (coin.y * taille.y * saturate(0.12 + chute * 2.2));
    }
    if (genre < 5.5)   // rai de jour, autour de son axe
    {
        float3 sens = normalize(axe), travers = normalize(cross(sens, oeil - centre));
        // V3.28.2 : un rai où l'œil se trouve ne se voit pas ; sans cela, à l'entrée, trois rais l'un sur l'autre blanchissaient l'image.
        float carre = max(dot(axe, axe), 0.01), pres = distance(oeil, centre + axe * saturate(dot(oeil - centre, axe) / carre));
        force = _EdsLueurs.y * (0.93 + 0.07 * sin(temps * 0.21 + graine * 6.0)) * smoothstep(0.6, 2.8, pres);
        return centre + axe * (coin.y * 0.5 + 0.5) + travers * (coin.x * taille.x * lerp(0.45, 1.0, coin.y * 0.5 + 0.5));
    }
    if (genre < 6.5)   // éclat de cristal : un scintillement bref
    {
        float bat = saturate(sin(temps * (0.5 + 0.7 * graine) + graine * 70.0) * 7.0 - 6.0);
        force = bat;
        return centre + (droite * coin.x + haut * coin.y) * taille.x * (0.5 + 0.5 * bat) + vers * 0.08;
    }
    if (genre < 7.5)   // brume basse : à plat, elle glisse
    {
        force = _EdsLueurs.z;
        return centre + float3(sin(temps * 0.05 + graine * 30.0) * 0.8 + coin.x * taille.x * 0.5, 0.0, cos(temps * 0.04 + graine * 50.0) * 0.8 + coin.y * taille.y * 0.5);
    }
    UNITY_BRANCH
    if (genre > 8.5)   // rideau d'eau : droit sur sa porte ; il s'efface quand l'œil s'approche ou passe derrière
    {
        float devant = dot(oeil - centre, axe);
        force = smoothstep(0.8, 3.4, devant) * (0.22 + 0.78 * _EdsLueurs.y);
        return centre + cross(float3(0.0, 1.0, 0.0), axe) * (coin.x * taille.x * 0.5) + float3(0.0, 1.0, 0.0) * ((coin.y * 0.5 + 0.5) * taille.y);
    }
    // fumée fine
    float age = frac(temps * 0.16 + graine), monte = age * taille.z;
    force = saturate(age * 6.0) * (1.0 - age) * _EdsLueurs.x;
    return centre + float3(sin(age * 5.0 + graine * 40.0) * 0.14 * age, monte, cos(age * 4.0 + graine * 20.0) * 0.10 * age) + (droite * coin.x + haut * coin.y) * taille.x * (0.45 + 1.1 * age);
}

/// Forme de l'élément au pixel (0 : rien) ; couleur : celle de l'élément.
float3 LueurForme(float2 coin, float genre, float graine, float3 couleur, float temps)
{
    float r2 = dot(coin, coin);
    if (genre < 0.5)
    {
        // Une langue : large au pied, pointue, mangée par un bruit qui monte ; cœur presque blanc, bords orangés, pied bleuté.
        float y = coin.y * 0.5 + 0.5, bruit = LueurBruit(float2(coin.x * 2.2 + graine * 40.0, y * 3.2 - temps * 3.4)) - 0.5;
        float large = 0.78 * sqrt(saturate(y * 5.0)) * pow(saturate(1.0 - y), 0.75) + 0.02;
        float bord = abs(coin.x + bruit * 0.85 * y) / large;
        float corps = saturate(1.35 - bord * 1.35), coeur = saturate(1.0 - bord * 1.9) * saturate(1.15 - y * 1.25);
        float vif = couleur.r / 2.34;   // 1 pour une torche (2,6 × un vacillement moyen de 0,9) : cœur et pied s'éteignent avec le reste (distance, réglage, noir)
        return (couleur * corps * corps * 1.5 + (float3(1.0, 0.82, 0.48) * coeur * coeur * 2.2 + float3(0.10, 0.16, 0.42) * corps * saturate(1.0 - y * 7.0) * 0.6) * vif) * saturate(y * 12.0);
    }
    if (genre < 1.5) { float d = saturate(1.0 - sqrt(r2)); d *= d; return couleur * (d * 0.34 + d * d * d * 0.85); }   // V3.28.2 : une pointe qui se fond, pas un disque
    if (genre < 2.5 || (genre > 2.5 && genre < 3.5)) { float d = saturate(1.0 - r2); return couleur * d * d; }
    if (genre < 4.5) return couleur * saturate(1.0 - coin.x * coin.x) * saturate(1.0 - coin.y * coin.y);
    if (genre < 5.5)
    {
        float y = coin.y * 0.5 + 0.5, bande = 0.7 + 0.5 * LueurBruit(float2(coin.x * 3.0 + graine * 9.0, temps * 0.05));
        float d = saturate(1.0 - coin.x * coin.x);
        return couleur * (d * d * bande * (1.0 - y) * (1.0 - y) * smoothstep(0.0, 0.35, y) * 1.4);
    }
    if (genre < 6.5) { float croix = saturate(1.0 - abs(coin.x * coin.y) * 26.0) * saturate(1.0 - r2); return couleur * (croix * croix * 0.7 + saturate(1.0 - r2 * 9.0)); }
    if (genre < 7.5)
    {
        float d = saturate(1.0 - r2), n = LueurBruit(coin * 2.1 + graine * 31.0 + temps * 0.05) * 0.65 + LueurBruit(coin * 5.3 - temps * 0.07 + graine * 11.0) * 0.35;
        return couleur * (d * d * d * saturate(n * 1.9 - 0.45));
    }
    UNITY_BRANCH
    if (genre > 8.5)
    {
        // Des filets qui tombent, serrés, sur des nappes plus lentes ; les bords et le haut se fondent, le pied mousse. Jamais plus clair que sa couleur.
        float y = coin.y * 0.5 + 0.5, x = coin.x + 0.03 * sin(y * 5.0 + temps * 0.7 + graine * 9.0);
        float filets = LueurBruit(float2(x * 26.0 + graine * 50.0, y * 2.6 + temps * 2.3)) * 0.6 + LueurBruit(float2(x * 61.0 - graine * 31.0, y * 5.0 + temps * 3.4)) * 0.4;
        float nappes = LueurBruit(float2(x * 6.0 + graine * 17.0, y * 0.8 + temps * 0.9)), pied = saturate(1.0 - y * 6.0) * LueurBruit(float2(coin.x * 14.0, y * 9.0 - temps * 1.2));
        float bords = (1.0 - smoothstep(0.72, 1.0, abs(coin.x))) * (1.0 - smoothstep(0.80, 1.0, y)) * smoothstep(0.02, 0.13, y);   // et le sol ne le coupe pas net
        return couleur * (saturate(0.10 + filets * filets * 1.15 * (0.35 + nappes) + 0.5 * pied) * bords);
    }
    float f = saturate(1.0 - r2), m = LueurBruit(coin * 1.7 + float2(graine * 23.0, -temps * 0.4));
    return couleur * (f * f * (0.3 + 0.9 * m));
}

#endif
