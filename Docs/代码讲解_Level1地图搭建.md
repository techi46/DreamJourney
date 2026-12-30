# 代码讲解（零基础版）：第一关「森林中的记忆入口」地图搭建

> 对应本次任务：在现有 Unity 2022 工程中搭建第一关基础地图与碰撞。
> 涉及脚本：`Assets/Scripts/Editor/Level1Builder.cs`、`Assets/Scripts/Core/FallRecoveryZone.cs`
> 涉及但未修改的脚本：`Assets/Scripts/Player/PlayerController.cs`、`Assets/Scripts/Core/CameraFollow.cs`
> 对应场景：`Assets/Scenes/Level1.unity`　对应图：`Docs/Level1_FullScene_20261221.png`（2026-12-21 地图扩展后的全景；扩展前旧图 `Docs/Level1_Overview.png` 保留）
> 2026-12-21 更新：第一关由 68 单位宽扩展为 **102 单位宽（约 10.6 屏）**，五分区重新规划，并新增相机边界 `CinemachineConfiner2D`；扩展前版本备份在 `Backup/`

---

## 1. 为什么需要实现这个功能

第一关是玩家进入游戏后看到的第一个完整关卡，它要同时完成四件事：

1. **教会玩家操作**：出生点附近留出一块平地，再加两级台阶（S1、S2），让玩家自然学会走和跳。
2. **用跳跃能力说话**：平台放多远、放多高不能凭感觉。玩家单跳最高 1.225 格、平地最远约 4.1 格（爬升 1 格时最远约 2.83 格），所以本关平台间隙控制在 2~3 格、爬升不超过 1 格，保证“看起来有挑战、实际上一定跳得过去”。
3. **为后续系统留位置**：机关谜题区先放箱子、压力板、门三个占位对象；记忆碎片区先放一个需要连续两次跳跃才能拿到的收集物；终点放出口。后面写机关逻辑、收集系统时直接在这些对象上加脚本即可。
4. **先把碰撞和分层做对**：地面和平台必须有碰撞、能站稳；树、山坡、背景只能看不能站。这件事用 Tilemap 分层 + CompositeCollider2D 解决。

另外，手工在 Unity 里一格一格刷 200 多个瓦片既慢又容易错位，所以用 **Editor 脚本**（只在 Unity 编辑器里运行、不会进入最终游戏的工具脚本）把布局写成数据，一键生成并自动校验，保证每次重建结果完全一致，也方便后面做第二~五关时复用。

---

## 2. 每个核心脚本的职责

### 2.1 `FallRecoveryZone.cs`（运行时脚本，挂在场景对象 `FallRecoveryZone` 上）

- **唯一职责**：玩家掉进深坑或走出地图边缘时，把玩家送回出生点。
- 它挂在一条位于 y = -7、中心 x = 48（地图中点）、宽 122、高 1 的 **Trigger 碰撞体**上（覆盖 x -13 ~ 109，包含整张 102 单位宽的地图并向左右各多留 10 格）。玩家下落穿过它时，Unity 会调用 `OnTriggerEnter2D`。
- 这是“地图测试用的最小兜底”，不是正式的死亡重生系统。正式系统会在后续阶段加入死亡动画、音效、检查点等。

### 2.2 `Level1Builder.cs`（Editor 工具脚本，位于 `Assets/Scripts/Editor/`）

Editor 脚本的目录名必须叫 `Editor`，Unity 才会把它编译到“编辑器程序集”里，最终打包时自动排除。

它有两块职责：

1. **生成关卡**（`BuildLevel1`）：新建空场景 → 建 `Grid` 和 4 张 Tilemap → 填瓦片 → 加碰撞 → 放玩家/相机/机关占位/边界 → 保存场景并登记 Build Settings。
2. **校验关卡**（`ValidateLevel1`）：重新打开保存好的场景，逐项检查对象、组件、Layer、Sorting、碰撞轮廓，并按玩家跳跃能力做可达性分析。任何一项失败都会抛异常，批处理模式下返回非零退出码。

### 2.3 未修改但需要了解的脚本

- `PlayerController.cs`：玩家移动、跳跃、动画。本次只在生成 `Player` 时把它的公开字段（`moveSpeed`、`jumpForce`、`groundLayer` 等）设成和 `SampleScene` 里一样的值，**没有改动脚本本身**。
- `CameraFollow.cs`：旧的手写相机跟随。`Level1` 用的是 Cinemachine，所以本场景不挂它，也没有删除它。

---

## 3. 重要变量和方法的作用

### 3.1 `FallRecoveryZone.cs`

