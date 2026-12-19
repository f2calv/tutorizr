# Implementation plan: Readable lesson buttons

Planning only for [#55](https://github.com/f2calv/tutorizr/issues/55).
The [specification](spec.md) owns the acceptance conditions; [tasks](tasks.md) map them to work.

## Technical context

The [lesson page](../../src/CasCap.App.Maui/Pages/ConversationPage.xaml) defines pace and
call buttons. [SelectPace and call state updates](../../src/CasCap.App.Maui/Pages/ConversationPage.xaml.cs)
change the border, font, accessible description, availability and labels at runtime.
[TutorApp](../../src/CasCap.App.Maui/TutorApp.xaml) loads
[colours](../../src/CasCap.App.Maui/Resources/Styles/Colors.xaml) and
[styles](../../src/CasCap.App.Maui/Resources/Styles/Styles.xaml). None of this proves which
Android theme or state produced the report.

## Approach

1. Capture the effective foreground and composited background on the affected device. Compare
   enabled states using [WCAG contrast guidance](https://www.w3.org/WAI/WCAG22/Understanding/contrast-minimum.html).
   Use the normal-text threshold unless the large-text exception is established.
2. Trace the observed pair to its resource, state override or platform default. Prefer the
   narrowest theme-aware correction. Change shared resources only after checking other consumers.
   If the report cannot be reproduced, record the gap rather than guessing a replacement colour.
3. Preserve the non-colour selection cues and action bindings. Repeat the matrix after changes,
   including enlarged Android text and a separate Windows check. Record before/after evidence
   against the issue without capturing learner content.

## Constitution check

This is a visual change only. No data, API or tutor changes are required. The
[constitution](../../.specify/memory/constitution.md) requires device evidence. The Linux
planning environment cannot provide Android or Windows acceptance. Obtain approval before
implementation or live checks.
