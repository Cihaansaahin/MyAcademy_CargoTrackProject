using CargoTrack.Business.Services.Concrete;
using CargoTrack.Entity.Enums;

namespace CargoTrack.Business.Tests.Audit;

public class AuditLogSerializationTests
{
    [Fact]
    public void Serialize_Null_ReturnsNull()
        => Assert.Null(AuditLogService.Serialize(null));

    [Fact]
    public void Serialize_WritesEnumsAsNames_AndKeepsTurkishCharacters()
    {
        var json = AuditLogService.Serialize(new { Status = CargoStatus.AtTransferCenter, Note = "Şube İçi Çığ" });

        Assert.Equal("{\"Status\":\"AtTransferCenter\",\"Note\":\"Şube İçi Çığ\"}", json);
    }
}
