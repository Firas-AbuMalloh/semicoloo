using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using System.Linq;

namespace SemiColon.Models.Models.Debug;

public static class EfModelDebugger
{
    public static string DumpRelationships(MyDbContext context)
    {
        var lines = new List<string>();

        foreach (var entityType in context.Model.GetEntityTypes())
        {
            var tableName = entityType.GetTableName();

            foreach (var fk in entityType.GetForeignKeys())
            {
                var dependentEntity = entityType.ClrType.Name;
                var principalEntity = fk.PrincipalEntityType.ClrType.Name;

                var dependentColumns = string.Join(",", fk.Properties.Select(p => p.Name));
                var principalKey = string.Join(",", fk.PrincipalKey.Properties.Select(p => p.Name));

                var depNav = fk.DependentToPrincipal?.Name ?? "";
                var prinNav = fk.PrincipalToDependent?.Name ?? "";

                lines.Add(
                    $"{dependentEntity}({tableName}).[{dependentColumns}] -> {principalEntity}([{principalKey}])  Nav: {depNav} / {prinNav}");
            }
        }

        return string.Join(Environment.NewLine, lines);
    }
}
