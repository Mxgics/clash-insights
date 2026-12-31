# 012 Season and league audit — 2026-12-31

Context: the October 2025 ranked rework changed trophy seasons to 28 days (anchored 2025-10-06 05:00 UTC), replaced the player and member `league` object with `leagueTier`, and added `/leaguetiers`. Legend League was later split into tiers (Legend I–III). The audit checked whether Clash Insights relied on any pre-rework assumption.

Findings:
- No code computes season boundaries or season IDs. Donation counters are shown as the API's current-season values without a reset date, so the 28-day cadence does not change any number shown.
- `Dashboard.League` already reads `leagueTier.name` first and falls back to the legacy `league.name`, for both tracked players and clan members. Tier names such as "Legend League II" pass through unchanged.
- The collector calls only `players/{tag}`, `clans/{tag}` and `clans/{tag}/currentwar`; nothing uses `/leagues` or `/leaguetiers`.
- `warLeague` is the Clan War League league and was not affected by the rework.

Change: added `LeagueTierWinsOverLegacyLeagueAndKeepsRankedTierNames`, which pins `leagueTier` precedence and legacy `league` fallback for both players and members, and a member with no league staying unavailable. Two mutation checks made it fail: swapping the precedence (`Expected: "Legend League II"`, `Actual: "Legend League"`) and dropping the member fallback (`Expected: "Champion League II"`, `Actual: null`).

Follow-up: any future season-based feature (season summaries, Clan Games windows) must derive trophy seasons from the 28-day anchor, not calendar months. Donation-counter reset timing under 28-day seasons is undocumented and must be observed, not assumed.
