# Un grand mariage au village : plan prêt à coder

> **Décisions de Damien du 28 décembre 2026** : « Oui à tout » aux cinq questions de la section 16 : (1) Bérenger et Brunehilde ; (2) le joueur
> ne peut pas empêcher la noce ; (3) elle attend le joueur et passe avant une grande fête pendant un jour du jeu ; (4) leurs horaires du midi et
> du soir changent après la noce ; (5) un second mariage, Perrine et Huguet, plus tard, si le premier plaît. Voir la
> [feuille de route](FEUILLE_DE_ROUTE.md#décisions-validées). État : V3.25.1 à V3.25.6 écrites, PR en brouillon (la noce se joue de bout en bout) ;
> détail dans [MONDE.md](MONDE.md#des-noces-au-bourg-v3254). Le décor (V3.25.5) n'a pas encore été vu
> à l'écran ([MONDE.md](MONDE.md#le-décor-des-noces-v3255)) ; l'après (V3.25.6) : [MONDE.md](MONDE.md#laprès-noces-v3256).

28 décembre 2026. Conception seulement : aucun code, aucune PR. Vérifié dans `main` a5f5af5a.

Damien a dit oui à l'idée. Les noms, règles, valeurs et textes ci-dessous sont des **propositions de Claude**. Les cinq questions sont à la fin. Les numéros V3.25.x sont à confirmer au moment de coder.

## 1. En bref

- **Qui** : le capitaine Bérenger, de la garde, et Dame Brunehilde, maîtresse de guilde. Ils font semblant de ne pas se connaître depuis trente ans.
- **Pourquoi maintenant** : la guilde retrouve une lettre du capitaine, jamais remise. Le joueur la porte.
- **La préparation** : les sept métiers y participent. Trois pièces font la cérémonie, quatre autres embellissent la fête.
- **Le jour** : frère Anselme choisit un jour calme. Les mariés attendent le joueur : la cérémonie ne peut pas être ratée.
- **La fête** : cortège, vœux devant la chapelle, banquet et bal sur la place du Bourg.
- **Après** : la garde et la guilde se rapprochent, la place garde un banc des noces, la Chronique retient le jour.
- **Dépense** : 0. Aucun modèle 3D à acheter.

## 2. Qui se marie

### Trois couples possibles

| Couple | Ce que disent déjà les textes | Pour | Contre |
|---|---|---|---|
| **1. Bérenger et Brunehilde** (recommandé) | Lui : « Dis à Dame Brunehilde que Bérenger t'envoie. Elle fera semblant de ne pas me connaître. » Elle : « Trente ans qu'il ne m'avait pas écrit, ce vieux bouc », puis « Je fais semblant depuis trente ans. Ça me réussit très bien. » | L'histoire est déjà semée. `ECRITURE.md` (3 octies) la note « piste pour plus tard ». Tout joueur passé par la guilde et le premier contrat les connaît. | Le dialogue du capitaine est presque plein : 29 entrées sur 32. |
| **2. Perrine et Huguet**, à l'auberge | Huguet : « Le midi, Perrine me laisse manger en cuisine. C'est la meilleure heure de la journée. » | Tendre, simple, très « village ». | Une seule réplique les relie. Leur âge n'est écrit nulle part : il faut les dire adultes. |
| **3. Garance et Thibaut** | Tous deux dans la vingtaine (`ECRITURE.md`, 3 ter et 3 quater). Rosalie attend toujours son fils. | Un beau retour pour Rosalie. | Aucun lien écrit entre eux. Thibaut parle chaque soir à ses deux compagnons morts : trop tôt. |

### Vérification du couple recommandé

- **Déjà mariés ?** Aucun texte ne donne de conjoint à l'un ou à l'autre (recherche dans les 5 852 textes de `fr.json` et dans les fiches).
- **Trop jeunes ?** Non. Le capitaine a la cinquantaine. L'âge de Brunehilde n'est pas écrit, mais elle le connaît depuis trente ans : proposé, la cinquantaine.
- **En deuil ?** Pas d'un conjoint. Le capitaine a perdu Hubert et Basile, deux gardes de la tour. La fête en tient compte (section 6).
- **Compagnons de combat ?** Non, aucun des deux n'est dans `companions.json`.

### Écartés, avec la raison

- **Déjà mariés** : Mathurin (« Ma femme a dormi »), Aymon et Ermeline Vaudry.
- **En deuil** : Mahaut, dont le mari s'est noyé l'été dernier.
- **Trop jeunes** : Lison (8 ans environ), Colombe (15 ans), Colin (17 ans environ).
- **Vie religieuse** : Sœur Albe, Sœur Hildegarde, frère Anselme, frère Aubin.
- **De passage** : Renart, les colporteurs, les voyageurs de l'auberge.

## 3. L'histoire

**Il y a trente ans**, Bérenger a écrit une lettre à Brunehilde pour lui demander sa main. La lettre s'est glissée entre deux pages d'un registre de la guilde. Elle a cru qu'il n'écrivait plus. Il a cru qu'elle disait non. Aucun des deux n'a posé la question.

Cela respecte la phrase existante « Trente ans qu'il ne m'avait pas écrit » : sa dernière lettre date bien de trente ans, et elle ne l'a jamais lue.

On ne touche pas au secret du capitaine (l'ordre de « noter, ne pas sortir » à la tour). Il reste une piste pour plus tard.

### Quête 1 : « La lettre de trente ans »

**Conditions**, toutes déjà lisibles par l'histoire :

- `quest.tour_et_camp` finie ;
- `fact.ch1.contrat.berenger` et `fact.ch1.maitresse.berenger` connus (premier contrat fait, aveu de Brunehilde entendu) ;
- sort de Mâchefer réglé : `fact.v323.machefer.verdict`, ou `fact.ch4.chef.abattu`. Les conditions d'une entrée se cumulent : il faut donc deux entrées.

**Étapes** :

1. **Aubin**, l'intendant de la guilde, montre la lettre, encore cachetée. Ysaline l'a trouvée dans un registre des archives. Il demande au joueur de la porter. (La quête ne commence pas chez Ysaline : les archives ne s'ouvrent qu'au rang F, et un joueur de rang G serait bloqué.)
2. **Choix** : la donner d'abord à Brunehilde, à qui elle est adressée, ou d'abord à Bérenger, qui l'a écrite.
3. **Parler à l'autre.** Il ou elle a besoin d'une nuit pour répondre.
4. **La demande**, le soir à l'auberge. Si Brunehilde a lu la lettre en premier, c'est elle qui fait la demande. Sinon, c'est lui qui la refait.

Le choix change la scène et les répliques. Il ne change pas la réponse : ils disent oui.

### Quête 2 : « Des noces au Bourg »

1. **Frère Anselme** accepte de les marier.
2. **Préparer** les noces (section 4).
3. **Choisir le témoin de la garde** : Aldric ou Thibaut. L'autre est aussi invité.
4. **Dire à frère Anselme que tout est prêt.** Il annonce le jour.
5. **Venir le jour des noces** (sections 5 et 6).

### Quelques textes proposés

- Aubin : « Ysaline a trouvé ça entre deux pages. Trente ans que ce registre fermait mal. Moi qui recompte tout deux fois, je n'ai rien vu. »
- Brunehilde : « J'ai fait semblant de ne pas le connaître. Le plus dur, c'était les jours de marché. »
- Bérenger : « Un garde note tout. Ça, je ne l'avais pas noté. J'avais tort. »
- Frère Anselme : « Trente ans de fiançailles sans le savoir. L'Aube est patiente. Moi, je commence à avoir froid. »

## 4. La grande commande des sept métiers

### Les pièces

Toutes les pièces existent déjà et sont déjà en vente aux étals (`stalls.json`).

| Échoppe | Pièce | Rôle | Ce qu'on voit à la fête |
|---|---|---|---|
| Boulangerie | 1 pièce montée | **Nécessaire** | Le gâteau, au centre de la table |
| Lapidaire | 2 alliances au cristal | **Nécessaire** | Le joueur les remet pendant les vœux |
| Menuiserie | 2 bancs | **Nécessaire** | Les bancs du premier rang ; l'un reste sur la place |
| Forge-armurerie | 2 fers à cheval | Embellit | Cloués au-dessus de la porte de la guilde, pour toujours |
| Officine | 2 élixirs de vigueur | Embellit | Le bal dure plus longtemps, plus d'habitants dansent |
| Poissonnerie | 6 poissons fumés | Embellit | Un vrai banquet sur la table |
| Comptoir de minerai | 1 lingot de cuivre | Embellit | Des lanternes de cuivre tout autour de la place |

### Trois façons d'obtenir une pièce

1. **De ta main** : paiement, réputation de métier si l'échoppe est louée, et les invités disent que c'est toi qui l'as faite.
2. **Par l'artisan** (Firmin, Odon, Guillemette…) : tu paies le prix d'étal, sans récompense.
3. **Sans toi** : deux jours du monde après l'accord d'Anselme, le village apporte lui-même les pièces nécessaires qui manquent. La fête est plus modeste, mais elle a lieu.

Aucune échoppe n'est obligatoire. L'histoire n'est donc jamais bloquée.

### Pourquoi ne pas reprendre la commande croisée telle quelle

Le moteur actuel (`TakeCrossOrder`, `DeliverCrossOrder`) ne convient pas seul. Une commande croisée :

- est tirée au hasard, un jour sur quatre environ ;
- demande que toutes ses échoppes soient louées ;
- se livre en une seule fois, avec un délai.

On garde ses briques : la part par métier, le contrôle « de ta main », la prise à l'étal puis au sac, le refus sans effet. On ajoute une **grande commande** : ouverte par un fait, sans délai, livrée pièce par pièce. Chaque livraison apprend un fait, par exemple `fact.v325.noces.piece_montee`. Livrer deux fois est refusé.

La commande croisée `noces_du_bourg` et les trois commandes de mariage restent : ce sont d'autres fiancés. Elles sont seulement mises en pause pendant la préparation, pour ne pas confondre les deux.

### Paiement proposé

- Pièces nécessaires : 1 200 cuivre en tout (740 au prix d'étal).
- Pièces qui embellissent : 870 cuivre en tout (582 au prix d'étal).
- C'est environ une fois et demie le prix d'étal, comme les autres commandes croisées. Payé une seule fois par partie.

## 5. Le jour des noces

### Comment il est choisi

Règle pure, recalculable, sans tirage nouveau. À partir du lendemain, frère Anselme prend le premier jour du monde qui n'a :

1. ni Nuit Rouge, ni veille de Nuit Rouge ;
2. ni marché (jours 2 et 5 de la semaine) ;
3. ni attaque du hameau, ni revanche de la bande, ni incendie prévus ;
4. ni averse ni orage de 14 h à 18 h.

Le temps (`WorldWeather.At`) et les événements (`WorldEventSchedule.OnDay`) se calculent déjà à l'avance. La recherche s'arrête à 28 jours. Si rien ne convient, on oublie la règle 4, puis la règle 3, jamais les règles 1 et 2.

### Le mariage t'attend

Une journée du monde dure 3 h réelles : un joueur peut facilement être ailleurs. Donc :

- les invités sont sur la place dès 10 h ;
- la cérémonie commence quand **le joueur** le dit à frère Anselme, entre 14 h et 20 h ;
- s'il ne vient pas, elle est remise au prochain jour possible, sans pénalité et autant de fois qu'il faut.

### Et les grandes fêtes ?

Les fêtes datées durent de 7 à 14 jours réels et occupent chaque jour du monde. Le Givre (18 au 31 décembre) et les Lanternes (1er au 7 janvier) se suivent : les éviter ferait attendre très longtemps. Le mariage passe donc avant la fête, **pour un seul jour du monde**. Un jour réel compte huit jours du monde : aucune activité de fête n'est perdue.

## 6. La cérémonie et la fête

La porte de la guilde est à (−1 123 ; −40), celle de la chapelle à (−1 105 ; −41), le point sûr de la place à (−1 090 ; −40). Tout se passe donc sur une trentaine de mètres.

### Le déroulé

1. **Préparatifs, dès 10 h.** Arche, bannières, table, bancs. Lison répète son rôle trop fort.
2. **Le cortège.** Brunehilde sort de la guilde. Le joueur marche à son côté ou l'attend devant la chapelle.
3. **Les vœux, sur le parvis.** Frère Anselme parle, puis eux. Le joueur remet les alliances. La cloche sonne si le joueur a rendu sa corde à Anselme (`quest.cloches_de_la_chapelle`) ; sinon, Lison tape sur une marmite.
4. **Deux places vides** au premier rang, pour Hubert et Basile. Thibaut y pose sa main. Personne ne fait de discours là-dessus.
5. **Le banquet et le bal**, jusqu'à minuit. Les habitants viennent déjà sur la place les jours de fête, dès 15 h, et certains dansent (`VillageLife`).
6. **Le départ.** À minuit, les mariés rentrent. Le dernier mot est pour le joueur.

### Pourquoi en plein air

Tout le monde est visible, il n'y a pas de changement de zone, et Mahaut peut être là : elle prie sur la marche et n'entre jamais. Le parvis lui permet d'assister au mariage sans changer cette habitude.

### Ce que fait le joueur

- **Pendant les vœux** : il remet les alliances et choisit un mot (ému, drôle ou solennel). Les mariés s'en souviennent.
- **Pendant la fête**, quatre moments, dans l'ordre qu'il veut :
  - porter un toast ;
  - couper la pièce montée (on dit qui l'a faite) ;
  - ouvrir le bal avec un invité ;
  - relever Aldric, qui garde le buffet comme il garde le gué.
- **Quand il veut** : le mode photo existant. Pas de carte postale nouvelle, car l'album se complète à 22 cartes et le titre déjà gagné doit rester juste.

### Les invités (16 places au plus par fête)

Les deux mariés, frère Anselme, Sœur Albe, Aldric, Thibaut, Aubin l'intendant, Ysaline, Rosalie, Lison, Mathurin, Firmin, Odile, Maëlle, Mahaut. Soit 15. Gaspard vient s'il est à son poste, ou au côté du joueur s'il est compagnon.

Ysaline vit aux archives, derrière la guilde, et n'en sort jamais aujourd'hui. Le validateur accepte tout PNJ comme invité, mais son trajet à l'écran est à vérifier. Si c'est gênant, Aubin lit un mot d'elle.

### Si le joueur s'en va ou quitte le jeu

La cérémonie est un dialogue avec mise en scène. Le fait « mariés » n'est appris qu'au dernier nœud. Une interruption la fait reprendre au début, sans rien perdre ni payer deux fois.

## 7. Ce qui change pour de bon

- **Leurs soirées.** Il passe sa pause du soir au coin du feu de la guilde ; elle vient déjeuner avec lui à l'auberge. La nuit, il garde toujours son poste. Cela modifie des horaires validés le 7 novembre : voir la question 4.
- **Sur la place.** Un **banc des noces** avec une petite plaque, et les deux fers au-dessus de la porte de la guilde s'ils ont été offerts.
- **Dans les dialogues.** Brunehilde ne fait plus semblant. Une dizaine d'habitants ont une réplique, dont Thibaut, Rosalie, Mahaut et Mathurin.
- **La Nuit Rouge.** Elle s'inquiète pour lui, qui reste dehors. Les quêtes et services ne changent pas.
- **La Chronique du Bourg**, une entrée réglée par le fait du mariage : « Le capitaine Bérenger et Dame Brunehilde se sont mariés devant la chapelle, trente ans après la question. L'Éveillé portait les alliances. »

## 8. Récompenses (jamais de puissance)

| Récompense | Quand | Support existant |
|---|---|---|
| Cuivre et réputation de métier | À chaque pièce livrée | Étals |
| Expérience, réputation des villageois et de la garde | Fin de chaque quête | Histoire |
| Titre « Témoin des noces » | Mariage célébré | Haut fait avec titre |
| Meuble « Banc des noces », pour la maison | Mariage célébré | Haut fait avec meuble (`piece`), comme le Cadre des Vallons |
| Haut fait « Les sept mains » (points seulement) | Les sept pièces faites de sa main | Haut fait lié à des faits |

## 9. Cas particuliers

| Cas | Ce qui se passe |
|---|---|
| **Nuit Rouge** | Jamais choisie. Si la date réelle a sauté entre deux parties et qu'elle tombe ce jour-là, les villageois rentrent (règle existante) et le mariage est remis. |
| **Attaque du hameau** | Jour évité. Si la règle 3 a dû être oubliée, le Bourg n'est pas touché ; Josse et Aubine vont au refuge comme d'habitude. |
| **Grand Solitaire** | Il assiège la porte de l'Est du Bourg. Frère Anselme refuse de commencer tant qu'il est annoncé ou présent. Une cérémonie commencée va au bout. |
| **Crue** | Aucun effet : les invités ne passent pas par le gué, et le pont reste ouvert pour le joueur. |
| **Averse ou orage** | Jour évité si possible. Sinon la fête continue : « on danse sous la pluie » est déjà la règle des invités (`WorldSession.SlotNow`). Une réplique de plus. |
| **Quête en cours avec un invité** | Elle passe avant les répliques de noces, comme à toute fête. Livraisons et boutiques restent joignables. |
| **Compagnon invité** (Gaspard, Sœur Albe) | S'il suit le joueur, il reste avec lui et dit sa réplique de là. Sa place d'invité reste vide. |
| **Combat** | Impossible de commencer la cérémonie en combat. |
| **Course héroïque en cours** | La cérémonie est permise ; le chrono continue, comme décidé le 20 décembre. Le joueur est prévenu (V3.25.6, confirmé par Damien le 29 décembre 2026). |
| **Ancienne partie** | La quête 1 s'ouvre dès que ses conditions sont remplies. Rien n'est supposé fait. |
| **Sac plein** | Le meuble passe par le mécanisme des hauts faits, qui le remet sans perte. À couvrir par un test. |
| **Date absente** | Repli sur le calendrier du jeu, comme les fêtes. Pas de Nuit Rouge dans ce cas. |

## 10. Réutilisé et nouveau

**Réutilisé tel quel**

- Fêtes : invités, PNJ de passage, foule du jour de fête, musiques « King's Feast » et « Minstrel Dance ».
- Modèles déjà dans `unity/Assets/EdS/Modeles/Fetes` : arche des compagnons (F02_D02), bannière des deux boucles (F02_D01), banc des amitiés (F02_D03), lanterne jumelle (F02_D04), estrade des musiciens (F06_D02), mât des danses (F06_D03), guirlande des clochettes (F06_D04).
- Dessins des pièces d'étal (`StallLooks`) pour garnir la table.
- Silhouettes placées par le cœur (`AdventureSession.StageFigures`), dialogues, hauts faits, Chronique, meubles.

**Nouveau**

1. Une fête **d'occasion** : ouverte par un fait, à un jour calculé, prioritaire ce jour-là.
2. Des places d'invités **selon un fait** (avant et après les vœux).
3. Un emploi du temps **selon un fait** (leurs soirées après le mariage).
4. La **grande commande** des étals.
5. Deux allures de décor : le banc des noces et les fers à cheval.
6. La mise en scène Unity : cortège, vœux, table garnie, ouverture du bal.

Les points 1 à 4 sont généraux : un second mariage ne demanderait presque que des données.

## 11. Formats touchés

| Format | Aujourd'hui | Changement |
|---|---|---|
| Histoire | v20 | **v21** : fête d'occasion, places d'invités et emplois du temps conditionnés |
| Échoppes | v4 | **v5** : grande commande, et `notFacts` sur une commande |
| Chronique | v2 | **v3** : deux allures de plus dans `marks` |
| Collections | v5 | Inchangé (hauts faits par faits et par quête) |
| Sauvegarde | v48 | **Inchangée visée** : les pièces livrées sont des faits, et les deux jours à retenir (accord d'Anselme, jour des noces) tiennent dans `story.festivals` (clé de fête ou de piste, jour du monde). À confirmer au premier commit : `HasContestKey` ne garde aujourd'hui que les clés de concours. Sinon, v49 propre, avec migration testée. |
| Moteur, journal, règles, protocole, zones | | Inchangés ; journaux figés intacts |

**Bornes vérifiées** : 14 fêtes sur 16, 70 quêtes sur 96, 74 PNJ sur 128, dialogue du capitaine à 29 entrées sur 32 et 38 nœuds sur 64. Chez lui, une entrée au plus pour la quête 1 et une pour la quête 2 ; le reste passe par des réponses et des répliques du moment.

## 12. Découpage en PR

| PR | Contenu | Taille | Dépend de |
|---|---|---|---|
| **V3.25.1** | « La lettre de trente ans » : quête 1, textes, demande à l'auberge. Données seulement. | S | — |
| **V3.25.2** | Cœur : histoire v21, fête d'occasion, choix du jour, report, places et horaires conditionnés | M | — |
| **V3.25.3** | Cœur et fenêtre des étals : grande commande, échoppes v5 | M | — |
| **V3.25.4** | Quête 2, cérémonie, fête, cas particuliers, textes | L | 1, 2, 3 |
| **V3.25.5** | Unity : décor, cortège, table garnie, bal, sons | M | 4 |
| **V3.25.6** | L'après : horaires, banc, répliques, Chronique, récompenses, avertissement de course héroïque ; sauvegardes d'essai | S | 4 |

Les PR 1, 2 et 3 peuvent avancer en parallèle. La PR 1 se joue seule : elle donne déjà quelque chose à Damien.

Pour l'essai, quatre sauvegardes posées à 2 ou 3 m de la bonne personne : avant la lettre, avant la préparation, le matin des noces, le lendemain.

## 13. Tests

- **Formats** : v21, v5 et v3 livrés ; versions d'avant encore lues ; refus au chemin précis ; sauvegardes v33 à v48 relues.
- **Choix du jour** : pur et répété à l'identique ; jamais de Nuit Rouge, de veille ni de marché ; ordre des règles oubliées ; borne de 28 jours ; report répété ; avec et sans date réelle ; saut de date entre deux parties.
- **Priorité** : ce jour-là, le mariage passe avant la fête datée ; le lendemain, elle reprend avec sa monnaie et ses éditions intactes.
- **Grande commande** : chaque pièce livrée une seule fois ; refus sans effet (pièce manquante, bourse pleine) ; pièce achetée refusée comme « de ta main » ; pas d'achat-revente gagnant ; le village complète après deux jours.
- **Histoire** : les deux quêtes de bout en bout, pour les deux choix de la lettre et les deux témoins ; aucune quête cachée chez les invités ; dialogue du capitaine dans ses bornes.
- **Cérémonie** : interrompue puis reprise ; sauvegarde au milieu ; aucune récompense en double.
- **Cas particuliers** : un test par ligne de la section 9.
- **Monde** : personne à deux endroits ; places hors des obstacles ; matin à leur place de 7 h 45 à 11 h 30, sauf le jour des noces.
- **Après** : horaires changés seulement une fois mariés ; une seule entrée dans la Chronique.
- **À l'écran** : à juger par Damien. Sur son PC, 10 habitants visibles au plus s'ajoutent aux 15 invités : la place doit être mesurée avec F9.

## 14. Modèles 3D payants

**Aucun.** Les mariés gardent leur corps actuel, avec une écharpe ou un ruban en forme simple. Une vraie robe et une tenue d'apparat seraient un achat Tripo à part, à proposer seulement si Damien le demande après l'essai.

## 15. Risques

- **Trop de monde sur la place** : réduire d'abord les habitants du décor, jamais les invités.
- **Une mise en scène raide** : les PNJ marchent et parlent, ils ne jouent pas la comédie. Plans courts, gestes simples, bons textes.
- **Textes** : c'est le cœur du projet. Ils sont à relire par Damien avant la PR 4.

## 16. Questions pour Damien

1. **Qui se marie ?** Bérenger et Brunehilde, Perrine et Huguet, ou Garance et Thibaut.
   *Recommandation : Bérenger et Brunehilde. Leur histoire est déjà commencée dans le jeu.*
2. **Le choix du joueur peut-il empêcher le mariage ?**
   *Recommandation : non. Ses choix changent la demande, le témoin et les mots, mais ils se marient toujours.*
3. **Le mariage attend-il le joueur, et passe-t-il avant une grande fête, comme le Givre, pendant un jour du jeu ?**
   *Recommandation : oui aux deux. Personne ne le rate, et la grande fête reprend le lendemain.*
4. **Peut-on changer leurs horaires après le mariage ?** Tu les avais validés en novembre.
   *Recommandation : oui, le midi et le soir seulement. Le capitaine garde son poste la nuit.*
5. **Veux-tu un second mariage plus tard, plus petit, pour Perrine et Huguet ?** Il faudrait écrire qu'ils sont adultes.
   *Recommandation : oui, une fois que tu auras joué et aimé le premier. Il coûtera beaucoup moins de travail.*
