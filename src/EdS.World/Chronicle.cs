using System;
using System.Collections.Generic;
using EdS.Data.Chronicle;
using EdS.Data.Saves;

namespace EdS.World
{
    /// <summary>
    /// V3.24.2 (« les Vallons se souviennent de toi », décision de Damien du 19 décembre 2026) : règles pures de la chronique du Bourg, sans
    /// état. Une entrée du catalogue est réglée quand son fait est connu, sa quête finie ou son haut fait obtenu ; elle est écrite une seule fois, avec le jour du
    /// monde, dans l'ordre du catalogue pour un même tick (ordre stable). La première fois que la chronique est tenue pour un personnage
    /// (partie d'avant la V3.24.2, ou personnage neuf), ce qui est déjà réglé est écrit sans jour (« avant que l'on tienne la chronique »).
    /// </summary>
    public static class ChronicleRules
    {
        /// <summary>L'entrée est réglée pour ce personnage.</summary>
        public static bool Met(ChronicleEntry entry, Func<string, bool> knows, Func<string, bool> questDone,
            Func<string, bool>? exploitDone = null)
        {
            if (entry is null) throw new ArgumentNullException(nameof(entry));
            if (entry.Exploit != null) return exploitDone != null && exploitDone(entry.Exploit);
            return entry.Fact != null ? knows(entry.Fact) : questDone(entry.Quest!);
        }

        /// <summary>
        /// La chronique après le tick du jour <paramref name="day"/> : commencée ce jour si elle ne l'était pas (les entrées déjà réglées
        /// écrites sans jour), puis les entrées réglées et pas encore écrites, datées. Jamais deux fois la même ; rien au-delà de
        /// <see cref="SavedChronicle.MaxEntries"/> (les suivantes attendent : jamais d'exception). Un jour plus ancien que la dernière
        /// entrée (une partie reprise sur un monde en retard) prend le jour de la dernière. <paramref name="written"/> reçoit les entrées
        /// écrites, dans l'ordre. Sans changement : <paramref name="saved"/> lui-même.
        /// </summary>
        public static SavedChronicle Write(SavedChronicle saved, ChronicleBook book, long day, Func<string, bool> knows, Func<string, bool> questDone,
            out IReadOnlyList<ChronicleEntry> written, Func<string, bool>? exploitDone = null)
        {
            if (saved is null) throw new ArgumentNullException(nameof(saved));
            if (book is null) throw new ArgumentNullException(nameof(book));
            if (knows is null) throw new ArgumentNullException(nameof(knows));
            if (questDone is null) throw new ArgumentNullException(nameof(questDone));
            day = Math.Min(Math.Max(0, day), SavedEvent.MaxDay);
            bool backfill = saved.Since is null;
            long? stamp = null;
            if (!backfill)
            {
                long floor = saved.Since!.Value;
                for (int i = 0; i < saved.Entries.Count; i++) if (saved.Entries[i].Day is long d && d > floor) floor = d;
                stamp = Math.Max(day, floor);
            }
            var added = new List<SavedChronicleEntry>();
            var entries = new List<ChronicleEntry>();
            int room = SavedChronicle.MaxEntries - saved.Entries.Count;
            for (int i = 0; i < book.Entries.Count && added.Count < room; i++)
            {
                ChronicleEntry e = book.Entries[i];
                if (saved.Has(e.Id) || !Met(e, knows, questDone, exploitDone)) continue;
                added.Add(new SavedChronicleEntry(e.Id, stamp));
                entries.Add(e);
            }
            written = entries;
            if (!backfill && added.Count == 0) return saved;
            SavedChronicle next = backfill ? saved.StartedOn(day) : saved;
            return added.Count == 0 ? next : next.With(added);
        }

        /// <summary>
        /// Les traces visibles dans la zone <paramref name="zone"/> : tous leurs faits connus, aucun de leurs faits refusés, toutes leurs
        /// quêtes finies ; dans l'ordre du catalogue. Une trace attend la fin de sa fête (<see cref="ChronicleMark.NotFestival"/>) :
        /// <paramref name="festival"/> est celle du moment, ou null.
        /// </summary>
        public static IReadOnlyList<ChronicleMark> MarksShown(ChronicleBook book, string zone, Func<string, bool> knows, Func<string, bool> questDone,
            string? festival = null)
        {
            if (book is null) throw new ArgumentNullException(nameof(book));
            var shown = new List<ChronicleMark>();
            foreach (ChronicleMark m in book.Marks)
            {
                if (m.Zone != zone || m.NotFestival != null && m.NotFestival == festival) continue;
                bool ok = true;
                for (int i = 0; ok && i < m.Facts.Count; i++) ok = knows(m.Facts[i]);
                for (int i = 0; ok && i < m.NotFacts.Count; i++) ok = !knows(m.NotFacts[i]);
                for (int i = 0; ok && i < m.Quests.Count; i++) ok = questDone(m.Quests[i]);
                if (ok) shown.Add(m);
            }
            return shown;
        }
    }
}
