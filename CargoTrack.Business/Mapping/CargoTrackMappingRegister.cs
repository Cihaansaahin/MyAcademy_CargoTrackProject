using Mapster;

namespace CargoTrack.Business.Mapping;

// Mapster aynı isimli property'leri kendiliğinden eşler (Customer.FirstName → CustomerDto.FirstName).
// Buraya sadece İSTİSNALAR yazılır: farklı isimler, birleştirilen alanlar, maskeleme vb.
// Bu sınıf açılışta assembly taranarak otomatik bulunur (IRegister).
public class CargoTrackMappingRegister : IRegister
{
    public void Register(TypeAdapterConfig config)
    {
        // Örnek (Faz 6+):
        // config.NewConfig<Customer, CustomerListDto>()
        //     .Map(dest => dest.FullName, src => src.FirstName + " " + src.LastName);
    }
}
