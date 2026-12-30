# 《梦境迷途》DreamJourney

2D 横版平台跳跃解谜游戏（本科毕业设计项目），Windows 单机运行。

- **Unity 版本**：2022.3.62f3c1（中国版 LTS，编辑器位于 `E:\2022.3.62f3c1\Editor\Unity.exe`）
- **输入系统**：旧版 Input Manager（`activeInputHandler = 0`），不要切换新输入系统
- **工程路径**：`G:\unityhub xiangmu\DreamJourney`
- **最后更新**：2026-12-21（第一关地图扩展为 10 屏宽 + 相机边界）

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

### 阶段三：第一关基础地图「森林中的记忆入口」（已完成）
- 新场景 `Assets/Scenes/Level1.unity`，已登记到 Build Settings 第 0 位（SampleScene 保留为第 1 位）
- 阶段四（2026-12-21）对第一关做了**地图扩展**：地形从 68 单位宽扩展到 **102 单位宽（约 10.6 个摄像机屏幕）**，详见下方「阶段四」。扩展前的场景与脚本已备份到 `Backup/`（`Level1_before_expand_20261221.unity`、`Level1Builder_before_expand_20261221.cs` 等）

### 阶段四：第一关地图扩展（2026-12-21 完成）
- **实际世界尺寸（关卡可见范围）**：宽 **102 单位**（x `-3 ~ 99`），高 **11 单位**（y `-3 ~ 8`，相机允许看到的范围；内容最高为高台 Q_high 顶面 y=4 + 记忆碎片 y=4.65；背景铺到 x -6~114、y -7~17.34）
- **画面与相机**：正交 Size 2.71、16:9 → 单屏可见 9.64 × 5.42 单位；102 ÷ 9.64 ≈ 10.6 屏宽
- **瓦片地图结构**（Grid Cell Size 1×1；瓦片 30×30 px，PPU 30 → 1 格 = 1 单位）：
  - `BackGround`：背景装饰，**30 格**（10 列 × 3 行，每张 12 × 8.34 单位），Sorting `Background/0`，**无碰撞**
  - `Decoration_Tilemap`：**38 格**装饰瓦片（树、山坡、灌木、树冠底边），Sorting `Default/0`，**无碰撞**（不阻挡玩家）
  - `Ground_Tilemap`：**174 格**地面（3 段主地面 + 教学台阶 + 出口小台阶），Layer `Ground`，Sorting `Default/1`，TilemapCollider2D（Used By Composite）+ CompositeCollider2D + Static Rigidbody2D，合并轮廓 **3 个**
  - `Platform_Tilemap`：**57 格**浮空平台（区域二 6 块、区域四 4 块、树冠支线 E1），Layer `Ground`，Sorting `Default/1`，同样带合并碰撞体，合并轮廓 **11 个**
- **五个区域（从左到右，1 格 = 1 单位，平台记为 `[x0,x1]@顶面y`）**：

| 区域 | 世界 x 范围 | 玩法与内容 |
|---|---|---|
| 区域 1 森林入口 | -3 ~ 13 | 出生点 (0.5, 0.6)，平地 `[-3,13]@0`；简单跳跃教学：一级台阶 S1 `[3,6]@1`、二级台阶 S2 `[6,9]@2`；从 S2 右侧走下可落到 `[9,13]@0`，再向右面对断层 |
| 区域 2 断裂的森林小径 | 13 ~ 45 | 深坑上方 6 块浮空平台 + 1 个安全落脚小岛：F1 `[15,18]@1`、F2 `[20,22]@2`、F3 `[24,27]@2`、F4 `[29,32]@1`、F5 `[34,37]@2`、G2 `[40,43]@1`；F5 上方藏一条需探索发现的树冠支线 E1 `[37,40]@3`（从 E1 可直接落到 G2）；空隙 2~3 格、高差 ≤1 格，全部在单跳能力内，掉入断层由 `FallRecoveryZone` 送回出生点 |
| 区域 3 机关解谜区域（占位） | 45 ~ 70 | 连续平地 `[45,70]@0`（25 格推动空间，无台阶无障碍）；`PushableBox` (53.5, 0.5)、`PressurePlate` (57.5, 0.133)、`Door` (62.5, 1.0，碰撞体暂禁用)；机关仍为占位，无交互脚本 |
| 区域 4 记忆碎片区域 | 70 ~ 88 | 连续上跳路线 P_a `[72,74]@1` → P_b `[76,79]@2` → P_c `[81,84]@3` → 高台 Q_high `[86,88]@4`；`MemoryFragment` (87, 4.65) 在 Q_high 上方，需连续 4 次跳跃才能到达；P_c 既可跳上 Q_high，也可向右下落到区域 5 地面 |
| 区域 5 森林出口 | 86 ~ 99 | 地面 `[86,90]@0`（Q_high 正下方，可接住从高台走落的玩家）、小台阶 `[90,93]@1`、终点地面 `[93,99]@0`；`LevelExit` (95.5, 1.0) 为出口占位（无通关脚本）；右端 x=98.75 隐形墙阻挡 |