| 成员 | 作用 |
|---|---|
| `[SerializeField] private Transform respawnPoint;` | 出生点引用。`[SerializeField]` 让私有字段显示在 Inspector 里，但外部脚本不能直接改它，比 `public` 更安全 |
| `[RequireComponent(typeof(Collider2D))]` | 类上方的特性：挂这个脚本时如果对象没有 Collider2D，Unity 会自动补一个 |
| `Reset()` | 在编辑器里第一次挂脚本时调用，自动把碰撞体勾成 Trigger |
| `OnTriggerEnter2D(Collider2D other)` | 有碰撞体进入触发器时调用。先判断 `other` 的 Tag 是不是 `Player`，再用 `other.attachedRigidbody` 拿到玩家的 Rigidbody2D |
| `playerBody.velocity = Vector2.zero;` | 清零速度，避免带着下落速度重生后继续往下掉 |
| `playerBody.position = respawnPoint.position;` | 直接设置刚体位置（同时同步 transform），比只改 `transform.position` 更稳妥 |

### 3.2 `Level1Builder.cs`

#### 常量（把“魔法数字”起名字）

| 常量 | 值 | 含义 |
|---|---|---|
| `CanopyTopLeft / Mid / Right = 0/1/2` | 0~2 | 图集 `IMG_1685` 的切片编号，对应树冠顶（红框，可站立） |
| `HillLeft / HillRight / BushSmall = 3/4/5` | 3~5 | 山坡与灌木（蓝框，装饰） |
| `CanopyFragLeft / TrunkTop / CanopyFragRight = 6/7/8` | 6~8 | 树冠底边与树干顶部（装饰） |
| `GrassLeft / Mid / Right = 9/10/11` | 9~11 | 草皮顶（红框，地面顶面） |
| `TrunkA / Branch = 12/13` | 12/13 | 树干、树枝（装饰） |
| `DirtA / DirtB / TrunkB / Stone = 14/15/16/17` | 14~17 | 泥土、树干底、石块（泥土/石块为地面填充） |
| `SpawnX = 0.5, SpawnY = 0.6` | — | 玩家出生位置（脚底在 y≈0.067，落在顶面 y=0 的地面上） |
| `BoxX/BoxY` = 53.5/0.5、`PlateX/PlateCenterY` = 57.5/0.1333、`DoorX/DoorY` = 62.5/1 | — | 区域三机关占位的摆放坐标 |
| `FragmentX/FragmentY` = 87/4.65 | — | 区域四记忆碎片，位于高台 Q_high（顶面 y=4）上方 0.65，与旧版“顶面 + 0.65”约定一致，触发圈能和玩家碰撞体重叠；需连续 4 次跳跃到达 |
| `ExitX/ExitY` = 95.5/1 | — | 区域五出口占位坐标 |
| `MapLeft = -3, MapRight = 99` | 102 单位宽 | 地图可见范围左右边界（= 最左地面左缘 / 最右地面右缘），相机边界、左右隐形墙共用 |
| `MapBottom = -3, MapTop = 8` | 11 单位高 | 地图可见范围上下边界（地面最底行下缘 / 允许看到的最上方） |
| `BackgroundColumns = 10, BackgroundRows = 3` | 30 格 | 背景铺 10 列（每列间隔 12 单位，x = -6, 6, …, 102）× 3 行（y = -7, 1, 9），覆盖 x -6~114、y -7~17.34 |
| `JumpApex = 1.225f` | 1.225 格 | 玩家单跳最高点（来自对当前代码的理论步进估算） |
| `JumpRiseTime = 0.51f` | 0.51 s | 到达顶点时间 |
| `FallAcceleration = 24.525f` | 9.81 × 2.5 | 下落加速度（基础重力 × `fallMultiplier`） |
| `RunSpeed = 5f` | 5 格/秒 | 水平最大速度（`moveSpeed`） |
| `SafeMargin = 0.4f` | 0.4 格 | 可达性判断时预留的保守余量 |

#### 生成流程相关方法

