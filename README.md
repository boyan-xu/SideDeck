# SideDeck

A compact Windows widget panel that slides in from the screen edge.  
SideDeck 是一款 Windows 深色边缘面板。可以划定触发区，拖放组件，调整网格和单格尺寸。

![SideDeck gallery with sample data](docs/gallery.png)

## Run on Windows

Use a writable folder on Windows x64 with .NET Framework 4.8 and Windows PowerShell. Run from the repository root.

```powershell
.\build.ps1
.\PmcGroup1.exe preview
```

The binary keeps the prototype name. The controller and the WPF window run as separate processes. Use **编辑小组件** to set up an edge. Drag a card to the outlined edge region, then choose **完成**. The layout can grow with content. Cards support 1 × 1, 2 × 1 and 2 × 2.

## Make a widget

在 **编辑小组件** 中搜索 **添加小组件**，按 Enter 或点结果。也可以点击 **写代码**。拖动组件库边缘的灰色横条调高窗口，双击横条放大或还原。

![SideDeck widget authoring](docs/editor.png)

Choose a starter template. Edit the XML on the left and check the preview on the right. Hardware values in previews are examples. Save with Ctrl + S. Find the card under **我的组件**. Click or drag it into an edge region to use it. Use its pencil to edit all instances together. Removing one placed card leaves the library entry intact.

See [the widget format, import commands and Codex skill](skills/sidedeck-widget/SKILL.md) and [a sample widget](skills/sidedeck-widget/assets/pulse.widget). To install the skill, copy the sidedeck-widget folder into your Codex skills directory. Invoke it with `$sidedeck-widget`. The XML format only accepts predefined fields and drawing elements.

## Checks

After building, run the following in PowerShell. The UI test opens temporary windows and uses a separate layout.

```powershell
$p = Start-Process .\PmcGroup1.exe -ArgumentList studio-test -PassThru -Wait
$p.ExitCode
Get-Content .\studio-run.log -Tail 14
```

A successful test exits with 0 and logs CHECK PASS. It exercises the gallery, widget validation, saving and reloading, edge motion, placement and layout persistence. The optional sensors and chat-check modes query the actual machine.

## Data and limitations

Layout, widget files and diagnostic logs stay beside the executable. Keep those files private. The desktop editor can show the local wallpaper. Hardware support varies by driver. Desktop FPS measures observed updates and can read zero on an idle desktop. Some built-in content is illustrative.

The ChatGPT and Codex cards can use the installed local client and session data to show available quotas, usage and pending requests. Direct responses require a compatible shared connection. When this is unavailable, use the original app. The gallery illustrations use synthetic data.
