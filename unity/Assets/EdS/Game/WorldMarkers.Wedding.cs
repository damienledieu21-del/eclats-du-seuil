using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.25.5 (« Des noces au Bourg ») : les invités de la noce. Leur place, leur regard et leur geste viennent de <see cref="WeddingLooks.PoseOf"/> ; le
    /// capitaine, Dame Brunehilde et le témoin portent, sur leur corps habituel, une écharpe, une couronne, un bouquet ou une fleur faits par le code
    /// (<see cref="WeddingBuild"/>), attachés aux os comme les accessoires des fêtes. Affichage seulement : on leur parle toujours à la place du monde.
    /// Le jour passé, chacun retrouve sa tenue et sa journée.
    /// </summary>
    public sealed partial class WorldMarkers
    {
        private WeddingScene _weddingShown;
        private string _weddingTalk, _speaker;
        private Vector3 _weddingHero;
        private Material _weddingStuff;

        /// <summary>V3.25.7 : disques clairs du sol (points de voyage, seuils des portes) et leur place.</summary>
        private readonly List<(Renderer Disc, float X, float Z)> _discs = new List<(Renderer, float, float)>();
        private bool _discsHidden;
        private WeddingScene _discsOf;

        /// <summary>Le jour des noces, plus de disques sur le parvis (<see cref="WeddingLooks.HidesDisc"/>) ; noms et touche d'action restent.</summary>
        private void HideDiscs(WeddingScene scene)
        {
            if (ReferenceEquals(scene, _discsOf) && (scene != null || !_discsHidden)) return;
            _discsOf = scene;
            _discsHidden = scene != null;
            foreach ((Renderer disc, float x, float z) in _discs)
                if (disc != null) disc.enabled = scene == null || !WeddingLooks.HidesDisc(scene, x, z);
        }

        /// <summary>V3.25.7 : où se tiennent ceux qui pourraient cacher un visage à la caméra de la cérémonie (pas les mariés, ni <paramref name="but"/>).</summary>
        /// <param name="set">Pendant les vœux : la place où chacun se tient (il y est dès la coupe), pas celle d'où il vient.</param>
        public void Bystanders(List<(double X, double Z)> into, string but, bool set)
        {
            foreach (KeyValuePair<string, Marker> npc in _npcs)
            {
                if (!npc.Value.Shown || npc.Value.Body == null || npc.Key == WeddingLooks.Bride || npc.Key == WeddingLooks.Groom || npc.Key == but) continue;
                Vector3 at = set && npc.Value.Pose is WeddingPose pose ? new Vector3((float)pose.X, 0f, (float)pose.Z) : npc.Value.Body.transform.position;
                if (Mathf.Abs(at.x - (float)WeddingLooks.ArchX) < 22f && Mathf.Abs(at.z - (float)WeddingLooks.ArchZ) < 12f) into.Add((at.x, at.z));
            }
        }

        /// <summary>Où se tiendra le marié ou la mariée <paramref name="id"/> à cette réplique ; null s'il n'est pas là.</summary>
        public Vector3? StandOf(string id) =>
            _npcs.TryGetValue(id, out Marker m) && m.Shown && m.Body != null && m.Pose is WeddingPose p ? new Vector3((float)p.X, m.Body.transform.position.y, (float)p.Z) : (Vector3?)null;

        /// <summary>
        /// V3.25.7 : un plan vient de couper l'image : chacun est aussitôt à sa place de cette réplique, tourné vers ce qu'il regarde (la mariée pressée par les
        /// répliques tournait encore le dos au discours). Faux tant que les poses de <paramref name="scene"/> ne sont pas relues : à refaire à l'image suivante.
        /// </summary>
        public bool Settle(WeddingScene scene, Vector3 player)
        {
            if (!ReferenceEquals(scene, _weddingShown)) return false;
            foreach (Marker m in _npcs.Values)
            {
                if (!m.Shown || m.Body == null || !(m.Pose is WeddingPose pose)) continue;
                float x = (float)pose.X, z = (float)pose.Z;
                m.Body.transform.position = new Vector3(x, m.Base + StyleWorld.StandHeight(x, z), z);
                m.Route.Reset();
                m.Walking = false;
                if (m.Look != null) m.Look.Placed(m.Body.transform.position);
            }
            foreach (Marker m in _npcs.Values)   // les regards ensuite : les mariés sont à leur place
                if (m.Shown && m.Body != null && m.Pose is WeddingPose pose)
                    m.Body.transform.rotation = Quaternion.Euler(0f, (float)WeddingYaw(m, pose, m.Body.transform.position, player), 0f);
            return true;
        }

        /// <summary>La noce a changé depuis la dernière image (une réplique des vœux, un fait, le jour passé).</summary>
        private bool WeddingChanged(AdventureSession a)
        {
            WeddingScene now = a.WeddingNow;
            _speaker = a.World.Narrative?.OpenNpc;
            _weddingTalk = now != null ? _speaker : null;
            if (ReferenceEquals(now, _weddingShown)) return false;
            _weddingShown = now;
            return true;
        }

        /// <summary>Relu avec sa place (deux fois par seconde, ou dès que la noce change) : la pose et la tenue de noce du PNJ, ou plus rien.</summary>
        private void WeddingGuest(AdventureSession a, Marker m)
        {
            if (_weddingShown == null) m.Pose = null;
            else
            {
                float shownX = m.Body.transform.position.x;
                m.Pose = a.WeddingPoseOf(m.Data.Id, shownX);
                m.TurnSide = WeddingLooks.SideOfTurn(shownX);
            }
            if (m.Look == null) return;
            bool reach = m.Pose is WeddingPose hand && hand.Reach;   // « Thibaut pose la main sur le banc, un instant. »
            bool vows = _weddingShown != null && _weddingShown.Ceremony && (m.Data.Id == WeddingLooks.Bride || m.Data.Id == WeddingLooks.Groom);   // jamais les bras croisés
            m.Look.Rest(RestPose.Relaxed(m.Look.Outfit, m.Pose != null), reach || vows);   // V3.25.7 : un garde invité n'est pas en faction
            if (reach && m.Reach == null) m.Reach = WeddingReachView.Wear(m.Body);
            if (m.Reach != null)
                m.Reach.Target = reach ? new Vector3((float)WeddingLooks.EmptySeats[1].X, StyleWorld.StandHeight((float)WeddingLooks.EmptySeats[1].X, (float)WeddingLooks.EmptySeats[1].Z)
                    + (float)WeddingLooks.BenchHeight, (float)WeddingLooks.EmptySeats[1].Z) : (Vector3?)null;
            if (m.Pose == null)
            {
                if (m.Worn != null || m.Playing != null) m.Look.Watch(null);
                Undress(m);
                return;
            }
            if (m.Worn == null && m.Shown) Prepare(m);
            WeddingPose pose = m.Pose.Value;
            // « Aldric regarde ses pieds. »
            Vector3 at = m.Body.transform.position;
            m.Look.Watch(pose.EyesDown ? at + m.Body.transform.forward * 0.45f + Vector3.down * m.Base : (Vector3?)null);
        }

        /// <summary>Dame Brunehilde passe le tournant du cortège : sa pose est relue tout de suite, sans attendre la demi-seconde.</summary>
        private void WeddingWalk(AdventureSession a, Marker m, float shownX)
        {
            if (_weddingShown == null || m.Pose == null || WeddingLooks.SideOfTurn(shownX) == m.TurnSide || m.Data.Id != WeddingLooks.Bride) return;
            m.TurnSide = WeddingLooks.SideOfTurn(shownX);
            m.Pose = a.WeddingPoseOf(m.Data.Id, shownX);
        }

        /// <summary>Joue le geste de noce du PNJ arrêté (danse, salut) ; faux s'il n'en a pas, marche, ou parle au héros.</summary>
        private bool WeddingPlay(Marker m, bool moving)
        {
            VillagerActivity? play = moving || !(m.Pose is WeddingPose pose) || Talking(m) ? null : pose.Play;
            if (play == null)
            {
                m.Playing = null;
                return false;
            }
            if (m.Playing == play) return true;
            m.Playing = play;
            m.Look.Loop(play.Value, StyleRules.Variant(m.Data.Id, 97));
            return true;
        }

        /// <summary>Le héros lui parle, hors de la cérémonie : il s'arrête et se tourne vers lui.</summary>
        private bool Talking(Marker m) => _weddingTalk != null && _weddingTalk == m.Data.Id && _weddingShown != null && !_weddingShown.Ceremony;

        private bool WeddingFirm(Marker m, WeddingPose pose) => pose.Firm && !Talking(m);

        private double WeddingYaw(Marker m, WeddingPose pose, Vector3 at, Vector3 player)
        {
            _weddingHero = player;
            Vector3 look = Gaze(pose.Gaze) ?? new Vector3((float)pose.LookX, 0f, (float)pose.LookZ);
            float dx = look.x - at.x, dz = look.z - at.z;
            return dx * dx + dz * dz < 0.01f ? m.RestYaw : StyleRules.FaceYaw(at.x, at.z, look.x, look.z) + pose.Open;
        }

        /// <summary>
        /// V3.25.7 (essai du 29 décembre 2026 : le capitaine presque de dos pendant ses vœux) : sans point à suivre, la tête erre jusqu'à 35° de côté. Pendant la
        /// cérémonie, chacun garde la tête vers ce qu'il regarde ; dans un dialogue ordinaire, qui parle regarde le héros. À appeler après la pose du corps relue.
        /// </summary>
        private void Attend(Marker m, Vector3 player)
        {
            if (m.Look == null || m.Body == null) return;
            const float head = 0.6f;   // du milieu du corps aux yeux
            if (_weddingShown != null && _weddingShown.Ceremony && m.Pose is WeddingPose pose)
            {
                m.Attentive = false;
                if (pose.EyesDown) return;   // « Aldric regarde ses pieds. »
                _weddingHero = player;
                Vector3? to = Gaze(pose.Gaze);
                m.Look.Watch(to.HasValue ? to.Value + Vector3.up * head : (Vector3?)null, true);
                return;
            }
            bool speaks = _speaker != null && m.Data.Id == _speaker;
            if (!speaks && !m.Attentive) return;
            m.Attentive = speaks;
            m.Look.Watch(speaks ? player + Vector3.up * head : (Vector3?)null, speaks);
        }

        /// <summary>Où est montré ce que l'on regarde ; null : un point fixe, ou un marié absent.</summary>
        public Vector3? Gaze(WeddingGaze gaze)
        {
            switch (gaze)
            {
                case WeddingGaze.Bride: return ShownAt(WeddingLooks.Bride);
                case WeddingGaze.Groom: return ShownAt(WeddingLooks.Groom);
                case WeddingGaze.Couple:
                    Vector3? her = ShownAt(WeddingLooks.Bride), him = ShownAt(WeddingLooks.Groom);
                    return her.HasValue && him.HasValue ? (her.Value + him.Value) * 0.5f : him ?? her;
                case WeddingGaze.Hero: return _weddingHero;
                default: return null;
            }
        }

        /// <summary>Où est montré le corps du PNJ <paramref name="id"/>, ou null s'il n'est pas là.</summary>
        public Vector3? ShownAt(string id) => _npcs.TryGetValue(id, out Marker m) && m.Shown && m.Body != null ? m.Body.transform.position : (Vector3?)null;

        // --- Tenues ---------------------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Avant d'habiller : hors champ, Unity ne pose pas les os (<c>CullUpdateTransforms</c>), et le corps garde les bras en croix ; le bouquet s'y fixerait de
        /// travers. Pour ces trois-là, l'animation tourne toujours le jour des noces, et l'on attend qu'elle ait posé le corps (<see cref="WeddingLooks.ReadyToDress"/>).
        /// </summary>
        private void Prepare(Marker m)
        {
            string id = m.Data.Id;
            if (id != WeddingLooks.Groom && id != WeddingLooks.Bride && id != _weddingShown.Witness)
            {
                m.Worn = new List<GameObject>();   // invité ordinaire : cherché une seule fois
                return;
            }
            if (m.Animated == null)
            {
                m.Animated = new List<(Animator, AnimatorCullingMode)>();
                foreach (Animator each in m.Body.GetComponentsInChildren<Animator>(true))
                {
                    m.Animated.Add((each, each.cullingMode));
                    each.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }
                m.AnimatedOld = new List<(Animation, AnimationCullingType)>();
                foreach (Animation each in m.Body.GetComponentsInChildren<Animation>(true))
                {
                    m.AnimatedOld.Add((each, each.cullingType));
                    each.cullingType = AnimationCullingType.AlwaysAnimate;
                }
                m.AnimatedSince = Time.time;
                return;
            }
            if (WeddingLooks.ReadyToDress(Time.time - m.AnimatedSince, m.Walking)) Dress(m);
        }

        private void Dress(Marker m)
        {
            m.Worn = new List<GameObject>();
            if (m.Data.Id == WeddingLooks.Groom) Wear(m, FeastAccessoryPlace.Chest, "écharpe du marié", WeddingBuild.Sash(false));
            else if (m.Data.Id == WeddingLooks.Bride)
            {
                Wear(m, FeastAccessoryPlace.Chest, "écharpe de la mariée", WeddingBuild.Sash(true));
                Wear(m, FeastAccessoryPlace.Face, "couronne et voile", WeddingBuild.Crown());
                Wear(m, FeastAccessoryPlace.Hand, "bouquet", WeddingBuild.Bouquet());
                m.Skirt = WeddingSkirtView.Wear(m.Body, Stuff());   // V3.25.7 : « une robe que personne ne lui connaissait »
            }
            else if (m.Data.Id == _weddingShown.Witness) Wear(m, FeastAccessoryPlace.Chest, "fleur du témoin", WeddingBuild.Favour());
        }

        /// <summary>Pose <paramref name="piece"/> sur l'os de <paramref name="place"/>, dans la pose du moment (debout), puis l'y attache : elle suit l'animation. Rien sans l'os.</summary>
        private void Wear(Marker m, FeastAccessoryPlace place, string name, StallMesh piece)
        {
            Transform bone = FeastAccessoryLook.Bone(m.Body.transform, place);
            if (bone == null) return;
            var holder = new GameObject("Noces : " + name);
            StallView.Show(piece, name, holder.transform, Stuff(), false);
            holder.transform.position = bone.position;
            Vector3 ahead = m.Body.transform.forward;
            ahead.y = 0f;
            holder.transform.rotation = ahead.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(ahead) : Quaternion.identity;
            holder.transform.SetParent(bone, true);   // l'échelle du monde est gardée, quelle que soit celle de l'os
            m.Worn.Add(holder);
        }

        private Material Stuff()
        {
            if (_weddingStuff == null)
            {
                _weddingStuff = StallView.NewStuff();
                _owned.Add(_weddingStuff);
            }
            return _weddingStuff;
        }

        private static void Undress(Marker m)
        {
            if (m.Skirt != null) Object.Destroy(m.Skirt.gameObject);
            m.Skirt = null;
            if (m.Reach != null) Object.Destroy(m.Reach);
            m.Reach = null;
            if (m.Animated != null)
                foreach ((Animator each, AnimatorCullingMode before) in m.Animated)
                    if (each != null) each.cullingMode = before;
            if (m.AnimatedOld != null)
                foreach ((Animation each, AnimationCullingType before) in m.AnimatedOld)
                    if (each != null) each.cullingType = before;
            m.Animated = null;
            m.AnimatedOld = null;
            if (m.Worn == null) return;
            for (int i = 0; i < m.Worn.Count; i++)
            {
                GameObject piece = m.Worn[i];
                StallView.Clear(ref piece);
            }
            m.Worn = null;
        }
    }
}
