using CodeGenerator.Config;
using CodeGenerator.Models;
using CodeGenerator.Utils;

namespace CodeGenerator.Generators;

/// <summary>
/// Generates ucEntityDetails.cs — a read-only view control
/// that loads an entity via the service layer and displays it in labels.
/// Pattern: ucAttendenceDetails from the sample.
/// </summary>
public static class UserControlDetailsGenerator
{
    public static string Generate(TableDefinition table)
    {
        var w = new CodeWriter();
        string entity  = table.EntityName;
        string model   = table.ModelName;
        string svc     = table.ServiceName;
        string uc      = table.UcDetailsName;

        var pk     = table.PrimaryKey;
        string pkProp = pk?.PropertyName ?? $"{entity}Id";
        string pkType = pk?.CSharpType  ?? "int";

        // ── Usings ──────────────────────────────────────────────────────
        w.Line($"using {AppConfig.BllNamespace}.CurrentUserSystem;")
         .Line($"using {AppConfig.BllNamespace}.DTOs;")
         .Line($"using {AppConfig.BllNamespace}.Services;")
         .Line($"using {AppConfig.BllNamespace}.Utils;")
         .Line("using System;")
         .Line("using System.Windows.Forms;")
         .BlankLine()
         .Line($"namespace {AppConfig.UiNamespace}.UserControles.{entity}s;")
         .BlankLine()
         .Summary($"Read-only detail view for {entity}. Displays all fields as labels.")
         .Line($"public partial class {uc} : UserControl")
         .OpenBlock();

        // ── Private state ────────────────────────────────────────────────
        w.Line($"private {svc}? _{Helpers.CamelCase(svc)};")
         .Line("private CurrentUser? _currentUser;")
         .Line($"private {model}? _{Helpers.CamelCase(entity)};")
         .BlankLine();

        // ── Constructor ──────────────────────────────────────────────────
        w.Line($"public {uc}()")
         .OpenBlock()
         .Line("InitializeComponent();")
         .CloseBlock()
         .BlankLine();

        // ── DELEGATION ───────────────────────────────────────────────────
        w.Region($"DELEGATION — {pkProp} access outside control");
        w.Line($"public {pkType} {pkProp} => _{Helpers.CamelCase(entity)}?.{pkProp} ?? 0;")
         .BlankLine()
         .Line($"public event Action<{pkType}>? On{entity}Loaded;")
         .BlankLine()
         .Line($"private void Raise{entity}Loaded()")
         .OpenBlock()
         .Line($"On{entity}Loaded?.Invoke({pkProp});")
         .CloseBlock()
         .EndRegion()
         .BlankLine();

        // ── INIT ─────────────────────────────────────────────────────────
        w.Region("INIT (Dependency Injection)");
        w.Summary($"Must be called before Load{entity}. Inject service and current user.")
         .Line($"public void Init({svc} {Helpers.CamelCase(svc)}, CurrentUser currentUser)")
         .OpenBlock()
         .Line($"_{Helpers.CamelCase(svc)} = {Helpers.CamelCase(svc)};")
         .Line("_currentUser = currentUser;")
         .CloseBlock()
         .EndRegion()
         .BlankLine();

        // ── LOAD ─────────────────────────────────────────────────────────
        w.Region($"LOAD {entity.ToUpper()}");
        w.Summary($"Load and display a {entity} by its primary key.")
         .Line($"public Result<bool> Load{entity}({pkType} {Helpers.CamelCase(pkProp)})")
         .OpenBlock()
         .Line($"if (_{Helpers.CamelCase(svc)} == null || _currentUser == null)")
         .Indent().Line("return Result<bool>.Failure(\"Control not initialized\");").Outdent()
         .BlankLine()
         .Line($"var result = _{Helpers.CamelCase(svc)}.GetById({Helpers.CamelCase(pkProp)});")
         .Line("if (!result.IsSuccess)")
         .OpenBlock()
         .Line($"_{Helpers.CamelCase(entity)} = null;")
         .Line("ClearLabels();")
         .Line("return Result<bool>.Failure(result.Errors);")
         .CloseBlock()
         .BlankLine()
         .Line($"_{Helpers.CamelCase(entity)} = result.Data;")
         .Line($"BindData(_{Helpers.CamelCase(entity)}!);")
         .Line($"Raise{entity}Loaded();")
         .Line("return Result<bool>.Success(true);")
         .CloseBlock()
         .EndRegion()
         .BlankLine();

        // ── BIND DATA ────────────────────────────────────────────────────
        w.Region("BIND DATA TO UI");
        w.Line($"private void BindData({model} {Helpers.CamelCase(entity)})")
         .OpenBlock();

        // PK
        w.Line($"lbl{pkProp}.Text = {Helpers.CamelCase(entity)}.{pkProp}.ToString();");

        // All non-PK, non-rowversion fields
        foreach (var col in table.NonPkColumns.Where(c => !c.IsRowVersion && !c.IsIdentity))
        {
            string prop    = col.PropertyName;
            string lblName = $"lbl{prop}";
            string binding = FormatBinding(col, Helpers.CamelCase(entity), prop);
            w.Line($"{lblName}.Text = {binding};");
        }

        // View columns (FK display names)
        foreach (var vc in table.ViewColumns)
            w.Line($"lbl{vc.PropertyName}.Text = {Helpers.CamelCase(entity)}.{vc.PropertyName} ?? \"-\";");

        w.CloseBlock()
         .EndRegion()
         .BlankLine();

        // ── CLEAR ────────────────────────────────────────────────────────
        w.Region("CLEAR UI");
        w.Line("private void ClearLabels()")
         .OpenBlock()
         .Line($"lbl{pkProp}.Text = \"-\";");

        foreach (var col in table.NonPkColumns.Where(c => !c.IsRowVersion && !c.IsIdentity))
            w.Line($"lbl{col.PropertyName}.Text = \"-\";");

        foreach (var vc in table.ViewColumns)
            w.Line($"lbl{vc.PropertyName}.Text = \"-\";");

        w.CloseBlock()
         .EndRegion();

        w.CloseBlock(); // class
        return w.ToString();
    }

