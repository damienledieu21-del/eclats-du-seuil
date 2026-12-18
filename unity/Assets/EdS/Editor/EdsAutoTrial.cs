using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using EdS.Runtime;
using UnityEditor;
using UnityEngine;

namespace EdS.Game.Editor
{
    /// <summary>
    /// Sous-lot V2.61 (essai automatique du 29 novembre 2026, demande de Damien : « fais tout toi-même ») : essai des Vallons joué seul dans
    /// l'éditeur. Lance le jeu, choisit « Continuer » à l'écran titre, puis suit un parcours de <see cref="EssaiRoutes"/> en passant les portes
    /// du jeu (le même chemin qu'une vraie porte : la partie est sauvegardée à chaque passage ; une copie de la sauvegarde est faite avant).
    /// À chaque arrêt : attente du chargement, 20 s de mesure (images par seconde, saccades, erreurs de la console, mémoire), une capture.
    /// Résultats dans <c>unity/Logs/EssaiAuto/&lt;date&gt;/</c> (dossier ignoré par git) : <c>rapport.txt</c> et les captures ; le journal
    /// <c>etat.txt</c> suit chaque étape. Le jeu s'arrête à la fin, le héros au Bourg.
    /// Lancement : un menu « Éclats du Seuil → Essais → Automatique », ou un fichier <c>unity/Logs/EssaiAuto/ESSAI</c> qui contient le nom du
    /// parcours (<c>complet</c> ou <c>dessous</c>), suivi de <c>minimum</c> pour tout mettre au plus bas (réglage du jeu « Basse » et niveau
    /// de qualité Unity le plus bas, gardés ensuite) et/ou de <c>remettre</c> (V2.94) pour remettre la sauvegarde d'avant l'essai même quand
    /// il va au bout : le fichier est lu dès que l'éditeur est au repos, ce qui permet de lancer l'essai sans toucher à l'éditeur.
    /// Après chaque mesure, <c>materiaux.txt</c> (V2.94) relève les matériaux de la scène. Affichage et outil seulement : aucune règle du jeu n'est touchée.
    /// Les portes sont passées sans les conditions du jeu (portée, marée et souffle, porte fermée, scène en cours) : l'essai mesure
    /// l'affichage des lieux, pas leur accès. Un essai qui s'arrête avant la fin (ou le mode Jeu quitté) remet la sauvegarde d'avant
    /// l'essai, une fois l'éditeur revenu en mode édition ; un essai terminé laisse le héros au Bourg.
    /// </summary>
    [InitializeOnLoad]
    public static class EdsAutoTrial
    {
        private const string PilotKey = "EdS.AutoTrial.Pilot";
        private const string RouteKey = "EdS.AutoTrial.Route";
        private const string RestoreKey = "EdS.AutoTrial.Restore";
        private const string PutBackKey = "EdS.AutoTrial.PutBack";   // V2.94 : sauvegarde remise même après un essai terminé

        private static double _pilotSince = -1, _openSince = -1;
        private static bool _continued, _triggerUnreadable;

        private static IReadOnlyList<EssaiStep> _plan;
        private static int _index;
        private static double _phaseStart, _resumeAt;
        private static bool _measuring, _settling, _shot, _running;
        private static readonly List<double> _frames = new List<double>();
        // V2.66 : saccades et ramassages de la mémoire (GC) pendant la mesure.
        private static int _hitches, _hitchesWithGc, _gcAtFrame, _gcAtStart;
        private static readonly System.Collections.Generic.List<double> _hitchTimes = new System.Collections.Generic.List<double>();   // V2.76 : instants des saccades
        private static int _errors, _stepErrors;
        private static string _folder;
        private static StringBuilder _report;
        private static object _adventure;

        /// <summary>V3.05 : porte passée, pire image (s) et images longues depuis son passage (pause qui suit).</summary>
        private static string _passDoor;
        private static float _passWorst;
        private static int _passLong;

        /// <summary>V3.05 : image longue après une porte (s).</summary>
        private const float PassLongSeconds = 0.25f;
        private static MethodInfo _pass;
        private static FieldInfo _zoneField;
        private static PropertyInfo _currentZone;

