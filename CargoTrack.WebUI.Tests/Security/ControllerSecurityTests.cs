using CargoTrack.Entity.Common;
using CargoTrack.WebUI.Areas.Admin.Controllers;
using CargoTrack.WebUI.Areas.Manager.Controllers;
using CargoTrack.WebUI.Areas.User.Controllers;
using CargoTrack.WebUI.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using System.Reflection;

namespace CargoTrack.WebUI.Tests.Security;

// FAZ 14.2 — GÜVENLİK KURALLARININ "BEKÇİ" TESTLERİ (yansıma / reflection ile).
// Uygulamayı çalıştırmaz; derlenmiş WebUI'daki controller'ları ve attribute'larını tarar.
// Amaç: bugün doğru olan kuralı YARIN unutulmaktan korumak. Biri yeni bir controller'ı base'den türetmeyi,
// yeni bir POST'a [ValidateAntiForgeryToken] koymayı unutursa ya da [AllowAnonymous] eklerse test kırılır
// ve kırılan testin mesajı açığın adını (Controller.Action) söyler.
public class ControllerSecurityTests
{
    private static readonly Assembly WebUi = typeof(AccountController).Assembly;

    // Alan → o alanın kilidi. Kilit (Area + Authorize(Roles)) sadece base controller'da yazılı (tek yer).
    private static readonly Dictionary<string, (Type BaseType, string Role)> AreaLocks = new()
    {
        ["Admin"] = (typeof(AdminBaseController), RoleNames.Admin),
        ["Manager"] = (typeof(ManagerBaseController), RoleNames.Manager),
        ["User"] = (typeof(UserBaseController), RoleNames.User)
    };

    // İZİN LİSTESİ: girişsiz açık olması BİLİNÇLİ karar olan yerler. "Controller.*" = tüm controller.
    // Yeni bir [AllowAnonymous] → bu listeye gerekçesiyle eklenmeden test geçmez.
    private static readonly HashSet<string> AllowAnonymousAllowList =
    [
        "Account.Login",         // giriş formu ve gönderimi
        "Account.Register",      // müşteri kaydı
        "Account.AccessDenied",  // 403 sayfası (yetkisiz kullanıcı da görebilmeli)
        "Tracking.*"             // herkese açık kargo takibi (Faz 11, rate limit'li)
    ];

    // İZİN LİSTESİ: alan dışında [Authorize] OLMADAN kabul edilen POST'lar (giriş yapmadan önceki formlar).
    private static readonly HashSet<string> AnonymousPostAllowList =
    [
        "Account.Login",
        "Account.Register"
    ];

    // İZİN LİSTESİ: anti-forgery olmadan kabul edilen POST'lar. BOŞ: bugün bilinçli istisna yok.
    // (İleride JSON/AJAX bir uç gerekirse buraya gerekçesiyle eklenir; tercihen token header'la korunur.)
    private static readonly HashSet<string> AntiForgeryExemptAllowList = [];

    // ---------------- 1) Alan kilidi ----------------

    [Fact]
    public void AlandakiHerController_KendiAlanininBaseControllerindanTurer()
    {
        var areaControllers = ConcreteControllers().Where(t => AreaOf(t) is not null).ToList();
        Assert.True(areaControllers.Count >= 10, $"Tarama çok az alan controller'ı buldu ({areaControllers.Count}); tarama bozulmuş olabilir.");

        var violations = areaControllers
            .Where(t => !AreaLocks.TryGetValue(AreaOf(t)!, out var lockInfo) || !t.IsSubclassOf(lockInfo.BaseType))
            .Select(t => $"{t.FullName} (alan: {AreaOf(t)})")
            .ToList();

        Assert.True(violations.Count == 0,
            "Kilitsiz alan controller'ı (base controller'dan türemiyor):\n" + string.Join("\n", violations));
    }

    [Fact]
    public void BaseControllerlar_AlanVeRolKilidiTasir()
    {
        foreach (var (area, (baseType, role)) in AreaLocks)
        {
            Assert.True(baseType.IsAbstract, $"{baseType.Name} soyut olmalı (kendisi bir uç nokta olmasın).");
            Assert.Equal(area, baseType.GetCustomAttribute<AreaAttribute>()?.RouteValue);

            var authorize = baseType.GetCustomAttributes<AuthorizeAttribute>().ToList();
            Assert.Contains(authorize, a => a.Roles == role);
        }
    }

    // ---------------- 2) Anti-forgery ----------------

    [Fact]
    public void HerDurumDegistirenAction_AntiForgeryTokenDogrular()
    {
        var unsafeActions = Actions().Where(a => IsStateChanging(a.Method)).ToList();
        Assert.NotEmpty(unsafeActions);

        var violations = unsafeActions
            .Where(a => !HasAntiForgery(a.Controller, a.Method))
            .Select(a => Name(a.Controller, a.Method))
            .Where(name => !AntiForgeryExemptAllowList.Contains(name))
            .Distinct()
            .ToList();

        Assert.True(violations.Count == 0,
            "[ValidateAntiForgeryToken] olmayan POST/PUT/PATCH/DELETE action'ları (CSRF):\n" + string.Join("\n", violations));
    }

    // ---------------- 3) AllowAnonymous izin listesi ----------------

