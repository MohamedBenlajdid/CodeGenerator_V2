namespace CodeGenerator.Config;

/// <summary>
/// Central configuration — edit ConnectionString before running.
/// </summary>
public static class AppConfig
{
    // ── Edit these before running ──────────────────────────────────────────
    public static string ConnectionString { get; set; } =
            "Server=.;Database=AgriManagementDB;Trusted_Connection=True;TrustServerCertificate=True;";

    // Namespace roots used by all generators
    public static string ProjectRoot       { get; set; } = "Agriculture_System_V1";
    public static string DalNamespace      { get; set; } = "Agriculture_System_V1_DAL";
    public static string BllNamespace      { get; set; } = "Agriculture_System_V1_BLL";
    public static string UiNamespace       { get; set; } = "Agriculture_System_V1";

    // Output root folder (sub-folders are created automatically)
    public static string OutputRoot        { get; set; } = "Generated";

    // Optional: only generate for these tables (empty = all tables)
    public static HashSet<string> IncludedTables { get; set; } = new();

    // Tables to skip entirely
    public static HashSet<string> ExcludedTables { get; set; } = new()
    {
        "sysdiagrams", "__EFMigrationsHistory", "AuditLog"
    };

    // Add a PictureBox placeholder at the top of each ucEntity by default
    public static bool IncludePictureBoxInUserControl { get; set; } = true;
}



