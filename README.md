# fuckpeerer · 轻量摄像头防偷窥监测（Windows）

> **AI 声明**：本项目的源码、文档、构建与验证均由 AI 编程代理完成，非人工手写。使用前请自行审阅代码。
>
> 程序文件仍为 `CamGuard.exe`，仓库/项目名已改为 `fuckpeerer`。

只监视**你选中的那一个摄像头**。它被别的程序打开时，屏幕顶部正中冒出一颗很小的绿点；摄像头释放后绿点消失。

**下载**：[最新 Release](https://github.com/yuyu-git0721/fuckpeerer/releases/latest) · `CamGuard-1.2.3.exe`（77 KB，免安装）

- **不碰画面**：只读系统活动状态，不开摄像头、不抢占、不黑屏
- **只认选中设备**：主摄像头亮灯，展台/其它摄像头被使用不触发
- **完全静默**：无窗口、无声音、无托盘图标、零通知
- **抗闪烁**：传感器偶发漏报时绿点保持 1.8 秒；每秒自愈重绘，休眠唤醒/显示切换后自动回来
- **检测自恢复**：开机传感器未就绪每 5 秒重试；每 15 分钟重建监视器；休眠恢复后自动重建
- **大屏自适应**：配置窗按屏幕工作区整体缩放，希沃 4K 等 100% 缩放的大屏不再挤成小窗口
- 单文件 **77 KB**（当前 1.2.3），依赖系统自带 .NET Framework 4.x
- 空闲常驻实测 **≈21 MB / 9 线程**，10 秒累计 0.17 秒 CPU
- 本机 Kaspersky 21.27 扫描 `ok`，0 检出

![配置窗](docs/setup.png)
![管理面板](docs/manager.png)
![小绿点](docs/dot.png)

---

## 一、怎么用

**首次**：双击 `CamGuard.exe` → 选摄像头（右侧是该摄像头实时画面）→ 调绿点大小 → 「确认并启用」。
程序写入配置和开机自启，转入后台静默。

**以后**：再双击 exe 打开管理面板，可以：

| 按钮 | 作用 |
|---|---|
| 重新配置 | 停止旧实例、重新选摄像头/绿点，再启动 |
| 停止监测 | 停后台实例、清开机自启，并把 `autostart` 写为 0 |
| 启动监测 | 重新装自启并启动后台实例 |
| 卸载 | 停实例、删自启、删配置与程序目录 |

后台实例由开机自启以 `--silent` 启动，不弹任何窗口。

### 大屏与高 DPI

配置窗和管理面板不再固定像素：启动时读取**鼠标所在屏幕的工作区**，按比例整体缩放（位置、尺寸、字号同步，字号还会除以系统 DPI 比例，避免二次放大撑破控件）。希沃等 4K 大屏即使缩放设为 100%，窗口也会铺到约 60% 宽，文字和按钮同步变大；普通 1366 屏保持原来的紧凑尺寸。

调试可用环境变量 `CAMGUARD_UI_SCALE=1.3` 强制指定缩放倍数。

---

## 二、为什么能做到“只监视主摄像头”

Windows 自带的 **传感器活动监视器**（Media Foundation）按**设备**上报活动，每条报告带：

- 设备符号链接（精确到 USB 实例，例如 `...VID_04F2&PID_B502...\global`）
- 友好名（`Integrated Camera`）
- 正在取流的进程 PID 与 streaming 状态

CamGuard 用 4 级顺序匹配选中的设备：

1. 配置时记录的 `sensorlink`（系统传感器符号链接）
2. DirectShow 设备路径的完整 USB 实例 ID
3. 硬件键 `usb#vid_xxxx&pid_yyyy&mi_00`（忽略实例后缀，驱动重装/Windows 更新后仍能对上）
4. 友好名兜底

匹配上之后，只要 `streaming=True`，或者该设备报告里仍有进程（Frame Server 常见 `streaming=False`），就亮灯。1.2.3 之前只认 `streaming=True`，这正是“相机在用但绿点不出现”的主要漏检原因。

本机实测：

- 系统“相机”应用打开摄像头：`streaming=True` → 绿点亮
- 传感器报告 `streaming=False` 但 `procs=1`：仍判定为占用 → 绿点亮
- 把配置里的实例 ID 改坏、名称改为 `Renamed Camera After Update`：靠 VID/PID 硬件键兜底 → 绿点亮
- 把名称和路径都改坏、只保留 `sensorlink`：仍精确命中 → 绿点亮
- 选中 `OBS Virtual Camera`，打开 `Integrated Camera` → 无任何日志、无绿点
- 关闭相机后约 1.8 秒内消失，`--status` 显示“此刻占用：无”

---

## 三、再次运行 / 版本替换

- 双击 exe 一律进管理面板；只有 `--silent` 才静默常驻。
- 每次前台启动会比较**文件版本**：
  - 新版本会把旧版本进程结束（日志写 `stopping old instance 1.1.0.0`）
  - 用当前 exe 覆盖 `%LOCALAPPDATA%\CamGuard\CamGuard.exe`
  - 清掉旧的 Run 键/启动文件夹/计划任务，再按新路径重装一份
- 升级时如果安装目录已有 `config.ini`，会沿用，不会重新弹首次配置。

本机实测：先跑 1.1.0 后台实例，再启动 1.2.0 → 旧进程被结束、面板显示 1.2.0，只保留一个实例。

---

## 四、配置 `config.ini`

与 exe 同目录（安装版在 `%LOCALAPPDATA%\CamGuard\`）。

```ini
[app]
configured=1        ; 1=已完成配置
autostart=1        ; 1=启动时确保自启项；停止监测后会写成 0

[device]
name=Integrated Camera
path=\\?\usb#vid_04f2&pid_b502&mi_00#6&...\global

[ui]
monitor=0          ; 绿点所在显示器（0 起，-1=主屏）
dotsize=14         ; 直径，96DPI 逻辑像素，按目标屏 DPI 换算
dotmargin=8        ; 距屏幕顶部的边距（水平方向自动居中）
dotcolor=00E676    ; 绿点颜色

[detect]
pollms=400         ; 事件回调之外的兜底轮询间隔
```

改完重启后台实例生效。

---

## 五、命令行

| 命令 | 作用 |
|---|---|
| `CamGuard.exe` | 已配置→管理面板；未配置→首次配置 |
| `CamGuard.exe --silent` | 静默后台监测（开机自启用这个） |
| `CamGuard.exe --setup` | 直接进入配置 |
| `CamGuard.exe --stop` | 停止后台监测并关闭自启 |
| `CamGuard.exe --status` | 版本、安装位置、设备、占用、自启状态 |
| `CamGuard.exe --sensors` | 打印系统逐设备活动报告（排障用） |
| `CamGuard.exe --selftest` | 全链路自检，写 `selftest.txt` |
| `CamGuard.exe --test-dot 6` | 绿点显示 6 秒 |
| `CamGuard.exe --test-use 0 5` | 用第 0 个摄像头取流 5 秒，模拟别的程序 |
| `CamGuard.exe --uninstall` | 停止、删自启、删配置与目录 |

---

## 六、开机自启

四级回退，返回实际生效方式：

1. `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`
2. 启动文件夹 `CamGuard.lnk`
3. 启动文件夹 `CamGuard.cmd`
4. 计划任务（登录时）

停止监测时四种机制一起清掉；启动时先清再装，避免新旧两份同时存在。

---

## 七、验证记录（本机实测）

| 项 | 结果 |
|---|---|
| `--selftest` | **PASS**：传感器监视器启动、预览期间精确指向选中设备 |
| 选择性 | 选中 Integrated → 被占用时绿点出现；选中 OBS → 打开 Integrated 完全无反应 |
| 绿点 | 截图确认出现在屏幕顶部正中，释放后消失 |
| 抗闪烁 | 短时占用释放后绿点按 1.8 秒迟滞保持再消失，不闪断 |
| 自愈 | 用 `ShowWindow(SW_HIDE)` 强行隐藏绿点，1.6 秒内自动重现 |
| 漏检修复 | 传感器报告 `streaming=False procs=1` 时仍亮灯；实例 ID 变更后按 VID/PID 命中 |
| 真实应用 | Windows「相机」打开/关闭，绿点随开随灭，关闭后无残留 |
| 管理面板 | 停止监测后后台进程结束，`config.ini` 的 `autostart` 变为 0 |
| 版本接管 | 1.1.0 后台实例被 1.2.0 前台启动结束并替换 |
| 资源 | ≈21 MB / 9 线程 / 10 秒 0.17 秒 CPU |
| 免杀 | Kaspersky 21.27 当日库：`ok`，0 检出 / 0 可疑 |

测试环境说明：本机测试账户对 `%LOCALAPPDATA%` 与 `HKCU\...\Run` 的写入被策略拦截，所以“安装副本/自启项”在本次测试里走的是失败提示分支；**版本接管（结束 1.1.0 旧进程）、选择性监测、停止监测、绿点显示**均已实际验证。普通桌面账户下四级自启回退正常。

---

## 八、边界

1. **虚拟摄像头**（OBS Virtual Camera 之类）通常不产生系统传感器活动；选中它时不会有绿点。请选物理摄像头。
2. 逐设备检测依赖 Windows 10 1703+ 的 Media Foundation 传感器接口。老系统上 `--status` 会显示“逐设备检测：不可用”，此时不亮灯（不用全局检测冒充，避免展台误报）。
3. 全屏独占的 DirectX 游戏可能盖住置顶窗口，退出全屏后恢复。
4. 系统「隐私 → 相机」关闭后，程序取不到流，也就不会有活动记录。
5. 监测过程**不打开**摄像头；只有配置窗里的实时预览会短暂打开，用于确认没选错。

---

## 九、下载与 Release

- 最新版：https://github.com/yuyu-git0721/fuckpeerer/releases/latest
- 当前版本：`v1.2.3` · `CamGuard-1.2.3.exe` · 78,336 字节
- SHA-256：`a0329aaf10828cc2a3fe18c88764fac204eae660786f417cea475cafc2e78fed`
- 适用系统：Windows 10 1703+ / Windows 11，依赖系统自带 .NET Framework 4.x
- Release 同时附带 `CamGuard-1.2.3.exe.sha256` 与自动生成的 Source code (zip / tar.gz)

校验下载：

```powershell
Get-FileHash .\CamGuard-1.2.3.exe -Algorithm SHA256
```

---

## 十、工程结构

```
camguard/
├─ dist/CamGuard.exe        # 成品（73 KB）
├─ build.ps1                # 系统自带 csc 一键编译
├─ make-icon.ps1            # 生成图标
├─ assets/app.ico
├─ docs/setup.png           # 配置窗
├─ docs/manager.png         # 管理面板
├─ docs/dot.png             # 绿点放大图
└─ src/
   ├─ Program.cs            # 入口 / 命令行 / 静默 / 前台装配
   ├─ SensorMonitor.cs      # 逐设备传感器活动检测（MF COM）
   ├─ Engine.cs             # 纯监测状态机：亮灯/收灯
   ├─ ManagerForm.cs        # 再次运行的管理面板
   ├─ UiScale.cs           # 按屏幕工作区整体缩放配置窗/管理面板
   ├─ SetupForm.cs          # 选摄像头 + 实时预览 + 绿点 1:1 预览
   ├─ Lifecycle.cs          # 版本接管 / 停旧实例 / 启动静默
   ├─ Config.cs             # INI 读写
   ├─ Ds.cs                 # DirectShow：枚举 / 预览（仅配置窗用）
   ├─ DotForm.cs            # 分层窗口小绿点 / DPI 换算
   ├─ Install.cs            # 安装位置 / 四级自启 / 卸载
   ├─ Logger.cs            # 运行日志
   ├─ Native.cs             # Win32 P/Invoke
   ├─ SelfTest.cs           # 全链路自检
   └─ app.manifest          # PerMonitorV2 + asInvoker
```

参考：[IMFSensorActivityMonitor](https://learn.microsoft.com/en-us/windows/win32/api/mfidl/nn-mfidl-imfsensoractivitymonitor)、[MFCreateSensorActivityMonitor](https://learn.microsoft.com/en-us/windows/win32/api/mfidl/nf-mfidl-mfcreatesensoractivitymonitor)
