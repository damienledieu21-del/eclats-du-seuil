using System.Collections.Generic;
using System.Threading.Tasks;
using EdS.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace EdS.Game
{
    /// <summary>
    /// V3.29.2 (mission « collines » du 30 décembre 2026) : montre la rase campagne (<see cref="Countryside"/>) : un dessin par carreau proche, un par bloc lointain, deux
    /// matières (« EdS/Campagne » de près et de loin), la teinte des parcelles sur le sol et l'herbe (<c>CampagneSol.hlsl</c>). Tout se calcule sur un fil à part, un
    /// morceau à la fois ; le fil du jeu n'en pose qu'un par image. Aucune allocation tant que la caméra ne change pas de carreau. Aucune collision, aucun objet du
    /// jeu : un décor que l'on traverse. Rien sur téléphone, dans l'Envers, à l'abri, ou sans le shader : les cases gardent alors leurs arbres simples.
    /// </summary>
    public static class CountryView
    {
        private static readonly int LeavesId = Shader.PropertyToID("_EdsCampagneFeuilles"), SpeciesId = Shader.PropertyToID("_EdsCampagneEssences"), EyeId = Shader.PropertyToID("_EdsCampagneOeil"),
            HeroId = Shader.PropertyToID("_EdsCampagneHeros"), TintId = Shader.PropertyToID("_EdsCampagneTeinte"), PlaceId = Shader.PropertyToID("_EdsCampagnePlace"),
            ForceId = Shader.PropertyToID("_EdsCampagneForce"), FarId = Shader.PropertyToID("_Loin");

        private static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float16, 4),
        };

        private const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;

        /// <summary>Rayon (m) dégagé entre la caméra et le héros : les feuilles s'y replient.</summary>
        private const float ClearRadius = 1.7f;

        /// <summary>Un morceau posé.</summary>
        private sealed class Shown
        {
            public GameObject Object;
            public MeshRenderer Renderer;
            public Mesh Mesh;
            public string Forest;   // la fenêtre d'après laquelle ses arbres de forêt ont été choisis ; null : pas de forêt
        }

        private static bool _known, _ready;
        private static bool _hidden = true;   // à l'abri, dans l'Envers : vrai même avant que la racine existe
        private static Material _near, _far;
        private static CountryProfile _profile;

        private static GameObject _root;
        private static string _key;
        private static Task<Countryside> _planning;
        private static Countryside _country;
        private static CountryStream _stream;
        private static readonly Dictionary<CountryStream.Piece, Shown> Pieces = new Dictionary<CountryStream.Piece, Shown>();
        private static readonly Stack<Shown> Spare = new Stack<Shown>();
        private static readonly CountryMesh Buffer = new CountryMesh();   // au fil de calcul pendant une construction, au fil du jeu ensuite
        private static Task<bool> _building;
        private static CountryStream.Piece _piece;
        private static string _pieceForest;

        private static (double, double, double, double)? _hole;
        private static double _zoneForest = -1;
        private static string _window = string.Empty;

        private static Task<byte[][]> _leaves;
        private static Texture2D _leafPicture, _tintPicture;
        private static Task<byte[]> _tinting;
        private static float _force, _relay;
        private static readonly float[] Colors = new float[CountryPalette.Species * 4];
        private static readonly Vector4[] Species = new Vector4[CountryPalette.Species];
        private static int _season = -1;
        private static float _blend = -1f;

        /// <summary>La campagne sait-elle se dessiner sur cette machine ? Lu une fois (machine, shader, sol de la V3.26.5 dont elle prend les images).</summary>
        internal static bool Ready
        {
            get
            {
                if (_known) return _ready;
                _known = true;
                _profile = CountryProfile.For(Application.isMobilePlatform ? DeviceTier.Phone : DeviceQuality.Tier);
                if (_profile == null || !GroundSkin.On) return _ready = false;
                _near = StyleWorld.GameMaterial(CountryProfile.MaterialName, CountryProfile.ShaderName);
                _far = StyleWorld.GameMaterial(CountryProfile.MaterialName, CountryProfile.ShaderName);
                _ready = _near != null && _far != null;
                if (!_ready)
                {
                    Debug.LogWarning("Campagne : shader « " + CountryProfile.ShaderName + " » absent ou refusé par la carte graphique ; les cases gardent leurs arbres simples.");
                    return false;
                }
                _near.name = "Campagne de près";
                _far.name = "Campagne de loin";
                _near.SetFloat(FarId, 0f);
                _far.SetFloat(FarId, 1f);
                return true;
            }
        }

        /// <summary>La campagne dessine-t-elle les forêts de la carte <paramref name="envers"/> (faux : la surface) à la place des cases ?</summary>
        internal static bool Draws(bool envers) => !envers && Ready;

        /// <summary>
        /// La zone montrée : la carte de l'aire entière <paramref name="whole"/> sur <paramref name="relief"/>, la fenêtre de la vue de la zone <paramref name="hole"/> et ses
        /// forêts (<see cref="SpaceView.RegionForestRadius"/>). Le même monde garde tout ce qui est fait ; une autre fenêtre ne refait que les morceaux de forêt.
        /// </summary>
        internal static void Use(AdventureMap whole, GroundRelief relief, (double, double, double, double)? hole, double zoneForest)
        {
            if (whole == null || relief == null || whole.Envers || whole.Region == null || !Ready)
            {
                Hide();
                return;
            }
            Plan(whole, relief);
            _hidden = false;
            _hole = hole;
            _zoneForest = zoneForest;
            string window = hole is (double x0, double z0, double x1, double z1) ? System.FormattableString.Invariant($"{x0:R}/{z0:R}/{x1:R}/{z1:R}/{zoneForest:R}") : "sans";
            if (window != _window)
            {
                _window = window;
                Recount();
            }
            if (_root != null) _root.SetActive(true);
            Ground();
        }

        /// <summary>
        /// Relecture indépendante de la PR #449 : le calcul part dès que l'on sait quel monde se charge, avant ses cases : il est fini quand elles le sont. Rien ne se
        /// montre avant <see cref="Use"/>.
        /// </summary>
        internal static void Prepare(AdventureMap whole, GroundRelief relief)
        {
            if (whole != null && relief != null && !whole.Envers && whole.Region != null && Ready) Plan(whole, relief);
        }

        private static void Plan(AdventureMap whole, GroundRelief relief)
        {
            string key = Countryside.KeyOf(whole);
            if (key != _key)
            {
                Drop();
                _key = key;
                _planning = Task.Run(() => Countryside.For(whole, relief));
            }
            if (_leaves == null) _leaves = Task.Run(CountryImages.Leaves);
        }

        /// <summary>
        /// Derrière l'écran titre (<see cref="ArrivalSettle"/>) : pose les morceaux autour de <paramref name="camera"/> pendant <paramref name="budgetMs"/> ms au plus ; vrai
        /// tant qu'il en manque. Les collines ne se garnissent pas sous les yeux du joueur.
        /// </summary>
        internal static bool Settle(Vector3 camera, double budgetMs)
        {
            if (_key == null || !_ready || _hidden) return false;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Seasons();
            while (true)
            {
                Task wait = _leafPicture == null ? _leaves : _country == null ? _planning : _building;
                int left = (int)(budgetMs - clock.Elapsed.TotalMilliseconds);
                if (wait != null && !wait.IsCompleted && (left <= 0 || Task.WaitAny(new[] { wait }, left) < 0)) return true;
                if (!Begun()) return _key != null;
                Built();
                if (_building == null && _stream.Next(camera.x, camera.z) is CountryStream.Piece next) Launch(next);
                if (_building == null) return false;
                if (clock.Elapsed.TotalMilliseconds >= budgetMs) return true;
            }
        }

        /// <summary>
        /// La fenêtre a changé : un morceau resté vide (toute sa forêt était à la vue de la zone) est à refaire ; les autres se refont un à un, montrés entre-temps
        /// (<see cref="Stale"/>).
        /// </summary>
        private static void Recount()
        {
            if (_stream == null) return;
            var empty = new List<CountryStream.Piece>();
            foreach (CountryStream.Piece p in _stream.Built) if (!Pieces.ContainsKey(p)) empty.Add(p);
            foreach (CountryStream.Piece p in empty) _stream.Forget(p);
        }

        /// <summary>Une pièce, un dessous, l'Envers : rien ne se dessine ; tout est gardé pour le retour.</summary>
        internal static void Hide()
        {
            _hidden = true;   // le calcul en cours peut finir après : il attend le retour dehors
            if (_root != null) _root.SetActive(false);
            Shader.SetGlobalVector(PlaceId, Vector4.zero);
        }

        /// <summary>Le changement de monde (une autre région) : tout est rendu.</summary>
        private static void Drop()
        {
            // Une construction en cours tient le tampon : on l'attend (quelques millisecondes ; un autre monde ne se charge pas en jouant).
            if (_building != null) Wait(_building);
            _building = null;
            foreach (Shown shown in Pieces.Values) if (shown.Mesh != null) Object.Destroy(shown.Mesh);
            foreach (Shown shown in Spare) if (shown.Mesh != null) Object.Destroy(shown.Mesh);
            Pieces.Clear();
            Spare.Clear();
            if (_root != null) Object.Destroy(_root);
            _root = null;
            _country = null;
            _stream = null;
            _planning = null;
            _tinting = null;   // un calcul en cours finit seul, son image est ignorée
            if (_tintPicture != null) Object.Destroy(_tintPicture);
            _tintPicture = null;
            _force = 0f;
            _relay = 0f;
            Shader.SetGlobalVector(PlaceId, Vector4.zero);
        }

        private static void Wait(Task task)
        {
            try
            {
                task.Wait();
            }
            catch (System.AggregateException e)
            {
                Debug.LogException(e);
            }
        }

        /// <summary>À chaque image dehors : la caméra, le héros ; au plus un morceau posé et un calcul lancé.</summary>
        internal static void Frame(Vector3 camera, Vector3 hero)
        {
            if (_key == null || !_ready) return;
            // Relecture : la racine détruite par Unity (changement de scène, arrêt du mode Jeu) alors que le statique la garde : tout est refait au prochain Use.
            if (_stream != null && _root == null)
            {
                Drop();
                _key = null;
                return;
            }
            if (_hidden) return;
            Seasons();
            if (!Begun()) return;
            Built();
            Return(camera);
            Start(camera);
            float relay = (float)_stream.RelayAt(camera.x, camera.z);
            _relay = relay < _relay ? relay : Mathf.MoveTowards(_relay, relay, 60f * Time.unscaledDeltaTime);
            Shader.SetGlobalVector(EyeId, new Vector4(camera.x, camera.y, camera.z, Mathf.Max(1f, _relay)));
            float apart = (hero - camera).magnitude;
            Shader.SetGlobalVector(HeroId, new Vector4(hero.x, hero.y, hero.z, apart > 0.5f && apart < 30f ? ClearRadius : 0f));
            Shadows(camera);
            Ground();
        }

        /// <summary>Les images et le plan sont là ; faux tant qu'ils manquent. Un échec éteint la campagne : les cases faites ensuite reprennent leurs arbres simples.</summary>
        private static bool Begun()
        {
            if (!Pictures()) return false;
            if (_country != null) return true;
            if (_planning == null || !_planning.IsCompleted) return false;
            if (_planning.Status != TaskStatus.RanToCompletion || _planning.Result == null)
            {
                if (_planning.Exception != null) Debug.LogException(_planning.Exception);
                _planning = null;
                _key = null;
                _ready = false;
                return false;
            }
            _country = _planning.Result;
            _planning = null;
            _stream = new CountryStream(_country.OriginX, _country.OriginZ, _country.Columns, _country.Rows, _profile);
            _root = new GameObject("Campagne (V3.29.2)");
            return true;
        }

        // --- Morceaux ------------------------------------------------------------------------------------------------------------------------------

        private static void Start(Vector3 camera)
        {
            if (_building != null) return;
            if (_stream.Next(camera.x, camera.z) is CountryStream.Piece next) Launch(next);
            else if (Stale() is CountryStream.Piece old) Launch(old);
            else Tint();
        }

        /// <summary>Lance le calcul d'un morceau (à part de <see cref="Start"/> : ce que retient le calcul ne s'alloue pas à chaque image).</summary>
        private static void Launch(CountryStream.Piece piece)
        {
            Countryside country = _country;
            (double, double, double, double)? hole = _hole;
            double zoneForest = _zoneForest;
            float detail = (float)_profile.Detail;
            _piece = piece;
            _pieceForest = HasForest(piece) ? _window : null;
            _building = Task.Run(() => Build(country, piece, hole, zoneForest, detail));
        }

        private static bool HasForest(CountryStream.Piece p)
        {
            int n = p.Far ? CountryProfile.FarCells : 1;
            for (int r = p.Row * n; r < System.Math.Min(_country.Rows, (p.Row + 1) * n); r++)
                for (int c = p.Column * n; c < System.Math.Min(_country.Columns, (p.Column + 1) * n); c++)
                    if (_country.HasForest(c, r)) return true;
            return false;
        }

        /// <summary>Un morceau montré dont la forêt suit une fenêtre quittée ; il reste montré pendant qu'on le refait.</summary>
        private static CountryStream.Piece? Stale()
        {
            foreach (KeyValuePair<CountryStream.Piece, Shown> pair in Pieces)
                if (pair.Value.Forest != null && pair.Value.Forest != _window) return pair.Key;
            return null;
        }

        /// <summary>Sur le fil de calcul : les choses du morceau, puis leur maillage dans le tampon.</summary>
        private static bool Build(Countryside country, CountryStream.Piece p, (double, double, double, double)? hole, double zoneForest, double detail)
        {
            double side = CountryStream.Side(p.Far);
            Buffer.Clear(country.OriginX + p.Column * side, country.OriginZ + p.Row * side);
            int n = p.Far ? CountryProfile.FarCells : 1;
            for (int r = p.Row * n; r < System.Math.Min(country.Rows, (p.Row + 1) * n); r++)
                for (int c = p.Column * n; c < System.Math.Min(country.Columns, (p.Column + 1) * n); c++)
                {
                    Buffer.Add(country.Cell(c, r), country.Relief, p.Far, detail);
                    Buffer.Add(country.Forest(c, r, hole, zoneForest), country.Relief, p.Far, detail);
                }
            return Buffer.IndexCount > 0;
        }

        private static void Built()
        {
            if (_building == null || !_building.IsCompleted) return;
            Task<bool> done = _building;
            _building = null;
            bool full = false;
            if (done.Status == TaskStatus.RanToCompletion) full = done.Result;
            else Debug.LogException(done.Exception);   // jamais vu : le morceau reste vide, le jeu continue
            // Vide d'après une fenêtre quittée entre-temps : pas fini, il est redemandé avec la nouvelle (relecture indépendante de la PR #449).
            if (!full && _pieceForest != null && _pieceForest != _window) return;
            Pieces.TryGetValue(_piece, out Shown before);
            Shown shown = null;
            if (full)
            {
                shown = Spare.Count > 0 ? Spare.Pop() : Make();
                Fill(shown, _piece);
                shown.Forest = _pieceForest;
            }
            if (before != null) Rest(before);
            if (shown != null) Pieces[_piece] = shown;
            else Pieces.Remove(_piece);
            _stream.Complete(_piece);
        }

        private static Shown Make()
        {
            var shown = new Shown { Object = new GameObject("Campagne"), Mesh = new Mesh() };
            shown.Mesh.MarkDynamic();
            shown.Object.transform.SetParent(_root.transform, false);
            shown.Object.AddComponent<MeshFilter>().sharedMesh = shown.Mesh;
            shown.Renderer = shown.Object.AddComponent<MeshRenderer>();
            shown.Renderer.lightProbeUsage = LightProbeUsage.Off;
            shown.Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return shown;
        }

        private static void Fill(Shown shown, CountryStream.Piece p)
        {
            Mesh mesh = shown.Mesh;
            mesh.Clear();
            mesh.SetVertexBufferParams(Buffer.VertexCount, Layout);
            mesh.SetVertexBufferData(Buffer.Vertices, 0, 0, Buffer.VertexCount, 0, Quiet);
            mesh.SetIndexBufferParams(Buffer.IndexCount, IndexFormat.UInt32);
            mesh.SetIndexBufferData(Buffer.Indices, 0, 0, Buffer.IndexCount, Quiet);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, Buffer.IndexCount), Quiet);
            float side = (float)CountryStream.Side(p.Far), low = Buffer.Low - 1f, high = Buffer.High + 1f;
            // Un houppier dépasse son carreau de quelques mètres.
            mesh.bounds = new Bounds(new Vector3(side / 2f, (low + high) / 2f, side / 2f), new Vector3(side + 16f, high - low, side + 16f));
            shown.Object.name = (p.Far ? "Campagne de loin " : "Campagne de près ") + p.Column + "," + p.Row;
            shown.Object.transform.position = new Vector3((float)(_country.OriginX + p.Column * side), 0f, (float)(_country.OriginZ + p.Row * side));
            shown.Renderer.sharedMaterial = p.Far ? _far : _near;
            shown.Renderer.shadowCastingMode = ShadowCastingMode.Off;
            shown.Renderer.receiveShadows = !p.Far;
            shown.Object.SetActive(true);
        }

        private static void Rest(Shown shown)
        {
            shown.Object.SetActive(false);
            if (Spare.Count < 12)
            {
                Spare.Push(shown);
                return;
            }
            Object.Destroy(shown.Mesh);
            Object.Destroy(shown.Object);
        }

        private static void Return(Vector3 camera)
        {
            if (!(_stream.Left(camera.x, camera.z) is CountryStream.Piece left)) return;
            _stream.Forget(left);
            if (!Pieces.TryGetValue(left, out Shown shown)) return;
            Pieces.Remove(left);
            Rest(shown);
        }

        /// <summary>Seuls les carreaux tout proches portent des ombres (la portée des ombres de la machine).</summary>
        private static void Shadows(Vector3 camera)
        {
            foreach (KeyValuePair<CountryStream.Piece, Shown> pair in Pieces)
            {
                if (pair.Key.Far) continue;
                ShadowCastingMode mode = _stream.Distance(pair.Key, camera.x, camera.z) < _profile.Shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                if (pair.Value.Renderer.shadowCastingMode != mode) pair.Value.Renderer.shadowCastingMode = mode;
            }
        }

        // --- Images, saison, sol ---------------------------------------------------------------------------------------------------------------------

        /// <summary>L'image des feuillages, une fois calculée ; faux tant qu'elle manque.</summary>
        private static bool Pictures()
        {
            if (_leafPicture != null) return true;
            if (_leaves == null || !_leaves.IsCompleted) return false;
            if (_leaves.Status != TaskStatus.RanToCompletion)
            {
                Debug.LogException(_leaves.Exception);
                _key = null;
                _ready = false;
                return false;
            }
            if (_leaves.Result.Length == 0)
            {
                _leaves = Task.Run(CountryImages.Leaves);   // image détruite par Unity (arrêt du mode Jeu) : refaite
                return false;
            }
            const int side = CountryImages.Side;
            _leafPicture = new Texture2D(side, side, TextureFormat.RGBA32, CountryImages.Levels, true)   // des nombres (espace Linéaire), pas des couleurs
            {
                name = "Campagne : feuillages", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 2, ignoreMipmapLimit = true,
            };
            for (int l = 0; l < CountryImages.Levels; l++) _leafPicture.SetPixelData(_leaves.Result[l], l);
            _leafPicture.Apply(false, true);
            Shader.SetGlobalTexture(LeavesId, _leafPicture);
            _leaves = Task.FromResult(new byte[0][]);   // les octets sont rendus
            return true;
        }

        private static void Seasons()
        {
            int season = SpaceView.ForcedSeason >= 0 ? AtelierTrees.Season(SpaceView.ForcedSeason) : SeasonView.HasLook ? SeasonView.Shown.Season : AtelierTrees.DefaultSeason;
            float blend = SpaceView.ForcedSeason >= 0 || !SeasonView.HasLook ? 1f : SeasonView.Shown.Blend;
            if (season == _season && Mathf.Abs(blend - _blend) < 0.002f) return;
            _season = season;
            _blend = blend;
            CountryPalette.Fill(Colors, season, blend);
            for (int i = 0; i < Species.Length; i++) Species[i] = new Vector4(Colors[4 * i], Colors[4 * i + 1], Colors[4 * i + 2], Colors[4 * i + 3]);
            Shader.SetGlobalVectorArray(SpeciesId, Species);
        }

        /// <summary>La teinte du sol de toute la région, quand il n'y a plus de morceau à faire : calculée une fois, posée une fois, montrée en fondu.</summary>
        private static void Tint()
        {
            if (_tintPicture != null) return;
            if (_tinting == null)
            {
                Countryside country = _country;
                _tinting = Task.Run(() => country.Tint(Everything(country)));
                return;
            }
            if (!_tinting.IsCompleted) return;
            if (_tinting.Status != TaskStatus.RanToCompletion)
            {
                Debug.LogException(_tinting.Exception);
                _tinting = Task.FromResult(new byte[0]);
                return;
            }
            if (_tinting.Result.Length == 0) return;
            _tintPicture = new Texture2D(Countryside.TintWidth, Countryside.TintHeight, TextureFormat.RGBA32, false, true)
            {
                name = "Campagne : teinte du sol", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, ignoreMipmapLimit = true,
            };
            _tintPicture.SetPixelData(_tinting.Result, 0);
            _tintPicture.Apply(false, true);
            _tinting = Task.FromResult(new byte[0]);
            Shader.SetGlobalTexture(TintId, _tintPicture);
        }

        private static IEnumerable<IReadOnlyList<CountryItem>> Everything(Countryside country)
        {
            for (int r = 0; r < country.Rows; r++)
                for (int c = 0; c < country.Columns; c++)
                {
                    yield return country.Cell(c, r);
                    yield return country.Forest(c, r);
                }
        }

        /// <summary>Ce que le sol et l'herbe lisent : la place de l'image, et sa part (elle monte en trois secondes : le pré ne change pas d'un coup).</summary>
        private static void Ground()
        {
            if (_tintPicture == null || _country == null) return;
            if (_force < 1f)
            {
                _force = Mathf.MoveTowards(_force, 1f, Time.unscaledDeltaTime / 3f);
                Shader.SetGlobalFloat(ForceId, _force * _force * (3f - 2f * _force));
            }
            Shader.SetGlobalVector(PlaceId, new Vector4((float)_country.OriginX, (float)_country.OriginZ, 1f / (_country.Columns * (float)Countryside.CellMeters), 1f / (_country.Rows * (float)Countryside.CellMeters)));
        }

        /// <summary>Ligne de mesure (vérification, essais) : morceaux, triangles, relais.</summary>
        public static string Stats
        {
            get
            {
                if (_stream == null) return "campagne : aucune";
                int far = 0;
                foreach (CountryStream.Piece p in Pieces.Keys) if (p.Far) far++;
                return System.FormattableString.Invariant($"campagne : {Pieces.Count - far} carreaux de près, {far} blocs de loin, relais à {_relay:0} m sur {_profile.Relay:0}, teinte du sol {(_tintPicture != null ? "posée" : "en calcul")}");
            }
        }
    }
}
