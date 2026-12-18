using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SintLeoPannenkoeken.Blazor.Client.Server.Contracts;
using SintLeoPannenkoeken.Blazor.Services;

namespace SintLeoPannenkoeken.Blazor.Controllers;

/// <summary>
/// Request model for Excel export.
/// </summary>
public class ExportRequest
{
    /// <summary>
    /// The data to export.
    /// </summary>
    public List<object> Data { get; set; } = new();

    /// <summary>
    /// Optional column definitions for customizing the export.
    /// </summary>
    public List<ExcelColumnDefinition>? Columns { get; set; }
}

/// <summary>
/// Controller for exporting data to Excel format.
/// </summary>
[Route("api/[controller]")]
[ApiController]
[Authorize]
public class ExportController : ControllerBase
{
    private readonly IExcelExportService _exportService;
    private readonly ILogger<ExportController> _logger;

    public ExportController(IExcelExportService exportService, ILogger<ExportController> logger)
    {
        _exportService = exportService;
        _logger = logger;
    }

    [HttpPost("excel/{entityType}")]
    public IActionResult ExportToExcel([FromRoute] string entityType, [FromBody] ExportRequest request)
    {
        try
        {
            _logger.LogInformation("Exporting {EntityType} data to Excel with {Count} items", entityType, request.Data?.Count ?? 0);

            if (request.Data == null || !request.Data.Any())
                return BadRequest("No data provided for export.");

            var excelBytes = _exportService.ExportToExcel(request.Data, entityType, request.Columns);
            var fileName = $"{entityType}_Export_{DateTime.Now:yyyyMMdd_HHmm}.xlsx";

            return File(excelBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting {EntityType} to Excel", entityType);
            return StatusCode(500, new { Message = "Export failed", Error = ex.Message });
        }
    }
}
