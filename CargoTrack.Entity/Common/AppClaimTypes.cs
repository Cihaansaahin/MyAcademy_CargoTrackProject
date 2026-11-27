namespace CargoTrack.Entity.Common;

// Cookie'ye bizim eklediğimiz claim adları tek yerde (RoleNames ile aynı mantık):
// yazan (claims factory) ve okuyan (CurrentUserService) aynı sabiti kullanır,
// "BrachId" gibi bir yazım hatası sessizce null dönmesin.
public static class AppClaimTypes
{
    public const string BranchId = "cargotrack:branch_id";
    public const string CustomerId = "cargotrack:customer_id";
}
