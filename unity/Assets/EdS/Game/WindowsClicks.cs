using System.Runtime.InteropServices;
using System.Text;
using EdS.Runtime;

namespace EdS.Game
{
    /// <summary>
    /// V3.23.24 (essai en jeu du 19 décembre 2026, 14 h 30 : trois clics sur « Entrer dans la Fosse » sans effet ni ligne au journal, alors
    /// que <see cref="ClickWatch.TraceClicks"/> écrit chaque appui que le jeu reçoit pendant qu'un écran est ouvert ; le 14 décembre déjà, les
    /// clics morts en haut à droite allaient à une fenêtre invisible d'un autre programme, toujours au premier plan) : sous Windows, à chaque
    /// appui du bouton gauche pendant qu'un écran de l'aventure est ouvert, regarde quelle fenêtre est sous la souris. Si c'est celle d'un
    /// autre programme, posée sur la fenêtre du jeu, rend la ligne à écrire dans <c>Player.log</c> (titre, classe, programme : voir
    /// <see cref="ClickDiagnosis"/>) et la phrase du livre. Mesure seulement : aucun effet sur la partie ; hors de Windows, rien.
    /// </summary>
    public static class WindowsClicks
    {
        /// <summary>Phrase du livre pour le dernier clic perdu (rendue avec la ligne du journal), ou null.</summary>
        public static string BookNote { get; private set; }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential)]
        private struct Point
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out Point point);

        [DllImport("user32.dll")]
        private static extern System.IntPtr WindowFromPoint(Point point);

        [DllImport("user32.dll")]
        private static extern System.IntPtr GetAncestor(System.IntPtr window, uint flags);

        [DllImport("user32.dll")]
        private static extern System.IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(System.IntPtr window, out uint process);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(System.IntPtr window, out WindowRect rect);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowTextW(System.IntPtr window, StringBuilder text, int length);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassNameW(System.IntPtr window, StringBuilder text, int length);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();

        [DllImport("kernel32.dll")]
        private static extern System.IntPtr OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint process);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool QueryFullProcessImageNameW(System.IntPtr process, uint flags, StringBuilder name, ref uint length);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(System.IntPtr handle);

        private const int LeftButton = 0x01, RightButton = 0x02, SwapButtons = 23;
        private const uint RootWindow = 2, QueryLimited = 0x1000;

        private static bool _broken, _wasDown;
        private static uint _ourProcess;
        private static System.IntPtr _ourWindow;
        private static readonly StringBuilder _buffer = new StringBuilder(260);

        /// <summary>
        /// À appeler à chaque image pendant qu'un écran de l'aventure est ouvert : rend la ligne du journal pour un appui qui vient de partir
        /// vers la fenêtre d'un autre programme posée sur le jeu, sinon null (aucune allocation sans appui).
        /// </summary>
        public static string Poll()
        {
            if (_broken) return null;
            try
            {
                if (_ourProcess == 0) _ourProcess = GetCurrentProcessId();
                RememberOurWindow();
                // Le bouton gauche « logique » (bouton droit physique pour une souris de gaucher).
                // Bit de poids fort : tenu maintenant ; bit 1 : appuyé depuis la lecture d'avant (un clic plus court qu'une image).
                short state = GetAsyncKeyState(GetSystemMetrics(SwapButtons) != 0 ? RightButton : LeftButton);
                bool down = (state & 0x8000) != 0;
                bool pressed = down ? !_wasDown : (state & 1) != 0;
                _wasDown = down;
                if (!pressed || _ourWindow == System.IntPtr.Zero) return null;
                if (!GetCursorPos(out Point p) || !GetWindowRect(_ourWindow, out WindowRect game)) return null;
                System.IntPtr under = WindowFromPoint(p);
                if (under == System.IntPtr.Zero) return null;
                System.IntPtr root = GetAncestor(under, RootWindow);
                if (root == System.IntPtr.Zero) root = under;
                GetWindowThreadProcessId(root, out uint owner);
                if (!ClickDiagnosis.LostToOtherWindow((int)_ourProcess, (int)owner, game.Left, game.Top, game.Right, game.Bottom, p.X, p.Y)) return null;
                string title = Read(root, false), windowClass = Read(root, true), program = ProgramOf(owner);
                BookNote = ClickDiagnosis.BookNote(title, program);
                return ClickDiagnosis.LogLine(p.X, p.Y, title, windowClass, program, (int)owner);
            }
            catch (System.Exception)
            {
                _broken = true;   // jamais le jeu : le relevé s'arrête
                return null;
            }
        }

        /// <summary>La fenêtre du jeu : la fenêtre au premier plan quand elle est à ce programme (gardée ensuite).</summary>
        private static void RememberOurWindow()
        {
            if (_ourWindow != System.IntPtr.Zero) return;
            System.IntPtr front = GetForegroundWindow();
            if (front == System.IntPtr.Zero) return;
            GetWindowThreadProcessId(front, out uint owner);
            if (owner == _ourProcess) _ourWindow = front;
        }

        private static string Read(System.IntPtr window, bool windowClass)
        {
            _buffer.Length = 0;
            int n = windowClass ? GetClassNameW(window, _buffer, _buffer.Capacity) : GetWindowTextW(window, _buffer, _buffer.Capacity);
            return n > 0 ? _buffer.ToString() : "";
        }

        private static string ProgramOf(uint process)
        {
            System.IntPtr handle = OpenProcess(QueryLimited, false, process);
            if (handle == System.IntPtr.Zero) return "";
            try
            {
                _buffer.Length = 0;
                uint length = (uint)_buffer.Capacity;
                if (!QueryFullProcessImageNameW(handle, 0, _buffer, ref length)) return "";
                string path = _buffer.ToString();
                int slash = path.LastIndexOf('\\');
                return slash >= 0 ? path.Substring(slash + 1) : path;
            }
            finally
            {
                CloseHandle(handle);
            }
        }
#else
        /// <summary>Hors de Windows : rien.</summary>
        public static string Poll() => null;
#endif
    }
}
