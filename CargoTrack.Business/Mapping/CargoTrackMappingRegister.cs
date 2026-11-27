using CargoTrack.DTO.Branches;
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
    }
}
