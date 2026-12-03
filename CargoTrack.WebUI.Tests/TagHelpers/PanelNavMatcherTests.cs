using CargoTrack.WebUI.TagHelpers;

namespace CargoTrack.WebUI.Tests.TagHelpers;

// FAZ 15.3 — panel menüsünde hangi öğenin "aktif" işaretleneceği (PanelNavTagHelper'ın saf kuralı).
public class PanelNavMatcherTests
{
    private static Func<string, string?> Query(string? completed = null)
        => key => key == "completed" ? completed : null;

    [Fact]
    public void AyniAreaVeController_ActionListesiYoksa_HerActionIsaretler()
    {
        // /Admin/Branch/Edit/5 → menüde "Şubeler"
        Assert.True(PanelNavMatcher.IsMatch("Admin", "Branch", "Edit", Query(), "Admin", "Branch", null, null));
    }

    [Fact]
    public void BuyukKucukHarfFarki_Onemsiz()
    {
        Assert.True(PanelNavMatcher.IsMatch("admin", "branch", "index", Query(), "Admin", "Branch", "Index", null));
    }

    [Fact]
    public void FarkliController_Isaretlemez()
    {
        Assert.False(PanelNavMatcher.IsMatch("Admin", "Cargo", "Index", Query(), "Admin", "Branch", null, null));
    }

    [Fact]
    public void AyniControllerFarkliArea_Isaretlemez()
    {
        // Admin/Cargo ile Manager/Cargo ayrı menüler
        Assert.False(PanelNavMatcher.IsMatch("Manager", "Cargo", "Index", Query(), "Admin", "Cargo", null, null));
    }

    [Theory]
    [InlineData("Index", true)]
    [InlineData("Detail", true)]
    [InlineData("Create", false)]
    [InlineData("Distribution", false)]
    public void ActionListesi_SadeceListedekileriIsaretler(string action, bool expected)
    {
        // Manager "Şube Kargoları" öğesi: liste ve detay; kabul formu ve dağıtım listesi kendi öğelerinde
        Assert.Equal(expected,
            PanelNavMatcher.IsMatch("Manager", "Cargo", action, Query(), "Manager", "Cargo", "Index, Detail", null));
    }

    [Theory]
    [InlineData(null, true, false)]    // /User/Cargo → "Kargolarım"
    [InlineData("False", true, false)] // Kargolarım'ın 2. sayfası (?completed=False&page=2)
    [InlineData("true", false, true)]  // /User/Cargo?completed=true → "Geçmiş Gönderiler"
    [InlineData("TRUE", false, true)]
    public void SorguKurali_AyniActionIkiOgeyiAyirir(string? completed, bool kargolarim, bool gecmis)
    {
        Assert.Equal(kargolarim,
            PanelNavMatcher.IsMatch("User", "Cargo", "Index", Query(completed), "User", "Cargo", "Index,Detail", "completed!=true"));
        Assert.Equal(gecmis,
            PanelNavMatcher.IsMatch("User", "Cargo", "Index", Query(completed), "User", "Cargo", "Index", "completed=true"));
    }
}