        static EdsAutoTrial()
        {
            EditorApplication.update += Pilot;
            EditorApplication.playModeStateChanged += PilotPlayMode;
        }

        /// <summary>
        /// Relecture indépendante : en quittant le mode Jeu, le pilote se désarme (un Play manuel suivant ne relance pas l'essai) ; revenu en
        /// mode édition, la sauvegarde d'avant un essai interrompu est remise (et sa copie de secours).
        /// </summary>
        private static void PilotPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingPlayMode) SessionState.SetBool(PilotKey, false);
            if (change != PlayModeStateChange.EnteredEditMode) return;
            string from = SessionState.GetString(RestoreKey, "");
            if (from.Length == 0) return;
            SessionState.SetString(RestoreKey, "");
            try
            {
                string save = SavePath;
                File.Copy(from, save, true);
                if (File.Exists(save + ".bak")) File.Copy(from, save + ".bak", true);
                Status("sauvegarde d'avant l'essai remise (" + from + ")");
            }
            catch (IOException e)
            {
                Status("sauvegarde d'avant l'essai NON remise (" + e.Message + ") : la copier à la main depuis " + from);
            }
        }

        private static string SavePath => Path.Combine(Application.persistentDataPath, "sauvegardes", "vallons.json");

        private static string Root => Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", "EssaiAuto");

        [MenuItem("Éclats du Seuil/Essais/Automatique/Parcours complet", false, 100)]
        private static void LaunchFull() => Launch(EssaiRoutes.Full, false);

        [MenuItem("Éclats du Seuil/Essais/Automatique/Dessous", false, 101)]
        private static void LaunchUnderground() => Launch(EssaiRoutes.Underground, false);

        private static void Launch(string route, bool minimum, bool putBack = false)
        {
            if (_running) { Status("déjà en cours"); return; }
            Directory.CreateDirectory(Root);
            SessionState.SetString(RouteKey, route);
            SessionState.SetString(RestoreKey, "");
            SessionState.SetBool(PutBackKey, putBack);
            SessionState.SetBool(PilotKey, true);
            _pilotSince = -1;
            _openSince = -1;
            if (minimum)
            {
                // Les niveaux de qualité de Unity vont du plus bas (0, « Very Low » dans ce projet) au plus haut.
                PlayerPrefs.SetInt("eds.qualite", 1);   // réglage « Basse » du jeu (DeviceQuality)
                PlayerPrefs.Save();
                QualitySettings.SetQualityLevel(0, true);
            }
            Status("lancement (parcours " + route + (minimum ? ", tout au minimum" : "") + (putBack ? ", sauvegarde remise à la fin" : "") + ")");
            if (!EditorApplication.isPlaying) EditorApplication.isPlaying = true;
        }

        /// <summary>Pilote : fichier ESSAI, écran titre (Continuer), attente de l'aventure ouverte, puis départ.</summary>
        private static void Pilot()
        {
            try
            {
                string trigger = Path.Combine(Root, "ESSAI");
                if (!EditorApplication.isPlayingOrWillChangePlaymode && File.Exists(trigger))
                {
                    // Relecture indépendante : un fichier vide ou écrit il y a moins de 2 s attend (écriture en deux temps) ; un fichier
                    // verrouillé est relu plus tard, signalé une seule fois.
                    var info = new FileInfo(trigger);
                    if (info.Length == 0 || (DateTime.Now - info.LastWriteTime).TotalSeconds < 2) return;
                    string text;
                    try { text = File.ReadAllText(trigger); }
                    catch (IOException e)
                    {
                        if (!_triggerUnreadable) Status("fichier ESSAI illisible pour l'instant (" + e.Message + ")");
                        _triggerUnreadable = true;
                        return;
                    }
                    _triggerUnreadable = false;
                    string[] words = text.Trim().ToLowerInvariant().Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    File.Delete(trigger);
                    Launch(words.Length > 0 ? words[0] : EssaiRoutes.Full, words.Contains("minimum"), words.Contains("remettre"));
                    return;
                }
                if (!SessionState.GetBool(PilotKey, false) || !EditorApplication.isPlaying || _running) return;
                double now = EditorApplication.timeSinceStartup;
                if (_pilotSince < 0) { _pilotSince = now; _continued = false; }
                if (now - _pilotSince > 1800) { SessionState.SetBool(PilotKey, false); Status("abandon : l'aventure ne s'est pas ouverte en 30 minutes"); return; }
                UnityEngine.Object game = UnityEngine.Object.FindFirstObjectByType<EdsGame>();
                if (game == null) return;
                object adventure = typeof(EdsGame).GetField("_adventure", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(game);
                object title = typeof(EdsGame).GetField("_title", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(game);
                if (adventure == null) return;
                if (((AdventureSession)adventure).IsNewGame)
                {
                    SessionState.SetBool(PilotKey, false);
                    Stop("arrêt : nouvelle partie (aucune sauvegarde) ; l'essai demande une partie en cours, dehors dans les Vallons");
                    return;
                }
                bool pending = title != null && (bool)title.GetType().GetProperty("Pending").GetValue(title);
                if (pending)
                {
                    if (!_continued && now - _pilotSince > 20)
                    {
                        MethodInfo choose = title.GetType().GetMethod("Do", BindingFlags.Instance | BindingFlags.NonPublic);
                        choose.Invoke(title, new[] { Enum.Parse(choose.GetParameters()[0].ParameterType, "Continue") });
                        _continued = true;
                        Status("écran titre : Continuer");
                    }
                    _openSince = -1;
                    return;
                }
                if (_openSince < 0) { _openSince = now; Status("aventure ouverte, attente du chargement"); return; }
                if (now - _openSince < 25) return;
                SessionState.SetBool(PilotKey, false);
                Begin(adventure, SessionState.GetString(RouteKey, EssaiRoutes.Full));
            }
            catch (Exception e)
            {
                SessionState.SetBool(PilotKey, false);
                Status("erreur du pilote : " + e.Message);
            }
        }

        private static void Begin(object adventure, string route)
        {
            Type a = adventure.GetType();
            _pass = a.GetMethods(BindingFlags.Instance | BindingFlags.NonPublic).FirstOrDefault(m => m.Name == "Pass" && m.GetParameters().Length == 1);
            _zoneField = a.GetField("_zone", BindingFlags.Instance | BindingFlags.NonPublic);
            _currentZone = a.GetProperty("CurrentZone");
            if (_pass == null || _zoneField == null || _currentZone == null) { Stop("arrêt : le code du jeu a changé (Pass ou _zone introuvables)"); return; }
            // V2.66 : hors des Vallons, l'essai revient d'abord dehors par les portes (plus court chemin), au lieu de s'arrêter.
            string start = (string)_currentZone.GetValue(adventure);
            IReadOnlyList<string> back = Array.Empty<string>();
            if (start != EssaiRoutes.Start)
            {
                var zones = a.GetField("_zones", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(adventure) as IReadOnlyList<EdS.Data.Zones.ZoneDefinition>;
                back = zones == null ? null : EssaiRoutes.WayBack(start, zones);
                if (back == null) { Stop("arrêt : aucun chemin de " + start + " vers les Vallons ; ramène le héros dehors et relance"); return; }
            }
            _adventure = adventure;
            _plan = back.Select(EssaiStep.Pass).Concat(EssaiRoutes.Route(route)).ToList();
            _folder = Path.Combine(Root, DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(_folder);
            string save = SavePath, backup = Path.Combine(_folder, "vallons.avant-essai.json");
            try
            {
                if (File.Exists(save)) File.Copy(save, backup, false);
            }
            catch (IOException e)
            {
                Stop("arrêt : copie de la sauvegarde impossible (" + e.Message + ")");
                return;
            }
            _report = new StringBuilder();
            _report.AppendLine("Essai automatique des Vallons (parcours " + route + ") — " + DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
            _report.AppendLine("Unity " + Application.unityVersion + " · " + SystemInfo.graphicsDeviceName + " · " + SystemInfo.processorType + " · "
                + SystemInfo.systemMemorySize + " Mo · qualité « " + QualitySettings.names[QualitySettings.GetQualityLevel()] + " » · jeu « "
                + DeviceQuality.Choice + " » · fenêtre Game " + Screen.width + "×" + Screen.height + " · mesuré dans l'éditeur");
            _report.AppendLine("Copie de la sauvegarde d'avant l'essai : vallons.avant-essai.json");
            if (back.Count > 0) _report.AppendLine("Départ depuis " + start + " : retour dans les Vallons par " + string.Join(", ", back));
            _report.AppendLine();
            _report.AppendLine(EssaiRoutes.ReportHeader);
            Flush();
            _index = 0;
            _screen = -1;   // V2.96 : les écrans de la fin, repris à zéro
            _errors = 0;
            _materialsSeen.Clear();   // V2.94
            _settling = _measuring = false;
            _resumeAt = -1;
            _running = true;
            if (File.Exists(backup)) SessionState.SetString(RestoreKey, backup);   // remise si l'essai s'arrête avant la fin
            Application.logMessageReceived += OnLog;
            Application.onBeforeRender += OnFrame;
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += OnPlayMode;
            Status("départ (" + _plan.Count + " étapes) — " + _folder);
        }

        private static void OnPlayMode(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingPlayMode && _running) Finish("arrêté : le mode Jeu a été quitté", false);
        }

        private static void OnLog(string message, string stack, LogType type)
        {
            // V3.05 : le temps de chaque changement de zone (journal du jeu) va aussi au rapport.
            if (type == LogType.Log && message != null && message.StartsWith("Changement de zone", StringComparison.Ordinal))
            {
                _report?.AppendLine("   " + message.Split('\n')[0]);
                return;
            }
            if (type != LogType.Error && type != LogType.Exception) return;
            _errors++;
            _stepErrors++;
            _report?.AppendLine("   ! " + type + " : " + message.Split('\n')[0]);
        }

        private static void OnFrame()
        {
            // V3.05 : pendant la pause qui suit une porte, la pire image et les images longues (le changement de zone).
            if (_resumeAt >= 0 && !_measuring)
            {
                _passWorst = Math.Max(_passWorst, Time.unscaledDeltaTime);
                if (Time.unscaledDeltaTime > PassLongSeconds) _passLong++;
            }
            if (!_measuring) return;
            _frames.Add(Time.unscaledDeltaTime);
            int gc = GC.CollectionCount(0);
            if (Time.unscaledDeltaTime > EssaiRoutes.HitchSeconds)
            {
                _hitches++;
                _hitchTimes.Add(Time.unscaledTime);
                if (gc != _gcAtFrame) _hitchesWithGc++;
            }
            _gcAtFrame = gc;
        }

        private static void Tick()
        {
            if (!_running) return;
            double now = EditorApplication.timeSinceStartup;
            if (_resumeAt >= 0)
            {
                if (now < _resumeAt) return;   // pause entre deux portes : le temps que le jeu affiche la nouvelle zone
                if (EdsGame.ZoneChanging) return;   // V3.05 : la zone se construit encore (par morceaux)
                _resumeAt = -1;
                _report?.AppendLine("   porte « " + _passDoor + " » : pire image " + (_passWorst * 1000).ToString("0") + " ms, images de plus de "
                    + (PassLongSeconds * 1000).ToString("0") + " ms : " + _passLong);   // V3.05
            }
            if (_settling)
            {
                bool outside = (string)_currentZone.GetValue(_adventure) == EssaiRoutes.Start;
                if (now - _phaseStart < (outside ? EssaiRoutes.SettleOutside : EssaiRoutes.SettleUnderground)) return;
                _settling = false;
                _measuring = true;
                _shot = false;
                _frames.Clear();
                _hitches = _hitchesWithGc = 0;
                _hitchTimes.Clear();
                _gcAtStart = _gcAtFrame = GC.CollectionCount(0);
                _stepErrors = 0;
                _phaseStart = now;
                return;
            }
            if (_measuring)
            {
                string place = _plan[_index].Measure;
                if (!_shot && now - _phaseStart > EssaiRoutes.MeasureSeconds / 2)
                {
                    _shot = true;
                    ScreenCapture.CaptureScreenshot(Path.Combine(_folder, Shot(_index, place)));
                }
                if (now - _phaseStart < EssaiRoutes.MeasureSeconds) return;
                _measuring = false;
                _report.AppendLine(EssaiRoutes.ReportLine(place, EssaiRoutes.Measure(_frames), _stepErrors, Shot(_index, place)));
                string hitch = EssaiRoutes.HitchLine(_hitches, _hitchesWithGc, GC.CollectionCount(0) - _gcAtStart);
                if (hitch != null) _report.AppendLine(hitch);
                string rhythm = null;   // V2.76 : diagnostic seulement, jamais une raison de perdre la mesure
                try { rhythm = EssaiRoutes.HitchRhythm(_hitchTimes); } catch (ArgumentException) { }
                if (rhythm != null) _report.AppendLine(rhythm);
                Flush();
                Status("mesuré : " + place + " · " + Memory());
                DumpMaterials(place);   // V2.94 : après la mesure, pour ne pas la fausser
                _index++;
                return;
            }
            if (_index >= _plan.Count)
            {
                if (ScreensStep(now)) return;   // V2.96 : les écrans du livre et l'arbre des Éclats, une capture chacun
                Finish("terminé", true);
                return;
            }
            EssaiStep step = _plan[_index];
            if (step.Door == null)
            {
                _settling = true;
                _phaseStart = now;
                return;
            }
            object zone = _zoneField.GetValue(_adventure);
            object door = zone.GetType().GetMethod("DoorOf")?.Invoke(zone, new object[] { step.Door });
            string here = (string)_currentZone.GetValue(_adventure);
            if (door == null) { Finish("arrêté : porte « " + step.Door + " » introuvable dans " + here, true); return; }
            Status("étape " + _index + " : porte « " + step.Door + " » depuis " + here + " · " + Memory());
            bool ok;
            try { ok = (bool)_pass.Invoke(_adventure, new[] { door }); }
            catch (Exception e) { Finish("arrêté : passage de « " + step.Door + " » en erreur (" + (e.InnerException ?? e).Message + ")", true); return; }
            if (!ok) { Finish("arrêté : la porte « " + step.Door + " » a refusé (sauvegarde impossible ?)", true); return; }
            _index++;
            _resumeAt = now + 3;
            _passDoor = step.Door;   // V3.05
            _passWorst = 0f;
            _passLong = 0;
        }

        /// <summary>
        /// V2.94 (essai joué du 2 décembre 2026 : bêtes, épée et épouvantail tout blancs, forêt de l'Envers cassée) : relevé des matériaux de la
        /// scène après chaque mesure, dans <c>materiaux.txt</c> : chemin de l'objet, matériau, shader, textures (nom et taille), couleur, maillage
        /// sans coordonnées de texture. Une ligne par objet et matériau nouveaux (les copies numérotées d'un même objet comptent une fois) :
        /// un modèle blanc se lit dans le fichier au lieu d'être deviné sur une capture.
        /// </summary>
        private static void DumpMaterials(string place)
        {
            var text = new StringBuilder();
            Renderer[] renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            if (renderers == null) return;
            text.Append(place).Append(" · ").AppendLine(SceneNote(renderers));
            foreach (Renderer r in renderers)
            {
                if (r == null || !r.enabled || r.sharedMaterials == null) continue;
                string path = ObjectPath(r.transform);
                string mesh = null;   // relecture indépendante : seulement pour une ligne nouvelle (aucune copie de maillage sinon)
                foreach (Material m in r.sharedMaterials)
                {
                    string described = Describe(m);
                    if (!_materialsSeen.Add(Clean(path) + "|" + Clean(described))) continue;
                    if (mesh == null) mesh = MeshNote(r) + ShieldNote(r);
                    text.Append(place).Append(" · ").Append(path).Append(" · ").Append(described).AppendLine(mesh);
                }
            }
            if (text.Length == 0) return;
            try { File.AppendAllText(Path.Combine(_folder, "materiaux.txt"), text.ToString(), new UTF8Encoding(false)); }
            catch (IOException) { }
        }

        private static readonly HashSet<string> _materialsSeen = new HashSet<string>();

        /// <summary>
        /// V2.95 (place du Bourg blanche, pavés retouchés sans effet visible) : neige montrée (plaine, col et sa limite) et objets plats que
        /// traverse le rayon du centre de l'écran (le sol près du héros), du plus proche au plus loin, avec leur matériau et leur hauteur.
        /// </summary>
        private static string SceneNote(Renderer[] renderers)
        {
            Vector4 pass = Shader.GetGlobalVector("_EdsSnowPass");
            var s = new StringBuilder();
            s.AppendFormat(CultureInfo.InvariantCulture, "neige : plaine {0:0.00}, col {1:0.00} au-dessus de {2:0} m", Shader.GetGlobalFloat("_EdsSnow"), pass.x, pass.y - pass.z);
            Camera camera = Camera.main;
            if (camera == null) return s.ToString();
            Ray ray = camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            var hits = new List<KeyValuePair<float, string>>();
            foreach (Renderer r in renderers)
            {
                if (r == null || !r.enabled || r is SkinnedMeshRenderer) continue;
                Bounds b = r.bounds;
                if (b.size.y > 1.5f || Mathf.Max(b.size.x, b.size.z) < 3f || !b.IntersectRay(ray, out float distance)) continue;
                hits.Add(new KeyValuePair<float, string>(distance, string.Format(CultureInfo.InvariantCulture, "{0} ({1}, dessus à {2:0.00} m)",
                    ObjectPath(r.transform), r.sharedMaterial != null ? r.sharedMaterial.name : "?", b.max.y)));
            }
            s.Append(" · sol au centre de l'écran : ");
            s.Append(hits.Count == 0 ? "rien" : string.Join(" ; ", hits.OrderBy(h => h.Key).Take(5).Select(h => h.Value)));
            return s.ToString();
        }

        /// <summary>
        /// V2.95 (bouclier flottant vu sur la capture de 22 h 38) : pour le bouclier porté sur l'avant-bras, l'écart entre le centre du
        /// bouclier et le coude, et la taille du bouclier (m) : un écart de plus d'un demi-mètre est un bouclier qui flotte.
        /// </summary>
        private static string ShieldNote(Renderer r)
        {
            if (!r.name.StartsWith("Bouclier (", StringComparison.Ordinal) || r.transform.parent == null) return "";
            Bounds b = r.bounds;
            return string.Format(CultureInfo.InvariantCulture, " · à {0:0.00} m du coude, taille {1:0.00} m",
                (b.center - r.transform.parent.position).magnitude, b.size.magnitude);
        }

        /// <summary>V2.94 : l'objet et ses deux parents (« Lame < Épée < Main_R »).</summary>
        private static string ObjectPath(Transform t)
        {
            string path = t.name;
            Transform up = t.parent;
            for (int i = 0; i < 2 && up != null; i++, up = up.parent) path += " < " + up.name;
            return path;
        }

        /// <summary>V2.94 : nom sans chiffres ni « (Clone) », pour compter une fois les copies d'un même objet.</summary>
        private static string Clean(string name) => new string(name.Replace("(Clone)", "").Where(c => !char.IsDigit(c)).ToArray());

        /// <summary>V2.94 : matériau, shader, textures posées (propriété, nom, taille) et couleur de base.</summary>
        private static string Describe(Material m)
        {
            if (m == null) return "matériau absent";
            var s = new StringBuilder();
            s.Append(m.name).Append(" · shader ").Append(m.shader == null ? "?" : m.shader.name);
            bool any = false;
            string[] names = m.GetTexturePropertyNames();
            if (names != null)
                foreach (string n in names)
                {
                    Texture t = m.GetTexture(n);
                    if (t == null) continue;
                    s.Append(any ? ", " : " · textures ").Append(n).Append('=').Append(t.name).Append(' ').Append(t.width).Append('x').Append(t.height);
                    any = true;
                }
            if (!any) s.Append(" · AUCUNE TEXTURE");
            // V2.94 : l'eau (lac noir de l'essai du 2 décembre) : ses couleurs et ses nombres, pour la régler d'après ce qu'elle vaut.
            Shader shader = m.shader;
            if (shader != null && (shader.name.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0 || shader.name.IndexOf("Eau", StringComparison.Ordinal) >= 0))
                for (int i = 0; i < shader.GetPropertyCount(); i++)
                {
                    string n = shader.GetPropertyName(i);
                    UnityEngine.Rendering.ShaderPropertyType type = shader.GetPropertyType(i);
                    if (type == UnityEngine.Rendering.ShaderPropertyType.Color)
                    {
                        Color v = m.GetColor(n);
                        s.Append(" · ").Append(n).Append('=').Append(Channel(v.r)).Append(' ').Append(Channel(v.g)).Append(' ').Append(Channel(v.b)).Append(' ').Append(Channel(v.a));
                    }
                    else if (type == UnityEngine.Rendering.ShaderPropertyType.Float || type == UnityEngine.Rendering.ShaderPropertyType.Range)
                        s.Append(" · ").Append(n).Append('=').Append(Channel(m.GetFloat(n)));
                }
            Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
            s.Append(" · couleur ").Append(Channel(c.r)).Append(' ').Append(Channel(c.g)).Append(' ').Append(Channel(c.b)).Append(' ').Append(Channel(c.a));
            return s.ToString();
        }

        private static string Channel(float v) => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>V2.94 : « · maillage sans UV » quand le maillage n'a aucune coordonnée de texture (la texture n'y peut rien).</summary>
        private static string MeshNote(Renderer r)
        {
            Mesh mesh = null;
            if (r is SkinnedMeshRenderer skinned) mesh = skinned.sharedMesh;
            else
            {
                MeshFilter filter = r.GetComponent<MeshFilter>();   // pas de « ?. » : le faux null d'Unity dans l'éditeur
                if (filter != null) mesh = filter.sharedMesh;
            }
            if (mesh == null || mesh.vertexCount == 0) return "";
            return mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0) ? "" : " · maillage sans UV";   // sans copier les UV
        }

        /// <summary>Mémoire du moment (Mo) : allouée et réservée par Unity, pilote graphique, tas C#.</summary>
        private static string Memory()
        {
            const double Mb = 1024.0 * 1024.0;
            return "mémoire Unity " + (UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / Mb).ToString("0") + " / réservée "
                + (UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong() / Mb).ToString("0") + " Mo · graphique "
                + (UnityEngine.Profiling.Profiler.GetAllocatedMemoryForGraphicsDriver() / Mb).ToString("0") + " Mo · C# "
                + (GC.GetTotalMemory(false) / Mb).ToString("0") + " Mo";
        }

        /// <summary>
        /// V2.96 (essai joué du 2 décembre 2026, défauts 29 à 31 : carte, barre d'onglets de l'arbre, fiche du personnage) : à la fin du
        /// parcours, chaque écran est ouvert, capturé (« 9x_Ecran_… ») puis fermé : fiche (I), carte (L), journal (J), arbre des Éclats (T).
        /// </summary>
        private static readonly string[] EndScreens = { "Inventory", "Map", "Journal", "Talents" };
        private static int _screen = -1;
        private static bool _screenShot;
        private static double _screenAt;

        /// <summary>V2.96 : une étape des écrans de la fin ; faux quand ils sont tous faits (ou impossibles : la fin de l'essai suit).</summary>
        private static bool ScreensStep(double now)
        {
            var game = UnityEngine.Object.FindFirstObjectByType<EdsGame>();
            if (game == null || _screen >= EndScreens.Length) return false;
            if (_screen < 0)
            {
                _screen = 0;
                _screenShot = false;
                _screenAt = now;
                return OpenScreen(game, EndScreens[0]);
            }
            if (!_screenShot)
            {
                if (now - _screenAt < 1.5) return true;
                ScreenCapture.CaptureScreenshot(Path.Combine(_folder, (90 + _screen).ToString("00") + "_Ecran_" + EndScreens[_screen] + ".png"));
                _screenShot = true;
                _screenAt = now;
                return true;
            }
            if (now - _screenAt < 0.6) return true;   // la capture se fait à la fin de l'image
            CloseScreens(game);
            _screen++;
            if (_screen >= EndScreens.Length) return false;
            _screenShot = false;
            _screenAt = now;
            return OpenScreen(game, EndScreens[_screen]);
        }

        private static bool OpenScreen(EdsGame game, string name)
        {
            try
            {
                if (name == "Talents")
                {
                    MethodInfo open = typeof(EdsGame).GetMethod("OpenAdventureTalents", BindingFlags.Instance | BindingFlags.NonPublic);
                    open?.Invoke(game, new[] { _adventure });
                    return open != null;
                }
                object screens = typeof(EdsGame).GetField("_screens", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(game);
                MethodInfo show = screens?.GetType().GetMethod("Show");
                if (show == null) return false;
                show.Invoke(screens, new[] { Enum.Parse(show.GetParameters()[0].ParameterType, name) });
                return true;
            }
            catch (Exception e)
            {
                _report?.AppendLine("   ! écran « " + name + " » : " + (e.InnerException ?? e).Message);
                return false;
            }
        }

        private static void CloseScreens(EdsGame game)
        {
            try
            {
                object screens = typeof(EdsGame).GetField("_screens", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(game);
                screens?.GetType().GetMethod("Close")?.Invoke(screens, null);
                object talents = typeof(EdsGame).GetField("_talentView", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(game);
                talents?.GetType().GetMethod("Cancel")?.Invoke(talents, null);
            }
            catch (Exception e)
            {
                _report?.AppendLine("   ! fermeture des écrans : " + (e.InnerException ?? e).Message);
            }
        }

        private static string Shot(int index, string place)
        {
            string clean = new string(place.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
            return index.ToString("00") + "_" + clean + ".png";
        }

        /// <summary>Arrêt avant le départ : rien n'a été joué ; le mode Jeu est quitté (lancement par fichier : personne pour le faire).</summary>
        private static void Stop(string why)
        {
            Status(why);
            if (EditorApplication.isPlaying) EditorApplication.delayCall += () => EditorApplication.isPlaying = false;
        }

        private static void Finish(string why, bool stopPlaying)
        {
            bool done = why == "terminé";
            // Héros revenu au Bourg : la partie de l'essai est gardée, sauf « remettre » dans le fichier ESSAI (V2.94 : la partie du joueur
            // reste telle qu'il l'a laissée).
            if (done && !SessionState.GetBool(PutBackKey, false)) SessionState.SetString(RestoreKey, "");
            _running = false;
            _measuring = _settling = false;
            Application.logMessageReceived -= OnLog;
            Application.onBeforeRender -= OnFrame;
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            if (_report != null)
            {
                _report.AppendLine();
                _report.AppendLine("Fin : " + why + " · étape " + _index + " / " + _plan.Count + " · erreurs de la console : " + _errors
                    + (done && !SessionState.GetBool(PutBackKey, false) ? "" : " · sauvegarde d'avant l'essai remise en sortant du mode Jeu (vallons.avant-essai.json)"));
                Flush();
            }
            Status("essai " + why + " — rapport : " + _folder);
            if (stopPlaying && EditorApplication.isPlaying) EditorApplication.delayCall += () => EditorApplication.isPlaying = false;
        }

        private static void Flush()
        {
            try { File.WriteAllText(Path.Combine(_folder, "rapport.txt"), _report.ToString(), new UTF8Encoding(false)); }
            catch (IOException) { }
        }

        private static void Status(string text)
        {
            try
            {
                Directory.CreateDirectory(Root);
                File.AppendAllText(Path.Combine(Root, "etat.txt"), DateTime.Now.ToString("HH:mm:ss") + " " + text + "\n", new UTF8Encoding(false));
            }
            catch (IOException) { }
            Debug.Log("Essai automatique : " + text);
        }
    }
}
