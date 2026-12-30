# Essai joué du 29 décembre 2026, au soir (jeu construit, 1920 × 1040, 30 à 35 images/s)

Neuf défauts, tous d'affichage, corrigés dans la V3.27.1 (branche `v3.27.1-essai-joue`, sur la V3.27.0). Règles de jeu, données, formats et positions du
cœur inchangés ; aucun achat, rien à réimporter.

**Ce qui est prouvé** : les règles par les tests (`V3271EssaiJoueTests`) ; les scripts Unity compilent contre `tests/EdS.Unity.CompileCheck` ; les bouches et
les cartes ont été regardées dans un rendu de contrôle hors de Unity. **Ce qui ne l'est pas** : tout le reste du rendu, et la durée des premières secondes,
que personne n'a encore revus dans le jeu.

| # | Défaut | Cause | Correction |
|---|---|---|---|
| 1 | **« F : parler à Gaspard » sans arrêt** en promenade. | Le compagnon suit le héros : il est toujours à portée. | `CompanionPrompt` : invite et nom seulement si le héros est arrêté depuis 1,5 s, hors combat, à moins de 2 m ou tourné vers lui ; ils partent au premier pas. F répond comme avant ; s'il a une quête à finir ou à donner, F lui parle d'abord et l'invite reste, même en marchant. Même règle pour l'explication d'un compagnon qui se tait. |
| 2 | **Entrée de la mine invisible.** | La porte n'avait pas de modèle à elle, et l'obstacle derrière elle se dessinait en palissade fermée. | `CaveMouths` : voir plus bas. |
| 3 | **Mini-carte** : herbe dans la mine, vert vif sous la neige. | Le peintre ne connaissait que le dehors ; sa peinture n'a pas de saison. | Sous terre, un peintre à part (roche, sol, étais, rails, eau, cristaux ; les 14 dessous). Dehors, `MapSeason` teinte l'image déjà peinte, une fois par saison et par cran de neige (quatre) : 10 ms, contre 0,8 à 2,8 s pour la repeindre (mesuré ici, pas sur le PC). |
| 4 | **Dialogue** : les deux corps se chevauchent. | Le cœur laisse parler à bout touchant. | `DialogueStance` : le corps **montré** du héros recule jusqu'à 1,2 m au pas de marche, tous deux se font face, puis il revient. Place cherchée hors des murs, des étals, de l'eau et des gens ; si rien n'est libre, il reste. |
| 5 | **Carte** : libellés du voyage hors des boutons, noms serrés. | Un nom long sur une ligne ; tous les noms écrits dès le plus petit grossissement. | Colonne élargie, nom puis niveau sur deux lignes, taille ajustée. De loin, les lieux ; en approchant, les points sûrs, les portes et ateliers, puis les gens ; le repère sous la souris a toujours son nom. |
| 6 | **Haut de l'écran** illisible sur un ciel clair. | Texte posé sur le ciel, bande à 45 % ; les noms pouvaient s'y poser. | Voile sombre aux bouts fondus sous la boussole, l'heure et l'état du monde : contraste calculé sur la neige d'au moins 4,5 pour l'heure et 3 pour les directions. `NameBoard.Reserve` : aucun nom dans cette place. |
| 7 | **Banc, table ou tonneau** devant la caméra. | Seuls les grands décors étaient dans la liste qui s'efface. | `PropFade` : les petits meubles (0,3 à 2,5 m de haut) s'effacent s'ils cachent le buste ou la tête, ou les jambes quand ils sont tout près de la caméra. Une comparaison de boîtes par objet : ni rayon ni allocation. Les bancs et le tonneau des noces, fondus dans un seul maillage, sont maintenant à part. |
| 8 | **Cendre** pile entre la caméra et le héros. | À l'arrivée, le compagnon se tient derrière le héros, du côté de la caméra. | Il ne se dessine plus tant qu'il cache le héros (son ombre reste), et revient un tiers de seconde après. |
| 9 | **Premières secondes** : 13 images/s, saccades à 350 ms. | Voir plus bas. | La pose finit derrière l'écran titre, quatre secondes au plus. |

## 2. Les entrées des dessous

Sept portes du dehors mènent à un dessous. **Aucune n'a dû bouger.**

