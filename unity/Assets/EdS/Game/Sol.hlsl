// V3.26.5 (« place vitrine », accord de Damien du 29 décembre 2026) : le sol, calcul seul, lu par Sol.shader et, tel quel, par le rendu de contrôle hors de Unity
// (scripts/atelier/sol/apercu.py) : rien d'URP ici, que les macros de textures ; pas de nombre sans point décimal. Un seul passage peint l'herbe, la terre, les
// pavés, l'eau de pluie et la neige : pas de nappe posée par-dessus, donc pas de couture au bord de l'une d'elles.
#ifndef EDS_SOL_INCLUDED
#define EDS_SOL_INCLUDED

#include "NeigeLumiere.hlsl"
#include "SolTeinte.hlsl"
#include "CampagneSol.hlsl"

TEXTURE2D(_EdsSolPaves); SAMPLER(sampler_EdsSolPaves);     // GroundImages.Cobbles : pente, hauteur, numéro du pavé
TEXTURE2D(_EdsSolTraces); SAMPLER(sampler_EdsSolTraces);   // GroundImages.Tracks : pente et hauteur des pas, cailloux
TEXTURE2D(_Plan); SAMPLER(sampler_Plan);                   // GroundPlan : bord des pavés, passage, pied des murs, ombre ; à la matière, comme
                                                           // _PlanPlace : coin du plan (x, z), 1 / côté, 1 s'il y a un plan (posée par qui inclut ce fichier)

// Posées par GroundSkin (réglage en direct : SolTuning).
half4 _EdsSolForces;   // bords irréguliers, usure et mousse, relief, flaques (1 : le jeu)
half4 _EdsSolNeige;    // relief de la neige, traces de passage, neige au pied des murs (1 : le jeu), clarté des pavés
half4 _EdsSolEau;      // sol mouillé (0 à 1), pluie qui tombe (0 à 1), temps des rides (s)

// GroundImages : mètres d'une répétition des pavés et des traces, pente au bout de l'échelle ; GroundPlan.Reach.
#define SOL_PAVES 3.6
#define SOL_TRACES 4.0
#define SOL_PENTE 1.5
#define SOL_PORTEE 4.0

struct SolPoint
{
    half3 teinte;
    half2 pente;        // du monde (x, z) : la normale penche de -pente
    half lisse;         // 0 mat, 1 miroir
    half creux;         // lumière du ciel qui arrive au fond (1 : toute)
    half eau;           // flaque
    half neige;
    half tasse;
};

// Le plan au point (m depuis son coin) : distance au bord des pavés (m, positive dedans), passage, pied de mur, ombre ; rien hors du plan.
half4 SolPlan(float2 place)
{
    float2 uv = place * _PlanPlace.z;
    half dedans = step(max(abs(uv.x - 0.5), abs(uv.y - 0.5)), 0.498) * half(_PlanPlace.w);
    half4 p = SAMPLE_TEXTURE2D_LOD(_Plan, sampler_Plan, uv, 0.0);
    p.r = (p.r - 0.5h) * 2.0h * SOL_PORTEE;
    return lerp(half4(-SOL_PORTEE, 0.0h, 0.0h, 0.0h), p, dedans);
}

// Mélange de deux matières d'après leur hauteur : la plus haute l'emporte, sur un bord net et irrégulier.
half SolHaut(half part, half dessus, half dessous, half doux)
{
    return saturate(((part * 2.0h - 1.0h) * (0.5h + doux) + (dessus - dessous) * 0.5h) / doux * 0.5h + 0.5h);
}

