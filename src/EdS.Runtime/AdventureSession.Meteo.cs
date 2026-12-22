using System.Collections.Generic;
using System.Linq;
using EdS.Data.Seasons;
using EdS.Data.Zones;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.24.5 (« une météo qui compte », décision de Damien du 19 décembre 2026) : ce que l'aventure montre et fait de la foudre, de la crue
    /// et de l'incendie : la touche d'action au champ qui brûle (puiser, jeter, faucher) et aux épaves de la crue (fouiller), l'avertissement
    /// avant un gué en crue, les annonces quand la crue monte ou baisse, et ce que Unity dessine (cases du champ, eau des gués, éclair sur une
    /// pierre levée). Les règles sont dans le monde (<see cref="WorldSession"/>) ; ici, l'affichage et les messages.
    /// </summary>
    public sealed partial class AdventureSession
    {
        /// <summary>Cercle des pierres levées : lieu de la zone où la foudre frappe les menhirs (affichage).</summary>
        public const string StoneCirclePlace = "cercle_des_pierres_levees";

        /// <summary>Début de l'identifiant des menhirs du cercle (obstacles du scénario de la zone).</summary>
        public const string MenhirPrefix = "bloc_pierre_levee";

        /// <summary>Distance (m) au cercle sous laquelle la foudre frappe une pierre levée sous les yeux du joueur.</summary>
        public static readonly Fixed StrikeSeen = Fixed.FromInt(150);

        private bool? _floodSaid;
        private string? _fordWarned;
        private long _strikeSaidDay = -1;

        /// <summary>
        /// V3.24.5 : invite de la touche d'action au champ qui brûle, celle de ce que fera F (« F : puiser un seau »…, ou « Il te faut un seau :
        /// va au puits. » près d'une case en feu sans seau), ou null.
        /// </summary>
        public string? FireHint
        {
            get
            {
                if (!World.InStoryZone) return null;
                if (World.FireActionHere is FireAction a)
                    return Text(a == FireAction.Fill ? "text.v3245.feu.puiser" : a == FireAction.Douse ? "text.v3245.feu.jeter" : "text.v3245.feu.faucher");
                return World.FireNeedsBucket ? Text("text.v3245.feu.sans_seau") : null;
            }
        }

        /// <summary>
        /// V3.24.5 (relecture indépendante de la PR #409) : la touche d'action servira au champ qui brûle seulement si un geste est possible ou
        /// si une case en feu est à portée sans seau ; sinon elle sert au reste (portes, coffres, PNJ), même au milieu du champ.
        /// </summary>
        public bool FireInReach => World.InStoryZone && (World.FireActionHere != null || World.FireNeedsBucket);

        /// <summary>V3.24.5 : le geste au champ qui brûle ; un message dit ce qui s'est passé ou pourquoi c'est refusé.</summary>
        public bool ActOnFire()
        {
            FireAction? planned = World.FireActionHere;
            FireRefusal refusal = World.ActOnFire();
            switch (refusal)
            {
                case FireRefusal.None:
                    Say(planned == FireAction.Fill ? "text.v3245.feu.seau" : planned == FireAction.Douse ? "text.v3245.feu.eteint_case" : "text.v3245.feu.fauche");
                    return true;
                case FireRefusal.NoBucket: Say("text.v3245.feu.sans_seau"); break;
                case FireRefusal.BucketFull: Say("text.v3245.feu.seau_plein"); break;
                case FireRefusal.TooFar: Say("text.v3245.feu.loin"); break;
            }
            return false;
        }

        /// <summary>V3.24.5 : l'épave de la crue à portée (la plus proche), ou null.</summary>
        public WreckView? WreckInReach
        {
            get
            {
                if (!(Me is GroundVector p) || World.IsDefeated) return null;
                WreckView? best = null;
                long bestD = long.MaxValue;
                foreach (WreckView w in World.Wrecks)
                {
                    long d = Distance2(p, w.Wreck.At);
                    if (Within(p, w.Wreck.At, WorldSession.WreckReach) && d < bestD) { best = w; bestD = d; }
                }
                return best;
            }
        }

        /// <summary>V3.24.5 : invite de la touche d'action devant une épave, ou null.</summary>
        public string? WreckHint => WreckInReach is WreckView w ? string.Format(System.Globalization.CultureInfo.InvariantCulture, Text("text.v3245.epave.fouiller"), Text(w.Wreck.Name)) : null;

        /// <summary>V3.24.5 : fouille l'épave à portée ; un message dit ce qui s'est passé.</summary>
        public bool SearchWreck()
        {
            if (!(WreckInReach is WreckView w)) return false;
            WreckRefusal refusal = World.SearchWreck(w.Wreck.Id, out WreckView? found);
            if (refusal == WreckRefusal.None && found != null)
            {
                _dirty = true;
                Say("text.v3245.epave.trouvee", Text(found.Wreck.Name));
                if (found.Wreck.Xp > 0 || found.Wreck.Money > 0) Say("text.ui.event.reward", found.Wreck.Xp, MoneyText(found.Wreck.Money));
                foreach ((string item, int count) in found.Wreck.Items) Say("text.ui.reward", ItemName(item), count);
                return true;
            }
            if (refusal == WreckRefusal.Full) Say("text.v3245.epave.plein");
            else if (refusal == WreckRefusal.TooFar) Say("text.v3245.epave.loin");
            return false;
        }

        /// <summary>V3.24.5 : les gués en crue maintenant (leurs bandes d'eau, en mètres) ; vide hors crue ou ailleurs. Affichage seulement.</summary>
        public IReadOnlyList<IReadOnlyList<(double X, double Z)>> FloodedFords()
        {
            var list = new List<IReadOnlyList<(double X, double Z)>>();
            if (!World.InStoryZone || World.Seasons?.Flood is null || World.Definition?.Setup.Space is null || !World.Flooded) return list;
            foreach (Passage p in World.Definition.Passages)
                if (World.Seasons.FloodsPassage(p.Id) && World.Definition.Setup.Space.Obstacles.FirstOrDefault(o => o.Id == p.Obstacle) is SpaceObstacle o)
                    list.Add(o.Points.Select(q => (q.X.Raw / 10000.0, q.Z.Raw / 10000.0)).ToList());
            return list;
        }

        /// <summary>
        /// Essai du 22 décembre 2026 : le cours des crues de maintenant (<see cref="FloodCourse"/>), dans toute la rivière et pas seulement au gué ;
        /// vide hors crue. À demander quand <see cref="FloodedFords"/> change, pas à chaque image. Affichage seulement.
        /// </summary>
        public IReadOnlyList<FloodCourse> FloodCourses()
        {
            IReadOnlyList<IReadOnlyList<(double X, double Z)>> fords = FloodedFords();
            if (fords.Count == 0) return System.Array.Empty<FloodCourse>();
            return FloodCourse.Build(FloodCourse.Waters(World.Definition!.Setup.Space!.Obstacles), fords);
        }

        /// <summary>
        /// V3.24.5 : la pierre levée que la foudre frappe pendant cette minute du monde (orage sur la zone, éclair, joueur à moins de
        /// <see cref="StrikeSeen"/> du cercle), sa place en mètres ; null sinon. Le menhir est choisi par la minute (affichage déterministe).
        /// Relecture indépendante de la PR #409 : le cercle et ses menhirs sont gardés par zone, la réponse par minute du monde (lue à chaque image).
        /// </summary>
        public (double X, double Z)? StoneStrike
        {
            get
            {
                if (!World.InStoryZone || World.Definition is null || !(Me is GroundVector p)) return null;
                long minute = WorldEventSchedule.Absolute(World.Zone.Time);
                if (!ReferenceEquals(_strikeZone, World.Definition))
                {
                    _strikeZone = World.Definition;
                    _strikeStones.Clear();
                    _strikeCircle = null;
                    foreach (Place place in World.Definition.Places)
                        if (place.Id == StoneCirclePlace)
                            _strikeCircle = new GroundVector(Fixed.FromRaw((place.Min.X.Raw + place.Max.X.Raw) / 2), Fixed.FromRaw((place.Min.Z.Raw + place.Max.Z.Raw) / 2));
                    if (World.Definition.Setup.Space is CombatSpace space)
                        foreach (SpaceObstacle o in space.Obstacles)
                            if (o.Id.StartsWith(MenhirPrefix, System.StringComparison.Ordinal))
                            {
                                double x = 0, z = 0;
                                foreach (GroundVector q in o.Points) { x += q.X.Raw / 10000.0; z += q.Z.Raw / 10000.0; }
                                _strikeStones.Add((x / o.Points.Count, z / o.Points.Count));
                            }
                    _strikeMinute = -1;
                }
                if (!(_strikeCircle is GroundVector center) || _strikeStones.Count == 0 || !Within(p, center, StrikeSeen)) return null;
                if (minute == _strikeMinute) return _strikeAt;
                _strikeMinute = minute;
                WeatherState weather = World.Weather;
                _strikeAt = weather.Lightning && weather.Kind == WeatherKind.Storm ? _strikeStones[(int)(minute % _strikeStones.Count)] : ((double X, double Z)?)null;
                return _strikeAt;
            }
        }

        private ZoneDefinition? _strikeZone;
        private GroundVector? _strikeCircle;
        private readonly List<(double X, double Z)> _strikeStones = new List<(double X, double Z)>();
        private long _strikeMinute = -1;
        private (double X, double Z)? _strikeAt;

        /// <summary>
        /// V3.24.5 : à chaque tick de la partie : la crue qui monte ou baisse (dans la zone de l'histoire, dehors), l'avertissement avant un gué
        /// en crue (une fois par gué, jusqu'à s'en éloigner), la foudre sur les pierres levées (une fois par jour du monde).
        /// </summary>
        private void MeteoMessages(WorldSession world)
        {
            if (!world.InStoryZone || world.Definition is null || world.Definition.Indoor || world.Seasons?.Flood is null) { _fordWarned = null; }
            else
            {
                bool flooded = world.Flooded;
                if (_floodSaid is bool before && before != flooded) Say(flooded ? "text.v3245.crue.monte" : "text.v3245.crue.baisse");
                _floodSaid = flooded;
                string? near = world.FloodedFordNear;
                if (near != null && near != _fordWarned) Say("text.v3245.crue.gue");
                _fordWarned = near;
            }
            if (StoneStrike != null && world.Zone.Time.Day != _strikeSaidDay)
            {
                _strikeSaidDay = world.Zone.Time.Day;
                Say("text.v3245.foudre.pierres");
            }
        }
    }
}
