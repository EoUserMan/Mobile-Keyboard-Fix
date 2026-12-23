# Mobile Keyboard Fix

Plugin experimental for Among Us Mobile (Android ARM64), using the BepInEx/OnePlayer reference set.

## Current stage

- Detects connected physical keyboards and mice through Android's `InputDevice` API.
- Ignores virtual Android input devices where Android reports them as virtual.
- Monitors keyboard and mouse input only after a physical peripheral is detected.
- Logs connection/disconnection and received keys/buttons to BepInEx logs.
- Keeps the touchscreen available; it does not disable Android touch input.

## Not implemented yet

The plugin does **not** claim to switch Among Us into its native PC control mode or remap gameplay movement yet. Those require inspecting the exact Among Us assemblies and identifying the game's real input-mode/controller methods. The first build is a detection/diagnostic foundation.

## Build

GitHub Actions downloads the same `OnePlayer-refs.zip` reference archive used by the EoUser Among Us mod projects, extracts it, and builds `src/MobileKeyboardFix.csproj` with .NET 10.

Run **Actions → Build Mobile Keyboard Fix → Run workflow**.

## Install

After a successful workflow, download the `MobileKeyboardFix-DLL` artifact and place the DLL in the BepInEx plugins folder of the compatible Android environment.

## Logs

Search the BepInEx log for:

- `[MobileKeyboardFix] Physical keyboard connected`
- `[MobileKeyboardFix] Physical mouse connected`
- `[MobileKeyboardFix] Physical keyboard disconnected`
- `[MobileKeyboardFix] Physical mouse disconnected`

This is an experimental project. Compatibility depends on the Android BepInEx/Il2Cpp environment used by the game.
