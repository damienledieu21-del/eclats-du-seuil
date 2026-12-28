# Grandes idées pour les Vallons

> **Décision de Damien du 28 décembre 2026** : les dix idées sont toutes voulues (« je les veux toutes »), une par une ; chaque dépense reste
> à confirmer avec Damien. Le mariage ([PLAN_MARIAGE.md](PLAN_MARIAGE.md)) passe d'abord.

28 décembre 2026. Propositions de Claude, rien n'est décidé. Vérifié dans `main` a5f5af5a.

Tailles : **petite** (une PR courte), **moyenne** (une ou deux PR), **grande** (trois PR ou plus).

## 1. Ce qui existe déjà (donc pas proposé)

| Sujet | État | Où |
|---|---|---|
| Chronique, sept échoppes, météo, Nuit Rouge, Échos-souvenirs, sept cloches, donjons héroïques, mode photo | Fait (V3.24.1 à V3.24.10) | `FEUILLE_DE_ROUTE.md`, `RESUME_AGENTS.md` |
| Trésors, énigmes, chasses, rares nommées, arène, réveil des donjons | Fait | `exploration.json`, `rares.json`, `arena.json`, `dungeons.json` |
| Boss du monde | Un seul : le Grand Solitaire, qui assiège la porte de l'Est | `worldbosses.json`, `MONDE.md` |
| Reconstruction de lieux | Six chantiers, tous hors du Bourg | `rebuilds.json`, `chronicle.json` |
| Attaques | Le hameau et les caravanes. Aucune attaque de bandits sur le Bourg | événements de `zones/vallons.json`, `caravans.json` |
| Fêtes | Douze, avec décor, marchand et monnaie | `feasts.json` |
| Habitants | 283, avec leur journée | `MONDE.md` (V2.58) |

### Ce qui manque

- **Les jeux des fêtes ne se jouent pas.** À part les concours, une activité se fait en parlant à un invité : `WorldSession.JoinFeast` vérifie la distance et donne la monnaie. Il n'y a ni vraie course, ni vraie joute.
- **On ne voit le passé que par morceaux** : une salle jouable (`souvenir_rupture.json`) et treize scènes d'Échos à regarder (`exploration.json`).
- **Les barques et les moutons sont du décor** (`MONDE.md`, V3.15.2 et section des hautes collines).
- **Aucun spectacle de théâtre, conseil du Bourg ni blizzard** : rien dans les textes du jeu (`texts/fr.json`), à part le mot « théâtre » dans l'annonce d'une fête et le nom d'un décor.

## 2. Mes trois préférées

### 1. Les Vallons d'avant

- **Ce que tu vis** : une porte s'ouvre sur les Vallons d'il y a trois cents ans, au matin de la Rupture. L'abbaye est debout, la lune est entière, les gens vivent leur dernière journée sans le savoir. Tu parles, tu explores, et le soir le ciel se fend.
- **Pourquoi c'est nouveau** : on a des souvenirs courts, jamais une grande carte du passé, vivante et sans combat obligatoire.
- **Réutilisé** : la carte en miroir de l'Envers (`mirror` dans `envers_vallons.json`), les Échos-souvenirs, les emplois du temps, les modèles de l'abbaye et du château.
- **Taille** : grande.
- **Dépense** : 0 pour commencer. Peut-être une abbaye intacte à acheter ensuite, à confirmer.
- **Risque** : contredire l'histoire validée. On ne change pas le passé, et Celui-qui-Attend reste un mystère.

### 2. La nuit où le Bourg a tenu

- **Ce que tu vis** : trois jours avant, Aude allume deux feux : une armée de bandits arrive. Tu prépares le Bourg avec tes sept métiers (flèches, remèdes, barricades, pain). La nuit venue, tu défends les portes avec la garde, la guilde et ceux que tu as aidés.
- **Pourquoi c'est nouveau** : les attaques actuelles sont petites et visent le hameau. Ici, toute l'histoire du joueur compte : chaque ami gagné tient un bout du mur.
- **Réutilisé** : attaques par vagues, palissade et portes, réputations, échoppes, compagnons, Chronique.
- **Taille** : grande.
- **Dépense** : 0.
- **Risque** : trop de combattants pour un PC modeste (le moteur en accepte 128). Il faut des vagues courtes, porte après porte. Une défaite abîme le Bourg quelques jours, jamais pour toujours.

