# Pocket XR for Windows 0.4.25

- **Screens no longer cycle for ever after display 2 is disconnected.** In Windows' display Settings, display 2 is
  usually your glasses. Choosing "Disconnect this display" on it made Windows keep the glasses off every time they
  switched to 3D. Pocket XR then took its screens away and made them again, over and over. Each eye could show a
  different part of the desktop. Pocket XR now sees the glasses plugged in but kept off, puts them back on the desktop
  and has Windows remember that. Deleting Pocket XR's folder could not fix this, because Windows keeps the setting
  itself. Reported by dann1551.

This is tried with checks and builds, not yet with glasses. Everything else is as in 0.4.24.

## Install

1. Download `PocketXR-Windows-0.4.25.zip` and unzip it anywhere (over an older version is fine: your settings are kept).
2. Open `PocketXR.exe`; it closes an older Pocket XR that is still running. It is not signed yet, so Windows may say
   "Windows protected your PC": choose **More info**, then **Run anyway**.

Pocket XR is a community project, not made by or affiliated with XREAL, VITURE, Parsec, Google, Moonlight, Sunshine or
Apollo.
