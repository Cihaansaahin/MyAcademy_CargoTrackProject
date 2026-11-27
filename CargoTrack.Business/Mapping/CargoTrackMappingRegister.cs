using CargoTrack.DTO.Branches;
using CargoTrack.DTO.Customers;
using CargoTrack.DTO.TransferCenters;
using CargoTrack.Entity.Entities;
using Mapster;

namespace CargoTrack.Business.Mapping;

// Mapster aynı isimli property'leri kendiliğinden eşler (Customer.FirstName → CustomerDto.FirstName).
// "CityName" gibi birleşik isimleri de City.Name'e açar (flattening).
// Buraya sadece İSTİSNALAR yazılır: farklı isimler, birleştirilen alanlar, maskeleme vb.
// Bu sınıf açılışta assembly taranarak otomatik bulunur (IRegister).
public class CargoTrackMappingRegister : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        // Flattening zaten yapardı; açıkça yazmak niyeti belli eder ve isim değişirse sessizce boş kalmaz
        config.NewConfig<Branch, BranchListDto>()
            .Map(dest => dest.CityName, src => src.City.Name)
            .Map(dest => dest.TransferCenterName, src => src.TransferCenter.Name);

        // Sayılar SQL'de alt sorgu (COUNT) olur; koleksiyon belleğe çekilmez
        config.NewConfig<TransferCenter, TransferCenterListDto>()
            .Map(dest => dest.CityName, src => src.City.Name)
            .Map(dest => dest.ActiveBranchCount, src => src.Branches.Count(b => b.IsActive));

        config.NewConfig<Customer, CustomerListDto>()
            .Map(dest => dest.HasAccount, src => src.AppUserId != null)
            .Map(dest => dest.AddressCount, src => src.Addresses.Count);

        config.NewConfig<Customer, CustomerDetailDto>()
            .Map(dest => dest.HasAccount, src => src.AppUserId != null);

        config.NewConfig<Address, AddressDto>()
            .Map(dest => dest.CityName, src => src.City.Name);
    }
}
