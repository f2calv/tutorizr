# Copilot Instructions

## Shared Instructions

Shared Copilot instructions, skills and prompts are maintained centrally in the [.github](https://github.com/f2calv/.github) repository, under `.github/instructions/`, `.github/skills/` and `.github/prompts/`. They are deliberately not copied into this repository, so a change there takes effect everywhere without a pull request here.

To load them, clone that repository and either add it to this VS Code workspace, or link its folders into `~/.copilot/`. Its README explains both.

If those shared files are not visible, stop and tell the user rather than guessing the conventions — this repository depends on them.

Everything below is specific to this repository.

## Repository Role

- Use the .NET 11 SDK selected in `global.json` and C# 15. The server and its application-only
  tests remain single-targeted on .NET 11.
- Keep the voice client on `net11.0-android` with minimum API 29, application ID
  `io.github.f2calv.tutorizr` and the MAUI baseline held below. Add the unpackaged
  `net11.0-windows10.0.19041.0` target only on Windows for development. Keep its existing
  permissions and device-entered configuration; never package sign-in or runtime settings.
- Windows Debug uses the shared `CasCap.Common.Configuration` loader with client-local
  `appsettings.Local*.json` overlays. Keep them gitignored and excluded from publish, pack and
  Android output; do not link the server's root settings into the voice client.
- tutorizr is a language-agnostic language-learning app powered by realtime AI models through
  the Agentizr agent runtime; German is only the first example. Keep language and curriculum
  in the tutor definition, not hardcoded in the host or voice path. CEFR proficiency, vocabulary
  practice and language-mistake tracking are intentional learner-tool concepts.
- tutorizr is a Comms host for one Agent Runtime tenant. It owns the tutor's MCP tools and its
  learner store; the Agent Runtime owns definitions, providers, sessions and credentials.
- Keep the tutor's teaching behaviour in its Agent Runtime definition, not in host code. Tools
  persist and return learner data; they do not generate exercises.
- Comms is the chat group's single gRPC subscriber. Keep the workload at one replica and never
  overlap pods during rollout.

## Tools

- Every tool sets explicit `ReadOnly`, `Destructive`, `Idempotent` and `OpenWorld` hints and
  `UseStructuredContent`. Update the pinned table in `TutorMcpToolAnnotationTests` with any change.
- Fail a tool with `McpException` rather than returning an empty default, and bound list sizes
  and text lengths server-side.
- Never log learner content: vocabulary, mistakes, transcripts or chat text.

## Package Holds

- Keep `Microsoft.Maui.Controls` at `11.0.10` for the approved client platform baseline.
  Reassess in a dedicated MAUI upgrade with native Android and Windows validation; newer stable
  Controls releases are not an automatic release-train update.

## Content

- Do not commit copyrighted word lists or exam material, such as Goethe-Institut PDFs. Load them
  from private storage at runtime.
