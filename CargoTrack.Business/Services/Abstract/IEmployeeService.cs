using CargoTrack.DTO.Common;
using CargoTrack.DTO.Employees;

namespace CargoTrack.Business.Services.Abstract;

public interface IEmployeeService
{
    Task<PagedResult<EmployeeListDto>> GetPagedAsync(string? search, int? branchId, int page);
    Task<EmployeeFormDto> GetForEditAsync(int id);
    Task<int> CreateAsync(EmployeeFormDto dto);
    Task UpdateAsync(EmployeeFormDto dto);
    Task DeleteAsync(int id);

    // Giriş hesabı: AppUser + Manager rolü + Employee.AppUserId, tek transaction
    Task CreateAccountAsync(EmployeeAccountDto dto);
    Task SetAccountActiveAsync(int employeeId, bool isActive);
}
