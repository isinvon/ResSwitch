# ResSwitch 1.5.4 源码包

托盘常驻的 Windows 分辨率快切工具，单文件便携 exe（无安装、无服务、无驱动、无注入）。

## 文件

| 文件 | 说明 |
| --- | --- |
| `ResSwitch.cs` | 主程序（原 `ResSwitch2.cs`）：WinForms 自绘 UI、托盘、ini 配置、模式枚举与切换 |
| `NvDisplay.cs` | NVAPI 封装（原 `nvapi_disp.cs`）：创建 / 保存 / 删除自定义分辨率 |
| `app.manifest` | PerMonitorV2 DPI 感知 + Common-Controls v6，解决 140% 缩放下字体发糊 |
| `ResSwitch.ico` | 多尺寸图标（16/20/24/32/40/48/64/128，32bpp DIB），蓝底圆角 + 白 R |
| `gen_icon.cs` | 图标生成器源码，`csc /r:System.Drawing.dll gen_icon.cs` 后 `gen.exe out.ico` |
| `build.ps1` | 一键编译脚本 |
| `README.md` | 本文件 |

## 编译

```powershell
.\build.ps1
# 或手动：
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe `
  /platform:x64 /optimize /codepage:65001 /win32icon:ResSwitch.ico /win32manifest:app.manifest `
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /out:ResSwitch.exe ResSwitch.cs NvDisplay.cs
```

`/platform:x64` 必须带：NVAPI 入口是按 x64 指针取的，AnyCPU 在某些环境下会取不到函数。

## 关键实现点

- **DPI**：`app.manifest` 声明 PerMonitorV2；`T.UI = Graphics.DpiX / 96f`，所有坐标经 `T.Z()` 缩放，窗体 `AutoScaleMode.None`，列表双缓冲 + 每行先铺底色，避免半透明叠加造成“字糊/高亮不消失”。
- **圆角与阴影**：`CreateParams.ClassStyle |= CS_DROPSHADOW(0x20000)` 得到轻投影；`OnHandleCreated` 调 `DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE=33, ROUND=2)`（Win11 原生圆角），同时用 `Region` 兜底裁圆角并随 `OnResize` 更新。
- **图标统一**：exe 用 `/win32icon` 内嵌多尺寸 ico；运行时优先读同目录 `ResSwitch.ico` 赋给 `Form.Icon`，托盘 `NotifyIcon.Icon` 复用同一个 `Icon`，任务栏/任务管理器取自 exe 资源，三处一致。
- **自定义分辨率**：`NVAPI` 通过 `nvapi_QueryInterface` 取函数指针，流程为
  `NvAPI_DISP_GetTiming`（先取标准时序，失败再用 3 组 CVT/GTF 公式自算）→
  `NvAPI_DISP_TryCustomDisplay` → `NvAPI_DISP_SaveCustomDisplay`。
  注意 `NV_TIMING_INPUT` 结构体为 32 字节、version 必须是 `32 | (1<<16)`。
  `SaveCustomDisplay` 会立刻把显示切过去，所以「只创建不切」的实现是：创建后立刻用
  `ChangeDisplaySettingsEx` 切回原分辨率。
