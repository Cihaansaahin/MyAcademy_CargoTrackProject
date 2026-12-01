namespace CargoTrack.Business.Services.Abstract;

// SMS sözleşmesi Business'ta (ICurrentUserService ile aynı fikir): servis "SMS gönder" der, NASIL gönderildiğini bilmez.
// Bugün log'a yazan sahte uygulama, yarın gerçek SMS firması: CargoService'e dokunulmaz, sadece DI kaydı değişir.
public interface ISmsSender
{
    Task SendAsync(string phoneNumber, string message);
}
