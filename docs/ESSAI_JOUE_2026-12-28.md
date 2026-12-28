# Essai joué du 28 décembre 2026 (jeu construit de `main`, `a5f5af5a`)

Neige, étals, échoppe, titre, crue, orage et nuit ordinaire validés sur captures. Cinq points restaient ; quatre sont corrigés dans la branche
`essai-2812`. Règles de jeu, données et formats inchangés.

**Ce qui est prouvé** : les règles par les tests ; les scripts Unity compilent contre `tests/EdS.Unity.CompileCheck`. **Ce qui ne l'est pas** : la
construction dans Unity et le rendu, que personne n'a encore relancés.

| # | Défaut | Cause | Correction |
|---|---|---|---|
| 1 | **Aucune brume dans le jeu construit** (visible dans l'éditeur). | Réglage « Fog Modes » jamais posé, donc « Automatic » : Unity ne garde que la brume des scènes construites. `Jeu.unity` est vide, sa brume est posée en jouant : ses variantes étaient retirées. | `EdsBuildFog` passe le réglage sur « Custom » (linéaire et exponentiel) avant chaque construction, puis compte les variantes gardées. Réglage impossible : une fenêtre ; variantes absentes : un avertissement en Console. |
| 2 | **Nuit Rouge** : neige brun sable. | Teinte trop terne après la correction du rouge tomate. | Teinte entre les deux, un peu froide : environ (94, 34, 39) à l'écran d'après la loi tirée des deux captures. |
| 3 | **Fumée presque noire** au-dessus du fournil. | Ni incendie ni événement : la fumée éclairée du Particle Pack, déjà écartée de la forge en V1.10, restait aux cheminées. | La fumée grise du jeu à toutes les cheminées. |
| 4 | **Fougère dans l'étal de la forge**. | Les étals ne sont pas des obstacles : le semis des plantes ne les connaissait pas. | `StallGround` : aucune plante semée à moins de 1,6 m d'un étal ou de son décor. |
| 5 | **Crue trop mate**. | Piste : l'eau prend son reflet dans la lumière d'ambiance (`SampleSH`), bien plus sombre que le ciel affiché ; le rendu de contrôle, avec un ciel clair fixe, brille déjà. | **Pas fait** : à régler en regardant Unity (finition). |

## Autres réglages posés seulement en jouant

- **Grottes, Envers, « Noir complet », souvenir** : leur brume passait par les mêmes variantes et manquait aussi. Le point 1 les corrige. Leur
  lumière, elle, n'en dépend pas.
- **Lueurs** (`_EMISSION`) et **voiles additifs** (rais de lumière, Échos) : aucun défaut constaté, mais rien ne garantissait leurs variantes ;
  `EdsBuildShaders` emporte un modèle de chacun.

## Limites

- **Durée** : aucune image n'est réimportée. Les passes à brume ont jusqu'à trois fois plus de variantes : la prochaine construction les compile une fois
  et sera plus longue ; les suivantes les reprennent. Durée non mesurée.
- La brume revient partout dans le jeu construit, donc aussi au loin par temps clair (de 315 à 900 m sur PC modeste), comme dans l'éditeur.
- L'herbe en brins pousse encore sous les étals ; seules les plantes semées (fougères, buissons) sont écartées.

## Relecture par un agent indépendant (PR #432)

Ce n'est pas une revue Codex. Trois remarques traitées : la fumée d'un four froid à l'arrivée repart quand il chauffe ; seules les passes à brume sont comptées,
et ce compte n'ouvre plus de fenêtre ; le modèle des lueurs garde son mot-clé.

## À regarder au prochain essai

La brume à 5 h au lac ; le loin par temps clair ; l'orage ; une grotte, l'Envers et « Noir complet » ; la Nuit Rouge ; la fumée du fournil de jour et de nuit, et quand le four s'éteint puis
se rallume.
