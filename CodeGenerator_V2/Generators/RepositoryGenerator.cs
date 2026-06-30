using CodeGenerator.Config;
using CodeGenerator.Models;
using CodeGenerator.Utils;

namespace CodeGenerator.Generators;

/// <summary>
/// Generates a fully typed DAL Repository class from a TableDefinition.
/// Produces Insert / Update / Delete / GetById / GetAll and any custom SP methods.
/// </summary>
public static class RepositoryGenerator
{
    public static string Generate(TableDefinition table)
    {
        var w = new CodeWriter();

        // ── Usings (unchanged) ─────────────────────────────────────────
        w.Line($"using {AppConfig.DalNamespace}.DTOs;")
         .Line($"using {AppConfig.DalNamespace}.Executor;")
         .Line($"using {AppConfig.DalNamespace}.Mapper;")
         .Line($"using {AppConfig.DalNamespace}.SqlParameters;")
         .Line("using BaseRepository;")
         .Line("using System;")
         .Line("using System.Collections.Generic;")
         .BlankLine()
         .Line($"namespace {AppConfig.DalNamespace}.Repositories;")
         .BlankLine()
         .Summary($"DAL repository for {table.TableName}. All DB calls go through stored procedures.")
         .Line($"public class {table.RepoName} : BaseRepository")
         .OpenBlock();

        // Constructor (unchanged)
        w.Summary("Inject shared DbExecutor (created once per request/session).")
         .Line($"public {table.RepoName}(DbExecutor db) : base(db) {{ }}")
         .BlankLine();

        // ── Group stored procedures by operation ───────────────────────
        var spMap = table.StoredProcedures
            .GroupBy(s => s.Operation)
            .ToDictionary(g => g.Key, g => g.First());

        // INSERT
        if (spMap.TryGetValue(SpOperation.Insert, out var insertSp))
            WriteInsert(w, table, insertSp);

        // UPDATE
        if (spMap.TryGetValue(SpOperation.Update, out var updateSp))
            WriteUpdate(w, table, updateSp);

        // DELETE
        if (spMap.TryGetValue(SpOperation.Delete, out var deleteSp))
            WriteDelete(w, table, deleteSp);

        // GET BY ID
        if (spMap.TryGetValue(SpOperation.GetById, out var getByIdSp))
            WriteGetById(w, table, getByIdSp);

        // GET ALL
        if (spMap.TryGetValue(SpOperation.GetAll, out var getAllSp))
            WriteGetAll(w, table, getAllSp);

        // ── Generic unique‑field methods ───────────────────────────────
        // Existence checks: SpOperation.ExistsBy
        foreach (var sp in table.StoredProcedures.Where(s => s.Operation == SpOperation.ExistsBy))
            WriteExistsBy(w, table, sp);

        // Single‑record retrieval by unique field: SpOperation.GetByField
        foreach (var sp in table.StoredProcedures.Where(s => s.Operation == SpOperation.GetByField))
            WriteGetByUniqueField(w, table, sp);

        // Custom / unknown SPs (unchanged)
        foreach (var sp in table.StoredProcedures.Where(s => s.Operation == SpOperation.Unknown))
            WriteCustomSp(w, table, sp);

        w.CloseBlock();
        return w.ToString();
    }

    // ── New writers for generic unique‑field methods ──────────────────

    private static void WriteExistsBy(CodeWriter w, TableDefinition t, StoredProcedureDefinition sp)
    {
        // Derive a meaningful method name from the procedure name, e.g. "IsCityNameExist"
        string suffix = sp.ProcName.Replace($"sp_{t.TableName}_", "",
                          StringComparison.OrdinalIgnoreCase);
        string methodName = Helpers.Pascal(suffix);  // "IsCityNameExist"

        w.Region("EXISTENCE CHECKS");
        w.Summary($"Check whether a {t.EntityName} exists matching given criteria.")
         .Line($"public bool {methodName}({BuildParamSignature(sp)})")
         .OpenBlock()
         .Line($"var result = ExecuteScalar(\"{sp.ProcName}\",");
        WriteSpParams(w, sp, null);  // pass all parameters
        w.Line(");")
         .Line("return Convert.ToInt32(result) == 1;")
         .CloseBlock()
         .EndRegion()
         .BlankLine();
    }

