using System.Collections.Generic;
using System.Linq;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Essai de style : un combattant habillé d'un modèle des packs. Le corps simple reste (place, rotation, cible, barres) mais n'est plus
    /// dessiné ; le modèle, enfant du corps, joue l'animation qui suit l'allure affichée (attente, marche, course), l'attaque quand on la
    /// lui demande, la mort à la fin. Rien ne revient vers le moteur : l'aspect ne change aucun combat.
    /// </summary>
    public sealed class StyleBody
    {
        // Sous-lot V2.9.2 : les animations passent par un lecteur : le composant Animation (« Legacy ») des modèles des packs et de Mixamo,
        // ou le graphe Humanoid des corps humains (HumanMotion).
        private readonly IClipPlayer _animation;
        private readonly HumanOutfit? _outfit;
        private readonly Transform _look;
        private readonly List<string> _clips = new List<string>();

        /// <summary>
        /// Relecture de l'essai 7 : animation choisie pour chaque demande (mouvement, préférence, variante), retenue : la liste des animations
        /// ne change plus après la construction, et le choix (expressions régulières) coûtait à chaque image et pour chaque corps.
        /// </summary>
        private readonly Dictionary<(StyleMotion, string, int), string> _picked = new Dictionary<(StyleMotion, string, int), string>();
        private bool _fallen;
        private float _fallAge, _tempo = 1f;
        private Quaternion _fallBase;
        private string _playing;

        /// <summary>Sous-lot V2.15 (relecture de la PR #133) : le clip joué est-il une marche ? Calculé quand il change, lu par <see cref="Pace"/>.</summary>
        private bool _playingIsWalk;

        /// <summary>
        /// V2.87 (essai joué du 1er décembre 2026, défaut 9 : à la mort, le héros devenait sombre avec une tache blanche à la place de la
        /// tête) : chaque couleur teinte d'un matériau copié (toutes ses propriétés de couleur connues : un shader de cheveux peut lire
        /// « _Color » alors qu'il a aussi « _BaseColor ») et chaque lueur, avec leur valeur d'origine.
        /// </summary>
        private readonly List<(Material Material, int Property, Color Original)> _shades = new List<(Material, int, Color)>();
        private readonly List<(Material Material, Color Original)> _lights = new List<(Material, Color)>();
        private bool _tinted;
        private Vector3 _last;
        private bool _started;
        private float _speed;

        /// <summary>V2.92 : le corps recule (il avance à l'opposé de là où il regarde) ; son pas se joue à rebours.</summary>
        private bool _backward;

        /// <summary>V2.92 : en deçà de ce cosinus entre le déplacement et le regard (environ 107°), le corps recule.</summary>
        private const float BackwardDot = -0.3f;

        /// <summary>V2.92 (relecture indépendante de la PR #307) : vitesse (m/s) et durée (s) d'un vrai recul ; temps passé à reculer et à l'arrêt.</summary>
        private const float BackwardMinSpeed = 0.3f, BackwardDelay = 0.25f;
        private float _againstFor, _stillFor;

        // Sous-lot V2.9 : une bête (loup, sanglier, cerf, biche, lièvre) règle la cadence de sa marche et de son galop sur sa vitesse ; un
        // modèle sans squelette (le sanglier de Hanabi_Map) est animé par le code (BeastCalls.StaticGait).
        private bool _beast;
        private StyleMotion _playingMotion;
        private bool _procedural;
        private Vector3 _basePosition;
        private Quaternion _baseRotation;
        private float _metersToLocal;
        private float _clock;
        private float _overlayUntil;
        private StyleMotion _overlayMotion;
        private bool _overlaid;

        // Sous-lot V2.15 (démarche réaliste) : allure, virages, attentes, regard.
        private uint _seed;
        private bool _moving;
        private float _still;
        private float _turnHold;
        private LocomotionGait _gait;
        private float _yawLast;
        private bool _yawKnown;
        private float _yawRate;
        private float _lean;
        private readonly Quaternion _leanBase;
        private bool _gaitsKnown;
        private string _walkClip, _trotClip, _gallopClip;
        private double _walkNatural, _trotNatural, _gallopNatural;
        private List<string> _idles;
        private int _idleVariant;
        private float _idleUntil = -1f;
        private float _life;
        private HeadTurn _head;

        // Essai réaliste 7 : geste en cours (attaque, sort, coup reçu) et sa fin.
        private float _actionUntil;
        private StyleMotion _actionMotion;
        private string _actionClip;

        /// <summary>Essai réaliste 7 : hauteur du modèle (mètres), pour placer les effets à hauteur de poitrine.</summary>
        public float Height { get; }

        internal StyleBody(Transform look, Animation animation, float height)
            : this(look, animation != null ? new LegacyClips(animation) : null, height, null)
        {
        }

        /// <summary>Sous-lot V2.9.2 : un corps animé par <paramref name="player"/> ; <paramref name="outfit"/> : la tenue d'un corps humain (son travail).</summary>
        internal StyleBody(Transform look, IClipPlayer player, float height, HumanOutfit? outfit)
        {
            _look = look;
            _animation = player;
            _outfit = outfit;
            Height = height;
            _leanBase = look != null ? look.localRotation : Quaternion.identity;
            // Relecture de la PR #117 : les matériaux ne sont copiés qu'à la première teinte (mort, étourdi), et ces copies sont détruites
            // avec le corps (MaterialCopies) : les corps humains gardent leurs matériaux partagés (instanciation, mémoire).
            if (player == null) return;
            foreach (string name in player.Names)
            {
                _clips.Add(name);
                player.SetLoop(name, StyleRules.Loops(name));
            }
        }

        /// <summary>
        /// Sous-lot V2.9 : une bête (<see cref="StyleRules.IsBeast"/>) ; sans animation, elle est animée par le code autour de sa place
        /// (<paramref name="basePosition"/>, <paramref name="baseRotation"/> : celles du modèle dans son corps ; <paramref name="metersToLocal"/> :
        /// un mètre dans les unités du corps).
        /// </summary>
        internal void Beast(Vector3 basePosition, Quaternion baseRotation, float metersToLocal)
        {
            _beast = true;
            _procedural = _animation == null || _clips.Count == 0;
            _basePosition = basePosition;
            _baseRotation = baseRotation;
            _metersToLocal = metersToLocal;
        }

        /// <summary>
        /// Essai réaliste 8 : un villageois joue en boucle l'animation de son activité (<see cref="TownModels.VillagerClip"/>), commencée à
        /// un moment propre à chacun (deux bavards ne bougent pas ensemble). Rend son nom, ou null s'il n'a pas d'animation.
        /// </summary>
        public string Loop(VillagerActivity activity, int variant)
        {
            if (_animation == null) return null;
            // Sous-lot V2.9.2 : un corps humain qui « cueille » fait le travail de son métier (la forge frappe, les paysans récoltent).
            string clip = (activity == VillagerActivity.Gather && _outfit is HumanOutfit outfit ? HumanLooks.WorkClip(_clips, outfit, variant) : null)
                ?? TownModels.VillagerClip(_clips, activity, variant);
            if (_calm) clip = RestPose.Settle(_clips, clip, (uint)Mathf.Abs(variant));   // V3.25.7
            if (clip == null) return null;
            if (clip == _playing) return clip;
            if (_animation.Has(clip))
            {
                _animation.SetLoop(clip, true);
                _animation.SetTime(clip, _animation.Length(clip) * (Mathf.Abs(variant) % 10) / 10f);
            }
            _animation.CrossFade(clip, 0.25f);
            _playing = clip;
            _playingIsWalk = StyleRules.Key(clip).Contains("walk");   // V2.15 : une fois par changement de clip, pas à chaque image
            return clip;
        }

        /// <summary>
        /// Revue Codex de la PR #55 : même signal que le corps simple : assombri mort, clignotant jaune étourdi (chaque image tant que
        /// l'étourdissement dure), sinon les couleurs d'origine du modèle (rendues une fois au retour).
        /// </summary>
        public void Tint(bool dead, bool stunned)
        {
            if (!dead && !stunned && !_tinted) return;
            if (!_copied) CopyMaterials();
            // V2.87 : toutes les couleurs du matériau, transparence gardée (Shade : des mèches devenues opaques montraient leur fond
            // clair) ; la lueur est éteinte avec le mort (une peau ou des yeux qui brillent restaient clairs), gardée pour l'étourdi.
            foreach ((Material m, int property, Color original) in _shades)
                if (m != null) m.SetColor(property, ArenaView.Shade(original, dead, stunned));
            foreach ((Material m, Color original) in _lights)
                if (m != null) m.SetColor(EmissionId, dead ? ArenaView.Shade(original, true, false) : original);
            _tinted = dead || stunned;
        }

        private bool _copied;

        /// <summary>Copies propres à ce corps de ses matériaux, et leur couleur d'origine (pour la teinte) ; détruites avec lui.</summary>
        private void CopyMaterials()
        {
            _copied = true;
            if (_look == null) return;
            MaterialCopies owner = _look.gameObject.GetComponent<MaterialCopies>();
            if (owner == null) owner = _look.gameObject.AddComponent<MaterialCopies>();   // pas « ?? » : le null de Unity n'est pas celui de C#
            foreach (Renderer r in _look.GetComponentsInChildren<Renderer>())
                foreach (Material m in r.materials)
                {
                    owner.Copies.Add(m);
                    for (int p = 0; p < ColorProperties.Length; p++)
                        if (m.HasProperty(ColorProperties[p])) _shades.Add((m, ColorIds[p], m.GetColor(ColorProperties[p])));
                    if (m.HasProperty("_EmissionColor") && m.IsKeywordEnabled("_EMISSION")) _lights.Add((m, m.GetColor("_EmissionColor")));
                }
        }

        /// <summary>V2.87 : propriétés de couleur teintes (URP, ancien rendu, noms de packs) et leurs identifiants (posées à chaque image).</summary>
        private static readonly string[] ColorProperties = { "_BaseColor", "_Color", "_MainColor", "_TintColor" };
        private static readonly int[] ColorIds = System.Array.ConvertAll(ColorProperties, Shader.PropertyToID);
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        /// <summary>
        /// Demande l'animation d'attaque pendant un court instant (compétence lancée par le joueur) : la durée de l'animation, entre 0,6 et
        /// 1,2 seconde (essai réaliste : le coup d'épée de Mixamo dure 1,5 seconde, on n'en garde que le geste).
        /// </summary>
        public void Strike() => Act(StyleMotion.Attack, null, 0, 0.6f, 1.2f, true);

        /// <summary>V3.27.0 : le modèle, enfant du corps ; <see cref="HitReactions"/> le penche et le recule sans toucher au corps.</summary>
        internal Transform Look => _look;

        /// <summary>V3.27.0 : allure de l'animation (micro-pause d'un coup, puis rattrapage) ; 1 : normale.</summary>
        internal void Tempo(float tempo)
        {
            _tempo = tempo;
            if (_animation != null) _animation.SetTempo(tempo);
        }

        /// <summary>V3.27.0 : sans animation de mort, il se couche sur le flanc par le code, de ce côté (1 ou -1 : celui où le dernier coup le pousse).</summary>
        internal bool FallsByCode => _animation == null || Pick(StyleMotion.Death) == null;

        internal float FallSide { get; set; } = 1f;

        /// <summary>
        /// Essai réaliste 7 (demande de Damien du 28 octobre 2026 : « coups variés ») : le geste de la compétence
        /// <paramref name="skillId"/> (<see cref="StyleRules.SkillAnimation"/>) : chaque frappe a le sien, l'ultime et les soutiens sont des
        /// sorts. Entre 0,6 et 1,4 seconde.
        /// </summary>
        public void Strike(string skillId, bool ultimate)
        {
            (StyleMotion motion, string prefer, int variant) = StyleRules.SkillAnimation(skillId ?? "", ultimate);
            Act(motion, prefer, variant, 0.6f, 1.4f, motion == StyleMotion.Attack);
        }

        /// <summary>
        /// Essai réaliste 7 : un adversaire porte l'attaque <paramref name="attackId"/> (annoncée au sol) : son geste
        /// (<see cref="StyleRules.AttackAnimation"/>), entre 0,6 et 1,6 seconde. Jusqu'ici, les adversaires ne jouaient jamais leur attaque.
        /// </summary>
        public void Attack(string attackId)
        {
            (StyleMotion motion, string prefer, int variant) = StyleRules.AttackAnimation(attackId ?? "");
            Act(motion, prefer, variant, 0.6f, 1.6f);
        }

        /// <summary>
        /// Essai réaliste 7 : coup reçu, sur la garde (<paramref name="guarded"/>) ou non. Il n'interrompt ni une attaque ni un sort ; sans
        /// animation de coup reçu, rien ne change.
        /// </summary>
        public void Hurt(bool guarded)
        {
            if (Time.time < _actionUntil && (_actionMotion == StyleMotion.Attack || _actionMotion == StyleMotion.Cast)) return;
            Act(guarded ? StyleMotion.GuardHit : StyleMotion.Hurt, null, 0, 0.3f, 0.7f);
        }

        /// <param name="contact">V3.27.0 : l'armé est sauté, l'arme touche au moment où le coup porte (<see cref="ImpactRules.StrikeStart"/>).</param>
        private void Act(StyleMotion motion, string prefer, int variant, float shortest, float longest, bool contact = false)
        {
            if (_fallen) return;
            if (_procedural)
            {
                // Sous-lot V2.9 : le sanglier sans squelette charge (le groin en avant) ou encaisse (un sursaut).
                _actionUntil = Time.time + (motion == StyleMotion.Hurt || motion == StyleMotion.GuardHit ? 0.3f : 0.55f);
                _actionMotion = motion;
                return;
            }
            if (_animation == null) return;
            string clip = Pick(motion, prefer, variant);
            // Sous-lot V2.9 (2e vague) : une bête sans clip d'attaque (le loup de roo3d, le cerf élaphe) ou de coup reçu charge ou sursaute par
            // le code, par-dessus son animation.
            bool missing = clip == null || ((motion == StyleMotion.Attack || motion == StyleMotion.Cast) && clip == Pick(StyleMotion.Idle));
            if (_beast && missing)
            {
                _overlayUntil = Time.time + (motion == StyleMotion.Hurt || motion == StyleMotion.GuardHit ? 0.3f : 0.55f);
                _overlayMotion = motion;
                return;
            }
            if (clip == null) return;
            bool known = _animation.Has(clip);
            float start = contact && known ? (float)ImpactRules.StrikeStart(HitTrial.Table, _animation.Length(clip)) : 0f;
            _actionUntil = Time.time + (known ? Mathf.Clamp(_animation.Length(clip) - start, shortest, longest) : shortest);
            _actionMotion = motion;
            _actionClip = clip;
            // Deux coups de suite : le geste recommence. Relecture de l'essai 7 : toujours depuis le début, même redemandé pendant son fondu
            // de sortie (il ne repart pas de sa dernière image).
            if (known) _animation.SetTime(clip, start);
        }

        /// <summary>Animation pour cette demande (<see cref="StyleRules.Clip(IEnumerable{string}, StyleMotion, string, int)"/>), retenue.</summary>
        private string Pick(StyleMotion motion, string prefer = null, int variant = 0)
        {
            var key = (motion, prefer ?? string.Empty, variant);
            if (!_picked.TryGetValue(key, out string clip))
            {
                clip = StyleRules.Clip(_clips, motion, prefer, variant);
                _picked[key] = clip;
            }
            return clip;
        }

        /// <summary>À chaque image : allure d'après le déplacement affiché, puis l'animation qui va avec.</summary>
        /// <param name="guarding">
        /// Essai réaliste 6 (essai de Damien du 27 octobre 2026 : le disque du bouclier « c'est à corriger ») : garde levée ou parade ;
        /// immobile, le modèle joue son clip de garde (« Sword And Shield Block » de Mixamo), sinon il reste au repos.
        /// </param>
        /// <param name="wander">Sous-lot V2.4.1 : ce que fait une bête qui erre (<c>CombatantView.Wander</c>) : arrêtée, elle broute ou fouille.</param>
        /// <summary>V2.52b (relecture indépendante de la PR #263) : le corps est mort (couché, ou sur son animation de mort).</summary>
        public bool Dead { get; private set; }

        public void Update(Vector3 position, bool dead, float deltaTime, bool guarding = false, string wander = null)
        {
            Dead = dead;
            // Revue Codex de la PR #133 : un mort ne regarde plus rien, même couché sans animation de mort (retours anticipés plus bas).
            if (dead && _head != null)
            {
                _head.Glance = 0f;
                _head.HasTarget = false;
            }
            // Un modèle sans animation de mort (le loup et le cochon des packs) se couche sur le flanc, immobile.
            if (dead && (_animation == null || Pick(StyleMotion.Death) == null))
            {
                float over = (float)HitTrial.Table[ImpactValue.FallSeconds];
                if (!_fallen)
                {
                    _fallen = true;
                    if (_animation != null) _animation.Stop();
                    _fallBase = _look.localRotation;
                    _fallAge = _started ? 0f : over * 2f;   // V3.27.0 : déjà mort quand il apparaît : couché tout de suite
                }
                else if (_fallAge >= over * 2f) return;
                else _fallAge += deltaTime * _tempo;
                _look.localRotation = _fallBase * Quaternion.Euler(0f, 0f, FallSide * (float)ImpactRules.FallDegrees(_fallAge, over));
                return;
            }
            if (_animation == null && !_procedural) return;
            if (_started && deltaTime > 0f)
            {
                Vector3 d = position - _last;
                d.y = 0f;
                // Vitesse lissée : le corps glisse d'une place du moteur à la suivante, par à-coups d'un tick. Sous-lot V2.15 : départ en
                // douceur, arrêt vif (le cycle ne continue pas pendant que le corps est déjà arrêté).
                _speed = (float)Locomotion.Ease(_speed, d.magnitude / deltaTime, 0.15, 0.06, deltaTime);
                // V2.92 (essai de Damien du 2 décembre 2026 : « le personnage et beaucoup de PNJ marchent à l'envers ») : un corps qui avance
                // à l'opposé de là où il regarde (le héros qui recule en vue 2, une bête qui recule) joue son pas à rebours, au lieu de
                // marcher en avant en glissant en arrière.
                // Relecture indépendante de la PR #307 : pas de faux recul pendant un demi-tour (le corps tourne moins vite qu'il ne repart),
                // une poussée ou un rappel de place : il faut reculer à plus de 0,3 m/s pendant un quart de seconde ; il cesse dès que le
                // déplacement repasse devant (au-delà de 90°), ou après un arrêt.
                Transform facing = _look.parent != null ? _look.parent : _look;
                Vector3 ahead = facing.forward;
                ahead.y = 0f;
                float pace = d.magnitude / deltaTime;
                if (pace < BackwardMinSpeed || ahead.sqrMagnitude < 1e-8f)
                {
                    _againstFor = 0f;
                    _stillFor += deltaTime;
                    if (_stillFor >= BackwardDelay) _backward = false;
                }
                else
                {
                    _stillFor = 0f;
                    float dot = Vector3.Dot(d / d.magnitude, ahead.normalized);
                    _againstFor = dot < BackwardDot ? _againstFor + deltaTime : 0f;
                    if (_againstFor >= BackwardDelay) _backward = true;
                    else if (dot > 0f) _backward = false;
                }
            }
            _last = position;
            _started = true;
            Gauge(deltaTime);
            if (_procedural)
            {
                Procedural(dead, deltaTime, wander);
                return;
            }
            // Essai réaliste 7 : un geste en cours (attaque, sort, coup reçu) l'emporte sur l'allure, pas sur la mort.
            bool acting = !dead && Time.time < _actionUntil && _actionClip != null;
            if (_head != null) _head.Glance = acting || dead || _steady ? 0f : _moving ? 0.35f : 1f;
            if (acting) Play(_actionClip, _actionMotion, _actionMotion == StyleMotion.Hurt || _actionMotion == StyleMotion.GuardHit ? 0.06f : 0.1f);
            else if (dead) Play(Pick(StyleMotion.Death), StyleMotion.Death, 0.18f);
            else if (_moving) Locomote();
            else if (_turnHold > 0f && Gaits() && _walkClip != null)
            {
                // Sous-lot V2.15 : il pivote à l'arrêt : petits pas lents, jamais une rotation de statue sur place.
                Play(_walkClip, StyleMotion.Walk, 0.2f);
                _animation.SetSpeed(_walkClip, 0.6f);
            }
            else
            {
                StyleMotion motion = StyleRules.Motion(0.0, false, false, guarding, wander);
                string still = motion == StyleMotion.Idle ? IdleClip() : Pick(motion);
                // V2.49.2 : une bête sans attente (le rat de Tripo n'a que sa marche) fige sa marche à l'arrêt, sans pas sur place.
                if (_beast && still == null && motion == StyleMotion.Idle && Gaits() && _walkClip != null)
                {
                    Play(_walkClip, StyleMotion.Idle, 0.3f);
                    _animation.SetSpeed(_walkClip, (float)Locomotion.StillWalkRate);
                }
                else Play(still, motion, 0.3f);
            }
            if (_beast) Overlay(dead);
            else if (!dead) Lean(deltaTime);
        }

        /// <summary>
        /// Sous-lot V2.15 : en marche ou à l'arrêt (hystérésis, <see cref="Locomotion.Moving"/>), vitesse de rotation du corps (lacet de son
        /// parent, lissé) et pas sur place quand il pivote sans avancer.
        /// </summary>
        private void Gauge(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            _life += deltaTime;
            float yaw = _look != null && _look.parent != null ? _look.parent.eulerAngles.y : 0f;
            if (_yawKnown) _yawRate = (float)Locomotion.Ease(_yawRate, Locomotion.Wrap(yaw - _yawLast) / deltaTime, 0.1, 0.1, deltaTime);
            _yawLast = yaw;
            _yawKnown = true;
            _still = _speed < Locomotion.StopSpeed ? _still + deltaTime : 0f;
            _moving = Locomotion.Moving(_moving, _speed, _still);
            if (!_moving && Locomotion.TurningInPlace(_speed, _yawRate)) _turnHold = 0.3f;
            else _turnHold -= deltaTime;
            if (!_moving) _gait = LocomotionGait.Stand;
        }

        /// <summary>Joue <paramref name="clip"/> (fondu de <paramref name="fade"/> s) s'il ne joue pas déjà ; rien sans clip.</summary>
        private void Play(string clip, StyleMotion motion, float fade)
        {
            if (clip == null || clip == _playing) return;
            _playing = clip;
            _playingIsWalk = StyleRules.Key(clip).Contains("walk");   // V2.15 : une fois par changement de clip, pas à chaque image
            _playingMotion = motion;
            _animation.CrossFade(clip, fade);
            // Sous-lot V2.15 : chaque attente à sa propre cadence (deux voisins ne respirent pas ensemble).
            if (motion == StyleMotion.Idle) _animation.SetSpeed(clip, (float)Locomotion.IdleRate(_seed));
        }

        /// <summary>
        /// Sous-lot V2.15 : allure en marche : pas, trot ou course, galop ou sprint (<see cref="Locomotion.ChooseGait"/>), chacun à la cadence
        /// de la vitesse réelle ; un corps humain mêle marche et course selon la vitesse, pas synchronisés (<see cref="HumanMotion.Blend"/>).
        /// </summary>
        private void Locomote()
        {
            if (!Gaits()) return;
            _gait = Locomotion.ChooseGait(_gait == LocomotionGait.Stand ? LocomotionGait.Walk : _gait, _speed, Height, _beast, _trotClip != null,
                _gallopClip != null);
            if (_animation is HumanMotion human && _walkClip != null && _trotClip != null && _gait != LocomotionGait.Gallop)
            {
                double t = Locomotion.RunBlend(_speed, _walkNatural, _trotNatural);
                (double rw, double rr) = Locomotion.BlendRates(_animation.Length(_walkClip), _animation.Length(_trotClip), t, _speed, _walkNatural,
                    _trotNatural);
                float sign = _backward ? -1f : 1f;   // V2.92 : à rebours en reculant
                human.Blend(_walkClip, _trotClip, (float)t, sign * (float)rw, sign * (float)rr, 0.2f);
                _playing = Blended;
                _playingIsWalk = false;
                _playingMotion = t < 0.5 ? StyleMotion.Walk : StyleMotion.Run;
                return;
            }
            // Revue Codex de la PR #133 : l'allure voulue sans clip prend le cycle présent le plus proche (un modèle qui n'a que le galop
            // galope au ralenti à faible vitesse), à la cadence de sa vitesse naturelle.
            LocomotionGait shown = Locomotion.ClosestGait(_gait, _walkClip != null, _trotClip != null, _gallopClip != null);
            string clip = shown == LocomotionGait.Gallop ? _gallopClip : shown == LocomotionGait.Trot ? _trotClip : _walkClip;
            if (clip == null) return;
            double natural = clip == _gallopClip ? _gallopNatural : clip == _trotClip ? _trotNatural : _walkNatural;
            Play(clip, _gait == LocomotionGait.Walk ? StyleMotion.Walk : StyleMotion.Run, 0.25f);
            _animation.SetSpeed(clip, (_backward ? -1f : 1f) * (float)Locomotion.PlaybackRate(_speed, natural));   // V2.92 : à rebours en reculant
        }

        /// <summary>Marqueur du mélange marche ↔ course en cours (pas un nom d'animation).</summary>
        private const string Blended = "\u0001mélange";

        /// <summary>
        /// Sous-lot V2.15 : cycles du pas, du trot (ou de la course) et du galop (ou du sprint) du modèle, et leur vitesse naturelle (mesurée
        /// dans l'animation, sinon d'après la taille : <see cref="Locomotion.NaturalSpeed"/>), cherchés une fois. Faux sans aucun cycle.
        /// </summary>
        private bool Gaits()
        {
            if (!_gaitsKnown)
            {
                _gaitsKnown = true;
                _walkClip = Pick(StyleMotion.Walk);
                if (_walkClip != null && !StyleRules.Key(_walkClip).Contains("walk")) _walkClip = null;   // le repli d'une marche absente
                foreach (string name in _clips)
                {
                    string key = StyleRules.Key(name);
                    if (_gallopClip == null && (key.Contains("gallop") || key.Contains("sprint"))) _gallopClip = name;
                    if (_trotClip == null && (key.Contains("trot") || key.Contains("jog"))) _trotClip = name;
                }
                if (_trotClip == null)
                {
                    string run = Pick(StyleMotion.Run);
                    if (run != null && run != _gallopClip && run != _walkClip && !StyleRules.Key(run).Contains("walk")) _trotClip = run;
                }
                if (_walkClip == null && _trotClip == null && _gallopClip == null) _walkClip = Pick(StyleMotion.Walk);
                float scale = _look != null ? Mathf.Max(0.0001f, _look.lossyScale.y) : 1f;
                _walkNatural = Natural(LocomotionGait.Walk, _walkClip, scale);
                _trotNatural = Natural(LocomotionGait.Trot, _trotClip, scale);
                _gallopNatural = Natural(LocomotionGait.Gallop, _gallopClip, scale);
            }
            return _walkClip != null || _trotClip != null || _gallopClip != null;
        }

        private double Natural(LocomotionGait gait, string clip, float scale)
        {
            // Une animation Humanoid mesure son déplacement à l'échelle du bassin (environ la moitié de la taille) ; une autre, dans les unités du modèle.
            double measured = clip == null ? 0.0 : _animation.Travel(clip) * (_animation is HumanMotion ? 0.53 * Height : scale);
            return Locomotion.NaturalSpeed(gait, Height, _beast, measured);
        }

        /// <summary>
        /// Sous-lot V2.15 : attente du moment : l'ordinaire le plus souvent, parfois une autre (regarder autour, bras croisés, renifler) si le
        /// modèle en a (<see cref="Locomotion.IsIdleVariant"/>), à des moments propres à chacun (<see cref="Locomotion.IdleVariant"/>).
        /// </summary>
        private string IdleClip()
        {
            if (_idles == null)
            {
                _idles = _calm ? RestPose.Idles(_clips, _seed) : null;   // V3.25.7
                if (_plain && _idles != null && _idles.Count > 1) _idles.RemoveRange(1, _idles.Count - 1);
            }
            if (_idles == null)
            {
                _idles = new List<string>();
                string main = Pick(StyleMotion.Idle);
                if (main != null) _idles.Add(main);
                foreach (string name in _clips)
                    if (_idles.Count < 4 && name != main && Locomotion.IsIdleVariant(name)) _idles.Add(name);
            }
            if (_idles.Count == 0) return null;
            if (_life >= _idleUntil)
            {
                (int variant, double until) = Locomotion.IdleVariant(_seed, _life, _idles.Count);
                _idleVariant = variant;
                _idleUntil = (float)until;
            }
            return _idles[Mathf.Clamp(_idleVariant, 0, _idles.Count - 1)];
        }

        private bool _calm, _plain, _steady;

        /// <summary>V3.25.7 : posé d'un coup à <paramref name="position"/> pendant une coupe : ce saut n'est pas une course.</summary>
        public void Placed(Vector3 position)
        {
            _last = position;
            _speed = 0f;
            _backward = false;
        }

        /// <summary>V3.25.7 : la tenue de métier de ce corps humain, ou null (bête, modèle d'un pack).</summary>
        public HumanOutfit? Outfit => _outfit;

        /// <summary>
        /// V3.25.7 : attend calmement (<see cref="RestPose"/>), ou prêt au combat comme avant. Le passage de l'un à l'autre est le fondu ordinaire des
        /// attentes ; un corps qui vient d'apparaître prend sa pose tout de suite. Sans clip calme (style pas encore préparé) : l'attente d'avant.
        /// </summary>
        /// <param name="plain">Sa seule pose ordinaire, jamais les bras croisés (un bras est tendu, par exemple).</param>
        public void Rest(bool calm, bool plain = false)
        {
            if ((_calm == calm && _plain == plain) || _beast) return;
            _calm = calm;
            _plain = plain;
            _idles = null;
            _idleUntil = -1f;
            if (!calm || _animation == null || _playing != null) return;
            List<string> idles = RestPose.Idles(_clips, _seed);
            if (idles == null) return;
            _animation.SetTime(idles[0], _animation.Length(idles[0]) * (float)Locomotion.IdlePhase(_seed));
            _animation.CrossFade(idles[0], 0f);
            _playing = idles[0];
            _playingIsWalk = false;
            _playingMotion = StyleMotion.Idle;
        }

        /// <summary>Sous-lot V2.15 : penché dans les virages (l'équilibre d'un coureur), lissé ; droit à l'arrêt.</summary>
        private void Lean(float deltaTime)
        {
            if (_look == null || _fallen || deltaTime <= 0f) return;
            float target = _moving ? -(float)Locomotion.Lean(_yawRate, _speed, 7.0) : 0f;
            _lean = (float)Locomotion.Ease(_lean, target, 0.15, 0.15, deltaTime);
            _look.localRotation = _leanBase * Quaternion.Euler(0f, 0f, _lean);
        }

        /// <summary>Sous-lot V2.15 : vitesse affichée (m/s, lissée).</summary>
        public float Speed => _speed;

        /// <summary>Sous-lot V2.15 : une bête (allures, virages plus lents).</summary>
        public bool IsBeast => _beast;

        /// <summary>
        /// Sous-lot V2.15 : graine d'affichage de ce corps (son identifiant) : départ et cadence de son attente, moments de ses variantes, regard
        /// qui erre ; pose aussi le suivi de la tête (si le squelette en a une).
        /// </summary>
        public void Seed(string id)
        {
            _seed = Locomotion.Seed(id);
            if (_animation != null)
            {
                string idle = Pick(StyleMotion.Idle);
                if (idle != null && _animation.Has(idle)) _animation.SetTime(idle, _animation.Length(idle) * (float)Locomotion.IdlePhase(_seed));
            }
            if (_head == null && _look != null) _head = HeadTurn.Attach(_look, _look.parent, _seed, _beast);
            if (_head != null) _head.Seed = _seed;
        }

        /// <summary>
        /// Sous-lot V2.15 : un villageois qui marche (<see cref="Loop"/>) règle la cadence de son pas sur sa vitesse <paramref name="speed"/>
        /// (m/s) : plus de pieds qui glissent quand il ralentit pour arriver.
        /// </summary>
        public void Pace(float speed)
        {
            if (_animation == null || _playing == null || !_playingIsWalk) return;
            Gaits();
            _animation.SetSpeed(_playing, (_backward ? -1f : 1f) * (float)Locomotion.PlaybackRate(speed, _walkNatural, 0.35, 1.6));   // V2.92 : à rebours en reculant
        }

        /// <summary>Sous-lot V2.15 : point que la tête suit (null : aucun, le regard erre).</summary>
        /// <param name="steady">V3.25.7 : le regard n'erre pas (jusqu'à 35° de côté, sinon) : on parle, ou l'on écoute des vœux.</param>
        public void Watch(Vector3? point, bool steady = false)
        {
            _steady = steady;
            if (_head == null) return;
            if (steady) _head.Glance = 0f;
            _head.HasTarget = point.HasValue && !_fallen;
            if (point.HasValue) _head.Target = point.Value;
        }

        /// <summary>Sous-lot V2.9 (2e vague) : charge (groin ou museau en avant) ou sursaut d'une bête animée sans le clip voulu ; puis sa place d'origine.</summary>
        private void Overlay(bool dead)
        {
            if (_look == null || _fallen) return;
            if (dead || Time.time >= _overlayUntil)
            {
                if (!_overlaid) return;
                _overlaid = false;
                _look.localPosition = _basePosition;
                _look.localRotation = _baseRotation;
                return;
            }
            _overlaid = true;
            float push = Mathf.Sin(Mathf.PI * (1f - Mathf.Clamp01((_overlayUntil - Time.time) / 0.55f)));
            bool hurt = _overlayMotion == StyleMotion.Hurt || _overlayMotion == StyleMotion.GuardHit;
            _look.localPosition = _basePosition + new Vector3(0f, 0f, hurt ? -0.08f * Height * push : 0.25f * Height * push) * _metersToLocal;
            _look.localRotation = _baseRotation * Quaternion.Euler(hurt ? -6f * push : 10f * push, 0f, hurt ? 6f * push : 0f);
        }

        /// <summary>
        /// Sous-lot V2.9 : allure d'un modèle sans squelette (<see cref="BeastCalls.StaticGait"/>) : il se dandine au pas, bondit au trot,
        /// fouille le groin au sol, charge le groin en avant ; mort, il se couche sur le flanc (plus haut).
        /// </summary>
        private void Procedural(bool dead, float deltaTime, string wander)
        {
            if (dead || _look == null) return;
            _clock += deltaTime * _tempo;
            (double bob, double pitch, double roll, double yaw) = BeastCalls.StaticGait(_speed, _clock, wander);
            float forward = 0f;
            if (Time.time < _actionUntil)
            {
                float left = Mathf.Clamp01((_actionUntil - Time.time) / 0.55f);
                float push = Mathf.Sin(Mathf.PI * (1f - left));
                if (_actionMotion == StyleMotion.Hurt || _actionMotion == StyleMotion.GuardHit) roll += 8.0 * push;
                else
                {
                    pitch += 14.0 * push;
                    forward = 0.25f * Height * push;
                }
            }
            _look.localPosition = _basePosition + new Vector3(0f, (float)bob * Height, forward) * _metersToLocal;
            _look.localRotation = _baseRotation * Quaternion.Euler((float)pitch, (float)yaw, (float)roll);
        }
    }


    /// <summary>Essai de style : habillage des corps et du décor par les modèles du <see cref="StyleCatalog"/>.</summary>
    public static class StyleLook
    {
        /// <summary>
        /// Sous-lot V2.16 : habille <paramref name="body"/> d'un personnage fait dans MakeHuman : prefab Humanoid à sa taille, animé par les
        /// animations Humanoid des bibliothèques (retargeting : les mêmes que les corps de Quaternius). Null (le corps ne change pas) si
        /// l'avatar n'est pas Humanoid ou s'il n'y a aucune animation.
        /// </summary>
        private static StyleBody DressMade(GameObject body, MadeHumanLook made, StyleCatalog catalog, StyleSlot slot)
        {
            if (catalog.Humans == null || catalog.Humans.Clips == null || catalog.Humans.Clips.Length == 0) return null;
            float height = made.Height > 0.5f ? made.Height : 1.75f;
            GameObject look = Fit(made.Model, height, 0f, null, false, out float bottom, out GameObject model, false);
            IClipPlayer player = HumanMotion.Create(model.GetComponentInChildren<Animator>(), catalog.Humans.Clips);
            if (player == null)
            {
                Object.Destroy(look);
                return null;
            }
            // V2.56.3 (relecture indépendante) : les PNJ faits dans MakeHuman portent aussi le plat ou le masque de la fête (avant le
            // rattachement au corps, dans la pose où ils sont habillés), si les vrais vêtements sont en service.
            FeastAccessoryLook.Attach(model, FeastAccessories.Worn(HumanBodies.Feast, HumanOutfit.Peasant, slot == StyleSlot.Hero, catalog.HumanClothes, HumanBodies.Festival));
            Vector3 hs = body.transform.localScale;
            look.transform.SetParent(body.transform, false);
            float hk = look.transform.localScale.y;
            look.transform.localScale = new Vector3(hk / hs.x, hk / hs.y, hk / hs.z);
            look.transform.localPosition = new Vector3(0f, -1f - bottom * hk / hs.y, 0f);
            look.transform.localRotation = Quaternion.Euler(0f, made.Yaw, 0f);
            Renderer capsule = body.GetComponent<Renderer>();
            if (capsule != null) capsule.enabled = false;
            return new StyleBody(look.transform, player, height, HumanOutfit.Peasant);
        }

        /// <summary>
        /// V3.24 (décision de Damien du 19 décembre 2026 : kit Tripo des villageois) : habille <paramref name="body"/> du modèle
        /// <paramref name="kit"/> (<c>Resources/Villageois</c>, <see cref="VillagerKitLook.Prefab"/>), à la hauteur <paramref name="height"/>,
        /// animé comme les corps humains : avatar Humanoid fait par Unity d'après son squelette aux noms de Mixamo, animations humaines du
        /// catalogue (<see cref="HumanCatalog.Clips"/> : attente, marche, parler, saluer, danser, gestes des métiers). Null, et rien ne reste,
        /// sans le modèle (ou sans ses matières), sans ces animations ou sans avatar Humanoid : l'habitant garde alors son repli.
        /// <paramref name="outfit"/> (revue Codex de la PR #406) : la tenue de métier de l'habitant (<see cref="VillagerKit.OutfitOf"/>),
        /// qui choisit ses gestes de travail comme pour un corps humain (la forge frappe, les marchands rangent leur étal).
        /// </summary>
        public static StyleBody DressVillager(GameObject body, VillagerModel kit, float height, string lookId, HumanOutfit outfit)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (catalog == null || kit == null || catalog.Humans == null || catalog.Humans.Clips == null || catalog.Humans.Clips.Length == 0) return null;
            GameObject prefab = VillagerKitLook.Prefab(kit);
            if (prefab == null) return null;
            GameObject look = Fit(prefab, height, 0f, null, false, out float bottom, out GameObject model, false);
            IClipPlayer player = HumanMotion.Create(model.GetComponentInChildren<Animator>(), catalog.Humans.Clips);
            if (player == null)
            {
                Object.Destroy(look);
                VillagerKitLook.NotHuman(kit);
                return null;
            }
            Vector3 hs = body.transform.localScale;
            look.transform.SetParent(body.transform, false);
            float hk = look.transform.localScale.y;
            look.transform.localScale = new Vector3(hk / hs.x, hk / hs.y, hk / hs.z);
            look.transform.localPosition = new Vector3(0f, -1f - bottom * hk / hs.y, 0f);
            look.transform.localRotation = Quaternion.Euler(0f, (float)VillagerKit.Yaw, 0f);   // pas de demi-tour : le modèle regarde déjà vers +Z
            Renderer capsule = body.GetComponent<Renderer>();
            if (capsule != null) capsule.enabled = false;
            var dressed = new StyleBody(look.transform, player, height, outfit);
            dressed.Seed(lookId ?? kit.Id);   // attente et regard propres à chacun, comme les corps humains
            return dressed;
        }

        /// <summary>
        /// Habille <paramref name="body"/> (capsule de 2 m de haut à l'échelle 1, centrée à 1 m du sol) du modèle de <paramref name="slot"/>,
        /// à la hauteur <paramref name="height"/> ; rend null (rien ne change) sans catalogue ou sans modèle.
        /// </summary>
        /// <param name="lookId">
        /// Sous-lot V2.9.2 : identifiant qui décide de l'aspect d'un corps humain (le villageois « bourg/bavard1 », le PNJ « npc.odile ») ;
        /// sans lui, <paramref name="id"/>.
        /// </param>
        public static StyleBody Dress(GameObject body, StyleSlot slot, string id, float height, string lookId = null) =>
            Dress(body, slot, id, height, lookId, true, true);

        private static StyleBody Dress(GameObject body, StyleSlot slot, string id, float height, string lookId, bool humans, bool made)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (catalog == null) return null;
            // Sous-lot V2.16 : un personnage fait dans MakeHuman (PNJ.txt, dossier au nom du PNJ, ou choix du joueur pour le héros) passe devant
            // les corps de Quaternius et les personnages de Mixamo ; sans animations Humanoid ou sans avatar valable, il laisse la place.
            if (made && humans && HumanBodies.MadeWanted(catalog, slot, id, lookId) is MadeHumanLook madeLook)
            {
                StyleBody madeBody = DressMade(body, madeLook, catalog, slot);
                if (madeBody != null) return madeBody;
                return Dress(body, slot, id, height, lookId, humans, false);
            }
            // Sous-lot V2.9.2 : un corps humain (villageois, gardes, PNJ, bandits sans personnage de Mixamo, le héros sans paladin) ; sinon le
            // modèle du catalogue, comme avant.
            // V2.52b : les reflets de l'Envers qui ont leur modèle Tripo (Resources/Envers2/Creatures) : le spectre pour les moines renversés et
            // l'abbé renversé (il flotte en ondulant ; bras et robe animés depuis V2.55), le chien de cendre animé ; sans modèle, le corps d'avant (robe du clergé, loup).
            string enversName = EnversLieux.CreatureModel(id);
            GameObject enversPrefab = enversName != null ? Resources.Load<GameObject>(EnversLieux.CreatureFolder + enversName) : null;
            // V3.18 (décision de Damien du 11 décembre 2026) : une créature nouvelle des donjons prend son modèle (Resources/Donjons/Creatures,
            // au nom de DungeonCreatures.ModelOf) dès qu'il existe : le gisant relevé a le sien, avec ses animations. Sans modèle, son repli :
            // corps humain, loup à sa taille (teinté plus bas), ou rien ici pour un feu follet ou un éclat vivant (boule de lumière faite par
            // DungeonCreatureLook, jamais un corps humain).
            DungeonSpecies dungeon = DungeonCreatures.Of(id);
            GameObject dungeonPrefab = dungeon != null ? Resources.Load<GameObject>(DungeonCreatures.Folder + dungeon.Model) : null;
            if (dungeon != null && dungeonPrefab == null && dungeon.Fallback == DungeonFallback.Orb) return null;
            HumanLook? human = humans && enversPrefab == null && dungeonPrefab == null ? HumanBodies.Wanted(catalog, slot, id, lookId) : null;
            // V2.49.2 : les rats prennent le rat animé de Tripo (Resources/Rats) ; sans lui, le modèle de leur place (le loup), en repli.
            GameObject rat = human == null && StyleRules.IsRat(id) ? Resources.Load<GameObject>(SewerLooks.RatFolder + SewerLooks.RatModel) : null;
            // V2.50b (décision de Damien du 26 novembre 2026) : les créatures de cristal prennent leur modèle animé (Resources/Galeries/Creatures),
            // traité comme celui du rat ; sans lui, le modèle de leur place (loup ou ours), teinté de cristal plus bas.
            string crystalName = human == null ? GalleryLooks.CreatureModel(id) : null;
            if (rat == null && crystalName != null) rat = Resources.Load<GameObject>(GalleryLooks.CreatureFolder + crystalName);
            if (rat == null && human == null && dungeonPrefab != null)
            {
                rat = dungeonPrefab;   // traité comme le rat : il regarde déjà devant lui, ses animations sont les siennes
                height = (float)dungeon.Height;
            }
            if (rat == null && enversPrefab != null)
            {
                rat = enversPrefab;   // traité comme le rat : il regarde déjà devant lui, sa marche est la sienne
                if (EnversLieux.Floats(enversName)) height = (float)EnversLieux.WraithHeight(id);
            }
            GameObject prefab = human is HumanLook wanted ? (wanted.Female ? catalog.Humans.Female : catalog.Humans.Male) : rat != null ? rat : catalog.Model(slot, id);
            if (prefab == null) return null;
            if (human is HumanLook sized) height = (float)sized.Height;
            // V3.18.1 : un modèle des donjons garde la hauteur de sa fiche (la brute, l'alchimiste et les chefs des bandits ne prennent pas celle
            // du personnage « bandit » du catalogue).
            else if (rat != null && rat == dungeonPrefab) height = (float)dungeon.Height;
            else if (slot == StyleSlot.Character && catalog.Character(id) is CharacterLook character && character.Height > 0f) height = character.Height;
            bool beast = StyleRules.IsBeast(slot);
            GameObject look = Fit(prefab, height, 0f, null, false, out float bottom, out GameObject model, beast);
            if (human is HumanLook person)
            {
                // Sous-lot V2.9.4 : les vrais vêtements (le rôle choisit la tenue, l'identifiant ses variantes), sinon la tenue peinte.
                WardrobePlan clothes = HumanBodies.Clothing(catalog, slot, id, lookId, person);
                IClipPlayer player = HumanBodies.Dress(model, catalog.Humans, person, clothes);
                // Relecture de la PR #117 : sans animations (graphe impossible), pas de corps figé en pose en T : le modèle d'avant (ou la
                // forme simple).
                if (player == null)
                {
                    Object.Destroy(look);
                    return Dress(body, slot, id, height, lookId, false, false);
                }
                // V2.56.3 : un jour de fête d'Orsédia, les habitants en tenue de fête portent son accessoire (pas le héros).
                // Relecture indépendante : seulement à qui reçoit vraiment la tenue de fête (vrais vêtements en service : pas de plan sans eux).
                FeastAccessoryLook.Attach(model, FeastAccessories.Worn(HumanBodies.Feast, person.Outfit, slot == StyleSlot.Hero, clothes != null && clothes.Festive, HumanBodies.Festival));
                Vector3 hs = body.transform.localScale;
                look.transform.SetParent(body.transform, false);
                float hk = look.transform.localScale.y;
                look.transform.localScale = new Vector3(hk / hs.x, hk / hs.y, hk / hs.z);
                look.transform.localPosition = new Vector3(0f, -1f - bottom * hk / hs.y, 0f);
                // V2.99 : le modèle regardait vers l'arrière de son corps (marche le dos en avant, héros de dos au créateur) : demi-tour.
                look.transform.localRotation = Quaternion.Euler(0f, HumanLooks.BodyYaw, 0f);
                Renderer capsule = body.GetComponent<Renderer>();
                if (capsule != null) capsule.enabled = false;
                var dressed = new StyleBody(look.transform, player, height, person.Outfit);
                dressed.Seed(lookId ?? id);   // sous-lot V2.15 : attente et regard propres à chacun
                return dressed;
            }
            Vector3 s = body.transform.localScale;
            look.transform.SetParent(body.transform, false);
            float k = look.transform.localScale.y;
            look.transform.localScale = new Vector3(k / s.x, k / s.y, k / s.z);
            // Les pieds au sol : le bas de la capsule est à 1 m sous son centre (à l'échelle de hauteur du corps).
            look.transform.localPosition = new Vector3(0f, -1f - bottom * k / s.y, 0f);
            look.transform.localRotation = Quaternion.Euler(0f, rat != null ? 0f : catalog.Yaw(slot, id), 0f);   // le rat regarde déjà devant lui
            Renderer own = body.GetComponent<Renderer>();
            if (own != null) own.enabled = false;
            // Essai du 26 octobre 2026 : les loups et les sangliers des packs n'ont pas de texture (couleur unique ou couleurs de sommets que
            // le rendu n'affiche pas) et sortaient blancs ; leurs matériaux sans texture prennent la couleur du catalogue.
            // Essai réaliste 8 : le loup réaliste de l'Asset Store a ses textures sur « _MainTex » ou sur d'autres propriétés (pelage) : il
            // garde ses couleurs.
            // Sous-lot V2.9 : seuls les matériaux sans texture restés blancs la prennent (les bêtes de Quaternius ont leurs couleurs : pelage,
            // ventre clair, yeux, truffe) ; le loup blanc du contrat de la guilde est éclairci (sauf les yeux et la truffe, sombres).
            if (rat == null && crystalName != null && StyleRules.IsCrystalCreature(id))
            {
                // V2.50b : créature de cristal sur le modèle de repli (loup, ours) : toute sa couleur virée au violet du cristal.
                var tint = new Color((float)GalleryLooks.CrystalTint.R, (float)GalleryLooks.CrystalTint.G, (float)GalleryLooks.CrystalTint.B);
                foreach (Renderer r in look.GetComponentsInChildren<Renderer>())
                    foreach (Material m in r.materials) ArenaView.ApplyColor(m, BaseColor(m) * tint);
            }
            else if (rat == null && dungeon != null && dungeon.Fallback == DungeonFallback.Wolf)
            {
                // V3.18 : bête nouvelle des donjons sur le loup de repli : sa couleur virée à la teinte de l'espèce.
                // Relecture indépendante de la PR #364 : une matière teintée partagée par espèce et par matière d'origine, jamais une par créature.
                DungeonCreatureLook.Tint(look, dungeon);
            }
            else if (rat == null && RareLooks.Of(id) is RareLook rare && rare.Tinted)
            {
                // V3.22 : une rare nommée ou un champion de l'arène, sans modèle nouveau : la couleur de son modèle d'origine virée à sa teinte.
                // Relecture indépendante de la PR #372 : une matière teintée partagée par rare et par matière d'origine, jamais une par créature.
                RareCreatureLook.Tint(look, rare);
            }
            else if (rat != null && SewerLooks.IsSmallRat(id))
            {
                // V2.49.2 : le petit rat, un peu plus gris que le rat géant (même modèle).
                var tint = new Color((float)SewerLooks.SmallRatTint.R, (float)SewerLooks.SmallRatTint.G, (float)SewerLooks.SmallRatTint.B);
                foreach (Renderer r in look.GetComponentsInChildren<Renderer>())
                    foreach (Material m in r.materials) ArenaView.ApplyColor(m, BaseColor(m) * tint);
            }
            else if (rat == null && (slot == StyleSlot.Wolf || slot == StyleSlot.Boar))
            {
                bool white = slot == StyleSlot.Wolf && StyleRules.Key(id ?? "").StartsWith("loupblanc", System.StringComparison.Ordinal);
                foreach (Renderer r in look.GetComponentsInChildren<Renderer>())
                    foreach (Material m in r.materials)
                    {
                        if (Textured(m, "_BaseMap") || Textured(m, "_MainTex") || Textured(m, "_BaseColorMap")) continue;
                        Color c = BaseColor(m);
                        if (white && c.maxColorComponent > 0.1f) ArenaView.ApplyColor(m, Color.Lerp(c, catalog.WhiteWolfColor, 0.8f));
                        else if (Mathf.Min(c.r, Mathf.Min(c.g, c.b)) > 0.85f) ArenaView.ApplyColor(m, slot == StyleSlot.Wolf ? catalog.WolfColor : catalog.BoarColor);
                    }
            }
            Animation animation = look.GetComponentInChildren<Animation>();
            // Essai réaliste 8 : un prefab de pack garde son Animator, qui ne sait pas jouer des animations « Legacy » : coupé, le
            // composant Animation joue.
            if (animation != null)
                foreach (Animator animator in look.GetComponentsInChildren<Animator>())
                {
                    animator.enabled = false;
                    Object.Destroy(animator);
                }
            // Essai réaliste : les personnages de Mixamo ont leurs animations dans des fichiers à part (catalogue), jouées par un composant
            // Animation posé sur la racine du modèle (les chemins des os partent de là).
            // V2.50b : une créature de cristal sur son propre modèle n'a que ses propres animations (marche ; attente pour le golem depuis V2.55) : pas les clips du loup ou de l'ours.
            AnimationClip[] clips = catalog.Clips(slot, id);
            if (rat != null && crystalName != null) clips = null;
            if (rat != null && dungeonPrefab != null && rat == dungeonPrefab) clips = null;   // V3.18 : attente, marche, attaque et mort du modèle
            if (rat != null && enversPrefab != null && rat == enversPrefab) clips = null;   // V2.52b : la marche du chien ; V2.55 : celles du spectre
            if (clips != null && clips.Length > 0)
            {
                if (animation == null) animation = model.AddComponent<Animation>();
                foreach (AnimationClip clip in clips)
                    if (clip != null && animation.GetClip(clip.name) == null) animation.AddClip(clip, clip.name);
            }
            // V2.52b : le spectre flotte au-dessus du sol en ondulant (par le code, sans animation).
            if (rat != null && rat == enversPrefab && EnversLieux.Floats(enversName))
                look.AddComponent<EnversFloat>().Setup(id, look.transform.localPosition, 1f / Mathf.Max(0.01f, s.y));
            var styled = new StyleBody(look.transform, animation, height);
            EnversFloat floater = look.GetComponent<EnversFloat>();
            if (floater != null) floater.Follow(styled);   // V2.52b : un spectre mort ne flotte plus
            if (beast) styled.Beast(look.transform.localPosition, look.transform.localRotation, 1f / Mathf.Max(0.01f, s.y));
            styled.Seed(lookId ?? id);   // sous-lot V2.15
            return styled;
        }

        /// <summary>Couleur de base d'un matériau (URP ou ancien rendu), blanc sans couleur.</summary>
        internal static Color BaseColor(Material m) =>
            m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;

        /// <summary>
        /// V3.15.8 : les matériaux de <paramref name="model"/> remplacés par leur copie teintée (couleur de base multipliée par
        /// <paramref name="tint"/>), même mécanisme que les gravats des ruines (<c>RuinLook</c>) : une copie par matériau d'origine, gardée dans
        /// <paramref name="cache"/> et déclarée dans <paramref name="owned"/> (la vue la rend à sa destruction), jamais une par instance.
        /// </summary>
        internal static void Retint(GameObject model, Color tint, Dictionary<Material, Material> cache, List<Material> owned, string label)
        {
            if (model == null) return;
            // Codex (PR #360) : les cases préparent leur décor sous une racine désactivée ; sans includeInactive, aucun rendu ne serait teinté.
            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                Material[] shared = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    Material source = shared[i];
                    if (source == null) continue;
                    if (!cache.TryGetValue(source, out Material tinted) || tinted == null)
                    {
                        tinted = new Material(source) { name = source.name + " (" + label + ")" };
                        owned.Add(tinted);
                        ArenaView.ApplyColor(tinted, BaseColor(source) * tint);
                        cache[source] = tinted;
                    }
                    shared[i] = tinted;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = shared;
            }
        }

        /// <summary>Le matériau a-t-il une texture sur <paramref name="property"/> ?</summary>
        private static bool Textured(Material m, string property) => m.HasProperty(property) && m.GetTexture(property) != null;

        /// <summary>
        /// Élément de décor du modèle de <paramref name="slot"/> posé au sol en <paramref name="center"/>, de hauteur <paramref name="height"/>
        /// ou, si <paramref name="width"/> est positif, de largeur <paramref name="width"/> (rochers sur l'emprise de l'obstacle), ou, si
        /// <paramref name="natural"/>, à sa taille réelle quand elle est plausible (plantes) ; null sans catalogue ou sans modèle.
        /// </summary>
        public static GameObject Decor(Transform parent, StyleSlot slot, string id, Vector3 center, float height, float width = 0f, bool natural = false)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            GameObject prefab = catalog != null ? catalog.Model(slot, id) : null;
            if (prefab == null) return null;
            GameObject look = Fit(prefab, height, width, id, natural, out float bottom, out GameObject model);
            float k = look.transform.localScale.y;
            look.name = id + " (essai de style)";
            look.transform.SetParent(parent, false);
            look.transform.position = new Vector3(center.x, center.y - bottom * k, center.z);   // V2.24 : posé à la hauteur demandée (le sol affiché)
            look.transform.rotation = Quaternion.Euler(0f, StyleRules.Variant(id, 360), 0f);
            return look;
        }

        /// <summary>
        /// Copie du modèle, sans collision, à l'échelle voulue ; <paramref name="bottom"/> : bas du modèle à l'échelle 1 ;
        /// <paramref name="model"/> : la copie, posée dans le support rendu.
        /// <para>
        /// Essai de Damien du 26 octobre 2026 (le chevalier, les loups et les sangliers restaient invisibles) : le modèle importé garde la
        /// rotation et l'échelle de sa racine (un modèle venu de Blender est redressé par elle) ; il est posé dans un support vide, et c'est
        /// le support qu'on met à l'échelle, place et tourne. Les maillages animés sont calculés même hors champ (pas de disparition après
        /// la mise à l'échelle).
        /// </para>
        /// <para>
        /// Essai réaliste : un élément de décor (<paramref name="part"/> non nul) tiré d'un modèle de Poly Haven, livré en lot de variantes
        /// avec leurs niveaux de détail, n'en garde qu'une, choisie d'après l'identifiant, ramenée au centre du support
        /// (<see cref="StyleRules.KeepParts"/>). <paramref name="natural"/> : taille réelle si elle est plausible
        /// (<see cref="StyleRules.NaturalScale"/>), légèrement variée.
        /// </para>
        /// </summary>
        internal static GameObject Fit(GameObject prefab, float height, float width, string part, bool natural, out float bottom, out GameObject model,
            bool center = false)
        {
            var look = new GameObject(prefab.name + " (essai de style)");
            model = Object.Instantiate(prefab, look.transform, false);
            foreach (Collider c in look.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            foreach (SkinnedMeshRenderer skin in look.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.updateWhenOffscreen = true;
            Wave5View.Fix(look, prefab.name, null);   // sous-lot V2.11 : plumes du corbeau animé, réglages de la 5e vague
            Renderer[] renderers = look.GetComponentsInChildren<Renderer>();
            bool lot = false;
            if (part != null && renderers.Length > 1)
            {
                var names = new List<string>();
                foreach (Renderer r in renderers) names.Add(r.gameObject.name);
                IReadOnlyList<int> keep = StyleRules.KeepParts(prefab.name, names, part);
                if (keep != null && keep.Count > 0 && keep.Count < renderers.Length)
                {
                    renderers = Keep(look, model, renderers, keep);
                    lot = true;
                }
            }
            bool any = false;
            Bounds bounds = default;
            foreach (Renderer r in renderers)
            {
                if (!any) bounds = r.bounds;
                else bounds.Encapsulate(r.bounds);
                any = true;
            }
            bottom = any ? bounds.min.y : 0f;
            float size = any ? bounds.size.y : 0f;
            // Sous-lot V2.9 : une bête est ramenée au centre de son corps (le sanglier de Hanabi_Map et le lièvre de Pneshik sont posés loin
            // de leur origine dans leur fichier) : elle tourne sur elle-même et reste sous sa barre de vie.
            if (center && any) model.transform.localPosition -= new Vector3(bounds.center.x, 0f, bounds.center.z);
            float k;
            if (width > 0f && any) k = (float)StyleRules.Scale(Mathf.Max(bounds.size.x, bounds.size.z), width);
            else if (natural) k = (float)StyleRules.NaturalScale(size, height) * (0.85f + 0.003f * StyleRules.Variant(part ?? prefab.name, 100));
            else k = (float)StyleRules.Scale(size, height);
            look.transform.localScale = new Vector3(k, k, k);
            if (Logged.Add(prefab.name))
                Debug.Log("Essai de style : " + prefab.name + " (hauteur importée " + size + " m, largeur " + (any ? Mathf.Max(bounds.size.x, bounds.size.z) : 0f)
                    + " m, bas " + bottom + ", échelle " + k + (lot ? ", une variante du lot" : "") + ")");
            return look;
        }

        /// <summary>
        /// Ne montre que les pièces <paramref name="keep"/> du modèle (une variante d'un lot de Poly Haven, un tronçon du ponton), ramenées au
        /// centre du support ; rend leurs rendus.
        /// </summary>
        private static Renderer[] Keep(GameObject look, GameObject model, Renderer[] renderers, IReadOnlyList<int> keep)
        {
            // Les niveaux de détail importés ne choisissent plus : seule la pièce gardée s'affiche.
            foreach (LODGroup group in look.GetComponentsInChildren<LODGroup>()) group.enabled = false;
            var kept = new List<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
                if (keep.Contains(i)) kept.Add(renderers[i]);
                else renderers[i].gameObject.SetActive(false);
            Bounds piece = kept[0].bounds;
            foreach (Renderer r in kept) piece.Encapsulate(r.bounds);
            Vector3 center = piece.center;
            model.transform.localPosition = model.transform.localPosition - new Vector3(center.x, 0f, center.z);
            return kept.ToArray();
        }

        /// <summary>Boîte des rendus actifs d'un objet (dans le monde) ; false s'il n'en a aucun.</summary>
        public static bool VisibleBounds(GameObject go, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.gameObject.activeInHierarchy) continue;
                if (!any) bounds = r.bounds;
                else bounds.Encapsulate(r.bounds);
                any = true;
            }
            return any;
        }

        /// <summary>
        /// Essai réaliste (27 octobre 2026) : objet de décor du catalogue (<see cref="StyleProp"/>) posé au sol en <paramref name="at"/>,
        /// tourné de <paramref name="yaw"/> degrés, à sa taille réelle multipliée par <paramref name="scale"/> (et par l'échelle du
        /// catalogue) ; <paramref name="oneVariant"/> : une seule variante d'un lot de Poly Haven (les pervenches). Null sans modèle.
        /// </summary>
        public static GameObject Prop(Transform parent, StyleProp kind, string id, Vector3 at, float yaw, float scale = 1f, bool oneVariant = false)
        {
            // Lot C (16 novembre 2026) : le modèle Tripo de ce décor (foyer, marteau, tonneau, caisse de la forge), à l'échelle réelle.
            string lotC = LotCModels.ForVillage("prop/" + kind, id);
            // Relecture de la PR #197 : l'échelle demandée et « une seule variante » valent aussi pour lui.
            GameObject own = lotC != null ? LotCLook.Place(parent, lotC, id, at, yaw, scale) : null;
            if (own != null)
            {
                if (oneVariant) LotCLook.OneVariant(own, id);
                return own;
            }
            StyleCatalog catalog = StyleCatalog.Loaded;
            PropLook prop = catalog != null ? catalog.Prop(kind) : null;
            if (prop == null) return null;
            var look = new GameObject(id + " (essai de style)");
            GameObject model = Object.Instantiate(prop.Model, look.transform, false);
            foreach (Collider c in look.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            Renderer[] renderers = look.GetComponentsInChildren<Renderer>();
            if (oneVariant && renderers.Length > 1)
            {
                var names = new List<string>();
                foreach (Renderer r in renderers) names.Add(r.gameObject.name);
                IReadOnlyList<int> keep = StyleRules.KeepParts(prop.Model.name, names, id);
                if (keep != null && keep.Count > 0 && keep.Count < renderers.Length) Keep(look, model, renderers, keep);
            }
            look.transform.SetParent(parent, false);
            look.transform.localScale = Vector3.one * scale * (prop.Scale > 0f ? prop.Scale : 1f);
            look.transform.rotation = Quaternion.Euler(0f, yaw + prop.Yaw, 0f);
            look.transform.position = at;
            Ground(look, at.y);
            return look;
        }

        /// <summary>
        /// Bâtiment du catalogue (le moulin de Sketchfab) posé sur une emprise carrée de <paramref name="width"/> mètres centrée en
        /// <paramref name="at"/> : ce qui touche le sol (la tour, pas les ailes qui dépassent) prend la largeur de l'emprise et y est centré ;
        /// son animation (les ailes du moulin) tourne en boucle s'il en a une. Null sans modèle.
        /// </summary>
        public static GameObject Building(Transform parent, StyleProp kind, string id, Vector3 at, float yaw, float width)
        {
            GameObject look = Prop(parent, kind, id, at, yaw);
            if (look == null) return null;
            // Le moulin de Sketchfab est livré avec sa version simplifiée posée à côté : seul l'exemplaire le plus détaillé reste.
            Renderer[] renderers = look.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 1)
            {
                var boxes = new List<(double, double, double, double, double, double)>();
                var detail = new List<int>();
                foreach (Renderer r in renderers)
                {
                    Bounds rb = r.bounds;
                    boxes.Add((rb.min.x, rb.min.y, rb.min.z, rb.max.x, rb.max.y, rb.max.z));
                    MeshFilter filter = r.GetComponent<MeshFilter>();
                    SkinnedMeshRenderer skin = r as SkinnedMeshRenderer;
                    Mesh mesh = filter != null ? filter.sharedMesh : skin != null ? skin.sharedMesh : null;
                    detail.Add(mesh != null ? mesh.vertexCount : 0);
                }
                IReadOnlyList<int> keep = StyleRules.Cluster(boxes, detail);
                if (keep.Count > 0 && keep.Count < renderers.Length) Keep(look, look.transform.GetChild(0).gameObject, renderers, keep);
            }
            if (Foot(look, out Bounds foot) && Mathf.Max(foot.size.x, foot.size.z) > 0.01f)
            {
                look.transform.localScale = look.transform.localScale * (width / Mathf.Max(foot.size.x, foot.size.z));
                Ground(look, at.y);
                Foot(look, out foot);
                look.transform.position += new Vector3(at.x - foot.center.x, 0f, at.z - foot.center.z);
            }
            foreach (Animation animation in look.GetComponentsInChildren<Animation>())
            {
                foreach (AnimationState state in animation) state.wrapMode = WrapMode.Loop;
                animation.Play();
            }
            return look;
        }

        /// <summary>Boîte des rendus actifs qui touchent le bas de l'objet (à 5 % de sa hauteur près) : la tour d'un moulin, sans ses ailes.</summary>
        private static bool Foot(GameObject look, out Bounds foot)
        {
            foot = default;
            if (!VisibleBounds(look, out Bounds all)) return false;
            bool any = false;
            foreach (Renderer r in look.GetComponentsInChildren<Renderer>())
            {
                if (!r.gameObject.activeInHierarchy || r.bounds.min.y > all.min.y + 0.05f * all.size.y) continue;
                if (!any) foot = r.bounds;
                else foot.Encapsulate(r.bounds);
                any = true;
            }
            return any;
        }

        /// <summary>Descend ou monte l'objet pour que le bas de ses rendus actifs soit à la hauteur <paramref name="y"/>.</summary>
        public static void Ground(GameObject look, float y)
        {
            if (VisibleBounds(look, out Bounds b)) look.transform.position += Vector3.up * (y - b.min.y);
        }

        /// <summary>Modèles déjà décrits dans le journal de Unity (une ligne par modèle, pour régler l'essai).</summary>
        private static readonly HashSet<string> Logged = new HashSet<string>();

        private static int _variant;

        /// <summary>
        /// Joue un son de l'essai (rien sans catalogue ou sans ce son). Essai réaliste 7 : une variante différente à chaque fois quand le
        /// catalogue en a plusieurs.
        /// </summary>
        /// <remarks>
        /// V2.54 (passe son) : sans fichier, le bruitage de synthèse (<see cref="SoundMixer.Synth"/>) ; volume des effets du mixage ; limite
        /// de voix et salves (<see cref="SoundMixer.TryStart"/>).
        /// </remarks>
        public static void Play(AudioSource source, StyleSound sound, float volume = 0.8f)
        {
            if (source == null) return;
            StyleCatalog catalog = StyleCatalog.Loaded;
            int variant = _variant++;
            AudioClip clip = catalog != null ? catalog.Sound(sound, variant) : null;
            if (clip == null) clip = SoundMixer.Synth(sound, variant);
            if (clip == null || !SoundMixer.TryStart(sound, clip.length)) return;
            source.PlayOneShot(clip, volume * SoundMixer.Gain(SoundBus.Effects));
        }
    }
}
