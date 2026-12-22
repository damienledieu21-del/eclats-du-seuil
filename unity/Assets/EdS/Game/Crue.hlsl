// Eau d'une crue : calcul seul (essai du 22 décembre 2026 : la crue était « un tapis tressé »). Ce fichier est lu tel quel par Crue.shader
// et par le rendu de contrôle hors de Unity (scripts/apercu_rendu.py) : ne rien y mettre qui dépende d'URP, ni nombre sans point décimal.
//
// Pourquoi le quadrillage : l'ancienne eau répétait tous les 2,2 m une petite carte d'ondes régulières, deux fois (les deux couches se croisaient
// en damier), avec des pentes de plus de 45 degrés, et chaque pente renvoyait un morceau net du ciel clair. Ici : aucune image qui se répète (un
// bruit continu), étiré dans le sens du courant, tordu, des pentes douces, et chaque couche s'efface quand elle devient plus fine que le pixel.
#ifndef EDS_CRUE_INCLUDED
#define EDS_CRUE_INCLUDED

#define CRUE_TOUR 289.0

float CrueHasard(float2 p)
{
    p = p - floor(p / CRUE_TOUR) * CRUE_TOUR;
    float3 q = frac(float3(p.x, p.y, p.x) * float3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

// Bruit de valeur : la valeur (0 à 1), puis sa pente selon x et y.
float3 CrueBruit(float2 p)
{
    float2 i = floor(p), f = frac(p);
    float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0), du = 30.0 * f * f * (f * (f - 2.0) + 1.0);
    float a = CrueHasard(i), b = CrueHasard(i + float2(1.0, 0.0)), c = CrueHasard(i + float2(0.0, 1.0)), d = CrueHasard(i + float2(1.0, 1.0));
    float k = a - b - c + d;
    return float3(a + (b - a) * u.x + (c - a) * u.y + k * u.x * u.y, du.x * (b - a + k * u.y), du.y * (c - a + k * u.x));
}

// Une couche de vagues emportée par le courant : `taille` (m, le long et en travers), `vitesse` (m/s), `biais` (elle court un peu de travers).
// Rend la hauteur (-0,5 à 0,5) et la pente (par mètre).
float3 CrueCouche(float2 flot, float2 taille, float biais, float vitesse, float temps, float pixel)
{
    float2 p = float2(flot.x, flot.y + flot.x * biais) / taille;
    p.x -= frac(vitesse * temps / (taille.x * CRUE_TOUR)) * CRUE_TOUR;
    float3 n = CrueBruit(p);
    float voir = saturate(1.6 - pixel * 2.2 / taille.y);
    float2 g = n.yz / taille;
    return float3(n.x - 0.5, g.x + g.y * biais, g.y) * voir;
}

struct CrueEau
{
    float2 pente;     // le long du courant, en travers
    float ecume;      // 0 à 1
    float limon;      // 0 (brun sombre) à 1 (boue claire)
    float opacite;    // 0 à 1
};

// flot : place dans le courant (m, le long puis en travers) ; fond : hauteur d'eau (m) ; courant, remous : 0 à 1 ; pierres : écume autour des
// pierres (0 à 1) ; pixel : taille d'un pixel sur l'eau (m).
CrueEau CrueCalcul(float2 flot, float fond, float courant, float remous, float pierres, float temps, float pixel)
{
    CrueEau eau;
    // Le courant serpente : tout le reste est tordu par un grand bruit lent.
    float3 detour = CrueCouche(flot, float2(9.0, 3.2), 0.0, 1.1, temps, pixel);
    float2 q = flot + float2(detour.z * 0.5, detour.x * 1.5);
    float vif = 0.45 + 0.55 * courant;
    float3 houle = CrueCouche(q, float2(3.4, 1.15), 0.16, 2.4, temps, pixel);
    float3 clapot = CrueCouche(q + 17.0, float2(1.25, 0.46), -0.22, 3.2, temps, pixel);
#ifdef CRUE_LEGER
    float3 rides = float3(0.0, 0.0, 0.0);   // téléphone : deux couches de moins
#else
    float3 rides = CrueCouche(q + 43.0, float2(0.42, 0.2), 0.3, 3.7, temps, pixel);
#endif
    // Les vagues debout du gué : presque sur place, serrées.
    float3 debout = CrueCouche(q + 71.0, float2(0.95, 1.3), 0.1, 0.35, temps, pixel) * remous;
    eau.pente = (houle.yz * 0.3 + clapot.yz * 0.11 + rides.yz * 0.036) * vif + debout.yz * 0.18;

    // La boue : de longues traînées dans le sens du courant.
    float trainee = CrueCouche(q + 9.0, float2(11.0, 0.9), 0.02, 2.8, temps, pixel).x;
    eau.limon = saturate(0.42 + trainee * 0.95 + houle.x * 0.45 - courant * 0.12);

    // L'écume : filets étirés, crêtes du gué, liseré de la berge, collier des pierres ; mangée par un grain fin.
    float grain = CrueCouche(q + 29.0, float2(0.95, 0.4), -0.1, 2.9, temps, pixel).x * 0.8;
#ifndef CRUE_LEGER
    grain += CrueCouche(q + 5.0, float2(0.3, 0.16), 0.2, 3.0, temps, pixel).x;
#endif
    float filet = CrueCouche(q + 57.0, float2(6.5, 0.42), 0.05, 3.0, temps, pixel).x;
    float filets = smoothstep(0.2, 0.42, filet + clapot.x * 0.35 + remous * 0.1) * (0.2 + 0.8 * courant);
    float cretes = smoothstep(0.12, 0.4, debout.x + houle.x * 0.6 + clapot.x * 0.4) * remous;
    float berge = smoothstep(0.0, 0.02, fond) * (1.0 - smoothstep(0.02, 0.075, fond + detour.x * 0.06)) * saturate(0.45 + filet * 1.6);
    // Là où l'eau vive frotte l'eau étalée sur l'herbe : la limite du lit se lit.
    float couture = saturate(1.0 - abs(courant - 0.62) / 0.3) * smoothstep(-0.12, 0.25, filet + clapot.x * 0.5) * 0.6;
    float masse = max(max(filets, cretes), max(max(berge, couture), pierres));
    eau.ecume = masse * smoothstep(-0.28, 0.3, grain + masse * 0.45 - 0.1);

    // Au bord, un film d'eau : l'herbe se voit dessous.
    float film = smoothstep(0.0, 0.24, fond);
    eau.opacite = saturate(smoothstep(0.0, 0.035, fond) * lerp(0.3, 0.95, film) + eau.ecume * 0.55 * smoothstep(0.0, 0.02, fond));
    return eau;
}

// L'écume autour d'une pierre : place du point par rapport à elle dans le courant (m, le long vers l'aval, en travers), son rayon (m).
// Un bourrelet en amont, un sillage qui s'ouvre et se meurt en aval.
float CruePierre(float2 ecart, float rayon, float temps)
{
    float d = length(ecart) / rayon;
    float collier = smoothstep(0.8, 1.05, d) * (1.0 - smoothstep(1.1, 1.75, d)) * (ecart.x < 0.0 ? 1.0 : 0.7);
    float aval = ecart.x / rayon, large = 0.75 + aval * 0.22;
    float bras = 1.0 - smoothstep(0.0, 0.5, abs(abs(ecart.y / rayon) - large));
    float sillage = aval > 0.0 ? bras * exp(-aval * 0.28) : 0.0;
    return max(collier, sillage * 0.85);
}

// La couleur : `soleil` (couleur × intensité × ombre), `versSoleil`, `ambiance` (ciel d'en haut), `ciel` (ciel vu en reflet, flou), `normale` et
// `regard` en coordonnées du monde.
float3 CrueCouleur(CrueEau eau, float fond, float3 normale, float3 regard, float3 versSoleil, float3 soleil, float3 ambiance, float3 ciel)
{
    float3 sombre = float3(0.105, 0.066, 0.034), boue = float3(0.33, 0.225, 0.125), herbe = float3(0.26, 0.2, 0.1);
    float3 corps = lerp(sombre, boue, eau.limon);
    corps = lerp(herbe, corps, smoothstep(0.02, 0.22, fond));
    float face = saturate(dot(normale, versSoleil));
    float3 lumiere = ambiance + soleil * (0.2 + 0.8 * face) * 0.75;
    float rasant = pow(1.0 - saturate(dot(normale, regard)), 3.5);
    float3 eclat = soleil * pow(saturate(dot(normale, normalize(versSoleil + regard))), 70.0) * 0.5;
    float3 couleur = lerp(corps * lumiere, ciel, (0.05 + 0.6 * rasant) * (1.0 - eau.ecume)) + eclat * (1.0 - eau.ecume);
    float3 mousse = float3(0.7, 0.62, 0.48) * (ambiance + soleil * (0.35 + 0.65 * face) * 0.7);
    return lerp(couleur, mousse, eau.ecume * 0.9);
}
#endif
