# SuperHexLink — Roadmap

> **Single source of truth** for what gets built next.
> See [`BACKLOG.md`](../BACKLOG.md) for full Epic/Story detail and acceptance criteria.
> See [`TODO.md`](TODO.md) for immediate tactical work items and tech debt.

**Last updated**: 1 January 2027

## Current work on production-grade-review

| Area | Progress |
|---|---|
| CoreLogic | [PR #30](https://github.com/jgreensite/SuperHexLink/pull/30) enabled automatic `CoreLogic (.NET 8)` CI on pushes and PRs targeting `production-grade-review`. [PR #33](https://github.com/jgreensite/SuperHexLink/pull/33) bumped GitHub Actions to `checkout@v7`, `setup-dotnet@v6`, and `upload-artifact@v7` ([113/113 CI](https://github.com/jgreensite/SuperHexLink/actions/runs/52952925014)). |
| Seeded simulation | [PR #18](https://github.com/jgreensite/SuperHexLink/pull/18) merged board and dice seeding. Verify complete cross-client state under E5-F1-S1. |
| Action replay | [PR #19](https://github.com/jgreensite/SuperHexLink/pull/19), [PR #22](https://github.com/jgreensite/SuperHexLink/pull/22), and [PR #26](https://github.com/jgreensite/SuperHexLink/pull/26) merged version 1–3 replay (explicit opening, builds, trades, production). Full state equality & cross-client checks remain open under E5-F1-S1 / #20. |
| Board layout | [PR #27](https://github.com/jgreensite/SuperHexLink/pull/27), [PR #28](https://github.com/jgreensite/SuperHexLink/pull/28), [PR #29](https://github.com/jgreensite/SuperHexLink/pull/29), [PR #31](https://github.com/jgreensite/SuperHexLink/pull/31), and [PR #32](https://github.com/jgreensite/SuperHexLink/pull/32) merged axial topology, `MapValidationResult` in CoreLogic, multi-zone layouts, seeded per-zone terrain/token allocation, and restricted-token adjacency validation. |
| Unity | [Issue #16](https://github.com/jgreensite/SuperHexLink/issues/16) tracks licensed Editor verification (`TASK-393`). Uses per-host pressure-based admission (see [`TESTING.md`](TESTING.md)). |

## v0.5.0 — Lua and scene integration

The implementation is present. Fresh Editor verification remains open.

| Item | Commit | Follow-up |
|---|---|---|
| MoonSharp Lua integration (E8-F2-S1) | `f658068` | Verify the integration tests. |
| Five Editor test files (E9-F3-S1 through S5) | `140cfe2` | Run the suites in Unity. |
| UnityGameStateBridge (E9-F2-S1) | `53f2e6b` | Verify scene-state extraction and application. |

## v0.6.0 — Deterministic gameplay

[PR #24](https://github.com/jgreensite/SuperHexLink/pull/24) (`E9-F1-S3`), [PR #26](https://github.com/jgreensite/SuperHexLink/pull/26) (`E5-F1-S2` v3 replay), [PR #27](https://github.com/jgreensite/SuperHexLink/pull/27) (`E9-F1-S4`), [PR #28](https://github.com/jgreensite/SuperHexLink/pull/28) (`MapValidationResult`), [PR #29](https://github.com/jgreensite/SuperHexLink/pull/29) (`BoardZone`/`BoardLayout`), [PR #31](https://github.com/jgreensite/SuperHexLink/pull/31) (`AllocateTerrain`), and [PR #32](https://github.com/jgreensite/SuperHexLink/pull/32) (`AllocateTokens`/`ValidateTokenAdjacency`) are merged on `production-grade-review`.

Next steps:
1. Build a deterministic retry/constraint layout generator + JSON serialization round-trip combining zones, terrain, tokens, and adjacency validation.
2. Verify complete cross-client board state equality (including road/building locations) under E5-F1-S1 / #20 before implementing rules of play.

## v1.0.0 — Multiplayer

Authoritative server and state synchronization (E5-F2-S1), followed by lobby and matchmaking (E5-F2-S2).

## Deferred / Future

| Item | Reason |
|------|--------|
| Object pooling (`E6-F1`) | Premature until profiling shows GC spikes |
| Frustum culling / LOD (`E6-F2`) | Premature until frame rate target is missed |
| Async save (`E3-F3-S2`) | Low priority; board is small |
| Performance regression tests (`E7-F2-S2`) | After a repeatable Unity performance baseline |
| ADR-0005: Save file versioning (`E7-F4-S5`) | After save format is stable |
| `docs/SCALING.md` (`E7-F5-S1`) | Informational; no blocker |
