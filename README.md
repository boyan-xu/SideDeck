# SideDeck

[MIT License](LICENSE) · 本项目采用 MIT 开源协议。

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

默认 **1 : 1** 以当前区域点击添加、按设计尺寸放置为准。左上显示面板像素大小。改用其他格数、区域或手工拖到更远的格子，可能触发工作区适配。**放大编辑** 只放大视图。Ctrl + 滚轮切换，Ctrl + 0 回到实尺寸，空格或点 **预览** 查看无选框效果。方向键微调，Shift 加速，Ctrl + 点击多选，Ctrl + D 复制。保存后自动打开「我的组件」。

在布局编辑器用 Ctrl + F 搜索，Esc 先清空搜索。点 **撤销布局** 或按 Ctrl + Z 可撤销最近一次添加、移除、移动、改尺寸或切换网格，关闭布局编辑器后失效。在面板详情或添加页按 Esc 返回，待处理浮窗中按 Esc 先停听写，再隐藏。选择选项后可点「恢复输入」找回输入草稿，草稿只在当前进程内保留。

### 设计参考

- [Widgetsmith FAQ](https://widgetsmith.app/widgetsmith-faq) 将样式选择、外观和主屏放置分开。SideDeck 保存定义，用户选择放置区域。
- [KWGT 尺寸指南](https://docs.kustom.rocks/docs/faq/faq_kwgt/) 区分外部格子和内部图层比例。SideDeck 根据最终区域预估大小，放大编辑不改图层数据。
- [Widgy 功能与版本记录](https://apps.apple.com/gb/app/widgy-widgets-home-lock-watch/id1524540481) 介绍图层、数据源、尺寸变量和撤销。SideDeck 用点击选层、拖动调整、拖入绑定和键盘微调配合桌面操作。这些参考来自公开文档，未在手机上实测。
- [SimHub Dash Studio 操作演示](https://github.com/SHWotever/SimHub/wiki/Dash-Studio---Creation-Tutorial) 先放进度条，再从属性中选择数值。SideDeck 将选择器放在元素的数值上，点击读数就能换数据。
- [AIDA64 SensorPanel 图文手册](https://www.aida64.com/user-manual/sensorpanel/designing-new-panel) 将数据和外观参数分开。SideDeck 使用示例读数、滑杆和色块，常用操作可以全程用鼠标完成。

- [Grafana Canvas](https://grafana.com/docs/grafana/latest/visualizations/panels-visualizations/visualizations/canvas/) 介绍编辑数值、对齐线和图层右键菜单。SideDeck 拖动时可吸附到卡片中心或其他元素边缘。
- [Elgato Stream Deck](https://help.elgato.com/hc/en-us/articles/33589587352337-Elgato-Stream-Deck-Download-and-use-Plugins) 以拖放到格子和编辑选中项为主。SideDeck 在已放置的自定义卡片上提供铅笔入口。

### 鼠标对齐

拖动已有元素、从下方拖入新元素或拖白点改大小时，靠近其他图层的边缘或中心会自动吸附。橙色虚线标出对齐位置，横竖可以同时出现。松开鼠标保留位置，继续拖远即可脱离，按 Esc 取消。虚线只在拖动时出现，不会保存到卡片。对齐以图层选框为准。

### 只用鼠标做一张 GPU 仪表卡

1. 选 **1 × 1**，点下方的 **圆环**。卡片里会同时出现圆环和百分比。
2. 点环中的数字，在右边移到 **GPU 占用** 上试看，点击后生效。只有适用于当前元素的数据会出现在列表里。点 **隐藏数字** 可以只显示圆环。
3. 拖动圆环或边框白点调整位置和大小，点色块改颜色。点 **居中** 对齐。要放独立读数，可点空卡上的 **＋** 或选下方 **数值**。在右侧图层列表点名称可以选中被遮挡的元素，点 **＋** 多选后一起移动或组合。
4. 点 **更换样式** 可以保留同一个读数切换图形。点 **预览** 隐藏选框。
5. 新卡可点 **保存并添加到面板**，再点 **完成**。也可以只点 **保存到组件库**，之后从「我的组件」拖到边缘网格。要重编，在布局编辑器点已放置卡片右上角的铅笔。保存会更新同一设计的所有实例。

点空白处或右侧 **画布** 可选背景色和模板。模板会替换当前草稿，可撤销。旧版模板通过 **代码** 或搜索 **写代码** 打开。自定义文字可以用键盘输入，默认名称可直接保存。

![Select a live reading for the gauge](docs/data.png)

![Wide quota widget example](docs/quota.png)

The canvas supports 1 × 1, 2 × 1 and 2 × 2 designs. Select a source to see compatible templates. Drop data into an empty area to create a value, or onto a compatible layer to bind it. The editor and gallery use sample hardware and account readings. Placed cards use shared collectors. Missing or expired readings show a dash. Network latency requires the existing manual gateway measurement switch in the network detail view. Quotas reflect the windows reported by the local ChatGPT / Codex client. They do not represent separate allowances for each app.

See [the visual widget format, original XML format and import commands](skills/sidedeck-widget/SKILL.md), [dual rings](skills/sidedeck-widget/assets/rings.widget) and [the original template](skills/sidedeck-widget/assets/pulse.widget). To install the skill, copy the sidedeck-widget folder into your Codex skills directory and invoke it with `$sidedeck-widget`.

The chart choices draw on [Grafana bar gauges](https://grafana.com/docs/grafana/latest/visualizations/panels-visualizations/visualizations/bar-gauge/) and [Highcharts angular gauges](https://www.highcharts.com/docs/chart-and-series-types/angular-gauges). SideDeck draws its own shapes with WPF.

## Codex 待处理浮窗

![Offline reply draft with an explicitly selected option](docs/reply.png)

有待处理问题时，点选项会出现绿色勾选。支持自由回答的问题提供 **键盘** 和 **语音**。点语音后才会调用 Windows 本地听写，再点停止结束。识别出的文字可以修改。选择其他答案会替换已有草稿。切换问题、隐藏浮窗或达到 60 秒会停止听写。浮窗内的草稿只保存在内存中。

- 看到 **发送回答** 表示原会话已共享可回复的请求。核对内容后再发送，通道写入和原会话处理是两个状态。
- 看到 **复制回答并打开 Codex** 表示没有直发。点击会把回答写到系统剪贴板并打开 Codex。请找到相同的原问题，粘贴或选中对应选项后确认发送。剪贴板内容可能保留在系统历史中。
- 选项、语音和键盘均不自动发送。授权请求仍使用独立的确认流程。遇到敏感输入、过期或无法核实的请求，请在原应用处理。

The optional `speech-test` mode sends a synthetic sentence through the installed System.Speech dictation engine in memory. It does not activate the microphone. Availability depends on installed recognition languages and the selected audio device. The live transport checks thread and request identity. A resolved event may indicate either a response or cancellation. See [Codex App Server](https://developers.openai.com/codex/app-server/).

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
