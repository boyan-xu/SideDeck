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

## DIY 小组件设计器

进入 **编辑小组件 → ＋ DIY 设计**，也可以搜索 **添加小组件**。程序未运行时，执行 `./PmcGroup1.exe designer` 可以直接打开画布。默认启动方式仍会打开原面板。

![CPU and GPU rings on the SideDeck canvas, using sample values](docs/designer.png)

### 从零制作 CPU 卡片

1. 选 **1 × 1**，在左侧点 **CPU 占用**。点击下方 **圆环**，再点 **文字**。两个图层都出现在画布中间。
2. 把左侧 **CPU 占用** 拖到文字后的 **＋ 数据** 框。点文字框的边角拖动缩放。点图层名称能选中被遮挡的内容。
3. 选中圆环，拖动滑杆改变弧度、起点、粗细。用右侧 **＋** 多选，点 **组合** 一起移动和缩放。点眼睛隐藏编辑标记，再点一次返回。
4. 点 **保存到组件库**。打开 **我的组件**，把卡片拖到边缘区域，再点 **完成**。保存本身不改变布局。点卡片的铅笔可以重编，同一组件的所有实例一起更新。

点画布空白处或右侧 **画布** 可选背景色、双环、额度或趋势预设。预设会替换当前草稿，可撤销。快捷键支持 Ctrl+Z、Ctrl+Y、Ctrl+S、Delete 和 Esc。旧版模板通过 **代码** 或搜索 **写代码** 打开，原文件仍可用。

![Wide quota widget example](docs/quota.png)

The canvas supports 1 × 1, 2 × 1 and 2 × 2 designs. Select a source to see compatible templates. Drop data into an empty area to create a value, or onto a compatible layer to bind it. The editor and gallery use sample hardware and account readings. Placed cards use shared collectors. Missing or expired readings show a dash. Network latency requires the existing manual gateway measurement switch in the network detail view. Quotas reflect the windows reported by the local ChatGPT / Codex client. They do not represent separate allowances for each app.

See [the visual widget format, original XML format and import commands](skills/sidedeck-widget/SKILL.md), [dual rings](skills/sidedeck-widget/assets/rings.widget) and [the original template](skills/sidedeck-widget/assets/pulse.widget). To install the skill, copy the sidedeck-widget folder into your Codex skills directory and invoke it with `$sidedeck-widget`.

The chart choices draw on [Grafana bar gauges](https://grafana.com/docs/grafana/latest/visualizations/panels-visualizations/visualizations/bar-gauge/) and [Highcharts angular gauges](https://www.highcharts.com/docs/chart-and-series-types/angular-gauges). SideDeck draws its own shapes with WPF.

## Checks

After building, run the following in PowerShell. The UI test opens temporary windows and uses a separate layout.

```powershell
$p = Start-Process .\PmcGroup1.exe -ArgumentList studio-test -PassThru -Wait
$p.ExitCode
Get-Content .\studio-run.log -Tail 14
```

A successful test exits with 0 and logs CHECK PASS. It checks gallery rendering, data compatibility, layer transforms, grouping, undo, saving and reloading, edge motion, placement and layout persistence. The designer test writes synthetic DIY-*.png previews beside the executable. The optional sensors and chat-check modes query the actual machine.

## Data and limitations

Layout, widget files and diagnostic logs stay beside the executable. Keep those files private. The desktop editor can show the local wallpaper. Hardware support varies by driver. Desktop FPS measures observed updates and can read zero on an idle desktop. Some built-in content is illustrative.

The ChatGPT and Codex cards can use the installed local client and session data to show available quotas, usage and pending requests. Direct responses require a compatible shared connection. When this is unavailable, use the original app. The gallery illustrations use synthetic data.
