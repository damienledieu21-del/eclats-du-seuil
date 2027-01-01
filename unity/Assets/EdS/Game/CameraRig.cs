using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Caméra de l'aventure, de l'entraînement et du réseau. Essai réaliste 9 (Damien, 29 octobre 2026 : « je n'aime pas les vues de
    /// caméra », « elle bouge mal » ; style choisi : World of Warcraft) : elle tourne autour du personnage, son orientation, son
    /// inclinaison et sa distance se règlent séparément (<see cref="CameraRules"/>) et elle ne tourne jamais toute seule (l'ancien réglage
    /// entre la vue 1 et la vue 2 suivait la marche du personnage). La souris l'oriente et l'incline sans clic (choix du 26 octobre 2026,
    /// gardé), ou en tenant le clic gauche comme dans World of Warcraft si on le choisit dans les réglages (pause) ; le bouton du milieu
    /// la tourne aussi ; la molette rapproche ou éloigne, du très près au loin ; A / E la tournent en douceur tant qu'on les tient ; C la
    /// remet derrière le personnage. Distance, inclinaison et réglages sont gardés d'une partie à l'autre (<see cref="PlayerPrefs"/>). La
    /// caméra ne change rien au combat.
    /// </summary>
    public sealed class CameraRig
    {
        private const string DistanceKey = "eds.camera.distance";
        private const string PitchKey = "eds.camera.inclinaison";
        private const string ClickKey = "eds.camera.clic";
        private const string InvertKey = "eds.camera.inverser";
        private const string SensitivityKey = "eds.camera.sensibilite";

        private readonly Camera _camera;
        private float _yaw = 45f;
        private float _pitch = (float)CameraRules.DefaultPitch;
        private float _distance = (float)CameraRules.DefaultDistance;
        private float _shownDistance;
        private Vector3 _target;
        private bool _placed;
        private bool _dragging;
        private bool _unsaved;
        private float _savedAt;

        // Essai réaliste 7 : choc des coups (0 à 1), ajouté à la pose sans s'y accumuler.
        private double _shock;

        // V3.27.0 : poussée dans le sens d'un coup et champ qui se resserre.
        private readonly CameraKick _kick = new CameraKick();
        private bool _tightened;

        public Camera Camera => _camera;

        private bool _covered;
        private int _maskBeforeCover = -1;

        /// <summary>V3.01 : sous un écran opaque (titre), la caméra ne dessine plus le monde ; elle efface seulement l'écran
        /// (pas de « No cameras rendering » dans l'éditeur, pas d'image d'avant dans le jeu construit). Rendue telle quelle ensuite.</summary>
        public void Cover(bool covered)
        {
            if (covered == _covered) return;
            _covered = covered;
            if (covered)
            {
                _maskBeforeCover = _camera.cullingMask;
                _camera.cullingMask = 0;
            }
            else _camera.cullingMask = _maskBeforeCover;
        }

        /// <summary>
        /// Orientation horizontale de la vue : les déplacements au clavier lui sont relatifs. V3.16 : celle montrée (l'orientation du joueur
        /// plus l'écart autour d'un mur), pour que « avancer » aille toujours vers le haut de l'écran.
        /// </summary>
        public float Yaw => _placed ? _viewYaw : _yaw;

        /// <summary>
        /// Vue derrière le personnage (0 à 1 ; <see cref="CameraRules.Behind"/>) : au-delà de la moitié, reculer marche à reculons, comme dans
        /// World of Warcraft ; vue de haut, le personnage se tourne vers sa marche.
        /// </summary>
        public float Setting => (float)CameraRules.Behind(_pitch);

        /// <summary>Réglage : la souris tourne la vue seulement en tenant le clic gauche (World of Warcraft) ; sinon sans clic.</summary>
        public bool ClickLook { get; private set; }

        /// <summary>Réglage : souris vers le haut, la vue descend (inversé).</summary>
        public bool InvertY { get; private set; }

        /// <summary>Réglage : sensibilité de la souris (0,5 à 2).</summary>
        public float Sensitivity { get; private set; } = 1f;

        /// <summary>
        /// Intérieurs : la caméra reste dans la pièce. Relecture : la distance choisie dehors est gardée à part ; dans une pièce, une
        /// distance propre, bornée, part de la plus petite des deux.
        /// </summary>
        public bool Indoors
        {
            get => _indoors;
            set
            {
                if (value && !_indoors) _indoorDistance = (float)CameraRules.Zoom(_distance, 0, true);
                _indoors = value;
            }
        }

        private bool _indoors;
        private float _indoorDistance = (float)CameraRules.IndoorMaxDistance;

        /// <summary>Distance demandée là où l'on est (dehors ou dans une pièce).</summary>
        private float Wanted => _portrait ? PortraitDistance : _room != null ? _roomDistance : _indoors ? _indoorDistance : _distance;

        /// <summary>
        /// V3.28.0 : le vide du dessous affiché (<see cref="DungeonRoom"/>), null ailleurs. La caméra n'en sort jamais : bras raccourci par les murs et la
        /// voûte, sans à-coup. Elle y a sa distance propre, courte ; celles du dehors et des pièces ne changent pas.
        /// </summary>
        public DungeonRoom Room
        {
            get => _room;
            set
            {
                if (value != null && _room == null) _roomDistance = (float)CameraRules.DungeonDistance;
                _room = value;
            }
        }

        private DungeonRoom _room;
        private float _roomDistance = (float)CameraRules.DungeonDistance;

        /// <summary>
        /// V2.90 (essai joué du 1er décembre 2026, défaut 5 : dans le créateur, le personnage n'était pas visible, caméra derrière lui) :
        /// pendant le créateur, la caméra se place devant le héros, près, à hauteur de visage ; elle reprend ensuite son angle et sa
        /// distance d'avant.
        /// </summary>
        public void Portrait(bool on, float heroYaw)
        {
            if (on == _portrait) return;
            if (on)
            {
                _savedYaw = _yaw;
                _savedPitch = _pitch;
                _yaw = heroYaw + 180f;
                _pitch = PortraitPitch;
            }
            else
            {
                _yaw = _savedYaw;
                _pitch = _savedPitch;
            }
            _portrait = on;
        }

        private const float PortraitDistance = 3.2f, PortraitPitch = 6f;

        /// <summary>V2.96 (défaut 19) : montée de la vue au-dessus du héros (degrés, adoucie) et distance libre à une inclinaison donnée.</summary>
        private float _raise;
        private System.Func<double, double> _clearAt;

        private double ClearAt(double pitch)
        {
            // V2.96 (relecture indépendante de la PR #312) : la même inclinaison dans la même image (celle du joueur, essayée d'abord par
            // RaisedPitch, puis gardée sans montée) n'est pas recalculée ; Follow oublie le résultat à chaque image. V3.16 : à l'orientation
            // de la vue (celle du joueur plus l'écart autour d'un mur).
            if (pitch == _clearPitch && _viewYaw == _clearYaw) return _clearAtPitch;
            _clearAtPitch = ClearAlong(_viewYaw, pitch);
            _clearPitch = pitch;
            _clearYaw = _viewYaw;
            return _clearAtPitch;
        }

        /// <summary>V3.16 : distance libre à l'orientation <paramref name="yaw"/> et à l'inclinaison du joueur (essais de l'écart autour d'un mur).</summary>
        private double ClearAtYaw(double yaw) => ClearAlong(yaw, _pitch);

        /// <summary>Distance libre derrière le point visé dans la direction (orientation, inclinaison) : le seul appel à CameraRules.ClearDistance.</summary>
        private double ClearAlong(double yaw, double pitch)
        {
            (double x, double y, double z) = CameraRules.Offset(yaw, pitch, 1.0);
            double clear = CameraRules.ClearDistance((_target.x, _target.y, _target.z), (x, y, z), Blockers);
            // V3.28.0 : le vide de la salle, cherché un peu plus loin que la distance voulue (au-delà, rien ne change à l'écran).
            return _room == null || clear <= 0 ? clear : System.Math.Min(clear, _room.Clear((_target.x, _target.y, _target.z), (x, y, z), System.Math.Min(clear, Mathf.Max(Wanted, _shownDistance) + 1f)));
        }

        /// <summary>
        /// V3.16 (défaut 8 de l'essai complet du 10 décembre 2026) : écart d'orientation de la vue (degrés, adouci) quand un mur derrière le
        /// héros la colle à lui et que la montée ne suffit pas (<see cref="CameraRules.SwingYaw"/>) ; orientation montrée.
        /// </summary>
        private float _swing;
        private float _viewYaw;
        private float _clearYaw = float.NaN;
        private System.Func<double, double> _clearAtYaw;

        private double _clearPitch = double.NaN, _clearAtPitch;
        private float _held = float.MaxValue;

        /// <summary>
        /// V2.99 (défauts 12 et 13 de l'essai du 3 décembre 2026) : distance (m) de la caméra au point visé à la dernière image, murs, relief et
        /// sol compris ; tout près (<see cref="CameraRules.BodyShown"/>), le corps du héros ne se dessine plus.
        /// </summary>
        public float ShownDistance => _held;
        private bool _portrait;
        private float _savedYaw, _savedPitch;

        /// <summary>Clic gauche maintenu en cours (réglage « clic maintenu ») : le jeu cache alors le curseur, comme World of Warcraft.</summary>
        public bool Dragging => _dragging;

        /// <summary>
        /// Relecture : un écran, un menu (même dessiné en IMGUI) ou les commandes tactiles sont ouverts ; un clic gauche n'y commence pas
        /// de rotation. Revue Codex de la PR #68 : un écran qui s'ouvre **annule** aussi la rotation en cours, sans attendre
        /// <see cref="Follow"/> (qui n'est plus appelé tant que l'écran d'entraînement est ouvert) : le curseur revient pour l'écran.
        /// </summary>
        public bool Blocked
        {
            get => _blocked;
            set
            {
                _blocked = value;
                if (value) _dragging = false;
            }
        }

        private bool _blocked;

        /// <summary>
        /// Sous-lot V2.12.6 (essai du 9 novembre 2026 : la caméra entrait dans les maisons du bourg) : boîtes des bâtiments de l'espace
        /// affiché (null : aucune) ; la caméra se rapproche quand l'une d'elles s'interpose (<see cref="CameraRules.ClearDistance"/>).
        /// </summary>
        public System.Collections.Generic.IReadOnlyList<CameraBox> Blockers { get; set; }

        private float _clear = (float)CameraRules.MaxDistance;

        /// <summary>Sous-lot V2.24 : distance libre affichée contre le relief (<see cref="CameraRules.SettleTerrain"/>).</summary>
        private float _terrainClear = (float)CameraRules.MaxDistance;

        /// <summary>Sous-lot V2.24 : hauteur du sol affiché, délégué créé une fois (pas d'allocation par image).</summary>
        private static readonly System.Func<double, double, double> StandHeight = (x, z) => StyleWorld.StandHeight((float)x, (float)z);

        private CameraRig(Camera camera)
        {
            _camera = camera;
            _distance = (float)CameraRules.Zoom(PlayerPrefs.GetFloat(DistanceKey, (float)CameraRules.DefaultDistance), 0, false);
            _pitch = (float)CameraRules.Tilt(PlayerPrefs.GetFloat(PitchKey, (float)CameraRules.DefaultPitch), 0, 1, false);
            ClickLook = PlayerPrefs.GetInt(ClickKey, 0) == 1;
            InvertY = PlayerPrefs.GetInt(InvertKey, 0) == 1;
            Sensitivity = (float)CameraRules.Sensitivity(PlayerPrefs.GetFloat(SensitivityKey, 1f));
            _shownDistance = _distance;
        }

        /// <summary>Reprend la caméra principale de la scène, ou en crée une.</summary>
        public static CameraRig Create()
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                var go = new GameObject("Caméra");
                go.tag = "MainCamera";
                camera = go.AddComponent<Camera>();
            }
            camera.fieldOfView = GameFov;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 250f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.09f, 0.1f, 0.13f);
            return new CameraRig(camera);
        }

        /// <summary>C : remet la vue derrière le personnage, à l'inclinaison de départ (la distance est gardée).</summary>
        public void Toggle(float playerYaw)
        {
            _yaw = playerYaw;
            _pitch = (float)CameraRules.DefaultPitch;
            Save();
        }

        /// <summary>
        /// V3.23.11 : tourne la vue derrière le personnage qui regarde vers <paramref name="playerYaw"/> (degrés), sans rien garder dans les
        /// réglages (inclinaison et distance inchangées) : reprise à la place exacte d'une sauvegarde d'essai.
        /// </summary>
        public void FaceYaw(float playerYaw)
        {
            _yaw = playerYaw;
        }

        /// <summary>Réglages (pause) : souris libre ou clic maintenu.</summary>
        public void SetClickLook(bool click)
        {
            ClickLook = click;
            _dragging = false;
            Save();
        }

        /// <summary>Réglages (pause) : haut-bas inversé.</summary>
        public void SetInvertY(bool invert)
        {
            InvertY = invert;
            Save();
        }

        /// <summary>Réglages (pause) : sensibilité de la souris, bornée.</summary>
        public void SetSensitivity(float sensitivity)
        {
            Sensitivity = (float)CameraRules.Sensitivity(sensitivity);
            Save();
        }

        /// <summary>
        /// V2.95 (essai joué du 2 décembre 2026, défaut 5 : « caméra très loin et très haut après la création ») : une nouvelle partie part
        /// de la distance et de l'inclinaison par défaut (la distance gardée d'une partie précédente, ou d'un essai, pouvait être de 20 m).
        /// Les autres réglages (clic, inversion, sensibilité) restent.
        /// </summary>
        public void ResetView()
        {
            _distance = (float)CameraRules.DefaultDistance;
            _shownDistance = _distance;
            _pitch = (float)CameraRules.DefaultPitch;
            Save();
        }

        /// <summary>
        /// V3.28.2 (tournées de photos et de mesures) : la vue du jeu telle qu'une partie commence, tournée vers <paramref name="yaw"/> (degrés) : inclinaison et distance
        /// de départ, sans lire la souris ni les touches ; null : rend la vue du joueur. Les réglages gardés ne changent pas.
        /// </summary>
        internal void Steady(float? yaw)
        {
            if (!_steady && yaw.HasValue)
            {
                _steadyYaw = _yaw;
                _steadyPitch = _pitch;
                _steadyDistance = _distance;
                _steadyRoom = _roomDistance;
                _steadyIndoor = _indoorDistance;
            }
            else if (_steady && !yaw.HasValue)
            {
                _yaw = _steadyYaw;
                _pitch = _steadyPitch;
                _distance = _steadyDistance;
                _roomDistance = _steadyRoom;
                _indoorDistance = _steadyIndoor;
            }
            _steady = yaw.HasValue;
            if (!yaw.HasValue) return;
            _yaw = (float)CameraRules.Wrap(yaw.Value);
            _pitch = (float)CameraRules.DefaultPitch;
            _distance = (float)CameraRules.DefaultDistance;
            _roomDistance = (float)CameraRules.DungeonDistance;
            _indoorDistance = (float)CameraRules.IndoorMaxDistance;   // la chapelle n'a pas de pièce de donjon : elle prend celle-ci
            _placed = false;
        }

        private bool _steady;
        private float _steadyYaw, _steadyPitch, _steadyDistance, _steadyRoom, _steadyIndoor;

        /// <summary>
        /// V3.10 (chantier des performances) : la vue est reposée tout de suite sur le personnage au prochain <see cref="Follow"/> (point visé
        /// et distance pris tels quels, sans glisser depuis l'ancienne place) : la répétition des premières images d'une zone, sous l'écran
        /// titre ou l'écran de chargement, dessine le monde depuis la vue d'arrivée.
        /// </summary>
        public void Place() => _placed = false;

        private void Save()
        {
            PlayerPrefs.SetFloat(DistanceKey, _distance);
            PlayerPrefs.SetFloat(PitchKey, _portrait ? _savedPitch : _pitch);   // V2.90 : jamais l'angle du portrait
            if (_steady)   // V3.28.2 : ni la vue d'une tournée
            {
                PlayerPrefs.SetFloat(DistanceKey, _steadyDistance);
                PlayerPrefs.SetFloat(PitchKey, _steadyPitch);
            }
            PlayerPrefs.SetInt(ClickKey, ClickLook ? 1 : 0);
            PlayerPrefs.SetInt(InvertKey, InvertY ? 1 : 0);
            PlayerPrefs.SetFloat(SensitivityKey, Sensitivity);
            PlayerPrefs.Save();
            _unsaved = false;
            _savedAt = Time.time;
        }

        /// <summary>
        /// Sous-lot 11.8 : rotation (degrés) et rapprochement demandés au doigt (glisser, pincer ; <paramref name="settingDelta"/> positif :
        /// plus près). Les réglages sont gardés au plus deux fois par seconde.
        /// </summary>
        public void Nudge(float yawDegrees, float settingDelta, float pitchDegrees = 0f)
        {
            if (yawDegrees != 0f || pitchDegrees != 0f) _turnedAt = Time.frameCount;
            if (_portrait) return;   // V2.90 (relecture indépendante de la PR #304) : la pose du créateur ne change pas les réglages
            if (yawDegrees != 0f) _yaw = (float)CameraRules.Wrap(_yaw + yawDegrees);
            // Relecture : le doigt qui glisse vers le haut ou le bas incline aussi la vue (vue haute ou derrière le personnage).
            if (pitchDegrees != 0f)
            {
                _pitch = (float)CameraRules.Incline(_pitch, pitchDegrees);
                _unsaved = true;
            }
            if (settingDelta == 0f) return;
            Zoom(CameraRules.Pinch(Wanted, settingDelta, _indoors));
        }

        private int _turnedAt = -1;

        /// <summary>V3.25.5 : le joueur a tourné ou incliné la vue lui-même à cette image (doigt, touches ou souris), si peu que ce soit.</summary>
        public bool PlayerTurned => _turnedAt == Time.frameCount;

        private const float GameFov = 50f;
        private Vector3 _filmAt;
        private Quaternion _filmTurn = Quaternion.identity;
        private float _filmFov = GameFov, _filmWeight;

        /// <summary>
        /// V3.25.7 : la caméra d'une mise en scène (plans de la cérémonie, <see cref="WeddingFilm"/>), mêlée à celle du joueur selon <paramref name="weight"/>
        /// (0 : la sienne). La vue du joueur continue de vivre dessous : à la fin, on la retrouve telle quelle.
        /// </summary>
        public void Film(Vector3 at, Quaternion turn, float fov, float weight)
        {
            _filmAt = at;
            _filmTurn = turn;
            _filmFov = fov;
            _filmWeight = Mathf.Clamp01(weight);
        }

        public void EndFilm() => _filmWeight = 0f;

        private bool _filmed;

        /// <summary>Une mise en scène tient la caméra, en tout ou en partie.</summary>
        public bool Filming => _filmWeight > 0.001f;

        /// <summary>Où est la caméra du joueur, même pendant une mise en scène : ce qui la gêne, elle, s'efface ; pas les gens du plan.</summary>
        public Vector3 Eye { get; private set; }

        /// <summary>Nouvelle distance, là où l'on est : celle de dehors est gardée d'une partie à l'autre.</summary>
        private void Zoom(double distance)
        {
            if (_room != null) _roomDistance = Mathf.Min((float)distance, (float)CameraRules.IndoorMaxDistance);   // V3.28.0 : bornée comme dans une pièce
            else if (_indoors) _indoorDistance = (float)distance;
            else _distance = (float)distance;
            _unsaved = true;
        }

        /// <summary>
        /// Suit le joueur. <paramref name="freeLook"/> : la souris tourne la vue sans clic (curseur caché ; voir <c>PointerInput.FreeLook</c>).
        /// Sinon, avec le réglage « clic maintenu », le clic gauche tenu hors de l'interface la tourne ; le bouton du milieu aussi. Aucune
        /// rotation automatique : <paramref name="playerYaw"/> et <paramref name="playerMoving"/> ne servent plus qu'à garder la signature.
        /// </summary>
        public void Follow(Vector3 player, float playerYaw, bool playerMoving, float deltaTime, bool freeLook = false, bool readInput = true)
        {
            // V3.10 (relecture indépendante de la PR #335) : la répétition des premières images, sous l'écran titre ou de chargement, pose
            // la vue sans lire ni touches, ni souris, ni molette (readInput faux).
            if (readInput) ReadInput(freeLook, deltaTime);

            // Le point visé suit le joueur en douceur ; l'orientation et l'inclinaison répondent tout de suite à la souris (plus de retard
            // sur la rotation), la distance glisse vers celle demandée.
            // Relecture : <paramref name="player"/> est le milieu du corps affiché (les pieds plus 1 m, comme ArenaView.Feet) ; la hauteur
            // visée se compte depuis les pieds (la tête de près, la poitrine de loin).
            Vector3 aim = player - Vector3.up + Vector3.up * (float)CameraRules.TargetHeight(_shownDistance);
            if (!_placed)
            {
                _target = aim;
                _shownDistance = Wanted;
                _placed = true;
                _terrainClear = float.NaN;   // V2.24 : à la pose, la distance libre contre le relief est prise telle quelle
            }
            _target = Vector3.Lerp(_target, aim, 1f - Mathf.Exp(-14f * deltaTime));
            _shownDistance = Mathf.Lerp(_shownDistance, Wanted, 1f - Mathf.Exp(-10f * deltaTime));
            float held = (float)CameraRules.GroundSafeDistance(_shownDistance, _pitch, _target.y);
            // Sous-lot V2.12.6 : devant le premier mur d'un bâtiment entre le personnage et la caméra (un rayon par image, sans physique :
            // les décors n'ont plus de collisions), rapprochée tout de suite, revenue en douceur ; plus près du point visé, elle reste
            // au-dessus du sol.
            // V2.96 (essai joué du 2 décembre 2026, défaut 19) : un mur trop près derrière le héros fait monter la vue au-dessus de lui
            // (CameraRules.RaisedPitch), en douceur ; elle redescend à l'inclinaison du joueur une fois le mur passé.
            _clearPitch = double.NaN;   // nouvelle image : point visé et orientation ont pu changer
            // V3.16 : la montée et l'écart s'essaient depuis l'orientation du joueur.
            _viewYaw = _yaw;
            double raised = Blockers == null || _portrait ? _pitch : CameraRules.RaisedPitch(_pitch, held, _clearAt ?? (_clearAt = ClearAt));
            _raise = Mathf.Lerp(_raise, (float)(raised - _pitch), 1f - Mathf.Exp(-6f * deltaTime));
            float pitch = Mathf.Min(_pitch + _raise, (float)CameraRules.MaxPitch);
            // V3.16 (défaut 8 de l'essai complet du 10 décembre 2026) : sans montée possible, la vue tourne autour du héros vers un côté libre
            // (au plus 60°), en douceur ; elle revient à l'orientation du joueur une fois le mur passé.
            double swing = Blockers == null || _portrait || raised != _pitch ? 0.0 : CameraRules.SwingYaw(_yaw, held, _clearAtYaw ?? (_clearAtYaw = ClearAtYaw));
            _swing = Mathf.Lerp(_swing, (float)swing, 1f - Mathf.Exp(-4f * deltaTime));
            _viewYaw = (float)CameraRules.Wrap(_yaw + _swing);
            (double dx, double dy, double dz) = CameraRules.Offset(_viewYaw, pitch, 1.0);
            double clear = ClearAt(pitch);   // un seul endroit qui appelle CameraRules.ClearDistance dans la caméra (ClearAt)
            _clear = (float)CameraRules.SettleClear(_clear, clear, deltaTime);
            held = Mathf.Min(held, _clear);
            // Sous-lot V2.24 (revue Codex de la PR #144) : avec le relief affiché (collines au bord des Vallons), la caméra se rapproche
            // quand le sol passe entre elle et le personnage (CameraRules.TerrainClearDistance), vite mais sans saut, puis revient en
            // douceur ; sa hauteur reste au-dessus du sol sous elle. Un délégué gardé, aucune allocation par image.
            if (StyleWorld.HasRelief)
            {
                double ground = CameraRules.TerrainClearDistance((_target.x, _target.y, _target.z), (dx, dy, dz), StandHeight, _shownDistance);
                _terrainClear = (float)CameraRules.SettleTerrain(_terrainClear, ground, deltaTime);
                held = Mathf.Min(held, _terrainClear);
            }
            else _terrainClear = (float)CameraRules.MaxDistance;
            _held = held;   // V2.99 : distance montrée (le corps du héros s'efface tout près)
            (double ox, double oy, double oz) = CameraRules.Offset(_viewYaw, pitch, held);
            Vector3 position = _target + new Vector3((float)ox, (float)oy, (float)oz);
            if (StyleWorld.HasRelief)
                position.y = (float)CameraRules.AboveGround(position.y, StyleWorld.StandHeight(position.x, position.z));
            Quaternion rotation = Quaternion.Euler(pitch, _viewYaw, 0f);
            // Essai réaliste 7 : le tremblement s'ajoute à la pose, sans s'y accumuler (GameFeel, testé dans le cœur).
            _shock = GameFeel.Settle(_shock, deltaTime);
            (double right, double up, double roll) = GameFeel.Offset(_shock, Time.time);
            Transform t = _camera.transform;
            _kick.Advance(deltaTime);
            (double kickX, double kickZ) = _kick.Offset();
            Eye = position + rotation * new Vector3((float)right, (float)up, 0f) + new Vector3((float)kickX, 0f, (float)kickZ);
            Quaternion own = rotation * Quaternion.Euler(0f, 0f, (float)roll);
            bool film = Filming;
            t.position = film ? Vector3.Lerp(Eye, _filmAt, _filmWeight) : Eye;
            t.rotation = film ? Quaternion.Slerp(own, _filmTurn, _filmWeight) : own;
            float fov = GameFov - (float)_kick.Fov();
            if (film || _filmed || _tightened || fov != GameFov) _camera.fieldOfView = Mathf.Lerp(fov, _filmFov, film ? _filmWeight : 0f);
            _filmed = film;
            _tightened = fov != GameFov;
        }

        /// <summary>V3.10 : ce que <see cref="Follow"/> lit du joueur (molette, touches de rotation, glisser, souris), à part.</summary>
        private void ReadInput(bool freeLook, float deltaTime)
        {
            if (_steady) return;   // V3.28.2 : vue tenue par une tournée
            // V2.90 : la molette ne touche pas la distance pendant le portrait. V2.99 (relecture indépendante de la PR #316) : ni quand un écran
            // est ouvert (la molette y fait autre chose : le zoom de la grande carte, une liste).
            float scroll = _portrait || _blocked ? 0f : Input.mouseScrollDelta.y;
            if (scroll != 0f) Zoom(CameraRules.Zoom(Wanted, scroll, _indoors));
            // Par position : A / E en AZERTY, Q / E en QWERTY (voir Keys) ; tenues, elles tournent en douceur.
            float turn = (float)CameraRules.TurnSpeed * deltaTime, before = _yaw, leaning = _pitch;
            if (!_portrait && Input.GetKey(Keys.TurnLeft)) _yaw -= turn;
            if (!_portrait && Input.GetKey(Keys.TurnRight)) _yaw += turn;
            // Clic gauche maintenu (réglage) : seulement s'il commence hors de l'interface (boutons, carte, écrans).
            if (!ClickLook || freeLook) _dragging = false;
            else if (Input.GetMouseButtonDown(0)) _dragging = Input.touchCount == 0 && !Blocked && !OverInterface();
            else if (!Input.GetMouseButton(0)) _dragging = false;
            // Même cause que la garde (essai du 12.9) : un bouton du milieu simulé par des doigts ne tourne pas la caméra.
            bool look = !_portrait && (freeLook || _dragging || PointerInput.MouseLook(Input.touchCount, Input.GetMouseButton(2)));
            if (look)
            {
                _yaw += Input.GetAxis("Mouse X") * 3f * Sensitivity;
                float tilt = Input.GetAxis("Mouse Y");
                if (tilt != 0f)
                {
                    _pitch = (float)CameraRules.Tilt(_pitch, tilt, Sensitivity, InvertY);
                    _unsaved = true;
                }
            }
            if (_yaw != before || _pitch != leaning) _turnedAt = Time.frameCount;   // V3.25.5
            _yaw = (float)CameraRules.Wrap(_yaw);
            if (_unsaved && Time.time - _savedAt >= 0.5f) Save();
        }

        /// <summary>Le pointeur est-il sur un élément de l'interface (uGUI) ?</summary>
        private static bool OverInterface() =>
            UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();

        /// <summary>
        /// Essai réaliste 7 (demande de Damien du 28 octobre 2026 : une caméra qui réagit aux coups) : ajoute un choc (0 à 1) ; la caméra
        /// tremble un instant, d'autant plus que le choc est fort, puis se calme toute seule.
        /// </summary>
        /// <remarks>V3.27.0 : selon le réglage « Force des impacts » (aucune : la caméra ne tremble plus du tout, scènes comprises).</remarks>
        public void Shake(double shock) => _shock = GameFeel.Add(_shock, shock * ImpactRules.Scale(ImpactSetting.Strength));

        /// <summary>
        /// V3.27.0 : pousse la vue de <paramref name="metres"/> dans la direction du coup (au sol), puis la ramène ; <paramref name="degrees"/> :
        /// resserrement bref du champ. Les forces reçues tiennent déjà compte du réglage du joueur.
        /// </summary>
        public void Kick(Vector3 direction, double metres, double seconds, double degrees)
        {
            _kick.Push(direction.x, direction.z, metres, seconds);
            _kick.Tighten(degrees);
        }

        /// <summary>Texte de l'aide : la distance de la caméra et la façon de la tourner.</summary>
        public string Describe() =>
            "caméra à " + Mathf.RoundToInt(Wanted) + " m · " + (ClickLook ? "clic gauche pour tourner" : "souris libre");
    }
}
