namespace Demo.Api.Controllers;

public abstract class ApiControllerBase;

[Route("api/demo")]
public sealed class DemoController : ApiControllerBase
{
    [HttpGet("orphan")]
    public int Orphan() => 1;
}
