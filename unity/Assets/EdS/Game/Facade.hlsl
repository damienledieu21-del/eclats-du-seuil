// V3.26.3 : calculs des façades de l'atelier (« EdS/Facade ») : bords nets, détail de près, fenêtres. Même calcul, ligne pour ligne, que l'aperçu hors de
// Unity (scripts/atelier/facades/apercu.py) : changer les deux. Images : scripts/atelier/facades/masques.py et details.py.
#ifndef EDS_FACADE_INCLUDED
#define EDS_FACADE_INCLUDED

#define FACADE_MASQUE 1024.0        // côté du masque (px)
#define FACADE_CASES 512            // côté d'une moitié de l'image des matières (px)
#define FACADE_ECHELLE 0.0078125    // une unité des distances signées, en part d'image (16 px sur 2 048)

// Posées par le jeu (FacadeLight), les mêmes pour tous les bâtiments ; jamais posées, elles valent 0 : ni détail, ni fenêtre allumée.
half4 _EdsFenetres;   // lumière d'une fenêtre (linéaire, force comprise), part des fenêtres allumées
float _EdsFlou;       // demi-largeur (part d'image) du mélange flou de la couleur cuite, d'après la réduction des textures sur cette machine
float4 _EdsFacade;    // force du détail (0 : aucun), distances où il commence à s'effacer et où il n'y en a plus (m), netteté des bords (0 à 1)

// Couleurs (linéaires) que l'atelier donne partout au mortier et au verre : une texture réduite au quart les a perdues dans les pierres et les croisillons.
static const half3 FACADE_MORTIER = half3(0.380h, 0.352h, 0.306h);
static const half3 FACADE_VERRE = half3(0.0185h, 0.0222h, 0.0262h);

struct FacadeBord
{
    float2 uv;       // où lire la couleur cuite
    half2 pente;     // vers le relief, dans l'image (longueur 1, ou 0)
    half dedans;     // 1 sur le relief (bois, pierre, tuile), 0 dans le creux ; lissé sur un pixel de l'écran
    half creux;      // ombre du creux au pied du relief
    half arete;      // arête du relief
};

// Bords nets : près d'un bord, la couleur cuite est un mélange flou des deux matières. Elle est lue un peu plus loin, du même côté : le passage d'une matière
// à l'autre tient alors sur un pixel de l'écran. `flou` : demi-largeur du mélange (part d'image), d'après la taille chargée de la texture.
FacadeBord FacadeNet(TEXTURE2D_PARAM(masque, prise), float2 uv, half ici, float pixel, float flou, half force)
{
    FacadeBord b;
    b.uv = uv;
    half droite = SAMPLE_TEXTURE2D_LOD(masque, prise, uv + float2(1.0 / FACADE_MASQUE, 0.0), 0).a;
    half haut = SAMPLE_TEXTURE2D_LOD(masque, prise, uv + float2(0.0, 1.0 / FACADE_MASQUE), 0).a;
    half2 pente = half2(droite - ici, haut - ici);
    half raide = length(pente);
    b.pente = raide > 0.004h ? pente / raide : half2(0.0h, 0.0h);
    float d = (ici - 0.5) * FACADE_ECHELLE;
    float passage = clamp(d / max(pixel, 1e-6), -1.0, 1.0);
    b.dedans = (half)(passage * 0.5 + 0.5);
    half proche = saturate(1.0h - (half)(abs(d) / (0.5 * FACADE_ECHELLE)));
    half vu = saturate(1.4h - (half)(pixel * 1024.0));                 // un bord plus fin que l'écran ne se dessine pas
    b.creux = proche * proche * (1.0h - b.dedans) * vu;
    b.arete = saturate(1.0h - (half)(abs(d) * 700.0)) * b.dedans * vu;
    float loin = passage * flou - d;
    if (abs(d) < flou && raide > 0.02h)
    {
        float2 cible = uv + b.pente * loin;
        // Au-delà d'une pièce trop fine (croisillon, joint), la couleur serait celle de l'autre côté : on reste sur place.
        half la = (SAMPLE_TEXTURE2D_LOD(masque, prise, cible, 0).a - 0.5h) * (half)sign(passage);
        half sur = saturate(la * 14.0h) * saturate((raide - 0.02h) * 25.0h) * saturate((half)(2.0 - 1.5 * pixel / max(flou, 1e-6)));
        b.uv = uv + b.pente * (loin * sur * force);
    }
    return b;
}

