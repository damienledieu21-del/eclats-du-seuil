using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace EdS.Game
{
    /// <summary>
    /// Essai réaliste (choix de Damien du 26 octobre 2026 : « un mélange de réaliste et de stylisé coloré », « lumineux, réaliste mais pas
    /// trop ») : le ciel, la lumière du soleil, la lumière d'ambiance, la brume et les couleurs de l'image, puis le sol en terrain à trois
    /// couches (terre, roche, herbe) et la forêt autour de l'aire. Tout vient du <see cref="StyleCatalog"/> ; sans ciel ni textures de sol,
    /// rien ne change. Affichage seulement : le moteur, les emprises et les obstacles restent les mêmes.
    /// </summary>
    public static class StyleWorld
    {
        private static Camera _camera;
        private static Light _sun;
        private static Tonemapping _tone;
        private static ColorLookup _lookup;   // V3.26.2 : notre rendu des tons (SceneTones), une table calculée une fois
        private static Texture2D _tones;
        private static ColorAdjustments _colors;
        private static Bloom _bloom;
        private static Vignette _vignette;

        /// <summary>L'ambiance réaliste est en place (ciel du catalogue posé).</summary>
        public static bool Active { get; private set; }

        /// <summary>
        /// Pose le ciel, la brume, la lumière et les couleurs de l'image du catalogue sur <paramref name="camera"/> (à appeler une fois,
        /// après la création du soleil). Sans catalogue ou sans ciel : rien, et false.
        /// </summary>
        private static RenderPipelineAsset _projectPipeline, _modestPipeline;   // V2.53 : rendu du projet remplacé par celui du PC modeste

        /// <summary>
        /// V2.53 (relecture de la PR #265) : à la sortie du mode Jeu dans l'éditeur, remet le rendu du projet s'il a été remplacé par celui
        /// du PC modeste, puis se désabonne. Sans effet s'il est appelé deux fois.
        /// </summary>
        public static void RestoreProjectPipeline()
        {
            Application.quitting -= RestoreProjectPipeline;
            if (_modestPipeline != null && QualitySettings.renderPipeline == _modestPipeline) QualitySettings.renderPipeline = _projectPipeline;
            _projectPipeline = null;
            _modestPipeline = null;
        }

        public static bool Ambience(Camera camera)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (camera == null || catalog == null || catalog.Sky == null) return false;
            _camera = camera;
            // Essai réaliste 4 : sur téléphone, le rendu léger du catalogue (ombres et effets réduits) ; l'ordinateur garde celui du projet.
            // Revue Codex de la PR #59 : les réglages du téléphone du sous-lot 11.8 coupent les ombres (qualité et soleil) ; avec le rendu
            // léger, le soleil retrouve des ombres dures (35 m, deux cascades, réglées dans ce rendu).
            bool phoneShadows = Application.isMobilePlatform && catalog.PhonePipeline != null;
            if (phoneShadows)
            {
                QualitySettings.renderPipeline = catalog.PhonePipeline;
                // Nom qualifié : URP a aussi un ShadowQuality (UnityEngine.Rendering.Universal) ; non qualifié, Unity refuse de compiler
                // (essai de Damien du 27 octobre 2026 au soir).
                QualitySettings.shadows = UnityEngine.ShadowQuality.HardOnly;
            }
            // V2.53 (audit des performances, docs/PERFS.md) : un PC modeste (ou le réglage Basse) prend le rendu léger du menu : ombres sur
            // 50 m en deux cascades (au lieu de 90 m en quatre, carte 4096), dures, MSAA ×2, sans occlusion de l'écran.
            // Dans l'éditeur, le rendu du projet est remis à la sortie du mode Jeu (le réglage de qualité serait sinon gardé, et la préparation
            // réglerait le rendu léger comme celui de l'ordinateur).
            else if (!Application.isMobilePlatform && DeviceQuality.Tier == DeviceTier.Modest && catalog.ModestPipeline != null
                && QualitySettings.renderPipeline != catalog.ModestPipeline)
            {
                // Relecture de la PR #265 : gestionnaire nommé et idempotent (aucun abonnement qui s'accumule sans rechargement du domaine) ;
                // si l'éditeur est tué en plein jeu, EdsRenderRestore remet le rendu du projet à sa prochaine ouverture.
                _projectPipeline = QualitySettings.renderPipeline;
                _modestPipeline = catalog.ModestPipeline;
                QualitySettings.renderPipeline = catalog.ModestPipeline;
                if (Application.isEditor)
                {
                    Application.quitting -= RestoreProjectPipeline;
                    Application.quitting += RestoreProjectPipeline;
                }
            }
            // Sous-lot V2.1 : une copie du ciel, dont la clarté et la teinte suivent l'heure (le ciel du catalogue n'est jamais modifié).
            if (_sky == null)
            {
                _sky = HourSky(catalog.Sky) ?? new Material(catalog.Sky);
                _skyExposure = _sky.HasProperty("_Exposure") ? _sky.GetFloat("_Exposure") : 1f;
                _skyTint = _sky.HasProperty("_Tint") ? _sky.GetColor("_Tint") : Color.white;
                _skyMoon = ReadSkyMoon(_sky);
            }
            RenderSettings.skybox = _sky;
            camera.clearFlags = CameraClearFlags.Skybox;
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (light.type == LightType.Directional)
                {
                    _sun = light;
                    if (phoneShadows) light.shadows = LightShadows.Hard;
                    break;
                }
            // Couleurs de l'image : volume global d'URP (tons, exposition, contraste, saturation, halo, vignette). Sans URP, rien.
            if (GraphicsSettings.currentRenderPipeline != null)
            {
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
                var go = new GameObject("Essai de style : couleurs de l'image");
                Volume volume = go.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 10f;
                VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
                volume.sharedProfile = profile;
                _tone = profile.Add<Tonemapping>(true);
                _tone.mode.value = TonemappingMode.Neutral;
                _lookup = profile.Add<ColorLookup>(true);
                _lookup.texture.value = Tones();
                _lookup.contribution.value = 0f;   // dehors seulement (Refresh) ; pièces, dessous, souvenir et Envers gardent Neutral
                _colors = profile.Add<ColorAdjustments>(true);
                _bloom = profile.Add<Bloom>(true);
                _bloom.threshold.value = IndoorBloomThreshold;
                _vignette = profile.Add<Vignette>(true);
            }
            Active = true;
            Refresh();
            return true;
        }

        /// <summary>Seuil du halo des pièces, des dessous, du souvenir et de l'Envers (dehors : <see cref="LightTable.BloomThreshold"/>).</summary>
        private const float IndoorBloomThreshold = 1.1f;

        /// <summary>
        /// V3.26.2 : la table du rendu des tons pour « Color Lookup » d'URP, à la taille que demande le rendu en cours (sinon URP l'ignore) ; null sans URP :
        /// il reste alors le rendu Neutral.
        /// </summary>
        private static Texture2D Tones()
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline)) return null;
            int size = pipeline.colorGradingLutSize;
            if (size < 2 || size > 65) return null;
            if (_tones != null && _tones.height == size) return _tones;
            if (_tones != null) Object.Destroy(_tones);
            float[] table = SceneTones.Lookup(size);
            var pixels = new Color[size * size * size];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color(table[i * 3], table[i * 3 + 1], table[i * 3 + 2], 1f);
            _tones = new Texture2D(size * size, size, TextureFormat.RGBAHalf, false, true) { name = "Rendu des tons" };   // sans conversion sRGB : URP l'exige
            _tones.wrapMode = TextureWrapMode.Clamp;
            _tones.filterMode = FilterMode.Bilinear;
            _tones.SetPixels(pixels);
            _tones.Apply(false, true);
            return _tones;
        }

        /// <summary>
        /// V3.26.2 : le ciel accordé à l'heure (« EdS/Ciel »), qui reprend le panorama du catalogue et ses réglages ; null si la carte graphique ne le
        /// prend pas ou si le ciel du catalogue n'est pas un panorama entier : il reste alors teinté, comme avant.
        /// </summary>
        private static Material HourSky(Material sky)
        {
            _hourSky = false;
            if (!sky.HasProperty("_MainTex") || sky.GetTexture("_MainTex") == null || sky.HasProperty("_Mapping") && sky.GetFloat("_Mapping") < 0.5f) return null;
            Material material = GameMaterial("EdsCiel", "EdS/Ciel");
            if (material == null) return null;
            material.SetTexture("_MainTex", sky.GetTexture("_MainTex"));
            if (sky.HasProperty("_Tint")) material.SetColor("_Tint", sky.GetColor("_Tint"));
            if (sky.HasProperty("_Rotation")) material.SetFloat("_Rotation", sky.GetFloat("_Rotation"));
            float exposure = sky.HasProperty("_Exposure") ? sky.GetFloat("_Exposure") : 1f;
            material.SetFloat("_Exposure", exposure);
            material.SetFloat("_Photo", exposure);
            _hourSky = true;
            return material;
        }

        private static bool _hourSky;

        /// <summary>V3.26.2 : les valeurs de <see cref="LightTable"/> montrées dehors, remplies sur place (rien n'est créé à chaque image).</summary>
        private static readonly double[] Values = new double[(int)LightValue.Count];

        /// <summary>La valeur montrée d'un réglage (<see cref="LightTuning.Names"/>).</summary>
        internal static double Shown(LightValue value) => Values[(int)value];

        /// <summary>V3.26.2 : force des lanternes et des fenêtres, réglée pour l'espace Linéaire.</summary>
        public static float LanternForce => Active ? (float)Values[(int)LightValue.Lanterns] : 1.5f;

        /// <summary>V3.26.2 : part du ciel qui passe devant l'horizon peint (les montagnes se perdent dans la brume) ; 0 avec le ciel de secours.</summary>
        public static float HorizonHaze { get; private set; }

        /// <summary>La caméra de l'ambiance du dehors (photos de contrôle).</summary>
        internal static Camera OutdoorCamera => Active ? _camera : null;

        private static float V(LightValue value) => (float)Values[(int)value];

        private static Color Tone(LightValue first) => new Color(V(first), V(first + 1), V(first + 2));

        private static Vector4 Hue(LightValue first, float w)
        {
            StyleTint hue = LinearColor.Hue(new StyleTint(Values[(int)first], Values[(int)first + 1], Values[(int)first + 2]));
            return new Vector4((float)hue.R, (float)hue.G, (float)hue.B, w);
        }

        private static readonly int SnowSunId = Shader.PropertyToID("_EdsSnowSun"), SnowShadeId = Shader.PropertyToID("_EdsSnowShade"), ShineId = Shader.PropertyToID("_EdsGroundShine"),
            PanoramaId = Shader.PropertyToID("_Panorama"), SkyLowId = Shader.PropertyToID("_Horizon"), SkyHighId = Shader.PropertyToID("_Haut"), CloudId = Shader.PropertyToID("_Clair"),
            CloudShadeId = Shader.PropertyToID("_Sombre"), GlowId = Shader.PropertyToID("_Lueur"), GlowForceId = Shader.PropertyToID("_LueurForce"),
            CoverId = Shader.PropertyToID("_Couvert"), StarsId = Shader.PropertyToID("_Etoiles"), SunId = Shader.PropertyToID("_Soleil");

        private static float _paving = -1f;

        /// <summary>V3.26.2 : les pavés brillent un peu le soir et sous la pluie ; leur matière n'est touchée que quand la brillance change vraiment.</summary>
        private static void ShinePaving(float shine)
        {
            if (Mathf.Abs(shine - _paving) < 0.02f || !SurfaceMaterials.TryGetValue(StyleSurface.Cobble, out Material paving) || paving == null) return;
            _paving = shine;
            paving.SetFloat("_Smoothness", 0.1f + 0.5f * shine);
        }

        /// <summary>
        /// Recopie les réglages du catalogue (soleil, ambiance, brume, couleurs). Appelée à chaque image dans l'éditeur : Damien règle les
        /// curseurs du catalogue pendant le jeu et voit le résultat aussitôt.
        /// </summary>
        public static void Refresh()
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            // Sous-lot V1.9.8 : le souvenir de la Rupture a sa propre ambiance, avant celle des pièces.
            if (Memory)
            {
                MemoryLight(catalog);
                return;
            }
            if (Indoors)
            {
                IndoorLight(catalog);
                return;
            }
            if (!Active || catalog == null) return;
            if (_camera != null && catalog.Sky != null) _camera.clearFlags = CameraClearFlags.Skybox;
            // Sous-lot V2.1 : la lumière de l'heure (facteurs sur les réglages du catalogue, qui restent ceux du plein jour).
            DayLight light = _hasLight ? _light : DayCycle.At(12 * 60);
            if (Application.isEditor && catalog.PreviewHour >= 0f) light = DayCycle.At(catalog.PreviewHour * 60f);
            light = LightTuning.Light(light);
            // Sous-lot V2.2 : le temps (facteurs par-dessus l'heure ; temps clair : aucun changement).
            WeatherLook weather = _weather;
            // V3.26.2 : l'heure, le temps et la neige du sol viennent de la table (LightTable) ; les curseurs du catalogue s'appliquent en écart à leurs valeurs
            // d'origine (aucun écart : la table telle quelle).
            LightTable.Fill(Values, light, weather, SeasonView.GroundSnow, LightTuning.Current);
            // La clarté de la nuit se règle dans le catalogue (1 : la nuit prévue) ; elle ne touche pas le jour.
            float ambient = Mathf.Lerp(1f, catalog.NightBrightness, (float)light.Night);
            Color ambientTint = Tint(_feast.AmbientTint) * ambient;   // F6 : teinte de la fête
            // Sous-lot V2.6 : près d'une cicatrice du Seuil, la lumière tire vers le froid.
            ambientTint = Color.Lerp(ambientTint, ambientTint * ScarCold, _scarFade);
            // V3.24.7 : la Nuit Rouge rougit la lumière de la nuit (et la brume, et la lune plus bas), jamais le jour.
            float redMoon = RedMoon * (float)light.Night;
            StyleTint redSnow = LinearColor.ToLinear(MoonLooks.SnowTint);   // V3.26.2 : un facteur d'écran, porté en lumière
            Shader.SetGlobalVector(RedSnowId, new Vector4((float)(redSnow.R * MoonLooks.SnowLevel), (float)(redSnow.G * MoonLooks.SnowLevel), (float)(redSnow.B * MoonLooks.SnowLevel), (float)MoonLooks.SnowShareOf(redMoon)));
            Shader.SetGlobalVector(SnowSunId, Hue(LightValue.SnowSunR, V(LightValue.SnowWrap)));
            Shader.SetGlobalVector(SnowShadeId, Hue(LightValue.SnowShadeR, 1f));
            Color horizonTint = Tone(LightValue.HorizonR) * ambientTint;
            HorizonLight = redMoon > 0f ? Color.Lerp(horizonTint, horizonTint * Tint(MoonLooks.HorizonTint), redMoon) : horizonTint;   // V2.29.2 : la lumière de l'heure teinte les panoramas peints de l'horizon ; correctifs du 21 décembre 2026 : il rougit plus que le sol
            if (redMoon > 0f) ambientTint = Color.Lerp(ambientTint, ambientTint * Tint(MoonLooks.NightTint), redMoon);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Tone(LightValue.UpR) * catalog.AmbientSkyShift * ambientTint;
            RenderSettings.ambientEquatorColor = Tone(LightValue.SideR) * catalog.AmbientHorizonShift * ambientTint;
            RenderSettings.ambientGroundColor = Tone(LightValue.DownR) * catalog.AmbientGroundShift * ambientTint;
            // Sous-lot V2.2 : sans brume au catalogue, la brume du matin et la pluie en posent une quand même (de 30 à 180 m par temps clair).
            bool catalogFog = catalog.FogEnd > catalog.FogStart;
            bool weatherFog = weather.FogEnd < 0.95 || _feast.FogEnd < 0.95;   // F6 : brume de la fête (Échos, Givre, semailles, moissons)
            // V3.26.2 : les distances viennent de la table (le lointain se perd dans la brume), jamais au-delà de ce que la machine affiche.
            float fogStart = V(LightValue.FogStart), fogEnd = Mathf.Min(V(LightValue.FogEnd), catalogFog ? catalog.FogEnd : 180f);
            // Sous-lot V2.27 (plan de la grande carte, § 6.2) : dehors, avec le terrain de la région chargé par cases, la brume recule jusqu'à
            // la distance de vue de la machine (600 m sur téléphone, 900 m sur PC modeste) ; la brume du temps la rapproche toujours.
            if (ViewDistance > 0f && catalogFog)
            {
                fogEnd = Mathf.Min(V(LightValue.FogEnd), Mathf.Max(catalog.FogEnd, ViewDistance));
            }
            RenderSettings.fog = catalogFog || weatherFog;
            RenderSettings.fogMode = FogMode.Linear;
            // Essai du 23 décembre 2026 (« la brume lointaine reste bleu clair » sous un plafond noir) : la brume prend le gris des nuages ; ils partent d'elle.
            Color fogNow = Tone(LightValue.FogR) * catalog.FogShift * Tint(weather.FogTint) * Tint(_feast.FogTint);
            fogNow = Tint(AirLooks.Fog(new StyleTint(fogNow.r, fogNow.g, fogNow.b), weather, light.Night));
            HorizonVeil = (float)AirLooks.HorizonVeil(weather);
            RenderSettings.fogColor = Color.Lerp(fogNow, ScarCold * (0.4f + 0.6f * Mathf.Min(1f, (float)light.AmbientLevel * ambient) * (float)weather.Ambient), _scarFade * 0.7f);
            if (_scarFade > 0.01f) RenderSettings.fog = true;
            if (redMoon > 0f) RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, RenderSettings.fogColor * Tint(MoonLooks.FogTint), redMoon);   // V3.24.7
            HorizonHaze = _hourSky ? V(LightValue.HorizonHaze) : 0f;
            Shader.SetGlobalVector(ShineId, Lit(RenderSettings.fogColor, V(LightValue.Shine)));
            ShinePaving(V(LightValue.Shine));
            if (_sky != null)
            {
                if (_hourSky) PaintSky(redMoon, (float)weather.Sky);
                else if (_sky.HasProperty("_Exposure"))
                    _sky.SetFloat("_Exposure", _skyExposure * (float)light.SkyLevel * Mathf.Lerp(1f, catalog.NightBrightness, (float)light.Night) * (float)weather.Sky);
                // Correctifs du 21 décembre 2026 : la Nuit Rouge, le ciel et ses nuages rougissent aussi (ils restaient bleu nuit).
                Color skyTint = _skyTint * Tint(light.FogTint) * Tint(weather.FogTint);
                if (redMoon > 0f) skyTint = Color.Lerp(skyTint, skyTint * Tint(MoonLooks.SkyTint), redMoon);
                if (_sky.HasProperty("_Tint") && !_hourSky) _sky.SetColor("_Tint", skyTint);
            }
            Lamps = Mathf.Max(Mathf.Max((float)light.Lamps, (float)weather.Lamps), (float)_feast.Lamps * (float)light.Night);   // F6 : lanternes de fête la nuit
            NightShare = (float)light.Night;
            // La brume du matin et la pluie rapprochent la brume du catalogue (jamais à moins de 9 m : on voit toujours autour de soi).
            // Sous-lot V2.6 : brume froide plus proche près d'une cicatrice. V2.94 (défaut 23) : le début reste avant la fin (FogRules), sinon
            // la brume linéaire inversée couvre tout l'écran (terres corrompues en gris-blanc).
            (double start, double end) = FogRules.Range(fogStart, fogEnd, weather.FogStart, weather.FogEnd, _feast.FogEnd, _scarFade);
            // Essai du 23 décembre 2026 : la brume du matin a ses propres distances, quelle que soit la vue de la machine.
            (start, end) = AirLooks.WithMist((start, end), weather.Mist);
            RenderSettings.fogStartDistance = (float)start;
            RenderSettings.fogEndDistance = (float)end;
            if (_camera != null) _camera.farClipPlane = Mathf.Max(Mathf.Max(250f, catalog.FogEnd + 20f), ViewDistance > 0f ? ViewDistance + 20f : 0f);
            if (_sun != null)
            {
                // Le jour, le soleil du catalogue ; la nuit, la lune (froide, haute, à l'opposé) ; entre les deux, l'aube rose et le soir orangé.
                _sun.color = Tone(LightValue.SunR) * catalog.SunColorShift;
                _sun.intensity = V(LightValue.Sun) * catalog.SunIntensityShift * Mathf.Lerp(1f, catalog.NightBrightness, (float)light.Night);
                // Correctifs du 21 décembre 2026 : la lumière de la nuit vient de la lune qu'on voit (celle du panorama du ciel, que la lune fendue
                // couvre). Le relais avec le soleil se fait toujours lumière éteinte (DayCycle.MoonRises, MoonSets) : aucune ombre ne saute.
                _sun.transform.rotation = light.Moon && _skyMoon.HasValue ? Quaternion.LookRotation(-_skyMoon.Value, Vector3.up)
                    : Quaternion.Euler((float)light.Height(catalog.SunHeight), catalog.SunTurn + (light.Moon ? 180f : 0f), 0f);
                if (light.Moon && redMoon > 0f) _sun.color = Color.Lerp(_sun.color, _sun.color * Tint(MoonLooks.MoonlightTint), redMoon);   // V3.24.7 : la lune rouge éclaire rouge
                if (_hourSky)
                {
                    Vector3 from = _sun.transform.rotation * new Vector3(0f, 0f, -1f);
                    _sky.SetVector(SunId, new Vector4(from.x, from.y, from.z, 0f));
                }
                _outdoorSunSaved = false;   // revue Codex de la PR #310 : le dehors a repris sa lumière ; la prochaine entrée la regardera de nouveau
            }
            if (_colors != null)
            {
                _colors.postExposure.value = V(LightValue.Exposure) + catalog.ExposureShift + BrightnessSetting.ExposureOffset;   // V2.13 : curseur de luminosité
                _colors.contrast.value = V(LightValue.Contrast) + catalog.ContrastShift;
                _colors.saturation.value = V(LightValue.Saturation) + catalog.SaturationShift - 70f * _scarFade;   // sous-lot V2.6 : couleurs fanées
                _lookup.contribution.value = Mathf.Clamp01(V(LightValue.Tones));
                _bloom.threshold.value = (float)LightTable.BloomThreshold;
                _vignette.intensity.value = catalog.Vignette;
                // Le halo coûte cher sur téléphone (Note8) : seulement sur ordinateur.
                _bloom.active = DeviceQuality.Scene.Bloom && catalog.Bloom > 0f;
                _bloom.intensity.value = V(LightValue.Bloom) * catalog.BloomShift;
            }
            if (Envers) ApplyEnversLight(catalog);   // V2.51b : la lumière, le ciel et la brume de l'Envers remplacent ceux de l'heure
        }

        /// <summary>Une couleur d'écran portée en lumière pour une globale des shaders (Unity ne convertit pas un <c>Vector4</c>).</summary>
        private static Vector4 Lit(Color screen, float w) =>
            new Vector4((float)LinearColor.ToLinear(screen.r), (float)LinearColor.ToLinear(screen.g), (float)LinearColor.ToLinear(screen.b), w);

        /// <summary>V3.26.2 : les couleurs du ciel de l'heure ; la Nuit Rouge les rougit comme elle rougissait le panorama (la brume l'est déjà).</summary>
        private static void PaintSky(float redMoon, float clarity)
        {
            Color red = redMoon > 0f ? Color.Lerp(Color.white, Tint(MoonLooks.SkyTint), redMoon) : Color.white;
            _sky.SetFloat(PanoramaId, V(LightValue.Panorama));
            _sky.SetFloat("_Exposure", _skyExposure * clarity);
            _sky.SetColor("_Tint", _skyTint);
            _sky.SetColor(SkyLowId, RenderSettings.fogColor);
            _sky.SetColor(SkyHighId, Tone(LightValue.ZenithR) * red);
            _sky.SetColor(CloudId, Tone(LightValue.CloudR) * red);
            _sky.SetColor(CloudShadeId, Tone(LightValue.CloudShadeR) * red);
            _sky.SetColor(GlowId, Tone(LightValue.GlowR) * red);
            _sky.SetFloat(GlowForceId, V(LightValue.Glow));
            _sky.SetFloat(CoverId, V(LightValue.Cover));
            _sky.SetFloat(StarsId, V(LightValue.Stars));
        }

        /// <summary>V3.26.2 : hors du dehors, le rendu des tons et le halo d'avant.</summary>
        private static void PlainTones()
        {
            if (_lookup != null) _lookup.contribution.value = 0f;
            if (_bloom != null) _bloom.threshold.value = IndoorBloomThreshold;
        }

        /// <summary>
        /// V2.51b : la partie est dans l'Envers (<see cref="EnversLook"/>) : crépuscule violet qui respire, « soleil noir » bas, brume et ciel
        /// violets, couleurs de l'image filtrées (les matériaux du décor ont en plus leur variante sombre, posée par le décor). Le panorama de
        /// l'horizon montre l'Envers.
        /// </summary>
        public static bool Envers { get; private set; }

        /// <summary>Entre dans l'Envers ou en sort (voir <see cref="Envers"/>).</summary>
        public static void SetEnvers(bool envers)
        {
            if (Envers == envers) return;
            Envers = envers;
            HorizonView.Reversed = envers;
            if (!envers && _colors != null && _colors.colorFilter != null) _colors.colorFilter.value = Color.white;
            Refresh();
        }

        /// <summary>Minute du jour montrée par la lumière de l'heure (pour la respiration de la lumière de l'Envers).</summary>
        private static int _enversMinute;

        /// <summary>V2.51b : minute du monde, donnée par le jeu à chaque changement de minute.</summary>
        public static void SetEnversMinute(int minute)
        {
            if (_enversMinute == minute) return;
            _enversMinute = minute;
            if (Envers) Refresh();
        }

        private static Color Rgb((double R, double G, double B) c) => new Color((float)c.R, (float)c.G, (float)c.B);

        private static void ApplyEnversLight(StyleCatalog catalog)
        {
            EnversLight light = EnversLook.Light(_enversMinute);
            float brightness = Mathf.Max(0.5f, 1f + BrightnessSetting.ExposureOffset * 0.25f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Rgb(light.AmbientSky) * brightness;
            RenderSettings.ambientEquatorColor = Rgb(light.AmbientHorizon) * brightness;
            RenderSettings.ambientGroundColor = Rgb(light.AmbientGround) * brightness;
            HorizonLight = Rgb(light.AmbientSky);
            HorizonHaze = 0f;
            PlainTones();
            if (_hourSky) _sky.SetFloat(PanoramaId, 1f);   // le panorama seul, sous sa teinte violette
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Rgb(light.Fog);
            RenderSettings.fogStartDistance = (float)light.FogStart;
            RenderSettings.fogEndDistance = (float)light.FogEnd;
            Lamps = 0f;
            NightShare = 0.6f;
            if (_sky != null)
            {
                if (_sky.HasProperty("_Exposure")) _sky.SetFloat("_Exposure", _skyExposure * (float)light.SkyExposure);
                if (_sky.HasProperty("_Tint")) _sky.SetColor("_Tint", Rgb(light.SkyTint));
            }
            if (_sun != null)
            {
                _sun.color = Rgb(light.Sun);
                _sun.intensity = catalog.SunIntensity * (float)light.SunIntensity;
                _sun.transform.rotation = Quaternion.Euler((float)light.SunHeight, (float)light.SunTurn, 0f);
            }
            if (_colors != null)
            {
                // V2.98 (essai automatique du 3 décembre 2026 : Envers presque noir, 12 à 16 sur 255 autour du héros) : exposition propre de
                // l'Envers, à la place de celle de l'heure de la surface (la nuit des Vallons ne l'assombrit plus), avec le curseur de luminosité.
                _colors.postExposure.value = catalog.Exposure + (float)light.Exposure + BrightnessSetting.ExposureOffset;
                _colors.saturation.value = catalog.Saturation + (float)light.Saturation;
                _colors.contrast.value = catalog.Contrast + (float)light.Contrast;
                _bloom.intensity.value = catalog.Bloom;
                _colors.colorFilter.value = Rgb(light.Filter);
            }
        }

        /// <summary>
        /// Intérieurs (choix de Damien du 28 octobre 2026 : une porte qui mène à un intérieur séparé) : le personnage est dans une pièce. Pas
        /// de ciel ni de soleil ni de brume : le noir autour de la pièce, une ambiance sombre et chaude, et ce sont le feu, les bougies et les
        /// lanternes qui éclairent (<see cref="SpaceView"/>). Rendu dehors, tout reprend les réglages du catalogue.
        /// </summary>
        public static bool Indoors { get; private set; }

        /// <summary>
        /// Chantier V2.46 : rendu d'un dessous (grotte) : comme une pièce (ni ciel, ni soleil, ni pluie, ni neige), mais dans la pénombre
        /// froide de <see cref="CaveLooks"/>, avec une brume noire qui cache le fond.
        /// </summary>
        public static bool Cave { get; private set; }

        /// <summary>Entre dans un dessous ou en sort (voir <see cref="Cave"/>) ; passe aussi à l'abri (<see cref="SetIndoors"/>).</summary>
        public static void SetCave(bool cave)
        {
            if (Cave == cave) return;
            Cave = cave;
            if (!cave && _caveLamp != null) _caveLamp.enabled = false;   // V2.60 : la lanterne s'éteint en sortant
            if (Indoors != cave) SetIndoors(cave);
            else Refresh();
        }

        /// <summary>V3.28.1 : où est le personnage dans un dessous (sa lanterne le suit), ou null ailleurs : les lampes proches de lui (<see cref="DungeonMood"/>).</summary>
        public static Vector3? CaveHero { get; private set; }

        /// <summary>V3.28.0 : le thème du dessous montré : sa brume a sa couleur et sa portée ; null : celles de <see cref="CaveLooks"/>.</summary>
        public static DungeonStyle CaveTone { get; private set; }

        /// <summary>Pose le thème du dessous montré (rien ne se refait sans changement).</summary>
        public static void SetCaveTone(DungeonStyle style)
        {
            if (ReferenceEquals(CaveTone, style)) return;
            CaveTone = style;
            if (Cave) Refresh();
        }

        /// <summary>V2.60 : lanterne qui suit le personnage dans un dessous (créée au premier dessous, éteinte dehors).</summary>
        private static Light _caveLamp;

        /// <summary>
        /// V3.24.7 (« Nuits de lune fendue ») : force du rouge de la nuit (0 à 1, adoucie par <see cref="MoonView"/>) : la lumière ambiante, la brume
        /// et la lumière de la lune tirent vers les teintes de <see cref="MoonLooks"/> (et, depuis les correctifs du 21 décembre 2026, le ciel et l'horizon), à proportion de la part de nuit. Affichage seulement.
        /// </summary>
        public static float RedMoon { get; private set; }

        /// <summary>Essai du 22 décembre 2026 : teinte de la neige la Nuit Rouge (globale de Neige.shader et de Berge.shader ; en nombres, pas en couleur d'écran).</summary>
        private static readonly int RedSnowId = Shader.PropertyToID("_EdsRedSnow");

        /// <summary>Correctifs du 21 décembre 2026 : direction de l'astre du panorama du ciel (<see cref="SkyMoon.Find"/>) ; null : il n'en montre pas.</summary>
        private static Vector3? _skyMoon;

        /// <summary>
        /// Direction (unitaire) où se trouve la lune la nuit : devant l'astre du panorama, pour qu'il n'y en ait qu'une dans le ciel ; sans lui, à
        /// l'opposé du soleil du catalogue, <see cref="DayCycle.MoonHeight"/> degrés au-dessus de l'horizon, comme avant.
        /// </summary>
        public static Vector3 MoonDirection
        {
            get
            {
                if (_skyMoon.HasValue) return _skyMoon.Value;
                StyleCatalog catalog = StyleCatalog.Loaded;
                float turn = (catalog != null ? catalog.SunTurn : -35f) + 180f;
                return -(Quaternion.Euler((float)DayCycle.MoonHeight, turn, 0f) * Vector3.forward);
            }
        }

        /// <summary>
        /// Lit une fois une réduction du panorama du ciel par la carte graphique (la texture HDR n'est pas lisible par le jeu) et y cherche son
        /// astre, rotation du ciel comprise. Null au moindre doute (pas de panorama, format refusé par la machine) : la lune garde sa place d'avant.
        /// </summary>
        private static Vector3? ReadSkyMoon(Material sky)
        {
            Texture panorama = sky.HasProperty("_MainTex") ? sky.GetTexture("_MainTex") : null;
            if (panorama == null) return null;
            const int w = SkyMoon.ReadWidth, h = SkyMoon.ReadHeight;
            RenderTexture small = null, before = RenderTexture.active;
            Texture2D read = null;
            try
            {
                small = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
                read = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true);
                Graphics.Blit(panorama, small);
                RenderTexture.active = small;
                read.ReadPixels(new Rect(0f, 0f, w, h), 0, 0);
                Color[] pixels = read.GetPixels();
                var light = new float[pixels.Length];
                for (int i = 0; i < light.Length; i++) light[i] = 0.2126f * pixels[i].r + 0.7152f * pixels[i].g + 0.0722f * pixels[i].b;
                if (!(SkyMoon.Find(light, w, h) is (double X, double Y, double Z) found))
                {
                    Debug.Log("Lune fendue : aucun astre dans le panorama du ciel ; la lune garde sa place, à l'opposé du soleil.");
                    return null;
                }
                (double x, double y, double z) = SkyMoon.Rotated(found, sky.HasProperty("_Rotation") ? sky.GetFloat("_Rotation") : 0f);
                Debug.Log("Lune fendue : posée devant l'astre du panorama du ciel, à " + (System.Math.Asin(y) * 180.0 / System.Math.PI).ToString("0.0") + "° de haut.");
                return new Vector3((float)x, (float)y, (float)z);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Lune fendue : panorama du ciel illisible (" + e.Message + ") ; la lune garde sa place d'avant.");
                return null;
            }
            finally
            {
                RenderTexture.active = before;
                if (small != null) RenderTexture.ReleaseTemporary(small);
                if (read != null) Object.Destroy(read);
            }
        }

        /// <summary>V3.24.7 : pose la force du rouge de la nuit (rien ne se refait sans changement visible).</summary>
        public static void SetRedMoon(float red)
        {
            red = Mathf.Clamp01(red);
            if (red <= 0f && RedMoon > 0f) Shader.SetGlobalVector(RedSnowId, Vector4.zero);   // même à l'abri, où Refresh ne passe pas par là
            if (Mathf.Abs(RedMoon - red) < 0.002f && (red > 0f || RedMoon == 0f)) return;
            RedMoon = red;
            Refresh();
        }

        /// <summary>
        /// V3.24.4 : « Noir complet » (règle d'une course héroïque) : le dessous s'assombrit ; essai du 21 décembre 2026 : lumières ambiante et
        /// de remplissage presque éteintes (<see cref="HeroicLooks.DarkFill"/>), brume noire et proche (<see cref="HeroicLooks.DarkFog"/>), la
        /// lanterne du héros seule (<see cref="HeroicLooks.DarkLampRange"/>). Affichage seulement : l'attention aux
        /// pièges, elle, est réduite par le cœur.
        /// </summary>
        public static bool HeroicDark { get; private set; }

        /// <summary>V3.24.4 : passe dans le « Noir complet » ou en sort (rien ne se refait sans changement).</summary>
        public static void SetHeroicDark(bool dark)
        {
            if (HeroicDark == dark) return;
            HeroicDark = dark;
            LampLight();
            Refresh();
        }

        /// <summary>
        /// V2.60 (essai automatique du 29 novembre 2026 : dessous presque noirs) : dans un dessous, place la lanterne au-dessus de
        /// <paramref name="hero"/> (chaque image) ; ailleurs, ou sans personnage, elle est éteinte. Affichage seulement.
        /// </summary>
        public static void FollowCaveLamp(Transform hero)
        {
            bool on = Cave && !Memory && hero != null;
            CaveHero = on ? hero.position : (Vector3?)null;
            if (!on)
            {
                if (_caveLamp != null) _caveLamp.enabled = false;
                return;
            }
            if (_caveLamp == null)
            {
                var go = new GameObject("Lanterne du dessous");
                _caveLamp = go.AddComponent<Light>();
                _caveLamp.type = LightType.Point;
                _caveLamp.color = new Color((float)CaveLooks.LampColor.R, (float)CaveLooks.LampColor.G, (float)CaveLooks.LampColor.B);
                LampLight();
                _caveLamp.shadows = LightShadows.None;   // une lumière qui bouge sans ombre : peu coûteuse, même sur un PC modeste
            }
            _caveLamp.enabled = true;
            _caveLamp.transform.position = hero.position + Vector3.up * (float)CaveLooks.LampHeight;
        }

        /// <summary>
        /// V3.28.1 : la lumière sans source d'un dessous à l'endroit où l'on est (<see cref="DungeonGlow.Ambience"/>, linéaire) : elle porte sur les personnages et les
        /// objets, presque pas sur l'enveloppe, qui a la sienne. Rien ailleurs ; <see cref="Refresh"/> rend celle de <see cref="CaveLooks"/>.
        /// </summary>
        public static void SetCaveFill(float r, float g, float b)
        {
            if (!Cave || Memory || _sun == null) return;
            float most = Mathf.Max(1e-4f, Mathf.Max(r, Mathf.Max(g, b)));
            _sun.intensity = most * (HeroicDark ? (float)HeroicLooks.DarkFill : 1f);
            _sun.color = new Color((float)LinearColor.ToScreen(r / most), (float)LinearColor.ToScreen(g / most), (float)LinearColor.ToScreen(b / most));
        }

        /// <summary>
        /// V3.28.2 : d'où vient cette lumière (<see cref="DungeonGlow.Side"/>, longueur 1 ou un peu moins) : du côté des lampes proches, les personnages ont du
        /// volume et une ombre qui s'en éloigne, sans lumière de plus. Une part du remplissage (<paramref name="fill"/>, linéaire) les éclaire de tous côtés :
        /// à contre-jour, ils restent lisibles. L'enveloppe n'en prend presque rien et ne porte pas d'ombre.
        /// </summary>
        public static void SetCaveSide(Vector3 toLight, Vector3 fill)
        {
            if (!Cave || Memory || _sun == null || toLight.y < 0.05f) return;
            _sun.transform.rotation = Quaternion.LookRotation(-toLight);
            _sun.intensity *= (float)DungeonGlow.FillAimed;
            float dark = HeroicDark ? (float)HeroicLooks.DarkFill : 1f;
            (double r, double g, double b) = DungeonGlow.Around(fill.x, fill.y, fill.z);
            RenderSettings.ambientSkyColor = OnScreen(r * dark, g * dark, b * dark);
            RenderSettings.ambientEquatorColor = OnScreen(r * dark * 0.8, g * dark * 0.8, b * dark * 0.8);
            RenderSettings.ambientGroundColor = OnScreen(r * dark * 0.5, g * dark * 0.5, b * dark * 0.5);
        }

        private static Color OnScreen(double r, double g, double b) => new Color((float)LinearColor.ToScreen(r), (float)LinearColor.ToScreen(g), (float)LinearColor.ToScreen(b));

        /// <summary>Portée et force de la lanterne du héros : plus courte et un peu plus vive dans le « Noir complet ».</summary>
        private static void LampLight()
        {
            if (_caveLamp == null) return;
            _caveLamp.intensity = (float)(CaveLooks.LampIntensity * (HeroicDark ? HeroicLooks.DarkLampIntensity : 1.0));
            _caveLamp.range = (float)(CaveLooks.LampRange * (HeroicDark ? HeroicLooks.DarkLampRange : 1.0));
        }

        /// <summary>Entre dans une pièce ou en sort (voir <see cref="Indoors"/>).</summary>
        public static void SetIndoors(bool indoors)
        {
            if (Indoors == indoors) return;
            Indoors = indoors;
            if (_sun == null)
                foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (light.type == LightType.Directional)
                    {
                        _sun = light;
                        break;
                    }
            Camera camera = _camera != null ? _camera : Camera.main;
            if (indoors && camera != null)
            {
                _outdoorClear = camera.clearFlags;
                _outdoorBackground = camera.backgroundColor;
            }
            if (indoors)
                _outdoorAmbient = (RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor,
                    RenderSettings.fog);
            if (!indoors && !Active)
            {
                (RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor,
                    RenderSettings.fog) = _outdoorAmbient;
                if (_sun != null && _outdoorSun > 0f) _sun.intensity = _outdoorSun;
                RestoreOutdoorSun();
                if (camera != null)
                {
                    camera.clearFlags = _outdoorClear;
                    camera.backgroundColor = _outdoorBackground;
                }
            }
            Refresh();
        }

        /// <summary>
        /// Sous-lot V1.9.8 (demande de Damien du 5 novembre 2026 : une ouverture marquante) : le personnage revit un souvenir (la Rupture,
        /// il y a trois cents ans). Changement d'ambiance net : nuit bleue, brume, lumière froide, couleurs lavées, halo fort ; c'est la porte
        /// de lumière qui éclaire (<see cref="StoryStage"/>). Rendu, tout reprend : la pièce, ou dehors.
        /// </summary>
        public static bool Memory { get; private set; }

        /// <summary>Entre dans un souvenir ou en sort (voir <see cref="Memory"/>).</summary>
        public static void SetMemory(bool memory)
        {
            if (Memory == memory) return;
            Memory = memory;
            if (!memory)
            {
                if (_colors != null && _colors.colorFilter != null) _colors.colorFilter.value = Color.white;
                RenderSettings.fogMode = FogMode.Linear;
                // Sans catalogue, Refresh ne remet rien dehors : on rend l'ambiance d'avant la première pièce.
                if (!Active && !Indoors)
                {
                    (RenderSettings.ambientMode, RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor,
                        RenderSettings.fog) = _outdoorAmbient;
                    if (_sun != null && _outdoorSun > 0f) _sun.intensity = _outdoorSun;
                    RestoreOutdoorSun();
                    Camera outdoor = _camera != null ? _camera : Camera.main;
                    if (outdoor != null)
                    {
                        outdoor.clearFlags = _outdoorClear;
                        outdoor.backgroundColor = _outdoorBackground;
                    }
                }
            }
            Refresh();
        }

        /// <summary>Couleurs du souvenir : brume de nuit, ciel au loin, lumière ambiante froide.</summary>
        public static readonly Color MemoryFog = new Color(0.3f, 0.36f, 0.58f), MemorySky = new Color(0.04f, 0.05f, 0.11f);

        private static void MemoryLight(StyleCatalog catalog)
        {
            PlainTones();
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.4f, 0.46f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.26f, 0.3f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.1f, 0.1f, 0.18f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = MemoryFog;
            RenderSettings.fogDensity = 0.035f;
            if (_sun != null)
            {
                if (_outdoorSun <= 0f && _sun.intensity > 0f) _outdoorSun = _sun.intensity;
                _sun.intensity = 0f;
            }
            Camera camera = _camera != null ? _camera : Camera.main;
            if (camera != null)
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = MemorySky;
            }
            if (_colors != null)
            {
                float exposure = catalog != null ? catalog.Exposure + catalog.IndoorExposure : 0f;
                _colors.postExposure.value = exposure + 0.35f + BrightnessSetting.ExposureOffset;
                _colors.contrast.value = (catalog != null ? catalog.Contrast : 0f) + 12f;
                _colors.saturation.value = -45f;
                if (_colors.colorFilter != null) _colors.colorFilter.value = new Color(0.86f, 0.93f, 1.08f);
                _vignette.intensity.value = 0.45f;
                _bloom.active = !Application.isMobilePlatform;
                _bloom.intensity.value = Mathf.Max(1.2f, (catalog != null ? catalog.Bloom : 0f) * 2f);
            }
        }

        private static CameraClearFlags _outdoorClear = CameraClearFlags.Skybox;
        private static (AmbientMode Mode, Color Sky, Color Horizon, Color Ground, bool Fog) _outdoorAmbient =
            (AmbientMode.Skybox, new Color(0.5f, 0.6f, 0.76f), new Color(0.52f, 0.53f, 0.5f), new Color(0.26f, 0.24f, 0.2f), false);
        private static Color _outdoorBackground;

        /// <summary>Sous-lot V2.1 : copie du ciel du catalogue (clarté et teinte de l'heure), sa clarté et sa teinte d'origine.</summary>
        private static Material _sky;
        private static float _skyExposure = 1f;
        private static Color _skyTint = Color.white;

        /// <summary>Sous-lot V2.1 : lumière de l'heure donnée par le jeu (sinon, le plein jour).</summary>
        private static DayLight _light;
        private static bool _hasLight;

        /// <summary>Sous-lot V2.1 : lanternes et fenêtres allumées (0 à 1), selon l'heure montrée (aperçu de l'éditeur compris).</summary>
        public static float Lamps { get; private set; }

        /// <summary>V3.26.3 : minute du jour montrée (essai de l'éditeur compris) ; midi sans heure du monde.</summary>
        public static double ShownMinute
        {
            get
            {
                DayLight light = _hasLight ? _light : DayCycle.At(12 * 60);
                StyleCatalog catalog = StyleCatalog.Loaded;
                if (Application.isEditor && catalog != null && catalog.PreviewHour >= 0f) light = DayCycle.At(catalog.PreviewHour * 60f);
                return LightTuning.Light(light).Minute;
            }
        }

        /// <summary>Sous-lot V2.1 : part de nuit (0 à 1), selon l'heure montrée.</summary>
        public static float NightShare { get; private set; }

        /// <summary>
        /// Sous-lot V2.1 (jour et nuit qui changent le monde) : la lumière de l'heure du monde (<see cref="DayCycle"/>), appliquée aux réglages
        /// du catalogue à chaque image dehors ; null : le plein jour (entraînement, réseau). Les pièces et le souvenir gardent leur ambiance.
        /// </summary>
        public static void SetDayLight(DayLight? light)
        {
            _hasLight = light.HasValue;
            if (light.HasValue) _light = light.Value;
            // Sans catalogue (pas d'ambiance réaliste), les lanternes suivent quand même l'heure.
            Lamps = light.HasValue ? Mathf.Max((float)light.Value.Lamps, (float)_weather.Lamps) : 0f;
            NightShare = light.HasValue ? (float)light.Value.Night : 0f;
            Refresh();
        }

        /// <summary>Sous-lot V2.2 : le temps montré (temps clair hors de l'aventure).</summary>
        private static WeatherLook _weather = WeatherLook.Clear;

        /// <summary>Sous-lot V2.2 : le temps montré (pluie, brume, sol mouillé), pour la météo et le décor.</summary>
        public static WeatherLook Weather => _weather;

        /// <summary>
        /// Sous-lot V2.2 (météo) : le temps du monde (<see cref="WeatherCycle.Look"/>), appliqué par-dessus la lumière de l'heure ; null : temps
        /// clair (entraînement, réseau). Appelée avant <see cref="SetDayLight"/>, qui l'applique.
        /// </summary>
        public static void SetWeather(WeatherLook? look) => _weather = look ?? WeatherLook.Clear;

        /// <summary>Sous-lot F6 : l'ambiance de la fête en cours (<see cref="FeastMood"/>), par-dessus l'heure et le temps ; aucune hors fête.</summary>
        private static FeastMood _feast = FeastMood.None;

        public static void SetFeast(FeastMood mood) => _feast = mood;

        /// <summary>
        /// Sous-lot V2.6 : à quel point les couleurs se fanent autour de la caméra (0 à 1 ; une cicatrice du Seuil) : moins de couleurs, une
        /// lumière et une brume plus froides, une brume plus proche. Affichage seulement.
        /// </summary>
        public static void SetScarFade(float fade) => _scarFade = Mathf.Clamp01(fade);

        private static float _scarFade;

        /// <summary>Teinte froide d'une cicatrice (lumière et brume).</summary>
        private static readonly Color ScarCold = new Color(0.62f, 0.7f, 0.82f);

        /// <summary>Sous-lot V2.29.2 : lumière ambiante de l'heure et du temps (1 : plein jour clair), teinte des panoramas de l'horizon.</summary>
        public static Color HorizonLight { get; private set; } = Color.white;

        /// <summary>Part de la brume dans l'horizon peint (<see cref="AirLooks.HorizonVeil"/>) : il se voile sous l'orage et dans la brume du matin.</summary>
        public static float HorizonVeil { get; private set; } = 0.18f;

        private static Color Tint(StyleTint t) => new Color((float)t.R, (float)t.G, (float)t.B);

        /// <summary>Force du soleil avant la première entrée dans une pièce (sans catalogue, pour la lui rendre en sortant).</summary>
        private static float _outdoorSun;

        /// <summary>Revue Codex de la PR #310 : couleur et orientation du soleil du dehors, gardées à l'entrée d'un dessous (lumière de remplissage).</summary>
        private static Color _outdoorSunColor = Color.white;
        private static Quaternion _outdoorSunRotation = Quaternion.identity;
        private static bool _outdoorSunSaved;

        /// <summary>Revue Codex de la PR #310 : rend au soleil la couleur et l'orientation du dehors (sans catalogue, Refresh ne les remet pas).</summary>
        private static void RestoreOutdoorSun()
        {
            if (_sun != null && _outdoorSunSaved)
            {
                _sun.color = _outdoorSunColor;
                _sun.transform.rotation = _outdoorSunRotation;
            }
            _outdoorSunSaved = false;
        }

        private static void IndoorLight(StyleCatalog catalog)
        {
            PlainTones();
            if (Cave)
            {
                CaveLight(catalog);
                return;
            }
            Color ambient = catalog != null ? catalog.IndoorAmbient : new Color(0.2f, 0.16f, 0.13f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambient;
            RenderSettings.ambientEquatorColor = ambient * new Color(0.85f, 0.85f, 0.85f);
            RenderSettings.ambientGroundColor = ambient * new Color(0.5f, 0.5f, 0.5f);
            RenderSettings.fog = false;
            if (_sun != null)
            {
                if (_outdoorSun <= 0f && _sun.intensity > 0f) _outdoorSun = _sun.intensity;
                _sun.intensity = 0f;
            }
            Camera camera = _camera != null ? _camera : Camera.main;
            if (camera != null)
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.01f, 0.008f, 0.006f);
            }
            if (_colors != null && catalog != null)
            {
                _colors.postExposure.value = catalog.Exposure + catalog.IndoorExposure + BrightnessSetting.ExposureOffset;
                _colors.contrast.value = catalog.Contrast;
                _colors.saturation.value = catalog.Saturation;
                _vignette.intensity.value = Mathf.Min(0.5f, catalog.Vignette + 0.12f);
                _bloom.active = DeviceQuality.Scene.Bloom && catalog.Bloom > 0f;
                _bloom.intensity.value = catalog.Bloom * 1.4f;
            }
        }

        /// <summary>
        /// Chantier V2.46 : pénombre d'un dessous : lumière ambiante froide et faible, sans soleil, brume presque noire de
        /// <see cref="CaveLooks.FogStart"/> à <see cref="CaveLooks.FogEnd"/> m, fond de la même couleur (aucun ciel).
        /// </summary>
        private static void CaveLight(StyleCatalog catalog)
        {
            Color ambient = new Color((float)CaveLooks.Ambient.R, (float)CaveLooks.Ambient.G, (float)CaveLooks.Ambient.B);
            Color fog = CaveTone != null ? Rgb(CaveTone.Fog) : new Color((float)CaveLooks.Fog.R, (float)CaveLooks.Fog.G, (float)CaveLooks.Fog.B);   // V3.28.0 : la brume du thème
            float fill = HeroicDark ? (float)HeroicLooks.DarkFill : 1f;   // essai du 21 décembre 2026 : « Noir complet » presque sans lumière sans source
            if (HeroicDark)
            {
                float black = (float)HeroicLooks.DarkFogColor;
                ambient = new Color(ambient.r * fill, ambient.g * fill, ambient.b * fill);
                fog = new Color(fog.r * black, fog.g * black, fog.b * black);
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambient;
            RenderSettings.ambientEquatorColor = ambient * new Color(0.8f, 0.8f, 0.8f);
            RenderSettings.ambientGroundColor = ambient * new Color(0.45f, 0.45f, 0.45f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = (float)CaveLooks.FogStart;
            RenderSettings.fogEndDistance = (float)CaveLooks.FogEnd;
            if (CaveTone != null)
            {
                RenderSettings.fogStartDistance = (float)CaveTone.FogStart;
                RenderSettings.fogEndDistance = (float)CaveTone.FogEnd;
            }
            if (HeroicDark)   // V3.24.4 : « Noir complet » : la brume plus proche
            {
                RenderSettings.fogStartDistance *= (float)HeroicLooks.DarkFog;
                RenderSettings.fogEndDistance *= (float)HeroicLooks.DarkFog;
            }
            if (_sun != null)
            {
                if (_outdoorSun <= 0f && _sun.intensity > 0f) _outdoorSun = _sun.intensity;
                // Revue Codex de la PR #310 : la couleur et l'orientation du dehors sont gardées pour être rendues en sortant (sans catalogue).
                if (!_outdoorSunSaved)
                {
                    _outdoorSunColor = _sun.color;
                    _outdoorSunRotation = _sun.transform.rotation;
                    _outdoorSunSaved = true;
                }
                // V2.94 (essai joué du 2 décembre 2026, défaut 24 : dessous presque noirs, image moyenne à 24 sur 255, même avec la lanterne) :
                // une lumière de remplissage froide et faible, presque à la verticale, par la lumière principale (toujours rendue, quelles que
                // soient les lumières d'appoint de la machine) : le sol et les murs proches se lisent ; la brume garde le fond dans l'ombre.
                _sun.intensity = (float)CaveLooks.FillIntensity * fill;
                _sun.color = new Color((float)CaveLooks.FillColor.R, (float)CaveLooks.FillColor.G, (float)CaveLooks.FillColor.B);
                _sun.transform.rotation = Quaternion.Euler((float)CaveLooks.FillPitch, (float)CaveLooks.FillYaw, 0f);
            }
            Camera camera = _camera != null ? _camera : Camera.main;
            if (camera != null)
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = fog;
            }
            if (_colors != null && catalog != null)
            {
                // V2.98 (essai automatique du 3 décembre 2026 : dessous à 28 sur 255 autour du héros) : un demi-diaphragme de plus qu'une pièce,
                // et des bords moins noirs.
                _colors.postExposure.value = catalog.Exposure + catalog.IndoorExposure + (float)CaveLooks.Exposure + BrightnessSetting.ExposureOffset
                    - (HeroicDark ? (float)HeroicLooks.DarkExposure : 0f);   // V3.24.4 : « Noir complet »
                _colors.contrast.value = catalog.Contrast;
                _colors.saturation.value = catalog.Saturation * 0.85f;
                _vignette.intensity.value = Mathf.Min(0.45f, catalog.Vignette + (float)CaveLooks.Vignette) + (HeroicDark ? (float)HeroicLooks.DarkVignette : 0f);
                _bloom.active = DeviceQuality.Scene.Bloom && catalog.Bloom > 0f;
                _bloom.intensity.value = catalog.Bloom * 1.6f;
            }
        }

        /// <summary>Le sol du terrain est à cette profondeur (m) sous son origine : de quoi creuser le lit de la rivière.</summary>
        private const float TerrainBase = 3f;

        /// <summary>Hauteur totale (m) que le terrain peut décrire.</summary>
        private const float TerrainHeight = 420f;   // V2.24 : collines et falaises hors de l'aire ; V2.28c (3) : relief de la région, jusqu'à 320 m au-dessus du cœur (heightmap de 16 bits : pas de 6 à 13 mm selon la précision réelle de Unity)

        /// <summary>
        /// Sol réaliste d'un combat positionné : un terrain (hauteur 0 où l'on marche, comme le sol du moteur) qui couvre l'aire et
        /// <see cref="StyleCatalog.ForestMargin"/> mètres autour, peint en terre, roche et herbe d'après <paramref name="spots"/>
        /// (<see cref="StyleRules.GroundMix"/>). Essai de Damien du 27 octobre 2026 (« l'eau n'est pas du tout réaliste ») : le lit de la
        /// rivière est creusé sous la réunion des polygones de <paramref name="rivers"/> (revue Codex de la PR #58 : un seul lit, sans
        /// berge entre deux polygones voisins), avec des berges en pente douce (<see cref="StyleRules.ChannelDepth"/>) ; le sol hors de l'eau
        /// reste à 0. Null sans texture de sol dans le catalogue (le sol
        /// simple reste).
        /// </summary>
        public static GameObject Ground(Transform parent, float minX, float minZ, float maxX, float maxZ, IReadOnlyList<StyleSpot> spots,
            IReadOnlyList<IReadOnlyList<(double X, double Z)>> rivers = null, IReadOnlyList<StyleRoad> roads = null, IReadOnlyList<StyleField> fields = null,
            IReadOnlyList<IReadOnlyList<(double X, double Z)>> floors = null, string cacheKey = null) =>
            MakeGround(parent, minX, minZ, maxX, maxZ, spots, rivers, roads, fields, floors, cacheKey, false, out _);

        /// <summary>
        /// V3.04 : comme <see cref="Ground"/>, mais un sol à calculer l'est sur un fil de calcul : <paramref name="job"/> (null si le sol est
        /// déjà posé, relu de la mémoire ou du disque) le pose avec <see cref="GroundJob.Finish"/> une fois prêt ; le terrain reste plat
        /// jusque-là.
        /// </summary>
        public static GameObject GroundDeferred(Transform parent, float minX, float minZ, float maxX, float maxZ, IReadOnlyList<StyleSpot> spots,
            IReadOnlyList<IReadOnlyList<(double X, double Z)>> rivers, IReadOnlyList<StyleRoad> roads, IReadOnlyList<StyleField> fields,
            IReadOnlyList<IReadOnlyList<(double X, double Z)>> floors, string cacheKey, out GroundJob job) =>
            MakeGround(parent, minX, minZ, maxX, maxZ, spots, rivers, roads, fields, floors, cacheKey, true, out job);

        private static GameObject MakeGround(Transform parent, float minX, float minZ, float maxX, float maxZ, IReadOnlyList<StyleSpot> spots,
            IReadOnlyList<IReadOnlyList<(double X, double Z)>> rivers, IReadOnlyList<StyleRoad> roads, IReadOnlyList<StyleField> fields,
            IReadOnlyList<IReadOnlyList<(double X, double Z)>> floors, string cacheKey, bool deferred, out GroundJob job)
        {
            job = null;
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (catalog == null) return null;
            Texture2D any = catalog.GrassColor != null ? catalog.GrassColor : catalog.SoilColor != null ? catalog.SoilColor : catalog.RockColor;
            if (any == null) return null;
            float margin = catalog.ForestMargin;
            float x0 = minX - margin, z0 = minZ - margin, width = maxX - minX + 2f * margin, depth = maxZ - minZ + 2f * margin;

            var data = new TerrainData();
            // Assez fin pour une berge (environ 0,4 m entre deux points sur l'aire des Vallons) ; plus grossier sur téléphone. Vallons
            // agrandis : la finesse suit la taille du terrain (autant de points par mètre qu'avant, au plus 1025 sur ordinateur, 513 sur
            // téléphone).
            bool phone = Application.isMobilePlatform;
            data.heightmapResolution = HeightResolution(width, depth);
            data.alphamapResolution = MixResolution(width, depth);
            data.size = new Vector3(width, TerrainHeight, depth);
            int hres = data.heightmapResolution;
            FrameProbe.Lap("sol : grilles du terrain");   // V3.03 (9/n)
            // V2.90 (essai du 1er décembre 2026 : chaque entrée dans les Vallons prenait 38 à 50 s ici, sur un seul cœur) : les grilles d'un sol
            // déjà calculé pour la même carte sont reprises (GroundCache) ; sinon elles sont calculées en parallèle, une rangée par tâche
            // (le relief, les taches et les routes ne sont que lus).
            string key = GroundKey(cacheKey, catalog, x0, z0, width, depth, hres, data.alphamapResolution, rivers, fields);
            bool cached = GroundCache.TryGet(key, out float[,] heights, out float[,,] maps);
            FrameProbe.Lap(cached ? "sol : relu (mémoire ou disque)" : "sol : clé");   // V3.03 (7/n)
            // Couches dans l'ordre de StyleGround (terre, roche, herbe) ; une couche sans texture prend celle d'une autre. Essai du 27 octobre
            // 2026 : l'herbe de Poly Haven sortait jaune ; elle prend la teinte du catalogue.
            // Essai réaliste 8 : sur ordinateur, deux couches de plus s'il y a leurs textures : la terre battue des chemins et la terre
            // labourée des champs (sinon ils prennent la terre, comme avant).
            bool extra = !phone && (catalog.RoadColor != null || catalog.FieldColor != null);
            var layers = new List<TerrainLayer>
            {
                Layer(Pick(catalog.SoilColor, any), Pick(catalog.SoilNormal, catalog.GrassNormal), catalog.GroundTile, Color.white),
                Layer(Pick(catalog.RockColor, any), catalog.RockNormal, catalog.GroundTile, Color.white),
                Layer(Pick(catalog.GrassColor, any), Pick(catalog.GrassNormal, catalog.SoilNormal), catalog.GroundTile, catalog.GrassTint),
            };
            if (extra)
            {
                Texture2D soil = Pick(catalog.SoilColor, any);
                layers.Add(Layer(Pick(catalog.RoadColor, soil), catalog.RoadColor != null ? catalog.RoadNormal : catalog.SoilNormal, catalog.GroundTile * 0.8f, Color.white));
                layers.Add(Layer(Pick(catalog.FieldColor, soil), catalog.FieldColor != null ? catalog.FieldNormal : catalog.SoilNormal, catalog.GroundTile * 0.6f, Color.white));
            }
            data.terrainLayers = layers.ToArray();
            int res = data.alphamapResolution;
            // V3.04 (relevé du 5 décembre 2026 : 3,5 s d'une seule image au premier lancement d'un nouveau jeu construit) : un sol à calculer
            // l'est sur un fil de calcul (job, posé par GroundJob.Apply) ; sinon tout de suite, comme avant. Le relief est pris une fois.
            var compute = new GroundCompute(_relief, x0, z0, width, depth, hres, res, extra, spots, rivers, roads, fields, floors);
            if (cached)
            {
                job = null;
                Apply(data, heights, maps);
            }
            else
            {
                job = new GroundJob(data, key, compute, deferred);
                Flat.Add(data);
                if (!deferred)
                {
                    job.Finish();
                    job = null;
                }
            }

            var go = new GameObject("Sol (essai réaliste)");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(x0, -TerrainBase, z0);
            Terrain terrain = go.AddComponent<Terrain>();
            terrain.terrainData = data;
            // V3.26.5 : « EdS/Sol » sur ordinateur (herbe, terre, pavés, pluie et neige en un passage) ; il ne connaît ni les instances de Unity ni son sol
            // simplifié du lointain. Sans lui, le terrain d'URP, comme avant.
            Material skin = GroundSkin.Terrain(data, layers, x0, z0);
            if (skin != null) terrain.materialTemplate = skin;
            else if (catalog.Terrain != null) terrain.materialTemplate = catalog.Terrain;
            if (skin != null) terrain.drawInstanced = false;
            terrain.basemapDistance = skin != null ? 20000f : 400f;
            // Berges fines sur ordinateur (le lit ne doit pas remonter au-dessus de l'eau au loin) ; moins de détail sur téléphone.
            terrain.heightmapPixelError = DeviceQuality.Scene.TerrainError;   // V2.63 : 5 sur PC modeste
            terrain.drawTreesAndFoliage = false;
            return go;
        }

        /// <summary>V3.05 (3e partie) : finesse de la carte des hauteurs d'un terrain de <paramref name="width"/> × <paramref name="depth"/> m.</summary>
        private static int HeightResolution(float width, float depth) =>
            Resolution(Mathf.Max(width, depth) / 0.34f, DeviceQuality.Scene.GroundResolution, 256) + 1;   // V2.90 : 512 sur PC modeste et téléphone, 1 024 sinon

        /// <summary>V3.05 (3e partie) : finesse du mélange des couches d'un terrain de <paramref name="width"/> × <paramref name="depth"/> m.</summary>
        private static int MixResolution(float width, float depth) =>
            Resolution(Mathf.Max(width, depth) / 0.34f, DeviceQuality.Scene.GroundResolution, 256);

        /// <summary>V3.29.1 : à changer quand le calcul du sol change (lit, terre des rives, chemins) : les sols gardés sur le disque sont refaits une fois.</summary>
        internal const string GroundVersion = "rives1";

        /// <summary>V2.90 : clé d'un sol gardé (GroundCache) ; null sans <paramref name="cacheKey"/>. V3.05 (3e partie) : partagée avec <see cref="PrepareGround"/>.</summary>
        private static string GroundKey(string cacheKey, StyleCatalog catalog, float x0, float z0, float width, float depth, int hres, int res,
            IReadOnlyList<IReadOnlyList<(double X, double Z)>> rivers, IReadOnlyList<StyleField> fields)
        {
            if (cacheKey == null) return null;
            bool phone = Application.isMobilePlatform;
            return cacheKey + System.FormattableString.Invariant($"|{x0}/{z0}/{width}/{depth}/{hres}/{res}/{phone}/{(!phone && (catalog.RoadColor != null || catalog.FieldColor != null))}/{RealWater}/{rivers?.Count ?? 0}/{fields?.Count ?? 0}/{SoftBank}/{GroundVersion}");
        }

        /// <summary>
        /// V3.05 (3e partie) (jeu construit, 6 décembre 2026 : 2,4 à 9,6 s pour revenir dans les Vallons, surtout l'attente du sol d'un coin
        /// pas encore visité) : prépare sur un fil de calcul le sol qu'un décor de mêmes données (<see cref="GroundDeferred"/>, même clé)
        /// demandera : relu du disque s'il y est, sinon calculé avec <paramref name="relief"/> (celui de l'aire entière de la carte). Null :
        /// rien à préparer (pas de clé, pas de terrain peint, sol déjà en mémoire).
        /// </summary>
        public static GroundPrep PrepareGround(float minX, float minZ, float maxX, float maxZ, IReadOnlyList<StyleSpot> spots,
            IReadOnlyList<IReadOnlyList<(double X, double Z)>> rivers, IReadOnlyList<StyleRoad> roads, IReadOnlyList<StyleField> fields,
            IReadOnlyList<IReadOnlyList<(double X, double Z)>> floors, string cacheKey, GroundRelief relief)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (cacheKey == null || catalog == null || !CanPaintGround) return null;
            float margin = catalog.ForestMargin;
            float x0 = minX - margin, z0 = minZ - margin, width = maxX - minX + 2f * margin, depth = maxZ - minZ + 2f * margin;
            int hres = HeightResolution(width, depth), res = MixResolution(width, depth);
            string key = GroundKey(cacheKey, catalog, x0, z0, width, depth, hres, res, rivers, fields);
            if (GroundCache.InMemory(key)) return null;
            bool extra = !Application.isMobilePlatform && (catalog.RoadColor != null || catalog.FieldColor != null);
            var compute = new GroundCompute(relief, x0, z0, width, depth, hres, res, extra, spots, rivers, roads, fields, floors);
            return new GroundPrep(key, GroundCache.DiskReader(key), compute);
        }

        /// <summary>
        /// V3.05 (3e partie) : un sol préparé d'avance (<see cref="PrepareGround"/>) : lu du disque ou calculé sur un fil de calcul ;
        /// <see cref="Keep"/> (fil du jeu) le garde en mémoire une fois prêt, où le décor de la zone le reprendra.
        /// </summary>
        public sealed class GroundPrep
        {
            private readonly string _key;
            private readonly System.Threading.Tasks.Task<(float[,] Heights, float[,,] Maps)> _task;
            private volatile bool _fromDisk;
            private readonly int _generation = GroundCache.Generation;

            internal GroundPrep(string key, System.Func<(float[,] Heights, float[,,] Maps)?> disk, GroundCompute compute)
            {
                _key = key;
                _task = System.Threading.Tasks.Task.Run(() =>
                {
                    (float[,] Heights, float[,,] Maps)? read = disk?.Invoke();
                    if (!read.HasValue) return compute.Run();
                    _fromDisk = true;
                    return read.Value;
                });
                GroundCache.AddPending(key, _task);   // relecture indépendante de la PR #324 : repris par le décor s'il le demande avant la fin
            }

            /// <summary>Le sol est-il prêt (ou le calcul en échec) ?</summary>
            public bool Done => _task.IsCompleted;

            /// <summary>Relu du disque (plutôt que calculé) ; vrai seulement une fois <see cref="Done"/>.</summary>
            public bool FromDisk => _task.Status == System.Threading.Tasks.TaskStatus.RanToCompletion && _fromDisk;

            /// <summary>Garde le sol prêt en mémoire (écrit sur le disque s'il a été calculé) ; faux s'il n'est pas prêt ou en échec.</summary>
            public bool Keep()
            {
                if (!_task.IsCompleted) return false;
                GroundCache.EndPending(_key, _task);
                if (_task.Status != System.Threading.Tasks.TaskStatus.RanToCompletion)
                {
                    Debug.LogWarning("Sol préparé d'avance : échec (" + _task.Exception?.GetBaseException().Message + ")");
                    return false;
                }
                if (_generation != GroundCache.Generation) return false;   // sols oubliés entre-temps (aventure quittée)
                (float[,] Heights, float[,,] Maps) grids = _task.Result;
                if (_fromDisk) GroundCache.KeepRead(_key, grids.Heights, grids.Maps);
                else GroundCache.Keep(_key, grids.Heights, grids.Maps);
                return true;
            }

            /// <summary>Préparation abandonnée (une autre porte, aventure quittée) : le décor ne l'attendra pas ; le calcul finit sans être gardé.</summary>
            public void Abandon() => GroundCache.EndPending(_key, _task);
        }

        /// <summary>Essai du 23 décembre 2026 : sols encore plats, en calcul : la neige attend leur vrai relief (<see cref="SnowCover"/>).</summary>
        private static readonly HashSet<TerrainData> Flat = new HashSet<TerrainData>();

        internal static bool GroundReady(TerrainData data) => data != null && !Flat.Contains(data);

        /// <summary>V3.04 : pose les grilles d'un sol sur son terrain (hauteurs, puis mélange des couches).</summary>
        private static void Apply(TerrainData data, float[,] heights, float[,,] maps)
        {
            Flat.Remove(data);
            data.SetHeights(0, 0, heights);
            FrameProbe.Lap("sol : hauteurs posées");   // V3.03 (7/n)
            data.SetAlphamaps(0, 0, maps);
            FrameProbe.Lap("sol : mélange posé");   // V3.03 (7/n) : détail du sol
        }

        /// <summary>
        /// V3.04 : calcul des grilles d'un sol (hauteurs et mélange des couches), sans Unity : le relief est pris à la création (un changement
        /// de zone pendant le calcul ne le touche pas), les taches, routes, champs, sous-bois et rivières ne sont que lus. Mêmes calculs
        /// qu'avant (V2.90 : une rangée par tâche, en parallèle).
        /// </summary>
        internal sealed class GroundCompute
        {
            private readonly GroundRelief _r;
            private readonly float _x0, _z0, _width, _depth;
            private readonly int _hres, _res;
            private readonly bool _extra;
            private readonly IReadOnlyList<StyleSpot> _spots;
            private readonly IReadOnlyList<IReadOnlyList<(double X, double Z)>> _rivers, _floors;
            private readonly IReadOnlyList<StyleRoad> _roads;
            private readonly IReadOnlyList<StyleField> _fields;
            private readonly bool _soft;   // V3.29.1 : la rive dessinée couvre le bord du lit (ShoreLooks)

            public GroundCompute(GroundRelief relief, float x0, float z0, float width, float depth, int hres, int res, bool extra, IReadOnlyList<StyleSpot> spots,
                IReadOnlyList<IReadOnlyList<(double X, double Z)>> rivers, IReadOnlyList<StyleRoad> roads, IReadOnlyList<StyleField> fields,
                IReadOnlyList<IReadOnlyList<(double X, double Z)>> floors)
            {
                _r = relief ?? GroundRelief.Flat;
                _x0 = x0;
                _z0 = z0;
                _width = width;
                _depth = depth;
                _hres = hres;
                _res = res;
                _extra = extra;
                _spots = spots;
                _rivers = rivers;
                _roads = roads;
                _fields = fields;
                _floors = floors;
                RiverBank();
                _soft = SoftBank;
            }

            public (float[,] Heights, float[,,] Maps) Run()
            {
                GroundRelief relief = _r;
                float x0 = _x0, z0 = _z0, width = _width, depth = _depth;
                int hres = _hres, res = _res;
                bool extra = _extra;
                var rivers = _rivers;
                var roads = _roads;
                var fields = _fields;
                var floors = _floors;
                bool soft = _soft;
                PathLooks paths = roads != null && roads.Count > 0 ? PathLooks.Of(roads) : null;   // V3.29.1 : les chemins dessinés
                double cell = System.Math.Max(width, depth) / res;
                IReadOnlyList<(double X0, double Z0, double X1, double Z1)> banks = StyleRules.UnionBoundary(rivers);
                var heights = new float[hres, hres];
                float[,] hs = heights;
                System.Threading.Tasks.Parallel.For(0, hres, row =>
                {
                    for (int col = 0; col < hres; col++)
                    {
                        double x = x0 + col / (double)(hres - 1) * width, z = z0 + row / (double)(hres - 1) * depth;
                        double inside = banks.Count > 0 ? StyleRules.UnionDistance(x, z, rivers, banks) : double.NegativeInfinity;
                        double dig = soft ? ShoreLooks.Dig(inside) : StyleRules.ChannelDepth(inside);
                        hs[row, col] = (float)((TerrainBase - dig + (relief.IsFlat ? 0 : relief.Height(x, z))) / TerrainHeight);   // V2.24 : relief
                    }
                });
                var maps = new float[res, res, extra ? 5 : 3];
                // Vallons agrandis : taches rangées par cases, chemins de terre battue, terre sous les champs.
                var grid = new SpotGrid(_spots);
                float[,] h = heights;
                float[,,] m = maps;
                System.Threading.Tasks.Parallel.For(0, res, row =>
                {
                    for (int col = 0; col < res; col++)
                    {
                        double x = x0 + (col + 0.5f) / res * width, z = z0 + (row + 0.5f) / res * depth;
                        StyleMix mix = grid.Mix(x, z);
                        double road = paths != null ? paths.Weight(x, z, cell) : 0;
                        if (!extra && road > 0) mix = new StyleMix(mix.Soil * (1 - road) + road, mix.Rock * (1 - road), mix.Grass * (1 - road));
                        // Relecture des Vallons agrandis : sous-bois de terre sous les bois (comme la carte peinte), fondu sur un mètre et demi.
                        if (floors != null)
                            foreach (IReadOnlyList<(double X, double Z)> floor in floors)
                            {
                                double inside = StyleRules.InsideDistance(x, z, floor);
                                if (inside <= -1.5) continue;
                                double w = System.Math.Min(1, (inside + 1.5) / 3);
                                mix = new StyleMix(mix.Soil * (1 - w) + w, mix.Rock * (1 - w), mix.Grass * (1 - w));
                            }
                        // V2.24 : la roche affleure sur les pentes raides des collines et falaises hors de l'aire (pente lue sur la carte des hauteurs).
                        if (!relief.IsFlat && relief.Outside(x, z) > 0)
                        {
                            int hr = System.Math.Min(hres - 2, row * (hres - 1) / res), hc = System.Math.Min(hres - 2, col * (hres - 1) / res);
                            double sx = (h[hr, hc + 1] - h[hr, hc]) * TerrainHeight * (hres - 1) / width;
                            double sz = (h[hr + 1, hc] - h[hr, hc]) * TerrainHeight * (hres - 1) / depth;
                            double steep = System.Math.Max(0, System.Math.Min(1, (System.Math.Sqrt(sx * sx + sz * sz) - 0.6) / 0.5));
                            if (steep > 0) mix = new StyleMix(mix.Soil * (1 - steep), mix.Rock * (1 - steep) + steep, mix.Grass * (1 - steep));
                        }
                        double field = 0;
                        if (fields != null)
                            foreach (StyleField f in fields)
                                if (x > f.MinX - 0.3 && x < f.MaxX + 0.3 && z > f.MinZ - 0.3 && z < f.MaxZ + 0.3)
                                {
                                    if (extra) field = 1;
                                    else mix = new StyleMix(1, 0, 0);
                                    break;
                                }
                        // Chemin et champ prennent leur part ; la berge de la rivière reprend la terre partout (pas de chemin sous l'eau).
                        double away = banks.Count > 0 ? StyleRules.UnionDistance(x, z, rivers, banks) : double.NegativeInfinity, wet = soft ? ShoreLooks.Wet(away) : StyleRules.RiverWet(away);
                        StyleLayers parts = StyleRules.GroundLayers(mix, extra ? road : 0, field, wet);
                        m[row, col, (int)StyleGround.Soil] = (float)parts.Soil;
                        m[row, col, (int)StyleGround.Rock] = (float)parts.Rock;
                        m[row, col, (int)StyleGround.Grass] = (float)parts.Grass;
                        if (extra)
                        {
                            m[row, col, (int)StyleGround.Road] = (float)parts.Road;
                            m[row, col, (int)StyleGround.Field] = (float)parts.Field;
                        }
                    }
                });
                return (heights, maps);
            }
        }

        /// <summary>
        /// V3.04 : un sol en calcul (<see cref="GroundDeferred"/>) : <see cref="Done"/> une fois prêt ; <see cref="Finish"/> (fil du jeu) attend
        /// la fin du calcul, garde les grilles (GroundCache, disque) et les pose sur le terrain. Un calcul en échec est refait sur le
        /// fil du jeu (l'erreur va au journal).
        /// </summary>
        public sealed class GroundJob
        {
            private readonly TerrainData _data;
            private readonly string _key;
            private readonly GroundCompute _compute;
            private readonly System.Threading.Tasks.Task<(float[,] Heights, float[,,] Maps)> _task;
            private bool _applied;

            internal GroundJob(TerrainData data, string key, GroundCompute compute, bool background)
            {
                _data = data;
                _key = key;
                _compute = compute;
                // V3.05 (3e partie) (relecture indépendante de la PR #324) : un sol de même clé déjà en préparation (porte approchée) est
                // repris, pas recalculé à côté.
                _task = GroundCache.PendingOf(key) ?? (background ? System.Threading.Tasks.Task.Run(compute.Run) : null);
            }

            /// <summary>Le calcul est-il fini (posable sans attendre) ?</summary>
            public bool Done => _task == null || _task.IsCompleted;

            /// <summary>Attend la fin du calcul (s'il y en a un) et pose le sol.</summary>
            public void Finish()
            {
                if (_applied) return;
                (float[,] Heights, float[,,] Maps) grids;
                if (_task == null) grids = _compute.Run();
                else
                {
                    try
                    {
                        grids = _task.GetAwaiter().GetResult();
                    }
                    catch (System.Exception e)
                    {
                        Debug.LogException(e);
                        grids = _compute.Run();
                    }
                }
                _applied = true;
                GroundCache.Keep(_key, grids.Heights, grids.Maps);
                if (_data == null) return;   // terrain rendu entre-temps (zone quittée) : rien à poser
                StyleWorld.Apply(_data, grids.Heights, grids.Maps);
            }
        }

        /// <summary>Vallons agrandis : résolution d'une carte du terrain : la puissance de 2 qui approche <paramref name="wanted"/>, bornée.</summary>
        private static int Resolution(float wanted, int max, int min)
        {
            int r = min;
            while (r < max && r < wanted) r *= 2;
            return Mathf.Min(max, r);
        }

        /// <summary>Rend les données d'un terrain créé par <see cref="Ground"/> (couches et carte), avant de le détruire.</summary>
        public static void Release(GameObject ground)
        {
            Terrain terrain = ground != null ? ground.GetComponent<Terrain>() : null;
            if (terrain == null || terrain.terrainData == null) return;
            Flat.Remove(terrain.terrainData);
            foreach (TerrainLayer layer in terrain.terrainData.terrainLayers)
                if (layer != null) Object.Destroy(layer);
            GroundSkin.Release(terrain.materialTemplate);   // V3.26.5 : jamais celle du catalogue
            Object.Destroy(terrain.terrainData);
        }

        private static readonly Dictionary<StyleSurface, Material> SurfaceMaterials = new Dictionary<StyleSurface, Material>();
        private static Material _water;

        /// <summary>
        /// Essai réaliste (demande de Damien du 26 octobre 2026 : « les bâtiments et la rivière sont à faire aussi ») : matériau d'une matière
        /// de bâtiment (texture de couleur et de relief du catalogue) et taille d'une répétition ; null sans texture (couleur simple gardée).
        /// </summary>
        /// <summary>V2.94 : teinte des pavés du catalogue (rues et place du Bourg), un peu sombre pour ne pas briller au soleil.</summary>
        internal static readonly Color CobbleTint = new Color(0.72f, 0.7f, 0.68f);

        public static Material Surface(StyleSurface kind, out float tile)
        {
            tile = 2.5f;
            StyleCatalog catalog = StyleCatalog.Loaded;
            SurfaceLook look = catalog != null ? catalog.Surface(kind) : null;
            if (look == null) return null;
            tile = look.Tile > 0.1f ? look.Tile : 2.5f;
            if (SurfaceMaterials.TryGetValue(kind, out Material cached) && cached != null) return cached;
            // V2.94 (essai joué du 2 décembre 2026, défaut 26 : place du Bourg « en gravier gris clair », délavée au soleil) : les pavés un peu
            // assombris ; les autres surfaces gardent leurs couleurs.
            Material material = ArenaView.MakeMaterial(kind == StyleSurface.Cobble ? CobbleTint : Color.white);
            material.SetTexture("_BaseMap", look.Color);
            material.SetTexture("_MainTex", look.Color);
            if (look.Normal != null)
            {
                material.SetTexture("_BumpMap", look.Normal);
                material.EnableKeyword("_NORMALMAP");
            }
            material.SetFloat("_Smoothness", kind == StyleSurface.Roof ? 0.25f : 0.1f);
            SurfaceMaterials[kind] = material;
            if (kind == StyleSurface.Cobble) _paving = -1f;   // V3.26.2 : une matière neuve reprend la brillance du moment
            return material;
        }

        /// <summary>
        /// Eau de la rivière. Essai de Damien du 27 octobre 2026 (« l'eau n'est pas du tout réaliste ») : le matériau d'eau du catalogue
        /// (shader « EdS/Eau » : transparente, reflet du vrai ciel selon l'angle de vue, deux couches de vagues qui avancent, éclat du
        /// soleil), avec le ciel du catalogue pour ses reflets. Sans lui, comme avant : couleur du catalogue, surface lisse, petites vagues
        /// (carte de relief faite par le code) qui glissent (<see cref="AnimateWater"/>). Null sans catalogue.
        /// </summary>
        /// <summary>V2.94 : bleu-vert du fond de l'eau du sample quand le sien est presque noir, seuil de clarté, profondeur d'opacité (m).</summary>
        internal static readonly Color DeepWater = new Color(0.1f, 0.24f, 0.3f, 0f);
        internal const float DeepWaterMinLuma = 0.2f, DeepWaterOpaque = 8f;

        /// <summary>
        /// V3.00 (défaut 18 de l'essai du 3 décembre 2026 : rivière en « ruban bleu plat ») : pas (m) des coordonnées de texture de l'eau ;
        /// les surfaces d'eau faites par le code (rivière de la zone, eau des cases) n'en avaient pas, et l'eau du sample, qui y lit ses rides,
        /// restait unie.
        /// </summary>
        public const float WaterUvMeters = 8f;

        /// <summary>V3.00 : coordonnées de texture d'un sol plat, d'après la position (x, z) en mètres, au pas de <paramref name="meters"/>.</summary>
        public static List<Vector2> GroundUv(List<Vector3> vertices, float meters)
        {
            var uv = new List<Vector2>(vertices.Count);
            float k = 1f / Mathf.Max(0.01f, meters);
            for (int i = 0; i < vertices.Count; i++) uv.Add(new Vector2(vertices[i].x * k, vertices[i].z * k));
            return uv;
        }

        private static Material _riverBank;

        /// <summary>
        /// V3.01 (défaut 18 de l'essai du 3 décembre 2026 : rivière « sans bord ») : la terre mouillée des berges : la terre des chemins du
        /// catalogue, plus sombre et un peu luisante (une couleur de terre sans elle). Partagée par toutes les vues.
        /// </summary>
        public static Material RiverBank()
        {
            if (_riverBank != null) return _riverBank;
            // Essai du 22 décembre 2026 (« des berges marron comme découpées ») : « EdS/Berge » fond la terre dans l'herbe ; sans lui, l'ancienne bande.
            _riverBank = GameMaterial("EdsBerge", "EdS/Berge");   // V3.29.1 : sa couleur vient du maillage (ShoreLooks), la photo n'en donne que le grain
            SoftBank = _riverBank != null;
            if (_riverBank == null) _riverBank = ArenaView.MakeMaterial(new Color(0.27f, 0.23f, 0.18f));
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (catalog != null && catalog.RoadColor != null)
            {
                _riverBank.SetTexture("_BaseMap", catalog.RoadColor);
                if (!SoftBank) _riverBank.SetTexture("_MainTex", catalog.RoadColor);
                _riverBank.SetColor("_BaseColor", SoftBank ? Color.white : new Color(0.5f, 0.44f, 0.36f));
                if (catalog.RoadNormal != null && !SoftBank)
                {
                    _riverBank.SetTexture("_BumpMap", catalog.RoadNormal);
                    _riverBank.EnableKeyword("_NORMALMAP");
                }
            }
            if (!SoftBank) _riverBank.SetFloat("_Smoothness", 0.3f);
            return _riverBank;
        }

        /// <summary>La berge se fond dans l'herbe (vrai une fois <see cref="RiverBank"/> faite avec « EdS/Berge »).</summary>
        public static bool SoftBank { get; private set; }

        /// <summary>
        /// V3.29.1 : le voile clair des hauts-fonds et des roselières : la matière de la berge, à peine rongée, dessinée juste après l'eau (et avant la
        /// crue, qui la couvre). Null sans « EdS/Berge ». Partagée par toutes les vues.
        /// </summary>
        public static Material Shallows()
        {
            if (_shallows != null) return _shallows;
            Material bank = RiverBank();
            if (!SoftBank) return null;
            _shallows = new Material(bank) { name = "Hauts-fonds", renderQueue = 3005 };
            _shallows.SetFloat("_Ronge", 0.2f);
            return _shallows;
        }

        private static Material _shallows, _farBank;

        /// <summary>
        /// V3.29.1 : la berge des cases lointaines, dont l'eau est à <see cref="WaterfallLooks.CellWater"/> et non dans un lit : la neige s'arrête à cette eau-là, et
        /// la saison n'y teinte pas les roselières. Nulle sans « EdS/Berge ».
        /// </summary>
        public static Material FarBank()
        {
            if (_farBank != null) return _farBank;
            Material bank = RiverBank();
            if (!SoftBank) return null;
            (double from, double to) = ShoreLooks.FarDry(WaterfallLooks.CellWater);
            _farBank = new Material(bank) { name = "Berge lointaine" };
            _farBank.SetVector("_Sec", new Vector4((float)from, (float)to, 0f, 0f));
            return _farBank;
        }

        /// <summary>V3.01 : la bande unie qui remplace la rive sans « EdS/Berge » : largeur (m) vers la terre, ce qu'elle mord sur l'eau, pas (m), pas de sa texture.</summary>
        public const float BankWidth = 1.1f, BankOverlap = 0.2f, BankStep = 2f;
        public const float BankUvMeters = 4f;

        public static Material Water()
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (catalog == null) return null;
            if (_water != null) return _water;
            // Essai réaliste 8 (point 3 de la demande de Damien du 28 octobre 2026 : l'eau des samples de Unity) : sur ordinateur, l'eau de
            // lac des Production Ready Shaders (rides qui bougent, reflets, lit de la rivière vu par transparence, couleur de la profondeur),
            // si la préparation l'a trouvée et que son shader se compile. Elle se règle dans son matériau (WaterLake). Le téléphone garde
            // « EdS/Eau » (cette eau lit l'image et la profondeur de la scène, trop coûteuses pour lui).
            if (!Application.isMobilePlatform && catalog.SampleWater != null && catalog.SampleWater.shader != null && catalog.SampleWater.shader.isSupported)
            {
                _water = new Material(catalog.SampleWater);
                _shaderWater = true;
                // V2.94 (essai joué du 2 décembre 2026, défaut 22 : lac noir ; relevé de l'essai : couleur du fond 0,16 / 0,16 / 0,13, opaque
                // dès 4 m) : un fond d'eau trop sombre est remplacé par un bleu-vert profond, et l'eau reste transparente plus loin. Une couleur
                // de fond déjà claire, réglée dans le matériau, est gardée.
                if (_water.HasProperty("_DepthColor"))
                {
                    Color deep = _water.GetColor("_DepthColor");
                    if (deep.r * 0.3f + deep.g * 0.59f + deep.b * 0.11f < DeepWaterMinLuma) _water.SetColor("_DepthColor", DeepWater);
                }
                if (_water.HasProperty("_OpaqueDepth")) _water.SetFloat("_OpaqueDepth", Mathf.Max(_water.GetFloat("_OpaqueDepth"), DeepWaterOpaque));
                return _water;
            }
            if (catalog.Water != null && catalog.Water.shader != null && catalog.Water.shader.isSupported)
            {
                _water = new Material(catalog.Water);
                _shaderWater = true;
                // Vagues faites par le code (format lu tel quel par le shader, sur ordinateur comme sur téléphone).
                if (_water.HasProperty("_Ripples")) _water.SetTexture("_Ripples", Ripples(256));
                Texture sky = catalog.Sky != null && catalog.Sky.HasProperty("_MainTex") ? catalog.Sky.GetTexture("_MainTex") : null;
                if (sky != null && _water.HasProperty("_SkyTex")) _water.SetTexture("_SkyTex", sky);
                if (_water.HasProperty("_Color")) _water.SetColor("_Color", catalog.WaterColor);
                return _water;
            }
            _water = ArenaView.MakeMaterial(catalog.WaterColor);
            _water.SetTexture("_BumpMap", Ripples(128));
            _water.EnableKeyword("_NORMALMAP");
            _water.SetFloat("_BumpScale", 0.5f);
            _water.SetFloat("_Smoothness", 0.9f);
            return _water;
        }

        /// <summary>
        /// Essai du 22 décembre 2026 : l'eau d'une crue, « EdS/Crue » (son courant, son écume, son bord fondu) ; sans elle, l'eau simple d'un bief,
        /// brune, que le terrain coupe. Une copie, que son propriétaire détruit.
        /// </summary>
        public static Material FloodWater()
        {
            Material flood = GameMaterial("EdsCrue", "EdS/Crue");
            if (flood == null)
            {
                flood = Stream();
                flood.SetColor("_BaseColor", new Color(0.34f, 0.26f, 0.16f));
                flood.SetFloat("_Smoothness", 0.7f);
            }
            flood.name = "Eau de la crue";
            return flood;
        }

        /// <summary>
        /// Une matière d'un shader du jeu : celle gardée dans le jeu construit (<c>EdsBuildShaders</c>), sinon le shader du projet ; null si la carte
        /// graphique ne le prend pas. Une copie.
        /// </summary>
        internal static Material GameMaterial(string kept, string shaderName)
        {
            Material loaded = Resources.Load<Material>(kept);
            if (loaded != null && loaded.shader != null && loaded.shader.isSupported) return new Material(loaded);
            Shader shader = Shader.Find(shaderName);
            return shader != null && shader.isSupported ? new Material(shader) : null;
        }

        /// <summary>
        /// V2.25 : eau d'un bief (le moulin de l'atelier) : l'eau simple d'URP Lit (couleur de l'eau du catalogue, petites vagues en relief),
        /// une copie à chaque appel, que son propriétaire fait défiler le long du courant (<see cref="MillTurn"/>) et détruit.
        /// </summary>
        private static Texture2D _streamRipples;

        public static Material Stream()
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            Material stream = ArenaView.MakeMaterial(catalog != null ? catalog.WaterColor : new Color(0.18f, 0.36f, 0.62f));
            if (_streamRipples == null) _streamRipples = Ripples(128);   // une seule texture partagée (le défilement ne touche que l'offset)
            stream.SetTexture("_BumpMap", _streamRipples);
            stream.EnableKeyword("_NORMALMAP");
            stream.SetFloat("_BumpScale", 0.6f);
            stream.SetFloat("_Smoothness", 0.9f);
            return stream;
        }

        /// <summary>
        /// Fait glisser les vagues de l'eau simple (toutes les cartes d'URP Lit suivent le décalage de la carte de couleur) ; l'eau du
        /// shader « EdS/Eau » avance seule.
        /// </summary>
        public static void AnimateWater(float time)
        {
            if (_water != null && !_shaderWater) _water.SetTextureOffset("_BaseMap", new Vector2(time * 0.03f, time * 0.05f));
            // Essai réaliste 4 : les reflets de la sonde, dès que sa texture existe (sinon le ciel seul).
            if (_water != null && _shaderWater)
            {
                Texture reflections = _probe != null ? _probe.realtimeTexture : null;
                _water.SetTexture("_ReflectionCube", reflections);
                _water.SetFloat("_ProbeWeight", reflections != null ? 1f : 0f);
            }
        }

        private static ReflectionProbe _probe;

        /// <summary>V3.05 (8e partie) : la sonde des reflets d'un décor gardé de côté, reprise quand il est montré de nouveau.</summary>
        public static void UseProbe(ReflectionProbe probe) => _probe = probe;

        /// <summary>V3.05 (8e partie) : un décor mis de côté rend la sonde partagée si c'est la sienne.</summary>
        public static void ForgetProbe(ReflectionProbe probe)
        {
            if (_probe == probe) _probe = null;
        }

        /// <summary>
        /// Essai réaliste 4 : sonde de reflets prise une fois au-dessus de l'eau (<paramref name="center"/>, sur <paramref name="size"/>), pour
        /// que la vraie eau reflète les berges, les arbres et le moulin ; l'eau elle-même (<paramref name="water"/>, couche « TransparentFX »)
        /// n'y est pas. Rien sans la vraie eau.
        /// </summary>
        public static ReflectionProbe Reflections(Transform parent, Vector3 center, Vector3 size, IEnumerable<GameObject> water)
        {
            if (!RealWater) return null;
            const int WaterLayer = 1;   // TransparentFX, couche fournie par Unity
            foreach (GameObject go in water) go.layer = WaterLayer;
            var holder = new GameObject("Reflets de la rivière (essai réaliste)");
            holder.transform.SetParent(parent, false);
            holder.transform.position = center;
            ReflectionProbe probe = holder.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.resolution = DeviceQuality.Scene.Probe;   // V2.63 : 256 sur PC modeste
            probe.size = size;
            probe.hdr = true;
            probe.cullingMask = ~(1 << WaterLayer);
            probe.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.Skybox;
            probe.RenderProbe();
            _probe = probe;
            return probe;
        }

        /// <summary>L'eau vient du shader « EdS/Eau » (surface sous le sol, berges creusées).</summary>
        public static bool RealWater => _water != null && _shaderWater;

        private static Material _rock;

        /// <summary>
        /// Essai réaliste 5 : matériau de pierre brute (texture de roche du sol du catalogue, avec son relief) pour le muret de pierres
        /// sèches, les culées du pont et les socles de l'abri ; null sans elle. <paramref name="tile"/> : une répétition tous les 1,2 m.
        /// </summary>
        public static Material Rock(out float tile)
        {
            tile = 1.2f;
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (catalog == null || catalog.RockColor == null) return null;
            if (_rock != null) return _rock;
            _rock = ArenaView.MakeMaterial(Color.white);
            _rock.SetTexture("_BaseMap", catalog.RockColor);
            _rock.SetTexture("_MainTex", catalog.RockColor);
            if (catalog.RockNormal != null)
            {
                _rock.SetTexture("_BumpMap", catalog.RockNormal);
                _rock.EnableKeyword("_NORMALMAP");
            }
            _rock.SetFloat("_Smoothness", 0.08f);
            return _rock;
        }

        private static float _deckX0, _deckZ0, _deckX1, _deckZ1, _deckRise;

        /// <summary>Essai réaliste 5 : pont cintré posé (emprise du tablier et flèche) ; une flèche nulle l'enlève.</summary>
        public static void Deck(float x0, float z0, float x1, float z1, float rise)
        {
            _deckX0 = x0;
            _deckZ0 = z0;
            _deckX1 = x1;
            _deckZ1 = z1;
            _deckRise = rise;
        }

        /// <summary>V3.01 (revue Codex de la PR #318) : hauteur du sol seul en (x, z), sans le tablier du pont (berges de la rivière).</summary>
        public static float GroundHeight(float x, float z) => _relief.IsFlat ? 0f : (float)_relief.Height(x, z);

        /// <summary>
        /// Essai réaliste 5 : hauteur où se tient un personnage en (x, z) : sur le tablier bombé du pont, 0 ailleurs
        /// (<see cref="StyleShapes.StandHeight"/>). Affichage seulement : le moteur ne connaît pas la hauteur.
        /// </summary>
        public static float StandHeight(float x, float z) =>
            (_relief.IsFlat ? 0f : (float)_relief.Height(x, z))
            + (_deckRise > 0f ? (float)StyleShapes.StandHeight(x, z, _deckX0, _deckZ0, _deckX1, _deckZ1, _deckRise) : 0f);

        /// <summary>
        /// V3.04 : <see cref="StandHeight"/> figée sur le relief et le tablier du moment, pour un fil de calcul (un changement de zone pendant
        /// le calcul ne la touche pas). Mêmes valeurs que StandHeight tant que rien ne change.
        /// </summary>
        public static System.Func<float, float, float> StandHeightNow() => StandHeightFor(_relief, _deckX0, _deckZ0, _deckX1, _deckZ1, _deckRise);

        /// <summary>
        /// V3.05 (3e partie) : comme <see cref="StandHeightNow"/>, pour le relief <paramref name="relief"/> (plat si null) et le tablier du
        /// pont donnés (flèche nulle : pas de pont) : l'herbe préparée en approchant d'une porte, avant que son décor ne soit posé.
        /// </summary>
        public static System.Func<float, float, float> StandHeightFor(GroundRelief relief, float dx0, float dz0, float dx1, float dz1, float rise)
        {
            relief = relief ?? GroundRelief.Flat;
            return (x, z) => (relief.IsFlat ? 0f : (float)relief.Height(x, z))
                + (rise > 0f ? (float)StyleShapes.StandHeight(x, z, dx0, dz0, dx1, dz1, rise) : 0f);
        }

        private static GroundRelief _relief = GroundRelief.Flat;

        /// <summary>Sous-lot V2.27 : distance de vue (m) du terrain de la région chargé par cases (0 : aucun, brume du catalogue seule).</summary>
        public static float ViewDistance { get; set; }

        /// <summary>
        /// Sous-lot V2.24 (décision de Damien du 11 novembre 2026) : relief affiché du décor posé (<see cref="GroundRelief"/>) ; null : sol plat.
        /// Tout ce qui se tient au sol passe par <see cref="StandHeight"/> (personnages, décor, marqueurs, effets) ; le moteur reste plat.
        /// </summary>
        public static void SetRelief(GroundRelief relief)
        {
            _relief = relief ?? GroundRelief.Flat;
            _reliefKey = null;
        }

        private static string _reliefKey;

        /// <summary>V3.05 (7e partie) : relief posé et sa clé (gardés quand un décor caché remplace le décor montré).</summary>
        public static (GroundRelief Relief, string Key) ReliefState => (_relief, _reliefKey);

        /// <summary>V3.05 (7e partie) : remet le relief gardé (<see cref="ReliefState"/>).</summary>
        public static void RestoreRelief((GroundRelief Relief, string Key) state)
        {
            _relief = state.Relief ?? GroundRelief.Flat;
            _reliefKey = state.Key;
        }

        /// <summary>
        /// Revue Codex de la PR #144 (2e tour) : pose le relief de la zone de <paramref name="map"/> (plat sans carte, dans une pièce, ou sans
        /// terrain peint : le sol de remplacement est un pavé plat). Appelé avant de construire les repères d'une zone (qui précèdent le décor
        /// de <c>SpaceView</c>) et par <c>SpaceView</c> ; la même carte garde le même relief (pas recalculé).
        /// </summary>
        public static void UseRelief(AdventureMap map) => UseRelief(map, null);

        /// <summary>
        /// V3.03 (9/n) : comme <see cref="UseRelief(AdventureMap)"/>, avec le relief de l'aire entière déjà calculé (<paramref name="prepared"/>,
        /// sur le fil qui lit la partie ; à ne donner que pour la même carte de l'aire entière) ; null : calculé ici.
        /// </summary>
        public static void UseRelief(AdventureMap map, GroundRelief prepared)
        {
            if (map == null || !CanPaintGround)
            {
                SetRelief(null);
                return;
            }
            map = map.Whole;   // sous-lot V2.28c : le relief de l'aire entière, même quand la carte est une fenêtre (aucune couture)
            if (_reliefKey == map.ReliefSignature) return;   // V3.05 (8e partie) : pas recalculé quand seuls les PNJ ont bougé
            SetRelief(prepared ?? GroundRelief.For(map));
            _reliefKey = map.ReliefSignature;
        }

        /// <summary>Revue Codex de la PR #144 : <see cref="Ground"/> peut-il faire un terrain (catalogue et au moins une texture de sol) ?</summary>
        public static bool CanPaintGround
        {
            get
            {
                StyleCatalog catalog = StyleCatalog.Loaded;
                return catalog != null && (catalog.GrassColor != null || catalog.SoilColor != null || catalog.RockColor != null);
            }
        }

        /// <summary>Sous-lot V2.24 : le sol affiché a-t-il du relief ?</summary>
        public static bool HasRelief => !_relief.IsFlat;

        /// <summary>Sous-lot V2.24 : relief affiché en cours (plat hors des zones dehors).</summary>
        public static GroundRelief Relief => _relief;

        /// <summary>Sous-lot V2.24 : <paramref name="p"/> remonté de la hauteur du sol affiché sous lui (y : hauteur au-dessus du sol).</summary>
        public static Vector3 OnGround(Vector3 p) => new Vector3(p.x, p.y + StandHeight(p.x, p.z), p.z);

        /// <summary>Sous-lot V2.24 : rotation qui couche une chose plate (flaque, disque) sur la pente du sol affiché en (x, z).</summary>
        public static Quaternion GroundTilt(float x, float z)
        {
            if (_relief.IsFlat) return Quaternion.identity;
            const float e = 0.3f;
            var normal = new Vector3(StandHeight(x - e, z) - StandHeight(x + e, z), 2f * e, StandHeight(x, z - e) - StandHeight(x, z + e));
            return Quaternion.FromToRotation(Vector3.up, normal.normalized);
        }

        /// <summary>Revue Codex de la PR #60 : emprise du tablier du pont cintré (x0, z0, x1, z1), ou null sans pont.</summary>
        public static (double X0, double Z0, double X1, double Z1)? Deck() =>
            _deckRise > 0f ? (_deckX0, _deckZ0, _deckX1, _deckZ1) : ((double, double, double, double)?)null;

        /// <summary>Revue Codex de la PR #60 : la boîte [x0, x1] × [z0, z1] touche-t-elle le tablier du pont cintré ?</summary>
        public static bool OnDeck(float x0, float z0, float x1, float z1) =>
            _deckRise > 0f && x1 >= _deckX0 && x0 <= _deckX1 && z1 >= _deckZ0 && z0 <= _deckZ1;

        private static bool _shaderWater;

        /// <summary>
        /// Carte de relief de petites vagues, qui se répète sans couture : somme d'ondes entières sur la case, pente convertie en normale
        /// (x et y dans le rouge et le vert, alpha plein : lisible par le rendu sur ordinateur comme sur téléphone).
        /// </summary>
        private static Texture2D Ripples(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true);
            var pixels = new Color32[size * size];
            float tau = 2f * Mathf.PI / size;
            // Ondes à vecteurs entiers (kx, ky) et amplitude : la carte se répète sans couture.
            int[] kx = { 3, 2, 7, -5, 11 }, ky = { 1, -5, 4, 6, -3 };
            float[] amplitude = { 1f, 0.6f, 0.3f, 0.25f, 0.12f };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = 0f, dy = 0f;
                    for (int w = 0; w < kx.Length; w++)
                    {
                        float c = Mathf.Cos(tau * (kx[w] * x + ky[w] * y)) * amplitude[w];
                        dx += kx[w] * c;
                        dy += ky[w] * c;
                    }
                    var n = new Vector3(-dx * 0.06f, -dy * 0.06f, 1f).normalized;
                    pixels[y * size + x] = new Color32((byte)(n.x * 127f + 128f), (byte)(n.y * 127f + 128f), (byte)(n.z * 127f + 128f), 255);
                }
            texture.SetPixels32(pixels);
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.Apply(true);
            return texture;
        }

        private static Texture2D Pick(Texture2D wanted, Texture2D fallback) => wanted != null ? wanted : fallback;

        private static TerrainLayer Layer(Texture2D color, Texture2D normal, float tile, Color tint)
        {
            var layer = new TerrainLayer();
            layer.diffuseTexture = color;
            layer.normalMapTexture = normal;
            layer.tileSize = new Vector2(tile, tile);
            tint = new Color((float)LinearColor.ToLinear(tint.r), (float)LinearColor.ToLinear(tint.g), (float)LinearColor.ToLinear(tint.b));   // V3.26.2 : des nombres, que Unity ne convertit pas
            // Le terrain d'URP multiplie la couleur de la couche par (max - min) : la teinte.
            layer.diffuseRemapMin = Vector4.zero;
            layer.diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1f);
            return layer;
        }
    }
}
