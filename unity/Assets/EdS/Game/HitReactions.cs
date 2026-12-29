using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.27.0 (« les coups qui font mal ») : ce que font les corps quand un coup porte : leur animation se fige un instant puis rattrape
    /// (<see cref="AnimationHold"/>), leur buste (ou tout le corps d'une bête) se penche dans le sens du coup, ils reculent et reviennent, leur
    /// matière s'éclaire. Tout est posé après les animations (<see cref="HitReactionDriver"/>) sur le modèle, enfant du corps, et retiré au début
    /// de l'image suivante : la place, la cible, les barres et l'ombre de la règle restent celles du moteur. Rien ne coûte quand personne ne se bat.
    /// </summary>
    public sealed class HitReactions
    {
        /// <summary>Corps qui réagissent en même temps au plus ; un de plus ne réagit pas.</summary>
        public const int Max = 24;

        /// <summary>Matières éclairées au plus par corps.</summary>
        private const int MaxSlots = 24;

        private struct Slot
        {
            public Renderer Renderer;
            public int Index, Property;
            public Color Own;
        }

        private sealed class Reaction
        {
            public string Id;
            public bool Busy;
            public StyleBody Look;
            public WildlifeLook Wild;
            public Transform Moved, Spine;
            public Renderer[] Renderers;
            public readonly AnimationHold Hold = new AnimationHold();
            public float Tempo = 1f, Height, LeanAge, Lean, RecoilAge, Recoil, FlashAge, Flash, LandIn;
            public Vector3 Axis, Push;
            public MatterLook Matter;
            public bool Lit, Posed;
            public int Touched;
            public Vector3 OwnPosition;
            public Quaternion OwnRotation, OwnSpine;
            public readonly List<Slot> Slots = new List<Slot>();
        }

        private readonly List<Reaction> _all = new List<Reaction>(Max);
        private readonly Dictionary<string, Reaction> _byId = new Dictionary<string, Reaction>();
        private readonly List<Material> _materials = new List<Material>();
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), ColorId = Shader.PropertyToID("_Color");

        /// <summary>Corps qui viennent de toucher le sol (pieds, hauteur), à vider par le jeu : poussière et choc sourd.</summary>
        public readonly List<(Vector3 Feet, float Height)> Landed = new List<(Vector3 Feet, float Height)>();

        public HitReactions(Transform root)
        {
            var go = new GameObject("Réactions aux coups");
            go.transform.SetParent(root, false);
            go.AddComponent<HitReactionDriver>().Owner = this;
        }

        /// <summary>Corps refaits (nouveau combat, autre zone) : les anciens sont oubliés, ce qu'ils avaient de changé est rendu.</summary>
        public void Clear()
        {
            foreach (Reaction r in _all)
            {
                Unpose(r);
                Rest(r);
                Forget(r);
            }
            _byId.Clear();
            Landed.Clear();
        }

        private static void Forget(Reaction r)
        {
            r.Id = null;
            r.Look = null;
            r.Wild = null;
            r.Moved = r.Spine = null;
            r.Renderers = null;
            r.Slots.Clear();
            r.Hold.Clear();
        }

        /// <summary>La réaction du corps <paramref name="id"/>, son modèle à jour ; null sans modèle à bouger, ou si trop de corps réagissent.</summary>
        private Reaction Of(string id, StyleBody look, WildlifeLook wild, Transform moved, float height)
        {
            if (id == null || moved == null) return null;
            if (!_byId.TryGetValue(id, out Reaction r))
            {
                foreach (Reaction one in _all)
                    if (!one.Busy)
                    {
                        r = one;
                        break;
                    }
                if (_all.Count < Max && (r == null || r.Id != null))
                {
                    r = new Reaction();
                    _all.Add(r);
                }
                if (r == null) return null;
                if (r.Id != null) _byId.Remove(r.Id);
                Forget(r);
                r.Id = id;
                _byId[id] = r;
            }
            if (r.Moved != moved)
            {
                Unpose(r);
                r.Hold.Clear();
                r.Renderers = null;
                r.Slots.Clear();
                r.Lit = false;
                r.Moved = moved;
                r.Spine = look != null && !look.IsBeast ? Chest(moved) : null;
            }
            r.Look = look;
            r.Wild = wild;
            r.Height = height;
            r.Busy = true;
            return r;
        }

        /// <summary>L'os du buste d'un humain : celui de son avatar, sinon reconnu par son nom ; null : tout le corps se penche.</summary>
        private static Transform Chest(Transform moved)
        {
            Animator animator = moved.GetComponentInChildren<Animator>();
            if (animator != null && animator.isHuman)
            {
                Transform bone = animator.GetBoneTransform(HumanBodyBones.Chest);
                if (bone == null) bone = animator.GetBoneTransform(HumanBodyBones.Spine);
                if (bone != null) return bone;
            }
            foreach (Transform t in moved.GetComponentsInChildren<Transform>())
                if (ImpactRules.IsChestBone(t.name)) return t;
            return null;
        }

        /// <summary>Fige l'animation du corps <paramref name="seconds"/> secondes (<see cref="AnimationHold"/>).</summary>
        public void Pause(string id, StyleBody look, WildlifeLook wild, Transform moved, float height, double seconds)
        {
            if (!(seconds > 0)) return;
            Of(id, look, wild, moved, height)?.Hold.Strike(seconds, HitTrial.Table[ImpactValue.PauseRefill] / 1000.0, Time.time);
        }

        /// <summary>
        /// Le corps encaisse vers <paramref name="push"/> (au sol, longueur 1) : penché de <paramref name="degrees"/>, reculé de
        /// <paramref name="metres"/> au plus fort. Un coup plus faible que ce qui reste du précédent ne le remplace pas.
        /// </summary>
        public void Fling(string id, StyleBody look, WildlifeLook wild, Transform moved, float height, Vector3 push, double degrees, double metres)
        {
            if (!(degrees > 0)) return;
            Reaction r = Of(id, look, wild, moved, height);
            if (r == null) return;
            ImpactTable t = HitTrial.Table;
            if (degrees >= Mathf.Abs(r.Lean * (float)ImpactRules.LeanAt(r.LeanAge, t[ImpactValue.LeanSeconds])))
            {
                r.Lean = (float)degrees;
                r.LeanAge = 0f;
                r.Axis = Vector3.Cross(Vector3.up, push);
            }
            if (metres >= r.Recoil * ImpactRules.RecoilAt(r.RecoilAge, t[ImpactValue.RecoilSeconds]))
            {
                r.Recoil = (float)metres;
                r.RecoilAge = 0f;
                r.Push = push;
            }
        }

        /// <summary>Le dernier coup : le corps tombera du côté où il le pousse, et touchera le sol un peu plus tard.</summary>
        public void Fall(string id, StyleBody look, WildlifeLook wild, Transform moved, float height, Vector3 push)
        {
            Reaction r = Of(id, look, wild, moved, height);
            if (r == null) return;
            // Couché sur le flanc par une rotation autour de son axe avant : positive, il tombe à sa gauche.
            float side = Vector3.Dot(push, moved.right) > 0f ? -1f : 1f;
            if (look != null) look.FallSide = side;
            if (wild != null) wild.FallSide = side;
            r.LandIn = (float)ImpactRules.LandingSeconds(HitTrial.Table, look != null && !look.FallsByCode);
        }

        /// <summary>
        /// La matière du corps s'éclaire, <paramref name="level"/> au plus fort. Un bloc de propriétés par matière touchée, jamais une copie de
        /// matériau ; pendant ces deux ou trois images, ses rendus sortent du lot du SRP Batcher, puis y reviennent (bloc retiré).
        /// </summary>
        public void Light(string id, StyleBody look, WildlifeLook wild, Transform moved, float height, MatterLook matter, float level)
        {
            if (!(level > 0f)) return;
            Reaction r = Of(id, look, wild, moved, height);
            if (r == null) return;
            Dim(r);
            if (r.Renderers == null) r.Renderers = moved.GetComponentsInChildren<Renderer>();
            foreach (Renderer renderer in r.Renderers)
            {
                if (renderer == null || !renderer.enabled || renderer is ParticleSystemRenderer) continue;
                renderer.GetSharedMaterials(_materials);
                for (int i = 0; i < _materials.Count && r.Slots.Count < MaxSlots; i++)
                {
                    Material m = _materials[i];
                    if (m == null) continue;
                    int property = m.HasProperty(BaseColorId) ? BaseColorId : m.HasProperty(ColorId) ? ColorId : 0;
                    if (property != 0) r.Slots.Add(new Slot { Renderer = renderer, Index = i, Property = property, Own = m.GetColor(property) });
                }
            }
            _materials.Clear();
            r.Matter = matter;
            r.Flash = level;
            r.FlashAge = 0f;
            r.Touched = r.Slots.Count;
            r.Lit = r.Touched > 0;
        }

        /// <summary>Matières éclairées par le dernier éclair de <paramref name="id"/> (essai : ce que coûte l'éclair).</summary>
        public int SlotsOf(string id) => id != null && _byId.TryGetValue(id, out Reaction r) ? r.Touched : 0;

        private void Glow(Reaction r)
        {
            double level = r.Flash * ImpactRules.FlashAt(r.FlashAge, HitTrial.Table[ImpactValue.FlashSeconds]);
            if (level <= 0)
            {
                Dim(r);
                return;
            }
            for (int i = 0; i < r.Slots.Count; i++)
            {
                Slot s = r.Slots[i];
                if (s.Renderer == null) continue;
                _block.Clear();
                _block.SetColor(s.Property, new Color((float)ImpactRules.FlashChannel(s.Own.r, r.Matter.Flash.R, level),
                    (float)ImpactRules.FlashChannel(s.Own.g, r.Matter.Flash.G, level), (float)ImpactRules.FlashChannel(s.Own.b, r.Matter.Flash.B, level), s.Own.a));
                s.Renderer.SetPropertyBlock(_block, s.Index);
            }
        }

        private static void Dim(Reaction r)
        {
            if (r.Lit)
                for (int i = 0; i < r.Slots.Count; i++)
                    if (r.Slots[i].Renderer != null) r.Slots[i].Renderer.SetPropertyBlock(null, r.Slots[i].Index);
            r.Lit = false;
            r.Slots.Clear();
        }

        /// <summary>Avant que les corps soient placés et animés : les poses de l'image d'avant sont retirées, les durées avancent.</summary>
        public void Begin(float deltaTime)
        {
            for (int i = 0; i < _all.Count; i++)
            {
                Reaction r = _all[i];
                if (!r.Busy) continue;
                Unpose(r);
                if (r.Moved == null)
                {
                    _byId.Remove(r.Id);
                    Rest(r);   // avant l'oubli : le corps suivant qui prend cette place ne reçoit ni recul ni poussière de celui-ci
                    Forget(r);
                    continue;
                }
                if (deltaTime <= 0f) continue;
                ImpactTable t = HitTrial.Table;
                float tempo = (float)r.Hold.Advance(deltaTime, t[ImpactValue.PauseCatchUp]), own = deltaTime * tempo;
                Tempo(r, tempo);
                // Le penché, le recul et la chute vivent au temps du corps (figés avec lui) ; l'éclair, à celui de l'écran.
                r.LeanAge += own;
                r.RecoilAge += own;
                r.FlashAge += deltaTime;
                if (r.Lit) Glow(r);
                if (r.LandIn > 0f && (r.LandIn -= own) <= 0f && r.Moved.gameObject.activeInHierarchy && Landed.Count < 8)
                    Landed.Add((r.Moved.parent != null ? r.Moved.parent.position - Vector3.up * ArenaView.FeetOffset : r.Moved.position, r.Height));
                r.Busy = r.Hold.Active || r.Lit || r.LandIn > 0f || r.LeanAge < t[ImpactValue.LeanSeconds] || r.RecoilAge < t[ImpactValue.RecoilSeconds];
                if (!r.Busy) Rest(r);
            }
        }

        private static void Tempo(Reaction r, float tempo)
        {
            if (tempo == r.Tempo) return;
            r.Tempo = tempo;
            r.Look?.Tempo(tempo);
            if (r.Wild != null) r.Wild.Tempo = tempo;
        }

        private static void Rest(Reaction r)
        {
            if (r.Moved != null) Tempo(r, 1f);
            Dim(r);
            r.Tempo = 1f;
            r.Lean = r.Recoil = r.LandIn = 0f;
            r.Busy = false;
        }

        /// <summary>Après les animations de l'image : les corps penchés et reculés.</summary>
        internal void Pose()
        {
            ImpactTable t = HitTrial.Table;
            for (int i = 0; i < _all.Count; i++)
            {
                Reaction r = _all[i];
                if (!r.Busy || r.Moved == null) continue;
                Unpose(r);
                float lean = r.Lean * (float)ImpactRules.LeanAt(r.LeanAge, t[ImpactValue.LeanSeconds]);
                float back = r.Recoil * (float)ImpactRules.RecoilAt(r.RecoilAge, t[ImpactValue.RecoilSeconds]);
                if (lean == 0f && back == 0f) continue;
                r.OwnPosition = r.Moved.localPosition;
                r.OwnRotation = r.Moved.localRotation;
                if (r.Spine != null) r.OwnSpine = r.Spine.localRotation;
                r.Posed = true;
                if (r.Spine != null) r.Spine.rotation = Quaternion.AngleAxis(lean, r.Axis) * r.Spine.rotation;
                else r.Moved.rotation = Quaternion.AngleAxis(lean * 0.6f, r.Axis) * r.Moved.rotation;   // tout le corps, depuis les pattes : un angle plus petit suffit
                r.Moved.position = r.Moved.position + r.Push * back;
            }
        }

        private static void Unpose(Reaction r)
        {
            if (!r.Posed) return;
            r.Posed = false;
            if (r.Moved == null) return;
            r.Moved.localPosition = r.OwnPosition;
            r.Moved.localRotation = r.OwnRotation;
            if (r.Spine != null) r.Spine.localRotation = r.OwnSpine;
        }
    }
}
