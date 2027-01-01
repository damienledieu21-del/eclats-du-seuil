// V3.28.1 : calculs des objets des dessous (« EdS/Objet ») : grain de près, usure des arêtes, crasse au pied, poussière mince dessus, humidité, cristaux qui
// luisent, lumière des lampes. Lu tel quel par l'aperçu hors de Unity (scripts/atelier/dessous_objets/apercu.py) : rien ici ne dépend d'URP.
#ifndef EDS_OBJET_INCLUDED
#define EDS_OBJET_INCLUDED

#define OBJET_LAMPES 40
#define OBJET_PRES 1.5   // m² : l'objet qui porte sa lampe (cierges, cristaux) ne brûle pas à son contact

// Posées par le jeu (DungeonMood), les mêmes pour tous les objets ; jamais posées, elles valent 0 : ni grain, ni crasse, ni lampe.
float4 _EdsObjet;       // force du grain (0 : aucun, téléphone), distances où il commence à s'effacer et où il n'y en a plus (m), force de la crasse
half4 _EdsObjetSale;    // teinte de la crasse du lieu (multiplie la couleur), humidité du lieu (0 à 1)
half4 _EdsObjetFond;    // lumière de remplissage : part reçue par le dessous et par le dessus d'un objet, part que l'ombre portée en retire, force
float4 _EdsLampes[OBJET_LAMPES];        // place (m), 1 / portée²
half4 _EdsLampesTeinte[OBJET_LAMPES];   // lumière (couleur linéaire × force), vacillement et part déjà rendue par une vraie lumière comprises
float _EdsLampesNombre;

struct ObjetPoint
{
    half3 couleur;
    half3 normale;
    half3 lueur;
    half lisse;
    half metal;
    half creux;     // 1 : à découvert ; 0 : au fond d'un creux
};

// Lumière des lampes du dessous en un point (même décroissance que les lumières d'URP), adoucie sur les flancs, et d'où elle vient surtout.
void ObjetLampes(float3 place, half3 normale, out half3 lumiere, out half3 venue)
{
    lumiere = half3(0.0h, 0.0h, 0.0h);
    venue = half3(0.0h, 0.0h, 0.0h);
    int nombre = int(min(_EdsLampesNombre + 0.5, 40.0));   // OBJET_LAMPES
    for (int i = 0; i < nombre; i++)
    {
        float3 vers = _EdsLampes[i].xyz - place;
        float d2 = max(dot(vers, vers), OBJET_PRES);
        float bord = saturate(1.0 - d2 * d2 * _EdsLampes[i].w * _EdsLampes[i].w);
        half force = (half)(bord * bord / d2);
        half3 sens = (half3)(vers / sqrt(d2));
        half3 recue = _EdsLampesTeinte[i].rgb * force;
        lumiere += recue * saturate(dot(normale, sens) * 0.8h + 0.2h);
        venue += sens * dot(recue, half3(0.3h, 0.59h, 0.11h));
    }
}

// La lumière des lampes reprise au pixel : le relief et le grain tournent la part reçue autour de sa venue.
half3 ObjetLampesFin(half3 lumiere, half3 venue, half3 sommet, half3 normale)
{
    half longueur = max(length(venue), 0.0001h);
    half3 sens = venue / longueur;
    half ici = saturate(dot(normale, sens) * 0.8h + 0.2h), moyen = max(saturate(dot(sommet, sens) * 0.8h + 0.2h), 0.12h);
    return lumiere * min(ici / moyen, 2.2h);
}

// Lumière de remplissage d'un dessous. Elle ne vient de nulle part : portée par le « soleil » presque à la verticale, elle blanchissait le dessus des objets et
// laissait leurs flancs noirs (25 fois moins). Ici, un voile à peine plus fort en haut qu'en bas.
half3 ObjetFond(half3 normale, half3 couleur, half ombre)
{
    half haut = normale.y * 0.5h + 0.5h;
    return couleur * (lerp(_EdsObjetFond.x, _EdsObjetFond.y, haut * haut) * (1.0h - _EdsObjetFond.z * (1.0h - ombre)) * _EdsObjetFond.w);
}

#define OBJET_AMBIANCE 0.35   // V3.28.2 : l'ambiance est faite pour les personnages (DungeonGlow.Around) ; un objet a déjà son remplissage

// Normale poussée par un relief (Mikkelsen) : `metres` est la hauteur du relief ici.
half3 ObjetBosse(half3 normale, float3 px, float3 py, float metres)
{
    float hx = clamp(ddx(metres), -0.006, 0.006), hy = clamp(ddy(metres), -0.006, 0.006);
    float3 r1 = cross(py, normale), r2 = cross(normale, px);
    float det = dot(px, r1);
    float3 g = sign(det) * (hx * r1 + hy * r2);
    return (half3)normalize(max(abs(det), 1e-12) * normale - g);
}

