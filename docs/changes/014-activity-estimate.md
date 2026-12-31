# 014 — Estimated roster activity

## Context

The API provides no last-online time. A leader can see changes between saved observations, but the previous two rosters alone give little context for a quiet week.

## Change

Summary projects 14 days of stored observations for visible clans and visible tracked players on those rosters. No migration, new collection or upstream request is needed. Each member has an activity object containing lastActiveAt, signals and status. The timestamp is the later observation of the latest changed pair. The actual change occurred between that source’s previous observation and the displayed one. Simultaneous signals are combined.

Clan signals are increases in donations, donations received, trophies or Town Hall level, a name change or any change in Builder Base trophies. Donation resets and Home Village trophy decreases alone contribute no signal. Player signals include increases in war stars, attack wins, achievement values and hero or equipment levels. Named items match by name and village. Both observations need a value.

The roster shows relative time and status. The full roster can show all members, Quiet or inactive, or Inactive only alongside search and sorting. Fresh Demo seeds illustrate all five statuses. Existing seeds are unchanged.

## Interpretation and limits

- Fewer than two observations in the current membership spell yield Unavailable. Only an observed roster that excludes the member starts a new spell on return; a snapshot without a roster is skipped.
- Under three days since a signal is Active. Without a signal, the first three days observed are Joined recently. First observation may reflect tracking starting.
- From three days to under seven since the last signal or first observation is Quiet. Seven days or more requires seven days of continuous coverage for Inactive. Gaps over twice the collection interval break continuity. Stale rosters cannot establish Quiet or Inactive.
- Short departures between polls, actions that leave counters unchanged and changes masked by resets are invisible. A signal does not prove a login. An estimate spanning a collection gap has a wider uncertainty interval.

## Verification

The initial 11 signal cases failed against an empty result, then passed. All 64 service-independent backend tests (65 after the review follow-up) and 14 Angular tests passed, as did the production build and whitespace check. The isolated PostgreSQL test now checks older roster signals, public player exclusion, tracked-player merging and fresh Demo statuses. Docker Desktop was initially unavailable; a later run against a throwaway PostgreSQL 17 container passed all 66 backend tests, 0 failed, including this database test. Host-backed Playwright checks remain unverified locally.

Review follow-up: a clan snapshot without a `memberList` is skipped instead of being read as everyone leaving, so one bad payload no longer resets every member to Joined recently; an observed empty list still ends membership. A change first seen after a collector outage is stamped at the recovery observation, so Last active and Active can overstate recency after downtime. A newly installed collector labels long-standing members Joined recently until three days of history exist.

Final-gate follow-up: the public dashboard scope now keeps player and clan allowlists separate (`Queries.PublicScope`), so a private player whose tag matches a public clan tag is excluded, together with its activity signals; previously one combined tag list was matched without kind. The PostgreSQL test scopes its collector-recovery assertions to Live rows, because the Demo seed it runs earlier is never purged, and gains a tag-collision fixture.
