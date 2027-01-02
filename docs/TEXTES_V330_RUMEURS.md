# Textes de la V3.30.1 : les rumeurs (à relire par Damien)

Proposés par Claude, le 1er janvier 2027. Ce document reprend **tous** les textes neufs, dans l'ordre du jeu ; la source est `data/v0/world/texts/rumeurs_fr.json` (clés `text.v3301.…`, un test vérifie que les deux disent la même chose). Pour changer une phrase : dis-moi laquelle, je corrige les deux.

Une rumeur s'assemble de morceaux : une entame, le fait, une réponse, une broderie. Exemple : « Tu sais ce qu'on raconte ? » · « L'aventurier a abattu une meute de dix loups, près de la ferme. » · « À ce compte-là, moi, j'ai dompté un ours. »

## 1. Les lieux où l'on parle

- à l'auberge <!-- relay.auberge -->
- sur la place du Bourg <!-- relay.place -->
- au marché <!-- relay.marche -->
- devant l'église <!-- relay.eglise -->
- aux champs <!-- relay.champs -->
- au village <!-- relay.village -->
- au hameau <!-- relay.hameau -->
- chez les mineurs <!-- relay.mine -->
- sur les pontons du lac <!-- relay.lac -->
- au château <!-- relay.chateau -->
- à la cabane du bûcheron <!-- relay.foret -->
- dans la vallée <!-- relay.vallee -->
- à la bergerie <!-- relay.bergerie -->
- à la tour de signal <!-- relay.signal -->
- à l'abbaye <!-- relay.abbaye -->
- au relais du pont <!-- relay.relais -->
- dans les rues du Bourg <!-- relay.rues -->

## 2. Ceux qui portent les nouvelles (après « C'est … qui l'a raconté »)

- un voisin <!-- carrier.trade.laborer -->
- un fermier <!-- carrier.trade.farmer -->
- un ancien <!-- carrier.trade.elder -->
- un gamin <!-- carrier.trade.child -->
- un gars de la caravane <!-- carrier.cart.caravane -->
- un charretier de la mine <!-- carrier.cart.minerai -->
- la marchande de poisson <!-- carrier.cart.poissons -->
- un tonnelier du château <!-- carrier.cart.vin -->
- le porteur de fagots <!-- carrier.cart.fagots -->
- un cardeur de laine <!-- carrier.cart.laine -->
- le porteur de fromages <!-- carrier.cart.fromages -->
- un berger <!-- carrier.cart.berger -->
- un pèlerin <!-- carrier.cart.pelerin -->

## 3. Les lieux-dits, dans une phrase

- au village <!-- place.village -->
- près du moulin <!-- place.moulin -->
- au bord de la rivière <!-- place.riviere -->
- au pré des loups <!-- place.pre_nord -->
- dans les ruines <!-- place.ruines -->
- à la carrière <!-- place.carriere -->
- près de la ferme <!-- place.champs -->
- au bord du lac <!-- place.lac -->
- dans les vergers <!-- place.vergers -->
- près du hameau <!-- place.hameau -->
- sur la plaine de l'est <!-- place.plaine_est -->
- aux hautes pierres <!-- place.hautes_pierres -->
- au pied de la tour de guet <!-- place.tour_de_guet -->
- au camp des rôdeurs <!-- place.camp_des_rodeurs -->
- dans la forêt des Loups <!-- place.foret_des_loups -->
- au Bourg <!-- place.ville_du_bourg -->
- au marché <!-- place.place_du_marche_de_la_ville -->
- sur la route d'Ambre <!-- place.route_d_havre_d_ambre -->
- sur les coteaux du château <!-- place.coteaux_du_chateau -->
- au fond de la forêt des Loups <!-- place.foret_des_loups_profonde -->
- dans la gorge <!-- place.gorge_du_pont -->
- dans la vallée <!-- place.vallee_de_la_riviere -->
- dans les hautes collines <!-- place.hautes_collines -->
- près du fort <!-- place.fort_des_bandits -->
- sur la route du col <!-- place.route_du_col -->
- à la grande carrière <!-- place.grande_carriere -->
- près de l'abbaye <!-- place.abbaye_en_ruine -->
- au grand lac <!-- place.grand_lac -->
- dans les terres grises <!-- place.terres_corrompues -->
- dans les champs du sud <!-- place.champs_du_sud -->
- dans les vergers du sud <!-- place.vergers_du_sud -->
- sur la plaine de l'ouest <!-- place.plaine_de_l_ouest -->
- sur la grande plaine de l'est <!-- place.plaine_de_l_est -->
- sur la route du fort <!-- place.route_du_fort -->
- sur les hauteurs de l'est <!-- place.epaulement_est -->
- dans les landes <!-- place.landes_du_seuil -->
- sur les rives du lac <!-- place.rives_du_lac -->
- au grand arbre <!-- place.arbre_millenaire -->
- à la tanière de la meute <!-- place.taniere_de_la_meute -->
- dans les vignes du château <!-- place.vignes_du_chateau -->
- près de la bergerie <!-- place.bergerie_des_collines -->
- aux cairns de la crête <!-- place.cairns_de_la_crete -->
- au pied de la tour de signal <!-- place.tour_de_signal -->
- au cloître de l'abbaye <!-- place.cloitre_de_l_abbaye -->
- chez les mineurs <!-- place.village_des_mineurs -->
- devant la mine <!-- place.carreau_de_la_mine -->
- aux gradins de la carrière <!-- place.gradins_de_la_carriere -->
- au fort des bandits <!-- place.enceinte_du_fort -->
- aux pierres levées <!-- place.cercle_des_pierres_levees -->
- au col <!-- place.col_des_cretes_de_fer -->
- au poste de péage <!-- place.poste_de_peage -->
- au pont des Murmures <!-- place.pont_des_murmures -->
- sur la route de l'Est <!-- place.route_de_l_est -->
- sur la crête du hameau <!-- place.feux_de_la_crete -->
- près du Seuil <!-- place.seuil -->

