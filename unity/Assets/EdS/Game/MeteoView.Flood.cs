using System.Collections.Generic;
using EdS.Runtime;
using EdS.World;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// La crue. Refaite après l'essai du 22 décembre 2026 (« un tapis tressé posé sur l'herbe, coupé net ») : elle suit la rivière bien au-delà des
    /// gués (<see cref="FloodCourse"/> : 170 m de part et d'autre, les deux gués de la vallée ont la même), déborde jusqu'où le terrain l'arrête,
    /// brune et rapide (<c>Crue.shader</c>, formules dans <c>Crue.hlsl</c>), et rejoint la rivière ordinaire en douceur aux deux bouts ; débris portés
    /// par le courant devant chaque gué, embruns, grondement. Après la crue, les épaves : au gué sud une barque échouée, au gué nord un tronc en
    /// travers, avec tonneau, caisse et planches dans la vase (modèles des kits du lac et de la forêt, tonneau et caisse du jeu).
    /// </summary>
    public sealed partial class MeteoView
    {
        /// <summary>Le cours d'une crue : sa nappe (calculée sur un fil de calcul, posée une fois prête) et ce qui se passe à ses gués.</summary>
        private sealed class Flood
        {
            public FloodCourse Course;
            public Transform Root;
            public System.Threading.Tasks.Task<(FloodSheet Sheet, int[] Triangles, FloodCover Cover)> Work;
            public FloodCover Cover;   // les plantes basses que l'eau noie
            public Mesh Mesh;
            public MeshRenderer Renderer;
            public MaterialPropertyBlock Block;
            public readonly List<(Transform Look, double Ford, int Index)> Debris = new List<(Transform, double, int)>();
            public readonly List<ParticleSystem> Spray = new List<ParticleSystem>();
            public readonly List<AudioSource> Roar = new List<AudioSource>();
            public float RoarBase;
        }

        private readonly List<Flood> _floods = new List<Flood>();
        private float _floodLevel;      // secondes de montée
        private bool _floodFalling;
        private int _floodedFords;
        private readonly Dictionary<string, GameObject> _wrecks = new Dictionary<string, GameObject>();
        private readonly List<Mesh> _wreckMeshes = new List<Mesh>();
        private readonly List<string> _gone = new List<string>();
        private Material _floodWater;
        private bool _fordsKnown;

        private void SyncFords(AdventureSession a, bool outside, bool query, float deltaTime)
        {
            if (query)
            {
                int fords = outside ? a.FloodedFords().Count : 0;
                if (fords > 0 && fords != _floodedFords)
                {
                    // V3.29.1 : les pierres que l'eau frappe se calculent sur un fil ; pas prêtes, la crue se pose à une prochaine lecture.
                    System.Threading.Tasks.Task<IReadOnlyList<RiverStone>> ready = SpaceView.RiverStonesOf(a.Map.Whole);
                    if (!ready.IsCompleted) return;
                    IReadOnlyList<RiverStone> stones = ready.Status == System.Threading.Tasks.TaskStatus.RanToCompletion ? ready.Result : System.Array.Empty<RiverStone>();
                    DropFloods();
                    IReadOnlyList<FloodCourse> courses = a.FloodCourses();
                    for (int i = 0; i < courses.Count; i++) _floods.Add(BuildFlood(courses[i], stones));
                    _floodLevel = _fordsKnown ? 0f : (float)MeteoLooks.FloodRise;   // en arrivant, elle est déjà là
                }
                if (fords == 0 && !outside) DropFloods();
                _floodFalling = fords == 0;   // sous nos yeux : elle redescend, puis s'en va
                if (fords > 0 || !outside) _floodedFords = fords;
                _fordsKnown = outside;
            }
            if (_floods.Count == 0) return;
            _floodLevel = Mathf.Clamp(_floodLevel + (_floodFalling ? -deltaTime : deltaTime), 0f, (float)MeteoLooks.FloodRise);
            for (int i = 0; i < _floods.Count; i++) Flow(_floods[i]);
            if (_floodFalling && _floodLevel <= 0f)
            {
                DropFloods();
                _floodedFords = 0;
            }
        }

        private void DropFloods()
        {
            foreach (Flood f in _floods)
            {
                FieldMask.Flood(f.Cover, false);
                if (f.Mesh != null) Object.Destroy(f.Mesh);
                if (f.Root != null) Object.Destroy(f.Root.gameObject);
            }
            _floods.Clear();
        }

        private Flood BuildFlood(FloodCourse course, IReadOnlyList<RiverStone> stones)
        {
            var root = new GameObject("Crue de la rivière").transform;
            root.SetParent(_root.transform, false);
            var f = new Flood { Course = course, Root = root, Block = new MaterialPropertyBlock() };
            // 17 000 hauteurs de sol : sur un fil de calcul (relief figé au départ), la nappe se pose à l'image où elle est prête.
            System.Func<float, float, float> ground = StyleWorld.StandHeightNow();
            f.Work = System.Threading.Tasks.Task.Run(() =>
            {
                FloodSheet sheet = course.Sheet((x, z) => ground((float)x, (float)z));
                return (sheet, sheet.Triangles(), new FloodCover(sheet));
            });
            // Les pierres que l'eau frappe (l'écume de leur sillage est dans le shader) : celles des abords des gués.
            var packed = new Vector4[MaxStones];
            int count = 0, share = MaxStones / Mathf.Max(1, course.Fords.Count);
            int spray = MeteoLooks.FloodBudget(Application.isMobilePlatform, DeviceQuality.Scene.Particles);
            foreach (double ford in course.Fords)
            {
                foreach ((double along, double across, double radius) in course.StonesNear(stones, ford, share))
                    if (count < MaxStones) packed[count++] = new Vector4((float)along, (float)across, (float)radius, 0f);
                (double x, double z, double flowX, double flowZ) = course.At(ford);
                var middle = new Vector3((float)x, (float)FloodCourse.Level + 0.05f, (float)z);
                float heading = Mathf.Atan2((float)flowX, (float)flowZ) * Mathf.Rad2Deg;
                f.Spray.Add(Stream(root, "Embruns de la crue", middle, Quaternion.Euler(-90f, heading, 0f), new Vector3(2.6f, 7f, 0.05f), spray, 0.8f, 1.3f, 0.7f, 0.15f, 0.4f,
                    new Color(0.9f, 0.85f, 0.74f, 0.35f), 2f, ParticleSystemRenderMode.Billboard));
                for (int i = 0; i < MeteoLooks.FloodDebris; i++) f.Debris.Add((Debris(i, root), ford, i));
                Roar(f, middle);
            }
            f.Block.SetVectorArray(StonesId, packed);
            f.Block.SetFloat(StoneCountId, count);
            return f;
        }

        private const int MaxStones = 12;
        private static readonly int StonesId = Shader.PropertyToID("_Stones"), StoneCountId = Shader.PropertyToID("_StoneCount"), OffsetId = Shader.PropertyToID("_Offset");

        /// <summary>La nappe calculée devient un maillage : place dans le courant, hauteur d'eau et sens du courant dans ses coordonnées de texture.</summary>
        private void Lay(Flood f)
        {
            if (f.Work == null || !f.Work.IsCompleted) return;
            System.Threading.Tasks.Task<(FloodSheet Sheet, int[] Triangles, FloodCover Cover)> work = f.Work;
            f.Work = null;
            if (work.Status != System.Threading.Tasks.TaskStatus.RanToCompletion)
            {
                Debug.LogWarning("Crue : nappe non calculée (" + work.Exception?.GetBaseException().Message + ")");
                return;
            }
            (FloodSheet s, int[] triangles, FloodCover cover) = work.Result;
            f.Cover = cover;
            int n = s.X.Length;
            var vertices = new Vector3[n];
            var flow = new Vector4[n];
            var more = new Vector4[n];
            for (int i = 0; i < n; i++)
            {
                vertices[i] = new Vector3(s.X[i], s.Y[i], s.Z[i]);
                flow[i] = new Vector4(s.Along[i], s.Across[i], s.Depth[i], s.Current[i]);
                more[i] = new Vector4(s.Shown[i], s.Churn[i], s.FlowX[i], s.FlowZ[i]);
            }
            if (_floodWater == null) _floodWater = StyleWorld.FloodWater();
            f.Mesh = new Mesh { name = "Eau de la crue" };
            f.Mesh.vertices = vertices;
            if (_floodWater.HasProperty(OffsetId))
            {
                f.Mesh.SetUVs(0, new List<Vector4>(flow));
                f.Mesh.SetUVs(1, new List<Vector4>(more));
            }
            else f.Mesh.uv = StyleWorld.GroundUv(new List<Vector3>(vertices), StyleWorld.WaterUvMeters).ToArray();   // eau simple : le sol la coupe
            f.Mesh.triangles = triangles;
            f.Mesh.RecalculateNormals();
            f.Mesh.RecalculateTangents();
            f.Mesh.RecalculateBounds();
            var go = new GameObject("Eau de la crue");
            go.transform.SetParent(f.Root, false);
            go.AddComponent<MeshFilter>().sharedMesh = f.Mesh;
            f.Renderer = go.AddComponent<MeshRenderer>();
            f.Renderer.sharedMaterial = _floodWater;
            f.Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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

        private void Flow(Flood f)
        {
            Lay(f);
            float risen = (float)MeteoLooks.FloodRisen(_floodLevel), offset = (risen - 1f) * (float)MeteoLooks.FloodDrop + 0.01f * Mathf.Sin(_time * 1.9f);
            FieldMask.Flood(f.Cover, risen > 0.5f);   // à mi-crue, l'herbe est noyée ; à la décrue, elle revient
            if (f.Renderer != null)
            {
                if (_floodWater.HasProperty(OffsetId))
                {
                    f.Block.SetFloat(OffsetId, offset);   // le shader baisse la surface et la hauteur d'eau ensemble : le bord recule avec elle
                    f.Renderer.SetPropertyBlock(f.Block);
                }
                else f.Renderer.transform.localPosition = new Vector3(0f, offset, 0f);
            }
            for (int i = 0; i < f.Spray.Count; i++)
                if (f.Spray[i] != null)
                {
                    bool on = risen > 0.6f;
                    if (on && !f.Spray[i].isPlaying) f.Spray[i].Play();
                    else if (!on && f.Spray[i].isPlaying) f.Spray[i].Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            for (int i = 0; i < f.Debris.Count; i++)
            {
                (Transform look, double ford, int index) = f.Debris[i];
                (double along, double across, double sink, double yaw) = MeteoLooks.Drift(index, _time, MeteoLooks.FloodDrift);
                double s = ford + along * MeteoLooks.FloodDrift * 0.5, a = across * 1.7;   // dans le lit de 3 m, là où l'eau court
                (double cx, double cz, double flowX, double flowZ) = f.Course.At(s);
                double x = cx - flowZ * a, z = cz + flowX * a;
                // À moitié dans l'eau, à la hauteur de sa surface à cet endroit.
                look.localPosition = new Vector3((float)x, (float)(f.Course.Surface(s, a, x, z) - 0.12 - sink) + offset, (float)z);
                float heading = Mathf.Atan2((float)flowX, (float)flowZ) * Mathf.Rad2Deg;
                look.localRotation = Quaternion.Euler(4f * Mathf.Sin(_time * 2.1f + i), heading + (float)yaw, 5f * Mathf.Sin(_time * 1.7f + i * 2f));
            }
            for (int i = 0; i < f.Roar.Count; i++) f.Roar[i].volume = f.RoarBase * risen * SoundMixer.Gain(SoundBus.Ambience);
        }

        /// <summary>Le grondement de l'eau : la boucle de la rivière du catalogue, plus grave et plus forte (comme la chute).</summary>
        private static void Roar(Flood f, Vector3 at)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            AudioClip clip = catalog != null ? catalog.AmbienceClip(StyleAmbience.River) : null;
            if (clip == null) return;
            var go = new GameObject("Grondement de la crue");
            go.transform.SetParent(f.Root, false);
            go.transform.localPosition = at + Vector3.up;
            AudioSource roar = go.AddComponent<AudioSource>();
            roar.clip = clip;
            roar.loop = true;
            roar.playOnAwake = false;
            roar.spatialBlend = 1f;
            roar.dopplerLevel = 0f;
            roar.rolloffMode = AudioRolloffMode.Linear;
            roar.minDistance = 6f;
            roar.maxDistance = 60f;
            roar.pitch = 0.78f;
            f.RoarBase = catalog.AmbienceVolume * 1.6f;
            roar.volume = 0f;
            roar.Play();
            f.Roar.Add(roar);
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
                    if (!_wrecks.ContainsKey(v.Wreck.Id)) _wrecks[v.Wreck.Id] = BuildWreck(v, w);
                }
            foreach (string key in _gone)
            {
                if (_wrecks[key] != null) Object.Destroy(_wrecks[key]);
                _wrecks.Remove(key);
            }
            if (_wrecks.Count == 0 && _wreckMeshes.Count > 0) DropWreckMeshes();
        }

        private GameObject BuildWreck(WreckView v, WorldSession w)
        {
            var holder = new GameObject("Épave " + v.Wreck.Id);
            holder.transform.SetParent(_root.transform, false);
            Vector3 center = StyleWorld.OnGround(new Vector3(Raw(v.Wreck.At.X), 0f, Raw(v.Wreck.At.Z)));
            // La vase que la crue a laissée, sous les pièces.
            Mesh mud = Patch("Vase", center, 3.4f, holder.transform, out Renderer renderer);
            if (mud != null) _wreckMeshes.Add(mud);
            PaintPatch(mud, renderer, (0.09, 0.07, 0.05, 0.6), StyleRules.Variant(v.Wreck.Id, 50));
            // Essai du 22 décembre 2026 : la vase s'arrête au bord de l'eau (au gué nord, elle flottait au-dessus de la rivière).
            if (mud != null && w.Definition?.Setup.Space != null)
            {
                IReadOnlyList<IReadOnlyList<(double X, double Z)>> waters = FloodCourse.Waters(w.Definition.Setup.Space.Obstacles);
                Vector3[] at = mud.vertices;
                Color[] paint = mud.colors;
                for (int i = 0; i < paint.Length && i < at.Length; i++)
                    foreach (IReadOnlyList<(double X, double Z)> water in waters)
                        paint[i].a *= (float)MeteoLooks.MudShare(StyleRules.InsideDistance(at[i].x, at[i].z, water));
                mud.colors = paint;
            }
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
            DropFloods();
            _wrecks.Clear();
            DropWreckMeshes();
            if (_floodWater != null) Object.Destroy(_floodWater);
            _floodWater = null;
        }
    }
}
