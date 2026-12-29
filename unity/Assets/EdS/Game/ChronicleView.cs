using System.Collections.Generic;
using EdS.Data.Chronicle;
using EdS.Data.Zones;
using EdS.Runtime;
using EdS.World;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.24.2 (« les Vallons se souviennent de toi », décision de Damien du 19 décembre 2026) : en formes simples, sans modèle acheté, le
    /// panneau de la chronique sur la place du Bourg, les traces de tes choix (feux de la bande sur la crête puis un cairn, peau du loup
    /// blanc chez Gaspard, cachette vide) et la tour du hameau selon son chantier (échafaudage qui monte, puis la tour et son brasier) ; et la
    /// fenêtre de la chronique ouverte avec F au panneau. Affichage seulement : rien ne change dans le monde, aucun obstacle.
    /// </summary>
    public sealed class ChronicleView
    {
        private static readonly Dictionary<Color, Material> Materials = new Dictionary<Color, Material>();
        private static readonly Color Wood = new Color(0.45f, 0.32f, 0.2f), DarkWood = new Color(0.3f, 0.21f, 0.13f), Parchment = new Color(0.9f, 0.84f, 0.68f),
            Stone = new Color(0.58f, 0.56f, 0.52f), Ember = new Color(1f, 0.45f, 0.12f), Flame = new Color(1f, 0.78f, 0.3f), Pelt = new Color(0.92f, 0.92f, 0.88f),
            Cloth = new Color(0.4f, 0.36f, 0.3f), Ash = new Color(0.25f, 0.24f, 0.23f), Roof = new Color(0.36f, 0.2f, 0.16f);

        /// <summary>Lignes par page de la fenêtre.</summary>
        public const int PageLines = 10;

        private readonly GameObject _root;
        private GameObject _built;
        private string _key;
        private float _since = 1f;
        private float _time;
        private int _page;
        private readonly List<Light> _fires = new List<Light>();
        private readonly List<Transform> _flames = new List<Transform>();
        private readonly List<GameObject> _keepsakes = new List<GameObject>();
        private Material _stuff;

        public ChronicleView()
        {
            _root = new GameObject("Chronique du Bourg (V3.24.2)");
        }

        public void Destroy()
        {
            Forget();
            if (_root != null) Object.Destroy(_root);
        }

        /// <summary>À chaque image de l'aventure : décor refait quand sa clé change (relue deux fois par seconde), flammes animées.</summary>
        public void Sync(AdventureSession a, float deltaTime)
        {
            if (a == null || a.World == null) return;
            _time += deltaTime;
            _since += deltaTime;
            if (_since >= 0.5f)
            {
                _since = 0f;
                bool outside = a.World.InStoryZone && a.World.Definition != null && !a.InScene;
                string key = outside ? a.ChronicleDecorKey : string.Empty;
                if (key != _key)
                {
                    _key = key;
                    Rebuild(a, outside);
                }
            }
            for (int i = 0; i < _fires.Count; i++)
                if (_fires[i] != null) _fires[i].intensity = 1.6f + 0.5f * Mathf.Sin(_time * 7f + i * 1.3f) + 0.3f * Mathf.Sin(_time * 13f + i);
            for (int i = 0; i < _flames.Count; i++)
                if (_flames[i] != null)
                {
                    float s = 0.35f + 0.08f * Mathf.Sin(_time * 9f + i * 2.1f);
                    _flames[i].localScale = new Vector3(s, s * 1.6f, s);
                }
            if (!a.ChronicleOpen) _page = 0;
        }

        private void Rebuild(AdventureSession a, bool outside)
        {
            Forget();
            if (_built != null) Object.Destroy(_built);
            _fires.Clear();
            _flames.Clear();
            _built = new GameObject("Décor des souvenirs");
            _built.transform.SetParent(_root.transform, false);
            if (!outside) return;
            ZoneDefinition zone = a.World.Definition;
            if (a.ChronicleBook is ChronicleBook book && book.Board.Zone == zone.Id) Board(book.Board);
            foreach (ChronicleMark m in a.ChronicleMarks) Mark(m);
            Tower(a, zone);
        }

        // --- Le panneau de la place ------------------------------------------------------------------------------------------------

        private void Board(ChronicleBoard b)
        {
            Transform t = Anchor("panneau de la chronique", b.At, b.Facing);
            Piece(PrimitiveType.Cube, "poteau_g", DarkWood, t, new Vector3(-0.9f, 1.1f, 0f), new Vector3(0.14f, 2.2f, 0.14f));
            Piece(PrimitiveType.Cube, "poteau_d", DarkWood, t, new Vector3(0.9f, 1.1f, 0f), new Vector3(0.14f, 2.2f, 0.14f));
            Piece(PrimitiveType.Cube, "planche", Wood, t, new Vector3(0f, 1.4f, 0f), new Vector3(1.9f, 1.1f, 0.08f));
            Piece(PrimitiveType.Cube, "toit", Roof, t, new Vector3(0f, 2.1f, 0f), new Vector3(2.2f, 0.08f, 0.5f), Quaternion.Euler(12f, 0f, 0f));
            // Les feuillets cloués, côté place (les entrées de la chronique).
            for (int i = 0; i < 6; i++)
            {
                float x = -0.6f + 0.6f * (i % 3), y = 1.65f - 0.45f * (i / 3);
                Piece(PrimitiveType.Cube, "feuillet" + i, Parchment, t, new Vector3(x, y, 0.06f), new Vector3(0.42f, 0.32f, 0.01f), Quaternion.Euler(0f, 0f, (i * 7 % 5 - 2) * 2f));
            }
        }

        // --- Les traces de tes choix -----------------------------------------------------------------------------------------------

        private void Mark(ChronicleMark m)
        {
            Transform t = Anchor("trace " + m.Id, m.At, m.Facing);
            switch (m.Look)
            {
                case ChronicleMarkLook.Fires:
                    // Trois feux de camp de la bande, des couvertures autour.
                    for (int i = 0; i < 3; i++)
                    {
                        var at = new Vector3(Mathf.Cos(i * 2.1f) * 2.6f, 0f, Mathf.Sin(i * 2.1f) * 2.6f);
                        Campfire(t, at, i);
                        Piece(PrimitiveType.Cube, "couverture" + i, Cloth, t, at + new Vector3(1.1f, 0.03f, 0.4f), new Vector3(1.4f, 0.06f, 0.8f), Quaternion.Euler(0f, 40f * i, 0f));
                    }
                    Piece(PrimitiveType.Cylinder, "piquet", DarkWood, t, new Vector3(0f, 0.6f, 0f), new Vector3(0.08f, 0.6f, 0.08f));
                    break;
                case ChronicleMarkLook.Cairn:
                    // Les feux éteints : un cairn de pierres et des cendres.
                    for (int i = 0; i < 5; i++)
                        Piece(PrimitiveType.Sphere, "pierre" + i, Stone, t, new Vector3(0.05f * (i % 2), 0.25f + 0.38f * i, 0.04f * (i % 3)),
                            Vector3.one * (0.9f - 0.13f * i));
                    for (int i = 0; i < 3; i++)
                        Piece(PrimitiveType.Cylinder, "cendres" + i, Ash, t, new Vector3(Mathf.Cos(i * 2.1f) * 2.6f, 0.02f, Mathf.Sin(i * 2.1f) * 2.6f), new Vector3(0.9f, 0.02f, 0.9f));
                    break;
                case ChronicleMarkLook.Pelt:
                    // La peau du loup blanc, tendue sur son cadre.
                    Piece(PrimitiveType.Cube, "montant_g", DarkWood, t, new Vector3(-0.8f, 0.9f, 0f), new Vector3(0.08f, 1.8f, 0.08f));
                    Piece(PrimitiveType.Cube, "montant_d", DarkWood, t, new Vector3(0.8f, 0.9f, 0f), new Vector3(0.08f, 1.8f, 0.08f));
                    Piece(PrimitiveType.Cube, "traverse", DarkWood, t, new Vector3(0f, 1.75f, 0f), new Vector3(1.7f, 0.08f, 0.08f));
                    Piece(PrimitiveType.Cube, "peau", Pelt, t, new Vector3(0f, 1.05f, 0f), new Vector3(1.3f, 1.25f, 0.04f));
                    Piece(PrimitiveType.Cube, "queue", Pelt, t, new Vector3(0f, 0.3f, 0f), new Vector3(0.18f, 0.5f, 0.04f));
                    break;
                case ChronicleMarkLook.EmptyHideout:
                    Piece(PrimitiveType.Cube, "paillasse", Cloth, t, new Vector3(0f, 0.06f, 0f), new Vector3(1.8f, 0.12f, 0.8f));
                    Piece(PrimitiveType.Cube, "caisse", Wood, t, new Vector3(1.3f, 0.3f, 0.2f), new Vector3(0.6f, 0.6f, 0.6f), Quaternion.Euler(0f, 20f, 75f));
                    break;
                case ChronicleMarkLook.WeddingBench:
                    // V3.25.6 : un des bancs de la commande reste, avec sa petite plaque ; mêmes formes que le jour des noces.
                    Keepsake(t, "banc", WeddingBuild.KeptBench());
                    break;
                case ChronicleMarkLook.Horseshoes:
                    Keepsake(t, "fers", WeddingBuild.KeptHorseshoes());
                    break;
            }
        }

        /// <summary>V3.25.6 : un maillage des noces, posé sous son repère ; détruit avec lui (<see cref="Forget"/>).</summary>
        private void Keepsake(Transform anchor, string name, StallMesh built)
        {
            if (_stuff == null) _stuff = StallView.NewStuff();
            StallView.Show(built, name, anchor, _stuff, !DeviceQuality.Light);
            _keepsakes.Add(anchor.gameObject);
            SpaceView.Prop(anchor.gameObject);   // V3.27.1 : le banc s'efface devant la caméra
        }

        private void Forget()
        {
            for (int i = 0; i < _keepsakes.Count; i++)
            {
                GameObject kept = _keepsakes[i];
                StallView.Clear(ref kept);
            }
            _keepsakes.Clear();
            if (_stuff != null) Object.Destroy(_stuff);
            _stuff = null;
        }

        private void Campfire(Transform parent, Vector3 at, int i)
        {
            for (int k = 0; k < 4; k++)
                Piece(PrimitiveType.Cube, "buche" + i + k, DarkWood, parent, at + new Vector3(0f, 0.12f, 0f), new Vector3(0.9f, 0.12f, 0.12f), Quaternion.Euler(0f, 45f * k, 18f));
            Transform flame = Piece(PrimitiveType.Sphere, "flamme" + i, Flame, parent, at + new Vector3(0f, 0.45f, 0f), new Vector3(0.35f, 0.55f, 0.35f));
            _flames.Add(flame);
            Piece(PrimitiveType.Sphere, "braises" + i, Ember, parent, at + new Vector3(0f, 0.15f, 0f), new Vector3(0.55f, 0.2f, 0.55f));
            var light = new GameObject("lueur" + i).AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = at + new Vector3(0f, 1f, 0f);
            light.type = LightType.Point;
            light.color = Ember;
            light.range = 9f;
            light.shadows = LightShadows.None;
            _fires.Add(light);
        }

        // --- La tour du hameau ------------------------------------------------------------------------------------------------------

        private void Tower(AdventureSession a, ZoneDefinition zone)
        {
            RebuildPhase phase = a.World.RebuildPhaseOf(AdventureSession.TowerSite);
            if (phase == RebuildPhase.Ruin) return;
            Place place = null;
            foreach (Place p in zone.Places) if (p.Id == AdventureSession.TowerSite) place = p;
            if (place == null) return;
            float cx = (place.Min.X.Raw + place.Max.X.Raw) / 20000f, cz = (place.Min.Z.Raw + place.Max.Z.Raw) / 20000f;
            Transform t = Anchor("tour du hameau", cx, cz, 0f, 1f);
            int stage = phase == RebuildPhase.Rebuilt ? 3 : a.World.RebuildState.Of(AdventureSession.TowerSite)?.Stage ?? 0;
            // Fondations (dès l'ouverture), puis la charpente, puis le guet : la tour monte avec les paliers.
            Piece(PrimitiveType.Cube, "fondations", Stone, t, new Vector3(0f, 0.5f, 0f), new Vector3(3.4f, 1f, 3.4f));
            if (stage >= 1)
                for (int i = 0; i < 4; i++)
                {
                    float x = (i % 2) * 2.8f - 1.4f, z = (i / 2) * 2.8f - 1.4f;
                    Piece(PrimitiveType.Cube, "pilier" + i, Wood, t, new Vector3(x, 4f, z), new Vector3(0.3f, 6f, 0.3f));
                }
            if (stage >= 2) Piece(PrimitiveType.Cube, "plancher", Wood, t, new Vector3(0f, 7f, 0f), new Vector3(3.6f, 0.2f, 3.6f));
            if (phase == RebuildPhase.Rebuilt)
            {
                Piece(PrimitiveType.Cube, "garde_corps", DarkWood, t, new Vector3(0f, 7.5f, 0f), new Vector3(3.6f, 0.8f, 3.6f));
                Piece(PrimitiveType.Cube, "toit", Roof, t, new Vector3(0f, 9.2f, 0f), new Vector3(4f, 0.3f, 4f), Quaternion.Euler(0f, 45f, 0f));
                Campfire(t, new Vector3(1.6f, 7.4f, 1.6f), 9);
            }
            else
                // Encore en chantier : une échelle et des perches d'échafaudage.
                for (int i = 0; i < 2; i++)
                    Piece(PrimitiveType.Cube, "perche" + i, Wood, t, new Vector3(2.2f, 2.5f + 1.5f * stage * 0.5f, -1.5f + 3f * i), new Vector3(0.1f, 5f + stage, 0.1f));
        }

        // --- La fenêtre de la chronique ---------------------------------------------------------------------------------------------

        /// <summary>Dessine la fenêtre de la chronique (dans <c>OnGUI</c>, après <see cref="Hud.Begin"/>) ; rend vrai si elle est refermée.</summary>
        public bool DrawPanel(AdventureSession a)
        {
            if (a == null || !a.ChronicleOpen) return false;
            float w = Mathf.Min(1100f, Hud.Width - 80f), h = 760f, x = (Hud.Width - w) / 2f, y = 120f;
            Hud.Panel(new Rect(x, y, w, h), new Color(0.16f, 0.12f, 0.08f, 0.94f));
            Hud.Panel(new Rect(x + 12, y + 12, w - 24, h - 24), new Color(0.82f, 0.75f, 0.58f, 0.25f));
            Hud.Title(new Rect(x + 30, y + 22, w - 60, 48), a.ChronicleTitle);
            IReadOnlyList<ChronicleLine> lines = a.ChronicleShownLines;
            if (lines.Count == 0) Hud.Text(new Rect(x + 30, y + 90, w - 60, 60), a.Text("text.v3242.chronique.vide"));
            int pages = Mathf.Max(1, (lines.Count + PageLines - 1) / PageLines);
            _page = Mathf.Clamp(_page, 0, pages - 1);
            for (int i = 0; i < PageLines; i++)
            {
                int k = _page * PageLines + i;
                if (k >= lines.Count) break;
                Hud.Text(new Rect(x + 30, y + 86 + i * 58, w - 60, 56), Hud.Plain(lines[k].Text));
            }
            bool closed = false;
            if (pages > 1)
            {
                if (Hud.Button(new Rect(x + 30, y + h - 66, 120, 44), "◀", _page > 0)) _page--;
                Hud.Small(new Rect(x + 170, y + h - 58, 140, 30), (_page + 1) + " / " + pages);
                if (Hud.Button(new Rect(x + 300, y + h - 66, 120, 44), "▶", _page < pages - 1)) _page++;
            }
            if (Hud.Button(new Rect(x + w - 190, y + h - 66, 160, 44), a.Text("text.v3242.chronique.fermer"), true))
            {
                a.CloseChronicle();
                closed = true;
            }
            return closed;
        }

        // --- Formes ------------------------------------------------------------------------------------------------------------------

        private Transform Anchor(string name, EdS.Domain.Space.GroundVector at, EdS.Domain.Space.GroundVector facing) =>
            Anchor(name, at.X.Raw / 10000f, at.Z.Raw / 10000f, facing.X.Raw / 10000f, facing.Z.Raw / 10000f);

        private Transform Anchor(string name, float x, float z, float fx, float fz)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_built.transform, false);
            go.transform.position = StyleWorld.OnGround(new Vector3(x, 0f, z));
            go.transform.rotation = Quaternion.LookRotation(new Vector3(fx, 0f, fz));
            return go.transform;
        }

        private static Transform Piece(PrimitiveType shape, string name, Color color, Transform parent, Vector3 at, Vector3 scale, Quaternion? rotation = null)
        {
            GameObject piece = GameObject.CreatePrimitive(shape);
            piece.name = name;
            Object.Destroy(piece.GetComponent<Collider>());
            Renderer renderer = piece.GetComponent<Renderer>();
            renderer.sharedMaterial = MaterialFor(color);
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = at;
            piece.transform.localScale = scale;
            if (rotation is Quaternion r) piece.transform.localRotation = r;
            return piece.transform;
        }

        private static Material MaterialFor(Color color)
        {
            if (Materials.TryGetValue(color, out Material m) && m != null) return m;
            m = ArenaView.MakeMaterial(color);
            Materials[color] = m;
            return m;
        }
    }
}
