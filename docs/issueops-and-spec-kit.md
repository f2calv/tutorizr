# IssueOps and Spec Kit in Tutorizr

**Manual Spec Kit pilot. IssueOps is proposed, not live.** GitHub records the need and the decision.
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
        build[Implement and validate a phase]:::owned --> verify[Commit and reconcile affected criteria]:::owned
        verify -->|More phases| build
        verify -->|Final reconciliation| review{"Checks and review passed?"}:::person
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

For Lite and Full, the manual pilot follows the shared `github-issues` implementation checkpoints.
After each validated phase commit, an authorized contributor updates proven criteria and
the existing progress comment. Record the prerequisite, dependent issue and evidence before
clearing a verified same-delivery blocker on the shared branch. Restore it if the prerequisite
regresses. Other blockers and board status remain independent. Convergence reviews all evidence;
the merged PR closes completed implementation issues. A local commit does not trigger IssueOps.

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

Choose the environment and the generated script language separately.
[#57](https://github.com/f2calv/tutorizr/issues/57) uses
[Specify 1.5.1, Copilot skills and Bash](../.specify/init-options.json).
Bash (`sh`), Python (`py`) and PowerShell (`ps`) are examples,
not prerequisites to install together. PowerShell is optional. A later supported variant
should not require changes to issue forms, labels or approval steps.

Keep the CLI, its isolated Python runtime and the selected interpreter inside the development
environment. Contributors should not need to install project tooling on native Windows or
regenerate shared scripts to match their personal shell.

| Environment | Pilot evidence on a Windows host |
| --- | --- |
| Docker Dev Container | Dev Containers CLI 0.92.0 built the .NET tooling with Python 3.12.3 and Specify 1.5.1. |
| Podman Dev Container | Podman 5.8.10 with a rootless WSL server (5.8.11, Linux amd64) built the same tooling with `--buildkit never`. The default build left `/tmp` unwritable for package installation. |
| Native WSL | Ubuntu ran the same checks without Docker, using isolated uv 0.9.18 and Python 3.12.12 rather than replacing system Python. |

### Reproduce the planning check

The [application profile](../.devcontainer/devcontainer.json) uses the official Python
Feature with Python 3.15 to install Specify at build time. The earlier image checks above
predate this pin and ran offline as `vscode` after
the build, with copied pilot files, .NET 10 and 11 SDKs and pre-commit available. They
excluded host mounts and Docker-outside-of-Docker. They do not verify the full profile's
host integration or Docker socket compatibility under Podman.

From the repository root, choose one route. Review the sibling workspace, Kubernetes
configuration and Docker socket access before opening the full container. Use WSL if
those permissions are inappropriate.

- Docker: rebuild and reopen the repository in VS Code Dev Containers.
- Podman: start the rootless machine. For the tooling build use
  `devcontainer build --docker-path podman --buildkit never --workspace-folder .`
  with a configuration excluding Docker-outside-of-Docker. Use the resulting image
  with a copy of the pilot files for the checks below.
- WSL: in Ubuntu with Linux Git, Bash and uv, run `uv tool install --python 3.15 'specify-cli==1.5.1'`
  and `export PATH="$(uv tool dir --bin):$PATH"`. Open the repository in WSL.

Run inside the selected Linux environment. The scaffold is already present; do not reinitialize it.

```bash
specify integration status
specify workflow list
SPECIFY_FEATURE_DIRECTORY=specs/001-button-contrast SPECIFY_FEATURE_NO_PERSIST=1 \
  bash .specify/scripts/bash/check-prerequisites.sh --json --require-tasks --include-tasks
```

All three runs reported Copilot with no missing or modified managed files, listed Full SDD Cycle
1.0.2 and returned `tasks.md` in the selected directory. Two concurrent WSL processes each
selected a different populated fixture three times without creating `.specify/feature.json`.
Set both variables per process: the directory alone can update the shared selection.
This does not protect files from simultaneous edits.

In a fresh VS Code Copilot Chat session, type `/speckit-` and check for the
[generated skills](../.github/skills/), including specify, plan and tasks, without submitting.
VS Code Copilot Chat displayed all nine generated `/speckit-` commands alongside the
shared `/spec-kit-bootstrap` and `/spec-kit-guide` skills. This confirms discovery in the
observed workspace, not separate editor checks in each environment. Neither discovery
nor non-interactive initialization proves unattended execution. The full cycle includes
implementation and was not started.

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

### One issue, two possible routes

For the planning exercise, follow [#55](https://github.com/f2calv/tutorizr/issues/55) from
[AC1](../specs/001-button-contrast/spec.md) through the
[measurement plan](../specs/001-button-contrast/plan.md) to
[T001 and T002](../specs/001-button-contrast/tasks.md). First measure the actual colours,
then trace their source before proposing a correction. The bootstrap exercise produced
manual planning documents only. The subsequent direct fix used no new Spec Kit files.

### Direct Copilot baseline: button readability

The learner identified New, Resume, Mute and End. On an Android API 36 emulator the
four-column row clipped Resume even at normal text size. The approved change uses two
rows below 640 device-independent units and one above or at that width. Only these four
buttons have explicit white-on-purple text when enabled and an outline when disabled.

Measured contrast from rendered text and fill pixels on the disconnected screen:

| Control and state | Theme | Text scale | Before | After |
| --- | --- | --- | --- | --- |
| New, enabled | Light | 100%, 150% | 7.94:1 | 7.94:1 |
| New, enabled | Dark | 100% | 7.94:1 | 7.94:1 |
| New, enabled | Dark | 150% | 2.65:1 | 7.94:1 |
| Resume, Mute, End, disabled | Light | 100%, 150% | 2.58:1 | 8.06:1 |
| Resume, Mute, End, disabled | Dark | 100% | 1.08:1 | 7.93:1 |
| Resume, Mute, End, disabled | Dark | 150% | 3.13:1 | 7.93:1 |

The original colours varied between launches, so the measurements do not establish text
scale as the cause. Both Release targets compiled. The emulator showed all four labels
at 150% and one row on a wider display at 100%. Disabled results do not establish enabled
contrast. Pressed and focused states, active calls including Unmute, physical Android
acceptance and visual Windows checks remain open.

For a similar, already reproduced single-style defect, give Copilot the issue, measured
pair and affected state. Request only the approved style change, then repeat the device
checks. No Spec Kit files or action label are needed.

For either route, associate the feature branch with the issue under **Development** on
GitHub once published. Link the issue and any specification from the PR, attach evidence
and use `Refs #55` rather than a closing keyword if acceptance is pending. The planning
branch belongs to #57, not to the eventual #55 fix.

The [Tutorizr constitution](../.specify/memory/constitution.md) was adapted once from a
generic starter. Future amendments belong to this project; there is no ongoing sync. The
[shared issue guidance](https://github.com/f2calv/.github/blob/main/.github/skills/github-issues-and-pull-requests/SKILL.md#issues)
owns form selection, readiness and completion. Installing Spec Kit does not make it mandatory
for a small fix. The same review and verification obligations still apply.

## Adoption sequence

1. [Prepare Spec Kit manually](https://github.com/f2calv/tutorizr/issues/57). Compare the
   [central bootstrap guidance](https://github.com/f2calv/.github/blob/main/.github/skills/spec-kit-bootstrap/SKILL.md)
   with the pilot evidence above. Portable examples are pending shared publication.
   Record any environment-specific gaps before automating.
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
