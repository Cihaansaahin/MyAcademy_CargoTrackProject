using CargoTrack.Business.Users;
using CargoTrack.Business.Validators.Users;
using CargoTrack.DTO.Users;

namespace CargoTrack.Business.Tests.Users;

// FAZ 14.5b — Kullanıcılar ekranının koruma kuralları ve şifre sıfırlama formu.
public class UserAdminRulesTests
{
    // ---------------- pasifleştirme korumaları ----------------

    [Fact]
    public void CheckDeactivate_KendiHesabi_Reddedilir()
        => Assert.Equal(UserAdminRules.SelfDeactivationMessage,
            UserAdminRules.CheckDeactivate(actorUserId: 1, targetUserId: 1, targetIsAdmin: true, otherActiveAdminCount: 5));

    [Fact]
    public void CheckDeactivate_KendiHesabi_AdminOlmasaBileReddedilir()
        => Assert.Equal(UserAdminRules.SelfDeactivationMessage,
            UserAdminRules.CheckDeactivate(7, 7, targetIsAdmin: false, otherActiveAdminCount: 0));

    [Fact]
    public void CheckDeactivate_SonAdmin_Reddedilir()
        => Assert.Equal(UserAdminRules.LastAdminMessage,
            UserAdminRules.CheckDeactivate(actorUserId: 1, targetUserId: 2, targetIsAdmin: true, otherActiveAdminCount: 0));

    [Fact]
    public void CheckDeactivate_BaskaAktifAdminVar_AdminPasifleştirilebilir()
        => Assert.Null(UserAdminRules.CheckDeactivate(1, 2, targetIsAdmin: true, otherActiveAdminCount: 1));

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void CheckDeactivate_AdminOlmayanHedef_AdminSayisinaBakilmaz(int otherActiveAdmins)
        => Assert.Null(UserAdminRules.CheckDeactivate(1, 2, targetIsAdmin: false, otherActiveAdminCount: otherActiveAdmins));

    // ---------------- kilit ----------------

    private static readonly DateTimeOffset Now = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void IsLocked_LockoutEndYok_KilitliDegil() => Assert.False(UserAdminRules.IsLocked(null, Now));

    [Fact]
    public void IsLocked_LockoutEndGecmiste_KilitliDegil() => Assert.False(UserAdminRules.IsLocked(Now.AddSeconds(-1), Now));

    [Fact]
    public void IsLocked_LockoutEndGelecekte_Kilitli() => Assert.True(UserAdminRules.IsLocked(Now.AddMinutes(5), Now));

    // ---------------- şifre sıfırlama formu ----------------

    private readonly UserPasswordResetDtoValidator _validator = new();

    [Fact]
    public void PasswordReset_Eslesen_Gecer()
        => Assert.True(_validator.Validate(new UserPasswordResetDto { UserId = 3, NewPassword = "YeniSifre123", ConfirmPassword = "YeniSifre123" }).IsValid);

    [Fact]
    public void PasswordReset_TekrarUyusmuyor_TurkceHata()
    {
        var result = _validator.Validate(new UserPasswordResetDto { UserId = 3, NewPassword = "YeniSifre123", ConfirmPassword = "YeniSifre124" });
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorMessage == "Şifreler eşleşmiyor.");
    }

    [Fact]
    public void PasswordReset_BuyukKucukHarfFarki_EslesmezSayilir()
        => Assert.False(_validator.Validate(new UserPasswordResetDto { UserId = 3, NewPassword = "YeniSifre123", ConfirmPassword = "yenisifre123" }).IsValid);

    [Fact]
    public void PasswordReset_BosSifre_Reddedilir()
        => Assert.Contains(_validator.Validate(new UserPasswordResetDto { UserId = 3, NewPassword = "", ConfirmPassword = "" }).Errors,
            e => e.ErrorMessage == "Yeni şifre zorunludur.");

    [Fact]
    public void PasswordReset_KullaniciYok_Reddedilir()
        => Assert.False(_validator.Validate(new UserPasswordResetDto { UserId = 0, NewPassword = "YeniSifre123", ConfirmPassword = "YeniSifre123" }).IsValid);
}
