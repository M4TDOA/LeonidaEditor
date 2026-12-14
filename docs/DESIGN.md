# Design rules

Leonida Editor should feel like it shipped with Windows, not like a web page in a
frame. These are the rules the UI follows, and where they come from.

## Sources

- Microsoft, [Windows app design guidelines](https://learn.microsoft.com/windows/apps/design/guidelines-overview): colour, typography, layout, materials, writing.
- Microsoft, [Typography in Windows](https://learn.microsoft.com/windows/apps/design/signature-experiences/typography): Segoe UI Variable and the type ramp.
- Microsoft, [What's new in WPF for .NET 9](https://learn.microsoft.com/dotnet/desktop/wpf/whats-new/net90): the built-in Fluent theme, `ThemeMode` and accent colour support.

## Look

- **Theme:** WPF's built-in Fluent theme with `ThemeMode` System, Light or Dark. Light, dark, accent colour and Mica (on Windows 11) all come from Windows. Colours are always theme resources (`DynamicResource`), never hard-coded.
- **Type:** Segoe UI Variable (Segoe UI on Windows 10) on the Windows ramp: caption 12/16, body 14/20, subtitle 20/28, title 28/36. Regular weight, Semibold for titles only.
- **Status colours:** the system's success, caution and critical fills, for status only.
- **Icons:** Segoe Fluent Icons, falling back to Segoe MDL2 Assets, at 16 or 20 px.
- **Spacing:** multiples of 4 px; 40 px page margins; 4 px between rows.
- **Layout:** a left navigation pane and pages on the raised content layer, as in Windows Settings. Content is left-aligned with a readable maximum width.
- **Actions:** Settings-style rows: icon, title, one line of description, and the action on the right. At most one accent button per row.

## The one distinctive element

The **step indicator** on the PS5 and Xbox pages: Connect → Download → Edit →
Send back. It's numbered because these are real steps in a fixed order. Done
steps show a check, the current one is filled with the accent colour. It's the
only custom visual, so nothing else competes with it.

## Words

- Sentence case everywhere. No all-caps labels.
- Buttons say what they do: "Download saves", "Send to Xbox cloud", "Undo last send". The same action keeps the same name throughout.
- Errors say what happened and what to do next, without apologising. Engine error codes map to plain language in `ErrorText.cs`.
- Empty screens say what to do next ("Download your saves from the PS5 or Xbox page first").
- "Experimental" appears wherever the engine says a feature hasn't been tested by its maintainer.

## Don't

- Custom gradients, glows, glass effects or brand colours that fight the user's accent.
- Animation nobody asked for. Motion comes from the Fluent controls themselves.
- Identical cards for everything, ALL-CAPS eyebrow labels, or decorative numbering.
- Hiding risk. Anything that writes to a console or the cloud asks first, in words.

## Accessibility

- Every control has an accessible name; icon-only buttons have `AutomationProperties.Name` and a tooltip.
- Keyboard focus is always visible, including in the navigation pane.
- Messages and task progress are live regions, so screen readers announce them.
- Colour is never the only signal: status text always goes with a status colour.
- The Fluent theme supports Windows high-contrast themes.
