// V3.28.0 : calculs de l'enveloppe des dessous (« EdS/Dessous ») : matières, humidité, lumière cuite. Même calcul, ligne pour ligne, que l'aperçu hors de
// Unity (scripts/atelier/dessous/apercu.py lit ce fichier tel quel). Images : EdS.Runtime/DungeonImages.cs ; sommets : EdS.Runtime/DungeonShell.cs.
#ifndef EDS_DESSOUS_INCLUDED
#define EDS_DESSOUS_INCLUDED

#define DESSOUS_PENTE 1.5      // DungeonImages.SlopeMost
#define DESSOUS_LUMIERE 6.0    // ShellPiece.LightMost

// Posées par le jeu (DungeonSkin), les mêmes pour toute l'enveloppe.
float4 _EdsDessous;        // force de la lumière cuite, du relief, de l'humidité ; temps (s)
float4 _EdsDessousJour;    // jour qui entre par les portes (linéaire) ; force des lueurs propres
float4 _EdsDessousFond;    // part de la lumière d'ambiance, part de la lumière principale, force de l'ombre portée, vacillement

struct DessousMatiere
{
    half ton;
    half marque;
    half3 normale;
};

struct DessousPoint
{
    half3 couleur;
    half3 normale;
    half brillance;
    half creux;       // ombre des creux de la matière
    half flaque;      // eau dormante : miroir noir
    half3 lueur;
};

// Roche : trois projections (à plat, de face, de côté), pesées par la normale.
DessousMatiere DessousRoche(TEXTURE2D_PARAM(image, prise), float3 lieu, float3 lieuX, float3 lieuY, half3 n, float pas, half relief)
{
    half3 p = pow(abs(n), half3(5.0h, 5.0h, 5.0h));
    p /= p.x + p.y + p.z;
    float3 q = lieu * pas, qx = lieuX * pas, qy = lieuY * pas;
    half4 a = SAMPLE_TEXTURE2D_GRAD(image, prise, q.zy, qx.zy, qy.zy), b = SAMPLE_TEXTURE2D_GRAD(image, prise, q.xz + 0.37, qx.xz, qy.xz),
        c = SAMPLE_TEXTURE2D_GRAD(image, prise, q.xy + 0.71, qx.xy, qy.xy);
    half4 t = a * p.x + b * p.y + c * p.z;
    half2 sa = (a.ba - 0.5h) * p.x, sb = (b.ba - 0.5h) * p.y, sc = (c.ba - 0.5h) * p.z;
    // Pentes en u et v de chaque projection, portées sur les axes du monde.
    half3 pente = half3(sb.x + sc.x, sa.y + sc.y, sa.x + sb.y) * (2.0h * DESSOUS_PENTE * relief);
    DessousMatiere m;
    m.ton = t.r;
    m.marque = t.g;
    m.normale = normalize(n - pente);
    return m;
}

// Maçonnerie, dallage, bois : l'image suit la pièce (u le long, v en travers).
DessousMatiere DessousPosee(TEXTURE2D_PARAM(image, prise), float2 uv, float2 uvX, float2 uvY, half3 n, half3 le, half3 vers, half relief)
{
    half4 t = SAMPLE_TEXTURE2D_GRAD(image, prise, uv, uvX, uvY);
    half2 pente = (t.ba - 0.5h) * (2.0h * DESSOUS_PENTE * relief);
    DessousMatiere m;
    m.ton = t.r;
    m.marque = t.g;
    m.normale = normalize(n - le * pente.x - vers * pente.y);
    return m;
}

half3 DessousTeinte(DessousMatiere m, half3 creux, half3 plein, half3 marque, half nuance, half part)
{
    half t = saturate(m.ton * 1.25h - 0.12h + 0.10h * nuance);
    return lerp(lerp(creux, plein, t) * (1.0h + 0.10h * nuance), marque * (0.8h + 0.5h * m.ton), m.marque * part);
}

