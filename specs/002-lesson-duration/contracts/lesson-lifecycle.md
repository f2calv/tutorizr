# Proposed lesson lifecycle contract

Design only. Changes belong to the shared Agentizr V1 contract and typed client, not a second
Tutorizr gateway. Base path: `/api/v1/agents/{agentName}/realtime`. Use authenticated JSON,
UTC timestamps with offsets and non-negative whole milliseconds for intervals. Scope every
operation to tenant, agent and authenticated caller, independent of tool activity or retention.

## Preview and start

- Extend `GET /capabilities` with an optional `lifecycle` object: `version: 1`,
  `policyRevision`, `maximumSeconds` and `limitReason` (`provider`, `service` or `agent`).
  Document access never adds a deadline. For all agents expose `retentionLifetime: "noAgeExpiry"`
  independently of lifecycle support. Keep `retentionAllowed` separate. For new retained calls
  require explicit opt-in under that lifetime; reject stale consent rather than silently extending
  a saved preference. Non-retained calls remain available.
  Describe the earliest enforceable ceiling, not an entitlement to that much media time.
  Keep existing flags. Do not return deployment details or cache the response.
- For a stored conversation, proposed `POST /resume-check` takes only `conversationId`
  and returns eligibility and the same policy preview. It must not open a call, lock the
  conversation or change stored text. Hide Resume on failed eligibility, never age alone. Do not send
  references in query strings. Revalidate ownership and eligibility at creation.
- Extend `POST /calls` with optional `lifecycleVersion` and `policyRevision`. Keep the current
  offer, opt-in and optional Resume reference. No client-specified duration. Negotiate only for
  reviewed definitions. Reject stale policy or unavailable Resume with 409 before opening media;
  refresh and ask again, never substitute New. A 201 response adds confirmed version, runtime
  `serverNowUtc`, `deadlineUtc` and `limitReason` alongside the answer and call ID.
- Show the preview before microphone access. If setup materially changes the reason or ceiling,
  release the call and require fresh confirmation. If setup consumes the warning window,
  warn before transmitting. Do not enable tracks on an expired or unconfirmed call.
  Missing capability is not unlimited time: keep unselected agents on their existing path;
  block the new mode with an actionable update message on incompatible combinations.

## Ordered changes

Proposed `POST /calls/{callId}/lifecycle` example, generated from a confirmed local transition:

```json
{
  "sequence": 3,
  "kind": "unmuted",
  "occurredAtUtc": "2026-01-01T10:00:20Z",
  "elapsedMs": 20000
}
```

- Start at sequence 1 with `connected`. Allow `muted`, `unmuted`, `disconnected` and
  `reconnected`. Only returns carry `elapsedMs`. Queue a loss locally if offline and submit
  it before restoration. Never wait for network confirmation to silence the microphone.
  Reject unknown fields, arbitrary text, invalid transitions and durations exceeding the
  call lifetime. Use runtime time for enforcement, never device UTC.
- On first connection the owner derives `resumed` only for an eligible Resume using
  [the prior speech timestamp](../data-model.md). New gets no previous context. Track
  conversational input stop and output stopped/cleared on the control connection, excluding
  notices and replay. Commit timing only with opted-in retention. Verify event availability
  on the target provider before enablement.
- Serialize one outstanding control per call. Use the live owner directly or a bounded
  pending slot and last acknowledgement in the existing call stores for another replica.
  Owner consumption must be independent of the slow lease renewal interval. A 200 returns
  `appliedSequence` and `muted` after required provider confirmation. Repeating the last
  identical request returns its result without reinjection. Conflicting, stale, skipped or
  ended transitions return 409. Protect updates with the call owner generation.
