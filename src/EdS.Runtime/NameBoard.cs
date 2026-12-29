using System;
using System.Collections.Generic;

namespace EdS.Runtime
{
    /// <summary>V3.26.4 : de quoi est ce nom, du moins important au plus important : c'est l'ordre dans lequel les noms prennent leur place à l'écran.</summary>
    public enum NameRole
    {
        /// <summary>Lieu, enseigne, porte, atelier, point sûr, récolte.</summary>
        Place,

        /// <summary>Compagnon ou allié en forme : sa barre de vie est dans l'interface ; il marche toujours près du héros et ne prend pas la place des autres.</summary>
        Ally,

        /// <summary>Une personne.</summary>
        Person,

        /// <summary>Le titre du héros, ou le nom de celui qu'il est dans un souvenir.</summary>
        Own,

        /// <summary>La personne que la quête suivie demande de voir.</summary>
        Quest,

        /// <summary>Une bulle de paroles.</summary>
        Speech,

        /// <summary>Un ennemi (nom, vie, coup annoncé).</summary>
        Enemy,

        /// <summary>Un allié en danger (<see cref="NameBoard.InDanger"/>).</summary>
        Danger,

        /// <summary>La cible du héros.</summary>
        Target,
    }

    /// <summary>V3.26.4 : combien de noms l'interface montre.</summary>
    public enum NameMode
    {
        /// <summary>Tous (Alt, pause, combat, « toujours visible ») : ceux qui se gênent sont décalés.</summary>
        All,

        /// <summary>Promenade : ceux qui importent, et une seule autre personne ou un seul autre lieu.</summary>
        Discreet,

        /// <summary>Dialogue : celui de qui parle (et ce qui menace).</summary>
        Dialogue,

        /// <summary>Cérémonie : aucun.</summary>
        Silent,
    }

    /// <summary>
    /// V3.26.4 (essai du 29 décembre 2026 : sur la place bondée, quatre à six noms à moitié effacés l'un sur l'autre) : le choix des noms posés au-dessus
    /// des têtes et des lieux, sans Unity. Chaque image : <see cref="Begin"/>, un <see cref="Add"/> par nom possible, <see cref="Solve"/>, puis
    /// <see cref="Opacity"/> et <see cref="OffsetY"/> de chacun. Deux noms dessinés ne se touchent jamais, fondus compris ; un nom est entier ou absent,
    /// sauf le temps d'un fondu court. En promenade (<see cref="NameMode.Discreet"/>), une seule personne sans importance a son nom : celle à qui la
    /// touche d'action parlerait, sinon celle que l'on regarde, sinon la plus proche. Repère : unités de l'interface, y vers le bas ; rien d'alloué une
    /// fois les tampons à la bonne taille. Affichage seulement.
    /// </summary>
    public sealed class NameBoard
    {
        /// <summary>Durée (s) d'une apparition et d'une disparition complètes.</summary>
        public const float FadeIn = 0.2f, FadeOut = 0.15f;

        /// <summary>Un nom regardé : écart au milieu de l'écran (part de sa hauteur) et distance (m) au plus.</summary>
        public const double AimOffCentre = 0.10, AimRange = 14.0;

        /// <summary>Un nom proche (m).</summary>
        public const double NearRange = 4.0;

        /// <summary>Le nom déjà choisi : gardé jusqu'à tant de fois ces bornes, et remplacé seulement par un autre plus proche de tant de mètres.</summary>
        public const double KeepFactor = 1.4, KeepMetres = 1.0;

        /// <summary>Un nom regardé passe avant un nom seulement proche, comme s'il était plus près de tant de mètres.</summary>
        private const double AimBonus = 100.0;

        /// <summary>Décalage au plus vers le haut, puis vers le bas (unités de l'interface) ; au-delà, faute de place, le nom n'est pas montré.</summary>
        public const double MostUp = 420.0, MostDown = 160.0;

        private const int MostSteps = 48;
        private const double Touch = 0.01;

        private struct Item
        {
            public string Key;
            public string? Text;
            public double X, Y, W, H, Distance, OffCentre, WorldX, WorldZ, Dy, Held;
            public NameRole Role;
            public bool Twin, Wanted, Placed;
            public float Opacity;
        }

        private struct Known
        {
            public float Opacity;
            public double Dy, Held;
            public int Frame;
        }

        private Item[] _items = new Item[16];
        private int[] _order = new int[16];
        private int _count, _frame;
        private string? _focus;
        private readonly Dictionary<string, Known> _known = new Dictionary<string, Known>(StringComparer.Ordinal);
        private readonly List<string> _gone = new List<string>();

        private UiBox _reserve;

