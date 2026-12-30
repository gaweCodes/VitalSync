# VitalSync Development Instructions

This file is the single entry point for both Claude Code and the GitHub Copilot app, whichever
model the latter runs. Keep every assistant instruction here: do not add
`.github/copilot-instructions.md` or any other instruction file alongside it — the Copilot app reads
this file too and would load the guidance twice. The one exception is a procedure with several
steps: it becomes a skill under `.claude/skills/`, which both load only when it is needed.

## What VitalSync is

A cloud-native, distributed platform unifying **nutrition**, **fitness**, and **health analytics**
for individuals and households behind a single Blazor UI. Built as independent ASP.NET Core microservices using **DDD**, **CQRS**,
and **selective Event Sourcing**.

Technical and architectural decisions are mandatory. Business and domain details are refined
iteratively.

**Thessera is a separate product**, consumed as the `GaWeCodes.Thessera.*` packages and developed in
its own repository. Its internals are neither changed nor documented here.

## Build, test

```bash
dotnet build -v q -nologo -tl:off
dotnet test
```

Keep the build quiet as shown: errors and warnings still appear, the per-project lines do not. While
working, run only the affected test project with `dotnet test --project <path to .csproj>`; run the
whole solution once, at the end. Never read `vitalsync-contrast-rules.json` in
`src/Frontend/VitalSync.DesignSystem` as a whole — it is large; search it for the entry you need.

Solution file: `VitalSync.slnx`. The SDK is pinned in `global.json`, and Docker is required for the
container-backed tests. **No Aspire workload** — the AppHost is a `Microsoft.NET.Sdk` project that
references `Aspire.Hosting.AppHost` and `Aspire.Hosting.Dotnet`, registers every project with
`AddDotnetProject` by its path, and uses the Aspire CLI bundle, which the build resolves on its own.

`Directory.Build.props` applies solution-wide and puts the build under the strictest analysis
available, with warnings treated as errors — compiler and analyzer warnings through
`TreatWarningsAsErrors`, and warnings from MSBuild and from SDK or package targets through
`MSBuildTreatWarningsAsErrors`. A build failing on a warning is expected behavior, not a
reason to work around the rule.

Package versions are managed centrally in `Directory.Packages.props`: a `.csproj` carries
`<PackageReference Include="..." />` with no `Version`.

**Only LTS releases of .NET**, and no package or compiler that needs a newer one than the pinned
SDK; Dependabot enforces it, and the rules are in `docs/technologies.md`.

Every push to `main` is built and tested by `.github/workflows/build.yml` on the hosting server's
runner, and one that changes more than Markdown is then deployed by `.github/workflows/deploy.yml`
on the same server, whose steps run in PowerShell 7 (`pwsh`); pull requests are built and tested by
`build.yml` on GitHub's own machines — see `docs/hosting.md`.

## Repository map

```text
VitalSync/
├── src/
│   ├── Aspire/
│   ├── Bff/                        VitalSync.Bff | VitalSync.Bff.Contracts (REST types, shared with Web)
│   ├── Frontend/                   VitalSync.Web | VitalSync.DesignSystem (RCL: tokens + components)
│   ├── Services/                   People | Nutrition | Fitness | HealthAnalytics, each
│   │                               Domain | Application | Infrastructure | Api |
│   │                               Grpc.Contracts | IntegrationEvents | MigrationService
│   └── Shared/                     VitalSync.Grpc (gRPC failure mapping for the Apis and the BFF)
├── docs/                           how VitalSync works, one document per topic;
│                                   domains/ per business domain
├── tools/                          build-time checks, hosting scripts and the operations guide,
│                                   not shipped
└── tests/                          mirrors src; a service's tests under Services/<Context>/,
                                    reference rules in VitalSync.Architecture.Tests
```

## Business domains

**People** covers personal profiles, body measurements and daily activity over time, households,
explicit data sharing and cross-domain user preferences.
**Nutrition** covers ingredients, recipes, meal plans, shopping lists, consumption, nutrient intake
and dietary profiles.
**Fitness** covers exercises, workout templates, training plans, workout sessions, active energy
expenditure and training motivation.
**Health Analytics** combines data from People, Nutrition and Fitness into trends, balances and
goal tracking.

Bounded-context decomposition is iterative — see `docs/domains/`.

## Non-negotiable rules

- The Blazor frontend talks **exclusively** to the **BFF**. The BFF exposes **REST** to the frontend
  and **code-first gRPC** to the services.
