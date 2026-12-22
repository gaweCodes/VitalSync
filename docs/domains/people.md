# People

The business domain concerned with who a person is inside VitalSync, how their body measurements
and daily activity evolve over time, which household they belong to, who may view their personal
data, and their cross-domain defaults.

**Status:** the bounded context is cut, and its domain, application and infrastructure layers exist:
the person with its preferences, the measurement history, the profile picture and the authenticated
identity, with the commands, queries and policies acting on them, their persistence, their read
models and the integration events they publish. The API, the BFF and the profile page cover the
personal details and the preferences: the display name, the date of birth and the biological sex,
the time zone and the first day of the week can be read and changed. The measurements page covers
the measurement history: weight, height and daily activity level can be recorded for a day,
corrected and removed, and the weight is shown as a chart over a chosen period.
The profile picture is not reachable from outside the service yet. Households and data sharing
follow later.

## Purpose

Nutrition, Fitness and Health Analytics all depend on facts about the person using the application
— body measurements and daily activity level for energy calculations and trends, household
membership for shared meal planning and shopping, explicit data-sharing grants for viewing another
person's data, and personal defaults that span the whole application. People owns these facts as
the single source of truth and publishes changes asynchronously via integration events so no other
service ever queries it synchronously.

People is **not an authentication service**. Login, credentials and tokens are handled by an
identity provider as outlined in the [Hosting roadmap](../hosting-roadmap.md). People maps the
authenticated identity to a person identifier of its own and owns only the domain-level
representation of the person.

Domain-specific goals (such as target weight or calorie targets), training level, injuries,
allergies, intolerances and dietary forms are deliberately **out of scope** here; they belong to the
domain that gives them meaning — health goals to [Health Analytics](./health-analytics.md), and
allergies, intolerances and dietary forms to [Nutrition](./nutrition.md).

## Use cases

- Maintain a personal profile (display name, an optional profile picture and optional baseline
  physiological attributes such as date of birth and biological sex).
- Record and correct body measurements and everyday activity level over time — initially body
  weight, height and daily activity level (such as sedentary office work versus physically demanding
  work), all tracked as histories.
- Manage household membership: invite or accept members into a shared household, remove members and
  leave a shared household.
- Grant and revoke explicit permission for other people — inside or outside the household — to view
  personal data in downstream contexts.
- Maintain user-level application defaults that do not belong to any single business domain — the
  time zone and the first day of the week. Settings that belong to a device rather than to the
  person, such as the colour theme, stay on the device.
- Remove a person, erasing their personal data in every context.

## Core concepts

### Person

The domain representation of an authenticated user. It carries a display name, an optional profile
picture and optional slow-changing physiological baseline attributes — **date of birth** and
**biological sex** — needed by downstream formulas.

- **Display name** — required, trimmed, and 1 to 100 characters long. A new person takes it from
  the login: the name the identity provider issues, or the e-mail address when it issues none. The
  person can change it afterwards, so every person has a display name from the start, which is
  what an avatar's initials are drawn from.
- **Profile picture** — optional, and only ever uploaded by the person; a picture the identity
  provider offers is not taken over. It is a square JPEG, PNG or WebP image of at most 2 MB and at
  most 4096 pixels on a side, a limit that keeps decoding it bounded. It is stored re-encoded in
  its own format, at most 512 by 512 pixels and without metadata such as location, time or device;
  a smaller image is not enlarged. 512 pixels keep the largest avatar sharp at 400 percent zoom on
  a high-density screen. It is an aggregate of its own, keyed by the person identifier, so a person
  has at most one picture and a new picture replaces the previous one. The person itself does not
  refer to it.
- **Date of birth** — any day before today. There is no minimum age. For now, the energy formulas
  used downstream are applied to adults only, so for a person under 18 every calculation that
  depends on age stays unavailable.
- **Biological sex** — female, male or diverse. The energy formulas used downstream distinguish only
  female and male, so with diverse every calculation that depends on it stays unavailable, and the
  interface says so when diverse is chosen.

All physiological attributes are optional. If they are missing, automatic calculations in
downstream contexts (such as energy expenditure estimates or baseline energy needs) simply remain
unavailable without blocking use of the application.

### Person identifier

