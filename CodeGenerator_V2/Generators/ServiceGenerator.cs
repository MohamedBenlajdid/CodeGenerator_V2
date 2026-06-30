using CodeGenerator.Config;
using CodeGenerator.Models;
using CodeGenerator.Utils;

namespace CodeGenerator.Generators;

/// <summary>
/// Generates a BLL Service class with permission checks, validation,
/// audit logging, and mapping — mirroring the AttendanceService pattern.
/// </summary>
public static class ServiceGenerator
{
    public static string Generate(TableDefinition table)
    {
        var w = new CodeWriter();
        string entity = table.EntityName;
        string upper  = entity.ToUpper();
        string model  = table.ModelName;
        string dto    = table.DtoName;
        string repo   = table.RepoName;
        string svc    = table.ServiceName;
        string param  = Helpers.ToParamName(model);

        // Detect what operations are available
        var ops = table.StoredProcedures.Select(s => s.Operation).ToHashSet();
        bool hasInsert       = ops.Contains(SpOperation.Insert);
        bool hasUpdate       = ops.Contains(SpOperation.Update);
        bool hasDelete       = ops.Contains(SpOperation.Delete);
        bool hasGetById      = ops.Contains(SpOperation.GetById);
        bool hasGetAll       = ops.Contains(SpOperation.GetAll);
      

        // ── Usings ──────────────────────────────────────────────────────
        w.Line($"using {AppConfig.BllNamespace}.CurrentUserSystem;")
         .Line($"using {AppConfig.BllNamespace}.DTOs;")
         .Line($"using {AppConfig.BllNamespace}.Utils;")
         .Line($"using {AppConfig.DalNamespace}.DTOs;")
         .Line($"using {AppConfig.DalNamespace}.Executor;")
         .Line($"using {AppConfig.DalNamespace}.Repositories;")
         .Line("using System;")
         .Line("using System.Collections.Generic;")
         .BlankLine()
         .Line($"namespace {AppConfig.BllNamespace}.Services;")
         .BlankLine()
         .Summary($"Business logic service for {entity}. Handles permissions, validation, and audit.")
         .Line($"public class {svc}")
         .OpenBlock();

        // ── Fields + constants ───────────────────────────────────────────
        w.Line($"private readonly {repo} _repo;")
         .Line("private readonly AuditRepository _audit;")
         .Line("private readonly CurrentUser _currentUser;")
         .BlankLine()
         .Line($"public const string INSERT_PERMISSION = \"{upper}_CREATE\";")
         .Line($"public const string UPDATE_PERMISSION = \"{upper}_UPDATE\";")
         .Line($"public const string DELETE_PERMISSION = \"{upper}_DELETE\";")
         .Line($"public const string VIEW_PERMISSION   = \"{upper}_VIEW\";")
         .BlankLine();

        // ── Constructor ──────────────────────────────────────────────────
        w.Summary("Constructor — use DI or ServiceFactory to create.")
         .Line($"public {svc}({repo} repo, AuditRepository audit, CurrentUser currentUser)")
         .OpenBlock()
         .Line("_repo        = repo;")
         .Line("_audit       = audit;")
         .Line("_currentUser = currentUser;")
         .CloseBlock()
         .BlankLine();

        // ── Validation ───────────────────────────────────────────────────
        WriteValidation(w, table, dto);

        // ── CRUD methods ─────────────────────────────────────────────────
        if (hasInsert)  WriteInsert(w, table, model, dto, param);
        if (hasUpdate)  WriteUpdate(w, table, model, dto, param);
        if (hasDelete)  WriteDelete(w, table, entity);
        if (hasGetById) WriteGetById(w, table, model, dto);
        if (hasGetAll)  WriteGetAll(w, table, model, dto);
        

        w.CloseBlock();
        return w.ToString();
    }

    // ─────────────────────────────────────────────────────────────────────

