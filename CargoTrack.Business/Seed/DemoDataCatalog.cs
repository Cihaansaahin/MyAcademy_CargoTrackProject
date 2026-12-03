using CargoTrack.Entity.Enums;

namespace CargoTrack.Business.Seed;

public sealed record DemoAddressSpec(string Title, int CityId, string District, string AddressLine, string BranchCode);

public sealed record DemoCustomerSpec(
    int Key, string FirstName, string LastName, string Phone, string HomeBranchCode,
    bool HasAccount, params DemoAddressSpec[] Addresses)
{
    public string Email => DemoDataCatalog.EmailOf(FirstName, LastName);
}

public sealed record DemoEmployeeSpec(
    string BranchCode, string FirstName, string LastName, string Phone, EmployeePosition Position,
    string? AccountEmail = null);

public sealed record DemoCargoSpec(
    DemoScenario Scenario, int DaysAgo, TimeSpan Time, int SenderKey, int ReceiverKey,
    DeliveryType DeliveryType, decimal Weight, decimal Width, decimal Length, decimal Height,
    string Content, ExtraService ExtraServices = ExtraService.None, int ReceiverAddressIndex = 0,
    string? ReceivedByName = null, string? ReceiverRelation = null);

// DEMO VERİSİNİN İÇERİĞİ — SADECE VERİ (DB yok). Seeder bunu gerçek kurallarla (fiyat, SLA, durum makinesi)
// kayda çevirir; planlayıcı testi aynı listeyi haftanın her günü için dener.
// İşaret: tüm demo müşteri/hesap e-postaları DemoEmailDomain ile biter → "demo verisi zaten var mı?" sorusu bu alan adına bakar.
public static class DemoDataCatalog
{
    public const string DemoEmailDomain = "@cargotrack.demo";

    // Seed'in kendisi demo şubelerine dayanır (DbSeeder, sadece Development)
    public static readonly string[] RequiredBranchCodes = ["IST-ATA", "IST-KAD", "ANK-CAN", "ANK-KEC", "IZM-KON", "IZM-BOR"];

    private const int Istanbul = 34, Ankara = 6, Izmir = 35;

    // 8 müşteri, 3 il, 6 ilçe. İlk üçünün giriş hesabı var (User rolü).
    // IDOR senaryosu: Ayşe (1) → Zeynep (3) gönderiyor; Ayşe'nin Elif'e (5) giden kargosu da var.
    // Zeynep giriş yapınca Ayşe'den gelen kargoyu görür ama Ayşe→Elif kargosunun Id'sini yazsa açamaz.
    public static readonly IReadOnlyList<DemoCustomerSpec> Customers =
    [
        new(1, "Ayşe", "Yılmaz", "05550000001", "IST-KAD", HasAccount: true,
            new DemoAddressSpec("Ev", Istanbul, "Kadıköy", "Caferağa Mah. Bahariye Cad. No:14 D:3", "IST-KAD")),
        new(2, "Mehmet", "Demir", "05550000002", "IST-ATA", HasAccount: true,
            new DemoAddressSpec("Ev", Istanbul, "Ataşehir", "Barbaros Mah. Begonya Sok. No:7 D:12", "IST-ATA")),
        new(3, "Zeynep", "Kaya", "05550000003", "ANK-CAN", HasAccount: true,
            new DemoAddressSpec("Ev", Ankara, "Çankaya", "Kavaklıdere Mah. Tunalı Hilmi Cad. No:88 D:5", "ANK-CAN"),
            new DemoAddressSpec("İş", Ankara, "Keçiören", "Etlik Mah. Halil Sezai Erkut Cad. No:21", "ANK-KEC")),
        new(4, "Emre", "Çelik", "05550000004", "ANK-KEC", HasAccount: false,
            new DemoAddressSpec("Ev", Ankara, "Keçiören", "Aktepe Mah. Kızlarpınarı Cad. No:40 D:2", "ANK-KEC")),
        new(5, "Elif", "Şahin", "05550000005", "IZM-KON", HasAccount: false,
            new DemoAddressSpec("Ev", Izmir, "Konak", "Alsancak Mah. 1453 Sok. No:9 D:4", "IZM-KON")),
        new(6, "Burak", "Aydın", "05550000006", "IZM-BOR", HasAccount: false,
            new DemoAddressSpec("Ev", Izmir, "Bornova", "Erzene Mah. Ankara Cad. No:112 D:8", "IZM-BOR")),
        new(7, "Can", "Koç", "05550000007", "IZM-KON", HasAccount: false,
            new DemoAddressSpec("Ev", Izmir, "Konak", "Göztepe Mah. Mithatpaşa Cad. No:305 D:11", "IZM-KON")),
        new(8, "Deniz", "Öztürk", "05550000008", "IST-KAD", HasAccount: false,
            new DemoAddressSpec("Ev", Istanbul, "Kadıköy", "Fenerbahçe Mah. Fener Kalamış Cad. No:52 D:6", "IST-KAD"))
    ];