| 方法 | 作用 |
|---|---|
| `BuildLevel1()` | 总入口，`[MenuItem("DreamJourney/生成第一关场景 Level1")]` 让它出现在 Unity 顶部菜单 |
| `CreateTilemapObject(...)` | 新建一个带 Tilemap + TilemapRenderer 的子对象，并设好 Layer、Sorting Layer、Order |
| `ConfigureSolidTilemapPhysics(...)` | 给地面/平台加 `Rigidbody2D(Static)` + `TilemapCollider2D` + `CompositeCollider2D`，勾选 Used By Composite，并调用 `GenerateGeometry()` 立即生成合并轮廓 |
| `FillBackgroundTilemap(...)` | 按 10 列 × 3 行 = 30 格铺背景图（每张 12 × 8.34 单位，原比例，不缩放） |
| `FillGroundTilemap(...)` | 三段主地面：区域 1 `[-3,13]@0`、区域 3 `[45,70]@0`、区域 5 `[86,99]@0`（含 `[90,93]@1` 小台阶）；区域一两级教学台阶 S1 `[3,6]@1`、S2 `[6,9]@2`；共 174 格 |
| `FillPlatformTilemap(...)` | 区域二：F1 `[15,18]@1`、F2 `[20,22]@2`、F3 `[24,27]@2`、F4 `[29,32]@1`、F5 `[34,37]@2`、树冠支线 E1 `[37,40]@3`（树冠平台Tile，单层）、小岛 G2 `[40,43]@1`；区域四：P_a `[72,74]@1`、P_b `[76,79]@2`、P_c `[81,84]@3`、高台 Q_high `[86,88]@4`；共 57 格 |
| `FillDecorationTilemap(...)` | 38 格装饰：区域 1 树 -1 / 灌木 -3、10 / 山坡 1、2；区域 2 树冠底边 37~39 与灌木 41（G2 上）；区域 3 树 47 / 树枝 48 / 灌木 66 / 山坡 67、68（避开箱子推动路线）；区域 5 灌木 88、98 / 树 97 |
| `PlaceTree(...)` | 一棵树 = 树干 2 格 + 树冠下层 3 格 + 树冠上层 3 格，共 8 格，全部放在装饰层 |
| `SetGrassRun / SetDirtRun / SetStoneRun` | 连续铺一排同类瓦片；草皮两端用左/右变体，泥土按奇偶交替两种变体 |
| `GetOrCreateCanopyPlatformTile(...)` | 新建引用原图集切片的 Tile 资产，但碰撞类型设为 `Grid`（整格方形），保证树冠平台顶面平整。原始 `IMG_1685_*.asset` 不改 |
| `GetOrCreatePlaceholderSprite(...)` | 用 `Texture2D` 按像素函数画占位图，`EncodeToPNG` 存成 PNG，再配置 TextureImporter（Sprite、PPU 30、Point、不压缩） |
| `PaintBox / PaintPressurePlate / PaintDoor / PaintMemoryFragment / PaintLevelExit` | 5 个占位贴图的像素绘制函数（输入 x、y，返回颜色） |
| `CreatePlayerInstance(...)` | 按 `SampleScene` 的参数搭建 Player（SpriteRenderer、Rigidbody2D、BoxCollider2D、Animator、GroundCheck 子物体、PlayerController），保存为 `Player.prefab` 并保持场景对象与 Prefab 关联 |
| `CreateCameraObjects(...)` | 创建正交 Main Camera（Size 2.71、AudioListener、CinemachineBrain）和 Virtual Camera（Follow = Player，Body = FramingTransposer 阻尼 0.35；不设 LookAt、不挂 Aim，保持固定旋转 (0,0,0)）；并创建 `CameraBounds`（PolygonCollider2D Trigger，矩形 x -3~99、y -3~8）挂到 Virtual Camera 的 `CinemachineConfiner2D`（`m_BoundingShape2D` 指向它、`m_Damping = 0.2`、`m_MaxWindowSize = 2.71`）上限制相机不越出地图 |
| `CreatePlaceholderInstances()` | 生成 5 个占位 Prefab 并实例化到场景：PushableBox、PressurePlate、Door、MemoryFragment、LevelExit |
| `CreatePlaceholderPrefab(...)` | 先把临时对象保存成 Prefab，销毁临时对象，再从 Prefab 实例化到场景（保证场景里是 Prefab 实例） |
| `CreateBoundaries()` | 左右两堵隐形墙 `LeftWall`(x=-3.25)、`RightWall`(x=98.75)，均 0.5×12，放 Default 层，只挡玩家不被地面检测识别 |
| `CreateFallRecoveryZone(...)` | 创建掉落兜底触发器（中心 (48,-7)、宽 122×高 1，覆盖 x -13~109），并用 `SerializedObject` 给私有字段 `respawnPoint` 赋值 |
| `SaveSceneAndRegister()` | 保存 `Assets/Scenes/Level1.unity`，并把场景插入 `EditorBuildSettings` 第 0 位（先移除旧记录避免重复） |

#### 校验相关方法

| 方法 | 作用 |
|---|---|
| `ValidateLevel1()` | 校验总入口，打开磁盘上的场景，收集错误与记录，最后 `PASS` 或抛异常 |
| `FindSceneObject(...)` | 按名字找对象，找不到就记一条错误 |
| `CheckSolidTilemap(...)` | 检查地面/平台：Tilemap、TilemapRenderer、TilemapCollider2D(UsedByComposite)、CompositeCollider2D、Static Rigidbody2D、Layer=Ground、Sorting=Default/1、轮廓数>0、瓦片数>0 |
| `CheckDecorationTilemap(...)` | 检查装饰层：不能有任何 Collider2D、Sorting=Default/0 |
| `CheckBackgroundTilemap(...)` | 检查背景层：无 Collider2D、Sorting Layer=Background、30 格 |
| `CheckPlayer(...)` | 检查玩家：Tag/Layer/Sorting、组件齐全、Rigidbody2D 参数、ZeroFriction 材质、`groundCheck` 已赋值、`groundLayer` 掩码为 Ground(128)、`moveSpeed/jumpForce/maxJumps` 与 SampleScene 一致 |
| `CheckCamera(...)` | 检查正交相机、Size 2.71、AudioListener、CinemachineBrain、VCam 的 Follow 指向 Player，LookAt 为空、无 Aim 组件且旋转为 (0,0,0)；同时检查 VCam 上的 `CinemachineConfiner2D`、`m_BoundingShape2D` 为 PolygonCollider2D 且覆盖 `[MapLeft,MapRight] × [MapBottom,MapTop]`、`m_MaxWindowSize ≥ orthographicSize` |
| `CheckPlaceholder(...)` | 检查占位对象的 Layer、必需组件、SpriteRenderer |
| `CheckBoundaries(...)` | 检查左右墙与兜底区（Trigger、脚本、`respawnPoint` 绑定） |
| `CheckReachability(...)` | 提取可站立表面并做 BFS 可达性分析（见第 6 节） |
| `CanJumpBetween(...)` | 单跳可达规则：爬升 ≤ 1 格，且水平间距 ≤ 理论最远距离 − 0.4 格余量 |
| `CountTileCells / CollectCells` | 遍历 `tilemap.cellBounds.allPositionsWithin`，用 `HasTile` 统计/收集有瓦片的格子 |
| `Fail(...)` | 打印全部错误并抛异常 |

