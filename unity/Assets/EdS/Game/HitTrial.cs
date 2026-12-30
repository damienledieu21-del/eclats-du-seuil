using System.Collections.Generic;
using System.Globalization;
using System.Text;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.27.0 : juger et régler le ressenti des coups en direct, en mode Jeu dans l'éditeur (menu, console ou réflexion ; sans effet dans le jeu
    /// construit). <c>HitTrial.Play("lourd")</c> montre un coup du héros sur la bête affichée la plus proche, <c>HitTrial.Receive("lourd", "droite")</c>
    /// un coup reçu de ce côté : images et sons seulement, ni dégât, ni vie, ni sauvegarde. <c>HitTrial.Set("pause.lourd", 90)</c> change un nombre
    /// de la table (<see cref="ImpactTable.Names"/>), entendu et vu au coup suivant ; <c>HitTrial.ResetAll()</c> y revient.
    /// </summary>
    public static class HitTrial
    {
        /// <summary>La table du ressenti lue par le jeu.</summary>
        internal static readonly ImpactTable Table = new ImpactTable();

        /// <summary>Un coup demandé : sa sorte, et le côté d'où il vient pour un coup reçu (null : donné par le héros).</summary>
        internal struct Request
        {
            public string Kind, Side;
            public float At;
        }

        internal static readonly List<Request> Pending = new List<Request>();

        /// <summary>Matière imposée aux coups d'essai ; null : celle du corps frappé.</summary>
        internal static ImpactMatter? Matter { get; private set; }

        /// <summary>Les sortes de coups, de la plus légère à la plus forte.</summary>
        public static readonly string[] Kinds = { "leger", "lourd", "critique", "mortel", "bloque", "brise", "parade" };

        /// <summary>Les côtés d'un coup reçu.</summary>
        public static readonly string[] Sides = { "devant", "droite", "derriere", "gauche" };

        private static readonly string[] Matters = { "chair", "os", "pierre", "bois", "metal", "cristal", "echo" };

        /// <summary>Un coup du héros sur la bête la plus proche (mortel : elle encaisse le coup de grâce sans mourir).</summary>
        public static string Play(string kind) => Ask(kind, null, 0f);

        /// <summary>Un coup reçu par le héros, venu de ce côté de l'écran.</summary>
        public static string Receive(string kind, string side) =>
            System.Array.IndexOf(Sides, side) < 0 ? "Côté inconnu : " + string.Join(", ", Sides) : Ask(kind, side, 0f);

        /// <summary>Toutes les sortes, une par seconde : quatre données (de la légère à la mortelle), quatre reçues (de chaque côté), puis gardée, brisée, parée.</summary>
        public static string All()
        {
            float at = 0f;
            for (int i = 0; i < 4; i++) Ask(Kinds[i], null, at++);
            foreach (string side in Sides) Ask("lourd", side, at++);
            for (int i = 4; i < Kinds.Length; i++) Ask(Kinds[i], "devant", at++);
            return Application.isEditor ? "Onze coups, un par seconde." : Reserved;
        }

        /// <summary>Les sept matières, une par seconde, sur la bête la plus proche.</summary>
        public static string AllMatters()
        {
            if (!Application.isEditor) return Reserved;
            for (int i = 0; i < Matters.Length; i++) Pending.Add(new Request { Kind = "lourd:" + Matters[i], At = Time.time + i });
            return "Sept matières, une par seconde.";
        }

        /// <summary>Impose la matière des coups d'essai (« pierre »…) ; vide : celle du corps.</summary>
        public static string Material(string name)
        {
            if (!Application.isEditor) return Reserved;
            int i = System.Array.IndexOf(Matters, name);
            Matter = i >= 0 ? (ImpactMatter)i : (ImpactMatter?)null;
            return i >= 0 ? "Matière : " + name : "Matière du corps frappé. Noms : " + string.Join(", ", Matters);
        }

        public static string Set(string name, double value)
        {
            if (!Application.isEditor) return Reserved;
            return Table.Set(name, value) ? name + " = " + Text(value) : "Nom ou nombre refusé : " + name + ". HitTrial.Names() donne la liste.";
        }

        public static string Reset(string name) => Table.Reset(name) ? name + " : table" : "Nom inconnu : " + name;

        /// <summary>Revient à la table, à la matière du corps, et oublie les coups demandés.</summary>
        public static string ResetAll()
        {
            Table.ResetAll();
            Matter = null;
            Pending.Clear();
            return "Table du jeu.";
        }

        /// <summary>Tous les réglages et leur valeur, un par ligne.</summary>
        public static string Names()
        {
            var text = new StringBuilder("Force des impacts : " + ImpactSetting.Strength + "\n");
            for (int i = 0; i < ImpactTable.Names.Count; i++) text.Append(ImpactTable.Names[i]).Append(" = ").Append(Text(Table[(ImpactValue)i])).Append('\n');
            return text.ToString();
        }

        private const string Reserved = "Réservé à l'éditeur, en mode Jeu.";

        private static string Ask(string kind, string side, float delay)
        {
            if (!Application.isEditor) return Reserved;
            if (System.Array.IndexOf(Kinds, kind) < 0) return "Sorte inconnue : " + string.Join(", ", Kinds);
            Pending.Add(new Request { Kind = kind, Side = side, At = Time.time + delay });
            return side == null ? "Coup " + kind + " sur la bête la plus proche." : "Coup " + kind + " reçu, venu de : " + side + ".";
        }

        /// <summary>
        /// Le coup d'une demande, de <paramref name="hero"/> à <paramref name="beast"/> ou l'inverse ; <paramref name="forward"/> : où regarde la
        /// caméra, au sol. <paramref name="matter"/> : la matière imposée.
        /// </summary>
        internal static Impact Of(Request request, string hero, string beast, Vector3 toBeast, Vector3 forward, out ImpactMatter? matter)
        {
            string kind = request.Kind;
            matter = Matter;
            int cut = kind.IndexOf(':');
            if (cut >= 0)
            {
                matter = (ImpactMatter)System.Array.IndexOf(Matters, kind.Substring(cut + 1));
                kind = kind.Substring(0, cut);
            }
            ImpactGuard guard = kind == "bloque" ? ImpactGuard.Blocked : kind == "parade" ? ImpactGuard.Parried : kind == "brise" ? ImpactGuard.Broken : ImpactGuard.None;
            Vector3 push = toBeast;
            if (request.Side != null)
                push = Quaternion.Euler(0f, 90f * System.Array.IndexOf(Sides, request.Side), 0f) * -forward;
            bool received = request.Side != null;
            return new Impact(received ? beast : hero, received ? hero : beast, 0, kind == "leger" || guard != ImpactGuard.None ? 0.02 : 0.4, 1, guard,
                kind == "critique", kind == "mortel", request.Side == "derriere", push.x, push.z);
        }

        private static string Text(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);
    }
}
