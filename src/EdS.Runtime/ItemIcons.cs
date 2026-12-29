using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Runtime
{
    /// <summary>
    /// Sous-lot V2.11 (achat de Damien du 8 novembre 2026 : « 6200 Fantasy RPG Icons Pack » de CraftPix, licence de l'Asset Store) : icône peinte
    /// du pack pour un objet de l'inventaire et des boutiques, d'après son identifiant. Le pack est importé par Damien dans <c>Assets</c> (jamais
    /// dans le dépôt : sa licence ne le permet pas) ; son dossier n'est pas supposé : il est reconnu par son nom (« Fantasy RPG Icons »,
    /// « CraftPix »). Correspondance : une table pour les objets importants, puis des règles de nom (mots français de l'identifiant → mots
    /// anglais des fichiers et dossiers du pack), puis rien : l'icône actuelle du jeu reste. Affichage seulement.
    /// </summary>
    public static class ItemIcons
    {
        /// <summary>Nom du manifeste des licences de l'Asset Store, écrit hors du dépôt par la préparation (dans <c>Assets/Style/Generated</c>).</summary>
        public const string LicenseManifest = EssaiManifest.Root + "/Generated/LICENCES_ASSET_STORE.md";

        /// <summary>Le fichier vient-il du pack d'icônes de CraftPix ? (un dossier du chemin, réduit, le nomme)</summary>
        public static bool IsPackPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string[] parts = path.Replace('\\', '/').Split('/');
            for (int i = 0; i < parts.Length - 1; i++)
            {
                string k = StyleRules.Key(parts[i]);
                if (k.Contains("fantasyrpgicons") || k.Contains("craftpix") || k.Contains("6200fantasy") || k.Contains("fantasyicons")) return true;
            }
            return false;
        }

        /// <summary>Le fichier est-il une image d'icône (PNG, TGA, PSD) du pack ?</summary>
        public static bool IsIcon(string path) =>
            IsPackPath(path) && (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".tga", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".psd", StringComparison.OrdinalIgnoreCase));

        /// <summary>Table des objets importants (identifiant → mots cherchés, le meilleur d'abord) : armes du Seuil, quête, Croc-Gris.</summary>
        private static readonly Dictionary<string, string[]> Explicit = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["item.lame_du_seuil"] = new[] { "magicsword", "crystalsword", "sword" },
            ["item.collier_de_croc_gris"] = new[] { "fang", "tooth", "necklace", "amulet" },
            ["item.croc_de_croc_gris"] = new[] { "fang", "tooth", "claw" },
            ["item.eclat_de_seuil"] = new[] { "crystal", "shard", "gem" },
            ["item.eclat_du_seuil_endormi"] = new[] { "crystal", "shard", "gem" },
            ["item.poussiere_d_echo"] = new[] { "dust", "powder", "sand", "crystal" },
            ["item.talisman_du_seuil"] = new[] { "talisman", "amulet", "necklace" },
            ["item.coeur_de_cristal_du_seuil"] = new[] { "amulet", "crystal", "necklace" },   // V2.47.1 : la récompense du fond de la mine
            ["item.sceau_de_l_abbe"] = new[] { "ring", "seal", "signet" },   // V2.48.1 : la récompense du tombeau de l'abbé
            ["item.anneau_du_sacristain"] = new[] { "ring", "band" },   // V2.48.1 : la crypte secrète de la chapelle
            ["item.manteau_du_passeur"] = new[] { "cloak", "cape", "mantle" },   // V2.49.1 : le passeur des contrebandiers (égouts du Bourg)
            ["item.aile_de_chauve_souris"] = new[] { "wing", "feather", "leather" },   // V3.18 : matériaux des créatures des donjons
            ["item.pince_de_crabe"] = new[] { "claw", "shell", "fang" },
            ["item.glande_de_crapaud"] = new[] { "potion", "vial", "slime", "poison" },
            ["item.anneau_perdu_des_egouts"] = new[] { "ring", "band" },   // V2.49.1 (décision de Damien du 23 novembre 2026) : butin rare des rats géants
            ["item.coquille_de_souffle"] = new[] { "shell", "conch", "pearl" },   // V2.50.1 : souffle de la plongée (grottes noyées du lac)
            ["item.amulette_des_noyes"] = new[] { "amulet", "necklace", "pendant" },   // V2.50.1 : l'écho de l'épave (grottes noyées du lac)
            ["item.ecorce_du_millenaire"] = new[] { "cloak", "cape", "mantle" },   // V2.52a : l'Ombre du vieux Brunot (Envers de la forêt)
            ["item.chevaliere_de_machefer"] = new[] { "ring", "signet" },   // V2.52a : le Reflet de Mâchefer (Envers du fort)
            ["item.chapelet_renverse"] = new[] { "amulet", "rosary", "necklace" },   // V2.52a : l'abbé renversé (Envers de l'abbaye)
            ["item.larme_du_seuil"] = new[] { "crystal", "tear", "gem" },   // V2.50a : le veilleur des éclats (galeries sous les pierres du Seuil)
            // V3.23.27 : butins et récoltes des dessous (mine, grottes noyées), plats des quatre saisons.
            ["item.epieu_de_batelier"] = new[] { "spear", "lance", "polearm" },
            ["item.couteau_de_corde"] = new[] { "knife", "dagger" },
            ["item.gilet_de_rive"] = new[] { "vest", "tunic", "armor" },
            ["item.nasse_miniature"] = new[] { "basket", "trap", "net" },
            ["item.epieu_des_passeurs"] = new[] { "spear", "lance", "polearm" },
            ["item.couteau_des_passeurs"] = new[] { "knife", "dagger" },
            ["item.cape_de_passeur"] = new[] { "cloak", "cape", "mantle" },
            ["item.roue_de_jauge"] = new[] { "wheel", "gear", "cog" },
            ["item.lance_ecluse"] = new[] { "spear", "lance", "polearm" },
            ["item.dague_de_rive"] = new[] { "dagger", "knife" },
            ["item.manteau_de_jauge"] = new[] { "cloak", "cape", "mantle" },
            ["item.moulage_de_la_pince_de_broie_ecluse"] = new[] { "claw", "pincer", "shell" },
            ["item.lance_contre_courant"] = new[] { "spear", "lance", "polearm" },
            ["item.dague_contre_courant"] = new[] { "dagger", "knife" },
            ["item.harnois_de_reflux"] = new[] { "platearmor", "armor", "chest" },
            ["item.manteau_du_coeur_lac"] = new[] { "cloak", "cape", "mantle" },
            ["item.avale_maree_sculpte"] = new[] { "statue", "idol", "figurine" },
            ["item.lance_de_la_rive_retrouvee"] = new[] { "spear", "lance", "polearm" },
            ["item.dague_de_la_rive_retrouvee"] = new[] { "dagger", "knife" },
            ["item.armure_de_la_rive_retrouvee"] = new[] { "platearmor", "armor", "chest" },
            ["item.manteau_du_gardien_aux_trois_souffles"] = new[] { "cloak", "cape", "mantle" },
            ["item.double_coquille_de_nacre_muette"] = new[] { "shell", "pearl", "clam" },
            ["item.champignon_souterrain"] = new[] { "mushroom", "fungus" },
            ["item.cristal_de_roche"] = new[] { "crystal", "gem", "quartz" },
            ["item.cresson_des_suintements"] = new[] { "herb", "leaf", "plant" },
            ["item.cresson_des_sources"] = new[] { "herb", "leaf", "plant" },
            ["item.lamelle_d_eclat"] = new[] { "crystal", "shard", "gem" },
            ["item.bouillon_des_sources"] = new[] { "soup", "bowl", "stew" },
            ["item.galette_des_moissons"] = new[] { "pancake", "bread", "cake" },
            ["item.galette_des_lanternes"] = new[] { "pancake", "cake", "bread" },   // V3.24.6 : la boulangerie (commande de la Nuit des Lanternes)
            ["item.piece_montee"] = new[] { "cake", "pastry", "dessert" },   // V3.24.6 : la pièce montée d'un mariage (pas une pièce de monnaie)
            ["item.fer_a_cheval"] = new[] { "horseshoe", "iron", "ingot" },   // V3.24.6b : la forge-armurerie (fers, outils, pièces d'armure)
            ["item.pointes_de_fleche"] = new[] { "arrowhead", "arrow", "arrows" },
            ["item.anneaux_de_maille"] = new[] { "chainmail", "chain", "mail" },
            ["item.serpe"] = new[] { "sickle", "scythe", "knife" },
            ["item.tisane_de_sauge"] = new[] { "tea", "cup", "herb" },   // V3.24.6b : l'officine (tisanes, fébrifuges, onguents)
            ["item.febrifuge_de_lune"] = new[] { "bluepotion", "potion", "vial" },
            ["item.onguent_des_simples"] = new[] { "jar", "ointment", "herb" },
            ["item.ecuelle_de_bois"] = new[] { "bowl", "plate", "wood" },   // V3.24.6c : la menuiserie (écuelles, caisses, jouets, roues)
            ["item.caisse_de_marche"] = new[] { "crate", "box", "chest" },
            ["item.cheval_de_bois"] = new[] { "toy", "horse", "wood" },
            ["item.roue_de_charrette"] = new[] { "wheel", "cart", "wood" },
            ["item.mortier_de_pierre"] = new[] { "mortar", "bowl", "stone" },   // V3.24.6c : l'atelier de lapidaire (pierres, bijoux, runes)
            ["item.dalle_gravee"] = new[] { "tablet", "slab", "stone" },
            ["item.pendentif_de_cristal"] = new[] { "pendant", "necklace", "crystal" },
            ["item.rune_porte_bonheur"] = new[] { "rune", "runestone", "stone" },
            ["item.alliance_au_cristal"] = new[] { "ring", "band" },
            ["item.poisson_fume"] = new[] { "fish", "cookedfish", "food" },   // V3.24.6d : la poissonnerie et le comptoir de minerai
            ["item.panier_de_la_criee"] = new[] { "fish", "basket", "food" },
            ["item.lingot_de_fer"] = new[] { "ironingot", "ingot", "bar" },
            ["item.lingot_de_cuivre"] = new[] { "copperingot", "ingot", "bar" },
            ["item.lingot_d_argent"] = new[] { "silveringot", "ingot", "bar" },
            ["item.meuble_enseigne_du_maitre"] = new[] { "sign", "banner", "shield" },   // V3.24.6d : le trophée du maître artisan
            ["item.poelee_du_sous_bois"] = new[] { "mushroom", "stew", "food" },
            ["item.marmite_du_pecheur"] = new[] { "stew", "pot", "fish" },
            ["item.potion_de_soin"] = new[] { "healthpotion", "redpotion", "potion" },
            // Fusion de V2.10 (récompenses uniques des concours du marché) avec V2.11.
            ["item.tablier_de_maitre"] = new[] { "apron", "belt" },
            ["item.arc_de_concours"] = new[] { "longbow", "bow" },
            ["item.livre_de_contes"] = new[] { "storybook", "book", "tome" },
            ["item.remede_de_l_aube"] = new[] { "elixir", "potion", "flask" },
            ["item.herbe_de_l_aube"] = new[] { "herb", "flower", "plant", "leaf" },
            ["item.minerai_de_fer"] = new[] { "ironore", "ore", "iron", "stone" },
            ["item.bois"] = new[] { "log", "wood", "timber" },   // V2.43.2a : bois et pierre
            ["item.planche"] = new[] { "plank", "board", "wood" },
            ["item.pierre"] = new[] { "stone", "rock" },
            ["item.pierre_taillee"] = new[] { "brick", "block", "stone" },
            // V2.53.2 : les meubles de la maison du joueur.
            ["item.meuble_lit"] = new[] { "bed" },
            ["item.meuble_coffre"] = new[] { "chest", "box" },
            ["item.meuble_table"] = new[] { "table" },
            ["item.meuble_banc"] = new[] { "bench" },
            ["item.meuble_banc_des_noces"] = new[] { "bench" },   // V3.25.6
            ["item.meuble_chaise"] = new[] { "chair", "stool" },
            ["item.meuble_cadre_des_vallons"] = new[] { "frame", "picture", "painting" },   // V3.24.9 : le cadre de l'album complet
            ["item.meuble_armoire"] = new[] { "wardrobe", "cabinet" },
            ["item.meuble_etagere"] = new[] { "shelf" },
            ["item.meuble_etabli"] = new[] { "workbench", "anvil", "hammer" },
            ["item.meuble_foyer"] = new[] { "fireplace", "fire", "cauldron" },
            ["item.meuble_banc_de_pierre"] = new[] { "bench", "stone" },
            ["item.peau_de_loup"] = new[] { "wolfskin", "fur", "hide", "leather", "skin" },
            ["item.miche_du_matin"] = new[] { "bread", "loaf", "bun" },
            ["item.chat_de_rosalie"] = new[] { "cat" },
            ["item.cor_de_la_tour"] = new[] { "horn" },
            ["item.sifflet_du_cerf_d_aube"] = new[] { "whistle", "horn" },   // V3.24.1 : le sifflet de la salle des sept couronnes
            ["item.oeil_de_verre"] = new[] { "eye", "orb", "glass" },
            ["item.pierre_a_aiguiser"] = new[] { "whetstone", "stone" },
            // V3.20 (forge poussée) : pierres à sertir, runes, matériaux de la forge, quête et arme légendaire.
            ["item.grenat_brut"] = new[] { "ruby", "redgem", "gem" },
            ["item.grenat_taille"] = new[] { "ruby", "redgem", "gem" },
            ["item.jaspe_brut"] = new[] { "garnet", "bloodstone", "gem" },
            ["item.jaspe_taille"] = new[] { "garnet", "bloodstone", "gem" },
            ["item.hematite_brute"] = new[] { "onyx", "blackgem", "gem" },
            ["item.hematite_taillee"] = new[] { "onyx", "blackgem", "gem" },
            ["item.saphir_du_lac_brut"] = new[] { "sapphire", "bluegem", "gem" },
            ["item.saphir_du_lac_taille"] = new[] { "sapphire", "bluegem", "gem" },
            ["item.ambre_brut"] = new[] { "amber", "topaz", "gem" },
            ["item.ambre_taille"] = new[] { "amber", "topaz", "gem" },
            ["item.perle_de_brume"] = new[] { "pearl", "gem" },
            ["item.perle_de_brume_polie"] = new[] { "pearl", "gem" },
            ["item.rune_d_aube"] = new[] { "rune", "runestone", "stone" },
            ["item.rune_du_rempart"] = new[] { "rune", "runestone", "stone" },
            ["item.rune_de_seve"] = new[] { "rune", "runestone", "stone" },
            ["item.rune_du_souffle"] = new[] { "rune", "runestone", "stone" },
            ["item.rune_du_marteau"] = new[] { "rune", "runestone", "stone" },
            ["item.rune_d_echo"] = new[] { "rune", "runestone", "stone" },
            ["item.rune_de_braise"] = new[] { "rune", "runestone", "stone" },
            ["item.flux_de_forge"] = new[] { "powder", "sand", "dust" },
            ["item.acier_d_aube"] = new[] { "ingot", "bar", "metal" },
            ["item.braise_du_seuil"] = new[] { "ember", "fire", "crystal" },
            ["item.fragment_du_serment"] = new[] { "brokensword", "blade", "shard" },
            ["item.veille_aube"] = new[] { "legendarysword", "magicsword", "sword" },
            ["item.epee_de_bois_du_prince"] = new[] { "woodensword", "sword", "toy" },   // V3.24.8 : l'épée de bois que Galeran avait taillée pour le prince
            // V3.19 : cartes au trésor et récompenses de l'exploration récompensée.
            ["item.carte_du_vieux_saule"] = new[] { "treasuremap", "map", "scroll", "parchment" },
            ["item.carte_des_contrebandiers"] = new[] { "treasuremap", "map", "scroll", "parchment" },
            ["item.carte_du_moine"] = new[] { "treasuremap", "map", "scroll", "parchment" },
            ["item.carte_de_la_vigne"] = new[] { "treasuremap", "map", "scroll", "parchment" },
            ["item.carte_du_pecheur"] = new[] { "treasuremap", "map", "scroll", "parchment" },
            ["item.carte_renversee"] = new[] { "treasuremap", "map", "scroll", "parchment" },
            ["item.boussole_des_seuillards"] = new[] { "compass", "astrolabe", "amulet" },
            ["item.bague_du_pisteur"] = new[] { "ring", "band" },
            ["item.cape_du_cartographe"] = new[] { "cloak", "cape", "mantle" },
            ["item.collier_des_sept_couronnes"] = new[] { "necklace", "amulet", "crown" },
        };

        /// <summary>
        /// V2.99 (défaut 26 de l'essai du 3 décembre 2026 : la « Pomme du verger » montrait un durian) : objets dont l'image du pack est connue par
        /// son nom de fichier (sans extension), quand les noms du pack ne disent pas le fruit (« Fruit_Icon_NoBG_01 » : la pomme rouge). Essayé
        /// avant les mots cherchés ; la version avec fond (« Fruit_Icon_01 ») sert si la version sans fond manque.
        /// </summary>
        private static readonly Dictionary<string, string[]> ExactFiles = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["item.pomme_du_verger"] = new[] { "Fruit_Icon_NoBG_01", "Fruit_Icon_01" },
        };

        /// <summary>Règles de nom : début d'un mot français de l'identifiant → mots anglais cherchés (le meilleur d'abord).</summary>
        private static readonly (string French, string[] English)[] Rules =
        {
            ("epee", new[] { "sword" }), ("lame", new[] { "blade", "sword" }), ("hachette", new[] { "hatchet", "axe" }), ("hache", new[] { "axe" }),
            ("masse", new[] { "mace" }), ("fleau", new[] { "flail", "mace" }), ("marteau", new[] { "hammer" }), ("pioche", new[] { "pickaxe", "pick" }),
            ("faucille", new[] { "sickle", "scythe" }), ("ecu", new[] { "shield" }), ("targe", new[] { "buckler", "shield" }), ("rondache", new[] { "buckler", "roundshield", "shield" }),
            ("pavois", new[] { "towershield", "shield" }), ("bouclier", new[] { "shield" }), ("casque", new[] { "helmet", "helm" }), ("heaume", new[] { "helm", "helmet" }),
            ("coiffe", new[] { "hood", "cap", "helmet" }), ("chapeau", new[] { "hat" }), ("epaulieres", new[] { "shoulder", "pauldron" }), ("spalieres", new[] { "pauldron", "shoulder" }),
            ("mantelet", new[] { "mantle", "shoulder", "cape" }), ("cape", new[] { "cape", "cloak" }), ("gambison", new[] { "gambeson", "tunic", "armor" }),
            ("cotte", new[] { "chainmail", "mail", "armor" }), ("brigandine", new[] { "brigandine", "armor" }), ("cuirasse", new[] { "cuirass", "breastplate", "armor" }),
            ("plastron", new[] { "breastplate", "chest", "armor" }), ("brassards", new[] { "bracer", "bracers" }), ("gantelets", new[] { "gauntlet", "glove" }),
            ("gants", new[] { "glove", "gloves" }), ("ceinturon", new[] { "belt" }), ("ceinture", new[] { "belt" }), ("braies", new[] { "pants", "trousers", "legs" }),
            ("jambieres", new[] { "greaves", "leggings", "pants" }), ("cuissards", new[] { "cuisses", "leggings", "pants" }), ("bottes", new[] { "boots", "boot" }),
            ("solerets", new[] { "sabatons", "boots" }), ("amulette", new[] { "amulet", "necklace" }), ("pendentif", new[] { "pendant", "necklace", "amulet" }),
            ("medaillon", new[] { "medallion", "amulet" }), ("chapelet", new[] { "rosary", "necklace" }), ("collier", new[] { "necklace", "amulet" }),
            ("anneau", new[] { "ring" }), ("chevaliere", new[] { "signet", "ring" }), ("relique", new[] { "relic", "artifact" }), ("talisman", new[] { "talisman", "amulet" }),
            ("dent", new[] { "tooth", "fang" }), ("croc", new[] { "fang", "tooth" }), ("griffe", new[] { "claw" }), ("defense", new[] { "tusk", "horn" }),
            ("pierre", new[] { "stone", "rock", "gem" }), ("eclat", new[] { "shard", "crystal" }), ("peau", new[] { "hide", "fur", "leather", "skin" }),
            ("fleche", new[] { "arrow" }), ("minerai", new[] { "ore" }), ("herbe", new[] { "herb", "plant" }), ("ferrure", new[] { "iron", "metal", "nail" }),
            ("potion", new[] { "potion" }), ("elixir", new[] { "elixir", "potion" }), ("remede", new[] { "remedy", "potion" }), ("huile", new[] { "oil", "flask" }),
            ("miche", new[] { "bread" }),
            // Sous-lot V2.14 : boutiques et marché.
            ("pain", new[] { "bread", "loaf" }), ("croissant", new[] { "croissant", "bread" }), ("brioche", new[] { "brioche", "bread" }),
            ("chausson", new[] { "pastry", "pie", "bread" }), ("ragout", new[] { "stew", "soup", "food" }), ("cidre", new[] { "cider", "drink", "bottle" }),
            ("fromage", new[] { "cheese" }), ("miel", new[] { "honey", "jar" }), ("orange", new[] { "orange", "fruit" }), ("tomate", new[] { "tomato", "vegetable" }),
            ("pasteque", new[] { "watermelon", "melon", "fruit" }), ("citrouille", new[] { "pumpkin", "vegetable" }), ("epices", new[] { "spice", "herb", "powder" }),
            ("bobine", new[] { "thread", "spool", "yarn" }), ("pommes", new[] { "apple" }), ("lettre", new[] { "letter", "scroll" }), ("registre", new[] { "book", "ledger" }),
            ("carnet", new[] { "notebook", "book" }), ("sac", new[] { "bag", "sack" }), ("bourse", new[] { "pouch", "purse", "bag" }), ("corde", new[] { "rope" }),
            ("seau", new[] { "bucket" }), ("cor", new[] { "horn" }), ("poussiere", new[] { "dust", "powder" }),
            // Pêche et carnet : les poissons.
            ("gardon", new[] { "fish" }), ("perche", new[] { "fish", "perch" }), ("truite", new[] { "fish", "trout" }), ("brochet", new[] { "fish", "pike" }),
            ("carpe", new[] { "fish", "carp" }), ("lotte", new[] { "fish" }), ("omble", new[] { "fish", "trout" }),   // V3.23 : sous la glace
            ("piece", new[] { "coin", "gold" }),   // V3.23 : la pièce d'Ambre de Mâchefer
            // Pêche et carnet : les appâts (décision de Damien du 15 novembre 2026).
            ("ver", new[] { "worm", "bait" }), ("mouche", new[] { "fly", "insect", "bait" }),
            // Saisons : récoltes de saison (herbes rares du printemps, champignons de l'automne).
            ("primevere", new[] { "flower", "herb", "plant" }), ("sauge", new[] { "herb", "plant", "leaf" }), ("cepe", new[] { "mushroom" }),
            ("trompette", new[] { "mushroom" }), ("raisin", new[] { "grape", "fruit" }),   // V2.44.2 : vendanges
            // Grand Solitaire : butin du boss du monde (trophée, mantelet, appel de la monture).
            ("trophee", new[] { "trophy", "plaque" }), ("mantelet", new[] { "cloak", "cape", "mantle" }), ("appel", new[] { "horn", "whistle" }),
            // V3.17 : livres à lire et sacs.
            ("livre", new[] { "book", "tome" }), ("besace", new[] { "bag", "satchel", "sack" }),
            // Cuisine et boulangerie : ingrédients, pâtisseries et plats.
            ("farine", new[] { "flour", "sack", "powder" }), ("levain", new[] { "dough", "jar" }), ("beurre", new[] { "butter" }),
            ("oeufs", new[] { "egg" }), ("lait", new[] { "milk", "bottle" }), ("sucre", new[] { "sugar", "powder" }), ("pomme", new[] { "apple", "fruit" }),
            ("pate", new[] { "dough", "pastry" }), ("tarte", new[] { "pie", "tart", "pastry" }), ("couronne", new[] { "cake", "pastry" }),
            ("friture", new[] { "fish", "food" }), ("quenelles", new[] { "food", "fish" }), ("matelote", new[] { "stew", "fish", "food" }),
            // 16 novembre 2026 : la fouace des Semailles (concours de printemps) et le jeu de cartes rare des Trois Feux.
            ("fouace", new[] { "bread", "cake", "pastry" }), ("jeu", new[] { "cards", "card", "deck" }),
        };

        /// <summary>Mots anglais cherchés pour l'objet <paramref name="itemId"/> (« item.epee_de_garde » → sword), le meilleur d'abord ; vide sinon.</summary>
        public static IReadOnlyList<string> Keywords(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return Array.Empty<string>();
            // Pâtisseries de Firmin (19 novembre 2026) : l'icône peinte du dossier de Damien passe devant le pack (aucun mot cherché).
            if (FirminPastries.HasOwnIcon(itemId)) return Array.Empty<string>();
            var words = new List<string>();
            if (Explicit.TryGetValue(itemId, out string[]? table)) words.AddRange(table);
            string id = itemId.StartsWith("item.", StringComparison.Ordinal) ? itemId.Substring(5) : itemId;
            // Le premier mot qui a une règle décide (« epee_du_capitaine » : épée ; « peau_d_ours » : peau).
            foreach (string part in id.Split('_', '.', '-'))
            {
                if (part.Length < 2) continue;
                (string French, string[] English) rule = Rules.FirstOrDefault(r => part == r.French || (r.French.Length >= 4 && part.StartsWith(r.French, StringComparison.Ordinal)));
                if (rule.English == null) continue;
                foreach (string w in rule.English)
                    if (!words.Contains(w)) words.Add(w);
                break;
            }
            return words;
        }

        /// <summary>Mots d'un chemin (dossiers et nom du fichier, coupés aux signes et aux majuscules, réduits).</summary>
        public static IReadOnlyList<string> PathWords(string path)
        {
            var words = new List<string>();
            foreach (string part in (path ?? string.Empty).Replace('\\', '/').Split('/'))
            {
                string p = part;
                int dot = p.LastIndexOf('.');
                if (dot > 0) p = p.Substring(0, dot);
                var current = new System.Text.StringBuilder();
                for (int i = 0; i < p.Length; i++)
                {
                    char c = p[i];
                    bool cut = !char.IsLetter(c) || (char.IsUpper(c) && i > 0 && char.IsLower(p[i - 1]));
                    if (cut && current.Length > 0)
                    {
                        words.Add(current.ToString());
                        current.Clear();
                    }
                    if (char.IsLetter(c)) current.Append(char.ToLowerInvariant(c));
                }
                if (current.Length > 0) words.Add(current.ToString());
                // Le nom entier réduit aussi (« HealthPotion » → healthpotion).
                string whole = StyleRules.Key(p);
                if (whole.Length > 0 && !words.Contains(whole)) words.Add(whole);
            }
            return words;
        }

        /// <summary>
        /// Icône du pack pour l'objet <paramref name="itemId"/> parmi <paramref name="icons"/> : pour le premier mot cherché qui en trouve, une
        /// des icônes dont un mot du chemin le vaut (<see cref="Matches"/>) (le nom du fichier d'abord, puis ses dossiers), choisie de façon stable d'après
        /// l'identifiant (six épées n'ont pas toutes la même) ; null : l'icône actuelle du jeu reste.
        /// </summary>
        public static string? Pick(string itemId, IEnumerable<string> icons)
        {
            // Sous-lot V2.12 : le vrai chemin du pack est « Assets/Fantasy RPG Icons Pack/Asset/<Catégorie> Icons/{Background,No Background}/… » :
            // la version sans fond d'abord (une même image n'est jamais comptée deux fois).
            if (FirminPastries.HasOwnIcon(itemId)) return null;   // pâtisseries de Firmin : leur icône peinte reste
            List<string> pack = AssetStore.PreferNoBackground((icons ?? Array.Empty<string>()).Where(p => p != null && IsIcon(p))).ToList();
            if (pack.Count == 0) return null;
            if (ExactFiles.TryGetValue(itemId, out string[]? files))
                foreach (string file in files)
                    if (pack.FirstOrDefault(p => string.Equals(BareName(p), file, StringComparison.OrdinalIgnoreCase)) is string exact) return exact;
            var words = pack.Select(p => (Path: p, File: PathWords(EssaiManifest.FileName(p)), All: PathWords(p))).ToList();
            foreach (string wanted in Keywords(itemId))
            {
                List<string> inName = words.Where(w => w.File.Any(x => Matches(x, wanted))).Select(w => w.Path).ToList();
                List<string> found = inName.Count > 0 ? inName : words.Where(w => w.All.Any(x => Matches(x, wanted))).Select(w => w.Path).ToList();
                if (found.Count > 0) return found[StyleRules.Variant(itemId, found.Count)];
            }
            // Sous-lot V2.12 : sinon la catégorie du pack (« Armor Icons ») pour une pièce d'armure, dans le dossier seulement.
            foreach (string category in CategoryWords(itemId))
            {
                List<string> found = words.Where(w => w.All.Any(x => Matches(x, category))).Select(w => w.Path).ToList();
                if (found.Count > 0) return found[StyleRules.Variant(itemId, found.Count)];
            }
            return null;
        }

        /// <summary>Nom du fichier d'un chemin, sans dossier ni extension.</summary>
        private static string BareName(string path)
        {
            string name = EssaiManifest.FileName(path);
            int dot = name.LastIndexOf('.');
            return dot > 0 ? name.Substring(0, dot) : name;
        }

        /// <summary>Débuts de mots français d'une pièce d'armure (repli sur la catégorie « Armor Icons » du pack).</summary>
        private static readonly string[] ArmorWords =
        {
            "casque", "heaume", "coiffe", "epaulieres", "spalieres", "mantelet", "gambison", "cotte", "brigandine", "cuirasse", "plastron", "brassards",
            "gantelets", "gants", "jambieres", "cuissards", "bottes", "solerets", "braies",
        };

        /// <summary>Sous-lot V2.12 : catégories du pack (mots de dossier) essayées en dernier pour <paramref name="itemId"/> ; vide sinon.</summary>
        public static IReadOnlyList<string> CategoryWords(string itemId)
        {
            string id = (itemId ?? string.Empty).StartsWith("item.", StringComparison.Ordinal) ? itemId!.Substring(5) : itemId ?? string.Empty;
            string first = id.Split('_', '.', '-').FirstOrDefault() ?? string.Empty;
            return ArmorWords.Any(w => first.StartsWith(w, StringComparison.Ordinal)) ? new[] { "armor", "armour" } : Array.Empty<string>();
        }

        /// <summary>
        /// Un mot du chemin vaut-il le mot cherché ? Le même, son pluriel (« axes », « boxes »), ou, pour un mot cherché d'au moins cinq lettres,
        /// un mot qui commence par lui (« swordiron ») ; « hat » n'est pas « hatchet », « ring » n'est pas « rings » d'un autre sens que l'anneau.
        /// </summary>
        public static bool Matches(string word, string wanted) =>
            word == wanted || word == wanted + "s" || word == wanted + "es"
            || (wanted.Length >= 5 && word.StartsWith(wanted, StringComparison.Ordinal));

        /// <summary>Correspondance de tous les objets <paramref name="itemIds"/> (ceux qui ont une icône du pack seulement), dans l'ordre donné.</summary>
        public static IReadOnlyList<(string Item, string Icon)> Map(IEnumerable<string> itemIds, IEnumerable<string> icons)
        {
            List<string> pack = AssetStore.PreferNoBackground((icons ?? Array.Empty<string>()).Where(p => p != null && IsIcon(p))).ToList();
            var map = new List<(string, string)>();
            foreach (string id in itemIds ?? Array.Empty<string>())
                if (Pick(id, pack) is string icon) map.Add((id, icon));
            return map;
        }

        /// <summary>Texte du manifeste des licences de l'Asset Store (hors dépôt) : le pack, sa licence, son dossier, où il sert.</summary>
        public static string Manifest(string? packFolder, int mapped, int items) =>
            "# Ressources sous licence de l'Asset Store (hors dépôt)\n\n"
            + "Écrit par « Préparer l'essai de style » (sous-lot V2.11). Ces fichiers ne vont **jamais** dans le dépôt git : la licence standard de "
            + "l'Asset Store permet de les utiliser dans le jeu construit, pas de les redistribuer en source.\n\n"
            + "| Pack | Éditeur | Licence | Dossier | Usage |\n|---|---|---|---|---|\n"
            + "| 6200 Fantasy RPG Icons Pack | CraftPix | licence standard de l'Asset Store (Standard Unity Asset Store EULA) | "
            + (packFolder ?? "non trouvé") + " | icônes de l'inventaire et des boutiques : " + mapped + " objets sur " + items + " |\n";
    }
}
