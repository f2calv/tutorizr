# Implementation Plan: Keep active lessons going

**Branch**: `f2calv/2026-12-updates2` | **Date**: 2026-12-20 | **Spec**: [spec.md](spec.md)

**Feature**: `002-lesson-duration` | [Tutorizr #28](https://github.com/f2calv/tutorizr/issues/28)

## Summary

Remove arbitrary tutor cutoffs without bypassing mandatory limits. The app gives time cues
and checks inactivity. The shared runtime enforces deadlines and sends private context to
the tutor. The definition explains how to wait, not how to measure time. No duration
picker or automatic new call. [Agentizr #37](https://github.com/f2calv/agentizr/issues/37)
removes the document-only call cap and age-based Resume expiry for all agents, independently
of the opt-in lifecycle protocol.

## Technical Context

- **Language/Version**: C# 15, .NET 11 and the existing JavaScript media bridge.
- **Primary Dependencies**: MAUI, HybridWebView, WebRTC, Azure OpenAI Realtime and Agentizr.
  The pinned `CasCap.AgentRuntime.Client` 1.8.1 must be upgraded after the new contract ships.
- **Storage**: Call-local timing; extend existing runtime call stores and opted-in conversation
  metadata only. No learner database or local transcript changes.
- **Testing**: xUnit v3 on Microsoft.Testing.Platform, injected `TimeProvider`, simulated
  provider and approved Android and Windows checks. No reliance on wall-clock sleeps.
- **Target Platform**: Android API 29+ including locked foreground calls; unpackaged Windows
  development target, minimum build 17763.
- **Project Type**: Voice client with an independently released shared service and client library.
- **Performance Goals**: One notice per boundary; no network traffic per timer tick. No calls
  for tutor speech in response to a beep, inactivity check or expiry notice. Display the
  final countdown to one-second precision. Keep beeps audible beneath uninterrupted speech.
- **Constraints**: Keep media direct, preserve explicit microphone consent, tutor isolation,
  access checks and retention consent. A control failure must never override local mute or End.
- **Scale/Scope**: One active call per client. Bounded per-call state across runtime replicas.
  No new worker, history service, provider or recovery strategy.

## Constitution Check

Against the [local constitution](../../.specify/memory/constitution.md):

| Principle | Before research | After design |
| --- | --- | --- |
| Repository guidance | Pass: preserve voice and teaching ownership | Pass: only the definition directs teaching; no new tutor logic in the server |
| Simplicity | Pass: reuse current voice path | Pass: one client coordinator, existing call store and control connection |
| Agreed scope | Pass: use the revised issue | Pass: both removals explicit; no Pause, recovery attempts or greetings |
| Verifiable functionality | Pass: eight measurable outcomes | Pass: [validation guide](quickstart.md) separates deterministic checks from device evidence |
| Evidence over guesswork | Pass: incident cause unknown | Pass: [research](research.md) separates defaults, documented ceilings and release checks |

The [acceptance decision](quickstart.md#provider-evidence-decision) records the limits of
the provider evidence. Android is the release target; Windows is for debugging.

## Project Structure

### Documentation (this feature)

- [Research and alternatives](research.md)
- [Call state and timing model](data-model.md)
- [Runtime, tutor and client contracts](contracts/lesson-lifecycle.md)
- [Validation quickstart](quickstart.md)

### Source Code (repository root)

| Location | Responsibility |
| --- | --- |
| [MAUI services](../../src/CasCap.App.Maui/Services) | Extend `TutorCallService`; own one UI-independent timing coordinator per call, cancellation and notices |
| [Conversation page](../../src/CasCap.App.Maui/Pages/ConversationPage.xaml.cs) | Preview, accessible status, controls, summary and explicit continuation; preserve responsive layout |
| [Settings](../../src/CasCap.App.Maui/Pages/SettingsPage.xaml) | Replace the 24-hour promise in the label, accessibility description and explanation; update client documentation |
| [Media bridge](../../src/CasCap.App.Maui/Resources/Raw/wwwroot/index.html) | Forward ordered media transitions, enforce track mute and reject stale events |
| [Android](../../src/CasCap.App.Maui/Platforms/Android) and [Windows](../../src/CasCap.App.Maui/Platforms/Windows) | Local cue playback, foreground lifetime, headset and notification actions |
| [Agentizr](https://github.com/f2calv/agentizr) | Shared contracts, client, runtime policy, call owner, retention metadata and protocol tests |

**Structure decision:** Keep platform-neutral timing logic independent of MAUI controls.
Exercise it in a small proposed `src/CasCap.App.Maui.Tests` .NET 11 test project linking
the same coordinator source, not a second implementation. Existing server tests do not
exercise client media. Leave the Tutorizr server and learner tools unchanged.

## Delivery boundaries

Keep one design under #28. Review [limits and consent](https://github.com/f2calv/tutorizr/issues/64),
[cues and route loss](https://github.com/f2calv/tutorizr/issues/65),
[quiet calls](https://github.com/f2calv/tutorizr/issues/66),
[interruptions](https://github.com/f2calv/tutorizr/issues/67) and
[required breaks](https://github.com/f2calv/tutorizr/issues/68) separately. Shared runtime
delivery stays in Agentizr #37. A completed increment is not permission to enable the feature.

Exercise the production coordinator with injected time, synthetic bridge events and recorded
command requests (tones, prompts, capture, playback, status and control delivery). Never sleep
through a lesson in automated checks. Simulate the provider before building out controls.
Instrument silent items, ambiguous delivery and speech boundaries separately under
[Agentizr #39](https://github.com/f2calv/agentizr/issues/39), not as a prerequisite for
this feature. If unsupported, stop the affected integration and revisit the contract. Without
approval, continue offline only. Physical audio, lock behaviour and conversational quality
require separate observations; see the [evidence matrix](quickstart.md#controlled-checks).

1. **Prove the shared contract first** (FR-001, 005-011). Verify silent delivery, tool
   continuations and turn ordering against a simulated provider. Use the accepted device
   observations for live evidence. Block activation on known failed ordering or unintended turns.
2. **Coordinate the policy change** (FR-012-013). Remove document duration configuration
   and validation everywhere. Stop old age-based cleanup on all replicas before the switch.
   Validate the Debug runtime on Kubernetes and the Debug clients on Windows and Android
   using matching sibling source revisions. Record the deployed image digest and replica
   versions before relying on cluster observations.
   Require updated disclosure before accepting non-expiring retention; older clients without
   that consent can still make non-retained calls. Exercise old and new clients.
   Defer releases until after Spec Kit convergence and separate approval. Only then publish
   matching contracts and client packages, verify availability, update consumer pins and
   validate Release builds before shipping the consumer.
3. **Integrate the client** (FR-001-013). Bind the coordinator to the call, not the page.
   Separate external noise for inactivity from speech for learning. Keep a locally muted
   call connected during confirmation failure. Route in-app and background commands through
   the same path. Check the full scenario matrix
   before claiming readiness.
4. **Enable only after review.** Verify mandatory limits and prepare a versioned tutor draft
   with the waiting rule and mandatory-only policy. Check existing Resume eligibility before
   switching versions. Publication, paid calls and deployment require separate approval.
   To roll back, disable negotiation for new calls, restore the approved definition and drain
   existing calls before removing support. Never restart the old age-based purge on saved context.
