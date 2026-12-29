---
name: sidedeck-widget
description: Create, validate, import or revise compact SideDeck widgets for the Windows edge panel. Use for SideDeck 图形化 DIY、添加小组件、写组件代码、定制侧边栏卡片、调整 .widget 模板或新增内置数据源. Does not apply to unrelated desktop gadgets.
---

# SideDeck Widget

Use the existing SideDeck folder. Look for WidgetCode.cs, Author.cs and build.ps1 in the workspace, or get the installed executable path from the running PmcGroup1 / SideDeck process. If multiple installations exist, match the user's project before writing. Do not locate it by scanning the whole drive.

## Visual designer

Use 编辑小组件 → ＋ DIY 设计 or search 添加小组件. With the app closed, run `./PmcGroup1.exe designer` to start on the canvas. Prefer the visual format in assets/rings.widget for new cards. Choose a size, then click a shape or drag it onto the canvas. Click the number or 更换数据 to choose a source. Click a compatible source or drag it to a layer. The canvas starts at panel scale. Use 放大编辑 for precision, drag the white handles, group using ＋ in the layer list, and click 预览 to hide handles. 保存到组件库 only adds or updates the definition. 保存并添加到面板 is a separate explicit placement action for new designs. Keep placement under the user's control.

- Save as UTF-8 .widget. The widget root takes name (1–24 characters), background (#RRGGBB) and canvas (0 for 1 × 1, 1 for 2 × 1, 2 for 2 × 2). This is the native design size. The gallery can also fit it into another size.
- Add 1–24 flat part elements in drawing order. Set type, color and integer x, y, w, h in thousandths of the canvas. Minimum width and height are 20. Keep both far edges within 1000. A group is a path of up to eight positive IDs joined by dots, with the outer group first.
- Use ring, half, ticks, bar, blocks or dots for percentage fields. Use value="1" on an arc to display its reading in the center. Use angle 15–360 and start −180 to 180 for arcs. A half arc uses angle 180 and start 180. Use weight 1–32 for stroke and count 2–60 for segments. A line uses up to 30 seconds of hardware samples.
- Use number for a field alone. Use text with a text attribute of up to 60 characters and optional field to append a live reading. Set font 6–96, face 0–7 from Faces in Design.cs, bold and italic 0 or 1. Escape XML attribute values. Only text can omit field.
- For field names read Sources() in DesignData.cs. Common ratios are cpu, gpu, memory, video, disk, fan, five, fiveUsed, week, weekUsed and context. ChatGPT / Codex uses the reported quota windows. Missing or expired values stay unavailable. Other examples include temp, power, ram, vram, read, write, down, up, fps, today, seconds and date. Do not enable network diagnostics automatically.
- Both formats have the same file limits and isolation rules below. Use the gallery pencil to reopen a visual card on the canvas. A legacy card opens in the code editor.

## Legacy code editor

Start with assets/pulse.widget. Prefer one clear number and one supporting line at 1 × 1. Use 2 × 1 or 2 × 2 when necessary. For this original format, select size in the gallery and layout. Use short names that can be found by search. Keep useful existing cards, layouts and sensor behavior intact.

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
$source = (Resolve-Path .\skills\sidedeck-widget\assets\rings.widget).Path
foreach ($mode in 'widget-check','widget-add') {
    $p = Start-Process -FilePath $exe -ArgumentList @($mode, ('"' + $source + '"')) -Wait -PassThru -WindowStyle Hidden
    if ($p.ExitCode -ne 0) { throw "$mode failed ($($p.ExitCode))" }
}
```

Exit 2 means a missing or oversized file, 3 means a syntax or schema error, 4 means a library or layout access failure. Check the saved definition under widgets next to the executable. Identical source is imported only once. Reopen 编辑小组件 to refresh and select 我的组件. The user places it by click or drag. Never auto-place or change widget-layout.xml just to install a card. To edit an existing definition in place, use the pencil on its gallery tile or right-click it, then save. A different source imported through widget-add creates a new definition.

Inspect the 1 × 1, 2 × 1 and 2 × 2 previews for readability. Report exactly what was tested and distinguish example data from live data. If no binary is available, use build.ps1 in the source folder, avoiding overwrite of a running executable.

## New capabilities

For visual fields, extend Sources in DesignData.cs and the shared collector only as needed. Keep Supports in Design.cs, preview samples in Gallery.cs and DesignTests.cs consistent. For original XML fields, extend Recipe.Fields, validation, Field and ExampleMetrics together. Keep subscriptions scoped to placed cards. Do not fabricate readings. For native controls, preserve stable built-in IDs in Layout.cs and Kind, add gallery order and search tags in Gallery.cs, route rendering through Dash.cs and update affected tests and counts. Preserve the custom ID range. Run studio-test and verify CHECK PASS in studio-run.log after rebuilding. Use isolated fixtures for tests. Do not send messages, grant permissions or trigger real requests during validation.
