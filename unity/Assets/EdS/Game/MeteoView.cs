using System.Collections.Generic;
using EdS.Data.Zones;
using EdS.Runtime;
using EdS.World;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.24.5 (« une météo qui compte », décision de Damien du 19 décembre 2026) : la foudre, la crue et l'incendie en formes simples.
    /// <list type="bullet">
    /// <item>Le champ qui brûle : une dalle par case (blé doré, flammes qui dansent et fumée qui monte sur une case en feu, terre noire
    /// d'une case perdue, paille mouillée d'une case éteinte, chaume d'une case fauchée), les puits (margelle et seau) et le seau plein que
    /// porte le héros ; manqué, le champ noir se voit pendant les conséquences de l'événement.</item>
    /// <item>La crue : une nappe d'eau brune, plus haute que la rivière, qui ondule sur chaque gué en crue ; après la crue, les épaves sur la
    /// berge (planches, tonneau).</item>
    /// <item>La foudre : un trait blanc qui tombe du ciel sur la pierre levée frappée, et un éclat de lumière.</item>
    /// </list>
    /// Affichage seulement : les règles sont dans le monde (<c>WorldSession.Fire</c>, <c>WorldSession.Floods</c>).
    /// </summary>
    public sealed class MeteoView
    {
        private static readonly Dictionary<Color, Material> Materials = new Dictionary<Color, Material>();
        private static readonly Color Wheat = new Color(0.82f, 0.68f, 0.34f), Flame = new Color(1f, 0.45f, 0.08f), FlameCore = new Color(1f, 0.82f, 0.3f),
            Smoke = new Color(0.32f, 0.31f, 0.3f), Charred = new Color(0.1f, 0.09f, 0.08f), Wet = new Color(0.28f, 0.22f, 0.15f), Stubble = new Color(0.72f, 0.64f, 0.42f),
            Stone = new Color(0.5f, 0.5f, 0.48f), Wood = new Color(0.45f, 0.32f, 0.2f), Flood = new Color(0.36f, 0.3f, 0.2f), Bolt = new Color(0.92f, 0.95f, 1f);

        private sealed class Cell
        {
            public Transform Slab;
            public Transform[] Flames;
            public Transform[] Smokes;
            public FireCellState State = (FireCellState)(-1);
        }

        private readonly GameObject _root;
        private GameObject _field;
        private string _fieldKey;
        private readonly List<Cell> _cells = new List<Cell>();
        private readonly List<Transform> _wells = new List<Transform>();
        private Transform _bucket;
        private readonly Dictionary<string, Transform> _fords = new Dictionary<string, Transform>();
        private readonly Dictionary<string, Transform> _wrecks = new Dictionary<string, Transform>();
        private readonly List<string> _gone = new List<string>();
        private Transform _bolt;
        private Light _flash;
        private float _boltLeft;
        private (double X, double Z) _lastStrike;
        private bool _hadStrike;
        private long _lastStrikeMinute = -1;
        private float _time;

        public MeteoView()
        {
            _root = new GameObject("Météo qui compte (V3.24.5)");
        }

        public void Destroy()
        {
            if (_root != null) Object.Destroy(_root);
            _cells.Clear();
            _wells.Clear();
            _fords.Clear();
            _wrecks.Clear();
        }

        /// <summary>À chaque image de l'aventure : champ qui brûle, gués en crue, épaves, foudre sur les pierres levées.</summary>
        public void Sync(AdventureSession a, Transform player, float deltaTime)
        {
            if (a == null) return;
            _time += deltaTime;
            WorldSession w = a.World;
            bool outside = w.InStoryZone && w.Definition != null && !w.Definition.Indoor && !a.InScene;
            // Les questions au monde qui coûtent (crue, épaves, conséquences de l'incendie) : quatre fois par seconde ; l'animation, à chaque image.
            _sinceQuery += deltaTime;
            bool query = _sinceQuery >= QueryInterval || outside != _wasOutside;
            if (query)
            {
                _sinceQuery = 0f;
                _wasOutside = outside;
                _aftermath = outside && w.FieldFireNow == null && w.FireEvent is WorldEventDefinition e && w.Aftermath(e.Id);
            }
            SyncField(a, w, outside, player);
            SyncFords(a, outside, query);
            SyncWrecks(w, outside, query);
            SyncBolt(a, outside, deltaTime);
        }

        private const float QueryInterval = 0.25f;
        private float _sinceQuery = float.MaxValue;
        private bool _wasOutside;
        private bool _aftermath;

        // --- Le champ qui brûle --------------------------------------------------------------------------------------------------

        private void SyncField(AdventureSession a, WorldSession w, bool outside, Transform player)
        {
            FieldFire fire = outside ? w.FieldFireNow : null;
            WorldEventDefinition e = outside ? w.FireEvent : null;
            bool aftermath = e != null && fire == null && _aftermath;
            WorldEventFire field = fire != null ? fire.Field : aftermath ? e.Fire : null;
            if (field == null)
            {
                if (_field != null) ForgetField();
                if (_bucket != null) _bucket.gameObject.SetActive(false);
                return;
            }
            string key = e.Id + "/" + field.Columns + "x" + field.Rows;
            if (_field == null || _fieldKey != key) BuildField(field, key);
            for (int i = 0; i < _cells.Count; i++)
            {
                FireCellState state = fire != null ? fire.CellState(i) : FireCellState.Burnt;
                Cell c = _cells[i];
                if (c.State != state)
                {
                    c.State = state;
                    c.Slab.GetComponent<Renderer>().sharedMaterial = MaterialFor(state switch
                    {
                        FireCellState.Green => Wheat,
                        FireCellState.Burning => Charred,
                        FireCellState.Burnt => Charred,
                        FireCellState.Doused => Wet,
                        _ => Stubble,
                    });
                    float h = state == FireCellState.Green ? 0.9f : state == FireCellState.Cut ? 0.15f : 0.05f;
                    Vector3 s = c.Slab.localScale;
                    c.Slab.localScale = new Vector3(s.x, h, s.z);
                    c.Slab.localPosition = new Vector3(c.Slab.localPosition.x, h * 0.5f, c.Slab.localPosition.z);
                    bool burning = state == FireCellState.Burning;
                    foreach (Transform f in c.Flames) f.gameObject.SetActive(burning);
                    bool smoking = burning || state == FireCellState.Doused;
                    foreach (Transform m in c.Smokes) m.gameObject.SetActive(smoking);
                }
                Animate(c, i);
            }
            // Le seau plein que porte le héros (à sa main droite).
            if (_bucket == null)
            {
                _bucket = Piece(PrimitiveType.Cylinder, "seau plein", Wood, _root.transform);
                _bucket.localScale = new Vector3(0.3f, 0.18f, 0.3f);
            }
            bool carrying = fire != null && fire.Bucket && player != null;
            _bucket.gameObject.SetActive(carrying);
            if (carrying) _bucket.position = player.position + player.right * 0.45f + Vector3.up * 0.75f;
        }

        private void BuildField(WorldEventFire field, string key)
        {
            ForgetField();
            _fieldKey = key;
            _field = new GameObject("Champ qui brûle");
            _field.transform.SetParent(_root.transform, false);
            float cell = Raw(field.Cell);
            for (int i = 0; i < field.Cells; i++)
            {
                EdS.Domain.Space.GroundVector center = field.CenterOf(i);
                var holder = new GameObject("case " + i).transform;
                holder.SetParent(_field.transform, false);
                holder.position = StyleWorld.OnGround(new Vector3(Raw(center.X), 0f, Raw(center.Z)));
                var c = new Cell { Slab = Piece(PrimitiveType.Cube, "dalle", Wheat, holder) };
                c.Slab.localScale = new Vector3(cell * 0.96f, 0.9f, cell * 0.96f);
                c.Flames = new Transform[3];
                for (int k = 0; k < c.Flames.Length; k++)
                {
                    Transform f = Piece(PrimitiveType.Cube, "flamme" + k, k == 0 ? FlameCore : Flame, holder);
                    f.localPosition = new Vector3((k - 1) * cell * 0.25f, 0.8f, ((k * 5) % 3 - 1) * cell * 0.2f);
                    f.localRotation = Quaternion.Euler(0f, 45f * k + 10f, 0f);
                    f.gameObject.SetActive(false);
                    c.Flames[k] = f;
                }
                c.Smokes = new Transform[3];
                for (int k = 0; k < c.Smokes.Length; k++)
                {
                    Transform m = Piece(PrimitiveType.Sphere, "fumee" + k, Smoke, holder);
                    m.localPosition = new Vector3(0f, 1.5f + k * 1.4f, 0f);
                    m.gameObject.SetActive(false);
                    c.Smokes[k] = m;
                }
                _cells.Add(c);
            }
            for (int i = 0; i < field.Wells.Count; i++)
            {
                EdS.Domain.Space.GroundVector at = field.Wells[i];
                var well = new GameObject("puits " + i).transform;
                well.SetParent(_field.transform, false);
                well.position = StyleWorld.OnGround(new Vector3(Raw(at.X), 0f, Raw(at.Z)));
                Transform rim = Piece(PrimitiveType.Cylinder, "margelle", Stone, well);
                rim.localScale = new Vector3(1.4f, 0.4f, 1.4f);
                rim.localPosition = new Vector3(0f, 0.4f, 0f);
                Transform water = Piece(PrimitiveType.Cylinder, "eau", Flood, well);
                water.localScale = new Vector3(1.1f, 0.02f, 1.1f);
                water.localPosition = new Vector3(0f, 0.78f, 0f);
                Transform pail = Piece(PrimitiveType.Cylinder, "seau", Wood, well);
                pail.localScale = new Vector3(0.3f, 0.18f, 0.3f);
                pail.localPosition = new Vector3(0.6f, 0.95f, 0f);
                _wells.Add(well);
            }
        }

        private void Animate(Cell c, int i)
        {
            if (c.State == FireCellState.Burning)
                for (int k = 0; k < c.Flames.Length; k++)
                {
                    float beat = 0.75f + 0.35f * Mathf.Sin(_time * (7f + k * 1.3f) + i * 0.7f);
                    c.Flames[k].localScale = new Vector3(0.6f * beat, 1.6f * beat + 0.2f * k, 0.6f * beat);
                }
            if (c.State == FireCellState.Burning || c.State == FireCellState.Doused)
                for (int k = 0; k < c.Smokes.Length; k++)
                {
                    float rise = Mathf.Repeat(_time * 0.6f + k / 3f + i * 0.13f, 1f);
                    Transform m = c.Smokes[k];
                    m.localPosition = new Vector3(Mathf.Sin(_time * 0.5f + k) * 0.6f, 1.2f + rise * 5f, Mathf.Cos(_time * 0.4f + k) * 0.6f);
                    float size = (c.State == FireCellState.Doused ? 0.6f : 1f) * (0.8f + rise * 1.6f);
                    m.localScale = new Vector3(size, size, size);
                }
        }

        private void ForgetField()
        {
            if (_field != null) Object.Destroy(_field);
            _field = null;
            _fieldKey = null;
            _cells.Clear();
            _wells.Clear();
        }

        // --- La crue -----------------------------------------------------------------------------------------------------------

        private void SyncFords(AdventureSession a, bool outside, bool query)
        {
            if (!query)
            {
                int k = 0;
                foreach (Transform water in _fords.Values)
                    if (water != null)
                    {
                        Vector3 p = water.localPosition;
                        water.localPosition = new Vector3(p.x, 0.55f + 0.08f * Mathf.Sin(_time * 1.7f + k++), p.z);
                    }
                return;
            }
            IReadOnlyList<IReadOnlyList<(double X, double Z)>> fords = outside ? a.FloodedFords() : null;
            _gone.Clear();
            _gone.AddRange(_fords.Keys);
            if (fords != null)
                for (int i = 0; i < fords.Count; i++)
                {
                    IReadOnlyList<(double X, double Z)> strip = fords[i];
                    if (strip.Count < 4) continue;
                    string key = strip[0].X.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "/" + strip[0].Z.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
                    _gone.Remove(key);
                    if (!_fords.TryGetValue(key, out Transform water) || water == null) _fords[key] = water = BuildFord(strip);
                    Vector3 p = water.localPosition;
                    water.localPosition = new Vector3(p.x, 0.55f + 0.08f * Mathf.Sin(_time * 1.7f + i), p.z);
                }
            foreach (string key in _gone)
            {
                if (_fords[key] != null) Object.Destroy(_fords[key].parent.gameObject);
                _fords.Remove(key);
            }
        }

        /// <summary>Une nappe d'eau brune sur la bande du gué, un peu plus large et plus longue qu'elle.</summary>
        private Transform BuildFord(IReadOnlyList<(double X, double Z)> strip)
        {
            double cx = 0, cz = 0;
            for (int i = 0; i < strip.Count; i++) { cx += strip[i].X; cz += strip[i].Z; }
            cx /= strip.Count;
            cz /= strip.Count;
            float a = Length(strip[0], strip[1]), b = Length(strip[1], strip[2]);
            (double X, double Z) along = a >= b ? (strip[1].X - strip[0].X, strip[1].Z - strip[0].Z) : (strip[2].X - strip[1].X, strip[2].Z - strip[1].Z);
            float yaw = Mathf.Atan2((float)along.X, (float)along.Z) * Mathf.Rad2Deg;
            var holder = new GameObject("gué en crue").transform;
            holder.SetParent(_root.transform, false);
            holder.position = StyleWorld.OnGround(new Vector3((float)cx, 0f, (float)cz));
            holder.rotation = Quaternion.Euler(0f, yaw, 0f);
            Transform water = Piece(PrimitiveType.Cube, "eau brune", Flood, holder);
            water.localScale = new Vector3(Mathf.Min(a, b) + 3f, 0.08f, Mathf.Max(a, b) + 4f);
            water.localPosition = new Vector3(0f, 0.55f, 0f);
            return water;
        }

        private void SyncWrecks(WorldSession w, bool outside, bool query)
        {
            if (!query) return;
            IReadOnlyList<WreckView> wrecks = outside ? w.Wrecks : null;
            _gone.Clear();
            _gone.AddRange(_wrecks.Keys);
            if (wrecks != null)
                for (int i = 0; i < wrecks.Count; i++)
                {
                    WreckView v = wrecks[i];
                    _gone.Remove(v.Wreck.Id);
                    if (!_wrecks.ContainsKey(v.Wreck.Id)) _wrecks[v.Wreck.Id] = BuildWreck(v);
                }
            foreach (string key in _gone)
            {
                if (_wrecks[key] != null) Object.Destroy(_wrecks[key].gameObject);
                _wrecks.Remove(key);
            }
        }

        private Transform BuildWreck(WreckView v)
        {
            var holder = new GameObject("épave " + v.Wreck.Id).transform;
            holder.SetParent(_root.transform, false);
            holder.position = StyleWorld.OnGround(new Vector3(Raw(v.Wreck.At.X), 0f, Raw(v.Wreck.At.Z)));
            for (int k = 0; k < 3; k++)
            {
                Transform plank = Piece(PrimitiveType.Cube, "planche" + k, Wood, holder);
                plank.localScale = new Vector3(0.25f, 0.08f, 1.8f - 0.3f * k);
                plank.localPosition = new Vector3(-0.4f + 0.35f * k, 0.06f + 0.08f * k, 0.1f * k);
                plank.localRotation = Quaternion.Euler(0f, 25f * k - 20f, 4f * k);
            }
            Transform barrel = Piece(PrimitiveType.Cylinder, "tonneau", Wood, holder);
            barrel.localScale = new Vector3(0.6f, 0.4f, 0.6f);
            barrel.localPosition = new Vector3(0.8f, 0.3f, -0.5f);
            barrel.localRotation = Quaternion.Euler(90f, 30f, 0f);
            return holder;
        }

        // --- La foudre ---------------------------------------------------------------------------------------------------------

        private void SyncBolt(AdventureSession a, bool outside, float deltaTime)
        {
            (double X, double Z)? strike = outside ? a.StoneStrike : null;
            long minute = a.World.Zone.Time.Day * 1440L + a.World.Zone.Time.Minute;
            // Relecture indépendante de la PR #409 : comparaison champ par champ (aucune boîte par image).
            if (strike.HasValue && (minute != _lastStrikeMinute || !_hadStrike || strike.Value.X != _lastStrike.X || strike.Value.Z != _lastStrike.Z))
            {
                (double X, double Z) s = strike.Value;
                _lastStrikeMinute = minute;
                _lastStrike = s;
                _hadStrike = true;
                if (_bolt == null)
                {
                    _bolt = Piece(PrimitiveType.Cube, "éclair", Bolt, _root.transform);
                    var light = new GameObject("éclat de la foudre");
                    light.transform.SetParent(_bolt, false);
                    _flash = light.AddComponent<Light>();
                    if (_flash != null)
                    {
                        _flash.type = LightType.Point;
                        _flash.color = Bolt;
                        _flash.range = 60f;
                    }
                }
                Vector3 ground = StyleWorld.OnGround(new Vector3((float)s.X, 0f, (float)s.Z));
                _bolt.position = ground + Vector3.up * 30f;
                _bolt.localScale = new Vector3(0.25f, 60f, 0.25f);
                _bolt.rotation = Quaternion.Euler(4f * Mathf.Sin(minute), 0f, 3f * Mathf.Cos(minute));
                _boltLeft = 0.3f;
            }
            if (_bolt == null) return;
            _boltLeft -= deltaTime;
            bool shown = _boltLeft > 0f;
            _bolt.gameObject.SetActive(shown);
            if (_flash != null) _flash.intensity = shown ? 8f * (_boltLeft / 0.3f) : 0f;
        }

        // --- Formes ------------------------------------------------------------------------------------------------------------

        private static float Length((double X, double Z) a, (double X, double Z) b) =>
            (float)System.Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z));

        private static Transform Piece(PrimitiveType shape, string name, Color color, Transform parent)
        {
            GameObject piece = GameObject.CreatePrimitive(shape);
            piece.name = name;
            Object.Destroy(piece.GetComponent<Collider>());
            Renderer renderer = piece.GetComponent<Renderer>();
            renderer.sharedMaterial = MaterialFor(color);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            piece.transform.SetParent(parent, false);
            return piece.transform;
        }

        private static float Raw(EdS.Domain.Numerics.Fixed f) => f.Raw / 10000f;

        private static Material MaterialFor(Color color)
        {
            if (Materials.TryGetValue(color, out Material m) && m != null) return m;
            m = ArenaView.MakeMaterial(color);
            Materials[color] = m;
            return m;
        }
    }
}
