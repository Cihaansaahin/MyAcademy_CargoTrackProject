using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CargoTrack.DataAccess.Extensions;

public static class DbUpdateExceptionExtensions
{
    // SQL Server hata kodları: 2601 = unique INDEX ihlali, 2627 = unique CONSTRAINT ihlali.
    // Bu bilgi SQL Server'a özgü → DataAccess'te durur; Business sadece "benzersizlik mi patladı?" diye sorar.
    public static bool IsUniqueViolation(this DbUpdateException ex, string indexName)
        => ex.InnerException is SqlException { Number: 2601 or 2627 } sql
           && sql.Message.Contains(indexName, StringComparison.OrdinalIgnoreCase);
}