---

## 4. 脚本之间如何相互调用

本次的调用关系很简单，分两条线：

**① 生成阶段（编辑器内，Level1Builder 单向创建和赋值）**

```
Level1Builder.BuildLevel1()
 ├─ 创建 Grid / BackGround / Ground_Tilemap / Platform_Tilemap / Decoration_Tilemap
 ├─ 给地面、平台添加 Rigidbody2D + TilemapCollider2D + CompositeCollider2D
 ├─ 读取现有资产：IMG_1685_*.asset（瓦片）、背景.asset、stand1_01.PNG（角色图）、
 │   Player.controller（动画控制器）、ZeroFriction（物理材质）
 ├─ CreatePlayerInstance() → 挂 PlayerController 并把 groundCheck、animator、
 │   spriteRenderer、groundLayer(128) 等字段直接赋值 → 保存 Player.prefab
 ├─ CreateCameraObjects() → Virtual Camera.Follow = Player.transform（不设 LookAt / Aim，2D 相机不旋转）
 ├─ CreatePlaceholderInstances() → 生成 5 个占位 Prefab 并实例化
 └─ CreateFallRecoveryZone() → FallRecoveryZone.respawnPoint = PlayerSpawnPoint.transform
```

**② 运行阶段（进入 Play 后）**

```
Player 下落穿过 FallRecoveryZone 的 Trigger
  → Unity 物理系统回调 FallRecoveryZone.OnTriggerEnter2D(other)
  → other.CompareTag("Player") 为真
  → other.attachedRigidbody 取到 Player 的 Rigidbody2D
  → 速度清零、位置改回 respawnPoint（PlayerSpawnPoint）
PlayerController 与 FallRecoveryZone 之间没有直接引用，只通过 Tag 和物理事件解耦。
```

`Level1Builder` 不会进入游戏运行时，它只是“搭建者”；`FallRecoveryZone` 是唯一新增的运行时逻辑。

---

## 5. Unity 组件和 C# 代码之间的关系

可以把 Unity 组件理解成“挂在 GameObject 上的能力模块”，C# 脚本通过 `GetComponent`、`AddComponent` 或 Inspector 拖引用去使用它们：

