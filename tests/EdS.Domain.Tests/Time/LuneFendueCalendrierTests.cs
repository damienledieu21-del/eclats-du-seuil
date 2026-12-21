using System;
using EdS.Domain.Time;
using Xunit;

namespace EdS.Domain.Tests.Time;

/// <summary>
/// V3.24.7 (« Nuits de lune fendue ») : calendrier de la lune fendue, cycle de 25 h en vrai (décision de Damien du 31 octobre 2026), huit
/// phases, Nuit Rouge une fois par mois réel (décision 1 du 19 décembre 2026) : la pleine lune du premier cycle du mois (UTC) qui commence à
/// 18 h UTC, annoncée 24 h avant. Tests aux bornes et de propriétés, avec <see cref="DateTimeOffset"/> comme oracle.
/// </summary>
[Trait("Category", "Time")]
public class LuneFendueCalendrierTests
{
    private static long Utc(int y, int mo, int d, int h = 0, int mi = 0, int s = 0) =>
        new DateTimeOffset(y, mo, d, h, mi, s, TimeSpan.Zero).ToUnixTimeSeconds();

    [Fact]
    public void Cycle_de_25_heures_huit_phases_et_epoque()
    {
        Assert.Equal(90_000, LunarCalendar.CycleSeconds);
        Assert.Equal(11_250, LunarCalendar.PhaseSeconds);
        Assert.Equal(LunarCalendar.EpochUtc, Utc(2026, 10, 31));
        Assert.Equal(MoonPhase.Full, LunarCalendar.PhaseAt(LunarCalendar.EpochUtc));
        Assert.Equal(MoonPhase.WaxingGibbous, LunarCalendar.PhaseAt(LunarCalendar.EpochUtc - 1));
        Assert.Equal(MoonPhase.WaningGibbous, LunarCalendar.PhaseAt(LunarCalendar.EpochUtc + LunarCalendar.PhaseSeconds));
        Assert.Equal(MoonPhase.New, LunarCalendar.PhaseAt(LunarCalendar.EpochUtc - 4 * LunarCalendar.PhaseSeconds));
        Assert.Equal(MoonPhase.WaningCrescent, LunarCalendar.PhaseAt(LunarCalendar.EpochUtc + 4 * LunarCalendar.PhaseSeconds - 1));
        Assert.Equal(MoonPhase.New, LunarCalendar.PhaseAt(LunarCalendar.EpochUtc + 4 * LunarCalendar.PhaseSeconds));   // cycle suivant
        Assert.Equal(0, LunarCalendar.CycleAt(LunarCalendar.EpochUtc));
        Assert.Equal(1, LunarCalendar.CycleAt(LunarCalendar.EpochUtc + 4 * LunarCalendar.PhaseSeconds));
        Assert.Equal(-1, LunarCalendar.CycleAt(LunarCalendar.EpochUtc - 4 * LunarCalendar.PhaseSeconds - 1));
        // La pleine lune avance d'une heure chaque jour (25 h = 24 h + 1 h).
        for (long k = -500; k <= 500; k++)
            Assert.Equal(((k % 24) + 24) % 24 * 3600, ((LunarCalendar.FullMoonStart(k) % 86400) + 86400) % 86400);
    }

    [Fact]
    public void Nuits_rouges_connues_de_l_hiver_2026_2027()
    {
        Assert.Equal(Utc(2026, 12, 13, 18), LunarCalendar.RedNightOf(2026, 12).StartUtc);
        Assert.Equal(Utc(2027, 1, 7, 18), LunarCalendar.RedNightOf(2027, 1).StartUtc);   // 19 h à Paris
        Assert.Equal(Utc(2027, 2, 1, 18), LunarCalendar.RedNightOf(2027, 2).StartUtc);
        Assert.Equal(Utc(2027, 3, 23, 18), LunarCalendar.RedNightOf(2027, 3).StartUtc);   // la suivante de février (26) n'est pas la première du mois de mars
        RedNight jan = LunarCalendar.RedNightOf(2027, 1);
        Assert.Equal(Utc(2027, 1, 7, 21, 7, 30), jan.EndUtc);
        Assert.Equal(MoonPhase.Full, LunarCalendar.PhaseAt(jan.StartUtc));
        Assert.Equal(MoonPhase.Full, LunarCalendar.PhaseAt(jan.EndUtc - 1));
        Assert.Equal(MoonPhase.WaningGibbous, LunarCalendar.PhaseAt(jan.EndUtc));
        Assert.Equal(new CivilMoment(new CivilDate(2027, 1, 7), 19 * 60), ParisTime.ToLocal(jan.StartUtc));   // heure d'hiver
        Assert.Equal(20 * 60, ParisTime.ToLocal(LunarCalendar.RedNightOf(2027, 7).StartUtc).Minute);   // heure d'été : 20 h
    }