### 3. Le lac se retire

- **Ce que tu vis** : une fois par mois, à la lune noire, le lac des Aubes se vide pour une nuit. Tu descends à pied entre les épaves, jusqu'à un village englouti dont les fenêtres s'allument. À l'aube, l'eau revient, et il faut courir.
- **Pourquoi c'est nouveau** : la crue ferme des passages et la glace en ouvre un. Rien ne découvre un lieu entier, avec un compte à rebours.
- **Réutilisé** : calendrier de la lune (la lune noire y est déjà une phase), passages de saison, retour à la berge prévu pour la fonte, trésors, Échos.
- **Taille** : grande.
- **Dépense** : 0 avec les ruines et épaves existantes.
- **Risque** : le fond du lac est à modeler et à rendre praticable. Personne ne doit rester coincé : l'eau ramène à la berge sans rien faire perdre.

## 3. Les autres

### 4. Des fêtes qui se jouent vraiment

- **Ce que tu vis** : au Grand Tournoi, tu fais une vraie joute à cheval et une vraie course autour du Bourg. Au Givre, une bataille de boules de neige. Au Carnaval, tu démasques un imposteur dans la foule.
- **Pourquoi c'est nouveau** : aujourd'hui, ces jeux sont une réponse de dialogue.
- **Réutilisé** : les douze fêtes, leur monnaie et leur décor, la monture, les énigmes, le chrono des donjons.
- **Taille** : grande, mais découpable : un jeu par fête, juste avant sa date.
- **Dépense** : 0.
- **Risque** : douze petits jeux moyens. Mieux vaut en réussir quatre d'abord. L'économie validée des fêtes ne change pas.

### 5. La troupe qui joue ta vie

- **Ce que tu vis** : des comédiens montent une scène sur la place et jouent **tes** exploits, tirés de la Chronique. Ton rôle est tenu par un acteur trop sûr de lui, et Lison corrige depuis le public. Tu peux applaudir, protester ou monter sur scène.
- **Pourquoi c'est nouveau** : la Chronique se lit, elle ne se voit pas. Il n'y a aucun spectacle dans le jeu.
- **Réutilisé** : Chronique, silhouettes placées par le cœur, théâtre et castelet des fêtes (F03_D05, F11_D01), foule.
- **Taille** : moyenne.
- **Dépense** : 0.
- **Risque** : l'humour tient aux textes. Commencer par une douzaine d'exploits.

### 6. Le Marcheur

- **Ce que tu vis** : une fois par saison, une colline se lève. Un géant de pierre et de mousse traverse lentement les Vallons, avec des arbres sur le dos. Tu ne le tues pas : tu cours à ses pieds, tu arraches les Éclats qui le blessent et tu écartes les fermes de sa route.
- **Pourquoi c'est nouveau** : le Grand Solitaire se combat. Celui-ci se soigne et s'accompagne.
- **Réutilisé** : route, signes et objectifs des boss du monde ; rochers et arbres existants.
- **Taille** : grande.
- **Dépense** : 0 avec des rochers assemblés. Un modèle Tripo serait plus beau, à confirmer.
- **Risque** : sa taille à l'écran et ses pas sur le relief. Les Titans que l'on escalade restent « plus tard » (`PERIMETRE.md`) : ici, on ne grimpe pas.

### 7. Le grand blizzard