| Unity 组件 / 概念 | 在本次关卡里的作用 | 代码里怎么出现 |
|---|---|---|
| `Grid` | 规定瓦片网格大小（1×1 单位） | `gridObject.AddComponent<Grid>(); grid.cellSize = new Vector3(1,1,0);` |
| `Tilemap` + `TilemapRenderer` | 存格子数据、把格子画出来 | `tilemap.SetTile(new Vector3Int(x,y,0), tile)`；`renderer.sortingLayerName/sortingOrder` |
| `Tile`（ScriptableObject 资产） | 一张瓦片 = 贴图切片 + 碰撞类型 | 现有 `IMG_1685_*.asset`；新建 `Canopy_Platform_*.asset`，`tile.colliderType = Tile.ColliderType.Grid` |
| `TilemapCollider2D` | 根据 Tilemap 格子自动生成碰撞 | `AddComponent<TilemapCollider2D>()`，`usedByComposite = true` |
| `CompositeCollider2D` + 静态 `Rigidbody2D` | 把很多小方块合并成少数几个大轮廓，消除接缝 | `AddComponent<Rigidbody2D>()`（Static）→ `AddComponent<CompositeCollider2D>()` → `GenerateGeometry()` |
| `Rigidbody2D` | 让物体受物理影响（玩家、箱子） | 玩家：Dynamic、Gravity Scale 1、ZeroFriction；箱子：Dynamic、FreezeRotation |
| `BoxCollider2D` / `CircleCollider2D` | 碰撞形状；勾 `isTrigger` 变成只检测不阻挡 | 玩家 0.424×0.325；门 1×2（暂禁用）；碎片半径 0.35 的 Trigger |
| `SpriteRenderer` | 把图片画出来，并决定 Sorting Layer / Order | 占位图、玩家、`sortingOrder = 2` 等 |
| `Animator` + `RuntimeAnimatorController` | 待机/走路动画切换 | `animator.runtimeAnimatorController = Player.controller` |
| `CinemachineVirtualCamera` / `CinemachineBrain` | 虚拟相机跟随 Player，Brain 把结果应用到 Main Camera。2D 横版相机只跟随位置、不旋转：只需 **Body（FramingTransposer，负责跟着目标移动）**，**不要设置 LookAt、不要挂 Aim（Composer）**——否则相机跟随滞后时会被 Composer 旋转，并借助 FramingTransposer 的 Target Movement Only 漂移出 XY 平面，出现背景变窄倾斜、平台透视变形、角色压扁 | `virtualCamera.Follow = playerTransform`（`LookAt` 留空）；`AddCinemachineComponent<CinemachineFramingTransposer>()` 设 `m_XDamping/m_YDamping = 0.35`、`m_ZDamping = 0`、`m_CameraDistance = 10`；`m_Lens.OrthographicSize = 2.71` |
| `CinemachineConfiner2D` + `PolygonCollider2D` | 相机边界：把正交相机可见矩形限制在地图可见范围内，玩家靠近起点/终点时相机停在边界不再前进，不会露出地图外空白 | `boundsCollider.points = {(MapLeft,MapBottom),(MapRight,MapBottom),(MapRight,MapTop),(MapLeft,MapTop)}`（isTrigger 不参与物理）；`confiner.m_BoundingShape2D = boundsCollider`、`m_Damping = 0.2`、`m_MaxWindowSize = 2.71` |
| `Layer` / `Tag` / `Sorting Layer` | 物理筛选、对象分类、渲染前后顺序 | `LayerMask.NameToLayer("Ground")`；`playerController.groundLayer = 1 << 7`；`playerObject.tag = "Player"` |
| `Prefab` | 可复用的对象模板，改模板所有实例跟着变 | `PrefabUtility.SaveAsPrefabAsset`、`SaveAsPrefabAssetAndConnect`、`InstantiatePrefab` |
| `Texture2D` + `TextureImporter` | 运行时/编辑器里生成图片并设置导入方式 | `EncodeToPNG()` 写文件 → 设置 `spritePixelsPerUnit = 30` 等 → `SaveAndReimport()` |
| `EditorSceneManager` / `EditorBuildSettings` | 编辑器专用：新建/保存/打开场景、登记构建列表 | `NewScene`、`SaveScene`、`OpenScene`、`EditorBuildSettings.scenes` |
| `SerializedObject` / `SerializedProperty` | 在编辑器脚本里给私有 `[SerializeField]` 字段赋值 | `FindProperty("respawnPoint").objectReferenceValue = spawnPoint` |

关键理解：**碰撞发生在 Layer 之间**。`Ground_Tilemap`、`Platform_Tilemap` 放在 `Ground` 层，所以玩家 `groundLayer = 1 << 7` 的 OverlapBox 能检测到它们；`Decoration_Tilemap` 和 `BackGround` 根本没有 Collider2D，所以玩家可以随意穿过；左右隐形墙在 `Default` 层，能挡住玩家身体，但不会被地面检测当成地面。

---

## 6. 本功能涉及的核心算法

### 6.1 瓦片坐标 → 世界坐标

Grid 的 Cell Size 是 1×1，Tilemap 原点在 (0,0)。格子 `(x, y)` 覆盖世界范围 `[x, x+1] × [y, y+1]`，所以：

- 草皮铺在 `row = -1`，它的顶面就是 `y = 0`；
- 想得到“顶面高度为 H 的平台”，就把最上面一排瓦片铺在 `row = H - 1`。

这也是 `SetGrassRun(ground, xStart, xEnd, -1)` 表示“顶面 y=0 的地面”的原因。

### 6.2 Composite 合并碰撞

一块 13 格宽的地面如果每个瓦片各自碰撞，角色走路时可能被瓦片接缝“卡一下”。开启 `TilemapCollider2D.usedByComposite` 后，`CompositeCollider2D` 会把相邻方块的边合并成整块多边形轮廓（本次地面生成 3 个轮廓，对应 3 段地面；平台生成 11 个轮廓，对应 11 块独立浮空平台/高台）。`composite.pathCount` 用来确认轮廓真的生成了。

### 6.3 可达性 BFS（校验用）

`CheckReachability` 做的是图搜索：