// Repère de la façade au point vu : normale plate du triangle, horizontale, montante (ou axes du monde sur une face couchée).
void FacadeRepere(float3 plate, half3 normale, out float3 droite, out float3 montant)
{
    plate *= dot(plate, normale) < 0.0 ? -1.0 : 1.0;
    float3 haut = abs(plate.y) > 0.95 ? float3(0, 0, 1) : float3(0, 1, 0);
    droite = normalize(cross(haut, plate));
    montant = cross(plate, droite);
}

// Le détail de la matière du point : relief autour de 0 (−0,5 à 0,5), force sur la couleur et sur la lumière.
half3 FacadeDetail(TEXTURE2D_PARAM(details, prise), uint code, half dedans, float2 place, float2 dx, float2 dy)
{
    uint relief = code & 3u, creux = (code >> 2) & 3u;
    float a = (float)(code >> 4) * 0.19634954;                          // fil du bois : 16 sens sur un demi-tour
    float2 fil = float2(cos(a), sin(a));
    float4 tour = float4(fil.x, fil.y, -fil.y, fil.x);
    bool dessus = dedans > 0.5h;
    // Mètres couverts par l'image : bois 2,4 × 0,6 ; enduit 1,5 ; pierre 1 ; tuile 1,6.
    float4 m = float4(1, 0, 0, 1);
    half4 canal = half4(0, 0, 0, 0);
    half2 forces = half2(0.0h, 0.0h);
    if (dessus)
    {
        if (relief == 0u) { m = float4(tour.xy / 2.4, tour.zw / 0.6); canal.r = 1.0h; forces = half2(0.95h, 0.0032h); }
        else if (relief == 1u) { canal.b = 1.0h; forces = half2(0.70h, 0.0050h); }
        else if (relief == 2u) { m = float4(0.625, 0, 0, 0.625); canal.a = 1.0h; forces = half2(1.25h, 0.0110h); }
    }
    else if (creux == 0u) { m = float4(0.6667, 0, 0, 0.6667); canal.g = 1.0h; forces = half2(0.42h, 0.0030h); }
    else if (creux == 1u) { m = float4(1.3, 0, 0, 1.3); canal.g = 1.0h; forces = half2(0.8h, 0.0025h); }
    else if (creux == 2u) { m = float4(0.7, 0, 0, 0.7); canal.b = 1.0h; forces = half2(0.45h, 0.0030h); }
    float2 ou = float2(dot(m.xy, place), dot(m.zw, place));
    float2 ox = float2(dot(m.xy, dx), dot(m.zw, dx)), oy = float2(dot(m.xy, dy), dot(m.zw, dy));
    half h = dot(SAMPLE_TEXTURE2D_GRAD(details, prise, ou, ox, oy), canal) - 0.5h * dot(canal, 1.0h);
    return half3(h, forces);
}

// Normale poussée par le relief du détail (Mikkelsen) : `metres` est la hauteur du relief ici.
half3 FacadeBosse(half3 normale, float3 position, float metres)
{
    float3 px = ddx(position), py = ddy(position);
    float hx = clamp(ddx(metres), -0.004, 0.004), hy = clamp(ddy(metres), -0.004, 0.004);
    float3 r1 = cross(py, normale), r2 = cross(normale, px);
    float det = dot(px, r1);
    float3 g = sign(det) * (hx * r1 + hy * r2);
    return (half3)normalize(max(abs(det), 1e-12) * normale - g);
}

// Une fenêtre : allumée d'après son rang (0 à 1) et la part des fenêtres allumées ; chacune a sa teinte et sa force.
half3 FacadeFenetre(half rang, half plancher)
{
    half allumee = saturate((max(_EdsFenetres.a, plancher) - rang) * 40.0h + 0.5h);
    half teinte = frac(rang * 7.31h), force = frac(rang * 13.7h);
    return _EdsFenetres.rgb * lerp(half3(1.0h, 0.80h, 0.60h), half3(1.0h, 1.08h, 1.35h), teinte) * (allumee * (0.65h + 0.55h * force));
}

// Lumière vue dans la vitre : vive en bas au milieu (une lampe sur la table), plus sourde sur les bords.
half FacadeCoeur(half lueur)
{
    half t = saturate(lueur * 2.0h - 1.0h);
    return 0.30h + 0.95h * t * t;
}

// V3.26.4 : l'intérieur d'une vitrine sans vitre (la mercerie) : lueur au-dessus de 0,5 et distance signée nulle, ce qu'aucune autre fenêtre n'a.
half FacadeVitrine(half4 masque)
{
    return max(masque.r - 0.5h, 0.0h) * step(masque.g, 0.1h) * 4.0h;
}

#endif
