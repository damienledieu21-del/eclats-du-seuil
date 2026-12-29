using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Sous-lot V2.9.1 (demande de Damien du 7 novembre 2026 : « échos fantômes ») : le rendu spectral des échos (<see cref="EchoLooks.Of"/> :
    /// bêtes revenues, échos de la nuit et des failles, loup blanc, Écho de la Rupture). Chaque matériau du modèle passe sur le shader
    /// « EdS/Echo » (une copie par matériau d'origine et par sorte d'écho, partagée par tous les échos) ; la dissolution, la solidité et
    /// l'éclat de chaque écho passent par un bloc de propriétés (aucune copie par écho). L'écho se forme en braises à son apparition, se défait
    /// en braises à sa mort, laisse quelques lueurs derrière lui quand il bouge. Sans le shader (absent, non pris en charge, rendu sans URP),
    /// <see cref="Dress"/> rend faux et l'arène garde le loup pâle de la V2.1 : un écho ne devient jamais invisible. Affichage seulement.
    /// V3.23.26 (décision de Damien du 19 décembre 2026, direction artistique du sujet 49) : un Écho de la brume (<see cref="EchoKind.Mist"/>)
    /// est un souvenir en morceaux : des silhouettes figées de lui le suivent et s'effacent (son modèle cuit en maillage toutes les
    /// <see cref="EchoLooks.RepeatEvery"/> s, dessiné avec son propre matériau d'écho, au plus <see cref="EchoLooks.Repeats"/> selon la
    /// machine), il « saute » par moments (<see cref="EchoLooks.Jump"/> : il pâlit et une copie de lui se montre décalée) et perd des éclats
    /// violets (<see cref="EchoLooks.ShardRate"/>). Les maillages des silhouettes sont faits une fois par écho et réutilisés.
    /// </summary>
    public sealed class EchoGhosts
    {
        /// <summary>Matériau modèle emporté dans le jeu construit (<c>EdsBuildShaders</c>).</summary>
        public const string MaterialName = "EdsEcho";

        private static Material _template;
        private static bool _templateLoaded;

        // Relecture de la PR #115 : identifiants des propriétés pris une fois.
        private static readonly int DissolveId = Shader.PropertyToID("_Dissolve"), SolidityId = Shader.PropertyToID("_Solidity"),
            GlowId = Shader.PropertyToID("_Glow"), SeedId = Shader.PropertyToID("_Seed"), HeightId = Shader.PropertyToID("_Height");

        /// <summary>Écart en deçà duquel le bloc de propriétés n'est pas renvoyé (relecture de la PR #115).</summary>
        private const float Epsilon = 0.004f;

        private sealed class Ghost
        {
            public EchoKind Kind;
            public Renderer[] Renderers;
            public Material[][] Materials;   // V3.23.26 (relecture de la PR #399) : matériaux d'écho de chaque rendu, gardés (aucun tableau par image)
            public MaterialPropertyBlock Block;
            public float Seed;
            public float Height;
            public float Shown = -1f;   // secondes depuis la première apparition (-1 : jamais vu)
            public float Dead = -1f;    // secondes depuis la mort (-1 : vivant)
            public Vector3 Last;
            public float Trail;
            public Color Ember;
            public float SentDissolve = -1f, SentSolidity = -1f, SentGlow = -1f;   // valeurs déjà envoyées (-1 : rien d'envoyé)
            public int Seen;
            // V3.23.26 : silhouettes répétées d'un Écho de la brume (vide pour les autres sortes).
            public Repeat[] Repeats;
            public int NextRepeat;
            public float SinceRepeat;
            public float Shards;
            public float Clock;
            public float Solidity;
            public float Flash;   // V3.27.0 : éclat d'un coup reçu (1 : à l'impact)
        }

        /// <summary>V3.23.26 : une silhouette figée d'un Écho de la brume : un maillage cuit par rendu, sa pose, son âge.</summary>
        private sealed class Repeat
        {
            public Mesh[] Meshes;
            public Matrix4x4[] Poses;
            public float Age = -1f;   // -1 : pas encore cuite
            public Vector3 Offset;
            public float Jump;   // décalage du saut cuit (m)
            public MaterialPropertyBlock Block;
            public Mesh[] Shared;   // maillages des rendus non animés (ceux du modèle, jamais détruits ici)
        }

        private readonly Dictionary<string, Ghost> _ghosts = new Dictionary<string, Ghost>();
        private readonly Dictionary<(Material, EchoKind), Material> _materials = new Dictionary<(Material, EchoKind), Material>();
        private readonly bool _mobile = Application.isMobilePlatform;
        private readonly List<string> _gone = new List<string>();
        private readonly List<Repeat[]> _ownedMeshes = new List<Repeat[]>();   // V3.23.26 : maillages des silhouettes, détruits avec les échos
        private int _frame;

        /// <summary>Le matériau modèle du shader des échos, ou null s'il manque ou n'est pas pris en charge.</summary>
        public static Material Template
        {
            get
            {
                if (_templateLoaded) return _template;
                _templateLoaded = true;
                // Relecture de la PR #115 : le shader n'a qu'un sous-shader pour URP (« FallBack Off ») ; hors d'URP ou non pris en charge, il
                // ne dessinerait rien (ou en rose) : pas de modèle, l'écho garde sa teinte pâle de la V2.1.
                if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null) return _template = null;
                Material loaded = Resources.Load<Material>(MaterialName);
                if (loaded != null && loaded.shader != null && loaded.shader.isSupported) _template = loaded;
                else
                {
                    Shader shader = Shader.Find("EdS/Echo");
                    if (shader != null && shader.isSupported) _template = new Material(shader);
                }
                return _template;
            }
        }

        /// <summary>Oublie tous les échos et détruit leurs matériaux (nouveau combat).</summary>
        public void Clear()
        {
            foreach (Material m in _materials.Values)
                if (m != null) Object.Destroy(m);
            _materials.Clear();
            _ghosts.Clear();
            FreeRepeats();
        }

        /// <summary>V3.23.26 : détruit les maillages des silhouettes répétées.</summary>
        private void FreeRepeats()
        {
            foreach (Repeat[] set in _ownedMeshes)
                foreach (Repeat r in set)
                    foreach (Mesh m in r.Meshes)
                        if (m != null) Object.Destroy(m);
            _ownedMeshes.Clear();
        }

        /// <summary>Le combattant <paramref name="id"/> est-il habillé en écho fantôme ?</summary>
        public bool Has(string id) => id != null && _ghosts.ContainsKey(id);

        /// <summary>V3.27.0 : l'écho frappé brille un instant plus fort (son bloc de propriétés est déjà le sien : aucun de plus).</summary>
        public void Flash(string id, float level)
        {
            if (id != null && _ghosts.TryGetValue(id, out Ghost g)) g.Flash = Mathf.Max(g.Flash, level);
        }

        /// <summary>
        /// Habille <paramref name="body"/> (tous ses rendus, modèle compris) en écho de sorte <paramref name="kind"/> ; faux sans le shader
        /// (rien n'est changé). <paramref name="height"/> : hauteur du corps (m), pour que la dissolution parte de la tête.
        /// </summary>
        public bool Dress(string id, GameObject body, EchoKind kind, float height)
        {
            Material template = Template;
            if (template == null || kind == EchoKind.None || body == null) return false;
            EchoStyle style = EchoLooks.Style(kind);
            var renderers = new List<Renderer>();
            var kept = new List<Material[]>();
            foreach (Renderer renderer in body.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is ParticleSystemRenderer) continue;
                Material[] materials = renderer.sharedMaterials;   // les matériaux d'origine ne sont jamais modifiés
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] != null) materials[i] = GhostOf(materials[i], kind, style, template);
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // un écho n'a pas d'ombre
                renderer.receiveShadows = false;
                renderers.Add(renderer);
                kept.Add(materials);
            }
            var ghost = new Ghost
            {
                Kind = kind,
                Renderers = renderers.ToArray(),
                Materials = kept.ToArray(),
                Block = new MaterialPropertyBlock(),
                Seed = StyleRules.Variant(id, 1000) / 37f,
                Height = Mathf.Max(0.4f, height),
                Last = body.transform.position,
                Ember = Rgb(style.Ember),
                Seen = _frame,
            };
            // V3.23.26 : un Écho de la brume a ses silhouettes répétées (et une de plus pour le saut).
            int repeats = EchoLooks.Repeats(kind, DeviceQuality.Tier);
            if (repeats > 0)
            {
                ghost.Repeats = new Repeat[repeats + 1];
                for (int i = 0; i < ghost.Repeats.Length; i++)
                {
                    var r = new Repeat { Meshes = new Mesh[ghost.Renderers.Length], Poses = new Matrix4x4[ghost.Renderers.Length], Block = new MaterialPropertyBlock() };
                    r.Block.SetFloat(SeedId, ghost.Seed + i);
                    r.Block.SetFloat(HeightId, ghost.Height);
                    r.Block.SetFloat(DissolveId, 0f);
                    ghost.Repeats[i] = r;
                }
                _ownedMeshes.Add(ghost.Repeats);
            }
            ghost.Block.SetFloat(SeedId, ghost.Seed);
            ghost.Block.SetFloat(HeightId, ghost.Height);
            ghost.Block.SetFloat(DissolveId, 1f);   // invisible jusqu'à sa formation
            _ghosts[id] = ghost;
            return true;
        }

        private Material GhostOf(Material source, EchoKind kind, EchoStyle style, Material template)
        {
            if (_materials.TryGetValue((source, kind), out Material shared) && shared != null) return shared;
            var m = new Material(template) { name = source.name + " (écho)" };
            string map = source.HasProperty("_BaseMap") ? "_BaseMap" : source.HasProperty("_MainTex") ? "_MainTex" : null;
            Texture texture = map != null ? source.GetTexture(map) : null;
            if (texture != null)
            {
                m.SetTexture("_BaseMap", texture);
                m.SetTextureScale("_BaseMap", source.GetTextureScale(map));
                m.SetTextureOffset("_BaseMap", source.GetTextureOffset(map));
            }
            // Poils et feuilles découpés : la même découpe (sinon les cartes de poils deviendraient des plaques). Relecture de la PR #115 : un
            // matériau d'URP en fondu (« _Surface » à 1 : poils en transparence) est découpé à 0,3 (le shader des échos n'a pas de fondu
            // propre à la texture) ; un matériau d'un autre shader sans découpe reste plein (limite, UNITY.md).
            bool clipped = source.HasProperty("_AlphaClip") && source.GetFloat("_AlphaClip") > 0.5f && source.HasProperty("_Cutoff");
            bool blended = source.HasProperty("_Surface") && source.GetFloat("_Surface") > 0.5f;
            m.SetFloat("_Cutoff", clipped ? source.GetFloat("_Cutoff") : blended ? 0.3f : 0f);
            m.SetColor("_Tint", Rgb(style.Body));
            m.SetColor("_RimColor", Rgb(style.Rim));
            m.SetColor("_EdgeColor", Rgb(style.Ember) * 1.6f);
            m.SetFloat("_RimPower", (float)style.RimPower);
            m.SetFloat("_Flicker", (float)style.Flicker);
            m.renderQueue = 3000;
            _materials[(source, kind)] = m;
            return m;
        }

        /// <summary>
        /// À chaque image, pour un écho habillé : dissolution (apparition, mort), solidité (sorte, vie, nuit, palier de la cicatrice sous lui),
        /// éclat, braises et traînée. <paramref name="night"/> : de 0 (jour) à 1 (nuit) ; <paramref name="deltaTime"/> : 0 en pause.
        /// </summary>
        public void Update(string id, GameObject body, bool dead, double health, int scarStage, float night, Effects effects, float deltaTime)
        {
            if (body == null || !_ghosts.TryGetValue(id, out Ghost g)) return;
            g.Seen = _frame;
            if (!body.activeSelf) return;
            Vector3 feet = body.transform.position - Vector3.up * ArenaView.FeetOffset;
            if (g.Shown < 0f)
            {
                g.Shown = 0f;
                g.Last = body.transform.position;
                if (!dead) effects?.EchoForm(feet, g.Height, g.Ember);
            }
            else g.Shown += deltaTime;
            if (dead && g.Dead < 0f)
            {
                g.Dead = 0f;
                effects?.EchoEmbers(feet, g.Height, g.Ember);
            }
            else if (dead) g.Dead += deltaTime;
            else g.Dead = -1f;
            float dissolve = (float)EchoLooks.Dissolve(g.Shown, g.Dead >= 0f ? g.Dead : (double?)null);
            float solidity = (float)EchoLooks.Solidity(g.Kind, health, scarStage, night);
            // V3.23.26 : l'Écho de la brume « saute » : il pâlit le temps du saut, sa copie se montre à côté (MistRepeats).
            g.Clock += deltaTime;
            float jump = g.Repeats != null && !dead ? (float)EchoLooks.Jump(g.Kind, g.Seed, g.Clock) : 0f;
            g.Solidity = solidity;
            if (jump != 0f) solidity *= 0.3f;
            float glow = (float)EchoLooks.Glow(scarStage, night) * (1f + 1.5f * g.Flash);
            if (g.Flash > 0f) g.Flash = Mathf.Max(0f, g.Flash - deltaTime / Mathf.Max(0.02f, (float)HitTrial.Table[ImpactValue.FlashSeconds]));
            // Relecture de la PR #115 : le bloc n'est renvoyé que si une valeur a bougé (un écho formé, immobile, de jour : rien par image).
            if (Mathf.Abs(dissolve - g.SentDissolve) > Epsilon || Mathf.Abs(solidity - g.SentSolidity) > Epsilon || Mathf.Abs(glow - g.SentGlow) > Epsilon
                || (dissolve != g.SentDissolve && (dissolve == 0f || dissolve == 1f)))
            {
                g.Block.SetFloat(DissolveId, dissolve);
                g.Block.SetFloat(SolidityId, solidity);
                g.Block.SetFloat(GlowId, glow);
                for (int i = 0; i < g.Renderers.Length; i++)
                    if (g.Renderers[i] != null) g.Renderers[i].SetPropertyBlock(g.Block);
                g.SentDissolve = dissolve;
                g.SentSolidity = solidity;
                g.SentGlow = glow;
            }
            if (g.Repeats != null) MistRepeats(g, body, dead, dissolve, glow, jump, effects, deltaTime);
            // Traînée : quelques lueurs là où il passe, seulement quand il bouge (discret en combat).
            Vector3 at = body.transform.position;
            float moved = (at - g.Last).magnitude;
            g.Last = at;
            if (dead || effects == null || deltaTime <= 0f || moved < 0.002f) return;
            g.Trail += deltaTime * (float)EchoLooks.TrailRate(g.Kind, night, _mobile);
            while (g.Trail >= 1f)
            {
                g.Trail -= 1f;
                effects.Wisp(feet + Vector3.up * (g.Height * 0.5f), g.Ember);
            }
        }

        /// <summary>
        /// V3.23.26 : silhouettes répétées, saut et éclats d'un Écho de la brume. Toutes les <see cref="EchoLooks.RepeatEvery"/> s (pas en
        /// pause, vivant, formé), la plus ancienne silhouette reçoit la pose du moment (maillage cuit pour un modèle animé, celui du modèle
        /// sinon) ; chaque silhouette vivante est dessinée avec le matériau d'écho de son rendu, sa solidité baissant avec l'âge. Pendant un
        /// saut, la dernière place (réservée) montre l'écho entier, décalé de côté.
        /// </summary>
        private void MistRepeats(Ghost g, GameObject body, bool dead, float dissolve, float glow, float jump, Effects effects, float deltaTime)
        {
            int count = g.Repeats.Length - 1;   // la dernière place sert au saut
            bool formed = !dead && dissolve <= 0.001f;
            if (formed && deltaTime > 0f)
            {
                g.SinceRepeat += deltaTime;
                if (g.SinceRepeat >= EchoLooks.RepeatEvery)
                {
                    g.SinceRepeat = 0f;
                    Bake(g, g.Repeats[g.NextRepeat], Vector3.zero);
                    g.NextRepeat = (g.NextRepeat + 1) % count;
                }
                // Éclats violets : ils se détachent du corps, au hasard de sa hauteur.
                g.Shards += deltaTime * (float)EchoLooks.ShardRate(g.Kind, _mobile);
                while (g.Shards >= 1f && effects != null)
                {
                    g.Shards -= 1f;
                    float a = Mathf.Repeat(g.Clock * 7.13f + g.Seed, 1f) * Mathf.PI * 2f;
                    Vector3 feet = body.transform.position - Vector3.up * ArenaView.FeetOffset;
                    effects.Wisp(feet + new Vector3(Mathf.Cos(a) * 0.35f, g.Height * (0.25f + Mathf.Repeat(g.Clock * 3.7f, 0.7f)), Mathf.Sin(a) * 0.35f), Violet);
                }
            }
            for (int i = 0; i < count; i++)
            {
                Repeat r = g.Repeats[i];
                if (r.Age < 0f) continue;
                if (deltaTime > 0f) r.Age += deltaTime;
                float s = (float)EchoLooks.RepeatSolidity(r.Age, g.Solidity);
                if (s <= 0.002f || dead) continue;
                Draw(g, r, s, glow);
            }
            Repeat leap = g.Repeats[count];
            if (jump != 0f && formed)
            {
                Vector3 side = body.transform.right * jump;
                if (leap.Age < 0f || leap.Jump != jump) { Bake(g, leap, side); leap.Jump = jump; }
                Draw(g, leap, g.Solidity, glow);
            }
            else leap.Age = -1f;
        }

        private static readonly Color Violet = new Color(0.78f, 0.38f, 1f);

        private static void Bake(Ghost g, Repeat r, Vector3 offset)
        {
            r.Age = 0f;
            r.Offset = offset;
            for (int i = 0; i < g.Renderers.Length; i++)
            {
                Renderer renderer = g.Renderers[i];
                if (renderer == null || !renderer.enabled) { r.Poses[i] = default; continue; }
                Mesh mesh = null;
                if (renderer is SkinnedMeshRenderer skinned)
                {
                    if (r.Meshes[i] == null) r.Meshes[i] = new Mesh { name = "Écho de la brume (silhouette)" };
                    skinned.BakeMesh(r.Meshes[i]);
                    mesh = r.Meshes[i];
                    // Le maillage cuit est dans le repère du rendu, sans son échelle : la pose la remet (relecture de la PR #399 : StyleLook
                    // met l'écho à sa taille par l'échelle de ses parents ; sans elle, la silhouette aurait la taille native du modèle).
                    Transform t = renderer.transform;
                    r.Poses[i] = Matrix4x4.TRS(t.position + offset, t.rotation, t.lossyScale);
                }
                else if (renderer.GetComponent<MeshFilter>() is MeshFilter filter && filter.sharedMesh != null)
                {
                    mesh = filter.sharedMesh;
                    r.Meshes[i] = null;
                    r.Poses[i] = Matrix4x4.TRS(offset, Quaternion.identity, Vector3.one) * renderer.transform.localToWorldMatrix;
                    r.Shared = r.Shared ?? new Mesh[g.Renderers.Length];
                    r.Shared[i] = mesh;
                }
            }
        }

        private static void Draw(Ghost g, Repeat r, float solidity, float glow)
        {
            r.Block.SetFloat(SolidityId, solidity);
            r.Block.SetFloat(GlowId, glow);
            for (int i = 0; i < g.Renderers.Length; i++)
            {
                Renderer renderer = g.Renderers[i];
                Mesh mesh = r.Meshes[i] != null ? r.Meshes[i] : r.Shared != null ? r.Shared[i] : null;
                if (renderer == null || mesh == null) continue;
                Material[] materials = g.Materials[i];
                int layer = renderer.gameObject.layer;
                for (int sub = 0; sub < mesh.subMeshCount && sub < materials.Length; sub++)
                    if (materials[sub] != null) Graphics.DrawMesh(mesh, r.Poses[i], materials[sub], layer, null, sub, r.Block);
            }
        }

        /// <summary>
        /// Relecture de la PR #115 : le combattant n'est plus là (pas encore arrivé, parti, retiré) : il rejouera sa formation à son retour.
        /// </summary>
        public void Absent(string id)
        {
            if (id == null || !_ghosts.TryGetValue(id, out Ghost g)) return;
            g.Seen = _frame;
            if (g.Shown < 0f && g.Dead < 0f) return;
            g.Shown = -1f;
            g.Dead = -1f;
            g.Trail = 0f;
            if (g.Repeats != null) foreach (Repeat r in g.Repeats) r.Age = -1f;   // V3.23.26 : plus de silhouettes d'un écho parti
            g.Block.SetFloat(DissolveId, 1f);
            for (int i = 0; i < g.Renderers.Length; i++)
                if (g.Renderers[i] != null) g.Renderers[i].SetPropertyBlock(g.Block);
            g.SentDissolve = 1f;
        }

        /// <summary>Début d'une image : les échos seront marqués vus par <see cref="Update"/> ou <see cref="Absent"/>.</summary>
        public void BeginFrame() => _frame++;

        /// <summary>
        /// Relecture de la PR #115 : fin d'une image : les échos que le combat ne montre plus (identité disparue du moteur, corps détruit)
        /// sont oubliés aussitôt (sans allocation tant que rien ne disparaît).
        /// </summary>
        public void EndFrame()
        {
            _gone.Clear();
            foreach (KeyValuePair<string, Ghost> pair in _ghosts)
                if (pair.Value.Seen != _frame) _gone.Add(pair.Key);
            for (int i = 0; i < _gone.Count; i++)
            {
                // V3.23.26 : les maillages des silhouettes d'un écho oublié sont détruits avec lui.
                Repeat[] set = _ghosts[_gone[i]].Repeats;
                if (set != null)
                {
                    foreach (Repeat r in set)
                        foreach (Mesh m in r.Meshes)
                            if (m != null) Object.Destroy(m);
                    _ownedMeshes.Remove(set);
                }
                _ghosts.Remove(_gone[i]);
            }
        }

        private static Color Rgb((double R, double G, double B) c) => new Color((float)c.R, (float)c.G, (float)c.B);
    }
}