// `couches` : terre, roche, herbe, chemin (peinture du sol) ; `champ` : terre labourée ; `photo...` : les images du catalogue, déjà lues.
// `monde` : le point du monde (grandes taches seulement : trop loin de l'origine pour un détail fin) ; `place` : m depuis le coin du plan ; `loin` : m à la caméra.
SolPoint SolCalcul(float2 monde, float2 place, half4 couches, half champ, half3 terre, half3 roche, half3 pre, half3 chemin, half3 labour,
    half2 penteSol, float loin, half neige, half plat)
{
    SolPoint s;
    // Les pentes de lecture, prises avant tout branchement (une image lue dans un branchement les demande toutes faites).
    float2 px = ddx(place), py = ddy(place);
    half4 grand = SAMPLE_TEXTURE2D(_EdsSolBruit, sampler_EdsSolBruit, monde / SOL_GRAND);
    half4 moyen = SAMPLE_TEXTURE2D(_EdsSolBruit, sampler_EdsSolBruit, monde / SOL_MOYEN);
    half4 petit = SAMPLE_TEXTURE2D(_EdsSolBruit, sampler_EdsSolBruit, place / 3.7);
    half4 fin = SAMPLE_TEXTURE2D(_EdsSolBruit, sampler_EdsSolBruit, place / 0.83 + 0.37);
    half4 plan = SolPlan(place);
    half force = _EdsSolForces.x;
    half passage = saturate(plan.g * _EdsSolForces.y);

    // --- Terre et herbe : l'herbe recule où l'on passe et au pied des murs ; la limite suit les touffes ---
    half use = saturate(passage * 1.25h + (petit.r - 0.5h) * 0.5h * step(0.02h, passage) + plan.b * 0.35h * (1.0h - plan.a * 0.5h));
    half herbe = couches.b * (1.0h - 0.92h * use);
    half reste = max(couches.r + couches.a + couches.b - herbe, 0.0h);
    half touffe = petit.a * 0.45h + fin.a * 0.35h + moyen.b * 0.2h;
    half vert = SolHaut(herbe / max(herbe + reste, 0.001h), 0.5h + (touffe - 0.5h) * 1.9h * force, 0.5h + (petit.g - 0.5h) * 0.8h * force, 0.16h);
    half battu = couches.a / max(couches.a + couches.r, 0.001h);
    half3 sol = lerp(terre, chemin, battu) * lerp(0.78h, 1.16h, saturate(moyen.r * 0.6h + petit.g * 0.4h));
    sol = lerp(sol, sol * half3(1.12h, 1.06h, 0.96h) + 0.012h, passage);
    // V3.29.2 : parcelles, landes et nuances larges de la rase campagne ; au loin, les taches du pré, qui se répètent, s'effacent.
    half4 campagne = CampagneSol(monde);
    half taches = CampagneTaches(campagne.a, loin);
    half4 uni = half4(0.5h, 0.5h, 0.5h, 0.5h);
    half3 teinteHerbe = SolHerbe(lerp(uni, grand, taches), lerp(uni, moyen, taches), plan.a) * campagne.rgb * pre * lerp(0.80h, 1.18h, petit.a * 0.5h + fin.a * 0.5h);
    // Autour des plaques de terre, l'herbe est plus rase et plus jaune.
    teinteHerbe = lerp(teinteHerbe, teinteHerbe * half3(1.25h, 1.08h, 0.85h), saturate(use + 1.0h - couches.b) * 0.6h);
    teinteHerbe = lerp(teinteHerbe, teinteHerbe * _EdsSeasonTint.rgb * 2.0h, _EdsSeasonTint.a);
    half3 teinte = lerp(sol, teinteHerbe, vert);
    half dur = saturate(couches.g + champ);
    teinte = lerp(teinte, (roche * couches.g + labour * champ) / max(couches.g + champ, 0.001h) * lerp(0.85h, 1.12h, moyen.r), dur);
    half2 pente = penteSol * _EdsSolForces.z;
    half creux = lerp(1.0h, 0.72h + 0.42h * touffe, vert * (1.0h - dur));
    half lisse = lerp(0.12h, 0.04h, vert);
    half hauteur = 0.4h;        // ce qui dépasse de la neige et des flaques (0 à 1)
    half4 trace = half4(0.5h, 0.5h, 0.7h, 0.0h);
    half pres = saturate((48.0 - loin) / 16.0);
    UNITY_BRANCH
    if (pres > 0.0h && _PlanPlace.w > 0.5) trace = SAMPLE_TEXTURE2D_GRAD(_EdsSolTraces, sampler_EdsSolTraces, place / SOL_TRACES, px / SOL_TRACES, py / SOL_TRACES);
    // Cailloux dans la terre, plus nombreux au bord des pavés et au pied des murs.
    half bordure = saturate(1.0h - abs(plan.r + 0.25h) * 0.9h);
    half caillou = step(0.05h, trace.a) * pres * (1.0h - vert) * step(0.5h - 0.5h * bordure - 0.3h * plan.b, petit.b + 0.1h);
    teinte = lerp(teinte, half3(0.21h, 0.19h, 0.16h) * lerp(0.7h, 1.25h, fin.g) * (0.55h + 0.55h * trace.a), caillou);

    // --- Pavés ---
    half pave = 0.0h;
    UNITY_BRANCH
    if (plan.r > -1.4h)
    {
        // Des rangs qui ondulent un peu : la répétition ne se lit plus.
        float2 rangs = place + (float2(moyen.r, moyen.g) - 0.5) * 0.24;
        half4 p = SAMPLE_TEXTURE2D_GRAD(_EdsSolPaves, sampler_EdsSolPaves, rangs / SOL_PAVES, px / SOL_PAVES, py / SOL_PAVES);
        // Un pavé tient ou manque en entier, selon son numéro et sa distance au bord.
        half tient = smoothstep(-0.10h, 0.10h, plan.r + ((p.a - 0.5h) * 1.1h + (petit.r - 0.5h) * 1.9h) * force - 0.12h);
        half bord = 1.0h - smoothstep(-0.3h, 1.7h, plan.r + (petit.g - 0.5h) * 1.6h * force);
        half ombre = saturate(plan.a * 1.1h + (moyen.g - 0.5h) * 0.9h);
        half mousse = saturate((ombre * 0.80h + bord * 0.50h + (petit.a - 0.5h) * 1.5h + 0.06h) * (1.0h - 1.25h * passage) * _EdsSolForces.y);
        half comble = 0.24h + 0.16h * (petit.b - 0.5h) + 0.42h * bord * force + 0.16h * mousse + 0.10h * (fin.r - 0.5h);
        half h = p.b * tient;
        pave = smoothstep(comble - 0.05h, comble + 0.07h, h) * saturate(tient * 4.0h);
        // Chaque pavé sa pierre ; le tirage glisse d'un endroit à l'autre, sans se répéter avec l'image.
        half tirage = frac(p.a * 5.0h + moyen.b * 0.7h + grand.r * 3.0h);
        half3 pierre = lerp(half3(0.140h, 0.121h, 0.098h), half3(0.192h, 0.176h, 0.152h), smoothstep(0.05h, 0.55h, tirage));
        pierre = lerp(pierre, half3(0.132h, 0.137h, 0.139h), smoothstep(0.62h, 0.70h, tirage));
        pierre = lerp(pierre, half3(0.245h, 0.222h, 0.184h), smoothstep(0.90h, 0.95h, tirage));
        half grain = lerp(0.5h, SAMPLE_TEXTURE2D_GRAD(_EdsSolBruit, sampler_EdsSolBruit, place / 0.23, px / 0.23, py / 0.23).b, pres);
        pierre *= lerp(0.80h, 1.18h, moyen.r) * lerp(0.86h, 1.12h, grand.g) * lerp(0.74h, 1.16h, frac(p.a * 13.0h + petit.b)) * (0.80h + 0.24h * fin.b + 0.26h * grain);
        // Usure : plus claire et polie où l'on passe, encrassée ailleurs, poussière de terre au bord.
        pierre *= 0.76h + 0.36h * passage;
        pierre = lerp(pierre, sol * 1.05h, saturate(bord * 0.55h * (petit.g + 0.3h)) * 0.7h);
        pierre = lerp(pierre, half3(0.074h, 0.086h, 0.036h), mousse * 0.62h * smoothstep(0.30h, 0.70h, fin.a + 0.30h * (1.0h - h)));
        half3 joint = lerp(half3(0.062h, 0.051h, 0.037h), half3(0.112h, 0.093h, 0.067h), saturate(passage * 0.8h + 0.35h * (petit.g - 0.3h)));
        joint = lerp(joint, half3(0.050h, 0.074h, 0.019h), saturate(mousse * 1.8h));
        joint = lerp(joint, teinte, smoothstep(0.25h, 0.9h, bord));
        half fond = saturate(plan.r * 2.0h + 1.4h) * saturate(tient + 0.6h * saturate(1.0h - bord));
        teinte = lerp(lerp(teinte, joint, fond), pierre * _EdsSolNeige.w, pave);
        half2 pp = (p.rg - 0.5h) * 2.0h * SOL_PENTE;
        pente = lerp(pente * (1.0h - fond), pp, pave) * _EdsSolForces.z;
        pente += half2(fin.r + grain - 1.0h, fin.g - grain) * 0.16h * pave * pres * _EdsSolForces.z;
        creux = lerp(creux, lerp(0.62h, 1.0h, smoothstep(comble - 0.10h, comble + 0.30h, h)), max(fond, pave));
        lisse = lerp(lisse, 0.26h + 0.22h * passage + 0.10h * (fin.b - 0.5h), pave);
        hauteur = lerp(hauteur, 0.15h + 0.85h * h, max(fond, pave));
    }

    // --- Pluie : le sol fonce, l'eau reste dans les creux, les pavés en dépassent ---
    half mouille = _EdsSolEau.x;
    s.eau = 0.0h;
    if (mouille > 0.01h)
    {
        half boit = lerp(0.52h, 0.62h, pave);
        teinte *= lerp(1.0h, boit, mouille * (1.0h - 0.35h * vert));
        lisse = lerp(lisse, lerp(0.42h, 0.66h, pave), mouille * (1.0h - 0.7h * vert));
        // Cuvettes : de grandes formes molles, au même endroit à chaque pluie ; le passage en creuse, l'herbe boit.
        half cuve = moyen.b * 0.18h + moyen.g * 0.42h + petit.r * 0.28h + 0.12h * petit.g;
        half niveau = (0.25h + 0.185h * mouille + 0.045h * passage) * _EdsSolForces.w - 0.16h * vert - 0.4h * dur;
        s.eau = smoothstep(0.0h, 0.022h, niveau - cuve - hauteur * 0.030h) * saturate(mouille * 3.0h) * plat;   // l'eau ne tient pas sur une pente
        teinte *= 1.0h - 0.50h * s.eau;
    }

    // --- Neige : une épaisseur ; ce qui est plus haut qu'elle en dépasse ---
    s.neige = 0.0h;
    s.tasse = 0.0h;
    UNITY_BRANCH
    if (neige > 0.004h)
    {
        half part = saturate(neige * 1.54h);      // 0,65 : le plein hiver (SeasonLook.WinterSnow)
        half terreBattue = couches.a * (1.0h - dur) * saturate(-plan.r);   // les rues de terre, pas toute la place
        half foule = saturate((passage * 1.15h + terreBattue * 0.42h + (petit.r - 0.5h) * 0.40h * step(0.03h, passage + terreBattue)) * _EdsSolNeige.y);
        half pas = smoothstep(0.10h, 0.40h, foule);      // quelques pas dans la neige…
        foule = smoothstep(0.34h, 0.72h, foule);          // … puis un chemin tassé
        half epais = 0.105h + (moyen.r - 0.5h) * 0.05h + (petit.r - 0.5h) * 0.035h + plan.b * 0.13h * _EdsSolNeige.z;
        epais *= part * (1.0h - 0.57h * foule);
        epais += (trace.b - 0.7h) * 0.022h * pas;
        half dessous = hauteur * lerp(0.030h, 0.036h, pave) + vert * touffe * 0.034h;
        s.neige = smoothstep(-0.004h, 0.012h, epais - dessous) * smoothstep(0.0h, 0.25h, part + (petit.a - 0.5h) * 0.4h * (1.0h - part));
        s.tasse = foule;
        half3 blanc = lerp(half3(0.865h, 0.885h, 0.915h), half3(0.560h, 0.580h, 0.620h), foule);
        blanc = lerp(blanc, half3(0.430h, 0.388h, 0.332h), foule * foule * saturate(0.35h + (petit.g - 0.5h) * 2.4h) * 0.65h);
        blanc *= 0.965h + 0.07h * fin.g;
        half2 np = half2(0.0h, 0.0h);
        UNITY_BRANCH
        if (pres > 0.0h)
        {
            // Congères : la pente du bruit, prise à deux pas ; pente du chemin creusé et de la neige contre les murs, prise sur le plan.
            const float ecart = 0.22;
            half ici = petit.r * 0.7h + petit.g * 0.3h;
            half4 e = SAMPLE_TEXTURE2D_GRAD(_EdsSolBruit, sampler_EdsSolBruit, (place + float2(ecart, 0.0)) / 3.7, px / 3.7, py / 3.7);
            half4 n = SAMPLE_TEXTURE2D_GRAD(_EdsSolBruit, sampler_EdsSolBruit, (place + float2(0.0, ecart)) / 3.7, px / 3.7, py / 3.7);
            np = (half2(e.r * 0.7h + e.g * 0.3h, n.r * 0.7h + n.g * 0.3h) - ici) * 0.55h * (1.0h - 0.4h * foule);
            if (_PlanPlace.w > 0.5)
            {
                half4 pe = SolPlan(place + float2(0.24, 0.0)) - SolPlan(place - float2(0.24, 0.0));
                half4 pn = SolPlan(place + float2(0.0, 0.24)) - SolPlan(place - float2(0.0, 0.24));
                np += (half2(pe.b, pn.b) * 0.13h * _EdsSolNeige.z - half2(pe.g, pn.g) * 0.115h * _EdsSolNeige.y) / 0.48h * part;
                np += (trace.rg - 0.5h) * 2.0h * SOL_PENTE * pas * lerp(0.60h, 0.42h, foule) * _EdsSolNeige.y;
            }
            np += (half2(fin.b, fin.r) - 0.5h) * 0.16h;
            np *= pres * _EdsSolNeige.x;
        }
        teinte = lerp(teinte, blanc, s.neige);
        pente = lerp(pente, np, s.neige);
        creux = lerp(creux, 1.0h - 0.40h * pas * saturate(0.7h - trace.b), s.neige);
        lisse = lerp(lisse, 0.10h + 0.12h * foule, s.neige);
        s.eau *= 1.0h - s.neige;
    }
    s.teinte = teinte;
    s.pente = lerp(pente, half2(0.0h, 0.0h), s.eau);
    s.lisse = lisse;
    s.creux = lerp(creux, 1.0h, s.eau);
    return s;
}