- **其它场景对象**：`Player`（Prefab 实例，出生点）、`PlayerSpawnPoint`、`Main Camera`（正交 Size 2.71 + AudioListener + CinemachineBrain）、`Virtual Camera`（Cinemachine，Follow = Player，**Body = FramingTransposer（相机距离 10，X/Y 阻尼 0.35，Z 阻尼 0，死区 0）**，不设 LookAt、无 Aim 组件，固定旋转 (0,0,0)）、`CameraBounds`（`CinemachineConfiner2D` 的边界数据：PolygonCollider2D Trigger，矩形 x `-3~99`、y `-3~8`，阻尼 0.2 → 相机中心被限制在 x `1.82~94.18`、y `-0.29~5.29`，屏幕边缘不会露出地图外空白）、`LevelWalls`（左墙 x=-3.25、右墙 x=98.75，均 0.5×12）、`FallRecoveryZone`（中心 (48, -7)、宽 122 × 高 1，覆盖 x -13~109，掉入任何断层都会重生到出生点）
- **Prefab / 美术资源未删除、未改动**：`Player.prefab`、`PushableBox.prefab`、`PressurePlate.prefab`、`Door.prefab`、`MemoryFragment.prefab`、`LevelExit.prefab`；`Canopy_Platform_*.asset`；`PH_*.png`；背景瓦片 `背景.asset` 与 Tilemap 素材均保持原比例，未改 PPU，未拉伸 Player Sprite
- **静态校验通过（Unity 菜单 `DreamJourney → 校验第一关场景 Level1`）**：对象、组件、碰撞层、排序、相机与 Confiner、19 段可站立表面全部可达：
  `[-3,3]@0, [3,6]@1, [6,9]@2, [9,13]@0, [15,18]@1, [20,22]@2, [24,27]@2, [29,32]@1, [34,37]@2, [37,40]@3, [40,43]@1, [45,70]@0, [72,74]@1, [76,79]@2, [81,84]@3, [86,90]@0, [86,88]@4, [90,93]@1, [93,99]@0`
- **Play 模式实测（2026-12-21，真实键盘输入 + 控制台探针临时脚本已删除）**：
  - 自动通关脚本（按真实按键节奏发送 D / Space，并非直接改坐标）从出生点 (0.5, 0.55) 连续跳跃到出口 (96.0, 0.55)，用时 36.4 s：S1、S2、F1~F5、G2、区域三平地、P_a、P_b、P_c、Q_high、区域五台阶与终点全部正常落地，无碰撞失效、无卡死
  - 箱子：点按推动（每次约 20 ms）可把 `PushableBox` 从 53.5 平稳推到 (57.42, 0.52)，正好停在压力板 (57.5) 上；玩家从箱子上方跳过箱顶后箱子仍停在压力板上（全速推动时因占位 Prefab 线性阻力为 0 会滑过压板约 3~4 格，属机关占位阶段的手感问题，本次按要求未改机关/Prefab）
  - 掉坑重生：从区域二地面右缘 (x≈13.2) 走出掉入断层 → 穿过 y=-7 的 `FallRecoveryZone` → 约 0.4 s 后回到出生点 (0.50, 0.60)，原有重生逻辑正常
  - 相机实测：出生画面相机 x=1.82（左缘恰为 -3，不露空白）；到出口时相机 x=94.19（右缘 99，不越界）；全程 Main Camera 旋转 Z=0.00、Virtual Camera 旋转 (0,0,0)，无倾斜/透视；跟随滞后约 0.1~0.3 单位并很快追上，画面平滑
  - 已知未逐一实机踩点的表面：树冠支线 E1 `[37,40]@3`、Q_high 正下方 `[86,90]@0`（静态可达性已通过；E1 与 Q_high 可按同一跳法到达）
