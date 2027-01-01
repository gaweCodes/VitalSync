# Patterns

This document describes the design patterns every VitalSync service applies. The system-level view
is in [Architecture](./architecture.md); the products these patterns run on are in
[Technologies](./technologies.md).

**Status:** the services exist as skeletons without domain code, so everything below describes the
intended design rather than shipped behavior.

## Domain-Driven Design

The domain layer is the heart of each service. It models the business explicitly and depends on
no infrastructure, no framework types and no third-party libraries. There are two exceptions:
Thessera supplies the building blocks of the domain model, and NodaTime supplies time zones and
calendar days independently of the operating system.

### Entity

An object with an identity that persists over time. Equality is based on identity: two entities are
equal when they are the same concrete type with the same id, regardless of their attribute values.

### Aggregate and Aggregate Root

An aggregate is a cluster of domain objects treated as one unit for data changes. Its root is the
consistency boundary and the only entry point: outside code addresses the root, never a child
directly.

An aggregate root exposes **behavior rather than setters**, so invariants cannot be bypassed, and
**raises domain events** to announce business-relevant changes. Its state is an immutable object
that the root evolves by applying events to it.

### Value Object

An immutable object defined entirely by its attributes, with structural equality. In VitalSync a
nutritional value, a quantity with a unit or a calorie amount are value objects.

### Strongly typed identifier

An aggregate identifier is a value object wrapping a primitive, not the primitive itself. A
`RecipeId` and an `IngredientId` are incompatible types even though both wrap a `Guid`, so passing
the wrong identifier is a compile-time error rather than a runtime bug.

### Domain event

A record of something business-relevant that happened, such as `RecipeCreated`. Domain events are
pure business data: no infrastructure types, no identity fields, plain value records with working
value equality. They are internal to one service and never reach the broker.

**The aggregate owns its domain events.** Only the aggregate may raise them; only the infrastructure
that dispatches them may clear them; everyone else gets a read-only view. This is enforced by the
type system rather than by convention.

```text
Aggregate raises event
        │
        ▼
Aggregate exposes events read-only
        │
        ▼
Persistence collects them on save ──► Outbox ──► Projections and integration events
        │
        ▼
Aggregate clears them, after the save succeeded
```

### Business rule versus domain validation

Two distinct concepts, deliberately not merged:

- A **business rule** is an invariant of the domain. Breaking it throws a business-rule violation.
- A **domain validation** is a constraint on input. Violating it throws a validation error.

Both are translated into a failed `Result` at the application boundary, so a caller sees a value
rather than an exception.

## CQRS

Every microservice separates write operations from read operations.

- **Commands** express intent and change state, for example *CreateRecipe* or
  *CompleteWorkoutSession*. A command returns a `Result`, or a `Result<T>` when a value is needed —
  by convention a create returns the new aggregate's typed id.
- **Queries** read state and never mutate it. A query returns a `Result<T>`.
- Each command and each query is handled by its own **dedicated handler**. Handlers are
  asynchronous and take a cancellation token.

```text
        write side                        read side
┌──────────────────────────┐    ┌──────────────────────────┐
│  Command ──► Handler     │    │  Query ──► Handler       │
│              │           │    │              │           │
│              ▼           │    │              ▼           │
│  Aggregate / Domain      │    │  Read model              │
└──────────────────────────┘    └──────────────────────────┘
```

Callers do not resolve handlers themselves; they send the command or query to a **dispatcher**,
which resolves the handler and runs the surrounding pipeline. **Pipeline behaviors** apply
cross-cutting concerns such as exception translation, logging and the unit of work, in an explicit
order.

### Result instead of exceptions

Expected failures are values, not exceptions. A `Result` is either success or one or more
**failures**, each carrying a stable machine-readable code, a human-readable message and a category
— validation, business rule, not found, or conflict. There is deliberately no "unexpected"
category: genuinely unexpected errors stay exceptions and bubble up to a thin global handler.

## Persistence

Two complementary strategies are used.

- **State-stored persistence is the default.** The aggregate's current state is persisted directly
  through an ORM.
- **Event Sourcing is selective.** The aggregate's state is derived from an append-only stream of
  domain events instead of being stored directly.