    // Her şubeye görevli + kurye; IST-KAD, IZM-KON ve ANK-CAN'da giriş hesabı olan şube müdürü (Manager rolü).
    public static readonly IReadOnlyList<DemoEmployeeSpec> Employees =
    [
        new("IST-ATA", "Hakan", "Yıldız", "05551000101", EmployeePosition.Officer),
        new("IST-ATA", "Murat", "Kurt", "05551000102", EmployeePosition.Courier),

        new("IST-KAD", "Seda", "Erdem", "05551000200", EmployeePosition.BranchManager, "kadikoy.mudur" + DemoEmailDomain),
        new("IST-KAD", "Okan", "Aksoy", "05551000201", EmployeePosition.Officer),
        new("IST-KAD", "Serkan", "Polat", "05551000202", EmployeePosition.Courier),

        new("ANK-CAN", "Gökhan", "Tekin", "05551000300", EmployeePosition.BranchManager, "cankaya.mudur" + DemoEmailDomain),
        new("ANK-CAN", "Merve", "Doğan", "05551000301", EmployeePosition.Officer),
        new("ANK-CAN", "Ali", "Kaplan", "05551000302", EmployeePosition.Courier),

        new("ANK-KEC", "Ebru", "Güneş", "05551000401", EmployeePosition.Officer),
        new("ANK-KEC", "Kemal", "Avcı", "05551000402", EmployeePosition.Courier),

        new("IZM-KON", "Derya", "Ateş", "05551000500", EmployeePosition.BranchManager, "konak.mudur" + DemoEmailDomain),
        new("IZM-KON", "Tolga", "Bulut", "05551000501", EmployeePosition.Officer),
        new("IZM-KON", "Onur", "Çetin", "05551000502", EmployeePosition.Courier),

        new("IZM-BOR", "Pınar", "Kılıç", "05551000601", EmployeePosition.Officer),
        new("IZM-BOR", "Yusuf", "Aslan", "05551000602", EmployeePosition.Courier)
    ];

    private static TimeSpan At(int hour, int minute) => new(hour, minute, 0);

    private const DeliveryType Std = DeliveryType.Standard;
    private const DeliveryType Exp = DeliveryType.Express;