Every person is identified by a **person identifier** that People generates. People keeps the
mapping from the authenticated identity to it, and every other context names a person by the person
identifier alone — in its own data, in every integration event and in every call it receives. The
identity provider can therefore change without touching any context but People, and no context
other than People ever sees an identity-provider value.

### Authenticated identity

The identity a person signs in with, as the identity provider issues it: its issuer together with
its subject, so that two identity providers never collide. It is an aggregate of its own, keyed by
a pseudonym of that identity and holding the person identifier it belongs to. The BFF knows only
the authenticated identity and asks People for the person identifier through it; from there on
everything uses the person identifier.

- **Keyed by a pseudonym of the identity.** People computes the key as an HMAC of the issuer and
  the subject with a secret of its own, through Thessera's keyed pseudonyms, and never stores the
  issuer or the subject. The purpose it passes is `authenticated-identity` and never changes,
  because a changed purpose gives every identity a new pseudonym. Signing in computes the same
  pseudonym again and loads the aggregate by it. Without the secret, a pseudonym can neither be
  traced back to its identity nor computed from it, so no database, event or backup of People holds
  an identity-provider value.
- **A second mapping fails.** Because the pseudonym is the key, a second mapping for the same
  identity fails when it is stored. Two concurrent first calls therefore never create two persons.
  A lookup in a read model could not guarantee that, because a read model is updated only after
  the write has committed.
- **The person is created on first use.** The first time an unknown authenticated identity arrives,
  People maps its pseudonym to a newly generated person identifier, and the person is then created
  for that identifier in a step of its own, holding that pseudonym. The mapping carries the display
  name from the login for that step, marked as personal data. For the short time in between, the
  mapping exists and the person does not yet.
- **A new person and an existing person are mapped differently.** Mapping an identity to a newly
  generated person identifier and mapping it to a person who already exists, as when changing the
  identity provider or replacing the secret, are two different events. The reaction to the first
  creates the person, the reaction to the second only adds the pseudonym to it, so a person that no
  longer exists is never created again by a late mapping.
- **The person lists its pseudonyms.** The person holds the pseudonyms of every authenticated
  identity that points to it, so that removing the person finds every one of them without a read
  model. The list is used only for removing; signing in always goes through the aggregate's key.
  Adding a pseudonym the person already lists changes nothing, and adding one to a person that no
  longer exists succeeds without effect, because the reaction that adds it may run more than once.
- **A mapping to a removed person is removed when it is read and by a sweep.** Signing in checks,
  through Thessera's key check, that the person's key still exists in the shared key store. The key
  exists from the moment the person identifier is generated until the person is erased, so this
  check is consistent right after the first sign-in, which a read model would not be. If the key is
  gone, the sign-in removes the mapping and answers that no person is mapped; the BFF then signs in
  once more, which maps the identity to a new person, as on first use. A periodic sweep goes through
  every mapping once a day and removes each one whose person's key is gone, one command per
  mapping, so a mapping nobody signs in with again does not outlive its person by more than a day.
- **A sign-in that ends in a conflict is repeated once.** Two writes to the same mapping can race:
  two first sign-ins of the same identity both create it, or a sign-in removes a mapping to an
  erased person while the reaction to the erasure removes it too. Only one of them commits, and a
  losing sign-in answers with a conflict. The BFF treats that conflict like the answer that no
  person is mapped and signs in exactly once more. The second sign-in sees the state committed by
  the write that won: it finds the mapping created a moment before, or it maps the identity to a
  new person. A losing reaction to the erasure needs nothing of its own, because it is retried and
  then finds the mapping already gone. A second conflict is not retried again; the BFF reports the
  failure.