## 4. Les bêtes et les brigands

- un loup <!-- beast.loup.one -->
- {0} loups <!-- beast.loup.many -->
- une meute de {0} loups <!-- beast.loup.pack -->
- un loup grand comme un veau <!-- beast.loup.size1 -->
- un loup grand comme une vache <!-- beast.loup.size2 -->
- un loup haut comme une charrette <!-- beast.loup.size3 -->
- un sanglier <!-- beast.sanglier.one -->
- {0} sangliers <!-- beast.sanglier.many -->
- une harde de {0} sangliers <!-- beast.sanglier.pack -->
- un sanglier gros comme un tonneau <!-- beast.sanglier.size1 -->
- un sanglier gros comme un bœuf <!-- beast.sanglier.size2 -->
- un sanglier gros comme un four à pain <!-- beast.sanglier.size3 -->
- un ours <!-- beast.ours.one -->
- {0} ours <!-- beast.ours.many -->
- toute une famille, {0} ours <!-- beast.ours.pack -->
- un ours haut comme une porte <!-- beast.ours.size1 -->
- un ours haut comme une maison <!-- beast.ours.size2 -->
- un ours haut comme le moulin <!-- beast.ours.size3 -->
- un bandit <!-- beast.bandit.one -->
- {0} bandits <!-- beast.bandit.many -->
- une bande de {0} bandits <!-- beast.bandit.pack -->
- un bandit large comme une porte <!-- beast.bandit.size1 -->
- un bandit large comme deux portes <!-- beast.bandit.size2 -->
- un bandit avec un cheval sous le bras <!-- beast.bandit.size3 -->
- un rôdeur <!-- beast.rodeur.one -->
- {0} rôdeurs <!-- beast.rodeur.many -->
- une troupe de {0} rôdeurs <!-- beast.rodeur.pack -->
- un rôdeur haut comme un pommier <!-- beast.rodeur.size1 -->
- un rôdeur haut comme un peuplier <!-- beast.rodeur.size2 -->
- un rôdeur haut comme la tour de guet <!-- beast.rodeur.size3 -->
- un Écho <!-- beast.echo.one -->
- {0} Échos <!-- beast.echo.many -->
- une procession de {0} Échos <!-- beast.echo.pack -->
- un Écho grand comme un cavalier <!-- beast.echo.size1 -->
- un Écho grand comme un chêne <!-- beast.echo.size2 -->
- un Écho grand comme la chapelle <!-- beast.echo.size3 -->
- un lièvre <!-- beast.lievre.one -->
- {0} lièvres <!-- beast.lievre.many -->
- une armée de {0} lièvres <!-- beast.lievre.pack -->
- un lièvre gros comme un mouton <!-- beast.lievre.size1 -->
- un lièvre gros comme un âne <!-- beast.lievre.size2 -->
- un lièvre gros comme un attelage <!-- beast.lievre.size3 -->
- un cerf <!-- beast.cerf.one -->
- {0} cerfs <!-- beast.cerf.many -->
- une harde de {0} cerfs <!-- beast.cerf.pack -->
- un cerf grand comme un cheval <!-- beast.cerf.size1 -->
- un cerf grand comme deux chevaux <!-- beast.cerf.size2 -->
- un cerf qui cognait la lune <!-- beast.cerf.size3 -->

## 5. Les faits du joueur ({H}, {h} : « l'aventurier » ou « l'aventurière » ; {p} : le lieu-dit ; {x} : la créature rare)

