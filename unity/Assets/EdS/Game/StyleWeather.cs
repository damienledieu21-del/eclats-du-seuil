using EdS.Runtime;
using EdS.World;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Sous-lot V2.2 (météo) : la pluie, les éclairs et le tonnerre, sans asset payant. Les gouttes sont des particules étirées qui tombent
    /// autour de la caméra (le shader des particules du jeu, texture « lueur »), avec des éclaboussures au sol ; l'éclair est une lumière
    /// directionnelle froide qui s'allume deux fois très vite puis s'éteint ; le tonnerre suit après le délai du cœur
    /// (<see cref="WeatherState.ThunderDelayTenths"/>). Sons : un fichier « orage », « thunder » ou « tonnerre » (et « pluie », « rain » ou
    /// « averse », joué en boucle par <see cref="StyleAudio"/>) rangé dans <c>Assets/Style/Ambience</c> ; sans eux, un tonnerre et une pluie
    /// de synthèse (faits une seule fois au démarrage). Tout est créé une fois : rien n'est alloué à chaque image. Dans une pièce, ni gouttes
    /// ni éclairs (on entend la pluie sur le toit, et le tonnerre assourdi) ; pendant le souvenir de la Rupture, rien.
    /// V3.23.17 (décision de Damien du 18 décembre 2026 : la neige qui tombe à la place de la pluie en hiver) : la part de la chute qui
    /// tombe en neige (<see cref="SnowfallLooks.SnowShare"/>, d'après la saison montrée, <see cref="SeasonView"/>) devient des flocons lents,
    /// blancs, qui dérivent (particules « lueur » face à la caméra, bruit de dérive), en nombre selon la machine
    /// (<see cref="SnowfallLooks.Profile"/>) ; la pluie, ses éclaboussures et sa nappe de son baissent d'autant. Comme la pluie : rien dans
    /// une pièce ni dans un dessous ; rien dans l'Envers (sa saison figée n'a pas de neige). Affichage seulement.
    /// V3.23.26 (décision de Damien du 19 décembre 2026, « Vallons au max ») : les flocons ne traversent plus les toits (un flocon qui entre
    /// sous un toit du décor disparaît : grille des toits autour de la caméra, <see cref="SnowShelter"/>, d'après les obstacles à toit de la
    /// carte, <see cref="Shelter"/>) ; la neige qui tombe se pose en fine couche (<see cref="SeasonView.Settle"/>) ; elle a son propre son,
    /// un souffle doux et étouffé fait par le code (<see cref="SnowfallLooks.Hush"/>), à la place du son de pluie (qui baisse d'autant).
    /// </summary>
    public sealed class StyleWeather
    {
        /// <summary>
        /// Menu d'essai (en mode Jeu) : le temps forcé à l'affichage, ou null pour le temps du monde. Ne change rien à la partie (les répliques
        /// des villageois suivent le vrai temps).
        /// </summary>
        public static WeatherKind? Forced { get; set; }

        /// <summary>Menu d'essai : force le temps d'identifiant <paramref name="id"/> (« rain »… voir <see cref="WeatherTrial.KindOf"/>) ; null ou inconnu : le temps du monde.</summary>
        public static void Force(string id) => Forced = id == null ? (WeatherKind?)null : WeatherTrial.KindOf(id);

        private const float DropArea = 34f;

        private readonly GameObject _root;
        private readonly ParticleSystem _drops;
        private readonly ParticleSystem _splashes;
        private readonly ParticleSystem _flakes;   // V3.23.17 : la neige qui tombe
        private readonly SnowfallProfile _snow;
        private readonly Light _flash;
        private readonly AudioSource _thunderSource;
        private readonly AudioClip _thunderClip;

        /// <summary>Relecture de la PR #101 : sons de synthèse faits par cette météo, détruits avec elle (une nouvelle aventure les refait).</summary>
        private readonly System.Collections.Generic.List<AudioClip> _ownedClips = new System.Collections.Generic.List<AudioClip>();
        private readonly AudioSource _rainSource;
        private readonly bool _phone;
        private float _flashAt = -99f, _thunderAt = -1f, _thunderVolume = 1f, _nextForcedFlash;
        private long _flashMinute = long.MinValue;
        private float _shownRain = -1f, _column = -1f, _rateFactor = 1f;
        private float _shownSnow = -1f, _snowColumn = -1f, _snowFactor = 1f;

        // V3.23.26 : toits, flocons abrités, son de la neige.
        private readonly SnowShelter _shelter;
        private object _stallSource;   // V3.24.6e : bâches des étals d'artisan
        private readonly System.Collections.Generic.List<(string Id, System.Collections.Generic.IReadOnlyList<(double X, double Z)> Points)> _roofs =
            new System.Collections.Generic.List<(string, System.Collections.Generic.IReadOnlyList<(double, double)>)>();
        private object _roofSource;
        private bool _roofsChanged;
        private ParticleSystem.Particle[] _flakeBuffer;
        private int _frame;
        private readonly AudioSource _snowSource;

        // Essai du 22 décembre 2026 : les nuages d'orage, l'éclair qui les éclaire, le vent de la neige.
        private readonly StormSky _sky;
        private readonly MistBanks _mist;   // essai du 23 décembre 2026 : la brume du matin, au ras du sol
        private Vector3 _lightning = new Vector3(0f, 0.35f, 1f), _lastCamera;
        private float _lightningSeed, _nextGlow, _glowAt = -99f, _snowSpeed = 1f, _shownGale = -1f;
        private bool _bolt;

        /// <summary>
        /// V3.23.17 : la part de la chute montrée qui tombe en neige (0 à 1), pour la nappe de pluie du catalogue (<see cref="StyleAudio"/>) ;
        /// 0 à l'abri et pendant le souvenir (rien n'y tombe : la pluie sur le toit s'entend comme avant).
        /// </summary>
        public static float SnowShare { get; private set; }

        private StyleWeather()
        {
            _phone = Application.isMobilePlatform;
            // À la racine de la scène (pas sous la caméra) : la pluie et l'éclair gardent leur direction quand la caméra tourne.
            _root = new GameObject("Météo (V2.2)");
            _sky = new StormSky(_root.transform);
            _mist = new MistBanks(_root.transform);
            Material template = Resources.Load<Material>(Effects.MaterialName);
            if (template == null)
            {
                Shader shader = Shader.Find("EdS/Particule");
                if (shader != null && shader.isSupported) template = new Material(shader);
            }
            Texture2D drop = UiKit.Texture("EdsInterface/Particules/lueur");
            Texture2D ring = UiKit.Texture("EdsInterface/Particules/anneau");
            if (template != null && drop != null)
            {
                _drops = Particles("Gouttes de pluie", template, drop, ParticleSystemRenderMode.Stretch, _phone ? WeatherCycle.PhoneMaxDrops : WeatherCycle.MaxDrops);
                ParticleSystem.MainModule main = _drops.main;
                main.startLifetime = 1f;   // revue Codex de la PR #101 : réglée d'après la hauteur de la caméra (Column)
                main.startSpeed = new ParticleSystem.MinMaxCurve((float)WeatherCycle.DropMinSpeed, (float)WeatherCycle.DropMaxSpeed);
                main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.04f);
                main.startColor = new Color(0.72f, 0.78f, 0.86f, 0.38f);
                ParticleSystem.ShapeModule shape = _drops.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(DropArea, DropArea, 0.1f);
                // La boîte émet vers son +Z : tournée vers le bas, les gouttes tombent (un peu penchées par le vent).
                _drops.transform.rotation = Quaternion.Euler(90f - (float)WeatherCycle.DropTilt, 20f, 0f);
                var renderer = _drops.GetComponent<ParticleSystemRenderer>();
                renderer.velocityScale = 0.045f;
                renderer.lengthScale = 1f;
            }
            // V3.23.17 : les flocons, face à la caméra, lents, qui dérivent (bruit), en nombre selon la machine.
            _snow = SnowfallLooks.Profile(DeviceQuality.Tier);
            // V3.23.26 (relecture de la PR #399) : la boîte d'émission et 6 m de marge de chaque côté, refaite tous les huitièmes de côté :
            // aucun flocon ne sort de la grille entre deux constructions.
            _shelter = new SnowShelter(_snow.Area + 12);
            if (template != null && drop != null)
            {
                _flakes = Particles("Flocons de neige (V3.23.17)", template, drop, ParticleSystemRenderMode.Billboard, _snow.MaxFlakes);
                ParticleSystem.MainModule main = _flakes.main;
                main.startLifetime = 10f;   // réglée d'après la hauteur de la caméra (SnowfallLooks.Column)
                main.startSpeed = new ParticleSystem.MinMaxCurve((float)_snow.MinSpeed, (float)_snow.MaxSpeed);
                main.startSize = new ParticleSystem.MinMaxCurve((float)_snow.MinSize, (float)_snow.MaxSize);
                main.startColor = new Color(1f, 1f, 1f, 0.85f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                ParticleSystem.ShapeModule shape = _flakes.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3((float)_snow.Area, (float)_snow.Area, 0.1f);
                _flakes.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // la boîte émet vers son +Z : vers le bas
                ParticleSystem.NoiseModule noise = _flakes.noise;   // la dérive : un souffle lent et doux
                noise.enabled = true;
                noise.strength = (float)_snow.Drift;
                noise.frequency = (float)_snow.DriftFrequency;
                noise.scrollSpeed = 0.15f;
                noise.damping = true;
                noise.octaveCount = _phone ? 1 : 2;
                noise.quality = _phone ? ParticleSystemNoiseQuality.Low : ParticleSystemNoiseQuality.Medium;
            }
            if (template != null && ring != null)
            {
                _splashes = Particles("Éclaboussures", template, ring, ParticleSystemRenderMode.HorizontalBillboard, _phone ? 120 : 400);
                ParticleSystem.MainModule main = _splashes.main;
                main.startLifetime = 0.28f;
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
                main.startColor = new Color(0.8f, 0.85f, 0.92f, 0.35f);
                ParticleSystem.ShapeModule shape = _splashes.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(16f, 16f, 0.01f);
                _splashes.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                ParticleSystem.SizeOverLifetimeModule grow = _splashes.sizeOverLifetime;
                grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.3f, 1f, 1f));
            }
            // L'éclair : une lumière froide, haute, sans ombre, éteinte le reste du temps.
            _flash = new GameObject("Éclair").AddComponent<Light>();
            _flash.transform.SetParent(_root.transform, false);
            _flash.transform.rotation = Quaternion.Euler(62f, 140f, 0f);
            _flash.type = LightType.Directional;
            _flash.color = new Color(0.78f, 0.84f, 1f);
            _flash.shadows = LightShadows.None;
            _flash.intensity = 0f;
            _flash.enabled = false;
            // Sons : le fichier du catalogue, sinon la synthèse (une fois).
            StyleCatalog catalog = StyleCatalog.Loaded;
            _thunderClip = catalog != null ? catalog.AmbienceClip(StyleAmbience.Thunder) : null;
            if (_thunderClip == null) _thunderClip = Clip("Tonnerre (synthèse)", WeatherCycle.Thunder(22050, 4.5, 2026), 22050);
            _thunderSource = Source("Tonnerre", false);
            // V3.23.26 : le son de la neige, un souffle doux et étouffé (aucun fichier).
            _snowSource = Source("Neige (synthèse)", true);
            _snowSource.clip = Clip("Neige (synthèse)", SnowfallLooks.Hush(22050, 6, 2612), 22050);
            _snowSource.volume = 0f;
            if (catalog == null || catalog.AmbienceClip(StyleAmbience.Rain) == null)
            {
                _rainSource = Source("Pluie (synthèse)", true);
                _rainSource.clip = Clip("Pluie (synthèse)", WeatherCycle.Rain(22050, 6, 1106), 22050);
                _rainSource.volume = 0f;
            }
        }

        /// <summary>
        /// V3.23.26 : les toits de la carte montrée (<paramref name="map"/>, sa fenêtre autour du secteur) : la neige ne tombe pas dessous. Relus
        /// seulement quand la carte change. V3.24.6e : et les bâches des étals d'artisan (<paramref name="stalls"/>, <see cref="StallView.Covers"/>),
        /// qui ne sont pas des obstacles.
        /// </summary>
        public void Shelter(AdventureMap map, System.Collections.Generic.IReadOnlyList<(string Id, System.Collections.Generic.IReadOnlyList<(double X, double Z)> Points)> stalls = null)
        {
            if (ReferenceEquals(map, _roofSource) && ReferenceEquals(stalls, _stallSource)) return;
            _roofSource = map;
            _stallSource = stalls;
            _roofs.Clear();
            if (map != null)
                foreach (EdS.Domain.Space.SpaceObstacle o in map.Obstacles)
                {
                    if (o.Points.Count < 3 || !SnowfallLooks.Roofed(o.Id)) continue;
                    var points = new (double X, double Z)[o.Points.Count];
                    for (int i = 0; i < points.Length; i++) points[i] = (o.Points[i].X.Raw / 10000.0, o.Points[i].Z.Raw / 10000.0);
                    _roofs.Add((o.Id, points));
                }
            if (stalls != null) _roofs.AddRange(stalls);
            _roofsChanged = true;
        }

        /// <summary>
        /// V3.23.26 : retire les flocons entrés sous un toit (ils y disparaissent : rien ne tombe dans une maison). La grille des toits est
        /// refaite quand la caméra s'éloigne de son centre ou que la carte change ; une image sur deux (une sur trois sur téléphone).
        /// </summary>
        private void Shelter(Vector3 camera)
        {
            if (_flakes == null || _flakes.particleCount == 0) return;
            // Relecture de la PR #399 : une image sur deux sur PC, une sur trois sur téléphone (les flocons tombent de quelques centimètres).
            if (++_frame % (_phone ? 3 : 2) != 0) return;
            if (_roofsChanged || _shelter.Stale(camera.x, camera.z))
            {
                _roofsChanged = false;
                _shelter.Build(camera.x, camera.z, _roofs, (x, z) => StyleWorld.OnGround(new Vector3((float)x, 0f, (float)z)).y);
            }
            if (_shelter.Roofs == 0) return;
            if (_flakeBuffer == null || _flakeBuffer.Length < _snow.MaxFlakes) _flakeBuffer = new ParticleSystem.Particle[_snow.MaxFlakes];
            int count = _flakes.GetParticles(_flakeBuffer);
            bool changed = false;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = _flakeBuffer[i].position;
                if (_flakeBuffer[i].remainingLifetime > 0f && _shelter.Covered(p.x, p.y, p.z))
                {
                    _flakeBuffer[i].remainingLifetime = 0f;
                    changed = true;
                }
            }
            if (changed) _flakes.SetParticles(_flakeBuffer, count);
        }

        /// <summary>La météo de l'aventure (les gouttes suivent la caméra donnée à <see cref="Update"/>).</summary>
        public static StyleWeather Create() => new StyleWeather();

        private ParticleSystem Particles(string name, Material template, Texture2D texture, ParticleSystemRenderMode mode, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            ParticleSystem system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = max;
            main.gravityModifier = 0f;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = mode;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var material = new Material(template) { name = name };
            material.SetTexture("_MainTex", texture);
            material.SetFloat("_SrcBlend", 5f);    // SrcAlpha
            material.SetFloat("_DstBlend", 10f);   // OneMinusSrcAlpha : gouttes claires, jamais additives
            material.SetFloat("_Intensity", 1f);
            material.SetFloat("_White", 1f);
            material.renderQueue = 3100;
            renderer.sharedMaterial = material;
            system.Play();
            return system;
        }

        private AudioSource Source(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.loop = loop;
            return source;
        }

        private AudioClip Clip(string name, float[] samples, int rate)
        {
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            _ownedClips.Add(clip);
            return clip;
        }

        /// <summary>
        /// À chaque image dans l'aventure : gouttes et éclaboussures autour de <paramref name="camera"/> d'après <paramref name="look"/>, éclair
        /// et tonnerre d'après <paramref name="state"/> (un éclair par minute du monde marquée par le cœur, <paramref name="minuteKey"/>), nappe
        /// de pluie de synthèse sans fichier. <paramref name="indoors"/> : dans une pièce ; <paramref name="hushed"/> : souvenir de la Rupture
        /// (rien) ; <paramref name="paused"/> : sons plus bas ; <paramref name="view"/> : le regard (l'éclair tombe devant lui).
        /// </summary>
        public void Update(WeatherLook look, WeatherState state, long minuteKey, Vector3 camera, bool indoors, bool hushed, bool paused, float deltaTime, Vector3 view)
        {
            // Essai du 22 décembre 2026 (orage au Cercle des pierres levées : ni pluie, ni neige) : la hauteur de la caméra se compte depuis le sol.
            // Elle était prise depuis 0 : sur un lieu haut (37 m au cercle, 230 m au col), la pluie et la neige naissaient d'autant trop haut, avec un
            // débit réduit d'autant ; les flocons mettaient une demi-minute (au col, quatre) à arriver.
            double above = WeatherCycle.AboveGround(camera.y, StyleWorld.GroundHeight(camera.x, camera.z));
            // V3.23.17 : la part qui tombe en neige (saison montrée, sol sous la caméra pour la neige du col) ; le reste tombe en pluie.
            float share = SeasonView.HasLook ? (float)SnowfallLooks.SnowShare(SeasonView.Shown, StyleWorld.OnGround(new Vector3(camera.x, 0f, camera.z)).y) : 0f;
            float fall = hushed ? 0f : (float)look.Rain;
            (double rainPart, double snowPart) = SnowfallLooks.Split(fall, share);
            float rain = (float)rainPart;
            bool outside = !indoors && !hushed;
            float shown = outside ? rain : 0f;
            float snowShown = outside ? (float)snowPart : 0f;
            SnowShare = outside ? share : 0f;   // relecture indépendante de la PR #389 : le partage réellement affiché (à l'abri, aucun)
            // Revue Codex de la PR #101 : la colonne de pluie suit la hauteur de la caméra (de près comme de 25 m de haut, les gouttes
            // touchent le sol) ; relue seulement quand elle change d'un demi-mètre.
            (double height, double life, double factor) = WeatherCycle.RainColumn(above);
            bool columnChanged = Mathf.Abs((float)height - _column) > 0.5f;
            if (columnChanged && _drops != null)
            {
                _column = (float)height;
                _rateFactor = (float)factor;
                ParticleSystem.MainModule main = _drops.main;
                main.startLifetime = (float)life;
            }
            if (Mathf.Abs(shown - _shownRain) > 0.01f || columnChanged)
            {
                _shownRain = shown;
                if (_drops != null)
                {
                    ParticleSystem.EmissionModule e = _drops.emission;
                    e.rateOverTime = shown * _rateFactor * (float)(_phone ? WeatherCycle.PhoneDropRate : WeatherCycle.DropRate);
                }
                if (_splashes != null)
                {
                    ParticleSystem.EmissionModule e = _splashes.emission;
                    e.rateOverTime = shown * (_phone ? 60f : 220f);
                }
            }
            if (_flakes != null)
            {
                bool sudden = false;
                float gale = Gale(outside ? (float)look.Storm : 0f);
                (double snowHeight, double snowLife, double snowFactor) = SnowfallLooks.Column(above, _snow.MinSpeed * _snowSpeed);
                bool snowColumnChanged = Mathf.Abs((float)snowHeight - _snowColumn) > 0.5f || gale != _shownGale;
                _shownGale = gale;
                if (snowColumnChanged)
                {
                    _snowColumn = (float)snowHeight;
                    _snowFactor = (float)snowFactor;
                    ParticleSystem.MainModule main = _flakes.main;
                    main.startLifetime = (float)snowLife;
                }
                if (Mathf.Abs(snowShown - _shownSnow) > 0.01f || snowColumnChanged)
                {
                    sudden = snowShown > _shownSnow + 0.15f;
                    _shownSnow = snowShown;
                    ParticleSystem.EmissionModule e = _flakes.emission;
                    e.rateOverTime = snowShown * _snowFactor * _snowSpeed * (float)_snow.Rate;   // plus vite, donc plus nombreux : aussi serrés
                }
                // Émis un peu contre le vent : la chute se referme sur la caméra.
                float lean = 0.5f * _snowColumn * Mathf.Tan(gale * Mathf.Deg2Rad);
                Vector3 at = camera - new Vector3(WindX, 0f, WindZ) * lean;
                _flakes.transform.position = new Vector3(at.x, StyleWorld.GroundHeight(camera.x, camera.z) + _snowColumn, at.z);
                // Partie chargée en pleine chute, sortie d'une maison, arrivée ailleurs : l'air est déjà plein de flocons (ils tombent lentement).
                if (snowShown > 0.05f && (sudden || (camera - _lastCamera).sqrMagnitude > 900f)) Fill(_flakes, (float)snowLife);
                _lastCamera = camera;
                Shelter(camera);   // V3.23.26 : pas de flocon sous un toit
            }
            // V3.23.26 : la neige se pose en fine couche pendant la chute (dehors), et fond doucement après.
            SeasonView.Settle(snowShown, outside, deltaTime);   // revue Codex de la PR #399 : plaine et col séparés, sans l'altitude de la caméra
            // V3.23.26 : le son de la neige (souffle doux, étouffé), dehors seulement ; la pluie, elle, baisse de la part de neige.
            if (_snowSource != null)
            {
                StyleCatalog snowCatalog = StyleCatalog.Loaded;
                float target = (float)SnowfallLooks.HushVolume(snowShown, !outside || SoundMixer.Underwater)
                    * (snowCatalog != null ? snowCatalog.AmbienceVolume : 0.6f) * (paused ? 0.5f : 1f) * SoundMixer.Gain(SoundBus.Ambience);
                _snowSource.volume = Mathf.MoveTowards(_snowSource.volume, target, deltaTime * 0.3f);
                if (_snowSource.volume > 0.001f && !_snowSource.isPlaying) _snowSource.Play();
                else if (_snowSource.volume <= 0.001f && target <= 0f && _snowSource.isPlaying) _snowSource.Pause();
            }
            // V2.24 : au-dessus du sol affiché sous la caméra (relief).
            if (_drops != null) _drops.transform.position = StyleWorld.OnGround(new Vector3(camera.x - 2f, _column, camera.z - 2f));
            if (_splashes != null) _splashes.transform.position = StyleWorld.OnGround(new Vector3(camera.x, 0.05f, camera.z));

            // Éclairs : un par minute du monde marquée par le cœur ; en essai forcé, toutes les 12 à 30 secondes.
            float now = Time.time;
            bool storm = !hushed && look.Storm > 0.3;
            if (storm && Forced == WeatherKind.Storm)
            {
                if (now >= _nextForcedFlash)
                {
                    Strike(now, 0.6f + Mathf.Repeat(now * 7.3f, 2.4f), indoors, view);
                    _nextForcedFlash = now + 12f + Mathf.Repeat(now * 13.7f, 18f);
                }
            }
            else if (!hushed && state.Lightning && minuteKey != _flashMinute)
            {
                _flashMinute = minuteKey;
                Strike(now, state.ThunderDelayTenths / 10f, indoors, view);
            }
            // La lumière de l'éclair : deux battements doux (WeatherCycle.SkyFlash), rien dans une pièce. Entre deux éclairs, des lueurs sourdes et sans
            // bruit courent dans les nuages d'un orage installé.
            if (storm && !indoors && look.Storm > 0.6 && now >= _nextGlow)
            {
                if (_nextGlow > 0f && now - _flashAt > 3f)
                {
                    _glowAt = now;
                    Aim(view, now, false);
                }
                _nextGlow = now + 6f + Mathf.Repeat(now * 5.7f, 9f);
            }
            float flash = (float)WeatherCycle.SkyFlash(now - _flashAt), glow = 0.4f * (float)WeatherCycle.SkyFlash((now - _glowAt) * 0.6f);
            bool lit = flash > 0f && !indoors;
            if (_flash.enabled != lit) _flash.enabled = lit;
            if (lit) _flash.intensity = flash * 2.4f;
            if (outside) _mist.Update((float)look.Mist, camera, deltaTime);
            else _mist.Hide();
            _sky.Update(look, outside, camera, outside ? Mathf.Max(flash, glow) : 0f, _lightning, _bolt ? _lightningSeed : 0f, deltaTime);
            if (_thunderAt > 0f && now >= _thunderAt)
            {
                _thunderAt = -1f;
                StyleCatalog catalog = StyleCatalog.Loaded;
                // Revue Codex de la PR #101 : le volume d'ambiance du catalogue, sans plancher (0 : muet), comme la pluie.
                float volume = (catalog != null ? catalog.AmbienceVolume : 0.8f) * _thunderVolume * (paused ? 0.5f : 1f) * SoundMixer.Gain(SoundBus.Ambience);   // V2.54 : mixage
                _thunderSource.pitch = 0.9f + Mathf.Repeat(now * 3.1f, 0.25f);
                // Revue de la PR #267 : pas de tonnerre sous l'eau ; limite de voix.
                if (_thunderClip != null && !SoundMixer.Underwater && SoundMixer.TryStart(SoundPriority.Normal, _thunderClip.length))
                    _thunderSource.PlayOneShot(_thunderClip, volume);
            }

            // Pluie de synthèse (sans fichier « pluie ») : même volume que la nappe du catalogue. V3.23.17 (revue Codex de la PR #389) : à
            // l'abri, la chute entière, non partagée (on entend la pluie sur le toit, comme la nappe du catalogue : SnowShare y vaut 0).
            if (_rainSource != null)
            {
                StyleCatalog catalog = StyleCatalog.Loaded;
                float heard = (float)SnowfallLooks.HeardRain(fall, share, !outside);
                float target = hushed ? 0f : (float)StyleRules.AmbienceVolume(StyleAmbience.Rain, double.NaN, false, false, indoors, 0, heard)
                    * (catalog != null ? catalog.AmbienceVolume : 0.6f) * (paused ? 0.5f : 1f) * SoundMixer.Gain(SoundBus.Ambience)
                    * (SoundMixer.Underwater ? 0f : 1f);   // revue de la PR #267 : pas de pluie sous l'eau
                _rainSource.volume = Mathf.MoveTowards(_rainSource.volume, target, deltaTime * 0.4f);
                if (_rainSource.volume > 0.001f && !_rainSource.isPlaying) _rainSource.Play();
                else if (_rainSource.volume <= 0.001f && target <= 0f && _rainSource.isPlaying) _rainSource.Pause();
            }
        }

        /// <summary>Le vent des flocons (sens fixe, comme celui des gouttes).</summary>
        private const float WindX = 0.342f, WindZ = 0.94f;

        /// <summary>Le vent d'orage sur les flocons (<see cref="WeatherCycle.Gale"/>), réglé par paliers ; rend son inclinaison (degrés).</summary>
        private float Gale(float storm)
        {
            (double speed, double tilt) = WeatherCycle.Gale(Mathf.Round(storm * 10f) / 10f);
            if ((float)tilt == _shownGale) return _shownGale;
            _snowSpeed = (float)speed;
            float fall = 0.5f * (float)(_snow.MinSpeed + _snow.MaxSpeed), side = fall * _snowSpeed * Mathf.Tan((float)tilt * Mathf.Deg2Rad);
            ParticleSystem.VelocityOverLifetimeModule wind = _flakes.velocityOverLifetime;
            wind.enabled = tilt > 0;
            wind.space = ParticleSystemSimulationSpace.World;
            wind.x = new ParticleSystem.MinMaxCurve(side * WindX);
            wind.y = new ParticleSystem.MinMaxCurve(-(float)_snow.MinSpeed * (_snowSpeed - 1f));
            wind.z = new ParticleSystem.MinMaxCurve(side * WindZ);
            return (float)tilt;
        }

        /// <summary>Remplit l'air : le système avance d'une vie en quelques grands pas (pas des centaines de petits).</summary>
        private static void Fill(ParticleSystem system, float life)
        {
            const int Steps = 8;
            for (int i = 0; i < Steps; i++) system.Simulate(life / Steps, false, i == 0, false);
            system.Play();
        }

        /// <summary>Où tombe l'éclair dans le ciel : devant le regard, à 40 degrés près, pour qu'on le voie.</summary>
        private void Aim(Vector3 view, float now, bool bolt)
        {
            float turn = Mathf.Atan2(view.x, view.z) + (Mathf.Repeat(now * 11.3f, 1f) - 0.5f) * 1.4f;
            _lightning = new Vector3(Mathf.Sin(turn), 0.3f + 0.15f * Mathf.Repeat(now * 3.7f, 1f), Mathf.Cos(turn)).normalized;
            _lightningSeed = 1f + Mathf.Repeat(now * 17.9f, 90f);
            _bolt = bolt;
        }

        private void Strike(float now, float delay, bool indoors, Vector3 view)
        {
            _flashAt = now;
            Aim(view, now, true);
            _thunderAt = now + Mathf.Max(0.2f, delay);
            // Le tonnerre lointain est plus doux ; dans une pièce, assourdi.
            _thunderVolume = (delay > 2f ? 0.55f : 1f) * (indoors ? 0.45f : 1f);
        }

        /// <summary>Coupe tout (fin de l'aventure).</summary>
        public void Destroy()
        {
            SnowShare = 0f;   // V3.23.17
            _sky.Destroy();
            _mist.Release();   // sa matière est partagée : pas détruite par la boucle ci-dessous
            if (_rainSource != null) _rainSource.Stop();
            if (_snowSource != null) _snowSource.Stop();   // V3.23.26
            _thunderSource.Stop();
            foreach (AudioClip clip in _ownedClips)
                if (clip != null) Object.Destroy(clip);
            _ownedClips.Clear();
            // Les matériaux propres à chaque système (gouttes, éclaboussures et, V3.23.17, flocons : tous sous _root) sont libérés.
            foreach (ParticleSystemRenderer r in _root.GetComponentsInChildren<ParticleSystemRenderer>())
                if (r.sharedMaterial != null) Object.Destroy(r.sharedMaterial);
            Object.Destroy(_root);
        }
    }
}
