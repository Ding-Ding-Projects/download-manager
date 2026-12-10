# Brother Mode

Brother Mode applies a user-selected transfer schedule. Its controls must expose the time before the brother reaches the room, the shouting duration, the return-to-room duration, and how long the mad period lasts. These values define the full-speed grace period and when a speed cap begins.

The user can set an immediate byte budget, schedule the remaining transfer for later, choose a speed cap, and configure recurring scheduled speed limits. A separate small-file threshold exempts downloads below the chosen size. The interface must show the active limits and the next scheduled change in plain terms.

Canceling a download never silently requeues it. Deferral preserves the exact source and destination and reports the retained partial byte count. An unknown file size cannot qualify for the small-file exemption until the size is known.

The WPF source contains an editable Brother Mode settings dialog and local persistence for its schedule. A successful source build was recorded, but runtime behavior and persistence across restart have not been exercised.

## Duration units

Each timeline period (time before he comes downstairs, shouting, return to his room, and how long he stays mad) takes a whole number and a unit: seconds, minutes, hours, days, months or years. A month counts as 30 days and a year as 365 days, and each period can be up to 100 years. The daily scheduled window takes seconds, minutes or hours, up to 24 hours. Values are saved in seconds (`ApproachSeconds`, `ShoutingSeconds`, `ReturnToRoomSeconds`, `BrotherMadSeconds`, `ScheduledDurationSeconds`). Settings saved before this change keep their whole-minute values until they are saved again. The dialog shows each value in the largest unit that divides it evenly, and the timeline caption describes the result in words. Runtime behavior of the new units is unverified.

## Speed schedules

Brother Mode keeps a list of named daily schedules. Each has an on/off switch, a start time, a length from 1 second to 24 hours, its own speed, and optional days of the week (no days means every day). Schedules can be added and removed in the dialog. Saved schedules always apply, whether Brother Mode is on or off. When more than one limit is active at the same moment (schedules, size rules, or the Brother Mode speed during its window), the slowest speed applies. Files under the small-download exemption are not slowed by schedules. Settings saved before this change appear as one schedule built from the earlier single window; until the dialog is saved, that single window only applies while Brother Mode is on. Runtime behavior is unverified.

## Search

A search field at the top of the Brother Mode dialog filters its sections and schedules by name. The `.*` toggle switches the field to a regular expression.

## Speed by file size

Size rules give files in a size range their own speed. Each rule has an on/off switch, a name, a starting size and an ending size in KB, MB, GB or TB (or "and up" for no upper bound), and a speed. Rules always apply, whether Brother Mode is on or off, including during the grace period and for files under the small-download exemption. When a file fits several limits (size rules, a schedule, or the Brother Mode speed), the slowest speed applies. A transfer whose size is not yet known gets no size rule. Rules are saved as `SizeRules` in the settings file. Runtime behavior is unverified.