// Rides de la pluie sur les flaques : deux grains qui glissent l'un sur l'autre.
half2 SolRides(float2 place, float loin)
{
    float t = _EdsSolEau.z;
    half4 a = SAMPLE_TEXTURE2D_LOD(_EdsSolBruit, sampler_EdsSolBruit, place / 0.9 + float2(t * 0.11, -t * 0.07), 1.0);
    half4 b = SAMPLE_TEXTURE2D_LOD(_EdsSolBruit, sampler_EdsSolBruit, place / 1.3 + float2(-t * 0.09, t * 0.13) + 0.5, 1.0);
    return (half2(a.b + b.r, a.r + b.b) - 1.0h) * (0.010h + 0.060h * _EdsSolEau.y) / half(1.0 + loin * 0.06);
}

// Ce que l'eau et les pavés mouillés renvoient dans la direction `r` : le ciel (de l'horizon au zénith, ses nuages), et la masse sombre des bâtiments, cherchée
// sur le plan : une flaque au pied d'une façade ne renvoie pas du ciel.
half3 SolReflet(float2 monde, float2 place, half3 r, half3 horizon, half3 zenith)
{
    half haut = saturate(r.y);
    half4 nuage = SAMPLE_TEXTURE2D_LOD(_EdsSolBruit, sampler_EdsSolBruit, monde / 400.0 + r.xz / (haut + 0.18) * 0.09, 1.0);
    half3 ciel = lerp(horizon, zenith, sqrt(haut)) * lerp(0.72h, 1.30h, nuage.r);
    float2 au = r.xz / max(length(r.xz), 0.001);
    float monte = r.y / max(length(r.xz), 0.001);
    half mur = 0.0h;
    float d = 1.2;
    for (int i = 0; i < 4; i++)
    {
        mur = max(mur, smoothstep(0.80h, 0.97h, SolPlan(place + au * d).b) * saturate((6.5 - monte * d) * 0.7));
        d *= 2.1;
    }
    return lerp(ciel, zenith * half3(0.30h, 0.27h, 0.24h), mur);
}

