using Microsoft.Extensions.DependencyInjection;

namespace Demo.Host.Composition;

public interface IHostModule
{
    string Name { get; }
    int Order { get; }
    void ConfigureServices(IServiceCollection services);
}

public interface IUnusedService;

public sealed class DemoModule : IHostModule
{
    public string Name => "demo";
    public int Order => 0;

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IUnusedService>(_ => new UnusedService());
    }
}

public sealed class UnusedService : IUnusedService;
