using CargoTrack.Entity.Enums;
using CargoTrack.WebUI.Extensions;
using Microsoft.AspNetCore.Mvc.TagHelpers;
using Microsoft.AspNetCore.Razor.TagHelpers;
using System.Text.Encodings.Web;

namespace CargoTrack.WebUI.TagHelpers;

// FAZ 15.5 — KARGO DURUMU ROZETİ, TEK YER.
//   <status-badge status="@c.Status" />
//   → <span class="status-badge s-delivered"><span class="material-symbols-outlined" aria-hidden="true">check_circle</span>Teslim edildi</span>
// Önceden her view kendi rengini seçiyordu (listede gri, detayda mavi, müşteri panelinde yeşil/sarı...).
// İkon ve renk sınıfı CargoStatusPalette'ten, Türkçe ad enum'un [Display]'inden. Renkler status.css'te.
// Ek sınıflar korunur: <status-badge status="..." class="status-badge-lg" />
[HtmlTargetElement("status-badge", TagStructure = TagStructure.WithoutEndTag)]
public class StatusBadgeTagHelper : TagHelper
{
    public CargoStatus Status { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "span";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.AddClass("status-badge", HtmlEncoder.Default);
        output.AddClass(CargoStatusPalette.CssClass(Status), HtmlEncoder.Default);

        // İkon sadece süs: ekran okuyucu "check_circle" okumasın, metin zaten durumu söylüyor
        output.Content.SetHtmlContent("<span class=\"material-symbols-outlined\" aria-hidden=\"true\">");
        output.Content.Append(CargoStatusPalette.Icon(Status));
        output.Content.AppendHtml("</span>");
        output.Content.Append(Status.GetDisplayName());
    }
}
