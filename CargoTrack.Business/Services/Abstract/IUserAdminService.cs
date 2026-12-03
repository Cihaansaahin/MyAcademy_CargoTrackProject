using CargoTrack.DTO.Common;
using CargoTrack.DTO.Users;

namespace CargoTrack.Business.Services.Abstract;

// FAZ 14.5b — Admin kullanıcı (giriş hesabı) yönetimi. Sadece Admin.
// ROL DEĞİŞTİRME YOK (bilinçli): rol, hesabın bağlı olduğu kayıttan gelir (personel → Manager, müşteri → User).
// Serbest rol atama ekranı, bir yetki yükseltme (privilege escalation) kapısı olurdu.
public interface IUserAdminService
{
    Task<PagedResult<UserSummaryDto>> GetPagedAsync(UserFilterDto filter);
    Task<UserSummaryDto> GetAsync(int userId);

    // Durum zaten istenen gibiyse false (kayıt/işlem kaydı yazılmaz). Personel ekranı da bu metodu kullanır.
    Task<bool> SetActiveAsync(int userId, bool isActive);
    Task UnlockAsync(int userId);
    Task ResetPasswordAsync(UserPasswordResetDto dto);
}
