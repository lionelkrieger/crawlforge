using System.Globalization;
using System.Text.Json;
using CrawlForge.Contracts.Api;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Persistence;
using Microsoft.AspNetCore.Mvc;

namespace CrawlForge.Api.Controllers;

/// <summary>Shared local client defaults and project-specific overrides (CR-012).</summary>
[Route("api/clients")]
public sealed class ClientContextsController(
    IReadRepository<ClientContextDto> clients,
    IWriteRepository<ClientContextDto> clientWrites,
    IReadRepository<ProjectClientContextDto> associations,
    IWriteRepository<ProjectClientContextDto> associationWrites,
    IReadRepository<ProjectDto> projects) : ApiControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly ClientContextValues EmptyValues = new();
    // Protect check-and-write operations across controller instances in the local host.
    private static readonly SemaphoreSlim MutationGate = new(1, 1);

    /// <summary>Lists the local reusable clients.</summary>
    [HttpGet]
    public async Task<ObjectResult> ListAsync(int offset = 0, int limit = 50, CancellationToken cancellationToken = default)
    {
        var query = BindListQuery(offset, limit, "id", false);
        var page = await clients.ListAsync(query, cancellationToken);
        return OkEnvelope(page.Items.Select(ToWire).ToArray(), new PaginationMetadata(query.Offset, query.Limit, page.TotalCount));
    }

    /// <summary>Reads an individual reusable client.</summary>
    [HttpGet("{id:long}")]
    public async Task<ObjectResult> GetAsync(long id, CancellationToken cancellationToken)
    {
        var client = await clients.GetByIdAsync(id, cancellationToken);
        return client is null ? MissingClient(id) : OkEnvelope(ToWire(client));
    }

    /// <summary>Creates a reusable client.</summary>
    [HttpPost]
    public async Task<ObjectResult> CreateAsync([FromBody] ClientContextWriteRequest request, CancellationToken cancellationToken)
    {
        if (ValidateClient(request) is { } issue) return ValidationError(issue);
        var row = await clientWrites.CreateAsync(new ClientContextDto(0, request.Name.Trim(), Pack(request.Defaults)), cancellationToken);
        return CreatedEnvelope(ToWire(row));
    }

    /// <summary>Replaces a reusable client's name and defaults.</summary>
    [HttpPut("{id:long}")]
    public async Task<ObjectResult> UpdateAsync(long id, [FromBody] ClientContextWriteRequest request, CancellationToken cancellationToken)
    {
        if (ValidateClient(request) is { } issue) return ValidationError(issue);
        await MutationGate.WaitAsync(cancellationToken);
        try
        {
            var existing = await clients.GetByIdAsync(id, cancellationToken);
            if (existing is null) return MissingClient(id);
            var row = await clientWrites.UpdateAsync(existing with { Name = request.Name.Trim(), DefaultsJson = Pack(request.Defaults) }, cancellationToken);
            return OkEnvelope(ToWire(row));
        }
        finally { MutationGate.Release(); }
    }

    /// <summary>Deletes a client once all active projects have been detached.</summary>
    [HttpDelete("{id:long}")]
    public async Task<ObjectResult> DeleteAsync(long id, CancellationToken cancellationToken)
    {
        await MutationGate.WaitAsync(cancellationToken);
        try
        {
            if (await clients.GetByIdAsync(id, cancellationToken) is null) return MissingClient(id);
            var deletedProjectLinks = new List<ProjectClientContextDto>();
            const int pageSize = 100;
            for (var offset = 0; ; offset += pageSize)
            {
                var query = new ListQuery(offset, pageSize, new Dictionary<string, string> { ["clientContextId"] = Key(id) }, "Id");
                var page = await associations.ListAsync(query, cancellationToken);
                foreach (var link in page.Items)
                {
                    if (await ActiveProjectAsync(link.ProjectId, cancellationToken))
                        return ConflictError("Detach this client from its active projects before deleting it.");
                    deletedProjectLinks.Add(link);
                }
                if (page.Items.Count < pageSize) break;
            }

            // Soft-deleted projects cannot be edited through REST. Release only
            // their shared reference, preserving their stored project overrides.
            foreach (var link in deletedProjectLinks)
                await associationWrites.UpdateAsync(link with { ClientContextId = null }, cancellationToken);

            return await clientWrites.DeleteAsync(id, cancellationToken)
                ? OkEnvelope(new DeletionConfirmationWire(Key(id), true)) : MissingClient(id);
        }
        finally { MutationGate.Release(); }
    }

    /// <summary>Reads stored and effective client context for an existing project.</summary>
    [HttpGet("/api/projects/{id:long}/client-context")]
    public async Task<ObjectResult> GetProjectAsync([FromRoute(Name = "id")] long projectId, CancellationToken cancellationToken)
    {
        if (!await ActiveProjectAsync(projectId, cancellationToken)) return MissingProject(projectId);
        var link = await FindAssociationAsync(projectId, cancellationToken);
        var client = link?.ClientContextId is { } clientId ? await clients.GetByIdAsync(clientId, cancellationToken) : null;
        return OkEnvelope(ProjectWire(projectId, client, Unpack(link?.OverridesJson)));
    }

    /// <summary>Replaces the optional shared-client link and this project's overrides.</summary>
    [HttpPut("/api/projects/{id:long}/client-context")]
    public async Task<ObjectResult> SetProjectAsync([FromRoute(Name = "id")] long projectId, [FromBody] ProjectClientContextWriteRequest request, CancellationToken cancellationToken)
    {
        var overrides = request.Overrides ?? EmptyValues;
        if (ValidateValues(overrides) is { } issue) return ValidationError(issue);
        long? clientId = null;
        if (request.ClientContextId is { } supplied)
        {
            if (!long.TryParse(supplied, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) || parsed <= 0)
            {
                return ValidationError("clientContextId must be a positive identifier or null.");
            }
            clientId = parsed;
        }

        await MutationGate.WaitAsync(cancellationToken);
        try
        {
            if (!await ActiveProjectAsync(projectId, cancellationToken)) return MissingProject(projectId);
            var client = clientId is { } key ? await clients.GetByIdAsync(key, cancellationToken) : null;
            if (clientId is { } missing && client is null) return MissingClient(missing);
            var existing = await FindAssociationAsync(projectId, cancellationToken);
            if (clientId is null && overrides == EmptyValues)
            {
                if (existing is not null) await associationWrites.DeleteAsync(existing.Id, cancellationToken);
            }
            else if (existing is null)
            {
                await associationWrites.CreateAsync(new ProjectClientContextDto(0, projectId, clientId, Pack(overrides)), cancellationToken);
            }
            else
            {
                await associationWrites.UpdateAsync(existing with { ClientContextId = clientId, OverridesJson = Pack(overrides) }, cancellationToken);
            }
            return OkEnvelope(ProjectWire(projectId, client, overrides));
        }
        finally { MutationGate.Release(); }
    }

    private async Task<bool> ActiveProjectAsync(long projectId, CancellationToken cancellationToken) =>
        await projects.GetByIdAsync(projectId, cancellationToken) is { IsDeleted: false };

    private async Task<ProjectClientContextDto?> FindAssociationAsync(long projectId, CancellationToken cancellationToken) =>
        (await associations.ListAsync(By("projectId", projectId), cancellationToken)).Items.FirstOrDefault();

    private ObjectResult MissingClient(long id) => NotFoundError($"Client '{id}' was not found.");
    private ObjectResult MissingProject(long id) => NotFoundError($"Project '{id}' was not found.");
    private static string Key(long id) => id.ToString(CultureInfo.InvariantCulture);
    private static ListQuery By(string field, long id) => new(0, 1, new Dictionary<string, string> { [field] = Key(id) });
    private static string Pack(ClientContextValues? values) => JsonSerializer.Serialize(values ?? EmptyValues, Json);
    private static ClientContextValues Unpack(string? json) => json is null ? EmptyValues : JsonSerializer.Deserialize<ClientContextValues>(json, Json) ?? EmptyValues;
    private static ClientContextWire ToWire(ClientContextDto client) => new(Key(client.Id), client.Name, Unpack(client.DefaultsJson));
    private static ProjectClientContextWire ProjectWire(long projectId, ClientContextDto? client, ClientContextValues overrides) =>
        new(Key(projectId), client is null ? null : Key(client.Id), overrides, Unpack(client?.DefaultsJson).ApplyOverrides(overrides));

    private static string? ValidateClient(ClientContextWriteRequest request) =>
        string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 200
            ? "Client name must contain 1 to 200 characters." : ValidateValues(request.Defaults ?? EmptyValues);

    private static string? ValidateValues(ClientContextValues values)
    {
        if (!ValidList(values.Ga4MeasurementIds) || !ValidList(values.GtmContainerIds) || !ValidList(values.BrandNameVariants))
            return "Client lists allow at most 100 entries, each 1 to 200 characters.";
        if (values.ConsentPlatform?.Length > 200 || values.ReportClientName?.Length > 200
            || values.TargetLocale?.Length > 64 || values.TargetLanguage?.Length > 64)
            return "Client context text exceeds its length limit.";
        if (values.ReportLogoFile is { Length: > 0 } logo && (logo.Length > 200 || logo is "." or ".."
            || logo.Any(ch => !(char.IsLetterOrDigit(ch) || ch is '.' or '_' or '-'))))
            return "Report logo must be a local asset filename, not a path or URL.";
        return null;
    }

    private static bool ValidList(IReadOnlyList<string>? values) => values is null
        || values.Count <= 100 && values.All(item => !string.IsNullOrWhiteSpace(item) && item.Length <= 200);
}