- {H} a fait taire les bruits sous le moulin. <!-- deed.ch1_moulin.1 -->
- Odile dort enfin. C'est grâce à {h}. <!-- deed.ch1_moulin.2 -->
- les bruits du moulin <!-- deed.ch1_moulin.short -->
- {H} a battu la chose du pré des loups. <!-- deed.gardien_du_seuil.1 -->
- La chose du pré est tombée. Devant {h}. <!-- deed.gardien_du_seuil.2 -->
- la chose du pré <!-- deed.gardien_du_seuil.short -->
- {H} a eu la bête blanche de la forêt. <!-- deed.bete_blanche.1 -->
- La bête blanche ? {H} l'a eue. Gaspard a la peau. <!-- deed.bete_blanche.2 -->
- la bête blanche <!-- deed.bete_blanche.short -->
- La cloche de la chapelle sonne de nouveau, grâce à {h}. <!-- deed.cloche.1 -->
- Tu entends la cloche ? C'est {h} qu'il faut remercier. <!-- deed.cloche.2 -->
- la cloche de la chapelle <!-- deed.cloche.short -->
- {H} a battu Croc-Gris, le vieux loup de la carrière. <!-- deed.croc_gris.1 -->
- Croc-Gris a trouvé plus fort que lui : {h}. <!-- deed.croc_gris.2 -->
- Croc-Gris <!-- deed.croc_gris.short -->
- {H} a tenu bon au hameau, avec les carriers. <!-- deed.ch3_hameau.1 -->
- Au hameau, on doit une fière chandelle à {h}. <!-- deed.ch3_hameau.2 -->
- le hameau <!-- deed.ch3_hameau.short -->
- {H} a vaincu Mâchefer, dans son propre fort. <!-- deed.machefer.1 -->
- Mâchefer est tombé. C'est {h} qui l'a eu. <!-- deed.machefer.2 -->
- Mâchefer <!-- deed.machefer.short -->
- {H} a ramené Mâchefer vivant. Vivant ! <!-- deed.machefer_livre.1 -->
- Mâchefer est en cage, au village. {H} l'a livré. <!-- deed.machefer_livre.2 -->
- Mâchefer dans sa cage <!-- deed.machefer_livre.short -->
- Mâchefer est mort au pied des rochers. {H} était là. <!-- deed.machefer_abattu.1 -->
- {H} n'a pas fait de quartier à Mâchefer. <!-- deed.machefer_abattu.2 -->
- la fin de Mâchefer <!-- deed.machefer_abattu.short -->
- {H} a parlé, et Mâchefer est parti en exil. <!-- deed.machefer_exil.1 -->
- Mâchefer a passé la borne d'Ambre. {H} l'a voulu ainsi. <!-- deed.machefer_exil.2 -->
- l'exil de Mâchefer <!-- deed.machefer_exil.short -->
- On avait promis à Mâchefer. {H} l'a fait juger quand même. <!-- deed.machefer_parjure.1 -->
- {H} avait donné sa parole à Mâchefer. Enfin, à peu près. <!-- deed.machefer_parjure.2 -->
- la parole donnée à Mâchefer <!-- deed.machefer_parjure.short -->
- {H} a fait juger Mâchefer, et Mâchefer casse des pierres. <!-- deed.machefer_carriere.1 -->
- Mâchefer à la carrière ! {H} n'a pas tremblé. <!-- deed.machefer_carriere.2 -->
- le procès de Mâchefer <!-- deed.machefer_carriere.short -->
- {H} a éteint les feux de la crête, et Brisaille avec. <!-- deed.brisaille.1 -->
- Brisaille est tombé sur la crête. Devant {h}. <!-- deed.brisaille.2 -->
- Brisaille <!-- deed.brisaille.short -->
- Le hameau a sa tour de guet. {H} y est pour beaucoup. <!-- deed.tour_du_hameau.1 -->
- On a relevé une tour au hameau, et c'est un peu {h}. <!-- deed.tour_du_hameau.2 -->
- la tour du hameau <!-- deed.tour_du_hameau.short -->
- L'herbe repousse sur la cicatrice. C'est {h}. <!-- deed.cicatrice.1 -->
- {H} a guéri la terre, là où rien ne poussait. <!-- deed.cicatrice.2 -->
- l'herbe qui repousse <!-- deed.cicatrice.short -->
- {H} a lavé un autel gris, dans les terres mortes. <!-- deed.autel.1 -->
- La grisaille a reculé d'un pas. {H} poussait. <!-- deed.autel.2 -->
- l'autel des terres grises <!-- deed.autel.short -->
- {H} a rendu leurs couleurs aux terres grises. <!-- deed.source.1 -->
- Les terres grises reverdissent, et c'est grâce à {h}. <!-- deed.source.2 -->
- les terres qui reverdissent <!-- deed.source.short -->
- Le hameau est rebâti. {H} a porté les planches. <!-- deed.hameau_rebati.1 -->
- Jacquemin a rouvert son atelier, grâce à {h}. <!-- deed.hameau_rebati.2 -->
- le hameau rebâti <!-- deed.hameau_rebati.short -->
- Le grand pont de l'Est est relevé, grâce à {h}. <!-- deed.pont_de_l_est.1 -->
- On passe de nouveau à l'Est. Merci qui ? {H}. <!-- deed.pont_de_l_est.2 -->
- le pont de l'Est <!-- deed.pont_de_l_est.short -->
- Le moulin à foulon tourne de nouveau, grâce à {h}. <!-- deed.foulon.1 -->
- Gerberte foule la laine, et {h} a remis la roue. <!-- deed.foulon.2 -->
- le moulin à foulon <!-- deed.foulon.short -->
- Le brasier de la tour brûle de nouveau, grâce à {h}. <!-- deed.tour_de_signal.1 -->
- La nuit, on voit le feu, là-haut. C'est {h} qui l'a rendu. <!-- deed.tour_de_signal.2 -->
- le feu de la tour <!-- deed.tour_de_signal.short -->
- Le dortoir de l'abbaye a un toit, grâce à {h}. <!-- deed.dortoir.1 -->
- Les pèlerins dorment au sec. Ils prient pour {h}. <!-- deed.dortoir.2 -->
- le toit de l'abbaye <!-- deed.dortoir.short -->
- {H} a battu ce qui dormait derrière la cascade. <!-- deed.cascade.1 -->
- La grotte de la cascade a vu passer {h}. Le gardien aussi. <!-- deed.cascade.2 -->
- le gardien de la cascade <!-- deed.cascade.short -->
- {H} a battu le gardien des cristaux, dans la mine. <!-- deed.cristaux.1 -->
- Le gardien des cristaux ne chante plus. C'est {h}. <!-- deed.cristaux.2 -->
- le gardien des cristaux <!-- deed.cristaux.short -->
- {H} a eu la bête des éboulis. <!-- deed.eboulis.1 -->
- La bête des éboulis a trouvé plus fort : {h}. <!-- deed.eboulis.2 -->
- la bête des éboulis <!-- deed.eboulis.short -->
- {H} a battu le chef des pilleurs de la mine. <!-- deed.pilleurs.1 -->
- Le chef des pilleurs comptait son or. {H} l'a fait taire. <!-- deed.pilleurs.2 -->
- le chef des pilleurs <!-- deed.pilleurs.short -->
- {H} a battu la bête de la citerne, sous nos pieds. <!-- deed.citerne.1 -->
- La chose qui grattait sous la ville ? {H} l'a eue. <!-- deed.citerne.2 -->
- la bête de la citerne <!-- deed.citerne.short -->
- {H} a eu le passeur des contrebandiers. <!-- deed.passeur.1 -->
- Le passeur des égouts a fait son dernier tour. {H} l'a vu. <!-- deed.passeur.2 -->
- le passeur des égouts <!-- deed.passeur.short -->
- {H} a coulé le capitaine des pilleurs. <!-- deed.capitaine_pilleurs.1 -->
- Le capitaine des pilleurs ? Au fond. C'est {h}. <!-- deed.capitaine_pilleurs.2 -->
- le capitaine des pilleurs <!-- deed.capitaine_pilleurs.short -->
- {H} a fait taire la voix de l'épave. <!-- deed.epave.1 -->
- La voix de l'épave s'est tue. {H} tenait le silence. <!-- deed.epave.2 -->
- la voix de l'épave <!-- deed.epave.short -->
- {H} a rendu le repos au vieux sacristain. <!-- deed.sacristain.1 -->
- Le sacristain de la crypte dort enfin. Merci à {h}. <!-- deed.sacristain.2 -->
- le vieux sacristain <!-- deed.sacristain.short -->
- {H} a battu le gardien de l'ossuaire. <!-- deed.ossuaire.1 -->
- Des os partout, et {h} au milieu. À l'abbaye. <!-- deed.ossuaire.2 -->
- le gardien de l'ossuaire <!-- deed.ossuaire.short -->
- {H} a apaisé le vieil abbé, sous l'abbaye. <!-- deed.abbe.1 -->
- Le vieil abbé a fermé les yeux. {H} était là. <!-- deed.abbe.2 -->
- le vieil abbé <!-- deed.abbe.short -->
- {H} a battu le veilleur des éclats. <!-- deed.veilleur.1 -->
- Le veilleur des éclats a fini sa garde. {H} l'a relevé. <!-- deed.veilleur.2 -->
- le veilleur des éclats <!-- deed.veilleur.short -->
- {H} a battu un ours tout en éclats. <!-- deed.ours_des_eclats.1 -->
- L'ours des éclats est tombé. Devant {h}. <!-- deed.ours_des_eclats.2 -->
- l'ours des éclats <!-- deed.ours_des_eclats.short -->
- On appelle {h} « maître artisan », maintenant. <!-- deed.maitre_artisan.1 -->
- Sept métiers, {h}. Sept ! Et moi, la moitié d'un. <!-- deed.maitre_artisan.2 -->
- les sept métiers <!-- deed.maitre_artisan.short -->
- Le capitaine et Brunehilde, mariés ! {H} avait les alliances. <!-- deed.noces.1 -->
- Trente ans qu'ils attendaient. Il a fallu {h}. <!-- deed.noces.2 -->
- les noces <!-- deed.noces.short -->
- {H} a repoussé l'attaque du hameau. <!-- deed.hameau_defendu.1 -->
- Le hameau a tenu, cette nuit-là. {H} était devant. <!-- deed.hameau_defendu.2 -->
- la nuit du hameau <!-- deed.hameau_defendu.short -->
- Le hameau a été pillé. Fermez bien vos portes. <!-- deed.hameau_pille.1 -->
- On a pillé le hameau. Personne n'est venu à temps. <!-- deed.hameau_pille.2 -->
- le hameau pillé <!-- deed.hameau_pille.short -->
- {H} a repoussé la bande de Mâchefer, au hameau. <!-- deed.bande_repoussee.1 -->
- La bande est venue se venger. {H} l'attendait. <!-- deed.bande_repoussee.2 -->
- la bande repoussée <!-- deed.bande_repoussee.short -->
- La bande de Mâchefer a pillé le hameau, de nuit. <!-- deed.bande_passee.1 -->
- La bande est passée au hameau. Barrez vos portes, la nuit. <!-- deed.bande_passee.2 -->
- la nuit de la bande <!-- deed.bande_passee.short -->
- Une faille s'est ouverte, de nuit. {H} l'a refermée. <!-- deed.faille.1 -->
- {H} a recousu la terre, une nuit. Au clair de lune. <!-- deed.faille.2 -->
- la faille refermée <!-- deed.faille.short -->
- {H} a éteint le feu aux champs. <!-- deed.feu_eteint.1 -->
- Sans {h}, tout le blé y passait. <!-- deed.feu_eteint.2 -->
- le feu aux champs <!-- deed.feu_eteint.short -->
- Un champ a brûlé, près de la ferme. Gardez l'œil. <!-- deed.feu_perdu.1 -->
- Le feu a pris le blé. Gardez un seau plein. <!-- deed.feu_perdu.2 -->
- le champ brûlé <!-- deed.feu_perdu.short -->
- {H} a sauvé la caravane, sur la route du fort. <!-- deed.caravane_sauvee.1 -->
- Les bandits voulaient la caravane. Ils ont eu {h}. <!-- deed.caravane_sauvee.2 -->
- la caravane sauvée <!-- deed.caravane_sauvee.short -->
- La caravane s'est fait piller, sur la route du fort. <!-- deed.caravane_pillee.1 -->
- Des bandits guettent la route du fort. La caravane l'a payé. <!-- deed.caravane_pillee.2 -->
- la caravane pillée <!-- deed.caravane_pillee.short -->
- {H} a présenté sa pâtisserie au concours des Moissons. <!-- deed.patisserie_moissons.1 -->
- La pâtisserie de {h} ? Firmin en parle encore. <!-- deed.patisserie_moissons.2 -->
- la pâtisserie des Moissons <!-- deed.patisserie_moissons.short -->
- {H} a présenté une fouace au concours des Semailles. <!-- deed.patisserie_semailles.1 -->
- La fouace de {h} ? Firmin en a gardé une miette. <!-- deed.patisserie_semailles.2 -->
- la fouace des Semailles <!-- deed.patisserie_semailles.short -->
- Prudence {p} : {h} y a eu le dessous. <!-- deed.defaite.1 -->
- {H} a eu le dessous, {p}. On n'y va pas sans aide. <!-- deed.defaite.2 -->
- la mauvaise passe <!-- deed.defaite.short -->
- {H} a eu {x}, {p}. <!-- deed.rare.1 -->
- {x} a trouvé plus fort : {h}, {p}. <!-- deed.rare.2 -->
- {x} <!-- deed.rare.short -->
- Au concours du lac, {h} a fait des envieux. <!-- deed.lac_gagne.1 -->
- {H} a eu un prix au concours du lac. <!-- deed.lac_gagne.2 -->
- le concours du lac <!-- deed.lac_gagne.short -->
- Au concours du lac, {h} n'a pas brillé. <!-- deed.lac_perdu.1 -->
- {H} a pêché, au concours. Pêché, oui. Gagné, non. <!-- deed.lac_perdu.2 -->
- le concours du lac <!-- deed.lac_perdu.short -->
- {H} tient un étal au marché, et ça se vend. <!-- deed.etal.1 -->
- J'ai acheté à l'étal de {h}. Et j'y retourne. <!-- deed.etal.2 -->
- l'étal du marché <!-- deed.etal.short -->