// Éclat du soleil ou d'une lampe sur une matière plus ou moins lisse (part renvoyée, sans la couleur de la lumière).
half SolEclat(half3 normale, half3 vue, half3 vers, half lisse)
{
    half3 milieu = normalize(vers + vue);
    half rude = 1.0h - lisse;
    half k = max(rude * rude, 0.03h);
    half n = saturate(dot(normale, milieu));
    half d = n * n * (k * k - 1.0h) + 1.0001h;
    half l = saturate(dot(vers, milieu));
    return k * k / (d * d * max(0.1h, l * l) * (k * 4.0h + 2.0h)) * 0.04h * saturate(lisse * 3.0h);
}

// La lumière du point (sans les lanternes) : `soleil` compte déjà son ombre ; `ambiance` : le ciel sur la normale ; `reflet` : SolReflet ; `abri` : occlusion.
half3 SolEclaire(SolPoint s, half3 normale, half3 vue, half3 vers, half3 soleil, half3 ambiance, half3 reflet, half abri)
{
    half face = dot(normale, vers);
    half3 ciel = ambiance * s.creux * abri;
    half3 sec = s.teinte * (ciel + soleil * saturate(face));
    // La neige prend la même lumière que partout (NeigeLumiere.hlsl) : blanche au soleil, bleutée à l'ombre, rosée le soir.
    half3 blanc = s.teinte * (EdsNeigeOmbre(ambiance) * s.creux * abri + EdsNeigeSoleil(soleil) * EdsNeigeFace(face) * 0.85h);
    half3 couleur = lerp(sec, blanc, s.neige);
    half rasant = 1.0h - saturate(dot(normale, vue));
    half miroir = rasant * rasant * rasant * rasant * rasant;
    half lisse = lerp(s.lisse, 0.93h, s.eau);
    half renvoi = lerp(lisse * lisse * (0.30h + 0.7h * _EdsGroundShine.a) * (0.04h + 0.06h * _EdsSolEau.x + 0.5h * miroir), 0.11h + 0.89h * miroir, s.eau) * (1.0h - s.neige);
    couleur = couleur * (1.0h - renvoi) + reflet * renvoi * lerp(s.creux, 1.0h, s.eau) * abri;
    couleur = lerp(couleur, _EdsGroundShine.rgb, rasant * miroir * 0.45h * _EdsGroundShine.a * s.neige);
    couleur += soleil * saturate(face * 4.0h) * SolEclat(normale, vue, vers, lisse) * lerp(1.0h, 0.6h, s.neige);
    return couleur;
}
#endif
