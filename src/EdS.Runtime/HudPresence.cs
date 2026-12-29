using System;
using System.Collections.Generic;
using EdS.Domain.Space;
using EdS.Simulation.Engine;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.26.1 : ce qui s'efface de l'interface en promenade. Ce qui n'est pas ici ne passe jamais par la règle et reste affiché comme avant :
    /// cible et coup annoncé, vie basse (bords rouges), état du monde (crue, événement, minuteur), annonces, indication d'action, mort, course
    /// héroïque, niveau gagné, repères de l'objectif.
    /// </summary>
    public enum HudElement
    {
        /// <summary>Vie et endurance.</summary>
        Vitals,

        /// <summary>Barre de compétences.</summary>
        Skills,

        /// <summary>Case de la Résonance et Charges.</summary>
        Resonance,

        /// <summary>Ligne de la garde et des altérations.</summary>
        Guard,

        /// <summary>Panneau du compagnon.</summary>
        Companion,

        /// <summary>Boussole et heure : discrètes, jamais absentes.</summary>
        Compass,

        /// <summary>Nom du lieu et ligne zone, fête, marché, Nuit Rouge.</summary>
        Place,

        /// <summary>Petite carte : discrète, jamais absente (l'étoile de la quête garde toute sa force).</summary>
        MiniMap,

        /// <summary>Texte de l'étape de la quête suivie ; son titre reste.</summary>
        QuestText,

        /// <summary>Noms au-dessus des têtes, tous montrés ; effacé : <see cref="HudPresence.NameOpacity"/> choisit lesquels.</summary>
        Names,

        /// <summary>Titre de guilde au-dessus du héros.</summary>
        HeroTitle,
    }

    /// <summary>V3.26.1 : la situation d'une image, lue par <see cref="HudPresence.Update"/>.</summary>
    public struct HudSituation
    {
        /// <summary>Réglage « toujours visible », ou hors de l'aventure (entraînement, réseau) : rien ne s'efface.</summary>
        public bool AlwaysVisible;

        /// <summary>Commandes au doigt : ce qui se touche (compétences, compagnon) reste visible.</summary>
        public bool Touch;

        /// <summary>Un ennemi est engagé.</summary>
        public bool Fighting;

        /// <summary>Un ennemi est proche, même calme.</summary>
        public bool EnemyNear;

        /// <summary>Le joueur demande tout (Alt tenu, pause).</summary>
        public bool Reveal;

        /// <summary>Dialogue, étal, livre ou scène ouverts.</summary>
        public bool Reading;

        /// <summary>V3.25.7 : une cérémonie se joue : rien ne reste par-dessus elle, quel que soit le réglage (sauf si le joueur demande tout).</summary>
        public bool Staged;

        /// <summary>Vie ou endurance pas pleine, repos, mort.</summary>
        public bool VitalsBusy;

        /// <summary>Compétence en recharge, demandée ou sous la souris.</summary>
        public bool SkillsBusy;

        /// <summary>Garde levée, parade, altération en cours.</summary>
        public bool GuardBusy;

        /// <summary>Menu des ordres ouvert, compagnon blessé, à terre ou sans place.</summary>
        public bool CompanionBusy;

        /// <summary>Au moins une Charge de Rempart : elles restent visibles tant qu'il y en a.</summary>
        public bool ChargesBusy;

        /// <summary>Nuit Rouge en cours ou annoncée (<see cref="AdventureSession.MoonAlert"/>) : la ligne qui la dit ne s'efface pas.</summary>
        public bool Alert;

        /// <summary>
        /// Lit le héros et les combattants de sa session : barres, garde, recharges, Charges, compagnons à lui blessés, ennemis engagés ou proches.
        /// <paramref name="seen"/> : ce combattant est-il à l'écran (un ennemi calme caché ne trahit pas sa présence ; un ennemi engagé compte
        /// toujours) ? Ajoute aux besoins déjà connus, n'en retire aucun ; rien d'alloué.
        /// </summary>
        public void Observe(PlayerState player, IReadOnlyList<OtherState> others, string? playerId, Func<string, bool> seen)
        {
            CombatantView me = player.View;
            VitalsBusy |= me.IsDead || me.Health < me.MaxHealth || me.Endurance < me.MaxEndurance;
            GuardBusy |= me.Guarding || me.ParryOpen || player.ParryRecoverySeconds > 0 || me.States.Count > 0;
            ChargesBusy |= player.RampartChargesMax > 0 && me.RampartCharges > 0;
            for (int i = 0; i < player.Slots.Count; i++) SkillsBusy |= player.Slots[i].RemainingSeconds > 0.05 && player.Slots[i].CooldownSeconds > 0;
            for (int i = 0; i < others.Count; i++)
            {
                OtherState o = others[i];
                CombatantView v = o.View;
                if (!v.IsPresent) continue;
                if (!o.IsEnemy)
                {
                    CompanionBusy |= playerId != null && v.CompanionOwner == playerId && (v.IsDead || v.Health < v.MaxHealth);
                    continue;
                }
                if (v.IsDead) continue;
                if (!(v.Position is GroundVector at) || !(me.Position is GroundVector from))
                {
                    Fighting |= v.Engaged;   // sans place connue : au plus sûr
                    continue;
                }
                double dx = (at.X.Raw - from.X.Raw) / 10000.0, dz = (at.Z.Raw - from.Z.Raw) / 10000.0;
                Fighting |= v.Engaged && Within(dx, dz, HudPresence.FightRange);
                EnemyNear |= Within(dx, dz, v.Health == null ? HudPresence.DummyNearRange : HudPresence.EnemyNearRange) && seen(o.Id);
            }
        }

        /// <summary>Un ennemi visible d'un secteur voisin (hors de la session du héros), à (<paramref name="dx"/>, <paramref name="dz"/>) mètres du héros.</summary>
        public void ObserveNeighbour(double dx, double dz) => EnemyNear |= Within(dx, dz, HudPresence.EnemyNearRange);

        private static bool Within(double dx, double dz, double range) => dx * dx + dz * dz <= range * range;
    }

    /// <summary>
    /// V3.26.1 (décision de Damien du 29 décembre 2026 : « un HUD qui s'efface ») : l'opacité de chaque élément de l'interface selon la situation,
    /// sans Unity. Un élément dont on a besoin apparaît tout de suite, entier ; le calme revenu, il attend quelques secondes puis s'efface en
    /// douceur. En combat ou près d'un ennemi, tout est là. Aucune allocation après la création. Affichage seulement.
    /// </summary>
    public sealed class HudPresence
    {
        /// <summary>Durée (s) d'un effacement complet, en promenade et sous un dialogue ou un étal.</summary>
        public const float FadeSeconds = 0.8f, ReadingFadeSeconds = 0.3f;

        /// <summary>Plus longue image comptée (s) : un chargement ne mange pas le temps de lecture d'une nouvelle étape.</summary>
        public const float LongestStep = 0.25f;

        /// <summary>Sous cette opacité, un nom n'est pas dessiné (et ne prend la place d'aucun autre).</summary>
        public const float NameFloor = 0.05f;

        /// <summary>Un ennemi calme compte comme proche en deçà (m) ; un mannequin ou un piège (sans points de vie), de tout près seulement.</summary>
        public const double EnemyNearRange = 22.0, DummyNearRange = 6.0;

        /// <summary>Un ennemi engagé compte comme un combat en deçà (m).</summary>
        public const double FightRange = 45.0;

        private static readonly int Count = Enum.GetValues(typeof(HudElement)).Length;

        private readonly float[] _opacity = new float[Count];
        private readonly float[] _hold = new float[Count];

        public HudPresence() => ShowAll();

        /// <summary>Opacité de l'élément (0 : effacé ; 1 : entier).</summary>
        public float this[HudElement element] => _opacity[(int)element];

        /// <summary>Part de l'élément au-dessus de son repos (0 : au repos ; 1 : entier), pour ce qui ne disparaît pas complètement.</summary>
        public float Strength(HudElement element)
        {
            float rest = Rest(element);
            return rest >= 1f ? 1f : Math.Max(0f, (_opacity[(int)element] - rest) / (1f - rest));
        }

        /// <summary>Opacité en promenade tranquille.</summary>
        public static float Rest(HudElement element)
        {
            switch (element)
            {
                case HudElement.Compass: return 0.92f;   // texte : lisible sur la neige grâce à son contour (HudContrast, testé)
                case HudElement.MiniMap: return 0.7f;
                default: return 0f;
            }
        }

        /// <summary>Secondes de calme avant l'effacement (le temps de lire, pour un texte).</summary>
        public static float Hold(HudElement element)
        {
            switch (element)
            {
                case HudElement.QuestText: return 9f;
                case HudElement.Place: return 6f;
                case HudElement.Compass: return 5f;
                case HudElement.Skills:
                case HudElement.Companion:
                case HudElement.MiniMap:
                case HudElement.HeroTitle: return 4f;
                case HudElement.Names: return 1.5f;
                default: return 3f;
            }
        }

        /// <summary>L'élément est-il nécessaire dans cette situation ?</summary>
        public static bool Needed(HudElement element, in HudSituation s)
        {
            if (s.AlwaysVisible || s.Fighting || s.EnemyNear || s.Reveal) return true;
            switch (element)
            {
                case HudElement.Vitals: return s.VitalsBusy;
                case HudElement.Skills: return s.Touch || s.SkillsBusy;
                case HudElement.Resonance: return s.ChargesBusy;
                case HudElement.Guard: return s.GuardBusy;
                case HudElement.Companion: return s.Touch || s.CompanionBusy;
                case HudElement.Place: return s.Alert;
                default: return false;
            }
        }

        /// <summary>
        /// Ce qui se lit avec le monde (boussole, lieu, carte, quête) : un dialogue le cache déjà ou le laisse en l'état ; son temps de lecture
        /// attend la fin du dialogue (une étape de quête change presque toujours pendant qu'on parle).
        /// </summary>
        private static bool Waits(HudElement element) =>
            element == HudElement.Compass || element == HudElement.Place || element == HudElement.MiniMap || element == HudElement.QuestText;

        /// <summary>Tout est montré, avec son temps de lecture (début de partie).</summary>
        public void ShowAll()
        {
            for (int i = 0; i < Count; i++) News((HudElement)i);
        }

        /// <summary>Du nouveau dans cet élément (étape de quête, lieu, tombée de la nuit, ordre…) : entier tout de suite, puis le temps de le lire.</summary>
        public void News(HudElement element)
        {
            if (!Staged) _opacity[(int)element] = 1f;   // V3.25.7 : pendant une cérémonie, il attend la fin pour se montrer
            _hold[(int)element] = Hold(element);
        }

        /// <summary>Avance de <paramref name="seconds"/> (temps réel de l'image) dans la situation <paramref name="s"/>.</summary>
        public void Update(in HudSituation s, float seconds)
        {
            float step = seconds > 0f ? Math.Min(seconds, LongestStep) : 0f;   // NaN et négatif : 0
            Staged = s.Staged && !s.Reveal && !s.Fighting;
            if (Staged)
            {
                // Tout s'efface, boussole et carte comprises ; le temps de lecture d'une nouvelle étape attend la fin.
                for (int i = 0; i < Count; i++) _opacity[i] = Math.Max(0f, _opacity[i] - step / ReadingFadeSeconds);
                return;
            }
            for (int i = 0; i < Count; i++)
            {
                var element = (HudElement)i;
                if (Needed(element, s))
                {
                    News(element);
                    continue;
                }
                if (s.Reading)
                {
                    if (Waits(element)) continue;
                    _hold[i] = 0f;
                }
                if (_hold[i] > 0f)
                {
                    _opacity[i] = 1f;   // V3.25.7 : annoncé pendant une cérémonie, il se montre après elle, le temps de le lire
                    _hold[i] -= step;
                    continue;
                }
                float rest = Rest(element);
                _opacity[i] = Math.Max(rest, _opacity[i] - (1f - rest) * step / (s.Reading ? ReadingFadeSeconds : FadeSeconds));
            }
        }

        /// <summary>V3.25.7 : une cérémonie se joue sous cette interface.</summary>
        public bool Staged { get; private set; }

        /// <summary>
        /// V3.25.7 : le nom de <paramref name="id"/> pendant un dialogue : celui de qui parle, entier ; les autres, absents. Pendant une cérémonie, aucun.
        /// </summary>
        public static float SpokenName(bool staged, string? speaker, string? id) => !staged && speaker != null && speaker == id ? 1f : 0f;

        /// <summary>
        /// Opacité d'un nom au-dessus d'une tête. <paramref name="names"/> : l'opacité de <see cref="HudElement.Names"/> (1 : tous, comme avant) ;
        /// <paramref name="useful"/> : la quête en cours demande de lui parler, il reste signalé. Sinon le nom vient quand on s'approche (entier à
        /// 3,5 m, absent à 6 m) ou quand on regarde vers lui : <paramref name="offCentre"/>, écart au milieu de l'écran en part de sa hauteur,
        /// et <paramref name="distance"/> jusqu'à 16 m. Continue partout : aucun clignotement.
        /// </summary>
        public static float NameOpacity(float names, bool useful, double distance, double offCentre)
        {
            if (useful || names >= 1f) return 1f;
            double near = Falling(distance, 3.5, 6.0);
            double gaze = Falling(Math.Abs(offCentre), 0.10, 0.18) * Falling(distance, 12.0, 16.0);
            return (float)Math.Max(Math.Max(0f, names), Math.Max(near, gaze));
        }

        /// <summary>1 jusqu'à <paramref name="full"/>, 0 à partir de <paramref name="none"/>, en ligne droite entre les deux (NaN : 0).</summary>
        private static double Falling(double value, double full, double none) =>
            value <= full ? 1.0 : value < none ? (none - value) / (none - full) : 0.0;
    }

    /// <summary>
    /// V3.26.1 (relecture indépendante de la PR #439) : Alt tenu pour tout remontrer, sans rester collé après Alt+Tab. Sans le focus, la touche ne
    /// compte pas ; au retour, elle ne compte qu'une fois vue relâchée, ou pressée de nouveau (le système peut garder l'ancien appui).
    /// </summary>
    public sealed class RevealKey
    {
        private bool _armed = true;

        /// <summary>La fenêtre a perdu le focus.</summary>
        public void Lost() => _armed = false;

        /// <summary>La touche demande-t-elle toute l'interface à cette image ?</summary>
        public bool Read(bool held, bool pressed, bool focused)
        {
            if (!focused) _armed = false;
            else if (pressed || !held) _armed = true;
            return _armed && held;
        }
    }

    /// <summary>
    /// V3.26.1 : contraste d'un texte sur un fond translucide posé sur la neige, mélange fait en espace linéaire comme dans le projet Unity (où
    /// un fond sombre à demi transparent laisse passer bien plus de blanc qu'en gamma). Formules de la charte WCAG : 4,5 au moins pour
    /// un texte qu'on lit, 3 pour un repère qu'on survole.
    /// </summary>
    public static class HudContrast
    {
        public const double Reading = 4.5, Glance = 3.0;

        /// <summary>Composante linéaire d'une composante sRGB (0 à 1).</summary>
        public static double Linear(double c) => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);

        /// <summary>Luminance linéaire d'une couleur sRGB (0 à 1 par composante).</summary>
        public static double Luminance(double r, double g, double b) => 0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b);

        /// <summary>
        /// Contraste d'un texte (luminance <paramref name="text"/>) sur un fond (<paramref name="panel"/>, opacité <paramref name="alpha"/>) posé
        /// sur la scène (<paramref name="scene"/>), le tout affiché à l'opacité <paramref name="shown"/>.
        /// </summary>
        public static double Ratio(double text, double panel, double alpha, double scene, double shown = 1.0)
        {
            double cover = alpha * shown, back = cover * panel + (1 - cover) * scene, front = shown * text + (1 - shown) * back;
            return (Math.Max(front, back) + 0.05) / (Math.Min(front, back) + 0.05);
        }
    }
}
