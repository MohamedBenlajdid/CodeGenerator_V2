using CodeGenerator.Config;
using CodeGenerator.Models;
using CodeGenerator.Utils;

namespace CodeGenerator.Generators;

/// <summary>
/// Generates DAL DTOs and BLL Models for a given table.
///
/// DTO   → flat DB-layer object, matches SP parameters exactly.
/// Model → BLL-layer object with ViewColumns (FK display names) added.
/// </summary>
public static class DtoGenerator
{
    // ── DTO ───────────────────────────────────────────────────────────────
    public static string GenerateDto(TableDefinition table)
    {
        var w = new CodeWriter();

        w.Line($"namespace {AppConfig.DalNamespace}.DTOs;")
         .BlankLine()
         .Summary($"Data Transfer Object for [{table.SchemaName}].[{table.TableName}].")
         .Line($"public class {table.DtoName}")
         .OpenBlock();

        // All columns
        foreach (var col in table.Columns)
        {
            string attr = col.IsRowVersion ? " // rowversion – used for optimistic concurrency" : "";
            w.Line($"public {col.CSharpType} {col.PropertyName} {{ get; set; }}{attr}");
        }

        w.CloseBlock();
        return w.ToString();
    }

    // ── Model (BLL) ────────────────────────────────────────────────────────
    public static string GenerateModel(TableDefinition table)
    {
        var w = new CodeWriter();

        w.Line($"namespace {AppConfig.BllNamespace}.DTOs;")
         .BlankLine()
         .Summary($"Business-layer model for {table.EntityName}. Extends DTO columns with view/display fields.")
         .Line($"public class {table.ModelName}")
         .OpenBlock();

        // All columns from DTO
        foreach (var col in table.Columns)
            w.Line($"public {col.CSharpType} {col.PropertyName} {{ get; set; }}");

        // View columns from FK joins
        if (table.ViewColumns.Count > 0)
        {
            w.BlankLine()
             .Line("// ── View / display columns (populated by JOINs in SPs or service layer) ──");
            foreach (var vc in table.ViewColumns)
                w.Line($"public {vc.CSharpType} {vc.PropertyName} {{ get; set; }}");
        }

        w.CloseBlock();
        return w.ToString();
    }

    // ── Save both files ────────────────────────────────────────────────────
    public static void Generate(TableDefinition table, string outputRoot)
    {
        // DAL DTO
        string dtoPath = Path.Combine(outputRoot, "DAL", "DTOs", $"{table.DtoName}.cs");
        File.WriteAllText(dtoPath, GenerateDto(table));

        // BLL Model
        string modelPath = Path.Combine(outputRoot, "BLL", "DTOs", $"{table.ModelName}.cs");
        File.WriteAllText(modelPath, GenerateModel(table));

        Directory.CreateDirectory(Path.GetDirectoryName(dtoPath)!);
        Directory.CreateDirectory(Path.GetDirectoryName(modelPath)!);
        File.WriteAllText(dtoPath, GenerateDto(table));
        File.WriteAllText(modelPath, GenerateModel(table));

        Console.WriteLine($"      [DTO]   {table.DtoName}.cs");
        Console.WriteLine($"      [Model] {table.ModelName}.cs");
    }
}
