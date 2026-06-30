using CodeGenerator.Config;
using CodeGenerator.Models;
using CodeGenerator.Utils;

namespace CodeGenerator.Generators;

/// <summary>
/// Generates the ucEntity.cs code-behind for WinForms edit user controls.
/// Matches the pattern from ucAttendence.cs:
///   - Delegation (Id access + event)
///   - SetPrimaryKey / SetFk methods
///   - LoadEntity / GetEntity / ValidateData / Clear / ApplyMode
///   - FK link-clicked events
/// </summary>
public static class UserControlGenerator
{
    public static string Generate(TableDefinition table)
    {
        var w = new CodeWriter();
        string entity = table.EntityName;
        string model  = table.ModelName;
        string uc     = table.UcName;
        string param  = Helpers.ToParamName(model);

        var pk = table.PrimaryKey;
        string pkProp = pk?.PropertyName ?? $"{entity}Id";
        string pkType = pk?.CSharpType  ?? "int";

        // ── Usings ──────────────────────────────────────────────────────
        w.Line($"using {AppConfig.BllNamespace}.DTOs;")
         .Line($"using {AppConfig.BllNamespace}.ServicesFactory;")
         .Line("using System;")
         .Line("using System.Collections.Generic;")
         .Line("using System.ComponentModel;")
         .Line("using System.Data;")
         .Line("using System.Drawing;")
         .Line("using System.Linq;")
         .Line("using System.Windows.Forms;")
         .BlankLine()
         .Line($"namespace {AppConfig.UiNamespace}.UserControles.{entity}s;")
         .BlankLine()
         .Summary($"Edit user control for {entity}. Provides input fields and binding for all entity properties.")
         .Line($"public partial class {uc} : UserControl")
         .OpenBlock();

        // ── Private state ────────────────────────────────────────────────
        w.Line($"private {model}? _entity;")
         .Line("private bool _isEditMode;")
         .BlankLine();

        // ── Constructor ──────────────────────────────────────────────────
        w.Line($"public {uc}()")
         .OpenBlock()
         .Line("InitializeComponent();")
         .CloseBlock()
         .BlankLine();

        // ── DELEGATION ───────────────────────────────────────────────────
        w.Region($"DELEGATION — {pkProp} access outside control");
        w.Line($"public {pkType} {pkProp} => _entity?.{pkProp} ?? 0;")
         .BlankLine()
         .Line($"public event Action<{pkType}>? On{pkProp}Changed;")
         .BlankLine()
         .Line($"private void Raise{pkProp}Changed()")
         .OpenBlock()
         .Line($"On{pkProp}Changed?.Invoke({pkProp});")
         .CloseBlock()
         .EndRegion()
         .BlankLine();

        // ── SET PRIMARY KEY ──────────────────────────────────────────────
        w.Region("SET PRIMARY KEY");
        w.Summary($"Set / display the {pkProp} on the label. Call after Insert returns the new id.")
         .Line($"public void Set{pkProp}({pkType} {Helpers.CamelCase(pkProp)})")
         .OpenBlock()
         .Line("if (_entity == null) _entity = new();")
         .Line($"_entity.{pkProp} = {Helpers.CamelCase(pkProp)};")
         .Line($"lbl{pkProp}.Text = {Helpers.CamelCase(pkProp)} > 0 ? {Helpers.CamelCase(pkProp)}.ToString() : \"N/A\";")
         .Line($"Raise{pkProp}Changed();")
         .CloseBlock()
         .EndRegion()
         .BlankLine();

        // ── FK SETTERS ───────────────────────────────────────────────────
        foreach (var fk in table.ForeignKeys)
        {
            string fkProp    = Helpers.Pascal(fk.ParentColumn);
            string fkIdType  = "int";
            string dispProp  = fk.DisplayPropertyName;
            string paramFk   = Helpers.CamelCase(fkProp);
            string paramDisp = Helpers.CamelCase(dispProp);

            w.Region($"SET FK — {fkProp}");
            w.Summary($"Bind a selected {fk.ReferencedEntityName} to this control.")
             .Line($"public void Set{fk.ReferencedEntityName}({fkIdType} {paramFk}, string? {paramDisp} = null)")
             .OpenBlock()
             .Line("if (_entity == null) _entity = new();")
             .Line($"_entity.{fkProp}  = {paramFk};")
             .Line($"_entity.{dispProp} = {paramDisp};")
             .Line($"lbl{fkProp}.Text = {paramFk} > 0")
             .Indent()
             .Line($"? ({paramDisp} != null ? $\"{{{paramFk}}} - {{{paramDisp}}}\" : {paramFk}.ToString())")
             .Line(": \"N/A\";")
             .Outdent()
             .CloseBlock()
             .EndRegion()
             .BlankLine();
        }

        // ── LOAD ENTITY ──────────────────────────────────────────────────
        w.Region("LOAD ENTITY (Edit Mode)");
        w.Summary($"Populate all controls from an existing {entity} model (edit or view mode).")
         .Line($"public void LoadEntity({model} entity, bool isEditMode = true)")
         .OpenBlock()
         .Line("if (entity == null) return;")
         .Line("_entity    = entity;")
         .Line("_isEditMode = isEditMode;")
         .BlankLine()
         .Line($"Set{pkProp}(entity.{pkProp});")
         .BlankLine();

        // Bind FK labels
        foreach (var fk in table.ForeignKeys)
        {
            string fkProp   = Helpers.Pascal(fk.ParentColumn);
            string dispProp = fk.DisplayPropertyName;
            w.Line($"Set{fk.ReferencedEntityName}(entity.{fkProp}, entity.{dispProp});");
        }

        w.BlankLine();

        // Bind non-PK, non-FK, non-identity columns to controls
        foreach (var col in table.NonPkColumns.Where(c =>
            !c.IsIdentity && !c.IsRowVersion && !c.IsForeignKey))
        {
            string ctrl = GetControlBinding(col);
            if (ctrl != null)
                w.Line(ctrl);
        }

        w.BlankLine()
         .Line("ApplyMode();")
         .CloseBlock()
         .EndRegion()
         .BlankLine();

        // ── GET ENTITY ───────────────────────────────────────────────────
        w.Region("GET ENTITY (collect from controls)");
        w.Summary($"Collect all control values into a {model} ready for service calls.")
         .Line($"public {model} GetEntity()")
         .OpenBlock()
         .Line("if (_entity == null) _entity = new();")
         .Line($"_entity.{pkProp} = {pkProp};")
         .BlankLine();

        foreach (var col in table.NonPkColumns.Where(c =>
            !c.IsIdentity && !c.IsRowVersion && !c.IsForeignKey))
        {
            string setter = GetControlSetter(col);
            if (setter != null) w.Line(setter);
        }

        w.BlankLine()
         .Line("_entity.TenantId = ServiceFactory._currentUser.TenantId;")
         .Line("return _entity;")
         .CloseBlock()
         .EndRegion()
         .BlankLine();

        // ── VALIDATE ─────────────────────────────────────────────────────
        w.Region("VALIDATE");
        w.Summary("UI-level validation before calling the service. Returns false and shows MessageBox on error.")
         .Line("public bool ValidateData()")
         .OpenBlock();

        foreach (var fk in table.ForeignKeys)
        {
            string fkProp = Helpers.Pascal(fk.ParentColumn);
            w.Line($"if (_entity?.{fkProp} <= 0)")
             .OpenBlock()
             .Line($"MessageBox.Show(\"{fk.ReferencedEntityName} is required\");")
             .Line("return false;")
             .CloseBlock();
        }

        foreach (var col in table.NonPkColumns.Where(c =>
            !c.IsNullable && !c.IsIdentity && !c.IsRowVersion && !c.IsForeignKey))
        {
            string uiCheck = GetValidationCheck(col);
            if (uiCheck != null)
            {
                w.Line(uiCheck)
                 .OpenBlock()
                 .Line($"MessageBox.Show(\"{SplitCamel(col.PropertyName)} is required\");")
                 .Line("return false;")
                 .CloseBlock();
            }
        }

        w.Line("return true;")
         .CloseBlock()
         .EndRegion()
         .BlankLine();

        // ── CLEAR ────────────────────────────────────────────────────────
        w.Region("CLEAR");
        w.Summary("Reset all controls and internal state to defaults.")
         .Line("public void Clear()")
         .OpenBlock()
         .Line("_entity    = null;")
         .Line("_isEditMode = false;")
         .BlankLine()
         .Line($"Set{pkProp}(0);");

        foreach (var fk in table.ForeignKeys)
            w.Line($"Set{fk.ReferencedEntityName}(0);");

        foreach (var col in table.NonPkColumns.Where(c => !c.IsIdentity && !c.IsRowVersion && !c.IsForeignKey))
        {
            string clear = GetClearStatement(col);
            if (clear != null) w.Line(clear);
        }

        w.CloseBlock()
         .EndRegion()
         .BlankLine();

        // ── APPLY MODE ───────────────────────────────────────────────────
        w.Region("MODE");
        w.Line("private void ApplyMode()")
         .OpenBlock();

        foreach (var col in table.NonPkColumns.Where(c => !c.IsIdentity && !c.IsRowVersion))
            w.Line($"{GetControlName(col)}.Enabled = _isEditMode;");

        foreach (var fk in table.ForeignKeys)
            w.Line($"lnkSelect{fk.ReferencedEntityName}.Enabled = _isEditMode;");

        w.CloseBlock()
         .EndRegion()
         .BlankLine();

        // ── FK LINK EVENTS ───────────────────────────────────────────────
        w.Region("FK LINK EVENTS");
        foreach (var fk in table.ForeignKeys)
        {
            w.Line($"public event Action? OnSelect{fk.ReferencedEntityName}Clicked;")
             .BlankLine()
             .Line($"private void lnkSelect{fk.ReferencedEntityName}_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)")
             .OpenBlock()
             .Line($"OnSelect{fk.ReferencedEntityName}Clicked?.Invoke();")
             .CloseBlock()
             .BlankLine();
        }
        w.EndRegion();

        w.CloseBlock();
        return w.ToString();
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Control name / binding helpers
    // ─────────────────────────────────────────────────────────────────────

    private static string GetControlName(ColumnDefinition col)
    {
        return col.UiControl switch
        {
            WinFormsControl.NumericUpDown       => $"nud{col.PropertyName}",
            WinFormsControl.DateTimePicker      => $"dtp{col.PropertyName}",
            WinFormsControl.DateTimePickerTime  => $"dtp{col.PropertyName}",
            WinFormsControl.CheckBox            => $"chk{col.PropertyName}",
            WinFormsControl.ComboBox            => $"cb{col.PropertyName}",
            _                                   => $"txt{col.PropertyName}"
        };
    }

    private static string? GetControlBinding(ColumnDefinition col)
    {
        string ctrl = GetControlName(col);
        return col.UiControl switch
        {
            WinFormsControl.NumericUpDown      => $"{ctrl}.Value = ({DeciType(col)})entity.{col.PropertyName};",
            WinFormsControl.DateTimePicker     => $"{ctrl}.Value = entity.{col.PropertyName}{(col.IsNullable ? " ?? DateTime.Now" : "")};",
            WinFormsControl.DateTimePickerTime => $"{ctrl}.Value = entity.{col.PropertyName}{(col.IsNullable ? " ?? DateTime.Now" : "")};",
            WinFormsControl.CheckBox           => $"{ctrl}.Checked = entity.{col.PropertyName}{(col.IsNullable ? " ?? false" : "")};",
            WinFormsControl.ComboBox           => $"{ctrl}.Text = entity.{col.PropertyName} ?? \"\";",
            WinFormsControl.Label              => null,
            _                                  => $"{ctrl}.Text = entity.{col.PropertyName} ?? \"\";",
        };
    }

    private static string? GetControlSetter(ColumnDefinition col)
    {
        string ctrl = GetControlName(col);
        return col.UiControl switch
        {
            WinFormsControl.NumericUpDown      => $"_entity.{col.PropertyName} = ({col.CSharpType.TrimEnd('?')}){ctrl}.Value;",
            WinFormsControl.DateTimePicker     => $"_entity.{col.PropertyName} = {ctrl}.Value;",
            WinFormsControl.DateTimePickerTime => $"_entity.{col.PropertyName} = {ctrl}.Value;",
            WinFormsControl.CheckBox           => $"_entity.{col.PropertyName} = {ctrl}.Checked;",
            WinFormsControl.ComboBox           => $"_entity.{col.PropertyName} = {ctrl}.Text;",
            WinFormsControl.Label              => null,
            _                                  => $"_entity.{col.PropertyName} = {ctrl}.Text;",
        };
    }

    private static string? GetValidationCheck(ColumnDefinition col)
    {
        string ctrl = GetControlName(col);
        return col.UiControl switch
        {
            WinFormsControl.NumericUpDown  => $"if ({ctrl}.Value <= 0)",
            WinFormsControl.TextBox        => $"if (string.IsNullOrWhiteSpace({ctrl}.Text))",
            WinFormsControl.ComboBox       => $"if (string.IsNullOrWhiteSpace({ctrl}.Text))",
            _                              => null
        };
    }

    private static string? GetClearStatement(ColumnDefinition col)
    {
        string ctrl = GetControlName(col);
        return col.UiControl switch
        {
            WinFormsControl.NumericUpDown      => $"{ctrl}.Value = 0;",
            WinFormsControl.DateTimePicker     => $"{ctrl}.Value = DateTime.Now;",
            WinFormsControl.DateTimePickerTime => $"{ctrl}.Value = DateTime.Now;",
            WinFormsControl.CheckBox           => $"{ctrl}.Checked = false;",
            WinFormsControl.ComboBox           => $"{ctrl}.SelectedIndex = -1;",
            WinFormsControl.Label              => null,
            _                                  => $"{ctrl}.Text = string.Empty;",
        };
    }

    private static string DeciType(ColumnDefinition col) =>
        col.CSharpType.TrimEnd('?') is "decimal" or "double" or "float" ? col.CSharpType.TrimEnd('?') : "decimal";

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
        string dir  = Path.Combine(outputRoot, "UI", "UserControles", $"{table.EntityName}s");
        Directory.CreateDirectory(dir);

        File.WriteAllText(Path.Combine(dir, $"{table.UcName}.cs"), Generate(table));
        Console.WriteLine($"      [UC]      {table.UcName}.cs");
    }
}