    // 29 kargo. DaysAgo: son durumdaki (teslim/iade) kargolar planın geleceğe taşmayacağı kadar eski
    // (hafta sonu kaymaları dahil; DemoCargoTimelineTests haftanın her günü için dener).
    // Gecikenler: kabulü eski ama hâlâ yolda olan aktif kargolar (R3 raporu ve "geciken" kartları boş kalmasın).
    // Ölçüler tarife sınırında (≤ 30 kg/desi): aşan satırı gerçek fiyat kuralı reddeder, seed geri alınır.
    public static readonly IReadOnlyList<DemoCargoSpec> Cargos =
    [
        // --- Zamanında teslim ---
        new(DemoScenario.DeliveredOnTime, 13, At(10, 15), 1, 3, Std, 1.2m, 30, 20, 10, "Kitap"),
        new(DemoScenario.DeliveredOnTime, 12, At(11, 0), 5, 1, Exp, 0.4m, 25, 18, 4, "Belge", ExtraService.SignatureRequired),
        new(DemoScenario.DeliveredOnTime, 10, At(14, 20), 2, 8, Std, 3.5m, 40, 30, 25, "Ev tekstili"),
        new(DemoScenario.DeliveredOnTime, 9, At(9, 40), 3, 5, Std, 2.0m, 35, 25, 15, "Giyim", ExtraService.SmsNotification),
        new(DemoScenario.DeliveredOnTime, 6, At(10, 30), 6, 4, Exp, 1.0m, 20, 20, 20, "Elektronik aksesuar", ExtraService.Insurance,
            ReceivedByName: "Hatice Çelik", ReceiverRelation: "Annesi"),
        new(DemoScenario.DeliveredOnTime, 5, At(13, 0), 7, 6, Std, 6.0m, 50, 40, 30, "Mutfak eşyası", ExtraService.Fragile),
        new(DemoScenario.DeliveredOnTime, 5, At(10, 0), 8, 7, Std, 0.8m, 30, 22, 8, "Kozmetik"),

        // --- Geç teslim (TM'de beklemiş) ---
        new(DemoScenario.DeliveredLate, 13, At(15, 0), 4, 5, Std, 8.0m, 50, 40, 35, "Oyuncak"),
        new(DemoScenario.DeliveredLate, 11, At(10, 0), 1, 6, Exp, 1.5m, 30, 30, 15, "Ayakkabı",
            ReceivedByName: "Site görevlisi", ReceiverRelation: "Kapıcı"),

        // --- Başarısız deneme(ler)den sonra teslim ---
        new(DemoScenario.DeliveredAfterOneFailure, 10, At(11, 30), 3, 1, Std, 2.5m, 35, 30, 20, "Kitap"),
        new(DemoScenario.DeliveredAfterOneFailure, 8, At(10, 0), 6, 7, Std, 4.0m, 45, 35, 25, "Küçük ev aleti", ExtraService.Insurance),
        new(DemoScenario.DeliveredAfterTwoFailures, 11, At(9, 30), 2, 5, Std, 1.1m, 30, 20, 12, "Giyim"),

        // --- 3 denemede iade ---
        new(DemoScenario.ReturnedToSender, 14, At(10, 0), 1, 4, Std, 2.2m, 30, 25, 20, "Hediyelik eşya", ExtraService.Fragile),
        new(DemoScenario.ReturnInProcess, 9, At(13, 0), 5, 8, Exp, 0.6m, 25, 20, 6, "Belge"),

        // --- Yeniden dağıtım bekleyen (1 başarısız deneme) ---
        new(DemoScenario.WaitingRedispatch, 3, At(10, 0), 3, 8, Std, 3.0m, 40, 30, 20, "Spor malzemesi"),
        new(DemoScenario.WaitingRedispatch, 7, At(11, 0), 7, 2, Std, 1.8m, 30, 30, 10, "Kırtasiye"),

        // --- Dağıtımda ---
        new(DemoScenario.OutForDelivery, 2, At(10, 0), 3, 1, Std, 0.9m, 25, 20, 10, "Kitap"),
        new(DemoScenario.OutForDelivery, 1, At(11, 0), 1, 5, Exp, 1.4m, 30, 25, 12, "Giyim", ExtraService.SmsNotification),
        new(DemoScenario.OutForDelivery, 6, At(10, 0), 4, 7, Std, 5.0m, 50, 40, 30, "Ev tekstili"),             // gecikmiş

        // --- Varış şubesinde ---
        new(DemoScenario.AtDestinationBranch, 1, At(14, 0), 8, 5, Std, 2.0m, 35, 25, 15, "Oyuncak"),
        new(DemoScenario.AtDestinationBranch, 6, At(9, 30), 2, 3, Std, 4.5m, 45, 35, 30, "Mutfak eşyası", ExtraService.Fragile), // gecikmiş

        // --- Transfer merkezinde ---
        new(DemoScenario.InTransferCenter, 1, At(15, 0), 6, 1, Std, 1.0m, 30, 20, 10, "Kozmetik"),
        new(DemoScenario.InTransferCenter, 8, At(10, 0), 5, 4, Std, 7.0m, 55, 45, 35, "Küçük ev aleti", ExtraService.Insurance), // gecikmiş
        new(DemoScenario.InTransferCenter, 2, At(12, 0), 1, 3, Std, 1.6m, 30, 25, 15, "Kitap", ReceiverAddressIndex: 1),      // Zeynep'in iş adresi

        // --- Gönderici şubesinde / bugün kabul ---
        new(DemoScenario.WaitingAtOriginBranch, 0, At(10, 30), 1, 7, Std, 2.8m, 40, 30, 20, "Giyim"),
        new(DemoScenario.WaitingAtOriginBranch, 0, At(11, 15), 5, 3, Exp, 0.5m, 25, 18, 5, "Belge", ExtraService.SignatureRequired),
        new(DemoScenario.AcceptedToday, 0, At(9, 20), 8, 6, Std, 3.2m, 40, 30, 25, "Spor malzemesi"),
        new(DemoScenario.AcceptedToday, 0, At(12, 40), 7, 1, Std, 1.3m, 30, 20, 15, "Kırtasiye"),
        new(DemoScenario.AcceptedToday, 0, At(13, 30), 2, 1, Exp, 0.7m, 25, 20, 8, "Hediyelik eşya")
    ];

    public static DemoCustomerSpec Customer(int key)
        => Customers.FirstOrDefault(c => c.Key == key)
           ?? throw new InvalidOperationException($"Demo kataloğunda {key} numaralı müşteri yok.");

    // Türkçe karakterler e-postada sorun olmasın: ayse.yilmaz@cargotrack.demo
    public static string EmailOf(string firstName, string lastName)
        => $"{Ascii(firstName)}.{Ascii(lastName)}{DemoEmailDomain}";

    private static string Ascii(string value)
        => new(value.ToLowerInvariant()
            .Select(ch => ch switch { 'ç' => 'c', 'ğ' => 'g', 'ı' => 'i', 'ö' => 'o', 'ş' => 's', 'ü' => 'u', _ => ch })
            .Where(char.IsAsciiLetterOrDigit)
            .ToArray());
}
