using CodeGenerator.Config;
using CodeGenerator.Models;
using CodeGenerator.Utils;

namespace CodeGenerator.Generators;

/// <summary>
/// Generates the ucEntity.Designer.cs file with InitializeComponent()
/// that places labels + input controls for every field, plus FK link labels
/// and an optional PictureBox banner at the top.
///
/// Layout engine:
///   Column 1 (label) : x=30
///   Column 2 (input) : x=160
///   Row height       : 32px
///   Start Y (after header) : depends on PictureBox presence
/// </summary>
public static class DesignerGenerator
{
    // ── Layout constants ─────────────────────────────────────────────────
    private const int LabelX    = 30;
    private const int InputX    = 160;
    private const int RowHeight = 32;
    private const int InputW    = 160;
    private const int InputH    = 23;
    private const int PicH      = 130;
    private const int PicMargin = 10;

    public static string Generate(TableDefinition table)
    {
        var w = new CodeWriter();
        string entity = table.EntityName;
        string uc     = table.UcName;

        var pk  = table.PrimaryKey;
        string pkProp = pk?.PropertyName ?? $"{entity}Id";

        // Build the field list we need to render
        var fields = BuildFieldList(table);
        bool hasPic = AppConfig.IncludePictureBoxInUserControl;

        // Starting Y for fields (after optional picture box + PK + FK rows)
        int headerRowCount = 1 + table.ForeignKeys.Count; // PK row + each FK row
        int startY = (hasPic ? PicH + PicMargin : 10)
                   + headerRowCount * RowHeight;

        // ── Namespace + class ────────────────────────────────────────────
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
         .BlankLine();

        // ── #region InitializeComponent ──────────────────────────────────
        w.Line("#region Component Designer generated code")
         .BlankLine()
         .Line("private void InitializeComponent()")
         .OpenBlock();

        // Declare all controls
        DeclareControls(w, table, fields, hasPic, pkProp);

        w.Line("SuspendLayout();")
         .BlankLine();

        int currentY = hasPic ? PicH + PicMargin : 10;

        // PictureBox
        if (hasPic)
        {
            int ucWidth = InputX + InputW + 30;
            int picX = (ucWidth - 180) / 2;
            w.Line("// pictureBox1")
             .Line($"pictureBox1.Image    = Properties.Resources.entity_icon;")
             .Line($"pictureBox1.Location = new Point({picX}, 5);")
             .Line($"pictureBox1.Name     = \"pictureBox1\";")
             .Line($"pictureBox1.Size     = new Size(180, {PicH - 10});")
             .Line("pictureBox1.SizeMode = PictureBoxSizeMode.Zoom;")
             .Line("pictureBox1.TabIndex = 0;")
             .Line("pictureBox1.TabStop  = false;")
             .BlankLine();
        }

        int tabIdx = hasPic ? 1 : 0;

        // PK row (read-only label pair)
        WriteRowPair(w, ref currentY, ref tabIdx,
            $"lbl{pkProp}Caption", $"{SplitCamel(pkProp)} :",
            $"lbl{pkProp}", "[???]",
            isLabel: true);

        // FK rows (label + display label + link)
        foreach (var fk in table.ForeignKeys)
        {
            string fkProp   = Helpers.Pascal(fk.ParentColumn);
            string dispProp = fk.DisplayPropertyName;
            string caption  = SplitCamel(fkProp) + " :";

            // caption label
            w.Line($"// lbl{fkProp}Caption")
             .Line($"lbl{fkProp}Caption.AutoSize = true;")
             .Line($"lbl{fkProp}Caption.Location = new Point({LabelX}, {currentY});")
             .Line($"lbl{fkProp}Caption.Name     = \"lbl{fkProp}Caption\";")
             .Line($"lbl{fkProp}Caption.Text     = \"{caption}\";")
             .Line($"lbl{fkProp}Caption.TabIndex = {tabIdx++};")
             .BlankLine();

            // value label
            w.Line($"// lbl{fkProp}")
             .Line($"lbl{fkProp}.AutoSize = true;")
             .Line($"lbl{fkProp}.Location = new Point({InputX}, {currentY});")
             .Line($"lbl{fkProp}.Name     = \"lbl{fkProp}\";")
             .Line($"lbl{fkProp}.Text     = \"[???]\";")
             .Line($"lbl{fkProp}.TabIndex = {tabIdx++};")
             .BlankLine();

            // select link
            int linkX = InputX + 80;
            w.Line($"// lnkSelect{fk.ReferencedEntityName}")
             .Line($"lnkSelect{fk.ReferencedEntityName}.AutoSize = true;")
             .Line($"lnkSelect{fk.ReferencedEntityName}.Location = new Point({linkX}, {currentY});")
             .Line($"lnkSelect{fk.ReferencedEntityName}.Name     = \"lnkSelect{fk.ReferencedEntityName}\";")
             .Line($"lnkSelect{fk.ReferencedEntityName}.Text     = \"Select {fk.ReferencedEntityName}\";")
             .Line($"lnkSelect{fk.ReferencedEntityName}.TabIndex = {tabIdx++};")
             .Line($"lnkSelect{fk.ReferencedEntityName}.TabStop  = true;")
             .Line($"lnkSelect{fk.ReferencedEntityName}.LinkClicked += lnkSelect{fk.ReferencedEntityName}_LinkClicked;")
             .BlankLine();

            currentY += RowHeight;
        }

        // Regular field rows
        foreach (var field in fields)
        {
            WriteFieldRow(w, field, ref currentY, ref tabIdx);
        }

        // Total UC height
        int ucH = currentY + 20;
        int ucW = InputX + InputW + 30;

        // ── UserControl setup ────────────────────────────────────────────
        w.Line($"// {uc}")
         .Line($"AutoScaleDimensions = new SizeF(7F, 15F);")
         .Line("AutoScaleMode       = AutoScaleMode.Font;");

        // Add all controls
        w.Line("Controls.AddRange(new Control[]")
         .OpenBlock();
        if (hasPic) w.Line("pictureBox1,");
        w.Line($"lbl{pkProp}Caption, lbl{pkProp},");
        foreach (var fk in table.ForeignKeys)
        {
            string fkProp = Helpers.Pascal(fk.ParentColumn);
            w.Line($"lbl{fkProp}Caption, lbl{fkProp}, lnkSelect{fk.ReferencedEntityName},");
        }
        foreach (var f in fields)
            w.Line($"{f.CaptionName}, {f.ControlName},");
        w.CloseBlock(");");

        w.Line($"Name = \"{uc}\";")
         .Line($"Size = new Size({ucW}, {ucH});");

        if (hasPic)
            w.Line("((System.ComponentModel.ISupportInitialize)pictureBox1).EndInit();");

        w.Line("ResumeLayout(false);")
         .Line("PerformLayout();")
         .CloseBlock()  // InitializeComponent
         .BlankLine()
         .Line("#endregion")
         .BlankLine();

        // ── Private field declarations ───────────────────────────────────
        DeclarePrivateFields(w, table, fields, hasPic, pkProp);

        w.CloseBlock(); // partial class
        return w.ToString();
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Field descriptor
    // ─────────────────────────────────────────────────────────────────────

    private record FieldDescriptor(
        ColumnDefinition Column,
        string CaptionName,
        string ControlName,
        string ControlType,
        string CaptionText);

    private static List<FieldDescriptor> BuildFieldList(TableDefinition table)
    {
        var list = new List<FieldDescriptor>();
        foreach (var col in table.NonPkColumns.Where(c =>
            !c.IsIdentity && !c.IsRowVersion && !c.IsForeignKey))
        {
            string prop     = col.PropertyName;
            string caption  = SplitCamel(prop) + " :";
            string ctrlName = col.UiControl switch
            {
                WinFormsControl.NumericUpDown      => $"nud{prop}",
                WinFormsControl.DateTimePicker     => $"dtp{prop}",
                WinFormsControl.DateTimePickerTime => $"dtp{prop}",
                WinFormsControl.CheckBox           => $"chk{prop}",
                WinFormsControl.ComboBox           => $"cb{prop}",
                _                                  => $"txt{prop}"
            };
            string ctrlType = col.UiControl switch
            {
                WinFormsControl.NumericUpDown      => "NumericUpDown",
                WinFormsControl.DateTimePicker     => "DateTimePicker",
                WinFormsControl.DateTimePickerTime => "DateTimePicker",
                WinFormsControl.CheckBox           => "CheckBox",
                WinFormsControl.ComboBox           => "ComboBox",
                _                                  => "TextBox"
            };
            list.Add(new FieldDescriptor(col, $"lbl{prop}Caption", ctrlName, ctrlType, caption));
        }
        return list;
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Writers
    // ─────────────────────────────────────────────────────────────────────

    private static void DeclareControls(CodeWriter w, TableDefinition table,
        List<FieldDescriptor> fields, bool hasPic, string pkProp)
    {
        if (hasPic)
            w.Line("pictureBox1        = new PictureBox();");

        w.Line($"lbl{pkProp}Caption = new Label();")
         .Line($"lbl{pkProp}        = new Label();");

        foreach (var fk in table.ForeignKeys)
        {
            string fkProp = Helpers.Pascal(fk.ParentColumn);
            w.Line($"lbl{fkProp}Caption                 = new Label();")
             .Line($"lbl{fkProp}                        = new Label();")
             .Line($"lnkSelect{fk.ReferencedEntityName} = new LinkLabel();");
        }

        foreach (var f in fields)
        {
            w.Line($"{f.CaptionName} = new Label();");
            w.Line($"{f.ControlName} = new {f.ControlType}();");
        }

        if (hasPic)
            w.Line("((System.ComponentModel.ISupportInitialize)pictureBox1).BeginInit();");
    }

    private static void WriteRowPair(CodeWriter w, ref int y, ref int ti,
        string capName, string capText, string valName, string valText, bool isLabel)
    {
        w.Line($"// {capName}")
         .Line($"{capName}.AutoSize = true;")
         .Line($"{capName}.Location = new Point({LabelX}, {y});")
         .Line($"{capName}.Name     = \"{capName}\";")
         .Line($"{capName}.Text     = \"{capText}\";")
         .Line($"{capName}.TabIndex = {ti++};")
         .BlankLine();

        w.Line($"// {valName}")
         .Line($"{valName}.AutoSize = true;")
         .Line($"{valName}.Location = new Point({InputX}, {y});")
         .Line($"{valName}.Name     = \"{valName}\";")
         .Line($"{valName}.Text     = \"{valText}\";")
         .Line($"{valName}.TabIndex = {ti++};")
         .BlankLine();

        y += RowHeight;
    }

    private static void WriteFieldRow(CodeWriter w, FieldDescriptor f,
        ref int y, ref int ti)
    {
        var col = f.Column;

        // Caption label
        w.Line($"// {f.CaptionName}")
         .Line($"{f.CaptionName}.AutoSize = true;")
         .Line($"{f.CaptionName}.Location = new Point({LabelX}, {y});")
         .Line($"{f.CaptionName}.Name     = \"{f.CaptionName}\";")
         .Line($"{f.CaptionName}.Text     = \"{f.CaptionText}\";")
         .Line($"{f.CaptionName}.TabIndex = {ti++};")
         .BlankLine();

        // Input control
        w.Line($"// {f.ControlName}");
        switch (col.UiControl)
        {
            case WinFormsControl.NumericUpDown:
                w.Line($"{f.ControlName}.Location      = new Point({InputX}, {y});")
                 .Line($"{f.ControlName}.Name          = \"{f.ControlName}\";")
                 .Line($"{f.ControlName}.Size          = new Size({InputW}, {InputH});")
                 .Line($"{f.ControlName}.TabIndex      = {ti++};")
                 .Line($"{f.ControlName}.DecimalPlaces = {(col.Scale > 0 ? col.Scale : 0)};");
                if (col.CSharpType.StartsWith("decimal") || col.CSharpType.StartsWith("double"))
                    w.Line($"{f.ControlName}.Maximum = 999999.99M;");
                break;

            case WinFormsControl.DateTimePicker:
                w.Line($"{f.ControlName}.Format   = DateTimePickerFormat.Short;")
                 .Line($"{f.ControlName}.Location = new Point({InputX}, {y});")
                 .Line($"{f.ControlName}.Name     = \"{f.ControlName}\";")
                 .Line($"{f.ControlName}.Size     = new Size({InputW}, {InputH});")
                 .Line($"{f.ControlName}.TabIndex = {ti++};");
                break;

            case WinFormsControl.DateTimePickerTime:
                w.Line($"{f.ControlName}.Format     = DateTimePickerFormat.Time;")
                 .Line($"{f.ControlName}.ShowUpDown = true;")
                 .Line($"{f.ControlName}.Location   = new Point({InputX}, {y});")
                 .Line($"{f.ControlName}.Name       = \"{f.ControlName}\";")
                 .Line($"{f.ControlName}.Size       = new Size({InputW}, {InputH});")
                 .Line($"{f.ControlName}.TabIndex   = {ti++};");
                break;

            case WinFormsControl.CheckBox:
                w.Line($"{f.ControlName}.AutoSize = true;")
                 .Line($"{f.ControlName}.Location = new Point({InputX}, {y});")
                 .Line($"{f.ControlName}.Name     = \"{f.ControlName}\";")
                 .Line($"{f.ControlName}.TabIndex = {ti++};");
                break;

            case WinFormsControl.ComboBox:
                w.Line($"{f.ControlName}.FormattingEnabled = true;")
                 .Line($"{f.ControlName}.Location          = new Point({InputX}, {y});")
                 .Line($"{f.ControlName}.Name              = \"{f.ControlName}\";")
                 .Line($"{f.ControlName}.Size              = new Size({InputW}, {InputH});")
                 .Line($"{f.ControlName}.TabIndex          = {ti++};");
                break;

            default: // TextBox
                bool isMultiline = col.MaxLength is null or > 200;
                w.Line($"{f.ControlName}.Location  = new Point({InputX}, {y});")
                 .Line($"{f.ControlName}.Name      = \"{f.ControlName}\";")
                 .Line($"{f.ControlName}.Size      = new Size({InputW}, {(isMultiline ? 60 : InputH)});")
                 .Line($"{f.ControlName}.TabIndex  = {ti++};");
                if (isMultiline)
                    w.Line($"{f.ControlName}.Multiline = true;");
                break;
        }
        w.BlankLine();

        // Advance Y (multiline text boxes take more space)
        bool isMultilineTxt = col.UiControl == WinFormsControl.TextBox &&
                              (col.MaxLength is null or > 200);
        y += isMultilineTxt ? RowHeight * 2 : RowHeight;
    }

    private static void DeclarePrivateFields(CodeWriter w, TableDefinition table,
        List<FieldDescriptor> fields, bool hasPic, string pkProp)
    {
        if (hasPic)
            w.Line("private PictureBox pictureBox1;");

        w.Line($"private Label lbl{pkProp}Caption;")
         .Line($"private Label lbl{pkProp};");

        foreach (var fk in table.ForeignKeys)
        {
            string fkProp = Helpers.Pascal(fk.ParentColumn);
            w.Line($"private Label     lbl{fkProp}Caption;")
             .Line($"private Label     lbl{fkProp};")
             .Line($"private LinkLabel lnkSelect{fk.ReferencedEntityName};");
        }

        foreach (var f in fields)
        {
            w.Line($"private Label       {f.CaptionName};");
            w.Line($"private {f.ControlType,-20} {f.ControlName};");
        }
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
        File.WriteAllText(Path.Combine(dir, $"{table.UcName}.Designer.cs"), Generate(table));
        Console.WriteLine($"      [Designer] {table.UcName}.Designer.cs");
    }
}