// Le point vu : lieu (m), normale, sens de u (nul sur la roche), (u, v, jour, humidité), (sol, bois, salissure, nuance), lueur propre.
DessousPoint DessousCalcul(float3 lieu, half3 geo, half4 sens, float4 uv, half4 part, half lueur, float loin)
{
    DessousPoint o;
    half relief = (half)_EdsDessous.y;
    bool posee = dot(sens.xyz, sens.xyz) > 0.25h;
    half3 le = posee ? normalize(sens.xyz) : half3(1.0h, 0.0h, 0.0h);
    half3 vers = cross(geo, le) * (sens.w < 0.0h ? -1.0h : 1.0h);
    half nuance = part.w;
    half bois = saturate(part.y * 4.0h - 3.0h), fer = saturate(part.y * 4.0h - 1.0h) * (1.0h - bois);
    half sol = saturate(part.x);
    bool prismes = _Genre.x > 4.5 && _Genre.x < 5.5;
    bool mine = _Genre.x < 1.5;
    half3 couleur;
    half ton, joint = 0.0h, brillance, large = 0.0h;
    half3 normale;

    // Pas de lecture prêts d'avance : chaque branche ne lit que ses images (comme « EdS/Facade »). La place est celle du maillage, jamais celle du monde.
    float3 lieuX = ddx(lieu), lieuY = ddy(lieu);
    float2 uvX = ddx(uv.xy), uvY = ddy(uv.xy);

    UNITY_BRANCH
    if (part.y > 0.25h)
    {
        DessousMatiere m = DessousPosee(TEXTURE2D_ARGS(_Bois, sampler_Bois), uv.xy * _BoisCreux.w, uvX * _BoisCreux.w, uvY * _BoisCreux.w, geo, le, vers, _BoisPlein.w * relief);
        couleur = DessousTeinte(m, _BoisCreux.rgb, _BoisPlein.rgb, _BoisMarque.rgb, nuance * 2.0h, 1.0h);
        couleur = lerp(couleur, _Fer.rgb * (0.55h + 0.9h * m.ton), fer);
        ton = m.ton;
        normale = m.normale;
        brillance = lerp(_BoisMarque.w, 0.45h, fer);
    }
    else
    {
        DessousMatiere paroi, terre;
        paroi.ton = 0.5h; paroi.marque = 0.0h; paroi.normale = geo;
        terre = paroi;
        half marque = 1.0h, marqueSol = 1.0h;
        UNITY_BRANCH
        if (sol < 0.99h)
        {
            UNITY_BRANCH
            if (posee) paroi = DessousPosee(TEXTURE2D_ARGS(_Paroi, sampler_Paroi), uv.xy * _ParoiCreux.w, uvX * _ParoiCreux.w, uvY * _ParoiCreux.w, geo, le, vers, _ParoiPlein.w * relief);
            else paroi = DessousRoche(TEXTURE2D_ARGS(_Paroi, sampler_Paroi), lieu, lieuX, lieuY, geo, _ParoiCreux.w, _ParoiPlein.w * relief);
            if (mine) marque = saturate(lueur * 1.4h);                           // le minerai seulement dans sa veine
        }
        UNITY_BRANCH
        if (sol > 0.01h)
        {
            terre = DessousPosee(TEXTURE2D_ARGS(_Sol, sampler_Sol), lieu.xz * _SolCreux.w, lieuX.xz * _SolCreux.w, lieuY.xz * _SolCreux.w, geo, half3(1.0h, 0.0h, 0.0h), half3(0.0h, 0.0h, 1.0h), _SolPlein.w * relief);
        }
        // Le passage de l'un à l'autre suit leurs reliefs : les cailloux sortent de la terre, pas l'inverse.
        half mele = saturate((sol - 0.5h) * 2.6h + 0.5h + (terre.ton - paroi.ton) * 1.1h * step(0.01h, sol) * step(sol, 0.99h));
        couleur = lerp(DessousTeinte(paroi, _ParoiCreux.rgb, _ParoiPlein.rgb, _ParoiMarque.rgb, nuance, marque), DessousTeinte(terre, _SolCreux.rgb, _SolPlein.rgb, _SolMarque.rgb, nuance, marqueSol), mele);
        ton = lerp(paroi.ton, terre.ton, mele);
        normale = normalize(lerp(paroi.normale, terre.normale, mele));
        brillance = lerp(_ParoiMarque.w, _SolMarque.w, mele);
        if (mine) brillance = lerp(brillance, 0.66h, paroi.marque * marque * (1.0h - mele));   // V3.28.2 : le minerai accroche la lampe

        // De loin, la même image se répète : une seconde lecture, très large, casse la répétition.
        bool plat = abs(geo.y) > 0.7h;
        // Une maçonnerie est lue floue (V3.28.2) : nette, on y voyait les mêmes pierres, géantes.
        float tour = _ParoiCreux.w * 0.173, flou = tour * (_Genre.x > 2.5 && _Genre.x < 4.5 ? 14.0 : 1.0);
        large = SAMPLE_TEXTURE2D_GRAD(_Paroi, sampler_Paroi, (plat ? lieu.xz : float2(lieu.x + lieu.z, lieu.y)) * tour + 0.13, (plat ? lieuX.xz : float2(lieuX.x + lieuX.z, lieuX.y)) * flou,
            (plat ? lieuY.xz : float2(lieuY.x + lieuY.z, lieuY.y)) * flou).r - 0.5h;
        couleur *= 1.0h + 0.55h * large;

        if (prismes && !posee)
        {
            // Joints entre prismes : distance au bord (m), un peu rongée, creusée et ombrée ; le violet du Seuil y passe.
            half d = (half)(uv.y - abs(uv.x)) + (ton - 0.5h) * 0.035h;
            // V3.28.2 : jamais plus fine qu'un point de l'écran ; de loin, elle s'élargit et pâlit d'autant, au lieu de pointiller.
            float cote = uv.x < 0.0 ? -1.0 : 1.0, maille = abs(uvX.y - cote * uvX.x) + abs(uvY.y - cote * uvY.x);
            float largeur = max(0.0167, maille * 1.4);
            half reste = (half)sqrt(0.0167 / largeur);
            half fente = (1.0h - (half)saturate(d / largeur)) * reste, bord = 1.0h - (half)saturate(d / max(0.09, largeur * 2.0));
            joint = fente * saturate(0.45h + large * 3.2h + (ton - 0.5h) * 2.0h);   // la lueur ne sort que par endroits
            couleur *= (1.0h - 0.75h * fente) * (1.0h + 0.22h * bord * (1.0h - fente));
            normale = normalize(normale + (uv.x == 0.0 ? half3(0.0h, 0.0h, 0.0h) : (half)sign(uv.x) * cross(geo, half3(0.0h, 1.0h, 0.0h))) * bord * 0.25h);
        }
    }

    // Salissure, mousse, charbon : dans les creux d'abord.
    half sale = saturate(part.z * 1.7h - ton * 0.9h);
    couleur = lerp(couleur, _Salissure.rgb * (0.6h + 0.8h * ton), sale * 0.88h);

    // Mouillé : plus sombre, plus lisse ; une flaque efface le relief.
    half eau = saturate(uv.w * (half)_EdsDessous.z);
    half flaque = saturate((eau - 0.86h) * 9.0h) * saturate(geo.y * 4.0h - 2.6h) * saturate(1.35h - ton * 0.9h);
    couleur *= lerp(1.0h, 0.52h, saturate(eau * 1.15h - 0.12h));
    couleur = lerp(couleur, couleur * 0.55h, flaque);
    normale = normalize(lerp(normale, geo, flaque * 0.94h));
    brillance = lerp(brillance, 0.80h, eau * (0.55h + 0.45h * (1.0h - ton)));
    brillance = lerp(brillance, 0.96h, flaque) * (1.0h - 0.6h * sale * (1.0h - eau));

    // Lueurs propres : minerai, cristaux, algues ; joints du Seuil.
    half propre = max(lueur - 1.0h, 0.0h);
    half3 feu = _Lueur.rgb * (half)_EdsDessousJour.w;
    o.lueur = prismes ? feu * (saturate(lueur) * joint * (0.25h + 1.5h * ton) + propre * (0.30h + 0.6h * ton))
        : feu * (mine ? lueur * step(part.y, 0.1h) * 0.0h + propre : lueur * step(part.y, 0.1h) * (0.10h + 2.4h * ton * ton * ton));
    // Le verre d'une lanterne : du feu, dans tous les thèmes.
    o.lueur += half3(1.0h, 0.52h, 0.20h) * (saturate(lueur) * fer * 5.0h);
    o.couleur = max(couleur, 0.0h);
    o.normale = normale;
    o.brillance = saturate(brillance);
    o.flaque = flaque;
    o.creux = saturate(0.62h + 0.76h * ton);
    return o;
}