    [Fact]
    public void Une_nuit_rouge_par_mois_toujours_dans_le_mois_a_18_h_utc_de_1970_a_9999()
    {
        for (int year = 1970; year <= 9999; year += year < 2200 ? 1 : 97)
            for (int month = 1; month <= 12; month++)
            {
                RedNight r = LunarCalendar.RedNightOf(year, month);
                var start = DateTimeOffset.FromUnixTimeSeconds(r.StartUtc);
                Assert.Equal((year, month, 18, 0), (start.Year, start.Month, start.Hour, start.Minute));
                Assert.InRange(start.Day, 1, 25);   // 24 cycles = 25 jours : toujours tôt dans le mois
                Assert.Equal(LunarCalendar.PhaseSeconds, r.EndUtc - r.StartUtc);
                Assert.Equal(r.StartUtc, LunarCalendar.FullMoonStart(r.Cycle));
                // La première du mois : celle d'avant (25 jours plus tôt) est dans le mois d'avant.
                var before = DateTimeOffset.FromUnixTimeSeconds(LunarCalendar.FullMoonStart(r.Cycle - 24));
                Assert.True(before.Year * 12 + before.Month < year * 12 + month, $"{year}-{month}");
            }
        Assert.Throws<ArgumentOutOfRangeException>(() => LunarCalendar.RedNightOf(1969, 12));
        Assert.Throws<ArgumentOutOfRangeException>(() => LunarCalendar.RedNightOf(10000, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => LunarCalendar.RedNightOf(2027, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => LunarCalendar.RedNightOf(2027, 13));
    }

    [Fact]
    public void Prochaine_nuit_rouge_veille_et_nuit_rouge()
    {
        RedNight jan = LunarCalendar.RedNightOf(2027, 1);
        Assert.Equal(jan, LunarCalendar.NextRedNight(Utc(2026, 12, 21)));   // décembre est passée (le 13)
        Assert.Equal(jan, LunarCalendar.NextRedNight(Utc(2027, 1, 1)));
        Assert.Equal(jan, LunarCalendar.NextRedNight(jan.StartUtc));
        Assert.Equal(jan, LunarCalendar.NextRedNight(jan.EndUtc - 1));
        Assert.Equal(LunarCalendar.RedNightOf(2027, 2), LunarCalendar.NextRedNight(jan.EndUtc));
        Assert.Equal(LunarCalendar.RedNightOf(2027, 1), LunarCalendar.NextRedNight(LunarCalendar.RedNightOf(2026, 12).EndUtc));   // décembre finie : janvier
        Assert.True(LunarCalendar.IsRedNight(jan.StartUtc));
        Assert.True(LunarCalendar.IsRedNight(jan.EndUtc - 1));
        Assert.False(LunarCalendar.IsRedNight(jan.EndUtc));
        Assert.False(LunarCalendar.IsRedNight(jan.StartUtc - 1));
        Assert.True(LunarCalendar.IsOmen(jan.StartUtc - 1));
        Assert.True(LunarCalendar.IsOmen(jan.StartUtc - LunarCalendar.OmenSeconds));
        Assert.False(LunarCalendar.IsOmen(jan.StartUtc - LunarCalendar.OmenSeconds - 1));
        Assert.False(LunarCalendar.IsOmen(jan.StartUtc));
        // Une nuit du monde (projetée) qui touche la Nuit Rouge, par un bout ou l'autre.
        Assert.True(LunarCalendar.Touches(jan.StartUtc - 3000, jan.StartUtc + 1));
        Assert.False(LunarCalendar.Touches(jan.StartUtc - 3000, jan.StartUtc));
        Assert.True(LunarCalendar.Touches(jan.EndUtc - 1, jan.EndUtc + 3000));
        Assert.False(LunarCalendar.Touches(jan.EndUtc, jan.EndUtc + 3000));
        Assert.False(LunarCalendar.Touches(jan.StartUtc + 10, jan.StartUtc + 10));   // vide
        Assert.False(LunarCalendar.Touches(jan.StartUtc + 10, jan.StartUtc));
    }

    [Fact]
    public void Bornes_du_calendrier()
    {
        Assert.Equal(MoonPhase.LastQuarter, LunarCalendar.PhaseAt(LunarCalendar.MinUtc));   // (0 − époque + 4 phases) mod 25 h = 19 h 30 : phase 6
        Assert.Equal(LunarCalendar.RedNightOf(1970, 1), LunarCalendar.NextRedNight(LunarCalendar.MinUtc));
        Assert.Null(LunarCalendar.NextRedNight(LunarCalendar.MaxUtc));   // après la dernière de l'an 9999
        Assert.Null(LunarCalendar.NextRedNight(LunarCalendar.RedNightOf(9999, 12).EndUtc));
        Assert.False(LunarCalendar.IsRedNight(LunarCalendar.MaxUtc));
        Assert.False(LunarCalendar.IsOmen(LunarCalendar.MaxUtc));
        Assert.Throws<ArgumentOutOfRangeException>(() => LunarCalendar.PhaseAt(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => LunarCalendar.PhaseAt(LunarCalendar.MaxUtc + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => LunarCalendar.NextRedNight(long.MinValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => LunarCalendar.Touches(long.MaxValue, long.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RedNight(0, 10, 10));
    }

    [Fact]
    public void Propriete_chaque_instant_a_sa_phase_et_sa_prochaine_nuit_rouge()
    {
        var random = new Random(3247);
        for (int i = 0; i < 2000; i++)
        {
            long utc = (long)(random.NextDouble() * Utc(2100, 1, 1));
            MoonPhase phase = LunarCalendar.PhaseAt(utc);
            long into = utc - (LunarCalendar.FullMoonStart(LunarCalendar.CycleAt(utc)) - 4 * LunarCalendar.PhaseSeconds);
            Assert.InRange(into, 0, LunarCalendar.CycleSeconds - 1);
            Assert.Equal((int)(into / LunarCalendar.PhaseSeconds), (int)phase);
            RedNight next = LunarCalendar.NextRedNight(utc)!.Value;
            Assert.True(next.EndUtc > utc);
            Assert.True(next.StartUtc - utc < 51L * 86400, "au plus deux mois moins quelques jours d'écart");
            Assert.Equal(next.Contains(utc), LunarCalendar.IsRedNight(utc));
            Assert.Equal(MoonPhase.Full, LunarCalendar.PhaseAt(next.StartUtc));
        }
    }
}
