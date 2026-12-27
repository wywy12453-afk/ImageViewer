# ImageViewer

Windows x64 单文件图片查看器。打开图片时优先显示首图，再读取同目录的图片列表，并根据翻页方向预读相邻图片。

## 开始使用

解压 Windows 发行包，运行 ImageViewer.exe 选图，或把图片拖到程序图标上。需要 .NET Framework 4.8 和 [Microsoft Edge WebView2 运行时](https://developer.microsoft.com/microsoft-edge/webview2/)。

| 操作 | 方法 |
| --- | --- |
| 上一张、下一张 | ←、→，或在缩略图上滚动 |
| 缩放 | ↑、↓ 可长按，也可用滚轮 |
| 原大、适配 | 1、0 |
| 悬浮与普通窗口切换 | F10，悬浮时单击图片或空白也可返回 |
| 全屏、关闭 | F11、Esc |

点击右上角齿轮可以设置内存上限、缓存目录、后台加速以及 Windows 打开方式。直接打开本地单图会启动常驻后台，关闭图片窗口后可在托盘退出。注册打开方式由用户主动选择。

## 从源码构建

在 Windows x64 上安装 .NET Framework 4.8 和 PowerShell 7。在仓库根目录运行

~~~powershell
.\源码\build.ps1
~~~

首次构建会从 NuGet 下载固定版本的 WebView2 SDK 并校验文件。也可以提前将对应的官方 nupkg 放在 构建\依赖 目录。编译结果为 构建\单文件\ImageViewer\ImageViewer.exe。

如需验证，在可交互的 Windows 桌面运行以下命令。脚本会打开测试窗口，使用独立配置、合成图片和临时注册表子项。

~~~powershell
.\源码\快速测试.ps1
~~~

## 其他程序接入

可以传入单个路径，也可以用 UTF-8 文本指定图片顺序和起始序号。

~~~bat
ImageViewer.exe --list "D:\相册\顺序.txt" --index 1
~~~

序号从 0 开始。详见 [使用与接入说明](源码/接入说明.md) 和 [C# 调用示例](源码/ImageViewerClient.cs)。

## 第三方组件

项目使用 [Microsoft.Web.WebView2 1.0.3856.49](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.3856.49)。该组件的许可和声明见 [THIRD_PARTY_NOTICES.txt](THIRD_PARTY_NOTICES.txt)。发行含这些组件的程序时，请随附这份声明。
