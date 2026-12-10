# CasCap.App.Server.Tests

Offline .NET 11 tests for the tutorizr host, plus one separately gated live bootstrap case, using
xUnit v3 on Microsoft.Testing.Platform. The tool and scheduling tests use an in-memory store without a running
web host, Redis instance, Signal gateway or Agentizr runtime. The separate host-startup test loads
application configuration and is explicitly live and opt-in. MCP integration
tests use a temporary loopback host, per-test generated Basic credentials and an offline Redis command fixture.

## Tests

| Class | Methods | Cases | Trait |
| --- | --- | --- | --- |
| [`AppHostTests`](Tests/Integration/AppHostTests.cs) | 1 | 1 | `Hosting`, `Integration`, `Live` |
| [`VocabularyScheduleTests`](Tests/Unit/VocabularyScheduleTests.cs) | 4 | 9 | `Scheduling` |
| [`TutorMcpQueryServiceTests`](Tests/Unit/TutorMcpQueryServiceTests.cs) | 8 | 10 | `Tools` |
| [`TutorMcpToolAnnotationTests`](Tests/Unit/TutorMcpToolAnnotationTests.cs) | 2 | 2 | `Tools` |
| [`TutorClientConfigTests`](Tests/Unit/TutorClientConfigTests.cs) | 2 | 6 | `Authentication` |
| [`LearnerMcpContextTests`](Tests/Unit/LearnerMcpContextTests.cs) | 3 | 7 | `Authentication` |
| [`LearnerMcpPersistenceTests`](Tests/Integration/LearnerMcpPersistenceTests.cs) | 3 | 3 | `Integration` |
| [`TranscriptTextFlowTests`](Tests/Unit/TranscriptTextFlowTests.cs) | 5 | 11 | `Layout` |
| [`TranscriptHistoryTests`](Tests/Unit/TranscriptHistoryTests.cs) | 3 | 3 | `Transcript` |
| [`VoiceCapabilityClientTests`](Tests/Unit/VoiceCapabilityClientTests.cs) | 1 | 2 | `Routing` |
| [`AgentDiscoveryTests`](Tests/Unit/AgentDiscoveryTests.cs) | 6 | 6 | `Routing` |
| [`ToolActivityTests`](Tests/Unit/ToolActivityTests.cs) | 9 | 11 | `Diagnostics` |
| **Total** | **47** | **71** | |

These are source-declared counts, not execution results. Thirteen theories expand through 37
`InlineData` rows; the other 34 methods are facts. There are no member/class data providers.

## Traits

| Category | Covers |
| --- | --- |
| `Hosting` | Unexpected startup failures return a non-success process result |
| `Authentication` | Device scope parsing and learner-context authentication, header and key-pattern validation |
| `Diagnostics` | Bounded tool metadata, snapshot ordering, optional authentication failures and hang-up cleanup |
| `Integration` | Fresh real MCP clients, per-login Redis command isolation and authentication failure without learner access |
| `Live` | Opt-in full application bootstrap, which can contact configuration providers before cache validation |
| `Scheduling` | Leitner box promotion, reset and term normalisation |
| `Tools` | MCP tool behaviour against an in-memory store, and pinned tool hints |
| `Layout` | Lossless word, paragraph and Unicode boundaries around the copy icon and timestamp |
| `Routing` | Capability routes preserve the runtime prefix; discovery pagination and call-safe selection |
| `Transcript` | Learner visibility, bounded history and clearing hidden messages |

## Skipped Tests

One live bootstrap case is disabled unless `TUTORIZR_RUN_LIVE_BOOTSTRAP_TESTS=1`.
`AppHostTests.RunAsync_InvalidRemoteCacheReturnsFailure` loads the actual application's standard
configuration, optional User Secrets and Key Vault before validating the deliberately invalid cache
setting. The tracked Production configuration enables Key Vault; a failed provider lookup can
produce the expected process result before the cache check. This is not an offline cache-validation
test. Set the opt-in only with explicit authorization for the selected configuration and providers.
No bootstrap or provider access was performed during release preparation.

The default CI selection excludes `Category=Live`: **71 declared cases, 70 selected offline cases,
one excluded bootstrap case**. The three offline `Integration` cases remain selected.

## Running

