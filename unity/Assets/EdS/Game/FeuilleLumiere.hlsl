// V3.29.2 : la lumière dans les feuilles, la même pour les arbres de l'atelier (Feuillage.shader) et pour ceux de la rase campagne (Campagne.shader) : une couleur ne
// saute plus de l'un à l'autre. Calcul seul, lu tel quel par le rendu de contrôle hors de Unity (scripts/atelier/campagne/apercu.py) ; nombres en lumière.
#ifndef EDS_FEUILLE_LUMIERE_INCLUDED
#define EDS_FEUILLE_LUMIERE_INCLUDED

// La lumière du ciel dans un arbre : les feuilles se la renvoient, elle y perd son bleu (il donnait des arbres turquoise à l'ombre).
half3 FeuilleCiel(half3 ciel)
{
    return lerp(ciel, dot(ciel, half3(0.2126h, 0.7152h, 0.0722h)) * half3(1.00h, 1.07h, 0.62h), 0.62h);
}

// Le soleil sur le houppier : la face éclairée tourne autour du volume, sans bord net.
half FeuilleFace(half face)
{
    return saturate((face + 0.25h) / 1.25h);
}

// Le soleil au travers des feuilles, vues à contre-jour ou par leur dos : un vert jaune, vif. `dos` : regard vers le soleil (0 à 1) ; `face` : normale . soleil.
half3 FeuilleTraverse(half3 teinte, half dos, half face)
{
    return teinte * half3(1.22h, 1.20h, 0.42h) * (dos * dos * dos * 0.80h + 0.20h * saturate(0.25h - face));
}

// La correction d'un imposteur : sa couleur peinte, déjà ombrée, vers celle de l'arbre proche (rgb) ; a : 1, seulement ce qui est vert (le tronc et les branches gardent la
// leur, à peine éclaircie) ; 2, tout l'arbre (feuillage roux, rameaux nus).
half3 FeuilleImposteur(half3 peinte, half4 correction)
{
    half feuille = max(saturate((peinte.g / max(peinte.r, 0.001h) - 1.02h) * 7.0h), step(1.5h, correction.a));
    return peinte * lerp(min(correction.rgb, half3(1.35h, 1.25h, 1.15h)), correction.rgb, feuille);
}
#endif
