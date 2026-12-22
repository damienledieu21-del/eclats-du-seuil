using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.15.2 (essai complet du 10 décembre 2026, défaut 7 : « le feu de camp de Gaspard est un disque orange plat ») : le vrai feu de camp
    /// de l'atelier <see cref="LakeLooks.CampfireWorkshop"/>. Modèle du kit du lac (<see cref="LakeLooks.CampfireModel"/> : cercle de
    /// pierres, bûches en cône, braises, marmite pendue à son trépied) ; flammes, braises qui rougeoient et étincelles en particules du jeu
    /// (shader « EdS/Particule », additif : ni éclairage ni ombre), vapeur légère au-dessus de la marmite (<see cref="Effects.Smoke"/>), lueur
    /// chaude qui vacille (une lumière ponctuelle sans ombre). Budget d'après la machine (<see cref="LakeLooks.CampfireBudget"/> : téléphone
    /// dix flammes sans étincelles, PC modeste réduit). Sans le modèle : le cylindre « braises » d'avant reste. Affichage seulement.
    /// </summary>
    public sealed partial class WorldMarkers
    {
        private Light _campfire;
        private float _campfireBase;
        private static Material _flameMaterial, _sparkMaterial;

        /// <summary>Pose le feu de camp à la place du corps de <paramref name="fire"/> (qui garde son étiquette) ; faux sans son modèle.</summary>
        private bool Campfire(Marker fire)
        {
            GameObject model = SpaceView.Dressed(Resources.Load<GameObject>(LakeLooks.Folder + LakeLooks.CampfireModel));
            if (model == null) return false;
            Vector3 at = StyleWorld.OnGround(new Vector3((float)fire.Data.X, 0f, (float)fire.Data.Z));
            var holder = new GameObject(fire.Data.Id + " (feu de camp)");
            holder.transform.SetParent(_root.transform, false);
            holder.transform.position = at;
            GameObject look = Object.Instantiate(model, holder.transform, false);
            foreach (Collider c in look.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            // Remis à sa taille d'après ses bornes réelles (quelle que soit l'échelle d'import), le pied au sol, centré sur l'atelier.
            float length = (float)LakeLooks.SizeOf(LakeLooks.CampfireModel).Long;
            if (StyleLook.VisibleBounds(look, out Bounds b) && Mathf.Max(b.size.x, b.size.z) > 0.01f)
                look.transform.localScale = look.transform.localScale * (length / Mathf.Max(b.size.x, b.size.z));
            look.transform.rotation = Quaternion.Euler(0f, 25f, 0f);
            if (StyleLook.VisibleBounds(look, out b))
                look.transform.position += new Vector3(at.x - b.center.x, at.y - 0.02f - b.min.y, at.z - b.center.z);
            fire.Body.GetComponent<Renderer>().enabled = false;   // le cylindre « braises » : remplacé (le repère garde l'étiquette)
            Vector3 embers = at + Vector3.up * (float)LakeLooks.CampfireEmbers;
            var budget = LakeLooks.CampfireBudget(Application.isMobilePlatform, DeviceQuality.Scene.Particles);
            Flames(holder.transform, embers, budget.Flames, (float)budget.Rate);
            Glow(holder.transform, embers);
            if (budget.Sparks > 0) Sparks(holder.transform, embers, budget.Sparks);
            // La marmite fume un peu (fumée claire du jeu, allégée ; déjà mesurée pour le téléphone).
            Effects.Smoke(holder.transform, at + Vector3.up * 1.05f, 0.3f);
            var light = new GameObject("Lueur du feu de camp").AddComponent<Light>();
            light.transform.SetParent(holder.transform, false);
            light.transform.position = at + Vector3.up * (float)LakeLooks.CampfireLightHeight;
            light.type = LightType.Point;
            light.shadows = LightShadows.None;
            var c0 = LakeLooks.CampfireColor;
            light.color = new Color((float)c0.R, (float)c0.G, (float)c0.B);
            light.range = (float)LakeLooks.CampfireRange;
            light.intensity = (float)LakeLooks.CampfireIntensity;
            _campfire = light;
            _campfireBase = light.intensity;
            return true;
        }

        /// <summary>La lueur du feu de camp vacille (<see cref="LakeLooks.CampfireFlicker"/>) ; rien sans feu.</summary>
        private void CampfireFlicker()
        {
            if (_campfire != null) _campfire.intensity = _campfireBase * (float)LakeLooks.CampfireFlicker(Time.time);
        }

        /// <summary>
        /// Matériau additif des particules du feu (« EdS/Particule », texture <paramref name="texture"/> des particules du jeu), fait une fois
        /// et partagé ; null sans le shader ou la texture (pas de flammes : le modèle et la lueur restent).
        /// </summary>
        internal static Material FireMaterial(ref Material cache, string texture, string name)
        {
            if (cache != null) return cache;
            Material template = Resources.Load<Material>(Effects.MaterialName);
            if (template == null)
            {
                Shader shader = Shader.Find("EdS/Particule");
                if (shader == null || !shader.isSupported) return null;
                template = new Material(shader);
            }
            Texture2D image = UiKit.Texture("EdsInterface/Particules/" + texture);
            if (image == null) return null;
            cache = new Material(template) { name = name };
            cache.SetTexture("_MainTex", image);
            cache.SetFloat("_SrcBlend", 5f);   // SrcAlpha
            cache.SetFloat("_DstBlend", 1f);   // One : additif (flammes, braises, étincelles)
            cache.SetFloat("_Intensity", 1f);
            cache.SetFloat("_White", 0f);
            cache.renderQueue = 3100;
            return cache;
        }

        internal static ParticleSystem FireSystem(Transform parent, string name, Vector3 at, Material material, int max, out ParticleSystem.MainModule main)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);   // le cône d'émission vers le haut
            ParticleSystem system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            main = system.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 4f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = material;
            return system;
        }

        private static ParticleSystem.MinMaxGradient Fade(Color from, Color to, float full)
        {
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, full), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            return new ParticleSystem.MinMaxGradient(gradient);
        }

        /// <summary>Les flammes : langues claires qui montent des bûches jusque sous la marmite, rétrécissent et rougissent.</summary>
        private static void Flames(Transform parent, Vector3 embers, int max, float rate)
        {
            Material material = FireMaterial(ref _flameMaterial, "fumee", "Flammes du feu de camp");
            if (material == null || max <= 0) return;
            ParticleSystem system = FireSystem(parent, "Flammes", embers, material, max, out ParticleSystem.MainModule main);
            float flame = (float)LakeLooks.CampfireFlame;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(flame / 0.85f, flame / 0.7f);   // la plus haute s'arrête sous la marmite
            main.startSize = new ParticleSystem.MinMaxCurve(0.26f, 0.42f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.72f, 0.28f, 0.55f), new Color(1f, 0.52f, 0.14f, 0.7f));
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = rate;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 6f;
            shape.radius = (float)LakeLooks.CampfireRadius;
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            fade.color = Fade(Color.white, new Color(1f, 0.35f, 0.12f), 0.12f);
            ParticleSystem.SizeOverLifetimeModule shrink = system.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.25f));
            system.Play();
        }

        /// <summary>Les braises : trois lueurs lentes à plat sur le lit de cendres, qui rougeoient et s'effacent tour à tour.</summary>
        private static void Glow(Transform parent, Vector3 embers)
        {
            Material material = FireMaterial(ref _flameMaterial, "fumee", "Flammes du feu de camp");
            if (material == null) return;
            ParticleSystem system = FireSystem(parent, "Braises", embers + Vector3.up * 0.03f, material, 3, out ParticleSystem.MainModule main);
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.4f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 0.75f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.34f, 0.08f, 0.5f), new Color(1f, 0.46f, 0.12f, 0.6f));
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = 1.4f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 0f;
            shape.radius = 0.08f;
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            fade.color = Fade(Color.white, Color.white, 0.3f);
            system.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            system.Play();
        }

        /// <summary>Les étincelles : quelques points vifs qui s'envolent et retombent un peu (PC seulement).</summary>
        private static void Sparks(Transform parent, Vector3 embers, int max)
        {
            Material material = FireMaterial(ref _sparkMaterial, "etincelle", "Étincelles du feu de camp");
            if (material == null) return;
            ParticleSystem system = FireSystem(parent, "Étincelles", embers + Vector3.up * 0.15f, material, max, out ParticleSystem.MainModule main);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.8f, 0.4f, 1f), new Color(1f, 0.55f, 0.18f, 1f));
            main.gravityModifier = 0.08f;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = max / 1.7f * 0.8f;   // jamais plus que le plafond en vol
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 22f;
            shape.radius = (float)LakeLooks.CampfireRadius * 0.7f;
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            fade.color = Fade(Color.white, new Color(1f, 0.4f, 0.15f), 0.05f);
            system.Play();
        }
    }
}
