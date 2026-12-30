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
            if (!ready)
                for (int i = 0; i < models.Count; i++)
                    if (ValleyModel(models[i]) == null) ValleyMissing(piece, models[i]);   // V3.15.8 : dit pourquoi, une fois par modèle
            ValleyPieces[piece] = ready;
            return ready;
        }

        /// <summary>Modèles déjà signalés (un avertissement par modèle) et obstacles déjà signalés en repli (une ligne par obstacle).</summary>
        private static readonly HashSet<string> ValleyWarned = new HashSet<string>();
        private static readonly HashSet<string> ValleyFallbacks = new HashSet<string>();

        /// <summary>
        /// V3.15.8 (essai du 11 décembre 2026 : la falaise de la cascade restait pâle sans qu'on sache si le kit s'était retiré) : dit, une seule
        /// fois par modèle, pourquoi un modèle du kit manque : introuvable dans <c>Resources/Vallee</c> (<c>Resources.Load</c> nul) ; chargé
        /// mais rejeté par <see cref="Dressed"/> (aucune matière texturée), c'est <c>Dressed</c> qui avertit déjà. « Une seule fois » vaut par
        /// zone chargée : <see cref="ForgetValley"/> vide les ensembles à chaque changement de zone.
        /// </summary>
        private static void ValleyMissing(ValleyPiece piece, string model)
        {
            if (!ValleyWarned.Add(model)) return;
            // Chargé mais rejeté par Dressed : Dressed a déjà averti (« sans texture »), pas de second avertissement.
            if (Resources.Load<GameObject>(ValleyLooks.Folder + model) != null) return;
            Debug.LogWarning("Kit de la vallée : le modèle « " + model + " » (pièce " + piece + ") est introuvable dans Resources/" + ValleyLooks.Folder + " : l'ancien habit le remplace.");
        }

        /// <summary>
        /// V3.15.8 : une ligne d'information, une seule fois par obstacle (et par zone chargée : <see cref="ForgetValley"/> vide l'ensemble), quand ce que porte <paramref name="obstacle"/> retombe sur l'ancien
        /// habit faute des modèles du kit (<paramref name="where"/> : la zone ou une case).
        /// </summary>
        internal static void ValleyFallback(string obstacle, string where)
        {
            if (ValleyFallbacks.Add(obstacle)) Debug.Log("Kit de la vallée : « " + obstacle + " » garde l'ancien habit (" + where + ").");
        }

        /// <summary>V3.15.8 : change de zone : les pièces prêtes, bornes, mise en place de l'aire et avertissements du kit sont oubliés avec les modèles.</summary>
        private static void ForgetValley()
        {
            ValleyPieces.Clear();
            ValleyShapes.Clear();
            ValleyWarned.Clear();
            ValleyFallbacks.Clear();
            _valleyLayout = null;
            _valleyByObstacle = null;
            _valleyMap = null;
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

        /// <summary>Bornes d'un modèle du kit tel qu'il est importé (taille, centre, pied) et présence de collisions, mesurées une fois.</summary>
        private struct ValleyShape
        {
            public Vector3 Size, Center;
            public float Foot;
            public bool Colliders, Known;
        }

        private static readonly Dictionary<string, ValleyShape> ValleyShapes = new Dictionary<string, ValleyShape>();

        /// <summary>
        /// Pose la pièce <paramref name="prop"/> sous <paramref name="parent"/> (ou à la racine de la scène) : une copie du modèle mise à
        /// la taille de la pièce d'après ses bornes réelles (quelle que soit l'échelle d'import ; échelle avant le lacet : pas de
        /// cisaillement), tournée, son centre sur celui de la pièce, son pied au sol le plus bas sous elle (<paramref name="height"/> :
        /// hauteur du sol affiché ; centre et deux bouts du grand côté) moins son enfoncement. Relecture indépendante de la PR #355 : les
        /// bornes du modèle sont mesurées une seule fois, sur sa première copie (hors de toute racine : sur ses rendus visibles), et gardées
        /// (<see cref="ValleyShapes"/>) ; les copies suivantes sont posées par le calcul, sans relire leurs rendus ni chercher de collision
        /// (un modèle sans collision n'en a jamais). Null si le modèle manque.
        /// </summary>
        internal static GameObject ValleyPose(Transform parent, ValleyProp prop, System.Func<float, float, float> height)
        {
            GameObject model = ValleyModel(prop.Model);
            if (model == null) return null;
            var look = new GameObject(prop.Id + " (" + model.name + ")");
            var pose = new GameObject("pose");
            pose.transform.SetParent(look.transform, false);
            Object.Instantiate(model, pose.transform, false);
            ValleyShape shape;
            if (!ValleyShapes.TryGetValue(prop.Model, out shape))
            {
                Bounds b;
                shape.Known = StyleLook.VisibleBounds(look, out b) && b.size.x > 0.01f && b.size.y > 0.01f && b.size.z > 0.01f;
                shape.Size = b.size;
                shape.Center = b.center;
                shape.Foot = b.min.y;
                shape.Colliders = look.GetComponentsInChildren<Collider>(true).Length > 0;
                ValleyShapes[prop.Model] = shape;
            }
            if (shape.Colliders)
                foreach (Collider c in look.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            float x = (float)prop.X, z = (float)prop.Z, ground = 0f, slant = 0f, stretch = 1f;
            if (prop.Lean.HasValue)
            {
                // V3.29.0 : un pan d'une crête se couche sur la pente, aussi haut que possible sans qu'un bord flotte, étiré là où le terrain le couvrirait.
                (double at, double lean, double tall) = CragLooks.Pose(prop, height == null ? (System.Func<double, double, double>)null : (px, pz) => height((float)px, (float)pz));
                ground = (float)at;
                slant = (float)lean;
                stretch = (float)tall;
            }
            else if (height != null)
            {
                (double ax, double az) = ValleyLooks.AxisOf(prop.Yaw);
                float hx = (float)(ax * prop.Along / 2), hz = (float)(az * prop.Along / 2);
                ground = Mathf.Min(height(x, z), Mathf.Min(height(x - hx, z - hz), height(x + hx, z + hz)));
            }
            Quaternion turn = Quaternion.Euler(0f, (float)prop.Yaw, 0f) * Quaternion.Euler(0f, 0f, slant);
            Vector3 scale = Vector3.one, center = Vector3.zero;
            float foot = 0f;
            if (shape.Known)
            {
                scale = new Vector3((float)prop.Along / shape.Size.x, (float)prop.Height * stretch / shape.Size.y, (float)prop.Across / shape.Size.z);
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
            if (piece != ValleyPiece.None && piece != ValleyPiece.Bridge && !ValleyReady(piece)) ValleyFallback(o.Id, "zone, pièce " + piece);   // V3.15.8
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
        /// Après les obstacles de la session : les pièces sous la fenêtre peinte qui ne viennent pas d'un obstacle de la session (souches et
        /// troncs couchés, et pièces des obstacles de l'aire entière qui ne touchent pas la fenêtre sans marge : les cases ne les posent pas),
        /// puis le pont suspendu des passages ouverts (<see cref="ValleyLooks.PassageBeds"/>), ses planches au niveau des berges au-dessus de l'eau,
        /// et la chute d'eau de la cascade (<see cref="FallPose"/>).
        /// </summary>
        private void ValleyDecor(CombatSpace space, AdventureMap map)
        {
            if (_envers || _cave || map == null) return;
            IReadOnlyList<ValleyProp> layout = ValleyLayout(map.Whole);
            foreach (ValleyProp prop in ValleyLooks.Beyond(layout, space.Obstacles, ValleyWindow()))
                if (ValleyReady(prop.Piece)) ValleyPlace(prop);
            // Pont suspendu des passages ouverts : l'eau coule dessous, dans son lit creusé (Rivers), et l'on marche sur ses planches.
            foreach (var bed in ValleyLooks.PassageBeds(map, space, ValleyReady(ValleyPiece.Bridge)))
            {
                if (_rivers.Count > 0) WaterSurface(bed.Id + " (sous le pont suspendu)", bed.Points.Select(p => new Vector3((float)p.X, 0f, (float)p.Z)).ToList(), _water);
                ValleyPlace(ValleyLooks.BridgeFor(bed.Id, bed.Points));
            }
            // Chute d'eau de la cascade, si son pied est sous la fenêtre de la zone (la case de son pied la pose sinon).
            (double, double, double, double)? window = ValleyWindow();
            System.Func<float, float, float> height = null;
            if (StyleWorld.HasRelief) height = StyleWorld.GroundHeight;
            float fallWater = (float)WaterfallLooks.WaterSurface(false, _rivers.Count > 0);
            foreach (Waterfall fall in ValleyFalls(map.Whole))
                if (!window.HasValue || WaterfallLooks.Inside(fall, window.Value)) FallPose(_root.transform, fall, height, fallWater);
        }
    }
}
