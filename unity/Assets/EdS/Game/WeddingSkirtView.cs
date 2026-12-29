using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.25.7 : la jupe ivoire de Dame Brunehilde (<see cref="WeddingSkirt"/>, portable, testé) : après l'animation de chaque image, elle relit le bassin et les
    /// jambes du corps humain et reforme son maillage. Un seul maillage et ses tableaux, faits une fois ; hors champ, rien n'est calculé.
    /// </summary>
    public sealed class WeddingSkirtView : MonoBehaviour
    {
        private readonly WeddingSkirt _skirt = new WeddingSkirt();
        private readonly Vector3[] _points = new Vector3[2 * (WeddingSkirt.Sides + 1) * (WeddingSkirt.Rows + 1)];
        private readonly Vector3[] _normals = new Vector3[2 * (WeddingSkirt.Sides + 1) * (WeddingSkirt.Rows + 1)];
        private Transform _hips, _leftHip, _leftKnee, _leftFoot, _rightHip, _rightKnee, _rightFoot;
        private Mesh _mesh;
        private MeshRenderer _drawn;
        private bool _shaped;

        /// <summary>Habille le corps <paramref name="body"/> (capsule de 2 m centrée à 1 m du sol) ; null sans squelette humain : elle garde sa tenue.</summary>
        public static WeddingSkirtView Wear(GameObject body, Material material)
        {
            Animator animator = body != null ? body.GetComponentInChildren<Animator>() : null;
            if (animator == null || !animator.isHuman) return null;
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips), lh = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), lk = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg),
                lf = animator.GetBoneTransform(HumanBodyBones.LeftFoot), rh = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg), rk = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg),
                rf = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (hips == null || lh == null || lk == null || lf == null || rh == null || rk == null || rf == null) return null;
            var go = new GameObject("Noces : jupe de la mariée");
            go.transform.SetParent(body.transform, false);
            Vector3 s = body.transform.lossyScale;
            go.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, s.x), 1f / Mathf.Max(0.01f, s.y), 1f / Mathf.Max(0.01f, s.z));   // en mètres
            go.transform.localPosition = new Vector3(0f, -1f, 0f);   // à ses pieds
            WeddingSkirtView view = go.AddComponent<WeddingSkirtView>();
            view._hips = hips;
            view._leftHip = lh;
            view._leftKnee = lk;
            view._leftFoot = lf;
            view._rightHip = rh;
            view._rightKnee = rk;
            view._rightFoot = rf;
            view.Make(material);
            return view;
        }

        private void Make(Material material)
        {
            _mesh = new Mesh { name = "Jupe de la mariée" };
            _mesh.MarkDynamic();
            Shape();
            var uv = new Vector2[_points.Length];
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2((float)_skirt.Uvs[i].U, (float)_skirt.Uvs[i].V);
            _mesh.uv = uv;
            _mesh.triangles = _skirt.Triangles;
            _mesh.bounds = new Bounds(new Vector3(0f, 0.7f, 0f), new Vector3(2.4f, 1.8f, 2.4f));
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _drawn = gameObject.AddComponent<MeshRenderer>();
            _drawn.sharedMaterial = material;
            _shaped = false;
        }

        private void LateUpdate()
        {
            if (_mesh == null || _hips == null || (_shaped && !_drawn.isVisible)) return;
            Shape();
            _shaped = true;
        }

        private void Shape()
        {
            _skirt.Shape(Own(_hips), new LegPose(Own(_leftHip), Own(_leftKnee), Own(_leftFoot)), new LegPose(Own(_rightHip), Own(_rightKnee), Own(_rightFoot)));
            for (int i = 0; i < _points.Length; i++)
            {
                StallMesh.P p = _skirt.Points[i], n = _skirt.Normals[i];
                _points[i] = new Vector3((float)p.X, (float)p.Y, (float)p.Z);
                _normals[i] = new Vector3((float)n.X, (float)n.Y, (float)n.Z);
            }
            _mesh.vertices = _points;
            _mesh.normals = _normals;
        }

        private StallMesh.P Own(Transform bone)
        {
            Vector3 at = transform.InverseTransformPoint(bone.position);
            return new StallMesh.P(at.x, at.y, at.z);
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
