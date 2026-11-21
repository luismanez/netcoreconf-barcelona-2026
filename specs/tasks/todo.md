# Implementation checklist

Follow the [build order](plan.md). Record the build and stage rehearsal outcome with the final task.

## Intake

- [x] [ING-01](../package-intake/tasks.md#ing-01) Scaffold the local demo app.
- [x] [ING-02](../package-intake/tasks.md#ing-02) Stage photos and attach warehouse notes.
- [x] [ING-03](../package-intake/tasks.md#ing-03) Load a batch from the React screen.

## Live decisions

- [x] [DEC-01](../foundry-decisions/tasks.md#dec-01) Call Microsoft-Decision-1.1 for a package.
- [x] [RUN-01](../batch-processing/tasks.md#run-01) Process a staged batch.
- [x] [RUN-02](../batch-processing/tasks.md#run-02) Send live results to the conveyor.

## Conveyor

- [x] [UI-01](../conveyor-experience/tasks.md#ui-01) Animate the live conveyor.
- [x] [UI-02](../conveyor-experience/tasks.md#ui-02) Open a package's decision details.
- [x] [UI-03](../conveyor-experience/tasks.md#ui-03) Show the effect of a different threshold.

## Scoreboard

- [x] [TEL-01](../live-telemetry/tasks.md#tel-01) Calculate the live batch figures.
- [x] [TEL-02](../live-telemetry/tasks.md#tel-02) Show the scoreboard and run log.

## Stage preparation

- [x] [DEM-01](../demo-readiness/tasks.md#dem-01) Prepare the stage photos and notes.
- [x] [DEM-02](../demo-readiness/tasks.md#dem-02) Write the runbook and rehearse the stage flow.

The Vite build and .NET Release build passed. The Chromium rehearsal covered drag and drop, a missing manifest note, a single live package, all 50 live stage photos, the detail panel and run log, and threshold replay. See the [runbook measurements](../../docs/demo-runbook.md#rehearsal-results).
