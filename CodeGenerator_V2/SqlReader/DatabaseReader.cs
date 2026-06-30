using CodeGenerator.Config;
using CodeGenerator.Models;
using Microsoft.Data.SqlClient;

namespace CodeGenerator.SqlReader;

/// <summary>
/// Reads all structural metadata from the target SQL Server database.
/// Returns fully populated TableDefinition objects including columns,
/// primary keys, foreign keys, and associated stored procedures.
/// </summary>
public class DatabaseReader
{
    private readonly string _cs;

    public DatabaseReader(string? connectionString = null)
    {
        _cs = connectionString ?? AppConfig.ConnectionString;
    }

    // ─────────────────────────────────────────────────────────────────────
    //  PUBLIC ENTRY POINT
    // ─────────────────────────────────────────────────────────────────────

    /// <summary>Read everything and return a list of table definitions.</summary>
    public List<TableDefinition> ReadAll()
    {
        Console.WriteLine("  → Connecting to database…");
        using var conn = Open();

        Console.WriteLine("  → Reading tables & columns…");
        var tables = ReadTables(conn);

        Console.WriteLine("  → Reading primary keys…");
        ApplyPrimaryKeys(conn, tables);

        Console.WriteLine("  → Reading foreign keys…");
        var fks = ReadForeignKeys(conn);
        ApplyForeignKeys(fks, tables);

        Console.WriteLine("  → Reading stored procedures…");
        var procs = ReadStoredProcedures(conn);
        AssignProceduresToTables(procs, tables);

        Console.WriteLine("  → Inferring view columns from FK relationships…");
        InferViewColumns(tables);

        // Apply include / exclude filters
        var filtered = tables.Values
            .Where(t => !AppConfig.ExcludedTables.Contains(t.TableName))
            .Where(t => AppConfig.IncludedTables.Count == 0 ||
                        AppConfig.IncludedTables.Contains(t.TableName))
            .ToList();

        Console.WriteLine($"  ✓ {filtered.Count} tables loaded.");
        return filtered;
    }

    // ─────────────────────────────────────────────────────────────────────
    //  TABLES + COLUMNS
    // ─────────────────────────────────────────────────────────────────────

    private Dictionary<string, TableDefinition> ReadTables(SqlConnection conn)
    {
        const string sql = @"
            SELECT
                t.TABLE_SCHEMA,
                t.TABLE_NAME,
                c.COLUMN_NAME,
                c.DATA_TYPE,
                c.CHARACTER_MAXIMUM_LENGTH,
                c.NUMERIC_PRECISION,
                c.NUMERIC_SCALE,
                c.IS_NULLABLE,
                c.ORDINAL_POSITION,
                COLUMNPROPERTY(OBJECT_ID(t.TABLE_SCHEMA+'.'+t.TABLE_NAME),
                               c.COLUMN_NAME,'IsIdentity') AS IS_IDENTITY
            FROM INFORMATION_SCHEMA.TABLES  t
            JOIN INFORMATION_SCHEMA.COLUMNS c
              ON c.TABLE_SCHEMA = t.TABLE_SCHEMA
             AND c.TABLE_NAME   = t.TABLE_NAME
            WHERE t.TABLE_TYPE = 'BASE TABLE'
            ORDER BY t.TABLE_NAME, c.ORDINAL_POSITION";

        var tables = new Dictionary<string, TableDefinition>(StringComparer.OrdinalIgnoreCase);

        using var cmd = new SqlCommand(sql, conn);
        using var rdr = cmd.ExecuteReader();
        while (rdr.Read())
        {
            string tblName = rdr.GetString(1);
            if (!tables.TryGetValue(tblName, out var tbl))
            {
                tbl = new TableDefinition
                {
                    SchemaName = rdr.GetString(0),
                    TableName  = tblName
                };
                tables[tblName] = tbl;
            }

            string sqlType = rdr.GetString(3).ToLower();
            bool isTs = sqlType is "timestamp" or "rowversion";

            var col = new ColumnDefinition
            {
                ColumnName      = rdr.GetString(2),
                SqlType         = sqlType,
                MaxLength       = rdr.IsDBNull(4) ? null : rdr.GetInt32(4),
                Precision       = rdr.IsDBNull(5) ? null : (int)rdr.GetByte(5),
                Scale           = rdr.IsDBNull(6) ? null : (int)rdr.GetInt32(6),
                IsNullable      = rdr.GetString(7) == "YES",
                OrdinalPosition = rdr.GetInt32(8),
                IsIdentity      = !rdr.IsDBNull(9) && rdr.GetInt32(9) == 1,
                IsRowVersion    = isTs
            };

            tbl.Columns.Add(col);
        }
        return tables;
    }

