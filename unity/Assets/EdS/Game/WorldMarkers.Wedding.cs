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
        private string _weddingTalk;
        private Vector3 _weddingHero;
        private Material _weddingStuff;

        /// <summary>La noce a changé depuis la dernière image (une réplique des vœux, un fait, le jour passé).</summary>
        private bool WeddingChanged(AdventureSession a)
        {
            WeddingScene now = a.WeddingNow;
            _weddingTalk = now != null ? a.World.Narrative?.OpenNpc : null;
            if (ReferenceEquals(now, _weddingShown)) return false;
            _weddingShown = now;
            return true;
        }

        /// <summary>Relu avec sa place (deux fois par seconde, ou dès que la noce change) : la pose et la tenue de noce du PNJ, ou plus rien.</summary>
        private void WeddingGuest(AdventureSession a, Marker m)
        {
            m.Pose = _weddingShown == null ? null : a.WeddingPoseOf(m.Data.Id, m.Body.transform.position.x);
            if (m.Look == null) return;
            if (m.Pose == null)
            {
                if (m.Worn != null || m.Playing != null) m.Look.Watch(null);
                Undress(m);
                return;
            }
            if (m.Worn == null && m.Shown) Dress(m);
            WeddingPose pose = m.Pose.Value;
            // « Aldric regarde ses pieds. »
            Vector3 at = m.Body.transform.position;
            m.Look.Watch(pose.EyesDown ? at + m.Body.transform.forward * 0.45f + Vector3.down * m.Base : (Vector3?)null);
        }

        /// <summary>Dame Brunehilde en marche : son point de passage dépend d'où elle est ; relu à chaque image, sans rien créer.</summary>
        private void WeddingWalk(AdventureSession a, Marker m, float shownX)
        {
            if (m.Pose != null && _weddingShown != null && _weddingShown.Moment != WeddingMoment.Party && m.Data.Id == WeddingLooks.Bride) m.Pose = a.WeddingPoseOf(m.Data.Id, shownX);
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
            return dx * dx + dz * dz < 0.01f ? m.RestYaw : StyleRules.FaceYaw(at.x, at.z, look.x, look.z);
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

        private void Dress(Marker m)
        {
            m.Worn = new List<GameObject>();   // vide pour un invité ordinaire : cherché une seule fois
            if (m.Data.Id == WeddingLooks.Groom) Wear(m, FeastAccessoryPlace.Chest, "écharpe du marié", WeddingBuild.Sash(false));
            else if (m.Data.Id == WeddingLooks.Bride)
            {
                Wear(m, FeastAccessoryPlace.Chest, "écharpe de la mariée", WeddingBuild.Sash(true));
                Wear(m, FeastAccessoryPlace.Face, "couronne et voile", WeddingBuild.Crown());
                Wear(m, FeastAccessoryPlace.Hand, "bouquet", WeddingBuild.Bouquet());
            }
            else if (m.Data.Id == _weddingShown.Witness) Wear(m, FeastAccessoryPlace.Chest, "fleur du témoin", WeddingBuild.Favour());
        }

        /// <summary>Pose <paramref name="piece"/> sur l'os de <paramref name="place"/>, dans la pose du moment (debout), puis l'y attache : elle suit l'animation. Rien sans l'os.</summary>
        private void Wear(Marker m, FeastAccessoryPlace place, string name, StallMesh piece)
        {
            Transform bone = FeastAccessoryLook.Bone(m.Body.transform, place);
            if (bone == null) return;
            if (_weddingStuff == null)
            {
                _weddingStuff = StallView.NewStuff();
                _owned.Add(_weddingStuff);
            }
            var holder = new GameObject("Noces : " + name);
            StallView.Show(piece, name, holder.transform, _weddingStuff, false);
            holder.transform.position = bone.position;
            Vector3 ahead = m.Body.transform.forward;
            ahead.y = 0f;
            holder.transform.rotation = ahead.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(ahead) : Quaternion.identity;
            holder.transform.SetParent(bone, true);   // l'échelle du monde est gardée, quelle que soit celle de l'os
            m.Worn.Add(holder);
        }

        private static void Undress(Marker m)
        {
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
