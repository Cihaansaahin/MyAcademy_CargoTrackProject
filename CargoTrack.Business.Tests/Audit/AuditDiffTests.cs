using CargoTrack.Business.Audit;
using CargoTrack.Business.Services.Concrete;
using CargoTrack.Business.Validators.AuditLogs;
using CargoTrack.DTO.AuditLogs;
using CargoTrack.Entity.Enums;

namespace CargoTrack.Business.Tests.Audit;

// Faz 13.3: eski/yeni değer karşılaştırması (AuditDiff) + İşlem Kayıtları filtre validator'ı
public class AuditDiffTests
{
    [Fact]
    public void Olusturma_EskiNull_HerAlanYeniVeDegismis()
    {
        var rows = AuditDiff.Compare(null, """{"TrackingNumber":"MYC-2026-000001","Status":"Created"}""");

        Assert.Equal(["TrackingNumber", "Status"], rows.Select(r => r.Field));
        Assert.All(rows, r => { Assert.Null(r.OldValue); Assert.True(r.Changed); });
        Assert.Equal("Created", rows[1].NewValue);   // string tırnaksız
    }

    [Fact]
    public void YeniNull_HerAlanEskideKalir()
    {
        var rows = AuditDiff.Compare("""{"Status":"Delivered"}""", null);

        var row = Assert.Single(rows);
        Assert.Equal("Delivered", row.OldValue);
        Assert.Null(row.NewValue);
        Assert.True(row.Changed);
    }

    [Fact]
    public void DegismeyenAlan_ChangedFalse_SiraOnceYeniSonraSadeceEski()
    {
        var rows = AuditDiff.Compare(
            """{"Old":1,"Status":"AtOriginBranch","CurrentBranchId":2}""",
            """{"CurrentBranchId":2,"Status":"AtTransferCenter","CurrentTransferCenterId":10}""");

        Assert.Equal(["CurrentBranchId", "Status", "CurrentTransferCenterId", "Old"], rows.Select(r => r.Field));
        Assert.False(rows[0].Changed);                       // 2 → 2
        Assert.True(rows[1].Changed);                        // durum değişti
        Assert.Equal("10", rows[2].NewValue);                // sayı metin olarak
        Assert.Null(rows[2].OldValue);
        Assert.Null(rows[3].NewValue);                       // sadece eskide
    }

    [Fact]
    public void IcIceNesneVeDizi_HamJsonOlarakGosterilir_NullDegerNull()
    {
        var rows = AuditDiff.Compare(null, """{"Address":{"City":"İzmir"},"Tags":[1,2],"Note":null,"Paid":true}""");

        Assert.Equal("""{"City":"İzmir"}""", rows[0].NewValue);
        Assert.Equal("[1,2]", rows[1].NewValue);
        Assert.Null(rows[2].NewValue);
        Assert.Equal("true", rows[3].NewValue);
    }

    [Theory]
    [InlineData("{bozuk json", """{"Status":"Created"}""")]
    [InlineData("[1,2,3]", null)]                          // nesne değil
    public void GecersizJson_TekHamSatir_ExceptionYok(string? oldJson, string? newJson)
    {
        var row = Assert.Single(AuditDiff.Compare(oldJson, newJson));

        Assert.Equal(AuditDiff.RawField, row.Field);
        Assert.Equal(oldJson, row.OldValue);
        Assert.Equal(newJson, row.NewValue);
        Assert.True(row.Changed);
    }

    [Fact]
    public void TurkceKarakter_KacisliYazilsaDaOkunurGelir()
    {
        // Yazan taraf (AuditLogService.Serialize) Türkçe karakteri kaçırmaz; eski/elle yazılmış kayıt \u ile gelse de okunur
        var rows = AuditDiff.Compare("""{"Description":"Şube değişti"}""", AuditLogService.Serialize(new { Description = "Şube değişti" }));

        var row = Assert.Single(rows);
        Assert.Equal("Şube değişti", row.OldValue);
        Assert.Equal("Şube değişti", row.NewValue);
        Assert.False(row.Changed);
    }

    [Fact]
    public void IkisiDeNull_BosListe()
        => Assert.Empty(AuditDiff.Compare(null, null));

    // ---- Filtre validator'ı (bugün = 3 Aralık 2026) ----

    private static readonly AuditLogFilterDtoValidator Validator = new(new FixedTimeProvider(new DateTime(2026, 12, 3, 10, 0, 0)));

    [Fact]
    public void Filtre_BosGecerli_KayitNoTekBasinaGecersiz()
    {
        Assert.True(Validator.Validate(new AuditLogFilterDto()).IsValid);
        Assert.False(Validator.Validate(new AuditLogFilterDto { EntityId = 5 }).IsValid);
        Assert.True(Validator.Validate(new AuditLogFilterDto { EntityName = "Cargo", EntityId = 5 }).IsValid);
    }

    [Fact]
    public void Filtre_TarihVeIslemTuruKurallari()
    {
        Assert.False(Validator.Validate(new AuditLogFilterDto { From = new DateTime(2026, 12, 2), To = new DateTime(2026, 12, 1) }).IsValid);
        Assert.False(Validator.Validate(new AuditLogFilterDto { From = new DateTime(2025, 1, 1) }).IsValid);   // 366 günü aşar
        Assert.False(Validator.Validate(new AuditLogFilterDto { ActionType = (AuditActionType)99 }).IsValid);
    }

    private sealed class FixedTimeProvider(DateTime localNow) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
        public override DateTimeOffset GetUtcNow() => new(localNow, TimeSpan.Zero);
    }
}
