namespace CargoTrack.WebUI.Models;

// _Pager partial'ı için: hangi sayfadayız, kaç sayfa var; arama ve filtre linklerde korunsun
// Status: kargo listesinin durum filtresi (enum'un sayı değeri; null = filtre yok → linke hiç yazılmaz)
public record PagerViewModel(int Page, int TotalPages, int TotalCount, string? Search, int? BranchId = null, int? Status = null);
