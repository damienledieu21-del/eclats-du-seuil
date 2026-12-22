// La neige de la Nuit Rouge (essai du 22 décembre 2026), partagée par tout ce qui blanchit l'hiver : Neige, Berge, Herbe, Feuillage, Eau (lac gelé).
// Le même calcul, testé, est dans EdS.Runtime (MoonLooks.RedSnow).
#ifndef EDS_NEIGE_ROUGE_INCLUDED
#define EDS_NEIGE_ROUGE_INCLUDED

half4 _EdsRedSnow;   // posée par StyleWorld : teinte (rgb) et part (a) ; 0 les autres nuits

// `couleur` : déjà éclairée ; `neige` : part de neige de ce point (0 à 1). La clarté reste, la couleur devient un rouge sombre et terne.
half3 EdsNeigeRouge(half3 couleur, half neige)
{
    return lerp(couleur, dot(couleur, half3(0.2126h, 0.7152h, 0.0722h)) * _EdsRedSnow.rgb, _EdsRedSnow.a * saturate(neige));
}
#endif
