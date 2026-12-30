using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.21 : les donjons dans la scène (affichage seulement, d'après <see cref="AdventureSession.DungeonMarks"/>) : pièges (dalles à pointes,
    /// fente à fléchettes, voûte fendue, bouche de gaz, lames, bord que la marée noie), mécanismes et leviers qui les désarment, sceau de
    /// l'Érance. Un piège pas encore remarqué ne montre qu'un détail discret ; remarqué, sa zone de danger se dessine au sol (anneau pâle) ;
    /// désarmé, il reste éteint. Chaque coup s'annonce déjà au sol comme ceux des créatures. Formes simples en attendant des modèles (liste
    /// dans la PR du V3.21) ; tailles et couleurs par des règles pures testées (<see cref="DungeonLooks"/>).
    /// </summary>
    public sealed class DungeonView
    {
        private static readonly Dictionary<Color, Material> Materials = new Dictionary<Color, Material>();
        private static readonly Color Dark = new Color(0.08f, 0.07f, 0.07f), Glow = new Color(0.75f, 0.55f, 1f);

        private sealed class Shown
        {
            public GameObject Root;
            public string State;
            public Transform Pulse;
        }

        private readonly GameObject _root;
        private readonly Dictionary<string, Shown> _shown = new Dictionary<string, Shown>();
        private readonly HashSet<string> _seen = new HashSet<string>();
        private readonly List<string> _gone = new List<string>();
        private float _sinceSync, _clock;

        public DungeonView()
        {
            _root = new GameObject("Donjons (V3.21)");
        }

        public void Destroy()
        {
            foreach (Shown s in _shown.Values) if (s.Root != null) Object.Destroy(s.Root);
            _shown.Clear();
            if (_root != null) Object.Destroy(_root);
        }

        /// <summary>À chaque image de l'aventure (marques relues quatre fois par seconde au plus) : construit, change, défait ; le sceau pulse.</summary>
        public void Sync(AdventureSession a, Vector3 camera, float deltaTime)
        {
            if (a == null) return;
            _clock += deltaTime;
            foreach (Shown s in _shown.Values)
                if (s.Pulse != null) s.Pulse.localScale = new Vector3(1f, 1f, 1f) * (0.9f + 0.1f * Mathf.Sin(_clock * 3f));
            _sinceSync += deltaTime;
            if (_sinceSync < 0.25f && _shown.Count > 0) return;
            _sinceSync = 0f;
            IReadOnlyList<DungeonMark> marks = a.DungeonMarks(camera.x, camera.z);
            _seen.Clear();
            for (int i = 0; i < marks.Count; i++)
            {
                DungeonMark m = marks[i];
                _seen.Add(m.Key);
                Shown s;
                if (_shown.TryGetValue(m.Key, out s) && s.State == m.State && s.Root != null) continue;
                if (s != null && s.Root != null) Object.Destroy(s.Root);
                Transform pulse;
                GameObject built = Build(m, out pulse);
                _shown[m.Key] = new Shown { Root = built, State = m.State, Pulse = pulse };
            }
            _gone.Clear();
            foreach (string key in _shown.Keys) if (!_seen.Contains(key)) _gone.Add(key);
            foreach (string key in _gone)
            {
                if (_shown[key].Root != null) Object.Destroy(_shown[key].Root);
                _shown.Remove(key);
            }
        }

        private GameObject Build(DungeonMark m, out Transform pulse)
        {
            pulse = null;
            var holder = new GameObject("Donjon " + m.Key);
            holder.transform.SetParent(_root.transform, false);
            holder.transform.position = StyleWorld.OnGround(new Vector3((float)m.X, 0f, (float)m.Z));
            var size = DungeonLooks.Size(m.Kind, m.Look);
            float l = (float)size.Length, w = (float)size.Width, h = (float)size.Height;
            var c = DungeonLooks.Color(m.Kind, m.Look, m.Armed);
            Color color = new Color((float)c.R, (float)c.G, (float)c.B);
            Transform t = holder.transform;
            switch (m.Kind)
            {
                case DungeonMarkKind.Seal:
                    Box(PrimitiveType.Cylinder, "socle", new Color(0.3f, 0.29f, 0.3f), t, new Vector3(l, 0.06f, w), new Vector3(0f, 0.03f, 0f));
                    pulse = Box(PrimitiveType.Cylinder, "sceau", color, t, new Vector3(l * 0.7f, h, w * 0.7f), new Vector3(0f, h / 2f, 0f));
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3f;
                        Box(PrimitiveType.Cube, "pierre " + i, new Color(0.38f, 0.37f, 0.39f), t, new Vector3(0.25f, 0.7f, 0.25f),
                            new Vector3(Mathf.Cos(a) * l * 0.55f, 0.35f, Mathf.Sin(a) * l * 0.55f));
                    }
                    if (m.Armed) Box(PrimitiveType.Sphere, "lueur", Glow, t, new Vector3(0.35f, 0.35f, 0.35f), new Vector3(0f, 1.1f, 0f));
                    break;
                case DungeonMarkKind.HeroicStone:
                    // V3.24.4 : la pierre de l'Héroïque, dressée à côté du sceau ; sa lueur dit son état (prête aux couleurs du donjon,
                    // l'or pendant une course, ternie sous l'Érance, morte tant que le dernier gardien n'est pas vaincu).
                    Box(PrimitiveType.Cube, "socle", new Color(0.28f, 0.27f, 0.28f), t, new Vector3(l * 1.3f, 0.12f, w * 1.6f), new Vector3(0f, 0.06f, 0f));
                    Box(PrimitiveType.Cube, "pierre", color, t, new Vector3(l, h, w), new Vector3(0f, h / 2f + 0.1f, 0f));
                    var glow = HeroicLooks.StoneGlow(m.Look, StoneDungeon(m.Key));
                    Color lit = new Color((float)glow.R, (float)glow.G, (float)glow.B);
                    Box(PrimitiveType.Cube, "gravure", lit, t, new Vector3(l * 0.5f, h * 0.55f, 0.02f), new Vector3(0f, h * 0.55f + 0.1f, -w / 2f - 0.011f));
                    if (m.Armed) pulse = Box(PrimitiveType.Sphere, "lueur", lit, t, new Vector3(0.28f, 0.28f, 0.28f), new Vector3(0f, h + 0.35f, 0f));
                    break;
                case DungeonMarkKind.Lever:
                    Box(PrimitiveType.Cube, "socle", new Color(0.3f, 0.28f, 0.26f), t, new Vector3(0.45f, 0.2f, 0.45f), new Vector3(0f, 0.1f, 0f));
                    Transform arm = Box(PrimitiveType.Cylinder, "manche", color, t, new Vector3(0.08f, h / 2f, 0.08f), new Vector3(0f, h / 2f, 0f));
                    arm.localRotation = Quaternion.Euler(m.Armed ? 25f : -25f, 0f, 0f);   // tiré : renversé
                    break;
                case DungeonMarkKind.Mechanism:
                    if (!m.Noticed) break;   // on ne le voit qu'une fois le piège remarqué
                    Box(PrimitiveType.Cube, "mecanisme", color, t, new Vector3(l, h, w), new Vector3(0f, h / 2f, 0f));
                    break;
                default:
                    Trap(t, m, l, w, h, color);
                    break;
            }
            return holder;
        }

        /// <summary>V3.24.4 : le donjon d'une marque de pierre de l'Héroïque (clé « heroic/&lt;donjon&gt; »).</summary>
        private static string StoneDungeon(string key) => key.StartsWith("heroic/") ? key.Substring("heroic/".Length) : key;

        private static void Trap(Transform t, DungeonMark m, float l, float w, float h, Color color)
        {
            if (!m.Noticed && m.Armed)
            {
                // Avec de l'attention seulement : un détail qui trahit le piège (dalle tachée, fente, fissure, eau sur la roche).
                Box(PrimitiveType.Cube, "detail", color * 0.85f, t, new Vector3(l * 0.35f, 0.02f, w * 0.35f), new Vector3(0f, 0.01f, 0f));
                return;
            }
            if (m.Armed && m.Radius > 0.2)
            {
                float r = (float)m.Radius * 2f;
                Box(PrimitiveType.Cylinder, "danger", new Color(0.55f, 0.18f, 0.15f), t, new Vector3(r, 0.005f, r), new Vector3(0f, 0.005f, 0f));
            }
            switch (m.Look)
            {
                case "pointes":
                    Box(PrimitiveType.Cube, "dalle", color, t, new Vector3(l, h, w), new Vector3(0f, h / 2f, 0f));
                    if (m.Armed)
                        for (int i = 0; i < 9; i++)
                            Box(PrimitiveType.Cylinder, "trou " + i, Dark, t, new Vector3(0.12f, 0.01f, 0.12f), new Vector3((i % 3 - 1) * l * 0.3f, h + 0.005f, (i / 3 - 1) * w * 0.3f));
                    break;
                case "flechettes":
                    Box(PrimitiveType.Cube, "fente", color, t, new Vector3(l, h, w), new Vector3(0f, 1.1f, 0f));
                    Box(PrimitiveType.Cube, "fil", new Color(0.72f, 0.5f, 0.3f), t, new Vector3(2.4f, 0.015f, 0.015f), new Vector3(0f, 0.08f, 0f));
                    break;
                case "pierres":
                    Box(PrimitiveType.Sphere, "eboulis", color, t, new Vector3(l, h * 0.5f, w), new Vector3(0f, h * 0.25f, 0f));
                    if (m.Armed) Box(PrimitiveType.Cube, "voute fendue", Dark, t, new Vector3(l * 0.8f, 0.05f, 0.1f), new Vector3(0f, 3.2f, 0f));
                    break;
                case "gaz":
                    Box(PrimitiveType.Cylinder, "bouche", color, t, new Vector3(l, h, w), new Vector3(0f, h / 2f, 0f));
                    // V3.29.0 : une vraie vapeur ; la boule verte seulement sans la matière des fumées.
                    if (m.Armed && SoftSmoke.Mist(t, t.position + Vector3.up * (h + 0.05f), Mathf.Max(l, w) * 0.6f, 10, new Color(0.55f, 0.75f, 0.4f, 0.3f), 0.8f, 0.3f, false) == null)
                        Box(PrimitiveType.Sphere, "vapeur", new Color(0.55f, 0.75f, 0.4f), t, new Vector3(l * 1.4f, 0.6f, w * 1.4f), new Vector3(0f, 0.5f, 0f));
                    break;
                case "lames":
                    Box(PrimitiveType.Cylinder, "axe", Dark, t, new Vector3(0.2f, 0.5f, 0.2f), new Vector3(0f, 0.5f, 0f));
                    for (int i = 0; i < 3; i++)
                    {
                        Transform blade = Box(PrimitiveType.Cube, "lame " + i, color, t, new Vector3(l, w, 0.25f), new Vector3(0f, 0.9f, 0f));
                        blade.localRotation = Quaternion.Euler(0f, i * 60f, 0f);
                    }
                    break;
                case "maree":
                    Box(PrimitiveType.Cylinder, "laisse de mer", color, t, new Vector3((float)m.Radius * 2f, h, (float)m.Radius * 2f), new Vector3(0f, h / 2f, 0f));
                    break;
                default:
                    Box(PrimitiveType.Cube, "piege", color, t, new Vector3(l, h, w), new Vector3(0f, h / 2f, 0f));
                    break;
            }
        }

        private static Transform Box(PrimitiveType shape, string name, Color color, Transform parent, Vector3 scale, Vector3 position)
        {
            GameObject piece = GameObject.CreatePrimitive(shape);
            piece.name = name;
            Object.Destroy(piece.GetComponent<Collider>());
            piece.GetComponent<Renderer>().sharedMaterial = MaterialFor(color);
            piece.transform.SetParent(parent, false);
            piece.transform.localScale = scale;
            piece.transform.localPosition = position;
            return piece.transform;
        }

        private static Material MaterialFor(Color color)
        {
            Material m;
            if (Materials.TryGetValue(color, out m) && m != null) return m;
            m = ArenaView.MakeMaterial(color);
            Materials[color] = m;
            return m;
        }
    }
}
