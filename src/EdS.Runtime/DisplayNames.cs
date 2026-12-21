using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Runtime
{
    /// <summary>
    /// Essai réaliste 6 (essai de Damien du 27 octobre 2026 : la fiche de la cible affichait « SANGLIER_V2 ») : nom montré d'un combattant
    /// ou d'une attaque d'après son identifiant : la vie suivante (« _v2 »), le numéro (« sanglier2 », « loup_a », « coup_2 ») et la
    /// variante (« loup_cache ») ne se montrent pas ; les accents et les mots composés sont rendus (« rodeur » → « Rôdeur »,
    /// « gardien_du_seuil » → « Gardien du Seuil », « ruee » → « Ruée »). Affichage seulement : le cœur ne connaît que les identifiants.
    /// </summary>
    public static class DisplayNames
    {
        private static readonly Dictionary<string, string> Combatants = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["rodeur"] = "Rôdeur",
            ["gardien_du_seuil"] = "Gardien du Seuil",
            ["gardien_eveille"] = "Gardien éveillé",
            ["geant"] = "Géant",
            ["allie"] = "Allié",
            ["duelliste"] = "Duelliste",
            ["loup_cache"] = "Loup",
            ["pillard"] = "Pillard",
            // Sous-lot V1.6 : bandits, leur chef et le loup blanc.
            ["bandit_epee"] = "Bandit à l'épée",
            ["bandit_arc"] = "Bandit archer",
            ["chef_des_bandits"] = "Chef des bandits",
            ["chef_des_bandits_furieux"] = "Chef des bandits furieux",
            ["loup_blanc"] = "Loup blanc",
            ["le_borgne"] = "Le Borgne",   // sous-lot V1.7 : le bandit nommé (prime et épreuve de la guilde)
            ["grand_borgne"] = "Le Grand Borgne",   // sous-lot V1.9.4 : son aîné, la quête « La prime du Borgne »
            // Sous-lot V1.9.6 : le chef de la meute du pré et l'écho du souvenir de la Rupture.
            ["croc_gris"] = "Croc-Gris",
            ["croc_gris_enrage"] = "Croc-Gris enragé",
            ["echo_de_la_rupture"] = "Écho de la Rupture",
            ["voix_de_la_rupture"] = "Voix de la Rupture",   // sous-lot V1.9.9 : la seconde forme de l'écho du souvenir
            // Sous-lot V2.42.3 : le gardien de la source de la corruption et ses formes.
            ["gardien_de_la_source"] = "Gardien de la source",
            ["gardien_de_la_source_fissure"] = "Gardien fissuré",
            ["gardien_de_la_source_dechaine"] = "Gardien déchaîné",
            // Sous-lot V2.4 : les bêtes paisibles et les loups de la brume.
            ["lievre"] = "Lièvre",
            ["loup_brume"] = "Loup gris",
            // V2.47 (relecture indépendante de la PR #250) : les mines de la carrière.
            ["bandit_mine"] = "Pilleur de la mine",
            ["bandit_arc_mine"] = "Archer des pilleurs",
            ["bandit_mine_galerie"] = "Pilleur des galeries",
            ["bandit_arc_mine_galerie"] = "Archer des pilleurs",
            ["bandit_chef_mine"] = "Chef des pilleurs",
            ["bandit_chef_mine_enrage"] = "Chef des pilleurs enragé",
            ["loup_echo_mine"] = "Loup-écho",
            ["loup_echo_mine_cristaux"] = "Loup-écho des cristaux",
            ["ours_mine"] = "Ours des galeries",
            ["ours_bete_des_eboulis"] = "Bête des éboulis",
            ["ours_bete_des_eboulis_furieuse"] = "Bête des éboulis furieuse",
            ["loup_echo_gardien_cristaux"] = "Gardien des cristaux",
            ["loup_echo_gardien_cristaux_fendu"] = "Gardien des cristaux fendu",
            ["loup_echo_gardien_cristaux_brise"] = "Gardien des cristaux brisé",
            // V2.48 (relecture indépendante de la PR #250) : les échos des moines des cryptes et leurs chefs.
            ["moine_echo_crypte"] = "Moine revenu",
            ["moine_echo_tombeau"] = "Moine revenu",
            ["moine_echo_gardien_ossuaire"] = "Gardien de l'ossuaire",
            ["moine_echo_gardien_ossuaire_dechaine"] = "Gardien de l'ossuaire déchaîné",
            ["moine_echo_abbe"] = "Abbé sans repos",
            ["moine_echo_abbe_courrouce"] = "Abbé sans repos courroucé",
            ["moine_echo_abbe_dechire"] = "Abbé sans repos déchiré",
            ["moine_echo_sacristain"] = "Sacristain",
            // V2.49.1 : les égouts du Bourg (contrebandiers du grand collecteur, loups-échos de la vieille citerne) et leurs chefs.
            ["bandit_egout"] = "Contrebandier",
            ["bandit_arc_egout"] = "Archer des contrebandiers",
            ["bandit_chef_egout"] = "Passeur des contrebandiers",
            ["bandit_chef_egout_aux_abois"] = "Passeur aux abois",
            ["loup_echo_egout"] = "Loup-écho des égouts",
            ["loup_echo_bete_citerne"] = "Bête de la citerne",
            ["loup_echo_bete_citerne_enragee"] = "Bête de la citerne enragée",
            // V2.50a : les galeries sous les pierres du Seuil (loups-échos de la faille, ours cristallisés) et leurs chefs.
            ["loup_echo_galerie"] = "Loup-écho des galeries",
            // V2.51 : les reflets de l'Envers des Vallons et leur chef.
            ["loup_echo_envers"] = "Reflet de loup",
            ["ours_reflet"] = "Ombre d'ours",
            ["loup_echo_reflet_gardien"] = "Reflet du Gardien",
            ["loup_echo_reflet_gardien_brise"] = "Reflet du Gardien brisé",
            // V2.52a : les reflets des douze lieux de l'Envers et leurs chefs.
            ["chien_reflet"] = "Chien de cendre",
            ["sanglier_reflet"] = "Reflet de sanglier",
            ["garde_reflet"] = "Garde renversé",
            ["bandit_reflet"] = "Bandit renversé",
            ["mineur_reflet"] = "Mineur renversé",
            ["vendangeur_reflet"] = "Vendangeur renversé",
            ["garde_reflet_lune"] = "Reflet de la lune rouge",   // V3.24.7 : les reflets de la Nuit Rouge, sur les routes des Vallons
            ["archer_reflet"] = "Archer renversé",
            ["moine_reflet"] = "Moine renversé",
            ["ours_reflet_brunot"] = "Ombre du vieux Brunot",
            ["ours_reflet_brunot_dechaine"] = "Ombre du vieux Brunot déchaînée",
            ["bandit_reflet_machefer"] = "Reflet de Mâchefer",
            ["bandit_reflet_machefer_furieux"] = "Reflet de Mâchefer furieux",
            ["moine_reflet_abbe"] = "L'abbé renversé",
            ["moine_reflet_abbe_courrouce"] = "L'abbé renversé courroucé",
            ["moine_reflet_abbe_dechire"] = "L'abbé renversé déchiré",
            ["ours_galerie"] = "Ours cristallisé",
            // Décision de Damien du 26 novembre 2026 : créatures de cristal nouvelles.
            ["araignee_cristal_galerie"] = "Araignée de cristal",
            ["araignee_cristal_salle"] = "Araignée de cristal",
            ["golem_cristal_salle"] = "Golem de cristal",
            ["ours_cristal_eclats"] = "Ours des éclats",
            ["ours_cristal_eclats_herisse"] = "Ours des éclats hérissé",
            ["loup_echo_veilleur_eclats"] = "Veilleur des éclats",
            ["loup_echo_veilleur_eclats_fele"] = "Veilleur des éclats fêlé",
            ["loup_echo_veilleur_eclats_dechaine"] = "Veilleur des éclats déchaîné",
            // V2.49.1 (décision de Damien du 23 novembre 2026) : les rats des égouts, petits et en groupe, et les rats géants.
            ["rat_egout"] = "Rat des égouts",
            ["rat_geant_egout"] = "Rat géant",
            // V2.50.1 : les grottes noyées du lac (pilleurs d'épaves et loups-échos noyés) et leurs chefs.
            ["bandit_noyees"] = "Pilleur d'épaves",
            ["bandit_arc_noyees"] = "Archer des pilleurs d'épaves",
            ["bandit_chef_noyees"] = "Capitaine des pilleurs",
            ["bandit_chef_noyees_accule"] = "Capitaine acculé",
            ["loup_echo_noyees"] = "Loup-écho noyé",
            ["loup_echo_epave"] = "Écho de l'épave",
            ["loup_echo_epave_dechaine"] = "Écho de l'épave déchaîné",
            // V3.23.26 (décision de Damien du 19 décembre 2026) : les Échos de la brume, un par volume de brume.
            ["loup_echo_brume_lac"] = "Écho de la brume",
            ["loup_echo_brume_vallee"] = "Écho de la brume",
            ["loup_echo_brume_marais"] = "Écho de la brume",
            ["loup_echo_brume_champs"] = "Écho de la brume",
            ["loup_echo_brume_abbaye"] = "Écho de la brume",
            // V3.18 (décision de Damien du 11 décembre 2026) : créatures nouvelles des donjons. Les espèces ont leur nom dans DungeonCreatures ;
            // ici, les noms propres à un lieu et les espèces d'avant posées dans un nouveau lieu.
            ["bandit_brute_mine"] = "Brute des pilleurs",
            ["bandit_brute_egout"] = "Brute des contrebandiers",
            ["bandit_brute_noyees"] = "Brute des pilleurs d'épaves",
            ["molosse_mine"] = "Molosse des pilleurs",
            ["molosse_egout"] = "Molosse des contrebandiers",
            ["molosse_noyees"] = "Molosse des pilleurs d'épaves",
            ["bandit_alchimiste_egout"] = "Alchimiste des contrebandiers",
            ["rat_crypte"] = "Rat des cryptes",
            ["rat_geant_crypte"] = "Rat géant",
            ["moine_echo_chapelle"] = "Moine revenu",
            ["araignee_cristal_grotte"] = "Araignée de cristal",
            ["araignee_cristal_mine"] = "Araignée de cristal",
            // V3.23.16 (essai du 18 décembre 2026 : « ECHO NUIT COL PASSAGE » au-dessus d'un écho, la nuit d'hiver, au col) : un vrai nom pour
            // chaque créature des zones du jeu qui n'en avait pas (le nom était fabriqué de l'identifiant). Les noms d'un seul mot déjà justes
            // (« Loup », « Sanglier », « Cerf », « Ours », « Archer ») sont gardés tels quels.
            ["loup"] = "Loup",
            ["sanglier"] = "Sanglier",
            ["cerf"] = "Cerf",
            ["ours"] = "Ours",
            ["ourse"] = "Ourse",
            ["archer"] = "Archer",
            ["echo_nuit_col_passage"] = "Écho de la nuit du col",
            ["echo_nuit_abbaye"] = "Écho de la nuit de l'abbaye",
            ["echo_nuit_bergers"] = "Écho de la nuit des bergers",
            ["echo_nuit_chute"] = "Écho de la nuit de la chute",
            ["echo_nuit_corrompu"] = "Écho de la nuit corrompu",
            ["echo_nuit_route_est_passage"] = "Écho de la nuit de la route",
            ["echo_abbaye"] = "Écho de l'abbaye",
            ["echo_corrompu"] = "Écho corrompu",
            ["loup_echo"] = "Loup-écho",
            ["loup_echo_grotte"] = "Loup-écho de la grotte",
            ["moine_echo_fantome"] = "Moine fantôme",
            ["archer_tour_fort"] = "Archer de la tour du fort",
            ["bandit_arc_fort"] = "Archer du fort",
            ["bandit_fort"] = "Bandit du fort",
            ["bandit_peage_passage"] = "Bandit du péage",
            ["rodeur_peage_passage"] = "Rôdeur du péage",
            ["cerf_bergers"] = "Cerf des bergers",
            ["sanglier_chute"] = "Sanglier de la chute",
            ["sanglier_vignes"] = "Sanglier des vignes",
            ["loup_col_passage"] = "Loup du col",
            ["loup_crete_bergers"] = "Loup de la crête",
            ["loup_hiver_col_passage"] = "Loup d'hiver du col",
            ["loup_hiver_foret"] = "Loup d'hiver",
            ["loup_marais"] = "Loup des marais",
            ["loup_murmures_passage"] = "Loup des Murmures",
            ["loup_nuit"] = "Loup de nuit",
            ["loup_nuit_foret"] = "Loup de nuit de la forêt",
            ["loup_nuit_marais"] = "Loup de nuit des marais",
            ["loup_nuit_murmures_passage"] = "Loup de nuit des Murmures",
            ["loup_nuit_vignes"] = "Loup de nuit des vignes",
            ["loup_taniere_foret"] = "Loup de la tanière",
            ["ours_foret"] = "Ours de la forêt",
            ["ours_grotte"] = "Ours de la grotte",
            ["ours_gardien_grotte"] = "Gardien de la grotte",
            ["ours_gardien_grotte_furieux"] = "Gardien de la grotte furieux",
            ["vieux_brunot"] = "Le vieux Brunot",
            ["grand_solitaire_calme"] = "Le Grand Solitaire",
            ["grand_solitaire_enrage"] = "Le Grand Solitaire enragé",
            ["grand_solitaire_blesse"] = "Le Grand Solitaire blessé",
        };

        private static readonly Dictionary<string, string> Attacks = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["morsure_de_cendre"] = "Morsure de cendre",   // V2.52a : chiens de cendre de l'Envers
            ["brulure"] = "Brûlure",
            ["coup_bis"] = "Coup",
            ["coup_felant"] = "Coup fêlant",
            ["choeur"] = "Chœur",
            ["eclat"] = "Éclat",
            ["ecrasement"] = "Écrasement",
            ["fleche"] = "Flèche",
            ["onde_du_seuil"] = "Onde du Seuil",
            ["percee"] = "Percée",
            ["ruee"] = "Ruée",
            ["volee"] = "Volée",   // sous-lot V1.6
            ["charge_du_chef"] = "Charge du chef",
            // Relecture indépendante de la PR #252 : les attaques du gardien de la source.
            ["poing_de_pierre"] = "Poing de pierre",
            ["ruee_des_pierres"] = "Ruée des pierres",
            // V2.47 : les mines (relecture indépendante de la PR #250).
            ["pluie_d_eclats"] = "Pluie d'éclats",
            ["eboulement"] = "Éboulement",
            ["coup_de_pic"] = "Coup de pic",
            // V2.48 : les cryptes.
            ["volee_d_ossements"] = "Volée d'ossements",
            ["frappe_d_os"] = "Frappe d'os",
            ["anatheme"] = "Anathème",
            ["cri_des_morts"] = "Cri des morts",
            ["griffe_spectrale"] = "Griffe spectrale",
            ["griffe_d_orage"] = "Griffe d'orage", ["foudre"] = "Foudre", ["eclair"] = "Éclair",   // V3.24.5 : le Fils de l'Orage
            ["glas"] = "Glas",
            ["crosse"] = "Coup de crosse",
            // V2.49.1 : les égouts du Bourg.
            ["coup_de_gaffe"] = "Coup de gaffe",
            ["vague_de_fange"] = "Vague de fange",
            // V2.50.1 : les grottes noyées du lac.
            ["coup_de_harpon"] = "Coup de harpon",
            ["lame_de_fond"] = "Lame de fond",
            // V2.50a : les galeries sous les pierres du Seuil.
            ["lance_d_eclat"] = "Lance d'éclat",
            ["morsure_de_cristal"] = "Morsure de cristal",
            ["poing_de_cristal"] = "Poing de cristal",
            ["eclats_projetes"] = "Éclats projetés",
            ["chant_du_seuil"] = "Chant du Seuil",
            // V3.18 : les attaques des créatures nouvelles des donjons.
            ["morsure_de_chauve_souris"] = "Morsure",
            ["bond_de_salamandre"] = "Bond",
            ["morsure_froide"] = "Morsure froide",
            ["balayage_de_pinces"] = "Balayage de pinces",
            ["flaque_acide"] = "Flaque d'acide",
            ["morsure_de_molosse"] = "Morsure",
            ["ruee_de_molosse"] = "Ruée",
            ["ecrasement_de_brute"] = "Écrasement",
            ["feu_gregeois"] = "Feu grégeois",
            ["etreinte_glacee"] = "Étreinte glacée",
            ["rale_des_noyes"] = "Râle des noyés",
            ["percee_de_pioche"] = "Percée",
            ["poing_de_gisant"] = "Poing de pierre",
            ["fauchage_de_pierre"] = "Fauchage de pierre",
            ["verset_d_anatheme"] = "Verset d'anathème",
            ["glas_du_chapelain"] = "Glas",
            ["griffure_de_rampant"] = "Griffure",
            ["pelletee_de_terre"] = "Pelletée de terre",
            ["etincelle"] = "Étincelle",
            ["dard_d_eclat"] = "Dard d'éclat",
            ["rayon_d_eclat"] = "Rayon d'éclat",
            ["laceration"] = "Lacération",
            ["bond_de_l_envers"] = "Bond de l'Envers",
            ["taille_de_l_eveille"] = "Taille",
            ["onde_brisee"] = "Onde brisée",
            ["percee_de_l_eveille"] = "Percée",
        };

        /// <summary>Nom à montrer pour le combattant <paramref name="id"/> (vide pour un identifiant vide).</summary>
        public static string Of(string id) => RareLooks.Of(id) is RareLook rare ? rare.Name : Show(id, Combatants, true);   // V3.22 : rares nommées, arène

        /// <summary>Nom à montrer pour l'attaque annoncée <paramref name="id"/> (« Coup » pour un identifiant vide).</summary>
        public static string Attack(string id)
        {
            string name = Show(id, Attacks);
            return name.Length == 0 ? "Coup" : name;
        }

        /// <summary>
        /// V3.23.16 (essai du 18 décembre 2026 : « ECHO NUIT COL PASSAGE » au-dessus d'un écho de la nuit, au col) : vrai si le nom de
        /// <paramref name="id"/> vient d'une table (rare nommée, nom propre, espèce des donjons), faux s'il est fabriqué de l'identifiant
        /// (« echo_nuit_col_passage1 » → « Echo nuit col passage »). Les tests le demandent pour chaque ennemi d'une zone du jeu.
        /// </summary>
        public static bool IsNamed(string id) => RareLooks.Of(id) != null || Resolve(id, Combatants, true).Named;

        private static string Show(string id, Dictionary<string, string> known, bool creature = false) => Resolve(id, known, creature).Name;

        private static (string Name, bool Named) Resolve(string id, Dictionary<string, string> known, bool creature)
        {
            string key = (id ?? string.Empty).Trim().ToLowerInvariant();
            if (key.Length == 0) return (string.Empty, false);
            // Vie suivante : « sanglier2_v3 » → « sanglier2 ».
            int life = key.LastIndexOf("_v", StringComparison.Ordinal);
            if (life > 0 && key.Substring(life + 2).Length > 0 && key.Substring(life + 2).All(char.IsDigit)) key = key.Substring(0, life);
            if (known.TryGetValue(key, out string name)) return (name, true);
            // Numéro ou lettre d'exemplaire : « loup1 », « geant2 », « loup_a », « pillard_b », « coup_2 ».
            key = key.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9').TrimEnd('_');
            int part = key.LastIndexOf('_');
            if (part > 0 && key.Length - part == 2) key = key.Substring(0, part);
            if (known.TryGetValue(key, out name)) return (name, true);
            // V3.18 : une espèce nouvelle des donjons sans nom propre à son lieu (« chauve_souris_grotte2 » → « Chauve-souris des cavernes »).
            if (creature && DungeonCreatures.SpeciesOf(id) is DungeonSpecies dungeon) return (dungeon.Name, true);
            string words = key.Replace('_', ' ').Trim();
            return (words.Length == 0 ? id ?? string.Empty : char.ToUpperInvariant(words[0]) + words.Substring(1), false);
        }
    }
}
