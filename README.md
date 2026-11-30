# ResSwitch

极轻量的 Windows 常驻托盘分辨率快切工具。单文件便携 exe，无安装、无服务、无驱动、无进程注入。

- 托盘右键一键切到预设分辨率
- 不依赖 NVIDIA 控制面板，直接用 NVAPI 创建 / 删除自定义分辨率
- 「还原」按钮一键回到这台电脑的原始分辨率
- 开机自启可配：静默驻留托盘，或开机后直接弹窗
- 整个程序只有一个 exe（约 160 KB）+ 一个 ini

> 需要 NVIDIA 显卡（创建自定义分辨率走 NVAPI）。纯用户态调用，和腾讯 ACE（无畏契约）等反作弊不冲突。

## 下载

到 [Releases](https://github.com/isinvon/ResSwitch/releases) 下载最新版：

| 文件 | 说明 |
| --- | --- |
| `ResSwitch-portable.zip` | 解压即用：`ResSwitch.exe` + `ResSwitch.ico` + `README.txt` |
| `ResSwitch-source.zip` | 同版本的源码包（带一键编译脚本） |

解压到任意目录，双击 `ResSwitch.exe` 即可，默认静默驻留托盘。

## 使用

1. 双击 `ResSwitch.exe` → 藏在托盘，不弹窗口。
2. 左键托盘图标 → 主界面；右键托盘图标 → 菜单。
3. 主界面：上半区是预设列表（单击选中 → 「应用」，或双击直接切），下半区是宽 × 高输入框和「添加到列表 / 应用 / 删除 / 重置」。
4. 「添加到列表」会真的在显卡驱动里创建这个分辨率（约 1 秒，屏幕可能闪一下），创建完自动切回原分辨率，只把尺寸加进列表。
5. 正在使用的那条预设显示绿色圆点 + 浅绿底；「还原 W × H」在已经是原始分辨率时自动禁用。

宽和高都不得低于 600，低于会被拦下并提示（ini 里低于 600 的默认预设会被标灰禁用）。

## 配置文件

与 exe 同目录的 `ResSwitch.ini`（UTF-8），所有键值都带中文注释，删掉它 = 恢复出厂设置。

| 键 | 含义 |
| --- | --- |
| `initialW` / `initialH` | 这台电脑的原始分辨率，首次启动自动读取，换机器会自动重取 |
| `lastW` / `lastH` | 上一次应用的分辨率 |
| `applyOnStart` | 启动时是否应用上次分辨率 |
| `showOnBoot` | 开机自启拉起时是否弹出主窗口（1 弹窗 / 0 静默） |
| `default0..N` | 「重置」的目标预设，可自由改条数和尺寸 |
| `preset0..N` | 当前预设列表快照（程序维护） |

开机自启写在 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\ResSwitch`，不需要管理员权限。

## 命令行

```text
ResSwitch.exe 1568x1600              切到这个尺寸（0 成功 / 1 失败）
ResSwitch.exe --create 1728x1600     只在驱动里创建，不切换（0 成功 / 2 失败）
ResSwitch.exe --delpreset 1728x1600  从驱动删掉这个自定义分辨率并从预设移除
ResSwitch.exe --nearest 1800x1600    切到最接近的可用尺寸
ResSwitch.exe --dumpmodes            导出全部模式到同目录 ResSwitch-modes.txt
ResSwitch.exe --window               启动并直接打开窗口
ResSwitch.exe --boot                 模拟开机自启动拉起（是否弹窗看 ini 的 showOnBoot）
```

## 从源码编译

只需要 Windows 自带的 .NET Framework 4.x 编译器，不需要 Visual Studio：

```powershell
cd src
.\build.ps1
```

或手动：

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe `
  /platform:x64 /optimize /codepage:65001 `
  /win32icon:ResSwitch.ico /win32manifest:app.manifest `
  /r:System.Windows.Forms.dll /r:System.Drawing.dll `
  /out:ResSwitch.exe ResSwitch.cs NvDisplay.cs AssemblyInfo.cs
```

`/platform:x64` 必须带：NVAPI 入口是按 x64 指针取的。

## 实现要点

- **UI**：WinForms 全自绘（圆角、轻投影、自绘按钮与列表），PerMonitorV2 DPI 感知，所有坐标按 DPI 缩放。
- **自定义分辨率**：`nvapi_QueryInterface` 取函数指针，`NvAPI_DISP_GetTiming` → `TryCustomDisplay` → `SaveCustomDisplay`；枚举/删除用 `NvAPI_DISP_EnumCustomDisplay` / `NvAPI_DISP_DeleteCustomDisplay`。这两个结构体首 4 字节的 `version` 必须是 `144 | (1<<16)`，否则返回 `-9`（INCOMPATIBLE_STRUCT_VERSION）。
- **当前正在使用的模式删不掉**，要先切走；被驱动留在「试应用」状态的条目要先 `RevertTrial()` 再删。
- **切换**：`EnumDisplaySettingsEx` 枚举本机模式，`ChangeDisplaySettingsEx` 提交；目标不存在时先用 NVAPI 创建。
- **应用身份**：启动时 `SetCurrentProcessExplicitAppUserModelID` 并在 `HKCU\Software\Classes\AppUserModelId\ResSwitch.Tray.1` 注册图标，这样 Win11 的通知、任务栏、任务管理器才会用它自己的图标。

## 许可

未附带开源许可证，保留所有权利。需要其它授权方式请开 issue 联系作者。
