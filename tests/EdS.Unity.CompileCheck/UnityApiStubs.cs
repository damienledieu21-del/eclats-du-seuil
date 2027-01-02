// Sous-lot 9.3 : bouchons minimaux de l'API Unity (signatures seulement, aucun comportement), pour compiler en CI les scripts du
// prototype (unity/Assets/EdS) en C# 9 hors d'Unity. Ils détectent les erreurs de C# (noms, types, syntaxe) mais pas un écart avec la
// vraie API d'Unity : seul l'essai dans l'éditeur le fait. Un script qui utilise une API absente d'ici demande d'y ajouter son bouchon.
#pragma warning disable
using System;
namespace UnityEngine
{
    public class Object { public int GetInstanceID() => 0; public string name { get; set; } public static void Destroy(Object o) { } public static void Destroy(Object o, float t) { } public static T Instantiate<T>(T original) where T : Object => original; public static T Instantiate<T>(T original, Vector3 position, Quaternion rotation, Transform parent) where T : Object => original; public static T Instantiate<T>(T original, Transform parent, bool worldPositionStays) where T : Object => original; public static T FindFirstObjectByType<T>() where T : Object => default; public static T[] FindObjectsByType<T>(FindObjectsSortMode mode) where T : Object => null; public static void DestroyImmediate(Object o) { } public static void DontDestroyOnLoad(Object o) { } public static implicit operator bool(Object o) => o != null; }
    public class Component : Object { public Transform transform => null; public GameObject gameObject => null; public bool TryGetComponent<T>(out T component) { component = default; return false; } public T GetComponent<T>() => default; public T GetComponentInChildren<T>() => default; public T[] GetComponentsInChildren<T>() => null; public T[] GetComponentsInChildren<T>(bool includeInactive) => null; public void GetComponentsInChildren<T>(bool includeInactive, System.Collections.Generic.List<T> results) { } }
    public class Behaviour : Component { public bool enabled { get; set; } }
    public class MonoBehaviour : Behaviour { public Coroutine StartCoroutine(System.Collections.IEnumerator routine) => null; }
    public sealed class Coroutine { }
    public class WaitForSecondsRealtime { public WaitForSecondsRealtime(float time) { } }
    public sealed class WaitForEndOfFrame { }
    [System.AttributeUsage(System.AttributeTargets.Class)] public sealed class DefaultExecutionOrderAttribute : System.Attribute { public DefaultExecutionOrderAttribute(int order) { } }
    public struct FrameTiming { public double cpuFrameTime; public double cpuMainThreadFrameTime; public double cpuMainThreadPresentWaitTime; public double cpuRenderThreadFrameTime; public double gpuFrameTime; }
    public static class FrameTimingManager { public static void CaptureFrameTimings() { } public static uint GetLatestTimings(uint numFrames, FrameTiming[] timings) => 0; public static bool IsFeatureEnabled() => false; }
    public class Animator : Behaviour { public bool enabled { get; set; } public void Update(float deltaTime) { } public Avatar avatar { get; set; } public bool applyRootMotion { get; set; } public AnimatorCullingMode cullingMode { get; set; } public RuntimeAnimatorController runtimeAnimatorController { get; set; } public Vector3 GetIKPosition(AvatarIKGoal goal) => default; public void SetIKPosition(AvatarIKGoal goal, Vector3 position) { } public void SetIKPositionWeight(AvatarIKGoal goal, float value) { } public Vector3 bodyPosition { get; set; } public Transform GetBoneTransform(HumanBodyBones bone) => null; public bool isHuman => false; }
    public enum AvatarIKGoal { LeftFoot = 0, RightFoot = 1, LeftHand = 2, RightHand = 3 }
    public enum HumanBodyBones { Hips = 0, LeftUpperLeg = 1, RightUpperLeg = 2, LeftLowerLeg = 3, RightLowerLeg = 4, LeftFoot = 5, RightFoot = 6, Spine = 7, Chest = 8, Neck = 9, Head = 10, RightUpperArm = 14, RightHand = 18 }
    public enum ScaleMode { StretchToFill, ScaleAndCrop, ScaleToFit }
    public enum AnimatorCullingMode { AlwaysAnimate, CullUpdateTransforms, CullCompletely }
    public enum AnimationCullingType { AlwaysAnimate = 0, BasedOnRenderers = 1 }
    public class RuntimeAnimatorController : Object { }
    public sealed class Avatar : Object { public bool isValid => false; public bool isHuman => false; }
    public struct BoneWeight { public int boneIndex0 { get; set; } public float weight0 { get; set; } public int boneIndex1 { get; set; } public float weight1 { get; set; } public int boneIndex2 { get; set; } public float weight2 { get; set; } public int boneIndex3 { get; set; } public float weight3 { get; set; } }
    public class ScriptableObject : Object { public static T CreateInstance<T>() where T : ScriptableObject => default; public static ScriptableObject CreateInstance(System.Type type) => null; }
    public sealed class GameObject : Object { public GameObject(string n) { } public Transform transform => null; public string tag { get; set; } public T AddComponent<T>() where T : Component => default; public T GetComponent<T>() => default; public T GetComponentInParent<T>() => default; public T GetComponentInChildren<T>() => default; public T[] GetComponentsInChildren<T>() => null; public T[] GetComponentsInChildren<T>(bool includeInactive) => null; public void SetActive(bool b) { } public bool activeSelf => false; public bool activeInHierarchy => false; public int layer { get; set; } public static GameObject CreatePrimitive(PrimitiveType t) => null; public static GameObject Find(string name) => null; }
    public enum FindObjectsSortMode { None, InstanceID }
    public sealed class ReflectionProbe : Behaviour { public UnityEngine.Rendering.ReflectionProbeMode mode { get; set; } public UnityEngine.Rendering.ReflectionProbeRefreshMode refreshMode { get; set; } public UnityEngine.Rendering.ReflectionProbeTimeSlicingMode timeSlicingMode { get; set; } public int resolution { get; set; } public Vector3 size { get; set; } public bool hdr { get; set; } public int cullingMask { get; set; } public UnityEngine.Rendering.ReflectionProbeClearFlags clearFlags { get; set; } public int RenderProbe() => 0; public Texture realtimeTexture => null; }
    public struct RenderParams { public RenderParams(Material mat) { worldBounds = default; shadowCastingMode = default; receiveShadows = false; } public Bounds worldBounds { get; set; } public UnityEngine.Rendering.ShadowCastingMode shadowCastingMode { get; set; } public bool receiveShadows { get; set; } }
    public static class Graphics { public static void Blit(Texture source, RenderTexture dest) { } public static void RenderMeshInstanced<T>(in RenderParams rparams, Mesh mesh, int submeshIndex, T[] instanceData, int instanceCount = -1, int startInstance = 0) where T : struct { } public static void DrawMesh(Mesh mesh, Matrix4x4 matrix, Material material, int layer, Camera camera, int submeshIndex, MaterialPropertyBlock properties) { } }   // V3.23.26 : DrawMesh
    public enum PrimitiveType { Sphere, Capsule, Cylinder, Cube, Plane, Quad }
    public class Transform : Component { public int childCount => 0; public Transform root => null; public Transform parent { get; set; } public bool IsChildOf(Transform parent) => false; public Vector3 TransformPoint(Vector3 p) => p; public Vector3 InverseTransformPoint(Vector3 p) => p; public Vector3 TransformVector(Vector3 v) => v; public Vector3 forward => default; public Vector3 right => default; public Vector3 position { get; set; } public Quaternion rotation { get; set; } public Vector3 localPosition { get; set; } public Quaternion localRotation { get; set; } public Vector3 localScale { get; set; } public Vector3 lossyScale => default; public Matrix4x4 localToWorldMatrix => default; public Matrix4x4 worldToLocalMatrix => default; public Vector3 eulerAngles { get; set; } public void SetParent(Transform p, bool w) { } public Transform GetChild(int index) => null; public void LookAt(Vector3 v) { } public void SetAsLastSibling() { } public void SetAsFirstSibling() { } public int GetSiblingIndex() => 0; public void SetSiblingIndex(int i) { } }
    public sealed class RectTransform : Transform { public Rect rect => default; public Vector2 anchorMin { get; set; } public Vector2 anchorMax { get; set; } public Vector2 pivot { get; set; } public Vector2 sizeDelta { get; set; } public Vector2 anchoredPosition { get; set; } public Vector2 offsetMin { get; set; } public Vector2 offsetMax { get; set; } }
    public static class RectTransformUtility { public static bool ScreenPointToLocalPointInRectangle(RectTransform rect, Vector2 screenPoint, Camera cam, out Vector2 localPoint) { localPoint = default; return false; } }
    public enum RenderMode { ScreenSpaceOverlay, ScreenSpaceCamera, WorldSpace }
    public sealed class Canvas : Behaviour { public RenderMode renderMode { get; set; } public int sortingOrder { get; set; } }
    public sealed class CanvasGroup : Behaviour { public float alpha { get; set; } public bool blocksRaycasts { get; set; } public bool interactable { get; set; } public bool ignoreParentGroups { get; set; } }
    public enum SpriteMeshType { FullRect, Tight }
    public sealed class Sprite : Object { public static Sprite Create(Texture2D texture, Rect rect, Vector2 pivot, float pixelsPerUnit) => null; public static Sprite Create(Texture2D texture, Rect rect, Vector2 pivot, float pixelsPerUnit, uint extrude, SpriteMeshType meshType, Vector4 border) => null; }
    public struct UIVertex { public Vector3 position; public Color32 color; }
    public sealed class MaterialPropertyBlock { public void SetColor(int id, Color value) { } public void Clear() { } public void SetVectorArray(int id, Vector4[] values) { } public void SetTexture(int id, Texture value) { } public void SetVector(int id, Vector4 value) { } public void SetFloat(string name, float value) { } public void SetFloat(int id, float value) { } public void SetColor(string name, Color value) { } }
    public class Renderer : Component { public UnityEngine.Rendering.LightProbeUsage lightProbeUsage { get; set; } public UnityEngine.Rendering.ReflectionProbeUsage reflectionProbeUsage { get; set; } public void GetSharedMaterials(System.Collections.Generic.List<Material> m) { } public void SetPropertyBlock(MaterialPropertyBlock block, int materialIndex) { } public bool isVisible => false; public UnityEngine.Rendering.ShadowCastingMode shadowCastingMode { get; set; } public bool receiveShadows { get; set; } public void SetPropertyBlock(MaterialPropertyBlock block) { } public Material[] sharedMaterials { get; set; } public Material sharedMaterial { get; set; } public Material material { get; set; } public bool enabled { get; set; } public Bounds bounds => default; public Material[] materials { get; set; } public bool forceRenderingOff { get; set; } }
    public struct Bounds { public Bounds(Vector3 center, Vector3 size) { } public Vector3 min => default; public Vector3 max => default; public Vector3 size => default; public Vector3 center => default; public Vector3 extents => default; public void Encapsulate(Bounds b) { } public bool IntersectRay(Ray ray, out float distance) { distance = 0f; return false; } }
    public enum WrapMode { Default = 0, Once = 1, Loop = 2, PingPong = 4, ClampForever = 8 }
    public sealed class AnimationState { public string name { get; set; } public WrapMode wrapMode { get; set; } public float length => 0; public float time { get; set; } public float speed { get; set; } }
    public sealed class AnimationClip : Object { public AnimationClip() { } public float frameRate { get; set; } public void ClearCurves() { } public float length => 0; public Vector3 averageSpeed => default; }
    public sealed class Animation : Behaviour, System.Collections.IEnumerable { public System.Collections.IEnumerator GetEnumerator() => null; public void AddClip(AnimationClip clip, string newName) { } public AnimationClip GetClip(string name) => null; public AnimationState this[string name] => null; public void Rewind(string name) { } public void CrossFade(string animation, float fadeLength) { } public bool IsPlaying(string name) => false; public AnimationState CrossFadeQueued(string animation, float fadeLength) => null; public bool Play(string animation) => false; public bool Play() => false; public void Stop() { } public AnimationCullingType cullingType { get; set; } }
    public enum AudioClipLoadType { DecompressOnLoad = 0, CompressedInMemory = 1, Streaming = 2 }
    public sealed class AudioClip : Object { public float length => 0; public static AudioClip Create(string name, int lengthSamples, int channels, int frequency, bool stream) => null; public bool SetData(float[] data, int offsetSamples) => false; }
    public sealed class AudioSource : Behaviour { public float panStereo { get; set; } public void PlayDelayed(float delay) { } public void PlayOneShot(AudioClip clip, float volumeScale) { } public void PlayOneShot(AudioClip clip) { } public AudioClip clip { get; set; } public bool loop { get; set; } public float volume { get; set; } public float pitch { get; set; } public float spatialBlend { get; set; } public bool playOnAwake { get; set; } public bool isPlaying => false; public void Play() { } public void Stop() { } public void Pause() { } public void UnPause() { } public float time { get; set; } public bool ignoreListenerPause { get; set; } public float dopplerLevel { get; set; } public AudioRolloffMode rolloffMode { get; set; } public float minDistance { get; set; } public float maxDistance { get; set; } }
    public enum AudioRolloffMode { Logarithmic, Linear, Custom }
    public sealed class AudioListener : Behaviour { }
    public sealed class MeshRenderer : Renderer { }
    public sealed class LineRenderer : Renderer { public int positionCount { get; set; } public float widthMultiplier { get; set; } public bool useWorldSpace { get; set; } public void SetPositions(Vector3[] positions) { } public void SetPosition(int index, Vector3 position) { } }   // V3.23 : la ligne de pêche
    public sealed class SkinnedMeshRenderer : Renderer { public bool updateWhenOffscreen { get; set; } public Mesh sharedMesh { get; set; } public Transform[] bones { get; set; } public Transform rootBone { get; set; } public void BakeMesh(Mesh mesh) { } }
    public sealed class MeshFilter : Component { public Mesh mesh { get; set; } public Mesh sharedMesh { get; set; } }
    public sealed class Mesh : Object { public void SetVertexBufferParams(int vertexCount, params UnityEngine.Rendering.VertexAttributeDescriptor[] attributes) { } public void SetVertexBufferData<T>(T[] data, int dataStart, int meshBufferStart, int count, int stream, UnityEngine.Rendering.MeshUpdateFlags flags) where T : struct { } public void SetIndexBufferParams(int indexCount, UnityEngine.Rendering.IndexFormat format) { } public void SetIndexBufferData<T>(T[] data, int dataStart, int meshBufferStart, int count, UnityEngine.Rendering.MeshUpdateFlags flags) where T : struct { } public void SetSubMesh(int index, UnityEngine.Rendering.SubMeshDescriptor desc, UnityEngine.Rendering.MeshUpdateFlags flags) { } public bool HasVertexAttribute(UnityEngine.Rendering.VertexAttribute a) => false; public void RecalculateUVDistributionMetrics(float tolerance = 1e-9f) { } public Mesh() { } public bool isReadable => true; public Bounds bounds { get; set; } public void UploadMeshData(bool markNoLongerReadable) { } public int subMeshCount { get; set; } public uint GetIndexCount(int submesh) => 0; public int[] GetTriangles(int submesh) => new int[0]; public void SetTriangles(int[] triangles, int submesh) { } public UnityEngine.Rendering.IndexFormat indexFormat { get; set; } public int vertexCount => 0; public Vector3[] normals { get; set; } public Vector4[] tangents { get; set; } public Vector3[] vertices { get; set; } public Vector2[] uv { get; set; } public Vector2[] uv2 { get; set; } public Color[] colors { get; set; } public int[] triangles { get; set; } public BoneWeight[] boneWeights { get; set; } public Matrix4x4[] bindposes { get; set; } public void Clear() { } public void RecalculateNormals() { } public void RecalculateTangents() { } public void RecalculateBounds() { } public void MarkDynamic() { } public void SetVertices(Vector3[] inVertices, int start, int length) { } public void SetNormals(Vector3[] inNormals, int start, int length) { } public void SetColors(Color32[] inColors, int start, int length) { } public void SetUVs(int channel, Vector2[] uvs, int start, int length) { } public void SetUVs(int channel, Vector4[] uvs, int start, int length) { } public void SetUVs(int channel, System.Collections.Generic.List<Vector4> uvs) { } public void SetTriangles(int[] triangles, int trianglesStart, int trianglesLength, int submesh, bool calculateBounds = true, int baseVertex = 0) { } }
    public static class PlayerPrefs { public static bool HasKey(string key) => false; public static float GetFloat(string key, float defaultValue) => defaultValue; public static void SetFloat(string key, float value) { } public static int GetInt(string key, int defaultValue) => defaultValue; public static void SetInt(string key, int value) { } public static void Save() { } }
    public class Collider : Component { }
    public enum MeshTopology { Triangles = 0, Quads = 2, Lines = 3 }
    public enum LightType { Spot, Directional, Point }
    public enum LightShadows { None, Hard, Soft }
    public sealed class Light : Behaviour { public LightType type { get; set; } public int cullingMask { get; set; } public float intensity { get; set; } public LightShadows shadows { get; set; } public Color color { get; set; } public float range { get; set; } public bool enabled { get; set; } }
    public enum FogMode { Linear = 1, Exponential = 2, ExponentialSquared = 3 }
    public static class RenderSettings { public static Material skybox { get; set; } public static UnityEngine.Rendering.AmbientMode ambientMode { get; set; } public static Color ambientSkyColor { get; set; } public static Color ambientEquatorColor { get; set; } public static Color ambientGroundColor { get; set; } public static bool fog { get; set; } public static FogMode fogMode { get; set; } public static Color fogColor { get; set; } public static float fogStartDistance { get; set; } public static float fogEndDistance { get; set; } public static float fogDensity { get; set; } }
    public sealed class TerrainLayer : Object { public TerrainLayer() { } public Texture2D diffuseTexture { get; set; } public Texture2D normalMapTexture { get; set; } public Vector2 tileSize { get; set; } public Vector4 diffuseRemapMin { get; set; } public Vector4 diffuseRemapMax { get; set; } }
    public sealed class TerrainData : Object { public TerrainData() { } public int heightmapResolution { get; set; } public int alphamapResolution { get; set; } public Vector3 size { get; set; } public TerrainLayer[] terrainLayers { get; set; } public void SetAlphamaps(int x, int y, float[,,] map) { } public void SetHeights(int x, int y, float[,] heights) { } public float[,] GetHeights(int xBase, int yBase, int width, int height) => null; public int alphamapLayers => 0; public Texture2D[] alphamapTextures => null; }
    public sealed class Terrain : Behaviour { public TerrainData terrainData { get; set; } public Material materialTemplate { get; set; } public float basemapDistance { get; set; } public float heightmapPixelError { get; set; } public bool drawInstanced { get; set; } public bool drawTreesAndFoliage { get; set; } public bool drawHeightmap { get; set; } public float SampleHeight(Vector3 worldPosition) => 0f; }
    [AttributeUsage(AttributeTargets.Field)] public class PropertyAttribute : Attribute { }
    public sealed class HeaderAttribute : PropertyAttribute { public HeaderAttribute(string header) { } }
    [AttributeUsage(AttributeTargets.Field)] public sealed class HideInInspector : Attribute { }
    [AttributeUsage(AttributeTargets.Method)] public sealed class ContextMenu : Attribute { public ContextMenu(string itemName) { } }
    public sealed class LODGroup : Component { public bool enabled { get; set; } public float size { get; set; } public void SetLODs(LOD[] lods) { } public void RecalculateBounds() { } }
    public struct LOD { public LOD(float screenRelativeTransitionHeight, Renderer[] renderers) { } }
    public sealed class TooltipAttribute : PropertyAttribute { public TooltipAttribute(string tooltip) { } }
    public sealed class RangeAttribute : PropertyAttribute { public RangeAttribute(float min, float max) { } }
    public sealed class TextAreaAttribute : PropertyAttribute { public TextAreaAttribute(int minLines, int maxLines) { } }
    public class TextAsset : Object { public string text => ""; }
    public enum CameraClearFlags { Skybox = 1, SolidColor = 2 }
    public sealed class Camera : Behaviour { public void Render() { } public static Camera main => null; public float fieldOfView { get; set; } public float nearClipPlane { get; set; } public float farClipPlane { get; set; } public CameraClearFlags clearFlags { get; set; } public Color backgroundColor { get; set; } public int cullingMask { get; set; } public RenderTexture targetTexture { get; set; } public Vector3 WorldToScreenPoint(Vector3 p) => default; public Ray ScreenPointToRay(Vector3 p) => default; public Ray ViewportPointToRay(Vector3 p) => default; }
    public struct Ray { public Vector3 origin { get; set; } public Vector3 direction { get; set; } }   // V2.53.3 : mode décoration de la maison
    public struct Color32 { public byte r, g, b, a; public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; } public static implicit operator Color32(Color c) => default; public static implicit operator Color(Color32 c) => default; }
    // V3.23.19 : empreinte d'un fichier et de ses réglages d'import (AssetDatabase.GetAssetDependencyHash).
    public struct Hash128 { public override string ToString() => ""; }
    public struct Color { public Color linear => this; public Color gamma => this; public float r, g, b, a; public Color(float r, float g, float b) : this(r, g, b, 1) { } public Color(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; } public static Color white => default; public static Color black => default; public float maxColorComponent => 0; public static Color Lerp(Color a, Color b, float t) => a; public static Color operator *(Color a, Color b) => a; public static Color operator *(Color a, float b) => a; public static Color operator +(Color a, Color b) => a; }
    public struct Vector2 { public float sqrMagnitude => 0f; public float x, y; public Vector2(float x, float y) { this.x = x; this.y = y; } public static Vector2 zero => default; public static Vector2 one => default; public float magnitude => 0; public Vector2 normalized => default; public static float Distance(Vector2 a, Vector2 b) => 0; public static Vector2 operator +(Vector2 a, Vector2 b) => a; public static Vector2 operator -(Vector2 a, Vector2 b) => a; public static Vector2 operator *(Vector2 a, float f) => a; public static Vector2 operator /(Vector2 a, float f) => a; }
    public enum TouchPhase { Began, Moved, Stationary, Ended, Canceled }
    public struct Touch { public int fingerId => 0; public Vector2 position => default; public TouchPhase phase => default; }
    public struct Vector4 { public float x, y, z, w; public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; } public static Vector4 zero => default; public static Vector4 operator *(Vector4 a, float f) => a; }
    public struct Vector3 { public float x, y, z; public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; } public static Vector3 zero => default; public static Vector3 one => default; public static Vector3 up => default; public static Vector3 right => default; public static Vector3 Min(Vector3 a, Vector3 b) => a; public static Vector3 Max(Vector3 a, Vector3 b) => a; public static Vector3 down => default; public static Vector3 operator -(Vector3 a) => a; public static Vector3 forward => default; public float magnitude => 0; public float sqrMagnitude => 0; public Vector3 normalized => this; public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a; public static float Distance(Vector3 a, Vector3 b) => 0; public static Vector3 MoveTowards(Vector3 a, Vector3 b, float d) => a; public static Vector3 Normalize(Vector3 v) => v; public static Vector3 Cross(Vector3 a, Vector3 b) => a; public static float Dot(Vector3 a, Vector3 b) => 0; public static Vector3 operator /(Vector3 a, float d) => a; public static Vector3 operator +(Vector3 a, Vector3 b) => a; public static Vector3 operator -(Vector3 a, Vector3 b) => a; public static Vector3 operator *(Vector3 a, float d) => a; public static Vector3 operator *(float d, Vector3 a) => a; }
    public struct Quaternion { public static Quaternion identity => default; public static Quaternion Inverse(Quaternion q) => q; public static float Dot(Quaternion a, Quaternion b) => 0; public static Quaternion FromToRotation(Vector3 from, Vector3 to) => default; public static Quaternion AngleAxis(float angle, Vector3 axis) => default; public static Quaternion Euler(float x, float y, float z) => default; public static Quaternion Slerp(Quaternion a, Quaternion b, float t) => a; public static Quaternion LookRotation(Vector3 f) => default; public static Quaternion LookRotation(Vector3 f, Vector3 up) => default; public Vector3 eulerAngles => default; public static Vector3 operator *(Quaternion q, Vector3 v) => v; public static Quaternion operator *(Quaternion a, Quaternion b) => a; }
    public struct Rect { public Rect(float x, float y, float w, float h) { this.x = x; this.y = y; width = w; height = h; } public float x, y, width, height; public bool Contains(Vector2 point) => false; }
    public struct Matrix4x4 { public float m00, m01, m02, m03, m10, m11, m12, m13, m20, m21, m22, m23, m30, m31, m32, m33; public float this[int index] { get => 0f; set { } } public Matrix4x4 inverse => default; public Vector3 MultiplyPoint3x4(Vector3 p) => p; public static Matrix4x4 operator *(Matrix4x4 a, Matrix4x4 b) => a; public static Matrix4x4 Scale(Vector3 v) => default; public static Matrix4x4 TRS(Vector3 p, Quaternion q, Vector3 s) => default; }
    public static class Mathf { public static float Tan(float f) => 0f; public static float Clamp(float v, float a, float b) => v; public static int Clamp(int v, int a, int b) => v; public static float Clamp01(float v) => v; public static float Lerp(float a, float b, float t) => a; public static float LerpAngle(float a, float b, float t) => a; public static float Exp(float p) => p; public static float Sin(float f) => f; public static float Cos(float f) => f; public static float Atan2(float y, float x) => y; public static float Abs(float f) => f; public static float Sign(float f) => f; public static float Min(float a, float b) => a; public static int Min(int a, int b) => a; public static float Max(float a, float b) => a; public static int Max(int a, int b) => a; public static float MoveTowards(float current, float target, float maxDelta) => current; public static float MoveTowardsAngle(float current, float target, float maxDelta) => current; public static float PerlinNoise(float x, float y) => 0f; public static float Repeat(float t, float length) => t; public static int FloorToInt(float f) => 0; public static int CeilToInt(float f) => 0; public static float Round(float f) => f; public static float Floor(float f) => f; public static float Ceil(float f) => f; public static int RoundToInt(float f) => 0; public static float Pow(float f, float p) => f; public static float Sqrt(float f) => f; public static bool Approximately(float a, float b) => a == b; public const float PI = 3.14159274f; public const float Deg2Rad = 0.0174532924f; public const float Rad2Deg = 57.29578f; }
    public enum KeyCode { None, Backspace, Tab, Escape, Space, Return, KeypadEnter, Alpha1, Alpha2, Alpha3, Alpha4, Alpha5, Alpha6, Alpha7, Alpha8, Alpha9, Keypad1, Keypad2, Keypad3, Keypad4, Keypad5, Keypad6, Keypad7, Keypad8, Keypad9, UpArrow, DownArrow, RightArrow, LeftArrow, F1, F2, F3, F4, F5, F6, F8, F9, F10, A, B, C, D, E, F, G, H, I, J, K, L, M, N, O, P, Q, R, S, T, U, V, W, X, Y, Z, Semicolon, LeftShift, RightShift, LeftControl, LeftAlt, RightAlt }
    public enum CursorLockMode { None, Locked, Confined }
    public static class Cursor { public static CursorLockMode lockState { get; set; } public static bool visible { get; set; } }
    public static class Input { public static bool anyKeyDown => false; public static bool GetKey(KeyCode k) => false; public static bool GetKeyDown(KeyCode k) => false; public static bool GetMouseButton(int b) => false; public static bool GetMouseButtonDown(int b) => false; public static bool GetMouseButtonUp(int b) => false; public static Vector3 mousePosition => default; public static float GetAxis(string a) => 0; public static Vector2 mouseScrollDelta => default; public static bool touchSupported => false; public static int touchCount => 0; public static Touch GetTouch(int i) => default; }
    public static class Time { public static int frameCount => 0; public static float time => 0; public static float deltaTime => 0; public static float unscaledDeltaTime => 0; public static float unscaledTime => 0; public static float realtimeSinceStartup => 0; }
    // Essai réaliste 7 : effets en particules (Effects).
    public struct Keyframe { public Keyframe(float time, float value) { this.time = time; this.value = value; } public float time { get; set; } public float value { get; set; } }
    public sealed class AnimationCurve { public AnimationCurve(params Keyframe[] keys) { } public Keyframe[] keys { get; set; } public float Evaluate(float time) => 0; public static AnimationCurve Linear(float timeStart, float valueStart, float timeEnd, float valueEnd) => null; }
    public struct GradientColorKey { public GradientColorKey(Color col, float time) { } }
    public struct GradientAlphaKey { public GradientAlphaKey(float alpha, float time) { } }
    public sealed class Gradient { public void SetKeys(GradientColorKey[] colorKeys, GradientAlphaKey[] alphaKeys) { } }
    public enum ParticleSystemRenderMode { Billboard = 0, Stretch = 1, HorizontalBillboard = 2, VerticalBillboard = 3, Mesh = 4, None = 5 }
    public enum ParticleSystemCullingMode { Automatic = 0, PauseAndCatchup = 1, Pause = 2, AlwaysSimulate = 3 }
    public enum ParticleSystemSimulationSpace { Local = 0, World = 1, Custom = 2 }
    public enum ParticleSystemStopBehavior { StopEmittingAndClear = 0, StopEmitting = 1 }
    public sealed class ParticleSystemRenderer : Renderer { public ParticleSystemRenderMode renderMode { get; set; } public float velocityScale { get; set; } public float lengthScale { get; set; } public Material trailMaterial { get; set; } }
    public enum ParticleSystemScalingMode { Hierarchy, Local, Shape }
    public enum ParticleSystemNoiseQuality { Low = 0, Medium = 1, High = 2 }
    public enum ParticleSystemShapeType { Sphere = 0, Hemisphere = 2, Cone = 4, Box = 5 }
    public sealed class ParticleSystem : Component
    {
        public struct MinMaxCurve { public MinMaxCurve(float constant) { } public MinMaxCurve(float min, float max) { } public MinMaxCurve(float multiplier, AnimationCurve curve) { } public static implicit operator MinMaxCurve(float constant) => default; }
        public struct MinMaxGradient { public MinMaxGradient(Gradient gradient) { } public MinMaxGradient(Color color) { } public MinMaxGradient(Color min, Color max) { } public static implicit operator MinMaxGradient(Color color) => default; }
        public struct MainModule { public bool loop { get; set; } public bool playOnAwake { get; set; } public float duration { get; set; } public ParticleSystemSimulationSpace simulationSpace { get; set; } public int maxParticles { get; set; } public MinMaxCurve gravityModifier { get; set; } public MinMaxCurve startSpeed { get; set; } public ParticleSystemCullingMode cullingMode { get; set; } public ParticleSystemScalingMode scalingMode { get; set; } public MinMaxCurve startLifetime { get; set; } public MinMaxCurve startSize { get; set; } public MinMaxCurve startRotation { get; set; } public MinMaxGradient startColor { get; set; } }
        public struct EmissionModule { public bool enabled { get; set; } public MinMaxCurve rateOverTime { get; set; } }
        public struct ShapeModule { public bool enabled { get; set; } public ParticleSystemShapeType shapeType { get; set; } public float angle { get; set; } public float radius { get; set; } public Vector3 scale { get; set; } }
        public struct ColorOverLifetimeModule { public bool enabled { get; set; } public MinMaxGradient color { get; set; } }
        public struct SizeOverLifetimeModule { public bool enabled { get; set; } public MinMaxCurve size { get; set; } }
        public struct NoiseModule { public bool enabled { get; set; } public MinMaxCurve strength { get; set; } public float frequency { get; set; } public MinMaxCurve scrollSpeed { get; set; } public bool damping { get; set; } public int octaveCount { get; set; } public ParticleSystemNoiseQuality quality { get; set; } }
        public struct EmitParams { public Vector3 position { get; set; } public Vector3 velocity { get; set; } public float startSize { get; set; } public float startLifetime { get; set; } public Color32 startColor { get; set; } public float rotation { get; set; } public bool applyShapeToPosition { get; set; } }
        public MainModule main => default;
        public EmissionModule emission => default;
        public ShapeModule shape => default;
        public ColorOverLifetimeModule colorOverLifetime => default;
        public SizeOverLifetimeModule sizeOverLifetime => default;
        public NoiseModule noise => default;
        public struct VelocityOverLifetimeModule { public bool enabled { get; set; } public ParticleSystemSimulationSpace space { get; set; } public MinMaxCurve x { get; set; } public MinMaxCurve y { get; set; } public MinMaxCurve z { get; set; } }
        public VelocityOverLifetimeModule velocityOverLifetime => default;
        public void Simulate(float t, bool withChildren, bool restart, bool fixedTimeStep) { }
        public void Emit(EmitParams emitParams, int count) { }
        public struct Particle { public Vector3 position { get; set; } public float remainingLifetime { get; set; } }   // V3.23.26
        public int particleCount => 0;
        public int GetParticles(Particle[] particles) => 0;
        public void SetParticles(Particle[] particles, int size) { }
        public void Play() { }
        public void Play(bool withChildren) { }
        public void Pause(bool withChildren) { }
        public bool isPlaying => false;
        public void Stop(bool withChildren, ParticleSystemStopBehavior stopBehavior) { }
    }
    public enum RuntimePlatform { WindowsEditor, WindowsPlayer, Android, IPhonePlayer }
    public static class Application { public static bool isBatchMode => false; public static string buildGUID => ""; public static void Quit() { } public static string unityVersion => ""; public static bool isPlaying => false; public static bool isEditor => false; public static bool isFocused => false; public static string dataPath => ""; public static string streamingAssetsPath => ""; public static string persistentDataPath => ""; public static bool isMobilePlatform => false; public static RuntimePlatform platform => default; public static int targetFrameRate { get; set; } public static ThreadPriority backgroundLoadingPriority { get; set; } public static event System.Action quitting { add { } remove { } } public delegate void LogCallback(string condition, string stackTrace, LogType type); public static event LogCallback logMessageReceived { add { } remove { } } public static event System.Action onBeforeRender { add { } remove { } } }
    public enum LogType { Error, Assert, Warning, Log, Exception }
    public static class ScreenCapture { public static void CaptureScreenshot(string filename) { } public static Texture2D CaptureScreenshotAsTexture() => null; }   // V3.24.3 : mode photo
    public class AsyncOperation { public bool isDone => true; public float progress => 1f; }
    public class ResourceRequest : AsyncOperation { public Object asset => null; }
    public enum ThreadPriority { Low = 0, BelowNormal = 1, Normal = 2, High = 4 }
    public enum EventType { MouseDown = 0, MouseUp = 1, MouseMove = 2, MouseDrag = 3, KeyDown = 4, KeyUp = 5, ScrollWheel = 6, Repaint = 7, Layout = 8, Used = 12 }
    public sealed class Event { public static Event current => null; public EventType type { get; set; } public int button => 0; public Vector2 mousePosition => default; public void Use() { } }
    public static class SleepTimeout { public const int NeverSleep = -1; }
    public enum ScreenOrientation { Portrait = 1, LandscapeLeft = 3, AutoRotation = 5 }
    public enum ShadowQuality { Disable, HardOnly, All }
    public static class Debug { public static bool isDebugBuild => false; public static void Log(object m) { } public static void LogWarning(object m) { } public static void LogError(object m) { } public static void LogException(Exception e) { } }
    public sealed class Shader : Object { public static Shader Find(string n) => null; public static float GetGlobalFloat(string n) => 0f; public static Vector4 GetGlobalVector(string n) => default; public static int PropertyToID(string n) => 0; public static void SetGlobalColor(int id, Color c) { } public static void SetGlobalTexture(int id, Texture value) { } public static void SetGlobalFloat(int id, float f) { } public static void SetGlobalVector(int id, Vector4 v) { } public static void SetGlobalVectorArray(int id, Vector4[] values) { } public bool isSupported => false; public int GetPropertyCount() => 0; public string GetPropertyName(int i) => ""; public UnityEngine.Rendering.ShaderPropertyType GetPropertyType(int i) => default; public int subshaderCount => 0; public UnityEngine.Rendering.ShaderTagId FindSubshaderTagValue(int subshaderIndex, UnityEngine.Rendering.ShaderTagId tagName) => default; }
    public sealed class ShaderVariantCollection : Object { public int shaderCount => 0; public int variantCount => 0; public int warmedUpVariantCount => 0; public bool isWarmedUp => false; public void WarmUp() { } public bool WarmUpProgressively(int variantCount) => true; }
    public static class Resources { public static void UnloadAsset(Object o) { } public static AsyncOperation UnloadUnusedAssets() => null; public static T Load<T>(string path) where T : Object => default; public static ResourceRequest LoadAsync<T>(string path) where T : Object => null; public static T GetBuiltinResource<T>(string path) where T : Object => default; }
    [System.Flags] public enum MaterialGlobalIlluminationFlags { None = 0, RealtimeEmissive = 1, BakedEmissive = 2, AnyEmissive = 3, EmissiveIsBlack = 4 }
    public class Material : Object { public Vector4 GetVector(int id) => default; public void SetTexture(int id, Texture value) { } public MaterialGlobalIlluminationFlags globalIlluminationFlags { get; set; } public Material(Shader s) { } public Material(Material source) { } public void CopyPropertiesFromMaterial(Material m) { } public Shader shader { get; set; } public bool enableInstancing { get; set; } public float GetFloat(string n) => 0f; public bool HasProperty(string n) => false; public bool HasProperty(int id) => false; public void SetVector(int id, Vector4 v) { } public void SetColor(string n, Color c) { } public void SetColor(int id, Color c) { } public Color GetColor(int id) => default; public Color GetColor(string n) => default; public string[] GetTexturePropertyNames() => null; public void SetTexture(string n, Texture t) { } public Texture GetTexture(string n) => null; public void SetTextureOffset(string n, Vector2 v) { } public void SetTextureOffset(int id, Vector2 v) { } public void SetTextureScale(string n, Vector2 v) { } public void SetFloat(string n, float f) { } public void SetFloat(int id, float f) { } public void EnableKeyword(string k) { } public void DisableKeyword(string k) { } public bool IsKeywordEnabled(string k) => false; public int renderQueue { get; set; } public Vector2 GetTextureScale(string n) => default; public Vector2 GetTextureOffset(string n) => default; public string[] shaderKeywords { get; set; } public void SetOverrideTag(string tag, string value) { } public void SetVector(string n, Vector4 v) { } }
    public class Texture : Object { public bool isDataSRGB => false; public int width => 0; public int height => 0; public TextureWrapMode wrapMode { get; set; } public static uint streamingTextureCount => 0; public static uint nonStreamingTextureCount => 0; public static ulong currentTextureMemory => 0; public static ulong desiredTextureMemory => 0; public static ulong nonStreamingTextureMemory => 0; public static ulong totalTextureMemory => 0; }
    public enum TextureWrapMode { Repeat, Clamp, Mirror, MirrorOnce }
    public static class ImageConversion { public static bool LoadImage(Texture2D tex, byte[] data) => false; public static bool LoadImage(Texture2D tex, byte[] data, bool markNonReadable) => false; }
    public sealed class Texture2D : Texture { public byte[] EncodeToJPG(int quality) => new byte[0]; public Texture2D(int width, int height, TextureFormat format, int mipCount, bool linear) { } public Texture2D(int width, int height, TextureFormat format, bool mipChain) { } public Texture2D(int width, int height, TextureFormat format, bool mipChain, bool linear) { } public void Apply(bool updateMipmaps) { } public void Apply(bool updateMipmaps, bool makeNoLongerReadable) { } public static Texture2D whiteTexture => null; public FilterMode filterMode { get; set; } public void LoadRawTextureData(byte[] data) { } public void SetPixelData<T>(T[] data, int mipLevel, int sourceDataStartIndex = 0) where T : struct { } public bool ignoreMipmapLimit { get; set; } public int anisoLevel { get; set; } public void Apply() { } public Color32[] GetPixels32() => null; public Color[] GetPixels() => null; public void SetPixels32(Color32[] colors) { } public void SetPixels(Color[] colors) { } public byte[] EncodeToPNG() => null; public void ReadPixels(Rect source, int destX, int destY) { } }
    public enum TextureFormat { RGB24 = 3, RGBA32 = 4, RGBAHalf = 17 }
    // Correctifs du 21 décembre 2026 : lecture d'une réduction du panorama HDR du ciel (lune fendue).
    public enum RenderTextureFormat { ARGB32 = 0, ARGBHalf = 2 }
    public enum RenderTextureReadWrite { Default = 0, Linear = 1, sRGB = 2 }
    public enum FilterMode { Point, Bilinear, Trilinear }
    public enum RuntimeInitializeLoadType { AfterSceneLoad, BeforeSceneLoad }
    [AttributeUsage(AttributeTargets.Method)] public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t) { } }
    public enum TextAnchor { UpperLeft, UpperCenter, UpperRight, MiddleLeft, MiddleCenter, MiddleRight, LowerLeft, LowerCenter, LowerRight }
    public sealed class Font : Object { }
    public sealed class RectOffset { public RectOffset() { } public RectOffset(int left, int right, int top, int bottom) { } }
    public sealed class GUIContent { public GUIContent() { } public GUIContent(string text) { } public string text { get; set; } public static GUIContent none => null; }
    public enum FontStyle { Normal, Bold }
    public sealed class GUIStyleState { public Color textColor { get; set; } public Texture2D background { get; set; } }
    public sealed class GUIStyle { public GUIStyle(GUIStyle other) { } public int fontSize { get; set; } public bool richText { get; set; } public TextAnchor alignment { get; set; } public FontStyle fontStyle { get; set; } public GUIStyleState normal { get; set; } public GUIStyleState hover { get; set; } public GUIStyleState active { get; set; } public GUIStyleState focused { get; set; } public RectOffset border { get; set; } public Font font { get; set; } public bool wordWrap { get; set; } public Vector2 CalcSize(GUIContent content) => default; public float CalcHeight(GUIContent content, float width) => 0f; }
    public sealed class GUISkin : Object { public GUIStyle box => null; public GUIStyle label => null; public GUIStyle button => null; public GUIStyle textField => null; }
    public static class GUI { public static bool enabled { get; set; } public static GUISkin skin => null; public static Color color { get; set; } public static Matrix4x4 matrix { get; set; } public static void DrawTexture(Rect r, Texture t) { } public static void DrawTexture(Rect r, Texture t, ScaleMode mode) { } public static void DrawTextureWithTexCoords(Rect r, Texture t, Rect coords) { } public static void Box(Rect r, GUIContent c, GUIStyle s) { } public static void Label(Rect r, string t, GUIStyle s) { } public static void Label(Rect r, GUIContent c, GUIStyle s) { } public static bool Button(Rect r, string t, GUIStyle s) => false; public static string TextField(Rect r, string t, int maxLength, GUIStyle s) => t; }
    public static class GUILayout { public static void BeginHorizontal() { } public static void EndHorizontal() { } public static bool Button(string text) => false; public static void Label(string text, GUIStyle style) { } public static void Space(float pixels) { } }
    public static class GUIUtility { public static int keyboardControl { get; set; } }
    public struct Resolution { public int width { get; set; } public int height { get; set; } }
    public static class Screen { public static bool fullScreen { get; set; } public static Resolution[] resolutions => null; public static void SetResolution(int width, int height, bool fullscreen) { } public static int width => 0; public static int height => 0; public static Rect safeArea => default; public static int sleepTimeout { get; set; } public static bool autorotateToPortrait { get; set; } public static bool autorotateToPortraitUpsideDown { get; set; } public static bool autorotateToLandscapeLeft { get; set; } public static bool autorotateToLandscapeRight { get; set; } public static ScreenOrientation orientation { get; set; } }
    public static class SystemInfo { public static int graphicsMemorySize => 0; public static int systemMemorySize => 0; public static string graphicsDeviceName => ""; public static string processorType => ""; }
    // V2.65 : Unity 6 a toujours cet ancien enum (obsolète) ; sans lui ici, l'ambiguïté avec EdS.Runtime.QualityLevel passait la CI.
    public enum QualityLevel { Fastest = 0, Fast = 1, Simple = 2, Good = 3, Beautiful = 4, Fantastic = 5 }
    public enum TextureMipmapLimitBiasMode { OffsetGlobalLimit = 0, OverrideGlobalLimit = 1 }
    public struct TextureMipmapLimitSettings { public TextureMipmapLimitBiasMode limitBiasMode; public int limitBias; }
    public static class TextureMipmapLimitGroups { public static bool HasGroup(string groupName) => false; public static string[] GetGroups() => null; public static void CreateGroup(string groupName) { } }
    public static class QualitySettings { public static int vSyncCount { get; set; } public static UnityEngine.Rendering.RenderPipelineAsset renderPipeline { get; set; } public static ShadowQuality shadows { get; set; } public static int antiAliasing { get; set; } public static int globalTextureMipmapLimit { get; set; } public static int asyncUploadTimeSlice { get; set; } public static int asyncUploadBufferSize { get; set; } public static bool streamingMipmapsActive { get; set; } public static bool streamingMipmapsAddAllCameras { get; set; } public static float streamingMipmapsMemoryBudget { get; set; } public static int streamingMipmapsMaxLevelReduction { get; set; } public static TextureMipmapLimitSettings GetTextureMipmapLimitSettings(string groupName) => default; public static void SetTextureMipmapLimitSettings(string groupName, TextureMipmapLimitSettings settings) { } public static string[] names => null; public static int GetQualityLevel() => 0; public static void SetQualityLevel(int index, bool applyExpensiveChanges) { } }
}
namespace UnityEngine.Playables
{
    // Sous-lot V2.9.2 : graphe d'animation des corps humains (dans Unity, SetInputWeight, SetTime, SetSpeed, Play, Pause, GetPlayState et
    // SetSourcePlayable sont des méthodes d'extension : même écriture à l'appel).
    public interface IPlayable { }
    public enum DirectorUpdateMode { DSPClock, GameTime, UnscaledGameTime, Manual }
    public enum PlayState { Paused, Playing }
    public struct PlayableGraph { public static PlayableGraph Create(string name) => default; public void SetTimeUpdateMode(DirectorUpdateMode mode) { } public void Play() { } public void Destroy() { } public bool IsValid() => false; public bool Connect<U, V>(U source, int sourceOutputPort, V destination, int destinationInputPort) where U : struct, IPlayable where V : struct, IPlayable => false; }
}
namespace UnityEngine.Animations
{
    public struct AnimationMixerPlayable : UnityEngine.Playables.IPlayable { public void SetSpeed(double speed) { } public static AnimationMixerPlayable Create(UnityEngine.Playables.PlayableGraph graph, int inputCount) => default; public void SetInputWeight(int inputIndex, float weight) { } }
    public struct AnimationClipPlayable : UnityEngine.Playables.IPlayable { public static AnimationClipPlayable Create(UnityEngine.Playables.PlayableGraph graph, UnityEngine.AnimationClip clip) => default; public void SetApplyFootIK(bool value) { } public void SetApplyPlayableIK(bool value) { } public double GetTime() => 0; public void SetTime(double time) { } public void SetSpeed(double speed) { } public void Play() { } public void Pause() { } public UnityEngine.Playables.PlayState GetPlayState() => default; }
    public struct AnimationPlayableOutput { public static AnimationPlayableOutput Create(UnityEngine.Playables.PlayableGraph graph, string name, UnityEngine.Animator target) => default; public void SetSourcePlayable<V>(V value) where V : struct, UnityEngine.Playables.IPlayable { } }
}
namespace UnityEngine.EventSystems
{
    public abstract class UIBehaviour : MonoBehaviour { public virtual bool IsActive() => false; public bool enabled { get; set; } }
    public class EventSystem : UIBehaviour { public static EventSystem current => null; public bool IsPointerOverGameObject() => false; public bool IsPointerOverGameObject(int pointerId) => false; public void RaycastAll(PointerEventData eventData, System.Collections.Generic.List<RaycastResult> raycastResults) { } }
    public struct RaycastResult { public GameObject gameObject { get; set; } public int sortingOrder; public int depth; }
    public abstract class BaseInputModule : UIBehaviour { }
    public class StandaloneInputModule : BaseInputModule { }
    public class PointerEventData { public PointerEventData(EventSystem eventSystem) { } public GameObject pointerDrag { get; set; } public Vector2 pressPosition { get; set; } public GameObject pointerEnter { get; set; } public enum InputButton { Left = 0, Right = 1, Middle = 2 } public InputButton button { get; set; } public int pointerId { get; set; } public Vector2 position { get; set; } public bool dragging { get; set; } }
    public interface IEventSystemHandler { }
    public interface IPointerClickHandler : IEventSystemHandler { void OnPointerClick(PointerEventData eventData); }
    public interface IPointerEnterHandler : IEventSystemHandler { void OnPointerEnter(PointerEventData eventData); }
    public interface IPointerUpHandler : IEventSystemHandler { void OnPointerUp(PointerEventData eventData); }
    public interface IPointerExitHandler : IEventSystemHandler { void OnPointerExit(PointerEventData eventData); }
    // Sous-lot V1.5 : glisser une compétence sur une place (souris et doigt).
    public interface IBeginDragHandler : IEventSystemHandler { void OnBeginDrag(PointerEventData eventData); }
    public interface IDragHandler : IEventSystemHandler { void OnDrag(PointerEventData eventData); }
    public interface IEndDragHandler : IEventSystemHandler { void OnEndDrag(PointerEventData eventData); }
    public interface IDropHandler : IEventSystemHandler { void OnDrop(PointerEventData eventData); }
}
namespace UnityEngine.UI
{
    using UnityEngine.EventSystems;
    public class Graphic : UIBehaviour { public virtual Color color { get; set; } public bool raycastTarget { get; set; } public RectTransform rectTransform => null; public virtual Material material { get; set; } }
    public class MaskableGraphic : Graphic { }
    public class Image : MaskableGraphic { public enum Type { Simple, Sliced, Tiled, Filled } public enum FillMethod { Horizontal, Vertical, Radial90, Radial180, Radial360 } public enum OriginHorizontal { Left, Right } public enum OriginVertical { Bottom, Top } public enum Origin360 { Bottom, Right, Top, Left } public Sprite sprite { get; set; } public Type type { get; set; } public FillMethod fillMethod { get; set; } public int fillOrigin { get; set; } public float fillAmount { get; set; } public bool fillClockwise { get; set; } public bool fillCenter { get; set; } }
    public class RawImage : MaskableGraphic { public Texture texture { get; set; } public Rect uvRect { get; set; } }
    public enum HorizontalWrapMode { Wrap, Overflow }
    public enum VerticalWrapMode { Truncate, Overflow }
    public class Text : MaskableGraphic { public Font font { get; set; } public int fontSize { get; set; } public bool resizeTextForBestFit { get; set; } public int resizeTextMinSize { get; set; } public int resizeTextMaxSize { get; set; } public TextAnchor alignment { get; set; } public HorizontalWrapMode horizontalOverflow { get; set; } public VerticalWrapMode verticalOverflow { get; set; } public bool supportRichText { get; set; } public virtual string text { get; set; } }
    public class Mask : UIBehaviour { public bool showMaskGraphic { get; set; } }
    public class RectMask2D : UIBehaviour { }
    public class GraphicRaycaster : UIBehaviour { }
    public class CanvasScaler : UIBehaviour { public enum ScaleMode { ConstantPixelSize, ScaleWithScreenSize, ConstantPhysicalSize } public enum ScreenMatchMode { MatchWidthOrHeight, Expand, Shrink } public ScaleMode uiScaleMode { get; set; } public Vector2 referenceResolution { get; set; } public ScreenMatchMode screenMatchMode { get; set; } public float matchWidthOrHeight { get; set; } }
    public class VertexHelper { public int currentVertCount => 0; public void PopulateUIVertex(ref UIVertex vertex, int i) { } public void SetUIVertex(UIVertex vertex, int i) { } }
    public abstract class BaseMeshEffect : UIBehaviour { public abstract void ModifyMesh(VertexHelper vh); }
    public class Shadow : BaseMeshEffect { public Color effectColor { get; set; } public Vector2 effectDistance { get; set; } public override void ModifyMesh(VertexHelper vh) { } }
    public class Outline : Shadow { }
}
namespace TMPro
{
    public enum TextAlignmentOptions { TopLeft, Top, TopRight, Left, Center, Right, BottomLeft, Bottom, BottomRight }
    public enum TextOverflowModes { Overflow, Ellipsis, Masking, Truncate, ScrollRect, Page, Linked }
    [Flags] public enum FontStyles { Normal = 0, Bold = 1, Italic = 2, Underline = 4, LowerCase = 8, UpperCase = 16, SmallCaps = 32 }
    public enum TextWrappingModes { NoWrap = 0, Normal = 1, PreserveWhitespace = 2, PreserveWhitespaceNoWrap = 3 }
    public struct VertexGradient { public VertexGradient(UnityEngine.Color topLeft, UnityEngine.Color topRight, UnityEngine.Color bottomLeft, UnityEngine.Color bottomRight) { } }
    public class TMP_Asset : UnityEngine.ScriptableObject { }
    public class TMP_FontAsset : TMP_Asset { public static TMP_FontAsset CreateFontAsset(UnityEngine.Font font) => null; public UnityEngine.Material material { get; set; } }
    public class TMP_Settings : UnityEngine.ScriptableObject { }
    public abstract class TMP_Text : UnityEngine.UI.MaskableGraphic { public virtual string text { get; set; } public bool enableAutoSizing { get; set; } public float fontSizeMin { get; set; } public float fontSizeMax { get; set; } public TMP_FontAsset font { get; set; } public float fontSize { get; set; } public TextAlignmentOptions alignment { get; set; } public float characterSpacing { get; set; } public TextOverflowModes overflowMode { get; set; } public FontStyles fontStyle { get; set; } public bool richText { get; set; } public TextWrappingModes textWrappingMode { get; set; } public bool enableVertexGradient { get; set; } public VertexGradient colorGradient { get; set; } public UnityEngine.Color32 outlineColor { get; set; } public float outlineWidth { get; set; } public virtual UnityEngine.Material fontMaterial { get; set; } public virtual UnityEngine.Material fontSharedMaterial { get; set; } public virtual void UpdateMeshPadding() { } public virtual UnityEngine.Vector2 GetPreferredValues(string text, float width, float height) => default; }
    public class TextMeshProUGUI : TMP_Text { }
}
namespace UnityEngine.Networking
{
    public sealed class DownloadHandler { public byte[] data => null; public string text => null; }
    public sealed class UnityWebRequestAsyncOperation : UnityEngine.AsyncOperation { }
    public sealed class UnityWebRequest : IDisposable { public enum Result { InProgress, Success, ConnectionError, ProtocolError, DataProcessingError } public static UnityWebRequest Get(string uri) => null; public UnityWebRequestAsyncOperation SendWebRequest() => null; public Result result => default; public string error => null; public DownloadHandler downloadHandler => null; public void Dispose() { } }
}
namespace UnityEngine.Rendering
{
    public enum VertexAttribute { Position, Normal, Tangent, Color, TexCoord0, TexCoord1 }
    // V3.29.2 : la rase campagne (CountryView) : des sommets serrés, posés d'un bloc.
    public enum VertexAttributeFormat { Float32, Float16, UNorm8, SNorm8 }
    public struct VertexAttributeDescriptor { public VertexAttributeDescriptor(VertexAttribute attribute, VertexAttributeFormat format, int dimension, int stream = 0) { } }
    [System.Flags] public enum MeshUpdateFlags { Default = 0, DontValidateIndices = 1, DontResetBoneBounds = 2, DontNotifyMeshUsers = 4, DontRecalculateBounds = 8 }
    public struct SubMeshDescriptor { public SubMeshDescriptor(int indexStart, int indexCount, UnityEngine.MeshTopology topology = UnityEngine.MeshTopology.Triangles) { } }
    public enum ShaderPropertyType { Color, Vector, Float, Range, Texture, Int }
    public struct ShaderTagId { public ShaderTagId(string name) { } public string name => ""; }
    // V2.12.5 : présent dans Unity (UnityEngine.Rendering.GraphicsTier) ; le bouchon fait voir à la CI toute ambiguïté avec un type du jeu.
    public enum GraphicsTier { Tier1 = 0, Tier2 = 1, Tier3 = 2 }
    public enum IndexFormat { UInt16 = 0, UInt32 = 1 }
    public enum AmbientMode { Skybox = 0, Trilight = 1, Flat = 3, Custom = 4 }
    public class VolumeComponent : ScriptableObject { public bool active; }
    public class VolumeParameter<T> { public T value { get; set; } public bool overrideState { get; set; } public void Override(T x) { } }
    public class FloatParameter : VolumeParameter<float> { }
    public sealed class ClampedFloatParameter : FloatParameter { }
    public sealed class TextureParameter : VolumeParameter<UnityEngine.Texture> { }
    public sealed class MinFloatParameter : FloatParameter { }
    public class ColorParameter : VolumeParameter<UnityEngine.Color> { }
    public sealed class VolumeProfile : ScriptableObject { public T Add<T>(bool overrides = false) where T : VolumeComponent => default; }
    public sealed class Volume : MonoBehaviour { public bool isGlobal { get; set; } public float priority { get; set; } public float weight { get; set; } public VolumeProfile sharedProfile { get; set; } }
    public abstract class RenderPipelineAsset : ScriptableObject { }
    public enum ReflectionProbeMode { Baked, Realtime, Custom }
    public enum ReflectionProbeRefreshMode { OnAwake, EveryFrame, ViaScripting }
    public enum ReflectionProbeTimeSlicingMode { AllFacesAtOnce, IndividualFaces, NoTimeSlicing }
    public enum ReflectionProbeClearFlags { Skybox = 1, SolidColor = 2 }
    public enum LightProbeUsage { Off, BlendProbes, UseProxyVolume, CustomProvided = 4 }   // V3.28.0 : enveloppe des dessous
    public enum ReflectionProbeUsage { Off, BlendProbes, BlendProbesAndSkybox, Simple }
    public enum ShadowCastingMode { Off, On, TwoSided, ShadowsOnly }
    public struct ShaderKeyword { public ShaderKeyword(string name) { } }
    public struct ShaderKeywordSet { public bool IsEnabled(ShaderKeyword keyword) => false; }
    public static class GraphicsSettings { public static UnityEngine.Object GetGraphicsSettings() => null; public static RenderPipelineAsset currentRenderPipeline => null; public static RenderPipelineAsset defaultRenderPipeline { get; set; } }
}
namespace UnityEngine.Rendering.Universal
{
    // Correctif du 27 octobre 2026 (essai de Damien) : ce nom existe aussi dans UnityEngine ; avec les deux espaces de noms ouverts, il faut le
    // qualifier, sinon Unity refuse de compiler (CS0104). Déclaré ici pour que la CI voie la même ambiguïté.
    public enum ShadowQuality { Disabled, HardShadows, SoftShadows }
    public abstract class ScriptableRendererFeature : ScriptableObject { }
    public abstract class ScriptableRendererData : ScriptableObject { public System.Collections.Generic.List<ScriptableRendererFeature> rendererFeatures => null; }
    public sealed class UniversalRendererData : ScriptableRendererData { public PostProcessData postProcessData; }
    public sealed class PostProcessData : ScriptableObject { }
    public enum TonemappingMode { None, Neutral, ACES }
    public sealed class TonemappingModeParameter : UnityEngine.Rendering.VolumeParameter<TonemappingMode> { }
    public sealed class Tonemapping : UnityEngine.Rendering.VolumeComponent { public TonemappingModeParameter mode; }
    public sealed class ColorAdjustments : UnityEngine.Rendering.VolumeComponent { public UnityEngine.Rendering.FloatParameter postExposure; public UnityEngine.Rendering.ClampedFloatParameter contrast; public UnityEngine.Rendering.ClampedFloatParameter saturation; public UnityEngine.Rendering.ColorParameter colorFilter; }
    public sealed class Bloom : UnityEngine.Rendering.VolumeComponent { public UnityEngine.Rendering.MinFloatParameter threshold; public UnityEngine.Rendering.MinFloatParameter intensity; }
    // V3.26.2 : table de couleurs (rendu des tons).
    public sealed class ColorLookup : UnityEngine.Rendering.VolumeComponent { public UnityEngine.Rendering.TextureParameter texture; public UnityEngine.Rendering.ClampedFloatParameter contribution; }
    public sealed class Vignette : UnityEngine.Rendering.VolumeComponent { public UnityEngine.Rendering.ClampedFloatParameter intensity; }
    // V3.24.3 : profondeur de champ du mode photo (flou gaussien).
    public enum DepthOfFieldMode { Off, Gaussian, Bokeh }
    public sealed class DepthOfFieldModeParameter : UnityEngine.Rendering.VolumeParameter<DepthOfFieldMode> { }
    public sealed class DepthOfField : UnityEngine.Rendering.VolumeComponent { public DepthOfFieldModeParameter mode; public UnityEngine.Rendering.MinFloatParameter gaussianStart; public UnityEngine.Rendering.MinFloatParameter gaussianEnd; }
    public sealed class UniversalAdditionalCameraData : MonoBehaviour { public bool renderPostProcessing { get; set; } }
    public static class CameraExtensions { public static UniversalAdditionalCameraData GetUniversalAdditionalCameraData(this Camera camera) => null; }
    public sealed class UniversalRenderPipelineAsset : RenderPipelineAsset { public static UniversalRenderPipelineAsset Create(ScriptableRendererData d = null) => null; public bool supportsCameraOpaqueTexture { get; set; } public int colorGradingLutSize { get; set; } }
}
namespace UnityEditor
{
    [AttributeUsage(AttributeTargets.Class)] public sealed class InitializeOnLoadAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Method)] public sealed class InitializeOnLoadMethodAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Method)] public sealed class MenuItem : Attribute { public MenuItem(string p) { } public MenuItem(string p, bool validate, int priority) { } }
    // Sous-lot V2.9.3 : fenêtre du vérificateur d'essai.
    public class EditorWindow : UnityEngine.ScriptableObject { public static T GetWindow<T>(string title) where T : EditorWindow => default; public static bool HasOpenInstances<T>() where T : EditorWindow => false; public UnityEngine.Vector2 minSize { get; set; } public void Show() { } public void Repaint() { } }
    public static class EditorGUILayout { public static UnityEngine.Vector2 BeginScrollView(UnityEngine.Vector2 scroll) => scroll; public static void EndScrollView() { } }
    public static class EditorStyles { public static UnityEngine.GUIStyle boldLabel => null; public static UnityEngine.GUIStyle miniLabel => null; public static UnityEngine.GUIStyle wordWrappedLabel => null; public static UnityEngine.GUIStyle wordWrappedMiniLabel => null; }
    public enum BuildTarget { iOS = 9, Android = 13, StandaloneWindows64 = 19 }
    public static class EditorUserBuildSettings { public static BuildTarget activeBuildTarget => BuildTarget.StandaloneWindows64; public static bool SwitchActiveBuildTarget(BuildTargetGroup group, BuildTarget target) => false; }
    public static class EditorPrefs { public static string GetString(string key, string defaultValue) => defaultValue; public static void SetString(string key, string value) { } }
    public static class SessionState { public static bool GetBool(string key, bool defaultValue) => defaultValue; public static void SetBool(string key, bool value) { } public static string GetString(string key, string defaultValue) => defaultValue; public static void SetString(string key, string value) { } }
    public static class ShaderUtil { }
    public static class EditorApplication { public delegate void CallbackFunction(); public static CallbackFunction delayCall; public static CallbackFunction update; public static bool isPlayingOrWillChangePlaymode => false; public static bool isCompiling => false; public static bool isUpdating => false; public static bool isPlaying { get; set; } public static double timeSinceStartup => 0; public static event System.Action<PlayModeStateChange> playModeStateChanged { add { } remove { } } }
    public enum PlayModeStateChange { EnteredEditMode, ExitingEditMode, EnteredPlayMode, ExitingPlayMode }
    public sealed class SceneAsset : UnityEngine.Object { }
    public static class BuildPipeline { public static bool isBuildingPlayer => false; public static UnityEditor.Build.Reporting.BuildReport BuildPlayer(BuildPlayerOptions options) => null; }
    // Sous-lot V2.64 : construction du jeu pour le PC.
    [System.Flags] public enum BuildOptions { None = 0, Development = 1 }
    // V3.23.19 : préparation avant le bouton de construction de la fenêtre de Unity.
    public class BuildPlayerWindow : EditorWindow { public static void RegisterBuildPlayerHandler(System.Action<BuildPlayerOptions> func) { } public static class DefaultBuildMethods { public static void BuildPlayer(BuildPlayerOptions options) { } } }
    public struct BuildPlayerOptions { public string[] scenes; public string locationPathName; public BuildTarget target; public BuildTargetGroup targetGroup; public BuildOptions options; }
    public sealed class EditorBuildSettingsScene { public EditorBuildSettingsScene(string path, bool enabled) { } public string path => ""; public bool enabled => false; }
    public static class EditorBuildSettings { public static EditorBuildSettingsScene[] scenes { get; set; } }
    public class AssetImporter : UnityEngine.Object { public struct SourceAssetIdentifier { public SourceAssetIdentifier(UnityEngine.Object asset) { } public SourceAssetIdentifier(System.Type type, string name) { } } public static AssetImporter GetAtPath(string p) => null; public string assetPath => ""; public void SaveAndReimport() { } public void AddRemap(SourceAssetIdentifier identifier, UnityEngine.Object externalObject) { } public bool RemoveRemap(SourceAssetIdentifier identifier) => false; public System.Collections.Generic.Dictionary<SourceAssetIdentifier, UnityEngine.Object> GetExternalObjectMap() => null; }
    [System.Flags] public enum ImportAssetOptions { Default = 0, ForceUpdate = 1 }
    public enum TextureImporterType { Default = 0, NormalMap = 1, Sprite = 8, SingleChannel = 10 }
    // V3.26.3 : images des façades (nombres, pas couleurs).
    public enum TextureImporterSingleChannelComponent { Alpha = 0, Red = 1 }
    public sealed class TextureImporterSettings { public TextureImporterType textureType { get; set; } public TextureImporterSingleChannelComponent singleChannelComponent { get; set; } public bool sRGBTexture { get; set; } public bool alphaIsTransparency { get; set; } public bool mipmapEnabled { get; set; } public bool ignoreMipmapLimit { get; set; } public bool streamingMipmaps { get; set; } public bool readable { get; set; } public UnityEngine.FilterMode filterMode { get; set; } public UnityEngine.TextureWrapMode wrapMode { get; set; } public int aniso { get; set; } public TextureImporterNPOTScale npotScale { get; set; } public static bool Equal(TextureImporterSettings a, TextureImporterSettings b) => false; }
    public enum TextureImporterNPOTScale { None = 0, ToNearest = 1, ToLarger = 2, ToSmaller = 3 }
    public enum TextureImporterCompression { Uncompressed = 0, Compressed = 1, CompressedHQ = 2, CompressedLQ = 3 }
    public class AssetPostprocessor { public string assetPath => ""; public AssetImporter assetImporter => null; public virtual uint GetVersion() => 0; }
    public sealed class TextureImporter : AssetImporter { public void ReadTextureSettings(TextureImporterSettings dest) { } public void SetTextureSettings(TextureImporterSettings src) { } public TextureImporterNPOTScale npotScale { get; set; } public TextureImporterCompression textureCompression { get; set; } public UnityEngine.FilterMode filterMode { get; set; } public TextureImporterType textureType { get; set; } public bool mipmapEnabled { get; set; } public bool sRGBTexture { get; set; } public UnityEngine.TextureWrapMode wrapMode { get; set; } public bool isReadable { get; set; } public bool alphaIsTransparency { get; set; } public bool mipMapsPreserveCoverage { get; set; } public float alphaTestReferenceValue { get; set; } public int maxTextureSize { get; set; } public bool ignoreMipmapLimit { get; set; } public string mipmapLimitGroupName { get; set; } public bool streamingMipmaps { get; set; } public void GetSourceTextureWidthAndHeight(out int width, out int height) { width = 0; height = 0; } public bool DoesSourceTextureHaveAlpha() => false; public TextureImporterPlatformSettings GetPlatformTextureSettings(string platform) => null; public void SetPlatformTextureSettings(TextureImporterPlatformSettings settings) { } }
    public sealed class TextureImporterPlatformSettings { public bool overridden { get; set; } public int maxTextureSize { get; set; } }
    public sealed class SerializedProperty { public float floatValue { get; set; } public int intValue { get; set; } public bool boolValue { get; set; } public long longValue { get; set; } public UnityEngine.Object objectReferenceValue { get; set; } public int arraySize { get; set; } public SerializedProperty GetArrayElementAtIndex(int i) => null; }
    public sealed class SerializedObject { public SerializedObject(UnityEngine.Object o) { } public SerializedProperty FindProperty(string name) => null; public bool ApplyModifiedPropertiesWithoutUndo() => false; public void CopyFromSerializedProperty(SerializedProperty prop) { } }
    public enum ModelImporterAnimationType { None, Legacy, Generic, Human }
    public sealed class ModelImporterClipAnimation { public float firstFrame { get; set; } public float lastFrame { get; set; } public string name { get; set; } public string takeName { get; set; } public bool loopTime { get; set; } public bool loopPose { get; set; } public UnityEngine.WrapMode wrapMode { get; set; } public bool lockRootRotation { get; set; } public bool lockRootHeightY { get; set; } public bool lockRootPositionXZ { get; set; } public bool keepOriginalOrientation { get; set; } public bool keepOriginalPositionY { get; set; } public bool keepOriginalPositionXZ { get; set; } }
    public enum ModelImporterAvatarSetup { NoAvatar, CreateFromThisModel, CopyFromOther }
    public sealed class ModelImporter : AssetImporter { public bool isReadable { get; set; } public ModelImporterAnimationType animationType { get; set; } public ModelImporterAvatarSetup avatarSetup { get; set; } public bool importAnimation { get; set; } public ModelImporterClipAnimation[] clipAnimations { get; set; } public ModelImporterClipAnimation[] defaultClipAnimations => null; public bool ExtractTextures(string folderPath) => false; }
    public enum AudioCompressionFormat { PCM = 0, Vorbis = 1, ADPCM = 2 }
    public struct AudioImporterSampleSettings { public UnityEngine.AudioClipLoadType loadType; public AudioCompressionFormat compressionFormat; public float quality; }
    public sealed class AudioImporter : AssetImporter { public AudioImporterSampleSettings defaultSampleSettings { get; set; } public bool forceToMono { get; set; } public bool ContainsSampleSettingsOverride(string platform) => false; public bool ClearSampleSettingOverride(string platform) => false; }
    public static class PrefabUtility { public static UnityEngine.Object InstantiatePrefab(UnityEngine.Object o) => null; public static UnityEngine.GameObject SaveAsPrefabAsset(UnityEngine.GameObject instance, string path) => null; public static T GetCorrespondingObjectFromSource<T>(T componentOrGameObject) where T : UnityEngine.Object => null; }
    public static class EditorUtility { public static UnityEngine.Object[] CollectDependencies(UnityEngine.Object[] roots) => roots; public static bool scriptCompilationFailed => false; public static bool DisplayDialog(string title, string message, string ok) => false; public static bool DisplayDialog(string title, string message, string ok, string cancel) => false; public static void OpenWithDefaultApp(string path) { } public static void RevealInFinder(string path) { } public static void SetDirty(UnityEngine.Object o) { } public static void DisplayProgressBar(string title, string info, float progress) { } public static void ClearProgressBar() { } public static void UnloadUnusedAssetsImmediate() { } }
    // V3.25.7 : poses calmes tirées des animations des bibliothèques.
    public struct EditorCurveBinding { public string path; public string propertyName; public System.Type type { get; set; } public static EditorCurveBinding FloatCurve(string inPath, System.Type inType, string inPropertyName) => default; }
    public class AnimationClipSettings { public bool loopTime { get; set; } }
    public static class AnimationUtility { public static EditorCurveBinding[] GetCurveBindings(UnityEngine.AnimationClip clip) => null; public static UnityEngine.AnimationCurve GetEditorCurve(UnityEngine.AnimationClip clip, EditorCurveBinding binding) => null; public static void SetEditorCurve(UnityEngine.AnimationClip clip, EditorCurveBinding binding, UnityEngine.AnimationCurve curve) { } public static AnimationClipSettings GetAnimationClipSettings(UnityEngine.AnimationClip clip) => null; public static void SetAnimationClipSettings(UnityEngine.AnimationClip clip, AnimationClipSettings srcClipInfo) { } }
    public static class AssetDatabase { public static string GetAssetPath(UnityEngine.Object o) => ""; public static void AddObjectToAsset(UnityEngine.Object o, UnityEngine.Object asset) { } public static bool TryGetGUIDAndLocalFileIdentifier(UnityEngine.Object o, out string guid, out long localId) { guid = ""; localId = 0; return false; } public static string[] FindAssets(string filter, string[] folders) => null; public static string GUIDToAssetPath(string guid) => ""; public static bool IsValidFolder(string p) => false; public static string CreateFolder(string a, string b) => ""; public static void CreateAsset(UnityEngine.Object o, string p) { } public static void SaveAssets() { } public static void Refresh() { } public static bool DeleteAsset(string p) => false; public static T LoadAssetAtPath<T>(string p) where T : UnityEngine.Object => default; public static UnityEngine.Object[] LoadAllAssetsAtPath(string p) => null; public static void ImportAsset(string p) { } public static void ImportAsset(string p, ImportAssetOptions options) { } public static void ImportPackage(string packagePath, bool interactive) { } public static void StartAssetEditing() { } public static void StopAssetEditing() { } public static string MoveAsset(string from, string to) => ""; public static string[] GetDependencies(string p, bool recursive) => null; public static string[] GetDependencies(string[] p, bool recursive) => null; public static UnityEngine.Hash128 GetAssetDependencyHash(string path) => default; }
}
namespace UnityEditor.PackageManager
{
    public sealed class PackageInfo { public static PackageInfo FindForAssetPath(string assetPath) => null; public string resolvedPath => ""; public string name => ""; }
}
namespace UnityEditor.SceneManagement
{
    public enum NewSceneSetup { EmptyScene, DefaultGameObjects }
    public enum NewSceneMode { Single, Additive }
    public static class EditorSceneManager
    {
        public static UnityEngine.SceneManagement.Scene NewScene(NewSceneSetup setup, NewSceneMode mode) => default;
        public static bool SaveScene(UnityEngine.SceneManagement.Scene scene, string path) => false;
        public static bool CloseScene(UnityEngine.SceneManagement.Scene scene, bool remove) => false;
        public static UnityEngine.SceneManagement.Scene OpenScene(string path) => default;
        public static bool SaveCurrentModifiedScenesIfUserWantsTo() => false;
    }
}
namespace UnityEngine.SceneManagement
{
    public struct Scene { public string path => ""; public bool isDirty => false; public UnityEngine.GameObject[] GetRootGameObjects() => null; }
    public static class SceneManager { public static Scene GetActiveScene() => default; public static int sceneCount => 0; }
}
namespace UnityEditor.Rendering
{
    public struct ShaderSnippetData { public string passName => ""; }
    public struct ShaderCompilerData { public UnityEngine.Rendering.ShaderKeywordSet shaderKeywordSet => default; }
}
namespace UnityEditor.Build.Reporting
{
    public sealed class BuildReport { public BuildSummary summary => default; }
    public enum BuildResult { Unknown = 0, Succeeded = 1, Failed = 2, Cancelled = 3 }
    public struct BuildSummary { public BuildResult result; public ulong totalSize; public int totalErrors; }
}
namespace UnityEditor.Build
{
    public interface IOrderedCallback { int callbackOrder { get; } }
    public interface IPreprocessBuildWithReport : IOrderedCallback { void OnPreprocessBuild(UnityEditor.Build.Reporting.BuildReport report); }
    public interface IPostprocessBuildWithReport : IOrderedCallback { void OnPostprocessBuild(UnityEditor.Build.Reporting.BuildReport report); }
    public interface IPreprocessShaders : IOrderedCallback { void OnProcessShader(UnityEngine.Shader shader, UnityEditor.Rendering.ShaderSnippetData snippet, System.Collections.Generic.IList<UnityEditor.Rendering.ShaderCompilerData> data); }
    public class BuildFailedException : Exception { public BuildFailedException(string message) : base(message) { } }
}
namespace UnityEditor.Build
{
    public sealed class NamedBuildTarget { public static NamedBuildTarget Unknown => null; public static NamedBuildTarget Android => null; }
}
namespace UnityEditor
{
    public enum BuildTargetGroup { Unknown = 0, Standalone = 1, Android = 7 }
    public enum IconKind { Any = -1, Application = 0 }
    public class PlatformIconKind { }
    public class PlatformIcon { public int maxLayerCount => 1; public UnityEngine.Texture2D GetTexture(int layer) => null; public void SetTexture(UnityEngine.Texture2D texture, int layer) { } }
    public static class PlayerSettings
    { public static string companyName { get; set; } public static string productName { get; set; } public static bool enableFrameTimingStats { get; set; }
        public static UnityEngine.Texture2D[] GetIcons(UnityEditor.Build.NamedBuildTarget target, IconKind kind) => null;
        public static void SetIcons(UnityEditor.Build.NamedBuildTarget target, UnityEngine.Texture2D[] icons, IconKind kind) { }
        public static PlatformIcon[] GetPlatformIcons(UnityEditor.Build.NamedBuildTarget target, PlatformIconKind kind) => null;
        public static void SetPlatformIcons(UnityEditor.Build.NamedBuildTarget target, PlatformIconKind kind, PlatformIcon[] icons) { }
    }
}
namespace UnityEngine
{
    public class RenderTexture : Texture { public RenderTexture(int width, int height, int depth) { } public void Release() { } public static RenderTexture active { get; set; } public static RenderTexture GetTemporary(int width, int height, int depthBuffer) => null; public static RenderTexture GetTemporary(int width, int height, int depthBuffer, RenderTextureFormat format, RenderTextureReadWrite readWrite) => null; public static void ReleaseTemporary(RenderTexture temp) { } }
}
namespace Unity.Profiling
{
    public struct ProfilerCategory { public static ProfilerCategory Render => default; }
    public struct ProfilerRecorder : System.IDisposable { public static ProfilerRecorder StartNew(ProfilerCategory category, string statName, int capacity = 1) => default; public bool Valid => false; public long LastValue => 0; public void Dispose() { } }
}

