# 游戏机 · 安装与编写插件

## 安装《星轨弹射》

1. 解压 `AfterHours-win-x64.zip` 到一个空目录，运行 `AfterHours.exe`，打开「游戏机」。此时只有接线、飞行两种内置玩法和一张复用接线玩法的扩展卡带。
2. 保持游戏运行，将 `AfterHours-orbit.zip` **解压到含有 AfterHours.exe 的目录**。解压后应有 `expansions/orbit/manifest.json` 和 `expansions/orbit/main.gd`。如果解压工具自动多套了一层文件夹，移动里面的 `orbit` 文件夹到 `expansions`。
3. 点「重新扫描」，选择《星轨弹射》，确认信任来源后开始挑战。拖动星图瞄准，松开发射。也可用左右键改变角度，空格发射。五发内击碎全部星晶，按回车或点击星图结算。
4. 退出本局后移走 `expansions/orbit` 并再次扫描即可卸载。保留同一 ID 时，再次装入会恢复最高分。

Windows 旧版只读关卡数据。请先换用支持脚本插件的新版主程序。以后装卸或更新插件均无需重编、重启本体。源码检出时已包含示例，可直接调试。

**信任范围**　扫描只读取清单和文件信息。选择脚本插件并确认后，宿主在当前进程执行 GDScript，插件具备游戏进程的权限，没有沙箱。只安装可信来源的代码。路径及格式检查可拦截错误安装，不能隔离恶意脚本或死循环。只想分享关卡时可以使用下方的纯数据格式。

## 独立玩法（B）

每款插件独占 `expansions/<目录>/`，至少包含一个 UTF-8 清单和一个 GDScript 入口。不需要安装编辑器、编译项目、在主程序里登记游戏 ID 或修改 `Cabinet.cs`。可以参考 [星轨弹射入口](../expansions/orbit/main.gd) 和 [配套清单](../expansions/orbit/manifest.json)。

下面的最小插件让玩家按空格收集三次信号。创建 `expansions/pulse/manifest.json`。

```json
{
  "format": 1,
  "id": "pulse",
  "kind": "gdscript",
  "entry": "play.gd",
  "title": "电台收信",
  "description": "接收三次信号。",
  "instructions": ["按空格接收一次信号。"],
  "strings": { "status": "按空格收信　%d / 3" }
}
```

把以下内容保存到同目录的 `play.gd`。

```gdscript
extends Control

signal finished(score: int)

var count := 0
var template: String
var message := Label.new()

func start(info: Dictionary) -> void:
    template = info.strings.status
    message.text = template % count
    message.position = Vector2(620, 390)
    message.add_theme_font_size_override("font_size", 34)
    add_child(message)

func _input(event: InputEvent) -> void:
    if event is InputEventKey and event.pressed and not event.echo and event.keycode == KEY_SPACE:
        get_viewport().set_input_as_handled()
        count += 1
        message.text = template % count
        if count == 3:
            finished.emit(100)
```

### 接口约定

| 项目 | 约定 |
| --- | --- |
| 入口 | Godot 4.5.1 GDScript，直接 `extends Control`，无参构造。文件名使用 1–64 个英文字母、数字、下划线或短横线，扩展名 `.gd`。1 字节到 1 MiB，UTF-8，禁止路径跳转和链接 |
| 启动 | 每局新建一个实例。宿主加入场景树后调用 `func start(info: Dictionary) -> void`。请在这里初始化依赖清单的数据，`_ready` 先于它执行 |
| 数据 | `info` 有公共字段、`entry`、`strings` 字符串字典和绝对目录 `folder`。文案放在清单中。额外数据可用 `info.folder.path_join("level.json")` 配合 `FileAccess` 读取。入口用源代码动态创建，不能假设外部资源已被编辑器导入 |
| 显示与输入 | 逻辑分辨率 1600 × 900，顶端 78 像素由宿主管理。所有插件节点挂在根控件下，继承处理模式。自行实现绘制、物理、交互和计分。只消费本局使用的输入，保留 Esc、R、Q 和顶栏点击给宿主 |
| 生命周期 | Esc 暂停或恢复，失去焦点自动暂停，R 用同一脚本创建新实例，Q 以 0 分退出。退出后再次启动会重读脚本。更换清单后点「重新扫描」 |
| 返回 | 声明 `signal finished(score: int)`，结束时发出一次。宿主只接收当前局的首次结算，分数限制到 0–100。游戏机更新最高分并返回列表。剧情里可以在挑战页换卡，或把 `arcade.id` 设为默认插件的 ID。分数 90–100 走 `excellent`，60–89 走 `win`，0–59 走 `lose`。开局前跳过走 `skip`。缺少默认卡带时可换一张、直接跳过，或补装后退回上一句再进入挑战。构建时会严格校验默认剧情的依赖 |

插件只报告最终分数。宿主不把操作过程、弹射次数、飞行路线等信息传入剧情。玩家主动中途退出按 0 分结算，开局前主动跳过的玩家不计分。内置游戏失败后回车可接受成绩，R 可重试。插件退出时以已发出的第一次结算为准。

脚本解析或入口签名校验失败时返回菜单或剧情挑战页，详情见 Godot 日志。插件自身的运行时错误由作者处理。

### 自动验证

