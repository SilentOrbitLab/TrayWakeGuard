# Tray Wake Guard 1.1

一个独立开发的 Windows 中文托盘工具。检测到兼容的 ChatGPT 桌面进程时，默认保持屏幕常亮并阻止系统因空闲睡眠。目标进程全部退出后，自动释放请求。本项目与 OpenAI 无隶属或赞助关系，代码由 AI 辅助编写。

## 直接安装，无需编译

[MIT License](LICENSE)　[Code signing policy](#code-signing-policy)　[Privacy policy](#privacy-policy)

**[下载 Windows x64 安装程序（v1.1.0）](https://github.com/SilentOrbitLab/TrayWakeGuard/releases/download/v1.1.0/TrayWakeGuard-1.1.0-win-x64.exe)**　[发布说明与 SHA-256 校验值](https://github.com/SilentOrbitLab/TrayWakeGuard/releases/tag/v1.1.0)

下载后双击 EXE，选「是」安装并随登录启动，选「否」仅本次试用。适用于 Windows 11 x64，需 .NET Framework 4.8。安装包未签名，Windows 可能提示未知发布者。请核对下载来源及文件校验值。

## 1.1 新增两种模式

右键托盘月亮图标选择模式。左键单击可暂停或恢复，暂停时选择模式不会自动解除暂停。安装版会记住选择。

| 状态 | 阻止空闲睡眠 | 阻止自动熄屏 |
| --- | --- | --- |
| 常亮模式（默认） | 是 | 是 |
| 省电模式 | 是 | 否 |
| 暂停、目标未运行或危急电量保护 | 否 | 否 |

常亮会增加耗电，离开电脑时请主动锁屏。工具不会解锁电脑，也不更改系统超时、合盖或强制锁屏策略。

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

绿勾表示请求已提交，灰圈表示等待目标，黄色表示暂停或低电量，红色表示发生错误。安装版使用当前用户 Run 键下的 `TrayWakeGuard` 项及 `HKCU\Software\TrayWakeGuard` 下的暂停和模式设置。

右键选择「卸载 Tray Wake Guard…」。卸载时用普通权限的 Windows PowerShell 等待程序退出，核对文件哈希并移除安装副本。仅移除本工具的设置、匹配的启动项以及空的安装目录。

升级已有安装时，请先退出旧版托盘程序，将编译后的 TrayWakeGuard.exe 替换到原安装目录并启动。若从未选择模式，升级后默认常亮。请勿同时运行两个不同名称的变体。

## 工作原理与限制

每约两秒检测一次。找到目标后复用其进程句柄，退出后再扫描同一会话有无其他匹配进程。通过 PowerCreateRequest 和 PowerSetRequest 申请 SystemRequired，常亮时另用独立句柄申请 DisplayRequired。切换到省电时只释放显示请求，解除时调用 PowerClearRequest 并关闭相应句柄。程序不模拟输入，不修改电源计划，不阻止用户主动睡眠或关机。

使用电池且电量降到 5% 或以下，或系统报告危急电量时暂停。根据[微软的 PowerSetRequest 说明](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-powersetrequest)，在使用电池的现代待机系统中，超过睡眠超时时间 5 分钟后，Windows 会终止这类请求。长任务建议接通电源。

## 如何复测

1. 编译后运行 `test\Lifecycle.exe`，用专用测试进程检查多进程退出、重开以及释放请求。运行 `test\InstallTest.exe` 可在独立目录和测试注册表键中验证安装、偏好、卸载。测试不写入正式登录启动项。
2. 打开桌面应用，启动本工具的试用模式。在管理员终端中只读运行 `powercfg /requests`，检查常亮模式下本工具是否同时出现在 SYSTEM 和 DISPLAY 下。切换到省电后只应出现在 SYSTEM 下，暂停时两处均不应出现。恢复常亮后继续。
3. 最小化应用，再关闭到托盘，确认请求仍在。完全退出应用，稍等约两秒再查，请求应消失。重开后请求应恢复。仅退出本工具时也应解除请求。

分享诊断结果前请遮盖设备路径、账户名以及与本工具无关的进程信息。

## Code signing policy

当前版本 v1.1.0 尚未签名。项目计划申请 SignPath Foundation 的免费开源签名支持。只有签名通过验证的版本才会在发布说明中标为已签名。

The current v1.1.0 installer is unsigned. We are seeking support from [SignPath Foundation](https://signpath.org/). The following credit applies only to future releases actually signed through that program.

> Free code signing provided by [SignPath.io](https://signpath.io/), certificate by [SignPath Foundation](https://signpath.org/).

[SilentOrbitLab](https://github.com/SilentOrbitLab) maintains the code, reviews contributions and is the designated signing approver. Changes from outside contributors require review before merging. Signing requires manual approval for each release, a verifiable build from the public repository and checks of the product name and version. Only the Tray Wake Guard application is eligible. Test executables and unrelated binaries are excluded.

## Privacy policy

Tray Wake Guard 在本机检查进程、应用包标识和供电状态，仅在本地保存运行偏好及登录启动设置。它不会主动联网，不读取聊天内容，不收集遥测数据。

Tray Wake Guard processes application and power status locally. Its preferences and optional startup registration stay on the device. The application does not transmit information to other systems or collect telemetry. GitHub hosts the repository and downloads under its [privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement).

## License

本项目采用 [MIT 许可证](LICENSE)。再分发时请保留版权与许可声明。
