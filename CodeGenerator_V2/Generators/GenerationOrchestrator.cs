using CodeGenerator.Config;
using CodeGenerator.Models;

namespace CodeGenerator.Generators;

/// <summary>
/// Orchestrates all generators for a single table.
/// Controls which artifacts are generated.
/// </summary>
public static class GenerationOrchestrator
{
    public static GenerationOptions DefaultOptions => new();

    public static void RunAll(List<TableDefinition> tables,
                              string outputRoot,
                              GenerationOptions? options = null)
    {
        options ??= DefaultOptions;

        // Ensure output directories exist
        foreach (string sub in new[]
        {
            Path.Combine(outputRoot, "DAL", "DTOs"),
            Path.Combine(outputRoot, "DAL", "Repositories"),
            Path.Combine(outputRoot, "BLL", "DTOs"),
            Path.Combine(outputRoot, "BLL", "Services"),
            Path.Combine(outputRoot, "UI",  "UserControles"),
        })
            Directory.CreateDirectory(sub);

        int total = 0;
        foreach (var table in tables)
        {
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"  ▶  Generating for: {table.TableName} ({table.EntityName})");
            Console.ResetColor();

            try
            {
                if (options.GenerateDtos)
                    DtoGenerator.Generate(table, outputRoot);

                if (options.GenerateRepositories)
                    RepositoryGenerator.Generate(table, outputRoot);

                if (options.GenerateServices)
                    ServiceGenerator.Generate(table, outputRoot);

                if (options.GenerateUserControls)
                {
                    UserControlGenerator.Generate(table, outputRoot);
                    DesignerGenerator.Generate(table, outputRoot);
                }

                if (options.GenerateDetailsControls)
                    UserControlDetailsGenerator.Generate(table, outputRoot);

                total++;
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine($"      ✓ Done ({table.EntityName})");
                Console.ResetColor();
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"      ✗ ERROR for {table.TableName}: {ex.Message}");
                Console.ResetColor();
            }
        }

        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"  ════════════════════════════════════════════");
        Console.WriteLine($"  Generation complete: {total}/{tables.Count} tables processed.");
        Console.WriteLine($"  Output: {Path.GetFullPath(outputRoot)}");
        Console.ResetColor();
    }
}

public class GenerationOptions
{
    public bool GenerateDtos            { get; set; } = true;
    public bool GenerateRepositories    { get; set; } = true;
    public bool GenerateServices        { get; set; } = true;
    public bool GenerateUserControls    { get; set; } = true;
    public bool GenerateDetailsControls { get; set; } = true;
}
