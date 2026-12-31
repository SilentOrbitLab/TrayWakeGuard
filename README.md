# Tray Wake Guard

一个独立开发的 Windows 中文托盘工具。检测到兼容的 ChatGPT 桌面进程时，它向系统申请阻止空闲睡眠。进程全部退出后自动释放请求，显示器可以按原设定熄灭。本项目与 OpenAI 无隶属或赞助关系，代码由 AI 辅助编写。

## 运行环境

- Windows 11 x64、.NET Framework 4.8、Windows Forms。未验证其他平台。
- 当前版本支持 Microsoft Store 包系列名 `OpenAI.Codex_2p2nqsd0c76g0` 下的 `app\ChatGPT.exe`。包系列名是应用标识，版本号不参与匹配。其他包、网页版和独立命令行进程不会触发。
- 本工具只读取当前 Windows 会话中的进程信息和电池状态，不读取对话、账号、浏览器数据或按键。日常运行无需联网或管理员权限。

## 从源码构建

在项目根目录打开 PowerShell，检查构建脚本后运行下列命令。

```powershell
.\build.ps1
.\dist\TrayWakeGuard.exe
```

脚本使用系统自带的 64 位 C# 编译器，生成图标、主程序和独立测试程序。无需下载 NuGet 包。构建不会自动安装。

## 使用与卸载

初次运行选「是」安装到当前用户的 `%LOCALAPPDATA%\Tray Wake Guard` 并登记登录启动，选「否」仅本次运行，选「取消」退出。左键单击月亮图标切换防睡眠，右键查看状态和管理启动项。关闭窗口后应用可能继续驻留托盘，完全退出目标进程后请求才会解除。

绿勾表示请求已提交，灰圈表示等待目标，黄色表示暂停或低电量，红色表示发生错误。安装版使用当前用户 Run 键下的 `TrayWakeGuard` 项及 `HKCU\Software\TrayWakeGuard` 下的暂停设置。

右键选择「卸载 Tray Wake Guard…」。卸载时用普通权限的 Windows PowerShell 等待程序退出，核对文件哈希并移除安装副本。仅移除本工具的设置、匹配的启动项以及空的安装目录。

## 工作原理与限制

每约两秒检测一次。找到目标后复用其进程句柄，退出后再扫描同一会话有无其他匹配进程。只通过 PowerCreateRequest 和 PowerSetRequest 使用 SystemRequired，释放时调用 PowerClearRequest 并关闭句柄。程序不模拟输入，不修改电源计划，不阻止用户主动睡眠或关机。

使用电池且电量降到 5% 或以下，或系统报告危急电量时暂停。根据[微软的 PowerSetRequest 说明](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-powersetrequest)，在使用电池的现代待机系统中，超过睡眠超时时间 5 分钟后，Windows 会终止这类请求。长任务建议接通电源。

## 如何复测

1. 编译后运行 `test\Lifecycle.exe`，用专用测试进程检查多进程退出、重开以及释放请求。运行 `test\InstallTest.exe` 可在独立目录和测试注册表键中验证安装、偏好、卸载。测试不写入正式登录启动项。
2. 打开桌面应用，启动本工具的试用模式。在管理员终端中只读运行 `powercfg /requests`，检查本工具是否仅出现在 SYSTEM 下。
3. 最小化应用，再关闭到托盘，确认请求仍在。完全退出应用，稍等约两秒再查，请求应消失。重开后请求应恢复。仅退出本工具时也应解除请求。

分享诊断结果前请遮盖设备路径、账户名以及与本工具无关的进程信息。