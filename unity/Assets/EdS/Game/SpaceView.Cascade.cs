using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.15.4 (demande de Damien du 11 décembre 2026) : la chute d'eau de la cascade (<see cref="WaterfallLooks"/>, règles pures testées) :
    /// une nappe qui quitte la lèvre de la falaise et retombe en arc jusqu'à l'eau (maillage fait par le code, texture de filets d'eau
    /// faite par le code qui défile, shader « EdS/Particule » : sans éclairage, léger), de l'écume qui jaillit au pied et une brume qui
    /// monte (particules). Posée par la zone si son pied est sous sa fenêtre, par la case de son pied sinon. Version réduite sur
    /// téléphone (moins de rangs, brume légère, pas d'écume). Seulement avec les pans de falaise du kit (sans eux, la falaise garde ses
    /// rochers et rien ne tombe, comme avant). Jamais dans l'Envers. Affichage seulement.
    /// </summary>
    public sealed partial class SpaceView
    {
        private static Material _fallWater, _fallMist;
        private static bool _fallTried;

        /// <summary>Texture des filets d'eau : largeur, hauteur (points).</summary>
        private const int StreakWidth = 64, StreakHeight = 128;

        /// <summary>Le matériau de la nappe (fait une fois, partagé) ; null sans le shader des particules (pas de chute).</summary>
        private static Material FallWater()
        {
            if (_fallTried) return _fallWater;
            _fallTried = true;
            Material template = Resources.Load<Material>(Effects.MaterialName);
            if (template == null)
            {
                Shader shader = Shader.Find("EdS/Particule");
                if (shader == null || !shader.isSupported) return null;
                template = new Material(shader);
            }
            var pixels = new Color32[StreakWidth * StreakHeight];
            for (int y = 0; y < StreakHeight; y++)
                for (int x = 0; x < StreakWidth; x++)
                    pixels[y * StreakWidth + x] = new Color32(255, 255, 255, WaterfallLooks.Streak(x, y, StreakWidth, StreakHeight));
            var streaks = new Texture2D(StreakWidth, StreakHeight, TextureFormat.RGBA32, false) { name = "Filets d'eau de la chute" };
            streaks.wrapMode = TextureWrapMode.Repeat;
            streaks.filterMode = FilterMode.Bilinear;
            streaks.SetPixels32(pixels);
            streaks.Apply();
            _fallWater = new Material(template) { name = "Chute d'eau" };
            _fallWater.SetTexture("_MainTex", streaks);
            _fallWater.SetTextureScale("_MainTex", new Vector2(2f, 1f));
            _fallWater.SetFloat("_SrcBlend", 5f);    // SrcAlpha
            _fallWater.SetFloat("_DstBlend", 10f);   // OneMinusSrcAlpha
            _fallWater.SetFloat("_Intensity", 1f);
            _fallWater.SetFloat("_White", 1f);
            _fallWater.renderQueue = 3050;
            // Brume et écume : la bouffée de fumée du jeu, blanche.
            Texture2D puff = UiKit.Texture("EdsInterface/Particules/fumee");
            if (puff != null)
            {
                _fallMist = new Material(template) { name = "Brume de la chute" };
                _fallMist.SetTexture("_MainTex", puff);
                _fallMist.SetFloat("_SrcBlend", 5f);
                _fallMist.SetFloat("_DstBlend", 10f);
                _fallMist.SetFloat("_Intensity", 1f);
                _fallMist.SetFloat("_White", 1f);
                _fallMist.renderQueue = 3100;
            }
            return _fallWater;
        }

        /// <summary>
        /// Les chutes d'eau de l'aire <paramref name="whole"/> (une fois par aire, avec les pièces du kit) ; vide sans les pans de falaise.
        /// </summary>
        internal static IReadOnlyList<Waterfall> ValleyFalls(AdventureMap whole)
        {
            if (whole == null || whole.Envers || !ValleyReady(ValleyPiece.Cliff)) return System.Array.Empty<Waterfall>();
            IReadOnlyList<ValleyProp> layout = ValleyLayout(whole);
            if (_valleyFalls == null || !ReferenceEquals(_valleyFallsLayout, layout))
            {
                _valleyFalls = WaterfallLooks.Falls(whole.Obstacles, layout);
                _valleyFallsLayout = layout;
            }
            return _valleyFalls;
        }

        private static IReadOnlyList<Waterfall> _valleyFalls;
        private static IReadOnlyList<ValleyProp> _valleyFallsLayout;

        /// <summary>
        /// Pose la chute <paramref name="fall"/> sous <paramref name="parent"/> : la nappe (son pied à la surface de l'eau : le sol affiché au
        /// pied de la face, <paramref name="height"/>, plus <paramref name="surface"/>, <see cref="WaterfallLooks.WaterSurface"/>), l'écume, la brume et son grondement. Null sans le shader.
        /// </summary>
        internal static GameObject FallPose(Transform parent, Waterfall fall, System.Func<float, float, float> height, float surface)
        {
            Material water = FallWater();
            if (water == null) return null;
            DeviceTier tier = DeviceQuality.Tier;
            int segments = WaterfallLooks.Segments(tier);
            IReadOnlyList<WaterfallVertex> sheet = WaterfallLooks.Sheet(fall, segments);
            IReadOnlyList<int> faces = WaterfallLooks.Triangles(segments);
            float ground = height == null ? 0f : height((float)fall.X, (float)fall.Z);
            float sunk = ground + surface;   // la nappe finit à la surface de l'eau réellement dessinée (WaterfallLooks.WaterSurface)
            var vertices = new Vector3[sheet.Count];
            var uv = new Vector2[sheet.Count];
            var colors = new Color[sheet.Count];
            for (int i = 0; i < sheet.Count; i++)
            {
                WaterfallVertex v = sheet[i];
                vertices[i] = new Vector3((float)v.X, sunk + (float)v.Y, (float)v.Z);
                uv[i] = new Vector2((float)v.U, (float)v.V);
                float w = (float)v.White;
                colors[i] = new Color(Mathf.Lerp(0.68f, 1f, w), Mathf.Lerp(0.84f, 1f, w), Mathf.Lerp(0.92f, 1f, w), (float)v.Alpha);
            }
            var triangles = new int[faces.Count];
            for (int i = 0; i < faces.Count; i++) triangles[i] = faces[i];
            var mesh = new Mesh { name = "Chute d'eau (" + fall.Cliff + ")" };
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.colors = colors;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            var root = new GameObject("Chute d'eau (" + fall.Cliff + ")");
            root.transform.SetParent(parent, false);
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = water;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            WaterfallFlow flow = root.AddComponent<WaterfallFlow>();
            flow.Water = water;
            flow.Sheet = mesh;
            flow.WaterRenderer = renderer;   // V3.23.15 : la chute gelée (rideau, colonnes et dôme de glace)
            flow.Fall = fall;
            flow.Segments = segments;
            flow.Columns = FrozenFallLooks.Columns(tier);
            flow.Mound = true;
            flow.Foot = sunk;
            flow.Rumble = FallSound(root, fall, new Vector3((float)fall.FootX, sunk + 1f, (float)fall.FootZ), out flow.RumbleBase);
            if (_fallMist == null) return root;
            var foot = new Vector3((float)fall.FootX, sunk + 0.15f, (float)fall.FootZ);
            (double mistRate, int mistMax, double mistSize) = WaterfallLooks.Mist(tier, fall);
            flow.Mist = FallPuffs(root.transform, "Brume de la chute", foot, (float)fall.Width * 0.5f, (float)mistRate, mistMax, (float)mistSize, (float)mistSize * 1.6f,
                3.2f, 5f, 0.25f, 0.7f, -0.015f, new Color(1f, 1f, 1f, 0.26f), 2.6f);
            flow.MistRate = (float)mistRate;
            (double foamRate, int foamMax) = WaterfallLooks.Foam(tier);
            if (foamMax > 0)
            {
                flow.Foam = FallPuffs(root.transform, "Écume de la chute", foot, (float)fall.Width * 0.45f, (float)foamRate, foamMax, 0.35f, 0.75f,
                    0.5f, 0.9f, 1.4f, 3.2f, 0.9f, new Color(1f, 1f, 1f, 0.75f), 1.5f);
                flow.FoamRate = (float)foamRate;
            }
            return root;
        }

        /// <summary>
        /// Le grondement de la chute (<see cref="WaterfallLooks.Sound"/>) : la boucle de la rivière du catalogue en son 3D à son pied, sur le
        /// canal de l'ambiance (comme les braises du four de Firmin). Rien sans catalogue ou sans cette boucle.
        /// </summary>
        private static AudioSource FallSound(GameObject root, Waterfall fall, Vector3 at, out float baseVolume)
        {
            baseVolume = 0f;
            StyleCatalog catalog = StyleCatalog.Loaded;
            AudioClip clip = catalog != null ? catalog.AmbienceClip(StyleAmbience.River) : null;
            if (clip == null) return null;
            var go = new GameObject("Grondement de la chute");
            go.transform.SetParent(root.transform, false);
            go.transform.position = at;
            (double near, double far, double gain, double pitch) = WaterfallLooks.Sound(fall);
            AudioSource source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = true;   // une case est préparée cachée : le son part quand elle se montre
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = (float)near;
            source.maxDistance = (float)far;
            source.pitch = (float)pitch;
            baseVolume = catalog.AmbienceVolume * (float)gain;
            SoundMixer.Track(source, SoundBus.Ambience, baseVolume);
            source.time = clip.length * StyleRules.Variant(fall.Cliff, 100) / 100f;
            source.Play();
            return source;
        }

        /// <summary>
        /// Un système de bouffées blanches au pied de la chute (brume lente qui monte et grossit, ou écume vive qui jaillit et retombe) :
        /// émises d'un disque de rayon <paramref name="radius"/>, vers le haut ; sans éclairage ni ombre.
        /// </summary>
        private static ParticleSystem FallPuffs(Transform parent, string name, Vector3 at, float radius, float rate, int max, float size0, float size1,
            float life0, float life1, float speed0, float speed1, float gravity, Color color, float grow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);   // le cône d'émission vers le haut
            ParticleSystem system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.playOnAwake = true;   // une case est préparée cachée : la brume part quand elle se montre
            main.duration = 5f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life0, life1);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed0, speed1);
            main.startSize = new ParticleSystem.MinMaxCurve(size0, size1);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(color, new Color(color.r, color.g, color.b, color.a * 0.7f));
            main.gravityModifier = gravity;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = rate;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = radius;
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.5f, 0.65f), new GradientAlphaKey(0f, 1f) });
            fade.color = new ParticleSystem.MinMaxGradient(gradient);
            ParticleSystem.SizeOverLifetimeModule swell = system.sizeOverLifetime;
            swell.enabled = true;
            swell.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, grow));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = _fallMist;
            system.Play();
            return system;
        }
    }
}