    private static void WriteGetByUniqueField(CodeWriter w, TableDefinition t, StoredProcedureDefinition sp)
    {
        string fieldName = Helpers.ExtractUniqueFieldName(sp.ProcName, t.TableName, "GetBy");
        string propertyName = Helpers.Pascal(fieldName);
        var param = sp.Parameters.FirstOrDefault()
                    ?? new SpParameterDefinition { ParameterName = "@Value", SqlType = "nvarchar" };

        w.Region("GET BY UNIQUE FIELD");
        w.Summary($"Retrieve a single {t.EntityName} by its {propertyName}. Returns null if not found.")
         .Line($"public {t.DtoName}? GetBy{propertyName}({param.CSharpType} {Helpers.CamelCase(fieldName)})")
         .OpenBlock()
         .Line($"using var reader = ExecuteReader(\"{sp.ProcName}\",")
         .Line($"    SqlParameterFactory.Create(\"{param.ParameterName}\", {Helpers.CamelCase(fieldName)}));")
         .Line("if (reader.Read())")
         .Indent()
         .Line($"return DbMapper.Map<{t.DtoName}>(reader);")
         .Outdent()
         .Line("return null;")
         .CloseBlock()
         .EndRegion()
         .BlankLine();
    }


    // ── Individual method writers ────────────────────────────────────────

    private static void WriteInsert(CodeWriter w, TableDefinition t, StoredProcedureDefinition sp)
    {
        w.Region("INSERT");
        w.Summary($"Insert a new {t.EntityName} record. Returns the new identity PK.")
         .Line($"public int Insert({t.DtoName} dto)")
         .OpenBlock()
         .Line($"var result = ExecuteScalar(\"{sp.ProcName}\",");
        WriteSpParams(w, sp, "dto");
        w.Line(");")
         .Line("return Convert.ToInt32(result);")
         .CloseBlock()
         .EndRegion()
         .BlankLine();
    }

    private static void WriteUpdate(CodeWriter w, TableDefinition t, StoredProcedureDefinition sp)
    {
        w.Region("UPDATE");
        w.Summary($"Update an existing {t.EntityName}. Returns rows affected.")
         .Line($"public int Update({t.DtoName} dto)")
         .OpenBlock()
         .Line($"return Convert.ToInt32(ExecuteScalar(\"{sp.ProcName}\",");
        WriteSpParams(w, sp, "dto");
        w.Line("));")
         .CloseBlock()
         .EndRegion()
         .BlankLine();
    }

    private static void WriteDelete(CodeWriter w, TableDefinition t, StoredProcedureDefinition sp)
    {
        var pk = t.PrimaryKey;
        string pkType = pk?.CSharpType ?? "int";
        string pkProp = pk?.PropertyName ?? "Id";

        w.Region("DELETE");
        w.Summary($"Soft-delete (or hard-delete) a {t.EntityName} by primary key. Returns rows affected.")
         .Line($"public int Delete({pkType} {Helpers.CamelCase(pkProp)})")
         .OpenBlock()
         .Line($"return Convert.ToInt32(ExecuteScalar(\"{sp.ProcName}\",");
        // Only pass the PK parameter for delete
        var pkParam = sp.Parameters.FirstOrDefault(p =>
            p.PropertyName.Equals(pkProp, StringComparison.OrdinalIgnoreCase));
        if (pkParam != null)
            w.Line($"    SqlParameterFactory.Create(\"{pkParam.ParameterName}\", {Helpers.CamelCase(pkProp)})");
        w.Line("));")
         .CloseBlock()
         .EndRegion()
         .BlankLine();
    }

    private static void WriteGetById(CodeWriter w, TableDefinition t, StoredProcedureDefinition sp)
    {
        var pk = t.PrimaryKey;
        string pkType = pk?.CSharpType ?? "int";
        string pkProp = pk?.PropertyName ?? "Id";

        w.Region("GET BY ID");
        w.Summary($"Retrieve a single {t.EntityName} by its primary key. Returns null if not found.")
         .Line($"public {t.DtoName}? GetById({pkType} {Helpers.CamelCase(pkProp)})")
         .OpenBlock()
         .Line($"using var reader = ExecuteReader(\"{sp.ProcName}\",");
        // pass PK param
        var pkParam = sp.Parameters.FirstOrDefault(p =>
            p.PropertyName.Equals(pkProp, StringComparison.OrdinalIgnoreCase));
        if (pkParam != null)
            w.Line($"    SqlParameterFactory.Create(\"{pkParam.ParameterName}\", {Helpers.CamelCase(pkProp)}));");
        else
            w.Line(");");

        w.Line("if (reader.Read())")
         .Indent()
         .Line($"return DbMapper.Map<{t.DtoName}>(reader);")
         .Outdent()
         .Line("return null;")
         .CloseBlock()
         .EndRegion()
         .BlankLine();
    }