- Microservices **never** call each other synchronously and
  **never** read another context's database.
- Layer separation is mandatory; dependencies point inward. A contract lives in the innermost layer
  that _consumes_ it.
- Each bounded context owns a **write + read database pair**, never shared, no cross-database FKs,
  joins or transactions. The one database every context shares is the key store `vitalsync-keys`,
  which belongs to no context; see `docs/architecture.md`.
- `AddThessera` is called **exactly once** per host.
- **VitalSync follows Thessera's way.** Where Thessera provides a building block or shows how
  something is done — in its package READMEs, its examples and its architecture decisions —
  VitalSync uses that block in that way and does not build its own. When VitalSync needs something
  Thessera does not offer, or Thessera's way does not fit, **tell a human** what is missing and why,
  before writing any workaround in VitalSync.
- A new service host follows the form of an existing `Program.cs` exactly. Two things are not visible
  there: the connection names **are** the Aspire resource names, and `AddServiceDefaults()` already
  registers the OpenTelemetry sources `Thessera`, `Npgsql`, `Wolverine` and `Marten` — do not re-add
  them.
- **No comments, anywhere, of any kind** — no line, trailing, block or XML documentation comments.
  This covers every file: C#, Razor (`@* *@` and HTML comments), CSS, JavaScript, JSON, project and
  props files, workflow YAML, PowerShell, `.editorconfig`, `.gitignore`, and code examples in
  `*.md`. There is no exception for CSS. Knowledge a comment would carry belongs in a clearer name or
  in `docs/`. Only generated code, such as EF Core migrations, and the files Spec Kit supplies under
  `.specify/` and `.claude/skills/speckit-*` are exempt; leave those as supplied. What is written with
  Spec Kit is not exempt: the constitution, specifications and bug reports hold no HTML comments, so
  give the constitution's sync impact report in the chat instead. The rule is enforced: the
  analyzer in `tools/VitalSync.Analyzers` fails the build with `VSY0001` on comments in C#, Razor,
  CSS and JavaScript, and a repository test in `tests/VitalSync.Analyzers.Tests` checks every other
  file. A file type without known comment syntax fails that test until it is added to the scanner.
- **No FluentAssertions** — xUnit built-in asserts only.
- **Every HTML and CSS change must be WCAG 2.1 AA conformant.** Colour contrast is enforced by
  `tools/VitalSync.DesignTokens.Contrast`, but AA covers more than contrast: keyboard reachability,
  visible focus, semantic landmarks and headings, `aria-*` used correctly, and never colour as the
  only carrier of meaning (state, current-page, error, etc. all need a second, non-colour cue).
- **No "ß" in German text.** The interface is German for Switzerland (`de-CH`), which writes "ss"
  instead — "schliessen", "ausserhalb".

## Documentation

`docs/` describes **architecture, patterns and technologies** — how VitalSync works, not how it is
implemented. Implementation detail belongs in the code, and anything about the platform building
blocks belongs in the Thessera repository.

Never refer to Thessera's architecture decision records — no link and no ADR number, in `docs/`, in
code, in issues or anywhere else. Describe what VitalSync relies on in its own words.

When a change affects architecture, update the affected document under `docs/`. Check the `*.md`
files your change affects — including this one, `.claude/CLAUDE.md`, whenever you find a gap or an
ambiguity in the guidance here, or a change makes something in it stale. A new assistant instruction
goes into this file or, for a procedure, into a skill, never into another new file.

## Testing

The full strategy is in `docs/testing.md`. Beyond it: add or extend tests alongside **any**
behavioral change, and make them pass.

## When contributing

1. Respect the non-negotiable rules above.
2. Add or update tests, and make sure they pass.
3. Update the documentation your change affects.
4. Match existing style; respect `.editorconfig`, `Directory.Build.props`, `Directory.Packages.props`.

## How to behave

- **Always work on `main`** — never a separate branch, and never ask which branch to use.
- **Never commit or push without asking.** Leave the changes in the working tree until a human
  agrees.
- **Never assume anything.** If you need more information, always **ask a human**.
- **Always ask in the chat, as plain prose.** Never open a dialog, prompt, or multiple-choice picker;
  do not use a question tool. Write the question and its options as normal text in your answer, then
  stop and wait.
- **Never answer with a table.** Not in chat, not in plan or notes documents you write. Use a heading
  with a short list underneath instead, and say what each item _means_ rather than only what it
  measures. Existing tables in the repository docs stay as they are.
