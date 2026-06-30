namespace CodeGenerator.Models;

// ═══════════════════════════════════════════════════════════════════════════
//  TABLE
// ═══════════════════════════════════════════════════════════════════════════
public class TableDefinition
{
    public string TableName   { get; set; } = "";
    public string SchemaName  { get; set; } = "dbo";

    // All columns (including FK columns)
    public List<ColumnDefinition> Columns { get; set; } = new();

    // Foreign key relationships FROM this table
    public List<ForeignKeyDefinition> ForeignKeys { get; set; } = new();

    // Stored procs whose name starts with sp_<TableName>_
    public List<StoredProcedureDefinition> StoredProcedures { get; set; } = new();

    // Derived helpers ──────────────────────────────────────────────────────
    public ColumnDefinition? PrimaryKey =>
        Columns.FirstOrDefault(c => c.IsPrimaryKey);

    public List<ColumnDefinition> NonPkColumns =>
        Columns.Where(c => !c.IsPrimaryKey).ToList();

    /// <summary>Class-friendly entity name (removes underscores, PascalCase).</summary>
    public string EntityName =>
        string.Concat(TableName.Split('_').Select(Helpers.Pascal));

    public string DtoName       => $"{EntityName}Dto";
    public string ModelName     => $"{EntityName}Model";
    public string RepoName      => $"{EntityName}Repository";
    public string ServiceName   => $"{EntityName}Service";
    public string UcName        => $"uc{EntityName}";
    public string UcDetailsName => $"uc{EntityName}Details";

    /// <summary>Columns that represent lookup/FK columns.</summary>
    public IEnumerable<ColumnDefinition> FkColumns =>
        Columns.Where(c => c.IsForeignKey);

    /// <summary>View columns injected from joined tables (e.g. WorkerName).</summary>
    public List<ViewColumnDefinition> ViewColumns { get; set; } = new();

    public override string ToString() => $"[{SchemaName}].[{TableName}]";
}

// ═══════════════════════════════════════════════════════════════════════════
//  COLUMN
// ═══════════════════════════════════════════════════════════════════════════
public class ColumnDefinition
{
    public string ColumnName      { get; set; } = "";
    public string SqlType         { get; set; } = "";  // e.g. nvarchar, int, datetime
    public int?   MaxLength       { get; set; }
    public int?   Precision       { get; set; }
    public int?   Scale           { get; set; }
    public bool   IsNullable      { get; set; }
    public bool   IsPrimaryKey    { get; set; }
    public bool   IsIdentity      { get; set; }
    public bool   IsForeignKey    { get; set; }
    public bool   IsRowVersion    { get; set; }        // timestamp / rowversion
    public int    OrdinalPosition { get; set; }

    // ── Derived ────────────────────────────────────────────────────────────
    /// <summary>C# property name (PascalCase).</summary>
    public string PropertyName => Helpers.Pascal(ColumnName);

    /// <summary>C# type string (e.g. int, string, decimal?).</summary>
    public string CSharpType => Helpers.SqlToCSharp(SqlType, IsNullable);

    /// <summary>What WinForms input control to use for this column.</summary>
    public WinFormsControl UiControl => Helpers.ResolveControl(SqlType, ColumnName);

    public override string ToString() => $"{ColumnName} ({SqlType}{(IsNullable ? "?" : "")})";
}

// ═══════════════════════════════════════════════════════════════════════════
//  FOREIGN KEY
// ═══════════════════════════════════════════════════════════════════════════
public class ForeignKeyDefinition
{
    public string ConstraintName      { get; set; } = "";
    public string ParentTable         { get; set; } = "";
    public string ParentColumn        { get; set; } = "";
    public string ReferencedTable     { get; set; } = "";
    public string ReferencedColumn    { get; set; } = "";

    /// <summary>Suggested display column name (e.g. "Name", "Title", "FullName").</summary>
    public string? DisplayColumn      { get; set; }

    // Derived
    public string ReferencedEntityName =>
        string.Concat(ReferencedTable.Split('_').Select(Helpers.Pascal));

    /// <summary>E.g. "WorkerName" when FK is WorkerId → Worker.Name</summary>
    public string DisplayPropertyName =>
        ReferencedEntityName + (DisplayColumn is null ? "Name" : Helpers.Pascal(DisplayColumn));
}

// ═══════════════════════════════════════════════════════════════════════════
//  VIEW COLUMN  (extra DTO/Model field pulled from a joined table)
// ═══════════════════════════════════════════════════════════════════════════
public class ViewColumnDefinition
{
    public string PropertyName  { get; set; } = "";   // e.g. "WorkerName"
    public string CSharpType    { get; set; } = "string?";
    public string SourceTable   { get; set; } = "";
    public string SourceColumn  { get; set; } = "";
}

// ═══════════════════════════════════════════════════════════════════════════
//  STORED PROCEDURE
// ═══════════════════════════════════════════════════════════════════════════
public class StoredProcedureDefinition
{
    public string ProcName          { get; set; } = "";
    public string SchemaName        { get; set; } = "dbo";
    public List<SpParameterDefinition> Parameters { get; set; } = new();

    /// <summary>Operation inferred from proc name suffix (Insert/Update/Delete/GetById/GetAll…).</summary>
    public SpOperation Operation    { get; set; } = SpOperation.Unknown;

    public override string ToString() => $"{SchemaName}.{ProcName}";
}

public class SpParameterDefinition
{
    public string ParameterName { get; set; } = "";   // includes @
    public string SqlType       { get; set; } = "";
    public bool   HasDefault    { get; set; }
    public bool   IsOutput      { get; set; }

