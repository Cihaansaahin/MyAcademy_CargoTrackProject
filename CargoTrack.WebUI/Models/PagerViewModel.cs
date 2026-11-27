namespace CargoTrack.WebUI.Models;

// _Pager partial'ı için: hangi sayfadayız, kaç sayfa var, arama terimi linklerde korunsun
public record PagerViewModel(int Page, int TotalPages, int TotalCount, string? Search);