    [Fact]
    public void AllowAnonymous_SadeceIzinListesindekiYerlerde()
    {
        var found = new HashSet<string>();

        foreach (var controller in ConcreteControllers())
        {
            if (controller.GetCustomAttributes<AllowAnonymousAttribute>(inherit: true).Any())
                found.Add($"{ShortName(controller)}.*");

            foreach (var method in ActionMethods(controller))
                if (method.GetCustomAttributes<AllowAnonymousAttribute>(inherit: true).Any())
                    found.Add(Name(controller, method));
        }

        var unexpected = found.Except(AllowAnonymousAllowList).ToList();
        var stale = AllowAnonymousAllowList.Except(found).ToList();

        Assert.True(unexpected.Count == 0,
            "İzin listesinde olmayan [AllowAnonymous] (girişsiz açık uç):\n" + string.Join("\n", unexpected));
        Assert.True(stale.Count == 0,
            "İzin listesinde olup kodda artık olmayan girişler (listeyi güncelleyin):\n" + string.Join("\n", stale));
    }

    [Fact]
    public void AlanControllerlarinda_AllowAnonymousYok()
    {
        // Alan kilidini AllowAnonymous ile delmek (ör. bir Admin action'ına) her zaman hatadır
        var holes = ConcreteControllers()
            .Where(t => AreaOf(t) is not null)
            .SelectMany(t => ActionMethods(t).Select(m => (t, m)))
            .Where(x => x.m.GetCustomAttributes<AllowAnonymousAttribute>(true).Any()
                        || x.t.GetCustomAttributes<AllowAnonymousAttribute>(true).Any())
            .Select(x => Name(x.t, x.m))
            .ToList();

        Assert.True(holes.Count == 0, "Alan içinde [AllowAnonymous]:\n" + string.Join("\n", holes));
    }

    // ---------------- 4) Alan dışında yetkisiz POST ----------------

    [Fact]
    public void AlanDisindakiPostlar_AuthorizeIster_GirisFormlariHaric()
    {
        var violations = Actions()
            .Where(a => AreaOf(a.Controller) is null && IsStateChanging(a.Method))
            .Where(a => !RequiresAuthorization(a.Controller, a.Method))
            .Select(a => Name(a.Controller, a.Method))
            .Distinct()
            .Where(name => !AnonymousPostAllowList.Contains(name))
            .ToList();

        Assert.True(violations.Count == 0,
            "Alan dışında [Authorize] olmadan durum değiştiren action:\n" + string.Join("\n", violations));
    }

    // ================= yardımcılar =================

    private static IEnumerable<Type> ConcreteControllers()
        => WebUi.GetTypes().Where(t => t.IsClass && !t.IsAbstract && t.IsPublic && typeof(ControllerBase).IsAssignableFrom(t));

    private static IEnumerable<MethodInfo> ActionMethods(Type controller)
        => controller.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(m => !m.IsSpecialName
                        && m.DeclaringType != typeof(Controller)
                        && m.DeclaringType != typeof(ControllerBase)
                        && m.DeclaringType != typeof(object)
                        && !m.IsDefined(typeof(NonActionAttribute), inherit: true));

    private static IEnumerable<(Type Controller, MethodInfo Method)> Actions()
        => ConcreteControllers().SelectMany(c => ActionMethods(c).Select(m => (c, m)));

    // Alan adı: [Area] (base'den miras) ya da namespace'teki ".Areas.X." — ikisinden biri yeter.
    // Namespace'e de bakılır: Areas klasörüne konup base'den türetilmeyi UNUTULAN controller'da [Area] da yoktur.
    private static string? AreaOf(Type controller)
    {
        var attribute = controller.GetCustomAttribute<AreaAttribute>(inherit: true)?.RouteValue;
        if (attribute is not null)
            return attribute;

        var parts = controller.Namespace?.Split('.') ?? [];
        var index = Array.IndexOf(parts, "Areas");
        return index >= 0 && index + 1 < parts.Length ? parts[index + 1] : null;
    }

    private static bool IsStateChanging(MethodInfo method)
        => method.GetCustomAttributes<HttpMethodAttribute>(inherit: true)
            .SelectMany(a => a.HttpMethods)
            .Any(verb => verb is "POST" or "PUT" or "PATCH" or "DELETE");

    private static bool HasAntiForgery(Type controller, MethodInfo method)
    {
        if (method.IsDefined(typeof(IgnoreAntiforgeryTokenAttribute), true)
            || controller.IsDefined(typeof(IgnoreAntiforgeryTokenAttribute), true))
            return false;

        return method.IsDefined(typeof(ValidateAntiForgeryTokenAttribute), true)
               || controller.IsDefined(typeof(ValidateAntiForgeryTokenAttribute), true)
               || controller.IsDefined(typeof(AutoValidateAntiforgeryTokenAttribute), true);
    }

    // AllowAnonymous, Authorize'ı ezer (ASP.NET Core kuralı) → ikisi birlikteyse "yetkisiz".
    private static bool RequiresAuthorization(Type controller, MethodInfo method)
    {
        var anonymous = method.IsDefined(typeof(AllowAnonymousAttribute), true) || controller.IsDefined(typeof(AllowAnonymousAttribute), true);
        var authorize = method.IsDefined(typeof(AuthorizeAttribute), true) || controller.IsDefined(typeof(AuthorizeAttribute), true);
        return authorize && !anonymous;
    }

    private static string ShortName(Type controller)
        => controller.Name.EndsWith("Controller") ? controller.Name[..^"Controller".Length] : controller.Name;

    private static string Name(Type controller, MethodInfo method)
    {
        var area = AreaOf(controller);
        return (area is null ? "" : area + "/") + $"{ShortName(controller)}.{method.Name}";
    }
}
