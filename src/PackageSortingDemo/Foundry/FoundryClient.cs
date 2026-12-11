using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace PackageSortingDemo.Foundry;

internal sealed class FoundryOptions
{
    public string Endpoint { get; set; } = "";
    public string Deployment { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public int TimeoutSeconds { get; set; } = 45;
}

internal sealed record DecisionResult(
    double VisibleDamage,
    string ProposedRoute,
    Dictionary<string, double> RouteProbabilities,
    double Urgency);

internal sealed record DecisionCall(DecisionResult? Decision, string? RawJson, double? HttpMs, string? Error);

internal sealed class FoundryClient(
    HttpClient http,
    IOptions<FoundryOptions> options)
{
    public async Task<DecisionCall> DecideAsync(string note,
                                                byte[] image,
                                                string format,
                                                CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!Uri.TryCreate(settings.Endpoint, UriKind.Absolute, out var endpoint) ||
            endpoint.Scheme != Uri.UriSchemeHttps || string.IsNullOrWhiteSpace(settings.Deployment) ||
            string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            return new(null, null, null, "Configure the Foundry endpoint, deployment, and API key on the server.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post,
            new Uri(endpoint, "/providers/microsoft/v1/systemone"));
        request.Headers.Add("api-key", settings.ApiKey);
        request.Content = new ByteArrayContent(BuildRequest(settings.Deployment, note, image, format));
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(settings.TimeoutSeconds, 1, 90)));
        var started = Stopwatch.GetTimestamp();
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            var body = await response.Content.ReadAsStringAsync(deadline.Token);
            var elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            if (!response.IsSuccessStatusCode)
            {
                var message = response.StatusCode == HttpStatusCode.TooManyRequests
                    ? "Foundry rate limited this request (HTTP 429)."
                    : $"Foundry returned HTTP {(int)response.StatusCode}.";
                return new(null, null, elapsed, message);
            }

            try
            {
                return new(ReadDecision(body), body, elapsed, null);
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException)
            {
                return new(null, body, elapsed, "Foundry returned an unusable decision response.");
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new(null, null, Stopwatch.GetElapsedTime(started).TotalMilliseconds, "The Foundry request timed out.");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            return new(null, null, Stopwatch.GetElapsedTime(started).TotalMilliseconds, "The Foundry request could not be completed.");
        }
    }

    private static byte[] BuildRequest(string deployment, string note, byte[] image, string format)
    {
        var asset = $"package.{format}";
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            model = deployment,
            state = $"Package photo: image:{asset}\nWarehouse note: {note}",
            assets = new Dictionary<string, object>
            {
                [asset] = new { type = "image", format, data_base64 = Convert.ToBase64String(image) }
            },
            questions = new
            {
                visible_damage = new
                {
                    type = "noul",
                    instructions = "Does the photo show visible physical damage to the exterior packaging? Use only the photo."
                },
                route = new
                {
                    type = "choice",
                    instructions = "What should the warehouse do with the package? Consider the photo and the warehouse note.",
                    criteria = new
                    {
                        @continue = "The package can proceed as it is.",
                        repack = "The outer packaging needs replacement and the evidence suggests the contents can proceed after repacking.",
                        inspect = "The evidence suggests the contents need inspection before the package can proceed."
                    }
                },
                urgency = new
                {
                    type = "score",
                    instructions = "How urgently does this package need attention given the photo and note?",
                    criteria = new[]
                    {
                        "Low: can wait for a later pickup.",
                        "Normal: can follow the usual queue.",
                        "High: needs attention before the next pickup.",
                        "Critical: needs immediate attention because the contents may incur further damage."
                    }
                }
            }
        });
    }

    private static DecisionResult ReadDecision(string body)
    {
        using var document = JsonDocument.Parse(body);
        var answers = document.RootElement.GetProperty("answers");
        var damage = ReadNumber(answers.GetProperty("visible_damage"), "noul", 1);
        var urgency = ReadNumber(answers.GetProperty("urgency"), "score", 3);
        var routeAnswer = answers.GetProperty("route");
        var route = routeAnswer.GetProperty("choice").GetString();
        var distribution = routeAnswer.GetProperty("probabilities");
        var probabilities = new Dictionary<string, double>
        {
            ["continue"] = ReadNumber(distribution, "continue", 1),
            ["repack"] = ReadNumber(distribution, "repack", 1),
            ["inspect"] = ReadNumber(distribution, "inspect", 1)
        };
        if (route is null || !probabilities.ContainsKey(route))
            throw new JsonException("Unexpected route.");

        return new DecisionResult(damage, route, probabilities, urgency);
    }

    private static double ReadNumber(JsonElement json, string name, double max)
    {
        if (json.GetProperty(name).TryGetDouble(out var number) && double.IsFinite(number) && number >= 0 && number <= max)
            return number;
        throw new JsonException($"Invalid value for {name}.");
    }
}
