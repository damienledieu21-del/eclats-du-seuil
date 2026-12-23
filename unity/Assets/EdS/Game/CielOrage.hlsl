// Nuages d'orage : calcul seul, lu tel quel par CielOrage.shader et par le rendu de contrôle hors de Unity (scripts/apercu_rendu.py) : ne rien y
// mettre qui dépende d'URP, ni nombre sans point décimal.
#ifndef EDS_CIEL_ORAGE_INCLUDED
#define EDS_CIEL_ORAGE_INCLUDED

float OrageHasard(float2 p)
{
    p = p - floor(p / 289.0) * 289.0;
    float3 q = frac(float3(p.x, p.y, p.x) * float3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float OrageBruit(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    return lerp(lerp(OrageHasard(i), OrageHasard(i + float2(1.0, 0.0)), f.x), lerp(OrageHasard(i + float2(0.0, 1.0)), OrageHasard(i + float2(1.0, 1.0)), f.x), f.y);
}

float OrageMasse(float2 p)
{
    float v = 0.0, a = 0.5;
    for (int i = 0; i < 5; i++)
    {
        v += a * OrageBruit(p);
        p = float2(0.8 * p.x - 0.6 * p.y, 0.6 * p.x + 0.8 * p.y) * 2.03 + 11.7;
        a *= 0.5;
    }
    return v;
}

// vers : direction regardée ; horizon : couleur de la brume du moment ; couvert : part du ciel prise par les nuages (0 à 1) ; noir : orage (0 à 1) ;
// eclair : éclat (0 à 1) ; foudre : direction de l'éclair ;
// graine : forme de son trait (0 : une lueur dans les nuages, sans trait). Rend la couleur et l'opacité.
float4 OrageCiel(float3 vers, float temps, float3 horizon, float couvert, float noir, float eclair, float3 foudre, float graine)
{
    float haut = max(vers.y, 0.0);
    // Un plafond de nuages bas : il s'étire vers l'horizon.
    float2 p = vers.xz / (haut + 0.16);
    float2 vent = float2(0.011, 0.006) * temps;
    float grand = OrageMasse(p * 0.42 + vent);
    float masse = OrageMasse(p * 0.95 + vent * 1.7 + (grand - 0.5) * 1.6);
    float ventre = smoothstep(0.34, 0.66, masse * 0.62 + grand * 0.38);
    float gris = dot(horizon, float3(0.3, 0.59, 0.11));
    float3 teinte = lerp(horizon, float3(gris, gris, gris) * float3(0.86, 0.95, 1.08), 0.55);
    // Essai du 23 décembre 2026 (« le ciel est trop noir ») : la brume porte déjà la noirceur du temps (AirLooks.Fog) ; ici, seulement le modelé.
    float3 sombre = teinte * lerp(0.5, 0.27, noir), clair = teinte * lerp(0.98, 0.95, noir);
    float3 couleur = lerp(sombre, clair, ventre * ventre);
    // Sous le plafond, une bande plus pâle : là-bas, il tombe quelque chose.
    // Au ras des collines, elle a exactement la couleur de la brume (aucun bord) ; elle se perd très haut dans les nuages.
    float bande = 1.0 - smoothstep(0.04, 0.5, vers.y + (grand - 0.5) * 0.2 * smoothstep(0.0, 0.15, vers.y));
    couleur = lerp(couleur, horizon, bande);
    // L'éclair, derrière les nuages : il éclaire leurs bords autour de lui, et un peu tout le ciel.
    float pres = saturate(dot(normalize(vers), foudre));
    float lueur = pow(pres, 40.0) * 0.34 + pow(pres, 7.0) * 0.12 + 0.035;
    couleur += float3(0.62, 0.72, 1.0) * eclair * lueur * (0.15 + 1.05 * ventre * ventre);
    // Son trait, du ventre des nuages à l'horizon, et une branche.
    if (graine > 0.5 && eclair > 0.0 && pres > 0.5)
    {
        float3 cote = normalize(float3(foudre.z, 0.0, -foudre.x));
        float x = dot(vers, cote), y = vers.y;
        float zigzag = (OrageBruit(float2(y * 17.0, graine)) - 0.5) * 0.12 + (OrageBruit(float2(y * 61.0, graine + 7.0)) - 0.5) * 0.035;
        float fourche = foudre.y * 0.62, branche = zigzag + max(0.0, fourche - y) * 0.55 + (OrageBruit(float2(y * 80.0, graine + 19.0)) - 0.5) * 0.03;
        float tronc = exp(-abs(x - zigzag) * 520.0) + 0.3 * exp(-abs(x - zigzag) * 60.0);
        float rameau = (exp(-abs(x - branche) * 700.0) + 0.2 * exp(-abs(x - branche) * 80.0)) * step(y, fourche) * smoothstep(0.03, 0.1, y);
        couleur += float3(0.85, 0.9, 1.0) * eclair * (tronc + rameau * 0.7) * (1.0 - smoothstep(foudre.y - 0.05, foudre.y + 0.02, y)) * 2.2;
    }
    float trous = smoothstep(1.0 - couvert * 1.25, 1.12 - couvert * 0.85, grand * 0.55 + masse * 0.45 + couvert * 0.18);
    return float4(couleur, saturate(max(trous, bande * couvert)));
}
#endif
