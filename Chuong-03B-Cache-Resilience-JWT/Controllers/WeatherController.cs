using System.Text.Json;
using EduHub.Api.Weather;
using Microsoft.AspNetCore.Mvc;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace EduHub.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class WeatherController(WeatherClient client) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<CurrentWeather>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    public async Task<IActionResult> Get(double lat = 10.46, double lon = 105.63, CancellationToken ct = default)
    {
        try
        {
            var weather = await client.GetCurrentAsync(lat, lon, ct);
            return weather is null
                ? Problem(title: "Bad Gateway", detail: "The weather API returned an empty body.", statusCode: StatusCodes.Status502BadGateway)
                : Ok(weather.Current);
        }
        catch (TimeoutRejectedException)
        {
            return Problem(title: "Gateway Timeout", detail: "The weather API is too slow.", statusCode: StatusCodes.Status504GatewayTimeout);
        }
        catch (BrokenCircuitException)
        {
            return Problem(title: "Service Unavailable", detail: "The weather API is temporarily suspended.", statusCode: StatusCodes.Status503ServiceUnavailable);
        }
        catch (HttpRequestException ex)
        {
            return Problem(title: "Bad Gateway", detail: $"The weather API failed ({(int?)ex.StatusCode ?? 0}).", statusCode: StatusCodes.Status502BadGateway);
        }
        catch (JsonException)
        {
            return Problem(title: "Bad Gateway", detail: "The weather API returned unreadable data.", statusCode: StatusCodes.Status502BadGateway);
        }
    }
}
