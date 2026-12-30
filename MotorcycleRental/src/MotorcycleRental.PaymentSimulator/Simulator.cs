using System.Text.Json;
using System.Text.Json.Serialization;

namespace MotorcycleRental.PaymentSimulator
{
    /// <summary>What the simulator answers. Everything it answers says that it is a simulator.</summary>
    public sealed record Answer(int Status, string? Error = null, string? Mode = null);

    public sealed class Simulator
    {
        private static readonly JsonSerializerOptions Json = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        public static async Task AnswerAsync(HttpContext http, string secret, Func<HttpRequest, Task<Answer>> route, ILogger log)
        {
            Answer answer;
            try
            {
                answer = await route(http.Request);
            }
            catch (Exception unexpected)
            {
                log.LogError(unexpected, "A request to the simulator failed");
                answer = new Answer(StatusCodes.Status500InternalServerError, "The simulator failed: look at its log.");
            }

            http.Response.StatusCode = answer.Status;
            await http.Response.WriteAsJsonAsync(new { simulated = true, answer.Error, answer.Mode }, Json);
        }
    }
}
