# Architecture

VitalSync is a cloud-native, distributed application. This document describes how the system is
put together as a whole: the tiers it consists of, the rules that govern how they talk to each
other, and how the pieces are composed at runtime.

The patterns applied inside a service are described in [Patterns](./patterns.md), and the products
those patterns run on in [Technologies](./technologies.md).

## Logical tiers

VitalSync consists of four tiers:

1. **Frontend (Blazor)** — the user interface. It holds no business logic.
2. **Backend-for-Frontend (BFF)** — the single entry point for the frontend. It exposes REST
   outward and calls the microservices inward.
3. **Microservices** — one per business area. Each one is independent and owns its data.
4. **Messaging backbone** — the only channel between services, strictly asynchronous.

```text
Blazor ──REST──> BFF ──gRPC──> Microservices ──async messaging──> Microservices
```

## Communication rules

These rules are mandatory.

1. **The frontend talks to the BFF and to nothing else.** It never calls a microservice directly.
   This keeps the UI independent of the service topology and gives cross-cutting concerns such as
   authentication, aggregation and response shaping a single place to live.
2. **The BFF exposes REST to the frontend.** HTTP and JSON, consumed by the Blazor client. The
   types of that JSON live in `src/Bff/VitalSync.Bff.Contracts`, referenced by the BFF and the
   frontend alike, so a change on one side that the other does not follow breaks the build instead
   of a request. The frontend runs as Blazor Interactive Server and calls the BFF on the server,
   through a typed `HttpClient` addressed by the Aspire resource name, never from the browser.
3. **The BFF talks to the microservices via code-first gRPC.** Contracts are written in C# rather
   than in hand-authored `.proto` files, so they stay next to the code that consumes them.
4. **Microservices communicate asynchronously only.** There is no synchronous service-to-service
   call anywhere in the system. Everything goes through the messaging backbone, which is what keeps
   the services independently deployable and free of distributed call chains.