        /// <summary>
        /// V3.27.1 : une place où aucun nom ne se pose, jusqu'au prochain appel (<see cref="HudLayoutV21.TopReserve"/> ; vide : aucune). Un nom qui y tomberait se
        /// décale au plus court, au-dessus ou au-dessous, et garde ce côté tant qu'il est montré.
        /// </summary>
        public void Reserve(UiBox box) => _reserve = box;

        /// <summary>Noms proposés depuis <see cref="Begin"/>.</summary>
        public int Count => _count;

        /// <summary>La clé du seul nom sans importance montré en promenade, ou null.</summary>
        public string? Focus => _focus;

        /// <summary>Un allié est en danger à la moitié de sa vie ou moins (une égratignure reste dans son panneau).</summary>
        public static bool InDanger(long? health, long? max) => health is long h && max is long m && m > 0 && h <= m / 2;

        /// <summary>Le rôle de l'étiquette d'un combattant.</summary>
        public static NameRole RoleOf(bool target, bool enemy, long? health, long? max) =>
            target ? NameRole.Target : enemy ? NameRole.Enemy : InDanger(health, max) ? NameRole.Danger : NameRole.Ally;

        /// <summary>Ce que l'interface montre : <paramref name="names"/> est l'opacité de <see cref="HudElement.Names"/> (1 : tous).</summary>
        public static NameMode ModeOf(bool staged, string? speaker, float names) =>
            staged ? NameMode.Silent : speaker != null ? NameMode.Dialogue : names >= 1f ? NameMode.All : NameMode.Discreet;

        /// <summary>Début d'une image.</summary>
        public void Begin() => _count = 0;

        /// <summary>
        /// Propose un nom de centre (<paramref name="x"/>, <paramref name="y"/>), de taille <paramref name="width"/> × <paramref name="height"/> (marges
        /// comprises), à <paramref name="distance"/> m du héros ; rend son numéro. <paramref name="key"/> : de qui est ce nom (à défaut, son texte) ;
        /// <paramref name="offCentre"/> : écart au milieu de l'écran, en part de sa hauteur ; <paramref name="worldX"/>, <paramref name="worldZ"/> : où il
        /// est dans le monde (NaN : inconnu). Même clé, ou même texte au même endroit : un seul des deux est montré.
        /// </summary>
        public int Add(string? key, string? text, double x, double y, double width, double height, double distance, NameRole role, double offCentre = double.NaN,
            double worldX = double.NaN, double worldZ = double.NaN)
        {
            if (_count == _items.Length)
            {
                Array.Resize(ref _items, _count * 2);
                Array.Resize(ref _order, _count * 2);
            }
            _items[_count] = new Item
            {
                Key = key ?? text ?? string.Empty, Text = text, X = x, Y = y, W = Math.Max(0, width), H = Math.Max(0, height),
                Distance = double.IsNaN(distance) ? double.MaxValue : distance, OffCentre = Math.Abs(offCentre), Role = role, WorldX = worldX, WorldZ = worldZ,
            };
            return _count++;
        }

        /// <summary>Opacité du nom <paramref name="index"/> à cette image (0 : absent, 1 : entier).</summary>
        public float Opacity(int index) => index >= 0 && index < _count ? _items[index].Opacity : 0f;

        /// <summary>Décalage vertical du nom <paramref name="index"/> (négatif : vers le haut).</summary>
        public double OffsetY(int index) => index >= 0 && index < _count ? _items[index].Dy : 0;

        /// <summary>
        /// Choisit, place et fond les noms proposés. <paramref name="talkTo"/> : à qui la touche d'action parlerait ; <paramref name="speaker"/> : qui parle au
        /// héros ; <paramref name="seconds"/> : durée de l'image ; <paramref name="blocked"/> : ce nom, décalé de tant, passerait-il sur un panneau ?
        /// </summary>
        public void Solve(NameMode mode, string? talkTo, string? speaker, float seconds, Func<int, double, bool>? blocked = null)
        {
            float step = seconds > 0f ? Math.Min(seconds, HudPresence.LongestStep) : 0f;
            _frame++;
            Sort();
            for (int n = 0; n < _count; n++) _items[_order[n]].Twin = Twin(n);
            ChooseFocus(mode, talkTo);
            for (int n = 0; n < _count; n++)
            {
                ref Item it = ref _items[_order[n]];
                it.Wanted = !it.Twin && !string.IsNullOrEmpty(it.Text) && Wants(it, mode, speaker);
                it.Placed = it.Wanted && Place(n, blocked);
            }
            Fade(mode, step);
        }

        private bool Wants(in Item it, NameMode mode, string? speaker)
        {
            switch (mode)
            {
                case NameMode.All: return true;
                case NameMode.Silent: return it.Role == NameRole.Own;
                case NameMode.Dialogue: return it.Role >= NameRole.Enemy || it.Role == NameRole.Own || it.Key == speaker;
                default: return it.Role >= NameRole.Own || it.Key == _focus;
            }
        }