## 6. Les pistes vraies et les dangers (jamais déformés)

- Une lavandière a laissé un coffre, au sud du village. <!-- lead.treasure.coffre_de_la_lavandiere -->
- Un colporteur a perdu son sac, sur la plaine de l'ouest. <!-- lead.treasure.sac_du_colporteur_perdu -->
- Une dalle sonne creux, à la carrière. Les anciens le disaient. <!-- lead.treasure.cache_des_seuillards -->
- Quelque chose de rond luit au bord du petit lac, à l'aube. <!-- lead.treasure.urne_de_l_aube -->
- Les mineurs ont laissé un coffre entre leurs maisons. <!-- lead.treasure.coffre_des_mineurs -->
- Un pêcheur a oublié son sac près du gué de la vallée. <!-- lead.treasure.sac_du_pecheur -->
- Il y a un reflet vert entre les pierres du gué, en bas. <!-- lead.treasure.bourse_du_passeur -->
- Le braconnier a sa cache dans la forêt des Loups. <!-- lead.treasure.cache_du_braconnier -->
- Une lueur danse au pied de la tour de guet, dans la brume. <!-- lead.treasure.reliquaire_de_la_brume -->
- Sous la neige, à la lisière, les bergers ont laissé un coffre. <!-- lead.treasure.coffre_des_bergers -->
- Une racine du grand arbre a été taillée. Va savoir pourquoi. <!-- lead.treasure.cache_de_l_arbre -->
- La nuit, une ombre carrée se pose au pied des hautes pierres. <!-- lead.treasure.coffre_de_la_lune -->
- Sur la crête, un cairn plus haut que les autres cache son dû. <!-- lead.treasure.urne_du_cairn -->
- Une pierre de l'arche n'a pas de mousse, au pont des Murmures. <!-- lead.treasure.cache_du_pont_de_pierre -->
- Quatre leviers, dans les ruines. Personne n'a trouvé l'ordre. <!-- lead.puzzle.leviers_des_ruines -->
- La tour de guet garde une phrase, à remettre dans l'ordre. <!-- lead.puzzle.phrase_de_la_tour -->
- Des clochettes pendent au grand arbre. Elles attendent un air. <!-- lead.puzzle.clochettes_des_druides -->
- Les hautes pierres tournent, pour qui sait les pousser. <!-- lead.puzzle.pierres_des_couronnes -->
- Au cloître, des dalles bougent sous le pied. Pas par hasard. <!-- lead.puzzle.plaques_du_cloitre -->
- Des griffes sur les troncs, dans la forêt. Un très vieil ours. <!-- lead.hunt.griffes_du_vieux_brunot -->
- Une harde passe derrière la bergerie. Les traces sont fraîches. <!-- lead.hunt.harde_des_bergers -->
- Un sanglier laisse ses traces sur les coteaux du château. <!-- lead.hunt.sanglier_des_vignes -->
- Il y a une pierre gravée, sous les arbres des vergers. <!-- lead.stone.pierre_des_vergers -->
- Au poste de péage, une vieille pierre gravée attend un lecteur. <!-- lead.stone.pierre_de_la_paix_d_ambre -->
- Une pierre gravée dort au pied de la tour de signal. <!-- lead.stone.pierre_de_galeran -->
- On a vu Grand-Groin dans les chaumes, aux champs du sud. <!-- lead.rare.grand_groin -->
- Un loup maigre rôde sur les rives du lac. On dit l'Affamé. <!-- lead.rare.l_affame -->
- Tranche-Vigne fend les ceps du château, sous la pluie. <!-- lead.rare.tranche_vigne -->
- Croc-d'Argent est sorti, près de la tanière de la meute. <!-- lead.rare.croc_d_argent -->
- Mère-Ronce tient les ronces, au fond de la forêt des Loups. <!-- lead.rare.mere_ronce -->
- Le Chat-Huant guette au pied de la tour de signal. <!-- lead.rare.chat_huant -->
- Brise-Roc casse la pierre, aux gradins, quand ça gronde. <!-- lead.rare.brise_roc -->
- La Dame grise marche au cloître, quand la brume monte. <!-- lead.rare.dame_grise -->
- La Couleuvre guette près du fort. Elle tire bien. <!-- lead.rare.la_couleuvre -->
- Concours de pêche au petit lac, de six heures à dix heures. <!-- lead.contest.concours_du_lac -->
- On en veut au hameau ! Il faut du monde, vite. <!-- lead.event.attaque_hameau -->
- La bande de Mâchefer en veut au hameau ! Il faut du monde. <!-- lead.event.revanche_de_la_bande -->
- Ça brûle aux champs ! Des seaux, vite ! <!-- lead.event.incendie_champ -->

