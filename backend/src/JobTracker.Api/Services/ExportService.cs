using System.Globalization;
using ClosedXML.Excel;
using CsvHelper;
using JobTracker.Application.Common;
using JobTracker.Application.DTOs;
using JobTracker.Application.Features.JobOffers;
using JobTracker.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JobTracker.Api.Services;

public interface IExportService
{
    Task<IActionResult> ExportJobOffersJson(JobOfferFilter filter, Guid userId, CancellationToken ct);
    Task<IActionResult> ExportJobOffersCsv(JobOfferFilter filter, Guid userId, CancellationToken ct);
    Task<IActionResult> ExportJobOffersExcel(JobOfferFilter filter, Guid userId, CancellationToken ct);
    Task<IActionResult> ExportApplicationsCsv(Guid userId, CancellationToken ct);
    Task<IActionResult> ExportExecutionsCsv(Guid userId, CancellationToken ct);
}

/// <summary>Export services. CSV/Excel cells are sanitized against formula injection.</summary>
public class ExportService(IApplicationDbContext db, IMediator mediator) : IExportService
{
    private static string Sanitize(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        return value[0] is '=' or '+' or '-' or '@' ? "'" + value : value;
    }

    private async Task<List<JobOfferDto>> LoadOffersAsync(JobOfferFilter filter, CancellationToken ct)
    {
        filter.Page = 1;
        filter.PageSize = 5000; // bounded export size
        var result = await mediator.Send(new ListJobOffersQuery(filter), ct);
        return result.Items.ToList();
    }