    public string CSharpType    => Helpers.SqlToCSharp(SqlType, HasDefault);
    public string PropertyName  => Helpers.Pascal(ParameterName.TrimStart('@'));
}

public enum SpOperation
{
    Unknown,
    Insert,
    Update,
    Delete,
    GetById,
    GetAll,
    ExistsBy,        // added
    GetByField       // added
}

// ═══════════════════════════════════════════════════════════════════════════
//  UI CONTROL ENUM
// ═══════════════════════════════════════════════════════════════════════════
public enum WinFormsControl
{
    TextBox,
    NumericUpDown,
    DateTimePicker,
    DateTimePickerTime,   // ShowUpDown / Format=Time
    CheckBox,
    ComboBox,             // status / enum-like columns
    Label                 // read-only / PK / identity
}

// ═══════════════════════════════════════════════════════════════════════════
//  HELPERS (pure static, no I/O)
// ═══════════════════════════════════════════════════════════════════════════
public static class Helpers
{
    public static string Pascal(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return s;
        return char.ToUpper(s[0]) + s[1..];
    }

    public static string CamelCase(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return s;
        return char.ToLower(s[0]) + s[1..];
    }

    public static string SqlToCSharp(string sqlType, bool nullable)
    {
        string t = sqlType.ToLower() switch
        {
            "int"              => "int",
            "bigint"           => "long",
            "smallint"         => "short",
            "tinyint"          => "byte",
            "bit"              => "bool",
            "decimal" or
            "numeric" or
            "money" or
            "smallmoney"       => "decimal",
            "float"            => "double",
            "real"             => "float",
            "datetime" or
            "datetime2" or
            "date" or
            "smalldatetime"    => "DateTime",
            "time"             => "TimeSpan",
            "uniqueidentifier" => "Guid",
            "nvarchar" or
            "varchar" or
            "char" or
            "nchar" or
            "text" or
            "ntext"            => "string",
            "timestamp" or
            "rowversion"       => "byte[]",
            "varbinary" or
            "binary" or
            "image"            => "byte[]",
            _                  => "object"
        };
        // value types get ? suffix when nullable; reference types (string, byte[], object) already allow null
        bool isValueType = t is "int" or "long" or "short" or "byte" or "bool"
            or "decimal" or "double" or "float" or "DateTime" or "TimeSpan" or "Guid";
        return nullable && isValueType ? t + "?" : t;
    }

    public static string ExtractUniqueFieldName(string procName, string tableName, string operationPrefix)
    {
        string prefix = $"sp_{tableName}_{operationPrefix}";
        if (procName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return procName.Substring(prefix.Length);
        return procName; // fallback – should not happen
    }


    public static WinFormsControl ResolveControl(string sqlType, string columnName)
    {
        string col  = columnName.ToLower();
        string type = sqlType.ToLower();

        if (col.Contains("status") || col.Contains("type") || col.Contains("category"))
            return WinFormsControl.ComboBox;

        if (type is "bit")
            return WinFormsControl.CheckBox;

        if (type is "datetime" or "datetime2" or "date" or "smalldatetime")
        {
            if (col.Contains("time") && !col.Contains("date"))
                return WinFormsControl.DateTimePickerTime;
            return WinFormsControl.DateTimePicker;
        }

        if (type is "time")
            return WinFormsControl.DateTimePickerTime;

        if (type is "int" or "bigint" or "smallint" or "tinyint"
                 or "decimal" or "numeric" or "float" or "real" or "money")
            return WinFormsControl.NumericUpDown;

        return WinFormsControl.TextBox;
    }

    /// <summary>Infer an SP operation from its name suffix.</summary>
    public static SpOperation InferOperation(string procName)
    {
        if (procName.EndsWith("_Insert") || procName.EndsWith("_Create"))
            return SpOperation.Insert;
        if (procName.EndsWith("_Update")) return SpOperation.Update;
        if (procName.EndsWith("_Delete")) return SpOperation.Delete;
        if (procName.EndsWith("_GetById")) return SpOperation.GetById;
        if (procName.EndsWith("_GetAll")) return SpOperation.GetAll;
        if (procName.Contains("_ExistsBy")) return SpOperation.ExistsBy;
        if (procName.IndexOf("_Is", StringComparison.OrdinalIgnoreCase) >= 0 &&
           procName.IndexOf("Exist", StringComparison.OrdinalIgnoreCase) > 0)
            return SpOperation.ExistsBy;
        // ... legacy GetByWorker / GetByDateRange if you keep them
        return SpOperation.Unknown;
    }

    /// <summary>Best-guess display column for a referenced table (first text column).</summary>
    public static string GuessDisplayColumn(TableDefinition? refTable)
    {
        if (refTable == null) return "Name";
        foreach (var c in refTable.Columns)
        {
            string n = c.ColumnName.ToLower();
            string t = c.SqlType.ToLower();
            if ((t is "nvarchar" or "varchar" or "char") &&
                (n.Contains("name") || n.Contains("title") || n.Contains("full")
                || n.Contains("code")))
                return c.ColumnName;
        }
        // fallback: first non-pk text column
        return refTable.Columns
            .FirstOrDefault(c => !c.IsPrimaryKey &&
                c.SqlType.ToLower() is "nvarchar" or "varchar" or "char")?
            .ColumnName ?? "Name";
    }

    /// <summary>Convert "WorkerModel" → "worker" for param names.</summary>
    public static string ToParamName(string entityName) =>
        CamelCase(entityName.Replace("Model", "").Replace("Dto", ""));
}
