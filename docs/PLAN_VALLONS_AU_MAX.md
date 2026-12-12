# Plan des Vallons au max (11 décembre 2026)

Décision de Damien du 11 décembre 2026, vers 20 h 40 : « Tout, au max », avec plusieurs agents en parallèle, puis un grand essai de bout
en bout ([décisions validées](FEUILLE_DE_ROUTE.md#décisions-validées)). Ce plan range ce qui reste des chantiers 21 à 30 du
[plan jusqu'à l'alpha](PLAN_ALPHA.md) et les défauts encore ouverts des essais de décembre ([essai complet du 10 décembre](ESSAI_COMPLET_2026-12-10.md),
[essai joué du 10 décembre, soir](ESSAI_JOUE_2026-12-10_SOIR.md)). Les numéros de version suivent ceux du dépôt
(V3.16 et après), pas ceux du plan jusqu'à l'alpha.

## Ce qui est fait

Blocs 1 et 2 du plan jusqu'à l'alpha ; donjons (mine, grottes noyées, crypte, égouts, galeries, grotte de la cascade), pêche, cuisine,
cartes, maison, Envers des Vallons ; lieux de la grande carte habillés de modèles Tripo (V3.15.x) ; moulin et sa roue dans la rivière
(V3.14.7) ; rochers moins blancs (V3.15.8).

## Vague 1 (en parallèle)

| Version | Chantier | Contenu |
|---|---|---|
| V3.16 | Réglages et défauts | Points de vie qui remontent lentement hors combat ; niveau de départ affiché pour chaque lieu ; tri des créatures trop près des chemins et des portes ; bord du monde visible depuis la lisière ; neige des hauteurs plate ; marché du Bourg vide une quinzaine de secondes ; caméra cachée par le décor ; potion peut-être rendue après une chute et mesure du voyage rapide (6,1 à 8,8 s), défauts 10 et 9 de l'essai joué du 10 décembre au soir. |
| V3.17 | Collections | Bestiaire du joueur (paliers de victoires, points faibles, butin révélé, petit bonus), hauts faits à points (dont des cachés), titres, livres à lire, trophées de boss, sacs. |
| V3.18 | Créatures des donjons | Au moins 8 sortes de monstres par donjon : nouvelles créatures (règles, données, comportements), modèles Tripo. |

## Vague 2

| Version | Chantier | Contenu |
|---|---|---|
| V3.19 | Exploration récompensée | Trésors cachés, pierres gravées, cartes au trésor, énigmes du Seuil, chasses avec pistage. |
| V3.20 | Forge poussée | Améliorations +1 à +10, pierres à sertir, runes, arme légendaire. |
| V3.21 | Donjons au max | Pièges, énigmes, fantôme de nuit de la crypte, réveil renforcé. |

## Vague 3

| Version | Chantier | Contenu |
|---|---|---|
| V3.22 | Arène et rares nommés | Arène du camp ; créatures rares nommées liées aux contrats de la guilde. |
| V3.23 | Ce qui reste à moitié | Grand Solitaire à l'écran (et ce qui lui manque dans le moteur) ; compagnon de combat (chantier 29 du plan jusqu'à l'alpha) qui suit le joueur dans le monde ; canne, bouchon et carnet de pêche dans Unity ; suite de Mâchefer livré. |

## Pour finir

Grand essai de bout en bout : les chapitres 1 à 5, les intérieurs, les dessous, l'Envers, le combat en temps réel, les saisons (dont la
chute gelée en hiver), puis le rapport à Damien.

## Règles de travail

- Une branche et une PR par chantier, depuis `main` ; relecture indépendante, revue Codex, fusion par Claude (règle 1 de
  [CLAUDE.md](../CLAUDE.md)).
- Un changement de format de sauvegarde prend le numéro suivant **au moment de la fusion** : la PR fusionnée en second fusionne `main` et
  renumérote sa version.
- Les textes (quêtes, livres, hauts faits) sont proposés par Claude et relus par Damien.
- Crédits Tripo : 160 restants le 11 décembre 2026 ; les créatures demandent un rachat par Damien (dépense à confirmer, estimation dans la
  PR du V3.18).