- **The secret is kept like the master key.** It is a secret of the hosted system, as described in
  [Hosting](../hosting.md#secrets). Losing it loses every mapping: no sign-in would find its person
  again, and each would create a new, empty person.
- **Changing the identity provider** needs the new identities mapped to the existing person
  identifiers before the switch, as a migration; otherwise the first sign-in with a new identity
  creates a new, empty person. Each new mapping is an aggregate of its own, and a reaction to it
  adds its pseudonym to the person. Mapping an identity again to the person it already points to
  changes nothing; mapping it to a different person is refused, so an identity never stays with
  another person while the mapping reports success. Several authenticated identities may point to
  the same person identifier, so an old and a new identity provider can work side by side for a
  transition.
- **The secret is replaced only when it has leaked.** A new secret gives every identity a new
  pseudonym, and since the issuer and the subject are not stored, People cannot compute the new
  pseudonyms in advance. A leaked secret on its own reveals little: together with People's
  database, it only confirms whether an identity someone already knows signs in to VitalSync. On a
  leak, the new secret becomes current and the old one is kept for a transition. Every pseudonym
  carries the version of the secret that produced it in its value. A sign-in looks the identity up
  under every secret, the current one first; on a hit under an older secret whose person's key still
  exists, the new pseudonym is
  mapped to the same person and the old mapping is removed in the same transaction, as when
  changing the identity provider, and a reaction to that removal takes the old pseudonym off the
  person's list. If the key is gone, the old mapping is removed and the sign-in answers that no
  person is mapped, as under the current secret. The transition lasts 30 days. When it ends, the old secret is deleted, and every
  person that still lists only pseudonyms of the old secret, recognised by the version in their
  value, is removed as described in
  [Removing a person](#removing-a-person): a person who has not signed in by then loses the account
  and its data in every context.

### Body measurement and daily activity

Timestamped physical and lifestyle facts about a person over time. In the initial scope this covers
**body weight**, **height** and **daily activity level** (non-exercise everyday movement such as
sedentary versus physically active work), all recorded as histories rather than overwritten single
values so growth, job changes and long-term trends remain accurate across past periods. Together
they form the person's **measurement history**.

- **Body weight** — in kilograms to one decimal place, from 1 to 500 kg.
- **Height** — in whole centimetres, from 40 to 250 cm.
- **Daily activity level** — one of four levels, each standing for a range of the physical activity
  level (PAL) in the D-A-CH reference values that downstream energy formulas use: sedentary
  (1.4–1.5), mostly sedentary (1.6–1.7), mostly standing or walking (1.8–1.9) and physically
  demanding (2.0–2.4).

Each entry records the instant it was recorded and the **local calendar day** it counts for, as
described in [Patterns](../patterns.md#time-and-calendar-days): the person chooses the day, so
yesterday's weight can be entered today, and without a choice it is today in the time zone of the
person's [preferences](#preferences). Recording reads that time zone from People's own read model of
the preferences, because a command changes only the measurement history; a change of time zone
therefore applies to recording once the read model has caught up, moments later. Reading the
history answers in the same time zone: it names which day is today for the person and shows when
each entry was recorded in local time, so both match the person's own calendar and clock rather
than the server's.

- **One value per day.** Weight, height and daily activity level each hold at most one value per
  calendar day.
- **A second value corrects the first.** Recording a value for a day that already has one replaces
  it as a correction. The replaced value stays in the event-sourced history.
- **A value can be removed.** Removing the value of a day takes it back, so the value of the
  latest earlier day holds again. The removed value stays in the event-sourced history. Removing
  the value of a day that has none breaks a business rule, so a second removal of the same day is
  refused rather than silently accepted.
- **A value holds until the next one.** Each value applies from its day until a later day has a
  value of its own. The current value is the one with the latest day, not the one recorded last, so
  entering yesterday's weight never replaces today's.

Downstream contexts take only what they need from these events — for example,
[Fitness](./fitness.md) keeps the current weight together with date of birth and biological sex
locally for active energy estimates, while [Health Analytics](./health-analytics.md) retains the
full history for trends and energy balance.

### Household

A group of people who share household-scoped features — initially meal planning and shopping lists
in [Nutrition](./nutrition.md).

An invariant simplifies every downstream context: **every person belongs to exactly one household
at all times.** A person living alone implicitly has their own single-person household, which does
not need to be surfaced in the user interface. Joining a shared household moves the person out of
their single-person household; leaving a shared household places them back into a new single-person
household.

Household membership strictly concerns shared planning and shopping — it **never** grants automatic
access to another member's personal health or analytics data.

### Member

A person's membership inside a household, defining their role and standing within that household
(for example, distinguishing household administration from regular membership). Household roles
govern household management only, not personal data visibility.

### Data sharing

An explicit, revocable permission granted by one person to another person — regardless of whether
they share a household — allowing read access to personal data in downstream contexts (such as
[Health Analytics](./health-analytics.md)). Sharing with one's household may be offered as a
convenience, while always remaining an explicit opt-in choice of the data owner.

Separating data sharing from household membership keeps privacy clear by default and covers
relationships outside the household (such as family members living apart, coaches or healthcare
professionals) through one consistent mechanism.

### Preferences

User-level default settings that apply across the application rather than inside a single business
domain. Settings that belong to a device, such as the
[colour theme](../design-system/foundations.md), stay on the device and are not part of the person.
The preferences are part of the person rather than an aggregate of their own: they are created and
removed with the person and stored alongside it.

- **Time zone** — the zone in which the person's local calendar day is determined.
- **First day of the week** — where a week begins for weekly goals and overviews.

**A time zone is one of the canonical zones.** These are the zones of the time zone database's
country table, one or more per country, about 400 in all, such as `Europe/Zurich` or
`America/New_York`. Former names such as `Asia/Calcutta`, legacy names such as `US/Eastern` and
zones without a place such as `UTC` are not accepted, and a zone is kept exactly as given. Each
canonical zone carries its former names, so a device that still reports an old name finds the zone
it means. The list of zones and the calculation of the local day come from the same copy of the
database, the one NodaTime brings, so they never disagree, whatever operating system the service
runs on.

The time zone and the first day of the week are owned here so that [Nutrition](./nutrition.md),
[Fitness](./fitness.md) and [Health Analytics](./health-analytics.md) share one definition of
"day" and "week". Both have
defaults suited to Switzerland — the time zone `Europe/Zurich` and Monday as the first day of the
week — so a person who never sets them still gets consistent days and weeks.

### Removing a person

Removing a person erases their personal data **physically** in People and in every other context,
and **crypto-shreds** every copy that physical deletion cannot reach, as described in
[Patterns](../patterns.md#erasing-personal-data).

- **Everything is found by person identifier.** Every context stores the personal data it holds so
  that it can be found by the person identifier alone.
- **Every context erases completely.** People publishes that the person was removed, and each
  context deletes what it holds about that person from its write database, its event store and its
  read database. An event-sourced stream is deleted as a whole.
- **The person's key exists from the start.** People creates the person's key in the shared key
  store when it generates the person identifier, before the mapping that carries the display name
  is stored, so every context can encrypt the person's data from then on.
  Personal data in People's events, its integration events included, is marked, so it is encrypted
  with that key. The person's columns are marked like its events: the display name, the date of
  birth, the biological sex and the time zone. So is the image of the profile picture.
- **Backups do not bring data back.** Backups expire after a bounded retention period, and People
  applies its erasures again after a restore, as described in
  [Hosting](../hosting.md#backups).

Within People, the person's data spans four aggregates — the person, the measurement history,
the profile picture and the authenticated identity — and one command changes one aggregate. The
removal therefore starts with the person and fans out from there:

- **Thessera starts the erasure.** People erases a person through Thessera's erasure for personal
  data: it deletes the person's key from the shared key store, records the person identifier as
  erased, and then sends the command that removes the person. Thessera's record of erased persons
  is the only list of erasures in the system.
- **The person announces its removal.** Removing the person raises a removal event that carries
  the person identifier and the pseudonyms of its authenticated identities, and nothing else. It
  carries no marked personal data, because it is raised after the key is deleted, when personal
  data can no longer be encrypted. The pseudonyms need no encryption, because only People's secret
  links them to an identity.
- **Each further aggregate is removed by a command of its own.** A reaction to the removal event
  sends one command for the measurement history, one for the profile picture and one command per
  pseudonym, which removes that authenticated identity. It needs nothing but the event to do so.
  Each command runs in its own transaction and is retried on failure, so People is consistent
  again shortly after, not at the moment the person is removed.
- **Removing what is already gone succeeds.** Every removal command treats a missing aggregate as
  success, because it may run more than once.
- **A late write cannot bring data back.** Personal data of a removed person can no longer be
  encrypted, so writing it is refused. A profile picture uploaded after the removal is therefore
  never stored, although no reaction to the removal event is left to delete it.
- **Erasures are applied again at start.** Thessera sends the removal command again at every start
  for each person erased within the retention period, so a restore cannot bring a person back for
  longer than until the next start. A restored person raises the removal event again, so every other
  context erases its restored data again too.
- **Other contexts learn of it by person identifier.** The removal is published as an integration
  event that names the person by person identifier alone, never by authenticated identity.

A command for a further aggregate that fails for good is not sent again at start, because the
person is already gone and raises no removal event anymore. It stays in the error queue, where the
health check reports it. An authenticated identity mapped only moments before its person is removed
may not be on the person's list yet and then stays behind; this can happen only while identities
are being migrated to a new identity provider or to a new secret. Its next sign-in or the next
sweep removes it, as described in [Authenticated identity](#authenticated-identity).

## Persistence strategy

Following the per-aggregate rule in [Patterns](../patterns.md):

- **State-stored:** the person, including its preferences, the profile picture and the
  authenticated identity are CRUD-shaped, where full edit history has no clear business value. The
  profile picture is an aggregate of its own because no rule ties it to the person's other data:
  uploading or replacing it neither loads the person's other data nor conflicts with a change to
  it. Its image is a marked column, encrypted with the person's key, so an erased picture is
  unreadable in backups too. The upload event carries the image too, because the picture's read
  model is built from it; there it is marked like the column, so it is encrypted with the same key.
  The deletion event carries the person identifier alone.
- **Event-sourced:** the **measurement history** — weight, height and daily activity level over
  time, one stream per person — is append-only by nature and carries genuine analytical value,
  including retroactive corrections.
- **State-stored candidates, not yet decided:** household membership and active sharing grants.

## Integration events

People acts primarily as an upstream publisher for the other bounded contexts. Its routing keys take
the form `people.<event>`, and every event names the person by person identifier. An event carries
the values its consumers need, so none of them has to ask back, and nothing more. Its personal values
are encrypted with the person's key on their way through the broker, as described in
[Patterns](../patterns.md#erasing-personal-data).

- **Published:**
  - Profile created, carrying the person identifier alone, or changed, carrying the baseline
    physiological attributes but not the display name, which no other context needs — consumed by
    [Fitness](./fitness.md) and [Health Analytics](./health-analytics.md).
  - Body weight, height or daily activity level recorded, carrying the day, the value and when it was
    recorded, or removed, carrying the day — consumed by [Fitness](./fitness.md) (current body weight)
    and [Health Analytics](./health-analytics.md) (full time series). A correction is published as a
    recording, because a consumer only needs to learn which value now holds for that day.
  - Time zone changed, with the new time zone — consumed by [Nutrition](./nutrition.md) and
    [Fitness](./fitness.md) to determine the day of a consumption or a session.
  - First day of the week changed, with the new day — consumed by [Fitness](./fitness.md) and
    [Health Analytics](./health-analytics.md).
  - Person removed — consumed by [Nutrition](./nutrition.md), [Fitness](./fitness.md) and
    [Health Analytics](./health-analytics.md), each erasing the personal data it holds about that
    person.
- **Published candidates, not yet decided:**
  - Household created, member joined, or member left (household changed) — consumed by
    [Nutrition](./nutrition.md) to scope meal plans and shopping lists.
  - Data sharing granted, updated or revoked — consumed by
    [Health Analytics](./health-analytics.md) (and other contexts if shared later) to enforce
    read-only visibility without synchronous cross-service calls.
- **Not published:** pseudonyms, authenticated identities and the profile picture, which no other
  context needs.
- **Consumed:** none expected initially.

## Open questions

- How should **managed or dependent people** (such as children or relatives who cannot manage their
  own accounts and sharing settings) be modeled later — separate accounts with a guardian
  relationship, or managed profiles? Babies and children join VitalSync only this way.
- What happens to existing household data in [Nutrition](./nutrition.md) (such as meal plans and
  shopping lists) when a person joins another household, leaves a shared household, or when the
  last member leaves?
- Which roles and permissions exist for a household member (inviting, removing members,
  transferring ownership)?
- How does joining a household work (invitation link, code, or direct invitation)?
- How granular should data-sharing grants be (whole analytics overview versus specific areas such
  as nutrition, fitness or body metrics)?
- Which additional body measurements, if any, should join weight, height and daily activity level
  later?
- Which further cross-domain preferences belong here beyond the time zone and the first day of the
  week?
- How does exporting a person's data on request work across all contexts, as health data requires
  under data-protection law?
- Should a dedicated data-protection capability later hold the record of exports, and the record of
  erasures that Thessera keeps in the key store today?
- Who delivers notifications such as household invitations or newly granted data sharing — People
  itself, or a separate notification capability shared by all contexts?
