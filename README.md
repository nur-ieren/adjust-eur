# adjust'eur

[日本語](README.ja.md)

A Unity Editor tool that overlays the Scene View with a display for inspecting hue, saturation, and value.

It can switch between HSV and perceptual OKLCH-based OKLab analysis to inspect a scene's color balance and brightness distribution.

## Overview

- **Unity Version:** 6000.0.67f1
- **Menu:** `nur_ieren > adjust'eur`
- **Scene View:** Controlled through an Overlay panel and the menu item

## Features

- Applies a full-screen filter to Scene View rendering.
- Switches between **HSV** and **OKLCH** color analysis.
- Supports four display modes:
  - **Combined** — Displays hue, saturation, and value together.
  - **HueOnly** — Displays hue only.
  - **SaturationOnly** — Displays saturation as grayscale.
  - **ValueOnly** — Displays value as grayscale.
- Adjusts saturation curve, low-saturation noise removal, color blur, value flattening, and reference value.
- Settings are stored in Unity EditorPrefs and remain after restarting Unity.

## Installation

1. Copy the files in this repository to `Assets/nur_ieren/adjust'eur` in your Unity project.
2. Wait for Unity to finish compiling.
3. URP projects only: add `AdjusteurRendererFeature` to your URP Renderer asset (the Renderer Features list).
4. Open the Scene View.

## Usage

### Toggle from the menu

1. Choose `nur_ieren > adjust'eur` from the Unity menu bar.
2. A check mark enables the Scene View filter.
3. Choose the menu item again to disable it.

### Adjust in the Overlay panel

The panel labels are Japanese only; there is no language switch. The actual labels are shown below.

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

- Supports the Built-in Render Pipeline and URP only. HDRP is not supported; the tool warns and disables itself there.
- In the Built-in Render Pipeline it attaches a CommandBuffer at `CameraEvent.AfterImageEffects` to Scene View cameras. In URP it draws through `AdjusteurRendererFeature`, which applies only to Scene View cameras.
- Do not rename `Adjusteur.shader` or `AdjusteurURP.shader`; the tool looks them up by shader name.
- It changes only the Editor's Scene View display. Scene objects, Materials, animations, and render settings are not modified.
- It does not apply the filter to cameras outside the Scene View.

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
