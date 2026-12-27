# ImageViewer

一款适用于 Windows x64 的单文件图片查看器。双击图片时优先显示首图，翻页时按浏览方向提前加载附近的图片。

**[下载 Windows x64 版](https://github.com/wywy12453-afk/ImageViewer/releases/latest)** · [使用与接入说明](ImageViewer/源码/接入说明.md) · [查看源码](ImageViewer/源码)

## 开始看图

1. 打开上方下载页，在 Assets 中选择文件名以 **-win64.zip** 结尾的压缩包。
2. 解压后运行 **ImageViewer.exe**，或把图片拖到程序图标上。需要 .NET Framework 4.8 和 [Microsoft Edge WebView2 运行时](https://developer.microsoft.com/microsoft-edge/webview2/)。
3. 若想从资源管理器打开图片，点击右上角齿轮，再点“注册打开方式”。是否设为默认看图程序由你决定。

## 常用操作

| 想做什么 | 如何操作 |
| --- | --- |
| 连续翻页 | 按住 ← 或 →，也可以在底部缩略图上滚动 |
| 缩放图片 | 滚动鼠标滚轮，或按住 ↑ 放大、↓ 缩小 |
| 查看原大、适配窗口 | 按 1、0 |
| 从悬浮模式返回窗口 | 单击图片或周围空白，也可按 F10 切换 |
| 切换全屏、关闭窗口 | 按 F11、Esc |

双击本地单图时会默认启动常驻后台。关闭图片窗口后，可在系统托盘菜单中退出后台。点击右上角齿轮可以调整内存上限、缓存位置及后台状态。

## 从源码构建

克隆仓库或解压源码后，在仓库根目录用 PowerShell 7 运行

~~~powershell
cd ImageViewer
.\源码\build.ps1
~~~

首次构建会从 NuGet 获取固定版本的 WebView2 SDK 并校验文件。生成的程序位于当前目录下的 构建\单文件\ImageViewer\ImageViewer.exe。

[构建与测试说明](ImageViewer/README.md) · [C# 调用接口](ImageViewer/源码/ImageViewerClient.cs)

## 许可

项目代码采用 [MIT 许可证](LICENSE)。WebView2 等第三方组件遵循各自的[许可与声明](ImageViewer/THIRD_PARTY_NOTICES.txt)。
