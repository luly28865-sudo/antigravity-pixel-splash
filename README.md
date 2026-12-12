# antigravity-pixel-splash — Antigravity 像素风黑洞破屏启动动画

一个为 Windows 平台 Antigravity 桌面端打造的第三方像素风全屏启动动画启动器，基于 .NET 9 WPF 纯代码绘制，零外部图片与视频资源，支持 60–180Hz 零每帧分配流畅渲染。

![动画全流程关键帧预览](docs/preview-sheet.png)

## 动画流程

1. 像素手写开场：像素化花体 `Welcome` 与点阵 `Antigravity` 在浅色像素网格与 34 个三层景深跳动方块上依次书写，随后以 4x4 Bayer 像素抖动消散并化作像素彗星落入屏幕正中，展开 6 层彩虹像素四角星。
2. 中心徽标亮相：像素化 `Antigravity` 徽标、八边形像素框与外环在屏幕中央完整展示，此时四个角落的 `Claude`、`ChatGPT`、`DeepSeek` 与 `Grok` 16x16 像素图标静止待机。
3. 坍缩演化黑洞：中心徽标旋转向内坍缩，伴随时空撕裂环与彩虹像素旋涡，演化为 3D 像素风 Gargantua 黑洞，带有纯黑事件视界、上下引力透镜光弧和横穿黑球前后的倾斜多层像素吸积盘。
4. 引力牵引与 3D 轨道：黑洞向四角射出弯曲像素引力光流，四个图标先原地颤动倾移，随后以 90 度上下左右对称姿态进入倾斜 3D 轨道，绕着黑洞前后遮挡穿梭并随进度条收拢。
5. 临界蓄能与全屏裂纹：进度后段叠加像素暗角、24 道向心吸力流线、折线像素闪电与镜头震颤；到达 100% 触发真空奇点定格，双层青白折光蛛网玻璃裂纹瞬间裂满全屏。
6. 破屏碎玻璃入场：引爆瞬间透明窗口直接露出背后的真实 Antigravity 对话界面，抓取的整屏像素画面沿裂纹炸裂成约 72 块带倒角反光与投影的 3D 玻璃碎片翻飞坠落，同时开启点击穿透平滑交还焦点。

## 核心特性

- 纯代码矢量与像素栅格绘制，全部画刷与文本对象启动预缓存冻结，渲染无 GC 抖动。
- 真启动器模式自动启动并侦测 Antigravity 主窗口实际 UI 渲染就绪后再触发 100% 破屏退场。
- 退出瞬间自动附加 `WS_EX_TRANSPARENT` 样式实现点击穿透，不阻挡用户立即操作对话界面。
- 支持高分屏与紧凑屏响应式 HUD 缩放布局，双击画面可随时直接跳过启动动画。
- 完整透传启动器命令行参数到 Antigravity 主程序。

## 环境要求

- Windows 10 / 11 (x64)
- 直接运行成品程序需要 [.NET 9.0 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/9.0)
- 从源码自行编译需要 [.NET 9.0 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)

## 快速开始

### 1. 预览动画

从本仓库的 [Releases](../../releases) 下载 `AntigravitySplash.exe`，或在本地构建后运行预览模式：

```powershell
.\AntigravitySplash.exe --preview
```

也可以直接双击仓库中的 `预览像素开屏.bat`。预览模式快捷键：

- `Space`：从头重播完整动画
- `Esc` 或点击右上角关闭按钮：退出预览
- 双击画面：跳过当前动画

### 2. 设为 Antigravity 启动器

右键桌面的 Antigravity 快捷方式，打开属性，将目标改为：

```text
"你的存放路径\AntigravitySplash.exe"
```

如果你需要给 Antigravity 传入额外启动参数（例如第三方插件所需的 `--remote-debugging-port=0`），直接追加在目标路径后面即可，启动器会自动透传给主程序：

```text
"你的存放路径\AntigravitySplash.exe" --remote-debugging-port=0
```

## 从源码构建与发布

```powershell
# 编译 Release 版本
dotnet build -c Release

# 发布单文件可执行程序到 dist 目录
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist

# 离屏导出 6 格全流程关键帧预览图
.\bin\Release\net9.0-windows\AntigravitySplash.exe --capture-sheet docs\preview-sheet.png
```

## 项目结构

| 文件 | 说明 |
| :--- | :--- |
| `PixelWelcomeCanvas.cs` | 像素花体 Welcome 与 Antigravity 开场、彗星四角星、临界闪电蓄能与超新星光束 |
| `PixelBounceBgCanvas.cs` | 34 个三层景深弹跳像素方块背景层 |
| `PixelCornerLogosCanvas.cs` | 四角 16x16 AI 品牌像素图标与双深度层 3D 倾斜轨道 |
| `PixelBlackHoleCanvas.cs` | 3D 像素风黑洞事件视界、引力透镜光弧、倾斜吸积盘与四角引力光流 |
| `PixelGlassShatterCanvas.cs` | 实时截屏、蛛网玻璃裂纹与 72 块 3D 翻飞碎玻璃渲染层 |
| `SplashWindow.xaml` / `.cs` | 全屏透明主窗口、动画总控时间线、响应式布局、进程追踪与点击穿透 |
| `App.xaml` / `.cs` | 启动参数解析与离屏 6 格关键帧导出工具 |
| `Assets/antigravity.ico` | 嵌入可执行文件的多分辨率应用图标 |

## 非官方与商标声明

本项目为个人开发的第三方开源启动动画工具，与 Google、Anthropic、OpenAI、DeepSeek、xAI 均无隶属或官方合作关系。项目中提及或以像素风致敬呈现的 Antigravity、Claude、ChatGPT、DeepSeek、Grok 等名称与标识，其商标与版权均归各自权利人所有。

## 开源协议

本项目基于 [MIT License](LICENSE) 开源。
