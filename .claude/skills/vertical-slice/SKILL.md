---
name: vertical-slice
description: Build a feature of a bounded context (People, Nutrition, Fitness, HealthAnalytics) through all layers, one step at a time - domain, application, infrastructure, gRPC, BFF, Blazor page, end-to-end test, docs. Use when a new use case is added, an existing slice is continued, or the user asks how far a context is.
argument-hint: "<Context> [feature] [step number]"
---

# Vertical slice

Requested: $ARGUMENTS

**One step per session.** Each step is one commit of its own. Do the requested step only; without a
step number, find the first one that is missing by searching the target folders for the feature's
name, say which it is and start there. Finish with the section "End of a step".

**Read sparingly.** Open the reference files of the current step, nothing of the other steps. When
the context has a slice of its own already, take that as the reference instead of People.

A path that starts with a layer name is meant below `src/Services/People/VitalSync.People.<Layer>/`;
one that starts with `<Layer>.Tests` below `tests/Services/People/VitalSync.People.<Layer>.Tests/`.
The same paths with the new context's name are the targets.

## Without a feature: how far is the context?

Build nothing. Find out where each use case stands, answer and stop.

1. Run this with the context's name. It lists every command and query and who sends it:

```bash
context=People
base=src/Services/$context/VitalSync.$context
for file in $(git ls-files "$base.Application" | grep -E '(Command|Query)\.cs$'); do
  name=$(basename "$file" .cs)
  echo "$name: $(grep -rlw "$name" "$base.Api" "$base.Infrastructure" "$base.Application" --include=*.cs | xargs -n1 basename | grep -v "^${name%Command}Handler\|^${name%Query}Handler\|^$name" | tr '\n' ' ')"
done
```

2. Sent by a gRPC service: reachable. Check that the BFF has the endpoint, the frontend the client and
   `LocalAppHostTests.cs` the test. Sent only by a policy or the infrastructure: internal and done,
   unless the person also does it themselves, such as deleting the own profile picture.
   Sent by nobody: unfinished, the next step is 3.
3. Compare with "Use cases" in `docs/domains/<context>.md`. A use case without a command has not been
   started; name the entries under "Open questions" that block it.
4. Answer with three short lists: done, unfinished with its next step, not started. Recommend one, with
   the exact call, such as `/vertical-slice People ProfilePicture 3`.

## Before step 1

Read the feature's section in `docs/domains/<context>.md`, found by its headings. Ask what it leaves
open, all questions in one message, and settle with the user whether the aggregate is state-stored or
event-sourced. References differ accordingly: **Preferences** is state-stored, **Measurements** is
event-sourced.

If the context has no `Domain` project yet, read [first-slice.md](first-slice.md) and do that first.

## 1. Domain and application

- Aggregate, state, events, rules: `Domain/Persons/Person.cs`, `Domain/Persons/PersonState.cs`,
  `Domain/Persons/TimeZoneMustBeKnown.cs`; event-sourced: `Domain/Measurements/MeasurementHistory.cs`,
  `Domain/Measurements/MeasurementHistoryState.cs`, `Domain/Measurements/BodyWeightEvents.cs`
- Command: `Application/Persons/Commands/SetPreferences/`
- Query with its view and store interface: `Application/Persons/Queries/GetPreferences/`
- Tests: `Domain.Tests/Measurements/`, `Application.Tests/Persons/Commands/SetPreferencesHandlerTests.cs`
- New events change `Domain.Tests/EventSchema.approved.txt`. Only additions are allowed there.

## 2. Infrastructure

- Read model: `Infrastructure/Persons/ReadModels/PreferencesProjection.cs`, with `PreferencesRow.cs`,
  `PreferencesRowConfiguration.cs`, `PreferencesStore.cs` beside it, and a rebuilder such as
  `Infrastructure/Persons/ReadModels/PersonReadModelRebuilder.cs`
- Integration events, only when another context needs them: `IntegrationEvents/Persons/`,
  `Infrastructure/Persons/Messaging/TimeZoneChangedMapper.cs`; they change
  `Infrastructure.Tests/IntegrationEventSchema.approved.txt`
- Register in `Infrastructure/PeopleInfrastructureExtensions.cs` and in both contexts under
  `Infrastructure/Persistence/`
- Migrations: the command is in `docs/technologies.md`; search it for `migrations add`
- Personal data: section "Erasing personal data" in `docs/patterns.md`
- Tests: `Infrastructure.Tests/Persons/PersonProjectionTests.cs`

## 3. gRPC

- `Grpc.Contracts/PreferencesContracts.cs`, `Api/PreferencesGrpcService.cs`, one `MapGrpcService`
  line in `Api/Program.cs`
- Tests: `Api.Tests/PreferencesGrpcServiceTests.cs`, host in `Api.Tests/PeopleApiHost.cs`

## 4. BFF

- Documents, one type per file: `src/Bff/VitalSync.Bff.Contracts/PreferencesDocument.cs`
- Endpoints: `src/Bff/VitalSync.Bff/Preferences/PreferencesEndpoints.cs`
- Register the client in `src/Bff/VitalSync.Bff/BackendForFrontend.cs` and map the endpoints in
  `src/Bff/VitalSync.Bff/Program.cs`
- Tests: `tests/VitalSync.Bff.Tests/PreferencesEndpointTests.cs`, host in
  `tests/VitalSync.Bff.Tests/BffHost.cs`

## 5. Design system, only when a component is missing

List `src/Frontend/VitalSync.DesignSystem/Primitives` and `Patterns` first; reuse before adding.
Otherwise follow the section "Adding a component" in `docs/design-system/layout-and-maintenance.md`,
with `src/Frontend/VitalSync.DesignSystem/Primitives/Actions/ToggleButtonGroup.razor` as the model.

## 6. Page

- Client and its result types: `src/Frontend/VitalSync.Web/Preferences/`, registered in
  `src/Frontend/VitalSync.Web/Program.cs`
- Page and section: `src/Frontend/VitalSync.Web/Components/Pages/Profile.razor`,
  `src/Frontend/VitalSync.Web/Components/Profiles/CalendarPreferences.razor`; for a list with add and
  remove `src/Frontend/VitalSync.Web/Components/Measurements/BodyWeights.razor`
- A new page needs an entry in `src/Frontend/VitalSync.Web/Components/Layout/MainLayout.razor`
- Check without colour and mouse: labels, focus after saving, failing and removing, announcements
- Tests: `tests/VitalSync.Web.Tests/Components/Profiles/CalendarPreferencesTests.cs`

## 7. End to end and documentation

- One test through the running system in `tests/VitalSync.AppHost.Tests/LocalAppHostTests.cs`
- `docs/domains/<context>.md` and the matching sections of `docs/testing.md`; `docs/patterns.md` and
  `docs/architecture.md` only when the slice does something new
- Run the whole solution once

## End of a step

1. Run the affected test projects and `tests/VitalSync.Architecture.Tests`; make them pass.
2. Do not commit. Propose a commit message.
3. Name the next step and what it has to know that the code does not show, in at most five lines.
4. Stop. Recommend `/clear` before `/vertical-slice <Context> <feature>` for the next step.