1. **收集实心格**：把 `Ground_Tilemap` 和 `Platform_Tilemap` 里所有有瓦片的格子放进 `HashSet<Vector2Int>`（装饰层不算）。
2. **提取可站立表面**：一个实心格如果上方一格不是实心格，它就是“顶面格”，表面高度 = `cell.y + 1`。把同高度、x 相邻的顶面格合并成一段连续表面 `SurfaceRun { XMin, XMax, TopY }`。本次共得到 19 段。
3. **定义跳跃规则 `CanJumpBetween`**：
   - 爬升高度差 `dh = to.TopY - from.TopY`，`dh > 1` 视为单跳不可达；
   - 水平间距 `gap = to.XMin - from.XMax`（边缘到边缘，重叠时为负）；
   - 理论最远距离 = `RunSpeed × (JumpRiseTime + sqrt(2 × (JumpApex − dh) / FallAcceleration))`，即“上升到顶点的时间 + 从顶点下落到目标高度的时间”乘以水平速度；
   - 要求 `gap ≤ 理论最远距离 − SafeMargin(0.4)`。
4. **从出生表面开始 BFS**：队列弹出当前表面，检查所有未访问表面能否单跳到达，能则标记并入队。
5. **判定**：任何表面不可达 → 报错；出口、记忆碎片、箱子、压力板、门所在的表面不可达 → 报错。

本次校验结果：19 段表面全部可达（`[-3,3]@0 → [3,6]@1 → [6,9]@2 → [9,13]@0 → [15,18]@1 → [20,22]@2 → [24,27]@2 → [29,32]@1 → [34,37]@2 → [37,40]@3 → [40,43]@1 → [45,70]@0 → [72,74]@1 → [76,79]@2 → [81,84]@3 → [86,90]@0 → [86,88]@4 → [90,93]@1 → [93,99]@0`），说明所有平台、树冠支线、碎片高台、机关区和出口都在单跳能力范围内。按公式：爬升 1 格时单跳最远 gap ≈ 2.83 格，同高 ≈ 3.73 格，下落 1 格 ≈ 4.28 格，下落 3 格 ≈ 5.08 格；本关实际设计的 gap 均 ≤ 3 格（爬升 1 格时 ≤ 2 格），并额外减 0.4 格安全余量。

> 2026-12-21 的 Play 模式实测：用真实键盘事件（D / Space）驱动的自动通关脚本从出生点跑到出口，19 段表面中 17 段实际落地踩到，E1 与 Q_high 下方的 `[86,90]@0` 未逐一按键踩点（E1 与 Q_high 走的是同一套 gap 2 / +1 跳法）。
> 注意：静态可达性检查假设玩家按理想操作（满速、按住空格），并且没有考虑敌人、移动机关等动态因素，不能替代 Play 模式实测。

### 6.4 占位贴图生成

`GetOrCreatePlaceholderSprite` 用 `Texture2D.SetPixels32` 逐像素画图：例如 `PaintMemoryFragment` 用曼哈顿距离 `|x−11.5| + |y−11.5|` 判断像素是否在菱形内，由外到内画三层蓝色到白色，就得到一颗发光菱形碎片。画完 `EncodeToPNG` 保存，再通过 `TextureImporter` 设成 Sprite、PPU 30、Point 过滤、不压缩，保持和瓦片一致的像素风格。

### 6.5 相机边界（CinemachineConfiner2D）

- 相机正交 Size 2.71、画面 16:9 → 可见半宽 = 2.71 × 16/9 ≈ 4.82、半高 = 2.71。
- 地图可见范围 `[MapLeft, MapRight] × [MapBottom, MapTop] = [-3, 99] × [-3, 8]`（102 × 11 单位）。
- 要让“屏幕边缘”不越出这个范围，相机中心就必须落在 `[MapLeft + 4.82, MapRight − 4.82] × [MapBottom + 2.71, MapTop − 2.71] = [1.82, 94.18] × [-0.29, 5.29]`。
- 这正是 `CinemachineConfiner2D` 的工作：它把 `m_BoundingShape2D` 多边形向内收缩“半个可见窗口”，再把相机的成像矩形夹在收缩后的区域内。多边形用 `PolygonCollider2D` 保存（isTrigger = true，不参与任何物理碰撞），`m_MaxWindowSize = 2.71` 保证窗口不超过正交尺寸。
- 实测：玩家在出生点 (0.5) 时相机中心 x = 1.82（左缘正好 -3）；玩家走到出口 (96.0) 时相机中心 x = 94.19（右缘正好 99）；中间区域相机自由跟随，X/Y 阻尼 0.35 让过渡平滑，且全程旋转为 0，不会倾斜。

---

## 7. 老师可能会问的问题

