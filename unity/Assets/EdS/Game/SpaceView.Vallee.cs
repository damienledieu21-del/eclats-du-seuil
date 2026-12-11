using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Space;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.15.4 (décision de Damien du 10 décembre 2026 : « modèles Tripo… de la vallée, de la forêt ») : la vallée, la cascade et la forêt
    /// des Loups prennent les modèles de leur kit (<c>Resources/Vallee</c>, <see cref="ValleyLooks.Models"/>) : falaises en pans de roche,
    /// cabane du pêcheur, pont suspendu, tanière de la meute, cabane du bûcheron, pierres du cercle des druides, souches et troncs couchés.
    /// Les pièces de l'aire entière (<see cref="ValleyLooks.Layout"/>, règles pures testées, calculées une fois par aire) sont posées par
    /// <see cref="ValleyPose"/> (taille de la pièce d'après les bornes réelles du modèle, échelle avant le lacet), chacune sur son sol. La
    /// zone pose celles dont le centre est sous sa fenêtre (<see cref="Covered"/>) : avec leur obstacle s'il est dans la session
    /// (<see cref="ValleyObstacle"/>), sinon d'après l'aire entière (<see cref="ValleyDecor"/>) ; les cases posent les autres
    /// (<see cref="CellStreamView"/>). Repli : s'il manque un modèle d'une pièce (<see cref="ValleyReady"/>), tout ce qui la porte garde
    /// l'habit d'avant (paroi de rochers, maison du catalogue, rocher) et le décor sans obstacle n'est pas posé. Jamais dans l'Envers ni dans
    /// un dessous. Affichage seulement.
    /// </summary>
    public sealed partial class SpaceView
    {
        private static readonly Dictionary<ValleyPiece, bool> ValleyPieces = new Dictionary<ValleyPiece, bool>();
        private static AdventureMap _valleyMap;
        private static DeviceTier _valleyTier;
        private static IReadOnlyList<ValleyProp> _valleyLayout;
        private static Dictionary<string, List<ValleyProp>> _valleyByObstacle;

        /// <summary>Le modèle <paramref name="name"/> du kit de la vallée et de la forêt, ou null (cherché une seule fois).</summary>
        internal static GameObject ValleyModel(string name) => CryptModel(ValleyLooks.Folder, name);

        /// <summary>Tous les modèles de la pièce sont-ils chargés, avec leurs matières ? Sinon ce qui la porte garde l'habit d'avant.</summary>
        internal static bool ValleyReady(ValleyPiece piece)
        {
            bool ready;
            if (ValleyPieces.TryGetValue(piece, out ready)) return ready;
            IReadOnlyList<string> models = ValleyLooks.ModelsOf(piece);
            ready = models.Count > 0;
            for (int i = 0; i < models.Count; i++) ready &= ValleyModel(models[i]) != null;
            ValleyPieces[piece] = ready;
            return ready;
        }

        /// <summary>
        /// Les pièces du kit de l'aire entière <paramref name="whole"/> pour cette machine, calculées une fois par aire (la zone et les cases
        /// lisent la même liste : mêmes pièces des deux côtés de la fenêtre). Vide sans aire ou dans l'Envers.
        /// </summary>
        internal static IReadOnlyList<ValleyProp> ValleyLayout(AdventureMap whole)
        {
            if (whole == null) return System.Array.Empty<ValleyProp>();
            DeviceTier tier = DeviceQuality.Tier;
            if (_valleyLayout == null || !ReferenceEquals(_valleyMap, whole) || _valleyTier != tier)
            {
                _valleyLayout = ValleyLooks.Layout(whole, tier);
                _valleyByObstacle = new Dictionary<string, List<ValleyProp>>();
                foreach (ValleyProp prop in _valleyLayout)
                {
                    if (prop.Obstacle == null) continue;
                    List<ValleyProp> list;
                    if (!_valleyByObstacle.TryGetValue(prop.Obstacle, out list)) _valleyByObstacle[prop.Obstacle] = list = new List<ValleyProp>();
                    list.Add(prop);
                }
                _valleyMap = whole;
                _valleyTier = tier;
            }
            return _valleyLayout;
        }

        /// <summary>
        /// Pose la pièce <paramref name="prop"/> sous <paramref name="parent"/> (actif, ou null pour la racine de la scène : les bornes se
        /// mesurent sur les rendus visibles) : une copie du modèle mise à la taille de la pièce d'après ses bornes réelles (quelle que soit
        /// l'échelle d'import ; échelle avant le lacet : pas de cisaillement), tournée, son centre sur celui de la pièce, son pied au sol le
        /// plus bas sous elle (<paramref name="height"/> : hauteur du sol affiché ; centre et deux bouts du grand côté) moins son
        /// enfoncement. Sans collision. Null si le modèle manque.
        /// </summary>
        internal static GameObject ValleyPose(Transform parent, ValleyProp prop, System.Func<float, float, float> height)
        {
            GameObject model = ValleyModel(prop.Model);
            if (model == null) return null;
            var look = new GameObject(prop.Id + " (" + model.name + ")");
            var pose = new GameObject("pose");
            pose.transform.SetParent(look.transform, false);
            Object.Instantiate(model, pose.transform, false);
            foreach (Collider c in look.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            look.transform.SetParent(parent, false);
            Bounds b;
            if (StyleLook.VisibleBounds(look, out b) && b.size.x > 0.01f && b.size.y > 0.01f && b.size.z > 0.01f)
                pose.transform.localScale = new Vector3((float)prop.Along / b.size.x, (float)prop.Height / b.size.y, (float)prop.Across / b.size.z);
            look.transform.localRotation = Quaternion.Euler(0f, (float)prop.Yaw, 0f);
            float x = (float)prop.X, z = (float)prop.Z, ground = 0f;
            if (height != null)
            {
                (double ax, double az) = ValleyLooks.AxisOf(prop.Yaw);
                float hx = (float)(ax * prop.Along / 2), hz = (float)(az * prop.Along / 2);
                ground = Mathf.Min(height(x, z), Mathf.Min(height(x - hx, z - hz), height(x + hx, z + hz)));
            }
            if (StyleLook.VisibleBounds(look, out b))
                look.transform.position += new Vector3(x - b.center.x, ground - (float)prop.Sink - b.min.y, z - b.center.z);
            return look;
        }

        /// <summary>La fenêtre peinte de la zone, pour les règles ; null sans fenêtre (tout est à la zone).</summary>
        private (double, double, double, double)? ValleyWindow()
        {
            Rect window = Covered;
            if (window.width <= 0f || window.height <= 0f) return null;
            return (window.x, window.y, window.x + window.width, window.y + window.height);
        }

        /// <summary>Pose une pièce dans le décor de la zone, sur son sol ; les grandes sont des occulteurs, les petites ne font pas d'ombre sur une machine modeste.</summary>
        private GameObject ValleyPlace(ValleyProp prop)
        {
            System.Func<float, float, float> height = null;
            if (StyleWorld.HasRelief) height = StyleWorld.StandHeight;
            GameObject look = ValleyPose(_root.transform, prop, height);
            if (look == null) return null;
            if (ValleyLooks.Occludes(prop)) AddModelOccluders(look);
            else SmallCasters(look);
            return look;
        }

        /// <summary>
        /// Dessine l'obstacle <paramref name="o"/> s'il porte une pièce du kit dont les modèles sont là ; faux sinon (l'habit d'avant le
        /// dessine). Le pont suspendu n'est pas un obstacle à habiller : fermé, son passage reste de l'eau (<see cref="ValleyDecor"/> pose
        /// le pont quand il est ouvert). Une cabane garde sa lanterne de porte, du côté de sa porte.
        /// </summary>
        private bool ValleyObstacle(SpaceObstacle o, List<Vector3> points)
        {
            if (_envers || _cave || _treeMap == null) return false;
            ValleyPiece piece = ValleyLooks.PieceFor(o.Id);
            if (piece == ValleyPiece.None || piece == ValleyPiece.Bridge || !ValleyReady(piece)) return false;
            ValleyLayout(_treeMap.Whole);
            List<ValleyProp> props;
            if (_valleyByObstacle == null || !_valleyByObstacle.TryGetValue(o.Id, out props)) return false;
            (double, double, double, double)? window = ValleyWindow();
            foreach (ValleyProp prop in props)
            {
                // Les pièces hors de la fenêtre de la zone sont celles des cases : ni double, ni manque.
                if (window.HasValue && !ValleyLooks.Inside(prop, window.Value)) continue;
                ValleyPlace(prop);
                if (piece == ValleyPiece.FisherHut || piece == ValleyPiece.WoodcutterHut)
                    DoorLantern(TownRules.BuildingFor(o.Id), o.Id, points.Min(p => p.x), points.Min(p => p.z), points.Max(p => p.x), points.Max(p => p.z),
                        ValleyLooks.FacingOf(prop.Yaw));
            }
            _draped = true;   // chaque pièce est posée sur son sol : pas de relèvement d'ensemble (Obstacle)
            return true;
        }

        /// <summary>
        /// Les passages de pont suspendu ouverts de cette vue (<see cref="ValleyLooks.OpenPassages"/>), si le modèle du pont est là : leur
        /// lit est creusé comme celui de la rivière (<see cref="Rivers"/>) et le pont y est posé. Vide dans l'Envers ou sans le modèle (le
        /// passage reste alors la bande de terre d'avant).
        /// </summary>
        private static IReadOnlyList<SpaceObstacle> ValleyPassages(CombatSpace space, AdventureMap map)
        {
            if (space == null || map == null || map.Whole.Envers || map.Indoor || map.Underground || !ValleyReady(ValleyPiece.Bridge))
                return System.Array.Empty<SpaceObstacle>();
            return ValleyLooks.OpenPassages(map.Whole.Obstacles, space.Obstacles,
                (Raw(space.Min.X.Raw), Raw(space.Min.Z.Raw), Raw(space.Max.X.Raw), Raw(space.Max.Z.Raw)));
        }

        /// <summary>
        /// Après les obstacles de la session : les pièces sous la fenêtre peinte qui ne viennent pas d'un obstacle de la session (souches et
        /// troncs couchés, et pièces des obstacles de l'aire entière qui ne touchent pas la fenêtre sans marge : les cases ne les posent pas),
        /// puis le pont suspendu des passages ouverts (<see cref="ValleyPassages"/>), ses planches au niveau des berges au-dessus de l'eau,
        /// et la chute d'eau de la cascade (<see cref="FallPose"/>).
        /// </summary>
        private void ValleyDecor(CombatSpace space, AdventureMap map)
        {
            if (_envers || _cave || map == null) return;
            IReadOnlyList<ValleyProp> layout = ValleyLayout(map.Whole);
            foreach (ValleyProp prop in ValleyLooks.Beyond(layout, space.Obstacles, ValleyWindow()))
                if (ValleyReady(prop.Piece)) ValleyPlace(prop);
            // Pont suspendu des passages ouverts : l'eau coule dessous, dans son lit creusé (Rivers), et l'on marche sur ses planches.
            foreach (SpaceObstacle passage in ValleyPassages(space, map))
            {
                List<Vector3> points = passage.Points.Select(p => new Vector3(Raw(p.X.Raw), 0f, Raw(p.Z.Raw))).ToList();
                if (_rivers.Count > 0) WaterSurface(passage.Id + " (sous le pont suspendu)", points, _water);
                ValleyPlace(ValleyLooks.BridgeFor(passage.Id, points.Select(p => ((double)p.x, (double)p.z)).ToList()));
            }
            // Chute d'eau de la cascade, si son pied est sous la fenêtre de la zone (la case de son pied la pose sinon).
            (double, double, double, double)? window = ValleyWindow();
            System.Func<float, float, float> height = null;
            if (StyleWorld.HasRelief) height = StyleWorld.GroundHeight;
            foreach (Waterfall fall in ValleyFalls(map.Whole))
                if (!window.HasValue || WaterfallLooks.Inside(fall, window.Value)) FallPose(_root.transform, fall, height);
        }
    }
}
