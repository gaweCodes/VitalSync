# Testing

Automated tests cover the services and their integrations. This document describes what is tested
at which level and the principles behind it; the tools themselves are described in
[Technologies](./technologies.md).

**Status:** the services exist as skeletons; only the People service, the BFF and the profile and
measurements pages of the frontend have code beyond that so far. People's domain, application,
infrastructure and API
tests are real, and so are those of the BFF and the frontend. The other services have none yet. The test categories and the project layout below describe intent for them;
the sections from [Design token contrast](#design-token-contrast) onward describe tests that exist.

## Test categories

- **Unit tests** — a single class or method in isolation.
- **Domain tests** — domain rules, invariants and event-raising on aggregates, value objects and
  domain events. They need no framework mocks, because the domain has no infrastructure.
- **Application-layer tests** — command and query handlers, the dispatcher, pipeline behaviors and
  `Result` semantics.
- **Persistence tests** — mapping, persistence and the collection of domain events on save.
- **Integration tests** — several components together against real infrastructure in containers.
- **Component communication tests** — gRPC contracts and the publishing and consuming of messages.

Every project with behaviour of its own has a test project, which mirrors its place in the source
tree: the tests of a service project sit under `tests/Services/<Context>/`, named after the project
they test, those of a project shared across services under `tests/Shared/`, and those of the BFF,
the frontend and the Aspire projects directly under `tests/`. A project without
behaviour of its own has none — a contract project carries only data,
and a migration worker only calls code that is tested where it lives, and its start is tested with
the AppHost.

## Principles

- **The domain is highly testable**, because it has no infrastructure dependencies. If a domain test
  needs a mock, the domain has taken on a dependency it should not have.
- **Assert behavior, not implementation.** "Creating a recipe raises a `RecipeCreated` event" is a
  test worth having; asserting the shape of a private field is not.
- **Read-only event access is enforced and tested.** Outside layers must not be able to mutate an
  aggregate's domain events.
- **Fast feedback first.** Unit, domain, application and persistence tests run quickly and run
  always; container-backed tests are heavier and run behind them.
- **A negative assertion needs an anchor, not a deadline.** "Nothing was delivered" cannot be proven
  in a distributed system by waiting a fixed interval: too short and the test passes for the wrong
  reason, too long and it is slow, and on a loaded build agent the same code flips between the two.
  Anchor the assertion to something observable instead — a terminal state such as a message that has
  reached the dead-letter queue, or a sentinel message published afterwards whose arrival proves
  that anything sent earlier would already have arrived.
- **A race is staged, not awaited.** A test that needs two writers to collide must not produce the
  collision with sleeps or parallel tasks; the interleaving then depends on the machine, and the
  test passes for the wrong reason as often as it fails for one. Stage the conflict at a defined
  point inside the unit of work instead, so it is a certainty rather than a probability.
- **Where the compiler cannot be exhaustive, a test walks the set.** Adding an enum value does not
  break a `switch` over it, because a discard arm is always required and silently swallows anything
  added later. The same holds for any "every X has a matching Y" convention that no type constraint
  can express. Such a set is walked at run time by a test that names the offending value when it
  fails.
- **A guard test reproduces the failure it guards against.** Asserting that a service resolves to
  the type it was registered as only proves that dependency injection works. A useful guard rebuilds
  the situation the code exists to prevent, and shows that it no longer occurs.

## Design token contrast

The design system commits to WCAG 2.1 AA without exceptions, and its colors are declared once as CSS
custom properties. Contrast ratios written down by hand go stale the moment a color changes, so they
are computed instead of documented.

A rule document names the pairs that have to hold — a text color against the surface it is read on, a
form field border against the field it encloses, a chart series against the background it is drawn
over — together with the success criterion each pair answers to. The check resolves both sides
through the whole `var()` chain, separately for the light and the dark theme, and measures them. A
pair that names a token which no longer exists, or which resolves to something that is not a color,
fails just as loudly as one that is too faint: a rule that silently stops applying is worse than no
rule.

Where the system does not yet meet a rule, the shortfall is recorded as a waiver carrying the ratio
measured at the time and the reason it is still open. A waived pair does not break the build, but it
cannot drift either: if the ratio gets worse the check fails, and if the pair starts passing the
waiver is reported as stale and has to be removed. Debt stays visible and stays bounded, and the
strict mode reports every waiver as a failure for an honest picture of the true state.

Contrast alone is not the whole obligation. A chart also has to stay readable for someone who cannot
separate the hues it uses, and that property is invisible to a contrast ratio: uniformly darkening a
colour-blind-safe palette until every series clears the threshold can push two series onto the same
perceived colour, which passes the contrast rule while making the chart useless for the reader it was
chosen to serve. A second kind of rule therefore names a set of colours that have to stay tellable
apart and the smallest perceptual distance the set must keep. Each colour is run through a simulation
of protanopia, deuteranopia and tritanopia, every pair is measured in a perceptually uniform space,
and the closest pair under the worst of those conditions is what the rule is judged on. It reports
which pair collapsed and under which condition, because that is what tells you which colour to move.

The same check runs two ways. `dotnet run --project tools/VitalSync.DesignTokens.Contrast` prints a
readable report for whoever is changing a color, and the test project asserts the same result, so the
ordinary test run is the gate and no separate pipeline step is needed.

## No comments

The repository holds no comments of any kind, in any file. Two things are exempt: generated code such
as EF Core migrations, and the files Spec Kit supplies, which its next update would overwrite. A
convention that nothing checks erodes one review at a time, so this one is checked in two places.

- **The build** fails on a comment in C#, Razor, CSS or JavaScript. A Roslyn analyzer, added to
  every project, reads the C# syntax tree and the project's Razor, CSS and JavaScript files, so a
  violation shows up in the editor and in the build output with the exact file and line. Code that the
  Razor compiler generates is skipped, except for the lines it maps back to a `.razor` file, so a
  comment written in an `@code` block is still caught.
- **A repository test** checks every other file under version control: project files, JSON, workflow
  YAML, PowerShell, `.editorconfig`, `.gitignore` and the code blocks in Markdown. A file type, or a
  code block language, whose comment syntax the scanner does not know fails the test instead of
  passing silently, so a new kind of file cannot slip past the rule. The test skips Spec Kit's own
  skills, scripts, templates, extensions, integrations and workflows. What VitalSync writes with
  Spec Kit stays checked: the constitution, the specifications and the bug reports.

Both sides share one scanner per syntax, which understands strings, so a URL or a `/*` inside a
string literal is not taken for a comment.

## Project references

The layering of a service and the isolation between services are rules about which project may
reference which, and the compiler accepts any reference it is given. An architecture test therefore
reads the project file of every project under `src` and checks each reference against the rules in
[Architecture](./architecture.md#service-anatomy) and [Patterns](./patterns.md#contracts). It reads
the project files rather than the compiled assemblies, because the compiler drops a reference that
no code uses yet, and such a reference would be invisible until the first line that uses it.

A project is recognised as a layer of a service by where it sits and what it is called, so a new
service is checked the moment its folders exist. A project in a service folder that matches no
layer fails the test instead of being ignored. Each rule is also tested against a small composition
of two services, so a forbidden reference is proven to be caught rather than assumed to be.

The frontend may reference only the service defaults, the design system and the REST contracts of
the BFF, never a gRPC contract of a service, and the REST contracts reference nothing.

The domain project of a service may reference only the packages `GaWeCodes.Thessera.Domain` and
`NodaTime`, apart from packages used only at build time.

The test also requires every gRPC contract project to reference `protobuf-net` at build time, since
without it the contract analyzers silently do not run. That the analyzers do fail the build is
proven the same way: a small project kept beside the tests, set up like a real contract project and
holding a duplicate field number, an invalid one and a gRPC method whose message is not a contract,
is built by a test that expects the build to fail with exactly those three diagnostics.

## gRPC failures

The mapping between Thessera's failures and gRPC's standard error model is tested in both
directions: every failure category maps to its own status code, and a result with failures aimed at
fields and failures that are not comes back from the exception unchanged, in its original order.

## A context's API

People's API tests are component communication tests. They start the gRPC services in an
in-process host and call them through a real gRPC client built from the contract, so the
serialization of every message is part of the test. Only the dispatcher behind the services is
replaced, because what a handler decides is tested in the application layer. A call has to reach
the handler with the command or query mapped from the request, every failure category has to
arrive with its status code and its details, and an id or an enum value that cannot be mapped is
rejected as an invalid argument before anything is dispatched.

## The BFF

The BFF's tests start it in an in-process host and call its REST endpoints over HTTP, so routing,
authentication, JSON and the problem details are part of the test. Only the gRPC clients of the
services are replaced, through their contract interfaces, because what a service answers is tested
in the service. The tests cover:

- **Signing in** — the fixed identity is sent, the person identifier is remembered between
  requests, an answer without a person and a conflict are each repeated exactly once, and a person
  that no longer exists is forgotten and signed in again on the next request. A health check does
  not sign in.
- **Mapping** — a profile and the preferences are read and changed with every field mapped between
  JSON and the contract, the time zones arrive with their former names, and a request whose shape is
  wrong, such as a first day of the week that does not exist, is rejected with a code before any
  service is called. The measurement history is read with today and every entry, and a value is
  recorded and removed for the day named in the address; an address without a valid day, a missing
  value and an unknown daily activity level are rejected before any service is called.
- **Failures** — each gRPC status arrives as problem details with its HTTP status, and the failures
  of an invalid argument arrive with their codes, per field as the frontend names it, such as a time
  zone People does not know. Removing a day that has no value is answered as unprocessable.
- **The hosted path** — a profile is read and changed through the real gRPC clients against a
  service that, like a hosted one, accepts only HTTP/2 without TLS and is found through service
  discovery with plain HTTP allowed. That service is a fake answering the contracts, so the test
  needs no container.

## The frontend

The frontend's tests render a page section with bUnit and answer its calls to the BFF from a fake
HTTP handler, with a fake clock for everything that waits. A page that catches up with an answer is
waited for up to ten seconds, since a busy build machine can take longer than bUnit's one second.
Whether the frontend reaches the BFF is not tested automatically; the test of the running system
starts at the BFF. The tests of the profile's personal details and its calendar section cover:

- **Loading** — the stored values are shown, values that are not there yet are asked for again
  each second for a few seconds, and only then, or at once on any other failure, a message with a
  retry appears. The calendar section also fails when the list of time zones cannot be read.
- **Saving** — the entered values are sent as the BFF expects them, stay on screen and are
  confirmed, and an empty display name or time zone is caught before anything is sent. A time zone
  found under a former name is saved under its canonical one.
- **Failures** — a field the BFF rejects shows a fixed hint next to it, never the failure code, and
  takes focus; any other failure is reported as a failed save.
- **The device's time zone** — when the zone the device reports, also under a former name, differs
  from the one in the field, a hint offers it; taking it fills the field and moves focus there
  without saving, and replaces text that matched no zone. A zone that is not in the list, or none
  at all, shows no hint.

The tests of the measurements page cover each of weight, height and daily activity level:

- **Loading** — the page shows that it is loading, then lists each measure newest day first, or
  explains how to start when a measure has no entries. A failure to load is reported with a retry;
  a failed retry moves focus to the message, a successful one to the day field.
- **Recording** — the day starts at the today the BFF named, and the form says that a new value
  replaces the old one. A value is sent as the BFF expects it and its row appears, replacing the row
  of a day that already had one, and is confirmed. A missing
  value is caught before anything is sent; a value the BFF rejects shows a hint next to its field
  and takes focus, and any other failure is reported as a failed save.
- **Removing** — a removal asks first, then drops the row and returns focus to the list, or to the
  empty state once the last entry is gone. A day the BFF answers as having no value counts as
  removed, since the value is gone either way. A failed removal keeps the row, reports it and
  returns focus to the button that opened the question.
- **The weight chart** — it covers the chosen period ending today, with a gap on every day without
  a value, and is not shown while there is no weight.

## Aggregate conventions and persisted names

Each context's domain tests run the two checks Thessera ships for this. One verifies the storage
conventions of every aggregate and domain event, so a missing persisted name or a public constructor
fails in the test run instead of in a running host. The other compares every stream key shape, event
name and serialized field against an approved snapshot kept next to the tests. A stored event whose
field is renamed no longer finds it and silently reads the default, so a change to the snapshot is
only approved when a field was added; anything else needs a successor event under a new name.

## A context's infrastructure

People's infrastructure tests start a host composed like the service itself, against a real
PostgreSQL and a real RabbitMQ in containers. The broker is not replaced, because Thessera does not
start a host that publishes integration events without a transport. The test host applies the same
migrations as the migration worker, and runs as a development host that encrypts the key store with
a development master key; the path through OpenBao runs only in the hosted system.

- **Migrations** — the model of the write and of the read database has no change that a migration
  does not yet cover, so a forgotten migration fails the run instead of the first start.
- **Read models** — every projection fills its view from the events, a removed person leaves no row
  behind, and an event older than the version a read model holds changes nothing, so a late
  deletion does not remove a newer profile picture. A read model is rebuilt from the write side; an
  aborted rebuild leaves the live read models serving unchanged. Holding back projections while a
  rebuild runs is Thessera's and is tested there.
- **Integration events** — a change is published, and personal data crosses the broker only
  encrypted. An approved snapshot of every published contract fails the run when a field is renamed,
  like the snapshot of the stored events.
- **Erasure** — an erased person leaves no row in the write database, no readable event stream, no
  row in the read database and no key. Erasing again succeeds, a command for an erased person ends in
  the expected failure rather than an exception, and signing in again once the erasure has taken
  effect maps the identity to a new person.
- **Signing in** — a mapping whose person has no key answers that no person is mapped and is
  removed, so the next sign-in maps the identity to a new person. The test creates that mapping
  directly rather than racing an erasure that removes the same mapping at the same time.
- **The sweep** — it removes a mapping whose person has no key and keeps the others. Its daily
  schedule runs on a fake clock, so the test does not wait a day. The schedule starts when the
  sweep service is created, so the clock can be advanced right after it starts.

## Checks by hand

Some accessibility properties cannot be proven by an automated browser with emulated settings,
because the behaviour lives in the assistive technology or the operating system rather than in the
page. A new or changed component is therefore also checked by hand:

- **With a screen reader.** JAWS is the reference, because it is the screen reader that disability
  insurance in Switzerland pays for and supports. NVDA and Windows Narrator are optional and not
  checked. What a screen reader announces — and what it keeps from an earlier state of the page —
  can differ from what the DOM says, so a component counts as accessible only once it has been
  heard, not just inspected.
- **Under a Windows contrast theme,** light and dark. Forced colours replace every colour the page
  sets, so borders, focus rings, states, icons and indicators have to stay visible without them.
- **By a sighted person,** for what only shows on a real screen, such as which area scrolls when the
  content does not fit.

A finding from such a check is fixed in the component and, where the reason is not obvious from the
code, written down in the [design system](./design-system/README.md) next to the component it concerns.

## Hosted composition

The settings that apply only when the AppHost is published — restart policies, published ports,
volume names, the management port, plain HTTP — never run during development, so nothing would
notice if one of them broke. A test therefore publishes the AppHost into a temporary directory and
reads the generated Compose project back. It asserts what the hosted system promises: which ports
are published and that each is bound to the loopback address, which services restart, that no
password is written into the file, that every hosted project listens on its application and its
management port, and that a service called over gRPC accepts only HTTP/2 on its application port,
HTTP/1.1 on its management port, and receives no plain port list besides. For OpenBao it asserts
that it publishes no port, shares its internal network only with People's service and its migration
worker, runs with TLS, its seal and its audit logs as configured, and that neither of them receives a
master key, only the credentials of its own OpenBao role. The test needs neither Docker nor a running
container, so it runs with the fast tests.

What the published file cannot show is whether the composed system starts. A second test therefore
runs the AppHost as during development, in containers that keep no data: People's migration worker
has to exit successfully, and People's service has to become healthy after it. A test of the same
running system then changes the profile through the BFF's REST endpoint and reads it back, so the
whole path from the BFF over gRPC into People's write and read databases is covered. A further test
does the same with the preferences: it reads the current ones, picks another time zone from the list
the BFF serves and another first day of the week, so the reading proves the change rather than the
defaults, and reads until both are visible. A test of the measurement history records a body
weight, a height and a daily activity level on a past day through the BFF, reads each back with the
time it was recorded in, records another value on the same day and reads that, then removes the
entry and reads until it is gone. Each run picks its days and values at random, and the recording
time the history shows has to match the one the answer to recording gave. A person is
created asynchronously after the first sign-in and a profile is read from the read database, so the
tests repeat the change while the person is not found yet and the reading until the change is
visible. All of them share one running system. They need Docker and
a trusted ASP.NET development certificate, because the AppHost checks the services' health over
HTTPS. The CI workflow creates and trusts it before the tests run, and fails if it is still not
trusted.

Creating a context's databases is tested against a real PostgreSQL in a container: missing
databases are created, existing ones are left in place, and a name that needs quoting comes out
exactly as given.

The backup and restore scripts are tested against a PostgreSQL in a throwaway Compose project: the
dumps of the data and of the key store have to be uncompressed, and a backup has to pass the restore
script's check, as does an older one whose dumps are compressed. These tests need Docker and
PowerShell 7.

## Continuous integration

One workflow, `.github/workflows/build.yml`, builds and tests: on GitHub's own machines for every
pull request and on demand, and on the hosting server's runner as the first job of
`.github/workflows/deploy.yml` for every push to `main`, Markdown-only pushes included. The
deployment on the hosting server runs only once it has passed, and only for a push that changes
more than Markdown — see
[Hosting](./hosting.md#how-a-change-reaches-it). It builds in Release — which, with
warnings as errors, is also the analyzer and style gate — and then runs the tests.

Container-backed tests skip when Docker is unavailable, which keeps the suite usable locally. In CI
that would be dangerous: an agent without Docker would report success while entire test classes
never ran. An environment variable therefore turns a failed container start into a failed run
instead of a skip, and it is set in every pipeline.