    // ─────────────────────────────────────────────────────────────────────

    /// <summary>Build a .Text binding expression based on column type.</summary>
    private static string FormatBinding(ColumnDefinition col, string objVar, string prop)
    {
        string access = $"{objVar}.{prop}";
        return col.CSharpType.TrimEnd('?') switch
        {
            "DateTime" => $"{access}{(col.IsNullable ? "?" : "")}.ToShortDateString()",
            "TimeSpan" => $"{access}{(col.IsNullable ? "?" : "")}.ToString(@\"hh\\:mm\")",
            "decimal"  => $"{access}.ToString(\"0.##\")",
            "double"   => $"{access}.ToString(\"0.##\")",
            "bool"     => $"({access} ? \"Yes\" : \"No\")",
            "string"   => $"{access} ?? \"-\"",
            _          => $"{access}.ToString()"
        };
    }

    // ── Designer (read-only labels only) ─────────────────────────────────

    public static string GenerateDesigner(TableDefinition table)
    {
        var w = new CodeWriter();
        string entity = table.EntityName;
        string uc     = table.UcDetailsName;
        var pk        = table.PrimaryKey;
        string pkProp = pk?.PropertyName ?? $"{entity}Id";

        // Build all display rows
        var rows = new List<(string caption, string lblName)>
        {
            (SplitCamel(pkProp) + " :", $"lbl{pkProp}")
        };

        foreach (var col in table.NonPkColumns.Where(c => !c.IsRowVersion && !c.IsIdentity))
            rows.Add((SplitCamel(col.PropertyName) + " :", $"lbl{col.PropertyName}"));

        foreach (var vc in table.ViewColumns)
            rows.Add((SplitCamel(vc.PropertyName) + " :", $"lbl{vc.PropertyName}"));

        const int LblX   = 30;
        const int ValX   = 170;
        const int RowH   = 28;
        int y            = 10;
        int tabIdx       = 0;

        w.Line($"namespace {AppConfig.UiNamespace}.UserControles.{entity}s;")
         .BlankLine()
         .Line($"partial class {uc}")
         .OpenBlock()
         .Line("private System.ComponentModel.IContainer components = null;")
         .BlankLine()
         .Line("protected override void Dispose(bool disposing)")
         .OpenBlock()
         .Line("if (disposing && (components != null)) components.Dispose();")
         .Line("base.Dispose(disposing);")
         .CloseBlock()
         .BlankLine()
         .Line("#region Component Designer generated code")
         .Line("private void InitializeComponent()")
         .OpenBlock();

        // Instantiate
        foreach (var (cap, lbl) in rows)
        {
            string capName = lbl + "Caption";
            w.Line($"{capName} = new Label();")
             .Line($"{lbl}     = new Label();");
        }

        w.Line("SuspendLayout();")
         .BlankLine();

        foreach (var (cap, lbl) in rows)
        {
            string capName = lbl + "Caption";
            w.Line($"// {capName}")
             .Line($"{capName}.AutoSize = true;")
             .Line($"{capName}.Location = new Point({LblX}, {y});")
             .Line($"{capName}.Name     = \"{capName}\";")
             .Line($"{capName}.Text     = \"{cap}\";")
             .Line($"{capName}.TabIndex = {tabIdx++};")
             .BlankLine();

            w.Line($"// {lbl}")
             .Line($"{lbl}.AutoSize = true;")
             .Line($"{lbl}.Location = new Point({ValX}, {y});")
             .Line($"{lbl}.Name     = \"{lbl}\";")
             .Line($"{lbl}.Text     = \"-\";")
             .Line($"{lbl}.TabIndex = {tabIdx++};")
             .BlankLine();

            y += RowH;
        }

        w.Line($"// {uc}")
         .Line("AutoScaleDimensions = new SizeF(7F, 15F);")
         .Line("AutoScaleMode       = AutoScaleMode.Font;")
         .Line("Controls.AddRange(new Control[]")
         .OpenBlock();

        foreach (var (_, lbl) in rows)
            w.Line($"{lbl}Caption, {lbl},");

        w.CloseBlock(");")
         .Line($"Name = \"{uc}\";")
         .Line($"Size = new Size({ValX + 180}, {y + 10});")
         .Line("ResumeLayout(false);")
         .Line("PerformLayout();")
         .CloseBlock()
         .BlankLine()
         .Line("#endregion")
         .BlankLine();

        // Private fields
        foreach (var (_, lbl) in rows)
        {
            w.Line($"private Label {lbl}Caption;");
            w.Line($"private Label {lbl};");
        }

        w.CloseBlock();
        return w.ToString();
    }

    private static string SplitCamel(string s)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char c in s)
        {
            if (char.IsUpper(c) && sb.Length > 0) sb.Append(' ');
            sb.Append(c);
        }
        return sb.ToString();
    }

    // ── Entry point ──────────────────────────────────────────────────────
    public static void Generate(TableDefinition table, string outputRoot)
    {
        string dir = Path.Combine(outputRoot, "UI", "UserControles", $"{table.EntityName}s");
        Directory.CreateDirectory(dir);

        File.WriteAllText(Path.Combine(dir, $"{table.UcDetailsName}.cs"),         Generate(table));
        File.WriteAllText(Path.Combine(dir, $"{table.UcDetailsName}.Designer.cs"), GenerateDesigner(table));

        Console.WriteLine($"      [UCDetails] {table.UcDetailsName}.cs");
        Console.WriteLine($"      [UCDetails] {table.UcDetailsName}.Designer.cs");
    }
}
