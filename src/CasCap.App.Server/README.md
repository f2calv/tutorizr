# CasCap.App.Server

The .NET 11 ASP.NET Core host for tutorizr, a language-agnostic language-learning app powered by
realtime AI models through the [Agentizr agent runtime](https://github.com/f2calv/agentizr).
It runs Signal admin/debug communications, learner-progress MCP tools, or both, against external
Redis and Agentizr services. The tutor's language and teaching behaviour come from its Agentizr
agent definition; the separate voice client provides realtime spoken lessons.

## Start Here

The [root local-run example](../../README.md#run-the-learner-tools-locally) starts MCP-only mode
with Redis and without Key Vault or Signal. For full chat, set
`CasCap:FeatureConfig:EnabledFeatures` to `Comms,Mcp` and supply:

- A Signal gateway's REST/gRPC addresses, subscriber name and exact chat/monitor group names.
- An accessible Agentizr runtime with the selected agent definition, session and execution identity.
  The Comms pipeline calls it through [`IAgentRuntimeClient`](https://github.com/f2calv/agentizr/blob/1.8.1/src/CasCap.AgentRuntime.Client/Abstractions/IAgentRuntimeClient.cs).
- A runtime MCP connection to this host, with matching Basic credentials. Learner tools additionally
  require the login-owned context described in the [authentication guide](../../docs/authentication.md#runtime-to-tutor-host).

Use TLS outside loopback: this host registers Basic authentication but does not configure HTTPS
redirection or TLS termination itself. Signal is an admin/debug channel, not a learner identity.
Learner state belongs to the authenticated voice login; machine-only Signal runs cannot access it.

## Public Surface

| Contract | Responsibility |
| --- | --- |
| [`AppHost`](AppHost.cs) | Configuration, Redis, feature registration, endpoints and application lifetime |
| [`TutorMcpQueryService`](Services/TutorMcpQueryService.cs) | Seven learner tools with structured results |
| [`ILearnerStore`](Abstractions/ILearnerStore.cs) | Learner persistence abstraction |
| [`RedisLearnerStore`](Services/RedisLearnerStore.cs) | Redis hashes and sorted sets for levels, vocabulary and mistakes |
| [`LearnerMcpContext`](Services/LearnerMcpContext.cs) | Resolves the authenticated runtime's opaque login identity; rejects missing or malformed ownership |
| [`VocabularySchedule`](Services/VocabularySchedule.cs) | Term normalization and Leitner review scheduling |
| [`LearnerProfile`](Models/LearnerProfile.cs), [`VocabularyItem`](Models/VocabularyItem.cs), [`MistakeEntry`](Models/MistakeEntry.cs) | Tool result records |
| [`CefrLevel`](Models/CefrLevel.cs), [`MistakeCategory`](Models/MistakeCategory.cs) | Accepted level and mistake classifications |

## MCP Contract

[Feature composition](AppHost.Features.cs) registers the selected Comms role, followed by
[MCP composition](AppHost.Mcp.cs). `AddBackgroundFeatures` then adds the supervisor and the existing
metadata worker. The MCP partial owns both registration and authorized, Origin-guarded mapping;
[endpoint composition](AppHost.Endpoints.cs) keeps middleware order visible and delegates the mapping.
MCP-only mode omits Comms and messaging tools but retains the learner services.

The learner tools model language learning: CEFR levels, spaced-repetition vocabulary and categorised
mistakes. They are not tied to a particular language; the German tutor is the first example definition
using them. The CEFR target level is configurable.

The configurable MCP path defaults to `/mcp`. It uses stateless Streamable HTTP, requires Basic
authentication and rejects requests carrying an `Origin` header with 403. Only explicitly registered
tool types are exposed; there is no assembly-wide tool scan. Discovery does not read learner records.
Every learner invocation requires `X-AgentRuntime-Caller-Id`, asserted by the authenticated runtime,
not supplied as a tool argument. Basic credential holders are trusted to assert that identity;
the header alone does not authenticate a caller.

| Tool | Write semantics | Result |
| --- | --- | --- |
| `get_learner_profile` | Read-only | Target/estimated level, vocabulary/due counts and retained mistake count |
| `set_learner_level` | Idempotent write | Updated learner profile |
| `add_vocabulary` | Idempotent write | New or updated term; existing review progress is preserved |
| `get_due_vocabulary` | Read-only | Due terms, oldest due first |
| `record_vocabulary_review` | Non-idempotent write | Updated schedule; call once per answer |
| `record_mistake` | Non-idempotent write | Recorded mistake; call once per distinct mistake |
| `get_recent_mistakes` | Read-only | Newest mistakes, optionally filtered by category |

Both lists default to 10 items and accept 1–50. Required text must be nonblank and at most
500 characters; optional mistake explanations have the same maximum when supplied. An unknown
review term or invalid input fails with an MCP error rather than an empty success.
All seven tools declare non-destructive, closed-world hints and structured content.

New vocabulary starts in box 1 and is immediately due. Correct answers promote one box, capped at
5, and wait 2, 4, 8 or 16 days according to the resulting box. Incorrect answers reset to box 1
and are due after 10 minutes. Normalized term keys are lowercase with whitespace collapsed.
Mistakes retain the newest configured window (500 by default) per login; learner keys have no expiry here.
The store and learner context are request-scoped; the Redis connection remains shared.
All four key patterns end with `:{learner}`, replaced with the app-scoped opaque login identity.
Old host-wide keys are deliberately unused and left untouched: no fallback, migration or deletion occurs.
Upgrading from 0.2.1 requires the
[0.3.0 learner-login and access migration](../../docs/authentication.md#upgrading-from-021-to-030);
old shared-key progress is not automatically assigned to a learner.

The store accepts cancellation tokens but its Redis calls do not pass them through. Reviews are
read-modify-write operations, not concurrent-update-safe transactions across the entire tool call;
retrying a non-idempotent tool can record another review or mistake.

When Comms is enabled, [`MessagingMcpQueryService`](https://github.com/f2calv/signalizr/blob/1.3.2/src/CasCap.Comms.AI/Services/MessagingMcpQueryService.cs)
adds `create_poll`, `close_poll` and `get_poll_status`. Poll state is process-local and lost on restart.
Tool annotations are metadata, not authorization: this host does not restrict write tools per client.
The Agentizr runtime owns its tool allowlist and execution policy.

`/healthz` and tagged `/healthz/{probe}` endpoints remain anonymous regardless of the feature set.
Their availability alone does not prove that a gateway or runtime is reachable.

## Configuration

The local [configuration bootstrap](Extensions/HostApplicationBuilderExtensions.cs) adds the shared
[configuration chain](https://github.com/f2calv/CasCap.Common/blob/main/src/CasCap.Common.Configuration/Extensions/ConfigurationBuilderExtensions.cs):
base JSON, environment JSON, local JSON, environment-local JSON, optional test-local JSON, assembly
User Secrets and environment variables, in that order. JSON is read from the output directory;
the project copies the root base/Development and existing Local files there. User Secrets are
loaded by this chain even outside Development.

Key Vault is added last when enabled. Its selector maps this host's execution-identity prefix into
the runtime-auth section and excludes other applications' runtime identities. Set
`AppConfig:KeyVaultName` to `skip` for the local no-vault path. Environment variables use `__`
in place of `:`.

| Section | Defining contract and host behavior |
| --- | --- |
| `AppConfig` | [`AppConfig`](Models/_AppConfig.cs): MCP path and telemetry; [`AzureAuthConfig`](https://github.com/f2calv/CasCap.Api.Azure/blob/main/src/CasCap.Api.Azure.Auth/Models/_AzureAuthConfig.cs): Key Vault and host Azure credential |
| `CasCap:HostLifecycleConfig` | `HostLifecycleConfig`: 30-second graceful shutdown budget |
| `CasCap:FeatureConfig` | [`FeatureConfig`](Models/_FeatureConfig.cs): comma-separated, case-insensitive `Comms` and/or `Mcp`; empty or unknown selections fail |
| `CasCap:TutorConfig` | [`TutorConfig`](Models/_TutorConfig.cs): target `B1`, four learner-qualified Redis key patterns, `MaxMistakes=500` (1–100,000) per login; used by Mcp |
| `CasCap:ApiAuthConfig` | [`ApiAuthConfig`](https://github.com/f2calv/CasCap.Common/blob/main/src/CasCap.Common.Abstractions/Models/_ApiAuthConfig.cs): MCP Basic credentials |
| `CasCap:CachingConfig` | Redis connection required even in MCP-only mode |
| `CasCap:CommsConfig` | [`CommsConfig`](https://github.com/f2calv/signalizr/blob/1.3.2/src/CasCap.Comms/Models/_CommsConfig.cs): groups, agent/session selection, communications stream and monitor behavior |
| `CasCap:SignalizrClientConfig` | [`SignalizrClientConfig`](https://github.com/f2calv/signalizr/blob/main/src/CasCap.Signalizr.Client/Models/_SignalizrClientConfig.cs): gateway REST/gRPC addresses and subscriber |
| `CasCap:AgentRuntimeClientOptions` | [`AgentRuntimeClientOptions`](https://github.com/f2calv/agentizr/blob/1.8.1/src/CasCap.AgentRuntime.Client/Models/_AgentRuntimeClientOptions.cs): runtime address and request timeout |
| `CasCap:AgentRuntimeAzureAuthConfig` | [`AgentRuntimeAzureAuthConfig`](https://github.com/f2calv/CasCap.Api.Azure/blob/2.1.1/src/CasCap.Api.Azure.Auth/Models/_AgentRuntimeAzureAuthConfig.cs): optional Entra authentication for runtime calls |
| `CasCap:SpeechToTextConfig`, `CasCap:TextToSpeechConfig` | [`SpeechToTextConfig`](https://github.com/f2calv/CasCap.Api.Voice/blob/main/src/CasCap.Api.Voice/Models/_SpeechToTextConfig.cs), [`TextToSpeechConfig`](https://github.com/f2calv/CasCap.Api.Voice/blob/main/src/CasCap.Api.Voice/Models/_TextToSpeechConfig.cs): disabled by default |

Do not reuse learner Redis keys across independent deployments. See the
[Comms guide](https://github.com/f2calv/signalizr/blob/1.3.2/src/CasCap.Comms/README.md)
for group matching, duplicate suppression and queue behavior, the
[AI responder guide](https://github.com/f2calv/signalizr/blob/1.3.2/src/CasCap.Comms.AI/README.md)
for chat commands/session behavior, and the
[voice guide](https://github.com/f2calv/CasCap.Api.Voice/blob/main/src/CasCap.Api.Voice/README.md)
for backend requirements and limits.

## Configuration Examples

The root example is the minimal local MCP configuration. This additional merge fragment selects
full chat and a separate learner-key namespace; it does not supply Basic credentials, runtime
identity, a deployed agent definition or speech backends:

```json
{
  "CasCap": {
    "FeatureConfig": { "EnabledFeatures": "Comms,Mcp" },
    "CommsConfig": {
      "GroupName": "Example Study Group",
      "MonitorGroupName": "Example Monitor Group",
      "AgentName": "ExampleTutor",
      "AgentSessionId": "example-session"
    },
    "SignalizrClientConfig": {
      "BaseAddress": "https://gateway.example.com",
      "GrpcAddress": "https://gateway.example.com:5001",
      "SubscriberName": "example-tutor"
    },
    "AgentRuntimeClientOptions": { "BaseAddress": "https://runtime.example.com" },
    "TutorConfig": {
      "TargetLevel": "B1",
      "ProfileKey": "example:snapshot:profile:{learner}",
      "VocabularyKey": "example:snapshot:vocabulary:{learner}",
      "VocabularyDueKey": "example:series:vocabulary-due:{learner}",
      "MistakesKey": "example:series:mistakes:{learner}",
      "MaxMistakes": 500
    }
  }
}
```

## Development

This executable targets `net11.0` and is not a NuGet package. Debug/non-Release references use
adjacent `CasCap.Common`, `CasCap.Api.Azure` and `signalizr` projects; their dependency graph also
requires adjacent `CasCap.Api.Voice` and `agentizr` checkouts. Keep those repositories at compatible
revisions. The Debug solution includes those sources.

Release references pin the published shared hosting, caching, configuration, Azure authentication
and Comms AI packages, so the Release build and the root Dockerfile need no adjacent checkouts.
The verified Agent Runtime contracts `1.8.1` pin includes login-owned MCP context. Comms AI `1.3.2`
brings the coordinated communications graph and Voice `0.3.1`; Azure authentication is `2.1.1` and
the direct Common packages are `5.3.0`. Native Release validation proves the published graph
independently of Debug's adjacent-source substitutions.

The direct MCP package is `ModelContextProtocol.AspNetCore` `2.4.1`; other package versions are
centralized in [Directory.Packages.props](../../Directory.Packages.props). See the
[test project](../CasCap.App.Server.Tests/README.md) for offline checks and their limits.

### Dependency Graph

These are the host's direct Release dependencies. Debug substitutes adjacent source projects for
the internal packages; the MCP SDK remains a package in both configurations.

```mermaid
graph LR
    Host[CasCap.App.Server, net11.0] --> Azure[CasCap.Api.Azure.Auth 2.1.1]
    Host --> Comms[CasCap.Comms.AI 1.3.2]
    Host --> Cache[CasCap.Common.Caching 5.3.0]
    Host --> Config[CasCap.Common.Configuration 5.3.0]
    Host --> Hosting[CasCap.Common.Hosting.AspNetCore 5.3.0]
    Host --> MCP[ModelContextProtocol.AspNetCore 2.4.1]
    Host --> Contracts[CasCap.AgentRuntime.Contracts 1.8.1]
```
