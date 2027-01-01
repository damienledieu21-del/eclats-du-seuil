using System;
using System.Collections.Generic;
using System.Globalization;
using EdS.Data.Story;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.30.0 : les paroles des clients de l'étal : pour un sujet (« hurried.ask », « signed »), une variante des textes
    /// <c>text.v330.dit.&lt;sujet&gt;.&lt;n&gt;</c> (n depuis 1), choisie par une graine et jamais l'une des dernières dites tant qu'une autre reste. Affichage
    /// seulement : rien n'en dépend dans le jeu.
    /// </summary>
    public sealed class StallTalk
    {
        /// <summary>Paroles gardées en mémoire pour ne pas se répéter.</summary>
        public const int Recent = 48;

        public const string Prefix = "text.v330.dit.";

        private readonly TextCatalog _texts;
        private readonly Dictionary<string, int> _counts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<string> _said = new List<string>(Recent);   // la plus ancienne d'abord

        public StallTalk(TextCatalog texts)
        {
            _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        }

        /// <summary>Nombre de variantes du sujet <paramref name="subject"/>.</summary>
        public int Count(string subject)
        {
            if (_counts.TryGetValue(subject, out int known)) return known;
            int n = 0;
            while (_texts.Has(Prefix + subject + "." + (n + 1).ToString(CultureInfo.InvariantCulture))) n++;
            return _counts[subject] = n;
        }

        /// <summary>Une bulle plus longue que cela (signes) va sur deux lignes, à peu près égales.</summary>
        public const int BubbleLine = 44;

        /// <summary>
        /// <paramref name="text"/> sur deux lignes s'il est long, coupé à l'espace le plus proche du milieu, jamais devant « ? », « ! », « : » ou « » », ni
        /// derrière « « ».
        /// </summary>
        public static string Fold(string text)
        {
            if (text is null) throw new ArgumentNullException(nameof(text));
            if (text.Length <= BubbleLine) return text;
            int cut = -1, middle = text.Length / 2;
            for (int i = 2; i < text.Length - 2; i++)
                if (text[i] == ' ' && "?!:;»".IndexOf(text[i + 1]) < 0 && text[i - 1] != '«' && (cut < 0 || Math.Abs(i - middle) < Math.Abs(cut - middle))) cut = i;
            return cut < 0 ? text : text.Substring(0, cut) + "\n" + text.Substring(cut + 1);
        }

        /// <summary>Une parole sur <paramref name="subject"/> ({0} : un prix, {1} : une pièce) ; vide sans texte.</summary>
        public string Say(string subject, uint seed, long price = 0, string piece = "")
        {
            int n = Count(subject);
            if (n == 0) return string.Empty;
            string? best = null;
            int age = int.MaxValue;
            for (int i = 0; i < n; i++)
            {
                string key = Prefix + subject + "." + ((int)((seed + (uint)i) % (uint)n) + 1).ToString(CultureInfo.InvariantCulture);
                int said = _said.IndexOf(key);   // −1 : pas dite récemment
                if (said >= age) continue;
                best = key;
                age = said;
                if (said < 0) break;
            }
            _said.Remove(best!);
            if (_said.Count >= Recent) _said.RemoveAt(0);
            _said.Add(best!);
            return string.Format(CultureInfo.InvariantCulture, _texts.Get(best!), price, piece);
        }
    }

    /// <summary>V3.30.0 : à qui l'on demande une rumeur (<see cref="IStallGossip"/>) : le client, son étal, ce qu'il vient d'acheter et quand.</summary>
    public readonly struct StallGossipContext
    {
        public StallGossipContext(string stall, string? regular, string temper, string item, long day, long tick, uint seed)
        {
            Stall = stall;
            Regular = regular;
            Temper = temper;
            Item = item;
            Day = day;
            Tick = tick;
            Seed = seed;
        }

        public string Stall { get; }

        /// <summary>Identifiant de l'habitué (« pernelle »), ou null pour un passant.</summary>
        public string? Regular { get; }

        /// <summary>Caractère, comme dans les données (« talkative »).</summary>
        public string Temper { get; }

        public string Item { get; }
        public long Day { get; }
        public long Tick { get; }

        /// <summary>Graine stable de ce client : la même journée donne la même.</summary>
        public uint Seed { get; }
    }

    /// <summary>
    /// V3.30.0, point d'entrée pour les rumeurs (V3.30.1) : une phrase déjà écrite, dite par un client qui vient d'acheter au prix affiché, à la place de la
    /// sienne ; null : il parle comme d'habitude. Appelé une fois par client, jamais pendant un marchandage. Branché par
    /// <see cref="AdventureSession.StallGossip"/> ; par défaut, les rumeurs du joueur (V3.30.1). Affichage seulement : la phrase ne change ni prix ni vente.
    /// </summary>
    public interface IStallGossip
    {
        string? Line(StallGossipContext client);
    }
}
