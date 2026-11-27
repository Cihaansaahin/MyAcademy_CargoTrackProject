using CargoTrack.DTO.Common;
using Microsoft.EntityFrameworkCore;

namespace CargoTrack.Business.Extensions;

public static class QueryableExtensions
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    // Sayfalama SQL'de yapılır: COUNT(*) + OFFSET/FETCH. Tablo belleğe hiç çekilmez.
    // Çağıran sorgu mutlaka OrderBy'lı olmalı; sırasız Skip/Take her seferinde farklı satır getirebilir.
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query, int page, int pageSize = DefaultPageSize)
    {
        // Kullanıcıdan gelen değere güvenme: ?pageSize=1000000 tüm tabloyu çekmesin
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var totalCount = await query.CountAsync();
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new PagedResult<T>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount
        };
    }
}
