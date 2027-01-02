using System;

namespace EdS.Runtime
{
    /// <summary>V3.30.1 : qui bavarde autour du héros, demandé seulement quand une bribe peut commencer, puis pour suivre les deux qui parlent.</summary>
    public interface IWhisperStage
    {
        /// <summary>Paires arrêtées côte à côte, en ce moment.</summary>
        int Pairs { get; }

        /// <summary>La paire <paramref name="index"/> et le milieu entre les deux.</summary>
        void Pair(int index, out string first, out string second, out double x, out double z);

        /// <summary>Les deux sont encore là, côte à côte.</summary>
        bool Together(string first, string second, out double x, out double z);
    }

    /// <summary>V3.30.1 : une réplique à montrer maintenant au-dessus de <see cref="Speaker"/>.</summary>
    public readonly struct WhisperLine
    {
        public WhisperLine(string speaker, string text, double seconds)
        {
            Speaker = speaker;
            Text = text;
            Seconds = seconds;
        }

        public string Speaker { get; }
        public string Text { get; }
        public double Seconds { get; }
    }

    /// <summary>
    /// V3.30.1 : les bribes que le héros surprend en passant. Une seule à la fois, près de lui (entre <see cref="HushRange"/> et
    /// <see cref="HearRange"/> m), un temps mort entre deux, rien pendant un combat, un dialogue, une scène ou une cérémonie
    /// (<c>silent</c>). S'il s'approche, on se tait. Affichage seulement ; aucune allocation entre deux bribes.
    /// </summary>
    public sealed class RumorWhispers
    {
        /// <summary>On entend une bribe de cette distance (m) ; plus près que <see cref="HushRange"/>, on se tait ; au-delà de <see cref="LostRange"/>, on n'entend plus.</summary>
        public const double HearRange = 13, HushRange = 3.6, LostRange = 19;

        /// <summary>Temps mort (s) après une bribe, avant la première en arrivant, et entre deux regards quand personne ne bavarde.</summary>
        public const double PauseSeconds = 30, FirstSeconds = 5, LookSeconds = 1;

        /// <summary>Durée d'une réplique (s) : le temps de la lire, entre ces bornes.</summary>
        public const double LineMin = 2.8, LineMax = 5.2, SignsPerSecond = 17;

        private readonly Func<string, string, double, double, int, RumorSnippet?> _talk;
        private readonly Func<string, int, RumorSnippet> _hush;
        private readonly Action<string, string>? _heard;

        private RumorSnippet? _snippet;
        private string _first = string.Empty, _second = string.Empty;
        private int _line, _turn;
        private bool _hushed;
        private double _next;
        private bool _started;

        /// <param name="talk">La bribe de ces deux-là, à cette place, au tour donné (<see cref="AdventureSession.RumorTalk"/>), ou null.</param>
        /// <param name="hush">Comment ils se taisent (<see cref="AdventureSession.RumorHush"/>).</param>
        /// <param name="heard">Une piste vient d'être entendue jusqu'au bout : sa cible, et qui l'a dite.</param>
        public RumorWhispers(Func<string, string, double, double, int, RumorSnippet?> talk, Func<string, int, RumorSnippet> hush, Action<string, string>? heard = null)
        {
            _talk = talk ?? throw new ArgumentNullException(nameof(talk));
            _hush = hush ?? throw new ArgumentNullException(nameof(hush));
            _heard = heard;
        }

        /// <summary>Une bribe est en cours ; ceux qui parlent ne bavardent pas d'autre chose.</summary>
        public bool Active => _snippet != null;

        public bool Speaks(string id) => _snippet != null && (id == _first || id == _second);

        /// <summary>Ils se sont tus parce que le héros approche.</summary>
        public bool Hushed => _hushed;

        /// <summary>
        /// Une image, au temps <paramref name="now"/> (s) : la réplique à montrer maintenant, ou null. Le héros est en (<paramref name="x"/>,
        /// <paramref name="z"/>).
        /// </summary>
        public WhisperLine? Step(double now, bool silent, double x, double z, IWhisperStage stage)
        {
            if (stage is null) throw new ArgumentNullException(nameof(stage));
            if (!_started)
            {
                _started = true;
                _next = now + FirstSeconds;
            }
            if (silent)
            {
                End(now, now + FirstSeconds);
                return null;
            }
            if (_snippet != null)
            {
                if (!stage.Together(_first, _second, out double ax, out double az) || Away(ax, az, x, z) > LostRange)
                {
                    End(now, now + PauseSeconds);
                    return null;
                }
                if (!_hushed && Away(ax, az, x, z) < HushRange)
                {
                    _hushed = true;   // il approche : on se tait au milieu de la phrase
                    _snippet = _hush(_first, _turn);
                    _line = 0;
                    _next = now;
                }
                if (now < _next) return null;
                if (_line >= _snippet.Lines.Count)
                {
                    if (!_hushed && _snippet.Lead != null) _heard?.Invoke(_snippet.Lead, _first);
                    End(now, now + PauseSeconds);
                    return null;
                }
                (int speaker, string text) = _snippet.Lines[_line++];
                double seconds = Math.Max(LineMin, Math.Min(LineMax, text.Length / SignsPerSecond));
                _next = now + seconds;
                return new WhisperLine(speaker == 0 ? _first : _second, text, seconds);
            }
            if (now < _next) return null;
            _next = now + LookSeconds;
            int best = -1;
            double least = HearRange;
            int pairs = stage.Pairs;
            for (int i = 0; i < pairs; i++)
            {
                stage.Pair(i, out string a, out string b, out double px, out double pz);
                double d = Away(px, pz, x, z);
                if (d >= HushRange && d < least)
                {
                    least = d;
                    best = i;
                }
            }
            if (best < 0) return null;
            stage.Pair(best, out string first, out string second, out double sx, out double sz);
            if (!(_talk(first, second, sx, sz, _turn) is RumorSnippet snippet) || snippet.Lines.Count == 0) return null;
            _snippet = snippet;
            _first = first;
            _second = second;
            _line = 0;
            _hushed = false;
            _next = now;
            return Step(now, false, x, z, stage);
        }

        private void End(double now, double next)
        {
            if (_snippet != null)
            {
                _turn++;
                _next = next;
            }
            else if (_next < next && next - now <= FirstSeconds) _next = next;   // un silence repousse aussi la suivante
            _snippet = null;
            _hushed = false;
        }

        private static double Away(double ax, double az, double x, double z) => Math.Sqrt((ax - x) * (ax - x) + (az - z) * (az - z));
    }
}
