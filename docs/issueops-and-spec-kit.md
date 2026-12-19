# IssueOps and Spec Kit in Tutorizr

**Proposed pilot, not live automation.** GitHub records the need and the decision.
Spec Kit helps turn a substantial change into reviewable work. IssueOps lets a maintainer
request one step from GitHub. Neither tool requires the other.
The [delivery milestone](https://github.com/f2calv/tutorizr/milestone/2) tracks adoption.

## Delivery Activity

Choose the amount of process the change needs, independently of who performs it.
All three routes can start manually. A small fix does not need a generated specification.

```mermaid
flowchart TD
    classDef terminal fill:#dcfce7,stroke:#15803d,color:#14532d
    classDef owned fill:#dbeafe,stroke:#1d4ed8,color:#1e3a8a
    classDef person fill:#ede9fe,stroke:#6d28d9,color:#2e1065
    start([Report or idea]):::terminal --> route
    subgraph triage [Maintainer]
        route{"What needs deciding?"}:::person
        route -->|Uncertain value| research[Compare options]:::owned
        research --> decision([Record recommendation]):::terminal
        route -->|Small understood fix| direct[Use Copilot and shared skills]:::owned
    end
    subgraph design [Contributor with Spec Kit]
        route -->|Substantial change| specify[Specify observable behaviour]:::owned
        specify --> plan[Review the plan and tasks]:::owned
    end
    direct --> build
    plan --> build
    subgraph delivery [Contributor and reviewer]
        build[Implement approved scope]:::owned --> verify[Verify acceptance criteria]:::owned
        verify --> review{"Checks and review passed?"}:::person
        review -->|Changes needed| build
        review -->|Yes| merge[Merge after approval]:::owned
    end
    merge --> done([Record acceptance and close]):::terminal
```

## IssueOps Activity

In the [proposed IssueOps pilot](https://github.com/f2calv/tutorizr/issues/58), a label requests
one action. For example, `agent:specify` stops at a draft for review, not a code change.

```mermaid
flowchart TD
    classDef terminal fill:#dcfce7,stroke:#15803d,color:#14532d
    classDef owned fill:#dbeafe,stroke:#1d4ed8,color:#1e3a8a
    classDef failure fill:#fee2e2,stroke:#b91c1c,color:#7f1d1d
    start([Maintainer requests one action]):::terminal --> admit
    subgraph control [IssueOps]
        admit{"Actor, scope and revision approved?"}:::owned
        admit -->|No| hold([Stop and explain why]):::failure
        admit -->|Yes| claim{"Can this run claim the issue?"}:::owned
        claim -->|Already claimed| existing([Link the active run]):::terminal
        claim -->|Yes| dispatch[Select an eligible environment]:::owned
    end
    subgraph execution [Isolated agent session]
        dispatch --> work[Run only the approved step]:::owned
        work --> result{"Reviewable result within limits?"}:::owned
        result -->|No| stop([Report blocker or failure]):::failure
        result -->|Yes| handoff([Link evidence for human review]):::terminal
    end
```

If no eligible runner is available, report a blocker rather than silently changing environments.
Cancellation, changed scope or exhausted limits stop the run. A retry or later step needs a fresh
decision. A successful run does not itself close the issue or merge a PR.

## GitHub to Spec Kit mapping

GitHub owns issue state, not Spec Kit. The tables below propose a Tutorizr convention,
not built-in synchronization. The `status:` and `agent:` labels are not installed.

### Issue type selects a starting point

| Form | Native GitHub type | Suggested route and result |
| --- | --- | --- |
| Bug | Bug | Direct fix for a known cause; otherwise consider the optional [bug workflow](https://github.github.io/spec-kit/guides/bugfix.html) to assess, fix and test against the report. |
| Feature | Feature | [Specify, plan and break down the work](https://github.github.io/spec-kit/quickstart.html) into `spec.md`, `plan.md` and `tasks.md`. |
| Task | Task | Use direct Copilot for a bounded change or the feature workflow for substantial engineering work. One GitHub Task is not one line in `tasks.md`. |
| Spike | Task | Research manually or use the optional [idea assessment workflow](https://github.github.io/spec-kit/guides/assessment.html). End with a decision, not implementation. |
| Epic | Feature | Organize child issues. Choose the route per child rather than generating one specification for the whole epic. |
| Support | No required type | Answer the question or link a separate actionable issue. No Spec Kit step. |

### State describes progress

| GitHub state | Proposed status label | What a reviewer should expect |
| --- | --- | --- |
| Open | `status:needs-triage` | Confirm the problem and choose a route. No Spec Kit artefact required. |
| Open | `status:needs-input` | A decision is missing. Clarify the issue or use `/speckit-clarify` on an existing specification. |
| Open | `status:ready` | Scope and evidence are agreed for the next step. Nothing starts automatically. |
| Open | `status:in-progress` | One owner is working on the approved step, not necessarily writing code. |
| Open | `status:blocked` | A prerequisite is unavailable. Record what would unblock progress. |
| Open | `status:failed` | The run stopped unsuccessfully. Link the failure and last usable result. |
| Open | `status:in-review` | Review the specification, findings, plan or PR against the requested outcome. |
| Closed | None | Record completion evidence or why work was not planned. Neither is a Spec Kit command. |

### Action requests select one step

Use at most one current status and one pending action. The slash commands below are Copilot
skills, **not shell commands**. A non-interactive execution path still needs to be demonstrated.

| Proposed request | Spec Kit equivalent when applicable | Stop for review at |
| --- | --- | --- |
| `agent:research` | Optional assessment or bounded research; no universal command | Evidence, limitations and recommendation |
| `agent:specify` | `/speckit-specify` | Draft specification and open questions |
| `agent:plan` | `/speckit-plan`, then `/speckit-tasks` only after plan review and approval | Plan first, then independently verifiable tasks |
| `agent:implement` | `/speckit-implement` for approved tasks, or direct Copilot for an approved small fix | Changes and authorized verification evidence for PR review |

For example, a pause-and-resume specification can move from `status:in-progress` to
`status:needs-input` if timeout behaviour is undecided. After clarification, review the
specification before requesting a plan. The issue stays open throughout.

## Portability without native Windows tooling

Choose the environment and the generated script language separately. For
[#57](https://github.com/f2calv/tutorizr/issues/57), agree one helper variant supported by
the pinned Specify release. Bash (`sh`), Python (`py`) and PowerShell (`ps`) are examples,
not prerequisites to install together. PowerShell is optional. A later supported variant
should not require changes to issue forms, labels or approval steps.

Keep the CLI, its isolated Python runtime and the selected interpreter inside the development
environment. Contributors should not need to install project tooling on native Windows or
regenerate shared scripts to match their personal shell.

| Proposed environment | What the demonstration should establish |
| --- | --- |
| Docker Dev Container (preferred) | Rebuild a disposable environment and reproduce the workflow with only source and intentional outputs retained. |
| Podman Dev Container | Use the same project definition and selected helpers; record any engine-specific differences. |
| Native WSL | Run the same scripts and Linux tools inside the distribution without a container engine. WSL persists unless explicitly recreated. |

For each route record the host OS, execution OS, architecture, helper variant, tool versions, command discovery
and result for the same sample issue. Use portable paths and avoid Windows-only modules.
Three Linux runs demonstrate environment portability, not native Windows or macOS compatibility.
Repeat the container demonstration on another host OS before claiming cross-host support.
This is a tooling demonstration, not evidence that every MAUI target builds on every host.

## From a report to a reviewable change

| Example | Decision | Evidence to show |
| --- | --- | --- |
| [Android button contrast](https://github.com/f2calv/tutorizr/issues/55) | If the fix is a localized colour change, use ordinary Copilot and the shared MAUI guidance. | Before and after contrast measurements, theme and device checks. A build alone does not demonstrate readability. |
| [Pause and resume](https://github.com/f2calv/tutorizr/issues/56) | Specify the interaction first. What happens to a partial answer, a dropped call or an expired session? | Link the agreed scenarios to the plan, PR and observed lesson behaviour. |
| [Tutor organization](https://github.com/f2calv/tutorizr/issues/51) | Investigate before implementing. | Compare the options, including keeping one tutor, then record a decision. |

These are proposed routes, not completed experiments. The
[shared issue guidance](https://github.com/f2calv/.github/blob/main/.github/skills/github-issues-and-pull-requests/SKILL.md#issues)
owns form selection, readiness and completion. Installing Spec Kit does not make it mandatory
for a small fix. The same review and verification obligations still apply.

## Adoption sequence

1. [Prepare Spec Kit manually](https://github.com/f2calv/tutorizr/issues/57). Compare the
   [central bootstrap guidance](https://github.com/f2calv/.github/blob/main/.github/skills/spec-kit-bootstrap/SKILL.md)
   for a Docker or Podman Dev Container with native WSL once both examples are available.
   Demonstrate one issue through specification, plan and tasks before automating it.
2. [Pilot IssueOps](https://github.com/f2calv/tutorizr/issues/58). Show who approved the
   action, what the agent received, where it stopped and how a reviewer can inspect the result.
   A public issue is input, not permission to run code on a workstation.
3. Compare the [ARM64](https://github.com/f2calv/tutorizr/issues/59) and
   [local container](https://github.com/f2calv/tutorizr/issues/60) profiles against the
   actual job. Keep reusable operating procedures in the
   [runner skill work](https://github.com/f2calv/tutorizr/issues/61).

## Teaching the pilot

For each completed example, link the original issue, the decision that changed the scope,
the resulting PR and the verification evidence here. Record what needed human judgement and
what could be repeated elsewhere. Use synthetic examples, never learner conversations or
private runner details. Keep setup commands and policy in their shared owners.
