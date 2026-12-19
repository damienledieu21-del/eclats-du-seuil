using System;
using System.Collections.Generic;
using System.Linq;

namespace EdS.Data.Saves
{
    /// <summary>
    /// V3.24.2 (sauvegarde v42) : une entrée de la chronique du Bourg, écrite une fois pour toutes quand l'exploit est réglé. <see cref="Day"/>
    /// est le jour du monde où elle a été écrite, ou null : l'exploit était déjà fait quand la chronique a commencé d'être tenue pour ce
    /// personnage (partie d'avant la V3.24.2 : « avant que l'on tienne la chronique »).
    /// </summary>
    public sealed class SavedChronicleEntry
    {
        public string Id { get; }

        /// <summary>Jour du monde de l'écriture, ou null (avant que l'on tienne la chronique).</summary>
        public long? Day { get; }

        public SavedChronicleEntry(string id, long? day)
        {
            if (!SavedRebuild.IsLocalId(id)) throw new ArgumentException($"Entrée « {id} » hors du format des sauvegardes.", nameof(id));
            if (day is long d && (d < 0 || d > SavedEvent.MaxDay)) throw new ArgumentOutOfRangeException(nameof(day), $"Jour hors de [0, {SavedEvent.MaxDay}].");
            Id = id;
            Day = day;
        }
    }

    /// <summary>
    /// V3.24.2 (sauvegarde v42, décision de Damien du 19 décembre 2026 : « une chronique du Bourg sur un panneau de la place qui raconte les
    /// exploits du joueur ») : la chronique du personnage. <see cref="Since"/> est le jour du monde où elle a commencé d'être tenue (null :
    /// jamais, partie d'avant la V3.24.2 ou personnage tout neuf) ; <see cref="Entries"/> les entrées dans l'ordre où elles ont été écrites :
    /// d'abord celles sans jour (rebâties au premier tick, dans l'ordre du catalogue), puis les autres, jours croissants. Une entrée n'est
    /// jamais écrite deux fois ni retirée ; une entrée que le catalogue n'a plus est gardée telle quelle, sans être montrée.
    /// </summary>
    public sealed class SavedChronicle
    {
        /// <summary>Entrées au plus (borne technique : celle du catalogue, <c>ChronicleValidator.MaxEntries</c>).</summary>
        public const int MaxEntries = 256;

        public static readonly SavedChronicle Empty = new SavedChronicle(null, Array.Empty<SavedChronicleEntry>());

        /// <summary>Jour du monde où la chronique a commencé d'être tenue, ou null (jamais).</summary>
        public long? Since { get; }

        public IReadOnlyList<SavedChronicleEntry> Entries { get; }

        /// <summary>
        /// Ni début, ni entrée : chronique jamais tenue (un champ <c>chronicle</c> lu ainsi est refusé). L'écriture va plus loin : sans entrée,
        /// même commencée, la chronique n'est pas écrite (rien à garder ; elle recommence au premier tick de la reprise).
        /// </summary>
        public bool IsEmpty => Since is null && Entries.Count == 0;

        /// <exception cref="ArgumentException">Entrée en double, plus de <see cref="MaxEntries"/> entrées, entrée sans jour après une entrée
        /// datée, jours qui reculent, jour avant <see cref="Since"/>, ou entrée datée sans <see cref="Since"/>.</exception>
        public SavedChronicle(long? since, IEnumerable<SavedChronicleEntry> entries)
        {
            if (entries is null) throw new ArgumentNullException(nameof(entries));
            if (since is long s && (s < 0 || s > SavedEvent.MaxDay)) throw new ArgumentOutOfRangeException(nameof(since), $"Jour hors de [0, {SavedEvent.MaxDay}].");
            List<SavedChronicleEntry> list = entries.ToList();
            if (list.Count > MaxEntries) throw new ArgumentException($"au plus {MaxEntries} entrées.", nameof(entries));
            var seen = new HashSet<string>(StringComparer.Ordinal);
            long? last = null;
            for (int i = 0; i < list.Count; i++)
            {
                SavedChronicleEntry e = list[i] ?? throw new ArgumentNullException(nameof(entries));
                if (!seen.Add(e.Id)) throw new ArgumentException($"Entrée « {e.Id} » en double.", nameof(entries));
                if (e.Day is long d)
                {
                    if (since is null) throw new ArgumentException("Entrée datée dans une chronique qui n'a pas de début.", nameof(entries));
                    if (d < since) throw new ArgumentException($"Entrée « {e.Id} » datée avant le début de la chronique.", nameof(entries));
                    if (last is long l && d < l) throw new ArgumentException($"Entrée « {e.Id} » : les jours ne reculent pas.", nameof(entries));
                    last = d;
                }
                else if (last != null) throw new ArgumentException($"Entrée « {e.Id} » sans jour après une entrée datée.", nameof(entries));
            }
            Since = since;
            Entries = list.AsReadOnly();
        }

        /// <summary>L'entrée <paramref name="id"/> est déjà écrite.</summary>
        public bool Has(string id)
        {
            for (int i = 0; i < Entries.Count; i++) if (Entries[i].Id == id) return true;
            return false;
        }

        /// <summary>Même chronique, tenue depuis le jour <paramref name="day"/>.</summary>
        public SavedChronicle StartedOn(long day) => new SavedChronicle(day, Entries);

        /// <summary>Même chronique, avec <paramref name="added"/> écrites à la suite, dans l'ordre.</summary>
        public SavedChronicle With(IEnumerable<SavedChronicleEntry> added) => new SavedChronicle(Since, Entries.Concat(added ?? throw new ArgumentNullException(nameof(added))));
    }
}
