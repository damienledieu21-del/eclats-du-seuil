using System.Globalization;
using System.Text;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.26.3 : ce que le shader « EdS/Facade » lit à chaque image, le même pour tous les bâtiments (valeurs globales : les copies transparentes d'un bâtiment
    /// en fondu suivent sans rien recopier) : la lumière et la part des fenêtres allumées, la force et la portée du détail.
    /// </summary>
    internal static class FacadeLight
    {
        private static readonly int WindowsId = Shader.PropertyToID("_EdsFenetres"), DetailId = Shader.PropertyToID("_EdsFacade"), BlurId = Shader.PropertyToID("_EdsFlou");

        /// <summary>Le détail s'efface de 8 à 25 m de la caméra.</summary>
        private const float Near = 8f, Far = 25f;

        /// <summary>Les noces du soir (<c>WeddingView</c>) : presque toutes les fenêtres restent allumées.</summary>
        internal static bool Party;

        /// <summary>Lumière d'une fenêtre à la lanterne pleine, déjà portée en lumière (<c>SpaceView.Lit</c>), et réglages montrés.</summary>
        internal static void Show(Color window)
        {
            FacadeSettings tuned = FacadeTuning.Current;
            float force = Of(tuned, 4, 1f), part = Of(tuned, 5, (float)FacadeLooks.LitShare(StyleWorld.ShownMinute, Party));
            Shader.SetGlobalVector(WindowsId, new Vector4(window.r * force, window.g * force, window.b * force, part));
            DeviceTier tier = Application.isMobilePlatform ? DeviceTier.Phone : DeviceQuality.Tier;
            float from = Of(tuned, 2, Near), to = Mathf.Max(from + 0.5f, Of(tuned, 3, Far));
            float detail = (float)FacadeLooks.Detail(tier);
            Shader.SetGlobalVector(DetailId, new Vector4(Of(tuned, 0, detail), from, to, Of(tuned, 1, detail > 0f ? 1f : 0f)));   // sans détail (téléphone), pas de bords nets non plus
            Shader.SetGlobalFloat(BlurId, (float)FacadeLooks.Blur(MachineTier.BuildingMipLimit(DeviceQuality.Limit, DeviceQuality.Vram, DeviceQuality.Ram, Application.isMobilePlatform)));
        }

        private static float Of(FacadeSettings tuned, int index, float game) => tuned != null ? (float)tuned.Of(index, game) : game;
    }

    /// <summary>
    /// V3.26.3 : réglage des façades en direct, en mode Jeu dans l'éditeur (console, menu ou réflexion), comme <see cref="LightTuning"/> : sans effet dans le jeu
    /// construit. <c>FacadeTuning.Set("detail", 0.6)</c>, <c>FacadeTuning.Set("fenetres.force", 1.4)</c>, <c>FacadeTuning.Set("fenetres.part", 1)</c> (toutes
    /// allumées) ; <c>FacadeTuning.ResetAll()</c> revient au jeu. Vu à l'image suivante.
    /// </summary>
    public static class FacadeTuning
    {
        private static readonly FacadeSettings Values = new FacadeSettings();

        /// <summary>Les essais en cours ; null dans le jeu construit.</summary>
        internal static FacadeSettings Current => Application.isEditor ? Values : null;

        /// <summary>Remplace une valeur ; rend ce qui a été fait, ou pourquoi rien ne l'a été.</summary>
        public static string Set(string name, double value)
        {
            if (!Application.isEditor) return "Réglage réservé à l'éditeur.";
            return Values.Set(name, value) ? name + " = " + value.ToString("0.####", CultureInfo.InvariantCulture)
                : "Nom ou nombre refusé : " + name + ". Noms : " + string.Join(", ", FacadeSettings.Names) + ".";
        }

        /// <summary>Revient à la valeur du jeu pour ce nom.</summary>
        public static string Reset(string name) => Values.Reset(name) ? name + " : jeu" : "Nom inconnu : " + name;

        /// <summary>Revient à la valeur du jeu pour tout.</summary>
        public static string ResetAll()
        {
            Values.Clear();
            return "Façades : réglages du jeu.";
        }

        /// <summary>Tous les noms, un par ligne, avec ce que le shader lit à cette image.</summary>
        public static string Names()
        {
            Vector4 detail = Shader.GetGlobalVector("_EdsFacade"), windows = Shader.GetGlobalVector("_EdsFenetres");
            var text = new StringBuilder("Façades : ");
            text.Append(string.Join(", ", FacadeSettings.Names)).Append('\n');
            text.Append("détail ").Append(Text(detail.x)).Append(", netteté ").Append(Text(detail.w)).Append(", de ").Append(Text(detail.y)).Append(" à ").Append(Text(detail.z)).Append(" m\n");
            text.Append("fenêtres : lumière ").Append(Text(windows.x)).Append(' ').Append(Text(windows.y)).Append(' ').Append(Text(windows.z)).Append(", part ").Append(Text(windows.w));
            return text.ToString();
        }

        private static string Text(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
