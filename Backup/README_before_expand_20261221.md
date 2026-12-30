# 《梦境迷途》DreamJourney

2D 横版平台跳跃解谜游戏（本科毕业设计项目），Windows 单机运行。

- **Unity 版本**：2022.3.62f3c1（中国版 LTS，编辑器位于 `E:\2022.3.62f3c1\Editor\Unity.exe`）
- **输入系统**：旧版 Input Manager（`activeInputHandler = 0`），不要切换新输入系统
- **工程路径**：`G:\unityhub xiangmu\DreamJourney`
- **最后更新**：2026-12-20

---

## 一、当前已完成的功能

### 阶段一：工程整理（已提交）
- 目录重命名为 `DreamJourney`，初始化 Git，`.gitignore` 排除 Library/Temp/Logs 等
- Assets 标准目录：`Art / Animations / Audio / Prefabs / Scenes / Scripts / ScriptableObjects / Tilemaps / UI`
- 脚本按模块分类：`Scripts/Core`、`Scripts/Player`、`Scripts/Mechanisms`、`Scripts/Puzzle`、`Scripts/Narrative`、`Scripts/UI`、`Scripts/Statistics`、`Scripts/Editor`
- 配置 Layer：`Ground(7)`、`Player(8)`、`Hazard(9)`、`Mechanism(10)`、`Interactable(11)`、`Pickup(12)`
- 配置 Tag：`Hazard`、`Checkpoint`、`MemoryFragment`、`LevelExit`
- Sorting Layer：`Background` < `Default` < `Tree` < `Player` < `Foreground` < `UI`
- 产品名 `DreamJourney`；6 张角色 PNG 的导入参数调整为 Max Size 1024、压缩、Bilinear（源文件未改）
- 原有 `SampleScene.unity` 保留未动

### 阶段二：玩家系统只读检查（未改代码）
- 实测参数：`moveSpeed = 5`、`jumpForce = 5`、`gravityScale = 1`、`fallMultiplier = 2.5`、`lowJumpMultiplier = 2`、`coyoteTime = 0.12`、`jumpBufferTime = 0.12`、`maxJumps = 2`
- 理论跳跃能力（离线步进估算，非实机测试）：单跳最高 1.225 格、平地最远 4.11 格、二段跳最高约 2.45 格、最大距离约 8.22 格
- 第一关设计参数：普通平台间距 2.0~2.5 格、最大安全 3.0 格、爬升 ≤ 1 格（详见对话记录）

### 阶段三：第一关基础地图「森林中的记忆入口」（本次完成）
- 新场景 `Assets/Scenes/Level1.unity`，已登记到 Build Settings 第 0 位（SampleScene 保留为第 1 位）
- 瓦片地图结构：
  - `Grid`（Cell Size 1×1）
    - `BackGround`：背景装饰，21 格（7 列 × 3 行），Sorting `Background/0`，**无碰撞**
    - `Decoration_Tilemap`：36 格装饰瓦片（树、山坡、灌木、树冠底边），Sorting `Default/0`，**无碰撞**
    - `Ground_Tilemap`：135 格地面，Layer `Ground`，Sorting `Default/1`，TilemapCollider2D（Used By Composite）+ CompositeCollider2D + Static Rigidbody2D
    - `Platform_Tilemap`：25 格浮空平台（含树冠平台），Layer `Ground`，Sorting `Default/1`，同样带合并碰撞体
- 五个区域（从左到右，1 格 = 1 单位）：

| 区域 | 世界 x 范围 | 内容 |
|---|---|---|
| 区域一 出生/移动教学 | -3 ~ 9 | 平坦出生地面（顶面 y=0），出生点 (0.5, 0.6)，两级教学台阶 S1（顶面 y=1，x 3~6）、S2（顶面 y=2，x 6~9） |
| 区域二 平台跳跃 | 9 ~ 26 | 深坑上方三块浮空平台：P1（x 11~14，顶面 y=1）、P2（x 16~19，顶面 y=2）、P3 树冠平台（x 21~24，顶面 y=1）；间距均为 2 格，高度差均为 1 格 |
| 区域三 机关谜题（占位） | 26 ~ 45 | 平地顶面 y=0；`PushableBox` (30.5, 0.5)、`PressurePlate` (33.5, 0.133)、`Door` (37.5, 1.0，碰撞体暂禁用) |
| 区域四 记忆碎片 | 45 ~ 54 | P4（x 47~49，顶面 y=1）→ M1（x 50~53，顶面 y=2），`MemoryFragment` (51, 2.65) 需连续两次跳跃到达 |
| 区域五 关卡出口 | 54 ~ 65 | 平地顶面 y=0，`LevelExit` (61, 1.0)，终点与出口均可达 |

