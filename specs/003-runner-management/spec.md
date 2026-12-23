# Feature Specification: Reusable runner management

**Feature Branch**: `f2calv/2026-12-updates2`

**Created**: 2026-12-22

**Status**: Draft for review

**Input**: [Reusable runner management skill (#61)](https://github.com/f2calv/tutorizr/issues/61).
Maintainers need portable guidance for selecting and managing suitable GitHub Actions runners,
without treating a runner label or an issue as permission to execute work.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Decide whether a runner is suitable (Priority: P1)

A maintainer wants to compare an existing or proposed runner with a specific workload before
allowing it to handle jobs. If the evidence is incomplete or the boundary is unsafe, they need a
clear refusal or blocked result instead of an optimistic recommendation.

**Why this priority**: A convenient runner is not useful if its capabilities and trust boundary
are unknown.

**Independent Test**: Assess synthetic supported, unsupported and unverified workloads against
each candidate profile. Check the classification, evidence, missing information and next action.

**Acceptance Scenarios**:

1. **Given** a candidate and workload with sufficient evidence, **when** the maintainer assesses
   them, **then** the result identifies the supported workload, repository scope, operating
   environment, architecture, access boundary and evidence.
2. **Given** an unsupported workload or an inadequate isolation boundary, **when** assessed,
   **then** it is refused with a reason and a safe next action.
3. **Given** missing capability, repository eligibility or isolation evidence, **when** assessed,
   **then** the result is unverified and does not recommend running that workload.
4. **Given** an existing deployment, **when** it is assessed, **then** the maintainer can identify
   its existing owner and avoid creating a competing deployment.

### User Story 2 - Review a proposed setup before changing anything (Priority: P1)

A maintainer wants a reusable, non-destructive way to prepare a runner setup and review the
proposed changes before authorizing any operation.

**Why this priority**: Operators need to see the effect and ownership of changes before exposing
a machine, credentials or infrastructure.

**Independent Test**: Request a preview for a synthetic repository and existing configuration;
compare the environment before and after and inspect the proposed actions.

**Acceptance Scenarios**:

1. **Given** a supported or unverified candidate, **when** a maintainer requests a preview,
   **then** it identifies proposed changes, affected existing resources, prerequisites and
   operations needing separate permission without applying changes.
2. **Given** a conflicting existing resource or insufficient input, **when** previewed,
   **then** the conflict or missing input and a safe next action are shown without overwriting it.
3. **Given** a preview, **when** the maintainer stops or repeats it, **then** neither the local
   environment nor external resources are changed.

### User Story 3 - Operate and retire an approved profile (Priority: P2)

An operator wants clear guidance for an approved runner's setup, normal use, updates, recovery
and retirement, with control over every operation that changes state or runs work.

**Why this priority**: Safe selection alone does not address exposure during the runner's lifetime
or after it is no longer needed.

**Independent Test**: Walk through a synthetic approved profile from setup to retirement, including
an interrupted job, a missing runner and credential revocation; inspect each approval boundary and
the reported cleanup result.

**Acceptance Scenarios**:

1. **Given** a reviewed setup, **when** the operator has not approved an installation, container
   operation, registration, infrastructure change, credential use, test or validation job,
   **then** that operation does not run.
2. **Given** an approved workload, **when** it is admitted, **then** the guidance requires an
   appropriate clean, short-lived job environment and limits its access to what was approved.
3. **Given** a cancelled job or unavailable runner, **when** the operator follows the recovery
   guidance, **then** they can identify what stopped, what still needs cleanup and how to avoid
   sending the job to an unintended runner.
4. **Given** a runner being retired, **when** the operator follows the retirement guidance,
   **then** it identifies deregistration, credential revocation, cleanup and evidence of any
   incomplete action.
5. **Given** a runner that needs an update or diagnosis, **when** the operator reviews the
   guidance, **then** it identifies resource limits, relevant logs and approval boundaries.

### User Story 4 - Reuse the guidance in another repository (Priority: P2)

A maintainer wants the same skill to work in another repository without copying private
configuration, duplicating existing procedures or changing ownership of infrastructure.

**Why this priority**: The deliverable is shared operational guidance, not a framework tied to
one application.

**Independent Test**: Follow the guidance for two synthetic repository configurations and
review the resulting previews and evidence for portability.

**Acceptance Scenarios**:

1. **Given** a second repository, **when** its maintainer supplies its own non-secret settings
   and approved credential inputs, **then** the same guidance identifies applicable prerequisites
   and produces a reviewable proposal without copying the first repository's details.
2. **Given** an existing shared procedure or deployment owner, **when** the maintainer follows
   the skill, **then** it directs them to that owner rather than creating a competing authority.
3. **Given** an unsupported self-hosted platform or workload, **when** the maintainer selects an
   alternative, **then** existing hosted checks remain available and no automatic rerouting occurs.
4. **Given** the existing hosted Windows, signing and deployment checks, **when** the shared
   guidance is adopted, **then** those checks and their trust boundaries remain unchanged.

### Edge Cases

- An architecture, container image, label or existing registration is not by itself evidence that
  an agent, Android build, emulator, device or Windows workload is supported or authorized.
- A candidate already serving another repository is not automatically eligible for this one;
  expanding access or credentials requires a separate decision and approval.
- A runner can be offline, sleeping, interrupted, inaccessible or unable to clean up. Report
  residual resources and unknown outcomes; do not claim successful cleanup.
- A preview can encounter a name collision, changed configuration or insufficient access. Stop
  before a conflicting change and identify what must be reviewed.
- Stale or incomplete capability or isolation evidence makes the affected workload unverified
  until the evidence is refreshed.
- Cancelling or failing a job can leave credentials, temporary data or resources behind. The
  operator needs explicit recovery and revocation steps, not an assumed clean state.
- A profile can be rejected or remain unverified. A demonstrated refusal or blocked path is a
  valid result; simulation is not live support or evidence of successful registration.
- A public example or report must not expose credentials, personal information or private-system
  details. A missing secret is reported without printing its value.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The shared skill MUST guide discovery, selection, preparation, validation,
  operation, update, troubleshooting and retirement of runner profiles.
- **FR-002**: The skill MUST assess both an ARM64 candidate and an opt-in local Linux-container
  candidate using the same documented criteria, including environment, architecture, workload,
  tools, repository eligibility, capacity and trust boundary.
- **FR-003**: The skill MUST classify each assessed workload as supported, unsupported or
  unverified, record the evidence and limitations, and explain the next action. Unsupported and
  unverified workloads MUST NOT be presented as eligible to run.
- **FR-004**: The skill MUST distinguish configuration review, synthetic demonstration and
  approved live evidence; none may be represented as another.
- **FR-005**: The skill MUST consider an existing deployment and its owner before proposing a
  new setup, and MUST NOT assume that a runner serving one repository can serve another.
- **FR-006**: The skill MUST describe the allowed actors, repositories, workloads, credentials,
  network access and resource limits for an approved profile. Runner labels MUST NOT be treated
  as authorization.
- **FR-007**: The skill MUST require a clean, short-lived job environment and an appropriate
  isolation boundary for each approved workload. A container or cluster alone MUST NOT be
  represented as proof of isolation.
- **FR-008**: The skill MUST keep untrusted contribution work on hosted runners and MUST NOT
  expose a personal home directory, local source tree, broad host container access or personal
  credentials to arbitrary jobs.
- **FR-009**: Setup scaffolding MUST provide a non-destructive preview of proposed changes,
  affected resources, prerequisites, conflicts and operations needing approval. Preview MUST
  leave local and external state unchanged.
- **FR-010**: The skill MUST require explicit separate consent before installing tools, pulling
  or running containers, registering runners, deploying infrastructure, using credentials,
  executing tests or running validation jobs.
- **FR-011**: The skill MUST describe handling of unavailable capacity, connectivity loss, sleep,
  cancellation and failed jobs, including finite waiting and execution limits chosen before
  dispatch, status and operator-controlled recovery. It MUST NOT silently route work to another
  runner.
- **FR-012**: The skill MUST describe updates, logs, resource limits, cleanup, credential
  revocation and retirement, including how to report incomplete or unverified cleanup.
- **FR-013**: The skill MUST accept repository-specific and secret inputs from the operator.
  Credentials MUST NOT be embedded in generated files or logs; portable examples and public
  evidence MUST NOT expose real credentials, personal data or private-system details.
- **FR-014**: The skill MUST remain reusable in another repository and direct users to existing
  container, workflow and infrastructure guidance rather than duplicating their ownership.
- **FR-015**: The skill MUST state unsupported and unverified workloads explicitly. It MUST NOT
  infer Windows or macOS build capability, Android builds or Android device validation from
  Linux runner registration or architecture.
- **FR-016**: Existing hosted Windows validation, untrusted contribution checks, signing and
  deployment boundaries MUST remain unchanged. A self-hosted Windows or macOS profile is not
  required for this feature.
- **FR-017**: The deliverable MUST follow the shared skill library's authoring and distribution
  requirements, with a single owner for runner lifecycle guidance.
- **FR-018**: An unsuitable or unavailable candidate MUST produce a documented refusal or blocked
  result with a safe next action; it MUST NOT be advertised as supported.

### Key Entities *(include if feature involves data)*

- **Runner profile**: A candidate operating environment, its owner, capabilities, capacity,
  trust boundary and lifecycle.
- **Workload assessment**: A repository-specific job, classification, evidence, limitations,
  approved access and next action.
- **Setup preview**: The proposed changes, affected resources, prerequisites, conflicts and
  approval requirements for a profile.
- **Lifecycle evidence**: A record of which checks were simulated or performed, their results,
  limitations and any incomplete cleanup.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Both candidate profiles are assessed against the same criteria, with a documented
  supported, unsupported or unverified result for every proposed workload.
- **SC-002**: In review scenarios covering supported, unsupported and unverified workloads,
  every unsupported or unverified workload is blocked from being presented as eligible.
- **SC-003**: A reviewer can trace every proposed change in a preview to its affected resource
  and required approval; two consecutive previews leave the reviewed environment unchanged.
- **SC-004**: A maintainer can follow the same guidance for two distinct synthetic repository
  configurations without copying private values or introducing a competing deployment owner.
- **SC-005**: Review scenarios for cancellation, unavailable capacity, cleanup and retirement
  each identify the outcome, remaining operator action and any missing evidence.
- **SC-006**: For each candidate, delivery evidence distinguishes live validation from simulation
  and records a supported result only when the necessary capability and isolation evidence exists;
  otherwise it records a refusal or blocked outcome.

## Assumptions

- Specification and design can proceed before the [ARM64 assessment (#59)](https://github.com/f2calv/tutorizr/issues/59)
  or [local container profile (#60)](https://github.com/f2calv/tutorizr/issues/60) is complete.
  Their findings inform acceptance; neither is presumed supported.
- The [IssueOps pilot (#58)](https://github.com/f2calv/tutorizr/issues/58) is a downstream
  consumer, not a prerequisite for this specification.
- The feature is specified and tracked in Tutorizr; the reusable deliverable belongs in the
  shared skill library. Existing infrastructure remains with its current owner.
- Hosted Windows builds remain the initial choice. Android builds, emulator checks and device
  validation are separate capabilities; no Apple machine or self-hosted Windows runner is assumed.
- Automatic runner registration, infrastructure deployment, agent execution and CI migration are
  outside this feature. Guidance can describe separately approved operator actions.
- This specification grants no permission to install software, register runners, run tests,
  use credentials, publish, deploy or execute live validation.
