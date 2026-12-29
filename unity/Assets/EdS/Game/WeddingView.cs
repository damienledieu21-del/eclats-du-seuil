using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.25.5 (« Des noces au Bourg », docs/PLAN_MARIAGE.md) : le décor et la mise en scène des noces sur le parvis. Bancs, guirlandes, lanternes, dais, banquet
    /// et fers viennent de <see cref="WeddingBuild"/> (portable, testé) : trois maillages, une image ; l'arche, les bannières et le mât des danses sont des
    /// modèles des fêtes déjà livrés (sans eux, des formes simples). Ici, leur pose, les lumières du soir, la cloche ou la marmite, les pétales et les plans
    /// courts. Rien n'est refait tant que rien ne change, au plus un morceau par image ; tout disparaît avec la noce (le lendemain, un jour remis, une partie
    /// quittée). Aucun obstacle, aucune règle. Les invités eux-mêmes : <c>WorldMarkers.Wedding.cs</c>.
    /// </summary>
    public sealed class WeddingView
    {
        private readonly GameObject _root;
        private GameObject _decor, _table, _glow, _models;
        private string _decorKey, _tableKey, _glowKey, _modelsKey;
        private Material _stuff, _glass;
        private readonly List<Light> _lights = new List<Light>();
        private float _lampsShown = -1f, _since = 1f;
        private bool _near;

        private WeddingScene _scene;
        private AdventureSession _session;
        private string _node = string.Empty;

        // Plan court en cours.
        private WeddingGaze? _shot;
        private float _shotLeft, _yawAfter;

        // Sons et pétales.
        private AudioSource _voice;
        private static AudioClip _pot;
        private float _peal, _pealLength, _nextStrike, _shower;
        private int _strikesLeft, _strike, _peals;
        private bool _recorded;
        private ParticleSystem _petals;
        private float _petalDebt;
        private readonly System.Random _random = new System.Random(20261229);

        public WeddingView()
        {
            _root = new GameObject("Noces du Bourg (V3.25.5)");
        }

        /// <summary>Ce qui prend la neige l'hiver, pour <see cref="SnowCover"/> ; jamais le banquet, à l'abri du dais.</summary>
        public Transform SnowRoot => _decor != null ? _decor.transform : null;

        public void Destroy()
        {
            Forget();
            if (_root != null) Object.Destroy(_root);
        }

        // --- Abri du dais -----------------------------------------------------------------------------------------------------------------

        private static object _coverStalls;
        private static IReadOnlyList<(string Id, IReadOnlyList<(double X, double Z)> Points)> _covers;

        /// <summary>
        /// Les toiles qui arrêtent la neige qui tombe : celles des étals (<paramref name="stalls"/>), et le dais les jours de noce. Une nouvelle liste seulement
        /// quand elles changent.
        /// </summary>
        public static IReadOnlyList<(string Id, IReadOnlyList<(double X, double Z)> Points)> Covers(IReadOnlyList<(string Id, IReadOnlyList<(double X, double Z)> Points)> stalls, WeddingView wedding)
        {
            if (wedding == null || wedding._scene == null) return stalls;
            if (_covers != null && ReferenceEquals(_coverStalls, stalls)) return _covers;
            var all = new List<(string Id, IReadOnlyList<(double X, double Z)> Points)>();
            if (stalls != null) all.AddRange(stalls);
            all.Add(WeddingLooks.Cover);
            _coverStalls = stalls;
            return _covers = all;
        }

        // --- Chaque image -----------------------------------------------------------------------------------------------------------------

        /// <summary>À chaque image de l'aventure ; <paramref name="camera"/> null : le joueur prend une photo, aucun plan.</summary>
        public void Sync(AdventureSession a, WorldMarkers markers, Transform hero, CameraRig camera, float deltaTime)
        {
            WeddingScene scene = a?.WeddingNow;
            if (scene == null)
            {
                if (_scene != null) Forget();
                return;
            }
            bool sameGame = ReferenceEquals(_session, a);
            _session = a;
            if (!ReferenceEquals(scene, _scene))
            {
                string before = sameGame ? _node : scene.Node;   // une partie rechargée ne rejoue pas la cloche
                _scene = scene;
                _node = scene.Node;
                if (_node != before) Cue(scene, markers);
            }
            _since += deltaTime;
            if (_since >= 0.5f)
            {
                _since = 0f;
                Measure();
            }
            Build(scene);
            Lanterns();
            Sounds(scene, markers, deltaTime);
            Shower(scene, markers, deltaTime);
            Shot(markers, hero, camera, deltaTime);
        }

        private static double Ground(double x, double z) => StyleWorld.OnGround(new Vector3((float)x, 0f, (float)z)).y;

        /// <summary>Refait ce qui a changé, un morceau par image.</summary>
        private void Build(WeddingScene scene)
        {
            if (!_near) return;
            StyleCatalog catalog = StyleCatalog.Loaded;
            bool arch = catalog != null && catalog.FeastModel(WeddingLooks.ArchModel) != null, pole = catalog != null && catalog.FeastModel(WeddingLooks.PoleModel) != null;
            string models = arch || pole ? (arch ? "a" : "-") + (pole ? "m" : "-") : string.Empty;
            if (_modelsKey != models)
            {
                _modelsKey = models;
                _decorKey = null;   // les formes simples prennent la place d'un modèle absent
                Models(arch, pole);
                return;
            }
            if (_decorKey != scene.DecorKey)
            {
                _decorKey = scene.DecorKey;
                Raise(ref _decor, "décor", WeddingBuild.Decor(scene, !arch, !pole, Ground), Stuff(), true);
                return;
            }
            if (_tableKey != scene.TableKey)
            {
                _tableKey = scene.TableKey;
                Raise(ref _table, "banquet", WeddingBuild.Table(scene, Ground), Stuff(), !DeviceQuality.Light);
                return;
            }
            string glow = scene.CopperLanterns ? "cuivre" : "fer";
            if (_glowKey == glow) return;
            _glowKey = glow;
            if (_glass == null) _glass = StallView.NewGlass(Stuff());
            Raise(ref _glow, "vitres et bougies", WeddingBuild.Glow(scene, Ground), _glass, false);
            Lights();
        }

        private void Raise(ref GameObject holder, string name, StallMesh built, Material material, bool shadows)
        {
            StallView.Clear(ref holder);
            holder = new GameObject("Noces : " + name);
            holder.transform.SetParent(_root.transform, false);
            holder.transform.position = new Vector3((float)WeddingLooks.CenterX, 0f, (float)WeddingLooks.CenterZ);
            StallView.Show(built, name, holder.transform, material, shadows);
        }

        private Material Stuff() => _stuff != null ? _stuff : _stuff = StallView.NewStuff();

        /// <summary>L'arche aux rubans devant la chapelle, le mât des danses, deux bannières aux boucles nouées, pendues aux mâts du parvis.</summary>
        private void Models(bool arch, bool pole)
        {
            if (_models != null) Object.Destroy(_models);
            _models = new GameObject("Noces : modèles des fêtes");
            _models.transform.SetParent(_root.transform, false);
            if (arch) LotCLook.PlaceFeast(_models.transform, WeddingLooks.ArchModel, "arche des noces", StyleWorld.OnGround(new Vector3((float)WeddingLooks.ArchX, 0f, (float)WeddingLooks.ArchZ)), 0f);
            if (pole) LotCLook.PlaceFeast(_models.transform, WeddingLooks.PoleModel, "mât des danses", StyleWorld.OnGround(new Vector3((float)WeddingLooks.PoleX, 0f, (float)WeddingLooks.PoleZ)), 0f);
            for (int i = 0; i < WeddingLooks.BannerPosts.Count; i++)
            {
                (double x, double z) = WeddingLooks.Posts[WeddingLooks.BannerPosts[i]];
                float yaw = (float)StyleRules.FaceYaw(x, z, WeddingLooks.CenterX, WeddingLooks.CenterZ) + 180f;   // au dos du mât : la lanterne pend devant
                Vector3 at = StyleWorld.OnGround(new Vector3((float)x, 0f, (float)z)) + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0f, 0.12f);
                LotCLook.PlaceFeast(_models.transform, WeddingLooks.BannerModel, "bannière des noces " + i, at + Vector3.up * (float)WeddingLooks.BannerY, yaw);
            }
            _models.SetActive(_near);
        }

        // --- Lumières ---------------------------------------------------------------------------------------------------------------------

        private void Lights()
        {
            foreach (Light old in _lights)
                if (old != null) Object.Destroy(old.gameObject);
            _lights.Clear();
            _lampsShown = -1f;
            int most = WeddingLooks.Lights(Application.isMobilePlatform ? DeviceTier.Phone : DeviceQuality.Tier);
            for (int i = 0; i < most && i < WeddingLooks.LightSpots.Count; i++)
            {
                (double x, double y, double z) = WeddingLooks.LightSpots[i];
                var lamp = new GameObject("lueur de la fête " + i);
                lamp.transform.SetParent(_root.transform, false);
                lamp.transform.position = StyleWorld.OnGround(new Vector3((float)x, 0f, (float)z)) + Vector3.up * (float)y;
                Light light = lamp.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = StallView.LanternLight;
                light.range = 9f;
                light.shadows = LightShadows.None;
                light.enabled = false;
                _lights.Add(light);
            }
        }

        /// <summary>Les vitres et les lumières suivent les lanternes du Bourg, et la distance.</summary>
        private void Lanterns()
        {
            float lamps = _near ? StyleWorld.Lamps : 0f;
            if (_glass == null || Mathf.Abs(lamps - _lampsShown) < 0.01f) return;
            _lampsShown = lamps;
            StallView.Shine(_glass, lamps);
            foreach (Light light in _lights)
            {
                bool on = lamps > 0.02f;
                if (light.enabled != on) light.enabled = on;
                light.intensity = 1.7f * lamps;
            }
        }

        private void Measure()
        {
            Camera camera = Camera.main;
            if (camera == null) return;
            Vector3 eye = camera.transform.position;
            float dx = eye.x - (float)WeddingLooks.CenterX, dz = eye.z - (float)WeddingLooks.CenterZ, reach = (float)WeddingLooks.Reach + (_near ? 5f : 0f);   // marge : pas de clignotement
            bool near = dx * dx + dz * dz < reach * reach;
            if (near == _near) return;
            _near = near;
            foreach (GameObject part in new[] { _decor, _table, _glow, _models })
                if (part != null) part.SetActive(near);
        }

        // --- Répliques : sons, pétales, plans ----------------------------------------------------------------------------------------------

        /// <summary>Une réplique de la cérémonie vient de s'ouvrir (ou de se fermer).</summary>
        private void Cue(WeddingScene scene, WorldMarkers markers)
        {
            _shot = WeddingLooks.Shot(scene.Node);
            _shotLeft = _shot.HasValue ? (float)WeddingLooks.ShotSeconds : 0f;
            _yawAfter = float.NaN;
            if (scene.Moment != WeddingMoment.Kiss) return;
            _shower = 7f;
            if (scene.Bell) Ring();
            else
            {
                _strikesLeft = WeddingLooks.PotStrikes;
                _nextStrike = 0.5f;
            }
        }

        private AudioSource Voice()
        {
            if (_voice != null) return _voice;
            var go = new GameObject("Voix des noces");
            go.transform.SetParent(_root.transform, false);
            _voice = go.AddComponent<AudioSource>();
            _voice.playOnAwake = false;
            _voice.loop = false;
            _voice.spatialBlend = 1f;
            _voice.dopplerLevel = 0f;
            _voice.rolloffMode = AudioRolloffMode.Linear;
            _voice.minDistance = 6f;
            return _voice;
        }

        /// <summary>« À toute volée » : un passage d'une cloche d'église déjà dans le jeu ; sans elle, les coups faits par le code pour les Sept Couronnes.</summary>
        private void Ring()
        {
            AudioSource voice = Voice();
            voice.transform.position = StyleWorld.OnGround(new Vector3(-1105f, 0f, -46f)) + Vector3.up * 9f;   // le clocher
            voice.maxDistance = WorldEventsView.Hearing(3f);
            AudioClip clip = StyleCatalog.Loaded != null ? StyleCatalog.Loaded.Sound(StyleSound.ChurchBell, 0) : null;
            _peal = 0f;
            _recorded = clip != null;
            _pealLength = (float)WeddingLooks.PealSeconds;
            _nextStrike = 0f;
            _strike = 0;
            if (clip == null) return;
            (double start, double length) = BeastCalls.Cue(clip.name, clip.length, _peals++, WeddingLooks.PealSeconds);
            _pealLength = (float)length;
            voice.clip = clip;
            voice.time = Mathf.Clamp((float)start, 0f, Mathf.Max(0f, clip.length - 0.05f));
            voice.volume = 0f;
            voice.Play();
        }

        private void Sounds(WeddingScene scene, WorldMarkers markers, float deltaTime)
        {
            if (_pealLength > 0f)
            {
                _peal += deltaTime;
                if (_peal >= _pealLength)
                {
                    if (_recorded) Voice().Stop();
                    _pealLength = 0f;
                }
                else if (_recorded) Voice().volume = 0.85f * WorldEventsView.Volume * (float)BeastCalls.Envelope(_peal, _pealLength);
                else if ((_nextStrike -= deltaTime) <= 0f)
                {
                    _nextStrike = 0.95f;
                    Voice().volume = 0.7f * WorldEventsView.Volume;
                    Voice().PlayOneShot(ExplorationView.BellClip(_strike++ % 2 == 0 ? 2 : 0), 1f);
                }
            }
            if (_strikesLeft <= 0) return;
            _nextStrike -= deltaTime;
            if (_nextStrike > 0f) return;
            if (_pot == null)
            {
                float[] data = WeddingLooks.PotStrike();
                _pot = AudioClip.Create("marmite_de_lison", data.Length, 1, 22050, false);
                _pot.SetData(data, 0);
            }
            AudioSource voice = Voice();
            voice.transform.position = StyleWorld.OnGround(new Vector3((float)WeddingLooks.PotX, 0f, (float)WeddingLooks.PotZ)) + Vector3.up * 0.4f;
            voice.maxDistance = WorldEventsView.Hearing(1f);
            voice.pitch = 0.96f + 0.08f * (float)_random.NextDouble();
            voice.volume = 0.9f * WorldEventsView.Volume;
            voice.PlayOneShot(_pot, 1f);
            _strikesLeft--;
            _nextStrike = (float)WeddingLooks.PotGap * (0.85f + 0.3f * (float)_random.NextDouble());   // de toutes ses forces, pas en mesure
        }

        /// <summary>Les pétales de Lison : au passage du cortège, puis sur les mariés. Un seul système, au plafond de la machine.</summary>
        private void Shower(WeddingScene scene, WorldMarkers markers, float deltaTime)
        {
            if (_shower > 0f) _shower -= deltaTime;
            bool walk = scene.Moment == WeddingMoment.Walk, kiss = _shower > 0f;
            if ((!walk && !kiss) || !_near || markers == null || deltaTime <= 0f) return;
            int most = WeddingLooks.Petals(Application.isMobilePlatform ? DeviceTier.Phone : DeviceQuality.Tier);
            Vector3? to = markers.Gaze(kiss ? WeddingGaze.Couple : WeddingGaze.Bride), from = markers.ShownAt(WeddingLooks.Lison);
            if (!to.HasValue || !Petals(most)) return;
            _petalDebt += deltaTime * most * (kiss ? 0.22f : 0.12f);   // ils vivent quatre secondes : jamais plus que le plafond
            while (_petalDebt >= 1f)
            {
                _petalDebt -= 1f;
                Vector3 at, way;
                if (from.HasValue && (walk || _random.Next(3) == 0))
                {
                    // De la main de Lison vers la mariée.
                    at = from.Value + Vector3.up * 0.25f;
                    way = (to.Value - at) * 0.35f + new Vector3(Range(-0.6f, 0.6f), Range(1.8f, 2.6f), Range(-0.6f, 0.6f));
                }
                else
                {
                    at = to.Value + new Vector3(Range(-1.6f, 1.6f), Range(1.3f, 2.2f), Range(-1.3f, 1.3f));
                    way = new Vector3(Range(-0.3f, 0.3f), Range(-0.3f, 0.2f), Range(-0.3f, 0.3f));
                }
                float light = Mathf.Lerp(1f, 0.35f, StyleWorld.NightShare);   // matière non éclairée : elle s'assombrit avec le monde
                Color tint = _random.Next(4) == 0 ? new Color(0.75f, 0.12f, 0.14f) : new Color(1f, 0.95f, 0.92f);
                var p = new ParticleSystem.EmitParams
                {
                    position = at,
                    velocity = way,
                    startSize = Range(0.06f, 0.1f),
                    startLifetime = Range(2.6f, 4f),
                    startColor = new Color(tint.r * light, tint.g * light, tint.b * light, 0.95f),
                    rotation = Range(0f, 360f),
                    applyShapeToPosition = false,
                };
                _petals.Emit(p, 1);
            }
        }

        private float Range(float min, float max) => min + (float)_random.NextDouble() * (max - min);

        private bool Petals(int most)
        {
            if (_petals != null) return true;
            Material soft = Effects.SmokeMaterial();
            if (soft == null || most <= 0) return false;
            _petals = WorldMarkers.FireSystem(_root.transform, "Pétales de Lison", Vector3.zero, soft, most, out ParticleSystem.MainModule main);
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.startSpeed = 0f;
            main.gravityModifier = 0.16f;
            ParticleSystem.EmissionModule emission = _petals.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = _petals.shape;
            shape.enabled = false;
            _petals.Play();
            return true;
        }

        /// <summary>
        /// Un plan court : la vue se tourne en douceur vers ce que raconte la réplique, deux secondes au plus. Le joueur garde la main : s'il tourne la vue
        /// lui-même, le plan s'arrête là.
        /// </summary>
        private void Shot(WorldMarkers markers, Transform hero, CameraRig camera, float deltaTime)
        {
            if (!_shot.HasValue || deltaTime <= 0f) return;
            _shotLeft -= deltaTime;
            Vector3? to = markers != null ? markers.Gaze(_shot.Value) : null;
            if (_shotLeft <= 0f || camera == null || hero == null || !to.HasValue)
            {
                _shot = null;
                return;
            }
            float yaw = camera.Yaw;
            if (!float.IsNaN(_yawAfter) && Mathf.Abs((float)Locomotion.Wrap(yaw - _yawAfter)) > 4f)
            {
                _shot = null;
                return;
            }
            Vector3 at = hero.position;
            float dx = to.Value.x - at.x, dz = to.Value.z - at.z;
            if (dx * dx + dz * dz < 0.25f) return;
            float step = (float)WeddingLooks.ShotStep(yaw, StyleRules.FaceYaw(at.x, at.z, to.Value.x, to.Value.z), deltaTime);
            if (step != 0f) camera.Nudge(step, 0f);
            _yawAfter = yaw + step;
        }

        // --- Fin --------------------------------------------------------------------------------------------------------------------------------

        /// <summary>La noce est passée, remise, ou l'on est ailleurs : décor, lumières, sons et matières détruits.</summary>
        private void Forget()
        {
            StallView.Clear(ref _decor);
            StallView.Clear(ref _table);
            StallView.Clear(ref _glow);
            if (_models != null) Object.Destroy(_models);
            foreach (Light light in _lights)
                if (light != null) Object.Destroy(light.gameObject);
            _lights.Clear();
            if (_petals != null) Object.Destroy(_petals.gameObject);
            if (_voice != null) Object.Destroy(_voice.gameObject);
            if (_glass != null) Object.Destroy(_glass);
            if (_stuff != null) Object.Destroy(_stuff);
            _models = null;
            _petals = null;
            _voice = null;
            _glass = _stuff = null;
            _decorKey = _tableKey = _glowKey = _modelsKey = null;
            _scene = null;
            _session = null;
            _node = string.Empty;
            _shot = null;
            _shower = _pealLength = _petalDebt = 0f;
            _strikesLeft = 0;
            _near = false;
            _since = 1f;
            _lampsShown = -1f;
        }
    }
}
