using CargoTrack.Entity.Enums;
using CargoTrack.WebUI.TagHelpers;
using Microsoft.AspNetCore.Razor.TagHelpers;
using System.Text.Encodings.Web;

namespace CargoTrack.WebUI.Tests.TagHelpers;

// FAZ 15.5 — <status-badge status="..." /> ne üretiyor?
public class StatusBadgeTagHelperTests
{
    private static string Render(CargoStatus status, string? extraClass = null)
    {
        var attributes = new TagHelperAttributeList();
        if (extraClass is not null) attributes.Add("class", extraClass);

        var context = new TagHelperContext(new TagHelperAttributeList(), new Dictionary<object, object>(), "test");
        var output = new TagHelperOutput("status-badge", attributes,
            (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));

        new StatusBadgeTagHelper { Status = status }.Process(context, output);

        using var writer = new StringWriter();
        output.WriteTo(writer, HtmlEncoder.Default);
        return writer.ToString();
    }

    [Fact]
    public void SpanUretir_IkonVeTurkceAdla()
    {
        Assert.Equal(
            "<span class=\"status-badge s-delivered\"><span class=\"material-symbols-outlined\" aria-hidden=\"true\">check_circle</span>Teslim edildi</span>",
            Render(CargoStatus.Delivered));
    }

    [Fact]
    public void EkSinifKorunur()
    {
        Assert.StartsWith("<span class=\"status-badge-lg status-badge s-at-transfer-center\">", Render(CargoStatus.AtTransferCenter, "status-badge-lg"));
    }

    [Fact]
    public void InlineStyleYok()
    {
        // Renk sınıfta; style="..." CSP'yi sıkılaştırmanın önünde engel olurdu
        Assert.DoesNotContain("style=", Render(CargoStatus.DeliveryFailed));
    }
}