// Vacillement des flammes, par vagues lentes d'un endroit à l'autre : lu au sommet.
half DessousVacille(float3 lieu)
{
    float t = _EdsDessous.w;
    return (half)(1.0 + _EdsDessousFond.w * (sin(t * 7.3 + lieu.x * 0.31) * sin(t * 4.1 + lieu.z * 0.27) + 0.5 * sin(t * 13.7 + lieu.x * 0.11 - lieu.z * 0.19)));
}

// Lumière cuite reçue par le point : couleur du sommet (racine), jour, sens moyen d'où elle vient ; diffuse et reflet mouillé.
half3 DessousCuite(DessousPoint p, half3 geo, half3 vue, half3 code, half jour, half3 sens, half vacille, half ombre)
{
    half3 recue = code * code * (DESSOUS_LUMIERE * (half)_EdsDessous.x * vacille) + _EdsDessousJour.rgb * jour;
    recue *= ombre;
    half net = saturate(length(sens));
    half3 l = sens / max(net, 0.001h);
    half face = lerp(1.0h, clamp((saturate(dot(p.normale, l)) + 0.08h) / max(dot(geo, l) + 0.08h, 0.34h), 0.0h, 2.1h), net * 0.92h);
    half3 h = normalize(l + vue);
    half nh = saturate(dot(p.normale, h)), nv = saturate(dot(p.normale, vue));
    half dur = exp2(1.0h + 9.0h * p.brillance);
    half fuite = 1.0h - nv;
    fuite = fuite * fuite * fuite * fuite * (0.5h + 0.5h * fuite);
    half miroir = (0.04h + 0.60h * fuite) * p.brillance * p.brillance;
    half3 couleur = p.couleur * recue * (face * p.creux);
    couleur += recue * (miroir * (dur + 8.0h) * 0.045h * pow(nh, dur) * saturate(dot(p.normale, l) * 4.0h + 0.2h) * net);
    couleur += recue * (miroir * lerp(0.75h, 0.22h, p.flaque) * (0.6h + 0.4h * p.creux));     // ce que la salle renvoie dans une surface mouillée
    return couleur;
}

// Une lumière temps réel (la lanterne du héros, une flamme proche) : la même loi que « Lit » d'URP, sans ses variantes.
half3 DessousDirecte(DessousPoint p, half3 vue, half3 vers, half3 lumiere)
{
    half nl = saturate(dot(p.normale, vers));
    half3 h = normalize(vers + vue);
    half nh = saturate(dot(p.normale, h)), lh = saturate(dot(vers, h)), rude = max((1.0h - p.brillance) * (1.0h - p.brillance), 0.0078h), r2 = rude * rude;
    half d = nh * nh * (r2 - 1.0h) + 1.00001h;
    half reflet = r2 / (d * d * max(0.1h, lh * lh) * (rude * 4.0h + 2.0h));
    return (p.couleur * 0.96h + 0.04h * min(reflet, 60.0h)) * lumiere * (nl * p.creux);
}

#endif
