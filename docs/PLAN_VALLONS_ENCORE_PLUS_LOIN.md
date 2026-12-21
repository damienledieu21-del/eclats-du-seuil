# Plan des Vallons encore plus loin (19 décembre 2026)

Décision de Damien du 19 décembre 2026, 14 h 36 : « Tout », aux huit idées proposées par Claude pour aller plus loin dans les Vallons
d'Aube ([décisions validées](FEUILLE_DE_ROUTE.md#décisions-validées)). Ce plan suit le [plan des Vallons au max](PLAN_VALLONS_AU_MAX.md)
(V3.16 à V3.23, fait ou en cours). Les numéros sont **V3.24.x**.

Ce qui est écrit ici est une **proposition de Claude** : les huit idées sont décidées, mais les règles, valeurs, noms et textes proposés
ci-dessous ne le sont pas tant que Damien ne les a pas validés (chaque PR repose ses vraies questions). Les six questions du plan sont
**fermées** : Damien a retenu les six recommandations de Claude le 19 décembre 2026, vers 14 h 50 ([en fin de plan](#réponses-de-damien)).

## Principes communs

- **D'abord ce qui existe** : chaque idée s'accroche aux systèmes livrés (faits de l'histoire, lieux reconstruits, événements du monde,
  exploration et `PuzzleRules`, rares nommées, Érance, cuisine et marque du pâtissier, fêtes aux vraies dates, réputation, saisons,
  collections). Un moteur nouveau seulement quand rien ne fait l'affaire.
- **Déterminisme** : aucun tirage hors `Pcg32` sur une clé stable (empreinte FNV-1a, comme le temps, les événements et le stock), aucune
  horloge réelle dans le cœur ; les dates réelles (saisons, fêtes, lune) entrent comme les saisons aujourd'hui : **date fournie par l'hôte**,
  et en réseau **la date du serveur** (message `season`, décision du 20 novembre 2026).
- **Récompenses** : expérience, cuivre, matériaux, apparences, titres, trophées, hauts faits, meubles. **Aucune puissance permanente
  nouvelle** : la progression sans fin reste la Constellation du Seuil (sujet 4), et les récompenses des fêtes restent cosmétiques
  (17 novembre 2026).
- **Jamais bloqué** : aucune idée ne ferme une quête principale (décision du 8 novembre 2026, « l'histoire n'est jamais bloquée »).
- **Formats** : chaque changement est versionné, documenté et testé ; l'ancienne version reste lue. Sauvegarde : `main` est en **v41** ;
  un sous-lot qui la change prend le numéro libre **au moment de la fusion** (la PR fusionnée en second fusionne `main` et renumérote),
  migrations testées depuis la v33.
- **Textes** proposés par Claude, relus par Damien. **Modèles 3D** : formes simples ou modèles déjà achetés ; tout achat Tripo est une
  **dépense à confirmer par Damien** (estimée dans la PR qui en aurait besoin). Ce plan n'engage aucune dépense.

## 1. Les Vallons se souviennent de toi

**Ce que voit le joueur** : ses grands choix changent les lieux pour de bon. Après l'**exil** de Mâchefer, les gens du hameau de la carrière
relèvent une **tour de guet** au bord de la route d'Ambre (échafaudages, puis la tour, un guetteur, un point sûr) ; s'il a été **jugé**
(verdicts `parjure` ou `carriere`), **sa bande se venge** : des feux sur la crête, une attaque du hameau menée par un lieutenant nommé, une
courte chaîne de quêtes jusqu'à lui. Sur la place du Bourg, un **panneau de la chronique** raconte ses exploits, avec le jour du monde
(« Jour 41 : la faille des ruines refermée par … ») ; les PNJ en citent parfois une ligne.

**Règles proposées**

- **Conséquences** : des **faits** existants (`fact.v323.machefer.exil`, `.parjure`, `.carriere`, Colin aidé ou livré, Croc-Gris, le loup
  blanc, faille restée ouverte, autels purifiés, lieux reconstruits) ouvrent des contenus par les **conditions** déjà là (PNJ présents sous
  conditions, histoire schéma 18 ; décor et services des **lieux reconstruits**, V2.43).
  - **Exil** : un sixième chantier, `tour_du_hameau`, ouvert par le fait d'exil (le catalogue des chantiers ne fait que grandir) ; ses
    paliers avancent seuls d'un palier par jour du monde **ou** avec l'aide du joueur (bois, pierre, planches).
  - **Jugé** : un événement `revanche_de_la_bande` (variante de l'attaque du hameau, V2.5, conditionnée au fait), plus fort au verdict
    `parjure` (« il a dit ton nom ») ; il cesse quand le **lieutenant** (rare nommée, catalogue V3.22) est vaincu, ce qui clôt la chaîne.
  - D'autres échos de tes choix, en données seulement : Colin livré → la cachette vide ; loup blanc abattu → une peau au mur de Gaspard ;
    faille restée ouverte → la cicatrice déjà là.
- **Chronique** : une entrée par exploit marquant (quête principale finie, chef de donjon ou Érance vaincus, Grand Solitaire, faille
  refermée, attaque repoussée, lieu reconstruit, concours gagné, haut fait rare). Elle est **écrite au moment où l'exploit est réglé**, avec
  le jour du monde ; une liste bornée (64 entrées, les plus anciennes résumées en une ligne « et bien d'autres choses »). Le panneau en
  montre les dernières ; le livre des exploits les montre toutes.

**Données** : `rebuilds.json` (un chantier), `zones` (un événement), `rares.json` (le lieutenant), histoire (PNJ, répliques, chaîne de
quêtes), textes ; catalogue `chronicle.json` (genres d'entrées, textes, priorité) ou bloc dans `collections.json`.

**Cœur / Unity / sauvegarde** : cœur, la règle d'écriture de la chronique (pure, déterministe, une entrée par clé jamais deux fois) ;
Unity, le panneau sur la place (formes simples) et la page du livre ; **sauvegarde**, `character.chronicle` (version suivante).

**Risques** : une partie ancienne n'a pas de dates pour ses exploits passés : au chargement, la chronique est **rebâtie** depuis les faits
et registres sans jour (« avant que l'on tienne la chronique ») ; ordre des entrées d'un même tick à fixer (ordre des événements stable).

## 2. Une échoppe pour chaque métier (la boulangerie et les six autres)

**Décision de Damien du 19 décembre 2026, 20 h 30** : l'idée de la boulangerie vaut pour **chacun des 7 métiers** de `crafting.json`
(forge, herboristerie, minage, pêche, cuisine, bûcheronnage, taille de pierre). Chaque métier a **son échoppe** : un étal, des clients,
une **réputation de métier**, des **commandes spéciales**. La boulangerie est l'échoppe de la cuisine, et la première à sortir.

**Ce que voit le joueur** : une **échoppe à lui** au marché du Bourg pour chaque métier (louée au prévôt du marché, un PNJ du Bourg à
créer). Il fabrique ou récolte, pose ses pièces sur l'étal, et les **villageois viennent acheter** aux heures du marché ; sa **réputation
de métier** monte (pour la cuisine : « mitron », « fournier », « maître boulanger des Vallons ») ; des **commandes spéciales** arrivent.

**Étals d'artisan, pas boutiques de marchands** : le nouveau moteur (`WorldSession.Stalls`, `stalls.json`, `character.stalls`) est
**distinct des boutiques des marchands** (`WorldSession.Shops`, `ShopRules`, [MONDE.md](MONDE.md)). L'échoppe du joueur est un **étal du
marché du Bourg**, pas la boutique de Firmin : celle-ci garde son commis **Bastien** ; en l'absence du joueur, c'est **Firmin** qui vend
un peu à l'étal (décision 3 de Damien, inchangée).

**Les sept échoppes (noms et clients proposés par Claude)**

| Métier | Échoppe | Ce qui s'y vend | Clients et commandes (lieux et PNJ du monde) |
|---|---|---|---|
| Cuisine | **Boulangerie** (au four de Firmin, PNJ existant) | pains, viennoiseries, pâtisseries | villageois ; galette de la Nuit des Lanternes, fouace des Semailles, **pièce montée d'un mariage**, pain bénit d'un enterrement |
| Forge | **Forge-armurerie** (forge de Maëlle et Garin l'armurier, PNJ existants) | fers, outils, pièces d'armure simples | **gardes** du Bourg et des portes, **mercenaires** de la guilde ; lot d'armes pour la garde, ferrures pour les fermes |
| Herboristerie | **Officine** | potions, onguents, tisanes | **abbaye** (malades à soigner) et villageois ; la commande change **selon la saison** (rhumes d'hiver, fièvres d'été) |
| Bûcheronnage | **Menuiserie** | planches, **meubles** | **maisons reconstruites** (V3.24.2) ; meubles pour un **mariage** ; charrettes et caisses pour le marché |
| Taille de pierre | **Atelier de lapidaire** | **gemmes**, **runes**, **meubles de pierre** | **château viticole** (pressoir, chai : dalles, bassins, bijoux) ; collectionneurs de passage |
| Pêche | **Poissonnerie** | poissons (la **fraîcheur** compte : un poisson pêché ce jour vaut plus) | **criée du ponton** (**à créer** : pontons et cabanes sur pilotis du lac) ; la table de l'auberge |
| Minage | **Comptoir de minerai** | minerai, lingots | **guilde** et **forgerons PNJ** ; le hameau des mineurs |

Les PNJ nouveaux (le prévôt du marché, les commis, les chefs de commande qui n'existent pas encore : un **intendant du château**, une
**sœur de l'abbaye**, un **chef des mineurs**, un **criéur du ponton**) sont **à créer** ; chaque PR vérifie les lieux et PNJ dans
[MONDE.md](MONDE.md) avant de les citer. La liste s'appuie sur des lieux déjà dans la zone (forge de Maëlle, four de Firmin, Garin, abbaye en
ruine, hameau des mineurs, pontons et cabanes sur pilotis du lac, château et son pressoir) ; la **criée du ponton** est **à créer**.

**Règles proposées** (les mêmes pour les sept échoppes : **un seul moteur commun, paramétré par des données**)

- **L'échoppe** : louée une fois (cuivre), elle a des **cases** (6, puis 9 et 12 avec la réputation de métier). Le joueur y pose **ses**
  pièces : seuls les produits **fabriqués ou récoltés par lui** se vendent (la marque `signedBy` de la V2.x s'étend à toutes les
  recettes et récoltes concernées) ; une pièce achetée à un marchand ne s'y vend pas : **acheter puis revendre ne rapporte toujours
  rien** (règle des prix du 7 novembre 2026).
- **Les clients** : aux heures du marché (et au grand jour de marché, V2.14), une **demande du jour** tirée par `Pcg32` sur la clé du
  jour (`zone.vallons/shop/<métier>/<jour>`) : combien de clients, ce qu'ils veulent ; la saison, la fête en cours et la météo (moins de
  monde sous l'averse) la changent. Un client servi paie le **prix de l'étal** (valeur du produit × qualité × palier de réputation des
  villageois, mêmes paliers que les marchands).
- **Un plafond de gains par jour et par échoppe** (**décision de Damien**, pas de plafond commun) : chaque échoppe a le sien, réglé dans
  ses données ; le four, la forge ou le ponton ne deviennent pas une mine d'or, et un métier ne bride pas les autres. La valeur du
  plafond reste une proposition de Claude.
- **Réputation de métier** : une grandeur par échoppe (0 à 1 000, paliers comme la réputation des factions), gagnée par les ventes, les
  commandes et les concours ; elle donne des titres, des cases, des recettes, des meubles pour la maison, **jamais de puissance**. Les
  villageois gagnent un peu aussi (+1 par jour de marché tenu).
- **En ton absence** (**décision de Damien**) : **un PNJ commis par métier** tient l'échoppe et vend un peu, comme Firmin : **trois pièces
  par jour au plus, sans réputation** (le commis de la boulangerie est Firmin, décision 3 ; Bastien reste le commis de sa boutique ; les six autres commis sont **à créer**).
- **Commandes spéciales** : une commande a un PNJ, un produit, une qualité minimale et un délai en jours du monde ; réussie, cuivre,
  réputation de métier et, pendant une fête, **monnaie de la fête** (une activité de fête de plus, règles du 17 novembre 2026) ; ratée,
  rien n'est perdu sinon la commande. Fêtes : une commande par fête et par échoppe qui s'y prête. **Mariages** : un événement de village
  (sujet 31), tiré quelques fois par saison. Le concours de pâtisserie reste **un par fête et par an**.
- **Commandes croisées** (**décision de Damien**) : une commande qui demande **plusieurs métiers** (un mariage : pièce montée de la
  boulangerie, meubles de la menuiserie, bague du lapidaire ; une garnison : armes de la forge et minerai du comptoir ; un banquet :
  pains, poissons et tisanes). Chaque pièce vient de l'échoppe du métier ; la **récompense est plus grosse** que la somme de commandes
  simples, et compte pour la réputation de chaque métier concerné. Elles ne s'ouvrent qu'une fois les échoppes concernées louées.
- **Titre « Maître artisan des Vallons »** (**décision de Damien**) : quand **toutes les échoppes** sont au **palier maximal** de réputation,
  le joueur reçoit le **titre** et un **meuble trophée** pour sa maison. **Jamais de puissance.**

**Données** : `crafting.json` (recettes nouvelles : galette, pièce montée, pain bénit, meubles, gemmes et runes à tailler ; marque sur
les recettes et récoltes vendables), **`stalls.json`** (au lieu de `bakery.json` : un bloc par échoppe, avec cases, demande, prix, paliers,
plafond du jour, commis, commandes ; le moteur est le même pour les sept), `merchants.json` (le prévôt loueur), histoire (commandes,
mariages, commandes croisées), textes.

**Cœur / Unity / sauvegarde** : cœur, `WorldSession.Stalls` (poser, retirer, servir, régler une commande, vente du commis ; refus
atomiques ; tirages `Pcg32`) ; Unity, l'étal garni (formes déjà là, LUMI), clients qui s'arrêtent, panneau de l'échoppe ; **sauvegarde**,
`character.stalls` (une entrée par métier : étal, cases, réputation, commandes en cours, ventes du jour, gains du jour).

**Risques** : la marque `signedBy` empêche d'empiler (règle de la V2.x) : il faut l'empilement **par fabricant** pour les pièces vendables,
sinon le sac déborde ; l'équilibre de l'or (plafond du jour de chaque échoppe, marge sur les ingrédients et les matériaux des marchands) ;
le nombre de PNJ et de textes à créer (sept commis, clients, commandes) : d'où le découpage en quatre PR ; les commandes croisées ne
doivent jamais bloquer une quête (« l'histoire n'est jamais bloquée »).

## 3. Une météo qui compte

**Ce que voit le joueur** : pendant un **orage**, la foudre tombe sur le **cercle des pierres levées** et **réveille quelque chose** (une
forme d'orage qui sort des pierres, à vaincre avant la fin de l'orage) ; au **printemps**, après plusieurs jours de pluie, **les gués de la
vallée débordent** : l'eau monte, le passage est coupé, il faut prendre le pont ou le bac du passeur, et la crue laisse des choses sur les
berges ; en **été**, par temps sec, un **champ prend feu** : les fermiers courent au puits, il faut aider à éteindre (seaux, couper la
part qui brûle) avant que les blés ne partent.

**Règles proposées** (le temps reste **recalculé**, sans état : `WorldWeather`, V2.2 ; fréquences gardées depuis le 6 novembre 2026)

- **Foudre sur les pierres** : une rare nommée de plus au catalogue V3.22 (« le Fils de l'Orage », forme d'écho chargée), condition
  `weather: storm`, au cercle des pierres levées (les rares savent déjà le temps, la saison, les faits) ; elle part si l'orage finit.
  Une pierre gravée « qui ne se lit qu'à l'éclair » (exploration, condition de temps) raconte pourquoi.
- **Crue des gués** : l'état « en crue » d'un gué est une **fonction pure** de la date (printemps) et de la pluie des derniers jours du monde
  (même recalcul que le sol mouillé). En crue, les passages `gue_vallee_sud` et `gue_vallee_nord` se ferment comme un passage de saison
  (mécanisme de la glace du lac, saisons v2) ; le **pont** reste ouvert (détour borné) ; le voyage rapide n'est jamais touché ; une
  personne dans l'eau à la montée est portée à la rive la plus proche. Après la crue : **épaves sur les berges** (trésors d'exploration à
  condition de temps passé).
- **Incendie de champ** : un événement du monde (genre nouveau `fire`, V2.5), en été, par temps clair, l'après-midi : un feu qui **grandit**
  par cases tant qu'il n'est pas éteint ; on l'éteint avec des **seaux** (puits du hameau ou de la ferme) et en **fauchant** ; réussi,
  récompense une fois, fermiers et villageois ; raté, le champ brûlé se voit quelques jours et la farine coûte plus cher chez l'épicière pendant
  ce temps (« l'échec a des conséquences pour un temps », sujet 39) ; il repousse.
- Plus loin, si le cœur le permet sans moteur nouveau : herbe sèche qui brûle sous un sort de feu (« décor comme arme », 29 octobre 2026).

**Données** : `rares.json`, `exploration.json`, `seasons.json` (crue, schéma 3), zones (événement `fire`, schéma suivant), marchands (prix
après l'incendie), histoire (répliques des fermiers, du passeur), textes.

**Cœur / Unity / sauvegarde** : cœur, règles pures de la crue et du feu ; un feu qui gagne demande un état de session (cases en feu),
**pas** dans le moteur de combat ; Unity, éclair qui frappe un menhir, eau qui monte au gué (nappe plus haute, courant), flammes et fumée
par cases, seaux ; **sauvegarde** : registre des événements (v13) déjà là ; pas de version nouvelle sauf la chance d'un butin de crue.

**Risques** : un passage qui se ferme sous un PNJ ou une créature (les mettre hors de l'eau à la montée) ; la recherche de chemin des
villageois quand le gué est coupé ; lisibilité de la crue (dire « Le gué est en crue » avant d'y entrer).

**Réalisé en V3.24.5** ([MONDE.md](MONDE.md#une-météo-qui-compte--foudre-crue-incendie-v3245-20-décembre-2026)) : saisons en **schéma 4**
(la 3 était déjà prise par les volumes de brume, V3.23.26), zones en schéma 21 ; les épaves de la crue sont dans `seasons.json` (`flood.wrecks`,
fouillées une fois par crue au registre du monde) plutôt que des trésors d'exploration (une condition « après la crue » aurait demandé un
schéma 3 de l'exploration) ; pas de bac du passeur (aucun passeur dans les Vallons ; le pont suffit, réponse 4) ; la pierre gravée de
l'orage est une pierre de l'exploration (`legible.weather`), sans format nouveau.

## 4. Nuits de lune fendue

**Ce que voit le joueur** : une nuit par mois, la lune fendue rougit, **l'Envers déborde dans les Vallons** : des failles s'ouvrent partout,
les Échos sortent en nombre, des reflets marchent sur les routes, les villageois **barricadent** portes et volets (on ne leur parle qu'à
travers la porte), les marchands sont fermés sauf un colporteur de l'Envers ; le **butin est rare** (poussière d'écho, éclats, une
apparence de la nuit). L'annonce vient la veille (la lune qui se teinte, les chiens qui hurlent).

**Règles proposées**

- **Calendrier lunaire** : une fonction pure `LunarCalendar` (`EdS.Domain/Time`, à côté de `SeasonCalendar`) qui suit la décision du
  31 octobre 2026 : **cycle de la lune fendue de 25 h en vrai** (pleine lune qui avance d'une heure chaque jour). Une fois par mois réel, le
  cycle choisi par la règle (le premier dont la pleine lune tombe dans le mois, sur la date fournie) devient la **nuit de lune fendue** :
  toutes les nuits du monde pendant ces heures-là. **Décision de Damien** : c'est la Nuit Rouge du sujet 32, une seule chose, une fois
  par mois réel, annoncée la veille et au calendrier ([décision 1](#réponses-de-damien)).
- **Débordement** : ce n'est pas un moteur neuf : des **failles** du V2.5 (`rift`) ouvertes en plusieurs lieux (vagues, refermer), des
  **populations à condition de lune** (comme `weather` sur une population, zones schéma suivant), les échos rôdeurs du Seuil qui grandit,
  un butin de nuit (`loot.lune_fendue`) ; les **villageois barricadés** par une condition de lune sur leurs places de nuit (histoire,
  schéma suivant : condition `moon`) ; les répliques savent la lune.
- **Sûreté** : les points sûrs restent sûrs ; une quête en cours n'est pas bloquée (le PNJ parle à travers la porte) ; les niveaux suivent
  le niveau du lieu et du joueur (zones en mélange).

**Données** : `seasons.json` ou `moon.json` (cycle, règle du mois, fenêtres), zones (populations de lune, failles), histoire (`moon`),
butin, textes ; calendrier dans le jeu (sujet 12 : « phases de la lune fendue » au calendrier).

**Cœur / Unity / sauvegarde** : cœur, `LunarCalendar` (entiers seulement, sans `double`) et ses conditions ; réseau, la date du serveur suffit
si elle porte l'heure (sinon **protocole 7**) ; Unity, lune rougie et fendue, ciel, volets fermés, failles partout, colporteur ;
**sauvegarde** : rien (recalculé de la date) sauf le registre des failles déjà là.

**Risques** : une date fournie qui saute (changement d'heure, fuseau) : la règle se calcule en UTC ; un joueur qui ne joue jamais cette
nuit-là la rate : l'annonce et le calendrier la montrent à l'avance ; charge des failles multiples sur un PC modeste (bornes de créatures
par secteur, [PERFS.md](PERFS.md)).

## 5. Les Échos qui racontent

**Ce que voit le joueur** : certains Échos ne se battent pas : ce sont des **Échos-souvenirs**, des silhouettes pâles qui **rejouent un
morceau de la Rupture** à l'endroit où il a eu lieu (Galeran sur la tour de signal, la reine Ysolde à l'abbaye, les Seuillards à la
carrière, le dernier mineur, la lune qui se fend vue du lac). On les approche, on regarde la scène, elle se range dans le **livre des
Échos** ; les retrouver tous **reconstitue l'histoire cachée des Vallons** et ouvre une **quête secrète**.

**Règles proposées**

- **Douze Échos-souvenirs**, un par grand lieu (comme les douze lieux de l'Envers), plus un treizième caché, à des conditions qui
  font explorer : moment de la journée, temps (brume), saison, **nuit de lune fendue** pour deux d'entre eux, l'Envers pour deux autres,
  un dans un donjon. Ils suivent la règle des Échos (7 novembre 2026 : « ce qui sort du Seuil ») : ils sortent du Seuil, ils ne
  reviennent pas d'une mort.
- **La scène** : le mécanisme du **souvenir de la Rupture** (chapitre 1, `scene.souvenir_de_la_rupture`) sert à rejouer chaque morceau
  (texte, voix, petite mise en scène), sans combat ou avec un combat court joué « dans la peau » d'un témoin ; la lecture se fait une
  fois, elle se relit au livre.
- **Le tout** : douze vus → le treizième se montre → la quête secrète (lieu caché, choix, titre, apparence, chapitre de la chronique).
  Les **pierres gravées** de la Rupture (V3.19) donnent les indices ; le carnet compte « Échos retrouvés : 7 sur 13 ».

**Données** : `exploration.json` (genre nouveau `echo`, schéma 2) ou catalogue `memories.json` ; histoire (scènes, quête secrète, faits
`fact.echo.<id>`) ; textes (le plus gros morceau : à relire par Damien) ; collections (haut fait, titre).

**Cœur / Unity / sauvegarde** : cœur, réutilise les découvertes (une fois par personnage, sauvegarde v35) et les scènes ; Unity, rendu
d'écho (`EchoLooks`), mises en scène courtes ; **sauvegarde** : la version d'exploration suffit si le genre y entre.

**Risques** : la **vérité de la Rupture** est du canon (sujet 2 : l'Ordre des Seuillards, Galeran, la lune fendue, Celui-qui-Attend) :
rien ne doit contredire le chapitre 5 : **décision de Damien**, la quête secrète ne change pas la fin, elle ajoute
([décision 6](#réponses-de-damien)) ; volume de textes.

## 6. La chasse aux sept cloches

**Ce que voit le joueur** : **sept cloches perdues** depuis l'Âge des Sept Couronnes, une par couronne : **sous l'eau** (grottes noyées,
au-delà du siphon), **dans l'Envers** (le clocher renversé du Bourg), **au sommet d'une falaise** (au-dessus de la cascade), dans le
clocher muet de la chapelle, au fond de la mine, sous la neige du col en hiver, dans l'arbre millénaire. Chacune se trouve, se **sonne**
(touche d'action, un son propre) ; quand les sept ont sonné, **le Cerf d'Aube** descend des hautes pierres et une **salle cachée des
Sept Couronnes** s'ouvre (**décision de Damien**, [décision 5](#réponses-de-damien)).

**Règles proposées**

- Sept découvertes d'exploration (V3.19) d'un genre « cloche » : indice, conditions (saison, marée et plongée existantes, Envers), une
  **énigme** `PuzzleRules` pour deux d'entre elles (l'ordre des coups, comme les cloches renversées de l'Envers), un gardien pour trois.
- La septième sonnée déclenche la **récompense finale** (découverte qui exige les sept, refus atomique si le sac est plein).
- Carnet : « Cloches des Couronnes : 4 sur 7 », et la **chanson du colporteur** (indices en vers, achetée à Renart).

**Données** : `exploration.json` (sept découvertes, deux énigmes), zones (pièces : cloches, socles, la corde de la falaise), histoire
(textes, faits), collections (haut fait, titre « Sonneur des Couronnes »).

**Cœur / Unity / sauvegarde** : cœur, presque rien de nouveau (un genre, peut-être un son) ; Unity, cloches en formes simples, sons
(CC0 ou synthèse), sommet atteint par un **sentier de corde** (pas d'escalade libre : elle est décidée pour le jeu complet, pas encore
faite) ; **sauvegarde** : découvertes déjà sauvegardées (v35).

**Risques** : la falaise : il faut un vrai chemin praticable jusqu'au sommet (obstacles, cases, chemin des créatures) ; la cloche sous
l'eau dépend de la coquille de souffle.

## 7. Donjons en mode héroïque

**Ce que voit le joueur** : un donjon fini revient en **Héroïque** : plus dur, avec **une règle en plus** (« Sans soins », « Ennemis
enragés », « Pièges réveillés », « Noir complet », « Un seul compagnon »), un **chrono** visible et un **record** à battre, et un butin
d'**apparences** propres à chaque donjon (armure, cape, arme aux couleurs du lieu).

**Règles proposées** (décisions de la feuille de route : niveaux **Normal, Héroïque, Mythique, puis paliers sans fin, avec chrono et
classement**, sujets 10 et 27 ; l'Érance, V3.21, reste telle quelle)

- **Ouverture** : au sceau du donjon, une fois le dernier chef vaincu en Normal ; Héroïque et Érance sont **deux modes séparés, non
  cumulables**, et l'Érance ne change pas (**décision de Damien**, [décision 2](#réponses-de-damien)).
- **Plus dur** : le renforcement de l'Érance (`ZoneScaling.Strengthen`, mêmes arrondis), à un taux à lui (proposé 160 %).
- **La règle en plus** : une **règle propre** à chaque donjon (son identité) et une **règle de la semaine** tirée par `Pcg32` sur la
  semaine du monde. Les règles sont des données (`dungeons.json`, schéma 2) qui touchent ce qui existe : interdire potions, plats et repos
  hors combat (« Sans soins ») ; renforcer les dégâts sous un seuil de PV (« enragés ») ; réarmer les pièges plus vite ; places des
  compagnons. Une règle qui demanderait le moteur de combat prend un journal et une référence nouveaux, à part.
- **Chrono** : compté en **ticks du monde** (jamais d'horloge réelle), de l'entrée au dernier chef ; une défaite l'arrête ; le record par
  donjon est gardé, avec trois **paliers de temps** (bronze, argent, or) qui donnent apparences et titres.
- **Butin d'apparences** : une pièce par chef à la première victoire héroïque, les paliers de temps pour le reste ; apparences
  (collections V3.17), jamais de statistiques.

**Données** : `dungeons.json` (schéma 2 : `heroic`, règles, taux, temps des paliers, butin) ; objets d'apparence ; collections ; textes.

**Cœur / Unity / sauvegarde** : cœur, `WorldSession.Dungeons` (mode, règles, chrono, records) ; Unity, sceau à deux choix, chrono à
l'écran, apparences (couleurs sur les pièces existantes) ; **sauvegarde** : `character.heroic` (records, paliers, apparences gagnées).

**Risques** : « Sans soins » et la remontée des PV hors combat (V3.16) : à couper dans le donjon seulement ; un chrono juste malgré les
haltes, les chargements et les points de sauvegarde ; équilibrage des chefs (à vérifier en jeu comme au V3.21).

## 8. Mode photo et cartes postales

**Ce que voit le joueur** : une touche ouvre le **mode photo** (caméra libre autour du héros, interface cachée, heure figée à l'image,
filtres, poses et gestes, profondeur de champ) ; des **points de vue cachés** (le haut du col au lever du soleil, la cascade gelée, le lac
sous la lune fendue, le Bourg depuis l'abbaye) se trouvent en explorant ; y prendre la photo bien cadrée ajoute une **carte postale** à
l'**album**, avec une légende ; l'album complet donne un titre et un meuble (le cadre des Vallons) pour la maison.

**Règles proposées**

- Mode photo : **affichage seulement** (`EdS.Runtime`, Unity) : le monde ne s'arrête pas en jeu partagé ; en solo, l'image se fige à
  l'écran pendant que le cœur continue (ou une pause du solo si elle existe ; refusé en combat). Les captures vont dans un dossier du
  joueur, hors de la sauvegarde.
- **Points de vue** (une vingtaine) : découvertes d'exploration d'un genre « point de vue » (lieu, rayon, direction à viser dans un cône,
  moment, saison, temps) ; la carte se gagne quand la photo est prise **au point, dans le bon sens, aux bonnes conditions** (contrôle
  côté cœur, sur la position et le regard, sans lire l'image).
- La **carte postale** de l'album est une illustration fixe (une vue de l'atelier, toujours la même), à côté de la capture du joueur.

**Données** : `exploration.json` (genre `viewpoint`), illustrations (vues rendues depuis le jeu par l'outil d'essai, aucun achat),
collections, textes.

**Cœur / Unity / sauvegarde** : cœur, presque rien (un genre de découverte, un contrôle de visée) ; Unity, l'essentiel (caméra libre,
interface cachée, filtres, capture, album) ; **sauvegarde** : découvertes (v35).

**Risques** : [PERIMETRE.md](PERIMETRE.md) range le mode photo au **lancement** : cette décision l'avance pour les Vallons (à noter là-bas
dans le sous-lot) ; caméra libre qui passe sous le terrain ou dans les murs (bornes, distance au héros) ; téléphone (gestes tactiles).

## Conflits et décisions à respecter

| Décision existante | Idée | Ce que propose le plan |
|---|---|---|
| Cycle de la lune fendue de **25 h en vrai** (31 octobre 2026) ; **Nuit Rouge** « quelques fois par saison » (sujet 32) | 4 | **Levé** (décision 1) : la nuit de lune fendue est la Nuit Rouge, une fois par mois réel, dans le cycle de 25 h. |
| L'**Érance** (V3.21, 12 décembre 2026) ; Normal, Héroïque, Mythique, chrono (sujets 10 et 27) | 7 | **Levé** (décision 2) : deux modes séparés, non cumulables ; l'Érance ne change pas. |
| L'histoire n'est **jamais bloquée** (8 novembre 2026) ; gués ouverts par la quête des passages (15 novembre 2026) | 3 | **Levé** (décision 4) : la crue coupe le gué, jamais le chemin ; pont et voyage rapide ouverts, aucune quête bloquée. |
| **Acheter puis revendre ne rapporte rien** ; marque du pâtissier ; un concours par fête et par an | 2 | Seuls les produits fabriqués ou récoltés par le joueur se vendent, pour les sept échoppes ; le concours ne change pas. |
| Récompenses des fêtes **cosmétiques**, monnaie gagnée aux activités de la fête (17 novembre 2026) | 2 | Une commande de fête est une activité de fête ; aucune statistique. |
| **Constellation du Seuil** : la seule progression sans fin (sujet 4) | toutes | Aucune puissance permanente nouvelle. |
| **Montures légendaires** par de longues quêtes (Cerf d'Aube, destrier de Galeran, bête de l'Envers ; sujet 7) | 6 | **Levé** (décision 5) : le Cerf d'Aube est la récompense des sept cloches. |
| **Écho** = ce qui revient après sa mort ou sort du Seuil (7 novembre 2026) | 5 | Les Échos-souvenirs sortent du Seuil : compatible. |
| Mode photo rangé au **lancement** ([PERIMETRE.md](PERIMETRE.md)) | 8 | Avancé pour les Vallons par la décision du 19 décembre 2026. |
| « Nuit Rouge, éclipse, comète » rangées **plus tard** ([PERIMETRE.md](PERIMETRE.md)) | 4 | La décision de Damien du 19 décembre 2026 avance la Nuit Rouge (nuit de lune fendue) aux Vallons ; éclipse et comète restent plus tard. |
| Pas de saisons dans l'Envers (26 novembre 2026) | 3, 6 | Ni crue ni incendie dans l'Envers ; la cloche de l'Envers ne dépend d'aucune saison. |

## Découpage en sous-lots

Ordre recommandé : d'abord ce qui réutilise le plus l'existant. Taille : **S** (une PR courte), **M** (une PR), **L** (deux PR, cœur
puis Unity, comme V2.50a et V2.50b).

### Vague 1 (en parallèle)

| Version | Chantier | Réutilise | Formats | Taille |
|---|---|---|---|---|
| V3.24.1 | Les sept cloches | exploration, `PuzzleRules`, plongée, Envers, collections | exploration (genre), contenu | M |
| V3.24.2 | Les Vallons se souviennent : conséquences et chronique | faits, lieux reconstruits, événements, rares, présence des PNJ | sauvegarde (chronique), rebuilds, zones, histoire | L |
| V3.24.3 | Mode photo et cartes postales | exploration (genre), collections, outil d'essai | exploration (genre) | M (surtout Unity) |

### Vague 2

| Version | Chantier | Réutilise | Formats | Taille |
|---|---|---|---|---|
| V3.24.4 | Donjons héroïques | Érance, `ZoneScaling`, sceaux, collections | donjons schéma 2, sauvegarde | L |
| V3.24.5 | Météo qui compte : foudre, crue, incendie | `WorldWeather`, rares, événements, passages de saison | saisons schéma 3, zones (événement `fire`) | L |
| V3.24.6 | **Moteur d'échoppe commun** + boulangerie : étal, clients, réputation de métier, commis, plafond, commandes | cuisine, marque du pâtissier, marchands, fêtes, réputation | `stalls.json`, cuisine, sauvegarde (`character.stalls`) | L |
| V3.24.6b | Forge-armurerie et officine | métiers forge et herboristerie, saisons, gardes, abbaye | `stalls.json` (données), crafting, textes | M |
| V3.24.6c | Menuiserie et atelier de lapidaire | bûcheronnage et taille de pierre, lieux reconstruits (V3.24.2), château viticole | `stalls.json` (données), crafting (meubles, gemmes, runes), textes | M |
| V3.24.6d | Poissonnerie, comptoir de minerai, **commandes croisées** et **titre de Maître artisan** | pêche (fraîcheur), minage, titres, meubles trophées | `stalls.json` (commandes croisées), sauvegarde (titre) | L |

### Vague 3

| Version | Chantier | Réutilise | Formats | Taille |
|---|---|---|---|---|
| V3.24.7 | Nuits de lune fendue | failles V2.5, Seuil qui grandit, populations à condition, PNJ de nuit | calendrier lunaire, zones, histoire (`moon`), peut-être protocole 7 | L |
| V3.24.8 | Les Échos qui racontent et la quête secrète | scène du souvenir, pierres gravées, exploration | exploration (genre `echo`), histoire, textes | L (gros en textes) |

La V3.24.6 pose le moteur commun et la boulangerie ; les V3.24.6b, c et d n'y ajoutent que des données et des textes (le titre de maître artisan
est le seul ajout de sauvegarde, en V3.24.6d), dans cet ordre. La V3.24.6c lit les lieux reconstruits de la V3.24.2 pour ses clients : si elle n'a pas fusionné,
la menuiserie garde ses clients du village. La V3.24.8 vient après la V3.24.7 (deux Échos ne se montrent que les nuits de lune fendue). Les deux vagues suivantes peuvent commencer
dès que la vague d'avant a fusionné ses formats communs (genres d'exploration : un seul schéma 2, pris par la première PR fusionnée,
les autres s'y ajoutent).

**Pour finir** : un essai de bout en bout des huit idées (sauvegardes d'essai posées à 2 ou 3 m de chaque chose, décision du
15 décembre 2026), puis le rapport à Damien.

## Règles de travail

- Une branche et une PR par sous-lot, depuis `main` ; relecture indépendante, revue Codex, fusion par Claude (règle 1 de
  [CLAUDE.md](../CLAUDE.md)).
- Chaque PR repose ses vraies questions de gameplay avec la recommandation de Claude, et avance sur la recommandation.
- Rien n'est vu dans Unity depuis le cloud : chaque PR le dit, et l'essai en jeu de Damien juge.

## Réponses de Damien

**Décisions de Damien du 19 décembre 2026, vers 14 h 50** : les six questions du plan (PR #398) sont fermées, toutes selon la
recommandation de Claude.

1. **Nuit de lune fendue** : c'est la **Nuit Rouge** du sujet 32, une seule chose, **une fois par mois réel** (date du serveur en
   réseau), le temps d'une pleine lune du cycle de 25 h, **annoncée la veille et au calendrier**.
2. **Héroïque et Érance** : **deux modes séparés, non cumulables** ; l'Héroïque a une **règle propre au donjon plus une règle de la
   semaine**, un chrono et des apparences ; **l'Érance ne change pas**.
3. **L'étal en ton absence** : on vend surtout quand le joueur tient l'étal ; en son absence, **Firmin vend un peu** (trois pièces par
   jour au plus, sans réputation). Le plafond de cuivre par jour est devenu une décision : **un plafond par échoppe** (décision 9).
4. **Le gué en crue** : il **coupe le gué** quelques jours au printemps, **jamais le chemin** ; le pont et le voyage rapide restent
   ouverts ; aucune quête n'est bloquée.
5. **Les sept cloches** : le **Cerf d'Aube** (monture légendaire du sujet 7, même vitesse que le cheval, avec un titre) et une **salle
   cachée des Sept Couronnes**.
6. **La quête secrète des Échos** : elle **ne change pas la fin** des Vallons ; elle ajoute une vérité cachée, un épilogue, un titre et
   une apparence ; les textes sont soumis à Damien.

**Décisions de Damien du 19 décembre 2026, 20 h 30** (l'idée 2 devient **une échoppe pour chaque métier**) :

7. **Les 7 métiers** de `crafting.json` ont chacun leur échoppe (étal, clients, réputation de métier, commandes spéciales) : boulangerie,
   forge-armurerie, officine, menuiserie, atelier de lapidaire, poissonnerie, comptoir de minerai (noms proposés par Claude).
8. **Un PNJ commis par métier** vend un peu en l'absence du joueur (trois pièces par jour au plus, sans réputation, comme Firmin).
9. **Un plafond de gains par jour et par échoppe** (pas de plafond commun).
10. **Commandes croisées** entre métiers (un mariage : pièce montée, meubles, bague), récompense plus grosse.
11. **Titre « Maître artisan des Vallons »** quand toutes les échoppes sont au palier maximal : titre et meuble trophée, jamais de puissance.

Restent : seules les pièces fabriquées ou récoltées par le joueur se vendent, jamais de puissance par la réputation de métier, tirages
`Pcg32`, refus atomiques. **Un seul moteur commun** (`stalls.json`, `character.stalls`). Les décisions 3 et 7 à 9 se complètent : le plafond
du jour est par échoppe, la vente en l'absence est faite par le commis du métier.

Les autres règles, valeurs, noms et textes du plan restent des propositions de Claude, à reposer dans la PR de chaque sous-lot.
