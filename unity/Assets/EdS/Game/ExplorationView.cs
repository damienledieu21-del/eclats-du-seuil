using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.19 : l'exploration récompensée dans la scène (affichage seulement, d'après <see cref="AdventureSession.ExplorationMarks"/>) : trésors
    /// (coffre, cache, urne, sac, reliquaire, bourse ; ouverts, le couvercle levé), pierres gravées, éléments des énigmes (leviers abaissés,
    /// plaques allumées, pierres tournées, mots, symboles choisis ou associés, cloches, braseros), traces des pistes (empreintes, branches,
    /// sang, poils, griffures, terre) et tanières. Formes simples en attendant des modèles (liste dans la PR du V3.19) ; tailles et couleurs
    /// par des règles pures testées (<see cref="ExplorationLooks"/>). Une marque n'est reconstruite que si son état change.
    /// </summary>
    public sealed class ExplorationView
    {
        private static readonly Dictionary<Color, Material> Materials = new Dictionary<Color, Material>();
        private static readonly Color Iron = new Color(0.25f, 0.25f, 0.27f), Gold = new Color(0.86f, 0.68f, 0.3f), Flame = new Color(1f, 0.55f, 0.15f);

        private sealed class Shown
        {
            public GameObject Root;
            public string State;
        }

        private readonly GameObject _root;
        private readonly Dictionary<string, Shown> _shown = new Dictionary<string, Shown>();
        private readonly HashSet<string> _seen = new HashSet<string>();
        private readonly List<string> _gone = new List<string>();
        private float _sinceSync;

        public ExplorationView()
        {
            _root = new GameObject("Exploration (V3.19)");
        }

        public void Destroy()
        {
            foreach (Shown s in _shown.Values) if (s.Root != null) Object.Destroy(s.Root);
            _shown.Clear();
            if (_root != null) Object.Destroy(_root);
        }

        /// <summary>À chaque image de l'aventure (les marques sont relues quatre fois par seconde au plus) : construit, change, défait.</summary>
        public void Sync(AdventureSession a, Vector3 camera, float deltaTime)
        {
            if (a == null) return;
            _sinceSync += deltaTime;
            if (_sinceSync < 0.25f && _shown.Count > 0) return;
            _sinceSync = 0f;
            IReadOnlyList<ExplorationMark> marks = a.ExplorationMarks(camera.x, camera.z);
            _seen.Clear();
            for (int i = 0; i < marks.Count; i++)
            {
                ExplorationMark m = marks[i];
                _seen.Add(m.Key);
                Shown s;
                if (_shown.TryGetValue(m.Key, out s) && s.State == m.State && s.Root != null) continue;
                if (s != null && s.Root != null) Object.Destroy(s.Root);
                _shown[m.Key] = new Shown { Root = Build(m), State = m.State };
            }
            _gone.Clear();
            foreach (string key in _shown.Keys) if (!_seen.Contains(key)) _gone.Add(key);
            foreach (string key in _gone)
            {
                if (_shown[key].Root != null) Object.Destroy(_shown[key].Root);
                _shown.Remove(key);
            }
        }

        private GameObject Build(ExplorationMark m)
        {
            var holder = new GameObject("Exploration " + m.Key);
            holder.transform.SetParent(_root.transform, false);
            holder.transform.position = StyleWorld.OnGround(new Vector3((float)m.X, 0f, (float)m.Z));
            holder.transform.rotation = Quaternion.Euler(0f, (float)m.Yaw, 0f);
            var size = ExplorationLooks.Size(m.Kind, m.Look);
            float l = (float)size.Length, w = (float)size.Width, h = (float)size.Height;
            var c = ExplorationLooks.Color(m.Kind, m.Look, m.Value, m.Active);
            Color color = new Color((float)c.R, (float)c.G, (float)c.B);
            Transform t = holder.transform;
            switch (m.Kind)
            {
                case ExplorationMarkKind.Treasure:
                case ExplorationMarkKind.TreasureOpened:
                    Treasure(t, m, l, w, h, color);
                    break;
                case ExplorationMarkKind.Stone:
                case ExplorationMarkKind.StoneRead:
                    Box(PrimitiveType.Cube, "stele", color, t, new Vector3(l, h, w), new Vector3(0f, h / 2f, 0f));
                    Box(PrimitiveType.Cube, "socle", color * 0.8f, t, new Vector3(l * 1.3f, 0.2f, w * 1.6f), new Vector3(0f, 0.1f, 0f));
                    if (m.Kind == ExplorationMarkKind.StoneRead) Box(PrimitiveType.Cube, "signes", Gold, t, new Vector3(l * 0.6f, h * 0.35f, 0.02f), new Vector3(0f, h * 0.6f, w / 2f + 0.01f));
                    break;
                case ExplorationMarkKind.PuzzleElement:
                    Element(t, m, l, w, h, color);
                    break;
                case ExplorationMarkKind.Den:
                    Box(PrimitiveType.Sphere, "taniere", color, t, new Vector3(l, h * 2f, w), Vector3.zero);
                    Box(PrimitiveType.Sphere, "entree", new Color(0.05f, 0.04f, 0.03f), t, new Vector3(l * 0.45f, h * 0.9f, 0.4f), new Vector3(0f, h * 0.35f, w / 2f - 0.1f));
                    break;
                default:
                    Trace(t, m, l, w, h, color);
                    break;
            }
            return holder;
        }

        private static void Treasure(Transform t, ExplorationMark m, float l, float w, float h, Color color)
        {
            bool open = m.Kind == ExplorationMarkKind.TreasureOpened;
            switch (m.Look)
            {
                case "urne":
                    Box(PrimitiveType.Cylinder, "urne", color, t, new Vector3(l, h / 2f, w), new Vector3(0f, h / 2f, 0f));
                    if (!open) Box(PrimitiveType.Sphere, "bouchon", color * 0.7f, t, new Vector3(l * 0.5f, 0.12f, w * 0.5f), new Vector3(0f, h, 0f));
                    break;
                case "sac":
                case "bourse":
                    Box(PrimitiveType.Sphere, m.Look, open ? color * 0.6f : color, t, new Vector3(l, open ? h * 0.4f : h, w), new Vector3(0f, h / 2f, 0f));
                    break;
                case "cache":
                    Box(PrimitiveType.Cube, "dalle", new Color(0.5f, 0.48f, 0.44f), t, new Vector3(l, 0.12f, w), new Vector3(open ? l * 0.6f : 0f, 0.06f, 0f));
                    if (open) Box(PrimitiveType.Cube, "trou", new Color(0.08f, 0.06f, 0.05f), t, new Vector3(l * 0.8f, 0.02f, w * 0.8f), new Vector3(0f, 0.01f, 0f));
                    break;
                default:   // coffre, reliquaire
                    Box(PrimitiveType.Cube, "corps", color, t, new Vector3(l, h * 0.6f, w), new Vector3(0f, h * 0.3f, 0f));
                    Box(PrimitiveType.Cube, "cercle", Iron, t, new Vector3(l * 1.02f, 0.06f, w * 1.02f), new Vector3(0f, h * 0.45f, 0f));
                    Transform lid = Box(PrimitiveType.Cube, "couvercle", color * 0.85f, t, new Vector3(l, h * 0.3f, w), new Vector3(0f, h * 0.75f, 0f));
                    if (open)
                    {
                        lid.localRotation = Quaternion.Euler(-70f, 0f, 0f);
                        lid.localPosition = new Vector3(0f, h * 0.85f, -w * 0.45f);
                    }
                    else Box(PrimitiveType.Cube, "serrure", Gold, t, new Vector3(0.12f, 0.14f, 0.04f), new Vector3(0f, h * 0.55f, w / 2f + 0.02f));
                    break;
            }
        }

        private static void Element(Transform t, ExplorationMark m, float l, float w, float h, Color color)
        {
            switch (m.Look)
            {
                case "leviers":
                    Box(PrimitiveType.Cube, "socle", Iron, t, new Vector3(0.5f, 0.25f, 0.5f), new Vector3(0f, 0.12f, 0f));
                    Transform arm = Box(PrimitiveType.Cylinder, "levier", color, t, new Vector3(0.1f, h / 2f, 0.1f), new Vector3(0f, 0.25f + h / 2f, 0f));
                    arm.localRotation = Quaternion.Euler(m.Value > 0 ? 50f : -30f, 0f, 0f);   // abaissé dans l'ordre en cours
                    break;
                case "plaques":
                    Box(PrimitiveType.Cube, "dalle", color, t, new Vector3(l, h, w), new Vector3(0f, h / 2f, 0f));
                    break;
                case "pierres":
                {
                    // La pierre tourne sur son socle : la couronne gravée regarde l'une des faces (un quart de tour par face pour quatre).
                    var pivot = new GameObject("pivot");
                    pivot.transform.SetParent(t, false);
                    pivot.transform.localRotation = Quaternion.Euler(0f, m.Faces > 0 ? m.Value * 360f / m.Faces : 0f, 0f);
                    Box(PrimitiveType.Cylinder, "pierre", new Color(0.5f, 0.48f, 0.45f), pivot.transform, new Vector3(l, h / 2f, w), new Vector3(0f, h / 2f, 0f));
                    Box(PrimitiveType.Cube, "couronne", color, pivot.transform, new Vector3(l * 0.5f, 0.3f, 0.12f), new Vector3(0f, h * 0.7f, w / 2f + 0.04f));
                    break;
                }
                case "cloches":
                    Box(PrimitiveType.Cylinder, "poteau", Iron, t, new Vector3(0.12f, h / 2f, 0.12f), new Vector3(0f, h / 2f, 0f));
                    Box(PrimitiveType.Sphere, "cloche", m.Value > 0 ? Gold : color, t, new Vector3(l, l * 0.9f, w), new Vector3(0f, h * 0.75f, 0f));
                    break;
                case "braseros":
                    Box(PrimitiveType.Cylinder, "vasque", Iron, t, new Vector3(l, h / 2f, w), new Vector3(0f, h / 2f, 0f));
                    if (m.Value > 0) Box(PrimitiveType.Sphere, "flamme", Flame, t, new Vector3(l * 0.6f, 0.6f, w * 0.6f), new Vector3(0f, h + 0.2f, 0f));
                    break;
                default:   // phrase, symboles : une petite stèle, colorée quand elle compte (choisie, associée, dite)
                    Box(PrimitiveType.Cube, "pierre", new Color(0.42f, 0.4f, 0.38f), t, new Vector3(l, h, w), new Vector3(0f, h / 2f, 0f));
                    Box(PrimitiveType.Cube, "signe", color, t, new Vector3(l * 0.6f, h * 0.4f, 0.03f), new Vector3(0f, h * 0.6f, w / 2f + 0.02f));
                    break;
            }
        }

        private static void Trace(Transform t, ExplorationMark m, float l, float w, float h, Color color)
        {
            switch (m.Look)
            {
                case "branches":
                    for (int i = 0; i < 3; i++)
                        Box(PrimitiveType.Cylinder, "branche" + i, color, t, new Vector3(0.06f, l / 2f, 0.06f), new Vector3((i - 1) * 0.25f, h * 0.5f, 0f))
                            .localRotation = Quaternion.Euler(0f, 0f, 60f + 25f * i);
                    break;
                case "griffures":
                    Box(PrimitiveType.Cylinder, "tronc", new Color(0.35f, 0.25f, 0.16f), t, new Vector3(0.6f, h, 0.6f), new Vector3(0f, h, 0f));
                    for (int i = 0; i < 4; i++)
                        Box(PrimitiveType.Cube, "sillon" + i, new Color(0.75f, 0.62f, 0.45f), t, new Vector3(0.04f, 0.6f, 0.02f), new Vector3(-0.15f + i * 0.1f, h * 1.1f, 0.31f));
                    break;
                case "empreintes":
                    for (int i = 0; i < 4; i++)
                        Box(PrimitiveType.Cylinder, "empreinte" + i, color, t, new Vector3(0.22f, 0.01f, 0.28f), new Vector3((i % 2 == 0 ? -0.15f : 0.15f), 0.02f, -l / 2f + i * l / 3f));
                    break;
                default:   // sang, poils, terre : une tache au sol
                    Box(m.Look == "poils" ? PrimitiveType.Sphere : PrimitiveType.Cylinder, m.Look, color, t, new Vector3(l, Mathf.Max(h, 0.01f), w), new Vector3(0f, Mathf.Max(h, 0.01f) / 2f, 0f));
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