**Event Sourcing is applied only where it adds business value.** Which aggregates justify it is
still open and is decided per aggregate. Event Sourcing brings inherent history, audit and temporal
queries, at the cost of an event store, projections, event versioning and more operational surface.
Where that history has no business value, the cost buys nothing.

> **The choice is per aggregate, not per bounded context.** A bounded context may keep one aggregate
> event-sourced and its other aggregates state-stored, in the same service and the same write
> database. Every aggregate belongs to exactly one store. What stays fixed is the unit of
> consistency: **a command handler works through the repository of exactly one aggregate, so every
> command commits through exactly one store**, in one transaction. A handler that reaches for a
> second aggregate is rejected at build time by an analyzer, and the host rejects at start-up both
> such a handler and an aggregate claimed by two stores. Consistency between aggregates — inside a
> context as across contexts — is reached through domain events, never through a shared
> transaction.

Candidates worth evaluating for Event Sourcing are the workout session, which forms a natural
event stream whose history has analytical value, and nutrient intake over time, which is
append-only by nature. Largely CRUD-shaped aggregates such as the ingredient catalog are better
served by state storage, even when they live in the same context as an event-sourced one.

A domain event that has to change is never edited in place. A new version takes its place, and the
**retired** version declares its successor, so every stored occurrence is read as the current
version. The domain, the projections and the integration-event mappers only ever handle the current
version, and raising a retired event is a build error.

## The outbox and the read side

The read side of every context lives in its own read database and is kept current by an
outbox-backed publisher. The same mechanism is used for state-stored and event-sourced aggregates
alike:

1. Handling a command makes the aggregate raise **domain events**.
2. Inside the **write transaction**, those events are also written to a **transactional outbox** in
   the write database, so they are captured atomically with the state change. No transaction spans
   two databases.
3. **After the commit**, the publisher drains the outbox and dispatches each event to the
   in-context **projection handlers**, which update the read database, and — where a mapper exists
   — to the **integration-event path** on the broker.
4. An outbox entry is marked processed only once its handlers have succeeded, which makes delivery
   **at-least-once**.

### Projections and read models

A read model is a representation shaped for a specific query. Read models are domain-shaped and
owned by the service, never mixed into the write tables, and always derived: a read database can be
dropped and reconstructed.

Because the write and read databases are separate, read-model updates are necessarily post-commit
and **eventually consistent**. Latency is typically low, but correctness must never depend on the
lag being zero. Read-your-writes is handled at the BFF or in the UI, where it matters. After a
successful change the UI keeps showing the values it sent, with a confirmation, rather than reading
the read model again and possibly showing the state before the change. Where the service decides
part of the change itself, such as the instant a measurement was recorded, its answer carries that
part, so the UI shows the change in full from the answer alone. Where a read model may not
exist yet, such as the profile right after the first sign-in, the UI asks again for a few seconds
before it reports a failure.

Two obligations follow for every projection handler:

- **It must be idempotent.** At-least-once delivery means it will occasionally see the same event
  twice. Applying an event twice must not change the outcome.
- **It must be order-aware per aggregate.** Each read model records the aggregate version it last
  processed and ignores anything at or below it. Ordering across different aggregates is not
  guaranteed.

A read model is **rebuildable**, by different means depending on the strategy of the aggregate that
feeds it: an event-sourced aggregate replays its stream, while a state-stored aggregate has no
surviving history and instead derives the read model again from its current state. Either way the
rebuild writes the read model from the aggregate it gets back, so **every field of a read model must
be a function of the aggregate's state** — an event-sourced aggregate keeps in its state whatever
its read model shows, such as when a value was recorded, even where its own decisions do not need
it. A rebuild writes absolute values, never increments. A field that needs history belongs to an
event-sourced aggregate.

A rebuild is invoked explicitly, never automatically, and it publishes no integration events. It
runs **without downtime**: each read model is written into a shadow beside the live one, which keeps
serving reads, and only a complete shadow is swapped in. Projections of the rebuilt aggregate that
arrive meanwhile are held back and applied to the new read model afterwards, so it is briefly stale
but never partial. The aggregate version every read model records is the watermark that lets a
held-back projection the rebuild already contains be dropped. A rebuild that fails or is aborted
discards the shadow and leaves the live read model as it was. A context's migration worker runs the
rebuild of all its read models when it is started with the request to do so, while the service
keeps running.

