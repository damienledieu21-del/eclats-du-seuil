using System;
using EdS.Domain.Time;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Saisons (décisions de Damien du 14 et du 15 novembre 2026) : l'hôte fournit au cœur l'instant UTC (le cœur ne lit jamais d'horloge ;
    /// en multijoueur, le serveur fait foi), puis expose au rendu la saison et sa transition : globales de shader <c>_EdsSeasonTint</c>
    /// (teinte autour de 0,5 = neutre, force dans a), <c>_EdsSnow</c> (neige sur les faces tournées vers le haut), <c>_EdsIce</c> (glace du
    /// lac, de 0 à 1) et <c>_EdsSeason</c> (saison, transition adoucie, neige, glace). Les shaders d'herbe et de feuillage les lisent ; à 0
    /// (jamais posées), ils ne changent rien. Affichage seulement : aucune règle de combat ne lit la saison. En solo, le poste est l'hôte
    /// (<see cref="Sync"/>) ; en réseau, la date vient du serveur (<see cref="SyncServer"/>, protocole 6, sous-lot V2.44.1).
    /// </summary>
    public sealed class SeasonView
    {
        /// <summary>Intervalle entre deux instants fournis au cœur (secondes de jeu affiché).</summary>
        public const float ClockInterval = 30f;

        private static readonly int TintId = Shader.PropertyToID("_EdsSeasonTint"), SnowId = Shader.PropertyToID("_EdsSnow"),
            IceId = Shader.PropertyToID("_EdsIce"), SeasonId = Shader.PropertyToID("_EdsSeason"), PassId = Shader.PropertyToID("_EdsSnowPass");

        /// <summary>V2.29.2 : dernière saison montrée (pour les panoramas de l'horizon) ; <see cref="HasLook"/> faux tant que rien n'a été posé.</summary>
        public static SeasonLook Shown { get; private set; }

        public static bool HasLook { get; private set; }

        /// <summary>
        /// V3.23.15 : la glace de la saison du dehors (0 à 1), même à l'abri (<see cref="AdventureSession.OutsideIce"/>) : le rideau d'eau de la
        /// grotte de la cascade, vu de dedans, gèle avec la chute. 0 sans saison montrée.
        /// </summary>
        public static float OutsideIce { get; private set; }

        /// <summary>
        /// V3.24.5 (essais de la crue et de l'incendie, sauvegardes d'essai « crue » et « incendie ») : instant UTC d'essai (secondes) que l'hôte
        /// donne au cœur à la place de l'heure réelle (menu « Essais → Météo » de l'éditeur), avancé du temps joué depuis le choix ; null : l'heure
        /// réelle. Le menu le change en mode Jeu seulement ; rien n'est sauvegardé.
        /// </summary>
        public static long? TrialUtc { get; private set; }

        private static float _trialSince;

        /// <summary>V3.24.5 : impose (ou retire, null) la date d'essai ; elle part au cœur à l'image suivante.</summary>
        public static void SetTrialUtc(long? utc)
        {
            TrialUtc = utc;
            _trialSince = 0f;
            _trialChanged = true;
        }

        private static bool _trialChanged;

        private float _sinceClock = float.MaxValue;
        private bool _shown;
        private SeasonLook _last;

        public void Sync(AdventureSession adventure, float deltaTime)
        {
            _sinceClock += deltaTime;
            _trialSince += deltaTime;
            if (_sinceClock >= ClockInterval || _trialChanged)
            {
                _sinceClock = 0f;
                _trialChanged = false;
                // V3.24.5 : une date d'essai (menu « Essais → Météo ») passe avant l'heure réelle.
                long now = TrialUtc is long trial ? trial + (long)_trialSince : DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                adventure.SetCivilTime(now);   // l'hôte fournit la date, en UTC (le fuseau du téléphone n'y est pour rien)
            }
            OutsideIce = adventure.OutsideIce;   // V3.23.15
            Show(adventure.SeasonShown);
        }

        /// <summary>
        /// Sous-lot V2.44.1 (protocole 6, le serveur fait foi) : en partie en réseau, la saison vient de la date du serveur
        /// (<c>NetworkClient.ServerCivilNow</c>), jamais de l'horloge du poste. V3.23.15 : <paramref name="envers"/> vrai si l'aventure
        /// montrée est dans l'Envers (sans saisons : pas de glace du dehors).
        /// </summary>
        public void SyncServer(long serverUtcSeconds, bool envers)
        {
            SeasonState state = SeasonCalendar.AtUtc(serverUtcSeconds);
            // V3.23.17 (relecture indépendante de la PR #389) : la même règle qu'en solo : dans l'Envers, son automne figé (ni neige au sol,
            // ni teinte d'hiver, ni neige qui tombe).
            SeasonLook look = SeasonLook.Displayed(SeasonLook.Of(state), envers, false);
            OutsideIce = FrozenFallLooks.OutsideIce(state, envers);   // V3.23.15 : même règle qu'en solo (0 dans l'Envers)
            Show(look);
        }

        private void Show(SeasonLook look)
        {
            if (_shown && look.Equals(_last)) return;
            _shown = true;
            _last = look;
            Shown = look;
            HasLook = true;
            // V3.26.2 : un facteur (0,5 : rien ne change), pas une couleur : porté en lumière ici, il ne dépend pas de la conversion de Unity.
            StyleTint tint = LinearColor.SeasonFactor(look.R, look.G, look.B);
            Shader.SetGlobalVector(TintId, new Vector4((float)tint.R, (float)tint.G, (float)tint.B, look.Strength));
            // V3.23.26 : la neige fraîche posée par la chute, jamais moins que celle de la saison (plaine et col séparés).
            (float ground, float pass) = Ground(look);
            _sentGround = ground;
            _sentPass = pass;
            Shader.SetGlobalFloat(SnowId, ground);
            Shader.SetGlobalFloat(IceId, look.Ice);
            Shader.SetGlobalVector(SeasonId, new Vector4(look.Season, look.Blend, ground, look.Ice));
            // V2.44.3 : neige du col au-dessus de sa limite (quantité, limite, fondu), lue par l'herbe, le feuillage et la neige posée.
            Shader.SetGlobalVector(PassId, new Vector4(pass, look.SnowLine, SeasonLook.SnowBand, 0f));
        }

        /// <summary>V3.26.2 : neige montrée au sol de la plaine (0 à 1) : elle renvoie la lumière (<see cref="LightTable"/>).</summary>
        public static float GroundSnow => HasLook ? Mathf.Clamp01(_sentGround) : 0f;

        /// <summary>V2.44.3 : neige la plus forte montrée (plaine ou col) ; 0 : rien à couvrir. V3.23.26 : la neige fraîche posée comprise.</summary>
        public static float SnowShown
        {
            get
            {
                if (!HasLook) return 0f;
                (float ground, float pass) = Ground(Shown);
                return Mathf.Max(ground, pass);
            }
        }

        // --- V3.23.26 (décision de Damien du 19 décembre 2026 : la neige qui tombe se pose) ------------------------------------------------

        private static float _fresh, _sentGround, _sentPass;
        private static bool _outside;

        /// <summary>V3.23.26 : neige fraîche posée par la chute (0 à <see cref="SnowfallLooks.FreshCap"/>), affichage seulement.</summary>
        public static float FreshSnow => _fresh;

        /// <summary>
        /// Revue Codex de la PR #399 : neige montrée de la plaine (<c>_EdsSnow</c>, sans limite d'altitude) et du col (<c>_EdsSnowPass</c>, masquée
        /// sous sa limite par les shaders), chacune avec sa part de la neige fraîche (<see cref="SnowfallLooks.Ground"/>) : une chute au col
        /// ne blanchit jamais la plaine.
        /// </summary>
        private static (float Lowland, float Pass) Ground(SeasonLook look)
        {
            (double lowland, double pass) = SnowfallLooks.Ground(look, _fresh, _outside);
            return ((float)lowland, (float)pass);
        }

        /// <summary>
        /// V3.23.26 : chaque image, la neige qui tombe (<paramref name="falling"/>, 0 à 1, déjà nulle à l'abri) se pose en fine couche
        /// (<see cref="SnowfallLooks.Settle"/>) ; le sol la montre dehors, la plaine selon sa part de neige, le col dans sa globale (masque
        /// d'altitude des shaders), jamais moins que la neige de la saison. Les globales ne sont renvoyées que si la neige montrée bouge.
        /// </summary>
        public static void Settle(float falling, bool outside, float deltaTime)
        {
            _fresh = (float)SnowfallLooks.Settle(_fresh, falling, deltaTime);
            _outside = outside;
            if (!HasLook) return;
            (float ground, float pass) = Ground(Shown);
            SeasonLook look = Shown;
            if (Changed(ground, _sentGround))
            {
                _sentGround = ground;
                Shader.SetGlobalFloat(SnowId, ground);
                Shader.SetGlobalVector(SeasonId, new Vector4(look.Season, look.Blend, ground, look.Ice));
            }
            if (Changed(pass, _sentPass))
            {
                _sentPass = pass;
                Shader.SetGlobalVector(PassId, new Vector4(pass, look.SnowLine, SeasonLook.SnowBand, 0f));
            }
        }

        private static bool Changed(float now, float sent) => Mathf.Abs(now - sent) >= 0.004f || (now == 0f && sent != 0f);

        /// <summary>Remet les globales à zéro (le décor sans effet de saison).</summary>
        public static void Clear()
        {
            HasLook = false;
            OutsideIce = 0f;   // V3.23.15
            _fresh = 0f;   // V3.23.26 : la neige fraîche ne suit pas d'une aventure à l'autre
            _outside = false;   // relecture de la PR #399
            _sentGround = 0f;
            _sentPass = 0f;
            Shader.SetGlobalVector(TintId, new Vector4(0.5f, 0.5f, 0.5f, 0f));
            Shader.SetGlobalFloat(SnowId, 0f);
            Shader.SetGlobalFloat(IceId, 0f);
            Shader.SetGlobalVector(SeasonId, Vector4.zero);
            Shader.SetGlobalVector(PassId, Vector4.zero);
        }
    }
}
