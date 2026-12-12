using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.18 (décision de Damien du 11 décembre 2026) : rendu de repli des créatures nouvelles des donjons qui ne sont pas des corps. Un feu
    /// follet ou un éclat vivant sans modèle est une boule de lumière à hauteur de poitrine, à la couleur de l'espèce
    /// (<see cref="DungeonCreatures"/>), avec sa lueur ; la capsule du combattant est cachée. Les autres espèces passent par
    /// <see cref="StyleLook.Dress"/> (modèle, corps humain ou loup à leur taille).
    /// </summary>
    public static class DungeonCreatureLook
    {
        // Relecture indépendante de la PR #364 : aucune matière par créature. Les boules de lumière partagent une matière par couleur d'espèce ;
        // les loups de repli une copie teintée par espèce et par matière d'origine (StyleLook.Retint). Tout est rendu par Release, avec la vue.
        private static readonly Dictionary<Color, Material> OrbMaterials = new Dictionary<Color, Material>();
        private static readonly Dictionary<string, Dictionary<Material, Material>> Tinted = new Dictionary<string, Dictionary<Material, Material>>();
        private static readonly List<Material> Owned = new List<Material>();

        /// <summary>Teinte le loup de repli <paramref name="look"/> à la couleur de <paramref name="species"/>, par des matières partagées.</summary>
        public static void Tint(GameObject look, DungeonSpecies species)
        {
            if (look == null || species == null) return;
            if (!Tinted.TryGetValue(species.Prefix, out Dictionary<Material, Material> cache))
            {
                cache = new Dictionary<Material, Material>();
                Tinted[species.Prefix] = cache;
            }
            StyleLook.Retint(look, new Color((float)species.Tint.R, (float)species.Tint.G, (float)species.Tint.B), cache, Owned, species.Prefix + ", V3.18");
        }

        /// <summary>Détruit les matières faites ici (appelé quand la vue du combat est détruite) ; elles sont refaites à la demande.</summary>
        public static void Release()
        {
            foreach (Material material in Owned)
                if (material != null) Object.Destroy(material);
            Owned.Clear();
            Tinted.Clear();
            OrbMaterials.Clear();
        }

        /// <summary>Pose la boule de lumière sur <paramref name="body"/> si <paramref name="id"/> en est une ; rend vrai si elle est posée.</summary>
        public static bool Orb(GameObject body, string id)
        {
            DungeonSpecies species = DungeonCreatures.Of(id);
            if (body == null || species == null || species.Fallback != DungeonFallback.Orb) return false;
            var color = new Color((float)species.Tint.R, (float)species.Tint.G, (float)species.Tint.B);
            GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            orb.name = species.Name + " (boule de lumière)";
            Collider collider = orb.GetComponent<Collider>();
            if (collider != null) Object.Destroy(collider);
            Vector3 s = body.transform.localScale;
            float size = (float)(DungeonCreatures.OrbSize * species.Height / 0.5);
            orb.transform.SetParent(body.transform, false);
            // La capsule du combattant fait 2 m de haut, centrée à 1 m du sol : la boule est remise à sa taille et à sa hauteur réelles.
            orb.transform.localScale = new Vector3(size / Mathf.Max(0.01f, s.x), size / Mathf.Max(0.01f, s.y), size / Mathf.Max(0.01f, s.z));
            orb.transform.localPosition = new Vector3(0f, ((float)DungeonCreatures.OrbLift - 1f) / Mathf.Max(0.01f, s.y), 0f);
            Renderer renderer = orb.GetComponent<Renderer>();
            if (renderer != null)
            {
                if (!OrbMaterials.TryGetValue(color, out Material shared) || shared == null)
                {
                    shared = ArenaView.MakeMaterial(color);
                    OrbMaterials[color] = shared;
                    Owned.Add(shared);
                }
                renderer.sharedMaterial = shared;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            Light glow = orb.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = color;
            glow.range = (float)DungeonCreatures.OrbLightRange;
            glow.intensity = (float)DungeonCreatures.OrbLightIntensity;
            glow.shadows = LightShadows.None;
            Renderer capsule = body.GetComponent<Renderer>();
            if (capsule != null) capsule.enabled = false;
            return true;
        }
    }
}
