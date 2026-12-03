using CargoTrack.DTO.AuditLogs;
using System.Text.Json;

namespace CargoTrack.Business.Audit;

// Faz 13.3: audit log'un eski/yeni JSON'unu alan bazlı satırlara çevirir. SAF: DB yok, exception yok → birim testli.
// Neden C#'ta? JSON kolonları nvarchar(max) ve sadece TEK kaydın detayında açılır; SQL'de JSON ayrıştırmaya gerek yok.
public static class AuditDiff
{
    public const string RawField = "(ham)";

    // Kurallar:
    // - null JSON = o taraf yok (Create'te eski, silmede yeni boş) → o taraftaki değerler null
    // - Tek seviye nesne: her özellik bir satır. İç içe nesne/dizi değeri ham JSON metni olarak gösterilir.
    // - Alan sırası: önce YENİ JSON'daki sıra, sonra sadece eskide olanlar (eski sırasıyla).
    // - Geçersiz JSON ya da nesne olmayan JSON → tek satır "(ham)": tüm metin olduğu gibi. Ekran asla patlamaz.
    public static List<AuditFieldChangeDto> Compare(string? oldJson, string? newJson)
    {
        if (!TryReadObject(oldJson, out var oldFields) || !TryReadObject(newJson, out var newFields))
        {
            return
            [
                new AuditFieldChangeDto
                {
                    Field = RawField,
                    OldValue = oldJson,
                    NewValue = newJson,
                    Changed = oldJson != newJson
                }
            ];
        }

        var fieldOrder = newFields.Keys.Concat(oldFields.Keys.Where(k => !newFields.ContainsKey(k)));

        return fieldOrder
            .Select(field =>
            {
                var hasOld = oldFields.TryGetValue(field, out var oldValue);
                var hasNew = newFields.TryGetValue(field, out var newValue);
                return new AuditFieldChangeDto
                {
                    Field = field,
                    OldValue = oldValue,
                    NewValue = newValue,
                    // Bir tarafta alan yoksa (Create/Delete) her satır "değişti" sayılır
                    Changed = hasOld != hasNew || oldValue != newValue
                };
            })
            .ToList();
    }

    // null/boş → boş sözlük (geçerli). Nesne değilse ya da ayrıştırılamıyorsa false.
    // Sözlük ekleme sırasını korur (Dictionary'ye sadece ekleme yapıldığı sürece) → JSON sırası korunur.
    private static bool TryReadObject(string? json, out Dictionary<string, string?> fields)
    {
        fields = new Dictionary<string, string?>();
        if (string.IsNullOrWhiteSpace(json))
            return true;

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return false;

            foreach (var property in doc.RootElement.EnumerateObject())
                fields[property.Name] = ToText(property.Value);   // aynı ad iki kez → sonuncusu (System.Text.Json ile aynı)
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string? ToText(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null => null,
        JsonValueKind.String => value.GetString(),
        _ => value.GetRawText()   // sayı, true/false, iç içe nesne, dizi
    };
}
