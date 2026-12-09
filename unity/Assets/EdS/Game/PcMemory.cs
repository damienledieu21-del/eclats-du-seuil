using System.Runtime.InteropServices;

namespace EdS.Game
{
    /// <summary>
    /// V3.10 (chantier des performances) : mémoire du PC (part utilisée, mémoire libre), écrite avec chaque saccade sous Windows. Une mémoire
    /// presque pleine fait attendre le jeu (pages écrites puis relues sur le disque) sans qu'aucun script ne soit long. Mesure seulement.
    /// </summary>
    public static class PcMemory
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential)]
        private struct Status
        {
            public uint Length;
            public uint Load;
            public ulong TotalPhys;
            public ulong AvailPhys;
            public ulong TotalPageFile;
            public ulong AvailPageFile;
            public ulong TotalVirtual;
            public ulong AvailVirtual;
            public ulong AvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref Status status);

        private static bool _broken;

        /// <summary>« mémoire du PC 72 % (2,2 Go libres) », ou null si elle ne se lit pas.</summary>
        public static string Text()
        {
            if (_broken) return null;
            try
            {
                var status = new Status { Length = (uint)Marshal.SizeOf(typeof(Status)) };
                if (!GlobalMemoryStatusEx(ref status)) return null;
                return "mémoire du PC " + status.Load + " % (" + (status.AvailPhys / (1024.0 * 1024.0 * 1024.0)).ToString("0.0") + " Go libres)";
            }
            catch (System.Exception)
            {
                _broken = true;   // jamais le jeu : le relevé continue sans la mémoire
                return null;
            }
        }
#else
        /// <summary>Hors de Windows : rien.</summary>
        public static string Text() => null;
#endif
    }
}
