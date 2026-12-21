using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Runtime
{
    /// <summary>Contexte des touches de l'aventure : ce qui est à l'écran décide de ce que fait une touche.</summary>
    public enum KeyContext
    {
        /// <summary>On marche et l'on combat dans le monde.</summary>
        Exploration = 0,

        /// <summary>Mode décoration de la maison : un meuble suit le pointeur ; les commandes de combat sont suspendues.</summary>
        Decoration = 1,

        /// <summary>Un panneau de l'aventure est ouvert (sac, journal, atelier, carte, compétences, maison…).</summary>
        Panel = 2,

        /// <summary>Un dialogue est ouvert.</summary>
        Dialogue = 3,

        /// <summary>
        /// V3.24.3 (décision de Damien du 19 décembre 2026) : mode photo : caméra libre autour du héros, interface cachée, le monde du solo en
        /// pause comme sous un écran ; les commandes de combat sont suspendues.
        /// </summary>
        Photo = 4,
    }

    /// <summary>
    /// V2.53.3 (décision de Damien du 20 novembre 2026, « une touche, un seul usage », par contexte) : les touches du clavier de l'aventure,
    /// contexte par contexte (noms de <c>KeyCode</c> de Unity). Dans un même contexte, une touche n'a qu'un usage (testé, et chaque touche
    /// de la table est bien lue par le jeu). N est la maison (panneau « Chez soi », ou rentrer chez soi) ; H reste l'aide ; R est l'ultime en
    /// combat et tourne le meuble en mode décoration ; on quitte l'aventure par le menu de la pause.
    /// </summary>
    public static class KeyBindings
    {
        /// <summary>Touche de la maison (panneau « Chez soi », rentrer chez soi), lue par le jeu.</summary>
        public const string HomeKey = "N";

        /// <summary>
        /// V3.23.22 (décision de Damien du 19 décembre 2026, écran « Troupe ») : touche de l'écran Troupe (qui suit le héros), lue par le jeu.
        /// G comme « groupe » : libre dans l'aventure (elle ne sert qu'au combat en réseau à deux, pour changer d'allié suivi).
        /// </summary>
        public const string TroopKey = "G";

        /// <summary>
        /// V3.24.9 (décision de Damien du 19 décembre 2026, onglet « Chronique » du livre) : touche de l'onglet Chronique (la chronique du Bourg),
        /// lue par le jeu (<c>KeyCode.Z</c>). Z : la seule lettre qui ne servait à rien (V et X : le souvenir proposé) ; les touches sont les
        /// places du QWERTY, donc sur un clavier AZERTY c'est la touche marquée W.
        /// </summary>
        public const string ChronicleKey = "Z";

        /// <summary>
        /// V3.24.3 (décision de Damien du 19 décembre 2026) : touche du mode photo (l'ouvrir hors combat, le fermer), lue par le jeu. F12, libre
        /// partout (V et X servent au souvenir proposé) ; au toucher, le bouton « Mode photo » du livre.
        /// </summary>
        public const string PhotoKey = "F12";

        /// <summary>Touche qui tourne le meuble en mode décoration (l'ultime en combat), lue par le jeu.</summary>
        public const string RotateKey = "R";

        /// <summary>
        /// Pagination des listes des panneaux (meubles, coffre, sac) : le début de la page suivante, ou 0 après la dernière (on revient au
        /// début). Rien n'est jamais hors d'atteinte : chaque place d'une liste de <paramref name="count"/> lignes est sur une page.
        /// </summary>
        public static int NextPage(int offset, int count, int pageSize)
        {
            if (pageSize < 1) throw new ArgumentOutOfRangeException(nameof(pageSize));
            int next = offset + pageSize;
            return next >= count || next < 0 ? 0 : next;
        }

        private static readonly (KeyContext Context, string Key, string Use)[] Table =
        {
            // Exploration : déplacement et vue (W A S D en QWERTY, Z Q S D en AZERTY : mêmes touches physiques), combat, écrans.
            (KeyContext.Exploration, "W", "avancer"), (KeyContext.Exploration, "A", "aller à gauche"), (KeyContext.Exploration, "S", "reculer"),
            (KeyContext.Exploration, "D", "aller à droite"), (KeyContext.Exploration, "Q", "tourner la vue à gauche"), (KeyContext.Exploration, "E", "tourner la vue à droite"),
            (KeyContext.Exploration, "Space", "parade"), (KeyContext.Exploration, "LeftControl", "esquive"),
            (KeyContext.Exploration, "Alpha1", "compétence 1"), (KeyContext.Exploration, "Alpha2", "compétence 2"), (KeyContext.Exploration, "Alpha3", "compétence 3"),
            (KeyContext.Exploration, "Alpha4", "compétence 4"), (KeyContext.Exploration, "Alpha5", "compétence 5"), (KeyContext.Exploration, "Alpha6", "compétence 6"),
            (KeyContext.Exploration, RotateKey, "ultime"), (KeyContext.Exploration, "Tab", "cible suivante"),
            (KeyContext.Exploration, "O", "ordres au compagnon"), (KeyContext.Exploration, "Y", "attaque à deux"),
            (KeyContext.Exploration, "F", "agir"), (KeyContext.Exploration, "P", "potion"), (KeyContext.Exploration, "C", "vue derrière soi"),
            (KeyContext.Exploration, "U", "monture"), (KeyContext.Exploration, "I", "personnage"), (KeyContext.Exploration, "J", "journal"),
            (KeyContext.Exploration, "K", "atelier"), (KeyContext.Exploration, "L", "carte"), (KeyContext.Exploration, "B", "compétences"), (KeyContext.Exploration, TroopKey, "troupe"), (KeyContext.Exploration, ChronicleKey, "chronique"),
            (KeyContext.Exploration, "T", "talents"), (KeyContext.Exploration, HomeKey, "maison"), (KeyContext.Exploration, "H", "aide"),
            (KeyContext.Exploration, "M", "carte"), (KeyContext.Exploration, "F10", "jeu en réseau"), (KeyContext.Exploration, "Return", "halte"), (KeyContext.Exploration, "F6", "sauvegarder"),
            (KeyContext.Exploration, "F8", "commandes tactiles"), (KeyContext.Exploration, "Escape", "pause et réglages"),
            (KeyContext.Exploration, PhotoKey, "mode photo"),
            // Mode décoration : le meuble suit le pointeur (clic gauche : poser).
            (KeyContext.Decoration, RotateKey, "tourner le meuble"), (KeyContext.Decoration, "Escape", "annuler la pose"),
            (KeyContext.Decoration, HomeKey, "maison"), (KeyContext.Decoration, "H", "aide"),
            // Panneau ouvert.
            (KeyContext.Panel, "Escape", "fermer"), (KeyContext.Panel, "I", "personnage"), (KeyContext.Panel, "J", "journal"),
            (KeyContext.Panel, "K", "atelier"), (KeyContext.Panel, "L", "carte"), (KeyContext.Panel, "M", "carte"), (KeyContext.Panel, "B", "compétences"), (KeyContext.Panel, TroopKey, "troupe"), (KeyContext.Panel, ChronicleKey, "chronique"), (KeyContext.Panel, HomeKey, "maison"),
            // Dialogue ouvert.
            (KeyContext.Dialogue, "Escape", "fermer le dialogue"),
            // V3.24.3 : mode photo (la souris tourne la vue, la molette règle le champ ; au toucher : glisser, pincer, boutons à l'écran). Noms de
            // KeyCode, donc places du QWERTY comme toute la table (le jeu lit les touches par leur place : Z Q S D et A / E en AZERTY).
            (KeyContext.Photo, "W", "avancer la caméra"), (KeyContext.Photo, "A", "caméra à gauche"), (KeyContext.Photo, "S", "reculer la caméra"),
            (KeyContext.Photo, "D", "caméra à droite"), (KeyContext.Photo, "Q", "descendre la caméra (A en AZERTY)"), (KeyContext.Photo, "E", "monter la caméra"),
            (KeyContext.Photo, "Space", "prendre la photo"), (KeyContext.Photo, "X", "filtre suivant"), (KeyContext.Photo, "F", "profondeur de champ"),
            (KeyContext.Photo, "R", "pose du héros"), (KeyContext.Photo, "C", "revenir derrière le héros"), (KeyContext.Photo, "H", "cacher l'aide"),
            (KeyContext.Photo, PhotoKey, "quitter le mode photo"), (KeyContext.Photo, "Escape", "quitter le mode photo"),
        };

        /// <summary>Les touches du contexte <paramref name="context"/>, avec leur usage, dans l'ordre de la table.</summary>
        public static IReadOnlyList<(string Key, string Use)> In(KeyContext context) =>
            Table.Where(t => t.Context == context).Select(t => (t.Key, t.Use)).ToList();

        /// <summary>Toutes les touches citées (sans doublon).</summary>
        public static IReadOnlyList<string> Keys => Table.Select(t => t.Key).Distinct(StringComparer.Ordinal).ToList();
    }
}
