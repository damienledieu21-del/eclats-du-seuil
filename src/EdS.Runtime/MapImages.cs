using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace EdS.Runtime
{
    /// <summary>
    /// Sous-lot V2.28c, relecture indépendante de la PR #166 : les images peintes des cartes (petite carte, grande carte), calculées en tâche
    /// de fond, avec une mémoire bornée. Règles :
    /// <list type="bullet">
    /// <item>une carte de l'aire entière (<see cref="AdventureMap.Whole"/> elle-même), la plus chère, est gardée en priorité : au plus
    /// <see cref="MaxWholes"/> (V2.96 : celle de la zone quittée reste prête au retour, une maison visitée ne la fait plus repeindre) ; une
    /// autre aire entière fait partir celle qui a servi le moins récemment ;</item>
    /// <item>une fenêtre : la nouvelle se peint pendant que l'ancienne reste montrée (<see cref="Shown"/>) ; quand elle est prête, les
    /// fenêtres plus anciennes sont oubliées ; au plus <see cref="MaxWindows"/> fenêtres à la fois (la plus ancienne qui n'est pas prête est
    /// annulée en premier) ;</item>
    /// <item>une image oubliée en cours de calcul est annulée (son résultat est ignoré) ; <see cref="Evicted"/> rend la main à l'affichage
    /// pour libérer sa texture.</item>
    /// </list>
    /// Au plus quatre images à la fois (deux aires entières et deux fenêtres, pendant un passage), de 2 048 pixels de côté au plus : 64 Mo au
    /// plus en RVBA (16 Mo sur un téléphone ou un PC modeste, images de 1 024 pixels de côté).
    /// </summary>
    public sealed class MapImages
    {
        /// <summary>Une image : sa carte, sa taille, son calcul, et ce que l'affichage y attache (sa texture).</summary>
        public sealed class Entry
        {
            internal Entry(AdventureMap source, int width, int height, long created)
            {
                Source = source;
                Width = width;
                Height = height;
                Created = created;
                Used = created;
            }

            public AdventureMap Source { get; internal set; }
            public int Width { get; }
            public int Height { get; }
            internal long Created { get; }

            /// <summary>V2.96 : dernière demande de cette image (la moins récente des aires entières part la première).</summary>
            internal long Used { get; set; }
            internal Task<byte[]>? Work { get; set; }
            internal CancellationTokenSource Cancel { get; set; } = new CancellationTokenSource();

            /// <summary>
            /// Pixels peints (RVBA, comme <see cref="MapPainter.Paint(AdventureMap, int, int, double)"/>), null tant que le calcul n'est pas fini ;
            /// l'affichage les libère (<see cref="Release"/>) une fois sa texture faite.
            /// </summary>
            public byte[]? Pixels { get; internal set; }

            /// <summary>
            /// V2.80 (essai joué du 30 novembre 2026, point 16 : carte noire sous un brouillard beige) : l'erreur du calcul de l'image, s'il a
            /// échoué (jamais relancé : l'image reste vide) ; null sinon. Le jeu l'écrit dans son journal, une fois (<see cref="ErrorReported"/>).
            /// </summary>
            public Exception? Error { get; internal set; }

            /// <summary>V2.80 : l'erreur a déjà été signalée.</summary>
            public bool ErrorReported { get; set; }

            /// <summary>Ce que l'affichage y attache (une texture), libre.</summary>
            public object? Tag { get; set; }

            /// <summary>L'affichage a fait sa texture (<see cref="Tag"/>) : les pixels ne sont plus gardés.</summary>
            public void Release(object tag)
            {
                Tag = tag ?? throw new ArgumentNullException(nameof(tag));
                Pixels = null;
            }

            /// <summary>L'image est-elle prête ?</summary>
            public bool Ready => Pixels != null || Tag != null;

            /// <summary>V3.27.1 : cette carte suit-elle les saisons (dehors, pas dans l'Envers) ?</summary>
            public bool Seasonal => !Source.Indoor && !Source.Underground && !Source.Envers;

            internal bool IsWindow => !ReferenceEquals(Source.Whole, Source);
        }

        /// <summary>Fenêtres gardées à la fois au plus (l'ancienne, montrée pendant que la nouvelle se peint).</summary>
        public const int MaxWindows = 2;

        /// <summary>
        /// V2.96 (essai joué du 2 décembre 2026, défaut 29 : « carte presque vide ») : aires entières gardées à la fois au plus. Avant, une
        /// seule, et le jeu oubliait toutes les images à chaque porte : après une maison, la grande carte se repeignait (des minutes sur le PC
        /// de l'essai) et ne montrait qu'un parchemin uni.
        /// </summary>
        public const int MaxWholes = 2;

        private readonly List<Entry> _entries = new List<Entry>();
        private readonly Func<AdventureMap, int, int, CancellationToken, Task<byte[]>> _paint;
        private readonly int _maxSide;   // V2.80 : côté le plus long d'une image (1024 sur un PC modeste)
        private long _clock;

        /// <param name="paint">Le calcul d'une image (par défaut : <see cref="MapPainter.Paint(AdventureMap, int, int, double, CancellationToken)"/> en tâche de fond).</param>
        public MapImages(Func<AdventureMap, int, int, CancellationToken, Task<byte[]>>? paint = null, int maxSide = 2048)
        {
            if (maxSide < 16) throw new ArgumentOutOfRangeException(nameof(maxSide), "au moins 16");
            _maxSide = maxSide;
            _paint = paint ?? ((map, w, h, cancel) => Task.Run(() => MapPainter.Paint(map, w, h, MapPainter.Margin, cancel), cancel));
        }

        /// <summary>Appelé pour chaque image oubliée (sa texture est à libérer).</summary>
        public event Action<Entry>? Evicted;

        /// <summary>Images gardées.</summary>
        public IReadOnlyList<Entry> Entries => _entries;

        /// <summary>L'image de <paramref name="map"/> (même carte ou même signature), demandée si elle ne l'est pas encore ; les calculs finis sont relevés.</summary>
        public Entry For(AdventureMap map)
        {
            if (map is null) throw new ArgumentNullException(nameof(map));
            Collect();
            Entry? found = Find(map);
            if (found != null)
            {
                found.Source = map;
                found.Used = ++_clock;
                return found;
            }
            (int entryWidth, int entryHeight) = MapPainter.Size(map, MapPainter.PixelsPerMeter, MapPainter.Margin, _maxSide);
            var entry = new Entry(map, entryWidth, entryHeight, ++_clock);
            if (!entry.IsWindow)
            {
                while (Wholes() >= MaxWholes) Evict(LeastUsedWhole()!);   // V2.96 : au plus MaxWholes aires entières
            }
            else
            {
                // Une nouvelle fenêtre : au plus MaxWindows. La plus ancienne qui n'est pas prête part d'abord, sinon la plus ancienne.
                while (Windows() >= MaxWindows) Evict(Oldest(notReady: true) ?? Oldest(notReady: false)!);
            }
            entry.Work = _paint(map, entry.Width, entry.Height, entry.Cancel.Token);
            _entries.Add(entry);
            Collect();
            return entry;
        }

        /// <summary>
        /// L'image à montrer pour <paramref name="map"/> : la sienne si elle est prête ; sinon, pour une fenêtre, la plus récente fenêtre prête
        /// (l'ancienne, pendant que la nouvelle se peint), puis l'aire entière prête ; sinon null. La carte de l'image rendue est sa
        /// <see cref="Entry.Source"/> (à utiliser pour placer l'image).
        /// </summary>
        public Entry? Shown(AdventureMap map)
        {
            Entry wanted = For(map);
            if (wanted.Ready) return wanted;
            Entry? best = null;
            // V2.96 : seulement une fenêtre de la même aire (les images ne sont plus oubliées à chaque porte : une autre zone en garde).
            // V3.14.5 (essai complet du 10 décembre 2026, défaut 16 : petite carte noire après une halte) : « la même aire » se juge à son
            // relief (ReliefSignature : aire, obstacles, routes, lieux, passages), pas à sa signature entière, qui change avec les places
            // dégagées des PNJ de l'heure : l'image d'avant reste montrée pendant que la nouvelle se peint.
            foreach (Entry e in _entries)
                if (e.Ready && e.IsWindow && e.Source.Whole.ReliefSignature == map.Whole.ReliefSignature && (best is null || e.Created > best.Created)) best = e;
            if (best != null) return best;
            foreach (Entry e in _entries)
                if (e.Ready && !e.IsWindow && e.Source.ReliefSignature == map.Whole.ReliefSignature)
                {
                    e.Used = ++_clock;   // V2.96 (relecture de la PR #312) : montée à la place de sa fenêtre, elle sert
                    return e;
                }
            return null;
        }

        /// <summary>
        /// V3.27.1 : la saison a changé : chaque image du dehors est redemandée au calcul (qui la relit de son cache s'il le peut, puis la teinte), et celle d'avant
        /// reste montrée jusque-là (<see cref="Entry.Tag"/>). Un calcul encore en cours pour l'ancienne saison est annulé.
        /// </summary>
        public void Restyle()
        {
            Collect();
            foreach (Entry e in _entries)
            {
                if (!e.Seasonal) continue;
                e.Cancel.Cancel();
                e.Cancel = new CancellationTokenSource();
                e.Pixels = null;
                e.Error = null;
                e.Work = _paint(e.Source, e.Width, e.Height, e.Cancel.Token);
            }
        }

        /// <summary>Oublie toutes les images (nouvelle aventure).</summary>
        public void Clear()
        {
            foreach (Entry e in _entries.ToArray()) Evict(e);
        }

        private Entry? Find(AdventureMap map)
        {
            foreach (Entry e in _entries)
                if (ReferenceEquals(e.Source, map) || e.Source.Signature == map.Signature) return e;
            return null;
        }

        private int Wholes()
        {
            int n = 0;
            foreach (Entry e in _entries)
                if (!e.IsWindow) n++;
            return n;
        }

        private Entry? LeastUsedWhole()
        {
            Entry? least = null;
            foreach (Entry e in _entries)
                if (!e.IsWindow && (least is null || e.Used < least.Used)) least = e;
            return least;
        }

        private int Windows()
        {
            int n = 0;
            foreach (Entry e in _entries)
                if (e.IsWindow) n++;
            return n;
        }

        private Entry? Oldest(bool notReady)
        {
            Entry? oldest = null;
            foreach (Entry e in _entries)
                if (e.IsWindow && (!notReady || !e.Ready) && (oldest is null || e.Created < oldest.Created)) oldest = e;
            return oldest;
        }

        /// <summary>Relève les calculs finis ; une fenêtre prête fait oublier les fenêtres plus anciennes.</summary>
        private void Collect()
        {
            foreach (Entry e in _entries.ToArray())
            {
                if (e.Work is null || !e.Work.IsCompleted) continue;
                if (e.Work.Status == TaskStatus.RanToCompletion) e.Pixels = e.Work.Result;
                else if (e.Work.Status == TaskStatus.Faulted) e.Error = e.Work.Exception?.GetBaseException();   // V2.80 : plus d'échec silencieux
                e.Work = null;
            }
            Entry? newest = null;
            foreach (Entry e in _entries)
                if (e.IsWindow && e.Ready && (newest is null || e.Created > newest.Created)) newest = e;
            if (newest != null)
                foreach (Entry e in _entries.ToArray())
                    if (e.IsWindow && e.Created < newest.Created) Evict(e);
        }

        private void Evict(Entry e)
        {
            _entries.Remove(e);
            e.Cancel.Cancel();
            e.Work = null;
            e.Pixels = null;
            Evicted?.Invoke(e);
        }
    }
}
