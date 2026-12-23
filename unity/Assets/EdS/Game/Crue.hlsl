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
    float crete;      // 0 (creux) à 1 (pointe d'une vague)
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
    // Essai du 23 décembre 2026 (« une route goudronnée avec des bandes blanches », vue de la caméra du jeu, à 14 m) : le gros dos de l'eau et les
    // vagues, larges, donnent le relief de loin ; le clapot et les rides, celui de près.
    float3 dos = CrueCouche(q + 83.0, float2(4.6, 2.7), 0.3, 1.9, temps, pixel);
    float3 houle = CrueCouche(q, float2(1.9, 1.15), 0.24, 2.4, temps, pixel);
    float3 clapot = CrueCouche(q + 17.0, float2(0.8, 0.5), -0.3, 3.2, temps, pixel);
#ifdef CRUE_LEGER
    float3 rides = float3(0.0, 0.0, 0.0);   // téléphone : deux couches de moins
#else
    float3 rides = CrueCouche(q + 43.0, float2(0.3, 0.2), 0.3, 3.7, temps, pixel);
#endif
    // Les vagues debout du gué : presque sur place, serrées, en travers.
    float3 debout = CrueCouche(q + 71.0, float2(0.85, 1.5), 0.1, 0.35, temps, pixel) * remous;
    eau.pente = (dos.yz * 0.42 + houle.yz * 0.42 + clapot.yz * 0.22 + rides.yz * 0.07) * vif + debout.yz * 0.26;

    // La boue : brune partout, un peu plus claire sur le dos des vagues ; des nappes larges, sans traînées droites.
    float nappe = CrueCouche(q + 9.0, float2(8.0, 3.6), 0.35, 2.2, temps, pixel).x;
    eau.crete = saturate(0.5 + (dos.x * 0.7 + houle.x * 0.8 + clapot.x * 0.35) * vif + debout.x * 0.8);
    eau.limon = saturate(0.4 + nappe * 0.5 + (eau.crete - 0.5) * 0.55);

    // L'écume : des flocons et des moutons courts. `flocon` : le grain qui la casse partout, à deux tailles ; `banc` : elle vient par paquets.
    float flocon = CrueCouche(q + 29.0, float2(0.52, 0.36), -0.2, 2.9, temps, pixel).x;
#ifndef CRUE_LEGER
    flocon = flocon * 0.7 + CrueCouche(q + 5.0, float2(0.2, 0.15), 0.2, 3.0, temps, pixel).x * 0.6;
#endif
    float banc = CrueCouche(q + 57.0, float2(3.1, 2.1), -0.35, 2.0, temps, pixel).x;
    // Au milieu : quelques moutons, seulement à la pointe des vagues, là où le courant est fort.
    float moutons = smoothstep(0.62, 0.86, eau.crete + banc * 0.45 + flocon * 0.3) * 0.75 * courant;
    // Le gué : les vagues debout moussent, par paquets.
    float cretes = smoothstep(0.1, 0.42, debout.x + houle.x * 0.45 + banc * 0.4) * remous;
    // La rive : une frange cassée, plus large là où l'eau tourne.
    float berge = smoothstep(0.0, 0.03, fond) * (1.0 - smoothstep(0.04, 0.13, fond + detour.x * 0.09)) * smoothstep(-0.18, 0.3, banc + flocon * 0.5) * 0.8;
    // Là où l'eau vive frotte l'eau étalée sur l'herbe : des paquets de flocons, jamais une ligne.
    float remue = saturate(1.0 - abs(courant - 0.55 + detour.x * 0.5) / 0.34) * smoothstep(0.08, 0.36, banc + houle.x * 0.4) * 0.7;
    float masse = max(max(moutons, cretes), max(max(berge, remue), pierres));
    eau.ecume = masse * smoothstep(-0.12, 0.42, flocon * 1.25 + masse * 0.3 - 0.1) * (0.75 + 0.5 * saturate(clapot.x + 0.5));

    // Au bord, un film d'eau : l'herbe se voit dessous.
    float bord = fond + (detour.x * 0.05 + clapot.x * 0.03) * smoothstep(0.0, 0.05, fond);   // le bord ondule avec l'eau
    float film = smoothstep(0.02, 0.26, bord);
    eau.opacite = saturate(smoothstep(0.0, 0.11, bord) * lerp(0.35, 0.96, film) + eau.ecume * 0.5 * smoothstep(0.0, 0.05, fond));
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

// L'ombre portée sur l'eau : une eau trouble renvoie la lumière du dedans ; l'ombre d'un arbre y est douce, sans tache noire à bord net.
float CrueOmbre(float ombre) { return lerp(0.5, 1.0, ombre); }

// La couleur : `soleil` (couleur × intensité × ombre), `versSoleil`, `ambiance` (ciel d'en haut), `ciel` (ciel vu en reflet, flou), `normale` et
// `regard` en coordonnées du monde.
float3 CrueCouleur(CrueEau eau, float fond, float3 normale, float3 regard, float3 versSoleil, float3 soleil, float3 ambiance, float3 ciel)
{
    float3 sombre = float3(0.105, 0.066, 0.034), boue = float3(0.31, 0.21, 0.115), herbe = float3(0.24, 0.185, 0.095);
    float3 corps = lerp(sombre, boue, eau.limon);
    corps = lerp(herbe, corps, smoothstep(0.02, 0.24, fond));
    float face = saturate(dot(normale, versSoleil));
    float3 lumiere = ambiance + soleil * (0.12 + 0.88 * face) * 0.8;
    // Le ciel dans l'eau : plus clair vers l'horizon, bruni par la boue ; borné, pour que l'eau reste brune au loin (elle virait au gris du bitume).
    float3 reflet = reflect(-regard, normale);
    float3 miroir = ciel * lerp(1.6, 0.5, saturate(abs(reflet.y) * 1.3)) * float3(1.0, 0.89, 0.72);
    float rasant = pow(1.0 - saturate(dot(normale, regard)), 2.6);
    float3 couleur = lerp(corps * lumiere, miroir, 0.07 + 0.4 * rasant);
    // Le soleil : un éclat large sur le dos des vagues, des paillettes sur les rides.
    float vers = saturate(dot(normale, normalize(versSoleil + regard)));
    couleur += soleil * (pow(vers, 20.0) * 0.16 + pow(vers, 180.0) * 1.3) * float3(1.0, 0.94, 0.82);
    couleur *= 0.78 + 0.44 * eau.crete;
    float3 mousse = float3(0.62, 0.54, 0.41) * (ambiance + soleil * (0.35 + 0.65 * face) * 0.7);
    return lerp(couleur, mousse, eau.ecume * 0.8);
}
#endif
