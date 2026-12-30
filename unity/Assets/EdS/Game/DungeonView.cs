using System.Collections.Generic;
using EdS.Simulation.Engine;
using EdS.Runtime;
using EdS.World;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.21 : les donjons dans la scène (affichage seulement, d'après <see cref="AdventureSession.DungeonMarks"/>) : pièges (dalles à pointes,
    /// borne à fléchettes, voûte qui s'effrite, bouche de gaz, lames, bord que la marée noie), mécanismes et leviers qui les désarment, sceau de
    /// l'Érance, pierre de l'Héroïque. Un piège pas encore remarqué ne montre qu'un détail discret ; remarqué, sa zone de danger se dessine au sol (anneau
    /// rouge, son bord est la portée) ; désarmé, il reste éteint. Chaque coup s'annonce déjà au sol comme ceux des créatures. V3.28.1 : de vrais objets faits
    /// par le code (<see cref="DungeonShapes"/>) à la place des cubes et des cylindres, et ils bougent : le levier bascule, les pointes jaillissent au coup,
    /// les lames tournent, la vapeur monte. L'ambiance du lieu (flammes, brume, bruits, détails) est à <see cref="DungeonMood"/>.
    /// </summary>
    public sealed class DungeonView
    {
        private sealed class Shown
        {
            public GameObject Root;
            public string State;
            public DungeonMark Mark;
            public List<(Transform At, DungeonMotion Motion)> Moving;
            public Vector3[] Rest;
            public float Pose, Wanted, Phase;   // 0 : armé, levier levé ; 1 : désarmé, levier tiré
            public double Strikes = -1;          // tick du prochain coup annoncé
            public float SinceStrike = 99f;
        }

        private readonly GameObject _root;
        private readonly Dictionary<string, Shown> _shown = new Dictionary<string, Shown>();
        private readonly HashSet<string> _seen = new HashSet<string>();
        private readonly List<string> _gone = new List<string>();
        private readonly DungeonMood _mood;
        private float _sinceSync, _sinceWatch, _clock;

        public DungeonView()
        {
            _root = new GameObject("Donjons (V3.21)");
            _mood = new DungeonMood(_root.transform);
        }

        public void Destroy()
        {
            foreach (Shown s in _shown.Values) if (s.Root != null) Object.Destroy(s.Root);
            _shown.Clear();
            _mood.Destroy();
            if (_root != null) Object.Destroy(_root);
        }

        /// <summary>À chaque image de l'aventure (marques relues quatre fois par seconde au plus) : construit, change, défait ; les pièces bougent.</summary>
        public void Sync(AdventureSession a, Vector3 camera, float deltaTime)
        {
            if (a == null) return;
            _clock += deltaTime;
            _mood.Sync(a, camera, deltaTime);
            Watch(a, camera, deltaTime);
            foreach (Shown s in _shown.Values)
                if (s.Root != null) Move(s, deltaTime);
            _sinceSync += deltaTime;
            if (_sinceSync < 0.25f && _shown.Count > 0) return;
            _sinceSync = 0f;
            IReadOnlyList<DungeonMark> marks = a.DungeonMarks(camera.x, camera.z);
            _seen.Clear();
            for (int i = 0; i < marks.Count; i++)
            {
                DungeonMark m = marks[i];
                _seen.Add(m.Key);
                Shown s;
                if (_shown.TryGetValue(m.Key, out s) && s.State == m.State && s.Root != null) continue;
                float wanted = m.Armed ? 0f : 1f;
                // Un objet déjà là garde sa pose : le levier part d'où il est et bascule, les pointes rentrent.
                float pose = s != null ? s.Pose : wanted;
                if (s != null && s.Root != null) Object.Destroy(s.Root);
                s = new Shown { State = m.State, Mark = m, Pose = pose, Wanted = wanted, Phase = StallHash(m) };
                s.Root = Build(m, s);
                _shown[m.Key] = s;
                Move(s, 0f);
            }
            _gone.Clear();
            foreach (string key in _shown.Keys) if (!_seen.Contains(key)) _gone.Add(key);
            foreach (string key in _gone)
            {
                if (_shown[key].Root != null) Object.Destroy(_shown[key].Root);
                _shown.Remove(key);
            }
        }

        private static float StallHash(DungeonMark m) => (float)StallMesh.Hash(m.X * 3.7 + m.Z * 1.9);

        /// <summary>
        /// Les coups annoncés des pièges tout proches, dix fois par seconde : à l'instant de l'impact, les pointes jaillissent et les lames s'emballent. Rien n'est
        /// deviné : c'est l'annonce du moteur, celle que montre déjà le sol.
        /// </summary>
        private void Watch(AdventureSession a, Vector3 camera, float deltaTime)
        {
            ICombatClient combat = a.Combat;
            if (combat == null) return;
            double now = combat.Tick + combat.TickProgress;
            bool near = false;
            foreach (Shown s in _shown.Values)
            {
                s.SinceStrike += deltaTime;
                if (s.Strikes >= 0 && now >= s.Strikes)
                {
                    s.Strikes = -1;
                    s.SinceStrike = 0f;
                }
                if (s.Mark.Kind == DungeonMarkKind.Trap && s.Mark.Armed && s.Mark.Noticed && s.Moving != null
                    && (new Vector2((float)s.Mark.X, (float)s.Mark.Z) - new Vector2(camera.x, camera.z)).sqrMagnitude < 400f) near = true;
            }
            _sinceWatch += deltaTime;
            if (!near || _sinceWatch < 0.1f) return;
            _sinceWatch = 0f;
            IReadOnlyList<AnnouncedAttack> announced = combat.Announced();
            if (announced.Count == 0) return;
            foreach (TrapState t in a.World.Traps)
            {
                if (t.Combatant == null || !_shown.TryGetValue("trap/" + t.Trap.Id, out Shown s)) continue;
                for (int i = 0; i < announced.Count; i++)
                    if (announced[i].Actor == t.Combatant && announced[i].ImpactTick > now) s.Strikes = announced[i].ImpactTick;
            }
        }

        /// <summary>Fait bouger les pièces d'un objet.</summary>
        private void Move(Shown s, float deltaTime)
        {
            s.Pose = Mathf.MoveTowards(s.Pose, s.Wanted, deltaTime / 0.45f);
            if (s.Moving == null) return;   // piège pas remarqué, gaz, sceau éteint : rien ne bouge (revue Codex de la PR #447)
            float eased = s.Pose * s.Pose * (3f - 2f * s.Pose), alive = 1f - eased;
            for (int i = 0; i < s.Moving.Count; i++)
            {
                (Transform at, DungeonMotion motion) = s.Moving[i];
                Vector3 rest = s.Rest[i];
                switch (motion)
                {
                    case DungeonMotion.Lever:
                        at.localRotation = Quaternion.Euler(Mathf.Lerp(25f, -25f, eased) - 5f * Mathf.Sin(eased * Mathf.PI * 3f) * eased * alive * 4f, 0f, 0f);
                        break;
                    case DungeonMotion.Spikes:
                    {
                        // Au repos, les pointes affleurent et respirent à peine ; au coup, elles sortent d'un trait puis rentrent.
                        float t = s.SinceStrike, out_ = t < 0.07f ? t / 0.07f : Mathf.Clamp01(1f - (t - 0.35f) / 0.6f);
                        at.localPosition = rest + Vector3.up * (alive * (0.012f * Mathf.Sin(_clock * 0.9f + s.Phase * 6f) + 0.16f * out_));
                        break;
                    }
                    case DungeonMotion.Blades:
                        at.localRotation *= Quaternion.Euler(0f, deltaTime * alive * (70f + 900f * Mathf.Clamp01(1f - s.SinceStrike / 1.2f)), 0f);
                        break;
                    case DungeonMotion.Cog:
                    {
                        // Un cran toutes les deux secondes, avec son petit rebond.
                        float beat = _clock * 0.5f + s.Phase, step = Mathf.Floor(beat), part = Mathf.Clamp01((beat - step) * 7f);
                        at.localRotation = Quaternion.Euler(0f, 0f, alive > 0.5f ? -(step + part * part * (3f - 2f * part)) * 18f % 360f : 0f);
                        break;
                    }
                    case DungeonMotion.Float:
                        at.localPosition = rest + Vector3.up * (0.05f * Mathf.Sin(_clock * 1.3f + s.Phase * 6f));
                        at.localRotation = Quaternion.Euler(0f, _clock * 28f % 360f, 0f);
                        break;
                }
            }
        }

        private GameObject Build(DungeonMark m, Shown shown)
        {
            var holder = new GameObject("Donjon " + m.Key);
            holder.transform.SetParent(_root.transform, false);
            holder.transform.position = StyleWorld.OnGround(new Vector3((float)m.X, 0f, (float)m.Z));
            // Le levier et le mécanisme sont un peu de biais, toujours le même : jamais deux posés à l'équerre.
            if (m.Kind == DungeonMarkKind.Lever || m.Kind == DungeonMarkKind.Mechanism) holder.transform.rotation = Quaternion.Euler(0f, 180f + 30f * (shown.Phase - 0.5f), 0f);
            Color glow = Color.black;
            float force = 0f;
            if (m.Kind == DungeonMarkKind.Seal)
            {
                var c = DungeonLooks.Color(m.Kind, m.Look, m.Armed);
                glow = new Color((float)c.R, (float)c.G, (float)c.B);
                force = m.Armed ? 1.5f : m.Look == "resting" ? 0.25f : 0.03f;
            }
            else if (m.Kind == DungeonMarkKind.HeroicStone)
            {
                // V3.24.4 : sa lueur dit son état (prête aux couleurs du donjon, l'or pendant une course, ternie sous l'Érance, morte tant que le dernier gardien
                // n'est pas vaincu).
                var c = HeroicLooks.StoneGlow(m.Look, StoneDungeon(m.Key));
                glow = new Color((float)c.R, (float)c.G, (float)c.B);
                force = m.Armed ? 1.5f : m.Look == "other" ? 0.3f : 0.03f;
            }
            string key = m.Kind + "/" + m.Look + "/" + (m.Armed ? "armé" : "éteint") + (m.Noticed ? "" : "/caché") + "/" + Mathf.RoundToInt((float)m.Radius * 10f);
            shown.Moving = DungeonArt.Pose(key, () => DungeonShapes.Mark(m), holder.transform, glow, force);
            if (shown.Moving != null)
            {
                shown.Rest = new Vector3[shown.Moving.Count];
                for (int i = 0; i < shown.Rest.Length; i++) shown.Rest[i] = shown.Moving[i].At.localPosition;
            }
            if (m.Kind == DungeonMarkKind.Trap && m.Noticed && m.Armed)
            {
                if (m.Radius > 0.2)
                {
                    // La portée d'un piège remarqué se voit toujours : sans le shader des anneaux, un disque uni, comme avant.
                    GameObject danger = GroundRing.Make("danger", holder.transform, (float)m.Radius, RingKind.Danger)
                        ?? GroundRing.Plain("danger", holder.transform, (float)m.Radius, new Color(0.55f, 0.18f, 0.15f));
                    danger.transform.localPosition = new Vector3(0f, 0.045f, 0f);
                }
                if (m.Look == "gaz") DungeonMood.Puff("vapeur", DungeonGlow.Vapor, holder.transform);
                else if (m.Look == "pierres") DungeonMood.Puff("voûte qui s'effrite", () => DungeonGlow.Trickle(DungeonLooks.Size(m.Kind, m.Look).Length), holder.transform);
            }
            return holder;
        }

        /// <summary>V3.24.4 : le donjon d'une marque de pierre de l'Héroïque (clé « heroic/&lt;donjon&gt; »).</summary>
        private static string StoneDungeon(string key) => key.StartsWith("heroic/") ? key.Substring("heroic/".Length) : key;
    }
}
