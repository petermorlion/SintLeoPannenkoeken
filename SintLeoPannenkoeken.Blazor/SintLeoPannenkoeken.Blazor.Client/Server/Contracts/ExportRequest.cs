namespace SintLeoPannenkoeken.Blazor.Client.Server.Contracts;

/// <summary>
/// Request DTO for Excel export.
/// </summary>
public class ExportRequest
{
    /// <summary>
    /// The data to export.
    /// </summary>
    public List<object> Data { get; set; } = new();

    /// <summary>
    /// The column definitions for the export.
    /// </summary>
    public List<ExcelColumnDefinition>? Columns { get; set; }
}
