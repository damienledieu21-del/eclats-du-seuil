using System.Collections.Generic;
using EdS.Runtime;
using EdS.World;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.23 : le modèle du Grand Solitaire, s'il est fourni dans <c>Resources/GrandSolitaire/Aurochs</c> (un taureau ou un aurochs animé,
    /// par exemple le « Bull » des Ultimate Animated Animals de Quaternius, CC0, déjà chez Damien) : posé à sa taille (3,4 m au garrot) dans le
    /// corps donné, la capsule cachée, son animation de marche ou d'attente en boucle. Sans modèle : null (l'appelant prend les formes simples).
    /// </summary>
    public static class AurochsModel
    {
        public const string Path = "GrandSolitaire/Aurochs";

        public static GameObject Dress(GameObject body)
        {
            // Décision de Damien du 13 décembre 2026 : le « Bull » de Quaternius trouvé par « Préparer l'essai de style » (catalogue de style) ;
            // un modèle déposé dans Resources/GrandSolitaire/Aurochs passe devant ; sans les deux, null (formes simples).
            GameObject prefab = Resources.Load<GameObject>(Path);
            if (prefab == null && StyleCatalog.Loaded != null) prefab = StyleCatalog.Loaded.Model(StyleSlot.Aurochs, "grand_solitaire");
            if (prefab == null || body == null) return null;
            GameObject look = StyleLook.Fit(prefab, (float)Wildlife.Height(WildlifeKind.Aurochs), 0f, null, false, out float bottom, out GameObject _, true);
            if (look == null) return null;
            Renderer own = body.GetComponent<Renderer>();
            if (own != null) own.enabled = false;
            look.name = "Grand Solitaire (modèle)";
            look.transform.SetParent(body.transform, false);
            Vector3 s = body.transform.localScale;
            look.transform.localScale = new Vector3(look.transform.localScale.x / Mathf.Max(0.01f, s.x), look.transform.localScale.y / Mathf.Max(0.01f, s.y),
                look.transform.localScale.z / Mathf.Max(0.01f, s.z));
            look.transform.localPosition = new Vector3(0f, -1f - bottom * look.transform.localScale.y, 0f);
            Animation animation = look.GetComponentInChildren<Animation>();
            if (animation != null)
            {
                var names = new List<string>();
                foreach (AnimationState state in animation)
                {
                    state.wrapMode = WrapMode.Loop;
                    names.Add(state.name);
                }
                string pose = Wildlife.AurochsClip(names, false);
                if (pose != null) animation.Play(pose);
            }
            return look;
        }

        /// <summary>
        /// V3.23.12 (essai en jeu du 15 décembre 2026 : la forme vaincue restait debout, sa marche en boucle, assombrie, sans nom ni barre :
        /// un « taureau noir » qui semblait brouter) : le modèle <paramref name="look"/> d'une forme morte joue sa mort une fois et la tient
        /// (<see cref="Wildlife.AurochsClip"/>) ; sans clip de mort, il se couche sur le flanc (comme les formes simples). Affichage seulement.
        /// </summary>
        public static void Fall(GameObject look)
        {
            if (look == null) return;
            Animation animation = look.GetComponentInChildren<Animation>();
            string death = null;
            if (animation != null)
            {
                var names = new List<string>();
                foreach (AnimationState state in animation) names.Add(state.name);
                death = Wildlife.AurochsClip(names, true);
            }
            if (death != null)
            {
                animation[death].wrapMode = WrapMode.ClampForever;
                animation.CrossFade(death, 0.2f);
                return;
            }
            if (animation != null) animation.Stop();
            look.transform.localRotation = look.transform.localRotation * Quaternion.Euler(0f, 0f, 80f);
        }
    }

    /// <summary>
    /// V3.23 : le Grand Solitaire à l'écran hors du combat (quand sa forme n'est pas dans le moteur, l'arène ne le montre pas) : son corps
    /// qui marche, tourné vers sa destination, à sa place du temps serveur ; une lueur du Seuil sur l'échine (rouge pendant l'assaut). En
    /// combat, sa forme est un combattant comme les autres (corps fait par l'arène, même aurochs) : ce corps-ci se cache. Affichage seulement.
    /// </summary>
    public sealed class WorldBossView
    {
        private sealed class Shown
        {
            public GameObject Root;
            public GameObject Body;
            public WildlifeLook Wild;
            public Light Glow;
            public Vector3 Last;
            public bool Placed;
        }

        private readonly Dictionary<string, Shown> _shown = new Dictionary<string, Shown>();
        private readonly Dictionary<string, GameObject> _debris = new Dictionary<string, GameObject>();
        private readonly HashSet<string> _damaged = new HashSet<string>();
        private GameObject _weak;
        private Light _weakLight;
        private readonly List<string> _gone = new List<string>();
        private readonly HashSet<string> _seen = new HashSet<string>();
        private float _time;

        public void Sync(AdventureSession a, float deltaTime)
        {
            if (a == null) return;
            _time += deltaTime;
            _seen.Clear();
            foreach (WorldBossShown b in a.WorldBossesShown())
            {
                _seen.Add(b.Boss);
                if (!_shown.TryGetValue(b.Boss, out Shown s)) _shown[b.Boss] = s = Build(b.Boss);
                bool walking = b.Form == null;
                s.Root.SetActive(walking);
                if (!walking) continue;
                float x = (float)b.X, z = (float)b.Z;
                var target = new Vector3(x, StyleWorld.StandHeight(x, z), z);
                // La place du temps serveur avance par secondes : le corps glisse jusqu'à elle (sans téléportation visible).
                Vector3 now = s.Placed ? Vector3.MoveTowards(s.Root.transform.position, target, Mathf.Max(2f, Vector3.Distance(s.Root.transform.position, target)) * deltaTime) : target;
                if (!s.Placed || Vector3.Distance(now, target) > 30f) now = target;
                Vector3 heading = b.Heading is (double hx, double hz) ? new Vector3((float)hx - now.x, 0f, (float)hz - now.z) : now - s.Last;
                heading.y = 0f;
                if (heading.sqrMagnitude > 0.01f)
                    s.Root.transform.rotation = Quaternion.Slerp(s.Root.transform.rotation, Quaternion.LookRotation(heading.normalized, Vector3.up), Mathf.Clamp01(deltaTime * 2f));
                s.Root.transform.position = now;
                s.Wild?.Update(now, false, deltaTime);
                if (s.Glow != null)
                {
                    bool assault = b.Stage == WorldBossStage.Assault;
                    s.Glow.color = assault ? new Color(1f, 0.35f, 0.2f) : new Color(0.7f, 0.55f, 1f);
                    s.Glow.intensity = 1.5f + 0.6f * Mathf.Sin(_time * (assault ? 5f : 2f));
                }
                s.Last = now;
                s.Placed = true;
            }
            WeakPoint(a);
            Debris(a);
            _gone.Clear();
            foreach (string id in _shown.Keys)
                if (!_seen.Contains(id)) _gone.Add(id);
            foreach (string id in _gone)
            {
                if (_shown[id].Root != null) Object.Destroy(_shown[id].Root);
                _shown.Remove(id);
            }
        }

        /// <summary>
        /// V3.23 : un point faible ouvert : une lueur dorée qui pulse du côté à frapper (face, flanc ou dos de la forme dans le moteur), à
        /// 3,5 m de son centre, à hauteur d'échine ; rien quand aucun n'est ouvert.
        /// </summary>
        private void WeakPoint(AdventureSession a)
        {
            Vector3? at = null;
            foreach (WorldBossShown b in a.WorldBossesShown())
            {
                if (b.Form == null || b.WeakOpen.Count == 0) continue;
                EdS.Simulation.Engine.CombatantView v = a.World.Zone.Engine.View(b.Form);
                if (!(v.Position is EdS.Domain.Space.GroundVector p)) continue;
                float px = p.X.Raw / 10000f, pz = p.Z.Raw / 10000f;
                float fx = v.Facing is EdS.Domain.Space.GroundVector f ? f.X.Raw / 10000f : 1f, fz = v.Facing is EdS.Domain.Space.GroundVector g ? g.Z.Raw / 10000f : 0f;
                EdS.Data.WorldBosses.WeakPointArc arc = b.WeakOpen[0].Arc;
                // Flanc : du côté où se tient le personnage (relecture indépendante de la PR #370), sinon le flanc gauche.
                float side = 1f;
                EdS.Simulation.Engine.CombatantView me = a.World.Zone.Engine.View(a.World.CombatantId);
                if (me.Position is EdS.Domain.Space.GroundVector h && ((h.X.Raw / 10000f - px) * -fz + (h.Z.Raw / 10000f - pz) * fx) < 0f) side = -1f;
                float dx = arc == EdS.Data.WorldBosses.WeakPointArc.Front ? fx : arc == EdS.Data.WorldBosses.WeakPointArc.Rear ? -fx : -fz * side;
                float dz = arc == EdS.Data.WorldBosses.WeakPointArc.Front ? fz : arc == EdS.Data.WorldBosses.WeakPointArc.Rear ? -fz : fx * side;
                at = new Vector3(px + 3.5f * dx, StyleWorld.StandHeight(px, pz) + 2.8f, pz + 3.5f * dz);
                break;
            }
            if (at == null)
            {
                if (_weak != null) _weak.SetActive(false);
                return;
            }
            if (_weak == null)
            {
                _weak = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(_weak.GetComponent<Collider>());
                _weak.name = "Point faible du Grand Solitaire";
                _weak.GetComponent<Renderer>().sharedMaterial = ArenaView.MakeMaterial(new Color(1f, 0.8f, 0.3f));
                _weakLight = _weak.AddComponent<Light>();
                _weakLight.type = LightType.Point;
                _weakLight.color = new Color(1f, 0.75f, 0.3f);
                _weakLight.range = 6f;
            }
            _weak.SetActive(true);
            _weak.transform.position = at.Value;
            float pulse = 0.5f + 0.15f * Mathf.Sin(_time * 8f);
            _weak.transform.localScale = new Vector3(pulse, pulse, pulse);
            _weakLight.intensity = 2f + Mathf.Sin(_time * 8f);
        }

        /// <summary>V3.23 : ce que le Grand Solitaire a brisé au village : planches couchées et poutre cassée devant l'objectif, jusqu'à la réparation.</summary>
        private void Debris(AdventureSession a)
        {
            _damaged.Clear();
            if (a.World.InStoryZone)
                foreach (WorldBossDamageSite d in a.World.WorldBossDamages())
                {
                    _damaged.Add(d.Key);
                    if (_debris.ContainsKey(d.Key)) continue;
                    float x = d.Position.X.Raw / 10000f, z = d.Position.Z.Raw / 10000f;
                    var root = new GameObject("Dégâts : " + d.Key);
                    root.transform.position = new Vector3(x, StyleWorld.StandHeight(x, z), z);
                    Material wood = ArenaView.MakeMaterial(new Color(0.36f, 0.25f, 0.15f)), dark = ArenaView.MakeMaterial(new Color(0.15f, 0.11f, 0.08f));
                    for (int i = 0; i < 6; i++)
                    {
                        GameObject plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Object.Destroy(plank.GetComponent<Collider>());
                        plank.transform.SetParent(root.transform, false);
                        plank.transform.localPosition = new Vector3(-1.5f + 0.6f * i, 0.12f + 0.05f * (i % 2), 0.4f * ((i * 7) % 3 - 1));
                        plank.transform.localRotation = Quaternion.Euler(8f * (i % 3), 25f * i, 70f * (i % 2));
                        plank.transform.localScale = new Vector3(0.25f, 0.08f, 2.2f);
                        plank.GetComponent<Renderer>().sharedMaterial = i % 2 == 0 ? wood : dark;
                    }
                    GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Object.Destroy(beam.GetComponent<Collider>());
                    beam.transform.SetParent(root.transform, false);
                    beam.transform.localPosition = new Vector3(0.3f, 0.8f, 0f);
                    beam.transform.localRotation = Quaternion.Euler(0f, 0f, 35f);
                    beam.transform.localScale = new Vector3(0.3f, 1.1f, 0.3f);
                    beam.GetComponent<Renderer>().sharedMaterial = dark;
                    _debris[d.Key] = root;
                }
            _gone.Clear();
            foreach (string key in _debris.Keys)
                if (!_damaged.Contains(key)) _gone.Add(key);
            foreach (string key in _gone)
            {
                if (_debris[key] != null) Object.Destroy(_debris[key]);
                _debris.Remove(key);
            }
        }

        private static Shown Build(string boss)
        {
            var root = new GameObject("Grand Solitaire (" + boss + ")");
            // Même corps que dans l'arène : une capsule de 2 m centrée à 1 m du sol, à l'échelle de son emprise, habillée de l'aurochs.
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.Destroy(body.GetComponent<Collider>());
            body.name = "Corps";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 1f, 0f);
            var s = new Shown { Root = root, Body = body };
            if (AurochsModel.Dress(body) == null) s.Wild = new WildlifeLook(body, WildlifeKind.Aurochs);
            var glow = new GameObject("Lueur du Seuil");
            glow.transform.SetParent(root.transform, false);
            glow.transform.localPosition = new Vector3(0f, 4.2f, 0.5f);
            s.Glow = glow.AddComponent<Light>();
            s.Glow.type = LightType.Point;
            s.Glow.range = 9f;
            s.Glow.intensity = 1.5f;
            return s;
        }

        public void Destroy()
        {
            foreach (Shown s in _shown.Values)
                if (s.Root != null) Object.Destroy(s.Root);
            _shown.Clear();
            foreach (GameObject d in _debris.Values)
                if (d != null) Object.Destroy(d);
            _debris.Clear();
            if (_weak != null) Object.Destroy(_weak);
            _weak = null;
        }
    }
}
