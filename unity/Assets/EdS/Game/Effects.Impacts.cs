using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.27.0 (« les coups qui font mal ») : ce qui jaillit d'un coup : étincelles et débris de la matière frappée, lancés dans le sens du coup (ou
    /// renvoyés vers son auteur par une garde), poussière d'un coup lourd, corps qui touche le sol. Combien et de quelle couleur :
    /// <see cref="ImpactRules"/>. Les effets des packs, copiés une fois, resservent (<see cref="PackEffect"/>).
    /// </summary>
    public sealed partial class Effects
    {
        // --- Bassin des effets de pack ----------------------------------------------------------------------------------------------

        /// <summary>Copies gardées au plus par effet : au-delà, la plus ancienne repart.</summary>
        private const int PoolSize = 4;

        private readonly Dictionary<int, List<PackEffect>> _pools = new Dictionary<int, List<PackEffect>>();

        /// <summary>
        /// Une copie libre de l'effet <paramref name="kind"/>. Un effet joué à sa taille garde la mise à l'échelle de son pack ; un effet agrandi ou
        /// réduit prend celle de sa hiérarchie (<paramref name="scaled"/>) : deux bassins, pour ne jamais passer de l'une à l'autre.
        /// </summary>
        private PackEffect Pooled(StyleVfx kind, VfxLook look, bool scaled)
        {
            int key = (int)kind * 2 + (scaled ? 1 : 0);
            if (!_pools.TryGetValue(key, out List<PackEffect> pool)) _pools[key] = pool = new List<PackEffect>(PoolSize);
            PackEffect oldest = null;
            for (int i = pool.Count - 1; i >= 0; i--)
            {
                PackEffect one = pool[i];
                if (one == null)
                {
                    pool.RemoveAt(i);   // certains packs détruisent eux-mêmes leurs effets finis
                    continue;
                }
                if (one.Free) return one;
                if (oldest == null || one.Started < oldest.Started) oldest = one;
            }
            if (pool.Count >= PoolSize) return oldest;
            GameObject fx = Object.Instantiate(look.Prefab, _root, false);
            Unpaint(fx);
            if (scaled)
                foreach (ParticleSystem system in fx.GetComponentsInChildren<ParticleSystem>())
                {
                    ParticleSystem.MainModule main = system.main;
                    main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                }
            PackEffect made = fx.AddComponent<PackEffect>();
            pool.Add(made);
            return made;
        }

        /// <summary>
        /// Essai du 29 décembre 2026 (« un carré rose vif sur un coup critique ») : certains effets des packs ont à leur racine un système sans matière, que
        /// Unity peint en rose. Il n'est pas dessiné ; ses enfants, qui font l'effet, le restent.
        /// </summary>
        private static void Unpaint(GameObject fx)
        {
            foreach (ParticleSystemRenderer r in fx.GetComponentsInChildren<ParticleSystemRenderer>(true))
                if (r.renderMode != ParticleSystemRenderMode.None && r.sharedMaterial == null) r.enabled = false;
        }

        // --- Coups --------------------------------------------------------------------------------------------------------------------

        /// <summary>Quantité de particules de cette machine (téléphone 0,5 ; PC modeste 0,6 ; 1).</summary>
        private static double Load => Application.isMobilePlatform ? 0.5 : DeviceQuality.Scene.Particles;

        /// <summary>
        /// Un coup : <paramref name="push"/>, sa direction (au sol, longueur 1) ; <paramref name="flash"/> : taille de l'éclair (1 ;
        /// 0,5 en force douce ; 0 sans éclair, refusé par <see cref="FlashGate"/> ou force « aucune » : seulement les étincelles) ; <paramref name="left"/> : particules encore permises à cette image.
        /// </summary>
        public void Strike(Vector3 feet, float height, Vector3 push, ImpactMatter matter, ImpactForce force, ImpactGuard guard, float flash, ref int left)
        {
            Vector3 at = Chest(feet, height) - push * Mathf.Min(0.45f, 0.2f * height);   // là où l'arme touche, pas au milieu du corps
            bool held = guard == ImpactGuard.Blocked || guard == ImpactGuard.Parried;
            if (flash > 0f)
            {
                if (guard == ImpactGuard.Blocked) Blocked(feet, height, flash);
                else if (guard == ImpactGuard.Parried) Parry(feet, height, 0.6f * flash);   // vu dans Unity le 29 décembre 2026 : à sa taille, une boule jaune de trois mètres
                else if (guard == ImpactGuard.Broken) GuardBroken(feet, height, flash);
                else if (!Pack(force >= ImpactForce.Critical ? StyleVfx.Crit : StyleVfx.Hit, at, 0f, flash * (force == ImpactForce.Light ? 0.5f : force == ImpactForce.Heavy ? 0.65f : 0.75f)))
                    Burst(Kind.Flash, at, 1, 0f, 0f, flash * (force == ImpactForce.Light ? 0.8f : 1.5f), flash * (force == ImpactForce.Light ? 1.1f : 2.2f), 0.09f, 0.13f, force == ImpactForce.Critical ? Gold : Tint(ImpactRules.Look(matter).Spark), 0f);
            }
            MatterLook look = ImpactRules.Look(matter);
            (int sparks, int chips) = ImpactRules.Burst(HitTrial.Table, matter, force, guard, Load);
            sparks = Mathf.Min(sparks, left);
            left -= sparks;
            chips = Mathf.Min(chips, left);
            left -= chips;
            float speed = force == ImpactForce.Light ? 0.75f : 1f;
            Color spark = guard == ImpactGuard.Blocked ? Teal : guard == ImpactGuard.Parried ? Gold : Tint(look.Spark);
            // Un coup qui passe traverse : les éclats partent avec lui. Une garde les renvoie vers celui qui frappe.
            Fan(Kind.Spark, at, held ? -push : push, sparks, 4f * speed, 9f * speed, 0.05f, 0.09f, 0.18f, 0.38f, spark);
            Fan(look.Glows ? Kind.Star : Kind.Chip, at, push, held ? 0 : chips, 1.6f * speed, 4.2f * speed, 0.05f, look.Glows ? 0.16f : 0.12f, 0.35f, 0.7f, Tint(look.Debris));
            if (ImpactRules.Dusts(force, guard) && left > 0) Kicked(feet, push, force >= ImpactForce.Critical ? 7 : 4, ref left);
        }

        /// <summary>Un dégât qui dure (saignement, brûlure) : deux gouttes, rien de plus.</summary>
        public void Bleed(Vector3 feet, float height) =>
            Burst(Kind.Chip, Chest(feet, height), 2, 0.4f, 1.1f, 0.05f, 0.09f, 0.3f, 0.5f, Blood, 0.4f);

        /// <summary>Un corps qui s'abat : la poussière chassée tout autour, à la mesure de sa taille.</summary>
        public void Landing(Vector3 feet, float height)
        {
            int count = Mathf.CeilToInt(Mathf.Clamp(4f + 4f * height, 5f, 14f) * (float)Load);
            for (int i = 0; i < count; i++)
            {
                float a = (i + Range(0f, 1f)) / count * Mathf.PI * 2f;
                var outward = new Vector3(Mathf.Cos(a), 0.12f, Mathf.Sin(a));
                EmitOne(Kind.Dust, feet + outward * (0.25f * height), outward * Range(0.7f, 1.6f), Range(0.3f, 0.6f), Range(0.5f, 0.9f), Ground(0.45f), Range(0f, 360f));
            }
        }

        /// <summary>La poussière soulevée par un coup lourd, poussée dans son sens.</summary>
        private void Kicked(Vector3 feet, Vector3 push, int count, ref int left)
        {
            count = Mathf.Min(left, Mathf.CeilToInt(count * (float)Load));
            left -= count;
            for (int i = 0; i < count; i++)
            {
                Vector3 v = push * Range(0.6f, 1.8f) + new Vector3(Range(-0.6f, 0.6f), Range(0.1f, 0.5f), Range(-0.6f, 0.6f));
                EmitOne(Kind.Dust, feet + Vector3.up * 0.12f, v, Range(0.25f, 0.5f), Range(0.4f, 0.75f), Ground(0.4f), Range(0f, 360f));
            }
        }

        /// <summary>Terre sèche, ou neige poudreuse quand elle couvre le sol.</summary>
        private static Color Ground(float alpha)
        {
            Color c = Color.Lerp(new Color(0.55f, 0.48f, 0.38f), new Color(0.94f, 0.96f, 1f), Mathf.Clamp01(StyleWeather.SnowShare));
            c.a = alpha;
            return c;
        }

        /// <summary>Gerbe dans un cône d'environ 40° autour de <paramref name="along"/>, relevée vers le haut.</summary>
        private void Fan(Kind kind, Vector3 at, Vector3 along, int count, float minSpeed, float maxSpeed, float minSize, float maxSize, float minLife, float maxLife, Color color)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 direction = along + new Vector3(Range(-0.7f, 0.7f), Range(0f, 0.9f), Range(-0.7f, 0.7f));
                EmitOne(kind, at, direction.normalized * Range(minSpeed, maxSpeed), Range(minSize, maxSize), Range(minLife, maxLife), color, Range(0f, 360f));
            }
        }

        private static Color Tint(StyleTint c) => new Color((float)c.R, (float)c.G, (float)c.B);

        /// <summary>L'image d'un débris (<see cref="ImpactRules.ChipAlpha"/>), 32 × 32, faite une fois.</summary>
        private static Texture2D ChipImage()
        {
            const int size = 32;
            var image = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Débris", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * ImpactRules.ChipAlpha((x + 0.5) / size, (y + 0.5) / size)));
            image.SetPixels32(pixels);
            image.Apply(false, true);
            return image;
        }
    }
}
