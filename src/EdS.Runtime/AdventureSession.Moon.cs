using System;
using System.Globalization;
using EdS.Data.Moon;
using EdS.Domain.Time;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.24.7 : la lune fendue telle que l'affichage la montre : phase, veille ou Nuit Rouge, teinte de la lune et force du rouge sur la
    /// nuit (de 0 à 1). Affichage seulement : le cœur juge la lune (<see cref="WorldSession.MoonSky"/>).
    /// </summary>
    public readonly struct MoonLook : IEquatable<MoonLook>
    {
        /// <summary>Une date est fournie (sans elle, la lune reste celle de toujours, blanche et pleine).</summary>
        public bool Known { get; }

        public MoonPhase Phase { get; }

        public MoonSky Sky { get; }

        /// <summary>Teinte de la lune (blanc bleuté, rose la veille, rouge sang la Nuit Rouge).</summary>
        public StyleTint Tint { get; }

        /// <summary>Force du rouge sur la lumière et la brume de la nuit (0 : aucune ; 1 : Nuit Rouge).</summary>
        public double Red { get; }

        /// <summary>Éclat de la lune (0 à 1) : la phase (nouvelle lune très pâle), toujours pleine la Nuit Rouge.</summary>
        public double Glow { get; }

        public MoonLook(bool known, MoonPhase phase, MoonSky sky, StyleTint tint, double red, double glow)
        {
            Known = known;
            Phase = phase;
            Sky = sky;
            Tint = tint;
            Red = red;
            Glow = glow;
        }

        public bool Equals(MoonLook other) => Known == other.Known && Phase == other.Phase && Sky == other.Sky && Red.Equals(other.Red) && Glow.Equals(other.Glow);
        public override bool Equals(object? obj) => obj is MoonLook m && Equals(m);
        public override int GetHashCode() => ((int)Phase * 3 + (int)Sky) * 2 + (Known ? 1 : 0);
    }

    /// <summary>
    /// V3.24.7 : réglages d'affichage de la lune fendue (propositions de Claude, à juger dans l'essai de Damien) : teintes de la lune, force
    /// du rouge de la nuit, éclat par phase.
    /// </summary>
    public static class MoonLooks
    {
        public static readonly StyleTint Ordinary = new StyleTint(0.86, 0.9, 1.0), Omen = new StyleTint(1.0, 0.62, 0.58), Red = new StyleTint(0.95, 0.16, 0.12);

        /// <summary>Teinte de la nuit (lumière ambiante, brume) une nuit de lune fendue, mêlée à la teinte de l'heure selon <see cref="MoonLook.Red"/>.</summary>
        public static readonly StyleTint NightTint = new StyleTint(1.0, 0.42, 0.38);

        /// <summary>Force du rouge la veille (la lune se teinte à peine) et la Nuit Rouge.</summary>
        public const double OmenRed = 0.15, RedNightRed = 1.0;

        /// <summary>Éclat de la lune par phase (nouvelle lune pâle, pleine lune entière).</summary>
        public static double GlowOf(MoonPhase phase)
        {
            int k = (int)phase;
            int fromFull = Math.Abs(k - (int)MoonPhase.Full);   // 0 (pleine) à 4 (nouvelle)
            return 1.0 - 0.2 * fromFull;
        }

        public static MoonLook Of(MoonPhase? phase, MoonSky sky)
        {
            if (!(phase is MoonPhase p)) return new MoonLook(false, MoonPhase.Full, MoonSky.Ordinary, Ordinary, 0, 1);
            return sky switch
            {
                MoonSky.Red => new MoonLook(true, MoonPhase.Full, sky, Red, RedNightRed, 1),
                MoonSky.Omen => new MoonLook(true, p, sky, Omen, OmenRed, GlowOf(p)),
                _ => new MoonLook(true, p, sky, Ordinary, 0, GlowOf(p)),
            };
        }
    }

    /// <summary>
    /// V3.24.7 (« Nuits de lune fendue ») : la lune de l'aventure pour l'affichage (ciel, ligne de l'écran, calendrier) et ses signes (la
    /// veille, la Nuit Rouge qui commence et qui finit), dits une fois à chaque changement.
    /// </summary>
    public sealed partial class AdventureSession
    {
        private MoonBook? _moonBook;

        /// <summary>Dernière lune annoncée (null : rien d'annoncé depuis l'ouverture de l'aventure).</summary>
        private MoonSky? _moonSaid;

        public MoonBook? MoonBook => _moonBook;

        /// <summary>Met le catalogue de la lune en jeu (aussi dans la session en cours) ; null : aucun.</summary>
        public void UseMoonBook(MoonBook? book)
        {
            _moonBook = book;
            World?.UseMoon(book);
        }

        /// <summary>La lune telle que le ciel la montre maintenant.</summary>
        public MoonLook MoonShown => MoonLooks.Of(World.MoonPhaseNow, World.MoonSky);

        /// <summary>La lune a changé (veille, Nuit Rouge, fin) : son signe, une fois ; au premier regard, seulement la veille ou la Nuit Rouge.</summary>
        private void MoonMessages(WorldSession world)
        {
            if (_moonBook is null || world.CivilUtcSeconds is null) return;
            MoonSky now = world.MoonSky;
            if (_moonSaid == now) return;
            MoonSky? before = _moonSaid;
            _moonSaid = now;
            if (now == MoonSky.Red) Say(_moonBook.RedSign);
            else if (before == MoonSky.Red) { if (_moonBook.EndSign != null) Say(_moonBook.EndSign); }
            else if (now == MoonSky.Omen && before != MoonSky.Omen) Say(_moonBook.OmenSign);
        }

        private static readonly string[] DayNames = { "lundi", "mardi", "mercredi", "jeudi", "vendredi", "samedi", "dimanche" };

        private static readonly string[] MonthNames =
            { "janvier", "février", "mars", "avril", "mai", "juin", "juillet", "août", "septembre", "octobre", "novembre", "décembre" };

        private static string Hour(CivilMoment m) => m.Minute % 60 == 0
            ? string.Format(CultureInfo.InvariantCulture, "{0} h", m.Minute / 60)
            : string.Format(CultureInfo.InvariantCulture, "{0} h {1:00}", m.Minute / 60, m.Minute % 60);

        /// <summary>Jours avant la Nuit Rouge où l'écran l'annonce déjà (« Nuit Rouge jeudi 7, 19 h »).</summary>
        public const int MoonLineDays = 7;

        /// <summary>
        /// Ligne de l'écran (à la suite du lieu et de la fête) : « Nuit Rouge » la nuit de lune fendue, « Nuit Rouge ce soir, 19 h » ou « demain
        /// soir », « Nuit Rouge jeudi 7, 19 h » dans la semaine (heure de Paris) ; null sinon, ou sans catalogue ni date.
        /// </summary>
        public string? MoonLine
        {
            get
            {
                if (_moonBook is null || !(World.CivilUtcNow is long now) || !(World.NextRedNight is RedNight next)) return null;
                if (World.MoonSky == MoonSky.Red) return Text("text.ui.v3247.lune.hud.rouge");
                if (next.Contains(now)) return Text("text.ui.v3247.lune.hud.rouge_nuit");
                if (next.StartUtc - now > MoonLineDays * 86400L) return null;
                CivilMoment today = ParisTime.ToLocal(now), start = ParisTime.ToLocal(next.StartUtc);
                long days = start.Date.DayNumber - today.Date.DayNumber;
                if (days == 0) return string.Format(CultureInfo.InvariantCulture, Text("text.ui.v3247.lune.hud.ce_soir"), Hour(start));
                if (days == 1) return string.Format(CultureInfo.InvariantCulture, Text("text.ui.v3247.lune.hud.demain"), Hour(start));
                return string.Format(CultureInfo.InvariantCulture, Text("text.ui.v3247.lune.hud.bientot"),
                    DayNames[start.Date.DayOfWeek] + " " + start.Date.Day.ToString(CultureInfo.InvariantCulture), Hour(start));
            }
        }

        /// <summary>
        /// Le calendrier : « Prochaine Nuit Rouge : jeudi 7 janvier 2027, de 19 h à 22 h 07 (heure de Paris). » (la Nuit Rouge en cours, sinon
        /// la prochaine), avec la phase de la lune ; null sans catalogue ni date.
        /// </summary>
        public string? MoonCalendarText
        {
            get
            {
                if (_moonBook is null || !(World.NextRedNight is RedNight next) || !(World.MoonPhaseNow is MoonPhase phase)) return null;
                CivilMoment start = ParisTime.ToLocal(next.StartUtc), end = ParisTime.ToLocal(next.EndUtc);
                string day = string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} {3}", DayNames[start.Date.DayOfWeek], start.Date.Day,
                    MonthNames[start.Date.Month - 1], start.Date.Year);
                return string.Format(CultureInfo.InvariantCulture, Text("text.ui.v3247.lune.calendrier"), Text("text.ui.v3247.lune.phase." + (int)phase),
                    day, Hour(start), Hour(end));
            }
        }
    }
}
