# 在界面里加一个面板

[文档总览](../README.md) > [做一件事](README.md) > 在界面里加一个面板

---

**读完这一页**，你的模组在 CUO 界面里有了自己的窗口，你也知道它能碰什么、不能碰什么。先读[你的第一个模组](../start/your-first-mod.md)。

## 模组窗口是什么

需要随时查看状态时，用 `context.Ui.Register` 创建浮窗。要让玩家调整设置，用实验性方法 `context.Ui.RegisterLayout` 把设置加到联机窗口的「模组」页。两种界面都在 `Bind` 中注册，显示期间 CUO 每帧调用绘制回调，模组无需引用 Unity 类型。

- **不需要权限。** 窗口本身碰不到网络、会话或权威状态，所以任何网络模式都能用。
- **窗口只负责显示。** 共享状态仍然走模组网络或主机命令；窗口只是把模组已经知道的东西画出来。
- **浮窗控件**：`Label`、`Button`（点击那一帧返回 true）、`TextField`（返回编辑后的文本）、`Separator`。

## 添加原生设置

下面的代码放在 `Bind` 中。变量在绘制回调外初始化，模组卸载前会一直保留。

```csharp
var enabled = true;
var label = "队伍";
var mode = 0;
var opacity = 0.8f;
var modes = new[] { "简洁", "详细" };
context.Ui.RegisterLayout("markers", "地图标记", page =>
{
    page.Toggle("show", "显示标记", enabled, value => enabled = value);
    page.Dropdown("style", "样式", modes, mode, index => mode = index);
    page.Slider("opacity", "不透明度", opacity, 0f, 1f, value => opacity = value);
    page.Row(row =>
    {
        row.TextField("label", "名称", label, text => label = text, 24);
        row.Button("reset", "重置名称", () => label = "队伍");
    });
});
```

每个控件默认独占一行。`Row` 内的控件并排显示，空间不够时自动换行，不能嵌套 `Row`。独占一行的滑条附带数值框：拖动时立即更新，手输时按回车或移开焦点才校验。上下限必须是有限数，上限大于下限，初值在范围内；输入小数用英文句点。下拉选项不能留空，索引从零开始且不能越界。文本框只接收单行内容，长度上限必须是正数。每个交互控件都要有稳定的 id，在自己的分区内不能重复。绘制完成后不要再用 `page` 或 `row`。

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
- `context.Ui.Unregister("status")` 移除浮窗，`context.Ui.Unregister("markers")` 移除设置分区。
- 绘制失败会记日志并在对应位置显示错误。有问题的分区不会留下可触发的操作，其他模组仍可正常使用。

## 验证它真的成了

打开联机窗口的「模组」页，切换标记样式，在不透明度框里输入 `0.5`，切走再切回来，两项设置都应保留。最后一个分区注销后，「模组」页随之消失。关闭联机窗口后应能再次看到状态浮窗；点按钮，在日志里查看消息处理函数的输出。

## 常见坑

- **不要在绘制回调里初始化状态。** 每帧都会重新执行。可以用模组字段，也可以像第一个例子那样捕获 `Bind` 里的变量；跨次启动的保存由模组负责。
- **不要在窗口里干活。** 每帧都发消息的窗口会撞上发送速率限制；在点击或状态变化时发。

## 相关阅读

- [给其他玩家发消息](send-a-network-message.md) —— 按钮调用的那个方法
- [声明权限与主机命令](declare-permissions-and-commands.md) —— 窗口能驱动的另一种面
- [你的第一个模组](../start/your-first-mod.md) —— `Bind` 与 context 从哪来
- [权限与安全](../internals/permissions-and-security.md) —— 为什么本地窗口不需要任何标志

---

[文档总览](../README.md) > [做一件事](README.md) > 在界面里加一个面板
