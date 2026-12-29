<p align="center"><img src="assets/icon.png" width="128" alt="Louder icon"></p>

# Louder

A small Windows app that makes any app louder than its 100% volume limit, up to 400% (+12 dB). It only affects the app you choose and needs no audio driver.

## Usage

1. Play something in the app you want to boost, such as Spotify or your browser.
2. Open `Louder.exe` (see [Build](#build)) and choose the app from the list.
3. Raise the slider gradually.

Keep the window open while you listen. Closing it, or choosing another app, restores the normal volume.

> **Protect your hearing.** 400% can be very loud, especially with headphones.

## How it works

1. Louder turns the app's original sound down to 2%, so you don't hear it twice. It uses a hidden Windows volume setting, so the app's own volume slider doesn't move.
2. Windows captures the audio of that app only (WASAPI process loopback).
3. Louder restores the original level, applies your boost and plays the result on the default output device.

Safeguards against sudden loud sound:

- The boost always starts at 100% and rises gradually.
- A limiter lowers peaks that would otherwise distort.
- If the captured level jumps unexpectedly, the output is muted until the app's direct volume has been checked.

## Build

Requires 64-bit Windows. The script uses the C# compiler included with .NET Framework 4, so there is nothing to install:

```
build.cmd
```

The app is created at `dist\Louder.exe`.

## Limitations

- Tested on Windows 11 only.
- One app can be boosted at a time.
- Audio that is already loud gains less volume and sounds more compressed at high settings.
- The sound is slightly delayed, which may be noticeable in videos, games and calls.
- The app must play on the default Windows output device.
- If Louder is force-closed, or the output device changes during a boost, the app may stay very quiet on that device. With the device selected as default, open Louder, choose that app again, then close Louder normally.

## License

[MIT](LICENSE)
