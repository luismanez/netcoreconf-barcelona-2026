# NetCoreConf Barcelona 2026 presentation outline

Working notes for developing Luis Mañez’s 45-minute session, **Decisions API from zero to hero: IA que decide, no que escribe**. The session introduces the API in Postman, walks through the .NET integration in PowerPoint, and closes with the live package-sorting demo. [Session abstract](../README.md#session-description) · [Session banner](../assets/session_banner.jpeg)

The main idea is that a decision model evaluates the evidence and returns a structured result. The application uses that result to choose an action or send the case for review.

## 0–17 minutes · Decision models and the System One contract

Base the opening slides on the [Microsoft Learn guide to Microsoft-Decision-1.1](https://learn.microsoft.com/en-us/azure/foundry/foundry-models/how-to/use-foundry-models-microsoft-decision).

| Slide | Title | Content |
| --- | --- | --- |
| 1 | Decisions API from zero to hero | Use the official session title, speaker name, and event branding. |
| 2 | What is a decision model? | Define System One in everyday language and show how an application uses the result. Use examples from agent tool selection, answer evaluation, and incident prioritization. See the opening notes below. |
| 3 | System One and generative LLMs | Continue the agent example. The decision model chooses the next action. The generative LLM drafts an answer using the data returned by the tool. A generative LLM can also produce JSON that follows a schema. System One exposes bounded questions and numerical judgments through its API. [Structured Outputs](https://learn.microsoft.com/en-us/azure/foundry/openai/how-to/structured-outputs) |
| 4 | Anatomy of a request | `model` is the Foundry deployment name. `state` carries shared evidence as text or JSON and can reference an image supplied in `assets`. `questions` holds named questions with `type`, `instructions`, and type-specific `criteria`. `answers` uses the same question names, and the response includes token `usage`. |
| 5 | `noul` · Does the condition hold? | Ask whether a ticket describes a complete outage. The result is a probability from 0 to 1. Optional `true` and `false` criteria can clarify borderline cases. |
| 6 | `choice` · Which option fits? | Route a ticket to Billing, Support, or Engineering. The result contains one selected option and a probability for each option. Use a separate `noul` per label when multiple labels can apply independently. |
| 7 | `score` · Where does it sit on the scale? | Define incident severity from lowest to highest. Four levels give a 0–3 scale. The score is a probability-weighted average of the level indexes, so a value such as 2.7 is possible. |
| 8 | Probability, calibration, and thresholds | Explain calibration using a group of decisions assigned roughly 80% probability. A calibrated model should be right about eight times out of ten across that group. The application defines the threshold for acting or escalating and validates it on its own labeled examples. |

### Slide 2 opening notes

Open with a 60–90 second explanation. Put the definition above three short examples. Keep the ticket as a concrete example for the question types and Postman.

**A decision model evaluates a context and returns a structured result your application can act on.**

| Example | What the application can do |
| --- | --- |
| Choose the next tool or action for an agent | Search documentation, query a database, or ask for clarification |
| Check whether sources support an answer | Publish it or send it for review |
| Score the severity of an incident | Prioritize it in a queue |

The presenter shared [this short video](https://www.youtube.com/watch?v=ViFWbYJWtbs) as a reference for the spoken introduction. The video and captions could not be retrieved during planning.

## 17–26 minutes · Jev, benchmarks, and pricing

| Slide | Title | Content |
| --- | --- | --- |
| 9 | Microsoft-Decision-1.1 and Jev 1.14 | Both take text and images and share `noul`, `choice`, and `score`. Jev 1.14 also offers `box` to locate a region in an image. [TypeSafe model reference](https://docs.typesafe.ai/models) |
| 10 | What the benchmarks measure | Artificial Analysis Decision Index v2.1 reports **68 points and 123 ms per task** for Microsoft-Decision-1.1 and **66 points and 92 ms per task** for Jev 1.14. Present the index score and time per task as separate measures. As an applied example, Microsoft reports that its Copilot router matched its reference LLM’s accuracy while running 2.2 times as fast at roughly 23% of the cost. [Microsoft model results](https://artificialanalysis.ai/decision-models/microsoft-decision-1-1) · [Jev results](https://artificialanalysis.ai/decision-models/jev-1-14) · [Microsoft launch article](https://commandline.microsoft.com/microsoft-decision-model-ga/) |
| 11 | What does a million requests cost? | Foundry pricing in USD per million input tokens is **$0.042 Global Standard**, **$0.046 US Data Zone**, and **$0.050 EU or APAC Data Zone**. TypeSafe lists **$0.042** for Jev 1.14. Both include output tokens. At an assumed 1,000 input tokens per request, one million Foundry requests cost $42 on Global Standard or $50 on EU Data Zone. [Microsoft pricing](https://commandline.microsoft.com/microsoft-decision-model-ga/#pricing) · [TypeSafe pricing](https://docs.typesafe.ai/models) |

## 26–35 minutes · Postman walkthrough

**Slide 12 · From one question to a multimodal request**

Use the Foundry endpoint `POST /providers/microsoft/v1/systemone` in Postman. Prepare the collection with four requests in this order.

1. **`noul`** for the probability that a support ticket describes an outage.
2. **`choice`** for the team that should handle the same ticket. Read the selected option and the full distribution.
3. **`score`** for the severity of the same ticket on an ordered scale.
4. **Photo and operator note** for `P002`. Put the image in `assets` and ask about visible damage, route, and urgency in one request. Show `answers`, token `usage`, and the request time displayed by Postman. Use this parcel to introduce the conveyor demo.

[Foundry HTTP contract](https://learn.microsoft.com/en-us/azure/foundry/foundry-models/how-to/use-foundry-models-microsoft-decision#call-the-decision-api) · [Example payload in the runbook](demo-runbook.md#show-the-raw-request) · [P002 photo](../assets/demo-packages/P002.jpg) · [Operator notes](../src/PackageSortingDemo/Data/packages.json)

## 35–45 minutes · .NET walkthrough, live demo, and close

### Code walkthrough

Use each numbered section as a slide topic. The excerpts focus on one package before showing how the browser receives updates for the whole batch. Comments mark omitted code where it matters.

#### 1. Build the multimodal request

`state` combines the warehouse note with a reference to the Base64 photo in `assets`. One request asks for the probability of visible damage (`noul`), a route (`choice`), and an urgency rating (`score`). [FoundryClient.cs, `BuildRequest`](../src/PackageSortingDemo/Foundry/FoundryClient.cs#L78)

```csharp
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
        visible_damage = new { type = "noul" /* instructions omitted */ },
        route = new { type = "choice" /* instructions and criteria omitted */ },
        urgency = new { type = "score" /* instructions and criteria omitted */ }
    }
});
```

#### 2. Call Foundry and measure latency

`HttpClient` sends the JSON to the System One endpoint. The stopwatch runs from just before the POST until the response body has been read. [FoundryClient.cs, `DecideAsync`](../src/PackageSortingDemo/Foundry/FoundryClient.cs#L37)

```csharp
using var request = new HttpRequestMessage(HttpMethod.Post,
    new Uri(endpoint, "/providers/microsoft/v1/systemone"));
request.Headers.Add("api-key", settings.ApiKey);
request.Content = new ByteArrayContent(BuildRequest(settings.Deployment, note, image, format));
request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

// Deadline setup and exception handling omitted.
var started = Stopwatch.GetTimestamp();
using var response = await http.SendAsync(
    request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
var body = await response.Content.ReadAsStringAsync(deadline.Token);
var elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
```

#### 3. Read the typed decision

The keys in `answers` match the question names. The parser reads the damage probability on a 0–1 scale, the urgency score on a 0–3 scale, and the selected route with the probabilities for all three options. It validates them before creating a `DecisionResult`. [FoundryClient.cs, `ReadDecision`](../src/PackageSortingDemo/Foundry/FoundryClient.cs#L123)

```csharp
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
```

#### 4. Apply the review threshold

The application compares the probability of the proposed route with its configured threshold. If the probability falls below the threshold, the package goes to `inspect` and the UI flags it for human review. Otherwise, the proposed route stands. [BatchStore.cs, `ApplyThreshold`](../src/PackageSortingDemo/Batches/BatchStore.cs#L30)

```csharp
public void ApplyThreshold(double threshold)
{
    var decision = Call!.Decision!;
    Threshold = threshold;
    HumanReview = decision.RouteProbabilities[decision.ProposedRoute] < threshold;
    Route = HumanReview ? "inspect" : decision.ProposedRoute;
}
```

#### 5. Update the conveyor as decisions arrive

ASP.NET Core sends batch events through Server-Sent Events. Each Foundry call returns a complete decision for one package. The browser receives a separate stream of application events and updates the package and scoreboard as results arrive. [BatchEndpoints.cs, `Stream` and `ReadEvents`](../src/PackageSortingDemo/Batches/BatchEndpoints.cs#L67) · [App.tsx, `EventSource` handler](../src/PackageSortingDemo/ClientApp/src/App.tsx#L67)

```csharp
// Stream endpoint
return TypedResults.ServerSentEvents(ReadEvents(batch, cancellationToken));

// Inside ReadEvents
await foreach (var message in batch.Events.Reader.ReadAllAsync(cancellationToken))
    yield return new(message);
```

```tsx
const events = new EventSource(`/api/batches/${batchId}/events`)

events.onmessage = async message => {
  const event = JSON.parse(message.data) as BatchEvent
  // Connection and completion handling omitted.
  if (event.item && event.kind === 'item') updateItem(event.item)
  if (event.metrics) setMetrics(event.metrics)
}
```

### Live run

After the code slides, start the app from the terminal and open the conveyor in the browser. [Demo runbook](demo-runbook.md#start-the-app)

1. Launch the 50-photo batch and watch the results arrive. The ASP.NET Core backend makes one Foundry call per package with up to eight in flight by default. React receives updates via Server-Sent Events.
2. Open a package to show the photo, operator note, raw Foundry response, proposed route, applied route, and HTTP timing.
3. Compare `P002` and `P049`. They use the same photo with different operator notes. During rehearsal the model proposed **Inspect** for `P002` and **Continue** for `P049`. Both went to **Inspect** under the 65% policy, `P002` as the model’s route and `P049` for human review.
4. End by raising the review threshold on a package with a borderline **Repack** or **Continue** result. In rehearsal, `P047` proposed **Repack** at 69.8%. Raising the threshold from 65% to 100% moved it to **Inspect** for human review using the stored answer and the original HTTP measurement. Pick a suitable package based on the live results.

The recorded rehearsal classified 50 of 50 packages without errors at 24.2 packages/s, with HTTP latency of 258 ms p50 and 579 ms p95. Use the live scoreboard for the numbers on stage. [Demo runbook](demo-runbook.md#run-the-conveyor) · [Rehearsal results](demo-runbook.md#rehearsal-results) · [Demo specification](../specs/global.md)
