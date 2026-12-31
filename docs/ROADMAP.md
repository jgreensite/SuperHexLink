# SuperHexLink — Roadmap

> **Single source of truth** for what gets built next.
> See [`BACKLOG.md`](../BACKLOG.md) for full Epic/Story detail and acceptance criteria.
> See [`TODO.md`](TODO.md) for immediate tactical work items and tech debt.

**Last updated**: 31 December 2026

## Current work on production-grade-review

| Area | Progress |
|---|---|
| CoreLogic | [PR #17](https://github.com/jgreensite/SuperHexLink/pull/17) established the required Windows .NET check on `main`. The product branch uses manual dispatch. |
| Seeded simulation | [PR #18](https://github.com/jgreensite/SuperHexLink/pull/18) merged board and dice seeding. Verify complete cross-client state under E5-F1-S1. |
| Action replay | [PR #19](https://github.com/jgreensite/SuperHexLink/pull/19) merged dice and end-turn replay. [PR #22](https://github.com/jgreensite/SuperHexLink/pull/22) merged build and trade payloads. |
| Unity | [Issue #16](https://github.com/jgreensite/SuperHexLink/issues/16) tracks licensed Editor verification. The Unity workflow runs on demand. |

## v0.5.0 — Lua and scene integration

The implementation is present. Fresh Editor verification remains open.

| Item | Commit | Follow-up |
|---|---|---|
| MoonSharp Lua integration (E8-F2-S1) | `f658068` | Verify the integration tests. |
| Five Editor test files (E9-F3-S1 through S5) | `140cfe2` | Run the suites in Unity. |
| UnityGameStateBridge (E9-F2-S1) | `53f2e6b` | Verify scene-state extraction and application. |

## v0.6.0 — Deterministic gameplay

[PR #24](https://github.com/jgreensite/SuperHexLink/pull/24) merged deterministic headless topology. [PR #26](https://github.com/jgreensite/SuperHexLink/pull/26) verified legal builds, production and bank trades from an explicit opening, including subsequent dice rolls.

1. Build topology from arbitrary axial cells while preserving rectangular replay IDs (E9-F1-S4).
2. Define zones and generate two distinct boards from configuration. Verify seeded generation, validation and serialization before implementing rules of play.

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
