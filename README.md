# AutoGym

[下载最新版 AutoGym.exe](https://github.com/sana1337/AutoGym/releases/latest/download/AutoGym.exe) · [历史版本](https://github.com/sana1337/AutoGym/releases) · Windows x64 单文件托盘程序

## 使用

1. 双击 `AutoGym.exe`，绿色六边形图标出现在系统托盘，程序开始待命。
2. 切回《逃离塔科夫》，对准健身器材。看到白色手形和「开始锻炼」后，按一次 **F8**。
3. 程序连续四次确认提示后按 **F**，根据多帧画面预测每次点击时机。保持游戏在前台，等这一轮结束。

**一次 F8 只跑一轮**，最多点击 15 次。长按或重复按不会排队。再次训练前请检查能量和水分，程序不会自动补给。

- **F12** 停止自动操作。按 Esc 或切出游戏也会停止，游戏内的动画可能继续。
- 双击托盘图标查看本次启动以来的记录。关闭记录窗口会回到托盘，右键图标可退出程序。
- 若没识别到入口，重新对准后再按 F8。若按 F 后 12 秒仍未出现训练框，程序会停止并返回待命。

## 运行环境

- Windows x64，使用 .NET Framework。实测环境为 Windows 11 x64 和 .NET Framework 4.8.1。
- 游戏须使用中文界面、默认 HUD、交互键 F，游戏客户区为 **3840 × 2160**。其他分辨率会停止识别。
- 实测帧率上限为 240 FPS。锁 60 FPS 仅做过离线回放，未验证实机命中率。记录中的采样率与游戏帧率不同。

程序通过 Windows 局部截屏和模拟输入工作，待命时不截屏，默认不保存截图或日志。使用前请确认游戏规则允许自动输入。

## 从源码编译

退出正在运行的 AutoGym，在 `AutoGym.cs` 所在目录打开 PowerShell，执行以下命令生成 `AutoGym.exe`。

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize+ /platform:x64 /codepage:65001 /r:System.Drawing.dll /target:winexe /r:System.Windows.Forms.dll /out:AutoGym.exe AutoGym.cs
```