    private static void ApplyPrimaryKeys(SqlConnection conn,
                                          Dictionary<string, TableDefinition> tables)
    {
        const string sql = @"
            SELECT tc.TABLE_NAME, kcu.COLUMN_NAME
            FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS  tc
            JOIN INFORMATION_SCHEMA.KEY_COLUMN_USAGE   kcu
              ON kcu.CONSTRAINT_NAME = tc.CONSTRAINT_NAME
             AND kcu.TABLE_NAME      = tc.TABLE_NAME
            WHERE tc.CONSTRAINT_TYPE = 'PRIMARY KEY'";

        using var cmd = new SqlCommand(sql, conn);
        using var rdr = cmd.ExecuteReader();
        while (rdr.Read())
        {
            string tbl = rdr.GetString(0);
            string col = rdr.GetString(1);
            if (tables.TryGetValue(tbl, out var t))
            {
                var c = t.Columns.FirstOrDefault(x =>
                    x.ColumnName.Equals(col, StringComparison.OrdinalIgnoreCase));
                if (c != null) c.IsPrimaryKey = true;
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    //  FOREIGN KEYS
    // ─────────────────────────────────────────────────────────────────────

    private static List<ForeignKeyDefinition> ReadForeignKeys(SqlConnection conn)
    {
        const string sql = @"
            SELECT
                fk.name                          AS ConstraintName,
                OBJECT_NAME(fkc.parent_object_id) AS ParentTable,
                COL_NAME(fkc.parent_object_id, fkc.parent_column_id)     AS ParentColumn,
                OBJECT_NAME(fkc.referenced_object_id)                    AS ReferencedTable,
                COL_NAME(fkc.referenced_object_id, fkc.referenced_column_id) AS ReferencedColumn
            FROM sys.foreign_keys        fk
            JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id
            ORDER BY ParentTable, ParentColumn";

        var list = new List<ForeignKeyDefinition>();
        using var cmd = new SqlCommand(sql, conn);
        using var rdr = cmd.ExecuteReader();
        while (rdr.Read())
        {
            list.Add(new ForeignKeyDefinition
            {
                ConstraintName   = rdr.GetString(0),
                ParentTable      = rdr.GetString(1),
                ParentColumn     = rdr.GetString(2),
                ReferencedTable  = rdr.GetString(3),
                ReferencedColumn = rdr.GetString(4)
            });
        }
        return list;
    }

    private static void ApplyForeignKeys(List<ForeignKeyDefinition> fks,
                                          Dictionary<string, TableDefinition> tables)
    {
        foreach (var fk in fks)
        {
            if (!tables.TryGetValue(fk.ParentTable, out var parent)) continue;

            // Mark column as FK
            var col = parent.Columns.FirstOrDefault(c =>
                c.ColumnName.Equals(fk.ParentColumn, StringComparison.OrdinalIgnoreCase));
            if (col != null) col.IsForeignKey = true;

            // Infer display column from referenced table
            tables.TryGetValue(fk.ReferencedTable, out var refTable);
            fk.DisplayColumn = Helpers.GuessDisplayColumn(refTable);

            parent.ForeignKeys.Add(fk);
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    //  STORED PROCEDURES
    // ─────────────────────────────────────────────────────────────────────

    private static List<StoredProcedureDefinition> ReadStoredProcedures(SqlConnection conn)
    {
        // 1) Get procedure names
        const string procSql = @"
            SELECT ROUTINE_SCHEMA, ROUTINE_NAME
            FROM INFORMATION_SCHEMA.ROUTINES
            WHERE ROUTINE_TYPE = 'PROCEDURE'
              AND ROUTINE_NAME LIKE 'sp[_]%'
            ORDER BY ROUTINE_NAME";

        var procs = new List<StoredProcedureDefinition>();
        var names = new List<(string schema, string name)>();

        using (var cmd = new SqlCommand(procSql, conn))
        using (var rdr = cmd.ExecuteReader())
            while (rdr.Read())
                names.Add((rdr.GetString(0), rdr.GetString(1)));

        // 2) Get parameters for each procedure
        foreach (var (schema, name) in names)
        {
            var proc = new StoredProcedureDefinition
            {
                SchemaName = schema,
                ProcName   = name,
                Operation  = Helpers.InferOperation(name)
            };

            const string paramSql = @"
                SELECT
                    p.name,
                    TYPE_NAME(p.user_type_id),
                    p.has_default_value,
                    p.is_output
                FROM sys.parameters p
                WHERE p.object_id = OBJECT_ID(@proc)
                ORDER BY p.parameter_id";

            using var cmd2 = new SqlCommand(paramSql, conn);
            cmd2.Parameters.AddWithValue("@proc", $"{schema}.{name}");
            using var rdr2 = cmd2.ExecuteReader();
            while (rdr2.Read())
            {
                proc.Parameters.Add(new SpParameterDefinition
                {
                    ParameterName = rdr2.GetString(0),
                    SqlType       = rdr2.GetString(1).ToLower(),
                    HasDefault    = rdr2.GetBoolean(2),
                    IsOutput      = rdr2.GetBoolean(3)
                });
            }
            procs.Add(proc);
        }
        return procs;
    }

    private static void AssignProceduresToTables(List<StoredProcedureDefinition> procs,
                                                   Dictionary<string, TableDefinition> tables)
    {
        foreach (var proc in procs)
        {
            // Convention: sp_<TableName>_<Operation>
            // Try longest match first
            foreach (var tbl in tables.Values.OrderByDescending(t => t.TableName.Length))
            {
                if (proc.ProcName.StartsWith($"sp_{tbl.TableName}_",
                        StringComparison.OrdinalIgnoreCase))
                {
                    tbl.StoredProcedures.Add(proc);
                    break;
                }
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    //  VIEW COLUMNS (inferred from FKs)
    // ─────────────────────────────────────────────────────────────────────

    private static void InferViewColumns(Dictionary<string, TableDefinition> tables)
    {
        foreach (var tbl in tables.Values)
        {
            foreach (var fk in tbl.ForeignKeys)
            {
                if (fk.DisplayColumn == null) continue;
                var vc = new ViewColumnDefinition
                {
                    PropertyName = fk.DisplayPropertyName,
                    CSharpType   = "string?",
                    SourceTable  = fk.ReferencedTable,
                    SourceColumn = fk.DisplayColumn
                };
                // Avoid duplicates
                if (!tbl.ViewColumns.Any(v => v.PropertyName == vc.PropertyName))
                    tbl.ViewColumns.Add(vc);
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    //  HELPERS
    // ─────────────────────────────────────────────────────────────────────

    private SqlConnection Open()
    {
        var conn = new SqlConnection(_cs);
        conn.Open();
        return conn;
    }
}
