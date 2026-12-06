# Package sorting demo runbook

## Start the app

Use the .NET 10 SDK, Node.js 22.12+ or 24, npm, and an existing Microsoft Foundry deployment of **Microsoft-Decision-1.1**. From the repository root, save the Foundry settings once with .NET User Secrets. The values live in your local user profile, and the project's launch profile loads them in Development. [ASP.NET Core User Secrets](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets?view=aspnetcore-10.0)

```bash
dotnet user-secrets set --project src/PackageSortingDemo 'Foundry:Endpoint' 'https://YOUR-RESOURCE.services.ai.azure.com'
dotnet user-secrets set --project src/PackageSortingDemo 'Foundry:Deployment' 'YOUR-DEPLOYMENT-NAME'

printf 'Foundry API key: '
read -rs foundry_key
printf '\n'
dotnet user-secrets set --project src/PackageSortingDemo 'Foundry:ApiKey' "$foundry_key"
unset foundry_key
```

Build the frontend, then start the app.

```bash
npm --prefix src/PackageSortingDemo/ClientApp ci
npm --prefix src/PackageSortingDemo/ClientApp run build
dotnet run --project src/PackageSortingDemo -c Release
```

Open [the local conveyor](http://127.0.0.1:5137/). The default in-flight limit is eight, the review threshold is 65%, and the call timeout is 45 seconds. Shell overrides use `Batch__Concurrency`, `Batch__ReviewThreshold`, and `Foundry__TimeoutSeconds`.

## Show the raw request

Use `P002.jpg` and its note from the manifest. Let the audience choose a route, then show how the same HTTP request supplies one image and three questions. This Bash or Zsh example uses `curl` and `jq`. The subshell reads the saved settings for this request.

```bash
(
foundry_settings="$(dotnet user-secrets list --project src/PackageSortingDemo --json |
  sed -n '/^\/\/BEGIN$/,/^\/\/END$/{ /^\/\//d; p; }')"
endpoint="$(jq -er '."Foundry:Endpoint" // .Foundry.Endpoint' <<< "$foundry_settings")" || exit 1
deployment="$(jq -er '."Foundry:Deployment" // .Foundry.Deployment' <<< "$foundry_settings")" || exit 1
api_key="$(jq -er '."Foundry:ApiKey" // .Foundry.ApiKey' <<< "$foundry_settings")" || exit 1

base64 < assets/demo-packages/P002.jpg | tr -d '\r\n' |
  jq -Rs --arg model "$deployment" \
    --arg note "$(jq -r '.P002' src/PackageSortingDemo/Data/packages.json)" '{
    model: $model,
    state: ("Package photo: image:package.jpeg\nWarehouse note: " + $note),
    assets: {
      "package.jpeg": {type: "image", format: "jpeg", data_base64: .}
    },
    questions: {
      visible_damage: {
        type: "noul",
        instructions: "Does the photo show visible physical damage to the exterior packaging? Use only the photo."
      },
      route: {
        type: "choice",
        instructions: "What should the warehouse do with the package? Consider the photo and the warehouse note.",
        criteria: {
          continue: "The package can proceed as it is.",
          repack: "The outer packaging needs replacement and the evidence suggests the contents can proceed after repacking.",
          inspect: "The evidence suggests the contents need inspection before the package can proceed."
        }
      },
      urgency: {
        type: "score",
        instructions: "How urgently does this package need attention given the photo and note?",
        criteria: [
          "Low: can wait for a later pickup.",
          "Normal: can follow the usual queue.",
          "High: needs attention before the next pickup.",
          "Critical: needs immediate attention because the contents may incur further damage."
        ]
      }
    }
  }' |
  curl --silent --show-error --fail-with-body \
    "${endpoint%/}/providers/microsoft/v1/systemone" \
    -H 'Content-Type: application/json' \
    -H "api-key: $api_key" \
    --data-binary @-
)
```

### Change the photo in Postman on macOS

Run this from the repository root to copy the JPEG as a single line of Base64. Change the filename to switch photos.

```bash
base64 < assets/demo-packages/P002.jpg | tr -d '\r\n' | pbcopy
```

In Postman, open **Body → raw** and paste over the value of `assets["package.jpeg"].data_base64`, keeping the surrounding double quotes.

## Run the conveyor

1. Select all 50 files in [the stage photo set](../assets/demo-packages/) and drop them onto the page together. Wait for **Batch staged**, then click **Start sorting** once for the entire batch.
2. Watch the conveyor and scoreboard as results arrive. The backend keeps up to eight Foundry calls in flight by default and starts the next queued package as soon as a slot opens. The batch clock starts after upload. The throughput is the number of packages with an applied route divided by batch processing time. HTTP percentiles measure send through body receipt for valid decisions.
3. Open a sorted package to show its operator note, visible-damage probability, route probabilities, urgency score, raw response, and HTTP duration. Open **Run log** to show processing milestones. Use `P002` and `P049` for the same-photo comparison. `P050` is a second note for the same image and a candidate for the threshold demonstration.
4. Choose a package with a proposed **Repack** or **Continue** route whose probability is above zero and below 100%. Apply a threshold below its probability, then one above it. Close the drawer after applying a change to compare its positions on the conveyor. The drawer and the batch scoreboard retain the measurements from the live request.

For an optional single-package walkthrough, use `P002.jpg` as its own batch.

The stage photos were generated with ImageGen as three grids of warehouse intake photos showing sealed, dented, and opened or water-damaged cardboard cartons. The individual files are crops of those grids. The operator notes are fictional.

## Rehearsal results

The local Release build was rehearsed in Chromium against Microsoft-Decision-1.1 in Microsoft Foundry. At eight concurrent calls, the 50-photo batch classified 50 packages with zero intake or processing errors. The scoreboard read 24.2 packages/s and 258 ms p50 / 579 ms p95 HTTP latency. The initial single-package request took 960 ms.

For the same-photo comparison, `P002` proposed Inspect and scored 2.72 / 3 for urgency. `P049` proposed Continue and scored 0.93 / 3. The 65% review policy routed both to Inspect for different reasons. For the threshold demo, `P047` proposed Repack at 69.8%. Increasing the threshold from 65% to 100% sent it to Inspect for human review. Both views reported the original HTTP time of 241 ms. These are observed results for this rehearsal.

## OpenAI comparison slide

| | Microsoft-Decision-1.1 | Azure OpenAI Decisions API |
| --- | --- | --- |
| Model and native endpoint | Microsoft-Decision-1.1 via `/providers/microsoft/v1/systemone` | GPT-6 Luna via `/openai/v1/decisions` |
| Request | `state`, image `assets`, and named `noul`, `choice`, or `score` questions | `input` and an array of `predicate`, `choice`, or `score` questions |

[Microsoft-Decision-1.1 in Foundry](https://learn.microsoft.com/en-us/azure/foundry/foundry-models/how-to/use-foundry-models-microsoft-decision) · [Azure OpenAI Decisions API](https://learn.microsoft.com/en-us/azure/foundry/openai/how-to/decisions)
