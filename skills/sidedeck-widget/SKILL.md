---
name: sidedeck-widget
description: Create, validate, import or revise compact SideDeck widgets for the Windows edge panel. Use for SideDeck 添加小组件、写组件代码、定制侧边栏卡片、调整 .widget 模板或新增内置数据源. Does not apply to unrelated desktop gadgets.
---

# SideDeck Widget

Use the existing SideDeck folder. Look for WidgetCode.cs, Author.cs and build.ps1 in the workspace, or get the installed executable path from the running PmcGroup1 / SideDeck process. If multiple installations exist, match the user's project before writing. Do not locate it by scanning the whole drive.

## Design one card

Start with assets/pulse.widget. Prefer one clear number and one supporting line at 1 × 1. Use 2 × 1 or 2 × 2 when necessary. The size is selected in the gallery and layout, never in XML. Use short names that can be found by search. Keep useful existing cards, layouts and sensor behavior intact.

Write plain UTF-8 XML in a .widget file.

- The root widget needs name (1–24 characters). Optional accent and background use #RRGGBB. Each widget contains 1–8 elements with no nesting.
- text and value each take a single line of 1–90 characters with optional size (9–48) and color (#RRGGBB). Escape XML characters like &amp; and &lt; in text.
- bar takes value="cpu", value="gpu" or an integer from 0 through 100, plus optional color. Use <bar value="cpu"/> without braces.
- Use {time}, {seconds}, {date}, {cpu}, {gpu}, {ram}, {vram}, {temp}, {power}, {down}, {up} in text. CPU and GPU include %. RAM and VRAM include MB. Temperature and power refer to the GPU. Missing readings display a dash.
- Limit files to 8192 characters and 32 KiB. Avoid scripts, XAML, DTDs, commands, file paths, personal data and external resources. Editing uses examples for metrics, while placed cards share live samples.

## Validate and add

For code-only requests, return the XML and skip installation. When asked to add a widget, save the source outside the numbered widgets folder, validate, then import it to the library. Use the existing approved executable. Example from the app directory in PowerShell, with the sample path relative to this skill folder if installed elsewhere

```powershell
$exe = (Resolve-Path .\PmcGroup1.exe).Path
$source = (Resolve-Path .\skills\sidedeck-widget\assets\pulse.widget).Path
foreach ($mode in 'widget-check','widget-add') {
    $p = Start-Process -FilePath $exe -ArgumentList @($mode, ('"' + $source + '"')) -Wait -PassThru -WindowStyle Hidden
    if ($p.ExitCode -ne 0) { throw "$mode failed ($($p.ExitCode))" }
}
```

Exit 2 means a missing or oversized file, 3 means a syntax or schema error, 4 means a library or layout access failure. Check the saved definition under widgets next to the executable. Identical source is imported only once. Reopen 编辑小组件 to refresh and select 我的组件. The user places it by click or drag. Never auto-place or change widget-layout.xml just to install a card. To edit an existing definition in place, use the pencil on its gallery tile or right-click it, then save. A different source imported through widget-add creates a new definition.

Inspect the 1 × 1, 2 × 1 and 2 × 2 previews for readability. Report exactly what was tested and distinguish example data from live data. If no binary is available, use build.ps1 in the source folder, avoiding overwrite of a running executable.

## New capabilities

For data outside the field list, prefer extending Recipe.Fields, validation, Field and ExampleMetrics together with the shared collector in Sensors.cs. Keep subscriptions scoped to placed cards. Do not fabricate readings. For native controls, preserve stable built-in IDs in Layout.cs and Kind, add gallery order and search tags in Gallery.cs, route rendering through Dash.cs and update affected tests and counts. Preserve the custom ID range. Run studio-test and verify CHECK PASS in studio-run.log after rebuilding. Use isolated fixtures for tests. Do not send messages, grant permissions or trigger real requests during validation.