- 其它场景对象：`Player`（Prefab 实例，出生点）、`PlayerSpawnPoint`、`Main Camera`（正交 Size 2.71 + AudioListener + CinemachineBrain）、`Virtual Camera`（Cinemachine，Follow = Player，**Body = FramingTransposer（相机距离 10，X/Y 阻尼 0.35，Z 阻尼 0，死区 0）**，不设 LookAt、无 Aim 组件，相机固定旋转 (0,0,0) 仅随玩家水平/垂直移动）、`LevelWalls`（左右隐形墙）、`FallRecoveryZone`（y=-7 的掉落兜底触发器，送回出生点）
- 新增 Prefab：`Player.prefab`、`PushableBox.prefab`、`PressurePlate.prefab`、`Door.prefab`、`MemoryFragment.prefab`、`LevelExit.prefab`
- 新增资源：`Tilemaps/Tiles/Level1/Canopy_Platform_Left/Mid/Right.asset`（树冠平台专用瓦片，Grid 方形碰撞，引用原图集切片）；`Art/Sprites/Mechanisms/Placeholder/PH_*.png`（程序生成的占位像素图）
- 静态校验通过（Unity 批处理 `ValidateLevel1`）：对象齐全、组件正确、碰撞层正确、装饰/背景层无碰撞、10 个可站立表面全部可达、出口/碎片/机关区均可达、Composite 轮廓已生成（地面 3 个、平台 5 个）
- 关卡总览图：`Docs/Level1_Overview.png`

---

## 二、尚未完成的功能（对照毕设要求）

- 玩家系统：BoxCast 地面检测改造、起跳后地面检测残留导致跳跃次数被重置的问题、碰撞体尺寸校正
- 死亡重生正式系统（当前只有 `FallRecoveryZone` 兜底）
- 五类机关正式脚本与统一状态机（压力板、开关、门、移动平台、传送门）；当前只有占位对象
- 机关组合与通信规则、ScriptableObject 配置数据
- 基于 BFS 的谜题可解性验证器（当前 `Level1Builder.CheckReachability` 只是关卡可达性静态检查）
- 记忆碎片收集、文本解锁、记忆回顾界面与叙事系统
- 主菜单、暂停菜单、关卡切换、最终结局
- 存档与检查点系统
- 手感参数 ScriptableObject 配置与记录、难度统计（完成率/试错次数/卡关时长/提示次数/放弃率）
- 第二 ~ 第五关场景与谜题（目标 5 关 ≥10 个谜题）
- 自动化测试用例 ≥40 个、Windows 打包与帧率测试记录
- 资源授权与 AIGC 使用台账、游戏设计文档、用户手册

---

## 三、游戏如何运行

1. 确认没有其它 Unity 实例打开本工程，用 Unity Hub 以 **2022.3.62f3c1** 打开 `G:\unityhub xiangmu\DreamJourney`。
2. 在 Project 窗口双击 `Assets/Scenes/Level1.unity`。
3. 点击 Play：
   - `A / D` 或 `← / →`：左右移动
   - `空格`：跳跃（支持二段跳，每次跳跃需松开再按；按住跳得高、点按跳得矮）
   - 掉进深坑或走出边缘会落到 `FallRecoveryZone`，被送回出生点
4. 编辑器菜单 `DreamJourney`：
   - `生成第一关场景 Level1`：重新生成并覆盖 `Level1.unity`（也会重建 Prefab 与占位贴图）
   - `校验第一关场景 Level1`：打开 Level1 做静态校验，结果打印在 Console，失败会报错
5. 命令行批处理（需先关闭 Unity 编辑器）：

```powershell
& "E:\2022.3.62f3c1\Editor\Unity.exe" -batchmode -quit -projectPath "G:\unityhub xiangmu\DreamJourney" `
  -executeMethod DreamJourney.EditorTools.Level1Builder.ValidateLevel1 `
  -logFile "G:\unityhub xiangmu\DreamJourney\Logs\validate_level1.log"
```

---

## 四、核心脚本职责

| 脚本 | 位置 | 职责 |
|---|---|---|
| `PlayerController` | `Assets/Scripts/Player/PlayerController.cs` | 玩家移动、跳跃、重力修正、OverlapBox 地面检测、二段跳/土狼时间/跳跃缓冲、待机/走路动画切换（**本阶段未修改**） |
| `CameraFollow` | `Assets/Scripts/Core/CameraFollow.cs` | SmoothDamp 跟随相机（SampleScene 仍在使用；Level1 改用 Cinemachine，本脚本未参与） |
| `FallRecoveryZone` | `Assets/Scripts/Core/FallRecoveryZone.cs` | 触发器兜底：玩家掉入深坑时清零速度并送回 `respawnPoint`（临时辅助，后续由正式死亡重生替换） |
| `Level1Builder` | `Assets/Scripts/Editor/Level1Builder.cs` | Editor 工具：生成第一关场景/瓦片/Prefab/占位贴图/相机/边界，并提供静态校验（含可达性 BFS）；不参与运行时 |

