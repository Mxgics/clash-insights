# 013 War finaliser and attack reports

Hourly polling could miss late attacks. Active wars now bring the next poll forward to two minutes after the scheduled end when earlier than normal. The collector wakes for the earliest tracked schedule, subject to a 30-second minimum, the configured interval and persisted global throttling.

The Wars page uses the latest retained observation per clan, preparation start (falling back to end time) and opponent tag. Only warEnded confirms misses. Expired or superseded battles without that response show incomplete capture. Missing attack limits or incomplete rosters leave totals unavailable. Fresh Demo seeds include synthetic current and final examples.

Timing tests first failed for both active states, then all seven passed. The database-independent suite passed 41 tests, Angular passed 13 and the production build passed. Docker was unavailable, so PostgreSQL query and browser verification remain outstanding.

The host must be running and able to read the war. Delays, throttling or a replacement war can prevent final capture. Missing identity fields can merge observations. Existing Demo databases are not reseeded.

Review follow-up: the war summary query no longer applies its own retention cutoff, matching the player summary; the Live purge already bounds stored rows, and a long-idle Demo database keeps its seeded wars. Public dashboards for allowlisted clans now include per-member attacks used and missed. This is the same data the official API publishes for clans with a public war log, so it is intentionally exposed.