## 7. Entamer la conversation

- Tu sais ce qu'on raconte ? <!-- open.1 -->
- Tu n'es pas au courant ? <!-- open.2 -->
- Assieds-toi, elle est bonne. <!-- open.3 -->
- Ne le répète pas, mais… <!-- open.4 -->
- Il paraît qu'il y a du nouveau. <!-- open.5 -->
- Tu vas rire. Ou pas. <!-- open.6 -->
- Je le tiens de quelqu'un de sûr. <!-- open.7 -->
- Tu connais la dernière ? <!-- open.8 -->
- Approche, je ne vais pas le crier. <!-- open.9 -->
- Tu ne devineras jamais. <!-- open.10 -->
- Pose ton panier, ça vaut le coup. <!-- open.11 -->
- On m'a juré que c'était vrai. <!-- open.12 -->

## 8. Une nouvelle qui vieillit

- On n'en parle presque plus, mais… <!-- old.1 -->
- Tu te souviens, cette histoire ? <!-- old.2 -->
- Avec le temps, on oublie. Moi, non. <!-- old.3 -->
- Je la raconte encore, celle-là. <!-- old.4 -->
- Ça date, mais ça reste bon. <!-- old.5 -->

## 9. Raconter une chasse ({0} : ce qu'il a battu ; {1} : le lieu-dit)