        /// <summary>L'ordre des places : le rôle, puis la distance (celle retenue, <see cref="HeldOf"/>), puis l'ordre des propositions.</summary>
        private void Sort()
        {
            for (int i = 0; i < _count; i++) _items[i].Held = HeldOf(_items[i]);
            for (int i = 0; i < _count; i++)
            {
                int j = i - 1;
                while (j >= 0 && Before(i, _order[j]))
                {
                    _order[j + 1] = _order[j];
                    j--;
                }
                _order[j + 1] = i;
            }
        }

        private bool Before(int a, int b)
        {
            ref Item x = ref _items[a], y = ref _items[b];
            return x.Role != y.Role ? x.Role > y.Role : x.Held < y.Held;
        }

        /// <summary>
        /// La distance qui classe un nom : celle retenue aux images d'avant, tant que la vraie n'en est pas à plus de <see cref="KeepMetres"/> (relecture : deux
        /// loups côte à côte échangeaient leur place à chaque pas). Un nom nouveau vient après ceux déjà montrés à la même distance.
        /// </summary>
        private double HeldOf(in Item it) => !_known.TryGetValue(it.Key, out Known k) || !(k.Opacity > 0f) ? it.Distance
            : Math.Abs(it.Distance - k.Held) <= KeepMetres ? k.Held : it.Distance;

        /// <summary>Le même personnage, ou le même texte au même endroit, déjà proposé avec plus d'importance.</summary>
        private bool Twin(int n)
        {
            ref Item it = ref _items[_order[n]];
            for (int m = 0; m < n; m++)
            {
                ref Item other = ref _items[_order[m]];
                if (string.IsNullOrEmpty(other.Text)) continue;
                if (it.Key == other.Key) return true;
                double dx = it.WorldX - other.WorldX, dz = it.WorldZ - other.WorldZ;
                if (it.Text == other.Text && dx * dx + dz * dz < LabelLayout.SameSpot * LabelLayout.SameSpot) return true;   // NaN : faux, deux noms
            }
            return false;
        }

        // --- Promenade : une seule personne ----------------------------------------------------------------------------------------------------

        private void ChooseFocus(NameMode mode, string? talkTo)
        {
            if (mode != NameMode.Discreet)
            {
                _focus = null;
                return;
            }
            string? best = null;
            double bestScore = double.MaxValue;
            bool someone = false;   // une personne proche : un compagnon, toujours au milieu de l'écran, ne prend pas sa place
            for (int i = 0; i < _count; i++) someone |= _items[i].Role == NameRole.Person && !string.IsNullOrEmpty(_items[i].Text) && _items[i].Distance <= NearRange;
            for (int n = 0; n < _count; n++)
            {
                ref Item it = ref _items[_order[n]];
                if (it.Twin || string.IsNullOrEmpty(it.Text)) continue;
                if (talkTo != null && it.Key == talkTo)
                {
                    _focus = talkTo;   // celui à qui F parlerait, déjà montré ou non pour une autre raison : personne d'autre
                    return;
                }
                if (it.Role >= NameRole.Own || someone && it.Role == NameRole.Ally) continue;
                bool kept = it.Key == _focus;
                double wide = kept ? KeepFactor : 1.0;
                bool aimed = it.OffCentre <= AimOffCentre * wide && it.Distance <= AimRange * wide;   // NaN : faux
                if (!aimed && (it.Role == NameRole.Ally || !(it.Distance <= NearRange * wide))) continue;
                double score = it.Distance - (aimed ? AimBonus : 0) - (kept ? KeepMetres : 0);
                if (score >= bestScore) continue;
                bestScore = score;
                best = it.Key;
            }
            _focus = best;
        }

        // --- Places ----------------------------------------------------------------------------------------------------------------------------

        /// <summary>Cherche une place libre : la sienne, puis au-dessus de ce qui gêne, puis au-dessous (V3.27.1 : au plus court pour quitter la place réservée).</summary>
        private bool Place(int n, Func<int, double, bool>? blocked)
        {
            int index = _order[n];
            ref Item it = ref _items[index];
            int first = FirstSide(it);
            for (int turn = 0; turn < 2; turn++)
            {
                int side = turn == 0 ? first : -first;
                double dy = 0, most = side < 0 ? MostUp : MostDown;
                for (int pass = 0; pass < MostSteps && Math.Abs(dy) <= most; pass++)
                {
                    if (InReserve(it, dy))
                    {
                        dy = (side < 0 ? _reserve.Y - it.H / 2 - Touch : _reserve.Bottom + it.H / 2 + Touch) - it.Y;
                        if (it.Y + dy - it.H / 2 < 0) break;   // plus de place au-dessus : l'autre côté, jamais hors de l'écran
                        continue;
                    }
                    int inWay = InTheWay(n, it, dy);
                    if (inWay < 0)
                    {
                        if (blocked != null && blocked(index, dy)) break;
                        it.Dy = dy;
                        return true;
                    }
                    ref Item o = ref _items[inWay];
                    dy = o.Y + o.Dy + side * ((it.H + o.H) / 2 + Touch) - it.Y;
                }
            }
            // Relecture : la vie et le coup annoncé d'un ennemi, un allié en danger, la cible : jamais perdus faute de place, quitte à se toucher.
            it.Dy = 0;
            return it.Role >= NameRole.Enemy;
        }

