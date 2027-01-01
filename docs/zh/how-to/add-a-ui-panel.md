# 在界面里加一个面板

[文档总览](../README.md) > [做一件事](README.md) > 在界面里加一个面板

---

**读完这一页**，你的模组在 CUO 界面里有了自己的窗口，你也知道它能碰什么、不能碰什么。先读[你的第一个模组](../start/your-first-mod.md)。

## 模组窗口是什么

在 `Bind` 里用 `context.Configuration` 注册需要保存的配置和规则。只在「联机 → 模组」页显示的临时操作用 `context.Ui.RegisterLayout`，随时查看的状态浮窗用 `context.Ui.Register`。界面可见时，CUO 会在每次绘制时提供新的布局对象。

- **不需要权限。** 窗口本身碰不到网络、会话或权威状态，所以任何网络模式都能用。
- **窗口只负责显示。** 共享状态仍然走模组网络或主机命令；窗口只是把模组已经知道的东西画出来。
- **浮窗控件**：`Label`、`Button`（点击那一帧返回 true）、`TextField`（返回编辑后的文本）、`Separator`。

## 添加可保存的配置

以下示例适用于同步模组。引入 `CasualtiesUnknownOnline.Abstractions` 后，把注册代码放在 `Bind` 中，保留功能需要的配置对象。纯本地模组省略最后一条规则。

```csharp
var settings = context.Configuration;
var visible = settings.Toggle("Show", true, () => "Show markers");
var style = settings.Dropdown("Style", "compact", new[] { "compact", "full" },
    key => key == "compact" ? "Compact" : "Detailed", () => "Marker style");
var opacity = settings.Slider("Opacity", 0.8f, 0f, 1f, () => "Opacity");
var label = settings.Text("Caption", "Team", 24, () => "Caption");
var size = settings.Custom("Size", 1, n => n >= 1 && n <= 3,
    (page, entry) => page.Row(row =>
    {
        row.Button("smaller", "-", () => entry.TrySet(entry.Value - 1));
        row.Label(entry.Value.ToString());
        row.Button("larger", "+", () => entry.TrySet(entry.Value + 1));
    }), () => "Marker size");
var shared = settings.Toggle("TeamMarkers", true, () => "Allow team markers",
    () => "Allow everyone in this session to place team markers.",
    scope: ModSettingScope.Rule);
```

判断是否接受标记时读取 `shared.Value`，在本机绘制时读取 `visible.Value`。自定义编辑器和内置控件共用校验与保存逻辑。大小达到上下限后，继续越界的请求会被拒绝。编辑器内的控件 ID 不能重复。`Row` 在空间不足时会自动换行，不能嵌套。绘制结束后不要再使用本次的布局对象。文件位置、语言切换与客机行为见[模组配置](../reference/mod-api-services.md#模组配置)。

## 为独立任务添加联机页签

选择外观这类有完整操作流程的功能，可以在绑定时调用 `context.Ui.RegisterOnlineTab("outfit", "example.outfit", draw)`。先在模组的语言目录中注册标题键。绘制回调使用 `IModUiLayout`，可调用 `Preview(rgba, edge)` 显示边长为 1 到 256 像素的正方形 RGBA32 图像，第一行对应图像底部。图像不变时复用数组，像素改变时换新数组。避免在绘制回调里读文件。

需要按外观比较时，可在一行放多个 `PreviewButton(id, text, rgba, edge, selected, clicked, requestPreview)`，像素格式和尺寸限制与预览图相同。传入空引用时，按钮进入可见区域才会调用 `requestPreview`。即使按钮滚出屏幕再回来，也应避免重复排队读取同一张图。后续绘制时传入图片，只有点击才会调用 `clicked`。要让玩家返回时继续从原处浏览，在绘制任何行之前调用一次 `ScrollPage("gallery")` 或 `ScrollPage("detail")`。每种页面使用固定的名称，切换页签会清除这些滚动位置。

`ToggleOnlineTab("outfit")` 可打开对应页签，已在该页时则关闭窗口。需要快捷入口时再绑定按键。同一个模组的浮窗、分区和页签共用一套 ID。检查注册结果，模组停止时调用 `Unregister("outfit")`。已有独立页签的操作无需再放一份到模组分区。

## 注册状态浮窗

```csharp
context.Ui.Register("status", "My Mod Status", window =>
{
	window.Label($"session active: {context.Session.SessionActive}");

	if (window.Button("ping"))
	{
		context.Network.Broadcast(ModValue.Text("ping"));
	}

	_text = window.TextField(_text);
});
```

回调每帧都会执行，所以要便宜、不要有多余分配。跨帧要保留的值由模组自己存 —— 示例把文本框的值放进自己的字段。

## 规则与故障隔离

- 浮窗和设置分区共用同一份注册表。id 或标题为空、回调为 `null`、模组内 id 重复都会被拒绝。
- `context.Ui.Unregister("status")` 移除浮窗。已注册的配置会保留到模组卸载。
- 绘制失败会记日志并在对应位置显示错误。有问题的分区不会留下可触发的操作，其他模组仍可正常使用。

## 验证它真的成了

从主菜单或暂停菜单进入「设置 → 模组」，按模组名或 ID 搜索，点击右箭头进入本地配置。只有注册了本地配置的模组才会显示这个箭头。选择样式，把不透明度改成 `0.5`，把大小调到 3，再试着加一次。重启后检查这三项。房主从「联机 → 规则」关闭队伍标记后，让另一名玩家加入，确认对方看到相同规则且仍保留自己的样式。关闭面板后可试用状态浮窗。

## 常见坑

- 每项配置只注册一次。绘制控件时切勿重置配置。
- **不要在窗口里干活。** 每帧都发消息的窗口会撞上发送速率限制；在点击或状态变化时发。

## 相关阅读

- [给其他玩家发消息](send-a-network-message.md) —— 按钮调用的那个方法
- [声明权限与主机命令](declare-permissions-and-commands.md) —— 窗口能驱动的另一种面
- [你的第一个模组](../start/your-first-mod.md) —— `Bind` 与 context 从哪来
- [权限与安全](../internals/permissions-and-security.md) —— 为什么本地窗口不需要任何标志

---

[文档总览](../README.md) > [做一件事](README.md) > 在界面里加一个面板