- **切换**：`EnumDisplaySettingsEx` 枚举本机模式，`ChangeDisplaySettingsEx` 提交；目标不存在时先 NVAPI 创建再提交，创建失败才退到「最接近的尺寸」。
- **托盘**：`--tray` / 双击常驻；自启动写 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\ResSwitch`（值 `"<exe>" --boot`），无需管理员；单实例用 Mutex + `FindWindow` 唤出已有窗口。

## 1.5.4 变更

- 气泡图标：`ShowBalloonTip(..., ToolTipIcon.Info)` 是让 shell 画系统「信息」图标，三处调用全改成 `ToolTipIcon.None`，改由应用身份取图标。
- 应用身份：`Native.SetCurrentProcessExplicitAppUserModelID("ResSwitch.Tray.1")`，并在 `HKCU\Software\Classes\AppUserModelId\ResSwitch.Tray.1` 写 `DisplayName` / `IconUri`（已有且相同就不重复写）。Win11 的通知图标、任务栏分组、任务管理器识别都依赖 AUMID，缺了它只能用通用占位图标。
- 版本资源：新增 `AssemblyInfo.cs`（参与编译），exe 带 VS_VERSIONINFO，`FileVersion=1.5.4`、`ProductName=ResSwitch`；任务管理器名称列不再是裸文件名。

## 1.5.3 变更

- `OpenWindow()` 拆成两段：`!Enabled`（有模态确认框）→ 直接 return；`Visible && Normal`（窗口已开着）→ 只 `SetForegroundWindow + Activate` 后 return，**不再 `Reload()` / `BuildTrayMenu()`**；真正从托盘或最小化恢复时才读 ini 的 `defaultN` 并 `Reload()`。
- 原来每次点托盘都 `Reload()`，而 `Reload()` 会 `list.Items.Clear()` 再重填并把选中行重置到当前分辨率那一行，所以表现为列表闪烁 + 选中行被抢走。
- 实测：窗口已开时连点 10 次托盘，`SelectedIndex` 从手动选的第 2 行保持不变（旧行为会被重置），10 次调用总耗时 0 ms。

## 1.5.2 变更

- 根因：`BuildTrayMenu()` 只在 `BuildTray()`、`OpenWindow()` 和三个勾选项里调用，托盘里点预设只走 `ApplyMode()`，菜单不重建 → 头部「当前 …」和「还原 …」一直是开机时的状态（初始分辨率下本来就该禁用，所以切完也还是灰的）。
- 修复分两层：①每次应用/还原后立即 `BuildTrayMenu()`；②`trayMenu.Opening` 挂 `RefreshTrayMenuState()`，只做**原地刷新**（`Reload()` 后改 head 文本、每条预设的 `Checked/Enabled`、还原项的文本与可用性、自启动相关勾选），不清空 `Items`，避免正在弹出时把集合清掉。
- 窗口里的「添加 / 删除 / 重置」结束处补 `BuildTrayMenu()`，托盘预设列表即时同步。
- 实测：托盘切到 1440×1600 → 还原项变可用、头部 1440、对应行打勾；还原回 2560×1600 → 还原项重新禁用；外部改分辨率后不重建菜单、仅触发 Opening 刷新，同样能自愈。

## 1.5.1 变更

- 托盘菜单新增勾选项「开机启动后显示窗口」（`showOnBoot`，默认 0）：仅在 `IsAutostartOn()` 时可用，点击取反 → `SaveConfig()` → 重建菜单，并在状态条提示。
- 自启动写入值由 `--tray` 改为 `--boot`；`Program.Main` 解析 `--boot` 得 `bootStart`，`MainForm(showWindow, bootStart)` 在 `LoadConfig()` 之后 `if (bootStart) startVisible = showOnBoot;`，即「开机拉起听 ini、手点 exe 一律静默」。单实例分支追加 `if (bootStart && !showWindow) return;`，已运行时不再抢前台。
- **静默启动的关键修复**：`Application.Run(Form)` 会强制 `Visible=true`，所以新增 `OnShown` 覆盖——`if (!startVisible) { Opacity = 0; Hide(); Opacity = 1; }`，用一帧透明过渡挡住闪框。实测矩阵：`--boot`+`showOnBoot=0` 不可见、`--boot`+`1` 可见、`--window` 可见、双击无参不可见。

## 1.5.0 变更

- 原始分辨率不是写死：首次启动读取并写入 ini 的 `initialW/initialH`；启动时若该尺寸不在本机 `EnumDisplaySettings` 列表里（换机器、换驱动），自动重新读取一次。`btnRestore` 文案每次 `Reload()` 都从 `initialW/initialH` 刷新。
- 启动应用上次分辨率前先比较：`lastW/lastH` 与当前一致就跳过，不再无意义调用 `ChangeDisplaySettingsEx`。
- `NumBox` 下限放到 100 以便捕捉用户输入，`Leave` 时若 < 600 用 `RsDialog.Warn` 提示并改回 600；`AddOrCreate`、`ApplyMode` 各有一道 600 拦截。
- `DrawRow`：`active`（`m.Same(current)`）用 `T.Active`（#1C9E58）实心点 + `T.ActiveSoft`（#E9F8EE）行底色；无效条目（宽或高 < 600）文字灰、右侧橙色标注「宽高需 ≥ 600，已禁用」。
- ini 结构：新增 `defaultN` 段（用户可编辑，重置目标）+ 完整中文注释；`ReadDefaultsFromIni()` 在启动、打开窗口、重置前、写盘前各同步一次，避免覆盖用户手改。
- `RsDialog`（新增，`FormBorderStyle.None` + 圆角 Region + 白底描边）：`Confirm()` / `Warn()` 两种，高度按 `TextRenderer.MeasureText` 动态算，`删除`、`重置`、低值提示、无效条目提示都用它。

## 1.4.4 变更

- `NumBox` 下限统一为 600：`numW = NumBox(600, 7680, …)`、`numH = NumBox(600, 4320, …)`；`AddOrCreate` 里再加一道 `w < 600 || h < 600` 的拦截，状态条提示「宽和高都不能低于 600」。

## 1.4.3 变更

- 「删除」按钮 `DeleteSelected()`：先 `NvDisp.ListCustom()` 判断该尺寸是否在驱动里；在则切走（初始分辨率优先，其次任一非本条的默认预设）→ `NvDisp.DeleteCustom(w,h)` → 失败时 `RevertTrial()` 重试 → 再失败切走重试；最后才从 `presets` 移除并 `SaveConfig()`，状态条带「已从显卡驱动移除 / 删不掉原因」。
- 切走是必须的：当前正使用该模式时 `NvAPI_DISP_DeleteCustomDisplay` 必返回 -1。
- 新增 CLI `--delpreset WxH`（`Program.DeletePreset`）：当前在该模式上就先切到面积最大的其他模式，再删；成功后把 `ResSwitch.ini` 里相同尺寸的 presetN 行去掉。便于脚本化清理。

## 1.4.2 变更

- 「重置」= `ResetToDefaults()`：先用 `NvDisp.ListCustom()`（`NvAPI_DISP_EnumCustomDisplay`，0xa2072d59）拿到驱动里的自定义分辨率清单，循环删除「不在五项默认里」以及「重复的默认项」，用 `NvDisp.DeleteCustom()`（`NvAPI_DISP_DeleteCustomDisplay`，0x552e5b9b，签名 `(NvU32 *pDisplayIds, NvU32 count, NV_CUSTOM_DISPLAY *pCustDisp)`）执行。
- 删除失败（返回 -1）时先 `NvDisp.RevertTrial()`（`NvAPI_DISP_RevertCustomDisplayTrial`）再重试，仍失败则跳过并记入状态条。
- 五项默认按「驱动自定义清单里是否存在」判断（不能用 `EnumDisplaySettings`，时序删掉后 OS 模式列表还有残留），缺失则 `NvDisp.Create()` 补建。
- 结束前把显示切回 `initialW/initialH`，因为驱动在删除时序后可能自己换模式。

## 1.4.1 变更

- 顶部「当前分辨率」标签与底部状态行加高到 26 / 22 逻辑像素并垂直居中，取消 `AutoEllipsis`，长文案整行显示不截断。
- 预设列表最多绘制 5 行（`FitWindow` 里 `rows = clamp(count, 3, 5)`），超出走 ListBox 自带纵向滚动。
- 窗体淡入淡出 + 位移动效：`StartAnim(bool show)` 用逐帧推进（`Opacity` / `Top` + `Application.DoEvents()`，ease-out cubic，约 150ms 淡入 / 110ms 淡出），不依赖 `WM_TIMER`，避免低帧率跳帧；`animating` 标志防止重入。

## 命令行

```
ResSwitch.exe 1568x1600            切换（0 成功 / 1 失败）
ResSwitch.exe --create 1728x1600   只创建（0 成功 / 2 失败）
ResSwitch.exe --nearest 1800x1600  切到最接近
ResSwitch.exe --dumpmodes          导出模式列表
ResSwitch.exe --window             启动即开窗
```

## 已知限制

- 驱动的自定义分辨率条目数有上限，创建新尺寸可能挤掉更早的自定义项；再次「应用」会自动重建。
- 自定义时序受面板能力限制，超出面板/带宽的尺寸会被驱动拒绝并给出错误码。
- 仅 NVIDIA 平台支持“程序内创建分辨率”。