1. 为什么用 Tilemap 而不是直接摆一张背景图？
2. 为什么地面和平台要加 CompositeCollider2D？
3. 装饰层和背景层为什么不会挡住玩家？
4. 玩家站在平台上的“地面检测”怎么知道脚下是地面？
5. 为什么 Ground_Tilemap 和 Platform_Tilemap 都放在 Ground 层？
6. 树冠平台为什么要新建 `Canopy_Platform_*.asset` 瓦片？
7. 怎么保证玩家一定能跳到所有平台和出口？
8. 可达性 BFS 里的“理论最远距离”公式怎么来的？1.225 和 24.525 是什么？
9. 为什么本关平台间距统一是 2 格，而不是 3 格或 4 格？
10. 为什么用 Editor 脚本生成场景，而不是手动刷？
11. 为什么机关、碎片、出口要做成 Prefab？
12. `FallRecoveryZone` 为什么用 Trigger？为什么用 `attachedRigidbody` 而不是 `other.transform`？
13. 为什么没有修改 `PlayerController`？它的参数怎么带进第一关的？
14. 关卡里有没有“到不了”或“死路”的地方？玩家掉坑了怎么办？
15. 为什么压力板的贴图要抬高到 y=0.133，而门不用？
16. 地图变宽到 10 屏后，相机怎么保证不露出地图外的空白？
17. 为什么全速推箱子会滑过压力板？

---

## 8. 这些问题的准确回答

**Q1：为什么用 Tilemap 而不是直接摆一张背景图？**
A：Tilemap 把地图存成格子数据，可以按需铺瓦片、自动生成碰撞、按层控制排序，改地图只改格子，不用重新画图；而且不同层可以分别设置是否参与碰撞。本关的背景图、装饰、地面、平台就是 4 张独立 Tilemap。

**Q2：为什么地面和平台要加 CompositeCollider2D？**
A：TilemapCollider2D 默认会给每个瓦片单独生成碰撞，角色走过接缝时可能被边缘卡住。勾选 Used By Composite 后，CompositeCollider2D 会把相邻瓦片合并成整块轮廓，走路和落地更平稳。校验里检查了 `pathCount`：地面 3 个轮廓（对应 3 段地面）、平台 11 个轮廓（对应 11 块独立平台/高台）。

**Q3：装饰层和背景层为什么不会挡住玩家？**
A：`Decoration_Tilemap` 和 `BackGround` 上只挂了 `Tilemap` 和 `TilemapRenderer`，没有任何 `Collider2D`，物理系统不会把它们当成障碍；校验函数 `CheckDecorationTilemap`、`CheckBackgroundTilemap` 专门断言了“不能有 Collider2D”。

**Q4：玩家的地面检测怎么知道脚下是地面？**
A：`PlayerController` 在 FixedUpdate 里用 `Physics2D.OverlapBox(groundCheck.position, groundCheckSize, 0f, groundLayer)` 检测脚下 0.25×0.2 的盒子，`groundLayer` 掩码是 `1 << 7`（Ground 层）。本关把 `Ground_Tilemap` 和 `Platform_Tilemap` 都放在 Ground 层，所以站在草地、台阶、浮空平台、树冠平台上都会判定为着地。

**Q5：为什么 Ground_Tilemap 和 Platform_Tilemap 都放在 Ground 层？**
A：玩家地面检测只认 Ground 层。如果平台放在别的层，角色站在浮空平台上时 `isGrounded` 为 false，会出现无法起跳、动画一直是 Walk 的问题。分开成两张 Tilemap 是为了结构清晰、便于以后单独管理平台（比如做移动平台），但碰撞层保持一致。

**Q6：树冠平台为什么要新建 `Canopy_Platform_*.asset` 瓦片？**
A：原树冠瓦片 `IMG_1685_0~2` 是带透明边缘的树叶图，碰撞类型是 Sprite（按图形轮廓生成碰撞），顶面会是弧形且边缘镂空，角色站上去容易滑落或卡住。新建的瓦片引用同一张切片，但 `colliderType = Grid`（整格方形），平台顶面就平整了。原始瓦片资产没有修改，SampleScene 不受影响。

**Q7：怎么保证玩家一定能跳到所有平台和出口？**
A：两层保障：设计时按实测能力留余量（间隙 2~3 格、爬升 ≤1 格、同高间距 ≤3 格，都小于对应的单跳极限；爬升 1 格时极限 gap ≈ 2.83 格，本关只用到 2 格）；生成后再用 `ValidateLevel1` 里的 `CheckReachability` 做 BFS，从出生表面出发检查每一段表面、出口、碎片、机关区是否可达，本次 19 段表面全部可达。此外还用真实按键自动通关脚本在 Play 模式实跑到了出口。

**Q8：可达性公式怎么来的？1.225 和 24.525 是什么？**
A：根据当前 `PlayerController` 的参数和代码（`jumpForce=5`、重力 9.81、`fallMultiplier=2.5`）离线步进模拟得到：单跳最高点约 1.225 格，上升约 0.51 秒；下落时脚本额外增加 `(fallMultiplier-1)×重力` 的加速度，总下落加速度 9.81×2.5 = 24.525 格/秒²。从顶点下落到高度差 `dh` 需要的时间是 `sqrt(2×(1.225−dh)/24.525)`，水平速度按 5 格/秒算，两项时间相加乘速度就是理论最远水平距离。校验时再减去 0.4 格安全余量，宁可判严不判松。

