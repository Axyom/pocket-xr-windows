# Pocket XR for Windows 0.4.24

- **Steady mode no longer slides back to the screen you left.** With three screens in Steady mode, turning your head
  to bring the right screen to the middle and then looking straight ahead again could slide the row back to the left
  screen. Head scroll read your turn from Smooth Follow's anchor, which creeps after your head, so coming back to rest
  read as a turn the other way. It now reads your head's own turn, and the row stays where you bring it. Reported by
  SHINEx9.
- **Sliding the screens by hand in Steady mode.** Ctrl+Alt and the pointer now slide the row of screens in Steady mode
  too. Two new shortcuts, Ctrl+Alt+Page Up and Ctrl+Alt+Page Down, bring the screen on the left or right to the middle,
  in any mode. You can change the keys in Settings like any other shortcut.
- **No more black view at the edge.** Moving the screens with Ctrl+Alt and the pointer could turn them past every
  screen, so the glasses showed black. The move now stops when the last screen's far edge reaches the middle of the
  view, glides after your hand, and ignores a sudden jump of the pointer.
- **Lighter on a laptop.** Pocket XR drew every refresh even with nothing moving. It now skips frames that would look
  the same and copies each captured picture once instead of twice. On a test PC that took it from 7.4 % of a processor
  core to 1.2 %, so laptop fans should stay quieter.

These are tried with checks and builds, not yet on a laptop or with glasses. Everything else is as in 0.4.23.

## Install

1. Download `PocketXR-Windows-0.4.24.zip` and unzip it anywhere (over an older version is fine: your settings are kept).
2. Open `PocketXR.exe`; it closes an older Pocket XR that is still running. It is not signed yet, so Windows may say
   "Windows protected your PC": choose **More info**, then **Run anyway**.

Pocket XR is a community project, not made by or affiliated with XREAL, VITURE, Parsec, Google, Moonlight, Sunshine or
Apollo.