- {H} a abattu {0}, {1}. <!-- claim.1 -->
- {H} a tué {0}, {1}. <!-- claim.2 -->
- On dit que {h} a eu {0}, {1}. <!-- claim.3 -->

## 10. Réponses : une nouvelle encore fidèle, sur un combat

- Eh bien. Ça fait un souci de moins. <!-- react.fight.low.1 -->
- Voilà qui rassure mes poules. <!-- react.fight.low.2 -->
- Et personne ne m'a rien dit, à moi ? <!-- react.fight.low.3 -->
- Bien. Très bien, même. <!-- react.fight.low.4 -->
- Ma mère sera contente de l'entendre. <!-- react.fight.low.5 -->
- Je dormirai mieux, tiens. <!-- react.fight.low.6 -->
- Il en faut, du courage. <!-- react.fight.low.7 -->

## 11. Réponses : une nouvelle encore fidèle, sur un ouvrage ou une fête

- Et moi qui n'ai rien vu ! <!-- react.peace.low.1 -->
- C'est du bel ouvrage. <!-- react.peace.low.2 -->
- Ça ne m'étonne pas. <!-- react.peace.low.3 -->
- On n'a plus les jeunes d'avant. C'est mieux. <!-- react.peace.low.4 -->
- Il faudra dire merci. <!-- react.peace.low.5 -->
- J'irai voir ça dimanche. <!-- react.peace.low.6 -->

## 12. Réponses : une nouvelle qui a grossi

- Tu en rajoutes, non ? <!-- react.high.1 -->
- Et la lune est un fromage. <!-- react.high.2 -->
- À ce compte-là, moi, j'ai dompté un ours. <!-- react.high.3 -->
- Toi, tu as fini le tonneau. <!-- react.high.4 -->
- Tout le monde le dit. Donc c'est vrai. <!-- react.high.5 -->
- Je te crois. Enfin, presque. <!-- react.high.6 -->
- Mon cousin l'a vu. Enfin, de loin. <!-- react.high.7 -->
- Doucement. Garde-nous-en pour demain. <!-- react.high.8 -->
- C'est le vent qui te l'a dit ? <!-- react.high.9 -->
- La prochaine fois, ajoute un dragon. <!-- react.high.10 -->

## 13. Réponses qui citent la version d'avant ({0} : le lieu ; {1} : ce qu'on y disait)

- {0}, on m'a dit {1}. <!-- react.before.1 -->
- Tiens ? {0}, c'était {1}. <!-- react.before.2 -->
- {0}, ils jurent : {1}. <!-- react.before.3 -->

## 14. Réponses à une mauvaise nouvelle

