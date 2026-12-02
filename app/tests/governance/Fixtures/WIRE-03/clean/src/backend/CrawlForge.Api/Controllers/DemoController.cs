namespace Demo.Api.Controllers;

public abstract class ApiControllerBase;

[Route("api/demo")]
public sealed class DemoController : ApiControllerBase
{
    [HttpGet("ping")]
    public int Ping() => 1;
}