---

## 五、使用的 Unity Package（`Packages/manifest.json`）

- `com.unity.feature.2d` 2.0.1（2D 功能集，含 Tilemap、2D Sprite 等）
- `com.unity.cinemachine` 2.10.7（相机跟随）
- `com.unity.textmeshpro` 3.0.7、`com.unity.ugui` 1.0.0（UI，后续使用）
- `com.unity.test-framework` 1.1.33（自动化测试，后续 ≥40 用例使用）
- `com.unity.timeline` 1.7.7、`com.unity.visualscripting` 1.9.4、`com.unity.collab-proxy` 2.7.1
- `com.unity.ide.rider` 3.0.36、`com.unity.ide.visualstudio` 2.0.22
- Unity 内置模块（physics2d、tilemap、animation、ui、audio、jsonserialize 等）

---

## 六、当前已知问题

1. **地面检测是 OverlapBox 而非 BoxCast**，与毕设要求不符，待第二阶段改造。
2. **起跳后约 0.14 s 内 `isGrounded` 仍为 true**：GroundCheck 盒底在脚底下方 0.083，角色需上升 0.616 才脱离，期间 `jumpsLeft` 被重置回 2，理论上可额外多跳一次（最多 3 段）。
3. **玩家碰撞体（0.424 × 0.325）只覆盖角色视觉（1.067 高）的底部约 30%**，贴墙/边缘观感不一致。
4. **机关均为占位**：`Door` 的 BoxCollider2D 处于禁用状态（避免堵死通路）；`PressurePlate`、`MemoryFragment`、`LevelExit` 只有 Trigger 碰撞体，没有交互逻辑；`PushableBox` 是可推动的 Dynamic 刚体但未接入谜题逻辑。
5. **`FallRecoveryZone` 是临时兜底**，不是正式死亡/重生/检查点系统。
6. **相机双方案并存**：SampleScene 同时有 `CameraFollow` 与 Cinemachine；Level1 只用了 Cinemachine（`Virtual Camera` 的 Follow 指向 Player，Body = FramingTransposer，不设 LookAt、无 Aim 组件，保持 2D 固定旋转）。`CameraFollow.cs` 暂留未用。
   - 修复记录（2026-12-20）：此前用 `AddComponent<CinemachineVirtualCamera>()` 创建虚拟相机时缺少 Body 组件，导致相机不跟随玩家。现已在 `Level1Builder.CreateCameraObjects` 中显式添加 `CinemachineFramingTransposer`，`ValidateLevel1` 会检查 Body 是否存在。
   - 修复记录（2026-12-21）：Level1 虚拟相机此前同时挂了 Aim(Composer) 且 LookAt 指向 Player。2D 相机在水平阻尼滞后时会被 Composer 旋转，FramingTransposer 的 Target Movement Only 再把相机位置绕玩家旋转，导致相机逐步偏航/俯仰并漂移出 XY 平面（实测跑动后 z 从 -10 漂到正值、旋转到 (9.5, -100.6, 0)），画面随之倾斜、透视变形、角色被压扁。现已在场景和 `Level1Builder.CreateCameraObjects` 中移除 LookAt 与 Aim(Composer)，只保留 Follow + FramingTransposer；`ValidateLevel1` 会校验 LookAt 为空、无 Aim 组件且旋转为 (0,0,0)。
7. **动画无跳跃/下落状态**：空中移动时保持 Walk 动画（`freezeWalkInAir = false`）。
8. **占位美术**：`PH_Box / PH_PressurePlate / PH_Door / PH_MemoryFragment / PH_LevelExit` 是程序生成的像素占位图，后续替换为正式素材。
9. **未做 Play Mode 实机自动化验证**：本次只做了批处理编译 + 静态校验 + 场景 YAML 核对；实际手感、画面与碰撞体验需要按下面步骤在编辑器 Play 模式确认。

---

## 七、下一步开发任务

1. 第二阶段玩家系统：BoxCast 地面检测、修复跳跃次数重置、碰撞体校正、手感参数 ScriptableObject 化。
2. 五类机关脚本与统一状态机（激活/关闭/重置），替换占位对象，接入 Layer/Tag。
3. 谜题配置 ScriptableObject + BFS 可解性验证器（复用 `Level1Builder` 的表面提取与可达判断思路）。
4. 记忆碎片收集、文本解锁、回顾界面与叙事系统。
5. 主菜单、暂停、存档/检查点、难度统计。
6. 第二 ~ 第五关场景与谜题，测试用例 ≥40，Windows 打包与帧率记录。

---

## 八、文档

- 关卡总览图：`Docs/Level1_Overview.png`（由 `Level1.unity` 实际数据渲染）
- 零基础代码讲解：`Docs/代码讲解_Level1地图搭建.md`
