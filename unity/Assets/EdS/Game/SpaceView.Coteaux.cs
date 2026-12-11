using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Space;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.15.5 (décision de Damien du 10 décembre 2026 : « modèles Tripo… des coteaux, des collines… et de l'autel de l'Aube ») : les
    /// coteaux du château viticole, les hautes collines et l'autel de l'Aube prennent les modèles de leur kit (<c>Resources/Coteaux</c>,
    /// <see cref="CoteauxLooks.Models"/>) : logis et tours du château, pressoir, chai, cuves et charrettes de vendange, bergerie, enclos de
    /// pierres sèches, cairns, moutons et chèvres, autel. Les pièces de l'aire entière (<see cref="CoteauxLooks.Layout"/>, règles pures
    /// testées, calculées une fois par aire) sont posées par <see cref="CoteauxPose"/> (taille de la pièce d'après les bornes du modèle,
    /// mesurées une fois ; échelle avant le lacet), chacune sur son sol. La zone pose celles dont le centre est sous sa fenêtre
    /// (<see cref="Covered"/>) : avec leur obstacle s'il est dans la session (<see cref="CoteauxObstacle"/>), sinon d'après l'aire
    /// entière (<see cref="CoteauxDecor"/>) ; les cases posent les autres (<see cref="CellStreamView"/>). Repli : si le modèle d'une
    /// pièce manque (<see cref="CoteauxReady"/>), ce qui la porte garde l'habit d'avant (maison, tour, grange, muret, rocher) et le décor
    /// sans obstacle n'est pas posé. Rien dans l'Envers ni dans un dessous, sauf l'autel de l'Aube (<see cref="CoteauxAltar"/>), qui est
    /// de l'Envers. Affichage seulement.
    /// </summary>
    public sealed partial class SpaceView
    {
        private static readonly Dictionary<CoteauxPiece, bool> CoteauxPieces = new Dictionary<CoteauxPiece, bool>();

        /// <summary>La mise en place d'une aire pour une machine : toutes ses pièces, et celles de chaque obstacle.</summary>
        private sealed class CoteauxPlan
        {
            public DeviceTier Tier;
            public IReadOnlyList<CoteauxProp> Layout;
            public readonly Dictionary<string, List<CoteauxProp>> ByObstacle = new Dictionary<string, List<CoteauxProp>>();
        }

        /// <summary>
        /// Relecture indépendante de la PR #356 : une mise en place par carte (et non la dernière seulement). La zone courante construit
        /// ses cases pendant que les cases de la zone suivante sont préchargées : avec une seule carte gardée, les deux alternaient et la
        /// mise en place était recalculée à chaque case. Vidé au changement de zone (<see cref="ForgetCoteaux"/>).
        /// </summary>
        private static readonly Dictionary<AdventureMap, CoteauxPlan> CoteauxPlans = new Dictionary<AdventureMap, CoteauxPlan>();

        /// <summary>Bornes d'un modèle du kit tel qu'il est importé (taille, centre, pied) et présence de collisions, mesurées une fois.</summary>
        private struct CoteauxShape
        {
            public Vector3 Size, Center;
            public float Foot;
            public bool Colliders, Known;
        }

        private static readonly Dictionary<string, CoteauxShape> CoteauxShapes = new Dictionary<string, CoteauxShape>();

        /// <summary>
        /// Avec <see cref="ForgetZoneModels"/> (changement de zone) : les modèles du kit sont rendus avec les autres ; ce qui en dépend
        /// (pièces prêtes, bornes mesurées, mise en place de l'aire) est oublié aussi, et refait à la prochaine demande.
        /// </summary>
        private static void ForgetCoteaux()
        {
            CoteauxPieces.Clear();
            CoteauxShapes.Clear();
            CoteauxPlans.Clear();
        }

        /// <summary>Le modèle <paramref name="name"/> du kit des coteaux et des collines, ou null (cherché une seule fois).</summary>
        internal static GameObject CoteauxModel(string name) => CryptModel(CoteauxLooks.Folder, name);

        /// <summary>Le modèle de la pièce est-il chargé, avec ses matières ? Sinon ce qui la porte garde l'habit d'avant.</summary>
        internal static bool CoteauxReady(CoteauxPiece piece)
        {
            bool ready;
            if (CoteauxPieces.TryGetValue(piece, out ready)) return ready;
            string model = CoteauxLooks.ModelFor(piece);
            ready = model != null && CoteauxModel(model) != null;
            CoteauxPieces[piece] = ready;
            return ready;
        }

        /// <summary>
        /// Les pièces du kit de l'aire entière <paramref name="whole"/> pour cette machine, calculées une fois par aire (la zone et les cases
        /// lisent la même liste : mêmes pièces des deux côtés de la fenêtre). Vide sans aire ou dans l'Envers.
        /// </summary>
        internal static IReadOnlyList<CoteauxProp> CoteauxLayout(AdventureMap whole)
        {
            CoteauxPlan plan = CoteauxPlanOf(whole);
            return plan == null ? System.Array.Empty<CoteauxProp>() : plan.Layout;
        }

        /// <summary>La mise en place de l'aire <paramref name="whole"/> pour cette machine, gardée par carte ; null sans aire.</summary>
        private static CoteauxPlan CoteauxPlanOf(AdventureMap whole)
        {
            if (whole == null) return null;
            DeviceTier tier = DeviceQuality.Tier;
            CoteauxPlan plan;
            if (CoteauxPlans.TryGetValue(whole, out plan) && plan.Tier == tier) return plan;
            plan = new CoteauxPlan { Tier = tier, Layout = CoteauxLooks.Layout(whole, tier) };
            foreach (CoteauxProp prop in plan.Layout)
            {
                if (prop.Obstacle == null) continue;
                List<CoteauxProp> list;
                if (!plan.ByObstacle.TryGetValue(prop.Obstacle, out list)) plan.ByObstacle[prop.Obstacle] = list = new List<CoteauxProp>();
                list.Add(prop);
            }
            CoteauxPlans[whole] = plan;
            return plan;
        }

        /// <summary>
        /// Pose la pièce <paramref name="prop"/> sous <paramref name="parent"/> (ou à la racine de la scène) : une copie du modèle mise à
        /// la taille de la pièce d'après ses bornes réelles (quelle que soit l'échelle d'import ; échelle avant le lacet : pas de
        /// cisaillement), tournée, son centre sur celui de la pièce, son pied au sol le plus bas sous elle (<paramref name="height"/> :
        /// hauteur du sol affiché ; centre et deux bouts du grand côté) moins son enfoncement. Les bornes du modèle sont mesurées une
        /// seule fois, sur sa première copie (hors de toute racine : sur ses rendus visibles), et gardées (<see cref="CoteauxShapes"/>) ;
        /// les copies suivantes sont posées par le calcul, sans relire leurs rendus ni chercher de collision. Null si le modèle manque.
        /// </summary>
        internal static GameObject CoteauxPose(Transform parent, CoteauxProp prop, System.Func<float, float, float> height)
        {
            GameObject model = CoteauxModel(prop.Model);
            if (model == null) return null;
            var look = new GameObject(prop.Id + " (" + model.name + ")");
            var pose = new GameObject("pose");
            pose.transform.SetParent(look.transform, false);
            Object.Instantiate(model, pose.transform, false);
            CoteauxShape shape;
            if (!CoteauxShapes.TryGetValue(prop.Model, out shape))
            {
                Bounds b;
                shape.Known = StyleLook.VisibleBounds(look, out b) && b.size.x > 0.01f && b.size.y > 0.01f && b.size.z > 0.01f;
                shape.Size = b.size;
                shape.Center = b.center;
                shape.Foot = b.min.y;
                shape.Colliders = look.GetComponentsInChildren<Collider>(true).Length > 0;
                CoteauxShapes[prop.Model] = shape;
            }
            if (shape.Colliders)
                foreach (Collider c in look.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            float x = (float)prop.X, z = (float)prop.Z, ground = 0f;
            if (height != null)
            {
                (double ax, double az) = CoteauxLooks.AxisOf(prop.Yaw);
                float hx = (float)(ax * prop.Along / 2), hz = (float)(az * prop.Along / 2);
                ground = Mathf.Min(height(x, z), Mathf.Min(height(x - hx, z - hz), height(x + hx, z + hz)));
            }
            Quaternion turn = Quaternion.Euler(0f, (float)prop.Yaw, 0f);
            Vector3 scale = Vector3.one, center = Vector3.zero;
            float foot = 0f;
            if (shape.Known)
            {
                scale = new Vector3((float)prop.Along / shape.Size.x, (float)prop.Height / shape.Size.y, (float)prop.Across / shape.Size.z);
                center = new Vector3(shape.Center.x * scale.x, 0f, shape.Center.z * scale.z);
                foot = shape.Foot * scale.y;
            }
            pose.transform.localScale = scale;
            if (parent != null) look.transform.SetParent(parent, false);
            look.transform.rotation = turn;
            look.transform.position = new Vector3(x, ground - (float)prop.Sink - foot, z) - turn * center;
            return look;
        }

        /// <summary>La fenêtre peinte de la zone, pour les règles ; null sans fenêtre (tout est à la zone).</summary>
        private (double, double, double, double)? CoteauxWindow()
        {
            Rect window = Covered;
            if (window.width <= 0f || window.height <= 0f) return null;
            return (window.x, window.y, window.x + window.width, window.y + window.height);
        }

        /// <summary>Pose une pièce dans le décor de la zone, sur son sol ; les grandes sont des occulteurs, les petites ne font pas d'ombre sur une machine modeste.</summary>
        private GameObject CoteauxPlace(CoteauxProp prop)
        {
            System.Func<float, float, float> height = null;
            if (StyleWorld.HasRelief) height = StyleWorld.StandHeight;
            GameObject look = CoteauxPose(_root.transform, prop, height);
            if (look == null) return null;
            if (CoteauxLooks.Occludes(prop)) AddModelOccluders(look);
            else SmallCasters(look);
            return look;
        }

        /// <summary>
        /// Dessine l'obstacle <paramref name="o"/> s'il porte une pièce du kit dont le modèle est là ; faux sinon (l'habit d'avant le
        /// dessine). Le château, le pressoir, le chai et la bergerie gardent leur lanterne de porte, du côté de leur porte.
        /// </summary>
        private bool CoteauxObstacle(SpaceObstacle o, List<Vector3> points)
        {
            if (_envers || _cave || _treeMap == null) return false;
            CoteauxPiece piece = CoteauxLooks.PieceFor(o.Id);
            if (piece == CoteauxPiece.None || !CoteauxReady(piece)) return false;
            CoteauxPlan plan = CoteauxPlanOf(_treeMap.Whole);
            List<CoteauxProp> props;
            if (plan == null || !plan.ByObstacle.TryGetValue(o.Id, out props)) return false;
            (double, double, double, double)? window = CoteauxWindow();
            bool lantern = piece == CoteauxPiece.Chateau || piece == CoteauxPiece.Press || piece == CoteauxPiece.Cellar || piece == CoteauxPiece.Sheepfold;
            foreach (CoteauxProp prop in props)
            {
                // Les pièces hors de la fenêtre de la zone sont celles des cases : ni double, ni manque.
                if (window.HasValue && !CoteauxLooks.Inside(prop, window.Value)) continue;
                CoteauxPlace(prop);
                if (lantern)
                    DoorLantern(TownRules.BuildingFor(o.Id), o.Id, points.Min(p => p.x), points.Min(p => p.z), points.Max(p => p.x), points.Max(p => p.z),
                        CoteauxLooks.DoorSide(prop));
            }
            _draped = true;   // chaque pièce est posée sur son sol : pas de relèvement d'ensemble (Obstacle)
            return true;
        }

        /// <summary>
        /// Après les obstacles de la session : les pièces sous la fenêtre peinte qui ne viennent pas d'un obstacle de la session (cuves,
        /// charrettes, moutons, chèvres, et pièces des obstacles de l'aire entière qui ne touchent pas la fenêtre sans marge : les cases
        /// ne les posent pas).
        /// </summary>
        private void CoteauxDecor(CombatSpace space, AdventureMap map)
        {
            if (_envers || _cave || map == null) return;
            IReadOnlyList<CoteauxProp> layout = CoteauxLayout(map.Whole);
            if (layout.Count == 0) return;
            foreach (CoteauxProp prop in CoteauxLooks.Beyond(layout, space.Obstacles, CoteauxWindow()))
                if (CoteauxReady(prop.Piece)) CoteauxPlace(prop);
        }

        /// <summary>
        /// L'autel de l'Aube de l'Envers prend le modèle du kit, son soleil levant tourné vers la place dégagée la plus proche, qui est
        /// son point sûr (<see cref="CoteauxLooks.AltarFor"/>) ; faux sans le modèle : l'habit d'avant (ancien modèle de l'Envers, sinon un bloc clair).
        /// </summary>
        private bool CoteauxAltar(SpaceObstacle o, float x0, float z0, float x1, float z1)
        {
            if (!CoteauxReady(CoteauxPiece.Altar) || !(x1 > x0) || !(z1 > z0)) return false;
            IReadOnlyList<(double X, double Z)> places = _treeMap == null ? null : _treeMap.Whole.ReliefClearings;
            return CoteauxPlace(CoteauxLooks.AltarFor(o.Id, x0, z0, x1, z1, places)) != null;
        }
    }
}
