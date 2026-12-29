// V3.26.2 : la lumière sur la neige, partagée par Neige, Berge, Herbe et Eau (lac gelé). Le soleil doré ne la jaunit plus : elle prend sa clarté, et la
// teinte de la table (EdS.Runtime, LightTable : « neige.soleil », « neige.ombre »). Calcul seul, sans rien d'URP ; nombres en lumière (espace Linéaire).
#ifndef EDS_NEIGE_LUMIERE_INCLUDED
#define EDS_NEIGE_LUMIERE_INCLUDED

// Posées par StyleWorld ; jamais posées, elles valent 0 : la neige prend la lumière telle quelle.
half4 _EdsSnowSun;      // rgb : teinte au soleil, de clarté 1 ; a : part de lumière qui tourne autour du relief
half4 _EdsSnowShade;    // rgb : teinte à l'ombre, de clarté 1 ; a : 1 quand ces réglages sont posés
half4 _EdsGroundShine;  // rgb : lumière du bas du ciel ; a : brillance du sol (soir, sol mouillé)

half EdsClarte(half3 lumiere) { return dot(lumiere, half3(0.2126h, 0.7152h, 0.0722h)); }

half3 EdsNeigeSoleil(half3 soleil) { return lerp(soleil, EdsClarte(soleil) * _EdsSnowSun.rgb, _EdsSnowShade.a); }

half3 EdsNeigeOmbre(half3 ambiance) { return lerp(ambiance * half3(0.68h, 0.73h, 0.82h), EdsClarte(ambiance) * _EdsSnowShade.rgb * 0.9h, _EdsSnowShade.a); }

// Le soleil rasant pénètre un peu la neige : `face` est le produit normale . soleil.
half EdsNeigeFace(half face) { return saturate((face + _EdsSnowSun.a) / (1.0h + _EdsSnowSun.a)); }
#endif
