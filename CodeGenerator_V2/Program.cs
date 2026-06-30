using CodeGenerator.Config;
using CodeGenerator.Generators;
using CodeGenerator.SqlReader;
using System;
using System.IO;
using System.Linq;

public class Program
{
    public static void Main(string[] args)
    {
        // ── Defaults (adjust to your environment) ────────────────────────
        string? tableName = "ProductType";
        string? outputRoot = @"C:\Users\benm2\Desktop\VS_Projects\DemoForCodeGenerator\DemoForCodeGenerator\UserControles";
        string? uiNamespace = "Agriculture_System_V1";
        bool pictureBox = false;

        // ── Parse command line ───────────────────────────────────────────
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--table" && i + 1 < args.Length)
                tableName = args[++i];
            else if (args[i] == "--output" && i + 1 < args.Length)
                outputRoot = args[++i];
            else if (args[i] == "--namespace" && i + 1 < args.Length)
                uiNamespace = args[++i];
            else if (args[i] == "--picturebox")
                pictureBox = true;
        }

        if (string.IsNullOrWhiteSpace(tableName))
        {
            Console.WriteLine("Please specify a table name with --table <tablename>");
            return;
        }

        // ── Configure the generator (namespace + optional picture box) ───
        AppConfig.UiNamespace = uiNamespace;
        AppConfig.IncludePictureBoxInUserControl = pictureBox;

        // ── Read database schema ─────────────────────────────────────────
        Console.WriteLine($"Looking for table '{tableName}' in the database...");
        var reader = new DatabaseReader();          // uses AppConfig.ConnectionString
        var allTables = reader.ReadAll();

        var table = allTables.FirstOrDefault(t =>
            t.TableName.Equals(tableName, StringComparison.OrdinalIgnoreCase));

        if (table == null)
        {
            Console.WriteLine($"ERROR: Table '{tableName}' not found in the database.");
            return;
        }

        // ── Generate the designer file ───────────────────────────────────
        // DesignerGenerator.Generate will create the folder
        //   {outputRoot}/UI/UserControles/{EntityName}s/
        // and write the .Designer.cs file inside it.
        DesignerGenerator.Generate(table, outputRoot);

        string expectedFile = Path.Combine(
            outputRoot,
            "UI",
            "UserControles",
            $"{table.EntityName}s",
            $"{table.UcName}.Designer.cs");

        Console.WriteLine($"Designer file created: {Path.GetFullPath(expectedFile)}");
        Console.WriteLine("Done.");
    }
}