using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.27.1 (essai joué du 29 décembre 2026, défaut 7) : bancs, tables, tonneaux et caisses passent en fondu quand ils cachent le héros, avec le fondu des
    /// murs. Chaque vue qui pose un petit meuble le donne à <see cref="Prop"/> ; il est mesuré une fois, à l'image d'après (sa place est alors la bonne).
    /// Règles (portables, testées) : <see cref="PropFade"/>.
    /// </summary>
    public sealed partial class SpaceView
    {
        private static readonly List<Occluder> Props = new List<Occluder>();
        private static readonly Queue<GameObject> PropsToMeasure = new Queue<GameObject>();

        /// <summary>Objets mesurés par image, au plus (le Bourg en pose des centaines à l'arrivée).</summary>
        private const int PropsPerFrame = 8;

        /// <summary>Un petit meuble du décor vient d'être posé ; il quitte la liste tout seul quand il est détruit.</summary>
        internal static void Prop(GameObject model)
        {
            if (model != null) PropsToMeasure.Enqueue(model);
        }

        /// <summary>
        /// V3.27.1 (défaut 9) : une image de pose du décor sans le montrer (Bourg, plantes, habitants) ; vrai tant qu'il en reste
        /// (<see cref="ArrivalSettle"/>).
        /// </summary>
        public bool Settle(Vector3 camera, Vector3 player)
        {
            BourgStep(camera);
            PlantStep(camera);
            ResidentsStep(camera, player, 0f);
            MeasureProps();
            return _bourgPending.Count > 0 || _plantPending.Count > 0 || ResidentsLeft();
        }

        private bool ResidentsLeft()
        {
            if (_life == null || _lifeMinute < 0) return false;
            for (int k = 0; k < _lifeNear.Count; k++)
            {
                string id = _life.Residents[_lifeNear[k]].Id;
                if (!_residentBodies.ContainsKey(id) && !_lifeFailed.Contains(id)) return true;
            }
            return false;
        }

        /// <summary>À chaque image : le plus souvent une comparaison de boîtes par objet, sans appel à Unity.</summary>
        private void FadeProps(Vector3 camera, Vector3 player, float deltaTime)
        {
            MeasureProps();
            (double X, double Y, double Z) eye = (camera.x, camera.y, camera.z), body = (player.x, player.y, player.z);
            var reach = OccluderRules.Reach(eye, body);
            for (int i = 0; i < Props.Count; i++)
            {
                Occluder o = Props[i];
                (double X, double Y, double Z) min = (o.Min.x, o.Min.y, o.Min.z), max = (o.Max.x, o.Max.y, o.Max.z);
                if (o.Cut >= 1f && o.Held <= 0f && !OccluderRules.Overlap(min, max, reach.Min, reach.Max)) continue;
                if (o.Transform == null || !o.Transform.gameObject.activeInHierarchy) continue;
                bool now = PropFade.Masks(eye, body, min, max), masks = OccluderRules.Held(now, o.Held);
                o.Held = (float)OccluderRules.Hold(now, o.Held, deltaTime);
                if (!o.FadeChecked && masks) PrepareFade(o);
                if (o.Faded == null) continue;   // matière sans transparence : l'objet reste
                o.Cut = (float)OccluderRules.Advance(o.Cut, masks, deltaTime);
                ApplyFade(o, false, (float)OccluderRules.DistanceToBox(eye, min, max), deltaTime);
                if (o.HasLeaf && o.Clearing && o.LeafVersion != _leafVersion) SyncLeaves(o, _leafVersion);   // la saison a changé depuis qu'il s'est effacé
            }
        }

        private void MeasureProps()
        {
            int most = Mathf.Min(PropsPerFrame, PropsToMeasure.Count), before = Props.Count;
            for (int i = 0; i < most; i++)
            {
                GameObject model = PropsToMeasure.Dequeue();
                if (model == null) continue;
                if (!model.activeInHierarchy)
                {
                    PropsToMeasure.Enqueue(model);   // une zone préparée d'avance, une noce encore loin : mesuré quand on le verra
                    continue;
                }
                if (Fades(model.transform) || !StyleLook.VisibleBounds(model, out Bounds b) || !PropFade.Small(b.size.x, b.size.y, b.size.z)) continue;
                Props.Add(new Occluder { Transform = model.transform, Min = b.min, Max = b.max });
            }
            if (before > 0 && Props.Count / 64 != before / 64) Props.RemoveAll(PropGone);   // un ménage tous les 64 objets posés
        }

        /// <summary>L'objet, ou ce qui le porte, s'efface-t-il déjà (bougie sur une table, meuble d'un mur) ? Deux fondus se disputeraient ses matières.</summary>
        private bool Fades(Transform model)
        {
            for (Transform t = model; t != null && (_root == null || t != _root.transform); t = t.parent)
            {
                foreach (Occluder o in Props)
                    if (ReferenceEquals(o.Transform, t)) return true;
                foreach (Occluder o in _occluders)
                    if (ReferenceEquals(o.Transform, t)) return true;
            }
            return false;
        }

        private static readonly System.Predicate<Occluder> PropGone = o =>
        {
            if (o.Transform != null) return false;
            ReleaseFade(o);
            return true;
        };
    }
}
