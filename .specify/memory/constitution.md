# VitalSync Constitution

This constitution names the rules every specification, plan and task list is checked against. It
states each rule briefly and names its source; the source holds the details.
[CLAUDE.md](../../.claude/CLAUDE.md) remains the entry point for all instructions. "Slice skill"
means the former `vertical-slice` skill as of commit `49461af5`.

## Core Principles

### I. One Path Through the System

- The frontend MUST talk to the BFF only. The BFF MUST offer REST to the frontend and call the
  services through code-first gRPC.
  Source: [CLAUDE.md](../../.claude/CLAUDE.md#non-negotiable-rules),
  [Architecture](../../docs/architecture.md#communication-rules)
- Services MUST NOT call each other synchronously. Data MUST cross contexts only as integration
  events.
  Source: [Architecture](../../docs/architecture.md#communication-rules)
- Business rules MUST stay in the services. The frontend holds none, and the BFF checks only the
  shape of a request.
  Source: [Architecture](../../docs/architecture.md#communication-rules)
- The BFF MUST pass the person identifier in every call. A service MUST NOT know a "current user" or
  see a value of the identity provider.
  Source: [Architecture](../../docs/architecture.md#communication-rules)

Rationale: services stay independently deployable, and the interface does not depend on how they
are cut.

### II. Contexts and Layers Stay Separate

- Dependencies MUST point inward, and a contract MUST live in the innermost layer that consumes it.
  No layer references a layer of another service.
  Source: [Architecture](../../docs/architecture.md#service-anatomy), enforced by the
  [reference tests](../../docs/testing.md#project-references)
- The domain layer MUST NOT depend on infrastructure or on third-party libraries other than Thessera
  and NodaTime.
  Source: [Patterns](../../docs/patterns.md#domain-driven-design),
  [Architecture](../../docs/architecture.md#service-anatomy), packages enforced by the
  [reference tests](../../docs/testing.md#project-references)
- Each context MUST own its write and read database alone, without foreign keys, joins or
  transactions across databases. The key store is the only shared database.
  Source: [Architecture](../../docs/architecture.md#database-topology)
- Read models, gRPC contracts and integration events MUST be separate types, and the two contract
  kinds MUST carry built-in .NET types only.
  Source: [Patterns](../../docs/patterns.md#contracts)

Rationale: each part changes for its own reason and does not force a change onto another.

### III. Thessera's Way First

- Where Thessera offers a building block or shows a way, VitalSync MUST use it and MUST NOT build
  its own. If something is missing or does not fit, a human MUST be told before any workaround is
  written.
  Source: [CLAUDE.md](../../.claude/CLAUDE.md#non-negotiable-rules)
- A host built on Thessera MUST call `AddThessera` exactly once.
  Source: [CLAUDE.md](../../.claude/CLAUDE.md#non-negotiable-rules),
  [Technologies](../../docs/technologies.md#thessera)
- Thessera's internals MUST NOT be changed or documented here, and its decision records MUST NOT be
  referred to.
  Source: [CLAUDE.md](../../.claude/CLAUDE.md#documentation)

Rationale: Thessera is a product of its own, and a second solution to the same problem would drift
away from it.

### IV. Explicit Domain, Selective Event Sourcing

- Aggregates MUST expose behavior instead of setters and MUST be the only ones to raise their domain
  events.
  Source: [Patterns](../../docs/patterns.md#domain-driven-design)
- Commands and queries MUST be separate, each with a handler of its own. Expected failures MUST be
  returned as a `Result`, not thrown to the caller.
  Source: [Patterns](../../docs/patterns.md#cqrs)
- State-stored persistence is the default. Event Sourcing MUST be justified per aggregate by its
  business value, and the choice MUST be settled with the user before the aggregate is built.
  Source: [Patterns](../../docs/patterns.md#persistence), slice skill
- A command handler MUST work through the repository of exactly one aggregate.
  Source: [Patterns](../../docs/patterns.md#persistence), enforced by an analyzer and at start-up

Rationale: the model shows the business, and the cost of an event store is paid only where history
is worth it.

### V. Events and Read Models Are Reliable

- Projections and consumers MUST be idempotent. Projections MUST also respect the version order of
  each aggregate.
  Source: [Projections](../../docs/patterns.md#projections-and-read-models),
  [Consumer idempotency](../../docs/patterns.md#consumer-idempotency)
- Every field of a read model MUST be a function of the aggregate's state, so that it can be rebuilt.
  Correctness MUST NOT depend on the read side being up to date.
  Source: [Projections](../../docs/patterns.md#projections-and-read-models)
- A stored event MUST NOT be edited in place. The approved schema accepts additions only; any other
  change needs a successor event.
  Source: [Testing](../../docs/testing.md#aggregate-conventions-and-persisted-names), slice skill,
  enforced by snapshot tests
- An integration event MUST be added only when another context needs it.
  Source: slice skill

Rationale: delivery is at-least-once, and stored events outlive the code that wrote them.

### VI. Personal Data and Calendar Days

- Every context MUST be able to find the personal data it holds by person identifier and erase it
  completely. Personal data in events, messages and aggregate state MUST be encrypted with the
  person's key.
  Source: [Patterns](../../docs/patterns.md#erasing-personal-data)
- People alone MUST create and delete keys. Other contexts only read them.
  Source: [Patterns](../../docs/patterns.md#erasing-personal-data)
- Instants MUST be stored in UTC. A fact that belongs to a day MUST also store the local calendar day
  chosen for it, which is never recomputed and never lies in the future.
  Source: [Patterns](../../docs/patterns.md#time-and-calendar-days)
- Telemetry MUST stay self-hosted and MUST NOT be sent to a third-party service, because logs can
  carry personal health data.
  Source: [Hosting](../../docs/hosting.md#monitoring)

Rationale: health data has to be erasable everywhere, and a past entry must not move to another day.

### VII. Accessible for Everyone

- Every HTML and CSS change MUST conform to WCAG 2.1 AA, and color MUST NOT be the only carrier of
  meaning.
  Source: [CLAUDE.md](../../.claude/CLAUDE.md#non-negotiable-rules), contrast enforced by the
  [contrast check](../../docs/testing.md#design-token-contrast)
- A page MUST be checked without color and without a mouse: labels, focus after an action and
  announcements. A new or changed component MUST also pass the checks by hand.
  Source: slice skill, [Testing](../../docs/testing.md#checks-by-hand)
- An existing component MUST be reused before a new one is added. Component styles MUST use tokens
  instead of fixed colors, durations or sizes.
  Source: slice skill,
  [Design System](../../docs/design-system/layout-and-maintenance.md#adding-a-component)
- German text MUST use Swiss spelling, with "ss" throughout.
  Source: [CLAUDE.md](../../.claude/CLAUDE.md#non-negotiable-rules)

Rationale: accessibility is a requirement of the product and not a later improvement.

### VIII. Behavior Is Proven by Tests

- Every change of behavior MUST come with new or extended tests that pass. This also holds where a
  Spec Kit template calls tests optional.
  Source: [CLAUDE.md](../../.claude/CLAUDE.md#testing)
- Tests MUST assert behavior, not implementation. They MUST NOT rely on fixed waiting times to prove
  that nothing happened or to produce a race.
  Source: [Testing](../../docs/testing.md#principles)
- Tests MUST use xUnit's built-in assertions and MUST NOT use FluentAssertions.
  Source: [CLAUDE.md](../../.claude/CLAUDE.md#non-negotiable-rules)
- A finished slice MUST have one test through the running system.
  Source: slice skill, [Testing](../../docs/testing.md#hosted-composition)

Rationale: every push to `main` that passes and changes more than Markdown is deployed.

## Technology and Build Constraints

- Only LTS releases of .NET MUST be used, and no package or compiler that needs a newer one than the
  pinned SDK.
  Source: [Technologies](../../docs/technologies.md#net-and-the-sdk),
  [Dependabot configuration](../../.github/dependabot.yml)
- The build MUST be free of warnings, because every warning is an error.
  Source: [Directory.Build.props](../../Directory.Build.props)
- Package versions MUST be kept centrally and never in a project file.
  Source: [Directory.Packages.props](../../Directory.Packages.props)
- Files MUST NOT contain comments of any kind, including XML documentation and HTML comments in
  Markdown. Only generated code and the files Spec Kit supplies are exempt; specifications, bug
  reports and this constitution are not.
  Source: [CLAUDE.md](../../.claude/CLAUDE.md#non-negotiable-rules), enforced by
  [an analyzer and a repository test](../../docs/testing.md#no-comments)
- Secrets of the hosted system MUST NOT be committed, and the pipeline MUST NOT print anything of
  that system.
  Source: [Hosting](../../docs/hosting.md#secrets),
  [Decisions taken](../../docs/hosting.md#decisions-taken)

## Development Workflow

- What neither the sources nor the code answer MUST NOT be assumed. It MUST be put to a human, all
  questions together and as plain text in the chat.
  Source: [CLAUDE.md](../../.claude/CLAUDE.md#how-to-behave), slice skill
- Assistants MUST work on `main` and MUST NOT commit or push without a human's consent. This also
  holds where a Spec Kit template asks for commits or branches.
  Source: [CLAUDE.md](../../.claude/CLAUDE.md#how-to-behave)
- A slice MUST be built in this order: domain and application, infrastructure, gRPC, BFF, missing
  design system components, page, end-to-end test and documentation.
  Source: slice skill
- A session MUST build one of these steps only, and each step is a commit of its own. This also holds
  for `/speckit-implement`: it stops after the step, proposes a commit message and names the next
  step. The assistant commits only once a human has agreed.
  Source: slice skill
- After each step the affected test projects and the architecture tests MUST pass. The whole solution
  is run once at the end.
  Source: slice skill, [CLAUDE.md](../../.claude/CLAUDE.md#build-test)
- The documentation a change affects MUST be updated with it. `docs/` describes how VitalSync works,
  not how it is implemented.
  Source: [CLAUDE.md](../../.claude/CLAUDE.md#documentation)
- Assistants MUST NOT write tables in chat, plans or notes. Existing tables in the documentation
  stay.
  Source: [CLAUDE.md](../../.claude/CLAUDE.md#how-to-behave)
- The Release build and all tests MUST pass in CI, where missing containers fail the run instead of
  skipping tests. Only then is `main` deployed.
  Source: [build.yml](../../.github/workflows/build.yml),
  [deploy.yml](../../.github/workflows/deploy.yml)

## Governance

- **Precedence**: this constitution summarizes its sources and does not replace them. Where it
  contradicts one of them, work MUST stop at that point until a human has decided, and both places
  are then corrected.
  Source: [CLAUDE.md](../../.claude/CLAUDE.md#how-to-behave)
- **Amendments**: a change is made with `/speckit-constitution`, names a source for every rule and
  takes effect once a human has agreed to commit it. The sync impact report is given in the chat
  only.
  Source: [CLAUDE.md](../../.claude/CLAUDE.md#non-negotiable-rules),
  [speckit-constitution](../../.claude/skills/speckit-constitution/SKILL.md)
- **Versioning**: MAJOR for removing or redefining a principle incompatibly, MINOR for a new or
  materially expanded one, PATCH for clarifications.
  Source: [speckit-constitution](../../.claude/skills/speckit-constitution/SKILL.md)
- **Compliance**: every plan MUST pass the Constitution Check before research and again after design.
  `/speckit-analyze` treats a violation as critical.
  Source: [speckit-plan](../../.claude/skills/speckit-plan/SKILL.md),
  [speckit-analyze](../../.claude/skills/speckit-analyze/SKILL.md)

**Version**: 1.0.0 | **Ratified**: 2027-01-01 | **Last Amended**: 2027-01-01