A service never reads another context's database either. Cross-context data arrives exclusively as
an [integration event](./patterns.md#integration-events).

**Failures cross the gRPC boundary in gRPC's standard error model.** A failed command or query
returns Thessera's `Result` with one or more failures. The Api turns it into an `RpcException` whose
status code follows the category of the first failure — validation becomes `InvalidArgument`, a
business rule `FailedPrecondition`, not found `NotFound`, a conflict `Aborted`, a forbidden action
`PermissionDenied` — and whose `google.rpc.Status` carries every failure as a detail of its own, in
the original order: a failure aimed at a field as a `BadRequest` field violation, any other as an
`ErrorInfo`. Each keeps its code and message, so the BFF reads back exactly the failures the service
reported and can show a message next to the field it belongs to. The mapping lives once in
`src/Shared/VitalSync.Grpc`, referenced by every Api and by the BFF, so both ends of a call always
speak the same format. It belongs to VitalSync rather than to Thessera, because Thessera stops at
`Result` and leaves the transport to the host that exposes it.

**The person is passed explicitly.** The BFF is the only tier that knows the authenticated identity.
It has [People](./domains/people.md#person-identifier) map that identity to a person identifier and
passes the person identifier in every call to a service. No service knows a "current user", and a
service never sees an identity-provider value. Until the own login of the
[Hosting roadmap](./hosting-roadmap.md) exists, an authentication scheme in the BFF signs every
request in with one identity fixed in code — issuer, subject and display name — as a placeholder for
the real login, so only that scheme changes when real login arrives and the services stay unchanged.

**The BFF signs in once, not on every request.** After authentication, a claims transformation adds
the person identifier to the request. It signs the identity in with People the first time and
remembers the person identifier per issuer and subject, with a sliding expiry of one hour, so a
person identifier nobody uses no longer stays in memory forever. If People answers that the person
no longer exists, the BFF forgets the remembered identifier, answers with not found, and signs in
again on the next request, which maps the identity to a new person. A sign-in that finds no person
or ends in a conflict is repeated exactly once, as described in
[People](./domains/people.md#person-identifier).

**The BFF answers failures as problem details.** It reads a service's failures back through
`src/Shared/VitalSync.Grpc` and answers with the HTTP status that matches the gRPC status: invalid
argument becomes 400, permission denied 403, not found 404, a conflict 409 and a broken business
rule 422; anything else is a server error. A 400 lists the failure codes per field, the field named
as in the JSON the frontend sent, so the frontend chooses the message to show. The BFF checks only
the shape of a request — a required field is present, an enum value is known — with the standard
validation of ASP.NET Core on the REST contracts, and answers a shape error the same way, with a
code of its own and the field named in camelCase; every business rule stays with the service.

## Service anatomy

Every microservice is built the same way, and dependencies point inward: the domain knows nothing
about the application layer, which knows nothing about infrastructure. A contract lives in the
innermost layer that consumes it. Each layer is a project of its own.

- **Domain** — aggregates, entities, value objects and domain events. No infrastructure, and
  no third-party types except those of Thessera and NodaTime.
- **Application** — commands, queries and their handlers, plus the pipeline around them.
- **Infrastructure** — persistence, messaging and the wiring that binds the layers to real
  products.
- **Api** — the gRPC endpoint the BFF calls, plus health endpoints.

No layer references a layer of another service, and an architecture test reads the project files of
every service and fails on any reference that points outward or across services. It is described in
[Testing](./testing.md#project-references).

Next to the layers sit two contract projects, which reference nothing of the service:

- **gRPC contracts** — the calls the BFF makes, referenced only by the Api and the BFF.
- **Integration events** — the events the service publishes, referenced by its own infrastructure
  and by the infrastructure of every consuming service.

The rules for both are in [Patterns](./patterns.md#contracts).

Alongside each service sits a **migration worker**: a short-lived host that brings the context's
databases to the current schema and then exits. The service waits for it to finish before starting.
Its first step is to create the context's two databases if they do not exist yet, so a context
brings its own databases into being wherever it runs, instead of relying on the orchestrator or on
an initialization script that runs only once. The step can run any number of times, and it waits for
the PostgreSQL server to accept connections, since a container start does not mean the server is
ready.

It then applies the context's EF Core migrations to both databases. Where the context also needs
what Thessera provisions — an event store, the storage of its messages, the key store's table and
the broker's topology — the worker is composed exactly like the service and starts as a maintenance
job: it provisions all of it and exits without consuming a message, running a scheduled job or
creating a key. Only on request does it also rebuild the context's read models, while the service
keeps serving; see [Patterns](./patterns.md#the-outbox-and-the-read-side).

The building blocks these layers rest on — the aggregate bases, the dispatcher, the unit of work,
the outbox — are not part of VitalSync. They come from the external
[Thessera](./technologies.md#thessera) packages.

## Database topology

**Each bounded context owns exactly two databases: a write database and a read database.** They are
never shared with another context.

- The **write database** holds the authoritative state.
- The **read database** holds query-optimized read models. It is derived and rebuildable, and never
  the system of record.

There are no foreign keys, joins or transactions across databases. Consistency between contexts is
achieved through integration events, not through the database.

**The key store is the one database shared by every context.** `vitalsync-keys` holds the key per
person that encrypts their personal data, as described in
[Patterns](./patterns.md#erasing-personal-data). It belongs to no context and is platform
infrastructure, like the broker. People creates and deletes the keys in it; every other context only
reads them, once it handles personal data that is encrypted.

**The keys in the key store are themselves encrypted, and the key that does it never lies beside
them.** In the hosted system the master key is a key of OpenBao's transit engine, which never leaves
OpenBao; the key store holds only what OpenBao encrypted. A copy of `vitalsync-keys` is worthless on
its own, and a context that reads or writes personal data needs OpenBao to be reachable when it
starts. Without OpenBao, People does not start and no personal data can be read or written. During
development there is no OpenBao, and the master key is a development secret on the developer's
computer.

Today all databases live on one shared PostgreSQL server. Moving a context's databases onto a
dedicated server later is a supported, non-breaking migration: a connection-string change and a data
move, touching no application code.

## Runtime composition

The system is composed and run by the .NET Aspire AppHost in `src/Aspire/VitalSync.AppHost`:

- **`messaging`** — the RabbitMQ broker, with the management plugin and a data volume. In the hosted
  system it has a health check, and every container that uses the broker starts only once it is
  healthy.
- **`postgres`** — the single relational engine, with pgAdmin and a data volume.
- **`<context>-write` and `<context>-read`** — the database pair each context owns.
- **`vitalsync-keys`** — the key store shared by every context, referenced by People's service and
  its migration worker, which during development both receive the key store's master key. The
  service also receives the secrets for the pseudonyms of authenticated identities as secret
  parameters; the worker never needs them.
- **`openbao`** — only in the hosted system: OpenBao, which holds the key store's master key. It
  publishes no port and sits on an internal network of its own that only People's service and its
  migration worker join. Each of them receives the credentials of its own OpenBao role as secret
  parameters and starts only once OpenBao is healthy.
- **`<context>-migration-service`** — the migration worker, which runs to completion before its
  service starts. People's worker also reaches the broker, whose topology it provisions.
- **`people-service`, `nutrition-service`, `fitness-service`, `health-analytics-service`** — the
  microservices, each gated on a `/health` check.
- **`backend-for-frontend`** — fans out to the four services.
- **`web-frontend`** — the Blazor client, and the only externally reachable endpoint.

Adding a bounded context means adding this same set: two databases, one migration worker, one
service. Apart from People's, the services and migration workers currently exist as skeletons
without domain code.

Every service host wires the same defaults: service defaults and telemetry, a readiness check per
database it owns, a readiness check for the broker, problem-details error handling with a thin
global exception handler, and the default health endpoints. The connection names are the Aspire
resource names.

The BFF wires the same service defaults, problem-details error handling, global exception handler
and default health endpoints. It owns no database and does not use the broker, so it has no
readiness checks of its own. Its REST endpoints are minimal APIs, and it reaches each service
through a gRPC client built from the service's contract and addressed by the service's Aspire
resource name. Only the API endpoints authenticate, so a health check never signs in and the BFF's
health does not depend on People.

Where the composed system runs and who can reach it is described in [Hosting](./hosting.md).

## Principles

- **Domain-Driven Design** in every microservice.
- **CQRS** in every microservice, separating the write side from the read side.
- **Event Sourcing where it earns its keep**, traditional persistence everywhere else.
- **Clear separation of business domains** — no domain model is shared across a context boundary.
- **Independent deployability** — no shared databases, no synchronous coupling.

The architecture is meant to be modular, extensible, maintainable, testable, loosely coupled and
cloud-native. A guiding principle of the project is that the architecture is fixed while the domain
is fluid: technical decisions are stable and mandatory, business requirements are refined
iteratively.