    private static void WriteValidation(CodeWriter w, TableDefinition table, string dto)
    {
        w.Region("VALIDATION");
        w.Summary("Business-rule validation. Add or remove rules as required.")
         .Line($"private ValidationResult Validate{table.EntityName}({dto} dto)")
         .OpenBlock()
         .Line("var result = new ValidationResult();")
         .BlankLine();

        // Auto-generate checks for required non-nullable columns
        foreach (var col in table.NonPkColumns.Where(c => !c.IsRowVersion && !c.IsIdentity))
        {
            if (!col.IsNullable)
            {
                string prop = col.PropertyName;
                string check = col.CSharpType switch
                {
                    "int"     => $"dto.{prop} <= 0",
                    "long"    => $"dto.{prop} <= 0",
                    "decimal" => $"dto.{prop} <= 0",
                    "double"  => $"dto.{prop} <= 0",
                    "string"  => $"string.IsNullOrWhiteSpace(dto.{prop})",
                    "DateTime"=> $"dto.{prop} == default",
                    _         => null!
                };
                if (check != null)
                {
                    string label = SplitCamel(prop);
                    w.Line($"if ({check})")
                     .Indent()
                     .Line($"result.Add(\"{label} is required\");")
                     .Outdent();
                }
            }
        }

        w.BlankLine()
         .Line("return result;")
         .CloseBlock()
         .EndRegion()
         .BlankLine();
    }

    private static void WriteInsert(CodeWriter w, TableDefinition t, string model, string dto, string param)
    {
        w.Region("INSERT");
        w.Summary($"Create a new {t.EntityName}. Returns the generated PK on success.")
         .Line($"public Result<int> Insert({model} {param})")
         .OpenBlock()
         .Line("if (!_currentUser.HasPermission(INSERT_PERMISSION))")
         .Indent().Line("return Result<int>.Failure(\"Access denied\");").Outdent()
         .BlankLine()
         .Line($"var dto = ReflectionMapper.Map<{model}, {dto}>({param});")
         .Line($"var validation = Validate{t.EntityName}(dto);")
         .Line("if (!validation.IsSuccess)")
         .Indent().Line("return Result<int>.FromValidation(validation);").Outdent()
         .BlankLine()
         .Line("var id = _repo.Insert(dto);")
         .Line("if (id <= 0)")
         .Indent().Line($"return Result<int>.Failure(\"Failed to create {t.EntityName}\");").Outdent()
         .BlankLine()
         .Lines(AuditLines(t.TableName, "INSERT", "id"))
         .BlankLine()
         .Line("return Result<int>.Success(id);")
         .CloseBlock()
         .EndRegion()
         .BlankLine();
    }

    private static void WriteUpdate(CodeWriter w, TableDefinition t, string model, string dto, string param)
    {
        var pk = t.PrimaryKey;
        string pkProp = pk?.PropertyName ?? "Id";

        w.Region("UPDATE");
        w.Summary($"Update an existing {t.EntityName}. Returns rows affected on success.")
         .Line($"public Result<int> Update({model} {param})")
         .OpenBlock()
         .Line("if (!_currentUser.HasPermission(UPDATE_PERMISSION))")
         .Indent().Line("return Result<int>.Failure(\"Access denied\");").Outdent()
         .BlankLine()
         .Line($"var dto = ReflectionMapper.Map<{model}, {dto}>({param});")
         .Line($"var validation = Validate{t.EntityName}(dto);")
         .Line("if (!validation.IsSuccess)")
         .Indent().Line("return Result<int>.FromValidation(validation);").Outdent()
         .BlankLine()
         .Line("var rows = _repo.Update(dto);")
         .Line("if (rows <= 0)")
         .Indent().Line("return Result<int>.Failure(\"Update failed or no changes\");").Outdent()
         .BlankLine()
         .Lines(AuditLines(t.TableName, "UPDATE", $"{param}.{pkProp}"))
         .BlankLine()
         .Line("return Result<int>.Success(rows);")
         .CloseBlock()
         .EndRegion()
         .BlankLine();
    }