**Q9：为什么间距统一是 2 格？**
A：单跳平地最远约 4.1 格（校验模型按 1.225 顶点估算，爬升 1 格时只剩约 2.83 格），2 格属于“轻松但需要跳”的区间，适合第一关教学与体验；最大安全间距建议 3.0 格，3.5 格以上属于极限区。第一关：爬升 1 格时统一用 2 格，同高或下落的平台最多 3 格（F5→G2 的 3 格是下落 1 格，极限约 4.28 格，余量约 1.3 格），不放极限跳。

**Q10：为什么用 Editor 脚本生成？**
A：一是准确：200 多格瓦片和几十个对象的坐标、Layer、Sorting 都写在代码里，不会手滑放错；二是可复现：菜单 `DreamJourney → 生成第一关场景 Level1` 可以随时重建；三是可检查：配套的 `ValidateLevel1` 每次重建后自动核对碰撞层、排序和可达性。Editor 脚本放在 `Editor` 目录，不会打进最终游戏包。

**Q11：为什么机关、碎片、出口要做成 Prefab？**
A：Prefab 是模板。后面写压力板、门、碎片的脚本和动画时，只要改 Prefab，场景里所有实例一起更新；也方便在第二~五关复用。玩家本身也保存成了 `Player.prefab`，场景里的 Player 是它的实例。

**Q12：`FallRecoveryZone` 为什么用 Trigger？为什么用 `attachedRigidbody`？**
A：用 Trigger 是因为它只负责“检测玩家经过”，不应该像地板一样挡住玩家；玩家下落穿过时触发 `OnTriggerEnter2D`。用 `other.attachedRigidbody` 是为了拿到碰撞体所属的刚体，直接改刚体的 `velocity` 和 `position` 更可靠（玩家碰撞体就在带 Rigidbody2D 的 Player 根对象上）；如果只改 `transform.position`，物理系统可能仍保留旧速度和插值状态。

**Q13：为什么没有修改 `PlayerController`？它怎么带进第一关的？**
A：现有移动、跳跃、动画已经在 `SampleScene` 验证可用，按“增量修改、不随意重写”的原则不动它。`Level1Builder.CreatePlayerInstance` 新建 Player 对象后，挂上同一个 `PlayerController` 脚本、同一个 Animator Controller、同一张角色图、同样的 Rigidbody2D 参数和 BoxCollider2D 尺寸，并把它在 SampleScene 里的参数（moveSpeed 5、jumpForce 5、maxJumps 2、groundLayer Ground 等）原样赋值，所以第一关手感和 SampleScene 一致。

**Q14：关卡里有没有到不了的地方？掉坑了怎么办？**
A：校验结果显示所有 19 段可站立表面和出口、碎片高台、机关区都可达，没有不可达平台；平台尽头是出口区，不是死路。区域二、区域四的断层下方都是同一个 y=-7、x -13~109 的 `FallRecoveryZone`，实测掉下去约 0.4 秒后会被清零速度并送回 `PlayerSpawnPoint`；地图左右两端（x=-3.25、x=98.75）还有隐形墙防止走出边界。注意这是临时兜底，正式死亡重生在后续阶段实现。

**Q15：为什么压力板的贴图要抬高到 y=0.133，而门不用？**
A：Sprite 默认 pivot 在中心。压力板贴图 30×8 像素、PPU 30，换算后是 1×0.267 单位，如果对象放在 y=0，贴图会有一半埋进地面；把对象放在 y=0.133（半个高度）正好贴在地面上，碰撞盒也改成居中 1×0.267 的 Trigger。门和出口贴图是 30×60 像素 = 1×2 单位，放在 y=1 时底部正好在 y=0，所以不用额外抬高。

**Q16：地图变宽到 10 屏后，相机怎么保证不露出地图外的空白？**
A：在虚拟相机上加了 `CinemachineConfiner2D`（Cinemachine 自带的 2D 边界组件），并把一个 `PolygonCollider2D`（矩形 x -3~99、y -3~8，仅作边界数据、isTrigger 不参与物理）赋给它的 `m_BoundingShape2D`。它会把多边形向内收半个可见窗口（半宽 4.82、半高 2.71），于是相机中心被限制在 x 1.82~94.18、y -0.29~5.29。实测玩家在出生点时相机停在 x=1.82（屏幕左缘正好 -3），到出口时停在 x=94.19（右缘正好 99），全程旋转为 0。`ValidateLevel1` 也会检查边界覆盖范围与 `m_MaxWindowSize`。

**Q17：为什么全速推箱子会滑过压力板？**
A：占位 Prefab `PushableBox` 的 Rigidbody2D 线性阻力为 0，也没有指定物理材质（默认摩擦系数），所以箱子被推到时速 5 格后，松手还会靠惯性滑行约 3~4 格。这不是本次要改的机关系统（按要求未动 Prefab），当前地图已给出 45~70 共 25 格的平整推动空间：实测用点按（每 140 ms 按约 20 ms）的方式推，箱子能稳稳停在压力板 (57.42, 0.52)；后续做机关手感时再决定加阻力或物理材质。
