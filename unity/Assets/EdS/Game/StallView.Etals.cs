using System.Collections.Generic;
using System.Text;
using EdS.Data.Saves;
using EdS.Data.Stalls;
using EdS.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdS.Game
{
    /// <summary>
    /// Essai du 22 décembre 2026 (« quatre poteaux, un toit, une table orange vide, et une pancarte blanche sans rien dessus ») : les étals des
    /// échoppes du joueur. La charpente, la bâche, la nappe, la pancarte peinte et les pièces en vente viennent de <see cref="StallBuild"/> et
    /// <see cref="StallLooks"/> (portables, testés) ; ici, seulement leur pose. Un étal tient en quelques maillages d'une même matière (l'image
    /// <see cref="StallAtlas"/>) ; les modèles du lot C qui existent (pains, fioles, meubles en petit, outils) sont partagés et plafonnés
    /// (<see cref="StallBudget"/>), et leur forme du code les remplace s'ils manquent. Rien n'est refait tant que rien ne change ; au plus un
    /// étal est refait par image. Aucun obstacle, aucune règle.
    /// </summary>
    public sealed partial class StallView
    {
        /// <summary>Lueur des lanternes (celle des lanternes du Bourg) et vitre éteinte.</summary>
        internal static readonly Color LanternLight = new Color(1f, 0.74f, 0.42f), LanternOff = new Color(0.5f, 0.46f, 0.38f);

        private const float LanternRange = 6.5f, LanternReach = 40f;

        /// <summary>Un étal affiché : sa charpente et sa bâche, ses pièces et outils à part (refaits seuls quand un client achète).</summary>
        private sealed class Stand
        {
            public ArtisanStall Def;
            public string FrameKey, GoodsKey, YardKey;           // ce qui est montré
            public string FrameWanted, GoodsWanted, YardWanted;  // ce que dit l'état du jeu
            public SavedStall State;
            public bool Master;
            public GameObject Frame, Roof, Goods, Yard;
            public Light Lantern;
            public StallPaths? Paths;   // chemins de ses clients
            public Vector3 At;
            public bool Near;
            public float Distance;
        }

        private readonly List<Stand> _stands = new List<Stand>();
        private readonly List<Stand> _byDistance = new List<Stand>();
        private readonly Dictionary<(string Code, Color Tint), Material> _tinted = new Dictionary<(string, Color), Material>();
        private readonly Dictionary<string, GameObject> _copies = new Dictionary<string, GameObject>();
        // Revue Codex de la PR #424 : modèles du lot C vraiment au catalogue, demandés une fois chacun puis gardés, pour ce catalogue-là.
        private readonly Dictionary<string, bool> _ready = new Dictionary<string, bool>();
        private object _readyCatalog, _readyModels;
        private System.Func<string, bool> _isReady;
        private Transform _snowRoot;
        private Material _stuff, _glass;
        private StallBudget _budget;
        private float _since = 1f, _lampsShown = -1f, _forceShown = -1f;
        private string _zone;

        // Relecture indépendante de la PR #408 : les clés ne se refont (chaînes) que si l'état des échoppes, la zone ou le catalogue changent de
        // référence (l'état sauvegardé est immuable : remplacé à chaque changement).
        private object _keyState, _keyZone, _keyBook;
        private bool _keyOutside, _keyed;

        private static readonly System.Comparison<Stand> Nearest = (a, b) => a.Distance.CompareTo(b.Distance);

        /// <summary>Ce qui prend la neige l'hiver (bâches, décor posé dehors), pour <see cref="SnowCover"/> ; jamais les pièces, à l'abri.</summary>
        public Transform SnowRoot => _snowRoot;

        /// <summary>Les bâches montrées, pour la neige qui tombe (<c>StyleWeather.Shelter</c>) ; une nouvelle liste quand elles changent.</summary>
        public IReadOnlyList<(string Id, IReadOnlyList<(double X, double Z)> Points)> Covers { get; private set; }

        private void Stalls(AdventureSession a, float deltaTime)
        {
            _since += deltaTime;
            if (_since >= 0.5f)
            {
                _since = 0f;
                Read(a);
                Catalog();
                Measure();
            }
            foreach (Stand s in _stands)
                if (Refresh(s)) break;   // au plus un étal refait par image
            Lanterns();
        }

        /// <summary>Ce que chaque étal doit montrer, d'après l'état du jeu (deux fois par seconde, et seulement s'il a changé).</summary>
        private void Read(AdventureSession a)
        {
            bool outside = a.World.InStoryZone && a.World.Definition != null && !a.InScene && a.StallsBook != null;
            if (_keyed && outside == _keyOutside && ReferenceEquals(_keyState, a.World.StallsState) && ReferenceEquals(_keyZone, a.World.Definition)
                && ReferenceEquals(_keyBook, a.StallsBook)) return;
            bool samePlace = _keyed && outside == _keyOutside && ReferenceEquals(_keyBook, a.StallsBook) && (!outside || _zone == a.World.Definition.Id);
            _keyed = true;
            _keyOutside = outside;
            _keyState = a.World.StallsState;
            _keyZone = a.World.Definition;
            _keyBook = a.StallsBook;
            if (!samePlace)
            {
                Forget();
                _zone = outside ? a.World.Definition.Id : null;
                if (!outside) return;
                _budget = StallBudget.For(Application.isMobilePlatform ? DeviceTier.Phone : DeviceQuality.Tier);
                foreach (ArtisanStall def in a.StallsBook.Stalls)
                    if (def.Zone == _zone)
                        _stands.Add(new Stand { Def = def, At = StyleWorld.OnGround(new Vector3(def.At.X.Raw / 10000f, 0f, def.At.Z.Raw / 10000f)) });
                _byDistance.AddRange(_stands);
                var covers = new List<(string, IReadOnlyList<(double X, double Z)>)>();
                foreach (Stand s in _stands) covers.Add(StallBuild.Cover(s.Def));
                Covers = covers;
            }
            if (!outside) return;
            bool master = StallLooks.Master(a.StallsBook, a.World.StallsState);
            foreach (Stand s in _stands)
            {
                s.State = a.World.StallsState.Of(s.Def.Id);
                s.Master = master;
                s.FrameWanted = s.State == null ? "à louer" : master ? "maître" : "louée";
                s.GoodsWanted = Key(s.State);
                s.YardWanted = s.State == null ? string.Empty : "louée";
            }
        }

        private static string Key(SavedStall state)
        {
            if (state == null) return string.Empty;
            var b = new StringBuilder("louée");
            foreach (SavedStallSlot slot in state.Slots)
                b.Append('|').Append(slot.Item).Append(',').Append((int)slot.Quality).Append(slot.Signed ? "s" : "").Append(slot.FreshDay >= 0 ? "f" : "").Append(',').Append(slot.Count);
            return b.ToString();
        }

        /// <summary>Distance de chaque étal à la caméra : ses pièces ne se montrent que de près ; les lumières vont aux plus proches.</summary>
        private void Measure()
        {
            Camera camera = Camera.main;
            if (camera == null) return;
            Vector3 eye = camera.transform.position;
            foreach (Stand s in _stands)
            {
                s.Distance = (s.At - eye).magnitude;
                // Trois mètres de marge pour revenir en arrière : pas de clignotement à la limite.
                s.Near = s.Distance < _budget.Distance + (s.Near ? 3f : 0f);
                if (s.Goods != null && s.Goods.activeSelf != s.Near) s.Goods.SetActive(s.Near);
                if (s.Yard != null && s.Yard.activeSelf != s.Near) s.Yard.SetActive(s.Near);
            }
            _byDistance.Sort(Nearest);
            _lampsShown = -1f;   // les lumières se relisent
        }

        private static bool Waits(Stand s) => s.FrameWanted != null
            && (s.FrameKey != s.FrameWanted || s.Near && (s.YardKey != s.YardWanted || s.GoodsKey != s.GoodsWanted));

        /// <summary>
        /// V3.27.1 (revue Codex de la PR #446) : reste-t-il une charpente, un décor, des marchandises ou un client à poser ? Un seul morceau par appel de
        /// <see cref="Sync"/> : la pose derrière l'écran titre continue tant que c'est vrai.
        /// </summary>
        public bool Pending
        {
            get
            {
                foreach (Stand s in _stands)
                    if (Waits(s)) return true;
                return _dressed;   // un client vient d'être habillé : le suivant attend peut-être
            }
        }

        /// <summary>Refait l'étal si ce qu'il montre a changé (la charpente à la location, les pièces à chaque vente, de près seulement) ; vrai s'il a travaillé.</summary>
        private bool Refresh(Stand s)
        {
            if (s.FrameWanted == null) return false;
            if (s.FrameKey != s.FrameWanted)
            {
                s.FrameKey = s.FrameWanted;
                Raise(s);
                return true;
            }
            if (!s.Near) return false;
            // Relecture indépendante de la PR #424 : le décor posé au sol a sa propre clé : une vente ne le refait pas (sa neige clignotait).
            if (s.YardKey != s.YardWanted)
            {
                s.YardKey = s.YardWanted;
                Plant(s);
                return true;
            }
            if (s.GoodsKey == s.GoodsWanted) return false;
            s.GoodsKey = s.GoodsWanted;
            Fill(s);
            return true;
        }

        private void Raise(Stand s)
        {
            Clear(ref s.Frame);
            Clear(ref s.Roof);
            bool rented = s.State != null;
            s.Frame = Holder("étal " + s.Def.Id, _root.transform, s);
            Show(StallBuild.Frame(s.Def.Profession, rented, s.Master), "bois et pancarte", s.Frame.transform, Stuff(), true);
            if (_snowRoot == null)
            {
                _snowRoot = new GameObject("Étals : bâches et dehors").transform;
                _snowRoot.SetParent(_root.transform, false);
            }
            s.Roof = Holder("bâche " + s.Def.Id, _snowRoot, s);
            Show(StallBuild.Roof(s.Def.Profession, rented), "bâche", s.Roof.transform, Stuff(), true);
            s.Lantern = null;
            _lampsShown = -1f;
            if (!rented) return;
            Show(StallBuild.Glass(), "vitres", s.Frame.transform, Glass(), false);
            if (_budget.Lights == 0) return;
            var lamp = new GameObject("lanterne");
            lamp.transform.SetParent(s.Frame.transform, false);
            lamp.transform.localPosition = new Vector3((float)StallBuild.LanternX, (float)StallBuild.LanternY - 0.05f, (float)StallBuild.LanternZ + 0.12f);
            s.Lantern = lamp.AddComponent<Light>();
            s.Lantern.type = LightType.Point;
            s.Lantern.color = LanternLight;
            s.Lantern.range = LanternRange;
            s.Lantern.shadows = LightShadows.None;
            s.Lantern.enabled = false;
        }

        private readonly List<StallPiece> _shapes = new List<StallPiece>();

        /// <summary>
        /// Le catalogue des modèles est arrivé, parti ou refait (« Préparer l'essai de style ») : ce qui était su des modèles s'oublie, et chaque
        /// étal est recalculé avec ceux qui existent maintenant (hauteurs d'empilement comprises).
        /// </summary>
        private void Catalog()
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            object models = catalog != null ? catalog.LotC : null;
            if (ReferenceEquals(_readyCatalog, catalog) && ReferenceEquals(_readyModels, models)) return;
            _readyCatalog = catalog;
            _readyModels = models;
            _ready.Clear();
            foreach (Stand s in _stands) s.GoodsKey = s.YardKey = null;
        }

        /// <summary>Le modèle <paramref name="code"/> peut-il être montré ? Demandé au catalogue une seule fois.</summary>
        private bool Ready(string code)
        {
            if (_ready.TryGetValue(code, out bool known)) return known;
            StyleCatalog catalog = StyleCatalog.Loaded;
            GameObject model = catalog != null ? catalog.LotCModel(code) : null;
            return _ready[code] = model != null && model.GetComponentInChildren<Renderer>() != null;
        }

        /// <summary>Le décor du métier posé au sol, à côté de l'étal : une fois, à la location.</summary>
        private void Plant(Stand s)
        {
            do
            {
                Clear(ref s.Yard);
                if (s.State == null) return;
                s.Yard = Holder("dehors " + s.Def.Id, _snowRoot, s);
                _wanted.Clear();
                foreach (StallPiece p in Tools(s, out _))
                    if (p.Outside) _wanted.Add(p);
            }
            while (!Pose("dehors", s.Yard.transform));
        }

        /// <summary>Les pièces en vente et les outils de la table : modèles du jeu dans le budget, le reste d'un bloc.</summary>
        private void Fill(Stand s)
        {
            do
            {
                Clear(ref s.Goods);
                if (s.State == null) return;
                s.Goods = Holder("pièces " + s.Def.Id, _root.transform, s);
                _wanted.Clear();
                IReadOnlyList<StallPiece> tools = Tools(s, out int left);
                foreach (StallPiece p in tools)
                    if (!p.Outside) _wanted.Add(p);
                _wanted.AddRange(StallLooks.Pieces(s.State.Slots, _budget, left, _isReady));
            }
            while (!Pose("pièces", s.Goods.transform));
        }

        private IReadOnlyList<StallPiece> Tools(Stand s, out int left)
        {
            if (_isReady == null) _isReady = Ready;
            return StallLooks.Afford(StallLooks.Props(s.Def.Profession, s.State.Slots.Count == 0), _budget.Models, out left, _isReady);
        }

        private readonly List<StallPiece> _wanted = new List<StallPiece>();

        /// <summary>
        /// Pose <see cref="_wanted"/> sous <paramref name="parent"/>. Faux si un modèle annoncé prêt n'a pas pu être posé : il est noté absent, et
        /// l'appelant recalcule les places sans lui (au plus une fois par modèle : la note reste).
        /// </summary>
        private bool Pose(string name, Transform parent)
        {
            bool all = true;
            _shapes.Clear();
            foreach (StallPiece p in _wanted)
            {
                if (p.Model == null) _shapes.Add(p);
                else if (!Model(p, parent))
                {
                    _ready[p.Model] = false;
                    all = false;
                    break;
                }
            }
            if (all) Show(StallBuild.Shapes(_shapes), name, parent, Stuff(), !DeviceQuality.Light);
            foreach (GameObject copy in _copies.Values) Object.Destroy(copy);
            _copies.Clear();
            return all;
        }

        /// <summary>Pose le modèle du lot C de <paramref name="p"/>, à sa taille ; faux s'il manque.</summary>
        private bool Model(StallPiece p, Transform parent)
        {
            var tint = new Color((float)p.Tint.R, (float)p.Tint.G, (float)p.Tint.B);
            string key = p.Model + "/" + p.Width + "/" + tint;
            if (!_copies.TryGetValue(key, out GameObject pattern))
            {
                pattern = Pattern(p, tint);
                if (pattern == null) return false;
                _copies[key] = pattern;   // les pièces semblables de l'étal en sont des copies : mesuré et teinté une fois
            }
            GameObject piece = Object.Instantiate(pattern, parent, false);
            piece.name = p.Model;
            piece.transform.localPosition = new Vector3((float)p.X, (float)p.Y, (float)p.Z);
            piece.transform.localRotation = Quaternion.Euler(0f, (float)(p.Yaw + p.ModelYaw), 0f);
            piece.SetActive(true);
            return true;
        }

        private GameObject Pattern(StallPiece p, Color tint)
        {
            GameObject look = LotCLook.Place(null, p.Model, "étal", Vector3.zero, 0f);
            if (look == null) return null;
            foreach (Collider c in look.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);   // tout de suite : les copies se font à cette image
            if (p.Lying) look.transform.rotation = Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, 90f, 0f);   // couché sur son flanc le plus large
            if (!StyleLook.VisibleBounds(look, out Bounds b) || Mathf.Max(b.size.x, b.size.z) < 0.001f)
            {
                Object.Destroy(look);
                return null;
            }
            float k = (float)p.Width / Mathf.Max(b.size.x, b.size.z);
            Vector3 foot = look.transform.position - new Vector3(b.center.x, b.min.y, b.center.z);
            var pattern = new GameObject(p.Model);
            look.transform.SetParent(pattern.transform, false);
            look.transform.localScale = look.transform.localScale * k;
            look.transform.localPosition = foot * k;
            bool plain = tint.r == 1f && tint.g == 1f && tint.b == 1f, shadows = p.Outside && !DeviceQuality.Light;
            foreach (Renderer r in look.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                if (!plain) r.sharedMaterial = Tinted(p.Model, r.sharedMaterial, tint);
            }
            pattern.transform.SetParent(_root.transform, false);
            pattern.SetActive(false);
            return pattern;
        }

        /// <summary>La matière du modèle, teintée (fioles) : une seule copie par teinte, gardée pour tous les étals.</summary>
        private Material Tinted(string code, Material source, Color tint)
        {
            if (source == null) return null;
            if (_tinted.TryGetValue((code, tint), out Material m) && m != null) return m;
            m = new Material(source);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            _tinted[(code, tint)] = m;
            return m;
        }

        /// <summary>Le soir (et le matin) : les vitres suivent les lanternes du Bourg ; la lumière va aux étals loués les plus proches, sans dépasser le budget.</summary>
        private void Lanterns()
        {
            float lamps = StyleWorld.Lamps;
            if (_stands.Count == 0 || Mathf.Abs(lamps - _lampsShown) < 0.01f && Mathf.Abs(StyleWorld.LanternForce - _forceShown) < 0.01f) return;
            _lampsShown = lamps;
            _forceShown = StyleWorld.LanternForce;
            if (_glass != null) Shine(_glass, lamps);
            int lit = 0;
            foreach (Stand s in _byDistance)
            {
                if (s.Lantern == null) continue;
                bool on = lamps > 0.02f && lit < _budget.Lights && s.Distance < LanternReach;
                if (on) lit++;
                if (s.Lantern.enabled != on) s.Lantern.enabled = on;
                if (on) s.Lantern.intensity = 1.6f * StyleWorld.LanternForce * lamps;   // V3.26.2 : force en espace Linéaire
            }
        }

        // --- Pose ----------------------------------------------------------------------------------------------------------------------------------

        private static GameObject Holder(string name, Transform parent, Stand s)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = s.At;
            go.transform.rotation = Quaternion.LookRotation(new Vector3(s.Def.Facing.X.Raw / 10000f, 0f, s.Def.Facing.Z.Raw / 10000f));
            return go;
        }

        internal static void Show(StallMesh built, string name, Transform parent, Material material, bool shadows)
        {
            if (built.Empty) return;
            int n = built.Points.Count;
            var vertices = new Vector3[n];
            var normals = new Vector3[n];
            var uv = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                StallMesh.P p = built.Points[i], q = built.Normals[i];
                vertices[i] = new Vector3((float)p.X, (float)p.Y, (float)p.Z);
                normals[i] = new Vector3((float)q.X, (float)q.Y, (float)q.Z);
                uv[i] = new Vector2((float)built.Uvs[i].U, (float)built.Uvs[i].V);
            }
            var triangles = new int[built.Triangles.Count];
            for (int i = 0; i < triangles.Length; i++) triangles[i] = built.Triangles[i];
            var mesh = new Mesh { name = "Étal : " + name };
            if (n > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer drawn = go.AddComponent<MeshRenderer>();
            drawn.sharedMaterial = material;
            drawn.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            drawn.receiveShadows = true;
        }

        /// <summary>Détruit un étal ou ses pièces, avec les maillages faits pour lui (ceux des modèles du jeu, partagés, restent).</summary>
        internal static void Clear(ref GameObject holder)
        {
            if (holder == null) return;
            for (int i = 0; i < holder.transform.childCount; i++)
            {
                MeshFilter own = holder.transform.GetChild(i).GetComponent<MeshFilter>();   // les modèles du lot C ont le leur plus bas
                if (own != null && own.sharedMesh != null) Object.Destroy(own.sharedMesh);
            }
            Object.Destroy(holder);
            holder = null;
        }

        /// <summary>L'image commune des étals ; un bois brun uni si elle manque (jamais une table orange vif ni un rose d'erreur).</summary>
        private Material Stuff() => _stuff != null ? _stuff : _stuff = NewStuff();

        /// <summary>V3.25.5 : une matière neuve à l'image des étals (aussi celle du décor des noces) ; à détruire par qui la demande.</summary>
        internal static Material NewStuff()
        {
            Texture2D image = Resources.Load<Texture2D>(StallAtlas.Resource);
            Material stuff = ArenaView.MakeMaterial(image != null ? Color.white : new Color(0.4f, 0.3f, 0.21f));
            if (image != null)
            {
                if (stuff.HasProperty("_BaseMap")) stuff.SetTexture("_BaseMap", image);
                if (stuff.HasProperty("_MainTex")) stuff.SetTexture("_MainTex", image);
            }
            if (stuff.HasProperty("_Smoothness")) stuff.SetFloat("_Smoothness", 0.15f);
            return stuff;
        }

        private Material Glass() => _glass != null ? _glass : _glass = NewGlass(Stuff());

        internal static Material NewGlass(Material stuff)
        {
            var glass = new Material(stuff);
            glass.EnableKeyword("_EMISSION");
            // V3.25.7 : l'image du verre module sa lueur ; sans elle, une couleur unie, ambrée elle aussi.
            Texture2D image = Resources.Load<Texture2D>(StallAtlas.Resource);
            if (image != null && glass.HasProperty("_EmissionMap")) glass.SetTexture("_EmissionMap", image);
            return glass;
        }

        /// <summary>Lueur des vitres d'une matière de <see cref="NewGlass"/> : <paramref name="lamps"/> de 0 (jour) à 1 (nuit).</summary>
        internal static void Shine(Material glass, float lamps)
        {
            Color shown = Color.Lerp(LanternOff, new Color(0.55f, 0.36f, 0.16f), lamps);
            if (glass.HasProperty("_BaseColor")) glass.SetColor("_BaseColor", shown);
            if (glass.HasProperty("_Color")) glass.SetColor("_Color", shown);
            if (glass.HasProperty("_EmissionColor"))
            {
                // V3.25.7 : projet en Linéaire. Une forte lueur sur les trois canaux sortait blanche (LampGlow, testé).
                (double r, double g, double b) = LampGlow.Glass(lamps);
                glass.SetColor("_EmissionColor", new Color((float)r, (float)g, (float)b));
            }
        }

        /// <summary>Tout l'affichage des étals, détruit (zone quittée, aventure fermée).</summary>
        private void Forget()
        {
            foreach (Stand s in _stands)
            {
                Clear(ref s.Frame);
                Clear(ref s.Roof);
                Clear(ref s.Goods);
                Clear(ref s.Yard);
            }
            _stands.Clear();
            _byDistance.Clear();
            Covers = null;
            foreach (Material m in _tinted.Values)
                if (m != null) Object.Destroy(m);
            _tinted.Clear();
            if (_stuff != null) Object.Destroy(_stuff);
            if (_glass != null) Object.Destroy(_glass);
            _stuff = _glass = null;
            _lampsShown = -1f;
        }
    }
}
