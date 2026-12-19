using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace PharmaTrace.Architecture.Tests;

/// <summary>A module uses another module only through its interfaces in the Application project.</summary>
public partial class ModuleTests
{
    private static readonly string[] Layers = ["Domain", "Application", "Infrastructure"];

    private static readonly string[] Modules =
        ["Identity", "Catalog", "Serialization", "Packing", "Logistics", "Pharmacy", "Recall", "Reporting", "Tracing"];

    // The tables of each module in PharmaTraceDbContext. Add the new tables here.
    private static readonly Dictionary<string, string> OwnerOfTable = new()
    {
        ["Companies"] = "Identity",
        ["Locations"] = "Identity",
        ["Users"] = "Identity",
        ["RefreshTokens"] = "Identity",
        ["AuditLogs"] = "Identity",
        ["Products"] = "Catalog",
        ["Batches"] = "Catalog",
        ["Boxes"] = "Serialization",
        ["LogisticUnits"] = "Packing",
        ["Shipments"] = "Logistics",
        ["ShipmentUnits"] = "Logistics",
        ["ShipmentExtras"] = "Logistics",
        ["Notices"] = "Logistics",
        ["OutboxMessages"] = "Messaging",
        ["IdempotencyKeys"] = "Messaging",
        ["TraceEvents"] = "Tracing",
        ["TraceEventItems"] = "Tracing",
    };

    [Fact]
    public void No_module_uses_the_tables_or_inner_classes_of_another_module()
    {
        var problems =
            from layer in Layers
            from module in Modules
            let folder = Path.Combine(SourceFolder(), layer, module)
            where Directory.Exists(folder)
            from file in Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)
            let code = File.ReadAllText(file)
            from used in InnerClasses().Matches(code).Select(match => match.Groups["module"].Value)
                .Concat(UsedTables().Matches(code).Select(match => OwnerOfTable.GetValueOrDefault(match.Groups["table"].Value, "")))
            where used != module && Modules.Contains(used)
            select $"{layer}/{module}/{Path.GetFileName(file)} uses {used}";

        Assert.Empty(problems);
    }

    [Fact]
    public void Every_table_has_an_owner()
    {
        var context = File.ReadAllText(
            Path.Combine(SourceFolder(), "Infrastructure", "Persistence", "PharmaTraceDbContext.cs"));
        var tables = DbSets().Matches(context).Select(match => match.Groups["table"].Value);

        Assert.Equal(OwnerOfTable.Keys.Order(), tables.Order());
    }

    private static string SourceFolder([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "..", "..", "src");

    [GeneratedRegex(@"PharmaTrace\.(Domain|Infrastructure)\.(?<module>\w+)")]
    private static partial Regex InnerClasses();

    [GeneratedRegex(@"\bdb\.(?<table>\w+)")]
    private static partial Regex UsedTables();

    [GeneratedRegex(@"DbSet<\w+> (?<table>\w+)")]
    private static partial Regex DbSets();
}
