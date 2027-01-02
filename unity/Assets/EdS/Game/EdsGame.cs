using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EdS.Data;
using EdS.Data.Builds;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Scenarios;
using EdS.Domain.Builds;
using EdS.Domain.Combat;
using EdS.Simulation.Engine;
using EdS.Net;
using EdS.Runtime;
using EdS.World;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Sous-lot 9.3 : boucle du prototype. Charge les données du dépôt (<c>data/v0</c>) et un scénario (<c>scenarios/</c>), joue le
    /// combat en temps réel avec le pont <see cref="RealtimeCombat"/> (sous-lot 9.2), transmet les touches, affiche l'arène, la caméra,
    /// l'interface et les retours. Le cœur reste seul juge du combat : cette classe ne calcule aucune règle. Sous-lot 10.4 : jeu en
    /// réseau (touche M) : héberger, avec un équipier robot si l'on veut, ou rejoindre ; le combat en coopération est mené par le serveur
    /// (<see cref="NetworkSession"/>), le même écran l'affiche. Sous-lot 12.8 : le jeu s'ouvre sur l'aventure dans les Vallons d'Aube
    /// (<see cref="AdventureSession"/> : zone du monde, PNJ, quêtes, objets, métiers, chef, sauvegarde locale) ; N passe aux scènes
    /// d'entraînement, puis revient à l'aventure.
    /// </summary>
    public sealed partial class EdsGame : MonoBehaviour
    {
        private static readonly string[] ScenarioFiles =
        {
            "vallons_demo.json",      // sous-lot 11.6 : coin des Vallons, combat positionné (déplacement simulé par le moteur)
            "meute_a_vaincre.json",   // sous-lot 11.1 : loups mortels, le combat se gagne
            "entrainement_garde_parade.json",
            "mesures/s1_mannequin.json",
            "mesures/s2_duel.json",
            "mesures/s3_meute.json",
            "mesures/s4_protection.json",
            "mesures/s5_briseur.json",
        };

        private const float MoveSpeed = 5f;
        private const float FloatingSeconds = 1.2f;
        private const float MessageSeconds = 3f;

        /// <summary>V3.23.14 : durée d'un grand avis du Grand Solitaire au-dessus du héros (4,5 s avant ; essai du 17 décembre 2026).</summary>
        private const float BossAnnounceSeconds = 8f;

        private sealed class Floating
        {
            public Vector3 World;
            public string Text;
            public Color Color;
            public float Born;

            /// <summary>V3.23.5 : durée de l'écrit (les grands avis du Grand Solitaire restent plus longtemps).</summary>
            public float Seconds = FloatingSeconds;

            /// <summary>Essai du 22 décembre 2026 : un grand écrit, gardé sous la boussole et les annonces.</summary>
            public bool News;

            /// <summary>V3.27.0 : taille du nombre d'un coup.</summary>
            public float Size = 1f;
        }

        private string _repoRoot;
        private TrainingSession _session;
        private ICombatClient _combat;
        private int _scenario;
        private string _error;
        private bool _paused;
        private bool _help = true;   // V2.86 : relu au démarrage (Start), le choix du joueur (H) est gardé d'une partie à l'autre
        private const string HelpPref = "eds.aide";
        private ArenaView _arena;
        private CameraRig _camera;
        private float _playerYaw;

        /// <summary>V3.23.11 : partie chargée dont la place exacte de reprise a déjà tourné la caméra (une seule fois par chargement).</summary>
        private AdventureSession _facedAdventure;
        private bool _moving;
        private readonly List<Floating> _floating = new List<Floating>();
        private readonly List<KeyValuePair<float, string>> _messages = new List<KeyValuePair<float, string>>();

        // Sous-lot 9.4 : écran des talents ouvert (null sinon), pause d'avant son ouverture, build composé joué (null : build de référence).
        private TalentScreen _talents;
        private bool _pausedBeforeTalents;
        private CharacterBuild _customBuild;

        // Sous-lot 10.4 : jeu en réseau. Session (null : solo), menu ouvert, combat affiché, build demandé au serveur.
        private const string CoopScenario = "coop/meute_a_vaincre.json";   // sous-lot 11.1 : la meute meurt, la coopération se gagne
        private const string DuoScenario = "coop/vallons_duo.json";         // sous-lot 11.7 : les Vallons à deux, arrivée en plein combat
        private const double BotDelaySeconds = 10;
        private const string RobotBuild = "build.bastion.gardien";
        private NetworkSession _net;
        private readonly NetworkScreen _netScreen = new NetworkScreen();
        private bool _menuOpen;

        /// <summary>Caméra à la souris libre (curseur capturé) à cette image.</summary>
        private bool _freeLook;

        /// <summary>Curseur rendu par Échap (pour quitter le jeu dans l'éditeur, par exemple) ; un clic dans le jeu le reprend.</summary>
        private bool _cursorReleased;
        private NetworkCombat _shownCombat;
        private int _shownRoster;
        private string _netBuildId = "build.bastion.rempart";
        private bool _netTalentScreen;
        private string _lastCombat;

        private bool Network => _net != null;

        // Sous-lot 12.8 : aventure (null : entraînement ou réseau), ses écrans et ses repères, session de zone affichée.
        private AdventureSession _adventure;
        private readonly AdventureScreens _screens = new AdventureScreens();
        private WorldMarkers _markers;

        /// <summary>Sous-lot V2.14 : la foule du marché a déjà été demandée dans cet espace (ses places calculées une fois).</summary>
        private bool _crowdAsked;
        private int _shownSession;

        /// <summary>V3.09 : le héros était à terre à la dernière image de la session montrée (sa reprise se construit par morceaux).</summary>
        private bool _wasDefeated;

        /// <summary>
        /// Sous-lot V2.28b (2b) : rebranchements du pont affichés (passage de secteur, session renouvelée) : les corps sont refaits avec les
        /// identités du moteur d'arrivée, sans fondu (même zone, même partie).
        /// </summary>
        private int _shownRebinds;
        private int _shownMapChanges = -1;   // V2.28c : carte (fenêtre) dont le décor est montré

        // Sous-lot V2.28b (3) : créatures des autres secteurs ouverts, secteur montré (pour le passage), chef ou non (délégué gardé).
        private readonly SectorCrowd _sectorCrowd = new SectorCrowd();
        private string _shownSector;
        private System.Func<string, bool> _isBoss;

        /// <summary>Distance au-delà de laquelle une créature de l'aventure n'a pas de barre au-dessus d'elle.</summary>
        private const float OverheadRange = 25f;

        /// <summary>
        /// Sauvegarde locale de l'aventure (cadrage Q10), hors du dossier des données recopiées au lancement sur Android (il est remplacé
        /// quand le jeu change).
        /// </summary>
        /// <summary>V3.02 (5/n) : images décrites dans le journal du jeu pendant la lecture du catalogue.</summary>
        private const int CatalogWatchFrames = 40;

        private static string SavePath => Path.Combine(Application.persistentDataPath, "sauvegardes", "vallons.json");

        // Sous-lot 11.8 : commandes au doigt (téléphone, simulateur d'appareils de l'éditeur, F8 pour les forcer) ; données prêtes.
        private readonly TouchControls _touch = new TouchControls();

        /// <summary>Interface V2.1 : disposition du HUD et des commandes au doigt, partagée par les deux et refaite seulement quand elle change.</summary>
        private readonly HudLayoutV21 _hudLayout = new HudLayoutV21();
        private bool _ready;

        // Essai réaliste 6 : l'interface en jeu en uGUI (« Fragments du Seuil »), et l'aide de l'aventure découpée en touches.
        private HudView _hud;
        private IReadOnlyList<HelpKey> _adventureHelp;

        // Essai réaliste 6, étape 2 : l'arbre des Éclats (talents) ouvrable dans l'aventure (T), et les écrans de l'aventure en uGUI.
        private TalentTreeView _talentView;
        private AdventureBook _book;

        /// <summary>Essai réaliste 6, étape 3 : niveau du personnage à l'image précédente (l'annonce d'un niveau gagné), 0 : inconnu.</summary>
        private int _shownLevel;

        // Essai réaliste 7 (demandes de Damien du 28 octobre 2026) : effets en particules, musique et ambiances, Charges et quêtes vues à
        // l'image précédente (l'éclat d'or, la fanfare).
        private Effects _effects;
        private StyleAudio _music;
        private Footsteps _footsteps;   // sous-lot V2.9 (2e vague)

        /// <summary>Sous-lot V2.2 : pluie, éclairs et tonnerre de l'aventure.</summary>
        private StyleWeather _weatherFx;
        private WeatherState _weatherState;
        private WeatherLook _weatherLook = WeatherLook.Clear;
        private long _weatherKey = long.MinValue;
        private WeatherKind? _weatherForced;
        private int _lightStamp;   // V3.26.2 : dernier réglage en direct relu
        private int _shownCharges = -1;

        /// <summary>Relecture de l'essai 7 : lieu et combat pour la musique, relus quatre fois par seconde.</summary>
        private AdventureMood _mood;

        // V2.54 (passe son) : milieu sonore, hiver, neige au sol, plongée en cours, coffres et plongées déjà entendus.
        private SoundBiome _biome;
        private bool _winter;
        private float _snow;
        private bool _wading;
        private float _underwaterUntil = -1f;
        private bool _emergePending;
        private int _heardDives = -1, _heardChests = -1;

        /// <summary>
        /// V2.54 (passe son) : les bruits des actions du monde : un coffre ouvert, une plongée (la nappe sous l'eau le temps du passage, puis
        /// la remontée et le souffle). Les compteurs de la session sont relus à chaque image ; une nouvelle session repart de ses valeurs.
        /// </summary>
        private void SoundEvents(AdventureSession a)
        {
            if (_heardDives < 0 || _heardDives > a.Dives) _heardDives = a.Dives;
            if (_heardChests < 0 || _heardChests > a.ChestsOpened) _heardChests = a.ChestsOpened;
            if (a.ChestsOpened > _heardChests)
            {
                _heardChests = a.ChestsOpened;
                StyleLook.Play(Audio, StyleSound.ChestOpen, 0.8f);
            }
            if (a.Dives > _heardDives)
            {
                _heardDives = a.Dives;
                StyleLook.Play(Audio, StyleSound.Dive, 0.9f);
                _underwaterUntil = Time.time + 1.8f;
                _emergePending = true;
            }
            else if (_emergePending && Time.time >= _underwaterUntil)
            {
                _emergePending = false;
                StyleLook.Play(Audio, StyleSound.Emerge, 0.8f);
            }
        }
        private float _moodAge = 99f;
        private int _shownQuests, _shownLoot, _shownExploits;   // V3.17 : hauts faits annoncés
        private int _shownBossAnnounces, _shownBites;   // V3.23.5 : grands avis du Grand Solitaire, touches de pêche

        /// <summary>V3.23.5 : écart minimal entre deux mugissements du Grand Solitaire (s).</summary>
        private const float AurochsRoarSeconds = 8f;

        private float _aurochsRoarAt = -100f;
        private string _startupError;

        /// <summary>
        /// Sous-lot V1.9.8 : mise en scène du chapitre 1 (réveil, tutoriel, souvenir de la Rupture, Croc-Gris, silhouette, collier, « Quête
        /// passée »).
        /// </summary>
        private StoryStage _stage;

        /// <summary>Sous-lot V1.9.8 : Galeran ne porte pas l'équipement du joueur (sa lance et son armure neuve sont dessinées à part).</summary>
        private static readonly VisibleGear NoGear = new VisibleGear(WeaponLook.None, EdS.Data.Items.ItemRarity.Common, ShieldLook.None,
            EdS.Data.Items.ItemRarity.Common, false, EdS.Data.Items.ItemRarity.Common);

        /// <summary>V2.54 : l'ouverture du logo au lancement (le jeu attend dessous, gelé).</summary>
        private readonly LogoView _logo = new LogoView();

        /// <summary>V2.55 : l'écran titre vivant (après le logo, avant le jeu) ; le créateur de personnage d'une nouvelle partie attend qu'il soit fini.</summary>
        private readonly TitleView _title = new TitleView();

        private bool _creatorAfterTitle;

        /// <summary>V2.54 : un écran passager (logo d'ouverture) couvre le jeu : ni commande, ni clic, ni avancement du jeu dessous.</summary>
        private bool Overlay => _logo.Active || _title.Pending;

        private readonly InputLock<UnityEngine.EventSystems.EventSystem> _eventsLock = new InputLock<UnityEngine.EventSystems.EventSystem>();

        /// <summary>
        /// Coupe (ou rend) les clics de l'interface en uGUI ; l'IMGUI est gardée inerte par <c>GUI.enabled</c> dans <c>OnGUI</c>. Le composant coupé
        /// est gardé (<see cref="InputLock{T}"/>) : un EventSystem désactivé n'est plus <c>EventSystem.current</c> (revue Codex de la PR #208).
        /// </summary>
        private void LockInput(bool locked)
        {
            if (locked)
            {
                var cut = _eventsLock.Lock(UnityEngine.EventSystems.EventSystem.current);
                if (cut != null) cut.enabled = false;
            }
            else
            {
                var back = _eventsLock.Unlock();
                if (back != null) back.enabled = true;
            }
        }

        private IEnumerator Start()
        {
            _help = PlayerPrefs.GetInt(HelpPref, 1) == 1;   // V2.86 (pas dans l'initialiseur : Unity l'interdit)
            _logo.Start();
            _title.Begin();
            FrameProbe.Mark("début");   // V3.00 : étapes du lancement dans le journal du jeu (gel d'une minute sur le PC de Damien)
            // V3.10 (chantier des performances) : essai demandé par un fichier, code du monde compilé d'avance (fil de calcul), relevé des
            // saccades découpé jusqu'à la fin de l'image.
            PerfTrial.Read();
            if (PerfTrial.Code) CodeWarmup.Start();
            gameObject.AddComponent<FrameEdges>();
            // Correctif du sous-lot 11.8 (essai sur le Note8) : une erreur de démarrage (shader absent du jeu construit…) s'affiche au lieu
            // de laisser l'écran bloqué sur « Préparation des données du jeu… ».
            try
            {
                ApplyMobileSettings();
                DeviceQuality.Apply();   // sous-lot V2.12.4 : textures réduites sur un PC modeste (ou selon le choix du joueur), avant toute lecture
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                _startupError = "Démarrage du jeu impossible : " + e.Message;
                yield break;
            }
            // V3.01 (relevé du jeu construit sur le PC de Damien, 4 décembre 2026 : 35 s d'une seule image avant tout affichage, à lire le
            // catalogue et ce qu'il référence) : le catalogue se lit en arrière-plan pendant que le logo s'anime ; les données et la partie se
            // lisent en même temps (fil de calcul) ; les objets du jeu se font ensuite, catalogue lu.
            _title.Preparing = "Chargement des images et des sons…";
            // V3.02 (5/n) (relevé du 4 décembre 2026 : une image de 15,4 s, la lecture du catalogue entière) : Unity traite les lectures dans
            // l'ordre ; le logo et l'écran titre lisent d'abord leurs peintures et leurs polices (deux images), puis le catalogue commence. Les
            // images suivantes sont décrites dans le journal du jeu.
            yield return null;
            yield return null;
            FrameProbe.Mark("interface lue");
            FrameProbe.Watch(CatalogWatchFrames);
            ResourceRequest catalog = StyleCatalog.BeginLoad();
            int ahead = StyleShelf.Preload();   // V3.03 (2/n) : étagères des lancements précédents, à la suite du catalogue
            // Sous-lot 11.8 : sur Android, les données emportées sont d'abord recopiées dans le dossier de l'application.
            string root = null, problem = null;
            yield return GameFiles.Prepare(FindRepoRoot(), (r, e) =>
            {
                root = r;
                problem = e;
            });
            _repoRoot = root ?? FindRepoRoot();
            UiTexts.Load(Path.Combine(_repoRoot, "data", "v0"));   // interface V2.1 : libellés du HUD et des commandes au doigt
            FrameProbe.Mark("données prêtes");
            // V3.00 (essai sur le PC du 3 décembre 2026 : une minute figée sur l'écran titre au lancement) : la partie est lue sur un fil de
            // calcul pendant que l'écran s'anime ; seul le décor se construit ensuite sur le fil du jeu.
            System.Threading.Tasks.Task<(AdventureSession, MapWarmup.Prepared)> reading = problem == null ? StartPreload() : null;
            while (catalog != null && !catalog.isDone) yield return null;
            StyleCatalog.EndLoad(catalog);
            FrameProbe.Mark("catalogue lu");
            if (ahead == 0) ahead = StyleShelf.PreloadAll(StyleCatalog.Loaded);   // V3.03 (3/n) : sans liste, toutes (comme la V3.02)
            // V3.03 (2/n) : les objets du jeu et la zone attendent les étagères lues d'avance (une lecture immédiate les attendrait toutes,
            // sur une seule image).
            while (!StyleShelf.AheadDone) yield return null;
            FrameProbe.Mark("étagères lues d'avance : " + ahead);
            FrameProbe.Textures();   // V3.02 : textures en chargement progressif, mémoire (journal du jeu)
            _title.Preparing = "Préparation du monde…";
            // V3.03 (10/n) (relevé du jeu construit du 4 décembre 2026 : 0,8 à 1,2 s d'une seule image ici) : un objet du jeu par image, dans
            // le même ordre qu'avant ; une erreur arrête le démarrage comme avant.
            var parts = new (string Name, Action Make)[]
            {
                ("caméra", () => _camera = CameraRig.Create()),
                ("arène", () => _arena = new ArenaView()),
                ("interface", () =>
                {
                    _hud = HudView.Create();
                    _creator = new HeroCreatorView(_hud.CenterFrame);   // sous-lot V2.16 : créateur de personnage
                    _hud.OnCreator(OpenCreator);
                    _hud.OnQuitAdventure(() => _quitAdventure = _adventure != null);   // V2.53.3
                    // Essai réaliste 9 : réglages de la caméra dans la pause (souris libre ou clic maintenu, haut-bas inversé, sensibilité).
                    _hud.OnSettings(() => _camera.SetClickLook(!_camera.ClickLook), () => _camera.SetInvertY(!_camera.InvertY),
                        step => _camera.SetSensitivity(_camera.Sensitivity + step));
                }),
                ("talents", () => _talentView = TalentTreeView.Create()),
                ("livre", () => _book = AdventureBook.Create()),
                ("effets", () =>
                {
                    _effects = Effects.Create();   // essai réaliste 7 : rien sans le shader des particules
                    _arena.Effects = _effects;   // sous-lot V2.9.1 : braises et traînée des échos
                }),
                ("ambiance", () => StyleWorld.Ambience(_camera.Camera)),   // essai réaliste : ciel, lumière, brume, couleurs (rien sans catalogue)
                ("mise en scène", () => _stage = new StoryStage(_camera.Camera.transform)),   // sous-lot V1.9.8
            };
            foreach ((string name, Action make) in parts)
            {
                try
                {
                    make();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    _startupError = "Démarrage du jeu impossible : " + e.Message;
                }
                if (_startupError != null) yield break;
                FrameProbe.Lap("objets du jeu : " + name);
                yield return null;
            }
            FrameProbe.Mark("objets du jeu prêts");
            // V3.02 (3/n) : shaders préchauffés par petits paquets pendant que la partie se lit (au lieu de la première image du monde).
            foreach (bool _ in ShaderWarmup.Steps()) yield return null;
            FrameProbe.Mark("shaders préchauffés (" + ShaderWarmup.Warmed + ")");
            if (reading != null) yield return FinishPreload(reading);
            FrameProbe.Mark("partie lue d'avance");
            if (problem != null)
            {
                _ready = true;
                RefuseAdventure(AdventureRefusal.DataRefused, "Impossible de préparer les données du jeu : " + problem);
            }
            else
            {
                // V3.00 (même essai) : l'aventure s'ouvre en plusieurs images, l'écran titre et la fenêtre (Windows) reprennent la main entre
                // deux morceaux ; le jeu reste « en préparation » (_ready faux : ni commandes ni monde qui avance) jusqu'au dernier.
                yield return OpenStepByStep();
                _ready = true;
                FrameProbe.Mark("aventure ouverte");
                // V3.05 (8e partie) : une porte vers le dehors attend aussi le décor caché de l'arrivée, comme un joueur qui s'en approche.
                _doorTrial = DoorTrial.Requested(_adventure, door => _arrival.ReadyFor(_adventure, door, _knownMaps) && !_arrival.WindowPending
                    && !_arena.NextBuilding, () => _arrival.Outcome
                    + " en " + _arrival.Seconds.ToString("0.0") + " s, carte d'arrivée " + _arrival.MapMs.ToString("0") + " ms",   // V3.05 (3e partie)
                    TravelLater);   // V3.05 (8e partie) : le voyage comme dans le jeu (écran noir, puis voyage)
                FrameProbe.Mark("étagères du catalogue lues : " + StyleShelf.Loads + " (d'avance : " + StyleShelf.Hits + ")");   // V3.03
                StyleShelf.SaveUsed();
                StyleCatalog.EndUploads();   // V3.03 (4/n)
                StartupProfile.Opened();
                FrameProbe.Watch(StartupWatchFrames);
            }
        }

        /// <summary>V3.00 : images décrites dans le journal du jeu après l'ouverture de l'aventure et après l'écran titre.</summary>
        private const int StartupWatchFrames = 12;

        /// <summary>
        /// Sous-lot 11.8 : réglages allégés sur téléphone : 60 images/s au plus, écran toujours allumé pendant le jeu, téléphone tenu à
        /// l'horizontale (dans les deux sens), sans ombres ni anticrénelage.
        /// </summary>
        private static void ApplyMobileSettings()
        {
            if (!Application.isMobilePlatform) return;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;
            QualitySettings.shadows = ShadowQuality.Disable;
            QualitySettings.antiAliasing = 0;
        }

        /// <summary>
        /// Dossier du dépôt (données <c>data/v0</c> et scénarios) : le parent du projet Unity dans l'éditeur ; pour un jeu construit
        /// (sous-lot 10.4, essai à deux postes), le premier dossier parent qui les contient (construire dans <c>unity/Build/</c>).
        /// </summary>
        private static string FindRepoRoot()
        {
            string fallback = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            for (int i = 0; i < 6 && !string.IsNullOrEmpty(dir); i++)
            {
                if (Directory.Exists(Path.Combine(dir, "data", "v0")) && Directory.Exists(Path.Combine(dir, "scenarios"))) return dir;
                dir = Path.GetDirectoryName(dir);
            }
            return fallback;
        }

        private void OnDestroy() => StopNetwork();

        private void OnApplicationQuit()
        {
            StyleShelf.SaveUsed(true);   // revue Codex de la PR #320 (2e tour) : les étagères servies depuis la dernière liste
            SaveAdventure(false);
            StopNetwork();
        }

        // --- Aventure (sous-lot 12.8) --------------------------------------------------------------------------------------------

        /// <summary>V3.00 : partie lue d'avance sur un fil de calcul (démarrage), prise par <see cref="StartAdventure"/> ; null sinon.</summary>
        private AdventureSession _preloaded;

        /// <summary>V3.03 (9/n) : relief de la zone calculé avec la partie lue d'avance (repris par <see cref="OpenAdventure"/>), ou null.</summary>
        private MapWarmup.Prepared _prepared;

        /// <summary>
        /// V3.00 (essai sur le PC du 3 décembre 2026 : une minute figée au lancement) : lit la partie (données, sauvegarde, monde) sur un fil de
        /// calcul pendant que le logo et l'écran titre s'animent (V3.01 : et que le catalogue se lit) ; rend la tâche, que
        /// <see cref="FinishPreload"/> attend. Le cœur n'appelle pas Unity : rien d'autre ne le touche pendant ce temps. Une erreur laisse
        /// <see cref="_preloaded"/> vide : <see cref="StartAdventure"/> relit alors la partie et montre l'erreur comme avant.
        /// </summary>
        private System.Threading.Tasks.Task<(AdventureSession, MapWarmup.Prepared)> StartPreload()
        {
            _preloaded = null;
            _prepared = null;
            SaveFolderMigration.Run();   // avant la lecture : la sauvegarde de l'ancien dossier est reprise (une seule fois)
            string data = Path.Combine(_repoRoot, "data", "v0"), scenarios = Path.Combine(_repoRoot, "scenarios"), save = SavePath;
            return System.Threading.Tasks.Task.Run(() =>
            {
                // V3.09 (essai joué du 8 décembre 2026, soir, défaut 6 : l'écran titre à 3 à 6 images par seconde pendant la lecture) : le fil
                // de lecture passe après le jeu et le rendu (un processeur de quatre cœurs : sans cela, l'écran titre attendait).
                System.Threading.Thread worker = System.Threading.Thread.CurrentThread;
                System.Threading.ThreadPriority before = worker.Priority;
                try
                {
                    worker.Priority = System.Threading.ThreadPriority.BelowNormal;
                }
                catch (Exception)
                {
                    // une plateforme qui refuse : la lecture se fait quand même
                }
                try
                {
                // V3.23.11 : la date réelle dès le chargement (glace du lac ouverte dès la première session ; place exacte d'une sauvegarde d'essai).
                AdventureSession session = AdventureSession.LoadAt(data, scenarios, save, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                // V3.03 (9/n) : carte, Bourg, champs et relief de la zone calculés ici plutôt que sur le fil du jeu ; un échec n'empêche pas
                // la partie (le fil du jeu les recalcule alors, et montre l'erreur comme avant).
                MapWarmup.Prepared prepared = null;
                try
                {
                    prepared = MapWarmup.Prepare(session);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("Carte de la zone préparée d'avance : échec, recalculée à l'ouverture (" + e.Message + ")");
                }
                return (session, prepared);
                }
                finally
                {
                    try
                    {
                        worker.Priority = before;   // le fil revient au groupe commun tel qu'il était
                    }
                    catch (Exception)
                    {
                        // rien à rendre
                    }
                }
            });
        }

        /// <summary>V3.00 : attend la partie lue par <see cref="StartPreload"/> (l'écran s'anime pendant ce temps) et la garde.</summary>
        private IEnumerator FinishPreload(System.Threading.Tasks.Task<(AdventureSession, MapWarmup.Prepared)> task)
        {
            while (!task.IsCompleted) yield return null;
            if (task.Status == System.Threading.Tasks.TaskStatus.RanToCompletion)
            {
                (_preloaded, _prepared) = task.Result;
                Remember(_prepared);   // V3.05 (2e partie) : la zone du départ, reprise en y revenant
            }
            else if (task.Exception != null) Debug.LogWarning("Partie lue d'avance : échec, relue au démarrage (" + task.Exception.GetBaseException().Message + ")");
        }

        /// <summary>
        /// V3.06 : rouvre l'aventure derrière l'écran titre après « Quitter l'aventure » : la partie lue sur un fil de calcul
        /// (<see cref="StartPreload"/>), puis ouverte par morceaux (<see cref="OpenAdventure"/>), une image entre chacun ; le jeu reste « en
        /// préparation » (<see cref="_ready"/> faux) jusqu'au dernier.
        /// </summary>
        private IEnumerator ReopenAdventure(bool releaseLeft = false)
        {
            // Relecture indépendante de la PR #330 : une erreur ne laisse jamais le jeu « en préparation » (l'écran titre attendrait
            // toujours) : l'écran de refus la montre.
            if (releaseLeft && PerfTrial.Release) yield return ReleaseLeftAdventure();   // V3.10 (chantier des performances, défaut 6) : après « Quitter l'aventure » seulement
            System.Threading.Tasks.Task<(AdventureSession, MapWarmup.Prepared)> reading = null;
            try
            {
                reading = StartPreload();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            if (reading != null) yield return FinishPreload(reading);
            yield return OpenStepByStep();
            _ready = true;
            FrameProbe.Mark("aventure rouverte");
        }

        /// <summary>Ouvre l'aventure un morceau par image ; une erreur en route mène à l'écran de refus, jamais à un jeu resté « en préparation ».</summary>
        private IEnumerator OpenStepByStep()
        {
            IEnumerator<bool> steps = OpenAdventure().GetEnumerator();
            while (true)
            {
                bool more;
                try
                {
                    more = steps.MoveNext();
                }
                catch (Exception e)
                {
                    RefuseAdventure(e);
                    more = false;
                }
                if (!more) break;
                yield return null;
            }
        }

        /// <summary>
        /// Essai du 28 décembre 2026 : l'aventure ne peut pas s'ouvrir : phrase montrée par l'écran de refus (jamais l'arène d'entraînement) ; non
        /// null tant que cet écran couvre le jeu.
        /// </summary>
        private string _refusal;

        /// <summary>Seconde ligne de l'écran de refus (ce qu'est devenue la sauvegarde) et son menu.</summary>
        private string _refusalNote;

        private RefusalMenu _refusalMenu;

        /// <summary>Sauvegarde mise de côté par « Nouvelle partie », tant que la nouvelle partie n'est pas ouverte ; null sinon.</summary>
        private IReadOnlyList<KeyValuePair<string, string>> _setAside;

        private void RefuseAdventure(Exception e)
        {
            Debug.LogException(e);
            RefuseAdventure(AdventureRefusal.Sentence(e), null, AdventureRefusal.SaveInCause(e));
        }

        /// <summary>Montre l'écran de refus. Rien n'est écrit : sans aventure, aucune sauvegarde ne part (<see cref="SaveAdventure"/>).</summary>
        private void RefuseAdventure(string sentence, string detail, bool saveInCause = false)
        {
            if (detail != null) Debug.LogError(detail);
            _adventure = null;
            _preloaded = null;
            _prepared = null;
            _combat = null;
            // Une aventure à moitié ouverte ne laisse ni sa musique, ni sa météo, ni ses repères.
            _music?.Destroy();
            _music = null;
            _weatherFx?.Destroy();
            _weatherFx = null;
            _markers?.Destroy();
            _markers = null;
            DropMarkersAside();
            _shownZone = null;
            StyleWorld.SetWeather(null);
            StyleWorld.SetFeast(FeastMood.None);
            HumanBodies.Feast = 0;
            _refusal = sentence;
            _refusalMenu = new RefusalMenu(saveInCause);
            _refusalNote = AdventureRefusal.Untouched;
            // La nouvelle partie ne s'est pas ouverte : l'ancienne revient à sa place, sinon on dit où elle est.
            if (_setAside != null && _setAside.Count > 0 && !SaveStore.TryRestore(_setAside))
            {
                _refusalNote = AdventureRefusal.KeptAt(_setAside[0].Value);
                Debug.LogWarning(_refusalNote);
            }
            _setAside = null;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>« Réessayer » : les données sont préparées de nouveau, puis l'aventure rouverte derrière l'écran titre.</summary>
        private IEnumerator RetryAdventure()
        {
            _refusal = null;
            _ready = false;
            string root = null, problem = null;
            yield return GameFiles.Prepare(FindRepoRoot(), (r, e) =>
            {
                root = r;
                problem = e;
            });
            if (problem != null)
            {
                _ready = true;
                RefuseAdventure(AdventureRefusal.DataRefused, "Impossible de préparer les données du jeu : " + problem);
                yield break;
            }
            _repoRoot = root;
            UiTexts.Load(Path.Combine(_repoRoot, "data", "v0"));
            _title.Begin();
            yield return ReopenAdventure();
        }

        /// <summary>Clavier de l'écran de refus, comme l'écran titre (flèches, Entrée, Échap, qui est aussi le Retour d'Android).</summary>
        private void ReadRefusalKeys()
        {
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.LeftArrow)) _refusalMenu.Move(-1);
            else if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.RightArrow)) _refusalMenu.Move(1);
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) DoRefusal(_refusalMenu.Activate());
            else if (Input.GetKeyDown(KeyCode.Escape)) _refusalMenu.Back();
        }

        private void DoRefusal(RefusalAction action)
        {
            if (action == RefusalAction.Retry) StartCoroutine(RetryAdventure());
            else if (action == RefusalAction.Quit) Application.Quit();
            else if (action == RefusalAction.NewGame)
            {
                if (BackupSave()) StartCoroutine(RetryAdventure());   // plus de sauvegarde à sa place : une nouvelle partie
                else _refusalNote = AdventureRefusal.NotSetAside;
            }
        }

        private void DrawRefusal()
        {
            float x = Hud.Width / 2f - 420f, y = Hud.VirtualHeight / 2f - 140f;
            Hud.Fill(new Rect(0f, 0f, Hud.Width, Hud.VirtualHeight), new Color(0.05f, 0.05f, 0.08f, 1f));
            Hud.Centered(new Rect(x, y, 840f, 40f), AdventureRefusal.Title, new Color(1f, 0.847f, 0.541f));
            Hud.Centered(new Rect(x, y + 80f, 840f, 40f), _refusal, Color.white);
            Hud.Centered(new Rect(x, y + 130f, 840f, 40f), _refusalMenu.Confirming ? "Effacer la sauvegarde ?" : _refusalNote, Color.white);
            for (int i = 0; i < _refusalMenu.Count; i++)
            {
                string label = RefusalMenu.Label(_refusalMenu.ItemAt(i));
                if (i == _refusalMenu.Selected) label = "›  " + label + "  ‹";
                if (!Hud.Button(new Rect(x + 220f, y + 200f + i * 68f, 400f, 56f), label, true)) continue;
                _refusalMenu.Hover(i);
                DoRefusal(_refusalMenu.Activate());
                return;   // la liste des rangées a pu changer
            }
        }

        /// <summary>
        /// V3.10 (chantier des performances, défaut 6 de l'essai joué du 8 décembre 2026, soir : l'écran titre lent après « Quitter
        /// l'aventure ») : la partie quittée est détruite à la fin de l'image ; ses modèles, textures et sons faits pendant le jeu sont ensuite
        /// rendus à la mémoire (avec la mémoire gérée), avant de relire la partie.
        /// </summary>
        private IEnumerator ReleaseLeftAdventure()
        {
            yield return null;
            AsyncOperation unload = Resources.UnloadUnusedAssets();
            while (unload != null && !unload.isDone) yield return null;
            GC.Collect();
            FrameProbe.Mark("mémoire de la partie quittée rendue");
        }

        /// <summary>Ouvre l'aventure (sauvegarde reprise, ou nouvelle partie) ; si le monde ne se charge pas, l'écran de refus.</summary>
        private void StartAdventure()
        {
            try
            {
                foreach (bool _ in OpenAdventure()) { }
            }
            catch (Exception e)
            {
                RefuseAdventure(e);
            }
        }

        /// <summary>
        /// Ouvre l'aventure par morceaux (V3.00) : chaque <c>true</c> rendu marque un point où le démarrage peut laisser passer une image
        /// (<see cref="Start"/>) ; <see cref="StartAdventure"/> enchaîne tous les morceaux dans la même image, comme avant.
        /// </summary>
        private IEnumerable<bool> OpenAdventure()
        {
            _error = null;
            _refusal = null;
            FrameProbe.Lap("démarrage : avant l'aventure");   // V3.00 : relevé du démarrage (gel d'une minute au lancement sur le PC de Damien)
            SaveFolderMigration.Run();   // V2.74 : les sauvegardes de « DefaultCompany/unity » passent au dossier de « Éclats du Seuil »
            DisplaySetting.Restore();   // V2.73 : plein écran et résolution choisis à une partie précédente
            FrameProbe.Lap("démarrage : dossier et écran");
            bool failed = false;
            try
            {
                _adventure = _preloaded ?? AdventureSession.LoadAt(Path.Combine(_repoRoot, "data", "v0"), Path.Combine(_repoRoot, "scenarios"), SavePath,
                    DateTimeOffset.UtcNow.ToUnixTimeSeconds());   // V3.23.11 : la date réelle dès le chargement
                _preloaded = null;
                AdventureRefusal.RequireReadableSave(_adventure.SaveProblem, _adventure.SaveFromNewer);   // jamais une nouvelle partie par-dessus une sauvegarde illisible
                FrameProbe.Lap("démarrage : partie lue");
                _ownedMountKnown = false;   // relecture de la PR #184 : pas d'annonce du cheval au chargement
                _mealsSeen = 0;   // V2.56.1 (relecture indépendante) : une session neuve part de zéro repas, sans faux repas
                _eatUntil = 0f;
            }
            catch (Exception e)
            {
                RefuseAdventure(e);
                failed = true;
            }
            if (failed) yield break;
            FrameProbe.Mark("partie prise");
            yield return true;
            HumanBodies.HeroLook = _adventure.HeroLook;   // sous-lot V2.16 : l'aspect choisi du héros, repris avec la sauvegarde
            HumanBodies.HeroWorn = HeroArmor.For(_adventure.World.Inventory);   // V2.87 : le héros habillé de son armure portée
            HumanBodies.HeroDressed = null;
            // V3.03 (9/n) : le relief calculé avec la partie lue d'avance, s'il vaut pour cette carte.
            StyleWorld.UseRelief(_adventure.Map, _prepared != null && _prepared.Fits(_adventure.Map) ? _prepared.Relief : null);   // revue Codex de la PR #144 : le relief de la zone avant ses repères
            _prepared = null;
            FrameProbe.Lap("démarrage : relief");   // V3.03 (9/n)
            _markers?.Destroy();   // revue Codex de la PR #210 : une nouvelle partie lancée sur une sauvegarde chargée ne garde pas les anciens repères
            DropMarkersAside();   // V3.05 (8e partie) : ni les repères gardés de côté
            _arena?.DropAside();   // ni le décor et les cases du sol d'une autre partie
            // V3.03 (11/n) : les repères par morceaux, une image chacun (tous posés avant la suite).
            _markers = new WorldMarkers(_adventure, true) { Signature = WorldMarkers.SignatureOf(_adventure) };
            _markersOutdoors = !_adventure.Indoors && !_adventure.Map.Underground;   // essai du 7 décembre 2026 : pas ceux des égouts
            while (_markers.Step())
            {
                FrameProbe.Lap("démarrage : repères et PNJ (morceau)");
                yield return true;
            }
            FrameProbe.Lap("démarrage : repères et PNJ");
            FrameProbe.Mark("repères et PNJ");
            yield return true;
            _crowdAsked = false;   // sous-lot V2.14 : nouvel espace, nouvelle foule
            _shownZone = _adventure.CurrentZone;
            _adventureHelp = null;
            _shownLevel = 0;
            _hud?.NewGame();   // V3.26.1 : une autre partie remontre tout
            _shownQuests = _adventure.QuestsAnnounced;
            _shownLoot = _adventure.LootAnnounced;
            _shownGathers = _adventure.GathersAnnounced;
            _shownExploits = _adventure.ExploitsAnnounced;
            _shownBossAnnounces = _adventure.WorldBossAnnounced;   // V3.23.5
            _shownBites = _adventure.BitesAnnounced;
            if (_music == null && _camera != null)
            {
                // Revue Codex de la PR #63 : la musique part dès l'ouverture de l'aventure ; l'écouteur de la caméra doit exister avant elle
                // (sinon elle reste muette jusqu'au premier bruitage).
                EnsureListener();
                _music = StyleAudio.Create(_camera.Camera.transform);   // essai réaliste 7
            }
            if (_weatherFx == null) _weatherFx = StyleWeather.Create();   // sous-lot V2.2 : pluie, éclairs, tonnerre
            // Sous-lot V1.9.8 : le réveil d'une nouvelle partie. V2.55 (revue Codex de la PR #210) : toujours AVANT ShowAdventureSession (Begin remet la mise en
            // scène à zéro, ShowAdventureSession construit le décor du souvenir) ; sous l'écran titre le réveil ne court pas (son temps passe dans AfterSync, que
            // Update n'atteint pas tant que l'écran couvre le jeu).
            _stage?.Begin(_adventure);
            FrameProbe.Lap("démarrage : musique, météo, réveil");
            FrameProbe.Mark("musique, météo, réveil");
            StartupProfile.Begin();   // V3.03 (6/n) : jeu de mesure seulement, juste avant la construction de la zone
            yield return true;
            foreach (bool step in ShowAdventureSessionSteps(true)) yield return step;   // V3.01 : la zone par morceaux
            FrameProbe.Lap("démarrage : fin de la zone");
            FrameProbe.Mark("zone construite");
            yield return true;
            // Revue Codex de la PR #210 : l'équipement est montré dès maintenant (UpdateAdventure ne tourne pas sous l'écran titre : le héros du titre serait nu).
            _visibleGear = GearLooks.For(_adventure.World.Inventory, _visibleGear, _adventure.HeroicTints);   // V3.24.4 : apparences héroïques portées
            _arena.ShowGear(_adventure.InScene ? NoGear : _visibleGear);
            FrameProbe.Lap("démarrage : équipement du héros");
            // V3.10 (chantier des performances, défaut 7 de l'essai du 8 décembre 2026, soir) : sous l'écran titre, les premières images de
            // la zone sont répétées (repères et PNJ, décor, puis deux rendus du monde derrière l'écran opaque) ; « Continuer » ne les paie plus.
            if (_title.Pending && PerfTrial.Rehearsal)
            {
                for (int pass = 0; pass < RehearsalPasses; pass++)
                {
                    yield return true;
                    RehearseShown(_adventure, pass == 0 ? 0f : RehearsalDelta);
                }
                FrameProbe.Mark("premières images répétées");
                _warmRenders = WarmRenders;
                for (int i = 0; i < WarmRenders; i++) yield return true;
                foreach (bool step in SettleShown(_adventure)) yield return step;   // V3.27.1
            }
            if (!_adventure.IsNewGame && !_adventure.Indoors && !_title.Pending) StartLoading();   // V2.53 : la reprise d'une sauvegarde montre le lieu où elle reprend (l'écran titre, s'il est là, tient ce rôle)
            if (_adventure.IsNewGame)
            {
                _camera?.ResetView();   // V2.95 (défaut 5) : la nouvelle partie part de la vue par défaut
                if (_title.Pending) _creatorAfterTitle = true;   // V2.55 : le créateur s'ouvre après l'écran titre
                else OpenCreator();
            }
            // sous-lot V2.16 : à la création du héros, il choisit son aspect (Annuler : l'aspect par défaut)
            _setAside = null;   // ouverte : l'ancienne partie reste à l'abri
        }

        private HeroCreatorView _creator;

        /// <summary>Sous-lot V2.16 : ouvre le créateur de personnage (le jeu est en pause tant qu'il est ouvert).</summary>
        private void OpenCreator()
        {
            if (_adventure == null || _creator == null) return;
            StyleCatalog catalog = StyleCatalog.Loaded;
            _paused = true;
            _creator.Show(_adventure.HeroLook, catalog != null ? catalog.MadeModels : null, ApplyLook);
            _previewed = 0;
            _lastChoice = 0;
            // V2.96 (essai joué du 2 décembre 2026, défaut 3) : le héros prend tout de suite l'aspect que montrent les choix (avant : le
            // paladin de départ jusqu'au premier clic) ; la caméra se place face à lui d'après son orientation réelle (avant : celle de la
            // caméra, encore à 0 au début d'une partie : on voyait son dos).
            if (!ReferenceEquals(HumanBodies.HeroLook, _creator.Draft) && !Equals(HumanBodies.HeroLook, _creator.Draft)) ShowLook(_creator.Draft);
            float heroYaw = _playerYaw;
            if (_combat != null && _combat.Player().View.Facing is EdS.Domain.Space.GroundVector f) heroYaw = Mathf.Atan2(f.X.Raw, f.Z.Raw) * Mathf.Rad2Deg;
            _camera.Portrait(true, heroYaw);   // V2.90 : la caméra devant le héros pendant le créateur
        }

        /// <summary>V2.90 : choix du créateur déjà montrés sur le héros, et temps depuis le dernier choix (aperçu après une courte pause).</summary>
        private int _previewed, _lastChoice;
        private float _sinceChoice;

        /// <summary>
        /// V2.90 (essai joué du 1er décembre 2026, défaut 5) : pendant le créateur, le héros prend l'aspect choisi 0,3 s après le dernier
        /// clic (les corps sont refaits, comme au « Valider ») ; fermé sans valider, il reprend l'aspect d'avant et la caméra son angle.
        /// </summary>
        private void PreviewLook()
        {
            if (_creator == null || _adventure == null) return;
            if (_creator.Open)
            {
                if (_creator.Changes == _previewed)
                {
                    _sinceChoice = 0f;
                    return;
                }
                // Relecture indépendante de la PR #304 : 0,3 s après le dernier clic (chaque nouveau choix relance l'attente).
                if (_creator.Changes != _lastChoice)
                {
                    _lastChoice = _creator.Changes;
                    _sinceChoice = 0f;
                }
                _sinceChoice += Time.unscaledDeltaTime;
                if (_sinceChoice < 0.3f) return;
                _previewed = _creator.Changes;
                ShowLook(_creator.Draft);
                return;
            }
            _camera.Portrait(false, _playerYaw);
            if (_previewed > 0 && !ReferenceEquals(HumanBodies.HeroLook, _adventure.HeroLook)) ShowLook(_adventure.HeroLook);   // annulé : l'aspect d'avant
            _previewed = 0;
        }

        private void ShowLook(SavedLook look)
        {
            HumanBodies.HeroLook = look;
            _arena.Populate(_combat, _adventure.Map);
            _shownMapChanges = _adventure.MapChanges;
        }

        /// <summary>Sous-lot V2.16 : garde l'aspect choisi (sauvegarde) et redessine le héros.</summary>
        private void ApplyLook(SavedLook look)
        {
            if (_adventure == null) return;
            try
            {
                _adventure.ChooseLook(look);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException)
            {
                // Sauvegarde impossible : l'aspect n'est pas appliqué (l'ancien reste), le joueur peut réessayer.
                Debug.LogException(e);
                Say("Aspect non sauvegardé : " + e.Message);
                _paused = false;
                return;
            }
            HumanBodies.HeroLook = look;
            _previewed = 0;   // V2.90 : validé, l'aperçu devient l'aspect gardé (rien à rendre à la fermeture)
            _arena.Populate(_combat, _adventure.Map);   // le héros reprend son corps avec le nouvel aspect
            _shownMapChanges = _adventure.MapChanges;
            _paused = false;
        }

        /// <summary>V2.53 : montre l'écran de chargement peint du lieu où est le personnage, avec sa phrase d'Orsédia.</summary>
        private void StartLoading()
        {
            LoadingScreen screen = _adventure.LoadingHere();
            _loading.Start(screen, _adventure.Text(screen.TextKey));
        }

        /// <summary>
        /// V2.98 (saccade d'environ 1 s sur ce PC, relevée au V2.97 : la première recherche de chemin d'une créature d'une nouvelle taille
        /// construisait la grille de navigation de sa classe pendant l'image) : dès qu'une zone (ou un secteur) a un nouveau moteur, et dès
        /// que l'espace montré change, les grilles des emprises de ses combattants et celle des passants sont préparées sur les fils de
        /// calcul, pendant l'écran de chargement, puis confiées au navigateur à l'image suivante. Le combat ne change pas : une grille pas
        /// encore prête est construite comme avant, la même.
        /// </summary>
        private readonly NavWarmup _navWarmup = new NavWarmup();

        private CombatEngine _warmedEngine;
        private WalkPaths _warmedWalks;

        private void WarmNavigation(AdventureSession a)
        {
            CombatEngine engine = a.World.Zone.Engine;
            WalkPaths walks = _arena != null ? _arena.WalkPaths : null;
            if (!ReferenceEquals(engine, _warmedEngine) || !ReferenceEquals(walks, _warmedWalks))
            {
                _warmedEngine = engine;
                _warmedWalks = walks;
                EdS.Domain.Space.Navigator fighters = engine.PathNavigator, walkers = walks != null ? walks.Navigator : null;
                _navWarmup.Forget(fighters, walkers);   // les préparations d'une zone quittée ne sont pas adoptées
                if (fighters != null) _navWarmup.Start(fighters, NavWarmup.Radii(a.World.Zone.Setup));
                if (walkers != null) _navWarmup.Start(walkers, new[] { walks.Radius });
            }
            _navWarmup.Poll();
        }

        /// <summary>V2.69 : images à laisser passer sous l'écran de chargement avant de construire la nouvelle zone (une pour qu'il soit dessiné).</summary>
        private int _buildWait = -1;

        /// <summary>V2.69 : durée de l'image qui a changé la session (ce qui précède la construction : la logique du voyage ou de la porte).</summary>
        private float _changeFrame;

        /// <summary>Revue Codex de la PR #283 : instant (horloge réelle) du début de l'image d'aventure, pour chronométrer ce qui précède le changement de session.</summary>
        private float _updateStart;

        /// <summary>
        /// V2.69 (essai joué du 30 novembre 2026, point 3 : « 35 à 85 s d'écran figé, sans écran de chargement ») : un changement de zone
        /// (porte, voyage rapide) montre d'abord l'écran de chargement, tenu opaque, laisse une image le dessiner, puis construit la zone ; la
        /// construction est chronométrée dans le journal du jeu (<c>Changement de zone</c>), pour savoir ce qui est lent.
        /// </summary>
        private void ChangeSession(AdventureSession a)
        {
            bool zoneChange = _shownZone != null && (a.CurrentZone != _shownZone || a.Travels != _shownTravels);
            // V3.09 (essai joué du 8 décembre 2026, soir, défaut 3 : une image de 0,4 à 0,6 s à la reprise après une chute : la zone
            // reconstruite d'un bloc, créatures et carte comprises) : la reprise se construit aussi par morceaux, sous un écran noir court.
            bool revive = !zoneChange && _shownZone != null && _wasDefeated;
            // V3.11 (essai joué du 9 décembre 2026, défaut 1 : « Faire halte » figeait le jeu 11,2 s, la zone reconstruite d'un bloc ; défaut 2 :
            // la carte refaite par la halte n'était pas gardée, la reprise suivante la recalculait 2,3 s) : tout changement de session après
            // la première (porte, voyage, reprise, halte) se construit par morceaux, sa carte préparée sur un fil de calcul puis gardée.
            bool stepped = _shownZone != null;
            if (_buildWait < 0 && stepped)
            {
                _changeFrame = Time.realtimeSinceStartup - _updateStart;
                LoadingScreen screen = a.LoadingHere();
                // V3.05 (2e partie) : une porte passe d'abord par un écran noir court ; si la construction dure (grande aire), l'écran peint
                // prend sa place (StepChange). Un voyage garde l'écran peint d'emblée.
                _changeScreen = screen;
                _changeText = a.Text(screen.TextKey);
                if (!revive && a.Travels != _shownTravels) _loading.StartHold(screen, _changeText);
                else _loading.StartQuickHold();
                _buildWait = 1;
                return;
            }
            if (_buildWait > 0)
            {
                _buildWait--;
                return;
            }
            _buildWait = -1;
            string from = _shownZone;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            // V3.05 (essai automatique du 5 décembre 2026 : 4 à 18 s d'une seule image en revenant dans les Vallons) : un changement de zone se
            // construit par morceaux sous l'écran de chargement, une image après l'autre (StepChange) ; le monde attend. V3.09 : la reprise
            // après une chute aussi.
            if (stepped)
            {
                // La carte, le Bourg, les champs et le relief de la nouvelle zone se calculent d'abord sur un fil de calcul (1,3 à 1,5 s d'une
                // image dans les Vallons, essai du 5 décembre 2026) : rien d'autre ne touche la partie pendant ce temps (le monde attend).
                AdventureSession session = a;
                MapWarmup.Prepared[] known = _knownMaps.ToArray();   // V3.05 (2e partie) : relief, Bourg et champs des visites précédentes
                _changing = ChangeSteps(System.Threading.Tasks.Task.Run(() => MapWarmup.Prepare(session, known))).GetEnumerator();
                _changeWork = new System.Diagnostics.Stopwatch();
                _changeFrames = 0;
                FrameProbe.BeginTrace();
                ZoneChanging = true;
                _changeFrom = from;
                _changeClock = clock;
                StepChange();
                return;
            }
            try
            {
                ShowAdventureSession();
            }
            catch (Exception e)
            {
                // Relecture indépendante de la PR #283 : une construction qui échoue ne tient pas l'écran à jamais et ne se rejoue pas à chaque image.
                Debug.LogException(e);
                _shownSession = a.Opened;
                _shownZone = a.CurrentZone;
                _shownTravels = a.Travels;
            }
            finally
            {
                _loading.EndHold();
            }
            clock.Stop();
            if (zoneChange)
                Debug.Log("Changement de zone : " + from + " -> " + a.CurrentZone + " : image du changement " + _changeFrame.ToString("0.0")
                    + " s, construction du décor " + (clock.ElapsedMilliseconds / 1000f).ToString("0.0") + " s (repères " + _markersSeconds.ToString("0.0")
                    + " s, créatures " + _populateSeconds.ToString("0.0") + " s)");
        }

        private float _markersSeconds, _populateSeconds;

        /// <summary>V3.05 (8e partie) : voyage rapide à faire à la prochaine image (l'écran noir est déjà là), ou null.</summary>
        private TravelDestination _travelLater;

        /// <summary>V3.05 (8e partie) : voyage de l'essai des portes, par le même chemin que le livre (écran noir, puis voyage).</summary>
        private void TravelLater(TravelDestination destination)
        {
            _travelLater = destination;
            _loading.StartQuickHold();
        }

        /// <summary>V3.05 (3e partie) : essai des portes du jeu construit en cours, ou null.</summary>
        private DoorTrial _doorTrial;

        /// <summary>V3.05 (3e partie) : zone suivante préparée en approchant d'une porte (carte, relief, sol).</summary>
        private readonly ArrivalPrep _arrival = new ArrivalPrep();

        /// <summary>V3.05 : changement de zone en cours de construction, morceau par morceau (null sinon).</summary>
        private IEnumerator<bool> _changing;

        /// <summary>V3.05 : une zone est-elle en construction (essai automatique : attendre avant la porte suivante) ?</summary>
        public static bool ZoneChanging { get; private set; }

        private string _changeFrom;
        private System.Diagnostics.Stopwatch _changeClock;

        /// <summary>
        /// V3.05 : un changement de zone : attend la carte préparée sur un fil de calcul (<c>false</c> : rien d'autre à faire cette image), puis
        /// construit la zone (<see cref="ShowAdventureSessionSteps"/>), le relief préparé repris s'il vaut pour la carte.
        /// </summary>
        private IEnumerable<bool> ChangeSteps(System.Threading.Tasks.Task<MapWarmup.Prepared> warm)
        {
            while (!warm.IsCompleted)
            {
                FrameProbe.Wait("carte");
                yield return false;
            }
            if (warm.Status == System.Threading.Tasks.TaskStatus.RanToCompletion)
            {
                _prepared = warm.Result;
                Remember(_prepared);
            }
            else if (warm.Exception != null) Debug.LogWarning("Carte de la zone préparée d'avance : échec, recalculée (" + warm.Exception.GetBaseException().Message + ")");
            FrameProbe.Lap("zone : carte préparée (fil de calcul)");
            foreach (bool step in ShowAdventureSessionSteps(true)) yield return step;
            // V3.10 (chantier des performances ; reste du défaut 3 : 0,34 s au premier rendu après une porte ou une reprise) : les premières
            // images de la nouvelle zone sont répétées sous l'écran de chargement, rendu du monde compris.
            if (PerfTrial.Rehearsal)
            {
                for (int pass = 0; pass < RehearsalPasses; pass++)
                {
                    yield return false;
                    RehearseShown(_adventure, pass == 0 ? 0f : RehearsalDelta);
                }
                _warmRenders = WarmRenders;
                for (int i = 0; i < WarmRenders; i++) yield return false;
            }
        }

        /// <summary>
        /// V3.05 (2e partie) : les dernières cartes préparées (au plus <see cref="KnownMaps"/>, la plus récente d'abord) : une zone revisitée
        /// reprend leur relief, leur Bourg et leurs champs (MapWarmup.Prepare). Vidées en quittant l'aventure.
        /// </summary>
        private readonly List<MapWarmup.Prepared> _knownMaps = new List<MapWarmup.Prepared>();
        private const int KnownMaps = 3;

        private void Remember(MapWarmup.Prepared prepared)
        {
            // Essai automatique du 6 décembre 2026 : sans relief (pièce, dessous), rien de long à reprendre ; seules les grandes aires (Vallons,
            // Envers) restent gardées, même après trois dessous de suite.
            if (prepared == null || prepared.Relief.IsFlat) return;
            _knownMaps.RemoveAll(p => p.Whole.Signature == prepared.Whole.Signature);
            _knownMaps.Insert(0, prepared);
            if (_knownMaps.Count > KnownMaps) _knownMaps.RemoveRange(KnownMaps, _knownMaps.Count - KnownMaps);
        }

        /// <summary>V3.05 : temps de construction d'un changement de zone par image (ms), sous l'écran de chargement.</summary>
        public const double ChangeSliceMs = 120;   // V3.05 (2e partie) : 50 avant ; l'écran de chargement s'anime encore à 8 images par seconde

        /// <summary>
        /// V3.05 : avance la construction du changement de zone d'au plus <see cref="ChangeSliceMs"/> ms (un morceau commencé va à son
        /// terme) ; à la fin, ou sur une erreur, l'écran de chargement est rendu et le temps écrit dans le journal du jeu, comme avant.
        /// </summary>
        private void StepChange()
        {
            if (_changing == null) return;
            // V3.05 (2e partie) : l'écran noir court d'une porte cède la place à l'écran peint si la construction dure.
            if (_loading.Quick && _changeClock.Elapsed.TotalSeconds >= QuickHoldSeconds && _changeScreen != null)
                _loading.StartHold(_changeScreen, _changeText);
            var slice = System.Diagnostics.Stopwatch.StartNew();
            _changeWork?.Start();
            _changeFrames++;
            bool more;
            try
            {
                do more = _changing.MoveNext();
                while (more && _changing.Current && slice.Elapsed.TotalMilliseconds < ChangeSliceMs);   // false : attendre l'image suivante
            }
            catch (Exception e)
            {
                // Relecture indépendante de la PR #283 : une construction qui échoue ne tient pas l'écran à jamais et ne se rejoue pas à chaque image.
                Debug.LogException(e);
                more = false;
                _shownSession = _adventure.Opened;
                _shownZone = _adventure.CurrentZone;
                _shownTravels = _adventure.Travels;
            }
            _changeWork?.Stop();
            if (more) return;
            _changing.Dispose();
            _changing = null;
            ZoneChanging = false;
            _prepared = null;   // relecture indépendante de la PR #322 : pas gardé quand les repères ne l'ont pas repris
            // Revue Codex de la PR #323 (P2) : après l'écran noir court, pas de second voile (le fondu de l'écran noir suffit).
            if (_loading.Quick) _fade = 0f;
            _loading.EndHold();
            _changeClock.Stop();
            // Relecture indépendante de la PR V3.11 : une halte ou une reprise dans la même zone passe aussi par ici ; le journal le dit.
            string kind = _changeFrom == _adventure.CurrentZone ? "Halte ou reprise : " : "";
            Debug.Log("Changement de zone : " + kind + _changeFrom + " -> " + _adventure.CurrentZone + " : image du changement " + _changeFrame.ToString("0.0")
                + " s, construction du décor " + (_changeClock.ElapsedMilliseconds / 1000f).ToString("0.0") + " s, par morceaux (repères "
                + _markersSeconds.ToString("0.0") + " s, créatures " + _populateSeconds.ToString("0.0") + " s) ; " + _changeFrames + " images, travail "
                + (_changeWork != null ? _changeWork.ElapsedMilliseconds / 1000f : 0f).ToString("0.0") + " s ; " + FrameProbe.EndTrace(10));   // V3.05 (2e partie)
        }

        /// <summary>V3.05 (2e partie) : écran peint et phrase d'un changement de zone (montrés si la construction dure).</summary>
        private LoadingScreen _changeScreen;
        private string _changeText;

        /// <summary>V3.05 (2e partie) : durée de construction au-delà de laquelle l'écran noir d'une porte devient l'écran peint (s).</summary>
        public const double QuickHoldSeconds = 0.8;

        /// <summary>V3.05 (2e partie) : temps passé dans la construction (hors rendu et reste de l'image) et nombre d'images.</summary>
        private System.Diagnostics.Stopwatch _changeWork;
        private int _changeFrames;

        /// <summary>V3.10 : images où le monde est dessiné derrière l'écran opaque après la répétition (<see cref="RehearseShown"/>).</summary>
        public const int WarmRenders = 2;

        /// <summary>V3.10 : images de rendu répété encore à faire (la caméra du monde ne se couvre pas pendant ce temps).</summary>
        private int _warmRenders;

        /// <summary>
        /// V3.10 (mesure du 9 décembre 2026 : à temps nul, ni passants ni PNJ ne marchent, et leurs premiers pas restaient pour la première
        /// image vue, 0,15 s) : la répétition se fait en trois images, la première à temps nul (pose), les suivantes d'un trentième de seconde.
        /// </summary>
        public const int RehearsalPasses = 3;
        public const float RehearsalDelta = 1f / 30f;

        /// <summary>
        /// V3.10 (chantier des performances, défaut 7 de l'essai joué du 8 décembre 2026, soir : après « Continuer », une première image de
        /// 0,8 à 1,4 s, faite de beaucoup de premiers passages) : sous l'écran titre ou l'écran de chargement, fait une fois ce que la
        /// première image de la zone ferait (<see cref="UpdateAdventure"/>, après les commandes) : repères, PNJ et leurs corps, foule, saisons,
        /// neige, villageois et habitants, vue posée sur le personnage, cicatrices, caravanes, terres corrompues, portes, chantiers, vigne,
        /// marée, décor de l'espace (plantes et Bourg les plus proches), météo et nuit. Le monde n'avance pas (temps nul) ; rien n'est lu au
        /// clavier ; ni son (cloche des événements, voix, pas, musique), ni corps du héros (l'écran titre le montre), ni mise en scène.
        /// </summary>
        private void RehearseShown(AdventureSession a, float deltaTime)
        {
            if (a == null || _arena == null || _combat == null || _markers == null || _camera == null) return;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            // Mesure du 9 décembre 2026 : sans grille de navigation prête, la première recherche de chemin d'une créature la construisait sur
            // le fil du jeu, jusqu'à 4,4 s quelques secondes après « Continuer » ; les grilles se préparent donc dès l'écran titre.
            try
            {
                WarmNavigation(a);
                _markers.Sync(a);
                _markers.Walk(a, deltaTime, _arena);
                FrameProbe.Lap("répétition : repères, PNJ et leurs corps");
                _arena.SyncCrowd(a.World, _sectorCrowd, _combat, deltaTime);
                if (_seasonView == null) _seasonView = new SeasonView();
                _seasonView.Sync(a, deltaTime);
                if (_snowCover == null) _snowCover = new SnowCover();
                _snowCover.Sync(deltaTime, a.Sheltered, _arena.DecorRoot, CellStreamView.CurrentRoot);
                FrameProbe.Lap("répétition : foule, saisons, neige");
                HumanBodies.GameSeason = a.WardrobeSeason;
                HumanBodies.Festival = a.Festive;
                HumanBodies.Feast = a.FeastNumber;
                StyleWorld.SetFeast(a.FeastMood);
                _arena.Village(a.World.Zone.Time.Minute, a.RedNight);
                _arena.Residents(a.WorldMinute(a.Combat.TickProgress), a.WardrobeSeason, a.Festive, a.MarketCrowdShown, 1.1 * a.World.Zone.Clock.DayLengthMs / 1440.0 / 1000.0, a.RedNight, a.WeddingNow);
                FrameProbe.Lap("répétition : village et habitants");
                _camera.Blockers = _arena.CameraBlockers;
                _camera.Room = _arena.CameraRoom;   // V3.28.0 : dans un dessous, la caméra reste dans la salle
                if (_arena.Player != null)
                {
                    _camera.Place();
                    _camera.Follow(_arena.Player.position, _playerYaw, false, 0f, false, false);   // sans lire touches, souris ni molette
                }
                Vector3 eye = _camera.Camera.transform.position;
                if (_scars == null) _scars = new ScarsView();
                _scars.Sync(a, eye, deltaTime);
                if (_caravans == null) _caravans = new CaravansView();
                _caravans.Sync(a, eye);
                if (_exploration == null) _exploration = new ExplorationView();   // V3.19
                _exploration.Sync(a, eye, deltaTime);
                if (_dungeons == null) _dungeons = new DungeonView();   // V3.21
                _dungeons.Sync(a, eye, deltaTime);
                if (_corruption == null) _corruption = new CorruptionDecorView();
                _corruption.Sync(a, eye);
                FrameProbe.Lap("répétition : cicatrices, caravanes, corruption");
                _arena.Gates(a, deltaTime);
                _arena.Rebuilds(a, deltaTime);
                _arena.Season(EnversLook.DecorSeason(a.InEnvers, (int)a.WardrobeSeason));
                _arena.Vines(a.World.VineNow, a.World.SeasonIndex);
                _arena.Tide(a.World.Tide == EdS.World.TideLevel.High);
                StyleWorld.SetEnversMinute((int)a.World.Zone.Time.Minute);
                _arena.EnversFrame(eye, Time.time, a.InEnvers ? (float)EnversLook.AshDensity(a.SurfaceWeather) : 0f);
                _arena.SyncSpace(_combat, eye, deltaTime);
                _arena.Weather(_weatherLook);
                _arena.Night(eye, a.IsNight, deltaTime);
                FrameProbe.Lap("répétition : décor, météo et nuit");
            }
            catch (Exception e)
            {
                // Relecture indépendante de la PR #335 : une préparation facultative ; une erreur est écrite, jamais l'aventure perdue (la
                // première image vue fera ce travail, comme avant).
                Debug.LogException(e);
            }
            Debug.Log("Premières images répétées (V3.10) : " + a.CurrentZone + (deltaTime > 0f ? " (pas suivant)" : "") + " en " + clock.ElapsedMilliseconds + " ms");
        }

        /// <summary>Affiche la session de zone en cours (au départ, après une halte ou une reprise).</summary>
        private void ShowAdventureSession()
        {
            foreach (bool _ in ShowAdventureSessionSteps(false)) { }
        }

        /// <summary>
        /// V3.01 : <see cref="ShowAdventureSession"/> par morceaux (le décor de la zone : <see cref="ArenaView.PopulateSteps"/>) ; l'ouverture du
        /// jeu laisse passer une image entre deux.
        /// </summary>
        private IEnumerable<bool> ShowAdventureSessionSteps(bool stepwiseMarkers)
        {
            // Intérieurs : une autre zone (une porte passée) a ses propres repères ; un fondu au noir marque le passage.
            if (_markers != null && _shownZone != _adventure.CurrentZone)
            {
                // V3.05 (8e partie) (portes sans écran) : les repères d'une zone du dehors sont gardés de côté (une porte, l'Envers) ; ceux de la
                // zone d'arrivée, gardés de côté et de même empreinte, sont repris au lieu d'être refaits.
                string signature = WorldMarkers.SignatureOf(_adventure);
                WorldMarkers kept = _markersAside != null && _markersAside.Signature == signature ? _markersAside : null;
                if (kept != null) _markersAside = null;
                if (ArenaView.KeepAside && _markersOutdoors)
                {
                    DropMarkersAside();
                    _markersAside = _markers;
                    _markers.Hide();
                }
                else _markers.Destroy();
                _markers = null;
                FrameProbe.Lap("zone : repères d'avant retirés");   // V3.05 (5e partie) : relevé à part
                // Revue Codex de la PR #144 : le relief de la nouvelle zone avant ses repères. V3.05 : celui préparé sur un fil de calcul, s'il vaut.
                bool fits = _prepared != null && _prepared.Fits(_adventure.Map);
                StyleWorld.UseRelief(_adventure.Map, fits ? _prepared.Relief : null);
                FrameProbe.Lap(fits ? "zone : relief préparé posé" : "zone : relief calculé ici");
                _prepared = null;
                var markerClock = System.Diagnostics.Stopwatch.StartNew();
                if (kept != null)
                {
                    _markers = kept;
                    _markers.Resume(_adventure);
                    FrameProbe.Lap("zone : repères gardés repris");
                }
                else
                {
                    _markers = new WorldMarkers(_adventure, stepwiseMarkers) { Signature = signature };   // V3.05 : par morceaux au changement de zone
                    while (_markers.Step())
                    {
                        FrameProbe.Lap("zone : repères (morceau)");   // V3.05 (2e partie)
                        yield return true;
                    }
                }
                _markersOutdoors = !_adventure.Indoors && !_adventure.Map.Underground;   // essai du 7 décembre 2026 : pas ceux des égouts
                _markersSeconds = markerClock.ElapsedMilliseconds / 1000f;
                _crowdAsked = false;   // sous-lot V2.14 : nouvel espace, nouvelle foule
                if (_shownZone != null) _fade = 1f;
                _companionFallback?.Forget();   // V3.23.1 : les corps du point de repli de l'ancienne zone
                _figures?.Forget();   // V3.23.10 : juge, rivaux, Brisecanne de l'ancienne zone
                SpaceView.ForgetZoneModels();   // V2.63 : modèles de l'ancien dessous rendus à la mémoire (voir _unloadIn)
                _unloadIn = UnloadDelay;
                // V2.54 (passe son) : une porte passée s'entend (une plongée a son propre bruit).
                if (_shownZone != null && _adventure.Dives == _heardDives) StyleLook.Play(Audio, StyleSound.DoorOpen, 0.7f);
            }
            _shownZone = _adventure.CurrentZone;
            // V2.96 (essai joué du 2 décembre 2026, défaut 29 : « carte presque vide ») : les cartes peintes ne sont plus oubliées à chaque
            // porte (MapImages en garde deux aires entières) ; celle de la zone se peint dès qu'elle est montrée, prête quand la grande carte
            // s'ouvre (avant : à la première ouverture, des minutes sur le PC de l'essai, sous un parchemin uni).
            PaintedMap.Season(MapSeason.Of(_adventure.SeasonOutside));   // V3.27.1 : la saison d'abord : la carte se peint une seule fois
            PaintedMap.For(_adventure.RegionMap);
            FrameProbe.Lap("zone : carte demandée");
            // Sous-lot V1.1 : un voyage rapide passe aussi par un fondu au noir.
            bool traveled = _adventure.Travels != _shownTravels;
            if (traveled)
            {
                _fade = 1f;
                _unloadIn = UnloadDelay;   // V2.63 : un voyage rapide aussi
            }
            // V2.53 : le voyage rapide et le démarrage (dehors) passent par l'écran peint du grand lieu d'arrivée, à la place du fondu au noir.
            if (traveled && !_adventure.Indoors && !_loading.Holding)
            {
                StartLoading();
                _fade = 0f;
            }
            _shownTravels = _adventure.Travels;
            _combat = _adventure.Combat;
            // Sous-lot V1.9.8 : l'Écho de la Rupture est une silhouette de lumière (avant la couleur des chefs).
            _arena.Paint = id => _adventure == null ? (Color?)null
                : _stage?.Paint(id) ?? (_adventure.IsBoss(id) ? new Color(0.55f, 0.2f, 0.75f) : (Color?)null);
            EchoContext(_adventure);   // revue Codex de la PR #115 : avant Populate, qui habille les échos une seule fois
            var populateClock = System.Diagnostics.Stopwatch.StartNew();
            // V3.05 (8e partie) : le décor caché de l'arrivée (préparé en approchant de la porte) est repris par PopulateSteps ; un autre est jeté là.
            // V3.05 (6e partie) (accord de Damien du 6 décembre 2026) : à une porte ou un voyage, les cases du sol autour du personnage d'abord,
            // avec un budget plus court ; à l'ouverture du jeu, comme avant.
            Vector2? warmCenter = null;
            double warmBudget = -1;
            // Essai du 6 décembre 2026 : le personnage n'est pas encore posé quand la zone se construit (le monde attend) : le budget court
            // vaut quand même ; sans position, les cases autour du centre de la fenêtre (le secteur d'arrivée).
            if (_changing != null)
            {
                warmBudget = StreamingProfile.DoorWarmBudgetMs;
                if (_adventure.TryPlayerPosition(out double heroX, out double heroZ)) warmCenter = new Vector2((float)heroX, (float)heroZ);
            }
            foreach (bool step in _arena.PopulateSteps(_combat, _adventure.Map, false, warmCenter, warmBudget)) yield return step;   // Vallons agrandis : routes et champs du décor
            _populateSeconds = populateClock.ElapsedMilliseconds / 1000f;
            _shownMapChanges = _adventure.MapChanges;
            // Sous-lot V1.9.8 : entrer dans le souvenir ou en sortir passe par un fondu blanc (la mise en scène), pas par le noir des portes.
            if (_stage != null && _stage.ZoneChanged(_adventure)) _fade = 0f;
            _shownSession = _adventure.Opened;
            _shownRebinds = _adventure.Combat.Rebinds;
            _shownSector = _adventure.World.Sector;
            _shownCharges = -1;   // relecture de l'essai 7 : pas d'éclat d'or au début d'une session
            _moodAge = 99f;
            _paused = _creator != null && _creator.Open;   // V2.16 : jamais de reprise du jeu sous le créateur de personnage
            _floating.Clear();
            ClearImpacts();   // V3.27.0
            _playerYaw = 0f;
            // V3.23.11 (sauvegarde v40) : une partie reprise à la place exacte d'une sauvegarde d'essai montre le héros face à ce qu'il y a à
            // essayer, la caméra derrière lui ; une seule fois, à la première session de la partie chargée.
            if (!ReferenceEquals(_facedAdventure, _adventure))
            {
                _facedAdventure = _adventure;
                if (_adventure.ResumedAtPlace is EdS.Domain.Space.GroundVector look)
                {
                    _playerYaw = Mathf.Atan2(look.X.Raw, look.Z.Raw) * Mathf.Rad2Deg;
                    _camera?.FaceYaw(_playerYaw);   // relecture indépendante de la PR #383 : sans caméra (essais), rien
                }
            }
            // Revue Codex de la PR #320 (2e tour) : les étagères d'une zone montée après l'ouverture (porte, secteur) sont gardées aussi.
            if (_ready) StyleShelf.SaveUsed();
        }

        /// <summary>Intérieurs : zone affichée (une autre après une porte : repères refaits, fondu au noir).</summary>
        private string _shownZone;

        /// <summary>V3.05 (8e partie) : repères d'une zone du dehors gardés de côté (repris au retour, même empreinte), ou null.</summary>
        private WorldMarkers _markersAside;

        /// <summary>V3.05 (8e partie) : les repères montrés sont-ils ceux d'une zone du dehors (à garder de côté en passant une porte) ?</summary>
        private bool _markersOutdoors;

        private void DropMarkersAside()
        {
            _markersAside?.Destroy();
            _markersAside = null;
        }

        /// <summary>V2.63 : images restantes avant de rendre la mémoire des ressources qui ne servent plus (-1 : rien à faire).</summary>
        private int _unloadIn = -1;

        /// <summary>V2.63 : l'ancien décor est détruit à la fin de l'image du changement ; trois images plus tard, ses ressources sont libres.</summary>
        private const int UnloadDelay = 3;

        /// <summary>Sous-lot V2.2.1 : les compagnons d'affichage (la bête liée à un objet du sac).</summary>
        private CompanionsView _companions;

        /// <summary>Sous-lot V2.5 : failles du Seuil, hameau pillé, cloche (affichage des événements du monde).</summary>
        private WorldEventsView _worldEvents;
        private WorldBossView _worldBoss;   // V3.23 : le Grand Solitaire hors du combat
        private CompanionFallbackView _companionFallback;   // V3.23.1 : le compagnon qui attend au point de repli

        // Sous-lot V2.9.1 : créatures sorties du Seuil (reprises à chaque image, sans allocation), chefs déjà tués.
        private readonly HashSet<string> _fromSeuil = new HashSet<string>();
        private Func<string, bool> _slainChief;
        private Func<string, bool> _returned;   // revue Codex de la PR #115 : vies revenues après une vraie mort
        private Func<string, string> _companionNames;   // V3.23.3 : nom du compagnon au panneau (catalogue), pas son identifiant

        private bool KnowsFact(string fact) => _adventure != null && _adventure.World.Narrative != null && _adventure.World.Narrative.Knows(fact);

        /// <summary>
        /// Sous-lot V2.9.1 : la nuit, les cicatrices, les créatures sorties du Seuil et les chefs déjà tués, donnés à l'arène avant chaque
        /// <c>Sync</c> et (revue Codex de la PR #115) avant chaque <c>Populate</c> : un chef vaincu d'une partie chargée revient en écho.
        /// </summary>
        private void EchoContext(AdventureSession a)
        {
            SeuilCreatures(a);
            if (_slainChief == null) _slainChief = id => _adventure != null && EchoLooks.ChiefSlain(_adventure.World.Definition, KnowsFact, id, _adventure.World.CorruptionBook);
            if (_returned == null) _returned = id => _adventure != null && _adventure.World.ReturnedFromDeath(id);
            _arena.Echoes(a.IsNight, a.InScene ? null : a.Scars, _fromSeuil, _slainChief, _returned);
        }

        private void SeuilCreatures(AdventureSession a)
        {
            _fromSeuil.Clear();
            foreach (WorldEventView v in a.World.WorldEvents)
                if (v.Rift != null)
                    for (int i = 0; i < v.Creatures.Count; i++) _fromSeuil.Add(v.Creatures[i]);
            IReadOnlyList<ScarView> scars = a.Scars;
            for (int i = 0; i < scars.Count; i++)
                for (int j = 0; j < scars[i].Haunts.Count; j++) _fromSeuil.Add(scars[i].Haunts[j]);
        }

        /// <summary>Sous-lot V2.6 : cicatrices du Seuil (couleurs fanées, brume froide, pointes sombres).</summary>
        private ScarsView _scars;
        private MeteoView _meteo;   // V3.24.5 : la météo qui compte
        private MoonView _moon;   // V3.24.7 : la lune fendue dans le ciel, rouge la Nuit Rouge
        private ChronicleView _chronicle;   // V3.24.2 : panneau de la chronique, traces de tes choix, tour du hameau
        private int _chronicleClosedAt = -1;   // V3.24.2 : image où elle s'est fermée (la touche F qui la ferme ne la rouvre pas)
        private readonly PeaceWatch _peace = new PeaceWatch();   // V3.25.7 : pose calme du héros et de sa troupe au village
        private AdventureSession _peaceOf;
        private WeddingView _wedding;   // V3.25.5 : décor, lumières, sons et plans courts des noces
        private StallView _stall;   // V3.24.6 : étals des échoppes du joueur, clients, fenêtre de l'échoppe
        private int _stallClosedAt = -1;   // V3.24.6 : image où la fenêtre de l'échoppe s'est fermée (la touche F qui la ferme ne la rouvre pas)
        private readonly EchoSceneView _echoScene = new EchoSceneView();   // V3.24.8 : la scène d'un Écho-souvenir (F devant sa silhouette)
        private int _echoClosedAt = -1;   // V3.24.8 : image où la scène s'est refermée (la touche F qui la ferme ne la rouvre pas)
        private CaravansView _caravans;   // sous-lot V2.41.2
        private ExplorationView _exploration;   // V3.19 : exploration récompensée (trésors, pierres, énigmes, traces)
        private FishingView _fishing;   // V3.23 : la pêche à l'écran
        private StageFiguresView _figures;   // V3.23.10 : juge et rivaux du concours, chenil et Brisecanne
        private DungeonView _dungeons;   // V3.21 : donjons (pièges, leviers, sceau de l'Érance)
        private CorruptionDecorView _corruption;   // sous-lot V2.42.2

        /// <summary>Saisons : date fournie au cœur et saison exposée au rendu (teinte, neige, glace).</summary>
        private SeasonView _seasonView;
        private SnowCover _snowCover;   // V2.44.3 : neige posée sur le décor

        /// <summary>Relecture de la PR #102 : liste des compagnons à montrer, réutilisée à chaque image.</summary>
        private readonly List<CompanionDefinition> _companionList = new List<CompanionDefinition>();

        /// <summary>Sous-lot V1.1 : voyages rapides déjà montrés (un fondu au noir à chaque nouveau).</summary>
        private int _shownTravels;

        /// <summary>Intérieurs : opacité du fondu au noir après une porte (de 1 à 0 en <see cref="FadeSeconds"/>).</summary>
        private float _fade;

        /// <summary>V2.53 : écran de chargement peint (démarrage, voyage rapide).</summary>
        private readonly LoadingView _loading = new LoadingView();

        /// <summary>Temps de jeu de l'image : nul en pause et sous l'écran de chargement (le jeu ne tourne pas sous l'écran peint).</summary>
        private float GameDelta => _paused || _loading.Active ? 0f : Time.deltaTime;

        private const float FadeSeconds = 0.7f;

        /// <summary>Un écran (sac, journal, atelier) ou un dialogue de l'aventure couvre les commandes tactiles (revue Codex de la PR #49).</summary>
        private bool AdventureCovered => _adventure != null && (_screens.Open != AdventureScreens.Panel.None || _adventure.Dialogue != null || TalentsOpen
            || _adventure.CardTable != null   // sous-lot V2.32 : la table des Trois Feux
            || _photo.Active   // V3.24.3 : le mode photo (EdsGame.Photo.cs)
            || _adventure.StallOpen != null   // V3.24.6 : la fenêtre de l'échoppe
            || _adventure.ChronicleOpen   // V3.24.2 : la chronique du Bourg
            || _adventure.EchoScene != null);   // V3.24.8 : la scène d'un Écho-souvenir

        /// <summary>Essai réaliste 6, étape 2 : l'arbre des Éclats est ouvert.</summary>
        private bool TalentsOpen => _talentView != null && _talentView.IsOpen;

        /// <summary>
        /// Salle d'attente du réseau affichée (avant, entre et après les combats) : ses boutons (« Je suis prêt », « Quitter la partie »)
        /// se cliquent, la caméra à la souris libre n'y prend pas le curseur (revue Codex de la PR #57). Même condition que son affichage.
        /// </summary>
        private bool LobbyShown => Network && _talents == null && (_net.Client == null || _net.Client.Status != ClientStatus.Combat
            && _net.Client.Status != ClientStatus.Disconnected && _net.Client.Status != ClientStatus.Reconnecting);

        /// <summary>Quitte l'aventure (sauvegardée) : l'entraînement ou le réseau prend la place.</summary>
        private void LeaveAdventure()
        {
            if (_changing != null)   // V3.05 : une construction de zone en cours s'arrête avec l'aventure
            {
                _changing.Dispose();
                _changing = null;
                ZoneChanging = false;
                _loading.EndHold();
                FrameProbe.EndTrace(0);
            }
            if (_travelLater != null)   // relecture indépendante de la PR #329 : un voyage demandé ne passe pas à la partie suivante
            {
                _travelLater = null;
                _loading.EndHold();
            }
            _knownMaps.Clear();   // V3.05 (2e partie)
            _arrival.Forget();   // V3.05 (3e partie)
            _arena?.DropNext();   // V3.05 (7e partie)
            _arena?.DropAside();   // V3.05 (8e partie) : décor et cases du sol gardés de côté
            DropMarkersAside();
            _doorTrial?.Stop();
            _doorTrial = null;   // relecture indépendante de la PR #324 : l'essai des portes s'arrête avec l'aventure
            GroundCache.Clear();   // V2.90 (relecture indépendante de la PR #304) : sols et herbe gardés oubliés en quittant l'aventure
            if (_adventure == null) return;
            _homeCarry = null;   // V2.53.3 (relecture de la PR #231) : aucune pose ne survit à l'aventure
            _touch.HomeCarrying = false;
            LeavePhoto();   // V3.24.3 : aucun mode photo ne survit à l'aventure
            SaveAdventure(false);
            _markers?.Destroy();
            _markers = null;
            _shownZone = null;
            _wasDefeated = false;   // V3.09 : une partie rouverte ne reprend pas une chute d'avant
            _adventure = null;
            _hud?.NewGame();   // V3.26.1
            // Relecture de l'essai 7 : la musique est détruite ; la prochaine aventure la recrée (ses ambiances comprises).
            _music?.Destroy();
            _music = null;
            _footsteps?.Destroy();
            _footsteps = null;
            _weatherFx?.Destroy();   // sous-lot V2.2
            _companions?.Destroy();   // sous-lot V2.2.1
            _companions = null;
            _worldEvents?.Destroy();   // sous-lot V2.5
            _worldEvents = null;
            _worldBoss?.Destroy();   // V3.23
            _worldBoss = null;
            _companionFallback?.Destroy();   // V3.23.1
            _companionFallback = null;
            _scars?.Destroy();   // sous-lot V2.6
            _scars = null;
            _meteo?.Destroy();   // V3.24.5
            _meteo = null;
            _chronicle?.Destroy();   // V3.24.2
            _chronicle = null;
            _moon?.Destroy();   // V3.24.7
            _moon = null;
            _stall?.Destroy();   // V3.24.6
            _stall = null;
            _wedding?.Destroy();   // V3.25.5
            _wedding = null;
            _camera?.EndFilm();   // V3.25.7 : partie quittée en pleine cérémonie
            _hud?.Veil(0f);
            _caravans?.Destroy();   // sous-lot V2.41.2
            _caravans = null;
            _exploration?.Destroy();   // V3.19
            _exploration = null;
            _fishing?.Destroy();   // V3.23
            _fishing = null;
            _figures?.Destroy();   // V3.23.10
            _figures = null;
            _dungeons?.Destroy();   // V3.21
            _dungeons = null;
            _corruption?.Destroy();   // sous-lot V2.42.2
            _corruption = null;
            _seasonView = null;   // saisons
            SeasonView.Clear();
            _snowCover?.Clear();   // V2.44.3
            _snowCover = null;
            _weatherFx = null;
            StyleWorld.SetWeather(null);
            StyleWorld.SetFeast(FeastMood.None);   // relecture de la PR #220 : l'ambiance de fête ne survit pas à l'aventure
            HumanBodies.Feast = 0;   // ni la tenue de fête des habitants
            _talentView?.Close();
            PaintedMap.Forget();
            _book?.ForgetFog();   // relecture de la PR #185 : la texture du brouillard ne survit pas à l'aventure
            _screens.Close();
            _stage?.Reset();   // sous-lot V1.9.8 : décor, sons et ambiance du souvenir rendus
            _touch.Highlight = null;
            _arena.Paint = null;
            _combat = null;
            _camera.Indoors = false;   // essai réaliste 9 (relecture) : l'entraînement et le réseau retrouvent la distance de dehors
        }

        /// <summary>
        /// Sauvegarde l'aventure en cours, même après une défaite pas encore reprise (revue Codex de la PR #49 : les acquis d'avant la chute
        /// ne se perdent pas) ; une erreur s'affiche.
        /// </summary>
        private void SaveAdventure(bool announce)
        {
            // V3.00 (relecture indépendante) : pas pendant l'ouverture par morceaux du lancement (partie prise, pas encore montrée). V3.01
            // (essai de la V2.99 : « un simple passage par l'écran titre réécrit la sauvegarde ») : ni sous l'écran titre, où le monde n'avance
            // pas (la partie quittée avec « Quitter l'aventure » est sauvée avant le retour au titre).
            if (_adventure == null || !_ready || _title.Pending) return;
            try
            {
                _adventure.Save();
                if (announce) Say(_adventure.Text("text.ui.saved"));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Say("Sauvegarde impossible : " + e.Message);
            }
        }

        /// <summary>V3.30.0 : touches de l'écran de l'étal quand un client marchande (1 à 4, flèches gauche et droite), ou vient de finir (Entrée, Espace).</summary>
        private void ReadStallHaggle(AdventureSession a)
        {
            if (a.StallHaggle == null)
            {
                if (a.StallOutcome != null && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))) a.DismissStallOutcome();
                return;
            }
            if (Input.GetKeyDown(KeyCode.LeftArrow)) a.NudgeStallCounter(-1);
            else if (Input.GetKeyDown(KeyCode.RightArrow)) a.NudgeStallCounter(1);
            else if (DigitPressed() is int key && key >= 0) a.AnswerStallKey(key);
            if (a.StallOpen == null) _stallClosedAt = Time.frameCount;
        }

        /// <summary>Touche de chiffre 1 à 9 pressée à cette image (rang 0 à 8), ou -1.</summary>
        private static int DigitPressed()
        {
            KeyCode[] digits = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Alpha6, KeyCode.Alpha7, KeyCode.Alpha8, KeyCode.Alpha9 };
            KeyCode[] pad = { KeyCode.Keypad1, KeyCode.Keypad2, KeyCode.Keypad3, KeyCode.Keypad4, KeyCode.Keypad5, KeyCode.Keypad6, KeyCode.Keypad7, KeyCode.Keypad8, KeyCode.Keypad9 };
            for (int i = 0; i < digits.Length; i++)
                if (Input.GetKeyDown(digits[i]) || Input.GetKeyDown(pad[i])) return i;
            return -1;
        }

        /// <summary>
        /// Une image de l'aventure. Le monde s'arrête (jeu en solo) pendant un dialogue, un écran ouvert, la pause ou après une défaite ;
        /// sinon les touches de combat, la marche et les actions (F parler ou récolter, P potion) passent au cœur, et le temps avance.
        /// </summary>
        /// <summary>Relecture de la PR #75 : dernier équipement visible calculé (rendu tel quel tant qu'il ne change pas).</summary>
        private VisibleGear _visibleGear;

        /// <summary>V2.56.1 : prises d'objets de soin déjà vues (<see cref="AdventureSession.Meals"/>) et fin du moment où la dernière reste en main.</summary>
        private int _mealsSeen;
        private float _eatUntil;

        /// <summary>
        /// Sous-lot V2.2 : pluie, éclairs et tonnerre de l'aventure. Revue Codex de la PR #101 : appelée aussi quand l'écran des talents ou le
        /// menu couvre l'aventure (<paramref name="covered"/>, sons plus bas), sans faire avancer le monde : un éclair s'éteint, la pluie suit
        /// son temps.
        /// </summary>
        private void UpdateWeatherFx(bool covered)
        {
            AdventureSession a = _adventure;
            if (a == null || _weatherFx == null || _camera == null) return;
            if (!a.Sheltered) _weatherFx.Shelter(a.Map, WeddingView.Covers(_stall?.Covers, _wedding));   // V3.23.26 : les toits de la carte montrée (la neige ne tombe pas dessous)
            _weatherFx.Update(_weatherLook, _weatherState, _weatherKey, _camera.Camera.transform.position, a.Sheltered,   // V2.46 : ni pluie dans un dessous
                StyleWorld.Memory || _stage != null && _stage.Hush(a), covered, Time.deltaTime, _camera.Camera.transform.forward);
        }

        private void UpdateAdventure()
        {
            _updateStart = Time.realtimeSinceStartup;
            AdventureSession a = _adventure;
            FrameProbe.Place = a.World.Zone.Id;   // V2.89 : le lieu de chaque saccade relevée
            // V3.05 : un changement de zone en construction : un morceau par image, sous l'écran de chargement ; ni commande ni monde qui avance.
            if (_changing != null)
            {
                StepChange();
                _loading.Tick(Time.unscaledDeltaTime);
                return;
            }
            PreviewLook();   // V2.90 : aperçu en direct du créateur de personnage
            // Relecture Codex de la PR #134 : tant que le créateur de personnage est ouvert, aucune commande d'aventure ne passe (halte, marche,
            // raccourcis, écrans) ; seuls Échap (annuler) et ses boutons répondent.
            bool creating = _creator != null && _creator.Open;
            // V2.53 (revue Codex de la PR #207) : sous l'écran de chargement peint, aucune commande ne passe (Entrée, Échap, I/J/K/L, F6, N,
            // T, B…) ; seul le temps avance (le geste qui abrège l'écran est lu par LoadingView).
            creating |= _loading.Active;
            // V3.24.3 (décision de Damien du 19 décembre 2026) : le mode photo (EdsGame.Photo.cs) : ouvert hors combat, il met le monde du solo
            // en pause comme un écran du livre ; aucune commande d'aventure ne passe tant qu'il est ouvert (ni à l'image où il se ferme).
            bool photo = UpdatePhoto(a, creating);
            creating |= photo;
            // V2.53.3 (décision de Damien du 20 novembre 2026) : N est la touche de la maison ; on quitte l'aventure par le menu de la pause
            // (« Quitter l'aventure »), demandé ici une fois.
            if (!creating && _quitAdventure)
            {
                _quitAdventure = false;
                LeaveAdventure();   // la partie est sauvegardée
                // V2.86 (essai du 1er décembre 2026 : « Quitter l'aventure » ouvrait l'ancienne arène d'entraînement) : retour à l'écran titre,
                // comme au lancement (Continuer, Nouvelle partie, Réglages, Quitter), la partie rechargée derrière lui.
                _paused = false;   // relecture indépendante : on quittait depuis la pause ; « Continuer » ne doit pas y retomber
                _hud?.Hide();   // essai du 23 décembre 2026 : tout de suite, sans attendre la fin de cette longue image
                _book?.Hide();
                _title.Begin();
                // V3.06 (essai joué du 8 décembre 2026 : 2,5 à 3,6 s d'une seule image figée en revenant à l'écran titre) : la partie relue sur
                // un fil de calcul puis ouverte par morceaux, comme au lancement ; l'écran titre s'anime, « Continuer » attend la fin.
                _ready = false;
                StartCoroutine(ReopenAdventure(true));
                return;
            }
            // Revue Codex de la PR #49 : une image où un dialogue était ouvert ne lit pas les commandes de combat, même si la réponse choisie
            // l'a fermé (la touche 1 à 4 de la réponse ne lance pas aussi une compétence).
            bool talking = a.Dialogue != null;
            bool atCards = a.CardTable != null;   // sous-lot V2.32 : à la table des Trois Feux, 1 à 5 posent une carte
            bool reading = a.ChronicleOpen;   // V3.24.2 : la fenêtre de la chronique du Bourg, ouverte au début de l'image
            bool atStall = a.StallOpen != null;   // V3.24.6 : la fenêtre de l'échoppe, ouverte au début de l'image (comme la chronique)
            bool watching = a.EchoScene != null;   // V3.24.8 : la scène d'un Écho-souvenir, ouverte au début de l'image
            reading = reading || atStall || watching;
            if (photo)
            {
                // V3.24.3 : le mode photo lit ses propres touches (UpdatePhoto) : Échap le ferme, sans mettre en pause.
            }
            else if (atCards)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) a.LeaveCardTable();   // relecture de la PR #193 : Échap, avec confirmation en pleine partie
                else if (DigitPressed() is int card && card >= 0) { if (_book == null || !_book.CardsFlipping) a.PlayCardAt(card); }
                else _book?.ReadCardsInput(a);   // sous-lot V2.32.1 : survol, clic, toucher
                talking = true;
            }
            else if (talking)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) a.CloseDialogue();
                else if (DigitPressed() is int answer && answer >= 0) a.Choose(answer);
            }
            else if (TalentsOpen)
            {
                // Essai réaliste 6, étape 2 : T ou Échap ferme l'arbre sans garder les points.
                if (Input.GetKeyDown(KeyCode.T) || Input.GetKeyDown(KeyCode.Escape)) _talentView.Cancel();
            }
            else if (_loading.Active)
            {
                // Écran de chargement : ni pause ni écran à ouvrir.
            }
            else if (_creator != null && _creator.Open)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) _creator.Close();   // sous-lot V2.16 : Échap annule le créateur, le jeu reste en pause
            }
            else if (_screens.Open != AdventureScreens.Panel.None)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) _screens.Close();
            }
            else if (watching)
            {
                // V3.24.8 : F, Espace (ou le bouton d'action au doigt) passent à la page suivante, puis referment à la dernière ; Échap referme.
                if (Input.GetKeyDown(KeyCode.Escape)) _echoScene.Close(a);
                else if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.Space) || _touch.ActPressed) _echoScene.Next(a);
                if (a.EchoScene == null) _echoClosedAt = Time.frameCount;
            }
            // V3.24.2 : la fenêtre de la chronique du Bourg se ferme avec Échap ou F (comme on l'a ouverte).
            else if (reading)
            {
                if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.F) || _touch.ActPressed)
                {
                    if (atStall)
                    {
                        a.CloseStall();   // V3.24.6 : la fenêtre de l'échoppe se ferme de même
                        _stallClosedAt = Time.frameCount;
                    }
                    else
                    {
                        a.CloseChronicle();
                        _chronicleClosedAt = Time.frameCount;   // la touche qui la ferme ne la rouvre pas à cette image
                    }
                }
                else if (atStall) ReadStallHaggle(a);   // V3.30.0 : 1 à 4 répondent au client qui marchande, les flèches changent ta contre-offre
            }
            else if (_homeCarry != null && Input.GetKeyDown(KeyCode.Escape) && !_touch.PausePressed) _homeCarry = null;   // V2.53.3 : Échap annule la pose (le bouton Pause reste la pause)
            // V3.23.21 (essai de Damien du 18 décembre 2026) : Échap ferme d'abord la légende longue du souvenir (texte de repli), sans mettre en pause.
            else if (_stage != null && !_paused && _stage.CaptionShown && Input.GetKeyDown(KeyCode.Escape) && !_touch.PausePressed) _stage.DismissCaption();   // en pause, Échap reprend le jeu
            else if (Input.GetKeyDown(KeyCode.Escape) || _touch.PausePressed) _paused = !_paused;
            // Sous-lot V1.9.8 : passer le réveil, revivre (V) ou passer (X) le souvenir.
            bool calm = !TalentsOpen && !_paused && _screens.Open == AdventureScreens.Panel.None && !reading;   // un dialogue reste possible
            calm = calm && !photo;   // V3.24.3 : X choisit le filtre du mode photo, pas « passer le souvenir »
            _stage?.ReadInput(a, calm && !talking, calm);
            // Revue Codex de la PR #404 : pendant la lecture de la chronique (et à l'image où elle se ferme), aucun raccourci n'ouvre un écran
            // par-dessus (livre, carte, atelier, compétences, troupe, maison, talents) : Échap ferme toujours la chronique d'abord.
            if (!TalentsOpen && !creating && !reading)
            {
                if (Input.GetKeyDown(KeyCode.I) || _touch.BagPressed) _screens.Toggle(AdventureScreens.Panel.Inventory);
                if (Input.GetKeyDown(KeyCode.J) || _touch.JournalPressed) _screens.Toggle(AdventureScreens.Panel.Journal);
                if (Input.GetKeyDown(KeyCode.K) || _touch.WorkshopPressed) _screens.Toggle(AdventureScreens.Panel.Crafting);
                // Sous-lot 12.9d ; V3.00 (essai sur le PC du 3 décembre 2026 : M ouvrait le menu de développement « Jeu en réseau ») : M ouvre aussi la carte.
                if (Input.GetKeyDown(KeyCode.L) || Keys.MenuPressed || _touch.MapPressed) _screens.Toggle(AdventureScreens.Panel.Map);
                // Sous-lot V1.5 : B ouvre l'écran des compétences (K est l'atelier) ; elles se changent hors combat, effet à la halte.
                if (Input.GetKeyDown(KeyCode.B)) _screens.Toggle(AdventureScreens.Panel.Skills);
                // V3.23.22 (décision de Damien du 19 décembre 2026, 0 h 45) : G ouvre l'écran « Troupe » (qui suit le héros) ; au téléphone,
                // c'est l'onglet « Troupe » du livre.
                if (Input.GetKeyDown(TroopKeyCode)) _screens.Toggle(AdventureScreens.Panel.Troop);
                // V3.24.9 (décision de Damien du 19 décembre 2026) : Z ouvre l'onglet « Chronique » du livre (la chronique du Bourg, lisible
                // partout : le panneau de la place reste là, avec F) ; au téléphone, c'est l'onglet du livre.
                if (Input.GetKeyDown(ChronicleKeyCode)) _screens.Toggle(AdventureScreens.Panel.Chronicle);
                // V2.53.3 (décision de Damien du 20 novembre 2026) : N (ou le bouton « Maison ») ouvre le panneau de la maison (chez soi),
                // ou ramène chez soi depuis un point sûr (le point sûr à soi). H reste l'aide.
                if ((Input.GetKeyDown(HomeKeyCode) || _touch.HomePressed) && !talking)
                {
                    if (a.AtHome) _screens.Toggle(AdventureScreens.Panel.Home);
                    else if (a.CanGoHome) a.GoHome();
                    else a.ExplainHome();   // V2.95 (défaut 12) : pourquoi N ne ramène pas chez soi
                }
                // Essai réaliste 6, étape 2 (essai de Damien du 27 octobre 2026 : « l'arbre des compétences […] je ne peux pas l'ouvrir ») :
                // T ouvre l'arbre des Éclats sur les talents du personnage à son niveau ; ils se gardent hors combat, effet à la halte.
                if (!talking && !a.MustContinue && (Input.GetKeyDown(KeyCode.T) || _touch.TalentsPressed)) OpenAdventureTalents(a);
            }
            if (!creating && Input.GetKeyDown(KeyCode.F6)) SaveAdventure(true);
            if (!creating && !reading && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || _touch.RestartPressed))
            {
                // La halte et la reprise sauvegardent : un disque plein ou inaccessible s'affiche, la partie reste où elle en est.
                try
                {
                    if (a.MustContinue) a.Continue();
                    else if (!a.Rest()) Say(a.Text("text.ui.cannot_rest"));
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException)
                {
                    Debug.LogException(e);
                    Say(string.Format(a.Text("text.ui.save_failed"), e.Message));
                }
            }
            // V3.05 (8e partie) : un voyage rapide demandé à l'image d'avant (écran noir déjà là) se fait maintenant, sous l'écran ; un voyage
            // choisi à cette image met l'écran noir d'abord (le voyage lui-même est long : 0,7 s sur le PC de l'essai).
            if (_travelLater != null)
            {
                TravelDestination later = _travelLater;
                _travelLater = null;
                // Relecture indépendante de la PR #329 : refusé, ou sans nouvelle session, l'écran noir ne reste pas.
                if (a.Travel(later.Zone, later.SafePoint) != TravelRefusal.None || a.Opened == _shownSession) _loading.EndHold();
            }
            else if (_book != null && _book.TakeTravel() is TravelDestination chosenTravel)
            {
                _travelLater = chosenTravel;
                _loading.StartQuickHold();
                return;
            }
            if (a.Opened != _shownSession)
            {
                ChangeSession(a);
                // V3.05 (8e partie) (essai du 7 décembre 2026 : l'image de la porte durait jusqu'à 0,6 s avant l'écran noir) : tant que la
                // construction attend, rien d'autre ne tourne (ni horizon, ni passants, ni musique de la zone quittée).
                if (_buildWait >= 0)
                {
                    _loading.Tick(Time.unscaledDeltaTime);
                    return;
                }
            }
            else
            {
                FollowRebind(a);
                _wasDefeated = a.World.IsDefeated;   // V3.09 : lu à la session suivante (reprise après une chute : ChangeSession)
            }
            // V3.05 (relecture indépendante de la PR #322) : une construction de zone commencée à cette image : rien d'autre ne touche la
            // partie (la carte se prépare sur un fil de calcul).
            if (_changing != null)
            {
                _loading.Tick(Time.unscaledDeltaTime);
                return;
            }
            WarmNavigation(a);   // V2.98 : grilles de navigation préparées d'avance (plus de saccade à la première recherche de chemin)
            // V2.63 (essai automatique du 29 novembre 2026 : 2,5 Go réservés sur un PC de 4 Go) : quelques images après un changement de
            // zone (l'ancien décor est alors détruit), Unity rend la mémoire des modèles, textures et sons qui ne servent plus. Sans cet appel,
            // tout ce qui a été chargé pour une zone quittée restait en mémoire jusqu'à la fin de la partie.
            if (_unloadIn > 0 && --_unloadIn == 0) Resources.UnloadUnusedAssets();
            if (_fade > 0f) _fade = Mathf.Max(0f, _fade - Time.deltaTime / FadeSeconds);
            _loading.Tick(Time.unscaledDeltaTime);
            ClickWatch.Tick();   // V2.70 : un appui sans clic est écrit dans le journal
            ClickWatch.TraceClicks(_screens.Open != AdventureScreens.Panel.None);   // V3.14.1 : ce qui prend les clics d'un écran ouvert
            // V3.23.24 (essai du 19 décembre 2026, 14 h 30 : « Entrer dans la Fosse » cliqué trois fois, aucune ligne « Clic » au journal) :
            // sous Windows, un appui parti vers la fenêtre d'un autre programme posée sur le jeu est écrit dans Player.log (titre, classe,
            // programme), et le livre le dit quelques secondes.
            if (_screens.Open == AdventureScreens.Panel.None) WindowsClicks.Reset();   // relecture de la PR #396 : rien de tenu ne passe au livre suivant
            else if (WindowsClicks.Poll() is string lost)
            {
                Debug.Log(lost);
                _book?.ClickLost(WindowsClicks.BookNote);
            }
            // Sous-lot V1.1 : la boutique suit l'écran (Échap, I, J, K, L la ferment) ; le bouton Parler la ferme pour le dialogue.
            if (_screens.Open == AdventureScreens.Panel.Merchant && a.Shop == null) _screens.Close();
            else if (_screens.Open != AdventureScreens.Panel.Merchant && a.Shop != null) a.CloseShop();
            // Sous-lot V1.7 : de même pour le tableau de la guilde (le bouton Parler le ferme pour le dialogue de la maîtresse).
            if (_screens.Open == AdventureScreens.Panel.Guild && !a.GuildOpen) _screens.Close();
            else if (_screens.Open != AdventureScreens.Panel.Guild && a.GuildOpen) a.CloseGuild();
            // V3.22 : de même pour le panneau de l'arène du camp (le bouton Parler le ferme pour le dialogue de son maître).
            if (_screens.Open == AdventureScreens.Panel.Arena && !a.ArenaOpen) _screens.Close();
            else if (_screens.Open != AdventureScreens.Panel.Arena && a.ArenaOpen) a.CloseArena();
            // Sous-lot F4 : l'étal de fête s'ouvre depuis le dialogue du forain (demande prise une fois) ; ensuite il suit l'écran comme la
            // boutique (Échap le ferme ; le bouton Parler le ferme pour le dialogue).
            if (a.TakeFeastStallRequest()) _screens.Show(AdventureScreens.Panel.Feast);
            if (_book != null && _book.TakeForgePanelRequest()) _screens.Show(AdventureScreens.Panel.Forge);   // V3.20 : bouton « Forge poussée » de l'atelier
            if (_screens.Open == AdventureScreens.Panel.Feast && !a.FeastStallOpen) _screens.Close();
            else if (_screens.Open != AdventureScreens.Panel.Feast && a.FeastStallOpen) a.CloseFeastStall();
            bool frozen = _paused || _loading.Active || talking || a.Dialogue != null || a.ChronicleOpen || _chronicleClosedAt == Time.frameCount || a.StallOpen != null || _stallClosedAt == Time.frameCount || a.EchoScene != null || _echoClosedAt == Time.frameCount || _screens.Open != AdventureScreens.Panel.None || a.MustContinue || TalentsOpen;
            frozen = frozen || _stage != null && _stage.Blocking || creating || _logo.Active || _title.Pending;   // sous-lot V1.9.8 : le réveil ; V2.16 : le créateur de personnage
            if (!frozen && (Input.GetKeyDown(KeyCode.F) || _touch.ActPressed)) a.Interact();
            if (a.Shop != null) _screens.Show(AdventureScreens.Panel.Merchant);   // sous-lot V1.1 : F près d'un marchand ouvre sa boutique
            if (a.GuildOpen) _screens.Show(AdventureScreens.Panel.Guild);   // sous-lot V1.7 : F près de la maîtresse ouvre son tableau
            if (a.ArenaOpen) _screens.Show(AdventureScreens.Panel.Arena);   // V3.22 : F près du maître de l'arène ouvre ses épreuves
            if (!frozen && (Input.GetKeyDown(KeyCode.P) || _touch.PotionPressed) && a.Drink())
            {
                StyleLook.Play(Audio, StyleSound.Potion);   // essai de style : son
                if (_arena.Feet(_combat.PlayerId) is Vector3 feet) _effects?.Healed(feet);   // essai réaliste 7 : éclats verts
            }
            if (!creating && (Input.GetKeyDown(KeyCode.C) || _touch.ViewPressed)) _camera.Toggle(_playerYaw);
            _camera.Nudge(_touch.YawDelta, _touch.ViewDelta, _touch.PitchDelta);

            PlayerState player = _combat.Player();
            frozen = frozen || a.Dialogue != null || a.Shop != null || a.GuildOpen || a.FeastStallOpen;   // un dialogue (ou une boutique, ou le tableau de la guilde) ouvert par F à cette image
            frozen = frozen || a.ArenaOpen;   // V3.22 : ou le panneau de l'arène du camp
            if (frozen)
            {
                _combat.SetGuard(false);
                _combat.SetMove(0f, 0f);
                _moving = false;
            }
            else
            {
                // V2.53.3 (décision de Damien du 20 novembre 2026) : en mode décoration, les commandes de combat sont suspendues (R tourne le meuble).
                if (_homeCarry == null) ReadCombatInput();
                else _combat.SetGuard(false);
                ReadMountInput();
                Move(player);
                a.Advance(Time.deltaTime);
                FrameProbe.Lap("monde (Advance)");
                // V3.09 (relecture indépendante) : une chute à cette image compte pour une reprise prise dès l'image suivante.
                if (a.Opened == _shownSession) _wasDefeated = a.World.IsDefeated;
                // V3.05 (8e partie) (portes sans écran ; essai du 7 décembre 2026 : l'image de la porte passée durait jusqu'à 0,6 s, le décor
                // d'avant encore montré) : une porte passée à cette image met l'écran noir tout de suite, et le reste de l'image (horizon,
                // passants, musique de l'ancienne zone) attend la suivante.
                if (a.Opened != _shownSession)
                {
                    ChangeSession(a);
                    return;
                }
                // Sous-lot V2.28b (3) : un passage fait à cette image est suivi avant l'affichage de cette image (sinon une image montrait
                // le nouveau moteur avec les corps de l'ancien : personnage caché, créatures figées).
                if (a.Opened == _shownSession) FollowRebind(a);
                TakeImpacts();   // V3.27.0
                foreach (CombatFeedback feedback in _combat.DrainFeedback()) Show(feedback);
            }
            foreach (string message in a.DrainMessages())
            {
                Say(message);
                _stage?.Notice(a, message);   // sous-lot V1.9.8 : « Quête passée » en grand
            }
            // Essai réaliste 7 : petite fanfare quand une quête est accomplie.
            if (a.QuestsAnnounced > _shownQuests) UiSounds.Play(UiCue.QuestDone);
            _shownQuests = a.QuestsAnnounced;
            if (a.LootAnnounced > _shownLoot) StyleLook.Play(Audio, StyleSound.Coin, 0.6f);   // et le bruit des pièces pour un butin
            _shownLoot = a.LootAnnounced;
            // V2.99 (défaut 25) : une récolte s'écrit au-dessus du personnage (« +1 Herbe de l'aube »), en plus de l'annonce.
            if (a.GathersAnnounced > _shownGathers && _arena.Player != null)
                _floating.Add(new Floating { World = _arena.Player.position + Vector3.up * 2.2f, Text = a.LastGather, Color = new Color(0.62f, 0.92f, 0.5f), Born = Time.time });
            _shownGathers = a.GathersAnnounced;
            // V3.17 : un haut fait obtenu : la fanfare des quêtes et son nom en or au-dessus du personnage.
            if (a.ExploitsAnnounced > _shownExploits)
            {
                UiSounds.Play(UiCue.QuestDone);
                if (_arena.Player != null)
                    _floating.Add(new Floating { World = _arena.Player.position + Vector3.up * 2.6f, Text = a.LastExploit, Color = new Color(1f, 0.84f, 0.42f), Born = Time.time, News = true });
            }
            _shownExploits = a.ExploitsAnnounced;
            // V3.23.5 (essai en jeu du 14 décembre 2026 : « aucun avis visible pendant les signes ») : un grand avis du Grand Solitaire
            // (signes, apparition, cible, assaut, issue) s'écrit en grand au-dessus du personnage, avec un grondement, en plus du message.
            if (a.WorldBossAnnounced > _shownBossAnnounces)
            {
                StyleLook.Play(Audio, StyleSound.Roar, 0.5f);
                if (_arena.Player != null)
                    _floating.Add(new Floating { World = _arena.Player.position + Vector3.up * 3f, Text = a.LastWorldBossAnnounce, Color = new Color(0.85f, 0.6f, 1f), Born = Time.time, Seconds = BossAnnounceSeconds, News = true });
            }
            _shownBossAnnounces = a.WorldBossAnnounced;
            // V3.23.5 : « Ça mord ! » au-dessus du personnage, avec un son (la fenêtre pour ferrer ne dure que 1,5 s).
            if (a.BitesAnnounced > _shownBites)
            {
                UiSounds.Play(UiCue.SkillReady);
                if (_arena.Player != null)
                    _floating.Add(new Floating { World = _arena.Player.position + Vector3.up * 2.4f, Text = a.Text("text.ui.fishing.bite"), Color = new Color(0.55f, 0.85f, 1f), Born = Time.time });
            }
            _shownBites = a.BitesAnnounced;
            FrameProbe.Lap("commandes et retours");
            _markers.Sync(a);
            FrameProbe.Lap("repères : nœuds, étals, enseignes");   // V3.09 : relevé plus fin des repères (défauts 3 et 7 de l'essai du soir)
            _markers.Walk(a, Time.deltaTime, _arena);   // sous-lot V2.1 : les villageois rentrent chez eux la nuit ; V2.3 : et suivent leur journée, corps des pièces compris
            player = _combat.Player();
            FrameProbe.Lap("repères et villageois en marche");
            _stage?.BeforeSync();
            // Sous-lot V2.9.1 : échos plus vifs la nuit et sur les cicatrices ; décision de Damien du 7 novembre 2026 : ce qui sort du Seuil
            // (créatures des failles, échos rôdeurs) et les chefs déjà tués sont des échos.
            EchoContext(a);
            // V3.25.7 : au village et à la cérémonie, le héros et sa troupe baissent la garde ; les compagnons s'écartent de l'autel.
            WeddingScene vows = a.WeddingNow;
            bool ceremony = vows != null && vows.Ceremony;
            if (!ReferenceEquals(_peaceOf, a))
            {
                // Partie ouverte (ou reprise) : le lieu est lu tout de suite, et la troupe est calme dès la première image au village.
                _peaceOf = a;
                _mood = a.Mood().WithRain(_weatherLook.Rain);
                _peace.Start(_mood.InVillage || ceremony);
            }
            _arena.Peaceful = _peace.Update(_mood.InVillage || ceremony, _mood.Fighting || a.World.InCombat || player.View.Guarding || player.View.ParryOpen, ceremony ? Time.deltaTime * 8f : Time.deltaTime);
            _arena.StepAside = ceremony;
            // V3.27.1 : à qui il parle, pour écarter les deux corps d'un pas ; ni en scène, ni à la cérémonie, ni en photo, où leurs places sont réglées.
            _arena.Converse(ceremony || a.InScene || photo ? null : a.Interlocutor, _standingRoom ?? (_standingRoom = (x, z, who) => _adventure.StandingRoom(x, z, who)));
            _arena.Sync(_combat, player, null);
            FrameProbe.Lap("arène : corps");
            _arena.SyncCrowd(a.World, _sectorCrowd, _combat, GameDelta);   // sous-lot V2.28b (3)
            // Sous-lot V1.2 : arme, bouclier et cape portés. Relecture de la PR #75 : le même objet tant que rien ne change (pas d'allocation
            // à chaque image).
            _visibleGear = GearLooks.For(a.World.Inventory, _visibleGear, a.HeroicTints);   // V3.24.4 : apparences héroïques portées
            FrameProbe.Lap("foule des secteurs");
            _arena.ShowGear(a.InScene ? NoGear : _visibleGear);
            // V2.87 (essai joué du 1er décembre 2026, défaut 10) : l'armure portée est suivie à chaque image (rien n'est créé tant qu'elle ne
            // change pas) : tout corps refait du héros la prend. Relecture indépendante de la PR #301 : le héros n'est rhabillé tout de suite
            // (corps refaits, comme au « Valider » du créateur) que le Bastion ouvert, le monde arrêté, hors chargement, combat et scène ;
            // sinon au prochain corps refait (zone, Bastion).
            HumanBodies.HeroWorn = HeroArmor.For(a.World.Inventory, HumanBodies.HeroWorn);
            if (HumanBodies.HeroDressed != null && !ReferenceEquals(HumanBodies.HeroWorn, HumanBodies.HeroDressed)
                && _screens.Open != AdventureScreens.Panel.None && !_loading.Active && !_mood.Fighting && !a.InScene)
            {
                _arena.Populate(_combat, a.Map);
                _shownMapChanges = a.MapChanges;
                if (!ReferenceEquals(HumanBodies.HeroDressed, HumanBodies.HeroWorn)) HumanBodies.HeroDressed = HumanBodies.HeroWorn;   // corps sans vêtements : pas de boucle
            }
            // V2.56.1 : la pâtisserie tenue dans la main gauche : celle qu'on mange un moment, sinon la sienne hors combat (HeldPastries) ;
            // rien tant que cette main montre le seau plein de l'incendie (MeteoView), jamais dans une maison ni ailleurs.
            if (a.Meals != _mealsSeen)
            {
                _mealsSeen = a.Meals;
                _eatUntil = Time.time + HeldPastries.EatSeconds;
            }
            _arena.ShowHeld(_meteo != null && _meteo.CarriesBucket ? null : HeldPastries.For(a.World.Inventory, a.World.SignerId, Time.time < _eatUntil ? a.Eaten : null, _mood.Fighting,
                a.Combat != null && a.Combat.Mounted, a.InScene));
            // Sous-lot V1.9.8 : réveil, souvenir, Croc-Gris, silhouette, collier ; la fin du souvenir (retour au pré).
            _stage?.AfterSync(a, _combat, _arena, _effects, _camera, Time.deltaTime,
                !_paused && !TalentsOpen && _screens.Open == AdventureScreens.Panel.None && a.Dialogue == null);
            _touch.Highlight = _stage?.TouchHighlight(a);
            // Essai réaliste (27 octobre 2026) : les PNJ se tournent vers le joueur qui approche.
            if (_arena.Player != null) _markers.Face(_arena.Player.position, Time.deltaTime, _camera.Filming ? (Vector3?)null : _camera.Camera.transform.position);   // V2.99 : et la caméra ; V3.25.7 : pendant un plan, personne ne s'efface
            _camera.Indoors = a.Indoors;   // essai réaliste 9 : dans une pièce, la caméra reste dans la maison
            if (_seasonView == null) _seasonView = new SeasonView();
            PaintedMap.Season(MapSeason.Of(a.SeasonOutside));   // V3.27.1 : la petite et la grande carte suivent la saison
            _seasonView.Sync(a, Time.deltaTime);   // saisons : l'hôte fournit la date, puis teinte, neige et glace pour le rendu
            if (_moon == null) _moon = new MoonView();   // V3.24.7 : la lune fendue, la veille et la Nuit Rouge
            _moon.Sync(a.MoonShown, _camera.Camera, a.Indoors || a.InEnvers, Time.deltaTime);
            FrameProbe.Lap("saisons");
            if (_snowCover == null) _snowCover = new SnowCover();
            _snowCover.Sync(Time.deltaTime, a.Sheltered, _arena.DecorRoot, CellStreamView.CurrentRoot, _stall?.SnowRoot, _wedding?.SnowRoot);   // V2.44.3 : neige sur les toits, les rochers et le sol
            FrameProbe.Lap("neige posée");
            HumanBodies.GameSeason = a.WardrobeSeason;   // sous-lot V2.10 : les tenues suivent la saison du calendrier
            HumanBodies.Festival = a.Festive;   // sous-lot V2.10 : jour de fête, beaux habits
            HumanBodies.Feast = a.FeastNumber;   // sous-lot F6 : aux teintes de la fête d'Orsédia en cours
            StyleWorld.SetFeast(a.FeastMood);   // sous-lot F6 : l'ambiance de la fête (lumière, brume, lanternes), dehors
            _arena.Village(a.World.Zone.Time.Minute, a.RedNight);   // sous-lot V2.3 : les villageois du décor font leurs courses (avant SyncSpace, qui les fait marcher)
            // V2.58 : les habitants suivent leur journée (minute avec la fraction du tick : marche sans à-coups, relecture de la PR #268) ; 1,1 m/s, en mètres par minute du monde (une journée du monde dure DayLengthMs).
            _arena.Residents(a.WorldMinute(a.Combat.TickProgress), a.WardrobeSeason, a.Festive, a.MarketCrowdShown, 1.1 * a.World.Zone.Clock.DayLengthMs / 1440.0 / 1000.0, a.RedNight, a.WeddingNow);
            _arena.Rumors(a, AdventureCovered || _paused || _menuOpen || _loading.Active || _creator != null && _creator.Open);   // V3.30.1 : ce qu'on raconte du héros
            FrameProbe.Lap("village et habitants");
            // Sous-lot V2.14 : la foule du grand jour de marché ; ses places ne sont calculées qu'une fois montrée (le premier jour de marché vu).
            bool crowd = a.MarketCrowdShown;
            if (crowd || _crowdAsked) _arena.MarketCrowd(crowd && !_crowdAsked ? a.MarketCrowd() : null, crowd);
            _crowdAsked |= crowd;
            _camera.Blockers = _arena.CameraBlockers;   // sous-lot V2.12.6 : les murs des maisons arrêtent la caméra
            _camera.Room = _arena.CameraRoom;   // V3.28.0 : dans un dessous, la caméra reste dans la salle
            if (_photo.Active) _photo.Drive(_camera.Camera, _arena.Player, Time.unscaledDeltaTime);   // V3.24.3 : caméra libre du mode photo
            else if (_arena.Player != null) _camera.Follow(_arena.Player.position, _playerYaw, _moving, Time.deltaTime, _freeLook);
            // V3.24.3 (relecture indépendante de la PR #402) : en mode photo, le héros n'est jamais caché (la distance de la caméra du jeu y est figée).
            if (!_photo.Active) _nearHide.Update(_arena.Player, _heroShown = CameraRules.BodyShown(_camera.ShownDistance, _heroShown), Time.time);   // V2.99 (défauts 12, 13)
            else _nearHide.Update(_arena.Player, true, Time.time);
            _arena.VeilCompanions(_photo.Active || _camera.Filming ? (Vector3?)null : _camera.Camera.transform.position, Time.deltaTime);   // V3.27.1
            // Sous-lot V2.2.1 : le compagnon d'affichage (Pain-d'Épice suit tant qu'il est dans le sac ; ni combat, ni sauvegarde).
            if (_companions == null) _companions = new CompanionsView();
            Companions.Shown(a.World.Inventory, CompanionTrial.Forced, _companionList);   // relecture de la PR #102 : sans allocation
            _companions.Sync(_companionList, _arena.Player, a.InScene, a.World.InCombat, a.IsNight,
                _shownZone + "/" + _shownTravels, GameDelta);
            // Sous-lot V2.5 : événements du monde (faille, pillage, cloche).
            if (_worldEvents == null) _worldEvents = new WorldEventsView { Effects = _effects };   // V2.9.1 : lueurs aspirées
            _worldEvents.Sync(a, GameDelta);
            if (_worldBoss == null) _worldBoss = new WorldBossView();   // V3.23 : le Grand Solitaire qui marche (hors du combat)
            _worldBoss.Sync(a, GameDelta);
            if (_companionFallback == null) _companionFallback = new CompanionFallbackView();   // V3.23.1 : le second compagnon attend au point de repli
            _companionFallback.Sync(a, _arena.Player, GameDelta);
            // Sous-lot V2.6 : cicatrices du Seuil, couleurs fanées autour de la caméra.
            if (_scars == null) _scars = new ScarsView();
            _scars.Sync(a, _camera.Camera.transform.position, GameDelta);
            if (_chronicle == null) _chronicle = new ChronicleView();   // V3.24.2 : chronique du Bourg et traces de tes choix
            _chronicle.Sync(a, GameDelta);
            if (_stall == null) _stall = new StallView();   // V3.24.6 : étals des échoppes du joueur et leurs clients
            _stall.Sync(a, GameDelta);
            if (_wedding == null) _wedding = new WeddingView();   // V3.25.5 : le décor et la mise en scène des noces du Bourg
            _wedding.Sync(a, _markers, _arena, _combat, _photo.Active ? null : _camera, GameDelta, _stall);
            _hud?.Veil((float)_wedding.Black);   // V3.25.7
            if (_caravans == null) _caravans = new CaravansView();   // sous-lot V2.41.2 : caravanes sur les routes
            _caravans.Sync(a, _camera.Camera.transform.position);
            if (_exploration == null) _exploration = new ExplorationView();   // V3.19 : trésors, pierres gravées, énigmes, traces des pistes
            _exploration.Sync(a, _camera.Camera.transform.position, GameDelta);
            if (_exploration.Uncovered is Vector3 dug) _effects?.SnowPuff(dug);   // V3.23.26 : le coffre des bergers dégagé de la neige
            if (_fishing == null) _fishing = new FishingView();   // V3.23 : canne, ligne, bouchon, trous dans la glace, table du juge
            _fishing.Sync(a, _arena.Player, GameDelta);
            if (_figures == null) _figures = new StageFiguresView();   // V3.23.10 : juge et rivaux du concours, chenil et Brisecanne
            _figures.Sync(a, _arena.Player, GameDelta);
            if (_dungeons == null) _dungeons = new DungeonView();   // V3.21 : pièges, mécanismes, leviers, sceau de l'Érance
            _dungeons.Sync(a, _camera.Camera.transform.position, GameDelta);
            StyleWorld.SetHeroicDark(a.HeroicDarkness);   // V3.24.4 : « Noir complet » (course héroïque) : le dessous s'assombrit
            if (_corruption == null) _corruption = new CorruptionDecorView();   // sous-lot V2.42.2 : décor des terres corrompues et autels
            _corruption.Sync(a, _camera.Camera.transform.position);
            if (_meteo == null) _meteo = new MeteoView();   // V3.24.5 : champ qui brûle, gués en crue, épaves, foudre sur les pierres levées
            _meteo.Sync(a, _arena.Player, _camera.Camera.transform.position, GameDelta);
            FrameProbe.Lap("événements, cicatrices, caravanes, corruption");
            _arena.Gates(a, Time.deltaTime);   // V2.25.2 : la barrière du moulin s'ouvre avec le passage
            _arena.Rebuilds(a, Time.deltaTime);   // V2.43.3 : décor des chantiers selon l'état des lieux
            _arena.Home(a, HomeCarry(a), Time.deltaTime);   // V2.53.3 : meubles posés de la maison, et le meuble que l'on pose
            _arena.Season(EnversLook.DecorSeason(a.InEnvers, (int)a.WardrobeSeason));   // V2.25.4 : le feuillage des arbres de l'atelier suit la saison du monde ; V2.51b : l'automne mort dans l'Envers
            _arena.Vines(a.World.VineNow, a.World.SeasonIndex);   // V2.44.4 : rangs de vigne en trois états, vendanges
            _arena.Tide(a.World.Tide == EdS.World.TideLevel.High);   // V2.50.1b : l'eau des passages de marée des grottes noyées
            FrameProbe.Lap("portes, chantiers, maison, vigne, marée");
            // V2.51b : l'Envers : lumière qui respire avec la minute du monde, formes flottantes, cendres d'après le temps de la surface.
            StyleWorld.SetEnversMinute((int)a.World.Zone.Time.Minute);
            _arena.EnversFrame(_camera.Camera.transform.position, Time.time, a.InEnvers ? (float)EnversLook.AshDensity(a.SurfaceWeather) : 0f);
            _arena.SyncSpace(_combat, _camera.Filming ? _camera.Eye : _camera.Camera.transform.position, Time.deltaTime);
            FrameProbe.Lap("décor de l'espace (SyncSpace)");
            _arena.Weather(_weatherLook);   // sous-lot V2.2 : flaques, villageois qui s'abritent (avant la nuit, qui les fait rentrer)
            _arena.Night(_camera.Camera.transform.position, a.IsNight, Time.deltaTime);   // sous-lot V2.1 : lanternes, fenêtres, feux follets
            UpdateWeatherFx(_paused);   // sous-lot V2.2 : pluie, éclairs, tonnerre
            SyncGestures();
            SettleImpacts();   // V3.27.0
            FrameProbe.Lap("météo et nuit");
            // Sous-lot V2.9 : voix des bêtes (hurlements la nuit et par brume, brame à l'aube et au crépuscule, sanglier, lièvre), muettes en
            // pause, pendant une scène et dans une maison.
            _arena.Voices(_camera.Camera.transform.position, a.World.Zone.Time.Minute, a.IsNight, _weatherState.Kind == WeatherKind.Mist,
                _paused || _loading.Active || a.InScene || a.Sheltered ? 0f : Time.deltaTime);   // V2.46 : ni dans un dessous
            // Sous-lot V2.9 (2e vague) : bêtes de la ferme et leurs cris ; pas du personnage selon le sol.
            if (_arena.Player != null)
            {
                _arena.Life(_arena.Player.position, a.World.Zone.Time.Minute, _paused || _loading.Active || a.InScene ? 0f : Time.deltaTime);
                // V2.54 (passe son) : des pas même sans catalogue (pas de synthèse), selon le milieu et la neige.
                if (_footsteps == null) _footsteps = new Footsteps(_camera.Camera.transform);
                _footsteps.Update(_arena, _arena.Player.position - Vector3.up * ArenaView.FeetOffset, (_mood.Places & AmbiencePlace.Forest) != 0,
                    !_paused && !a.InScene && Time.time >= _underwaterUntil, Time.deltaTime, _biome, _snow, _wading);
            }
            // Essai réaliste 7 : musique et ambiances d'après le lieu et le combat (plus bas pendant la pause ou un écran ouvert). Relecture :
            // le lieu et le combat sont relus quatre fois par seconde (les fondus durent deux secondes et demie), les volumes à chaque image.
            if (_music != null)
            {
                _moodAge += Time.deltaTime;
                if (_moodAge >= 0.25f)
                {
                    _mood = a.Mood().WithRain(_weatherLook.Rain);   // relecture de la PR #101 : la pluie montrée (essai forcé compris)
                    _moodAge = 0f;
                    // V2.54 (passe son) : le milieu sonore, l'hiver et la neige au sol.
                    _biome = a.SoundBiomeHere(_mood.Places);
                    _wading = a.WadingHere;   // revue de la PR #267 : gués et déversoir
                    _winter = a.WardrobeSeason == WardrobeSeason.Winter;
                    _snow = a.Sheltered ? 0f : a.SeasonShown.Snow;
                }
                FrameProbe.Lap("voix, vie, pas");
                SoundEvents(a);
                _music.Biome = _biome;
                _music.Winter = _winter;
                _music.Underwater = Time.time < _underwaterUntil;
                SoundMixer.Underwater = _music.Underwater;   // revue de la PR #267 : ni pluie ni tonnerre sous l'eau
                WeddingScene wedding = a.WeddingNow;
                _music.Hushed = _stage != null && _stage.Hush(a) || wedding != null && wedding.Ceremony;   // sous-lot V1.9.8 : le chant du souvenir ; V3.25.5 : les vœux
                _music.Story = a.InScene;   // sous-lot V2.9 (2e vague) : la musique des scènes de l'histoire
                _music.Assault = Assault(a);   // sous-lot V2.9.2 : pillage ou faille en cours
                _music.Envers = a.InEnvers;   // V2.51b : le bourdon de l'Envers à la place des nappes du monde
                _music.Update(_mood, _paused || _screens.Open != AdventureScreens.Panel.None || TalentsOpen, Time.deltaTime);
                FrameProbe.Lap("musique");
            }
        }

        /// <summary>Sous-lot V2.9.2 : un pillage ou une faille est-il en cours dans la zone (annoncé ou en cours, pas fini) ?</summary>
        private static bool Assault(AdventureSession a)
        {
            // Relecture de la PR #117 : boucle indexée (chaque image, sans énumérateur).
            IReadOnlyList<WorldEventView> events = a.World.WorldEvents;
            for (int i = 0; i < events.Count; i++)
                if (events[i] is WorldEventView v && (v.Event.Kind == EdS.Data.Zones.WorldEventKind.Raid || v.Event.Kind == EdS.Data.Zones.WorldEventKind.Rift) && v.Phase != WorldEventPhase.Ending) return true;
            return false;
        }

        /// <summary>V2.59 (suite de l'audit) : dernière indication construite, refaite seulement quand son texte ou son argument change.</summary>
        private string _hintFormat, _hintArg, _hintText;

        /// <summary>V2.59 : <c>string.Format(format, arg)</c> gardé d'une image à l'autre (avant : une chaîne neuve à chaque image).</summary>
        private string Hint(string format, string arg)
        {
            if (_hintText == null || !string.Equals(format, _hintFormat, StringComparison.Ordinal) || !string.Equals(arg, _hintArg, StringComparison.Ordinal))
            {
                _hintFormat = format;
                _hintArg = arg;
                _hintText = string.Format(format, arg);
            }
            return _hintText;
        }

        /// <summary>V2.59 : horloge de l'entraînement, refaite seulement quand la seconde affichée change.</summary>
        private int _clockSecond = -1;
        private string _clockText;

        private string TrainingClock(float elapsed)
        {
            int second = (int)elapsed;
            if (second != _clockSecond || _clockText == null)
            {
                _clockSecond = second;
                _clockText = $"{second / 60}:{second % 60:00}";
            }
            return _clockText;
        }

        /// <summary>Indication de l'action possible ici (parler, récolter, faire halte, reprendre), ou null.</summary>
        private string AdventureHint()
        {
            AdventureSession a = _adventure;
            if (a.MustContinue) return Hint(a.Text("text.ui.continue_hint"), a.LastSafePoint);
            if (a.Dialogue != null || a.EchoScene != null || _screens.Open != AdventureScreens.Panel.None) return null;   // essai du 21 décembre 2026 : ni sous la scène d'un Écho
            if (a.ArenaHud is string arena) return arena;   // V3.22 : la manche en cours à l'arène du camp (vague, combattants debout, sablier)
            if (a.RiftInReach != null) return a.Text("text.ui.event.rift.close");   // sous-lot V2.5 : refermer la faille
            if (a.ScarInReach != null) return a.Text("text.ui.scar.purify");   // sous-lot V2.6 : purifier une cicatrice
            if (a.AltarInReach != null) return a.Text("text.ui.corruption.purify");   // sous-lot V2.42.2 : purifier l'autel d'une terre corrompue
            if (a.SourceHint is string source) return source;   // sous-lot V2.42.3 : défier le gardien de la source (comme Interact)
            if (a.FireHint is string fire) return fire;   // V3.24.5 : puiser, jeter le seau, faucher (comme Interact)
            if (a.WreckHint is string wreck) return wreck;   // V3.24.5 : fouiller une épave de la crue (comme Interact)
            if (a.ChestInReach != null) return a.Text("text.ui.caravan.chest.take");   // sous-lot V2.41.3 : reprendre un coffre au fort (comme Interact)
            if (a.SecretHint is string secret) return secret;   // V2.52b : fouiller un coffre ou lire une stèle de l'Envers (comme Interact)
            // V3.19 : ouvrir, lire, actionner, examiner ; V3.21 : désarmer, tirer un levier, éveiller ou apaiser l'Érance, lancer l'Héroïque. Essai
            // du 21 décembre 2026 : une seule des deux lignes parle, celle du plus proche (NearestAction), comme Interact.
            if ((a.ExplorationHint ?? a.DungeonHint) is string near) return near;
            if (a.WorldBossRepairHint is string repair) return repair;   // V3.23 : réparer ce que le Grand Solitaire a brisé (comme Interact)
            // Revue Codex de la PR #209 : dans un intérieur, la porte plus proche que le PNJ passe avant lui (comme Interact).
            if (a.DoorFirst && a.DoorInReach != null) return a.DoorHint;   // V2.43.4 : « fermée » devant la porte d'un lieu pas encore reconstruit
            if (a.NpcInReach == null && !a.ChronicleOpen && a.ChronicleBoardInReach) return a.Text("text.v3242.chronique.lire");   // V3.24.2 : comme Interact
            if (a.NpcInReach == null && a.StallHint is string stall) return stall;   // V3.24.6 : l'étal de ton échoppe (comme Interact)
            if (a.NpcInReach is EdS.Data.Story.Npc npc)
            {
                // V2.99 (défaut 11) : « F : parler au capitaine Bérenger » (la préposition contractée avec l'article du nom).
                if (a.IsGuildmistress(npc.Id)) return Hint(a.Text("text.ui.guild_hint"), a.Text(npc.Name));
                if (a.IsArenaMaster(npc.Id)) return Hint(a.Text("text.ui.v322.arena_hint"), a.Text(npc.Name));   // V3.22 : la Fosse du camp
                // V3.14.3 (essai joué du 10 décembre 2026, chapitre 2) : l'invite suit ce que fait F (Interact) : « commercer » seulement si F
                // ouvre la boutique (Renart, étal fermé avant son aveu : « parler ») ; et si la quête suivie attend qu'on lui parle, elle le
                // rappelle (son bouton Parler, dans la boutique).
                if (a.OpensShop(npc))
                    return Hint(a.Text(a.AwaitsTalk(npc) ? "text.ui.trade_hint_talk" : "text.ui.trade_hint"), FrenchText.Plain(a.Text(npc.Name)));   // V2.99 : « avec le … »
                return Hint(a.Text("text.ui.talk_hint"), FrenchText.To(a.Text(npc.Name)));
            }
            if (a.FishingHint is string fishing) return fishing;   // V3.23 : lancer, ferrer, ramener ; le juge du concours (comme Interact)
            if (a.NodeForPrompt is EdS.Data.Crafting.GatheringNode node) return Hint(a.Text("text.ui.gather_hint"), a.Item(node.Item).Name);   // V2.95 : marge de 0,5 m
            if (a.DoorInReach != null) return a.DoorHint;   // intérieurs ; V2.43.4 : « fermée » si le lieu n'est pas reconstruit
            if (a.CanRest) return a.World.HealingForbidden ? a.Text("text.ui.v3244.heroic.no_rest_hint") : Hint(a.Text("text.ui.rest_hint"), a.LastSafePoint);   // V3.24.4 : « Sans soins »
            if (a.WorkshopHere is string workshop) return Hint(a.Text("text.ui.craft_hint"), workshop);
            if (a.TideHint is string tide) return tide;   // V2.50.1b : la marée, dans les grottes noyées
            if (a.ExplorationStatus is string status) return status;   // V3.19 : l'énigme en cours tout près, ou l'indice d'un trésor caché
            if (a.DungeonStatus is string dungeonStatus) return dungeonStatus;   // V3.21 : l'indice d'un piège remarqué tout près, ou l'Érance en cours
            // V3.23.14 (essai du 17 décembre 2026) : la ligne du Grand Solitaire n'est plus une indication du bas de l'écran (à un point sûr,
            // « faire halte » passait devant) : elle est dans la ligne de l'état du monde, en haut (AdventureSession.WorldStateLine).
            // V3.23.10 : rien d'autre à portée : F parle au PNJ qui suit la troupe (Gaspard compagnon), comme Interact.
            if (!_companionPrompt.Shown) return null;   // V3.27.1 : seulement arrêté près de lui, hors combat
            if (a.TroopNpcInReach is EdS.Data.Story.Npc buddy) return Hint(a.Text("text.ui.talk_hint"), FrenchText.To(a.Text(buddy.Name)));
            if (a.TroopSilenceText is string silent) return silent;   // relecture de la PR #422 : il a une quête, mais se tait : pourquoi (comme Interact)
            return null;
        }

        private void Load(int scenario, string buildId)
        {
            _scenario = scenario;
            _error = null;
            _floating.Clear();
            ClearImpacts();   // V3.27.0
            try
            {
                string data = Path.Combine(_repoRoot, "data", "v0");
                string file = Path.Combine(_repoRoot, "scenarios", ScenarioFiles[scenario]);
                if (buildId != null) _customBuild = null;   // un build de référence choisi (F1 à F5) remplace le build composé
                _session = TrainingSession.Load(data, file, buildId ?? _session?.Build?.Id ?? "build.bastion.rempart");
                if (_customBuild != null) _session = _session.WithCustomBuild(_customBuild, TalentScreenName);
                Restart();
            }
            catch (Exception e)
            {
                _combat = null;
                _error = $"Impossible de charger le jeu : {e.Message}\n\nDépôt attendu : {_repoRoot}\n(le projet Unity doit rester dans le dossier unity/ du dépôt)";
                Debug.LogException(e);
            }
        }

        /// <summary>Sous-lot 12.8 : scène d'entraînement suivante ; après la dernière, retour à l'aventure.</summary>
        private void NextScene()
        {
            if (_scenario + 1 >= ScenarioFiles.Length) StartAdventure();
            else Load(_scenario + 1, null);
        }

        private void Restart()
        {
            _paused = false;
            _combat = _session.Start();
            _arena.Populate(_combat);
            _playerYaw = 0f;
            Say($"Séance : {ScenarioName()} — build {BuildName()}");
        }

        private string ScenarioName() => Path.GetFileNameWithoutExtension(ScenarioFiles[_scenario]);

        private string BuildName() => _session?.BuildName ?? "du scénario";

        /// <summary>Nom du build composé dans l'écran des talents.</summary>
        private const string TalentScreenName = "Personnalisé";

        private void OpenTalents()
        {
            _pausedBeforeTalents = _paused;
            _paused = true;
            _netTalentScreen = false;
            _talents = new TalentScreen(_session.CreateTalentEditor(), _session.AvailableBuilds(), _session.Build?.Id);
        }

        /// <summary>Sous-lot 10.4 : talents du build demandé au serveur (salle d'attente), à partir de sa référence.</summary>
        private void OpenNetworkTalents()
        {
            try
            {
                // Revue Codex de la PR #21 (tour 4) : on repart du build que le serveur a accepté, jamais d'une demande refusée.
                BuildChoice accepted = AcceptedNetworkBuild;
                TrainingSession reference = TrainingSession.Create(_session.Data, _session.Setup, accepted.Reference, _session.PlayerId);
                if (accepted.Talents != null) reference = reference.WithCustomBuild(WithTalents(reference.Player.Build, accepted.Talents), TalentScreenName);
                _talents = new TalentScreen(reference.CreateTalentEditor(), reference.AvailableBuilds(), accepted.Reference);
                _netTalentScreen = true;
            }
            catch (Exception e)
            {
                Say("Talents indisponibles : " + e.Message);
                Debug.LogException(e);
            }
        }

        private static CharacterBuild WithTalents(CharacterBuild build, IReadOnlyDictionary<string, int> talents) =>
            new CharacterBuild(build.ClassId, build.Level, build.Attributes, talents, build.ActiveSkills, build.Ultimate, build.PassiveSkills);

        private void CloseTalents()
        {
            _talents = null;
            if (!_netTalentScreen) _paused = _pausedBeforeTalents;
            _netTalentScreen = false;
        }

        /// <summary>Joue le build composé : nouvelle séance (même scénario) avec ce build, relancée du début ; en réseau, demandé au serveur.</summary>
        private void PlayTalents()
        {
            if (_netTalentScreen)
            {
                string reference = _talents.ReferenceId ?? AcceptedNetworkBuild.Reference;
                // Revue Codex de la PR #21 : la demande ne part qu'en salle d'attente ; le serveur l'accepte ou la refuse (tour 4 : le build
                // retenu ne change qu'à son accord, voir AcceptedNetworkBuild).
                if (!SetNetworkBuild(reference, new Dictionary<string, int>(_talents.Editor.Build.TalentRanks), out string why))
                {
                    _talents.Say(why, true);
                    return;
                }
                CloseTalents();
                return;
            }
            CharacterBuild build = _talents.Editor.Build;
            try
            {
                _session = _session.WithCustomBuild(build, TalentScreenName);
            }
            catch (Exception e)
            {
                _talents.Say("Build refusé : " + e.Message, true);
                return;
            }
            _customBuild = build;
            _talents = null;
            Restart();
        }

        // --- V2.53.3 : mode décoration de la maison --------------------------------------------------------------------------------

        private string _homeCarry;
        private bool _quitAdventure;

        /// <summary>V2.53.3 : touches de la maison, lues dans la table des touches (une touche, un seul usage par contexte).</summary>
        private static readonly KeyCode HomeKeyCode = (KeyCode)Enum.Parse(typeof(KeyCode), KeyBindings.HomeKey),
            RotateKeyCode = (KeyCode)Enum.Parse(typeof(KeyCode), KeyBindings.RotateKey),
            TroopKeyCode = (KeyCode)Enum.Parse(typeof(KeyCode), KeyBindings.TroopKey),   // V3.23.22 : l'écran Troupe
            ChronicleKeyCode = (KeyCode)Enum.Parse(typeof(KeyCode), KeyBindings.ChronicleKey);   // V3.24.9 : l'onglet Chronique (KeyCode.Z)
        private int _homeTurn;

        /// <summary>
        /// Le meuble que l'on pose (choisi par Poser dans le panneau de la maison) suit la souris sur la grille de 0,25 m : R le tourne d'un
        /// quart de tour, clic gauche le pose (hors de l'interface), Échap annule. Rend l'aperçu à dessiner, ou null.
        /// </summary>
        private HomeGhost? HomeCarry(AdventureSession a)
        {
            if (_book != null && _book.TakeHomeCarry() is string chosen)
            {
                _homeCarry = chosen;
                _homeTurn = 0;
                Say(string.Format(a.Text(_touch.Active ? "text.ui.home.carry_hint_touch" : "text.ui.home.carry_hint"), a.HomePieceNameOf(chosen)));
            }
            if (_homeCarry != null && (!a.AtHome || _touch.HomeCancelPressed)) _homeCarry = null;   // V2.53.3 : Annuler au doigt
            _touch.HomeCarrying = _homeCarry != null;
            if (_homeCarry == null) return null;
            if (_screens.Open != AdventureScreens.Panel.None || _paused) return null;
            if (Input.GetKeyDown(RotateKeyCode) || _touch.HomeTurnPressed) _homeTurn = (_homeTurn + 1) & 3;
            float floorY = _arena.Feet(_combat.PlayerId) is Vector3 feet ? feet.y : 0f;
            // Au doigt : un toucher (Began) sur le sol pose le meuble là ; à la souris : il suit le pointeur, le clic gauche le pose.
            Vector2? tap = _touch.HomeTap;
            Vector3 pointer = tap is Vector2 t0 ? new Vector3(t0.x, t0.y, 0f) : Input.mousePosition;
            Ray ray = _camera.Camera.ScreenPointToRay(pointer);
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return null;
            float t = (floorY - ray.origin.y) / ray.direction.y;
            if (t <= 0f) return null;
            Vector3 hit = ray.origin + ray.direction * t;
            (int cx, int cz) = a.HomeCellAt(hit.x, hit.z);
            if (!(a.HomePreview(_homeCarry, cx, cz, _homeTurn) is HomePieceLook look)) return null;
            // Le meuble est centré sous la souris : la case visée est celle du centre de son emprise.
            int ox = cx - (int)(look.Width / HomeLook.Cell) / 2, oz = cz - (int)(look.Depth / HomeLook.Cell) / 2;
            look = a.HomePreview(_homeCarry, ox, oz, _homeTurn) ?? look;
            bool ok = a.CanPlaceFurniture(_homeCarry, ox, oz, _homeTurn) == EdS.World.HomeRefusal.None;
            bool overUi = UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
            bool place = tap != null || (!_touch.Active && Input.GetMouseButtonDown(0) && !overUi);
            if (place && a.PlaceFurniture(_homeCarry, ox, oz, _homeTurn))
            {
                string placed = _homeCarry;
                bool more = false;
                foreach (AdventureSession.HomePieceLine line in a.HomePiecesToPlace) more |= line.Piece == placed;
                if (!more) _homeCarry = null;
                return null;
            }
            return new HomeGhost(look, ok);
        }

        private void Say(string message)
        {
            // Les messages peuvent porter du texte venu du serveur ou de l'autre joueur : jamais de balise de texte enrichi.
            _messages.Add(new KeyValuePair<float, string>(Time.time, Hud.Plain(message)));
            if (_messages.Count > 5) _messages.RemoveAt(0);
        }

        /// <summary>
        /// Revue Codex de la PR #36 : jeu suspendu ou passé en arrière-plan (verrouillage, accueil, autre application) : les commandes au
        /// doigt repartent de zéro, rien ne reste tenu (marche, garde) au retour.
        /// </summary>
        private void OnApplicationPause(bool paused)
        {
            if (!paused) return;
            _touch.Reset();
            SaveAdventure(false);   // sous-lot 12.8 : un téléphone peut fermer le jeu en arrière-plan sans prévenir
        }

        private void OnApplicationFocus(bool focus)
        {
            if (focus) return;
            _touch.Reset();
            _revealKey.Lost();   // V3.26.1 : Alt+Tab
        }

        /// <summary>Le curseur est rendu quand le jeu s'arrête (caméra à la souris libre).</summary>
        private void OnDisable()
        {
            _title.Hide();   // V2.55 : le héros retrouve ses couches, la caméra et la lumière de l'écran titre disparaissent
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>Relecture de la PR #99 : minute du monde de la dernière lumière posée (jour × 1440 + minute ; -1 hors de l'aventure).</summary>
        private long _lightKey = long.MinValue;

        /// <summary>V2.55 : avance l'écran titre (décor de la saison et de l'heure du monde, héros du joueur, menu) ; l'annule s'il n'y a pas de partie à montrer ; lance le réveil et le créateur à sa fin.</summary>
        private void TickTitle()
        {
            bool wasPending = _title.Pending;
            if (_title.Pending && (_startupError != null || _ready && (_adventure == null || _error != null))) _title.Cancel();
            if (_title.Pending)
            {
                TitleMix mix = default;
                // V3.23.27 : la dernière partie est dans l'Envers (sauvegarde reprise dans une zone de l'Envers) : le titre de l'Envers (titre_13).
                if (_adventure != null) mix = TitleScreen.Pick(_adventure.SeasonShown.Season, (int)_adventure.World.Zone.Time.Minute, _adventure.InEnvers);
                _title.Tick(Time.unscaledDeltaTime, _ready && _adventure != null && !_logo.Active, _arena?.Player, mix, _adventure != null && !_adventure.IsNewGame);
                // « Nouvelle partie » sur une sauvegarde : elle est mise de côté (copie gardée) et le monde est rechargé pendant le fondu.
                if (_title.TakeChoice() == TitleAction.NewGame && _adventure != null && !_adventure.IsNewGame)
                {
                    // Revue Codex de la PR #210 : si l'ancienne sauvegarde ne peut pas être mise de côté, la nouvelle partie est annulée (on reprend l'ancienne) et le joueur est prévenu.
                    if (BackupSave())
                    {
                        // V3.08 (essai joué du 8 décembre 2026, soir : une image figée de 2,5 s après « Oui, effacer et recommencer ») : la
                        // nouvelle partie lue sur un fil de calcul puis ouverte par morceaux, comme au retour à l'écran titre ; l'écran titre reste
                        // plein (son fondu de sortie attend, TitleView.Tick) tant qu'elle n'est pas prête.
                        _ready = false;
                        StartCoroutine(ReopenAdventure());
                    }
                    else Say("Nouvelle partie annulée : l'ancienne sauvegarde n'a pas pu être mise de côté. Ta partie est reprise.");   // l'écran titre est encore là : le réveil et le créateur attendent sa fin
                }
            }
            if (wasPending && !_title.Pending)
            {
                FrameProbe.Mark("écran titre fermé");   // V3.00 : les images qui suivent (premier rendu de la zone) dans le journal du jeu
                FrameProbe.Watch(StartupWatchFrames);
            }
            if (!_title.Pending)
            {
                if (_creatorAfterTitle)
                {
                    _creatorAfterTitle = false;
                    if (_adventure != null) OpenCreator();
                }
            }
        }

        /// <summary>V2.55 : met la sauvegarde de côté (<c>vallons.json.ancienne</c>, puis <c>.ancienne.2</c>… : jamais écrasée) avant une nouvelle partie.</summary>
        private bool BackupSave()
        {
            try
            {
                _setAside = SaveStore.SetAsideKeeping(SavePath);   // la sauvegarde ET sa copie de secours (.bak), sans quoi l'ancienne progression reviendrait
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return false;
            }
        }

        private void Update()
        {
            StartupProfile.Frame();   // V3.03 (6/n) : à chaque image, écran titre compris
            // V2.89 : relevé des saccades (Logs/EssaiAuto/saccades.txt). V3.10 : l'image se compte depuis FrameEdges (avant tout script) ;
            // ici, le temps des scripts passés avant le jeu (corps, animations, interface).
            FrameProbe.Lap("scripts passés avant le jeu (corps, animations, interface)");
            if (_adventure == null) FrameProbe.Place = "";   // écran titre, entraînement, réseau : pas de lieu
            _logo.Tick(Time.unscaledDeltaTime);   // V2.54 : le logo avance même pendant la préparation des données
            // V2.53 (audit des performances) : F9 montre ou cache les images par seconde et le temps d'une image (essai du soir).
            _frameStats.Add(Time.unscaledDeltaTime);
            if (Input.GetKeyDown(KeyCode.F9)) _fpsShown = !_fpsShown;
            if (_fpsShown && _frameStats.Due()) _fpsText = _frameStats.Text() + " · " + MachineTier.TierName(DeviceQuality.Tier)
                + " · " + (QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline.name : "rendu du projet");
            if (_title.Pending || _creatorAfterTitle) TickTitle();   // V2.55
            // V3.01 (relevé du jeu construit : écran titre à 6 à 10 images/s) : la caméra du jeu ne dessine rien sous un écran titre opaque.
            // V3.05 (2e partie) : de même sous l'écran de chargement d'une zone en construction (chaque image ne coûte plus que la construction).
            // V3.10 (chantier des performances) : sauf pendant les images du rendu répété (_warmRenders), le monde dessiné une fois derrière
            // l'écran opaque pour que ses textures, modèles et shaders soient prêts avant la première image vue.
            bool warm = _warmRenders > 0;
            if (_camera != null) _camera.Cover(!warm && (_title.Covers || _changing != null));
            if (warm) _warmRenders--;

            LockInput(Overlay);   // V2.54 : sous le logo, aucun clic de l'interface ne passe
            if (!_ready || _startupError != null) return;   // sous-lot 11.8 : données en préparation, ou démarrage impossible
            if (_refusal != null)   // écran de refus : ni commandes, ni monde, ni arène
            {
                if (!Overlay) ReadRefusalKeys();
                return;
            }
            // Essai réaliste : les curseurs du catalogue réglés pendant le jeu. Sous-lot V2.1 : à chaque image, la lumière de l'heure du monde
            // (nuit bleue, lanternes, aube et crépuscule) dans l'aventure ; le plein jour ailleurs (entraînement, réseau).
            // Relecture de la PR #99 : la lumière n'est recalculée que quand la minute du monde change (7,5 s de jeu), ou à chaque image dans
            // l'éditeur (curseurs du catalogue) ; -1 hors de l'aventure (plein jour).
            long lightKey = _adventure != null ? _adventure.World.Zone.Time.Day * 1440 + _adventure.World.Zone.Time.Minute : -1;
            // Sous-lot V2.2 : le temps, relu seulement quand la minute du monde change (ou le temps forcé par le menu d'essai).
            if (lightKey != _weatherKey || StyleWeather.Forced != _weatherForced || LightTuning.Stamp != _lightStamp)
            {
                _weatherKey = lightKey;
                _weatherForced = StyleWeather.Forced;
                _lightStamp = LightTuning.Stamp;   // V3.26.2 : réglage en direct (éditeur)
                if (_adventure == null) _weatherLook = WeatherLook.Clear;
                else
                {
                    _weatherState = StyleWeather.Forced is WeatherKind forced ? WeatherCycle.Typical(forced) : _adventure.Weather();
                    _weatherLook = WeatherCycle.Look(_weatherState, LightTuning.Light(_adventure.Light()));
                }
                StyleWorld.SetWeather(_adventure != null ? _weatherLook : (WeatherLook?)null);
                _lightKey = long.MinValue;   // la lumière est réappliquée avec le nouveau temps
            }
            if (Application.isEditor || lightKey != _lightKey)
            {
                _lightKey = lightKey;
                StyleWorld.SetDayLight(_adventure != null ? _adventure.Light() : (DayLight?)null);
            }
            StyleWorld.FollowCaveLamp(_adventure != null ? _arena?.Player : null);   // V2.60 : lanterne du personnage dans un dessous
            if (Overlay) return;   // V2.54 : sous le logo, aucune commande ne lit le clavier, la souris ni le doigt, et le jeu n'avance pas
            if (Input.GetKeyDown(KeyCode.F8) && _touch.ToggleForced()) Say(_touch.Active ? "Commandes tactiles affichées (F8 : cacher)." : "Commandes tactiles cachées.");
            UpdateHudLayout();
            _touch.Update(_hudLayout, AdventureCovered);
            if (_touch.Active && _combat != null) _touch.Fighting(InFight());
            // Caméra à la souris libre (choix de Damien du 26 octobre 2026, « comme ESO ») : hors des écrans et des menus, la souris tourne la
            // caméra, curseur caché ; Alt tenu rend le curseur pour cliquer.
            // Échap rend le curseur (dans l'éditeur, pour arrêter le jeu) ; un clic dans le jeu le reprend.
            bool covered = _talents != null || _menuOpen || _paused || AdventureCovered || LobbyShown;
            covered = covered || _homeCarry != null;   // V2.53.3 (relecture de la PR #231) : pendant la pose, le curseur est libre et la vue ne se tire pas
            covered = covered || _stage != null && _stage.WantsCursor(_adventure);   // sous-lot V1.9.8 : boutons du souvenir proposé
            if (Input.GetKeyDown(KeyCode.Escape)) _cursorReleased = true;
            // V2.88 (relecture indépendante de la PR #302) : un clic sur un éclat de compétence lance la compétence sans reprendre le curseur.
            else if (_cursorReleased && !covered && Input.GetMouseButtonDown(0) && MouseShard() < 0) _cursorReleased = false;
            // Essai réaliste 9 (relecture) : réglage « clic maintenu » (World of Warcraft) : le curseur reste visible, il n'est caché que
            // pendant que le clic gauche tourne la vue.
            bool cursorWanted = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) || _cursorReleased || _camera.ClickLook;
            _freeLook = PointerInput.FreeLook(Input.touchCount, _touch.Active, cursorWanted, covered, Application.isFocused);
            _camera.Blocked = covered || _touch.Active;
            bool hidden = _freeLook || _camera.Dragging;
            Cursor.lockState = hidden ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !hidden;
            // Écran des talents ouvert : le combat est en pause, seules T et Échap (fermer) comptent ; la souris sert à l'écran. En réseau,
            // la partie continue d'avancer (le serveur ne s'arrête pas), sans entrée de combat.
            if (_talents != null)
            {
                if (Input.GetKeyDown(KeyCode.T) || Input.GetKeyDown(KeyCode.Escape)) CloseTalents();
                if (Network) UpdateNetwork(false);
                UpdateWeatherFx(true);   // revue Codex de la PR #101 : l'éclair s'éteint même écran ouvert
                return;
            }
            // V2.53 (revue Codex de la PR #207) : sous l'écran de chargement peint, ni menu réseau (M) ni aide (H) ne passent (F8 et Échap du curseur sont sans effet sur la partie).
            // Sous-lot 10.4 : menu du réseau (M) ; ouvert, il prend la souris et le clavier, la partie en réseau continue.
            // Une lettre M tapée dans un champ du menu (nom, adresse) ne le ferme pas.
            // Relecture de l'essai 6 : pas de menu par-dessus l'arbre des Éclats (ses clics iraient aussi à l'arbre).
            // V3.00 : en aventure, le menu réseau est sur F10 (M est la carte).
            if (!TalentsOpen && ((Keys.NetworkMenuPressed(_adventure != null) && !(_menuOpen && GUIUtility.keyboardControl != 0)) || (_touch.MenuPressed && !_menuOpen))) _menuOpen = !_menuOpen;
            if (_loading.Active) _menuOpen = false;   // V2.53 : le menu réseau ne s'ouvre pas sous l'écran de chargement
            if (_menuOpen)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) _menuOpen = false;
                if (Network) UpdateNetwork(false);
                UpdateWeatherFx(true);   // revue Codex de la PR #101 : l'éclair s'éteint même menu ouvert
                return;
            }
            // V3.24.3 (revue Codex de la PR #402) : en mode photo, H cache l'aide du mode photo seulement (une touche, un seul usage par contexte).
            if (!_loading.Active && (Input.GetKeyDown(KeyCode.H) || _touch.HelpPressed) && !_photo.Active)
            {
                _help = !_help;
                PlayerPrefs.SetInt(HelpPref, _help ? 1 : 0);
                PlayerPrefs.Save();
            }
            if (_adventure != null)
            {
                FrameProbe.Lap("avant l'aventure");
                // V3.05 (3e partie) : essai des portes dans le jeu construit (demandé par un fichier), une porte à la fois.
                if (_doorTrial != null)
                {
                    _doorTrial.Frame(_changing != null || _buildWait >= 0 || _loading.Holding);
                    if (_doorTrial.Done) _doorTrial = null;
                }
                // V3.05 (3e partie) : la zone derrière la porte la plus proche se prépare (pas pendant un changement de zone ni un combat).
                // V3.05 (6e partie) : pendant les marches de l'essai des portes aussi (fenêtres voisines préparées).
                bool prepBusy = (_doorTrial != null && _doorTrial.Walk == null) || _changing != null || _buildWait >= 0 || _loading.Active || InFight();
                _arrival.Tick(_adventure, _knownMaps, prepBusy);
                Remember(_arrival.TakePrepared());
                // V3.05 (7e partie) (deux décors à la fois) : le décor de la fenêtre voisine préparée se construit caché, par petits morceaux.
                // V3.05 (8e partie) : pendant l'essai des portes aussi (il prépare lui-même la zone derrière chaque porte).
                bool decorBusy = _changing != null || _buildWait >= 0 || _loading.Active || InFight();
                if (!decorBusy && _arrival.TakeReadyWindow(_adventure, out Vector2? center) is AdventureMap window) _arena.PrepareNext(window, center);
                _arena.StepNext(NextDecorBudgetMs, !decorBusy);
                UpdateAdventure();
                return;
            }
            if (Network)
            {
                UpdateNetwork(true);
                return;
            }
            if (Input.GetKeyDown(KeyCode.N))
            {
                NextScene();
                return;
            }
            if (_combat == null) return;

            if (Input.GetKeyDown(KeyCode.T))
            {
                OpenTalents();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape) || _touch.PausePressed) _paused = !_paused;
            if (Input.GetKeyDown(KeyCode.Backspace) || _touch.RestartPressed) Restart();
            if (_touch.NextScenePressed)
            {
                NextScene();
                return;
            }
            if (Input.GetKeyDown(KeyCode.C) || _touch.ViewPressed) _camera.Toggle(_playerYaw);
            _camera.Nudge(_touch.YawDelta, _touch.ViewDelta, _touch.PitchDelta);
            IReadOnlyList<ReferenceBuild> builds = _session.AvailableBuilds();
            KeyCode[] buildKeys = { KeyCode.F1, KeyCode.F2, KeyCode.F3, KeyCode.F4, KeyCode.F5 };
            for (int i = 0; i < buildKeys.Length && i < builds.Count; i++)
                if (Input.GetKeyDown(buildKeys[i])) Load(_scenario, builds[i].Id);
            if (_combat == null) return;

            PlayerState player = _combat.Player();
            // Revue Codex de la PR #14 : en pause (ou séance finie), aucune entrée de combat n'est enregistrée ; sinon une parade ou une
            // compétence pressée pendant la pause partirait au premier tick de la reprise, avec un timing préparé à l'arrêt.
            if (!_paused) ReadCombatInput();
            Move(player);

            if (!_paused)
            {
                _combat.Advance(Time.deltaTime);
                TakeImpacts();   // V3.27.0
                foreach (CombatFeedback feedback in _combat.DrainFeedback()) Show(feedback);
                if (_combat.IsFinished && !_paused)
                {
                    Say($"{Outcome(_combat.Result, _combat.Player().View.Team)} Retour arrière pour recommencer.");
                    _paused = true;
                }
            }
            else if (_combat.IsFinished) TakeImpacts();   // revue Codex de la PR #445 : le coup de grâce attend encore son contact

            player = _combat.Player();
            _arena.Sync(_combat, player, null);
            _camera.Blockers = _arena.CameraBlockers;   // sous-lot V2.12.6 : les murs des maisons arrêtent la caméra
            _camera.Room = _arena.CameraRoom;   // V3.28.0 : dans un dessous, la caméra reste dans la salle
            if (_arena.Player != null) _camera.Follow(_arena.Player.position, _playerYaw, _moving, Time.deltaTime, _freeLook);
            _nearHide.Update(_arena.Player, _heroShown = CameraRules.BodyShown(_camera.ShownDistance, _heroShown), Time.time);   // V2.99 (défauts 12, 13)
            _arena.SyncSpace(_combat, _camera.Camera.transform.position, Time.deltaTime);
            SyncGestures();
            SettleImpacts();   // V3.27.0
        }

        /// <summary>
        /// Sous-lot 11.1 : issue d'un combat vue du joueur. Les ennemis mortels peuvent tous tomber : victoire ; sinon défaite, ou temps
        /// écoulé contre des ennemis d'entraînement aux PV infinis.
        /// </summary>
        private static string Outcome(CombatResult result, string team)
        {
            if (result == null) return "Combat terminé.";
            if (result.Winner == team) return "Victoire : tous les ennemis sont vaincus !";
            if (result.Winner != null) return "Défaite.";
            return result.EndReason == CombatEndReason.DurationReached ? "Temps écoulé : fin de la séance." : "Combat terminé, sans vainqueur.";
        }

        /// <summary>
        /// Sous-lot V2.28d (2b) : U appelle la monture (montée de 1 s, immobile ; décision de Damien du 15 novembre 2026) ou la renvoie
        /// (descente immédiate, ou montée annulée). Annonce la mise en selle et la descente.
        /// </summary>
        private void ReadMountInput()
        {
            if (!(_combat is RealtimeCombat rider)) return;
            AdventureSession a = _adventure;
            bool owns = a != null && a.World.OwnsMount;
            // Relecture indépendante de la PR #184 : le cheval donné en cours de session est annoncé ; il rejoint le personnage à la
            // prochaine halte (ou porte), et U le dit au lieu de « pas de monture ici ».
            // V3.24.1 : le Cerf d'Aube gagné a son annonce (le cœur la dit) : pas celle du cheval.
            if (owns && !_ownedMount && _ownedMountKnown && a.World.MountId != EdS.Data.Saves.SaveValidator.StagMount)
                Say("Tu as maintenant un cheval ! Il te rejoindra à la prochaine halte (U pour l'appeler).");
            _ownedMount = owns;
            _ownedMountKnown = a != null;
            if (Input.GetKeyDown(KeyCode.U))
            {
                if (rider.Mounted || rider.Mounting) rider.SendMountAway();
                else if (!rider.HasMount && owns)
                    Say(a.World.Definition == null || !a.World.Definition.Sheltered ? "Ton cheval te rejoindra à la prochaine halte."
                        : a.World.Definition.Indoor ? "Pas de cheval à l'intérieur." : "Pas de cheval ici.");
                // V2.78 (essai joué du 30 novembre 2026, point 22 : « Monture (U) : rien ne se passe ») : un refus le dit, au lieu du silence.
                // V2.99 (défaut 24 de l'essai du 3 décembre 2026 : « Tu n'as pas de monture. » puis « pas de monture ici ») : un seul message ;
                // avec un cheval, le refus du combat le dit (« arrête-toi pour monter »).
                else if (!rider.HasMount) Say("Tu n'as pas de monture.");
                else if (rider.CallMount()) Say("Tu siffles " + a.MountName + "…");   // V3.24.1 : ton cheval, ou le Cerf d'Aube
            }
            bool mounted = rider.Mounted;
            if (mounted != _wasMounted) Say(mounted ? "En selle." : "Pied à terre.");
            _wasMounted = mounted;
        }

        private bool _wasMounted;   // sous-lot V2.28d (2b) : état de selle à l'image précédente (annonces)
        private int _shownGathers;   // V2.99 (défaut 25) : récoltes déjà écrites au-dessus du personnage
        /// <summary>V3.27.1 : la place libre autour du héros à l'ouverture d'un dialogue (<see cref="AdventureSession.StandingRoom"/>) ; un seul délégué.</summary>
        private Func<double, double, string, Func<double, double, bool>> _standingRoom;

        /// <summary>V3.27.1 : quand l'invite et le nom d'un compagnon se montrent.</summary>
        private readonly CompanionPrompt _companionPrompt = new CompanionPrompt();

        private readonly NearCameraHide _nearHide = new NearCameraHide();   // V2.99 (défauts 12, 13) : le héros s'efface sous la caméra
        private bool _heroShown = true;   // V2.99 (relecture indépendante de la PR #316) : hystérésis, pas de clignotement vers 0,9 m
        private bool _ownedMount, _ownedMountKnown;   // relecture de la PR #184 : cheval possédé à l'image précédente (annonce du don)

        /// <summary>Compagnons : menu des ordres et compagnon choisi (O, Maj + O, 1 à 5, Y ; panneau et cases au doigt).</summary>
        private readonly CompanionControls _companionControls = new CompanionControls();

        /// <summary>
        /// Compagnons : ordres et attaque à deux. Rend vrai quand le menu des ordres est ouvert : les touches 1 à 5 lui vont, pas aux
        /// compétences.
        /// </summary>
        private bool ReadCompanionInput()
        {
            var companions = _combat as ICompanionCommands;
            if (companions == null || companions.Companions().Count == 0)
            {
                _companionControls.CloseMenu();
                _touch.CompanionMenuOpen = false;
                _touch.CompanionCount = 0;
                return false;
            }
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (Input.GetKeyDown(KeyCode.O))
            {
                if (shift) _companionControls.NextCompanion(companions.Companions().Count);
                else _companionControls.ToggleMenu();
            }
            _touch.CompanionCount = companions.Companions().Count;
            if (_touch.CompanionSwitchPressed) _companionControls.NextCompanion(companions.Companions().Count);   // au doigt : le nom du panneau
            if (_touch.CompanionPanelPressed) _companionControls.ToggleMenu();
            if (Input.GetKeyDown(KeyCode.Y)) _companionControls.Perform(companions, CompanionAction.Duo);
            int touched = _touch.CompanionActionPressed;
            if (touched >= 0) _companionControls.Perform(companions, (CompanionAction)touched);
            bool menu = _companionControls.MenuOpen;
            if (menu)
            {
                KeyCode[] digits = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5 };
                KeyCode[] numpad = { KeyCode.Keypad1, KeyCode.Keypad2, KeyCode.Keypad3, KeyCode.Keypad4, KeyCode.Keypad5 };
                for (int i = 0; i < digits.Length; i++)
                    if ((Input.GetKeyDown(digits[i]) || Input.GetKeyDown(numpad[i])) && _companionControls.DigitAction(i + 1) is CompanionAction action)
                        _companionControls.Perform(companions, action);
            }
            _touch.CompanionMenuOpen = _companionControls.MenuOpen;
            return menu;
        }

        /// <summary>V2.88 : l'éclat de compétence sous la souris (0 à 5, 6 pour l'ultime), -1 ailleurs ou sans barre.</summary>
        private int MouseShard() => _hud != null ? _hud.ShardAt(new Vector2(Input.mousePosition.x, Input.mousePosition.y)) : -1;

        private void ReadCombatInput()
        {
            bool companionMenu = ReadCompanionInput();   // compagnons : avant les compétences (menu ouvert, les chiffres lui vont)
            // Essai du 12.9 (Damien, 25 octobre 2026) : sur le téléphone, deux doigts posés (stick et Agir) font un « clic droit » simulé
            // par Unity, qui levait la garde. Le clic droit ne compte que sans doigt sur l'écran ; au doigt, seul le bouton Garde garde.
            _combat.SetGuard(PointerInput.Guard(Input.touchCount, Input.GetMouseButton(1),
                Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift), _touch.GuardHeld));
            if (Input.GetKeyDown(KeyCode.Space) || _touch.ParryPressed) _combat.Parry();
            // Esquive (décision de Damien du 14 novembre 2026, 21 h 05) : Ctrl gauche ou bouton Esquive ; bond vers le joystick, sinon en arrière.
            if (Input.GetKeyDown(KeyCode.LeftControl) || _touch.DodgePressed) _combat.Dodge();
            // Sous-lot 11.8 : boutons tactiles (compétences 1 à 6 depuis V1.8, et ultime, cible suivante, allié visé en réseau).
            // Essai de style : le modèle du joueur n'attaque que si la compétence part (revue Codex de la PR #55 : UseSlot rend faux pour une
            // compétence en recharge, un emplacement vide ou un étourdissement, sans rien envoyer).
            // Sous-lot V1.8 : six places et l'ultime (SlotPressed rend déjà RealtimeCombat.UltimateSlot pour l'ultime).
            if (_touch.SlotPressed >= 0 && _combat.UseSlot(_touch.SlotPressed)) StrikeSlot(_touch.SlotPressed);
            _skillAsked |= _touch.SlotPressed >= 0;   // V3.26.1
            if (_touch.TargetPressed) _combat.NextTarget();
            if (_touch.AllyPressed && _combat is NetworkCombat ally) ally.NextAlly();
            // Sous-lot V1.8 : touches 1 à 6 pour les six places actives que les règles ouvrent, R pour l'ultime ; 5 n'est plus l'ultime.
            // Réponse de Damien du 31 octobre 2026 : le pont et le protocole connaissent huit places (0 à 7) et l'ultime (8), mais les
            // touches 7 et 8 ne servent pas encore (aucune règle n'ouvre la 7e ni la 8e place) ; R reste l'ultime.
            KeyCode[] slots = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Alpha6 };
            KeyCode[] pad = { KeyCode.Keypad1, KeyCode.Keypad2, KeyCode.Keypad3, KeyCode.Keypad4, KeyCode.Keypad5, KeyCode.Keypad6 };
            for (int i = 0; i < slots.Length && i < RealtimeCombat.MaxActiveSlots && !companionMenu; i++)
                if ((Input.GetKeyDown(slots[i]) || Input.GetKeyDown(pad[i])) && (_skillAsked = true) && _combat.UseSlot(i)) StrikeSlot(i);
            _skillAsked |= Input.GetKeyDown(KeyCode.R);   // V3.26.1 : même refusée (recharge, pas de cible), une compétence demandée montre la barre
            if (Input.GetKeyDown(KeyCode.R) && _combat.UseSlot(RealtimeCombat.UltimateSlot)) StrikeSlot(RealtimeCombat.UltimateSlot);
            // V2.88 (essai joué du 1er décembre 2026, défaut 15 : « clic sans effet ») : à la souris, un clic sur un éclat de compétence la
            // lance, comme sa touche (au doigt, les boutons tactiles le font déjà).
            // Relecture indépendante de la PR #302 : seulement curseur visible (Alt tenu, après Échap, ou réglage « clic maintenu ») : en vue
            // libre, le curseur est verrouillé au centre de l'écran et ne montre aucun éclat.
            if (!_touch.Active && !_freeLook && !companionMenu && Input.GetMouseButtonDown(0) && MouseShard() is int shard && shard >= 0)
            {
                int place = shard == 6 ? RealtimeCombat.UltimateSlot : shard;
                if (_combat.UseSlot(place)) StrikeSlot(place);
            }
            if (Input.GetKeyDown(KeyCode.Tab)) _combat.NextTarget();
            if (Input.GetKeyDown(KeyCode.G) && _combat is NetworkCombat network) network.NextAlly();
        }

        /// <summary>
        /// Essai réaliste 7 (demande de Damien du 28 octobre 2026 : « coups variés », effets des compétences) : la compétence de
        /// l'emplacement <paramref name="slot"/> est partie. Le modèle joue son geste ; une frappe fend l'air (arc de lumière, son de
        /// l'épée), un sort ou un soutien dessine son cercle au sol (lueur, son du sort).
        /// </summary>
        private void StrikeSlot(int slot)
        {
            SkillSlot skill = _combat.Player().Slots.FirstOrDefault(s => slot == RealtimeCombat.UltimateSlot ? s.IsUltimate : !s.IsUltimate && s.Slot == slot);
            if (skill == null)
            {
                _arena.Strike();
                return;
            }
            _arena.Strike(skill.SkillId, skill.IsUltimate);
            bool spell = StyleRules.SkillAnimation(skill.SkillId, skill.IsUltimate).Motion == StyleMotion.Cast;
            if (spell) StyleLook.Play(Audio, StyleSound.Cast, 0.7f);
            else SwingWeapon(skill.SkillId, skill.IsUltimate);   // V3.27.0 : souffle et traînée de l'arme
            if (_effects == null || !(_arena.Feet(_combat.PlayerId) is Vector3 feet)) return;
            if (spell) _effects.Cast(feet, skill.IsUltimate ? Effects.Gold : Effects.Teal);
            else _effects.Slash(feet, _arena.Height(_combat.PlayerId), _playerYaw, Effects.Hot);
        }

        /// <summary>
        /// Essai réaliste 7 : les adversaires jouent le geste de leurs attaques (annoncées, ou immédiates à portée), avec leur cri (loup,
        /// sanglier, Gardien) ; l'onde du Gardien (son cri) fait trembler la caméra et frapper le sol. Puis l'éclat d'or d'une Charge de
        /// Rempart gagnée.
        /// </summary>
        private void SyncGestures()
        {
            if (_combat == null) return;
            foreach ((string actor, string attackId) in _arena.PlayAttacks(_combat))
            {
                StyleSlot slot = StyleRules.ForCombatant(actor, false);
                bool boss = _adventure != null && _adventure.IsBoss(actor);
                HearSwing(actor, attackId);   // V3.27.0
                if (slot == StyleSlot.Wolf && StyleRules.Voiced(actor)) StyleLook.Play(Audio, StyleSound.Growl, 0.6f);   // V2.49.2 : pas les rats
                else if (slot == StyleSlot.Boar) StyleLook.Play(Audio, StyleSound.Grunt, 0.6f);
                else if (slot == StyleSlot.Aurochs)
                {
                    // V3.23.5 : le Grand Solitaire mugit en attaquant, au plus une fois toutes les AurochsRoarSeconds (relecture de la PR #377).
                    if (Time.time - _aurochsRoarAt >= AurochsRoarSeconds)
                    {
                        _aurochsRoarAt = Time.time;
                        StyleLook.Play(Audio, StyleSound.Roar, 0.7f);
                    }
                }
                else if (boss && StyleRules.AttackAnimation(attackId).Motion == StyleMotion.Cast)
                {
                    StyleLook.Play(Audio, StyleSound.Roar, 0.8f);
                    _camera.Shake(0.3);
                    if (_effects != null && _arena.Feet(actor) is Vector3 at) _effects.Slam(at, 3f);
                }
            }
            CombatantView me = _combat.Player().View;
            if (_shownCharges >= 0 && me.RampartCharges > _shownCharges && _effects != null && _arena.Feet(_combat.PlayerId) is Vector3 feet)
                _effects.Charge(feet, _arena.Height(_combat.PlayerId));
            _shownCharges = me.RampartCharges;
        }

        // --- Jeu en réseau (sous-lot 10.4) ---------------------------------------------------------------------------------------

        private void StartNetwork(NetworkScreen.Action action)
        {
            StopNetwork();
            _netScreen.Message = null;
            // Sous-lot 12.8 : l'aventure est sauvegardée et quittée ; le réseau part des données de l'entraînement.
            if (_adventure != null)
            {
                LeaveAdventure();
                if (_session == null) Load(0, null);
            }
            try
            {
                if (_session == null) throw new InvalidOperationException("données du jeu non chargées (voir le message d'erreur du solo).");
                GameData data = _session.Data;
                string name = (_netScreen.PlayerName ?? "").Trim();
                if (name.Length == 0) name = "Joueur";
                _netBuildId = _session.Build?.Id ?? _netBuildId;
                var build = new BuildChoice(_netBuildId);
                if (action == NetworkScreen.Action.Join)
                {
                    ParseAddress(_netScreen.Address, out string host, out int port);
                    _net = NetworkSession.Join(data, host, port, name, build);
                }
                else
                {
                    bool vallons = action == NetworkScreen.Action.HostVallons || action == NetworkScreen.Action.HostVallonsWithBot;
                    bool bot = action == NetworkScreen.Action.HostWithBot || action == NetworkScreen.Action.HostVallonsWithBot;
                    ScenarioLoadResult coop = ScenarioJsonReader.ReadFile(Path.Combine(_repoRoot, "scenarios", vallons ? DuoScenario : CoopScenario), data);
                    if (coop.Setup == null) throw new InvalidOperationException("scénario de coopération refusé : " + coop.Report);
                    // Sous-lot 11.7 : dans les Vallons, le combat commence dès que les joueurs présents sont prêts, et l'autre (ou le robot,
                    // 10 s plus tard) le rejoint en cours.
                    _net = NetworkSession.HostGame(data, coop.Setup, name, build, Protocol.DefaultPort, true, bot ? new BuildChoice(RobotBuild) : null,
                        vallons ? new RoomOptions { JoinDuringCombat = true } : null, vallons && bot ? BotDelaySeconds : 0,
                        () => DateTimeOffset.UtcNow.ToUnixTimeSeconds());   // V2.44.1 : ce poste héberge, sa date fait foi pour tous les joueurs
                }
                _menuOpen = false;
                _paused = false;
                _combat = null;
                _shownCombat = null;
                _lastCombat = null;
                Say(action == NetworkScreen.Action.Join ? "Connexion à " + _net.Address : "Partie hébergée sur ce poste.");
            }
            catch (Exception e)
            {
                StopNetwork();
                _netScreen.Message = "Impossible : " + e.Message;
                Debug.LogException(e);
            }
        }

        /// <summary>« hôte » ou « hôte:port » (port 7777 par défaut).</summary>
        private static void ParseAddress(string text, out string host, out int port)
        {
            host = (text ?? "").Trim();
            port = Protocol.DefaultPort;
            int colon = host.LastIndexOf(':');
            if (colon > 0 && host.IndexOf(':') == colon)
            {
                if (!int.TryParse(host.Substring(colon + 1), out port) || port < 1 || port > 65535) throw new ArgumentException("port invalide.");
                host = host.Substring(0, colon);
            }
            if (host.Length == 0) throw new ArgumentException("adresse vide.");
        }

        private void StopNetwork()
        {
            if (_net == null) return;
            try
            {
                _net.Dispose();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            _net = null;
            _shownCombat = null;
            if (!(_combat is RealtimeCombat)) _combat = null;
            // V2.44.1 (relecture indépendante de la PR #227) : la saison du serveur ne survit pas à la partie en réseau (solo ou menu).
            _seasonView = null;
            SeasonView.Clear();
        }

        /// <summary>
        /// Quitte le réseau et reprend la séance solo du début. Revue Codex de la PR #49 : depuis l'aventure (le réseau la quitte toujours avant
        /// de démarrer), le jeu solo est l'aventure elle-même : elle continue telle quelle, sans combat d'entraînement substitué en dessous.
        /// </summary>
        private void BackToSolo()
        {
            StopNetwork();
            if (_adventure != null) return;
            if (_session != null) Restart();
            else Load(_scenario, null);
        }

        /// <summary>
        /// Revue Codex de la PR #21 (tour 4) : build retenu en réseau = celui que le serveur a accepté (suivi par le client : une demande
        /// refusée, par exemple arrivée au serveur après le début du combat, ne le change pas).
        /// </summary>
        private BuildChoice AcceptedNetworkBuild => _net?.Client?.AcceptedBuild ?? new BuildChoice(_netBuildId);

        /// <summary>
        /// Demande un build au serveur (salle d'attente seulement, une demande à la fois) ; rend faux avec la raison si elle n'est pas
        /// partie. Le build retenu ne change qu'une fois la demande acceptée par le serveur.
        /// </summary>
        private bool SetNetworkBuild(string referenceId, IReadOnlyDictionary<string, int> talents, out string why)
        {
            NetworkClient client = _net?.Client;
            why = null;
            if (client == null || client.Status != ClientStatus.Lobby)
                why = "Le combat a commencé : build non envoyé (à refaire en salle d'attente).";
            else if (client.PendingBuild != null)
                why = "Le build précédent attend encore la réponse du serveur.";
            if (why != null)
            {
                Say(why);
                return false;
            }
            try
            {
                if (client.SetBuild(new BuildChoice(referenceId, talents))) return true;
                why = "Build non envoyé (à refaire en salle d'attente).";
            }
            catch (Exception e)
            {
                why = "Build refusé : " + e.Message;
            }
            Say(why);
            return false;
        }

        private string NetworkBuildName()
        {
            NetworkClient client = _net?.Client;
            SeatInfo seat = client?.Lobby?.Seats.FirstOrDefault(s => s.Id == client.SeatId);
            return Hud.Plain(seat?.Build ?? AcceptedNetworkBuild.Reference);
        }

        private void UpdateNetwork(bool input)
        {
            try
            {
                _net.Advance(Time.deltaTime);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                _netScreen.Message = "Partie arrêtée : " + e.Message;
                BackToSolo();
                return;
            }
            NetworkClient client = _net.Client;
            // Sous-lot V2.44.1 (protocole 6) : en réseau, la saison montrée est celle de la date du serveur, jamais celle de ce poste.
            if (client != null && client.ServerCivilNow.HasValue)
            {
                if (_seasonView == null) _seasonView = new SeasonView();
                _seasonView.SyncServer(client.ServerCivilNow.Value, _adventure != null && _adventure.InEnvers);   // V3.23.15 : l'Envers n'a pas de glace
            }
            NetworkCombat combat = client?.Combat;
            if (combat != null && combat != _shownCombat)
            {
                // Revue Codex de la PR #21 : l'écran des talents ouvert en salle d'attente se ferme au début du combat (le build ne
                // pourrait plus partir) ; le joueur le retrouve au retour en salle d'attente.
                if (_netTalentScreen)
                {
                    CloseTalents();
                    Say("Combat commencé : écran des talents fermé, build inchangé.");
                }
                _shownCombat = combat;
                _shownRoster = combat.RosterVersion;
                _combat = combat;
                _arena.Populate(combat);
                _playerYaw = 0f;
                _floating.Clear();
                ClearImpacts();   // V3.27.0
                Say($"Combat en coopération : tu joues {client.SeatId}.");
            }
            else if (combat != null && combat.RosterVersion != _shownRoster)
            {
                // Revue Codex de la PR #35 : un joueur est arrivé pendant l'affrontement (état courant) : l'arène est repeuplée, pour
                // qu'il ait son corps.
                _shownRoster = combat.RosterVersion;
                _arena.Populate(combat);
            }
            if (input && (Input.GetKeyDown(KeyCode.C) || _touch.ViewPressed)) _camera.Toggle(_playerYaw);
            if (input) _camera.Nudge(_touch.YawDelta, _touch.ViewDelta, _touch.PitchDelta);
            if (input && client != null && client.Status == ClientStatus.Lobby)
            {
                IReadOnlyList<ReferenceBuild> builds = _session.AvailableBuilds();
                KeyCode[] buildKeys = { KeyCode.F1, KeyCode.F2, KeyCode.F3, KeyCode.F4, KeyCode.F5 };
                for (int i = 0; i < buildKeys.Length && i < builds.Count; i++)
                    if (Input.GetKeyDown(buildKeys[i])) SetNetworkBuild(builds[i].Id, null, out _);
                if (Input.GetKeyDown(KeyCode.T))
                {
                    OpenNetworkTalents();
                    return;
                }
            }
            if (_combat == null) return;

            PlayerState player = _combat.Player();
            bool fighting = client != null && client.Status == ClientStatus.Combat && !_combat.IsFinished;
            if (input && fighting) ReadCombatInput();
            else if (fighting) _combat.SetGuard(false);   // menu ou talents ouverts : garde relâchée, rien d'autre n'est envoyé
            // Revue Codex de la PR #21 : coupé ou en retour, la garde mémorisée est oubliée ; la touche est relue une fois le combat repris.
            else if (combat != null && !combat.IsFinished) combat.SetGuard(false);
            // Sous-lot 11.7 : dans un combat positionné, la marche n'est lue qu'en jouant (menu, talents, coupure : arrêt demandé).
            if (_arena.Spatial && !(input && fighting)) _combat.SetMove(0f, 0f);
            else Move(player);
            TakeImpacts();   // V3.27.0
            foreach (CombatFeedback feedback in _combat.DrainFeedback()) Show(feedback);
            if (combat != null && combat.IsFinished && _lastCombat == null)
            {
                CombatResult result = combat.Result;
                _lastCombat = result == null ? $"Dernier combat : {combat.EndReason ?? "terminé."}" : "Dernier combat : " + Outcome(result, _combat.Player().View.Team);
                Say("Fin du combat : retour en salle d'attente.");
            }
            if (combat != null && !combat.IsFinished) _lastCombat = null;

            player = _combat.Player();
            _arena.Sync(_combat, player, combat?.AllyId);
            _camera.Blockers = _arena.CameraBlockers;   // sous-lot V2.12.6 : les murs des maisons arrêtent la caméra
            _camera.Room = _arena.CameraRoom;   // V3.28.0 : dans un dessous, la caméra reste dans la salle
            if (_arena.Player != null) _camera.Follow(_arena.Player.position, _playerYaw, _moving, Time.deltaTime, _freeLook);
            _nearHide.Update(_arena.Player, _heroShown = CameraRules.BodyShown(_camera.ShownDistance, _heroShown), Time.time);   // V2.99 (défauts 12, 13)
            _arena.SyncSpace(_combat, _camera.Camera.transform.position, Time.deltaTime);
            SyncGestures();
            SettleImpacts();   // V3.27.0
        }

        /// <summary>
        /// Déplacement relatif à la caméra (ZQSD en AZERTY, WASD en QWERTY, ou flèches : voir <see cref="Keys"/>). Sous-lot 11.6 : dans un
        /// combat positionné, la direction est envoyée au moteur, qui déplace le personnage (décor, emprises, étourdissement ; rien pour un
        /// absent) ; sinon le déplacement est purement visuel, impossible hors de combat ou étourdi. Revue Codex de la PR #32 (30e tour) : un
        /// joueur absent (avant son arrivée, après son départ) ne bouge ni ne se tourne : il réapparaît là où il était.
        /// </summary>
        private void Move(PlayerState player)
        {
            float x = (Input.GetKey(Keys.Right) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f)
                - (Input.GetKey(Keys.Left) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
            float z = (Input.GetKey(Keys.Forward) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f)
                - (Input.GetKey(Keys.Back) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
            // Sous-lot 11.8 : stick du pouce gauche (relatif à la caméra, comme le clavier) ; le clavier l'emporte s'il est utilisé.
            if (x == 0f && z == 0f)
            {
                x = _touch.Move.x;
                z = _touch.Move.y;
            }
            // Un pouce à peine posé (sous la zone morte du stick) ne marche pas ; au-delà, la marche est à pleine vitesse.
            if (x * x + z * z < (float)(MoveInput.DeadZone * MoveInput.DeadZone))
            {
                x = 0f;
                z = 0f;
            }
            // Sous-lot 11.9 (essai de Damien : « le Bastion recule en regardant devant lui ») : en vue 2 (caméra derrière le personnage),
            // reculer (touche arrière, ou stick vers le bas, même en biais) le fait marcher à reculons sans se retourner ; la caméra reste
            // derrière lui. En vue 1, il se tourne vers sa marche, comme avant.
            bool backward = _camera.Setting > 0.5f && z < 0f;
            if (_arena.Spatial)
            {
                // Revue Codex de la PR #34 : en pause, la marche voulue n'est pas touchée (les entrées de combat sont ignorées ; l'intention
                // d'avant la pause reprend telle quelle).
                if (_paused)
                {
                    _moving = false;
                    return;
                }
                Vector3 wish = x != 0f || z != 0f ? Quaternion.Euler(0f, _camera.Yaw, 0f) * new Vector3(x, 0f, z).normalized : Vector3.zero;
                // V3.05 (6e partie) : l'essai des portes du jeu construit fait marcher le personnage d'un secteur à l'autre.
                if (_doorTrial != null && _doorTrial.Walk is Vector2 walk)
                {
                    wish = new Vector3(walk.x, 0f, walk.y);
                    x = walk.x;
                    z = walk.y;
                    backward = false;
                }
                _combat.SetMove(wish.x, wish.z, backward);
                _moving = player.View.IsPresent && !player.View.IsDead && (x != 0f || z != 0f);
                if (player.View.Facing is EdS.Domain.Space.GroundVector f) _playerYaw = Mathf.Atan2(f.X.Raw, f.Z.Raw) * Mathf.Rad2Deg;
                return;
            }
            if (!player.View.IsPresent)
            {
                _moving = false;
                return;
            }
            bool blocked = player.View.IsDead || player.View.States.Contains("stun") || _paused;
            _moving = !blocked && (x != 0f || z != 0f);
            Vector3 delta = Vector3.zero;
            if (_moving)
            {
                Vector3 direction = Quaternion.Euler(0f, _camera.Yaw, 0f) * new Vector3(x, 0f, z).normalized;
                delta = direction * MoveSpeed * Time.deltaTime;
                if (!backward) _playerYaw = Quaternion.LookRotation(direction).eulerAngles.y;
            }
            else if (player.TargetId != null && _arena.Head(player.TargetId) is Vector3 target && _arena.Player != null)
            {
                Vector3 toTarget = target - _arena.Player.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.01f) _playerYaw = Quaternion.LookRotation(toTarget).eulerAngles.y;
            }
            _arena.MovePlayer(delta, _playerYaw);
        }

        /// <summary>
        /// Essai réaliste 7 (demande de Damien du 28 octobre 2026 : impacts, étincelles, caméra qui réagit) : ce qu'un retour de combat
        /// fait sentir en dehors des coups eux-mêmes (V3.27.0 : <see cref="ShowImpact"/>, qui en connaît l'auteur et la direction) : la garde
        /// brisée et la mort font trembler la caméra, la mort soulève la poussière, un dégât qui dure ne laisse que deux gouttes.
        /// </summary>
        private void Feel(CombatFeedback feedback, bool struck)
        {
            string id = feedback.CombatantId;
            bool mine = id == _combat.PlayerId;
            if (feedback.Kind == FeedbackKind.GuardBroken || feedback.Kind == FeedbackKind.Died)
            {
                double shock = GameFeel.Shock(feedback.Kind, mine, feedback.Amount, 0, _adventure != null && _adventure.IsBoss(id));
                if (shock > 0) _camera.Shake(shock);
            }
            if (feedback.Kind == FeedbackKind.Died && !FelledNow(id)) _arena.Slay(id, Vector3.zero);   // mort d'un dégât qui dure : il tombe sans être poussé
            if (_effects == null || !(_arena.Feet(id) is Vector3 feet)) return;
            if (feedback.Kind == FeedbackKind.DamageTaken && !struck) _effects.Bleed(feet, _arena.Height(id));
            // Une garde qui cède faute d'endurance n'a pas de coup pour la montrer (relecture indépendante de la PR #445).
            else if (feedback.Kind == FeedbackKind.GuardBroken && !struck) _effects.GuardBroken(feet, _arena.Height(id), (float)ImpactRules.Scale(ImpactSetting.Strength));
            else if (feedback.Kind == FeedbackKind.Died && !_arena.IsGhost(id)) _effects.Death(feet);   // sous-lot V2.9.1 : un écho se défait en braises (EchoGhosts)
        }

        /// <summary>Essai de style : source des sons, sur la caméra (créée au premier son).</summary>
        private AudioSource _audio;

        private AudioSource Audio
        {
            get
            {
                if (_audio == null && _camera != null)   // V2.54 son : même sans catalogue (bruitages de synthèse)
                {
                    _audio = _camera.Camera.gameObject.AddComponent<AudioSource>();
                    EnsureListener();
                }
                return _audio;
            }
        }

        /// <summary>
        /// Revue Codex de la PR #55 : la scène de démarrage est vide et la caméra du jeu est créée par le code : sans écouteur, aucun son ne
        /// s'entendrait. Un seul écouteur : on n'en ajoute pas si la scène en a déjà un (relecture de l'essai 7 : celui posé par les sons de
        /// l'interface faute de caméra est retiré d'abord). Appelé au premier bruitage et, depuis la revue Codex de la PR #63, avant la musique.
        /// </summary>
        private void EnsureListener()
        {
            if (_camera == null) return;
            UiSounds.ReleaseListener();
            if (UnityEngine.Object.FindFirstObjectByType<AudioListener>() == null) _camera.Camera.gameObject.AddComponent<AudioListener>();
        }

        private void Show(CombatFeedback feedback)
        {
            // Essai de style : un son par retour de combat. V3.27.0 : ceux d'un coup sont joués avec lui (ShowImpact).
            bool struck = StruckNow(feedback.CombatantId, out float delay, out ImpactForce force);
            if (feedback.Kind == FeedbackKind.Died) StyleLook.Play(Audio, StyleSound.Death);
            Feel(feedback, struck);
            if (feedback.Kind == FeedbackKind.Unavailable || feedback.Kind == FeedbackKind.Rejected)
            {
                if (feedback.Kind == FeedbackKind.Rejected) UiSounds.Play(UiCue.Error);
                // V2.95 (défaut 14) : un refus du moteur sans détail prend la raison probable (« trop loin… »).
                string detail = feedback.Detail;   // V2.95 : « trop loin… » est déjà dans le refus (RealtimeCombat, à sa collecte)
                // V2.99 (défaut 24) : un refus seul commence par une majuscule (« Pas de monture ici. », « Arrête-toi pour monter. »).
                Say(feedback.Kind == FeedbackKind.Rejected ? "Refusé" + (detail != null ? " : " + detail : "") : FrenchText.Sentence(detail));
                return;
            }
            string text = Labels.Floating(feedback);
            Vector3? head = _arena.Head(feedback.CombatantId);
            if (text == null || head == null) return;
            // Petit décalage pour que les textes d'un même tick ne se recouvrent pas.
            float offset = _floating.Count(f => Time.time - f.Born < 0.2f) * 0.35f;
            _floating.Add(new Floating
            {
                World = head.Value + Vector3.up * offset,
                Text = text,
                Color = Labels.ColorOf(feedback, feedback.CombatantId == _combat.PlayerId),
                Born = Time.time + delay,   // V3.27.0 : le nombre paraît avec le coup, plus gros quand il est lourd
                Size = feedback.Kind == FeedbackKind.DamageTaken && struck ? (float)ImpactRules.NumberSize(force) : 1f,
            });
        }

        /// <summary>
        /// Sous-lot 12.8 : commandes tactiles de l'aventure (IMGUI). Essai réaliste 6 : le lieu, l'heure, l'indication d'action, la défaite,
        /// la pause et la petite carte sont dans l'interface uGUI (<see cref="UpdateHud"/>) ; les écrans et le dialogue aussi
        /// (<see cref="AdventureBook"/>).
        /// </summary>
        private void DrawAdventure() => _touch.Draw(AdventureCovered);

        /// <summary>
        /// Interface V2.1 : disposition de l'image (canevas de 1 080 de haut, zone sûre du système, commandes au doigt ou non, mode). La zone
        /// sûre (encoche, caméra, gestes) vient de <see cref="Screen.safeArea"/>, ramenée au canevas.
        /// </summary>
        private void UpdateHudLayout()
        {
            float h = Mathf.Max(1, Screen.height), w = Mathf.Max(1, Screen.width), k = UiKit.ReferenceHeight / h;
            Rect safe = Screen.safeArea;
            var insets = safe.width > 0f && safe.height > 0f
                ? new UiInsets(safe.x * k, (h - safe.y - safe.height) * k, (w - safe.x - safe.width) * k, safe.y * k)
                : UiInsets.None;
            HudMode mode = Network ? HudMode.Network : _adventure != null ? HudMode.Adventure : HudMode.Training;
            // Esquive : le bouton est montré dans un combat positionné (la règle existe depuis le moteur 0.32.0) ; la garde monte alors à
            // gauche de la parade (HudLayoutV21).
            _hudLayout.Update(UiKit.Width, UiKit.ReferenceHeight, insets, _touch.Active, mode, dodge: HudLayoutV21.DodgeFor(_combat),
                companion: (_combat is ICompanionCommands withCompanions && withCompanions.Companions().Count > 0)
                    || !string.IsNullOrEmpty(_adventure?.CompanionsWaitingText)   // compagnons : panneau et menu, ou ligne du repli
                    || !string.IsNullOrEmpty(_adventure?.CompanionWaitingNote()));   // V3.23.3 (revue Codex de la PR #376) : ou compagnon sans place
        }

        /// <summary>Essai réaliste 6, étape 2 : écrans et dialogue de l'aventure (uGUI) ; un onglet peut ouvrir l'arbre des Éclats.</summary>
        private void UpdateBook(float deltaTime, bool shown)
        {
            if (_book == null) return;
            if (!shown || _adventure == null || TalentsOpen)
            {
                _book.Hide();
                return;
            }
            AdventureBook.Request request = _book.Update(_adventure, _screens, AdventureEnemies(), deltaTime);
            if (request == AdventureBook.Request.Close) _screens.Close();
            else if (request == AdventureBook.Request.Talents) OpenAdventureTalents(_adventure);
        }

        /// <summary>
        /// Essai réaliste 6, étape 2 (essai de Damien du 27 octobre 2026 : « l'arbre des compétences […] je ne peux pas l'ouvrir ») : l'arbre
        /// des Éclats sur les talents du personnage à son niveau ; ils se gardent hors combat, effet à la halte.
        /// </summary>
        private void OpenAdventureTalents(AdventureSession a)
        {
            if (a.Dialogue != null || a.MustContinue) return;
            _screens.Close();
            try
            {
                _talentView.Open(a.CreateTalentEditor(), a.Text, a.SetTalents);
            }
            catch (ArgumentException e)
            {
                Debug.LogException(e);
                Say("Talents indisponibles : " + e.Message);
            }
        }

        /// <summary>V3.05 (7e partie) : temps par image (ms) donné au décor caché de la fenêtre voisine.</summary>
        private const double NextDecorBudgetMs = 6;

        /// <summary>V3.05 (6e partie) : le personnage, centre des cases du sol refaites en marchant ; null s'il n'est pas posé.</summary>
        private static Vector2? WalkingWarmCenter(AdventureSession a) =>
            a.TryPlayerPosition(out double x, out double z) ? new Vector2((float)x, (float)z) : (Vector2?)null;

        /// <summary>
        /// Sous-lot V2.28b (2b), repris au (3) : le personnage est passé dans un autre secteur (ou sa session a été renouvelée) : autre moteur,
        /// autres identités. Dans l'ordre : relever (places montrées des créatures de la session quittée, reprises parmi celles des autres
        /// secteurs), propager (corps et glissement du personnage gardés), remplacer (corps de la session d'arrivée, partis des places où
        /// ils étaient montrés). La carte et le décor de l'aire entière restent ; la caméra et l'orientation aussi.
        /// </summary>
        private void FollowRebind(AdventureSession a)
        {
            if (a.Combat.Rebinds == _shownRebinds)
            {
                // Revue Codex de la PR #166 (1er tour) : la fenêtre de l'aire change après le passage (hystérésis) : décor refait sans rebranchement.
                AdventureMap map = a.Map;
                if (a.MapChanges != _shownMapChanges && _combat != null)
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    bool promoted = _arena.PromoteNext(map);   // V3.05 (7e partie) : le décor caché, s'il est celui de cette fenêtre
                    _arena.Populate(_combat, map, true, WalkingWarmCenter(a), StreamingProfile.DoorWarmBudgetMs);
                    _shownMapChanges = a.MapChanges;
                    // V3.05 (6e partie) : relevé (journal du jeu, essai des portes) du décor refait en marchant d'une fenêtre à l'autre.
                    Debug.Log("Fenêtre de l'aire refaite en marchant (" + a.CurrentZone + ", secteur " + a.World.Sector + (promoted ? ", décor caché repris" : "")
                        + ") : " + (clock.ElapsedMilliseconds / 1000f).ToString("0.0") + " s d'une seule image");
                }
                return;
            }
            string from = _shownSector, to = a.World.Sector;
            if (from != null && to != null && from != to) _arena.HandOver(a.World, _sectorCrowd, from);
            _combat = a.Combat;
            // V3.05 (7e partie) (essai du 7 décembre 2026 : aucune fenêtre relevée en marchant) : la carte est lue avant la comparaison (elle
            // n'est refaite, et MapChanges compté, qu'à sa lecture) ; avant, le décor était refait sans être vu comme une fenêtre nouvelle.
            AdventureMap windowMap = a.Map;
            bool windowChanged = a.MapChanges != _shownMapChanges;
            var rebuild = System.Diagnostics.Stopwatch.StartNew();
            // Relevé des morceaux de la fenêtre refaite (journal du jeu), sans gêner celui d'un changement de zone.
            bool trace = windowChanged && !FrameProbe.Tracing;
            if (trace)
            {
                FrameProbe.Lap("marche : avant la fenêtre");
                FrameProbe.BeginTrace();
            }
            bool promotedNext = windowChanged && _arena.PromoteNext(windowMap);   // V3.05 (7e partie) : le décor caché, s'il est celui de cette fenêtre
            if (trace) FrameProbe.Lap("marche : décor caché repris, ancien décor retiré");
            // V3.05 (6e partie) : en marchant d'un secteur à l'autre, les cases du sol autour du personnage, budget court (les lointaines en marchant).
            _arena.Populate(_combat, windowMap, true, WalkingWarmCenter(a), StreamingProfile.DoorWarmBudgetMs);
            if (windowChanged)
            {
                if (trace) FrameProbe.Lap("marche : fin de la fenêtre");
                Debug.Log("Fenêtre de l'aire refaite en marchant (" + a.CurrentZone + ", secteur " + to + ", session renouvelée"
                    + (promotedNext ? ", décor caché repris" : "") + ") : "
                    + (rebuild.ElapsedMilliseconds / 1000f).ToString("0.0") + " s d'une seule image" + (trace ? " ; " + FrameProbe.EndTrace(8) : ""));
            }
            _shownMapChanges = a.MapChanges;
            if (from != null && to != null && from != to) _arena.Carry(_combat, _sectorCrowd, to);
            _shownRebinds = a.Combat.Rebinds;
            _shownSector = to;
            _shownCharges = -1;
        }

        /// <summary>Sous-lot 12.9d : ennemis à montrer sur la carte (en vue seulement, comme à l'écran).</summary>
        /// <summary>Interface V2.1 : un ennemi visible et vivant est engagé (il poursuit ou attaque) : un combat est en cours.</summary>
        private bool InFight()
        {
            foreach (OtherState o in _combat.Others())
                if (o.IsEnemy && o.View.IsPresent && !o.View.IsDead && o.View.Engaged && _arena.Shown(o.Id)) return true;
            return false;
        }

        private readonly List<MapEnemy> _mapEnemies = new List<MapEnemy>();

        /// <summary>Ennemis montrés sur la carte (liste gardée d'une image à l'autre : interface V2.1, pas de nouvelle liste par image).</summary>
        private List<MapEnemy> AdventureEnemies()
        {
            List<MapEnemy> enemies = _mapEnemies;
            enemies.Clear();
            foreach (OtherState o in _combat.Others())
                if (o.IsEnemy && o.View.IsPresent && !o.View.IsDead && _arena.Shown(o.Id) && o.View.Position is EdS.Domain.Space.GroundVector at)
                    enemies.Add(new MapEnemy(at.X.Raw / 10000f, at.Z.Raw / 10000f, _adventure.IsBoss(o.Id)));
            // Sous-lot V2.28b (3) : et ceux des autres secteurs ouverts, en vue.
            if (_isBoss == null) _isBoss = id => _adventure != null && _adventure.IsBoss(id);
            _arena.CrowdEnemies(_sectorCrowd, enemies, _isBoss);
            return enemies;
        }

        /// <summary>
        /// Essai réaliste 6 : l'interface en jeu (uGUI) suit l'état de cette image, après le déplacement et la caméra. Cachée sous ce qui
        /// reste dessiné en plein écran par IMGUI : erreurs, préparation, menu et salle d'attente du réseau, écran des talents.
        /// </summary>
        private void LateUpdate()
        {
            FrameProbe.Lap("fin de Update, autres scripts, animation");   // tout ce qui tourne entre Update et LateUpdate
            // Sous-lot V2.29 (revue Codex de la PR #182) : l'horizon suit la caméra à chaque image, après son placement ; seulement dehors.
            if (_camera != null) HorizonView.Follow(_camera.Camera, StyleWorld.Active && !StyleWorld.Indoors && !StyleWorld.Memory);
            FrameProbe.Lap("horizon");
            if (_hud == null) return;
            bool shown = _ready && _startupError == null && !(_error != null && !Network) && !_menuOpen && !LobbyShown && _talents == null && _combat != null
                && !TalentsOpen && _changing == null;   // V3.05 : rien de l'interface sur une zone en construction
            shown = shown && !_photo.Active;   // V3.24.3 : le mode photo cache l'interface
            // Essai du 22 décembre 2026 (la barre de compétences au bas de l'écran titre) : la partie rouverte derrière lui est prête avant qu'il ne
            // soit opaque ; son interface ne se montre qu'avec le jeu, quand il s'efface après « Continuer ».
            bool title = !_title.ShowsGameUi;
            shown = shown && !title;
            shown = shown && _refusal == null;   // écran de refus : aucune interface du jeu
            // Essai du 23 décembre 2026 (fausse alerte : des icônes à l'écran titre ; fragilité trouvée en cherchant) : l'interface se cache avant
            // tout le reste ; une erreur dans le mode photo, l'arbre ou le livre, lus ensuite, ne peut plus la laisser à l'écran.
            if (!shown) _hud.Hide();
            _photo.ApplyPose(_arena?.Player, _camera?.Camera);   // V3.24.3 : pose du héros (après son orientation par le jeu)
            _photo.Draw(_adventure, _touch.Active);
            // V2.96 (défaut 30) : un onglet du livre cliqué sur l'arbre des Éclats ouvre son écran.
            if (_talentView != null && _talentView.Update(Time.unscaledDeltaTime) == TalentTreeView.Result.Switched && _adventure != null) _screens.Show(_talentView.SwitchTo);
            bool screens = _ready && _startupError == null && !_menuOpen && !LobbyShown && _talents == null && _combat != null && _changing == null && !title && _refusal == null;
            // V3.23.24 (essai du 19 décembre 2026 : boutons du haut de la colonne de droite du livre sans effet) : livre ou arbre des Éclats
            // ouvert, le HUD dessous ne reçoit aucun clic, en pause aussi (relecture indépendante de la PR #396) ; livre fermé, il reste
            // cliquable comme avant (fond des éclats de compétence, réglages de la pause).
            bool bookOver = _adventure != null && _screens.Open != AdventureScreens.Panel.None || TalentsOpen;
            _hud.Clickable(!bookOver);
            UpdateBook(Time.unscaledDeltaTime, screens);
            FrameProbe.Lap("livre et écrans");
            if (!shown) return;
            UpdateHud(Time.unscaledDeltaTime);
            FrameProbe.Lap("interface (HUD)");
        }

        /// <summary>V3.26.1 : touche ou bouton de compétence pressé depuis la dernière image de l'interface, même refusé : la barre revient.</summary>
        private bool _skillAsked;

        private readonly RevealKey _revealKey = new RevealKey();   // V3.26.1 : Alt, qui ne reste pas « tenu » après Alt+Tab
        private readonly List<MapEnemy> _neighbours = new List<MapEnemy>();
        private Func<string, bool> _seen;

        /// <summary>
        /// V3.26.1 (décision de Damien du 29 décembre 2026 : « un HUD qui s'efface ») : ce que l'interface doit savoir de cette image
        /// (<see cref="HudPresence"/>). Lecture seule, rien d'alloué. Alt (qui rend déjà le curseur) et la pause remontrent tout.
        /// </summary>
        private HudSituation Situation(PlayerState player, IReadOnlyList<OtherState> others)
        {
            var s = new HudSituation
            {
                AlwaysVisible = _adventure == null || HudVisibilitySetting.Always,
                Touch = _touch.Active,
                Reveal = _paused || _revealKey.Read(Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt),
                    Input.GetKeyDown(KeyCode.LeftAlt) || Input.GetKeyDown(KeyCode.RightAlt), Application.isFocused),
                Reading = AdventureCovered,
                Staged = _adventure != null && _adventure.WeddingNow is WeddingScene staged && staged.Ceremony,   // V3.25.7 : rien par-dessus les vœux
                SkillsBusy = _skillAsked || !_freeLook && !_touch.Active && !AdventureCovered && MouseShard() >= 0,
                CompanionBusy = _companionControls.MenuOpen || _adventure?.CompanionWaitingNote() != null,
                Alert = _adventure != null && _adventure.MoonAlert,
            };
            _skillAsked = false;
            if (_seen == null) _seen = id => _arena.Shown(id);
            s.Observe(player, others, _combat.PlayerId, _seen);
            // Ennemis visibles des secteurs voisins : hors de la session du héros, donc absents de <c>Others</c>.
            if (_adventure != null && _arena.Player != null)
            {
                Vector3 here = _arena.Player.position;
                _neighbours.Clear();
                _arena.CrowdEnemies(_sectorCrowd, _neighbours, null);
                for (int i = 0; i < _neighbours.Count; i++) s.ObserveNeighbour(_neighbours[i].X - here.x, _neighbours[i].Z - here.z);
            }
            return s;
        }

        private void UpdateHud(float deltaTime)
        {
            _hud.Begin(deltaTime);
            _hud.Backdrop(_creator != null && _creator.Open);   // V2.99 (défaut 5) : rien du jeu sous le créateur de personnage
            _hud.Layout(_hudLayout);
            PlayerState player = _combat.Player();
            Camera camera = _camera.Camera;
            IReadOnlyList<OtherState> others = _combat.Others();
            _hud.Speaker = _adventure?.World.Narrative?.OpenNpc;   // V3.25.7 : pendant un dialogue, le seul nom de qui parle
            // V3.27.1 : un compagnon, seulement si le héros s'est arrêté près de lui : il le suit partout, et son invite restait affichée sans arrêt.
            if (_adventure != null && _arena.Player != null)
            {
                Vector3 feet = _arena.Player.position;
                _companionPrompt.Update(feet.x, feet.z, _arena.Player.eulerAngles.y, _moving, _adventure.Silence == TroopSilence.Combat, _adventure.CompanionToTalk, deltaTime);
            }
            else _companionPrompt.Reset();
            _hud.TalkTo = _adventure?.NpcToShow(_companionPrompt.Shown)?.Id;   // V3.26.4 : en promenade, le nom de celui à qui F parlerait
            _hud.Presence.Update(Situation(player, others), deltaTime);   // V3.26.1 : avant tout dessin, un combat montre tout dès cette image
            foreach (OtherState other in others)
            {
                if (!other.View.IsPresent) continue;   // revue Codex de la PR #32 (16e tour) : un absent n'a pas de barre
                if (other.View.IsDead) continue;   // V2.95 (essai joué du 2 décembre 2026, défaut 13) : un mort n'a plus ni nom ni barre
                Vector3? head = _arena.Head(other.Id);
                if (head == null) continue;
                // Sous-lot 12.8 : dans une zone du monde, seules les créatures proches ont leur barre.
                if (_adventure != null && _arena.Player != null && (head.Value - _arena.Player.position).sqrMagnitude > OverheadRange * OverheadRange) continue;
                Vector3 at = camera.WorldToScreenPoint(head.Value);
                bool target = other.Id == player.TargetId;
                // V3.26.4 : ennemi, cible ou allié en danger : toujours ; un allié en forme suit la règle des noms (NameBoard).
                _hud.Overhead(at, other, target, _arena.Player != null ? Vector3.Distance(head.Value, _arena.Player.position) : 0f);
            }
            _floating.RemoveAll(f => Time.time - f.Born > f.Seconds);
            foreach (Floating f in _floating)
            {
                float age = Time.time - f.Born;
                if (age < 0f) continue;   // V3.27.0 : l'arme n'a pas encore touché
                _hud.Floating(camera.WorldToScreenPoint(f.World + Vector3.up * age * 0.9f * FloatingSeconds / f.Seconds), f.Text, f.Color, age / f.Seconds, f.News, f.Size);
            }
            if (_adventure != null && _arena.Player != null) _markers?.Labels(camera, _arena.Player.position, _hud);
            if (_adventure != null && _arena.Player != null) _figures?.Labels(camera, _arena.Player.position, _hud);   // V3.23.10
            if (_adventure != null && _arena.Player != null) _arena.ResidentBubbles(camera, _arena.Player.position, _hud);   // V2.58 : saluts et bavardages
            if (_adventure != null && _arena.Player != null) _stall?.Bubbles(camera, _arena.Player.position, _hud);   // V3.30.0 : ce que disent les clients de l'étal
            // Sous-lot V1.7 : le titre de guilde affiché, au-dessus du personnage. Sous-lot V1.9.8 : dans le souvenir, le nom de celui qu'on
            // est (« Galeran »).
            string actor = _stage?.Actor(_adventure), overhead = actor ?? _adventure?.ShownTitle;
            float titled = actor != null ? 1f : _hud.Presence[HudElement.HeroTitle];   // V3.26.1 : le titre s'efface en promenade, pas le nom du souvenir
            if (_adventure != null && _arena.Player != null && overhead != null && titled >= HudPresence.NameFloor)
                _hud.Label(camera.WorldToScreenPoint(_arena.Player.position + Vector3.up * 2.4f), overhead, UiKit.Alpha(UiKit.Dawn, titled), NameRole.Own);
            _hud.Player(player, deltaTime);
            // Compagnons : panneau, jauge de lien et menu des ordres (rien sans compagnon).
            _hud.Companions(_combat is ICompanionCommands withCompanions ? withCompanions.Companions() : null, _companionControls.Selected, _companionControls.MenuOpen,
                _adventure?.CompanionsWaitingText,   // V3.23.1 : « Nom — attend au point de repli », grisé
                _companionNames ?? (_companionNames = id => _adventure != null ? _adventure.CompanionName(id) : null),   // V3.23.3 : nom, pas identifiant
                _adventure != null ? _adventure.CompanionWaitingNote() : null);   // V3.23.3 : compagnon qui ne trouve pas de place
            // Revue Codex de la PR #34 : la fiche (nom, PV, annonce) apparaît et disparaît avec le corps de la cible, vue jugée à l'écran.
            _hud.Target(others.FirstOrDefault(o => o.Id == player.TargetId && o.View.IsPresent && _arena.Shown(o.Id)), deltaTime);
            if (_adventure != null && _adventure.Dialogue != null)
            {
                // V3.14.3 (essai joué du 10 décembre 2026 : le texte du souvenir passé couvrait les réponses de Gaspard) : pendant un dialogue,
                // les annonces attendent, sans vieillir ; elles reparaissent quand il se ferme.
                for (int i = 0; i < _messages.Count; i++) _messages[i] = new KeyValuePair<float, string>(_messages[i].Key + Time.deltaTime, _messages[i].Value);   // même horloge que Time.time
            }
            else
            {
                _messages.RemoveAll(m => Time.time - m.Key > MessageSeconds);
                foreach (KeyValuePair<float, string> message in _messages) _hud.Message(message.Value);
            }

            if (_adventure != null)
            {
                AdventureSession a = _adventure;
                // Étape 3 : un niveau gagné s'annonce en grand (il prend effet à la prochaine halte).
                int level = a.World.Level;
                if (_shownLevel > 0 && level > _shownLevel)
                {
                    _hud.LevelUp(level, level > a.World.EnteredLevel ? "Effet à ta prochaine halte" : "");
                    if (_arena.Feet(_combat.PlayerId) is Vector3 feet) _effects?.LevelUp(feet);   // essai réaliste 7 : colonne de lumière
                }
                _shownLevel = level;
                bool open = a.Dialogue == null && _screens.Open == AdventureScreens.Panel.None;
                double facing = _arena.Player != null ? _arena.Player.eulerAngles.y : _playerYaw;
                _hud.Adventure(a, AdventureEnemies(), facing, open, _touch.DrawerOpen, _camera.Yaw);   // V3.00 : la boussole suit la vue
                string notice = !a.MustContinue ? null
                    : a.Text(a.World.IsDefeated ? "text.ui.defeated" : a.Stranded ? "text.ui.stranded" : "text.ui.session_over");
                _hud.Center(_paused && open && !(_creator != null && _creator.Open) ? "Pause" : null, notice,
                    _paused && _touch.Active ? null : AdventureHint());   // V3.26.1 : au téléphone, le panneau de la pause couvre la place de l'indication ; V2.96 (défaut 3) : pas sur le créateur
                _hud.Settings(_paused && open && notice == null && !(_creator != null && _creator.Open), _camera.ClickLook, _camera.InvertY, _camera.Sensitivity, true);
                bool heroicPanel = _hud.Heroic(open ? a.HeroicRunNow : null);   // essai du 21 décembre 2026 : la course héroïque a son panneau (PC)
                _hud.Clock(heroicPanel ? a.WorldStateLineOnly : a.WorldStateLine);   // V2.5 : « En cours : … » ; V2.6 : « Cicatrice du Seuil · palier 2 sur 4 » ; V3.23.14 : le Grand Solitaire d'abord
                if (_adventureHelp == null) _adventureHelp = HelpKeys.Adventure(a.Text("text.ui.help"));
                // V2.59 : le texte de l'aide n'est construit que si elle est affichée (Help ne le lit pas sinon).
                // V2.86 : ni sous le créateur de personnage ni sous la bulle d'étape du réveil (trois panneaux se superposaient).
                bool helpShown = _help && open && !(_creator != null && _creator.Open) && !a.OpeningStepShown;
                _hud.Help(helpShown, a.PlaceName, helpShown ? "Aventure · " + a.TimeOfDay + " · " + _camera.Describe() : null, _adventureHelp);
            }
            else
            {
                _hud.Adventure(null, null, 0, false);
                _hud.Heroic(null);
                float elapsed = _combat.Tick * (float)_combat.TickSeconds;
                _hud.Center(_paused ? "Pause" : null, null, null);
                _hud.Settings(_paused && !_combat.IsFinished, _camera.ClickLook, _camera.InvertY, _camera.Sensitivity);   // pas sur l'écran de fin
                _hud.Clock(TrainingClock(elapsed));
                if (Network)
                    _hud.Help(_help, "Coopération", _help ? (_net.Host != null ? "Tu héberges" : _net.Address) + " · " + NetworkBuildName() + " · " + _camera.Describe() : null, HelpKeys.Network);
                else _hud.Help(_help, _help ? ScenarioName() : null, _help ? "Build : " + BuildName() + " · " + _camera.Describe() : null, HelpKeys.Training);
            }
            _hud.End(deltaTime);
        }

        private void DrawTalents()
        {
            TalentScreen.Action action = _talents.Draw();
            if (action == TalentScreen.Action.Play) PlayTalents();
            else if (action == TalentScreen.Action.Close) CloseTalents();
        }

        private readonly FrameStats _frameStats = new FrameStats();   // V2.53 : mesure des images (F9)
        private bool _fpsShown;
        private string _fpsText = "";

        /// <summary>V3.10 : dernière image où <see cref="OnGUI"/> a posé « rendu des caméras » (une fois par image).</summary>
        private int _guiFrame = -1;

        private void OnGUI()
        {
            if (Time.frameCount != _guiFrame)   // V3.10 : relevé des saccades, le rendu des caméras (avant le premier OnGUI de l'image)
            {
                _guiFrame = Time.frameCount;
                FrameProbe.Lap("rendu des caméras");
            }
            _title.OnGui();   // V3.01 : les clics du menu titre, un à un (avant tout contrôle qui les prendrait)
            bool locked = Overlay;
            GUI.enabled = !locked;   // V2.54 : sous le logo, aucun contrôle de l'interface ne répond
            DrawGame();
            GUI.enabled = true;
            Hud.Begin();
            _title.Draw();   // V2.55 : l'écran titre, sous le logo d'ouverture (qui s'efface dessus)
            Hud.Begin();
            _logo.Draw();   // V2.54 : le logo s'ouvre au-dessus de tout (démarrage, préparation, jeu)
            if (_fpsShown)
            {
                Hud.Begin();
                Hud.Panel(new Rect(Hud.Width - 640, 8, 630, 34), new Color(0f, 0f, 0f, 0.6f));
                Hud.Text(new Rect(Hud.Width - 630, 14, 615, 26), _fpsText);
            }
        }

        private void DrawGame()
        {
            Hud.Begin();
            if (_startupError != null)
            {
                Hud.Panel(new Rect(40, 40, Hud.Width - 80, 260), new Color(0.3f, 0f, 0f, 0.85f));
                Hud.Text(new Rect(60, 60, Hud.Width - 120, 220), _startupError);
                return;
            }
            if (!_ready)
            {
                Hud.Centered(new Rect(Hud.Width / 2f - 300, Hud.VirtualHeight / 2f - 20, 600, 40), "Préparation des données du jeu…", Color.white);
                return;
            }
            if (_refusal != null)
            {
                DrawRefusal();
                return;
            }
            if (_error != null && !Network)
            {
                Hud.Panel(new Rect(40, 40, Hud.Width - 80, 260), new Color(0.3f, 0f, 0f, 0.85f));
                Hud.Text(new Rect(60, 60, Hud.Width - 120, 220), _error);
                return;
            }
            if (_menuOpen)
            {
                NetworkScreen.Action menu = _netScreen.DrawMenu(_adventure != null ? "F10" : "M");   // V3.00 : en aventure, F10
                if (menu == NetworkScreen.Action.Host || menu == NetworkScreen.Action.HostWithBot || menu == NetworkScreen.Action.HostVallons
                    || menu == NetworkScreen.Action.HostVallonsWithBot || menu == NetworkScreen.Action.Join) StartNetwork(menu);
                else if (menu == NetworkScreen.Action.Solo)
                {
                    _menuOpen = false;
                    BackToSolo();
                }
                else if (menu == NetworkScreen.Action.Close) _menuOpen = false;
                return;
            }
            if (LobbyShown)
            {
                // Salle d'attente (avant, entre et après les combats) ; l'arène du dernier combat reste visible derrière.
                NetworkScreen.Action lobby = _netScreen.DrawLobby(_net, NetworkBuildName(), _lastCombat);
                if (lobby == NetworkScreen.Action.Ready) _net.Client?.SetReady(true);
                else if (lobby == NetworkScreen.Action.NotReady) _net.Client?.SetReady(false);
                else if (lobby == NetworkScreen.Action.Leave)
                {
                    _netScreen.Message = _net.Error ?? _net.Client?.Error;
                    BackToSolo();
                    _menuOpen = true;
                }
                return;
            }
            if (_talents != null && _combat == null)
            {
                DrawTalents();
                return;
            }
            if (_combat == null) return;

            // Essai réaliste 6 : barres, sceau, compétences, cible, aide, messages et textes flottants sont dans l'interface uGUI (LateUpdate).
            if (Network) NetworkScreen.DrawCombat(_net, _shownCombat?.AllyId);

            if (_talents != null)
            {
                DrawTalents();
                return;
            }

            if (_adventure != null)
            {
                bool wasEnabled = GUI.enabled;
                if (_loading.Active) GUI.enabled = false;   // V2.53 : aucun clic ne traverse l'écran de chargement (boutons de l'interface)
                DrawAdventure();
                _chronicle?.DrawPanel(_adventure);   // V3.24.2 : la fenêtre de la chronique du Bourg (F au panneau de la place)
                if (_stall != null && _stall.DrawPanel(_adventure)) _stallClosedAt = Time.frameCount;   // V3.24.6 : la fenêtre de l'échoppe (F à l'étal)
                if (_echoScene.DrawPanel(_adventure, _touch.Active)) _echoClosedAt = Time.frameCount;   // V3.24.8 : la scène d'un Écho-souvenir (F devant lui)
                GUI.enabled = wasEnabled;
                // Intérieurs : fondu au noir après une porte.
                if (_fade > 0f) Hud.Fill(new Rect(0f, 0f, Hud.Width, Hud.VirtualHeight), new Color(0f, 0f, 0f, _fade));
                _loading.Draw();   // V2.53 : écran de chargement peint, au-dessus du jeu
                // Sous-lot V1.9.8 : réveil, souvenir (proposition, fondu blanc, titre), bulle du tutoriel, « Quête passée », légendes.
                bool calm = _screens.Open == AdventureScreens.Panel.None && !TalentsOpen && !_paused;
                // Revue Codex de la PR #322 (P2) : rien du souvenir (ni ses boutons, comme « Passer le souvenir ») pendant la construction d'une
                // zone : la partie n'y est ni lue ni changée.
                if (_changing == null) _stage?.Draw(_adventure, calm && _adventure.Dialogue == null, calm, _touch.Active);
                return;
            }
            _touch.Draw();   // sous-lot 11.8 ; interface V2.1
        }
    }

    /// <summary>
    /// Touches dont la lettre change entre AZERTY et QWERTY (essai de Damien du 19/10/2026 : les touches répondaient en QWERTY). Unity 6
    /// lit les lettres par leur position physique (réglage « Use Physical Keys » du gestionnaire d'entrées, actif par défaut) : un
    /// <see cref="KeyCode"/> désigne la touche placée à cet endroit sur un clavier QWERTY. Les touches sont donc choisies par position :
    /// Z Q S D, A / E et M sur un clavier AZERTY, ce qui donne W A S D, Q / E et « ; » en QWERTY (M y est aussi accepté pour le menu).
    /// Les autres touches du jeu (E, R, T, G, H, N, C, S, D, chiffres, F1 à F5…) sont au même endroit sur les deux claviers.
    /// </summary>
    internal static class Keys
    {
        /// <summary>Avancer : Z en AZERTY, W en QWERTY.</summary>
        public const KeyCode Forward = KeyCode.W;

        /// <summary>Aller à gauche : Q en AZERTY, A en QWERTY.</summary>
        public const KeyCode Left = KeyCode.A;

        public const KeyCode Back = KeyCode.S;
        public const KeyCode Right = KeyCode.D;

        /// <summary>Tourner la caméra isométrique vers la gauche : A en AZERTY, Q en QWERTY.</summary>
        public const KeyCode TurnLeft = KeyCode.Q;

        public const KeyCode TurnRight = KeyCode.E;

        /// <summary>Menu du réseau : M en AZERTY (position du « ; » en QWERTY), et M en QWERTY.</summary>
        public static bool MenuPressed => Input.GetKeyDown(KeyCode.Semicolon) || Input.GetKeyDown(KeyCode.M);

        /// <summary>
        /// V3.00 (essai sur le PC du 3 décembre 2026 : en aventure, M ouvrait le menu de développement « Jeu en réseau » au lieu de la carte
        /// attendue) : en aventure, le menu du réseau est sur F10 ; ailleurs (entraînement, réseau), sur M comme avant.
        /// </summary>
        public static bool NetworkMenuPressed(bool adventure) => adventure ? Input.GetKeyDown(KeyCode.F10) : MenuPressed;
    }
}
