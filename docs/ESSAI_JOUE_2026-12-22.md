# Essai joué du 22 décembre 2026 (`main` à `c85f941`)

Éditeur Unity et jeu construit, sur le PC de Damien. Défauts relevés sur captures ; corrigés dans la branche `rendu-crue-orage-2212`. Les étals des
échoppes et les phrases de la Nuit Rouge sont traités à part.

**Ce qui est prouvé** : les règles d'affichage par les tests ; les scripts Unity compilent contre `tests/EdS.Unity.CompileCheck` ; les trois nouveaux
shaders, la neige, l'herbe et l'eau passent un compilateur HLSL, avec des bouchons à la place d'URP (pas le feuillage) ; la crue, les berges et le ciel d'orage ont été dessinés hors de Unity
avec leurs formules et regardés ([planche](cartes/crue_orage_2212.jpg)). **Ce qui ne l'est pas** : le rendu dans Unity, que personne n'a encore vu.

L'incendie refait dans la PR #420 est très réussi : rien n'y change.

## Défauts et corrections

| # | Gravité | Défaut | Cause | Correction |
|---|---|---|---|---|
| 1 | G | **Crue** : un tapis tressé brun et blanc, bombé, coupé net, posé sur l'herbe ; la rivière reste basse et bleue à deux mètres. | La nappe était un rectangle de 25 m au gué seul. Le quadrillage : une petite carte d'ondes régulières répétée tous les 2,2 m, deux fois en croix, aux pentes de plus de 45°, qui renvoyaient le ciel par morceaux nets. Redessiné hors de Unity, il est identique à la capture. | Une crue de 572 m qui suit la rivière et relie les deux gués, déborde jusqu'où le terrain l'arrête et se fond aux deux bouts. Eau brune sans image répétée, écume, débris portés par le courant à la hauteur de l'eau. |
| 1 bis | P | **Épaves du lendemain** (vérifiées par le calcul). | Au gué nord, la tache de vase dépassait de 1 m sur la rivière, au-dessus de l'eau. | La vase s'arrête au bord de l'eau. Les pièces, elles, étaient bien sur la berge. |
| 2 | M | **Rivière ordinaire** : un canal droit aux berges marron découpées. | Une bande de terre opaque de 1,1 m, de largeur constante. | Terre fondue dans l'herbe ; dans la vallée et les champs, le filet d'eau serpente dans son lit droit, avec pierres, galets, touffes et roseaux. Le village et les lacs gardent leur largeur d'eau. |
| 3 | G | **Orage** : ciel d'un jour nuageux, ni pluie, ni neige, ni éclair. | La météo suivait bien le monde (orage à 92 % à 17 h 52, jour 37). Mais la neige naissait à une hauteur comptée depuis 0 : au Cercle, le sol est à 37 m, elle mettait plus de 30 s à arriver, trois fois moins dense. Et le panorama de beau temps était seulement assombri. | Hauteur comptée depuis le sol (elle corrige aussi le col, à 230 m), air déjà plein de flocons au chargement, neige d'orage plus rapide et penchée ; plafond de nuages noirs ; éclair visible, deux battements doux au plus ; tonnerre inchangé. |
| 4 | M | **Nuit Rouge** : la neige vire au rose bonbon. | Le blanc renvoie à la fois la lune rouge et l'ombre bleue de la nuit. | Même clarté, dans un rouge sombre et terne, partout où il y a de la neige : sol, toits, herbe et arbres givrés, lac gelé. Lune et ciel inchangés. |
| 5 | P | La barre de compétences reste au bas de l'écran titre. | La partie rouverte derrière le titre affichait son interface avant que le titre ne soit opaque. | L'interface attend que le titre s'efface après « Continuer ». |
| 6 | P | « Tu es tombé… » touche les deux bords ; un haut fait en grand passe sur la boussole et l'heure. | Un cadre fixe sur une ligne ; un texte accroché au-dessus de la tête du héros, sans limite. | Une marge de 48 et deux lignes ; le grand texte reste sous la boussole, l'heure et les annonces. |

## À regarder au prochain essai

- Lieu `crue` (menu « Essais → Météo → Printemps ») : le bord de l'eau, la vitesse, la couleur ; la halte du gué a les pieds dans une dizaine de centimètres d'eau.
- La même vallée sans crue : les berges, les roseaux, les pierres.
- Lieu `orage` : la noirceur des nuages, la densité de la neige, la force des éclairs.
- Une Nuit Rouge sous la neige.
- Les saccades en arrivant dans la vallée : les berges et la crue se calculent sur un fil de calcul, mais ce n'est pas mesuré dans Unity.

## Limites

- Le tracé de la rivière reste droit : c'est un obstacle du monde. Des méandres demanderaient de changer `scenarios/zones/vallons.json` (collisions,
  gués, chemins, pêche), donc une décision de Damien.
- Les berges adoucies ne se voient que dans la fenêtre détaillée autour du héros ; au loin, la rivière reste une bande bleue.
- Dans la vallée, la marche s'arrête au bord du lit (la limite du jeu n'a pas bougé), donc jusqu'à 1,15 m avant l'eau là où une plage avance.
- Les personnages et les bêtes n'ont ni éclaboussures ni ralentissement dans l'eau étalée : aucune règle ne change.
- Le jeu n'a pas de réglage pour adoucir encore les éclairs.