    private async Task<IActionResult> JsonInternalAsync(JobOfferFilter filter, CancellationToken ct)
    {
        var offers = await LoadOffersAsync(filter, ct);
        var json = System.Text.Json.JsonSerializer.Serialize(offers,
            new System.Text.Json.JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase });
        return new FileContentResult(System.Text.Encoding.UTF8.GetBytes(json), "application/json")
        {
            FileDownloadName = $"job-offers-{DateTime.UtcNow:yyyyMMddHHmm}.json"
        };
    }

    public async Task<IActionResult> ExportJobOffersJson(JobOfferFilter filter, Guid userId, CancellationToken ct)
        => await JsonInternalAsync(filter, ct);

    private static async Task WriteCsv(CsvWriter csv, List<JobOfferDto> offers)
    {
        csv.WriteField("Puesto");
        csv.WriteField("Empresa");
        csv.WriteField("Seniority");
        csv.WriteField("Ubicación");
        csv.WriteField("País");
        csv.WriteField("Modalidad");
        csv.WriteField("Contratación");
        csv.WriteField("SalarioMinimo");
        csv.WriteField("SalarioMaximo");
        csv.WriteField("Moneda");
        csv.WriteField("Portal");
        csv.WriteField("Agentes");
        csv.WriteField("Tecnologías");
        csv.WriteField("Compatibilidad");
        csv.WriteField("Verificación");
        csv.WriteField("EstadoPostulacion");
        csv.WriteField("Prioridad");
        csv.WriteField("Favorita");
        csv.WriteField("FechaPublicacion");
        csv.WriteField("FechaDescubrimiento");
        csv.WriteField("UrlOriginal");
        csv.WriteField("UrlPostulacion");
        await csv.NextRecordAsync();
        foreach (var o in offers)
        {
            csv.WriteField(Sanitize(o.Title));
            csv.WriteField(Sanitize(o.Company));
            csv.WriteField(o.Seniority.ToString());
            csv.WriteField(Sanitize(o.Location));
            csv.WriteField(Sanitize(o.Country));
            csv.WriteField(o.WorkMode.ToString());
            csv.WriteField(o.EmploymentType.ToString());
            csv.WriteField(o.SalaryMinimum?.ToString(CultureInfo.InvariantCulture));
            csv.WriteField(o.SalaryMaximum?.ToString(CultureInfo.InvariantCulture));
            csv.WriteField(o.SalaryCurrency);
            csv.WriteField(Sanitize(o.Portal));
            csv.WriteField(Sanitize(string.Join(", ", o.Agents)));
            csv.WriteField(Sanitize(string.Join(", ", o.Technologies)));
            csv.WriteField(o.CompatibilityScore?.ToString(CultureInfo.InvariantCulture));
            csv.WriteField(o.VerificationStatus.ToString());
            csv.WriteField(o.ApplicationStatus?.ToString());
            csv.WriteField(o.Priority?.ToString());
            csv.WriteField(o.IsFavorite ? "sí" : "no");
            csv.WriteField(o.PublishedAt?.ToString("yyyy-MM-dd HH:mm:ss 'UTC'"));
            csv.WriteField(o.FirstDiscoveredAt.ToString("yyyy-MM-dd HH:mm:ss 'UTC'"));
            csv.WriteField(Sanitize(o.OriginalUrl));
            csv.WriteField(Sanitize(o.ApplicationUrl));
            await csv.NextRecordAsync();
        }
    }

    public async Task<IActionResult> ExportJobOffersCsv(JobOfferFilter filter, Guid userId, CancellationToken ct)
    {
        var offers = await LoadOffersAsync(filter, ct);
        await using var stream = new MemoryStream();
        await using (var writer = new StreamWriter(stream, leaveOpen: true) { AutoFlush = true })
        await using (var csv = new CsvWriter(writer, CultureInfo.InvariantCulture))
        {
            WriteCsv(csv, offers);
        }
        stream.Position = 0;
        return new FileContentResult(stream.ToArray(), "text/csv")
        {
            FileDownloadName = $"job-offers-{DateTime.UtcNow:yyyyMMddHHmm}.csv"
        };
    }

    public async Task<IActionResult> ExportJobOffersExcel(JobOfferFilter filter, Guid userId, CancellationToken ct)
    {
        var offers = await LoadOffersAsync(filter, ct);
        await using var stream = new MemoryStream();
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.AddWorksheet("Ofertas");
            var headers = new[] { "Puesto", "Empresa", "Seniority", "Ubicación", "Modalidad", "Salario", "Portal", "Agentes",
                "Tecnologías", "Compatibilidad", "Estado", "Prioridad", "Favorita", "URL" };
            for (var c = 0; c < headers.Length; c++)
            {
                var cell = sheet.Cell(1, c + 1);
                cell.Value = headers[c];
                cell.Style.Font.Bold = true;
            }
            var row = 2;
            foreach (var o in offers)
            {
                sheet.Cell(row, 1).Value = Sanitize(o.Title);
                sheet.Cell(row, 2).Value = Sanitize(o.Company);
                sheet.Cell(row, 3).Value = o.Seniority.ToString();
                sheet.Cell(row, 4).Value = Sanitize(o.Location);
                sheet.Cell(row, 5).Value = o.WorkMode.ToString();
                sheet.Cell(row, 6).Value = o.SalaryMinimum is null && o.SalaryMaximum is null
                    ? string.Empty
                    : $"{o.SalaryMinimum} - {o.SalaryMaximum} {o.SalaryCurrency}".Trim();
                sheet.Cell(row, 7).Value = Sanitize(o.Portal);
                sheet.Cell(row, 8).Value = Sanitize(string.Join(", ", o.Agents));
                sheet.Cell(row, 9).Value = Sanitize(string.Join(", ", o.Technologies));
                sheet.Cell(row, 10).Value = o.CompatibilityScore is null ? string.Empty : o.CompatibilityScore.Value;
                sheet.Cell(row, 11).Value = o.ApplicationStatus?.ToString() ?? "Nueva";
                sheet.Cell(row, 12).Value = o.Priority?.ToString() ?? string.Empty;
                sheet.Cell(row, 13).Value = o.IsFavorite ? "sí" : "no";
                sheet.Cell(row, 14).Value = Sanitize(o.OriginalUrl);
                row++;
            }
            sheet.Columns().AdjustToContents(1, Math.Min(row - 1, 200));
            workbook.SaveAs(stream);
        }
        return new FileContentResult(stream.ToArray(),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")
        {
            FileDownloadName = $"job-offers-{DateTime.UtcNow:yyyyMMddHHmm}.xlsx"
        };
    }

    public async Task<IActionResult> ExportApplicationsCsv(Guid userId, CancellationToken ct)
    {
        var apps = await db.Applications.AsNoTracking()
            .Include(a => a.JobOffer)
            .Where(a => a.UserId == userId)
            .OrderByDescending(a => a.UpdatedAt)
            .ToListAsync(ct);
        await using var stream = new MemoryStream();
        await using (var writer = new StreamWriter(stream, leaveOpen: true) { AutoFlush = true })
        await using (var csv = new CsvWriter(writer, CultureInfo.InvariantCulture))
        {
            csv.WriteField("Puesto"); csv.WriteField("Empresa"); csv.WriteField("Estado");
            csv.WriteField("Prioridad"); csv.WriteField("Favorita"); csv.WriteField("FechaPostulacion");
            csv.WriteField("Entrevista"); csv.WriteField("Cierre"); csv.WriteField("Pretension"); csv.WriteField("MotivoRechazo");
            await csv.NextRecordAsync();
            foreach (var a in apps)
            {
                csv.WriteField(Sanitize(a.JobOffer.Title));
                csv.WriteField(Sanitize(a.JobOffer.Company));
                csv.WriteField(a.Status.ToString());
                csv.WriteField(a.Priority.ToString());
                csv.WriteField(a.IsFavorite ? "sí" : "no");
                csv.WriteField(a.AppliedAt?.ToString("yyyy-MM-dd HH:mm"));
                csv.WriteField(a.InterviewAt?.ToString("yyyy-MM-dd HH:mm"));
                csv.WriteField(a.ClosedAt?.ToString("yyyy-MM-dd HH:mm"));
                csv.WriteField(a.ExpectedSalary?.ToString(CultureInfo.InvariantCulture));
                csv.WriteField(Sanitize(a.RejectionReason));
                await csv.NextRecordAsync();
            }
        }
        return new FileContentResult(stream.ToArray(), "text/csv")
        {
            FileDownloadName = $"postulaciones-{DateTime.UtcNow:yyyyMMddHHmm}.csv"
        };
    }

    public async Task<IActionResult> ExportExecutionsCsv(Guid userId, CancellationToken ct)
    {
        var execs = await db.SearchExecutions.AsNoTracking()
            .Include(e => e.AiAgent)
            .Where(e => e.UserId == userId)
            .OrderByDescending(e => e.StartedAt)
            .ToListAsync(ct);
        await using var stream = new MemoryStream();
        await using (var writer = new StreamWriter(stream, leaveOpen: true) { AutoFlush = true })
        await using (var csv = new CsvWriter(writer, CultureInfo.InvariantCulture))
        {
            csv.WriteField("Fecha"); csv.WriteField("Agente"); csv.WriteField("Estado");
            csv.WriteField("Encontradas"); csv.WriteField("Recibidas"); csv.WriteField("Nuevas");
            csv.WriteField("Actualizadas"); csv.WriteField("Duplicados"); csv.WriteField("Rechazadas");
            await csv.NextRecordAsync();
            foreach (var e in execs)
            {
                csv.WriteField(e.StartedAt.ToString("yyyy-MM-dd HH:mm:ss"));
                csv.WriteField(Sanitize(e.AiAgent.Name));
                csv.WriteField(e.Status.ToString());
                csv.WriteField(e.OffersFound);
                csv.WriteField(e.OffersReceived);
                csv.WriteField(e.OffersCreated);
                csv.WriteField(e.OffersUpdated);
                csv.WriteField(e.DuplicatesDetected);
                csv.WriteField(e.OffersRejected);
                await csv.NextRecordAsync();
            }
        }
        return new FileContentResult(stream.ToArray(), "text/csv")
        {
            FileDownloadName = $"busquedas-{DateTime.UtcNow:yyyyMMddHHmm}.csv"
        };
    }
}