    private static void WriteGetAll(CodeWriter w, TableDefinition t, StoredProcedureDefinition sp)
    {
        // Detect if SP takes a TenantId
        bool hasTenant = sp.Parameters.Any(p =>
            p.ParameterName.Equals("@TenantId", StringComparison.OrdinalIgnoreCase));
        string sig = hasTenant ? "int tenantId" : "";
        string paramCall = hasTenant
            ? "SqlParameterFactory.Create(\"@TenantId\", tenantId)"
            : "";

        w.Region("GET ALL");
        w.Summary($"Retrieve all {t.EntityName} records{(hasTenant ? " for a tenant" : "")}.")
         .Line($"public List<{t.DtoName}> GetAll({sig})")
         .OpenBlock()
         .Line($"var list = new List<{t.DtoName}>();")
         .Line($"using var reader = ExecuteReader(\"{sp.ProcName}\"{(paramCall != "" ? ",\n        " + paramCall : "")});")
         .Line("while (reader.Read())")
         .Indent()
         .Line($"list.Add(DbMapper.Map<{t.DtoName}>(reader));")
         .Outdent()
         .Line("return list;")
         .CloseBlock()
         .EndRegion()
         .BlankLine();
    }



    private static void WriteCustomSp(CodeWriter w, TableDefinition t, StoredProcedureDefinition sp)
    {
        // Build a method name from proc suffix
        string suffix = sp.ProcName.Replace($"sp_{t.TableName}_", "", StringComparison.OrdinalIgnoreCase);
        string methodName = Helpers.Pascal(suffix.Replace("_", ""));

        w.Region($"CUSTOM: {sp.ProcName}");
        w.Summary($"Auto-generated stub for stored procedure: {sp.ProcName}.")
         .Line($"public List<{t.DtoName}> {methodName}({BuildParamSignature(sp)})")
         .OpenBlock()
         .Line($"var list = new List<{t.DtoName}>();")
         .Line($"using var reader = ExecuteReader(\"{sp.ProcName}\",");
        WriteSpParams(w, sp, null);
        w.Line(");")
         .Line("while (reader.Read())")
         .Indent()
         .Line($"list.Add(DbMapper.Map<{t.DtoName}>(reader));")
         .Outdent()
         .Line("return list;")
         .CloseBlock()
         .EndRegion()
         .BlankLine();
    }

    // ── Helpers ──────────────────────────────────────────────────────────

    /// <summary>Write SqlParameterFactory.Create lines for each SP parameter.</summary>
    private static void WriteSpParams(CodeWriter w, StoredProcedureDefinition sp, string? dtoVar)
    {
        var ps = sp.Parameters;
        for (int i = 0; i < ps.Count; i++)
        {
            var p  = ps[i];
            string value = dtoVar != null
                ? $"{dtoVar}.{p.PropertyName}"
                : Helpers.CamelCase(p.PropertyName);
            string comma = i < ps.Count - 1 ? "," : "";
            w.Line($"    SqlParameterFactory.Create(\"{p.ParameterName}\", {value}){comma}");
        }
    }

    private static string BuildParamSignature(StoredProcedureDefinition sp) =>
        string.Join(", ", sp.Parameters.Select(p => $"{p.CSharpType} {Helpers.CamelCase(p.PropertyName)}"));

    // ── Entry point ──────────────────────────────────────────────────────
    public static void Generate(TableDefinition table, string outputRoot)
    {
        string path = Path.Combine(outputRoot, "DAL", "Repositories", $"{table.RepoName}.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Generate(table));
        Console.WriteLine($"      [Repo]    {table.RepoName}.cs");
    }
}
