# adjust'eur

[Japanese](README.ja.md)

A Unity Editor tool that overlays the Scene View with a display for inspecting hue, saturation, and value.

It can switch between HSV and perceptual OKLCH-based OKLab analysis to inspect a scene's color balance and brightness distribution.

## Overview

- **Unity Version:** 6000.0.67f1
- **Render Pipeline:** Built-in Render Pipeline
- **Menu:** `nur_ieren > adjust'eur`
- **Scene View:** Controlled through an Overlay panel and the menu item

## Features

- Applies a full-screen filter to Scene View rendering.
- Switches between **HSV** and **OKLCH** color analysis.
- Supports four display modes:
  - **Combined** — Displays hue, saturation, and value together.
  - **Hue Only** — Displays hue only.
  - **Saturation Only** — Displays saturation as grayscale.
  - **Value Only** — Displays value as grayscale.
- Adjusts saturation curve, low-saturation noise removal, color blur, value flattening, and reference value.
- Settings are stored in Unity EditorPrefs and remain after restarting Unity.

## Installation

1. Copy the files in this repository to `Assets/nur_ieren/adjust'eur` in your Unity project.
2. Wait for Unity to finish compiling.
3. Open the Scene View.

## Usage

### Toggle from the menu

1. Choose `nur_ieren > adjust'eur` from the Unity menu bar.
2. A check mark enables the Scene View filter.
3. Choose the menu item again to disable it.

### Adjust in the Overlay panel

1. Open the `adjust'eur` Overlay in the Scene View.
2. Use the button at the top to toggle the filter.
3. Choose HSV or OKLCH under **Color Space**.
4. Choose a mode under **Display**.
5. Adjust the available sliders according to the selected mode.

## Controls

- **Saturation Curve** — Controls saturation strength. Higher values increase the response in low-saturation areas.
- **Noise Removal** — Moves low-saturation areas closer to gray.
- **Color Blur** — Blurs only the color vector while preserving brightness boundaries.
- **Value Flatten** — Moves values toward the reference value in Combined mode.
- **Reference Value** — Sets the reference brightness used by Combined and Hue Only modes.

## Notes

- The tool attaches a CommandBuffer at `CameraEvent.AfterImageEffects` to Scene View cameras.
- It is intended for the Built-in Render Pipeline and is not supported in URP or HDRP.
- It changes only the Editor's Scene View display. Scene objects, Materials, animations, and render settings are not modified.
- OKLCH uses an OKLab-based color vector implementation.
- It does not apply the filter to cameras outside the Scene View.
- If `Adjusteur.shader` cannot be found, the filter will not enable and an error is logged to the Console.
- Settings are saved through Unity `EditorPrefs`.

## Author

- nur_ieren
- vor_ges

## License

This project is distributed under the [PolyForm Noncommercial License 1.0.0](https://polyformproject.org/licenses/noncommercial/1.0.0) (SPDX: `PolyForm-Noncommercial-1.0.0`).

- Noncommercial use, modification, and redistribution are permitted for personal use, hobbies, research, educational institutions, nonprofit organizations, and public institutions.
- Commercial use, including use for business purposes by companies, is not permitted.
- When redistributing this software, you must include a copy of the license terms (or the URL above) and the following `Required Notice` line.
- This is a source-available license, not an open-source license as defined by the Open Source Initiative (OSI).

`Required Notice: Copyright (C) 2026 vor_ges and nur_ieren`
