// V3.26.2 : le ciel accordé à l'heure. Calcul seul, lu tel quel par Ciel.shader et par un rendu de contrôle hors de Unity : ne rien y mettre qui dépende
// d'URP, ni nombre sans point décimal. Couleurs en lumière (espace Linéaire).
#ifndef EDS_CIEL_INCLUDED
#define EDS_CIEL_INCLUDED

float CielHasard(float3 p)
{
    p = frac(p * float3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z);
}

// Étoiles : une case du ciel sur trente en porte une, à une place et d'un éclat propres ; elles scintillent à peine.
float CielEtoiles(float3 vers, float temps)
{
    float3 p = vers * 70.0, coin = floor(p);
    float tirage = CielHasard(coin);
    float3 place = 0.3 + 0.4 * float3(CielHasard(coin + 17.0), CielHasard(coin + 31.0), CielHasard(coin + 47.0));
    float ecart = length(p - coin - place), eclat = CielHasard(coin + 71.0);
    float vue = smoothstep(0.2, 0.02, ecart) * step(0.968, tirage);
    return vue * (0.25 + 1.3 * eclat * eclat * eclat) * (0.85 + 0.15 * sin(temps * (0.6 + eclat) + tirage * 900.0));
}

// vers : direction regardée ; photo : le panorama à cet endroit, à sa clarté d'origine ; soleil : direction du soleil ou de la lune ;
// horizon : la brume du moment (le ras du ciel a exactement sa couleur : les collines s'y fondent) ; couvert : part de nuages gris (0 à 1).
float3 CielCouleur(float3 vers, float3 photo, float3 soleil, float3 horizon, float3 haut, float3 clair, float3 sombre, float3 lueur, float forceLueur, float couvert, float etoiles, float temps)
{
    float y = max(vers.y, 0.0);
    float montee = 1.0 - exp(-y * 4.2);
    float3 ciel = lerp(horizon, haut, montee);
    // La lueur autour du soleil, étirée le long de l'horizon.
    float pres = saturate(dot(normalize(vers * float3(1.0, 1.6, 1.0)), normalize(soleil * float3(1.0, 1.6, 1.0))));
    float halo = (0.55 * pow(pres, 5.0) + 0.9 * pow(pres, 60.0)) * forceLueur * (1.0 - 0.6 * montee);
    ciel = lerp(ciel, lueur, saturate(halo));
    // Les nuages du panorama : ce qui n'y est pas bleu. Leur relief reste, leurs couleurs sont celles de l'heure.
    float clarte = dot(photo, float3(0.2126, 0.7152, 0.0722));
    float nuage = smoothstep(0.42, 0.85, photo.r / max(photo.b, 0.001));
    float relief = smoothstep(0.1, 1.0, clarte);
    float gris = 0.45 + 0.4 * smoothstep(0.05, 0.7, clarte);
    nuage = lerp(nuage * 0.92, 1.0, couvert * 0.94);
    relief = lerp(relief, gris * 0.8, couvert);
    float3 nuages = lerp(sombre, clair, relief) + lueur * halo * 0.35 * relief;
    // Au-dessus des crêtes seulement : les montagnes peintes, voilées, laissent passer un peu du ciel.
    if (etoiles > 0.001) ciel += float3(0.8, 0.88, 1.0) * CielEtoiles(vers, temps) * etoiles * smoothstep(0.14, 0.34, y);
    ciel = lerp(ciel, nuages, nuage);
    return lerp(horizon, ciel, smoothstep(0.0, 0.16, vers.y));
}
#endif