The read side follows the same layering as the write side. A **query handler** lives in the
application layer and reads through a **narrow interface per read model**, shaped for the queries it
serves rather than as a generic repository. The implementation of that interface, the projection
handlers and the rebuild live in infrastructure, against the read database. A query handler can
therefore be tested without a database, like a command handler.

## Integration events

An integration event is a message published to the messaging backbone to communicate **across**
services. It is the counterpart of the domain event, which stays inside one service.

Domain events never reach the broker. Only contracts marked as integration events are published,
and a mapper at the service boundary translates a domain event into one where that is wanted.

### Event identity

Identity placement is deliberately asymmetric, and this is a decided rule rather than an
inconsistency:

- **Domain events carry no identity.** They are pure value records. Their identity and timestamp
  travel on the envelope, which is always present inside the owning service.
- **Integration events carry their identity on the event.** A foreign consumer knows about no
  envelope and needs a stable id on the contract itself.

A mapper takes both from the domain event's metadata. It must never mint a fresh identifier per
invocation — a redelivery would then arrive under a new identity, and deduplication would break.

### Consumer idempotency

Delivery is at-least-once, so a consumer must tolerate seeing the same integration event twice.
Never write a consumer that depends on being called exactly once.

Transport-level repetitions — a requeue, a crash before the acknowledgement, a broker reconnect, a
sender-side retry — are absorbed by a durable inbox that discards an envelope it has already
handled. That protection is time-boxed to a retention window of a few days, so it does not replace
an idempotent handler.

The sanctioned pattern for the business case is **shared identity**: a consumer that derives its own
aggregate from a foreign event adopts the foreign identity for it and treats an already existing
aggregate as success. Re-processing then overwrites one row instead of creating a second aggregate.

### Routing and topology

All integration events go to a single topic exchange. VitalSync defines its name once as
`VitalSyncMessaging.IntegrationEventExchangeName` in `VitalSync.ServiceDefaults`, and every host
uses that constant rather than a literal.

Each integration event has a mandatory, stable routing key of the form `<context>.<event>` in
kebab-case. The key is part of the published contract and is never derived from a namespace.

Consumers own their side of the topology: they choose their queue name and the topic patterns they
bind. Adding a subscriber never changes the publishing service.

**A service knows which context it is.** Each service is configured with one lower-case
bounded-context name, and that name is the first segment of every routing key it publishes. Three
rules follow from it:

- **Publishing under a foreign context is rejected.** The first segment names the owner of the
  contract, and consumers bind to it.
- **A context does not consume its own integration events.** A broad pattern in the owning service
  does not deliver its own events back to it.
- **A handler must be reachable.** Every integration event a service handles must be matched by at
  least one bound pattern outside its own context, otherwise the host refuses to start. This makes
  the previous rule lossless — it can never silently skip a handler.

Delivery is durable end to end: the exchange, the queues and the sending endpoint are all durable,
so an outgoing event is persisted before it is sent. Neither a broker restart nor a process crash
between commit and acknowledgement loses an integration event.

## Contracts

A service exposes two kinds of contract, and each lives in a project of its own:

- **`VitalSync.<Context>.Grpc.Contracts`** — the code-first gRPC contracts the BFF calls. Only the
  service's own Api and the BFF reference it.
- **`VitalSync.<Context>.IntegrationEvents`** — the integration events the service publishes. The
  service's own infrastructure and the infrastructure of every consuming service reference it.

Neither project references anything of the service it belongs to or another contract project, and
each references exactly one package at run time — build-time analyzers do not count: the gRPC
contracts reference `protobuf-net.Grpc` for the
code-first attributes, and the integration events reference `GaWeCodes.Thessera.Application`, used
solely for `IIntegrationEvent` and `[IntegrationEventTopic]`, which make a type an integration event
and name its topic. The gRPC contracts also reference `protobuf-net` itself, at build time only:
`protobuf-net.Grpc` does not pass its analyzers on, and they are what turn a duplicate or invalid
field number, or a gRPC method whose message is not a contract, into a build error instead of a
failure at run time. The members of both carry built-in .NET types only — never a domain type, a
Thessera type or a type of another contract project. A consumer therefore never takes on the
publisher's domain model, and the gRPC surface and the published events can evolve independently of
each other. An architecture test reads the project files of every service and checks these
reference rules, so a new service is covered the moment it exists.

