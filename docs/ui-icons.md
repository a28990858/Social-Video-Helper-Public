# Figma icons in the application

The original SVGs are in `assets/icons/` and are tracked in Git as the editable source and backup. They are embedded in both Debug and Release EXEs when the project is built. `SvgIconRenderer.cs` reads the embedded vector paths at runtime, so no icon directory, image ZIP, or separate renderer is required on a user's computer.

The shared UI maps the folder, clock, preview, video file, cover text, text settings, dropdown arrows, theme, information, checkbox, close, and transport icons to these files. Disabled controls reuse the same SVG geometry with the disabled ink color, so switching modes cannot move or resize an icon. Custom colors such as the blue file glyph and selected theme icon are applied during rendering. `minimize.svg` and `maximize.svg` are embedded but the current native Windows title bar draws its own buttons.

To revise an icon, replace its SVG with the same filename, commit the source change, and rebuild the project. The updated SVG is embedded in the newly built EXE; deployed EXEs do not depend on an external asset folder.

| UI location | SVG source | Height in design pixels |
| --- | --- | ---: |
| Input and output, cover settings, live preview headings | `folder-input-output.svg`, `clock-cover-settings.svg`, `live-preview.svg` | 40 |
| Input and output video fields | `video-file-emblem.svg` | 32 including the SVG's original inner spacing, inside each 40 px field |
| Browse buttons | `folder-input-output.svg` | 14 |
| Cover time field | `clock-cover-settings.svg` | 20 |
| Cover text heading | `cover-text.svg` | 40 |
| Information note | `Information-emblem.svg` | 32 slot, 24 visible circle |
| Text color, position, size, font and theme | Corresponding supplied SVGs | 32 |
| Timeline previous, next, play and pause | Corresponding supplied SVGs | 36; play/pause button is 60 |
| Loop | `loop.svg` | 24 |
| File path clear icon, modal close icon | `close.svg` | 12, 16 respectively |
| Dropdown indicator, checkbox check mark | `chevron-down.svg`, `check.svg` | 12, 24 respectively |

The icon renderer scales each SVG's **entire viewBox** to the specified design slot. Any spacing between the original SVG paths and its edges remains intact. Color and placement can change by UI state without changing the SVG's geometry.