    private static void WriteDelete(CodeWriter w, TableDefinition t, string entity)
    {
        w.Region("DELETE");
        w.Summary($"Delete (soft or hard) a {entity}. Returns true on success.")
         .Line("public Result<bool> Delete(int id)")
         .OpenBlock()
         .Line("if (!_currentUser.HasPermission(DELETE_PERMISSION))")
         .Indent().Line("return Result<bool>.Failure(\"Access denied\");").Outdent()
         .BlankLine()
         .Line("var existing = _repo.GetById(id);")
         .Line("if (existing == null)")
         .Indent().Line($"return Result<bool>.Failure(\"{entity} not found\");").Outdent()
         .BlankLine()
         .Line("var rows = _repo.Delete(id);")
         .Line("if (rows <= 0)")
         .Indent().Line("return Result<bool>.Failure(\"Delete failed\");").Outdent()
         .BlankLine()
         .Lines(AuditLines(t.TableName,"DELETE", "id"))
         .BlankLine()
         .Line("return Result<bool>.Success(true);")
         .CloseBlock()
         .EndRegion()
         .BlankLine();
    }

    private static void WriteGetById(CodeWriter w, TableDefinition t, string model, string dto)
    {
        w.Region("GET BY ID");
        w.Summary($"Retrieve a {t.EntityName} by its primary key.")
         .Line($"public Result<{model}> GetById(int id)")
         .OpenBlock()
         .Line("if (!_currentUser.HasPermission(VIEW_PERMISSION))")
         .Indent().Line($"return Result<{model}>.Failure(\"Access denied\");").Outdent()
         .BlankLine()
         .Line("var dto = _repo.GetById(id);")
         .Line("if (dto == null)")
         .Indent().Line($"return Result<{model}>.Failure(\"{t.EntityName} not found\");").Outdent()
         .BlankLine()
         .Line($"return Result<{model}>.Success(ReflectionMapper.Map<{dto}, {model}>(dto));")
         .CloseBlock()
         .EndRegion()
         .BlankLine();
    }

    private static void WriteGetAll(CodeWriter w, TableDefinition t, string model, string dto)
    {
        // Check if GetAll SP has TenantId param
        var getAllSp = t.StoredProcedures.FirstOrDefault(s => s.Operation == SpOperation.GetAll);
        bool hasTenant = getAllSp?.Parameters.Any(p =>
            p.ParameterName.Equals("@TenantId", StringComparison.OrdinalIgnoreCase)) ?? false;

        string sig = hasTenant ? "int tenantId" : "";
        string call = hasTenant ? "_repo.GetAll(tenantId)" : "_repo.GetAll()";

        w.Region("GET ALL");
        w.Summary($"Retrieve all {t.EntityName} records.")
         .Line($"public Result<List<{model}>> GetAll({sig})")
         .OpenBlock()
         .Line("if (!_currentUser.HasPermission(VIEW_PERMISSION))")
         .Indent().Line($"return Result<List<{model}>>.Failure(\"Access denied\");").Outdent()
         .BlankLine()
         .Line($"var dtos = {call};")
         .Line($"return Result<List<{model}>>.Success(")
         .Indent()
         .Line($"ReflectionMapper.MapList<{dto}, {model}>(dtos));")
         .Outdent()
         .CloseBlock()
         .EndRegion()
         .BlankLine();
    }



    // ── Audit helper ─────────────────────────────────────────────────────

    private static IEnumerable<string> AuditLines(string tableName,string action, string recordId) =>
    [
        "_audit.Insert(new AuditDto",
        "{",
        $"    TableName       = \"{tableName}\",",   // fixed: should be table name, corrected below
        $"    RecordId        = {recordId},",
        $"    ActionType      = \"{action}\",",
        "    ChangedByUserId = _currentUser.UserId",
        "});"
    ];

    private static string SplitCamel(string s)
    {
        var result = new System.Text.StringBuilder();
        foreach (char c in s)
        {
            if (char.IsUpper(c) && result.Length > 0) result.Append(' ');
            result.Append(c);
        }
        return result.ToString();
    }

    // ── Entry point ──────────────────────────────────────────────────────
    public static void Generate(TableDefinition table, string outputRoot)
    {
        string path = Path.Combine(outputRoot, "BLL", "Services", $"{table.ServiceName}.cs");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Generate(table));
        Console.WriteLine($"      [Service] {table.ServiceName}.cs");
    }
}
