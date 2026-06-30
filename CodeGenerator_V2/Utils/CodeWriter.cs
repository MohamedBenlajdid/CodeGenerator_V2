using System.Text;

namespace CodeGenerator.Utils;

/// <summary>
/// Fluent indented code writer. Tracks indent level automatically.
/// </summary>
public sealed class CodeWriter
{
    private readonly StringBuilder _sb = new();
    private int _indent;
    private readonly string _indentStr;

    public CodeWriter(int spacesPerLevel = 4)
    {
        _indentStr = new string(' ', spacesPerLevel);
    }

    // ── Indentation ────────────────────────────────────────────────────────
    public CodeWriter Indent()  { _indent++; return this; }
    public CodeWriter Outdent() { if (_indent > 0) _indent--; return this; }

    /// <summary>Open a brace block and increase indent.</summary>
    public CodeWriter OpenBlock(string? header = null)
    {
        if (header != null) Line(header);
        Line("{");
        _indent++;
        return this;
    }

    /// <summary>Close a brace block and decrease indent.</summary>
    public CodeWriter CloseBlock(string suffix = "")
    {
        _indent--;
        Line("}" + suffix);
        return this;
    }

    // ── Writing ────────────────────────────────────────────────────────────
    public CodeWriter Line(string text = "")
    {
        if (string.IsNullOrWhiteSpace(text))
            _sb.AppendLine();
        else
            _sb.AppendLine(CurrentIndent() + text);
        return this;
    }

    public CodeWriter Lines(IEnumerable<string> lines)
    {
        foreach (var l in lines) Line(l);
        return this;
    }

    /// <summary>Write a summary XML doc comment.</summary>
    public CodeWriter Summary(string text)
    {
        Line("/// <summary>");
        Line($"/// {text}");
        Line("/// </summary>");
        return this;
    }

    /// <summary>Write a region marker.</summary>
    public CodeWriter Region(string name)  => Line($"#region {name}");
    public CodeWriter EndRegion()          => Line("#endregion");

    public CodeWriter BlankLine() => Line();

    private string CurrentIndent() => string.Concat(Enumerable.Repeat(_indentStr, _indent));

    public override string ToString() => _sb.ToString();

    /// <summary>Save to file, creating directories as needed.</summary>
    public void SaveTo(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, _sb.ToString(), System.Text.Encoding.UTF8);
    }
}