- Malformed requests return 400; unknown or foreign references return 404 without revealing
  another caller. Preserve 403 for denied capabilities and 429 for capacity. Bound control
  acknowledgement to five seconds. For an unconfirmed mute on a still-valid call, keep
  local capture disabled and stay connected. Show delivery status and offer Retry and End.
  HTTP 202 indicates unknown delivery; only a correlated rejection before application returns
  422. A 409 is a transition conflict, not proof that the provider rejected the item.
  Retry reconciles the same sequence and item ID, never duplicates a tutor update and never
  unmutes. Look up the owner result first. Only proven rejection before application permits
  resending the same item. Timeout, lost acknowledgement or unavailable owner evidence
  leaves delivery unknown: report pending, never inject again on that evidence alone.
  Retain a pending mute across a temporary outage; queue loss and return in order behind
  it, preserving the original timestamps. Keep input off until an explicit unmute is acknowledged. Late acknowledgements
  cannot override newer intent. For other failed essential controls, close capture, report
  failure and end safely. End and mandatory expiry bypass pending controls.

## Tutor and media boundary

Translate mute, unmute, reconnect, eligible Resume and the final-minute notice into system context. Use fixed
event vocabulary, a runtime item ID, timestamp and applicable interval. No learner text,
identifiers, tool arguments or access tokens. Exclude these items from history, UI, grading,
analytics and replay. Correlate each acknowledgement or error to its pending item regardless
of retention. A duplicate acknowledgement does not create a turn.

For lifecycle-negotiated calls, regardless of text retention, gate response creation on a
committed, eligible speech turn. Leave non-negotiated response creation unchanged.
Hold input disabled until initial context or requested unmute is confirmed. During mute let
current playback finish, suppress any queued new teaching turn and invalidate incomplete
input so it is not graded. Ignore late pre-mute completions for response creation. Never
generate from notices, replay, control items or unmute alone. Keep tool results associated
with their originating turn. Verify ordering against simultaneous speech and control events.

Tutor definition rule: treat lifecycle context as background facts, not an answer or a request
to speak. Keep the pending exercise. Do not greet, recap, grade or record a mistake because
of an interruption. This rule supplements, not replaces, deterministic turn control.

Expose external sound activity separately from conversational speech and output playback.
Count non-speech noise for inactivity only. Exclude local cues and their echoes.
The app renders elapsed and remaining time with accessible labels. Play notices locally over
the active route with matching visible text, not as tutor audio. Report unavailable audio
explicitly. Apply [FR-008](../spec.md#functional-requirements) on route loss before waiting
for tutor confirmation. Unlike manual mute, suppress local playback immediately. A restored
route alone cannot restart sound or capture. Notification and page controls share the same
call generation and commands.

## End and summary

The owner sends one silent `endingSoon` item at deadline minus 60 seconds, or at setup
if less time remains. Derive it from the authoritative deadline, not a client command.
Do not repeat on reconnect or request a response. The tutor should finish the current
exercise if possible and start no new one. MAUI owns the visible countdown and quiet
[FR-005 beeps](../spec.md#functional-requirements). Neither party speaks an expiry warning.
Neither the warning nor termination waits for the tutor's acknowledgement.

When the conservative local deadline arrives, disable capture and playback immediately
without sending a learner End or tearing down the transport ahead of runtime expiry.
For negotiated calls use authenticated read-only `GET /calls/{callId}/summary` to retrieve
the settled summary or 202 while pending. Apply the same caller isolation and bounded
follow-up as remote End. Release local transport on settlement or budget exhaustion.
If unresolved, use the [FR-006 notice](../spec.md#functional-requirements), not an inferred reason.

Extend `DELETE /calls/{callId}` for negotiated calls with an optional `reason=Inactivity`;
omission retains explicit End. The client cannot assign mandatory expiry or provider failure.
The owner resolves deadline precedence before settling the [terminal state](../data-model.md).
Persist the requested reason across replicas. Return the existing summary with an additive
`Inactivity` reason for negotiated calls only; keep `MaximumDuration` for mandatory stops.
Return 202 while remote termination is pending, not a fabricated final reason. A repeated
DELETE retrieves the settled summary without changing it. Limit follow-up to the existing
hang-up budget, then display unconfirmed status. Stop local media immediately in all cases.
New and eligible Resume always require a deliberate choice and a new-connection explanation.
At mandatory expiry show **Finish lesson** and, after checking eligibility, **Continue lesson**
for explicit Resume without a fresh introduction. Otherwise explain why and offer **New lesson**.
If eligibility changes, never silently substitute New. No automatic restart or forced wait after expiry.
