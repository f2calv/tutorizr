# Tasks: Readable lesson buttons

Proposed work for [#55](https://github.com/f2calv/tutorizr/issues/55), not executed by
[the bootstrap pilot](https://github.com/f2calv/tutorizr/issues/57).
Follow the [plan](plan.md) and [acceptance scenarios](spec.md).

## P1: Contrast and state

- [ ] T001 [US1] Reproduce AC1 on Android for the controls in `src/CasCap.App.Maui/Pages/ConversationPage.xaml`. Record theme, state, text size and measured pairs. Stop for clarification if no affected state is identified.
- [ ] T002 [US1] Trace the pair through `src/CasCap.App.Maui/Resources/Styles/` and platform defaults. After approval, correct only the confirmed source and repeat AC1 measurements.
- [ ] T003 [US1] Check AC2 against `SelectPace` and availability changes in `src/CasCap.App.Maui/Pages/ConversationPage.xaml.cs`. Preserve non-colour cues and accessible descriptions.

## P2: Text scaling and regression checks

- [ ] T004 [US2] Check AC3 at normal and enlarged Android text sizes in both themes on the lesson page. Record any truncated or overlapping labels.
- [ ] T005 [US2] Verify AC4 on Android and Windows, including changing action labels. Attach sanitized evidence and report any pending checks before seeking closure.
