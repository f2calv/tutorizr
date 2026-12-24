# Verification: Readable lesson buttons

Results of the direct fix for [#55](https://github.com/f2calv/tutorizr/issues/55), made without further Spec Kit
files after the [specification](spec.md), [plan](plan.md) and [tasks](tasks.md) were written as an exercise.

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
