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

        /// <summary>V3.24.5 : invite de la touche d'action au champ qui brûle (« F : puiser un seau »…), ou null.</summary>
        public string? FireHint => World.InStoryZone && World.FireActionHere is FireAction a ? Text(a switch
        {
            FireAction.Fill => "text.v3245.feu.puiser",
            FireAction.Douse => "text.v3245.feu.jeter",
            _ => "text.v3245.feu.faucher",
        }) : null;

        /// <summary>V3.24.5 : la touche d'action servira au champ qui brûle (geste possible, ou case en feu à portée sans seau).</summary>
        public bool FireInReach => World.InStoryZone && World.NearFire;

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
        /// V3.24.5 : la pierre levée que la foudre frappe pendant cette minute du monde (orage sur la zone, éclair, joueur à moins de
        /// <see cref="StrikeSeen"/> du cercle), sa place en mètres ; null sinon. Le menhir est choisi par la minute (affichage déterministe).
        /// </summary>
        public (double X, double Z)? StoneStrike
        {
            get
            {
                if (!World.InStoryZone || World.Definition is null || !(Me is GroundVector p)) return null;
                WeatherState weather = World.Weather;
                if (!weather.Lightning || weather.Kind != WeatherKind.Storm) return null;
                Place? circle = World.Definition.Places.FirstOrDefault(x => x.Id == StoneCirclePlace);
                if (circle is null) return null;
                GroundVector center = new GroundVector(Fixed.FromRaw((circle.Min.X.Raw + circle.Max.X.Raw) / 2), Fixed.FromRaw((circle.Min.Z.Raw + circle.Max.Z.Raw) / 2));
                if (!Within(p, center, StrikeSeen)) return null;
                var stones = World.Definition.Setup.Space?.Obstacles.Where(o => o.Id.StartsWith(MenhirPrefix, System.StringComparison.Ordinal)).ToList();
                if (stones is null || stones.Count == 0) return null;
                long minute = WorldEventSchedule.Absolute(World.Zone.Time);
                SpaceObstacle s = stones[(int)(minute % stones.Count)];
                double x = s.Points.Average(q => q.X.Raw / 10000.0), z = s.Points.Average(q => q.Z.Raw / 10000.0);
                return (x, z);
            }
        }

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