        /// <summary>D'abord vers le haut ; un nom pris dans la place réservée, vers son bord le plus proche, ou du côté où il est déjà.</summary>
        private int FirstSide(in Item it)
        {
            if (!InReserve(it, 0)) return -1;
            if (_known.TryGetValue(it.Key, out Known k) && k.Opacity > 0f && k.Dy != 0) return k.Dy < 0 ? -1 : 1;
            return it.Y - _reserve.Y < _reserve.Bottom - it.Y ? -1 : 1;
        }

        private bool InReserve(in Item it, double dy) => !_reserve.IsEmpty
            && Math.Abs(it.X - _reserve.CenterX) * 2 < it.W + _reserve.W && it.Y + dy - it.H / 2 < _reserve.Bottom && it.Y + dy + it.H / 2 > _reserve.Y;

        private int InTheWay(int n, in Item it, double dy)
        {
            for (int m = 0; m < n; m++)
            {
                int i = _order[m];
                if (_items[i].Placed && Touches(it, dy, _items[i], _items[i].Dy)) return i;
            }
            return -1;
        }

        private static bool Touches(in Item a, double ady, in Item b, double bdy) =>
            Math.Abs(a.X - b.X) * 2 < a.W + b.W && Math.Abs(a.Y + ady - b.Y - bdy) * 2 < a.H + b.H;

        // --- Fondus ----------------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Un nom qui part s'efface sur place ; un nom qui arrive à cet endroit attend qu'il soit parti. S'ils se touchent alors que les deux étaient déjà là
        /// (ils se croisent), ou si celui qui arrive presse (cible, ennemi, danger, tout montré), celui qui part disparaît d'un coup.
        /// </summary>
        private void Fade(NameMode mode, float step)
        {
            for (int n = 0; n < _count; n++)
            {
                ref Item it = ref _items[_order[n]];
                it.Opacity = 0f;
                if (it.Placed || it.Twin || !_known.TryGetValue(it.Key, out Known k) || !(k.Opacity > 0f)) continue;
                it.Dy = k.Dy;
                float left = k.Opacity - step / FadeOut;
                if (left > 0f && !Cut(n, it, mode)) it.Opacity = left;
            }
            for (int n = 0; n < _count; n++)
            {
                ref Item it = ref _items[_order[n]];
                if (!it.Placed) continue;
                float before = _known.TryGetValue(it.Key, out Known k) ? k.Opacity : 0f;
                it.Opacity = Urgent(it, mode) ? 1f : before <= 0f && Waits(it) ? 0f : Math.Min(1f, before + step / FadeIn);
            }
            for (int i = 0; i < _count; i++)
                if (!_items[i].Twin) _known[_items[i].Key] = new Known { Opacity = _items[i].Opacity, Dy = _items[i].Dy, Held = _items[i].Held, Frame = _frame };
            _gone.Clear();
            foreach (KeyValuePair<string, Known> entry in _known)
                if (entry.Value.Frame != _frame) _gone.Add(entry.Key);   // hors de l'écran : il reviendra en fondu
            for (int i = 0; i < _gone.Count; i++) _known.Remove(_gone[i]);
        }

        private static bool Urgent(in Item it, NameMode mode) => mode == NameMode.All || it.Role >= NameRole.Enemy;

        /// <summary>Le nom qui part touche-t-il un nom déjà là, un nom qui presse, ou un autre qui part ?</summary>
        private bool Cut(int n, in Item it, NameMode mode)
        {
            for (int m = 0; m < _count; m++)
            {
                if (m == n) continue;
                ref Item o = ref _items[_order[m]];
                bool there = o.Placed ? Urgent(o, mode) || _known.TryGetValue(o.Key, out Known k) && k.Opacity > 0f : m < n && o.Opacity > 0f;
                if (there && Touches(it, it.Dy, o, o.Dy)) return true;
            }
            return false;
        }

        /// <summary>Un nom qui part est-il encore à la place de celui qui arrive ?</summary>
        private bool Waits(in Item it)
        {
            for (int i = 0; i < _count; i++)
                if (!_items[i].Placed && _items[i].Opacity > 0f && Touches(it, it.Dy, _items[i], _items[i].Dy)) return true;
            return false;
        }
    }
}
