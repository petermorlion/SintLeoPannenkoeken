using ClosedXML.Excel;
using System.Reflection;
using SintLeoPannenkoeken.Blazor.Client.Server.Contracts;

namespace SintLeoPannenkoeken.Blazor.Services;

/// <summary>
/// Service for exporting data to Excel format using ClosedXML.
/// </summary>
public class ExcelExportService : IExcelExportService
{
    public byte[] ExportToExcel<T>(IEnumerable<T> data, string sheetName, List<ExcelColumnDefinition>? columnDefinitions = null)
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add(sheetName);
        var columns = columnDefinitions ?? GenerateDefaultColumns<T>();
        var visibleColumns = columns.Where(c => c.Visible).OrderBy(c => c.Order).ToList();

        if (!visibleColumns.Any())
            throw new InvalidOperationException("No visible columns to export.");

        for (int i = 0; i < visibleColumns.Count; i++)
        {
            var col = visibleColumns[i];
            var cell = worksheet.Cell(1, i + 1);
            cell.Value = col.DisplayName;
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.LightGray;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }

        int row = 2;
        foreach (var item in data)
        {
            for (int colIdx = 0; colIdx < visibleColumns.Count; colIdx++)
            {
                var col = visibleColumns[colIdx];
                var cell = worksheet.Cell(row, colIdx + 1);
                object value = GetPropertyValue(item, col.PropertyPath);
                SetCellValueWithFormat(cell, value, col.Format);
            }
            row++;
        }

        for (int i = 0; i < visibleColumns.Count; i++)
            if (visibleColumns[i].Width > 0)
                worksheet.Column(i + 1).Width = visibleColumns[i].Width;

        if (visibleColumns.All(c => c.Width == 0))
            worksheet.Columns().AdjustToContents();

        worksheet.Rows(2, row - 1).Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        worksheet.Row(1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        worksheet.SheetView.Freeze(1, 1);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream, true);
        return stream.ToArray();
    }

    private List<ExcelColumnDefinition> GenerateDefaultColumns<T>()
    {
        var properties = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance);
        var columns = new List<ExcelColumnDefinition>();
        foreach (var property in properties)
        {
            if (property.GetIndexParameters().Length > 0 || !property.CanRead) continue;
            if (property.PropertyType != typeof(string) && !property.PropertyType.IsPrimitive && 
                !property.PropertyType.IsValueType && property.PropertyType != typeof(decimal) &&
                property.PropertyType != typeof(DateTime) && property.PropertyType != typeof(DateOnly) &&
                property.PropertyType != typeof(TimeOnly)) continue;
            columns.Add(new ExcelColumnDefinition { PropertyPath = property.Name, DisplayName = property.Name, Order = columns.Count });
        }
        return columns;
    }

    private object GetPropertyValue(object obj, string propertyPath)
    {
        if (string.IsNullOrEmpty(propertyPath)) return null;
        var parts = propertyPath.Split('.');
        object current = obj;
        foreach (var part in parts)
        {
            if (current == null) return null;
            var property = current.GetType().GetProperty(part, BindingFlags.Public | BindingFlags.Instance);
            current = property != null ? property.GetValue(current) : current.GetType().GetField(part, BindingFlags.Public | BindingFlags.Instance).GetValue(current);
        }
        return current;
    }

    private void SetCellValueWithFormat(IXLCell cell, object value, string? format)
    {
        if (value == null) { cell.Value = string.Empty; return; }
        if (!string.IsNullOrEmpty(format)) { ApplyCustomFormat(cell, value, format); return; }
        AutoFormatCell(cell, value);
    }

    private void ApplyCustomFormat(IXLCell cell, object value, string format)
    {
        if (value is bool boolValue)
        {
            var parts = format.Split(';');
            cell.Value = boolValue && parts.Length > 0 ? parts[0].Trim() : (!boolValue && parts.Length > 1 ? parts[1].Trim() : boolValue.ToString());
        }
        else if (value is DateTime dateValue) { cell.Value = dateValue; cell.Style.DateFormat.Format = format; }
        else if (value is DateOnly dateOnlyValue) cell.Value = dateOnlyValue.ToString(format);
        else if (value is TimeOnly timeOnlyValue) cell.Value = timeOnlyValue.ToString(format);
        else if (value is decimal decimalValue) { cell.Value = decimalValue; cell.Style.NumberFormat.Format = format; }
        else if (value is double doubleValue) { cell.Value = doubleValue; cell.Style.NumberFormat.Format = format; }
        else if (value is float floatValue) { cell.Value = floatValue; cell.Style.NumberFormat.Format = format; }
        else if (value is int intValue) { cell.Value = intValue; cell.Style.NumberFormat.Format = format; }
        else if (value is long longValue) { cell.Value = longValue; cell.Style.NumberFormat.Format = format; }
        else if (value is short shortValue) { cell.Value = shortValue; cell.Style.NumberFormat.Format = format; }
        else cell.Value = value.ToString();
    }

    private void AutoFormatCell(IXLCell cell, object value)
    {
        switch (value)
        {
            case bool boolValue:
                cell.Value = boolValue ? "Ja" : "Nee";
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                break;
            case DateTime dateValue:
                cell.Value = dateValue;
                cell.Style.DateFormat.Format = "dd-MM-yyyy";
                break;
            case DateOnly dateOnlyValue:
                cell.Value = dateOnlyValue.ToString("dd-MM-yyyy");
                break;
            case TimeOnly timeOnlyValue:
                cell.Value = timeOnlyValue.ToString("HH:mm");
                break;
            case decimal decimalValue:
                cell.Value = decimalValue;
                cell.Style.NumberFormat.Format = "#,##0.00";
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                break;
            case double doubleValue:
                cell.Value = doubleValue;
                cell.Style.NumberFormat.Format = "#,##0.00";
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                break;
            case float floatValue:
                cell.Value = floatValue;
                cell.Style.NumberFormat.Format = "#,##0.00";
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                break;
            case int intValue:
                cell.Value = intValue;
                cell.Style.NumberFormat.Format = "#,##0";
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                break;
            case long longValue:
                cell.Value = longValue;
                cell.Style.NumberFormat.Format = "#,##0";
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                break;
            case short shortValue:
                cell.Value = shortValue;
                cell.Style.NumberFormat.Format = "#,##0";
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
                break;
            default:
                cell.Value = value.ToString();
                break;
        }
    }
}