- **交付截图**：`Docs/Level1_FullScene_20261221.png`（整张新地图 Scene 全景）、`Docs/Level1_Play_Spawn_LeftBound.png`（出生点相机左边界）、`Docs/Level1_Play_Region3_BoxOnPlate.png`（箱子停在压力板上）、`Docs/Level1_Play_Exit_RightBound.png`（出口与相机右边界）；旧的 `Docs/Level1_Overview.png` 是扩展前 68 单位宽版本，已被新图取代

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
4. **机关均为占位**：`Door` 的 BoxCollider2D 在场景实例上处于禁用状态（避免堵死通路）；`PressurePlate`、`MemoryFragment`、`LevelExit` 只有 Trigger 碰撞体，没有交互逻辑；`PushableBox` 是可推动的 Dynamic 刚体但未接入谜题逻辑，且占位 Prefab 线性阻力为 0、无物理材质，全速推动会滑行 3~4 格（轻推/点按可准确停在压力板上），后续做机关系统时再决定是否加阻力或物理材质。
5. **`FallRecoveryZone` 是临时兜底**，不是正式死亡/重生/检查点系统。
6. **相机双方案并存**：SampleScene 同时有 `CameraFollow` 与 Cinemachine；Level1 只用了 Cinemachine（`Virtual Camera` 的 Follow 指向 Player，Body = FramingTransposer，不设 LookAt、无 Aim 组件，保持 2D 固定旋转）。`CameraFollow.cs` 暂留未用。
   - 修复记录（2026-12-20）：此前用 `AddComponent<CinemachineVirtualCamera>()` 创建虚拟相机时缺少 Body 组件，导致相机不跟随玩家。现已在 `Level1Builder.CreateCameraObjects` 中显式添加 `CinemachineFramingTransposer`，`ValidateLevel1` 会检查 Body 是否存在。
   - 修复记录（2026-12-21）：Level1 虚拟相机此前同时挂了 Aim(Composer) 且 LookAt 指向 Player。2D 相机在水平阻尼滞后时会被 Composer 旋转，FramingTransposer 的 Target Movement Only 再把相机位置绕玩家旋转，导致相机逐步偏航/俯仰并漂移出 XY 平面（实测跑动后 z 从 -10 漂到正值、旋转到 (9.5, -100.6, 0)），画面随之倾斜、透视变形、角色被压扁。现已在场景和 `Level1Builder.CreateCameraObjects` 中移除 LookAt 与 Aim(Composer)，只保留 Follow + FramingTransposer；`ValidateLevel1` 会校验 LookAt 为空、无 Aim 组件且旋转为 (0,0,0)。
7. **动画无跳跃/下落状态**：空中移动时保持 Walk 动画（`freezeWalkInAir = false`）。
8. **占位美术**：`PH_Box / PH_PressurePlate / PH_Door / PH_MemoryFragment / PH_LevelExit` 是程序生成的像素占位图，后续替换为正式素材。
9. **Play Mode 验证方式**：2026-12-21 的地图扩展已用真实按键自动通关脚本 + 临时坐标探针完成实机验证（探针脚本验证后已删除，见阶段四）；树冠支线 E1 与 Q_high 下方地面未逐一按键踩点，仅通过静态可达性校验。正式的手动完整试玩与更细的动效检查仍需后续进行。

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

- 新地图完整 Scene 视图：`Docs/Level1_FullScene_20261221.png`（102 单位宽 / 五分区全景）
- Play 实测截图：`Docs/Level1_Play_Spawn_LeftBound.png`、`Docs/Level1_Play_Region3_BoxOnPlate.png`、`Docs/Level1_Play_Exit_RightBound.png`
- 关卡总览图（扩展前 68 宽旧版）：`Docs/Level1_Overview.png`
- 零基础代码讲解：`Docs/代码讲解_Level1地图搭建.md`
- 扩展前备份：`Backup/`（场景 / Builder / README / 讲解文档的 20261221 快照）
