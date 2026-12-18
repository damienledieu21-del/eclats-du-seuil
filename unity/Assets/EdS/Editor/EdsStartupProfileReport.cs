using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

namespace EdS.Game.Editor
{
    /// <summary>
    /// V3.03 (6/n) : lit le relevé du Profiler écrit par le jeu de mesure au lancement (<see cref="StartupProfile"/>) et écrit les images
    /// lentes dans <c>Logs/profil_lancement.txt</c> : pour chacune, sur le fil principal et le fil de rendu, ce qui prend le plus de temps,
    /// sur quelques niveaux. Sert à trouver ce qui fige la première image du sol et de l'herbe.
    /// </summary>
    public static class EdsStartupProfileReport
    {
        public const string Output = "Logs/profil_lancement.txt";
        private const float SlowFrameMs = 300f, ShownShare = 0.04f;
        private const int Depth = 6, ThreadsTried = 64;

        [MenuItem("Éclats du Seuil/Mesures/Analyser le relevé du lancement (Profiler)", false, 41)]
        public static void Write()
        {
            string raw = FindRaw();
            if (raw == null || !ProfilerDriver.LoadProfile(raw, false))
            {
                Debug.LogWarning("Relevé du lancement : fichier absent ou illisible (" + (raw ?? StartupProfile.FileName + ".raw") + ").");
                return;
            }
            var text = new StringBuilder();
            text.AppendLine("Relevé : " + raw + " · images " + ProfilerDriver.firstFrameIndex + " à " + ProfilerDriver.lastFrameIndex);
            int slow = 0;
            for (int frame = ProfilerDriver.firstFrameIndex; frame <= ProfilerDriver.lastFrameIndex; frame++)
            {
                float ms;
                using (HierarchyFrameDataView main = View(frame, 0))
                {
                    if (main == null || !main.valid) continue;
                    ms = main.frameTimeMs;
                    if (ms < SlowFrameMs) continue;
                    slow++;
                    text.AppendLine();
                    text.AppendLine("=== Image " + frame + " : " + ms.ToString("0") + " ms");
                    Tree(main, text, ms);
                }
                for (int thread = 1; thread < ThreadsTried; thread++)
                {
                    using (HierarchyFrameDataView other = View(frame, thread))
                    {
                        if (other == null || !other.valid) continue;
                        string name = other.threadName ?? "";
                        if (name.IndexOf("Render", StringComparison.OrdinalIgnoreCase) < 0 && name.IndexOf("Loading", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        Tree(other, text, ms);
                    }
                }
            }
            text.Insert(0, slow + " images de plus de " + SlowFrameMs + " ms" + Environment.NewLine);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(Output)));
            File.WriteAllText(Output, text.ToString());
            Debug.Log("Relevé du lancement analysé : " + Path.GetFullPath(Output) + " (" + slow + " images lentes).");
        }

        private static HierarchyFrameDataView View(int frame, int thread) =>
            ProfilerDriver.GetHierarchyFrameDataView(frame, thread, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,
                HierarchyFrameDataView.columnTotalTime, false);

        private static void Tree(HierarchyFrameDataView view, StringBuilder text, float frameMs)
        {
            text.AppendLine("--- " + view.threadName);
            Walk(view, view.GetRootItemID(), 0, text, frameMs, new List<int>());
        }

        private static void Walk(HierarchyFrameDataView view, int item, int depth, StringBuilder text, float frameMs, List<int> scratch)
        {
            if (depth >= Depth) return;
            var children = new List<int>();
            view.GetItemChildren(item, children);
            foreach (int child in children.OrderByDescending(c => view.GetItemColumnDataAsFloat(c, HierarchyFrameDataView.columnTotalTime)))
            {
                float total = view.GetItemColumnDataAsFloat(child, HierarchyFrameDataView.columnTotalTime);
                if (total < frameMs * ShownShare) break;
                float self = view.GetItemColumnDataAsFloat(child, HierarchyFrameDataView.columnSelfTime);
                text.AppendLine(new string(' ', depth * 2) + view.GetItemName(child) + " : " + total.ToString("0") + " ms (propre " + self.ToString("0") + ")");
                Walk(view, child, depth + 1, text, frameMs, scratch);
            }
        }

        /// <summary>Relevé du jeu de mesure (données du jeu construit, puis de l'éditeur).</summary>
        private static string FindRaw()
        {
            string localLow = Path.Combine(Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)) ?? "", "LocalLow");
            foreach (string folder in new[] { Path.Combine(localLow, PlayerSettings.companyName, PlayerSettings.productName), Application.persistentDataPath })
            {
                string path = Path.Combine(folder, StartupProfile.FileName + ".raw");
                if (File.Exists(path)) return path;
            }
            return null;
        }
    }
}
