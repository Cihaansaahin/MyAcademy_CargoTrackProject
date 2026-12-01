using CargoTrack.Entity.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Text;

namespace CargoTrack.DataAccess.Configurations
{
    public class CargoConfiguration : IEntityTypeConfiguration<Cargo>
    {
        public void Configure(EntityTypeBuilder<Cargo> builder)
        {
            // Metin alanları
            builder.Property(x => x.TrackingNumber).HasMaxLength(20);
            builder.Property(x => x.Content).HasMaxLength(200);
            builder.Property(x => x.DeliveryCodeHash).HasMaxLength(64);   // HMAC-SHA256 = 32 bayt = 64 hex karakter

            // Ölçüler
            builder.Property(x => x.Weight).HasPrecision(10, 2);
            builder.Property(x => x.Width).HasPrecision(10, 2);
            builder.Property(x => x.Length).HasPrecision(10, 2);
            builder.Property(x => x.Height).HasPrecision(10, 2);
            builder.Property(x => x.Desi).HasPrecision(10, 2);
            builder.Property(x => x.ChargeableWeight).HasPrecision(10, 2);

            // Para
            builder.Property(x => x.Price).HasPrecision(18, 2);

            // Index'ler
            builder.HasIndex(x => x.TrackingNumber).IsUnique();
            builder.HasIndex(x => x.Status);

            // Faz 8 — OPTIMISTIC CONCURRENCY: EF, Cargo UPDATE'ine "WHERE Status = @okunanDurum" ekler.
            // İki görevli aynı anda aynı kargoyu ilerletirse ikincisinin UPDATE'i 0 satır etkiler
            // → DbUpdateConcurrencyException (CargoService yakalar). Kolon değişmez, sadece EF davranışı.
            builder.Property(x => x.Status).IsConcurrencyToken();

            // Faz 9 — DENEME SAYACI da token: yanlış kod denemeleri aynı anda (paralel istek) gelirse
            // hepsi "0 deneme" okuyup 1 yazardı → 5 hak sınırı script'le delinirdi (lost update).
            // Token ile UPDATE "WHERE DeliveryCodeFailedAttempts = @okunan" olur, aynı anda gelenlerden sadece biri yazar.
            builder.Property(x => x.DeliveryCodeFailedAttempts).IsConcurrencyToken();
        }
    }
}