namespace UnityEngine.Profiling
{
    public static class Profiler { public static string logFile { get; set; } public static bool enableBinaryLog { get; set; } public static bool enabled { get; set; } public static int maxUsedMemory { get; set; } public static long GetRuntimeMemorySizeLong(UnityEngine.Object o) => 0; public static long GetTotalAllocatedMemoryLong() => 0; public static long GetTotalReservedMemoryLong() => 0; public static long GetAllocatedMemoryForGraphicsDriver() => 0; }
}

namespace UnityEditorInternal
{
    public static class ProfilerDriver
    {
        public static bool LoadProfile(string filename, bool keepExistingData) => false;
        public static int firstFrameIndex => 0;
        public static int lastFrameIndex => 0;
        public static UnityEditor.Profiling.HierarchyFrameDataView GetHierarchyFrameDataView(int frameIndex, int threadIndex, UnityEditor.Profiling.HierarchyFrameDataView.ViewModes viewMode, int sortColumn, bool sortAscending) => null;
    }
}

namespace UnityEditor.Profiling
{
    public sealed class HierarchyFrameDataView : System.IDisposable
    {
        [System.Flags] public enum ViewModes { Default = 0, MergeSamplesWithTheSameName = 1 }
        public const int columnTotalTime = 2;
        public const int columnSelfTime = 4;
        public bool valid => false;
        public float frameTimeMs => 0;
        public string threadName => "";
        public int GetRootItemID() => 0;
        public void GetItemChildren(int id, System.Collections.Generic.List<int> children) { }
        public string GetItemName(int id) => "";
        public float GetItemColumnDataAsFloat(int id, int column) => 0;
        public void Dispose() { }
    }
}