- Je mettrai la barre à la porte. <!-- react.loss.1 -->
- Pauvres gens. <!-- react.loss.2 -->
- J'en parle à la garde. <!-- react.loss.3 -->
- On ne rentre plus seuls, alors. <!-- react.loss.4 -->

## 15. Broderies : le nombre, dans un combat

- Et ils étaient {0} en face, au moins. <!-- orn.fight.number.1 -->
- {0} contre un. J'ai compté deux fois. <!-- orn.fight.number.2 -->
- On en a ramassé {0}, paraît-il. <!-- orn.fight.number.3 -->

## 16. Broderies : la taille, dans un combat (du plus petit mensonge au plus gros)

- De la taille d'un bœuf, m'a-t-on dit. <!-- orn.fight.size.1 -->
- Ça faisait la hauteur d'une porte de grange. <!-- orn.fight.size.2 -->
- Ça dépassait le clocher. D'une tête. <!-- orn.fight.size.3 -->

## 17. Broderies : qui était là, dans un combat

- Sans aide, et sans bouclier. <!-- orn.fight.who.1 -->
- C'est le chien qui a tout fait, en vrai. <!-- orn.fight.who.2 -->
- Avec la garde derrière, bien sûr. <!-- orn.fight.who.3 -->
- Ma cousine y était. Elle tenait la lanterne. <!-- orn.fight.who.4 -->
- Et Firmin qui lançait des pains ! <!-- orn.fight.who.5 -->
- Une vieille dame a aidé. Avec sa canne. <!-- orn.fight.who.6 -->

## 18. Broderies : le héros plus grand, dans un combat

- D'un seul coup. Un seul. <!-- orn.fight.up.1 -->
- Sans poser sa chope. <!-- orn.fight.up.2 -->
- Et les yeux fermés, encore. <!-- orn.fight.up.3 -->
- À mains nues, dis-le bien. <!-- orn.fight.up.4 -->
- En chantant. Faux, mais en chantant. <!-- orn.fight.up.5 -->
- Avant le petit déjeuner. <!-- orn.fight.up.6 -->
- Même la lune s'est penchée pour voir. <!-- orn.fight.up.7 -->

## 19. Broderies : le héros plus maladroit, dans un combat

- En tombant dessus, si j'ai bien compris. <!-- orn.fight.down.1 -->
- Après avoir perdu une botte. <!-- orn.fight.down.2 -->
- Un coup de chance, oui ! <!-- orn.fight.down.3 -->
- Avec une cuillère. Faute de mieux. <!-- orn.fight.down.4 -->
- Et en criant plus fort que tout le monde. <!-- orn.fight.down.5 -->
- Sans même s'en rendre compte. <!-- orn.fight.down.6 -->

## 20. Broderies : le monde, dans un ouvrage ou une fête

- Il y avait {0} personnes à regarder. <!-- orn.peace.number.1 -->
- On était {0} à applaudir. J'y étais. <!-- orn.peace.number.2 -->
- Après ça, on a vidé {0} tonneaux. <!-- orn.peace.number.3 -->

## 21. Broderies : la taille d'une pâtisserie

- De la taille d'une roue de charrette. <!-- orn.peace.size.1 -->
- De la taille d'une table de noces. <!-- orn.peace.size.2 -->
- Il a fallu six bœufs pour la tirer. <!-- orn.peace.size.3 -->

## 22. Broderies : qui a aidé

- Moi, j'ai tenu l'échelle. <!-- orn.peace.who.1 -->
- C'est mon beau-frère qui a tout fait. <!-- orn.peace.who.2 -->
- Avec l'aide des chèvres, dit-on. <!-- orn.peace.who.3 -->
- Maître Bertin en a pleuré. Si, si. <!-- orn.peace.who.4 -->
- Frère Anselme dit que c'est lui. Il dit toujours ça. <!-- orn.peace.who.5 -->

## 23. Broderies : le héros plus grand, dans un ouvrage

- En une seule nuit. <!-- orn.peace.up.1 -->
- D'une main. L'autre tenait un pain. <!-- orn.peace.up.2 -->
- Et sans jamais s'asseoir. <!-- orn.peace.up.3 -->
- Les anciens n'avaient jamais vu ça. <!-- orn.peace.up.4 -->
- Et en souriant, avec ça. <!-- orn.peace.up.5 -->

## 24. Broderies : le héros plus maladroit, dans un ouvrage

- En se tapant deux fois sur le pouce. <!-- orn.peace.down.1 -->
- Il a fallu recommencer. Trois fois. <!-- orn.peace.down.2 -->
- Tout était de travers, au début. <!-- orn.peace.down.3 -->
- En renversant la moitié du seau. <!-- orn.peace.down.4 -->

## 25. Quand le héros approche : on se tait

- Chut ! Justement. <!-- hush.1 -->
- Tais-toi, {le} voilà. <!-- hush.2 -->
- Hum. Beau temps, non ? <!-- hush.3 -->
- … Et donc, le prix du sel. <!-- hush.4 -->
- Parle moins fort, c'est {h}. <!-- hush.5 -->
- Fais comme si de rien n'était. <!-- hush.6 -->
- Oh. On parlait de navets. <!-- hush.7 -->

## 26. Puis l'autre reprend contenance

- Hein ? Ah. Oui. Le sel. <!-- hush.after.1 -->
- Bonjour, bonjour ! <!-- hush.after.2 -->
- De navets. Voilà. De navets. <!-- hush.after.3 -->
- Quel hasard ! <!-- hush.after.4 -->