Use a stable .NET 11 SDK. Debug builds use the adjacent-source setup in the
[host development guide](../CasCap.App.Server/README.md#development). The project reference compiles
the host. After restoring and building the Release solution, this is the native CI selection,
with a nonzero-count guard:

```powershell
dotnet test --solution .\tutorizr.Release.slnx -c Release --no-restore --no-build --filter-not-trait Category=Live --minimum-expected-tests 70
```

Do not exclude all `Category=Integration` cases: the learner-persistence fixture is offline and
uses only an owned temporary loopback host and synthetic Redis commands.
From the repository root, this explicit selection runs the 21 in-memory tool, annotation
and scheduling cases without invoking host startup:

```powershell
dotnet test --project .\src\CasCap.App.Server.Tests\CasCap.App.Server.Tests.csproj --configuration Debug --filter-class CasCap.Tests.Unit.TutorMcpQueryServiceTests CasCap.Tests.Unit.TutorMcpToolAnnotationTests CasCap.Tests.Unit.VocabularyScheduleTests --minimum-expected-tests 21
```

For synthetic login-owned MCP persistence and its directly related regressions:

```powershell
dotnet test --project .\src\CasCap.App.Server.Tests\CasCap.App.Server.Tests.csproj --configuration Debug --filter-class CasCap.Tests.Integration.LearnerMcpPersistenceTests CasCap.Tests.Unit.LearnerMcpContextTests CasCap.Tests.Unit.TutorMcpQueryServiceTests CasCap.Tests.Unit.TutorMcpToolAnnotationTests --minimum-expected-tests 22
```

For the 11 credential-free tool-activity cases:

```powershell
dotnet test --project .\src\CasCap.App.Server.Tests\CasCap.App.Server.Tests.csproj --configuration Debug --filter-class CasCap.Tests.Unit.ToolActivityTests --minimum-expected-tests 11
```

`global.json` selects Microsoft.Testing.Platform. The direct test dependencies are `xunit.v3`
`4.0.4`, `Microsoft.Testing.Extensions.CodeCoverage` `18.12.0` and `Microsoft.Identity.Client`
`4.93.0` for synthetic authentication failures.
No cloud credentials, emulator or external services are needed. The project removes copied
`appsettings.Local*.json` files from its output; the selected in-memory fixtures do not load
application configuration. `AppHostTests` is not part of this selection: it invokes `AppHost.RunAsync`
and can reach configuration providers before rejecting the invalid cache setting.

## Coverage Boundaries

[`InMemoryLearnerStore`](Tests/InMemoryLearnerStore.cs) replaces persistence and
[`ManualTimeProvider`](Tests/ManualTimeProvider.cs) advances time deterministically. Tests cover term
normalization, due dates, review promotion/reset, vocabulary updates, mistake retention/filtering,
selected invalid inputs and the seven learner-tool annotations.

The MCP integration fixture exercises actual discovery, tool invocation and structured content
across fresh client connections. It checks correction fields, separate-login profile/vocabulary/mistake
isolation, missing identity, unauthenticated requests, browser Origin rejection and disabled-role
404 responses through the actual AppHost registration and mapping helpers. Its shared Redis command fixture runs the
real `RedisLearnerStore`, but is not evidence of real Redis persistence or transaction atomicity.
No existing learner records, runtime definitions or retained conversations are accessed.
These tests do not validate real Redis transactions, concurrent writes, health endpoints, gateway
delivery, deployed runtime policy or speech providers. Live two-call verification remains separate.
The project links the platform-neutral MAUI configuration source to verify scope handling without
MAUI workloads or MSAL sign-in. It does not verify live tokens, consent or interactive authentication.
The linked application-owned activity monitor handles expected MSAL failures with content-free
status, not a successful activity snapshot. Its ending boundary cancels and disposes observation
before attempting hang-up, even when an unexpected observer failure must propagate. The fake HTTP
transport exercises the actual runtime client's hang-up after authentication recovery and asserts
one mutation attempt; uncertain hang-up failures are not automatically replayed. These tests cover
observer cleanup, fault release and caller cancellation, not native page event handling.
Linked voice sources also test capability routing with a fake HTTP handler and floating-text splits
with a deterministic measurement callback. These do not prove native font measurement, screen-reader
behavior, Android background audio, clipboard handling or deployed endpoint responses.
Native regression check for [issue #26](https://github.com/f2calv/tutorizr/issues/26): on Android,
append a first synthetic learner message and a long tutor response, then repeat after relaunch with
enlarged system fonts. Verify that the process remains alive and both messages render, scrolling
back to the first message when necessary. This exercises the detached measurement label's native
layout parameters; the platform-neutral text-flow tests cannot detect that failure.
Native server tests compile the actual host and link the listed platform-neutral client sources.
They do not replace the separate MAUI Android and Windows builds. No sign-in, client installation
or inference is part of offline validation.

## Layout

```text
Tests/
├── InMemoryLearnerStore.cs
├── ManualTimeProvider.cs
├── RedisLearnerTestData.cs
├── Integration/
│   ├── AppHostTests.cs
│   └── LearnerMcpPersistenceTests.cs
└── Unit/
    ├── AgentDiscoveryTests.cs
    ├── LearnerMcpContextTests.cs
    ├── ToolActivityTests.cs
    ├── TutorMcpQueryServiceTests.cs
    ├── TutorMcpToolAnnotationTests.cs
    ├── TranscriptTextFlowTests.cs
    ├── TranscriptHistoryTests.cs
    ├── VoiceCapabilityClientTests.cs
    └── VocabularyScheduleTests.cs
```
