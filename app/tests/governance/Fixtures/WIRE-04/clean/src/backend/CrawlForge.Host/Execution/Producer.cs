namespace Demo.Host.Execution;

public sealed class HubEvent;

public interface IHub
{
    void PublishAsync(HubEvent hubEvent);
}

public sealed class Producer
{
    public void Run(IHub hub)
    {
        hub.PublishAsync(new HubEvent(HubEventCatalog.ProducedEvent, "{}"));
        hub.PublishAsync(new HubEvent(HubEventCatalog.UnproducedEvent, "{}"));
    }
}