// Le détail répété (Facades/facade_detail : bois, enduit, pierre, tuile) pris sur les trois plans du monde, mélangés d'après la normale.
half ObjetTrame(TEXTURE2D_PARAM(details, prise), float3 lieu, float3 lx, float3 ly, float echelle, half3 poids, half4 canal)
{
    half4 a = SAMPLE_TEXTURE2D_GRAD(details, prise, lieu.zy * echelle, lx.zy * echelle, ly.zy * echelle);
    half4 b = SAMPLE_TEXTURE2D_GRAD(details, prise, lieu.xz * echelle, lx.xz * echelle, ly.xz * echelle);
    half4 c = SAMPLE_TEXTURE2D_GRAD(details, prise, lieu.xy * echelle, lx.xy * echelle, ly.xy * echelle);
    return dot(a * poids.x + b * poids.y + c * poids.z, canal);
}

/// lieu : mètres depuis le pivot, aux axes du monde ; hauteur : mètres au-dessus du sol ; matiere : bois, métal, lueur, relief (objets du code) ; code : 1 pour
/// ceux-là, 0 pour un modèle du kit ; reglage : variation de teinte, cristal, brillant, humidité propre ; filon : part de métal à nu, de la couleur lueurCristal.
ObjetPoint ObjetCalcul(TEXTURE2D_PARAM(details, prise), half3 cuite, half4 matiere, half code, half4 reglage, half filon, float3 lieu, float hauteur, half3 geometrie, half3 normale, half3 vue, float loin,
    half3 lueurCristal, float temps)
{
    ObjetPoint p;
    float3 lx = ddx(lieu), ly = ddy(lieu);
    half luma = dot(cuite, half3(0.3h, 0.59h, 0.11h));

    // La matière du point : donnée par le code pour ses objets, lue dans la couleur pour ceux du kit (le bois est chaud, la pierre et le fer sont gris).
    half chaud = saturate((cuite.r - cuite.b) / (cuite.r + 0.012h) * 2.6h - 1.0h);
    half bois = lerp(chaud * 0.9h, matiere.r, code), metal = matiere.g * code, rugueux = lerp(1.0h, matiere.a, code);
    half cristal = saturate((cuite.b - max(cuite.r, cuite.g * 0.92h)) / (cuite.b + 0.01h) * 5.0h - 0.35h) * saturate((luma - 0.028h) * 22.0h) * reglage.y;   // leur roche sombre ne luit pas

    half pres = (half)saturate((_EdsObjet.z - loin) / max(_EdsObjet.z - _EdsObjet.y, 0.01)) * (half)_EdsObjet.x;
    half large = 0.5h, moyen = 0.5h, fin = 0.5h, arete = 0.0h, fond = 0.0h;
    p.normale = normale;
    UNITY_BRANCH
    if (_EdsObjet.x > 0.002)
    {
        half3 poids = abs(geometrie);
        poids *= poids;
        poids *= poids;
        poids /= max(poids.x + poids.y + poids.z, 0.0001h);
        half4 canal = lerp(half4(0.0h, 0.0h, 1.0h, 0.0h), half4(0.0h, 1.0h, 0.0h, 0.0h), bois);
        large = ObjetTrame(TEXTURE2D_ARGS(details, prise), lieu + 0.37, lx, ly, 0.23, poids, half4(0.0h, 0.5h, 0.5h, 0.0h));
        UNITY_BRANCH
        if (pres > 0.002h)
        {
            moyen = lerp(0.5h, ObjetTrame(TEXTURE2D_ARGS(details, prise), lieu, lx, ly, 1.05, poids, canal), pres);
            fin = lerp(0.5h, ObjetTrame(TEXTURE2D_ARGS(details, prise), lieu + 0.61, lx, ly, 3.7, poids, canal), pres);
        }
        // Arêtes et creux, d'après la façon dont la normale tourne à l'écran (courbure, en 1/m).
        float tour = 0.5 * (dot(ddx(normale), lx) / max(dot(lx, lx), 1e-7) + dot(ddy(normale), ly) / max(dot(ly, ly), 1e-7));
        half courbe = (half)clamp(tour * 0.042, -1.0, 1.0) * saturate(pres * 1.5h) * (1.0h - 0.6h * cristal);
        arete = saturate(courbe - 0.12h + (moyen - 0.5h) * 0.5h * step(0.02h, courbe));
        fond = saturate(-courbe - 0.06h);
        float relief = ((moyen - 0.5h) * lerp(0.0085h, 0.0035h, bois) + (fin - 0.5h) * lerp(0.0026h, 0.0014h, bois)) * (rugueux * (1.0h - 0.8h * metal) * (1.0h - 0.85h * cristal));
        p.normale = ObjetBosse(normale, lx, ly, relief);
    }

    // Teinte : de grandes nuances (une pierre n'est jamais d'un seul gris), le grain, les arêtes usées, les creux encrassés.
    half nuance = (large - 0.5h) * 2.0h * reglage.x;
    half3 c = cuite * (1.0h + 0.85h * nuance);
    c = lerp(c, c * half3(1.10h, 1.0h, 0.87h), saturate(nuance * 1.6h) * (1.0h - cristal));
    c = lerp(c, c * half3(0.84h, 0.97h, 1.10h), saturate(-nuance * 1.3h) * (1.0h - cristal));
    half creuse = saturate((0.42h - moyen) * 4.0h);
    c *= 1.0h + (0.75h * (moyen - 0.5h) + 0.55h * (fin - 0.5h)) * ((1.0h - 0.5h * metal) * (0.35h + 0.65h * rugueux));
    c *= 1.0h - 0.30h * creuse * ((1.0h - metal) * rugueux);
    c = lerp(c, lerp(c * 1.55h + 0.012h, half3(0.30h, 0.29h, 0.28h), metal * 0.5h), arete * 0.62h * (1.0h - cristal));
    c *= 1.0h - 0.52h * fond;

    // Filon (V3.28.2) : des filets de métal qui suivent les contours du grain, plus larges par plages, et quelques grains ; de loin, les grandes plages restent.
    half veine = saturate(1.0h - abs(moyen - 0.5h - (large - 0.5h) * 0.6h) * lerp(6.0h, 17.0h, pres)) * saturate((large - 0.44h) * 9.0h);
    veine = filon * saturate(veine * lerp(0.55h, 1.0h, pres) + saturate((fin - 0.66h) * 7.0h) * saturate((large - 0.48h) * 7.0h));
    c = lerp(c, lueurCristal * (0.30h + 0.55h * fin), veine * 0.85h);
    metal = max(metal, veine * 0.9h);

    // Au pied : crasse du lieu et ombre de contact ; coulures et mouillé.
    half salete = (half)_EdsObjet.w;
    half pied = (half)saturate(1.0 - hauteur / 0.75);
    pied = pied * pied * saturate(1.15h + (0.5h - moyen) * 1.6h);
    half taches = saturate((0.46h - large) * 5.0h) * 0.5h;
    half sale = saturate(pied * 0.95h + taches) * salete * (1.0h - 0.7h * cristal);
    c = lerp(c, c * _EdsObjetSale.rgb, sale);
    half mouille = saturate((_EdsObjetSale.a + reglage.w) * (pied * 0.9h + saturate((large - 0.52h) * 6.0h) * 0.55h)) * (1.0h - saturate(geometrie.y) * 0.4h);
    c *= 1.0h - 0.38h * mouille;

    // Dessus : une poussière mince, par plaques, de la clarté de l'objet (jamais une neige).
    half dessus = saturate((p.normale.y - 0.78h + (moyen - 0.5h) * 0.45h) * 4.5h) * salete * (1.0h - mouille) * (1.0h - cristal);
    half clair = dot(c, half3(0.3h, 0.59h, 0.11h));
    c = lerp(c, (clair * 0.75h + 0.022h) * half3(1.10h, 1.0h, 0.86h), dessus * 0.34h);

    // Cristal : un cœur clair qu'on voit de face, un bord franc, des veines ; il respire à peine.
    half face = saturate(dot(p.normale, vue));
    half souffle = 0.92h + 0.08h * (half)sin(temps * 0.9 + lieu.x * 0.7 + lieu.z * 0.9);
    half3 teinte = cuite / max(max(cuite.r, max(cuite.g, cuite.b)), 0.02h);
    c *= 1.0h - 0.62h * cristal;
    half coeur = face * face * face * (0.35h + 1.1h * saturate(luma * 3.0h)), bord = (1.0h - face) * (1.0h - face) * (1.0h - face);
    p.lueur = lueurCristal * (1.0h - step(0.01h, filon)) * (teinte * teinte * teinte * (0.05h + 0.26h * coeur) + teinte * (0.05h * coeur * coeur + 0.07h * bord)) * (cristal * souffle * (0.8h + 0.4h * moyen));
    // Lueur posée par le code (rune, champignon, braise).
    p.lueur += cuite * (matiere.b * code * 7.0h * souffle);

    p.couleur = c;
    p.metal = metal;
    p.lisse = saturate(lerp(reglage.z + (moyen - 0.5h) * 0.18h + 0.25h * arete, 0.42h + 0.30h * (moyen - 0.5h), metal));
    p.lisse = lerp(p.lisse, 0.80h, (1.0h - rugueux) * (1.0h - rugueux) * (1.0h - rugueux) * 0.9h);   // verre, cire, éclat
    p.lisse = lerp(p.lisse, 0.72h, veine);
    p.lisse = lerp(p.lisse, 0.78h, mouille * 0.85h);
    p.lisse = lerp(p.lisse, 0.86h, cristal * 0.8h);
    p.creux = saturate(1.0h - 0.60h * fond - 0.22h * creuse) * (half)(1.0 - 0.55 * exp(-max(hauteur, 0.0) * 8.0) * saturate(1.0 - geometrie.y));
    return p;
}

#endif
