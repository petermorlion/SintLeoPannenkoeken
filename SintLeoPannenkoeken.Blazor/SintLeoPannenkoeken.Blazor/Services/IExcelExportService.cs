using SintLeoPannenkoeken.Blazor.Client.Server.Contracts;

namespace SintLeoPannenkoeken.Blazor.Services;

/// <summary>
/// Service for exporting data to Excel format.
/// </summary>
public interface IExcelExportService
{
    /// <summary>
    /// Exports a collection of objects to Excel format.
    /// </summary>
    /// <typeparam name="T">Type of objects to export.</typeparam>
    /// <param name="data">Collection of objects to export.</param>
    /// <param name="sheetName">Name of the Excel sheet.</param>
    /// <param name="columnDefinitions">Optional column definitions. If null, all properties are exported.</param>
    /// <returns>Excel file as byte array.</returns>
    byte[] ExportToExcel<T>(IEnumerable<T> data, string sheetName, List<ExcelColumnDefinition>? columnDefinitions = null);
}
