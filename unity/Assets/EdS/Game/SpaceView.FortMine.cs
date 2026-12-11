using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Space;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.15.6 (décision de Damien du 10 décembre 2026 : « modèles Tripo… de la mine, du fort, des terres corrompues, des passages ») : la
    /// mine en surface, le fort des bandits, les terres corrompues et les passages des Vallons prennent les modèles de leur kit
    /// (<c>Resources/FortMine</c>, <see cref="FortMineLooks.Models"/>) : treuil, maisons de mineur, chapelle, rails et wagonnets, donjon,
    /// tours d'angle, tentes, cage, tour de guet, pierres levées, éclats, failles, arche du col, refuge, pont des Murmures, poste de péage.
    /// Les pièces de l'aire entière (<see cref="FortMineLooks.Layout"/>, règles pures testées, calculées une fois par aire) sont posées par
    /// <see cref="FortMinePose"/> (taille de la pièce d'après les bornes réelles du modèle, mesurées une fois ; échelle avant le lacet),
    /// chacune sur son sol. La zone pose celles dont le centre est sous sa fenêtre (<see cref="Covered"/>) : avec leur obstacle s'il est
    /// dans la session (<see cref="FortMineObstacle"/>), sinon d'après l'aire entière (<see cref="FortMineDecor"/>) ; les cases posent les
    /// autres (<see cref="CellStreamView"/>). Repli : s'il manque un modèle d'une pièce (<see cref="FortMineReady"/>), tout ce qui la
    /// porte garde l'habit d'avant (bâtiment du catalogue, rocher, palissade de rondins) et son décor sans obstacle n'est pas posé. Jamais
    /// dans l'Envers ni dans un dessous. Affichage seulement.
    /// </summary>
    public sealed partial class SpaceView
    {
        private static readonly Dictionary<FortMinePiece, bool> FortMinePieces = new Dictionary<FortMinePiece, bool>();
        private static AdventureMap _fortMineMap;
        private static DeviceTier _fortMineTier;
        private static IReadOnlyList<FortMineProp> _fortMineLayout;
        private static Dictionary<string, List<FortMineProp>> _fortMineByObstacle;
        private static IReadOnlyCollection<string> _fortMinePillars;

        /// <summary>Bornes d'un modèle du kit tel qu'il est importé (taille, centre, pied) et présence de collisions, mesurées une fois.</summary>
        private struct FortMineShape
        {
            public Vector3 Size, Center;
            public float Foot;
            public bool Colliders, Known;
        }

        private static readonly Dictionary<string, FortMineShape> FortMineShapes = new Dictionary<string, FortMineShape>();

        /// <summary>Le modèle <paramref name="name"/> du kit, ou null (cherché une seule fois ; cache vidé par <see cref="ForgetZoneModels"/>).</summary>
        internal static GameObject FortMineModel(string name) => CryptModel(FortMineLooks.Folder, name);

        /// <summary>
        /// Avec les modèles des dessous (<see cref="ForgetZoneModels"/>) : oublie ce que le kit garde d'une zone à l'autre (pièces prêtes,
        /// bornes mesurées, mise en place de l'aire), pour ne retenir ni modèle ni carte.
        /// </summary>
        private static void ForgetFortMine()
        {
            FortMinePieces.Clear();
            FortMineShapes.Clear();
            _fortMineMap = null;
            _fortMineLayout = null;
            _fortMineByObstacle = null;
            _fortMinePillars = null;
        }

        /// <summary>
        /// Bornes du modèle <paramref name="name"/>, mesurées une seule fois sur une copie posée hors de toute racine (sur ses rendus
        /// visibles) puis détruite. Relecture indépendante de la PR #357 : un modèle sans bornes mesurables (aucun rendu, taille nulle)
        /// ne peut pas être mis à la taille de sa pièce : il n'est pas posé à son échelle d'import ; sa pièce n'est pas prête
        /// (<see cref="FortMineReady"/>), tout ce qui la porte garde l'habit d'avant, et un avertissement le dit une fois par modèle.
        /// </summary>
        private static FortMineShape FortMineShapeOf(string name)
        {
            FortMineShape shape;
            if (FortMineShapes.TryGetValue(name, out shape)) return shape;
            GameObject model = FortMineModel(name);
            if (model != null)
            {
                GameObject probe = Object.Instantiate(model);
                Bounds b;
                shape.Known = StyleLook.VisibleBounds(probe, out b) && b.size.x > 0.01f && b.size.y > 0.01f && b.size.z > 0.01f;
                shape.Size = b.size;
                shape.Center = b.center;
                shape.Foot = b.min.y;
                shape.Colliders = probe.GetComponentsInChildren<Collider>(true).Length > 0;
                Object.Destroy(probe);
                if (!shape.Known) Debug.LogWarning("Modèle « " + name + " » du kit de la mine et du fort sans bornes mesurables : habit d'avant gardé.");
            }
            FortMineShapes[name] = shape;
            return shape;
        }

        /// <summary>
        /// Tous les modèles de la pièce sont-ils chargés, avec leurs matières et des bornes mesurables ? Sinon ce qui la porte garde l'habit
        /// d'avant.
        /// </summary>
        internal static bool FortMineReady(FortMinePiece piece)
        {
            bool ready;
            if (FortMinePieces.TryGetValue(piece, out ready)) return ready;
            IReadOnlyList<string> models = FortMineLooks.ModelsOf(piece);
            ready = models.Count > 0;
            for (int i = 0; i < models.Count; i++) ready &= FortMineModel(models[i]) != null && FortMineShapeOf(models[i]).Known;
            FortMinePieces[piece] = ready;
            return ready;
        }

        /// <summary>
        /// Les pièces du kit de l'aire entière <paramref name="whole"/> pour cette machine, calculées une fois par aire (la zone et les cases
        /// lisent la même liste : mêmes pièces des deux côtés de la fenêtre). Vide sans aire ou dans l'Envers.
        /// </summary>
        internal static IReadOnlyList<FortMineProp> FortMineLayout(AdventureMap whole)
        {
            if (whole == null) return System.Array.Empty<FortMineProp>();
            DeviceTier tier = DeviceQuality.Tier;
            if (_fortMineLayout == null || !ReferenceEquals(_fortMineMap, whole) || _fortMineTier != tier)
            {
                _fortMineLayout = FortMineLooks.Layout(whole, tier);
                _fortMineByObstacle = new Dictionary<string, List<FortMineProp>>();
                foreach (FortMineProp prop in _fortMineLayout)
                {
                    if (prop.Obstacle == null) continue;
                    List<FortMineProp> list;
                    if (!_fortMineByObstacle.TryGetValue(prop.Obstacle, out list)) _fortMineByObstacle[prop.Obstacle] = list = new List<FortMineProp>();
                    list.Add(prop);
                }
                _fortMinePillars = FortMineLooks.ArchPillars(whole.Obstacles.Select(o => o.Id));
                _fortMineMap = whole;
                _fortMineTier = tier;
            }
            return _fortMineLayout;
        }

        /// <summary>
        /// Pose la pièce <paramref name="prop"/> sous <paramref name="parent"/> (ou à la racine de la scène) : une copie du modèle mise à
        /// la taille de la pièce d'après ses bornes réelles (quelle que soit l'échelle d'import ; échelle avant le lacet : pas de
        /// cisaillement), tournée, son centre sur celui de la pièce, son pied au sol le plus bas sous elle (<paramref name="height"/> :
        /// hauteur du sol affiché, aux points de <see cref="FortMineLooks.GroundSpots"/>) moins son enfoncement. Les bornes du modèle sont
        /// mesurées une seule fois (<see cref="FortMineShapeOf"/>) ; toutes les copies sont posées par le calcul, sans relire leurs rendus
        /// ni chercher de collision (un modèle sans collision n'en a jamais). Null si le modèle manque ou n'a pas de bornes mesurables.
        /// </summary>
        internal static GameObject FortMinePose(Transform parent, FortMineProp prop, System.Func<float, float, float> height)
        {
            GameObject model = FortMineModel(prop.Model);
            if (model == null) return null;
            FortMineShape shape = FortMineShapeOf(prop.Model);
            if (!shape.Known) return null;   // jamais posé à l'échelle d'import : la pièce n'est pas prête, l'habit d'avant reste
            var look = new GameObject(prop.Id + " (" + model.name + ")");
            var pose = new GameObject("pose");
            pose.transform.SetParent(look.transform, false);
            Object.Instantiate(model, pose.transform, false);
            if (shape.Colliders)
                foreach (Collider c in look.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            float x = (float)prop.X, z = (float)prop.Z, ground = 0f;
            if (height != null)
            {
                var spots = FortMineLooks.GroundSpots(prop);
                ground = Mathf.Min(height((float)spots.A.X, (float)spots.A.Z), Mathf.Min(height((float)spots.B.X, (float)spots.B.Z), height((float)spots.C.X, (float)spots.C.Z)));
            }
            Quaternion turn = Quaternion.Euler(0f, (float)prop.Yaw, 0f);
            Vector3 scale = new Vector3((float)prop.Width / shape.Size.x, (float)prop.Height / shape.Size.y, (float)prop.Depth / shape.Size.z);
            Vector3 center = new Vector3(shape.Center.x * scale.x, 0f, shape.Center.z * scale.z);
            float foot = shape.Foot * scale.y;
            pose.transform.localScale = scale;
            if (parent != null) look.transform.SetParent(parent, false);
            look.transform.rotation = turn;
            look.transform.position = new Vector3(x, ground - (float)prop.Sink - foot, z) - turn * center;
            return look;
        }

        /// <summary>La fenêtre peinte de la zone, pour les règles ; null sans fenêtre (tout est à la zone).</summary>
        private (double, double, double, double)? FortMineWindow()
        {
            Rect window = Covered;
            if (window.width <= 0f || window.height <= 0f) return null;
            return (window.x, window.y, window.x + window.width, window.y + window.height);
        }

        /// <summary>Pose une pièce dans le décor de la zone, sur son sol ; les grandes sont des occulteurs, les petites ne font pas d'ombre sur une machine modeste.</summary>
        private GameObject FortMinePlace(FortMineProp prop)
        {
            System.Func<float, float, float> height = null;
            if (StyleWorld.HasRelief) height = StyleWorld.StandHeight;
            GameObject look = FortMinePose(_root.transform, prop, height);
            if (look == null) return null;
            if (FortMineLooks.Occludes(prop)) AddModelOccluders(look);
            else SmallCasters(look);
            return look;
        }

        /// <summary>
        /// Dessine l'obstacle <paramref name="o"/> s'il porte une pièce du kit qui remplace son habit (<see cref="FortMineLooks.Replaces"/>)
        /// et dont les modèles sont là ; faux sinon (l'habit d'avant le dessine : une faille garde son creux, une culée son rocher). Un
        /// pilier de l'arche ne dessine rien : l'arche, posée à part (<see cref="FortMineDecor"/>), le couvre. Une maison garde sa lanterne
        /// de porte, du côté de sa porte.
        /// </summary>
        private bool FortMineObstacle(SpaceObstacle o, List<Vector3> points)
        {
            if (_envers || _cave || _treeMap == null) return false;
            FortMinePiece piece = FortMineLooks.PieceFor(o.Id);
            if (!FortMineLooks.Replaces(piece) || !FortMineReady(piece)) return false;
            FortMineLayout(_treeMap.Whole);
            // Un pilier de l'arche ne s'efface que si une arche du plan le couvre ; isolé, ou au milieu de trois, il garde son rocher.
            if (piece == FortMinePiece.Arch) return _fortMinePillars != null && _fortMinePillars.Contains(o.Id);
            _draped = true;   // chaque pièce est posée sur son sol : pas de relèvement d'ensemble (Obstacle)
            List<FortMineProp> props;
            if (_fortMineByObstacle == null || !_fortMineByObstacle.TryGetValue(o.Id, out props)) return true;
            (double, double, double, double)? window = FortMineWindow();
            foreach (FortMineProp prop in props)
            {
                // Les pièces hors de la fenêtre de la zone sont celles des cases : ni double, ni manque.
                if (window.HasValue && !FortMineLooks.Inside(prop, window.Value)) continue;
                FortMinePlace(prop);
                if (FortMineLooks.House(piece))
                    DoorLantern(TownRules.BuildingFor(o.Id), o.Id, points.Min(p => p.x), points.Min(p => p.z), points.Max(p => p.x), points.Max(p => p.z),
                        FortMineLooks.FacingOf(prop.Yaw));
            }
            return true;
        }

        /// <summary>
        /// Après les obstacles de la session : les pièces sous la fenêtre peinte qui ne viennent pas d'un obstacle de la session (rails,
        /// wagonnets, tronçons de faille, arche, pont, et pièces des obstacles de l'aire entière qui ne touchent pas la fenêtre sans marge :
        /// les cases ne les posent pas).
        /// </summary>
        private void FortMineDecor(CombatSpace space, AdventureMap map)
        {
            if (_envers || _cave || map == null) return;
            IReadOnlyList<FortMineProp> layout = FortMineLayout(map.Whole);
            foreach (FortMineProp prop in FortMineLooks.Beyond(layout, space.Obstacles, FortMineWindow()))
                if (FortMineReady(prop.Piece)) FortMinePlace(prop);
        }
    }
}
