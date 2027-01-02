using System.Collections.Generic;
using System.Threading.Tasks;
using EdS.Domain.Space;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.28.0 : l'enveloppe d'un dessous (<see cref="DungeonShell"/>) posée dans le décor : un objet par carré de 12 m, plus un par pilier mince. Elle remplace la
    /// boîte de la V2.46 (sol, quatre murs), les parois et les piliers des kits, et les voûtes posées sur les passages maçonnés ; les objets, les portes et
    /// l'eau restent ceux des kits. Calculée sur un fil de calcul, posée par morceaux.
    /// </summary>
    public sealed partial class SpaceView
    {
        private DungeonShell _shell;
        private DungeonStyle _shellStyle;

        /// <summary>Le vide du dessous affiché, pour la caméra (<see cref="CameraRig.Room"/>) ; null ailleurs, ou avec l'ancienne boîte.</summary>
        public DungeonRoom CameraRoom => _shell?.Room;

        /// <summary>Calcule et pose l'enveloppe ; sans elle (thème inconnu, shader absent, calcul en échec), <see cref="_shell"/> reste null et l'ancienne boîte est construite.</summary>
        private IEnumerable<bool> Shell(CombatSpace space, AdventureMap map)
        {
            DungeonPlan plan = DungeonSkin.On ? DungeonPlan.Of(space, map) : null;
            if (plan == null) yield break;
            _shellStyle = DungeonStyle.Of(plan.Theme);
            if (!Concealed) StyleWorld.SetCaveTone(_shellStyle);
            Task<DungeonSkin.Made> job = DungeonSkin.Prepare(plan);
            while (!job.IsCompleted && !_finishing)
            {
                FrameProbe.Wait("enveloppe du dessous");
                yield return false;
            }
            DungeonSkin.Made made = null;
            try { made = job.Result; }   // fin forcée : attendue ici
            catch (System.AggregateException e) { Debug.LogException(e.GetBaseException()); }
            if (made == null) yield break;
            FrameProbe.Lap("zone : enveloppe, calcul");
            yield return true;
            foreach ((DungeonPicture picture, byte[] pixels) in made.Pictures)
            {
                DungeonSkin.Upload(picture, pixels);
                FrameProbe.Lap("zone : enveloppe, image");
                yield return true;
            }
            Material material = DungeonSkin.MaterialOf(_shellStyle);
            if (material == null) yield break;
            _shell = made.Shell;
            Own(material);
            var slice = System.Diagnostics.Stopwatch.StartNew();
            foreach (DungeonSkin.Piece piece in made.Pieces)
            {
                if (slice.Elapsed.TotalMilliseconds >= SliceMs)
                {
                    FrameProbe.Lap("zone : enveloppe (morceau)");
                    yield return true;
                    slice.Restart();
                }
                Mesh mesh = DungeonSkin.MeshOf(piece);
                _meshes.Add(mesh);
                var go = new GameObject(piece.Source.Name) { layer = DungeonSkin.Layer };
                go.transform.SetParent(_root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                // La voûte ferme la salle : elle porterait son ombre sur tout. Ses ombres sont cuites.
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                // Un pilier mince s'efface quand il cache le héros ; un mur, jamais : la caméra ne passe pas derrière lui.
                if (piece.Source.Obstacle != null) AddModelOccluders(go);
            }
            // Les objets hauts arrêtent aussi la caméra (un éclat géant, un ossuaire, une épave).
            foreach (DungeonBox b in plan.Boxes)
            {
                if (b.Kind != DungeonSolid.Prop) continue;
                CameraBox? box = CameraRules.FootprintBox(new[] { (b.X0, b.Z0), (b.X1, b.Z0), (b.X1, b.Z1), (b.X0, b.Z1) }, DungeonPlan.HeightOf(b.Id));
                if (box.HasValue) _cameraBoxes.Add(box.Value);
            }
            FrameProbe.Lap("zone : enveloppe");
            yield return true;
        }
    }
}
