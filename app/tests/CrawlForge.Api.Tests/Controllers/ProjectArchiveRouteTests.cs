using System.Net;
using System.Net.Http.Json;
using CrawlForge.Contracts.Api;
using Xunit;

namespace CrawlForge.Api.Tests.Controllers;

public sealed class ProjectArchiveRouteTests
{
    [Fact]
    public async Task DownloadAndImportRemapProjectAndSharedClient()
    {
        await using var host = await ControllerTestHost.CreateAsync();
        var (project, configuration) = await host.SeedProjectAsync();
        var client = await (await host.Client.PostAsJsonAsync("/api/clients",
            new ClientContextWriteRequest("Archive client", new ClientContextValues(TargetLocale: "en-US", GtmContainerIds: ["GTM-TEST"]))))
            .ReadDataAsync<ClientContextWire>();
        var path = $"/api/projects/{project.Id}";
        await (await host.Client.PutAsJsonAsync(path + "/client-context",
            new ProjectClientContextWriteRequest(client.Id, new ClientContextValues(TargetLocale: "fr-CA"))))
            .ReadDataAsync<ProjectClientContextWire>();
        var schedule = await host.Client.PostAsJsonAsync(path + "/schedules", new
        {
            name = "Archive schedule", configurationId = configuration.Id.ToString(),
            recurrence = "interval:1.00:00:00", enabled = true,
            completionActions = new[] { new { kind = "local-notification" } },
        });
        Assert.Equal(HttpStatusCode.Created, schedule.StatusCode);

        using var download = await host.Client.GetAsync(path + "/archive");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("application/zip", download.Content.Headers.ContentType?.MediaType);
        using var upload = Zip(await download.Content.ReadAsByteArrayAsync());
        using var imported = await host.Client.PostAsync("/api/projects/archive/import", upload);
        Assert.Equal(HttpStatusCode.Created, imported.StatusCode);
        var result = await imported.ReadDataAsync<ProjectArchiveImportWire>();
        Assert.NotEqual(project.Id.ToString(), result.ProjectId);
        var copied = await (await host.Client.GetAsync($"/api/projects/{result.ProjectId}/client-context"))
            .ReadDataAsync<ProjectClientContextWire>();
        Assert.NotNull(copied.ClientContextId);
        Assert.NotEqual(client.Id, copied.ClientContextId);
        Assert.Equal("fr-CA", copied.Overrides.TargetLocale);
        Assert.Equal("GTM-TEST", Assert.Single(copied.Effective.GtmContainerIds!));
        using var schedulePage = await (await host.Client.GetAsync($"/api/projects/{result.ProjectId}/schedules")).ReadJsonAsync();
        var restoredSchedule = Assert.Single(schedulePage.RootElement.GetProperty("data").EnumerateArray());
        Assert.Equal("interval:1.00:00:00", restoredSchedule.GetProperty("recurrence").GetString());
        Assert.False(restoredSchedule.GetProperty("enabled").GetBoolean());
        Assert.Empty(restoredSchedule.GetProperty("completionActions").EnumerateArray());

        Assert.Equal(HttpStatusCode.OK, (await host.Client.DeleteAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync(path + "/archive")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.Client.GetAsync($"/api/projects/{result.ProjectId}/archive")).StatusCode);
    }

    [Fact]
    public async Task InvalidArchiveDoesNotCreateAProject()
    {
        await using var host = await ControllerTestHost.CreateAsync();
        using var upload = Zip([1, 2, 3]);
        using var response = await host.Client.PostAsync("/api/projects/archive/import", upload);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await ControllerTestHelpers.AssertErrorShape(response, "validation");
        var projects = await (await host.Client.GetAsync("/api/projects")).ReadJsonAsync();
        using (projects) ControllerTestHelpers.AssertPagination(projects.RootElement, 0, 50, 0);
    }

    private static ByteArrayContent Zip(byte[] bytes) => new(bytes) { Headers = { ContentType = new("application/zip") } };
}
