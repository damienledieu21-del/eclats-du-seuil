using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.22 : rendu d'une créature rare nommée ou d'un combattant de l'arène du camp, sans modèle nouveau (aucune dépense) : le modèle de sa
    /// créature d'origine (le début de son identifiant : « loup_rare_… » est un loup, « ours_mine_rare_… » un ours), une taille et une teinte
    /// propres, et son nom affiché. Affichage seulement : le cœur ne connaît que les identifiants.
    /// </summary>
    public sealed class RareLook
    {
        public RareLook(string prefix, string name, double height, (double R, double G, double B) tint)
        {
            Prefix = prefix;
            Name = name;
            Height = height;
            Tint = tint;
        }

        /// <summary>Début de l'identifiant (le combattant, ses vies suivantes « _v2 »…).</summary>
        public string Prefix { get; }

        public string Name { get; }

        /// <summary>Hauteur (m) d'une bête (loup, sanglier, ours) ; 0 : celle de son modèle (un corps humain).</summary>
        public double Height { get; }

        /// <summary>Teinte multipliée à la couleur de son modèle (1, 1, 1 : aucune).</summary>
        public (double R, double G, double B) Tint { get; }

        public bool Tinted => Tint.R != 1 || Tint.G != 1 || Tint.B != 1;
    }

    public static class RareLooks
    {
        /// <summary>Les seize rares nommées (V3.24.2 : Brisaille) et les champions de l'arène (proposés par Claude, à relire par Damien).</summary>
        public static IReadOnlyList<RareLook> All { get; } = Array.AsReadOnly(new[]
        {
            new RareLook("loup_rare_croc_d_argent", "Croc-d'Argent", 1.3, (0.85, 0.9, 1.05)),
            new RareLook("sanglier_rare_grand_groin", "Grand-Groin", 1.5, (0.75, 0.6, 0.45)),
            new RareLook("ours_rare_mere_ronce", "Mère-Ronce", 2.1, (0.7, 0.75, 0.55)),
            new RareLook("loup_rare_givre_crin", "Givre-Crin", 1.35, (0.85, 0.95, 1.2)),
            new RareLook("bandit_arc_rare_la_couleuvre", "La Couleuvre", 0, (0.75, 1.0, 0.75)),
            new RareLook("sanglier_rare_tranche_vigne", "Tranche-Vigne", 1.4, (0.7, 0.5, 0.65)),
            new RareLook("echo_rare_dame_grise", "La Dame grise", 0, (0.8, 0.8, 0.85)),
            new RareLook("ours_rare_brise_roc", "Brise-Roc", 2.3, (0.6, 0.6, 0.65)),
            new RareLook("loup_rare_l_affame", "L'Affamé", 1.05, (0.8, 0.75, 0.7)),
            new RareLook("rodeur_rare_chat_huant", "Le Chat-Huant", 0, (1.0, 0.95, 0.7)),
            new RareLook("chien_reflet_rare_gueule_de_cendre", "Gueule-de-Cendre", 1.25, (0.55, 0.5, 0.5)),
            new RareLook("garde_reflet_rare_heraut_sans_visage", "Le Héraut sans visage", 0, (0.85, 0.8, 1.0)),
            new RareLook("ours_mine_rare_dent_de_fer", "Dent-de-Fer", 2.2, (0.65, 0.62, 0.6)),
            new RareLook("salamandre_rare_braise_vive", "La Braise-Vive", 0, (1.3, 0.6, 0.4)),
            new RareLook("araignee_cristal_rare_la_tisseuse", "La Tisseuse de verre", 1.0, (0.9, 1.0, 1.2)),
            new RareLook("bandit_epee_rare_brisaille", "Brisaille", 0, (1.1, 0.8, 0.65)),   // V3.24.2 : le lieutenant de Mâchefer
            new RareLook("echo_rare_fils_orage", "Le Fils de l'Orage", 0, (0.85, 0.95, 1.35)),   // V3.24.5 : l'écho que la foudre réveille
            // Arène du camp : les bêtes des cages et les champions nommés.
            new RareLook("bandit_epee_champion_bertrand", "Bertrand le Rouge", 0, (1.15, 0.75, 0.7)),
            new RareLook("bandit_arc_champion_mahaut", "Mahaut l'Écorcheuse", 0, (0.9, 0.85, 1.05)),
            new RareLook("rodeur_champion_tancrede", "Tancrède le Taciturne", 0, (0.75, 0.75, 0.9)),
            new RareLook("bandit_champion_gontran", "Gontran, roi de la Fosse", 0, (1.1, 0.95, 0.65)),
            new RareLook("loup_arene", "Loup de la Fosse", 0, (1, 1, 1)),
            new RareLook("sanglier_arene", "Sanglier de la Fosse", 0, (1, 1, 1)),
            new RareLook("ours_arene", "Ours de la Fosse", 0, (1, 1, 1)),
            new RareLook("bandit_epee_arene", "Bretteur de la Fosse", 0, (1, 1, 1)),
            new RareLook("bandit_arc_arene", "Archer de la Fosse", 0, (1, 1, 1)),
            new RareLook("echo_arene", "Écho des cages", 0, (1, 1, 1)),
            new RareLook("loup_echo_arene", "Loup-écho des cages", 0, (1, 1, 1)),
            new RareLook("rodeur_arene", "Rôdeur de la Fosse", 0, (1, 1, 1)),
        });

        /// <summary>Le rendu de la créature <paramref name="id"/> (vies suivantes comprises), ou null.</summary>
        public static RareLook? Of(string? id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            string key = id!.Trim().ToLowerInvariant();
            int life = key.LastIndexOf("_v", StringComparison.Ordinal);
            if (life > 0 && life + 2 < key.Length && key.Substring(life + 2).All(char.IsDigit)) key = key.Substring(0, life);
            foreach (RareLook r in All) if (key == r.Prefix) return r;
            return null;
        }
    }
}
