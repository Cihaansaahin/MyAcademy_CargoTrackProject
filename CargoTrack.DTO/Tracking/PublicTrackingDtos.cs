using CargoTrack.Entity.Enums;

namespace CargoTrack.DTO.Tracking;

// HERKESE AÇIK takip sonucu (girişsiz). Takip numarasını bilen HERKES bu nesneyi görür.
// BEYAZ LİSTE: burada sadece göstermeye karar verdiğimiz alanlar var. Entity'ye yeni bir alan eklense bile
// (ör. Cargo'ya TC kimlik no) buraya kimse eklemedikçe dışarı çıkamaz.
// YOK (bilerek): kargo Id'si, telefon, adres, tam ad, fiyat, içerik, teslim alan kişi,
// personel adı, hareket açıklaması (serbest metin), teslim kodu bilgisi, şube kodları.
public class PublicTrackingDto
{
    public string TrackingNumber { get; init; } = string.Empty;
    public CargoStatus Status { get; init; }

    public DateTime AcceptedDate { get; init; }
    public DateTime EstimatedDeliveryDate { get; init; }
    public bool IsDelayed { get; init; }
    public DateTime? DeliveredDate { get; init; }

    public DeliveryType DeliveryType { get; init; }
    public decimal Weight { get; init; }

    // Maskeli: "M*** Y***" (PersonalDataMask). Tam ad bu nesneye HİÇ girmez.
    public string SenderMaskedName { get; init; } = string.Empty;
    public string ReceiverMaskedName { get; init; } = string.Empty;

    // Nereden → nereye: müşterinin adresi değil, ŞUBENİN il/ilçesi (adres kişisel veri)
    public PublicLocationDto Origin { get; init; } = null!;
    public PublicLocationDto Destination { get; init; } = null!;

    // "Kadıköy Şubesi (İstanbul)" / "İstanbul Anadolu Transfer Merkezi" / null (teslim edildi, iade edildi)
    public string? CurrentLocation { get; init; }

    // Eskiden yeniye. Düzeltme hareketleri yok (iç operasyon kaydı).
    public IReadOnlyList<PublicTrackingEventDto> Events { get; init; } = [];
}

public class PublicLocationDto
{
    public string BranchName { get; init; } = string.Empty;
    public string District { get; init; } = string.Empty;
    public string City { get; init; } = string.Empty;
}

// Zaman çizelgesindeki bir satır: SADECE durum, yer, zaman.
public class PublicTrackingEventDto
{
    public CargoStatus Status { get; init; }
    public DateTime Date { get; init; }
    public string? Location { get; init; }
}