**A read model, a gRPC contract and an integration event are always separate types**, even when they
look alike. Each one changes for its own reason — a new screen, a new call, a new consumer — and
sharing a type would force a change in one onto the others. The mapping between them sits at the
edge that needs it: the Api maps between gRPC contracts and the application layer, and
infrastructure maps domain events to integration events.

## Time and calendar days

Every point in time is stored as an **instant in UTC**.

A fact that belongs to a day — a measurement, a meal, a workout — also stores the **local calendar
day** it counts for, next to the instant it was recorded. The person chooses the day when recording
the fact, so a fact can be entered for an earlier day; without a choice it is today in the person's
time zone. A day in the future is rejected. The calendar day is a fact in its own right and is never
recomputed from the instant. A later change of time zone, travel or a daylight-saving switch
therefore never moves a past fact to another day, and daily and weekly figures stay as they were
when they were recorded.

Which day is today, and the local time an instant is shown in, also follow the person's time zone.
A service answers both with the data it returns, so the frontend never derives them from the
clock or the time zone of the device it runs on.

The time zone and the first day of the week are owned by [People](./domains/people.md) as
preferences, so every context uses one definition of "day" and "week".

## Erasing personal data

Personal data is erased **physically** wherever a context can reach it, and **crypto-shredded**
wherever it cannot: in messages on their way, in other contexts' copies and in backups.

- **Everything is found by person identifier.** Every context stores the personal data it holds so
  that it can be found by the person identifier alone, without a scan of foreign keys or payloads.
- **Every context erases completely.** When [People](./domains/people.md) publishes that a person
  was removed, each context deletes what it holds about that person from its write database, its
  event store and its read database. An event-sourced stream is deleted as a whole, not masked,
  so a rebuild cannot bring the data back.
- **Personal data in events, messages and aggregate state is encrypted with the person's key.**
  Fields marked as personal data are stored encrypted, with one key per person, in event streams,
  in the messages of outboxes, inboxes and dead letters, in integration events and in the columns
  of state-stored aggregates. Deleting the key makes every such copy unreadable at once, in every
  context and in every backup. Every context may mark fields in its own events and aggregate
  states; which fields it marks is decided when the context is modelled.
- **What a row is found by stays plaintext.** An encrypted column can be read back, but never
  searched, sorted, indexed or joined on, so a column that is part of a key or an index is never
  marked. Where such a column identifies a person, it holds a pseudonym instead of the identity.
  Read models, these columns and data stored outside an aggregate hold plaintext, so for them only
  physical deletion counts.
- **An erased field reads as the default of its type.** A marked field declares no fallback of its
  own, because every context deletes what it holds about the person anyway. The marked fields of a
  domain event are primitive values rather than value objects, so an event whose fields read as
  their defaults still rehydrates its aggregate without failing a validation. A state-stored
  aggregate whose key is gone still loads with its defaults, so its removal can still run.
- **One key store for the whole system.** The keys live in the database `vitalsync-keys`, which
  belongs to no context, as described in [Architecture](./architecture.md#database-topology).
  People owns the persons, so it alone creates and deletes keys, and it creates a person's key
  when it generates the person identifier. Another context is connected to it once it reads or
  writes a marked field, and then read-only: it encrypts and decrypts with a key People has
  created and never creates or deletes one. Every connected context needs the key store and, in the
  hosted system, OpenBao, which holds the master key, to be reachable to read or write a marked
  field.
- **People remembers the erasures.** Thessera's record of erased persons in the key store is the
  only list of erasures in the system; no other context keeps one. People applies these erasures
  again at every start, as described in [People](./domains/people.md#removing-a-person).
- **Backups do not bring data back.** Backups expire after a bounded retention period, and the key
  store is never restored together with the data, as described in [Hosting](./hosting.md#backups).
