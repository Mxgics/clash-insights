# 013 War finaliser and attack reports

Hourly polling could miss late attacks. Active wars now bring the next poll forward to two minutes after the scheduled end when earlier than normal. The collector wakes for the earliest tracked schedule, subject to a 30-second minimum, the configured interval and persisted global throttling.

The Wars page uses the latest retained observation per clan, preparation start (falling back to end time) and opponent tag. Only warEnded confirms misses. Expired or superseded battles without that response show incomplete capture. Missing attack limits or incomplete rosters leave totals unavailable. Fresh Demo seeds include synthetic current and final examples.

Timing tests first failed for both active states, then the seven initial cases passed; the review follow-up added post-end retry, 30-minute cut-off and normal-slot cases. The database-independent suite passed 41 tests, Angular passed 13 and the production build passed. The review run passed all 45 backend tests on isolated PostgreSQL 17. Browser verification remains for CI.

The host must be running and able to read the war. Delays, throttling or a replacement war can prevent final capture. Missing identity fields can merge observations. Existing Demo databases are not reseeded.

Review follow-up: the war summary query no longer applies its own retention cutoff, matching the player summary; the Live purge already bounds stored rows, and a long-idle Demo database keeps its seeded wars. Public dashboards for allowlisted clans now include per-member attacks used and missed. This is the same data the official API publishes for clans with a public war log, so it is intentionally exposed.

For the first 30 minutes after the scheduled end, stale inWar and preparation responses trigger another poll in two minutes or at the normal deadline if sooner. The official API omits the attacks array when a member has made no attacks, so that member counts as zero used. A missing roster or attacksPerMember still leaves the report unavailable.

The public summary now checks player and clan allowlists separately for observations and attempts. A matching player tag cannot publish a private clan's war, and a matching clan tag cannot publish a private player.