## 27. On le reconnaît : une chasse ({0} : ce qu'on dit qu'il a battu)

- C'est toi qui as eu {0} ? <!-- greet.beast.1 -->
- Hé ! {0}, c'est vrai ? <!-- greet.beast.2 -->
- On parle de toi. {0}, hein ? <!-- greet.beast.3 -->
- Montre voir tes mains. {0} ! <!-- greet.beast.4 -->
- Dis, {0}… raconte ! <!-- greet.beast.5 -->

## 28. On le reconnaît : un autre fait ({0} : « la noce », « Mâchefer »)

- C'est bien toi, pour {0} ? <!-- greet.deed.1 -->
- Alors, {0} ? Raconte ! <!-- greet.deed.2 -->
- {0}… Chapeau. <!-- greet.deed.3 -->
- Tiens ! On parlait de toi. {0}, hein ? <!-- greet.deed.4 -->
- Ma petite voulait te voir, pour {0}. <!-- greet.deed.5 -->

## 29. On le reconnaît : un revers

- Ça va mieux ? On a su. <!-- greet.loss.1 -->
- On a su, pour {0}. Courage. <!-- greet.loss.2 -->
- Ça arrive aux meilleurs. <!-- greet.loss.3 -->
- Repose-toi un peu, va. <!-- greet.loss.4 -->

## 30. « Quoi de neuf ? » chez les PNJ (ils citent la rumeur entre guillemets)

- Quoi de neuf ? <!-- topic.ask -->
- On ne parle que de ça : <!-- topic.intro.1 -->
- Des nouvelles ? En voilà une : <!-- topic.intro.2 -->
- On m'a raconté ça, mot pour mot : <!-- topic.intro.3 -->
- Je répète, je n'invente rien : <!-- topic.intro.4 -->
- Ça vient de loin, et ça a grandi en route : <!-- topic.intro.5 -->
- Voilà ce qui se dit : <!-- topic.intro.6 -->
- C'est {0} qui l'a raconté. <!-- topic.source.1 -->
- {0} l'a juré. <!-- topic.source.2 -->
- Non. Voilà comment c'était, pour de vrai. <!-- topic.truth -->
- Et encore, ce n'est pas tout… <!-- topic.boast -->
- Et à part ça ? <!-- topic.next -->
- Revenons à nos affaires. <!-- topic.back -->

## 31. Le PNJ, quand on rétablit la vérité

- Ah. C'est moins beau, mais c'est noté. <!-- reply.truth.1 -->
- Dommage. L'autre tenait mieux la soirée. <!-- reply.truth.2 -->
- Je le dirai comme ça. Promis. Quelques jours. <!-- reply.truth.3 -->
- La vérité, donc. On va essayer. <!-- reply.truth.4 -->

## 32. Le PNJ, quand on en rajoute

- Vraiment ? Il faut que je m'assoie. <!-- reply.boast.1 -->
- Ah ça, je vais le répéter ! <!-- reply.boast.2 -->
- Je n'en crois pas un mot. Encore ! <!-- reply.boast.3 -->
- Ce soir, tout le monde le saura. <!-- reply.boast.4 -->

## 33. Annoncer une piste

- Une chose, en passant : <!-- lead.open.1 -->
- On m'a dit ça, et c'est du sérieux : <!-- lead.open.2 -->
- Là-dessus, personne ne plaisante : <!-- lead.open.3 -->
- Ça, c'est vrai, et ça vaut le détour : <!-- lead.open.4 -->

## 34. Dire où et quand ({0} : « au nord-est »)

- C'est {0} d'ici. <!-- lead.dir -->
- C'est tout près d'ici. <!-- lead.near -->
- À l'aube, pas plus tard. <!-- lead.when.dawn -->
- De jour, et sans traîner. <!-- lead.when.day -->
- À la tombée du jour. <!-- lead.when.dusk -->
- Cette nuit, pas une autre. <!-- lead.when.night -->
- C'est aujourd'hui. <!-- lead.when.today -->
- C'est demain. <!-- lead.when.tomorrow -->
- C'est maintenant. <!-- lead.when.now -->
- au nord <!-- lead.to.n -->
- au nord-est <!-- lead.to.ne -->
- à l'est <!-- lead.to.e -->
- au sud-est <!-- lead.to.se -->
- au sud <!-- lead.to.s -->
- au sud-ouest <!-- lead.to.so -->
- à l'ouest <!-- lead.to.o -->
- au nord-ouest <!-- lead.to.no -->

## 35. Répondre à une piste

- Et tu n'y vas pas ? <!-- lead.react.1 -->
- Qui veut y aller, y va. Pas moi. <!-- lead.react.2 -->
- Si j'avais vingt ans de moins… <!-- lead.react.3 -->
- Moi, je garde mes poules. <!-- lead.react.4 -->
- Quelqu'un finira bien par y aller. <!-- lead.react.5 -->

## 36. La piste suivie jusqu'au bout ({0} : ce qu'on a trouvé)

- {0}… C'était bien là, hein ? <!-- lead.done.1 -->
- Alors ? {0} ! Je l'avais bien dit. <!-- lead.done.2 -->
- {0} ! Et qui en avait parlé ? Moi. <!-- lead.done.3 -->

## 37. Le héros, nommé par les autres

- l'aventurier <!-- hero.m -->
- l'aventurière <!-- hero.f -->
- le <!-- le.m -->
- la <!-- le.f -->
