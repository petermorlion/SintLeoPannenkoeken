namespace SintLeoPannenkoeken.Blazor.Client.Server.Contracts;

/// <summary>
/// Defines how a column should be exported to Excel.
/// </summary>
public class ExcelColumnDefinition
{
    /// <summary>
    /// Property name or path (e.g., "Naam", "Straat.Naam", "Lid.Voornaam").
    /// </summary>
    public string PropertyPath { get; set; } = string.Empty;

    /// <summary>
    /// Display name in Excel (e.g., "Achternaam" instead of "Achternaam").
    /// </summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// Format string for the value:
    /// - For booleans: "Ja;Nee" (first part for true, second for false)
    /// - For dates: "dd-MM-yyyy", "yyyy-MM-dd", etc.
    /// - For numbers: "#,##0.00", "C", etc.
    /// </summary>
    public string? Format { get; set; }

    /// <summary>
    /// Column width in characters (0 = auto-fit).
    /// </summary>
    public int Width { get; set; } = 0;

    /// <summary>
    /// Whether this column should be included in the export.
    /// </summary>
    public bool Visible { get; set; } = true;

    /// <summary>
    /// Order of the column (lower numbers appear first).
    /// </summary>
    public int Order { get; set; } = 999;

    /// <summary>
    /// Creates a new column definition with default values.
    /// </summary>
    public ExcelColumnDefinition() { }

    /// <summary>
    /// Creates a new column definition with property path and display name.
    /// </summary>
    public ExcelColumnDefinition(string propertyPath, string displayName)
    {
        PropertyPath = propertyPath;
        DisplayName = displayName;
    }
}
