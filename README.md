# FS22 KeyWatch

Global input watcher for Farming Simulator 22. Captures keyboard, mouse, XInput and raw HID
(wheel, joystick, shifter, button box) input while any window is focused, resolves each press
against `inputBinding.xml`, and appends a JSON line to `events.log`.

Purpose: press a physical key/button, then see exactly what FS22 calls it and what it is bound to.

## Run

```powershell
.\FS22KeyWatch.exe                 # runs until closed (no time limit)
.\FS22KeyWatch.exe -minutes 180    # auto-stop after 3 hours
.\FS22KeyWatch.exe -seconds 20     # short run
.\FS22KeyWatch.exe -layout         # print physical button -> FS name -> action table, exit
.\FS22KeyWatch.exe -dump           # print detected devices as JSON, exit
```

| option | meaning |
| --- | --- |
| `-bindings <file>` | inputBinding.xml (default `Q:\Games\FarmingSimulator2022\inputBinding.xml`) |
| `-devices <dir>` | device mapping folder (default `…\inputDevices_v2`) |
| `-out <dir>` | log folder (default: exe folder) |
| `-minutes N` / `-seconds N` | auto-stop (default: never; 0 = never) |
| `-injected` | also log synthetic input (SendInput/keybd_event) |
| `-mouse` | show all mouse input (clicks and wheel are hidden by default) |
| `-mouseclicks` | show mouse clicks only |
| `-mousewheel` | show mouse wheel only |
| `-debug` | dump changed HID reports (id, usages, raw bytes) |
| `-layout` | print the wheel/joystick map and exit |
| `-dump` | print devices and exit |

## Console output

```
22:26:52  KEYBOARD   B
           KEY_b        ->  VEHICLE_ACTION_CONTROL, IMPLEMENT_EXTRA, +3 more
           chord KEY_lshift + KEY_b  ->  CHANGE_DRIVING_DIRECTION
```

* The first `->` line is what that single input is bound to directly.
* `chord` lines are combinations whose inputs are **all currently held** — the action is live.
* `chord?` lines list combinations that include the pressed button but still need the named
  input(s); they're sorted by fewest missing inputs and capped at 10.
* Mouse clicks and mouse wheel events are hidden by default; `-mouse` shows both, or use
  `-mouseclicks` / `-mousewheel` individually.
* Wheel buttons use FS's 1-based names: `E1P` (logical 13) is `BUTTON_14`, `E3+` is `BUTTON_25`.
* Hats are decoded from HID usage 0x39 and reported as `BUTTON_17`/`18`/`19`/`20`
  (up/right/down/left); diagonals show the two buttons together.

## Files

* `events.log` – JSON per event: device, label, physical index, `fsInput`, `bindings`, `chords`.
* `last.json`, `last.txt` – most recent event.
* `state.json` – inputs currently down; `stuck: true` for anything held since startup.
* `ignore.txt` - inputs that are never reported, e.g. the X52 mode switch:

  ```
  # VVVV:PPPP  BUTTON_28, BUTTON_29, BUTTON_30
  06A3:0762  BUTTON_28, BUTTON_29, BUTTON_30
  ```

* `problems.log` - transient failures that the watcher recovered from (e.g. it read
  `inputBinding.xml` while FS22 was rewriting it). Rate-limited to one entry per source per 10s.
* `crash.log` - written if an unhandled exception still gets through. Include it with any bug report.
* `diag.log` - memory/handle/event counters every 10 minutes, useful for spotting a leak.
* `events.log` is rotated to `events_<timestamp>.log` once it passes 32 MB.

## Notes

* Inputs already down at startup are recorded once as `held` and suppressed while they stay down;
  releasing one clears the flag automatically.
* Wheel/joystick buttons marked `stuck` are the "always pressed" contacts (mode switches, latched
  toggles). Add them to `ignore.txt` to keep the log clean.
* FS22 reads `inputBinding.xml` at startup and rewrites it on exit, so binding edits made while the
  game is running must be applied after it closes (see `..\apply-inputbinding.ps1`).
