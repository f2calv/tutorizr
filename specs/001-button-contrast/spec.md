# Feature specification: Readable lesson buttons

**Status:** Draft for the [manual Spec Kit pilot](https://github.com/f2calv/tutorizr/issues/57).
**Source:** [Android readability report #55](https://github.com/f2calv/tutorizr/issues/55).
The reported dark-on-purple combination is not a measured colour pair.

## User scenarios and testing

### P1: Identify an action at a glance

A learner needs to recognize a call control before tapping it. Independently check an available
control on the lesson screen without needing a new UI library.

- **AC1:** Given either theme, when an enabled button is shown, pressed, focused or selected,
  its text contrasts with its effective background by at least 4.5:1, or 3:1 only for qualifying
  large text. Check each applicable state separately.
- **AC2:** Given pace choices and unavailable actions, when selection or availability changes,
  the learner can distinguish selected and disabled states without colour alone. Do not count
  disabled controls as evidence of enabled contrast.

### P2: Keep the controls usable as text grows

Independently repeat the same action at normal and enlarged Android system text sizes.

- **AC3:** The affected labels remain legible without clipping, overlap or hiding the action.
- **AC4:** Existing actions still perform their intended function and Windows controls remain
  readable. Check changing labels such as Mute and Unmute, not just the initial screen.

## Scope and success

Identify affected buttons before choosing a fix. Record results by control, state, theme,
platform and text size. Success requires AC1 through AC4 with evidence; missing checks stay
open. No layout redesign, library migration, call protocol or teaching changes.

See the [plan](plan.md) and [tasks](tasks.md). This exercise does not authorize a repair.
