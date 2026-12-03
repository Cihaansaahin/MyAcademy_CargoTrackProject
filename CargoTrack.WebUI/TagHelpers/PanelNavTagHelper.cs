using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.TagHelpers;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using System.Text.Encodings.Web;

namespace CargoTrack.WebUI.TagHelpers;

// FAZ 15.3 — PANEL MENÜSÜNDE "ŞU AN BURADASIN" İŞARETİ, SUNUCU TARAFINDA.
//
// Kullanım (menü linkinde, asp-* özniteliklerinin yanına tek kelime):
//   <a asp-area="Admin" asp-controller="Branch" asp-action="Index" panel-nav>Şubeler</a>
//   <a asp-area="Manager" asp-controller="Cargo" asp-action="Index" panel-nav panel-nav-actions="Index,Detail">…</a>
//   <a asp-area="User" asp-controller="Cargo" asp-action="Index" asp-route-completed="true" panel-nav panel-nav-query="completed=true">…</a>
//   <a asp-area="User" asp-controller="Cargo" asp-action="Index" panel-nav panel-nav-query="completed!=true">…</a>
//
// Neden JS değil? Sayfa zaten sunucuda üretiliyor ve hangi controller/action'ın çalıştığını en iyi sunucu bilir:
// JS ile URL karşılaştırmak (ör. /Admin/Branch/Edit/5 → "Şubeler") kırılgan olurdu ve sayfa yüklenip script
// çalışana kadar işaretsiz görünürdü. Linkin hedefini ayrıca yazmıyoruz: asp-area / asp-controller zaten orada.
[HtmlTargetElement("a", Attributes = "panel-nav")]
public class PanelNavTagHelper : TagHelper
{
    // Boşsa controller'ın HER action'ı bu öğeyi işaretler (Şubeler listesi, ekleme, düzenleme…).
    // Aynı controller'ı paylaşan öğeler için daraltılır: "Index,Detail".
    [HtmlAttributeName("panel-nav-actions")]
    public string? Actions { get; set; }

    // Aynı action'ı sorgu dizesiyle ayıran öğeler için: "completed=true" ya da "completed!=true"
    [HtmlAttributeName("panel-nav-query")]
    public string? Query { get; set; }

    [ViewContext]
    [HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = null!;

    // AnchorTagHelper'dan (href'i üreten) bağımsız: sadece class ve aria-current ekler
    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        // "panel-nav" sadece bu tag helper'ı devreye sokan işaret (değeri yok): HTML'e yazılmasın
        output.Attributes.RemoveAll("panel-nav");

        var route = ViewContext.RouteData.Values;
        var request = ViewContext.HttpContext.Request;

        var isActive = PanelNavMatcher.IsMatch(
            currentArea: route["area"]?.ToString(),
            currentController: route["controller"]?.ToString(),
            currentAction: route["action"]?.ToString(),
            getQueryValue: key => request.Query[key].ToString(),
            linkArea: AttributeValue(context, "asp-area"),
            linkController: AttributeValue(context, "asp-controller"),
            actions: Actions,
            query: Query);

        if (!isActive)
            return;

        output.AddClass("active", HtmlEncoder.Default);
        // Ekran okuyucu "geçerli sayfa" diye okur; görsel işaret tek başına yetmez
        output.Attributes.SetAttribute("aria-current", "page");
    }

    private static string? AttributeValue(TagHelperContext context, string name)
        => context.AllAttributes.TryGetAttribute(name, out var attribute) ? attribute.Value?.ToString() : null;
}

// Saf kural: HTTP'ye, Razor'a bağlı değil → birim testli (WebUI.Tests/TagHelpers/PanelNavMatcherTests)
public static class PanelNavMatcher
{
    public static bool IsMatch(
        string? currentArea, string? currentController, string? currentAction,
        Func<string, string?> getQueryValue,
        string? linkArea, string? linkController, string? actions, string? query)
    {
        if (!SameName(currentArea, linkArea) || !SameName(currentController, linkController))
            return false;

        if (!string.IsNullOrWhiteSpace(actions))
        {
            var allowed = actions.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (!allowed.Any(a => SameName(a, currentAction)))
                return false;
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            // "anahtar=değer" eşit olmalı, "anahtar!=değer" eşit OLMAMALI (yok/boş da "eşit değil" sayılır)
            var negate = query.Contains("!=");
            var parts = query.Split(negate ? "!=" : "=", 2);
            var expected = parts.Length == 2 ? parts[1].Trim() : string.Empty;
            var actual = getQueryValue(parts[0].Trim()) ?? string.Empty;
            if (string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase) == negate)
                return false;
        }

        return true;
    }

    // Route değerleri büyük/küçük harf duyarsız (/admin/branch de Branch'e gider); boş area = area yok
    private static bool SameName(string? a, string? b)
        => string.Equals(a ?? string.Empty, b ?? string.Empty, StringComparison.OrdinalIgnoreCase);
}