| Porte | Avant | Maintenant |
|---|---|---|
| Mine (`porte_mine_galeries`) | rien, une palissade fermée | bouche de 5 m : roche, cadre de bois, galerie noire, rails, lanterne |
| Grotte de la cascade (`porte_grotte_cascade`) | rien, la falaise nue | arche de roche, noir du passage, lanterne |
| Crypte de l'abbaye (`porte_crypte_abbaye`) | rien, le sol du chœur | portail de pierre en arc brisé contre le mur du chœur, marches, lanterne |
| Égouts, place du marché | bouche au ras du sol | la même, avec deux arceaux et une lanterne sur poteau |
| Égouts, déversoir | modèle du déversoir | le même, avec une lanterne |
| Grottes noyées | modèle des roselières | le même, avec une lanterne |
| Galeries du Seuil | pierres levées | les mêmes, avec une lanterne |

Les trois bouches nouvelles sont construites par le code, sans collision, tournées vers l'arrivant, et s'effacent devant la caméra. Les lanternes suivent celles
du monde (éteintes le jour). Le dortoir de l'abbaye, l'arène du camp, le souvenir et les failles ne sont pas des dessous : inchangés. Au-delà de 384 m, le
décor lointain ne les dessine pas.

## 5. Les noms de la carte

« Carreau de la mine » sur « Grande carrière et mine » n'a **pas été reproduit** par le calcul : avec l'ancienne règle, aux quatre grossissements et sur les
sauvegardes de l'essai, aucun nom n'en touchait un autre, mais ils étaient serrés et posés sur les points des voisins. La nouvelle règle en écrit moins et leur
donne plus d'air. À revoir dans le jeu.

## 9. Ce qui se construisait encore après « Continuer »

Trouvé en lisant le code et en mesurant ce qui peut l'être hors de Unity ; **pas mesuré sur le PC**.

- **Les corps lointains** (journal « Corps faits après l'écran ») : au moins un par image, jusqu'au dernier. Un corps habillé coûte à lui seul plusieurs budgets
  d'image : c'est la cause la plus probable des 13 images/s soutenues.
- **Le décor des noces** : construit après l'écran, un gros morceau par image. Le maillage du décor demande ici 25 à 50 ms de calcul, le banquet 12 à 28 ms, sur
  une machine bien plus rapide et sans l'envoi à la carte graphique : de bons candidats pour les images à 350 ms.
- **Le Bourg** : maisons et plantes posées par lots, puis, à la dernière pièce, la sonde des reflets prise d'un coup (six rendus de la place).
- **Les habitants** (deux par image), les étals et leurs clients.
- **Les premiers rendus** : seule la direction d'arrivée était dessinée derrière l'écran ; tourner la vue découvrait des matières et des images jamais vues.

Tout cela se pose maintenant derrière l'écran titre (`ArrivalSettle`), tant qu'il en reste et **quatre secondes au plus**, puis le monde est dessiné une fois dans
chacune des quatre directions. Ce qui reste vient ensuite comme avant, sauf les corps à plus de 50 m, espacés de 0,15 s. Le journal écrit « Pose finie derrière
l'écran titre » avec la durée, et « il en reste » si les quatre secondes n'ont pas suffi.

**Shaders** : `EdS/Ciel`, `EdS/Sol` et `EdS/Facade` sont préchauffés par ces quatre rendus, avec les réglages exacts du moment (ombres, brume, lampes), ce qu'une
liste écrite à la main ne garantirait pas. Aucun relevé n'est nécessaire pour l'arrivée. Les variantes d'un autre moment (premier soir, première pluie) se
compilent encore en jouant : pour les ajouter, refaire le relevé dans Unity, « Éclats du Seuil → Shaders : relever en jouant », avec la place à midi, à 20 h et sous
la pluie, une porte de dessous, puis Ctrl+P. Le relevé actuel (68 variantes) est antérieur à ces trois shaders.

## Limites

- « Continuer » peut répondre jusqu'à quatre secondes plus tard qu'avant. La durée se règle dans `ArrivalSettle.MostSeconds`.
- Le voyage rapide vers le Bourg en fête garde l'ancien chemin : le décor des noces s'y pose encore en arrivant.
- Pendant un dialogue, seul le héros recule ; la personne se tourne, sans quitter sa place.
- Un meuble dont la matière ne sait pas devenir transparente reste opaque. Les flammes des bougies du banquet restent dessinées quand la table s'efface.