- **Ce que tu vis** : pendant trois jours du monde, la neige monte jusqu'aux fenêtres. Le Bourg se serre à l'auberge, et tu sors avec une lanterne chercher ceux qui manquent. Tu ouvres des tranchées, tu portes du pain et du bois.
- **Pourquoi c'est nouveau** : l'hiver est beau, mais il ne met personne en danger.
- **Réutilisé** : neige au sol et marche ralentie, météo, maisons où rentre chaque PNJ, échoppes.
- **Taille** : moyenne à grande.
- **Dépense** : 0.
- **Risque** : gêner celui qui veut juste jouer. Les routes principales et le voyage rapide restent ouverts. Une fois par hiver suffit.

### 8. La grande transhumance

- **Ce que tu vis** : au printemps, tu montes un troupeau de deux cents moutons de la plaine aux hautes collines, avec un chien qui t'obéit. Tu passes le gué, tu tiens les loups à distance, tu traverses le Bourg sous les cris. À l'automne, on redescend.
- **Pourquoi c'est nouveau** : une longue marche où l'on guide au lieu de frapper. Les moutons sont immobiles aujourd'hui.
- **Réutilisé** : trajet des caravanes, saisons, bergerie, loups, ordres donnés aux compagnons.
- **Taille** : moyenne à grande.
- **Dépense** : 0 pour commencer. Le mouton actuel n'a pas d'animation (`UNITY.md`, coteaux) : l'animer dans Blender, ou en acheter un, à confirmer.
- **Risque** : deux cents bêtes à l'écran. Quelques-unes sont de vraies bêtes, les autres sont du décor qui suit.

### 9. Le conseil du Bourg

- **Ce que tu vis** : à chaque saison, les habitants débattent d'un grand projet à l'auberge : halle couverte, lanternes dans toutes les rues, jardin public. Ta voix compte, et tu peux en convaincre d'autres. Le projet choisi se construit sous tes yeux et reste.
- **Pourquoi c'est nouveau** : les six chantiers sont fixés d'avance et hors du Bourg. Ici, chaque partie finit avec un Bourg différent.
- **Réutilisé** : chantiers par paliers, réputations, emplois du temps, échoppes.
- **Taille** : moyenne, puis petite pour chaque projet ajouté.
- **Dépense** : 0 avec les bâtiments existants.
- **Risque** : trouver la place dans une ville déjà pleine. Un projet refusé doit pouvoir revenir.

### 10. Ton bateau sur le lac

- **Ce que tu vis** : tu construis ta barque avec tes planches, tu la baptises et tu prends le large. Il y a des îles, la pêche en eau profonde, et une ombre très longue qui passe sous la coque. La nuit, une lanterne répond à la tienne au milieu de l'eau.
- **Pourquoi c'est nouveau** : on ne va jamais sur l'eau, seulement sur la glace en hiver.
- **Réutilisé** : barques déjà modelées, menuiserie, monture (monter, descendre), pêche.
- **Taille** : grande.
- **Dépense** : 0 pour la barque. Un modèle peut-être pour la bête, à confirmer.
- **Risque** : se déplacer sur l'eau touche au moteur (nouvelle version, nouveau journal). Pas de combat en mer dans ce lot.

## 4. Classement

| Rang | Idée | Taille | Dépense de départ |
|---|---|---|---|
| 1 | Les Vallons d'avant | Grande | 0 |
| 2 | La nuit où le Bourg a tenu | Grande | 0 |
| 3 | Le lac se retire | Grande | 0 |
| 4 | Des fêtes qui se jouent vraiment | Grande, découpable | 0 |
| 5 | La troupe qui joue ta vie | Moyenne | 0 |
| 6 | Le Marcheur | Grande | 0 |
| 7 | Le grand blizzard | Moyenne à grande | 0 |
| 8 | La grande transhumance | Moyenne à grande | 0, sauf mouton animé acheté |
| 9 | Le conseil du Bourg | Moyenne | 0 |
| 10 | Ton bateau sur le lac | Grande | 0 |

**Ordre conseillé** : le mariage, puis la troupe (moyenne, et elle peut rejouer le mariage), puis une des trois préférées.

**Règles gardées pour toutes** : aucune puissance permanente, aucune quête bloquée, tirages déterministes, aucune dépense sans l'accord de Damien.
