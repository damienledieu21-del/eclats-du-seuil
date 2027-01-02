// V3.28.1 : calculs de l'eau des dessous (« EdS/EauDessous »). Lu tel quel par l'aperçu hors de Unity (scripts/atelier/dessous_objets/apercu.py), après Objet.hlsl
// (les lampes du lieu).
#ifndef EDS_EAU_DESSOUS_INCLUDED
#define EDS_EAU_DESSOUS_INCLUDED

float2 EauHasard(float2 p)
{
    float2 q = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
    return frac(sin(q) * 43758.5453);
}

// Ronds des gouttes qui tombent : une goutte par case de 1,9 m, chacune à son heure, son rond s'ouvre et s'éteint avant le bord de sa case.
half2 EauRonds(float2 p, float temps)
{
    float2 grille = p / 1.9, cas = floor(grille);
    float2 h = EauHasard(cas);
    float duree = 3.5 + 5.0 * h.x, age = frac(temps / duree + h.y) * duree;
    float tirage = EauHasard(cas + floor(temps / duree + h.y) * 0.37).x;
    float2 vers = (grille - cas - (0.35 + 0.3 * h.yx)) * 1.9;
    float r = length(vers), front = age * 0.34;
    half force = (half)(step(0.35, tirage) * saturate(1.0 - age / 1.9) * exp(-abs(r - front) * 16.0));
    return (half2)(vers / max(r, 0.02)) * (half)cos((r - front) * 46.0) * force;
}

// Pente de l'eau : trois houles courtes qui dérivent avec le courant, et les ronds.
half2 EauPente(float2 p, float2 courant, float temps, half ronds)
{
    float2 q = p - courant * temps;
    half2 s = half2(0.0h, 0.0h);
    s += half2(0.80h, 0.60h) * (half)cos(dot(q, float2(0.80, 0.60)) * 5.3 + temps * 0.9);
    s += half2(-0.55h, 0.83h) * (half)cos(dot(q, float2(-0.55, 0.83)) * 8.1 - temps * 1.2 + 1.7);
    s += half2(0.17h, -0.98h) * (half)cos(dot(q, float2(0.17, -0.98)) * 13.7 + temps * 1.7 + 4.1) * 0.7h;
    return s * 0.030h + EauRonds(p, temps) * 0.42h * ronds;
}

/// Couleur (rgb) et opacité (a). profondeur : 0 au bord, 1 au large ; fond : lumière sans source ; veau : direction vers l'œil.
half4 EauCalcul(TEXTURE2D_PARAM(details, prise), float3 place, half profondeur, half3 vue, half3 fond, half3 bord, half3 large, half4 ecume, float2 courant, float temps)
{
    half2 pente = EauPente(place.xz, courant, temps, saturate(profondeur * 2.0h));
    half3 normale = normalize(half3(-pente.x, 1.0h, -pente.y));
    half3 corps = lerp(bord, large, profondeur * profondeur * (3.0h - 2.0h * profondeur));

    // Ce qui flotte : des plaques qui dérivent, plus serrées près de la margelle.
    float2 ou = place.xz - courant * temps * 0.6 + pente * 0.4;
    half grand = SAMPLE_TEXTURE2D(details, prise, ou * 0.31).g, petit = SAMPLE_TEXTURE2D(details, prise, ou * 1.3 + 0.4).b;
    half plaque = saturate((grand * 0.7h + petit * 0.5h - 0.98h + 0.45h * ecume.a + 0.30h * (1.0h - profondeur) * ecume.a) * 6.0h) * saturate(ecume.a * 3.0h);
    corps = lerp(corps, ecume.rgb * (0.6h + 0.8h * petit), plaque * 0.75h);

    // Lumière reçue, et reflet de chaque lampe : une traînée brisée par les rides.
    half3 recue = fond, eclat = half3(0.0h, 0.0h, 0.0h);
    int nombre = int(min(_EdsLampesNombre + 0.5, 40.0));
    for (int i = 0; i < nombre; i++)
    {
        float3 vers = _EdsLampes[i].xyz - place;
        float d2 = max(dot(vers, vers), 0.09), reste = saturate(1.0 - d2 * d2 * _EdsLampes[i].w * _EdsLampes[i].w);
        half3 sens = (half3)(vers / sqrt(d2));
        half3 force = _EdsLampesTeinte[i].rgb * (half)(reste * reste / d2);
        recue += force * saturate(sens.y * 0.8h + 0.2h);
        half miroir = saturate(dot(normale, normalize(sens + vue)));
        eclat += force * (pow(miroir, 420.0h) * 26.0h + pow(miroir, 60.0h) * 1.1h);
    }
    half face = saturate(dot(normale, vue)), rase = 1.0h - face;
    half fresnel = 0.03h + 0.97h * rase * rase * rase * rase * rase;
    half3 couleur = corps * recue * (1.0h - fresnel) + (recue * 0.10h * fresnel + eclat * (0.25h + fresnel)) * (1.0h - 0.8h * plaque);
    half lueur = max(eclat.r, max(eclat.g, eclat.b));
    half opaque = saturate(lerp(0.30h, 0.94h, profondeur) + 0.5h * plaque + fresnel * 0.5h) * saturate(profondeur * 12.0h + 0.10h);
    return half4(couleur / max(opaque, 0.25h), saturate(opaque + lueur * 0.25h));
}

#endif
