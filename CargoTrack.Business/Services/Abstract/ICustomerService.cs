using CargoTrack.DTO.Cargos;
using CargoTrack.DTO.Common;
using CargoTrack.DTO.Customers;

namespace CargoTrack.Business.Services.Abstract;

public interface ICustomerService
{
    Task<PagedResult<CustomerListDto>> GetPagedAsync(string? search, int page);
    Task<CustomerDetailDto> GetDetailAsync(int id);
    Task<CustomerFormDto> GetForEditAsync(int id);
    Task<int> CreateAsync(CustomerFormDto dto);
    Task UpdateAsync(CustomerFormDto dto);
    Task DeleteAsync(int id);

    Task AddAddressAsync(AddressFormDto dto);
    Task DeleteAddressAsync(int customerId, int addressId);

    // Kargo kabul ekranı: TAM telefon numarasıyla arama (en fazla 10 sonuç)
    Task<IReadOnlyList<CustomerLookupDto>> FindByPhoneAsync(string? phone);
}
