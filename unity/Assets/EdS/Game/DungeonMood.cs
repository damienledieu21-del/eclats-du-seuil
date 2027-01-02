using System.Collections.Generic;
using System.Threading.Tasks;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.28.1 : l'ambiance des dessous (« les donjons », accord de Damien du 29 décembre 2026). Tout vient des mêmes lampes que la lumière cuite de l'enveloppe
    /// (<see cref="DungeonLamps"/>) : flammes, halos, braises, fumée fine, poussière, rais du jour, gouttes et brume basse en un seul maillage et un seul dessin
    /// (« EdS/Lueurs », rien à calculer à chaque image) ; la lumière de toutes les lampes sur les objets par le shader, celle des quelques plus proches par de
    /// vraies lumières qui vacillent avec leur flamme (<see cref="DungeonLampRig"/>), et une lumière sans source à la couleur de l'endroit ; petits détails au pied des murs, réunis par carrés de 24 m et calculés
    /// à côté (<see cref="DungeonDetails"/>) ; bruits du lieu, de loin en loin (<see cref="DungeonSounds"/>). Affichage seulement : le cœur ne connaît rien de
    /// tout cela. Aucune allocation par image une fois le lieu posé.
    /// </summary>
    public sealed class DungeonMood
    {
        /// <summary>Côté (m) d'un carré de détails : un dessin par carré visible.</summary>
        private const double Cell = 24;

        /// <summary>Attente (s) du décor avant de poser les détails contre des murs droits.</summary>
        private const float Patience = 15f;

        private static readonly int GrainId = Shader.PropertyToID("_EdsObjet"), DirtId = Shader.PropertyToID("_EdsObjetSale"), FillId = Shader.PropertyToID("_EdsObjetFond"),
            LampsId = Shader.PropertyToID("_EdsLampes"), TintsId = Shader.PropertyToID("_EdsLampesTeinte"), CountId = Shader.PropertyToID("_EdsLampesNombre"), GlintsId = Shader.PropertyToID("_EdsLueurs");

        private static readonly Dictionary<string, Mesh> Puffs = new Dictionary<string, Mesh>();
        private static readonly Dictionary<int, AudioClip> Clips = new Dictionary<int, AudioClip>();
        private static Material _glints;

        /// <summary>Pour une photo prise loin du héros (<see cref="DungeonTour"/>) : les lampes se choisissent d'ici ; null : du héros.</summary>
        public static Vector3? Eye { get; set; }

        private readonly Transform _parent;
        private readonly Vector4[] _places = new Vector4[DungeonGlow.MaxLamps], _tints = new Vector4[DungeonGlow.MaxLamps];
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private GameObject _root;
        private DungeonPlan _plan;
        private IReadOnlyList<DungeonLamp> _lamps;
        private DungeonLampRig _rig;
        private Vector3[] _colors;
        private float[] _seeds;
        private Light[] _lights;
        private Task<IReadOnlyList<(int X, int Z, StallMesh Mesh)>> _details;
        private Task<Dictionary<int, float[]>> _cues;
        private int _detailsShown;
        private IReadOnlyList<(double X, double Z)> _keep;
        private double _share;
        private float _waited;
        private bool _shelled, _filled;
        private Vector3 _fill, _fillWanted, _side, _sideWanted;
        private AudioSource _voice, _fire;
        private float _sinceChoice, _sinceSound, _wait = 5f, _dark = 1f;
        private int _sounds, _salt, _fireLamp = -1;

        public DungeonMood(Transform parent) => _parent = parent;

        public void Destroy() => Leave();

        /// <summary>À chaque image : entre dans le dessous montré, en sort, et fait vivre ses lumières et ses bruits.</summary>
        public void Sync(AdventureSession a, Vector3 camera, float deltaTime)
        {
            DungeonPlan plan = StyleWorld.Cave && !StyleWorld.Memory ? a.DungeonDecor : null;
            if (!ReferenceEquals(plan, _plan))
            {
                Leave();
                if (plan != null) Enter(plan, a.DungeonKeepClear());
            }
            if (_plan == null) return;
            Vector3 hero = Eye ?? StyleWorld.CaveHero ?? camera;
            Details(deltaTime);
            Lamps(hero, deltaTime);
            Fill(hero, deltaTime);
            Sounds(hero, deltaTime);
        }

        private void Enter(DungeonPlan plan, IReadOnlyList<(double X, double Z)> keep)
        {
            _plan = plan;
            _root = new GameObject("Ambiance du dessous (V3.28.1)");
            _root.transform.SetParent(_parent, false);
            _lamps = DungeonLamps.For(plan);
            DeviceTier tier = Application.isMobilePlatform ? DeviceTier.Phone : DeviceQuality.Tier;
            _rig = new DungeonLampRig(plan, _lamps, DungeonGlow.Lights(tier));
            _colors = new Vector3[_lamps.Count];
            _seeds = new float[_lamps.Count];
            for (int i = 0; i < _lamps.Count; i++)
            {
                DungeonLamp l = _lamps[i];
                _colors[i] = new Vector3((float)DungeonGlow.Linear(l.Color.R), (float)DungeonGlow.Linear(l.Color.G), (float)DungeonGlow.Linear(l.Color.B)) * (float)l.Power;
                _seeds[i] = (float)DungeonGlow.SeedOf(l);
            }
            _lights = new Light[_rig.Slots];
            for (int i = 0; i < _lights.Length; i++)
            {
                var go = new GameObject("Lampe proche " + (i + 1));
                go.transform.SetParent(_root.transform, false);
                Light light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.cullingMask = ~(1 << DungeonSkin.Layer);   // déjà cuite dans l'enveloppe ; la lanterne du héros et les sorts l'éclairent, eux
                light.shadows = LightShadows.None;   // une ombre de lampe, ce sont six vues de plus par image : non
                light.enabled = false;
                _lights[i] = light;
            }

            // Réglages communs du shader des objets et de l'eau.
            ((double R, double G, double B) dirt, double wet) = DungeonGlow.Grime(plan.Theme);
            Shader.SetGlobalVector(DirtId, new Vector4((float)dirt.R, (float)dirt.G, (float)dirt.B, (float)wet));
            Shader.SetGlobalVector(GrainId, new Vector4(tier == DeviceTier.Phone ? 0f : 1f, tier == DeviceTier.Full ? 10f : 7f, tier == DeviceTier.Full ? 20f : 14f, 1f));

            Material material = GlintMaterial();
            if (material != null)
            {
                Mesh all = GlintMesh(DungeonGlow.Quads(plan, _lamps, DeviceQuality.Scene.Particles), "Lueurs du dessous");
                // Les éléments bougent dans le shader : la boîte couvre tout le lieu.
                all.bounds = new Bounds(new Vector3((float)plan.X, 3f, (float)plan.Z), new Vector3((float)(plan.X1 - plan.X0) + 20f, 12f, (float)(plan.Z1 - plan.Z0) + 20f));
                _meshes.Add(all);
                Glints(all, "lueurs", _root.transform, material);
            }

            // Les petits détails attendent le décor : ils se posent contre les murs de son enveloppe (Details).
            _share = tier == DeviceTier.Phone ? 0.3 : tier == DeviceTier.Modest ? 0.75 : 1;
            _keep = keep;
            _waited = 0f;
            _shelled = false;
            _cues = Task.Run(() => Cues(plan.Theme));
            _detailsShown = 0;
            _salt = (int)System.Math.Abs(plan.X0 * 7 + plan.Z1 * 13 + plan.Boxes.Count) % 997;
            _sounds = 0;
            _wait = 5f;
            _sinceSound = 0f;
            _sinceChoice = 1f;
            _filled = false;
        }

        private void Leave()
        {
            _plan = null;
            _details = null;
            _keep = null;
            _cues = null;
            _rig = null;
            _fireLamp = -1;
            if (_root != null) Object.Destroy(_root);
            _root = null;
            _voice = _fire = null;
            foreach (Mesh m in _meshes) if (m != null) Object.Destroy(m);
            _meshes.Clear();
            Shader.SetGlobalFloat(CountId, 0f);
        }

        /// <summary>
        /// Le décor posé, les détails se calculent à côté, contre les murs qu'on voit (<see cref="DungeonFoot"/>) ; leurs maillages arrivent un par image. Sans
        /// décor connu au bout de <see cref="Patience"/> secondes : des murs droits, au bord de l'aire.
        /// </summary>
        private void Details(float deltaTime)
        {
            if (_keep != null)
            {
                _waited += deltaTime;
                bool dressed = SpaceView.Dressed(_plan, out DungeonShell shell);
                if (!dressed && _waited < Patience) return;
                _shelled = shell != null;
                DungeonPlan plan = _plan;
                IReadOnlyList<(double X, double Z)> keep = _keep;
                double share = _share;
                _keep = null;
                _details = Task.Run(() => DungeonDetails.Batches(DungeonDetails.Place(plan, keep, share, shell != null ? new DungeonFoot(shell) : null), Cell, shell != null ? DungeonDetails.Shore(plan, share) : null));
            }
            if (_details == null || !_details.IsCompleted) return;
            if (_details.IsFaulted)
            {
                Debug.LogException(_details.Exception);
                _details = null;
                return;
            }
            IReadOnlyList<(int X, int Z, StallMesh Mesh)> batches = _details.Result;
            if (_detailsShown >= batches.Count)
            {
                _details = null;
                return;
            }
            (int x, int z, StallMesh built) = batches[_detailsShown++];
            Mesh mesh = DungeonArt.MeshOf(built, "Détails du dessous (" + x + ", " + z + ")");
            _meshes.Add(mesh);
            DungeonArt.Show(mesh, "détails " + x + ", " + z, _root.transform, DungeonArt.Stuff(), false);
        }

        /// <summary>Les lampes : choix quatre fois par seconde, fondus et vacillement à chaque image.</summary>
        private void Lamps(Vector3 hero, float deltaTime)
        {
            _sinceChoice += deltaTime;
            if (_sinceChoice >= 0.25f)
            {
                _sinceChoice = 0f;
                _rig.Choose(hero.x, hero.z);
            }
            _rig.Step(deltaTime);
            // « Noir complet » (course héroïque) : les lampes ne sont plus que des points.
            _dark = Mathf.MoveTowards(_dark, StyleWorld.HeroicDark ? 0.12f : 1f, deltaTime);
            float day = 1f - StyleWorld.NightShare, time = Time.time;
            int count = Mathf.Min(_lamps.Count, DungeonGlow.MaxLamps);
            for (int i = 0; i < count; i++)
            {
                DungeonLamp l = _lamps[i];
                float force = (float)_rig.ShareOf(i) * _dark * Breath(i, day, time);
                _places[i] = new Vector4((float)l.X, (float)l.Height, (float)l.Z, 1f / (float)(l.Range * l.Range));
                _tints[i] = new Vector4(_colors[i].x * force, _colors[i].y * force, _colors[i].z * force, 0f);
            }
            Shader.SetGlobalVectorArray(LampsId, _places);
            Shader.SetGlobalVectorArray(TintsId, _tints);
            Shader.SetGlobalFloat(CountId, count);
            for (int s = 0; s < _lights.Length; s++)
            {
                int lamp = _rig.LampOf(s);
                Light light = _lights[s];
                bool on = lamp >= 0 && _rig.ForceOf(s) > 0.001;
                if (light.enabled != on) light.enabled = on;
                if (!on) continue;
                DungeonLamp l = _lamps[lamp];
                light.transform.position = new Vector3((float)(l.X + l.Nx * 0.35), (float)l.Height, (float)(l.Z + l.Nz * 0.35));
                light.color = new Color((float)l.Color.R, (float)l.Color.G, (float)l.Color.B);
                light.range = (float)l.Range;
                light.intensity = (float)(l.Power * _rig.ForceOf(s)) * _dark * Breath(lamp, day, time);
            }
            Shader.SetGlobalVector(FillId, new Vector4(DungeonTuning.Under, DungeonTuning.Over, 0.35f, DungeonTuning.Fill));
            Shader.SetGlobalVector(GlintsId, new Vector4(1f, day, 1f, _dark * DungeonTuning.Glints));
        }

        /// <summary>
        /// La lumière sans source de l'endroit : basse et froide loin des lampes, à leur couleur auprès d'elles, pour des personnages ni blêmes ni noirs contre une
        /// enveloppe à la lumière cuite. Avec l'ancienne boîte, celle de <see cref="CaveLooks"/> reste.
        /// </summary>
        private void Fill(Vector3 hero, float deltaTime)
        {
            if (!_shelled) return;
            if (_sinceChoice == 0f || !_filled)
            {
                (double r, double g, double b) = DungeonGlow.Ambience(_plan, _lamps, hero.x, hero.z, 1f - StyleWorld.NightShare);
                _fillWanted = new Vector3((float)r, (float)g, (float)b);
                (double x, double y, double z) = DungeonGlow.Side(_plan, _lamps, hero.x, hero.z, 1f - StyleWorld.NightShare);
                _sideWanted = new Vector3((float)x, (float)y, (float)z);
            }
            float step = 1f - Mathf.Exp(-2.5f * deltaTime);
            _fill = _filled ? Vector3.Lerp(_fill, _fillWanted, step) : _fillWanted;
            _side = _filled ? Vector3.Lerp(_side, _sideWanted, step) : _sideWanted;   // toujours au-dessus de l'horizon : jamais nulle
            _filled = true;
            StyleWorld.SetCaveFill(_fill.x, _fill.y, _fill.z);
            StyleWorld.SetCaveSide(_side, _fill);
        }

        /// <summary>Ce qu'une lampe donne maintenant : une flamme vacille, le jour suit l'heure.</summary>
        private float Breath(int lamp, float day, float time)
        {
            DungeonLamp l = _lamps[lamp];
            if (l.Kind == DungeonLampKind.Day) return day;
            if (l.Flame) return (float)DungeonGlow.Flicker(_seeds[lamp], time);
            return 0.94f + 0.06f * Mathf.Sin(time * 0.9f + lamp);
        }

        // --- Lueurs ------------------------------------------------------------------------------------------------------------------------------

        private static Material GlintMaterial()
        {
            if (_glints != null) return _glints;
            Shader shader = DungeonArt.Find(DungeonArt.GlintName, "EdS/Lueurs");
            return shader == null ? null : _glints = new Material(shader) { name = "Lueurs des dessous" };
        }

        private static void Glints(Mesh mesh, string name, Transform parent, Material material)
        {
            Transform t = DungeonArt.Show(mesh, name, parent, material, false);
            t.GetComponent<MeshRenderer>().receiveShadows = false;
        }

        /// <summary>De petites lueurs posées sur un objet (vapeur, poussière qui tombe) : un maillage par genre, partagé.</summary>
        internal static void Puff(string name, System.Func<IReadOnlyList<GlintQuad>> quads, Transform parent)
        {
            Material material = GlintMaterial();
            if (material == null) return;
            if (!Puffs.TryGetValue(name, out Mesh mesh) || mesh == null)
            {
                mesh = GlintMesh(quads(), "Lueurs : " + name);
                mesh.bounds = new Bounds(new Vector3(0f, 1.8f, 0f), new Vector3(5f, 5f, 5f));
                Puffs[name] = mesh;
            }
            Glints(mesh, name, parent, material);
        }

        /// <summary>V3.28.2 : le rideau d'eau d'une porte, posé en <paramref name="at"/>, ouvert vers la salle (<paramref name="inward"/>) ; null sans le shader des lueurs.</summary>
        internal static GameObject Curtain(Transform parent, Vector3 at, Vector3 inward, string name)
        {
            Material material = GlintMaterial();
            if (material == null) return null;
            string key = "rideau " + Mathf.RoundToInt(inward.x) + " " + Mathf.RoundToInt(inward.z);
            if (!Puffs.TryGetValue(key, out Mesh mesh) || mesh == null)
            {
                mesh = GlintMesh(DungeonGlow.Curtain(4.6, 4.4, inward.x, inward.z), "Lueurs : " + key);
                mesh.bounds = new Bounds(new Vector3(0f, 2.1f, 0f), new Vector3(6f, 5f, 6f));
                Puffs[key] = mesh;
            }
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.position = at;
            Glints(mesh, key, holder.transform, material);
            return holder;
        }

        /// <summary>Le feu d'un brasero d'énigme de hauteur <paramref name="height"/>, sous <paramref name="parent"/>.</summary>
        internal static void Blaze(Transform parent, float height) => Puff("brasero " + height.ToString("0.00"), () => DungeonGlow.Blaze(height), parent);

        private static Mesh GlintMesh(IReadOnlyList<GlintQuad> quads, string name)
        {
            int n = quads.Count * 4;
            var vertices = new Vector3[n];
            var corners = new List<Vector4>(n);
            var sizes = new List<Vector4>(n);
            var axes = new List<Vector4>(n);
            var colors = new List<Vector4>(n);
            var triangles = new int[quads.Count * 6];
            for (int i = 0; i < quads.Count; i++)
            {
                GlintQuad q = quads[i];
                for (int k = 0; k < 4; k++)
                {
                    vertices[i * 4 + k] = new Vector3((float)q.X, (float)q.Y, (float)q.Z);
                    corners.Add(new Vector4(k == 0 || k == 3 ? -1f : 1f, k < 2 ? -1f : 1f, (float)q.Kind, (float)q.Seed));
                    sizes.Add(new Vector4((float)q.Width, (float)q.Height, (float)q.Rise, 0f));
                    axes.Add(new Vector4((float)q.Axis.X, (float)q.Axis.Y, (float)q.Axis.Z, 0f));
                    colors.Add(new Vector4((float)q.Color.R, (float)q.Color.G, (float)q.Color.B, 0f));
                }
                int t = i * 6, v = i * 4;
                triangles[t] = v;
                triangles[t + 1] = v + 2;
                triangles[t + 2] = v + 1;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 3;
                triangles[t + 5] = v + 2;
            }
            var mesh = new Mesh { name = name };
            mesh.vertices = vertices;
            mesh.SetUVs(0, corners);
            mesh.SetUVs(1, sizes);
            mesh.SetUVs(2, axes);
            mesh.SetUVs(3, colors);
            mesh.triangles = triangles;
            return mesh;
        }

        // --- Bruits ------------------------------------------------------------------------------------------------------------------------------

        private void Sounds(Vector3 hero, float deltaTime)
        {
            float gain = SoundMixer.Gain(SoundBus.Ambience);
            Fire(hero, gain);
            _sinceSound += deltaTime;
            if (_sinceSound < _wait) return;
            _sinceSound = 0f;
            (DungeonSound sound, double angle, double distance, double wait) = DungeonSounds.Next(_plan.Theme, _sounds++, _salt);
            _wait = (float)wait;
            if (gain <= 0f || DungeonSounds.Of(_plan.Theme).Count == 0) return;
            if (_voice == null) _voice = Source("Bruits du dessous", 5f, 26f);
            float a = (float)angle * Mathf.Deg2Rad;
            _voice.transform.position = hero + new Vector3(Mathf.Sin(a) * (float)distance, sound == DungeonSound.Drip ? 0.2f : 1.5f, Mathf.Cos(a) * (float)distance);
            AudioClip clip = Clip(sound, _sounds % Variants);
            if (clip != null) _voice.PlayOneShot(clip, (float)DungeonSounds.Volume * gain);
        }

        /// <summary>Le feu de la torche la plus proche, tout près seulement.</summary>
        private void Fire(Vector3 hero, float gain)
        {
            if (_sinceChoice == 0f)
            {
                float best = (float)(DungeonSounds.FireReach * DungeonSounds.FireReach);
                _fireLamp = -1;
                for (int i = 0; i < _lamps.Count; i++)
                {
                    DungeonLamp l = _lamps[i];
                    if (l.Kind != DungeonLampKind.Torch && l.Kind != DungeonLampKind.Brazier) continue;
                    float dx = (float)l.X - hero.x, dz = (float)l.Z - hero.z, d = dx * dx + dz * dz;
                    if (d >= best) continue;
                    best = d;
                    _fireLamp = i;
                }
            }
            if (_fireLamp < 0 || gain <= 0f)
            {
                if (_fire != null && _fire.isPlaying) _fire.Stop();
                return;
            }
            AudioClip burning = Clip(DungeonSound.Fire, 0);
            if (burning == null) return;
            if (_fire == null)
            {
                _fire = Source("Feu d'une torche", 1f, (float)DungeonSounds.FireReach);
                _fire.loop = true;
                _fire.clip = burning;
            }
            DungeonLamp lamp = _lamps[_fireLamp];
            _fire.transform.position = new Vector3((float)lamp.X, (float)lamp.Height, (float)lamp.Z);
            _fire.volume = (float)DungeonSounds.FireVolume * gain;
            if (!_fire.isPlaying) _fire.Play();
        }

        private AudioSource Source(string name, float near, float far)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = near;
            source.maxDistance = far;
            return source;
        }

        private const int Rate = 22050, Variants = 3;

        /// <summary>Les bruits d'un thème, calculés à côté pendant l'arrivée ; ceux déjà faits ne le sont pas deux fois.</summary>
        private static Dictionary<int, float[]> Cues(DungeonTheme theme)
        {
            var cues = new Dictionary<int, float[]> { [(int)DungeonSound.Fire * Variants] = DungeonSounds.Samples(DungeonSound.Fire, Rate, 0) };
            foreach (DungeonSound sound in DungeonSounds.Of(theme))
                for (int v = 0; v < Variants; v++)
                    if (!cues.ContainsKey((int)sound * Variants + v)) cues[(int)sound * Variants + v] = DungeonSounds.Samples(sound, Rate, v);
            return cues;
        }

        /// <summary>Le son demandé, ou null tant qu'il n'est pas calculé.</summary>
        private AudioClip Clip(DungeonSound sound, int variant)
        {
            int key = (int)sound * Variants + variant;
            if (Clips.TryGetValue(key, out AudioClip known) && known != null) return known;
            if (_cues == null || _cues.Status != TaskStatus.RanToCompletion || !_cues.Result.TryGetValue(key, out float[] samples)) return null;
            AudioClip clip = AudioClip.Create("Dessous : " + sound + " " + variant, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            Clips[key] = clip;
            return clip;
        }
    }
}
