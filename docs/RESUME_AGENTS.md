# Résumé pour les agents — Éclats du Seuil

À lire **à la place** de toute la documentation. Ensuite, chercher seulement les passages utiles avec `grep` (voir la carte plus bas). Détail complet : [CLAUDE.md](../CLAUDE.md).

## 1. Le projet en 3 lignes

- *Éclats du Seuil* : MMORPG fantasy PC/mobile, surtout jouable en solo dans un monde partagé.
- Ce dépôt = le cœur C# du jeu (simulateur de combat déterministe), indépendant d'Unity, du réseau et de l'interface.
- Rôles : **Damien décide** (gameplay, dépenses ; fusions automatiques sous conditions, voir ci-dessous) ; **Claude développe** (code, tests, docs, PR) ; **Codex relit** les PR (voir AGENTS.md). Une auto-revue Claude n'est jamais présentée comme une revue Codex.

## 2. Règles absolues

- Fusion automatique (décision de Damien du 29 novembre 2026) : Claude fusionne une PR seulement si `build-test` est vert et la revue Codex sans remarque sur la tête actuelle ; l'accord de Damien reste nécessaire pour un changement de gameplay validé, une dépense ou un changement de ces règles. Jamais d'auto-merge de GitHub, jamais de push sur `main`, jamais de `--force`, jamais de suppression de branche distante.
- Tout passe par une branche et une PR (brouillon tant qu'elle n'est pas prête). Ne jamais réécrire un commit poussé : corriger par un nouveau commit.
- Ne pas modifier `.github/workflows/` sans le signaler dans la PR. Aucun secret nulle part. Ne toucher à aucun autre dépôt.
- Les décisions de gameplay validées ne changent jamais en silence : poser la question à Damien dans la PR.
- Ne pas affirmer sans preuve : distinguer « code écrit », « tests locaux verts », « CI verte », « revu », « fusionné ».
- S'arrêter pour demander seulement pour : arbitrage de gameplay non couvert, dépense, rupture d'architecture, fusion hors règle.

## 3. Contrats techniques

- **Déterminisme** : tick logique de 50 ms, aucune horloge réelle, virgule fixe `Fixed` (échelle 10 000), RNG `Pcg32`, ordre d'événements stable, aucun état global mutable, journaux identiques octet par octet.
- **Projets portables** (`EdS.Domain`, `Simulation`, `Data`, `Data.Json`, `Runtime`, `Net`, `World`) : `netstandard2.1`, C# 9, **aucune dépendance externe**, pas d'API .NET récente (cela va dans `EdS.Tools` ou `EdS.Cli`).
- **Unity** compile `src/` directement : tout nouveau projet reçoit un `.asmdef` (mêmes références que le `.csproj`) ; aucune sortie de compilation dans `src/`. Scripts `unity/Assets` : C# 9, sans nullabilité, compilés en CI via `tests/EdS.Unity.CompileCheck`.
- **Arithmétique vérifiée** (`checked`, `IntMath`), pas de débordement silencieux, précontrôle numérique avant le premier tick.
- **Refus atomiques** : une opération refusée ne modifie rien ; budgets réservés avant toute mutation ; files et déclencheurs bornés.
- Définitions immuables, état mutable seulement dans le moteur, un seul validateur, erreurs avec chemin précis.
- **Formats versionnés** : tout changement (journal, schémas, empreinte) est versionné, documenté, testé. **Les journaux figés ne sont jamais modifiés** : on en fige de nouveaux.

## 4. Versions actuelles (vérifiées dans le code)