在 Windows 运行 `pwsh -File tools/export.ps1 -InstallGodot`。打包脚本从干净的临时工程构建，工程中没有脚本插件和输入序列。先测试并封装本体，再将插件单独打包并解压，交给同一份已导出的程序做集成测试。测试开始时插件尚未安装。

测试使用临时存档，在运行中复制插件、触发扫描按钮、取消和确认启动、暂停、重开，按 [独立输入序列](../tests/orbit.json) 发送正常按键。检查 100 分落盘、再次启动和退出、移除后列表恢复，并比较 EXE、PCK、主程序集的 SHA-256。成功日志包含 `AFTERHOURS_PLUGIN_OK`。没有样例插件目录时可单独构建本体。

## 内置玩法（A）和纯数据卡带

将游戏解压后，在可执行文件旁的 `expansions` 下新建文件夹，例如 `expansions/harbor`。把下面的内容以 UTF-8 保存为该文件夹内的 `manifest.json`，重新启动游戏，打开游戏机就能找到《港口支线》。编辑器调试时目录位于项目根目录。

```json
{
  "format": 1,
  "id": "harbor",
  "kind": "cable",
  "title": "港口支线",
  "description": "把栈桥上的电话接进灯塔。",
  "instructions": [
    "点击线缆，每次顺时针旋转九十度。",
    "让电流从左上进入，从右下离开。"
  ],
  "board": ["─┐.", ".└─"],
  "turns": ["010", "030"]
}
```

这个示例只需旋转中间一列。上格转三次，下格转一次即可接通。换成自己的文案和布局，就得到一张新卡带。删除对应的扩展文件夹可以移除卡带。这种卡带只提供数据，逻辑由内置的 C# 玩法执行。

## 扫描范围

| 路径 | 用途 |
| --- | --- |
| `content/arcade/cabinet.json` | 全局按钮、状态和提示文案 |
| `content/arcade/cable/manifest.json` | 内置接线玩法 |
| `content/arcade/dash/manifest.json` | 内置飞行玩法 |
| `expansions/orbit/manifest.json` | 独立安装的脚本插件《星轨弹射》 |
| `expansions/relay/manifest.json` | 随包的扩展《海底交换机》 |
| `expansions/<自选目录>/manifest.json` | 其他扩展 |

扫描范围为这两个卡带目录的直接子文件夹。按目录名排序，内置优先。重名 ID 保留第一份有效记录。缺少清单的目录会被忽略。损坏、重复或不支持的卡带会被跳过，并报告文件路径。每份清单最大 64 KiB。脚本插件只能放在外部目录。

## 清单公用字段

使用标准 JSON，键名区分大小写。请勿添加未知字段。按钮和分数提示等公共文案只需改一次 `cabinet.json`。各自的标题、简介、玩法提示都放在卡带文件内。

| 字段 | 格式 |
| --- | --- |
| `format` | 整数 1 |
| `id` | 小写英文字母开头，余下可含小写字母、数字、下划线、短横线，最长 32 位。新增卡带务必换一个 ID |
| `kind` | 纯数据卡带选 `cable` 或 `dash`，脚本插件选 `gdscript` 并指定 `entry`，按需提供 `strings` |
| `title` | 标题，1～12 字 |
| `description` | 一句话简介，1～32 字 |
| `instructions` | 1～5 行操作提示，每行 1～18 字 |

### cable · 接线

`board` 按行描述**已接通**的线路，2～6 行，3～8 列，所有行等宽。每格使用 `─ │ ┌ ┐ └ ┘` 中的一种线段，或用英文句点标记损坏格。电流从左上角左侧进入，从右下角右侧离开。允许额外的干扰线路。

`turns` 是同尺寸的字符串数组。每个数字 `0`、`1`、`2`、`3` 表示将该格顺时针转多少个直角，生成初始盘面。加载时同时验证原线路可通、打乱后未通。

鼠标点格子或方向键选格后按空格旋转。按设计路线还原的最少顺时针转数为参考步数，超过后每多一步扣 2 分，通关得 60～100 分。

### dash · 飞行

复制 `content/arcade/dash` 到 `expansions`，换一个 ID，即可修改夜航关卡。

| 字段 | 格式 |
| --- | --- |
| `waves` | 依次到来的 4～100 排目标。每排 3～7 条航道，等宽。用 `o` 表示星星，`x` 表示障碍，`.` 表示空位。每排至少留出一个可通过的位置 |
| `goal` | 目标星数，至少 1，最多为有星星的排数 |
| `lives` | 初始耐久，1～5 |
| `intervalMs` | 两排目标的间隔，600～2000 毫秒 |

用鼠标或左右键切换航道。撞到障碍会扣一点耐久。集齐星星即通关，每损失一点耐久扣 10 分，最低 60 分。用尽耐久或在终点前没集齐可以重试。请实际试玩自建关卡，确认移动时间足够。

## 内置玩法的运行时

`Catalog.Scan(root, onWarning)` 读取两处目录。纯数据卡带传给 `Cabinet.Start(cart, completed)` 后，柜机接管当前输入。失焦会暂停，Esc 切换暂停，R 重开，Q 放弃。失败时可以重试。通关确认后回调得分，主动退出回调 0。小游戏自身不写存档，由调用方处理结果并释放柜机节点。
