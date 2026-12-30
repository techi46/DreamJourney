using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cinemachine;
using DreamJourney.Core;
using DreamJourney.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace DreamJourney.EditorTools
{
    /// <summary>
    /// 第一关「森林中的记忆入口」的场景生成与静态校验工具。
    /// 菜单入口：DreamJourney/生成第一关场景 Level1、DreamJourney/校验第一关场景 Level1。
    /// 命令行入口：-executeMethod DreamJourney.EditorTools.Level1Builder.BuildLevel1
    /// 本脚本只负责“搭建关卡”，不修改 PlayerController、动画、原始美术资源与 SampleScene。
    /// </summary>
    public static class Level1Builder
    {
        // ---------------- 资源路径常量 ----------------
        private const string ScenePath = "Assets/Scenes/Level1.unity";
        private const string TilesFolder = "Assets/Tilemaps/Tiles";
        private const string LevelTilesFolder = "Assets/Tilemaps/Tiles/Level1";
        private const string TilesetPath = "Assets/Tilemaps/Tiles/IMG_1685.PNG";
        private const string BackgroundTilePath = "Assets/Tilemaps/Maps/背景.asset";
        private const string PlaceholderFolder = "Assets/Art/Sprites/Mechanisms/Placeholder";
        private const string PlayerPrefabPath = "Assets/Prefabs/Player/Player.prefab";
        private const string BoxPrefabPath = "Assets/Prefabs/Mechanisms/PushableBox.prefab";
        private const string PlatePrefabPath = "Assets/Prefabs/Mechanisms/PressurePlate.prefab";
        private const string DoorPrefabPath = "Assets/Prefabs/Mechanisms/Door.prefab";
        private const string FragmentPrefabPath = "Assets/Prefabs/Puzzle/MemoryFragment.prefab";
        private const string ExitPrefabPath = "Assets/Prefabs/Puzzle/LevelExit.prefab";

        // ---------------- 瓦片切片编号（对应 IMG_1685_0 ~ IMG_1685_17） ----------------
        // 红框（地面/平台，可站立）：T0~T2 树冠顶、T9~T11 草皮顶、T14/T15 泥土、T17 石块
        // 蓝框（装饰，不阻挡玩家）：T3~T5 山坡、T6/T8 树冠碎片、T7 树干顶、T12/T16 树干、T13 树枝
        private const int CanopyTopLeft = 0;
        private const int CanopyTopMid = 1;
        private const int CanopyTopRight = 2;
        private const int HillLeft = 3;
        private const int HillRight = 4;
        private const int BushSmall = 5;
        private const int CanopyFragLeft = 6;
        private const int TrunkTop = 7;
        private const int CanopyFragRight = 8;
        private const int GrassLeft = 9;
        private const int GrassMid = 10;
        private const int GrassRight = 11;
        private const int TrunkA = 12;
        private const int Branch = 13;
        private const int DirtA = 14;
        private const int DirtB = 15;
        private const int TrunkB = 16;
        private const int Stone = 17;

        // ---------------- 关卡关键坐标（单位：世界单位，1 格 = 1 单位） ----------------
        private const float SpawnX = 0.5f;
        private const float SpawnY = 0.6f;
        private const float BoxX = 53.5f;
        private const float BoxY = 0.5f;
        private const float PlateX = 57.5f;
        private const float PlateCenterY = 0.1333f; // 压力板贴图 30×8 像素 = 1 × 0.267 单位，抬高半个身位使其正好贴在地面上
        private const float DoorX = 62.5f;
        private const float DoorY = 1f;
        private const float FragmentX = 87f;
        private const float FragmentY = 4.65f; // Q_high 高台顶面 y=4 + 0.65（与旧版高度约定一致，触发圈可与玩家碰撞体重叠）
        private const float ExitX = 95.5f;
        private const float ExitY = 1f;

        // ---------------- 地图可见边界（相机边界与左右隐形墙共用这一组数据） ----------------
        private const float MapLeft = -3f;   // 最左侧地面瓦片左缘
        private const float MapRight = 99f;  // 区域五地面最右侧瓦片右缘（地面格 86..98）
        private const float MapBottom = -3f; // 地面最底行（row -3）下缘
        private const float MapTop = 8f;     // 相机允许看到的最上方（高台 Q_high 顶面 y=4，留出跳跃空间）
        private const int BackgroundColumns = 10;
        private const int BackgroundRows = 3;

        // ---------------- 跳跃能力参数（来自第二阶段对 PlayerController 的理论估算） ----------------
        private const float JumpApex = 1.225f;      // 单跳最高点（按住空格）
        private const float JumpRiseTime = 0.51f;   // 到达顶点时间
        private const float FallAcceleration = 24.525f; // 下落加速度 = 9.81 * fallMultiplier(2.5)
        private const float RunSpeed = 5f;          // 水平最大速度
        private const float SafeMargin = 0.4f;      // 可达性判断的保守安全余量

        private sealed class SurfaceRun
        {
            public int XMin;
            public int XMax;
            public int TopY;
            public bool Reachable;
        }

        // =====================================================================
        // 一、生成第一关场景
        // =====================================================================

        /// <summary>
        /// 生成第一关完整场景并保存为 Assets/Scenes/Level1.unity。
        /// </summary>
        [MenuItem("DreamJourney/生成第一关场景 Level1")]
        public static void BuildLevel1()
        {
            Debug.Log("[Level1Builder] 开始生成第一关场景...");
            EnsureFolder("Assets/Tilemaps/Tiles", "Level1");
            EnsureFolder("Assets/Art/Sprites/Mechanisms", "Placeholder");

            Tile backgroundTile = AssetDatabase.LoadAssetAtPath<Tile>(BackgroundTilePath);
            if (backgroundTile == null)
            {
                throw new Exception("找不到背景瓦片：" + BackgroundTilePath);
            }

            // 1. 新建空场景（不触碰 SampleScene）
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 2. 背景层：仅装饰，无碰撞，Sorting Layer = Background
            GameObject gridObject = new GameObject("Grid");
            Grid grid = gridObject.AddComponent<Grid>();
            grid.cellSize = new Vector3(1f, 1f, 0f);

            GameObject backgroundObject = new GameObject("BackGround");
            backgroundObject.transform.SetParent(gridObject.transform, false);
            backgroundObject.transform.localPosition = new Vector3(0f, 0f, 1f);
            backgroundObject.layer = 0;
            Tilemap backgroundTilemap = backgroundObject.AddComponent<Tilemap>();
            TilemapRenderer backgroundRenderer = backgroundObject.AddComponent<TilemapRenderer>();
            backgroundRenderer.sortingLayerName = "Background";
            backgroundRenderer.sortingOrder = 0;
            FillBackgroundTilemap(backgroundTilemap, backgroundTile);

            // 3. 地面层：Ground 层 + 瓦片碰撞 + 合并碰撞体
            int groundLayer = LayerMask.NameToLayer("Ground");
            if (groundLayer < 0)
            {
                throw new Exception("工程中缺少 Ground 层，请先在 Tags and Layers 中配置。");
            }

            GameObject groundObject = CreateTilemapObject("Ground_Tilemap", gridObject.transform, groundLayer, "Default", 1);
            Tilemap groundTilemap = groundObject.GetComponent<Tilemap>();
            FillGroundTilemap(groundTilemap);
            ConfigureSolidTilemapPhysics(groundObject);

            // 4. 浮空平台层：同样在 Ground 层，玩家可站立、可被地面检测识别
            GameObject platformObject = CreateTilemapObject("Platform_Tilemap", gridObject.transform, groundLayer, "Default", 1);
            Tilemap platformTilemap = platformObject.GetComponent<Tilemap>();
            FillPlatformTilemap(platformTilemap);
            ConfigureSolidTilemapPhysics(platformObject);

            // 5. 装饰层：只渲染，不加任何碰撞体，Order 0 位于地面之下
            GameObject decorationObject = CreateTilemapObject("Decoration_Tilemap", gridObject.transform, 0, "Default", 0);
            Tilemap decorationTilemap = decorationObject.GetComponent<Tilemap>();
            FillDecorationTilemap(decorationTilemap);

            // 6. 出生点标记与玩家（Prefab 实例）
            GameObject spawnPointObject = new GameObject("PlayerSpawnPoint");
            spawnPointObject.transform.position = new Vector3(SpawnX, SpawnY, 0f);
            GameObject playerObject = CreatePlayerInstance(new Vector3(SpawnX, SpawnY, 0f));

            // 7. 相机（Main Camera + Cinemachine 虚拟相机）
            CreateCameraObjects(playerObject.transform, new Vector3(SpawnX, SpawnY, 0f));

            // 8. 机关/收集/出口占位 Prefab 实例
            CreatePlaceholderInstances();

            // 9. 地图左右边界（隐形墙，防止走出地图）与掉落兜底区
            CreateBoundaries();
            CreateFallRecoveryZone(spawnPointObject.transform);

            // 10. 保存场景并登记到 Build Settings
            SaveSceneAndRegister();

            Debug.Log("[Level1Builder] 第一关场景生成完成：" + ScenePath);
        }

        private static GameObject CreateTilemapObject(string objectName, Transform parent, int layer, string sortingLayerName, int sortingOrder)
        {
            GameObject tilemapObject = new GameObject(objectName);
            tilemapObject.transform.SetParent(parent, false);
            tilemapObject.layer = layer;
            tilemapObject.AddComponent<Tilemap>();
            TilemapRenderer renderer = tilemapObject.AddComponent<TilemapRenderer>();
            renderer.sortingLayerName = sortingLayerName;
            renderer.sortingOrder = sortingOrder;
            return tilemapObject;
        }

        /// <summary>
        /// 给地面/平台瓦片地图添加碰撞：静态刚体 + TilemapCollider2D + CompositeCollider2D。
        /// 合并碰撞体可以消除相邻瓦片之间的接缝，避免角色走路时被“卡脚”。
        /// </summary>
        private static void ConfigureSolidTilemapPhysics(GameObject tilemapObject)
        {
            Rigidbody2D body = tilemapObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Static;
            TilemapCollider2D tilemapCollider = tilemapObject.AddComponent<TilemapCollider2D>();
            CompositeCollider2D composite = tilemapObject.AddComponent<CompositeCollider2D>();
            tilemapCollider.usedByComposite = true;
            composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
            composite.GenerateGeometry();
        }

        // =====================================================================
        // 二、瓦片填充
        // =====================================================================

        private static void FillBackgroundTilemap(Tilemap background, Tile backgroundTile)
        {
            // 背景图每张 12 × 8.34 单位，按 12 / 8 的间距平铺覆盖整关（x -6 ~ 114，y -7 ~ 17.34）
            int[] columns = { -6, 6, 18, 30, 42, 54, 66, 78, 90, 102 };
            int[] rows = { -7, 1, 9 };
            foreach (int column in columns)
            {
                foreach (int row in rows)
                {
                    background.SetTile(new Vector3Int(column, row, 0), backgroundTile);
                }
            }
        }

        /// <summary>
        /// 地面瓦片：三段主地面（区域一入口、区域三机关区、区域五出口）+ 教学台阶与出口前小台阶。
        /// 约定：地面顶面 y=0 时，row -1 为草皮、row -2 为泥土、row -3 为石块。
        /// 区域二、区域四为地面断层，只用 Platform_Tilemap 的浮空平台连接。
        /// </summary>
        private static void FillGroundTilemap(Tilemap ground)
        {
            BuildGroundSegment(ground, -3, 12);  // 区域一：森林入口，顶面 y=0（表面 x -3..13）
            BuildGroundSegment(ground, 45, 69);  // 区域三：机关谜题区，顶面 y=0（表面 x 45..70）
            BuildGroundSegment(ground, 86, 98);  // 区域五：森林出口，顶面 y=0（表面 x 86..99）

            // 区域一教学台阶 S1：x 3..5，顶面 y=1（row 0 草皮），row -1 改为泥土使台阶连成整体
            SetGrassRun(ground, 3, 5, 0);
            SetDirtRun(ground, 3, 5, -1);

            // 区域一教学台阶 S2：x 6..8，顶面 y=2（row 1 草皮，row 0 泥土），row -1 同样改为泥土
            SetGrassRun(ground, 6, 8, 1);
            SetDirtRun(ground, 6, 8, 0);
            SetDirtRun(ground, 6, 8, -1);

            // 区域五出口前的小台阶：x 90..92，顶面 y=1
            SetGrassRun(ground, 90, 92, 0);
            SetDirtRun(ground, 90, 92, -1);
        }

        private static void BuildGroundSegment(Tilemap ground, int xStart, int xEnd)
        {
            SetGrassRun(ground, xStart, xEnd, -1);
            SetDirtRun(ground, xStart, xEnd, -2);
            SetStoneRun(ground, xStart, xEnd, -3);
        }

        /// <summary>
        /// 浮空平台瓦片：
        /// 区域二 F1~F5（连续跳跃）+ E1（树冠支线高台）+ G2（尽头小岛）；
        /// 区域四 P_a、P_b、P_c + Q_high（记忆碎片高台）。
        /// 所有相邻平台均满足单跳可达：爬升 1 格时水平间隙不超过 2 格，平跳间隙不超过 3 格，下落间隙不超过 3 格。
        /// </summary>
        private static void FillPlatformTilemap(Tilemap platform)
        {
            // ---------- 区域二：断裂的森林小径（x 13 ~ 45） ----------
            // F1：x 15..17，顶面 y=1，与区域一地面右缘（x=13）间隙 2 格、高 1 格
            SetGrassRun(platform, 15, 17, 0);
            SetDirtRun(platform, 15, 17, -1);

            // F2：x 20..21，顶面 y=2，与 F1 间隙 2 格、高 1 格
            SetGrassRun(platform, 20, 21, 1);
            SetDirtRun(platform, 20, 21, 0);

            // F3：x 24..26，顶面 y=2，与 F2 间隙 2 格、同高
            SetGrassRun(platform, 24, 26, 1);
            SetDirtRun(platform, 24, 26, 0);

            // F4：x 29..31，顶面 y=1，与 F3 间隙 2 格、低 1 格
            SetGrassRun(platform, 29, 31, 0);
            SetDirtRun(platform, 29, 31, -1);

            // F5：x 34..36，顶面 y=2，与 F4 间隙 2 格、高 1 格
            SetGrassRun(platform, 34, 36, 1);
            SetDirtRun(platform, 34, 36, 0);

            // E1：x 37..39，树冠支线高台，顶面 y=3；
            // 从 F5 右缘（x=37）原地起跳即可登上，也可从 E1 直接落到 G2（下落 2 格）。
            // 使用带 Grid 方形碰撞的新瓦片，保证顶面平整。
            Tile canopyLeft = GetOrCreateCanopyPlatformTile("Canopy_Platform_Left", CanopyTopLeft);
            Tile canopyMid = GetOrCreateCanopyPlatformTile("Canopy_Platform_Mid", CanopyTopMid);
            Tile canopyRight = GetOrCreateCanopyPlatformTile("Canopy_Platform_Right", CanopyTopRight);
            platform.SetTile(new Vector3Int(37, 2, 0), canopyLeft);
            platform.SetTile(new Vector3Int(38, 2, 0), canopyMid);
            platform.SetTile(new Vector3Int(39, 2, 0), canopyRight);

            // G2：x 40..42，顶面 y=1，区域二尽头小岛（从 F5 下落 1 格、间隙 3 格；从 E1 下落 2 格）
            SetGrassRun(platform, 40, 42, 0);
            SetDirtRun(platform, 40, 42, -1);

            // ---------- 区域四：记忆碎片区域（x 70 ~ 86） ----------
            // P_a：x 72..73，顶面 y=1，与区域三地面右缘（x=70）间隙 2 格、高 1 格
            SetGrassRun(platform, 72, 73, 0);
            SetDirtRun(platform, 72, 73, -1);

            // P_b：x 76..78，顶面 y=2，与 P_a 间隙 2 格、高 1 格
            SetGrassRun(platform, 76, 78, 1);
            SetDirtRun(platform, 76, 78, 0);

            // P_c：x 81..83，顶面 y=3，与 P_b 间隙 2 格、高 1 格
            SetGrassRun(platform, 81, 83, 2);
            SetDirtRun(platform, 81, 83, 1);

            // Q_high：x 86..87，顶面 y=4，记忆碎片高台；
            // 从 P_c 间隙 2 格、高 1 格跳上，也可直接落到区域五地面（下落 4 格）。
            SetGrassRun(platform, 86, 87, 3);
            SetDirtRun(platform, 86, 87, 2);
        }

        /// <summary>
        /// 装饰瓦片：全部为蓝框装饰素材，不参与碰撞。
        /// </summary>
        private static void FillDecorationTilemap(Tilemap decoration)
        {
            // 区域一：背景树 A、小山坡、灌木
            PlaceTree(decoration, -1);
            decoration.SetTile(new Vector3Int(-3, 0, 0), LoadTile(BushSmall));
            decoration.SetTile(new Vector3Int(1, 0, 0), LoadTile(HillLeft));
            decoration.SetTile(new Vector3Int(2, 0, 0), LoadTile(HillRight));
            decoration.SetTile(new Vector3Int(10, 0, 0), LoadTile(BushSmall));

            // 区域二：树冠高台 E1 下方的树冠底边（纯装饰，不参与碰撞），以及 G2 小岛上的灌木
            decoration.SetTile(new Vector3Int(37, 1, 0), LoadTile(CanopyFragLeft));
            decoration.SetTile(new Vector3Int(38, 1, 0), LoadTile(TrunkTop));
            decoration.SetTile(new Vector3Int(39, 1, 0), LoadTile(CanopyFragRight));
            decoration.SetTile(new Vector3Int(41, 1, 0), LoadTile(BushSmall));

            // 区域三：背景树 B（带树枝）、山坡与灌木（避开箱子推动路径 x 53..58）
            PlaceTree(decoration, 47);
            decoration.SetTile(new Vector3Int(48, 1, 0), LoadTile(Branch));
            decoration.SetTile(new Vector3Int(66, 0, 0), LoadTile(BushSmall));
            decoration.SetTile(new Vector3Int(67, 0, 0), LoadTile(HillLeft));
            decoration.SetTile(new Vector3Int(68, 0, 0), LoadTile(HillRight));

            // 区域五：出口旁灌木与背景树 C
            decoration.SetTile(new Vector3Int(88, 0, 0), LoadTile(BushSmall));
            PlaceTree(decoration, 97);
            decoration.SetTile(new Vector3Int(98, 0, 0), LoadTile(BushSmall));
        }

        /// <summary>
        /// 在装饰层摆放一棵完整的树：树干两格 + 树冠两层（3 格宽）。
        /// trunkColumn 为树干所在的列，树干底部位于地面顶面 y=0 上。
        /// </summary>
        private static void PlaceTree(Tilemap decoration, int trunkColumn)
        {
            decoration.SetTile(new Vector3Int(trunkColumn, 0, 0), LoadTile(TrunkB));
            decoration.SetTile(new Vector3Int(trunkColumn, 1, 0), LoadTile(TrunkA));
            decoration.SetTile(new Vector3Int(trunkColumn - 1, 2, 0), LoadTile(CanopyFragLeft));
            decoration.SetTile(new Vector3Int(trunkColumn, 2, 0), LoadTile(TrunkTop));
            decoration.SetTile(new Vector3Int(trunkColumn + 1, 2, 0), LoadTile(CanopyFragRight));
            decoration.SetTile(new Vector3Int(trunkColumn - 1, 3, 0), LoadTile(CanopyTopLeft));
            decoration.SetTile(new Vector3Int(trunkColumn, 3, 0), LoadTile(CanopyTopMid));
            decoration.SetTile(new Vector3Int(trunkColumn + 1, 3, 0), LoadTile(CanopyTopRight));
        }

        private static Tile LoadTile(int sliceIndex)
        {
            string path = TilesFolder + "/IMG_1685_" + sliceIndex + ".asset";
            Tile tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
            if (tile == null)
            {
                throw new Exception("找不到瓦片资源：" + path);
            }
            return tile;
        }

        private static void SetGrassRun(Tilemap tilemap, int xStart, int xEnd, int row)
        {
            if (xStart == xEnd)
            {
                tilemap.SetTile(new Vector3Int(xStart, row, 0), LoadTile(GrassMid));
                return;
            }

            for (int x = xStart; x <= xEnd; x++)
            {
                int slice = x == xStart ? GrassLeft : (x == xEnd ? GrassRight : GrassMid);
                tilemap.SetTile(new Vector3Int(x, row, 0), LoadTile(slice));
            }
        }

        private static void SetDirtRun(Tilemap tilemap, int xStart, int xEnd, int row)
        {
            for (int x = xStart; x <= xEnd; x++)
            {
                int slice = ((x - xStart) % 2 == 0) ? DirtA : DirtB;
                tilemap.SetTile(new Vector3Int(x, row, 0), LoadTile(slice));
            }
        }

        private static void SetStoneRun(Tilemap tilemap, int xStart, int xEnd, int row)
        {
            for (int x = xStart; x <= xEnd; x++)
            {
                tilemap.SetTile(new Vector3Int(x, row, 0), LoadTile(Stone));
            }
        }

        // =====================================================================
        // 三、新增瓦片与占位贴图
        // =====================================================================

        /// <summary>
        /// 树冠顶瓦片原素材边缘透明、默认碰撞形状不规则。
        /// 这里新建引用同一张切片、但碰撞类型为 Grid（整格方形）的瓦片资产，保证平台顶面平整。
        /// 原始 IMG_1685_*.asset 不做任何修改。
        /// </summary>
        private static Tile GetOrCreateCanopyPlatformTile(string assetName, int sliceIndex)
        {
            string path = LevelTilesFolder + "/" + assetName + ".asset";
            Tile existing = AssetDatabase.LoadAssetAtPath<Tile>(path);
            if (existing != null)
            {
                return existing;
            }

            Sprite sprite = LoadTilesetSprite("IMG_1685_" + sliceIndex);
            if (sprite == null)
            {
                throw new Exception("在瓦片图集中找不到切片：IMG_1685_" + sliceIndex);
            }

            Tile tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = sprite;
            tile.color = Color.white;
            tile.flags = TileFlags.LockColor;
            tile.colliderType = Tile.ColliderType.Grid;
            AssetDatabase.CreateAsset(tile, path);
            return tile;
        }

        private static Sprite LoadTilesetSprite(string spriteName)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(TilesetPath);
            foreach (UnityEngine.Object asset in assets)
            {
                Sprite sprite = asset as Sprite;
                if (sprite != null && sprite.name == spriteName)
                {
                    return sprite;
                }
            }
            return null;
        }

        private static Sprite GetOrCreatePlaceholderSprite(string fileName, int width, int height, Func<int, int, Color32> painter)
        {
            string path = PlaceholderFolder + "/" + fileName + ".png";
            if (!File.Exists(path))
            {
                Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
                Color32[] pixels = new Color32[width * height];
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        pixels[y * width + x] = painter(x, y);
                    }
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }

            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 30f;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                throw new Exception("占位贴图导入失败：" + path);
            }
            return sprite;
        }

        private static Color32 PaintBox(int x, int y)
        {
            bool border = x < 2 || x > 27 || y < 2 || y > 27;
            if (border) return new Color32(74, 48, 30, 255);
            // 横向木板缝
            if (y == 9 || y == 19) return new Color32(118, 80, 46, 255);
            // 交叉加固条
            if (Mathf.Abs(x - 14) == Mathf.Abs(y - 14) && Mathf.Abs(x - 14) < 9) return new Color32(118, 80, 46, 255);
            return new Color32(150, 104, 62, 255);
        }

        private static Color32 PaintPressurePlate(int x, int y)
        {
            if (x == 0 || x == 29 || y == 0) return new Color32(64, 68, 74, 255);
            if (y >= 6) return new Color32(180, 186, 190, 255);
            return new Color32(120, 126, 132, 255);
        }

        private static Color32 PaintDoor(int x, int y)
        {
            const float centerX = 14.5f;
            const float centerY = 40f;
            const float radius = 14.5f;
            bool insideArch = y <= 40 || (x - centerX) * (x - centerX) + (y - centerY) * (y - centerY) <= radius * radius;
            if (!insideArch) return new Color32(0, 0, 0, 0);
            bool border = x < 3 || x > 26 || y < 2 || y > 57
                || (y > 40 && (x - centerX) * (x - centerX) + (y - centerY) * (y - centerY) > (radius - 3f) * (radius - 3f));
            if (border) return new Color32(88, 62, 120, 255);
            if (x == 10 || x == 19) return new Color32(102, 76, 140, 255);
            if ((x - 21) * (x - 21) + (y - 26) * (y - 26) <= 4) return new Color32(240, 214, 120, 255);
            return new Color32(126, 96, 168, 255);
        }

        private static Color32 PaintMemoryFragment(int x, int y)
        {
            float distance = Mathf.Abs(x - 11.5f) + Mathf.Abs(y - 11.5f);
            if (distance > 11.5f) return new Color32(0, 0, 0, 0);
            if (distance > 8.5f) return new Color32(120, 230, 255, 255);
            if (distance > 4.5f) return new Color32(190, 246, 255, 255);
            return new Color32(255, 255, 255, 255);
        }

        private static Color32 PaintLevelExit(int x, int y)
        {
            const float centerX = 14.5f;
            const float centerY = 40f;
            const float radius = 14.5f;
            bool insideArch = y <= 40 || (x - centerX) * (x - centerX) + (y - centerY) * (y - centerY) <= radius * radius;
            if (!insideArch) return new Color32(0, 0, 0, 0);
            bool border = x < 3 || x > 26 || y < 2 || y > 57
                || (y > 40 && (x - centerX) * (x - centerX) + (y - centerY) * (y - centerY) > (radius - 3f) * (radius - 3f));
            if (border) return new Color32(70, 190, 190, 255);
            byte green = (byte)Mathf.Lerp(120f, 235f, y / 59f);
            return new Color32(60, green, 220, 255);
        }

        // =====================================================================
        // 四、玩家、相机、占位对象与边界
        // =====================================================================

        private static GameObject CreatePlayerInstance(Vector3 position)
        {
            Sprite playerSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Sprites/Player/stand1_01.PNG");
            RuntimeAnimatorController controllerAsset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/Player/Player.controller");
            PhysicsMaterial2D zeroFriction = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>("Assets/Art/Materials/ZeroFriction.physicsMaterial2D");
            if (playerSprite == null || controllerAsset == null || zeroFriction == null)
            {
                throw new Exception("玩家所需资源缺失，请检查 stand1_01 / Player.controller / ZeroFriction");
            }

            GameObject playerObject = new GameObject("Player");
            playerObject.layer = LayerMask.NameToLayer("Player");
            playerObject.tag = "Player";
            playerObject.transform.position = position;

            SpriteRenderer spriteRenderer = playerObject.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = playerSprite;
            spriteRenderer.sortingLayerName = "Player";
            spriteRenderer.sortingOrder = 0;

            // Rigidbody2D 序列化参数与 SampleScene 中的玩家保持一致（运行时由 PlayerController.Awake 设置插值与连续检测）
            Rigidbody2D body = playerObject.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Dynamic;
            body.mass = 1f;
            body.drag = 0f;
            body.angularDrag = 0.05f;
            body.gravityScale = 1f;
            body.sharedMaterial = zeroFriction;

            BoxCollider2D collider = playerObject.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(0.42369568f, 0.32496095f);
            collider.offset = new Vector2(0.048903704f, -0.37085283f);

            Animator animator = playerObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = controllerAsset;

            GameObject groundCheckObject = new GameObject("GroundCheck");
            groundCheckObject.transform.SetParent(playerObject.transform, false);
            groundCheckObject.transform.localPosition = new Vector3(0.04f, -0.516f, 0f);

            PlayerController playerController = playerObject.AddComponent<PlayerController>();
            playerController.moveSpeed = 5f;
            playerController.acceleration = 80f;
            playerController.deceleration = 80f;
            playerController.jumpForce = 5f;
            playerController.fallMultiplier = 2.5f;
            playerController.lowJumpMultiplier = 2f;
            playerController.coyoteTime = 0.12f;
            playerController.jumpBufferTime = 0.12f;
            playerController.maxJumps = 2;
            playerController.groundCheck = groundCheckObject.transform;
            playerController.groundCheckSize = new Vector2(0.25f, 0.2f);
            playerController.groundLayer = 1 << LayerMask.NameToLayer("Ground");
            playerController.enableVerticalControl = false;
            playerController.animator = animator;
            playerController.spriteRenderer = spriteRenderer;
            playerController.runThreshold = 0.1f;
            playerController.walkSpeedScale = 1f;
            playerController.freezeWalkInAir = false;

            PrefabUtility.SaveAsPrefabAssetAndConnect(playerObject, PlayerPrefabPath, InteractionMode.AutomatedAction);
            return playerObject;
        }

        private static void CreateCameraObjects(Transform playerTransform, Vector3 startPosition)
        {
            Vector3 cameraPosition = new Vector3(startPosition.x, startPosition.y + 1f, -10f);

            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = cameraPosition;
            Camera cameraComponent = cameraObject.AddComponent<Camera>();
            cameraComponent.orthographic = true;
            cameraComponent.orthographicSize = 2.71f;
            cameraComponent.clearFlags = CameraClearFlags.SolidColor;
            cameraComponent.backgroundColor = new Color(0.19215687f, 0.3019608f, 0.4745098f, 0f);
            cameraComponent.nearClipPlane = 0.3f;
            cameraComponent.farClipPlane = 1000f;
            cameraObject.AddComponent<AudioListener>();
            cameraObject.AddComponent<CinemachineBrain>();

            GameObject virtualCameraObject = new GameObject("Virtual Camera");
            virtualCameraObject.transform.position = cameraPosition;
            CinemachineVirtualCamera virtualCamera = virtualCameraObject.AddComponent<CinemachineVirtualCamera>();
            // 2D 横版相机只跟随位置，不旋转：不要设置 LookAt，也不要挂 Aim(Composer)。
            // 一旦有 Aim，FramingTransposer 水平阻尼造成的滞后会让 Composer 把相机转出 XY 平面；
            // 再叠加 FramingTransposer 的 Target Movement Only，相机会绕玩家漂移成 3D 斜角，
            // 表现为背景变窄倾斜、平台透视变形、角色被压扁。
            virtualCamera.Follow = playerTransform;
            LensSettings lens = virtualCamera.m_Lens;
            lens.Orthographic = true;
            lens.OrthographicSize = 2.71f;
            virtualCamera.m_Lens = lens;

            // 关键：显式添加 2D 正交相机标准的 Body（FramingTransposer），否则相机不会跟随玩家。
            CinemachineFramingTransposer framingTransposer = virtualCamera.GetCinemachineComponent<CinemachineFramingTransposer>();
            if (framingTransposer == null)
            {
                framingTransposer = virtualCamera.AddCinemachineComponent<CinemachineFramingTransposer>();
            }
            framingTransposer.m_CameraDistance = 10f;
            framingTransposer.m_XDamping = 0.35f;
            framingTransposer.m_YDamping = 0.35f;
            framingTransposer.m_ZDamping = 0f;
            framingTransposer.m_DeadZoneWidth = 0f;
            framingTransposer.m_DeadZoneHeight = 0f;

            // 2D 相机边界：用 CinemachineConfiner2D 把屏幕边缘限制在地图可见矩形 [MapLeft, MapRight] × [MapBottom, MapTop] 内，
            // 避免玩家靠近地图起点/终点时露出地图外的空白。Polygon 只作为边界数据（Trigger，不参与物理碰撞）。
            GameObject boundsObject = new GameObject("CameraBounds");
            boundsObject.layer = 0;
            boundsObject.transform.position = Vector3.zero;
            PolygonCollider2D boundsCollider = boundsObject.AddComponent<PolygonCollider2D>();
            boundsCollider.isTrigger = true;
            boundsCollider.points = new[]
            {
                new Vector2(MapLeft, MapBottom),
                new Vector2(MapRight, MapBottom),
                new Vector2(MapRight, MapTop),
                new Vector2(MapLeft, MapTop)
            };

            CinemachineConfiner2D confiner = virtualCameraObject.AddComponent<CinemachineConfiner2D>();
            confiner.m_BoundingShape2D = boundsCollider;
            confiner.m_Damping = 0.2f;
            confiner.m_MaxWindowSize = 2.71f;
        }

        private static void CreatePlaceholderInstances()
        {
            // 机关占位：可推箱子、压力板、门（暂时没有交互脚本，门碰撞体处于禁用状态，不阻挡通路）
            Sprite boxSprite = GetOrCreatePlaceholderSprite("PH_Box", 30, 30, PaintBox);
            GameObject boxObject = new GameObject("PushableBox");
            boxObject.layer = LayerMask.NameToLayer("Mechanism");
            SpriteRenderer boxRenderer = boxObject.AddComponent<SpriteRenderer>();
            boxRenderer.sprite = boxSprite;
            boxRenderer.sortingLayerName = "Default";
            boxRenderer.sortingOrder = 2;
            BoxCollider2D boxCollider = boxObject.AddComponent<BoxCollider2D>();
            boxCollider.size = new Vector2(1f, 1f);
            Rigidbody2D boxBody = boxObject.AddComponent<Rigidbody2D>();
            boxBody.bodyType = RigidbodyType2D.Dynamic;
            boxBody.mass = 1f;
            boxBody.gravityScale = 1f;
            boxBody.constraints = RigidbodyConstraints2D.FreezeRotation;
            CreatePlaceholderPrefab(boxObject, BoxPrefabPath, new Vector3(BoxX, BoxY, 0f));

            Sprite plateSprite = GetOrCreatePlaceholderSprite("PH_PressurePlate", 30, 8, PaintPressurePlate);
            GameObject plateObject = new GameObject("PressurePlate");
            plateObject.layer = LayerMask.NameToLayer("Mechanism");
            SpriteRenderer plateRenderer = plateObject.AddComponent<SpriteRenderer>();
            plateRenderer.sprite = plateSprite;
            plateRenderer.sortingLayerName = "Default";
            plateRenderer.sortingOrder = 2;
            BoxCollider2D plateCollider = plateObject.AddComponent<BoxCollider2D>();
            plateCollider.isTrigger = true;
            plateCollider.size = new Vector2(1f, 0.2667f);
            plateCollider.offset = Vector2.zero;
            CreatePlaceholderPrefab(plateObject, PlatePrefabPath, new Vector3(PlateX, PlateCenterY, 0f));

            Sprite doorSprite = GetOrCreatePlaceholderSprite("PH_Door", 30, 60, PaintDoor);
            GameObject doorObject = new GameObject("Door");
            doorObject.layer = LayerMask.NameToLayer("Mechanism");
            SpriteRenderer doorRenderer = doorObject.AddComponent<SpriteRenderer>();
            doorRenderer.sprite = doorSprite;
            doorRenderer.sortingLayerName = "Default";
            doorRenderer.sortingOrder = 2;
            BoxCollider2D doorCollider = doorObject.AddComponent<BoxCollider2D>();
            doorCollider.size = new Vector2(1f, 2f);
            doorCollider.enabled = false; // 正式门逻辑实现前保持禁用，避免堵死通往出口的路线
            CreatePlaceholderPrefab(doorObject, DoorPrefabPath, new Vector3(DoorX, DoorY, 0f));

            // 记忆碎片占位（位于 M1 平台上方，需连续两次跳跃到达）
            Sprite fragmentSprite = GetOrCreatePlaceholderSprite("PH_MemoryFragment", 24, 24, PaintMemoryFragment);
            GameObject fragmentObject = new GameObject("MemoryFragment");
            fragmentObject.layer = LayerMask.NameToLayer("Pickup");
            fragmentObject.tag = "MemoryFragment";
            SpriteRenderer fragmentRenderer = fragmentObject.AddComponent<SpriteRenderer>();
            fragmentRenderer.sprite = fragmentSprite;
            fragmentRenderer.sortingLayerName = "Default";
            fragmentRenderer.sortingOrder = 2;
            CircleCollider2D fragmentCollider = fragmentObject.AddComponent<CircleCollider2D>();
            fragmentCollider.isTrigger = true;
            fragmentCollider.radius = 0.35f;
            CreatePlaceholderPrefab(fragmentObject, FragmentPrefabPath, new Vector3(FragmentX, FragmentY, 0f));

            // 关卡出口占位
            Sprite exitSprite = GetOrCreatePlaceholderSprite("PH_LevelExit", 30, 60, PaintLevelExit);
            GameObject exitObject = new GameObject("LevelExit");
            exitObject.layer = LayerMask.NameToLayer("Interactable");
            exitObject.tag = "LevelExit";
            SpriteRenderer exitRenderer = exitObject.AddComponent<SpriteRenderer>();
            exitRenderer.sprite = exitSprite;
            exitRenderer.sortingLayerName = "Default";
            exitRenderer.sortingOrder = 2;
            BoxCollider2D exitCollider = exitObject.AddComponent<BoxCollider2D>();
            exitCollider.isTrigger = true;
            exitCollider.size = new Vector2(1f, 2f);
            CreatePlaceholderPrefab(exitObject, ExitPrefabPath, new Vector3(ExitX, ExitY, 0f));
        }

        private static void CreatePlaceholderPrefab(GameObject tempObject, string prefabPath, Vector3 scenePosition)
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(tempObject, prefabPath);
            UnityEngine.Object.DestroyImmediate(tempObject);
            if (prefab == null)
            {
                throw new Exception("Prefab 保存失败：" + prefabPath);
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.position = scenePosition;
        }

        private static void CreateBoundaries()
        {
            // 左右隐形边界墙：放在 Default 层，只阻挡玩家，不会被地面检测当作地面
            GameObject wallsRoot = new GameObject("LevelWalls");
            wallsRoot.layer = 0;
            CreateWall(wallsRoot.transform, "LeftWall", new Vector3(MapLeft - 0.25f, 3f, 0f), new Vector2(0.5f, 12f));
            CreateWall(wallsRoot.transform, "RightWall", new Vector3(MapRight - 0.25f, 3f, 0f), new Vector2(0.5f, 12f));
        }

        private static void CreateWall(Transform parent, string wallName, Vector3 position, Vector2 size)
        {
            GameObject wall = new GameObject(wallName);
            wall.transform.SetParent(parent, false);
            wall.transform.position = position;
            wall.layer = 0;
            BoxCollider2D wallCollider = wall.AddComponent<BoxCollider2D>();
            wallCollider.size = size;
        }

        private static void CreateFallRecoveryZone(Transform spawnPoint)
        {
            // 掉落兜底区：覆盖整张地图（并向左右各多留 10 格），玩家掉进任何断层都会重生
            GameObject zoneObject = new GameObject("FallRecoveryZone");
            zoneObject.layer = 0;
            zoneObject.transform.position = new Vector3((MapLeft + MapRight) * 0.5f, -7f, 0f);
            BoxCollider2D zoneCollider = zoneObject.AddComponent<BoxCollider2D>();
            zoneCollider.isTrigger = true;
            zoneCollider.size = new Vector2((MapRight - MapLeft) + 20f, 1f);
            FallRecoveryZone recovery = zoneObject.AddComponent<FallRecoveryZone>();
            SerializedObject serializedZone = new SerializedObject(recovery);
            serializedZone.FindProperty("respawnPoint").objectReferenceValue = spawnPoint;
            serializedZone.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SaveSceneAndRegister()
        {
            Scene scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new Exception("场景保存失败：" + ScenePath);
            }

            List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
            scenes.RemoveAll(item => item.path == ScenePath);
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
        }

        private static void EnsureFolder(string parentFolder, string folderName)
        {
            string fullPath = parentFolder + "/" + folderName;
            if (!AssetDatabase.IsValidFolder(fullPath))
            {
                AssetDatabase.CreateFolder(parentFolder, folderName);
            }
        }

        // =====================================================================
        // 五、静态校验（打开磁盘上的 Level1 场景，逐项检查）
        // =====================================================================

        /// <summary>
        /// 打开保存后的 Level1 场景，检查对象、组件、碰撞层、Sorting、可达性等。
        /// 任何一项失败都会抛出异常，批处理模式下返回非零退出码。
        /// </summary>
        [MenuItem("DreamJourney/校验第一关场景 Level1")]
        public static void ValidateLevel1()
        {
            if (!File.Exists(ScenePath))
            {
                throw new Exception("场景不存在：" + ScenePath);
            }
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            List<string> errors = new List<string>();
            List<string> notes = new List<string>();

            GameObject groundObject = FindSceneObject("Ground_Tilemap", errors);
            GameObject platformObject = FindSceneObject("Platform_Tilemap", errors);
            GameObject decorationObject = FindSceneObject("Decoration_Tilemap", errors);
            GameObject backgroundObject = FindSceneObject("BackGround", errors);
            GameObject gridObject = FindSceneObject("Grid", errors);
            GameObject playerObject = FindSceneObject("Player", errors);
            GameObject spawnPointObject = FindSceneObject("PlayerSpawnPoint", errors);
            GameObject mainCameraObject = FindSceneObject("Main Camera", errors);
            GameObject virtualCameraObject = FindSceneObject("Virtual Camera", errors);
            GameObject boxObject = FindSceneObject("PushableBox", errors);
            GameObject plateObject = FindSceneObject("PressurePlate", errors);
            GameObject doorObject = FindSceneObject("Door", errors);
            GameObject fragmentObject = FindSceneObject("MemoryFragment", errors);
            GameObject exitObject = FindSceneObject("LevelExit", errors);
            GameObject fallZoneObject = FindSceneObject("FallRecoveryZone", errors);
            GameObject wallsObject = FindSceneObject("LevelWalls", errors);
            if (errors.Count > 0)
            {
                Fail(errors);
            }

            int groundLayer = LayerMask.NameToLayer("Ground");
            int playerLayer = LayerMask.NameToLayer("Player");

            if (groundObject.transform.parent != gridObject.transform
                || platformObject.transform.parent != gridObject.transform
                || decorationObject.transform.parent != gridObject.transform
                || backgroundObject.transform.parent != gridObject.transform)
            {
                errors.Add("Tilemap 对象的父级必须是 Grid");
            }

            Tilemap groundTilemap = CheckSolidTilemap(groundObject, groundLayer, "Ground_Tilemap", 1, errors, notes);
            Tilemap platformTilemap = CheckSolidTilemap(platformObject, groundLayer, "Platform_Tilemap", 1, errors, notes);
            CheckDecorationTilemap(decorationObject, errors, notes);
            CheckBackgroundTilemap(backgroundObject, errors, notes);
            CheckPlayer(playerObject, playerLayer, groundLayer, errors, notes);
            CheckCamera(mainCameraObject, virtualCameraObject, playerObject, errors, notes);
            CheckPlaceholder(boxObject, "Mechanism", typeof(Rigidbody2D), typeof(BoxCollider2D), errors, notes);
            CheckPlaceholder(plateObject, "Mechanism", typeof(BoxCollider2D), null, errors, notes);
            CheckPlaceholder(doorObject, "Mechanism", typeof(BoxCollider2D), null, errors, notes);
            CheckPlaceholder(fragmentObject, "Pickup", typeof(CircleCollider2D), null, errors, notes);
            CheckPlaceholder(exitObject, "Interactable", typeof(BoxCollider2D), null, errors, notes);
            CheckBoundaries(wallsObject, fallZoneObject, spawnPointObject, errors, notes);

            if (groundTilemap != null && platformTilemap != null)
            {
                CheckReachability(groundTilemap, platformTilemap, spawnPointObject.transform.position,
                    exitObject.transform.position, fragmentObject.transform.position,
                    boxObject.transform.position, plateObject.transform.position, doorObject.transform.position,
                    errors, notes);
            }

            Debug.Log("[Level1Validator] 校验记录：\n" + string.Join("\n", notes));
            if (errors.Count > 0)
            {
                Fail(errors);
            }
            Debug.Log("[Level1Validator] PASS：第一关场景结构、碰撞层、排序与可达性全部通过。");
        }

        private static GameObject FindSceneObject(string objectName, List<string> errors)
        {
            GameObject found = GameObject.Find(objectName);
            if (found == null)
            {
                errors.Add("场景缺少对象：" + objectName);
            }
            return found;
        }

        private static Tilemap CheckSolidTilemap(GameObject tilemapObject, int expectedLayer, string label, int expectedOrder, List<string> errors, List<string> notes)
        {
            Tilemap tilemap = tilemapObject.GetComponent<Tilemap>();
            TilemapRenderer renderer = tilemapObject.GetComponent<TilemapRenderer>();
            TilemapCollider2D tilemapCollider = tilemapObject.GetComponent<TilemapCollider2D>();
            CompositeCollider2D composite = tilemapObject.GetComponent<CompositeCollider2D>();
            Rigidbody2D body = tilemapObject.GetComponent<Rigidbody2D>();

            if (tilemap == null) errors.Add(label + " 缺少 Tilemap");
            if (renderer == null) errors.Add(label + " 缺少 TilemapRenderer");
            if (tilemapCollider == null) errors.Add(label + " 缺少 TilemapCollider2D");
            if (composite == null) errors.Add(label + " 缺少 CompositeCollider2D");
            if (body == null) errors.Add(label + " 缺少 Rigidbody2D");
            if (tilemap == null) return null;

            if (tilemapObject.layer != expectedLayer)
            {
                errors.Add(label + " 的 Layer 应为 Ground(" + expectedLayer + ")，当前为 " + tilemapObject.layer);
            }
            if (renderer != null && (renderer.sortingLayerName != "Default" || renderer.sortingOrder != expectedOrder))
            {
                errors.Add(label + " 的 Sorting 应为 Default/" + expectedOrder + "，当前为 " + renderer.sortingLayerName + "/" + renderer.sortingOrder);
            }
            if (tilemapCollider != null && !tilemapCollider.usedByComposite)
            {
                errors.Add(label + " 的 TilemapCollider2D 未启用 Used By Composite");
            }
            if (body != null && body.bodyType != RigidbodyType2D.Static)
            {
                errors.Add(label + " 的 Rigidbody2D 应为 Static");
            }
            if (composite != null && composite.pathCount == 0)
            {
                errors.Add(label + " 的 CompositeCollider2D 没有生成任何碰撞轮廓");
            }

            int cellCount = CountTileCells(tilemap);
            if (cellCount == 0) errors.Add(label + " 没有任何瓦片");
            notes.Add(label + "：格数=" + cellCount + "，碰撞轮廓数=" + (composite != null ? composite.pathCount : 0) + "，Layer=" + tilemapObject.layer);
            return tilemap;
        }

        private static void CheckDecorationTilemap(GameObject decorationObject, List<string> errors, List<string> notes)
        {
            Tilemap tilemap = decorationObject.GetComponent<Tilemap>();
            TilemapRenderer renderer = decorationObject.GetComponent<TilemapRenderer>();
            if (tilemap == null || renderer == null)
            {
                errors.Add("Decoration_Tilemap 缺少 Tilemap 或 TilemapRenderer");
                return;
            }
            if (decorationObject.GetComponents<Collider2D>().Length > 0)
            {
                errors.Add("Decoration_Tilemap 不允许挂任何 Collider2D（装饰层不应阻挡玩家）");
            }
            if (renderer.sortingLayerName != "Default" || renderer.sortingOrder != 0)
            {
                errors.Add("Decoration_Tilemap 的 Sorting 应为 Default/0");
            }
            notes.Add("Decoration_Tilemap：格数=" + CountTileCells(tilemap) + "，无碰撞体，Sorting=Default/0");
        }

        private static void CheckBackgroundTilemap(GameObject backgroundObject, List<string> errors, List<string> notes)
        {
            Tilemap tilemap = backgroundObject.GetComponent<Tilemap>();
            TilemapRenderer renderer = backgroundObject.GetComponent<TilemapRenderer>();
            if (tilemap == null || renderer == null)
            {
                errors.Add("BackGround 缺少 Tilemap 或 TilemapRenderer");
                return;
            }
            if (backgroundObject.GetComponents<Collider2D>().Length > 0)
            {
                errors.Add("BackGround 不应有 Collider2D");
            }
            if (renderer.sortingLayerName != "Background")
            {
                errors.Add("BackGround 的 Sorting Layer 应为 Background，当前为 " + renderer.sortingLayerName);
            }
            int cellCount = CountTileCells(tilemap);
            int expectedBackgroundCells = BackgroundColumns * BackgroundRows;
            if (cellCount != expectedBackgroundCells)
            {
                errors.Add("BackGround 瓦片数应为 " + expectedBackgroundCells + "，当前为 " + cellCount);
            }
            notes.Add("BackGround：格数=" + cellCount + "，Sorting=Background/" + renderer.sortingOrder);
        }

        private static void CheckPlayer(GameObject playerObject, int playerLayer, int groundLayer, List<string> errors, List<string> notes)
        {
            PlayerController controller = playerObject.GetComponent<PlayerController>();
            Rigidbody2D body = playerObject.GetComponent<Rigidbody2D>();
            BoxCollider2D collider = playerObject.GetComponent<BoxCollider2D>();
            Animator animator = playerObject.GetComponent<Animator>();
            SpriteRenderer renderer = playerObject.GetComponent<SpriteRenderer>();

            if (controller == null) errors.Add("Player 缺少 PlayerController");
            if (body == null) errors.Add("Player 缺少 Rigidbody2D");
            if (collider == null) errors.Add("Player 缺少 BoxCollider2D");
            if (animator == null) errors.Add("Player 缺少 Animator");
            if (renderer == null) errors.Add("Player 缺少 SpriteRenderer");
            if (controller == null || body == null || collider == null || animator == null || renderer == null) return;

            if (playerObject.tag != "Player") errors.Add("Player 的 Tag 应为 Player");
            if (playerObject.layer != playerLayer) errors.Add("Player 的 Layer 应为 Player");
            if (renderer.sortingLayerName != "Player") errors.Add("Player 的 Sorting Layer 应为 Player");
            if (animator.runtimeAnimatorController == null) errors.Add("Player 的 Animator 未绑定 Controller");
            if (body.bodyType != RigidbodyType2D.Dynamic || !Mathf.Approximately(body.gravityScale, 1f))
            {
                errors.Add("Player 的 Rigidbody2D 参数与预期不符（应为 Dynamic、Gravity Scale = 1）");
            }
            if (body.sharedMaterial == null || body.sharedMaterial.name != "ZeroFriction")
            {
                errors.Add("Player 的 Rigidbody2D 应使用 ZeroFriction 物理材质");
            }
            if (controller.groundCheck == null) errors.Add("PlayerController.groundCheck 未赋值");
            if (controller.groundLayer.value != (1 << groundLayer))
            {
                errors.Add("PlayerController.groundLayer 应为 Ground 层掩码 " + (1 << groundLayer) + "，当前为 " + controller.groundLayer.value);
            }
            if (!Mathf.Approximately(controller.moveSpeed, 5f) || !Mathf.Approximately(controller.jumpForce, 5f) || controller.maxJumps != 2)
            {
                errors.Add("PlayerController 核心参数（moveSpeed/jumpForce/maxJumps）与 SampleScene 不一致");
            }
            notes.Add("Player：Layer=Player，Tag=Player，Sorting=Player，groundLayer=" + controller.groundLayer.value
                + "，moveSpeed=" + controller.moveSpeed + "，jumpForce=" + controller.jumpForce + "，maxJumps=" + controller.maxJumps
                + "，Collider=" + collider.size.x.ToString("F3") + "x" + collider.size.y.ToString("F3"));
        }

        private static void CheckCamera(GameObject mainCameraObject, GameObject virtualCameraObject, GameObject playerObject, List<string> errors, List<string> notes)
        {
            Camera cameraComponent = mainCameraObject.GetComponent<Camera>();
            CinemachineBrain brain = mainCameraObject.GetComponent<CinemachineBrain>();
            CinemachineVirtualCamera virtualCamera = virtualCameraObject.GetComponent<CinemachineVirtualCamera>();
            if (cameraComponent == null) { errors.Add("Main Camera 缺少 Camera"); return; }
            if (brain == null) errors.Add("Main Camera 缺少 CinemachineBrain");
            if (virtualCamera == null) { errors.Add("Virtual Camera 缺少 CinemachineVirtualCamera"); return; }
            if (!cameraComponent.orthographic || !Mathf.Approximately(cameraComponent.orthographicSize, 2.71f))
            {
                errors.Add("Main Camera 应为正交相机且 Orthographic Size = 2.71");
            }
            if (mainCameraObject.GetComponent<AudioListener>() == null) errors.Add("Main Camera 缺少 AudioListener");
            if (virtualCamera.Follow != playerObject.transform) errors.Add("Virtual Camera 的 Follow 应指向 Player");
            // 2D 相机必须保持固定旋转 (0,0,0)：不能设置 LookAt，也不能挂 Aim(Composer)。
            // 否则相机在跟随滞后时会旋转，并借助 Target Movement Only 漂移出 XY 平面，造成画面倾斜、变形。
            if (virtualCamera.LookAt != null) errors.Add("Virtual Camera 的 LookAt 应为空（2D 相机不能有朝向目标）");
            if (Quaternion.Angle(virtualCameraObject.transform.rotation, Quaternion.identity) > 0.01f)
            {
                errors.Add("Virtual Camera 的 Rotation 应为 (0,0,0)");
            }
            if (virtualCamera.GetCinemachineComponent<CinemachineFramingTransposer>() == null)
            {
                errors.Add("Virtual Camera 缺少 Body 组件（CinemachineFramingTransposer），相机不会跟随玩家移动");
            }
            if (virtualCamera.GetCinemachineComponent<CinemachineComposer>() != null)
            {
                errors.Add("Virtual Camera 不应挂 Aim 组件（CinemachineComposer），否则 2D 相机会旋转漂移");
            }

            // 相机边界：CinemachineConfiner2D + 覆盖整张地图可见范围的矩形 PolygonCollider2D
            CinemachineConfiner2D confiner = virtualCameraObject.GetComponent<CinemachineConfiner2D>();
            if (confiner == null)
            {
                errors.Add("Virtual Camera 缺少 CinemachineConfiner2D，相机靠近地图边缘时会露出地图外空白");
            }
            else
            {
                PolygonCollider2D boundsCollider = confiner.m_BoundingShape2D as PolygonCollider2D;
                if (boundsCollider == null)
                {
                    errors.Add("CinemachineConfiner2D 未绑定 PolygonCollider2D 地图边界（CameraBounds）");
                }
                else
                {
                    Bounds bounds = boundsCollider.bounds;
                    if (bounds.min.x > MapLeft + 0.01f || bounds.max.x < MapRight - 0.01f
                        || bounds.min.y > MapBottom + 0.01f || bounds.max.y < MapTop - 0.01f)
                    {
                        errors.Add("CameraBounds 应覆盖地图可见范围 x[" + MapLeft + ", " + MapRight + "] y[" + MapBottom + ", " + MapTop + "]");
                    }
                    if (confiner.m_MaxWindowSize < cameraComponent.orthographicSize - 0.001f)
                    {
                        errors.Add("CinemachineConfiner2D 的 Max Window Size 不应小于相机 Orthographic Size");
                    }
                    notes.Add("Camera 边界：CinemachineConfiner2D，范围 x[" + bounds.min.x + ", " + bounds.max.x + "] y[" + bounds.min.y + ", " + bounds.max.y + "]，Damping=" + confiner.m_Damping);
                }
            }
            notes.Add("Camera：正交 Size=" + cameraComponent.orthographicSize + "，Follow=" + (virtualCamera.Follow != null ? virtualCamera.Follow.name : "null")
                + "，Body=FramingTransposer，无 Aim（固定旋转 0,0,0）");
        }

        private static void CheckPlaceholder(GameObject target, string expectedLayerName, Type requiredComponent, Type optionalComponent, List<string> errors, List<string> notes)
        {
            int expectedLayer = LayerMask.NameToLayer(expectedLayerName);
            if (target.layer != expectedLayer)
            {
                errors.Add(target.name + " 的 Layer 应为 " + expectedLayerName);
            }
            if (target.GetComponent(requiredComponent) == null)
            {
                errors.Add(target.name + " 缺少组件 " + requiredComponent.Name);
            }
            if (optionalComponent != null && target.GetComponent(optionalComponent) == null)
            {
                errors.Add(target.name + " 缺少组件 " + optionalComponent.Name);
            }
            if (target.GetComponent<SpriteRenderer>() == null)
            {
                errors.Add(target.name + " 缺少 SpriteRenderer（占位显示）");
            }
            notes.Add(target.name + "：位置=" + target.transform.position + "，Layer=" + expectedLayerName + "，Tag=" + target.tag);
        }

        private static void CheckBoundaries(GameObject wallsObject, GameObject fallZoneObject, GameObject spawnPointObject, List<string> errors, List<string> notes)
        {
            if (wallsObject.GetComponentsInChildren<BoxCollider2D>().Length < 2)
            {
                errors.Add("LevelWalls 应包含左右两堵 BoxCollider2D 边界墙");
            }
            BoxCollider2D zoneCollider = fallZoneObject.GetComponent<BoxCollider2D>();
            FallRecoveryZone recovery = fallZoneObject.GetComponent<FallRecoveryZone>();
            if (zoneCollider == null || !zoneCollider.isTrigger) errors.Add("FallRecoveryZone 需要一个 Trigger 的 BoxCollider2D");
            if (recovery == null) errors.Add("FallRecoveryZone 缺少 FallRecoveryZone 脚本");
            if (recovery != null)
            {
                SerializedObject serializedZone = new SerializedObject(recovery);
                SerializedProperty respawnProperty = serializedZone.FindProperty("respawnPoint");
                if (respawnProperty == null || respawnProperty.objectReferenceValue == null)
                {
                    errors.Add("FallRecoveryZone.respawnPoint 未绑定 PlayerSpawnPoint");
                }
                else if (respawnProperty.objectReferenceValue != spawnPointObject.transform)
                {
                    errors.Add("FallRecoveryZone.respawnPoint 应指向 PlayerSpawnPoint");
                }
            }
            notes.Add("边界与兜底：LevelWalls 子碰撞体数=" + wallsObject.GetComponentsInChildren<BoxCollider2D>().Length
                + "，FallRecoveryZone 中心=" + fallZoneObject.transform.position + "，尺寸=" + (zoneCollider != null ? zoneCollider.size.ToString() : "null"));
        }

        /// <summary>
        /// 按当前玩家跳跃能力做静态可达性分析：
        /// 把地面/平台瓦片地图中“上方为空”的格子提取为可站立表面，用保守的单跳规则做 BFS。
        /// </summary>
        private static void CheckReachability(Tilemap groundTilemap, Tilemap platformTilemap, Vector3 spawnPosition,
            Vector3 exitPosition, Vector3 fragmentPosition, Vector3 boxPosition, Vector3 platePosition, Vector3 doorPosition,
            List<string> errors, List<string> notes)
        {
            HashSet<Vector2Int> solidCells = new HashSet<Vector2Int>();
            CollectCells(groundTilemap, solidCells);
            CollectCells(platformTilemap, solidCells);

            // 1. 提取可站立顶面并合并为连续的水平段
            List<SurfaceRun> surfaces = new List<SurfaceRun>();
            foreach (Vector2Int cell in solidCells)
            {
                if (solidCells.Contains(new Vector2Int(cell.x, cell.y + 1)))
                {
                    continue; // 上方还有实心格子，不是顶面
                }
                int topY = cell.y + 1;
                SurfaceRun run = surfaces.FirstOrDefault(item => item.TopY == topY && item.XMax == cell.x);
                if (run != null)
                {
                    run.XMax = cell.x + 1;
                }
                else
                {
                    surfaces.Add(new SurfaceRun { XMin = cell.x, XMax = cell.x + 1, TopY = topY });
                }
            }
            bool merged = true;
            while (merged)
            {
                merged = false;
                for (int i = 0; i < surfaces.Count && !merged; i++)
                {
                    for (int j = i + 1; j < surfaces.Count; j++)
                    {
                        if (surfaces[i].TopY == surfaces[j].TopY && surfaces[i].XMax == surfaces[j].XMin)
                        {
                            surfaces[i].XMax = surfaces[j].XMax;
                            surfaces.RemoveAt(j);
                            merged = true;
                            break;
                        }
                        if (surfaces[i].TopY == surfaces[j].TopY && surfaces[j].XMax == surfaces[i].XMin)
                        {
                            surfaces[j].XMax = surfaces[i].XMax;
                            surfaces.RemoveAt(i);
                            merged = true;
                            break;
                        }
                    }
                }
            }
            surfaces = surfaces.OrderBy(item => item.XMin).ToList();

            // 2. 出生点必须站在某个可站立表面上，且脚底位置不能卡在实心格子里
            int startIndex = surfaces.FindIndex(item =>
                spawnPosition.x >= item.XMin && spawnPosition.x <= item.XMax
                && spawnPosition.y >= item.TopY && spawnPosition.y <= item.TopY + 1.5f);
            if (startIndex < 0)
            {
                errors.Add("出生点 (x=" + spawnPosition.x + ", y=" + spawnPosition.y + ") 不在任何可站立表面上");
                return;
            }

            // 3. 从出生表面出发做 BFS
            surfaces[startIndex].Reachable = true;
            Queue<int> pending = new Queue<int>();
            pending.Enqueue(startIndex);
            while (pending.Count > 0)
            {
                int currentIndex = pending.Dequeue();
                for (int nextIndex = 0; nextIndex < surfaces.Count; nextIndex++)
                {
                    if (surfaces[nextIndex].Reachable) continue;
                    if (!CanJumpBetween(surfaces[currentIndex], surfaces[nextIndex])) continue;
                    surfaces[nextIndex].Reachable = true;
                    pending.Enqueue(nextIndex);
                }
            }

            // 4. 输出每个表面的信息
            foreach (SurfaceRun surface in surfaces)
            {
                notes.Add("表面 [" + surface.XMin + ", " + surface.XMax + "] 顶面 y=" + surface.TopY
                    + " → " + (surface.Reachable ? "可达" : "不可达"));
            }

            // 5. 判定：所有表面可达、出口可达、记忆碎片平台可达、机关区可达
            List<string> unreachable = surfaces.Where(item => !item.Reachable)
                .Select(item => "[" + item.XMin + ", " + item.XMax + "]@y=" + item.TopY).ToList();
            if (unreachable.Count > 0)
            {
                errors.Add("存在不可到达的平台：" + string.Join(", ", unreachable));
            }
            CheckSurfaceTarget("关卡出口", surfaces, exitPosition, errors, notes);
            CheckSurfaceTarget("记忆碎片平台", surfaces, fragmentPosition, errors, notes);
            CheckSurfaceTarget("可推箱子", surfaces, boxPosition, errors, notes);
            CheckSurfaceTarget("压力板", surfaces, platePosition, errors, notes);
            CheckSurfaceTarget("门", surfaces, doorPosition, errors, notes);
        }

        private static void CheckSurfaceTarget(string label, List<SurfaceRun> surfaces, Vector3 position, List<string> errors, List<string> notes)
        {
            SurfaceRun surface = surfaces.FirstOrDefault(item =>
                position.x >= item.XMin && position.x <= item.XMax
                && position.y >= item.TopY - 0.05f && position.y <= item.TopY + 2.5f);
            if (surface == null)
            {
                errors.Add(label + " 位置 " + position + " 下方没有可站立表面");
                return;
            }
            if (!surface.Reachable)
            {
                errors.Add(label + " 所在的表面 [" + surface.XMin + ", " + surface.XMax + "]@y=" + surface.TopY + " 不可达");
            }
        }

        private static int CountTileCells(Tilemap tilemap)
        {
            int count = 0;
            foreach (Vector3Int position in tilemap.cellBounds.allPositionsWithin)
            {
                if (tilemap.HasTile(position))
                {
                    count++;
                }
            }
            return count;
        }

        private static void CollectCells(Tilemap tilemap, HashSet<Vector2Int> target)
        {
            foreach (Vector3Int position in tilemap.cellBounds.allPositionsWithin)
            {
                if (tilemap.HasTile(position))
                {
                    target.Add(new Vector2Int(position.x, position.y));
                }
            }
        }

        /// <summary>
        /// 单跳可达规则（保守估计）：
        /// 1) 爬升高度差不超过 1 格（理论顶点 1.225）；
        /// 2) 水平间距（边缘到边缘）不超过该高度差下的理论最远距离减去安全余量。
        /// </summary>
        private static bool CanJumpBetween(SurfaceRun from, SurfaceRun to)
        {
            float gap = to.XMin - from.XMax;
            float heightDifference = to.TopY - from.TopY;
            if (heightDifference > 1f)
            {
                return false;
            }
            if (heightDifference > JumpApex)
            {
                return false;
            }
            float fallHeight = JumpApex - heightDifference;
            float fallTime = Mathf.Sqrt(2f * fallHeight / FallAcceleration);
            float horizontalReach = RunSpeed * (JumpRiseTime + fallTime);
            return gap <= horizontalReach - SafeMargin;
        }

        private static void Fail(List<string> errors)
        {
            foreach (string error in errors)
            {
                Debug.LogError("[Level1Validator] FAIL：" + error);
            }
            throw new Exception("[Level1Validator] 校验未通过，共 " + errors.Count + " 项错误。");
        }
    }
}