| Élément | Version | Où (grep) |
|---|---|---|
| Sauvegarde | v48 (v47 et antérieures encore lues ; v48 : fraîcheur des poissons et commandes croisées dans `character.stalls`, V3.24.6d, chaînée après la 47 ; v47 : Échos-souvenirs regardés « echo.… » dans `exploration.done`, V3.24.8, chaînée après la 46 ; v46 : échoppes d'artisan `character.stalls` (pièces de ta main, échoppes louées), décisions de Damien du 19 décembre 2026 (20 h 30), V3.24.6, chaînée après la 45 ; v45 : Héroïque des donjons `character.heroic` (records, course en cours, apparences portées), décision de Damien du 19 décembre 2026, V3.24.4, chaînée après la 44 ; v44 : cartes postales de l'album `character.exploration.postcards`, mode photo, décision de Damien du 19 décembre 2026, V3.24.3, chaînée après la 43 ; v43 : chronique du Bourg `character.chronicle` et jour d'un chantier qui avance seul `rebuilds.*.since`, V3.24.2, chaînée après la 42 ; v42 : cloches sonnées « bell.… » dans `exploration.done` et monture `mount.cerf_aube`, le Cerf d'Aube, V3.24.1, chaînée après la 41 ; v41 : dégâts du joueur lui-même `own` dans une occurrence de boss du monde, butin du Grand Solitaire à 10 % de la vie perdue sous les coups du héros, décision de Damien du 15 décembre 2026, V3.23.12, chaînée après la 40 ; v40 : place exacte de reprise facultative `resume.position` (`at`, `facing`), écrite par l'outil d'essai seulement, V3.23.11 ; v39 : boss du monde `character.worldBosses`, occurrences en cours et dégâts au village, V3.23, chaînée après la 38 ; v38 : arène du camp `character.arena`, V3.22, chaînée après la 37 ; v37 : réveil renforcé des donjons `character.erance` (réveils vaincus, jour du dernier, réveil en cours), V3.21, chaînée après la 36 ; v36 : forge poussée, `upgrade`, `gems`, `rune` d'une instance, V3.20, chaînée après la 35 ; v35 : exploration récompensée `character.exploration` (découvertes faites, chasses en cours), V3.19 ; v34 : collections `character.collections` (bestiaire, hauts faits, livres, trophées, titre affiché) et sacs portés `character.bags`, V3.17 ; v33 : la source dans `character.corruption`, défi de la source, V2.42.3 ; v32 : autels purifiés `character.corruption`, corruption qui s'étend et recule, V2.42.1 ; v31 : coffres repris au fort `events[].recovered`, quête de reprise, V2.41.3 ; v30 : jour du dernier échec `events[].lostDay`, contrecoup d'un pillage sur ses jours, revue Codex de la PR #240, V2.41.1 ; v29 : maison du joueur `character.home`, V2.53.1, décisions de Damien du 20 novembre 2026 ; v28 : lieux reconstruits `character.rebuilds`, V2.43.1, décisions de Damien du 19 novembre 2026 ; v27 : fêtes d'Orsédia `character.feasts` : portefeuille par fête, récompenses, rattrapage, titre de fête, décisions de Damien du 17 novembre 2026 ; v26 : titre actif `character.cards.shown`, décision de Damien du 16 novembre 2026 ; v25 : cartes à la taverne `character.cards` : graine, victoires, compteurs du jour, partie en cours, mises du 16 novembre 2026 ; v24 : marque du pâtissier `signedBy` à toute qualité, concours de pâtisserie ; v23 : cases explorées `character.explored`, V2.29 (2) ; v22 : monture `character.mount`, V2.28d (2b) ; v21 : pêche et carnet `character.fishing`, vague 4 ; v20 : troupe des compagnons `character.companions`, compagnons ; v19 : point de reprise `resume` : dernier point sûr approché et son secteur, V2.28a ; v18 : registre purgé des clés de mort, `sectors`, V2.26 ; v17 : aspect du héros `character.look`, créateur de personnage, V2.16 ; v16 : stock des marchands `character.stock`, concours `story.festivals`, V2.10) | `SaveValidator.cs` (`CurrentSchemaVersion`) |
| Catalogue d'objets | v10 (`forge` : améliorations +1 à +10, pierres, runes, armes légendaires, V3.20 ; v9 : `bagSlots` et `bag`, sacs, V3.17 ; v8 : `craftQuality`, pâtisserie de concours) | `ItemValidator.cs`, `Items/ForgeValidator.cs` |
| Collections (catalogue) | v5 (v1 à v4 encore lues ; v5 : grandeur `masterStalls`, titre « Maître artisan des Vallons », V3.24.6d ; v4 : grandeur `postcards` et meuble `piece` d'un haut fait, album complet, V3.24.9 ; v3 : paliers propres d'une espèce, grandeurs des rares et de l'arène, V3.22 ; v2 : grandeurs de l'exploration pour les hauts faits, V3.19 ; v1 : bestiaire, hauts faits, paliers, titres, apparences, livres, trophées, V3.17) | `Collections/CollectionsModel.cs` (`CollectionsValidator`) |
| Règles (contenu) | 0.19.0 (écrit « 0.19.0-provisoire » ; repos hors combat `combat.rest`, V3.16 ; 0.18.0 : esquive `combat.dodge`) | `data/v0/rules.json` (`contentVersion`) |
| Moteur | 0.40.0 (un compagnon ne prend jamais de lui-même un ennemi aux PV infinis, piège ou mannequin, V3.23.9 ; 0.39.0 : à l'écart des bêtes `aloof`, part des dégâts des compagnons `companionDamagePercent`, V3.23.5 ; 0.38.0 : anneau, cercle en disques, route d'un ennemi, V3.23 ; 0.37.0 : repos hors combat, V3.16 ; 0.36.0 : marche dans la neige, V2.44.2 ; 0.35.0 : réconfort d'un plat de fête, sous-lot F7 ; 0.34.0 : monture ; 0.33.0 : compagnons) | `CombatEngine.cs` (`Version`) |
| Journal | 33 (`aloof`, `companionDamagePercent` dans l'en-tête ; 32 : anneau, disques, route ; 31 : repos ; 30 : neige ; 29 : réconfort ; 28 : monture) | `CombatEngine.cs` (`LogFormatVersion`) |
| Scénarios (schéma) | 27 (`companionDamagePercent` et `aloof` d'un assaillant, V3.23.5 ; 26 : `ring` et `innerRadius`, `discs`, `behavior.route`, V3.23 ; 25 : actions `rest` et `restEnd`, repos hors combat, V3.16 ; 24 : actions `snow` et `snowEnd`, neige ; 23 : actions `comfort` et `comfortEnd`, réconfort ; 22 : `mount`, `carried.mounted`, actions `mount` et `dismount`, monture ; 21 : `companion`, actions `order` et `duo`, compagnons ; 20 : action `dodge`, esquive ; 19 : aire d'une zone à région jusqu'à 4 096 obstacles, V2.28c ; 18 : `carried`, V2.26) | `ScenarioValidator.cs` |
| Instantané (format) | 13 (`routeIndex`, `routeArrivedTick`, impact `disc`, zone `innerReach`, V3.23 ; 12 : `restedTick`, repos, V3.16 ; 11 : `snowbound`, neige ; 10 : `comforted`, réconfort ; 9 : monture) | `CombatEngine.Snapshot.cs` (`FormatVersion`) |
| Protocole réseau | 6 (message `season` : date du serveur, V2.44.1, décision du 20 novembre 2026 ; 5 : esquive) | `src/EdS.Net/Protocol.cs` |
| Zones (schéma) | v21 (v20 à v7 encore lues ; v21 : événement `fire` (incendie d'un champ : cases, puits, rythmes du feu et des fermiers, saisons), `EdS.World/FieldFire.cs`, `WorldSession.Fire.cs`, V3.24.5 ; v20 : `facts`, `notFacts`, `stronger` sur un événement du monde : événement conditionné aux faits du personnage, V3.24.2 ; `rare` sur une population (créature rare nommée, venue réglée par `rares.json`), V3.22 ; secrets `secrets` (coffres et stèles de lore, fouillés une fois, clé `<zone>/secret/<id>`), V2.52a ; l'Envers : étage `envers` et reflet `mirror` (`of`, `scenario`, `remove`), aire composée par `ZoneValidator.Reflect`, failles au même point, V2.51a ; eau des portes `water` (`tide`, `diveMs`) : marée et plongée des grottes noyées, `EdS.World/Tides.cs`, V2.50.1 ; étage `floor` (surface, dessous), genre de porte `kind`, bornes des portes relevées (64, 512 et 32 par case ; 256 zones reliées), V2.45.1 ; territoire des populations, V2.26 ; région : cases de 128 m et secteurs, V2.25.3) | `Zones/ZoneValidator.cs`, `Zones/RegionGrid.cs` |
| Fabrication (schéma) | v5 (v4 encore lue ; `zone` facultatif sur un nœud : nœuds des donjons, `seasons` facultatif sur une recette : plats de saison, V3.23.27 ; v4 : `seasons` facultatif sur un nœud : nœuds de saison, saisons du 15 novembre 2026) | `Crafting/CraftingModel.cs` |
| Histoire (schéma) | v20 (v4 à v19 encore lues ; v20 : condition `moon` (« red », « omen »), 12 répliques par nœud, nuits de lune fendue, V3.24.7 ; v19 : au plus 128 PNJ et 128 dialogues (64 avant), V3.24.6b ; v18 : présence d'un PNJ sous conditions `npcs[].present`, Mâchefer dans la cage jusqu'au verdict, V3.23 ; v17 : conditions `season`, `corruptionAtLeast`, `corruptionBelow`, objectifs dans les zones reliées, faits des chefs des dessous et `fact.secret.<secret>`, V2.57, contenu 0.40.0, textes 0.50.0 ; `lane` sur `contestOpen` et `contest` : piste de concours, deux concours à la même fête, décision du 16 novembre 2026, en v16 ; `hasSigned` et `present`, concours de pâtisserie, en v15 ; fêtes aux vraies dates en v14 ; fêtes en v13, V2.10 ; réputation en v12, V2.7 ; 32 répliques par dialogue depuis v11, 16 avant) | `Story/StoryValidator.cs` |
| Exploration récompensée (schéma) | v2 (v1 encore lue ; v2 : cloches des Sept Couronnes `bells` et salle cachée `crowns`, `EdS.World/WorldSession.Bells.cs`, V3.24.1 ; Échos-souvenirs `echoes` ajoutés à la v2, le treizième secret, `EdS.World/WorldSession.Echoes.cs`, faits `fact.v3248.echos.douze` et `.treize` appris par le monde, V3.24.8 ; v1 : trésors, pierres gravées, cartes au trésor, énigmes, chasses, rangs ; moteur d'énigmes `PuzzleRules`, `EdS.World/WorldSession.Discoveries.cs`, V3.19) | `Exploration/ExplorationValidator.cs` (`CurrentSchemaVersion`) |
| Pêche (schéma) | v2 (v1 encore lue ; poste sur un passage saisonnier `passage` : pêche sous la glace ; concours du lac `contest`, V3.23) | `Fishing/FishingModel.cs` (`FishingValidator.CurrentSchemaVersion`), `EdS.World/WorldSession.Fishing.cs`, `WorldSession.FishingContest.cs` |
| Donjons (schéma) | v2 (v1 encore lue ; v2 : donjons héroïques, bloc `heroic` (force, règles, règles de la semaine) et `dungeons[].heroic` (règle propre, pierre, paliers de temps) ; `EdS.World/Heroic.cs`, `WorldSession.Heroic.cs`, V3.24.4 ; essai du 21 décembre 2026 : pierre à 3 m de toute découverte, touche d'action au plus proche `AdventureSession.Nearest.cs` ; v1 : pièges : assaillants immortels de l'équipe `pieges` écrits dans `scenarios/zones/<zone>_pieges.json`, désarmement, marée ; portes fermées par une découverte ; réveil renforcé « Érance » : sceau, rangs, récompenses ; `EdS.World/WorldSession.Dungeons.cs`, V3.21) | `Dungeons/DungeonValidator.cs` (`CurrentSchemaVersion`) |
| Rares nommées (catalogue) | v1 (17 rares depuis le Fils de l'Orage, V3.24.5 ; 16 depuis Brisaille, V3.24.2 ; avis de chasse, occasions déterministes ; `EdS.World/Rares.cs`, `WorldSession.Rares.cs`, V3.22) | `Rares/RaresModel.cs` (`RaresValidator`) |
| Arène du camp (catalogue) | v1 (dix épreuves, vagues et duels, records ; `WorldSession.Arena.cs`, V3.22) | `Arena/ArenaModel.cs` (`ArenaValidator`) |
| Guilde (schéma) | v3 (v2 encore lue ; avis de chasse `rareDaily`, `rare`, V3.22) | `Guild/GuildModel.cs` (`GuildValidator`) |
| Échoppes d'artisan (catalogue) | v4 (v1 à v3 encore lues ; v4 : fraîcheur `goods[].freshPercent`, commandes croisées `cross`, les sept échoppes, V3.24.6d ; v3 : faits voulus par une commande `orders[].facts` (maison reconstruite), menuiserie et atelier de lapidaire, V3.24.6c ; v2 : prévôt du marché `provost`, auprès de qui se louent les étals (v1 : à l'étal), forge-armurerie et officine, V3.24.6b ; v1 : une échoppe par métier : étal, demande du jour, commis, plafond du jour, paliers de réputation de métier, commandes ; moteur commun `EdS.World/Stalls.cs`, `WorldSession.Stalls.cs`, distinct des boutiques des marchands ; la boulangerie, V3.24.6) | `Stalls/StallsModel.cs` (`StallsValidator`) |
| Lune fendue (catalogue) | v3 (v1 et v2 encore lues ; v3 : `homes[].words`, phrase de chacun derrière sa porte, `WorldSession.DoorWords`, décision du 22 décembre 2026 ; v2 : `homes`, porte où rentre chaque PNJ nommé la Nuit Rouge, correctifs du 21 décembre 2026 ; `Zones/EventTexts.cs` : textes exigés de tout événement ; lune posée devant l'astre du ciel `EdS.Runtime/SkyMoon.cs` ; v1 : créatures de la Nuit Rouge, Échos de la brume dehors, failles de la lune, marchands ouverts, colporteur de l'Envers, signes ; calendrier pur `EdS.Domain/Time/LunarCalendar.cs` ; `EdS.World/Moon.cs`, `WorldSession.Moon.cs`, V3.24.7 ; sauvegarde inchangée) | `Moon/MoonModel.cs` (`MoonValidator`) |
| Chronique du Bourg (catalogue) | v1 (panneau, entrées réglées par un fait ou une quête, traces de tes choix ; `EdS.World/Chronicle.cs`, `WorldSession.Chronicle.cs`, V3.24.2) | `Chronicle/ChronicleModel.cs` (`ChronicleValidator`) |
| Compagnons (catalogue) | 1 | `Allies/CompanionModel.cs` (`CompanionValidator`) |
| Lieux reconstruits (schéma) | v3 (v2 et v1 encore lues ; `opensWith`, `selfDays` : chantier ouvert par un fait, qui avance seul, V3.24.2 ; portes des intérieurs `rebuilt.doors`, V2.43.4 ; chantiers par paliers, V2.43.1 ; faits `fact.rebuild.<lieu>.started`, `.<palier>`, `.done`) | `Rebuilds/RebuildModel.cs` (`CurrentSchemaVersion`), `EdS.World/Rebuilds.cs` |
| Maison du joueur (schéma) | v1 (achat, paliers, meubles sur la grille de 0,25 m, coffre ; `EdS.World/Home.cs`, `WorldSession.Home.cs`) | `Homes/HomeModel.cs` (`HomeValidator.CurrentSchemaVersion`) |
| Saisons (schéma) | v4 (v1 à v3 encore lues ; v4 : crue des gués `flood` (printemps, pluie des jours d'avant, épaves), `EdS.World/Floods.cs`, `WorldSession.Floods.cs`, gués fermés par `SectorWorld.ClosedPassages`, V3.24.5 ; v3 : volumes de brume `mistEchoes.volumes`, Échos de la brume dans le jeu, tirage du jour `EdS.World/MistEchoes.cs`, V3.23.26 ; v2 : vigne, neige en plaine et au col, créatures de saison, V2.44.2, décisions de Damien du 20 novembre 2026 ; v1 : Échos de la brume, lac gelé, île ; calendrier `EdS.Domain/Time/SeasonCalendar.cs`) | `Seasons/SeasonModel.cs` (`CurrentSchemaVersion`) |
| Boss du monde (schéma) | v3 (points faibles `weakPoints`, nom et réparation des objectifs, V3.23 ; v2 : scénario des formes, une forme par phase ; v1 encore lue ; `EdS.World/WorldBoss.cs`, `WorldSession.WorldBoss.cs`) | `WorldBosses/WorldBossModel.cs` (`CurrentSchemaVersion`) |
| Fêtes d'Orsédia (schéma) | v2 (v1 encore lue ; `stall`, étal du forain, en v2 ; 108 références, monnaies, titres, activités, marchand de fête ; décisions de Damien du 17 novembre 2026, sous-lots F1 à F3 ; moteur : `EdS.World/WorldSession.Feasts.cs`, `Feasts.cs`) | `Feasts/FeastModel.cs` (`FeastValidator.CurrentSchemaVersion`) |
| Caravanes (schéma) | v2 (v1 encore lue ; quête de reprise au fort `recovery`, V2.41.3 ; v1 : caravanes et attaques des bandits, V2.41.1 ; l'attaque devient un événement de la zone, sorte `Caravan`, sans changer le schéma des zones) | `Caravans/CaravanModel.cs` (`CaravanValidator.CurrentSchemaVersion`), `EdS.World/Caravans.cs` |
| Corruption (schéma) | v2 (v1 encore lue ; défi de la source `challenge`, V2.42.3, non sauvegardé : une partie rechargée en plein défi fait disparaître le gardien, à relancer avec F ; v1 : corruption qui s'étend et recule, V2.42.1 : source, terres, autels, règles ; état recalculé du temps du monde et des autels purifiés) | `Corruption/CorruptionModel.cs` (`CorruptionValidator.CurrentSchemaVersion`), `EdS.World/Corruption.cs` |
| Marchands (schéma) | v7 (v2 à v6 encore lues ; jours et saisons d'une offre permanente, pâtisseries de Firmin ; boutiques à horaires, fournées, grand jour de marché, V2.14 ; stock vivant, prix, contrecoups, étal ambulant, V2.10) | `Merchants/MerchantModel.cs`, `Merchants/ShopRules.cs` |

Référence figée : `tests/EdS.Data.Tests/Fixtures/reference-0.40.0-contenu-0.6.0-regles-0.19.0` (V3.23.9 : mêmes corps qu'en 0.39.0 ; la précédente, `reference-0.39.0-contenu-0.6.0-regles-0.19.0`, V3.23.5 : mêmes corps qu'en 0.38.0 ; la précédente, `reference-0.38.0-contenu-0.6.0-regles-0.19.0`, Grand Solitaire, V3.23 : `scenarios/espace_solitaire.json` ; la précédente, `reference-0.37.0-contenu-0.6.0-regles-0.19.0`, repos hors combat, V3.16 : `scenarios/espace_repos.json` ; la précédente, `reference-0.36.0-contenu-0.6.0-regles-0.18.0`, neige : `scenarios/espace_neige.json` ; la précédente, `reference-0.35.0-…`, réconfort : `scenarios/espace_reconfort.json` ; la précédente, `reference-0.34.0-…`, monture : `scenarios/espace_monture.json`, `EdS.Simulation/Engine/CombatEngine.Mount.cs` ; la précédente, `reference-0.33.0-…`, compagnons : `scenarios/espace_compagnon.json`, `EdS.Simulation/Engine/CombatEngine.Companions.cs` ; la précédente, `reference-0.32.0-…-regles-0.18.0`, esquive, reste figée).
À ne pas confondre : version du contenu des règles (0.19.0) et version de leur schéma (`DataFormat.RulesSchemaVersion`, actuellement 18).

## 5. Où chercher

| Sujet | Fichier | Exemple |
|---|---|---|
| Lot en cours, décisions validées | `docs/FEUILLE_DE_ROUTE.md` | `grep -ni "lot 13" docs/FEUILLE_DE_ROUTE.md` |
| Vision, choix du jeu complet | `docs/CADRAGE.md`, `docs/cadrage/` | `grep -n "Q18" docs/CADRAGE.md` |
| Ordre des chantiers | `docs/PLAN_LOT_11.md`, `docs/PLAN_ALPHA.md` | `grep -n "L11-D1" docs/PLAN_LOT_11.md` |
| Moteur de combat | `docs/MOTEUR.md`, `src/EdS.Simulation` | `grep -rn "LogFormatVersion" src` |
| Formats et données | `docs/DONNEES.md`, `src/EdS.Data*`, `data/` | `grep -n "schéma" docs/DONNEES.md` |
| Builds, classes | `docs/BUILDS.md` | `grep -n "talent" docs/BUILDS.md` |
| Formules | `docs/FORMULES.md` | `grep -rn "Fixed" src/EdS.Domain` |
| Textes, ton, PNJ | `docs/ECRITURE.md` | `grep -n "Gaspard" docs/ECRITURE.md` |
| Monde, zones | `docs/MONDE.md`, `docs/ARCHITECTURE_MONDE.md`, `src/EdS.World` | `grep -rn "ZoneValidator" src` |
| Grande carte (4 × 3 km, cases, étages) | `docs/PLAN_GRANDE_CARTE.md` | `grep -n "V2.26" docs/PLAN_GRANDE_CARTE.md` |
| Combat dans l'espace | `docs/COMBAT_ESPACE.md` | `grep -n "portée" docs/COMBAT_ESPACE.md` |
| Réseau, serveur | `docs/RESEAU.md`, `src/EdS.Net`, `src/EdS.Server` | `grep -n "Version" src/EdS.Net/Protocol.cs` |
| Unity | `docs/UNITY.md`, `tests/EdS.Unity.CompileCheck` | `find src -name "*.asmdef"` |
| Cadres et textes du HUD (largeur, deux lignes) | `src/EdS.Runtime/HudPlates.cs`, `HudLayoutV21.cs` | `grep -n "PromptFor" src/EdS.Runtime/HudLayoutV21.cs` |
| Rendu de l'incendie, du seau, de la crue, de la foudre | `src/EdS.Runtime/MeteoLooks.cs` (règles, budgets), `unity/Assets/EdS/Game/MeteoView*.cs`, `FieldWheat.cs`, `MeteoParticles.cs` | `grep -n "Budget" src/EdS.Runtime/MeteoLooks.cs` |
| Rendu des étals d'artisan (pièces en vente, pancartes, budgets) | `src/EdS.Runtime/StallLooks.cs` (table des pièces), `StallBuild.cs`, `StallShapes.cs`, `StallAtlas.cs`, `StallClients.cs`, `unity/Assets/EdS/Game/StallView.Etals.cs`, `StallView.Clients.cs`, `scripts/atelier/etals/` | `grep -n "Good(" src/EdS.Runtime/StallLooks.cs` (une pièce ajoutée à `stalls.json` y reçoit son dessin) |
| Cours de la crue, berges, ciel d'orage ; rendu de contrôle hors de Unity | `src/EdS.Runtime/FloodCourse.cs`, `RiverDecor.cs`, `WeatherCycle.StormSky` ; `Crue.hlsl`, `CielOrage.hlsl` ; `eds apercu-crue` et `scripts/apercu_rendu.py` | `grep -n "Voir un rendu" docs/UNITY.md` |
| Performances (audit, Profiler, F9) | `docs/PERFS.md`, `src/EdS.Runtime/PerfRules.cs` | `grep -n "PC modeste" docs/PERFS.md` |
| Limites connues d'un lot | `docs/LIMITES_LOT_*.md` | `grep -ni "limite" docs/LIMITES_LOT_12.md` |
| Périmètre, crédits, builds CI | `docs/PERIMETRE.md`, `docs/CREDITS.md` | `grep -n "^#" docs/PERIMETRE.md` |
| Tests | `tests/EdS.{Domain,Data,Simulation}.Tests` | `grep -rn "\[Trait(\"Category\"" tests` |
| Catégories de tests | `scripts/test-category.sh` | `grep -n "World" scripts/test-category.sh .github/workflows/ci.yml` |
| Scénarios | `scenarios/` (dont `zones/`, `coop/`, `mesures/`) | `ls scenarios/zones` |
| CI | `.github/workflows/ci.yml` | `grep -n "name:" .github/workflows/ci.yml` |
| Outils, ligne de commande | `src/EdS.Tools`, `src/EdS.Cli` | `grep -rn "simulate" src/EdS.Cli` |

## 6. Vérification avant push et CI

Avant chaque push : **une seule vérification**, limitée à ce qui est touché, sorties filtrées.

```bash
set -o pipefail   # sans lui, un tube rend le code de tail, et un échec passerait pour réussi
dotnet restore 2>&1 | tail -3
dotnet build --no-restore -c Release -warnaserror 2>&1 | tail -15
dotnet test --no-build -c Release --filter "<classes ou catégories touchées>" 2>&1 | tail -8
# + scénario de référence (simulate, cmp avec le journal figé, replay) si règle, donnée ou moteur change
```

- Si `dotnet` manque : voir la section « Vérification » de CLAUDE.md.
- La vérification complète (toutes les étapes de `ci.yml`, catégories, scénario de référence, `test_ci_provenance.py`) est faite par la **CI** sur chaque commit poussé ; la structure exacte des travaux (Release, Debug, parallélisme) : voir `ci.yml`.
- Check à exiger : **`build-test` vert** sur la tête de la PR, plus une revue Codex sans remarque sur cette même tête. Une CI en échec se corrige par un nouveau commit.
- `gh pr` ne marche pas en session cloud : utiliser `gh api` (REST), par exemple `gh api repos/{owner}/{repo}/commits/{sha}/check-runs`.
- Message de commit : `Lot 8.2 (n/m) : …`. Rapport de PR : SHA, ce qui est fait, tests (chiffres), limites, questions pour Damien.

## 7. Méthode économe (choix de Damien du 4 novembre 2026, en plus de CLAUDE.md)

- Lire avec `offset`/`limit` ; jamais un gros doc en entier.
- Filtrer toutes les sorties (`grep`, `tail`, `head`, `cut -c1-200`).
- Une seule vérification complète ; ne pas relancer ce que la CI refait.
- Partir de la carte ci-dessus, puis `grep -n` ciblé, puis lecture de quelques lignes autour.
- Rapport final d'environ 15 lignes : ce qui est fait, SHA, tests, limites, questions.
