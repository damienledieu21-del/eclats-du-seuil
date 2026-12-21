using System;
using System.Collections.Generic;
using System.Globalization;
using EdS.Data.Chronicle;
using EdS.Data.Saves;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>V3.24.2 : une ligne de la chronique du Bourg, telle que le panneau et le livre la montrent (texte déjà traduit).</summary>
    public sealed class ChronicleLine
    {
        /// <summary>Jour du monde de l'exploit, ou null (avant que l'on tienne la chronique, ou la ligne qui résume les plus anciennes).</summary>
        public long? Day { get; }

        /// <summary>Le texte de la ligne, avec son jour devant (« Jour 41 : … »).</summary>
        public string Text { get; }

        /// <summary>La ligne qui résume les entrées plus anciennes (« … et bien d'autres choses avant cela »).</summary>
        public bool Summary { get; }

        internal ChronicleLine(long? day, string text, bool summary)
        {
            Day = day;
            Text = text;
            Summary = summary;
        }
    }

    /// <summary>
    /// V3.24.2 (décision de Damien du 19 décembre 2026) : la chronique du Bourg et les traces de tes choix, pour l'affichage. Le panneau de
    /// la place du Bourg montre les <see cref="BoardLines"/> dernières entrées ; le livre des exploits les <see cref="BookLines"/> dernières,
    /// les plus anciennes résumées en une ligne.
    /// </summary>
    public sealed partial class AdventureSession
    {
        /// <summary>Lignes du panneau de la place ; lignes du livre (au-delà, une ligne résume les plus anciennes).</summary>
        public const int BoardLines = 6, BookLines = 64;

        private ChronicleBook? _chronicleBook;

        public ChronicleBook? ChronicleBook => _chronicleBook;

        /// <summary>Met le catalogue de la chronique en jeu (aussi dans la session en cours) ; null : aucun.</summary>
        public void UseChronicleBook(ChronicleBook? book)
        {
            _chronicleBook = book;
            World?.UseChronicle(book);
        }

        /// <summary>
        /// Les <paramref name="max"/> dernières entrées de la chronique (les plus récentes en premier), chacune avec son jour ; s'il y en a
        /// plus, une dernière ligne les résume. Une entrée que le catalogue n'a plus n'est pas montrée.
        /// </summary>
        public IReadOnlyList<ChronicleLine> ChronicleLines(int max)
        {
            if (max < 1) throw new ArgumentOutOfRangeException(nameof(max));
            var lines = new List<ChronicleLine>();
            if (!(_chronicleBook is ChronicleBook book) || World is null) return lines;
            IReadOnlyList<SavedChronicleEntry> entries = World.ChronicleState.Entries;
            int shown = 0, older = 0;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                if (!(book.Entry(entries[i].Id) is ChronicleEntry e)) continue;
                if (shown >= max) { older++; continue; }
                string text = Text(e.Text);
                lines.Add(new ChronicleLine(entries[i].Day, entries[i].Day is long d
                    ? string.Format(CultureInfo.InvariantCulture, Text("text.v3242.chronique.jour"), d, text)
                    : string.Format(CultureInfo.InvariantCulture, Text("text.v3242.chronique.avant"), text), false));
                shown++;
            }
            if (older > 0) lines.Add(new ChronicleLine(null, string.Format(CultureInfo.InvariantCulture, Text("text.v3242.chronique.resume"), older), true));
            return lines;
        }

        private (WorldSession? World, SavedChronicle? State, ChronicleBook? Book, string Language, IReadOnlyList<ChronicleLine> Lines, int Count) _chronicleTab =
            (null, null, null, string.Empty, Array.Empty<ChronicleLine>(), 0);

        /// <summary>
        /// V3.24.9 (décision de Damien du 19 décembre 2026) : les lignes de l'onglet « Chronique » du livre, les mêmes que celles de la fenêtre du
        /// panneau (<see cref="BookLines"/> au plus, les plus récentes d'abord, une ligne résumant les plus anciennes). Gardées tant que la
        /// chronique, le catalogue et la langue ne changent pas : l'onglet les relit à chaque image sans rien refaire.
        /// </summary>
        public IReadOnlyList<ChronicleLine> ChronicleTabLines()
        {
            SavedChronicle? state = World?.ChronicleState;
            string language = Text("text.v3242.chronique.jour");
            if (!ReferenceEquals(_chronicleTab.World, World) || !ReferenceEquals(_chronicleTab.State, state) || !ReferenceEquals(_chronicleTab.Book, _chronicleBook)
                || _chronicleTab.Language != language)
            {
                int count = 0;
                if (_chronicleBook is ChronicleBook book && state != null)
                    foreach (SavedChronicleEntry e in state.Entries) if (book.Entry(e.Id) != null) count++;
                _chronicleTab = (World, state, _chronicleBook, language, ChronicleLines(BookLines), count);
            }
            return _chronicleTab.Lines;
        }

        /// <summary>Exploits que la chronique retient (ceux que le catalogue connaît), pour l'onglet « Chronique » (après <see cref="ChronicleTabLines"/>).</summary>
        public int ChronicleEntryCount => _chronicleTab.Count;

        /// <summary>Le titre du panneau de la chronique (traduit), ou une chaîne vide sans catalogue.</summary>
        public string ChronicleTitle => _chronicleBook is ChronicleBook b ? Text(b.Board.Name) : string.Empty;

        /// <summary>Le personnage est à portée de lecture du panneau de la chronique (touche F).</summary>
        public bool ChronicleBoardInReach => World != null && World.ChronicleBoardInReach();

        /// <summary>Les traces de tes choix visibles dans la zone en jeu (décor).</summary>
        public IReadOnlyList<ChronicleMark> ChronicleMarks => World is null ? (IReadOnlyList<ChronicleMark>)Array.Empty<ChronicleMark>() : World.ChronicleMarksHere();

        /// <summary>V3.24.2 : le panneau de la chronique est ouvert (touche d'action au panneau) ; l'affichage le montre et le referme.</summary>
        public bool ChronicleOpen { get; private set; }

        /// <summary>Lignes montrées par le panneau ouvert (prises à l'ouverture), les plus récentes d'abord.</summary>
        public IReadOnlyList<ChronicleLine> ChronicleShownLines { get; private set; } = Array.Empty<ChronicleLine>();

        /// <summary>Ouvre le panneau de la chronique (à portée de lecture) ; faux sinon.</summary>
        public bool ReadChronicle()
        {
            if (!ChronicleBoardInReach) return false;
            ChronicleShownLines = ChronicleLines(BookLines);
            ChronicleOpen = true;
            _dirty = true;
            return true;
        }

        /// <summary>Referme le panneau de la chronique.</summary>
        public void CloseChronicle()
        {
            ChronicleOpen = false;
            _dirty = true;
        }

        /// <summary>
        /// Clé de ce que l'affichage montre des conséquences (traces de la zone, état de la tour du hameau) : elle change quand il faut refaire le
        /// décor (relue deux fois par seconde au plus par l'affichage).
        /// </summary>
        public string ChronicleDecorKey
        {
            get
            {
                if (World is null) return string.Empty;
                var b = new System.Text.StringBuilder(World.Definition?.Id ?? string.Empty);
                foreach (ChronicleMark m in World.ChronicleMarksHere()) b.Append('|').Append(m.Id);
                b.Append("|tour:").Append((int)World.RebuildPhaseOf(TowerSite)).Append(':').Append(World.RebuildState.Of(TowerSite)?.Stage ?? 0);
                return b.ToString();
            }
        }

        /// <summary>V3.24.2 : le chantier de la tour du hameau (exil de Mâchefer).</summary>
        public const string TowerSite = "tour_du_hameau";

        /// <summary>Les entrées écrites pendant le tick, annoncées (« La chronique du Bourg retient : … »).</summary>
        private void ChronicleMessages(WorldSession world)
        {
            IReadOnlyList<ChronicleEntry> written = world.DrainChronicleEntries();
            if (written.Count == 0) return;
            _dirty = true;
            foreach (ChronicleEntry e in written) Say("text.v3242.chronique.annonce", Text(e.Text));
        }
    }
}
