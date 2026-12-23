using System.Net;
using System.Net.Http.Json;
using CrawlForge.Contracts.Api;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Persistence;
using Xunit;

namespace CrawlForge.Api.Tests.Controllers;

/// <summary>CR-012 CRUD, association, and effective context through the REST boundary.</summary>
public sealed class ClientContextRouteTests
{
    [Fact]
    public async Task SharedDefaultsAndProjectOverridesRemainIndependent()
    {
        await using var host = await ControllerTestHost.CreateAsync();
        var (projectA, _) = await host.SeedProjectAsync();
        var (projectB, _) = await host.SeedProjectAsync();
        var routeA = $"/api/projects/{projectA.Id}/client-context";
        var routeB = $"/api/projects/{projectB.Id}/client-context";
        var baseValues = new ClientContextValues(Ga4MeasurementIds: ["G-SHARED"], TargetLocale: "en-US", ReportClientName: "Shared brand");
        var initial = await (await host.Client.GetAsync(routeA)).ReadDataAsync<ProjectClientContextWire>();
        Assert.Null(initial.ClientContextId);
        Assert.Null(initial.Effective.TargetLocale);
        var response = await host.Client.PostAsJsonAsync("/api/clients", new ClientContextWriteRequest("Shared client", baseValues));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var client = await response.ReadDataAsync<ClientContextWire>();
        var clientRoute = $"/api/clients/{client.Id}";

        var page = await host.Client.GetAsync("/api/clients?offset=0&limit=1");
        using (var json = await page.ReadJsonAsync())
        {
            ControllerTestHelpers.AssertPagination(json.RootElement, 0, 1, 1);
        }
        Assert.Equal(client.Id, (await (await host.Client.GetAsync(clientRoute)).ReadDataAsync<ClientContextWire>()).Id);

        var a = await (await host.Client.PutAsJsonAsync(routeA, new ProjectClientContextWriteRequest(client.Id,
            new ClientContextValues(Ga4MeasurementIds: [], TargetLocale: "en-GB")))).ReadDataAsync<ProjectClientContextWire>();
        var b = await (await host.Client.PutAsJsonAsync(routeB, new ProjectClientContextWriteRequest(client.Id))).ReadDataAsync<ProjectClientContextWire>();
        Assert.Equal("en-GB", a.Effective.TargetLocale);
        Assert.Empty(a.Effective.Ga4MeasurementIds!);
        Assert.Equal("en-US", b.Effective.TargetLocale);
        Assert.Equal("G-SHARED", Assert.Single(b.Effective.Ga4MeasurementIds!));
        Assert.Equal(HttpStatusCode.Conflict, (await host.Client.DeleteAsync(clientRoute)).StatusCode);

        await (await host.Client.PutAsJsonAsync(clientRoute,
            new ClientContextWriteRequest("Renamed", baseValues with { TargetLocale = "en-CA" }))).ReadDataAsync<ClientContextWire>();
        Assert.Equal("en-GB", (await (await host.Client.GetAsync(routeA)).ReadDataAsync<ProjectClientContextWire>()).Effective.TargetLocale);
        Assert.Equal("en-CA", (await (await host.Client.GetAsync(routeB)).ReadDataAsync<ProjectClientContextWire>()).Effective.TargetLocale);

        var detached = await (await host.Client.PutAsJsonAsync(routeA, new ProjectClientContextWriteRequest(
            Overrides: new ClientContextValues(TargetLocale: "fr-FR")))).ReadDataAsync<ProjectClientContextWire>();
        Assert.Null(detached.ClientContextId);
        Assert.Equal("fr-FR", detached.Effective.TargetLocale);
        await (await host.Client.PutAsJsonAsync(routeB, new ProjectClientContextWriteRequest())).ReadDataAsync<ProjectClientContextWire>();
        Assert.Equal(HttpStatusCode.OK, (await host.Client.DeleteAsync(clientRoute)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync(clientRoute)).StatusCode);
    }

    [Fact]
    public async Task DeletedProjectsDoNotBlockClientDeletionAndKeepOverrides()
    {
        await using var host = await ControllerTestHost.CreateAsync();
        var (deleted, _) = await host.SeedProjectAsync();
        var (active, _) = await host.SeedProjectAsync();
        var client = await (await host.Client.PostAsJsonAsync("/api/clients", new ClientContextWriteRequest("Shared"))).ReadDataAsync<ClientContextWire>();
        var clientRoute = $"/api/clients/{client.Id}";
        var deletedContext = $"/api/projects/{deleted.Id}/client-context";
        var activeContext = $"/api/projects/{active.Id}/client-context";
        var overrides = new ClientContextValues(TargetLocale: "fr-CA");
        await (await host.Client.PutAsJsonAsync(deletedContext, new ProjectClientContextWriteRequest(client.Id, overrides))).ReadDataAsync<ProjectClientContextWire>();
        await (await host.Client.PutAsJsonAsync(activeContext, new ProjectClientContextWriteRequest(client.Id))).ReadDataAsync<ProjectClientContextWire>();
        Assert.Equal(HttpStatusCode.OK, (await host.Client.DeleteAsync($"/api/projects/{deleted.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.GetAsync(deletedContext)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.Client.PutAsJsonAsync(deletedContext, new ProjectClientContextWriteRequest())).StatusCode);

        var query = new ListQuery(0, 1, new Dictionary<string, string> { ["projectId"] = deleted.Id.ToString() });
        var repository = host.Get<IReadRepository<ProjectClientContextDto>>();
        var before = Assert.Single((await repository.ListAsync(query)).Items);
        Assert.Equal(HttpStatusCode.Conflict, (await host.Client.DeleteAsync(clientRoute)).StatusCode);
        Assert.Equal(before, Assert.Single((await repository.ListAsync(query)).Items));

        await (await host.Client.PutAsJsonAsync(activeContext, new ProjectClientContextWriteRequest())).ReadDataAsync<ProjectClientContextWire>();
        Assert.Equal(HttpStatusCode.OK, (await host.Client.DeleteAsync(clientRoute)).StatusCode);
        var after = Assert.Single((await repository.ListAsync(query)).Items);
        Assert.Null(after.ClientContextId);
        Assert.Equal(before.OverridesJson, after.OverridesJson);
    }

    [Fact]
    public async Task InvalidAssociationAndRemoteLogoAreRejected()
    {
        await using var host = await ControllerTestHost.CreateAsync();
        var (project, _) = await host.SeedProjectAsync();
        var route = $"/api/projects/{project.Id}/client-context";
        var missing = await host.Client.PutAsJsonAsync(route, new ProjectClientContextWriteRequest("99999"));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        var invalid = await host.Client.PutAsJsonAsync(route, new ProjectClientContextWriteRequest("-1"));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var remote = await host.Client.PostAsJsonAsync("/api/clients", new ClientContextWriteRequest("Client",
            new ClientContextValues(ReportLogoFile: "https://example.invalid/logo.png")));
        Assert.Equal(HttpStatusCode.BadRequest, remote.StatusCode);
    }
}
