using CargoTrack.Business.Reports;
using CargoTrack.Business.Validators.Reports;
using CargoTrack.DTO.Reports;

namespace CargoTrack.Business.Tests.Reports;

// Faz 13.2: rapor aralığı, oran, günlük ortalama, süre metni + aralık validator'ı
public class ReportMathTests
{
    private static readonly DateTime Today = new(2026, 12, 3);

    [Fact]
    public void Aralik_IkisiDeBossa_BugunDahilSon30Gun()
    {
        var p = ReportMath.Normalize(null, null, Today.AddHours(14));

        Assert.Equal(new DateTime(2026, 11, 4), p.From);
        Assert.Equal(Today, p.To);
        Assert.Equal(new DateTime(2026, 12, 4), p.ToExclusive);   // yarı açık üst sınır: yarın 00:00
        Assert.Equal(30, p.DayCount);
    }

    [Fact]
    public void Aralik_GelecekBitisBugüneKirpilir_SaatAtilir()
    {
        var p = ReportMath.Normalize(new DateTime(2026, 12, 1, 15, 30, 0), new DateTime(2027, 1, 10), Today);

        Assert.Equal(new DateTime(2026, 12, 1), p.From);
        Assert.Equal(Today, p.To);
        Assert.Equal(3, p.DayCount);
    }

    [Fact]
    public void Aralik_SadeceBitisVarsa_Ondan30GunGeri()
    {
        var p = ReportMath.Normalize(null, new DateTime(2026, 6, 30), Today);

        Assert.Equal(new DateTime(2026, 6, 1), p.From);
        Assert.Equal(30, p.DayCount);
    }

    [Theory]
    [InlineData("2026-12-01", "2026-12-01", 1)]
    [InlineData("2026-11-01", "2026-11-30", 30)]
    [InlineData("2024-02-28", "2024-03-01", 3)]   // artık yıl
    public void GunSayisi_IkiUcDahil(string from, string to, int expected)
        => Assert.Equal(expected, ReportMath.DayCount(DateTime.Parse(from), DateTime.Parse(to)));

    [Fact]
    public void Oran_Payda0IseNull_DegilseDortBasamak()
    {
        Assert.Null(ReportMath.Ratio(0, 0));
        Assert.Equal(0m, ReportMath.Ratio(0, 5));
        Assert.Equal(0.3333m, ReportMath.Ratio(1, 3));
    }

    [Fact]
    public void GunlukOrtalama_IkiBasamak()
    {
        Assert.Equal(3.33m, ReportMath.DailyAverage(100, 30));
        Assert.Equal(0m, ReportMath.DailyAverage(5, 0));
    }

    [Theory]
    [InlineData(null, "-")]
    [InlineData(0.4, "1 saatten az")]
    [InlineData(5.5, "6 saat")]
    [InlineData(48.0, "2 gün")]
    [InlineData(53.6, "2 gün 6 saat")]
    public void SureMetni(double? hours, string expected)
        => Assert.Equal(expected, ReportMath.FormatDuration(hours));

    // ---- Validator (bugün = 3 Aralık 2026, sabit saat) ----

    private static readonly ReportFilterDtoValidator Validator = new(new FixedTimeProvider(Today.AddHours(10)));

    [Fact]
    public void Validator_BosFiltreGecerli()
        => Assert.True(Validator.Validate(new ReportFilterDto()).IsValid);

    [Fact]
    public void Validator_GelecekBitisGecerli_KirpilacakOlan()
        => Assert.True(Validator.Validate(new ReportFilterDto { From = Today.AddDays(-5), To = Today.AddDays(10) }).IsValid);

    [Fact]
    public void Validator_BaslangicBitistenSonraOlamaz()
        => Assert.False(Validator.Validate(new ReportFilterDto { From = Today.AddDays(-1), To = Today.AddDays(-3) }).IsValid);

    [Fact]
    public void Validator_BaslangicGelecekteOlamaz()
        => Assert.False(Validator.Validate(new ReportFilterDto { From = Today.AddDays(1) }).IsValid);

    [Fact]
    public void Validator_EnFazla366Gun()
    {
        Assert.True(Validator.Validate(new ReportFilterDto { From = Today.AddDays(-365), To = Today }).IsValid);
        Assert.False(Validator.Validate(new ReportFilterDto { From = Today.AddDays(-366), To = Today }).IsValid);
        // Personel filtresi de aynı kurallardan geçer (türetilmiş tip)
        Assert.False(Validator.Validate(new EmployeeReportFilterDto { From = Today.AddDays(-400) }).IsValid);
    }

    private sealed class FixedTimeProvider(DateTime localNow) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public override DateTimeOffset GetUtcNow() => new(localNow, TimeSpan.Zero);
    }
}
