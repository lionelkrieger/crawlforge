using System.Buffers;
using System.Text.Json;
using CrawlForge.Contracts.Api;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;

namespace CrawlForge.Api.Controllers;

/// <summary>Local portable project backups. No server-side path is accepted from the caller.</summary>
[Route("api/projects")]
public sealed class ProjectArchivesController(IReadRepository<ProjectDto> projects, IProjectArchiveService archives) : ApiControllerBase
{
    private const long MaxUploadBytes = 2L * 1024 * 1024 * 1024;
    private const string Zip = "application/zip";
    private static readonly SemaphoreSlim ImportGate = new(1, 1);

    /// <summary>Downloads a ZIP for an active project.</summary>
    [HttpGet("{id:long}/archive")]
    public async Task<IActionResult> ExportAsync(long id, CancellationToken cancellationToken)
    {
        if (await projects.GetByIdAsync(id, cancellationToken) is not { IsDeleted: false })
            return NotFoundError($"Project '{id}' was not found.");

        var file = OpenScratchFile();
        try
        {
            await archives.ExportAsync(id, file, cancellationToken);
            file.Position = 0;
            return File(file, Zip, $"crawlforge-project-{id}.zip");
        }
        catch
        {
            await file.DisposeAsync();
            throw;
        }
    }

    /// <summary>Imports a user-supplied project ZIP as a new project.</summary>
    [HttpPost("archive/import")]
    [RequestSizeLimit(MaxUploadBytes)]
    public async Task<IActionResult> ImportAsync(CancellationToken cancellationToken)
    {
        if (!string.Equals(Request.ContentType, Zip, StringComparison.OrdinalIgnoreCase))
            return ValidationError("Send the project archive with Content-Type: application/zip.");
        if (Request.ContentLength > MaxUploadBytes)
            return ValidationError("The project archive exceeds the upload limit.");
        if (!await ImportGate.WaitAsync(0, cancellationToken))
            return ConflictError("Another project archive is being imported.");

        try
        {
            await using var file = OpenScratchFile();
            var buffer = ArrayPool<byte>.Shared.Rent(81_920);
            try
            {
                int count;
                while ((count = await Request.Body.ReadAsync(buffer, cancellationToken)) != 0)
                {
                    if (file.Length + count > MaxUploadBytes)
                        return ValidationError("The project archive exceeds the upload limit.");
                    await file.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
                }
            }
            finally { ArrayPool<byte>.Shared.Return(buffer); }

            file.Position = 0;
            var result = await archives.ImportAsync(file, cancellationToken);
            return CreatedEnvelope(new ProjectArchiveImportWire(
                result.ProjectId.ToString(System.Globalization.CultureInfo.InvariantCulture), result.AuditsImported, result.UrlsImported));
        }
        catch (Exception error) when (error is InvalidDataException or JsonException or FormatException
                                      || error is SqliteException { SqliteErrorCode: 19 })
        {
            return ValidationError("The project archive is invalid or contains inconsistent records.");
        }
        finally { ImportGate.Release(); }
    }

    private static FileStream OpenScratchFile() => new(
        Path.Combine(Path.GetTempPath(), $"crawlforge-archive-{Guid.NewGuid():N}.tmp"),
        FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81_920,
        FileOptions.Asynchronous | FileOptions.DeleteOnClose);
}
