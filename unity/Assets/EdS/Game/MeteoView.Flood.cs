using System.Collections.Generic;
using EdS.Runtime;
using EdS.World;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Rendu de la météo (21 décembre 2026) : la crue d'un gué : la vraie eau du jeu, brune et chargée (<see cref="StyleWorld.FloodWater"/>), qui
    /// monte par-dessus les berges et rejoint la rivière en amont et en aval ; écume au fil du courant, embruns, débris charriés (tronc,
    /// planches, tonneau), grondement. Après la crue, les épaves : au gué sud une barque échouée, au gué nord un tronc en travers, avec
    /// tonneau, caisse et planches dans la vase (modèles des kits du lac et de la forêt, tonneau et caisse du jeu).
    /// </summary>
    public sealed partial class MeteoView
    {
        private sealed class Ford
        {
            public Transform Root;
            public Mesh Sheet;
            public Vector3 Upstream, Downstream, Across;   // bouts du courant (au sol) et demi-largeur en travers
            public float Length;
            public float Level;      // secondes de montée
            public bool Falling;
            public readonly List<Transform> Debris = new List<Transform>();
            public readonly List<ParticleSystem> Spray = new List<ParticleSystem>();
            public AudioSource Roar;
            public float RoarBase;
        }

        private readonly Dictionary<string, Ford> _fords = new Dictionary<string, Ford>();
        private readonly Dictionary<string, GameObject> _wrecks = new Dictionary<string, GameObject>();
        private readonly List<Mesh> _wreckMeshes = new List<Mesh>();
        private readonly List<string> _gone = new List<string>();
        private Material _floodWater;
        private bool _fordsKnown;

        private void SyncFords(AdventureSession a, bool outside, bool query, float deltaTime)
        {
            if (query)
            {
                IReadOnlyList<IReadOnlyList<(double X, double Z)>> strips = outside ? a.FloodedFords() : null;
                _gone.Clear();
                _gone.AddRange(_fords.Keys);
                if (strips != null)
                    for (int i = 0; i < strips.Count; i++)
                    {
                        if (strips[i].Count < 4) continue;
                        string key = strips[i][0].X.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "/" + strips[i][0].Z.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
                        _gone.Remove(key);
                        if (!_fords.TryGetValue(key, out Ford known)) _fords[key] = known = BuildFord(strips[i], key, _fordsKnown ? 0f : (float)MeteoLooks.FloodRise);
                        known.Falling = false;
                    }
                foreach (string key in _gone)
                    if (outside) _fords[key].Falling = true;   // sous nos yeux : elle redescend, puis s'en va
                    else Drain(key);
                _fordsKnown = outside;
            }
            if (_fords.Count == 0) return;
            _gone.Clear();
            foreach (KeyValuePair<string, Ford> f in _fords)
            {
                Flow(f.Value, deltaTime);
                if (f.Value.Falling && f.Value.Level <= 0f) _gone.Add(f.Key);
            }
            for (int i = 0; i < _gone.Count; i++) Drain(_gone[i]);
        }

        private void Drain(string key)
        {
            Ford f = _fords[key];
            if (f.Sheet != null) Object.Destroy(f.Sheet);
            if (f.Root != null) Object.Destroy(f.Root.gameObject);
            _fords.Remove(key);
        }

        private Ford BuildFord(IReadOnlyList<(double X, double Z)> strip, string key, float level)
        {
            double cx = 0, cz = 0;
            for (int i = 0; i < strip.Count; i++) { cx += strip[i].X; cz += strip[i].Z; }
            cx /= strip.Count;
            cz /= strip.Count;
            float side = Length(strip[0], strip[1]), other = Length(strip[1], strip[2]);
            (double X, double Z) a = side >= other ? strip[0] : strip[1], b = side >= other ? strip[1] : strip[2];
            var along = new Vector3((float)(b.X - a.X), 0f, (float)(b.Z - a.Z)).normalized;   // le grand côté suit la rivière
            float half = Mathf.Max(side, other) * 0.5f + (float)MeteoLooks.FloodEnds, width = Mathf.Min(side, other) * 0.5f + (float)MeteoLooks.FloodSide;
            var center = new Vector3((float)cx, 0f, (float)cz);
            Vector3 before = center - along * half, after = center + along * half;
            int down = MeteoLooks.Downstream(StyleWorld.StandHeight(before.x, before.z), StyleWorld.StandHeight(after.x, after.z), along.z);
            var root = new GameObject("Gué en crue " + key).transform;
            root.SetParent(_root.transform, false);
            var f = new Ford { Root = root, Length = half * 2f, Level = level, Across = new Vector3(along.z, 0f, -along.x) * width };
            f.Upstream = StyleWorld.OnGround(down > 0 ? before : after);
            f.Downstream = StyleWorld.OnGround(down > 0 ? after : before);
            Sheet(f, center, along, half);
            Vector3 flow = (f.Downstream - f.Upstream).normalized, middle = StyleWorld.OnGround(center);
            (int foam, int spray) = MeteoLooks.FloodBudget(Application.isMobilePlatform, DeviceQuality.Scene.Particles);
            var tan = new Color(0.9f, 0.85f, 0.74f, 0.7f);
            float life = f.Length * 0.55f / (float)MeteoLooks.FloodSpeed;
            // L'écume, à plat, emportée par le courant ; les embruns, au-dessus du remous du milieu.
            f.Spray.Add(Stream(root, "Écume de la crue", Vector3.Lerp(f.Upstream, middle, 0.45f) + Vector3.up * 0.66f, Quaternion.LookRotation(flow, Vector3.up),
                new Vector3(width * 1.1f, 0.05f, f.Length * 0.35f), foam, life, (float)MeteoLooks.FloodSpeed, 0f, 0.5f, 1.3f, tan, 1.8f, ParticleSystemRenderMode.HorizontalBillboard));
            f.Spray.Add(Stream(root, "Embruns de la crue", middle + Vector3.up * 0.6f, Quaternion.Euler(-90f, Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg, 0f),
                new Vector3(width * 1.1f, half * 0.7f, 0.05f), spray, 0.9f, 1.7f, 0.7f, 0.25f, 0.6f, tan, 2f, ParticleSystemRenderMode.Billboard));
            for (int i = 0; i < MeteoLooks.FloodDebris; i++) f.Debris.Add(Debris(i, root));
            Roar(f, middle);
            return f;
        }

        /// <summary>La nappe : une grille qui suit la pente du gué, bombée au milieu, dont les bords passent sous le sol (la berge la coupe).</summary>
        private void Sheet(Ford f, Vector3 center, Vector3 along, float half)
        {
            const int Rows = 30, Columns = 14;
            var vertices = new List<Vector3>((Rows + 1) * (Columns + 1));
            for (int r = 0; r <= Rows; r++)
            {
                float v = 2f * r / Rows - 1f;
                Vector3 line = center + along * (half * v);
                Vector3 back = line - along * 2f, ahead = line + along * 2f;
                float ground = (StyleWorld.StandHeight(back.x, back.z) + StyleWorld.StandHeight(line.x, line.z) + StyleWorld.StandHeight(ahead.x, ahead.z)) / 3f;
                for (int c = 0; c <= Columns; c++)
                {
                    float u = 2f * c / Columns - 1f;
                    Vector3 p = line + f.Across * u;
                    vertices.Add(new Vector3(p.x, ground + (float)MeteoLooks.FloodLevel(u, v), p.z));
                }
            }
            bool up = Vector3.Cross(vertices[Columns + 1] - vertices[0], vertices[1] - vertices[0]).y >= 0f;
            var triangles = new List<int>(Rows * Columns * 6);
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Columns; c++)
                {
                    int i = r * (Columns + 1) + c, j = i + Columns + 1;
                    if (up) triangles.AddRange(new[] { i, j, i + 1, i + 1, j, j + 1 });
                    else triangles.AddRange(new[] { i, i + 1, j, i + 1, j + 1, j });
                }
            f.Sheet = new Mesh { name = "Eau de la crue" };
            f.Sheet.vertices = vertices.ToArray();
            f.Sheet.uv = StyleWorld.GroundUv(vertices, StyleWorld.WaterUvMeters).ToArray();
            f.Sheet.triangles = triangles.ToArray();
            f.Sheet.RecalculateNormals();
            f.Sheet.RecalculateTangents();
            f.Sheet.RecalculateBounds();
            if (_floodWater == null) _floodWater = StyleWorld.FloodWater();
            var go = new GameObject("Eau de la crue");
            go.transform.SetParent(f.Root, false);
            go.AddComponent<MeshFilter>().sharedMesh = f.Sheet;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _floodWater;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Un système continu (réglé une fois) émis d'une boîte, vers l'avant de <paramref name="rotation"/> ; null sans matière ou à 0.</summary>
        private static ParticleSystem Stream(Transform parent, string name, Vector3 at, Quaternion rotation, Vector3 box, int max, float life, float speed, float gravity,
            float size0, float size1, Color color, float grow, ParticleSystemRenderMode mode)
        {
            Material soft = Effects.SmokeMaterial();
            if (soft == null || max <= 0) return null;
            ParticleSystem system = WorldMarkers.FireSystem(parent, name, at, soft, max, out ParticleSystem.MainModule main);
            system.gameObject.transform.rotation = rotation;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.8f, speed * 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(size0, size1);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(color, new Color(color.r, color.g, color.b, color.a * 0.6f));
            main.gravityModifier = gravity;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = max * 0.9f / life;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.7f, 0.7f), new GradientAlphaKey(0f, 1f) });
            fade.color = new ParticleSystem.MinMaxGradient(gradient);
            ParticleSystem.SizeOverLifetimeModule swell = system.sizeOverLifetime;
            swell.enabled = true;
            swell.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, grow));
            system.GetComponent<ParticleSystemRenderer>().renderMode = mode;
            system.Play();
            return system;
        }

        /// <summary>Un débris charrié : tronc, planche, branche, tonneau.</summary>
        private Transform Debris(int index, Transform parent)
        {
            var kind = index == 1 ? WreckPieceKind.Plank : index == 3 ? WreckPieceKind.Barrel : WreckPieceKind.Log;
            float length = index == 0 ? 2.6f : index == 1 ? 1.7f : index == 2 ? 1.5f : 0.95f;
            Transform t = WreckPieceLook(kind, length, "débris " + index, parent);
            if (kind == WreckPieceKind.Barrel && t.childCount > 0) t.GetChild(0).localRotation = Quaternion.Euler(80f, 0f, 0f);
            return t;
        }

        private void Flow(Ford f, float deltaTime)
        {
            f.Level = Mathf.Clamp(f.Level + (f.Falling ? -deltaTime : deltaTime), 0f, (float)MeteoLooks.FloodRise);
            float risen = (float)MeteoLooks.FloodRisen(f.Level);
            f.Root.position = new Vector3(0f, (risen - 1f) * 1.1f + 0.025f * Mathf.Sin(_time * 1.9f), 0f);
            for (int i = 0; i < f.Spray.Count; i++)
                if (f.Spray[i] != null)
                {
                    bool on = risen > 0.6f;
                    if (on && !f.Spray[i].isPlaying) f.Spray[i].Play();
                    else if (!on && f.Spray[i].isPlaying) f.Spray[i].Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            for (int i = 0; i < f.Debris.Count; i++)
            {
                (double along, double across, double sink, double yaw) = MeteoLooks.Drift(i, _time, f.Length);
                Vector3 p = Vector3.Lerp(f.Upstream, f.Downstream, (float)(along + 1) * 0.5f) + f.Across * (float)across * 0.6f;
                f.Debris[i].localPosition = p + Vector3.up * ((float)MeteoLooks.FloodHeight - 0.12f - (float)sink);
                f.Debris[i].localRotation = Quaternion.Euler(4f * Mathf.Sin(_time * 2.1f + i), (float)yaw, 5f * Mathf.Sin(_time * 1.7f + i * 2f));
            }
            if (f.Roar != null) f.Roar.volume = f.RoarBase * risen * SoundMixer.Gain(SoundBus.Ambience);
        }

        /// <summary>Le grondement de l'eau : la boucle de la rivière du catalogue, plus grave et plus forte (comme la chute).</summary>
        private static void Roar(Ford f, Vector3 at)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            AudioClip clip = catalog != null ? catalog.AmbienceClip(StyleAmbience.River) : null;
            if (clip == null) return;
            var go = new GameObject("Grondement de la crue");
            go.transform.SetParent(f.Root, false);
            go.transform.localPosition = at + Vector3.up;
            f.Roar = go.AddComponent<AudioSource>();
            f.Roar.clip = clip;
            f.Roar.loop = true;
            f.Roar.playOnAwake = false;
            f.Roar.spatialBlend = 1f;
            f.Roar.dopplerLevel = 0f;
            f.Roar.rolloffMode = AudioRolloffMode.Linear;
            f.Roar.minDistance = 6f;
            f.Roar.maxDistance = 60f;
            f.Roar.pitch = 0.78f;
            f.RoarBase = catalog.AmbienceVolume * 1.6f;
            f.Roar.volume = 0f;
            f.Roar.Play();
        }

        // --- Les épaves ----------------------------------------------------------------------------------------------------------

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
                if (_wrecks[key] != null) Object.Destroy(_wrecks[key]);
                _wrecks.Remove(key);
            }
            if (_wrecks.Count == 0 && _wreckMeshes.Count > 0) DropWreckMeshes();
        }

        private GameObject BuildWreck(WreckView v)
        {
            var holder = new GameObject("Épave " + v.Wreck.Id);
            holder.transform.SetParent(_root.transform, false);
            Vector3 center = StyleWorld.OnGround(new Vector3(Raw(v.Wreck.At.X), 0f, Raw(v.Wreck.At.Z)));
            // La vase que la crue a laissée, sous les pièces.
            Mesh mud = Patch("Vase", center, 3.4f, holder.transform, out Renderer renderer);
            if (mud != null) _wreckMeshes.Add(mud);
            PaintPatch(mud, renderer, (0.09, 0.07, 0.05, 0.6), StyleRules.Variant(v.Wreck.Id, 50));
            foreach (WreckPiece p in MeteoLooks.Wreck(v.Wreck.Id))
            {
                Transform t = WreckPieceLook(p.Kind, (float)p.Length, v.Wreck.Id + "/" + p.Kind + "/" + p.X.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), holder.transform);
                float x = center.x + (float)p.X, z = center.z + (float)p.Z, ground = StyleWorld.StandHeight(x, z);
                t.rotation = StyleWorld.GroundTilt(x, z) * Quaternion.Euler((float)p.Pitch, (float)p.Yaw, (float)p.Roll);
                t.position = new Vector3(x, ground, z);
                StyleLook.Ground(t.gameObject, ground - (float)p.Sink);
            }
            return holder;
        }

        /// <summary>Une pièce d'épave ou un débris, son grand côté à <paramref name="length"/> m : le modèle du jeu, sinon une forme de bois.</summary>
        private Transform WreckPieceLook(WreckPieceKind kind, float length, string id, Transform parent)
        {
            Material wood = Surface(StyleSurface.Wood, new Color(0.36f, 0.27f, 0.18f));
            GameObject look = null;
            var holder = new GameObject(id).transform;
            holder.SetParent(parent, false);
            switch (kind)
            {
                case WreckPieceKind.Boat:
                    look = KitModel(LakeLooks.Folder + LakeLooks.BoatAshoreModel, length, holder);
                    break;
                case WreckPieceKind.Log:
                    look = KitModel(ValleyLooks.Folder + ValleyLooks.LogModel, length, holder);
                    break;
                case WreckPieceKind.Barrel:
                    look = BarrelLook.Ensure(StyleLook.Prop(holder, StyleProp.Barrel, id, holder.position, 0f)) ?? BarrelLook.Make(holder, id, holder.position, 0f);
                    break;
                case WreckPieceKind.Crate:
                    look = StyleLook.Prop(holder, StyleProp.Crate, id, holder.position, 0f);
                    break;
            }
            if (look != null) return holder;
            if (kind == WreckPieceKind.Log)
            {
                Transform log = Piece(PrimitiveType.Cylinder, "tronc", wood, holder);
                log.localRotation = Quaternion.Euler(90f, 0f, 0f);
                log.localScale = new Vector3(0.32f, length * 0.5f, 0.32f);
                return holder;
            }
            // Planches : une seule, ou un amas en éventail pour une barque ou une caisse sans modèle.
            int planks = kind == WreckPieceKind.Plank ? 1 : 5;
            for (int k = 0; k < planks; k++)
            {
                Transform plank = Piece(PrimitiveType.Cube, "planche " + k, wood, holder);
                plank.localScale = new Vector3(0.24f, 0.05f, length * (1f - 0.08f * k));
                plank.localPosition = new Vector3(0.26f * (k - (planks - 1) * 0.5f), 0.03f + 0.05f * (k % 2), 0f);
                plank.localRotation = Quaternion.Euler(0f, planks == 1 ? 0f : 9f * (k - 2), 0f);
            }
            return holder;
        }

        private void DropWreckMeshes()
        {
            foreach (Mesh m in _wreckMeshes) if (m != null) Object.Destroy(m);
            _wreckMeshes.Clear();
        }

        private void ForgetFlood()
        {
            foreach (Ford f in _fords.Values) if (f.Sheet != null) Object.Destroy(f.Sheet);
            _fords.Clear();
            _wrecks.Clear();
            DropWreckMeshes();
            if (_floodWater != null) Object.Destroy(_floodWater);
            _floodWater = null;
        }

        private static float Length((double X, double Z) a, (double X, double Z) b) =>
            (float)System.Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z));
    }
}
