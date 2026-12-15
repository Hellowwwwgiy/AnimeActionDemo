using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using AnimeDemo.CameraRig;
using AnimeDemo.Combat;
using AnimeDemo.Core;
using AnimeDemo.Data;
using AnimeDemo.Enemy;
using AnimeDemo.Player;
using AnimeDemo.Rendering;
using AnimeDemo.Shop;
using AnimeDemo.Spells;
using AnimeDemo.UI;
using AnimeDemo.Visuals;

namespace AnimeDemo.EditorTools
{
    /// <summary>
    /// 一键生成序章场景：赛博朋克十字路口（两条街 + 四角四栋楼）。
    /// 菜单：AnimeDemo/生成序章场景
    /// </summary>
    public static class AnimeDemoSceneBuilder
    {
        const string ProjectRoot = "Assets/_Project";
        const string ScenePath = ProjectRoot + "/Scenes/Prologue.unity";
        const string LegacyScenePath = ProjectRoot + "/Scenes/AnimeDemo.unity";
        const string MaterialFolder = ProjectRoot + "/Materials";
        const string PrefabFolder = ProjectRoot + "/Prefabs";
        const string ConfigFolder = ProjectRoot + "/Config";

        // 序章街区尺寸
        const float StreetHalfWidth = 5f;    // 街道半宽（单条街宽 10）
        const float BlockEdge = 40f;         // 街区外边界
        const float SidewalkHeight = 0.22f;  // 人行道高度

        [MenuItem("AnimeDemo/生成序章场景", false, 0)]
        public static void BuildScene()
        {
            BuildSceneInternal(true);
        }

        /// <summary>
        /// 供命令行一键启动使用：场景不存在时自动生成，然后打开场景并进入 Play 模式。
        /// 命令行：Unity.exe -projectPath &lt;工程路径&gt; -executeMethod AnimeDemo.EditorTools.AnimeDemoSceneBuilder.AutoPlay
        /// </summary>
        [MenuItem("AnimeDemo/一键试玩", false, 1)]
        public static void AutoPlay()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.Log("AnimeDemo：已经处于播放模式，无需再次启动。");
                return;
            }

            // 场景完全由代码生成，每次启动都重建一次，避免加载到旧版本场景/预制体
            Debug.Log("AnimeDemo：正在按当前代码重新生成序章场景……");
            BuildSceneInternal(false);

            if (!File.Exists(ScenePath))
            {
                Debug.LogError("AnimeDemo：场景生成失败，请查看 Console 中的报错信息。");
                return;
            }

            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorApplication.delayCall += EnterPlayModeWhenReady;
        }

        /// <summary>
        /// 答辩/报告用：重建场景后进入 Play，并自动跑 5 组画质配置的性能基准，
        /// 结束后在工程根目录 Reports/ 下生成逐帧 CSV，并打印汇总表。
        /// </summary>
        [MenuItem("AnimeDemo/性能基准测试", false, 3)]
        public static void RunPerformanceBenchmark()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.Log("AnimeDemo：请先退出播放模式再运行性能基准。");
                return;
            }

            BuildSceneInternal(false);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var benchmark = new GameObject("PerformanceBenchmark");
            benchmark.AddComponent<AnimeDemo.Diagnostics.PerformanceBenchmark>();

            EditorApplication.delayCall += EnterPlayModeWhenReady;
        }

        static void EnterPlayModeWhenReady()
        {
            if (EditorApplication.isPlaying)
            {
                return;
            }

            // 等待资源导入与脚本编译结束，否则 isPlaying 会被编译器重置
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += EnterPlayModeWhenReady;
                return;
            }

            EditorApplication.isPlaying = true;
        }

        static void BuildSceneInternal(bool interactive)
        {
            if (EditorApplication.isPlaying)
            {
                if (interactive)
                {
                    EditorUtility.DisplayDialog("提示", "请先退出播放模式再生成场景。", "确定");
                }
                return;
            }

            Shader toonShader = Shader.Find("AnimeDemo/AnimeToon");
            Shader neonShader = Shader.Find("AnimeDemo/NeonUnlit");
            if (toonShader == null || neonShader == null)
            {
                const string message = "没有找到 AnimeDemo/AnimeToon 或 AnimeDemo/NeonUnlit。\n请确认 Assets/_Project/Shaders 下的着色器存在，并且 Console 里没有编译错误。";
                if (interactive)
                {
                    EditorUtility.DisplayDialog("缺少着色器", message, "确定");
                }
                else
                {
                    Debug.LogError("AnimeDemo：" + message);
                }
                return;
            }

            EnsureFolders();

            AttackConfigSO attackConfig = LoadOrCreateAttackConfig();

            // 地面专用着色器：没有描边外扩、没有法线贴图、不接收阴影，
            // 从根源上消除转动视角时大片地面的闪烁
            Shader groundShader = Shader.Find("AnimeDemo/GroundSurface");
            if (groundShader == null) groundShader = toonShader;

            MaterialSet materials = CreateMaterials(toonShader, neonShader, groundShader);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 重置地图：把旧的竞技场场景资产一并删掉，避免与序章并存
            RemoveLegacyScene();

            SetupSkybox();
            SetupLighting();
            CreatePrologueDistrict(materials);

            GameObject player = CreatePlayer(materials, attackConfig);
            GameObject enemyPrefab = CreateEnemyPrefab(materials);
            GameObject bossPrefab = CreateBossPrefab(materials);
            Transform[] spawnPoints = CreateSpawnPoints();
            EnemySpawner spawner = CreateSpawner(enemyPrefab, bossPrefab, spawnPoints);

            CreateCamera(player.transform);
            CreateHud(player, spawner);
            CreateGameManager();
            CreateWeather();

            OptimizeScene();

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.LogError("场景保存失败：" + ScenePath);
                return;
            }

            AddSceneToBuildSettings();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);

            if (interactive)
            {
                EditorUtility.DisplayDialog(
                    "序章场景已生成",
                    "场景路径：" + ScenePath + "\n\n" +
                    "赛博朋克十字路口：两条街 + 四角四栋楼。\n" +
                    "直接点击 Play 即可试玩。\n\n" +
                    "操作：\n" +
                    "  WASD  移动\n" +
                    "  空格  跳跃\n" +
                    "  Shift 冲刺（带无敌帧）\n" +
                    "  鼠标左键  三段连击\n" +
                    "  鼠标右键  下压前戳（进阶长棍后解锁）\n" +
                    "  Esc   暂停 / 继续\n" +
                    "  R     失败后重开",
                    "开始试玩");
            }
            else
            {
                Debug.Log("AnimeDemo：序章场景已生成 " + ScenePath);
            }
        }

        static void RemoveLegacyScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(LegacyScenePath) == null) return;

            AssetDatabase.DeleteAsset(LegacyScenePath);
            Debug.Log("AnimeDemo：已移除旧的竞技场场景 " + LegacyScenePath);
        }

        // ------------------------------------------------------------------ 目录 / 资源
        static void EnsureFolders()
        {
            CreateFolderIfMissing(ProjectRoot);
            CreateFolderIfMissing(ProjectRoot + "/Scenes");
            CreateFolderIfMissing(MaterialFolder);
            CreateFolderIfMissing(PrefabFolder);
            CreateFolderIfMissing(ConfigFolder);
        }

        static void CreateFolderIfMissing(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;

            string parent = Path.GetDirectoryName(folder);
            string name = Path.GetFileName(folder);
            if (!string.IsNullOrEmpty(parent)) AssetDatabase.CreateFolder(parent, name);
        }

        static AttackConfigSO LoadOrCreateAttackConfig()
        {
            string path = ConfigFolder + "/AttackConfig.asset";
            var config = AssetDatabase.LoadAssetAtPath<AttackConfigSO>(path);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<AttackConfigSO>();
                AssetDatabase.CreateAsset(config, path);
            }
            return config;
        }

        class MaterialSet
        {
            public Material player;
            public Material playerAccent;
            public Material enemy;
            public Material enemyAccent;
            public Material bossBody;
            public Material bossAccent;
            public Material bossFire;
            public Material asphalt;
            public Material sidewalk;
            public Material building;
            public Material trim;
            public Material line;
            public Material dark;
            public Material windowCyan;
            public Material windowAmber;
            public Material neonCyan;
            public Material neonMagenta;
            public Material neonAmber;
        }

        static MaterialSet CreateMaterials(Shader shader, Shader neonShader, Shader groundShader)
        {
            // 路面标线用专用贴花着色器：多边形偏移 + 不写深度，彻底避免与地面抢深度导致闪烁
            Shader decalShader = Shader.Find("AnimeDemo/RoadDecal");
            if (decalShader == null) decalShader = shader;

            var set = new MaterialSet
            {
                player = GetOrCreateMaterial(MaterialFolder + "/M_Player.mat", shader,
                    new Color(0.26f, 0.52f, 0.78f), new Color(0.08f, 0.16f, 0.30f), new Color(0.30f, 0.62f, 0.95f), 0.05f),

                playerAccent = GetOrCreateMaterial(MaterialFolder + "/M_PlayerAccent.mat", shader,
                    new Color(0.68f, 0.76f, 0.86f), new Color(0.16f, 0.22f, 0.36f), new Color(0.40f, 0.70f, 0.95f), 0.04f),

                enemy = GetOrCreateMaterial(MaterialFolder + "/M_Enemy.mat", shader,
                    new Color(0.86f, 0.34f, 0.56f), new Color(0.26f, 0.08f, 0.2f), new Color(1f, 0.45f, 0.7f), 0.05f),

                enemyAccent = GetOrCreateMaterial(MaterialFolder + "/M_EnemyAccent.mat", shader,
                    new Color(0.32f, 0.14f, 0.24f), new Color(0.1f, 0.05f, 0.1f), new Color(0.9f, 0.3f, 0.6f), 0.04f),

                // 小 Boss：火红配色 + 橙红边缘光，配合身周火焰粒子
                bossBody = GetOrCreateMaterial(MaterialFolder + "/M_BossBody.mat", shader,
                    new Color(0.86f, 0.13f, 0.07f), new Color(0.32f, 0.04f, 0.03f), new Color(1f, 0.45f, 0.12f), 0.06f),

                bossAccent = GetOrCreateMaterial(MaterialFolder + "/M_BossAccent.mat", shader,
                    new Color(0.16f, 0.05f, 0.04f), new Color(0.05f, 0.02f, 0.02f), new Color(1f, 0.3f, 0.05f), 0.04f),

                bossFire = GetOrCreateNeonMaterial(MaterialFolder + "/M_BossFire.mat", neonShader,
                    new Color(1f, 0.45f, 0.06f), 2.6f),

                // 湿沥青：暗色 + 菲涅尔反光，模拟雨夜路面
                asphalt = GetOrCreateMaterial(MaterialFolder + "/M_Asphalt.mat", shader,
                    new Color(0.05f, 0.05f, 0.075f), new Color(0.02f, 0.02f, 0.035f), new Color(0.25f, 0.35f, 0.7f), 0f,
                    0.25f, new Color(0.35f, 0.55f, 1f), 5f),

                // 人行道与路缘石改用地面专用着色器：
                // 没有描边外扩壳、没有法线贴图、不接收阴影，避免转动视角时整片明暗跳变
                sidewalk = GetOrCreateGroundMaterial(MaterialFolder + "/M_Sidewalk.mat", groundShader,
                    new Color(0.12f, 0.12f, 0.17f), new Color(0.05f, 0.05f, 0.08f)),

                building = GetOrCreateMaterial(MaterialFolder + "/M_Building.mat", shader,
                    new Color(0.09f, 0.09f, 0.13f), new Color(0.04f, 0.04f, 0.06f), new Color(0.45f, 0.3f, 0.8f), 0f),

                trim = GetOrCreateGroundMaterial(MaterialFolder + "/M_Trim.mat", groundShader,
                    new Color(0.18f, 0.19f, 0.26f), new Color(0.08f, 0.08f, 0.12f)),

                line = GetOrCreateDecalMaterial(MaterialFolder + "/M_RoadLine.mat", decalShader,
                    new Color(0.72f, 0.70f, 0.50f)),

                dark = GetOrCreateMaterial(MaterialFolder + "/M_Dark.mat", shader,
                    new Color(0.03f, 0.03f, 0.06f), new Color(0.02f, 0.02f, 0.03f), new Color(0f, 0f, 0f), 0f)
            };

            // 霓虹亮度抬到 1 以上，配合 Bloom 阈值 1.0：只有灯带/招牌发光，角色与地面不泛光
            set.neonCyan = GetOrCreateNeonMaterial(MaterialFolder + "/M_NeonCyan.mat", neonShader,
                new Color(0.10f, 0.95f, 1f), 2.3f);
            set.neonMagenta = GetOrCreateNeonMaterial(MaterialFolder + "/M_NeonMagenta.mat", neonShader,
                new Color(1f, 0.15f, 0.62f), 2.1f);
            set.neonAmber = GetOrCreateNeonMaterial(MaterialFolder + "/M_NeonAmber.mat", neonShader,
                new Color(1f, 0.55f, 0.12f), 1.9f);

            // 角色是画面主体：边缘光压到 0.45，避免与 Bloom 叠加后刺眼
            set.player.SetFloat("_RimIntensity", 0.45f);
            set.playerAccent.SetFloat("_RimIntensity", 0.45f);
            EditorUtility.SetDirty(set.player);
            EditorUtility.SetDirty(set.playerAccent);
            set.windowCyan = GetOrCreateNeonMaterial(MaterialFolder + "/M_WindowCyan.mat", neonShader,
                new Color(0.35f, 0.85f, 1f), 0.9f);
            set.windowAmber = GetOrCreateNeonMaterial(MaterialFolder + "/M_WindowAmber.mat", neonShader,
                new Color(1f, 0.72f, 0.38f), 0.85f);

            // 程序化纹理：沥青路面、人行道与楼体的混凝土
            ApplySurfaceTextures(set);

            return set;
        }

        /// <summary>生成并导入程序化纹理，套到地面、人行道与楼体材质上。</summary>
        static void ApplySurfaceTextures(MaterialSet set)
        {
            string folder = "Assets/_Project/Textures";
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);

            Texture2D asphaltAlbedo = CreateTextureAsset(folder + "/T_Asphalt_Albedo.png",
                ProceduralTextures.AsphaltAlbedo(256), false);
            Texture2D asphaltNormal = CreateTextureAsset(folder + "/T_Asphalt_Normal.png",
                ProceduralTextures.AsphaltNormal(256), true);
            Texture2D concreteAlbedo = CreateTextureAsset(folder + "/T_Concrete_Albedo.png",
                ProceduralTextures.ConcreteAlbedo(256), false);
            Texture2D concreteNormal = CreateTextureAsset(folder + "/T_Concrete_Normal.png",
                ProceduralTextures.ConcreteNormal(256), true);

            ApplyTextures(set.asphalt, asphaltAlbedo, asphaltNormal, 14f,
                new Color(0.30f, 0.34f, 0.44f), 0.35f);
            ApplyTextures(set.sidewalk, concreteAlbedo, concreteNormal, 8f,
                new Color(0.34f, 0.36f, 0.42f), 0.3f);
            ApplyTextures(set.building, concreteAlbedo, concreteNormal, 3f,
                new Color(0.20f, 0.21f, 0.28f), 0.4f);

            // 沥青仍保留“随视角”的湿反射（阶段 6 的平面反射演示），
            // 但关掉边缘光与硬边高光这两项依赖视线方向的项
            DisableViewDependentLighting(set.asphalt);

            AssetDatabase.SaveAssets();
        }

        static void DisableViewDependentLighting(Material material)
        {
            if (material == null) return;

            material.SetFloat("_RimIntensity", 0f);
            material.SetColor("_HighlightColor", Color.black);
            EditorUtility.SetDirty(material);
        }

        static void ApplyTextures(Material material, Texture2D albedo, Texture2D normal,
            float tiling, Color tint, float normalStrength)
        {
            if (material == null) return;

            material.SetColor("_Color", tint);
            material.SetTexture("_MainTex", albedo);
            material.SetTextureScale("_MainTex", new Vector2(tiling, tiling));

            // 地面着色器没有法线贴图，跳过相关设置
            if (material.HasProperty("_NormalMap"))
            {
                material.SetTexture("_NormalMap", normal);
                material.SetTextureScale("_NormalMap", new Vector2(tiling, tiling));
                material.SetFloat("_NormalStrength", normalStrength);
            }
            EditorUtility.SetDirty(material);
        }

        /// <summary>把程序生成的贴图写成 PNG 资源，按用途设置导入参数。</summary>
        static Texture2D CreateTextureAsset(string path, Texture2D source, bool isNormal)
        {
            if (!File.Exists(path))
            {
                File.WriteAllBytes(path, source.EncodeToPNG());
            }

            Object.DestroyImmediate(source);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = 512;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material GetOrCreateDecalMaterial(string path, Shader decalShader, Color color)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(decalShader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = decalShader;
            material.SetColor("_Color", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material GetOrCreateMaterial(string path, Shader shader, Color baseColor, Color shadowColor,
            Color rimColor, float outlineWidth,
            float reflectionStrength = 0f, Color? reflectionColor = null, float reflectionPower = 3f)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.SetColor("_Color", baseColor);
            material.SetColor("_ShadowColor", shadowColor);
            material.SetColor("_RimColor", rimColor);
            material.SetFloat("_OutlineWidth", outlineWidth);
            material.SetColor("_OutlineColor", new Color(0.03f, 0.03f, 0.07f, 1f));

            if (material.HasProperty("_ReflectionStrength"))
            {
                material.SetFloat("_ReflectionStrength", reflectionStrength);
                material.SetColor("_ReflectionColor", reflectionColor ?? Color.white);
                material.SetFloat("_ReflectionPower", reflectionPower);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>
        /// 地面材质：使用 AnimeDemo/GroundSurface（无描边、无法线贴图、不接收阴影）。
        /// </summary>
        static Material GetOrCreateGroundMaterial(string path, Shader shader, Color baseColor, Color shadowColor)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.SetColor("_Color", baseColor);
            material.SetColor("_ShadowColor", shadowColor);
            material.SetFloat("_RampThreshold", 0.5f);
            material.SetFloat("_RampSmooth", 0.45f);
            material.SetFloat("_LightScale", 1f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material GetOrCreateNeonMaterial(string path, Shader shader, Color color, float intensity)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = shader;
            material.SetColor("_Color", color);
            material.SetFloat("_Intensity", intensity);

            EditorUtility.SetDirty(material);
            return material;
        }

        static void SetupSkybox()
        {
            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader == null) return;

            string path = MaterialFolder + "/M_Skybox.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (sky == null)
            {
                sky = new Material(skyShader);
                AssetDatabase.CreateAsset(sky, path);
            }

            // 夜城天空：深紫 + 低曝光
            sky.shader = skyShader;
            sky.SetColor("_SkyTint", new Color(0.20f, 0.12f, 0.34f));
            sky.SetColor("_GroundColor", new Color(0.02f, 0.02f, 0.05f));
            sky.SetFloat("_Exposure", 0.55f);
            sky.SetFloat("_AtmosphereThickness", 1.6f);
            EditorUtility.SetDirty(sky);

            RenderSettings.skybox = sky;
        }

        // ------------------------------------------------------------------ 场景内容
        static void SetupLighting()
        {
            // 月光：冷蓝、低强度
            var lightObject = new GameObject("Moon Light");
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(0.55f, 0.65f, 1f);
            light.intensity = 0.32f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.7f;
            light.shadowBias = 0.05f;
            light.shadowNormalBias = 0.4f;
            lightObject.transform.rotation = Quaternion.Euler(52f, 24f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.10f, 0.07f, 0.18f);
            RenderSettings.ambientEquatorColor = new Color(0.06f, 0.04f, 0.11f);
            RenderSettings.ambientGroundColor = new Color(0.02f, 0.02f, 0.04f);

            // 紫雾：拉出街道纵深
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.07f, 0.04f, 0.13f);
            RenderSettings.fogDensity = 0.02f;

            // 场景只有 40 米见方，把阴影距离从默认 150 收到 60，
            // 阴影贴图精度大幅提升，避免地面上出现游动的暗斑（看起来像闪烁）
            QualitySettings.shadowDistance = 32f;

            // 软阴影画质：高分辨率 + 单级联，兼顾观感与开销
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowProjection = ShadowProjection.StableFit;
            QualitySettings.shadowCascades = 1;

            // 画面清晰度：开启 4x MSAA 与各向异性过滤，减少斜边锯齿与远处地面纹理发虚
            QualitySettings.antiAliasing = 2;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;

            // 阶段 0：线性色彩空间，后处理的 Bloom 与色调映射才不会发灰
            if (PlayerSettings.colorSpace != ColorSpace.Linear)
                PlayerSettings.colorSpace = ColorSpace.Linear;
        }

        /// <summary>
        /// 赛博朋克十字路口：两条互相垂直的街道、四个路口人行道，
        /// 四角各一栋带霓虹的楼（科技所 / 魔法楼 / 武器店 / 天赋室）。
        /// </summary>
        static void CreatePrologueDistrict(MaterialSet m)
        {
            var root = new GameObject("Prologue_District").transform;

            // ---------- 地面 ----------
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground_Asphalt";
            ground.transform.SetParent(root, false);
            ground.transform.localScale = new Vector3(8f, 1f, 8f); // 80 x 80
            ground.GetComponent<Renderer>().sharedMaterial = m.asphalt;

            // ---------- 四角人行道 ----------
            const float cornerCenter = 22.5f;
            const float cornerSize = 35f;
            CreateBox(root, "Sidewalk_NW", new Vector3(-cornerCenter, SidewalkHeight * 0.5f, cornerCenter),
                new Vector3(cornerSize, SidewalkHeight, cornerSize), m.sidewalk);
            CreateBox(root, "Sidewalk_NE", new Vector3(cornerCenter, SidewalkHeight * 0.5f, cornerCenter),
                new Vector3(cornerSize, SidewalkHeight, cornerSize), m.sidewalk);
            CreateBox(root, "Sidewalk_SW", new Vector3(-cornerCenter, SidewalkHeight * 0.5f, -cornerCenter),
                new Vector3(cornerSize, SidewalkHeight, cornerSize), m.sidewalk);
            CreateBox(root, "Sidewalk_SE", new Vector3(cornerCenter, SidewalkHeight * 0.5f, -cornerCenter),
                new Vector3(cornerSize, SidewalkHeight, cornerSize), m.sidewalk);

            // ---------- 路缘石 ----------
            // 放在车行道一侧（人行道外沿之内缩 0.15），避免路缘石内侧面与人行道
            // 边缘共面 —— 共面会产生 Z-Fighting，画面表现为沿路缘闪动的亮暗条纹
            float curbX = StreetHalfWidth - 0.15f;
            float curbCenter = (BlockEdge + StreetHalfWidth) * 0.5f; // 22.5
            float curbLength = BlockEdge - StreetHalfWidth;          // 35
            for (int side = -1; side <= 1; side += 2)
            {
                CreateBox(root, "Curb_X_" + side, new Vector3(curbX * side, 0.15f, curbCenter),
                    new Vector3(0.28f, 0.3f, curbLength), m.trim);
                CreateBox(root, "Curb_X_" + side + "_S", new Vector3(curbX * side, 0.15f, -curbCenter),
                    new Vector3(0.28f, 0.3f, curbLength), m.trim);
                CreateBox(root, "Curb_Z_" + side, new Vector3(curbCenter, 0.15f, curbX * side),
                    new Vector3(curbLength, 0.3f, 0.28f), m.trim);
                CreateBox(root, "Curb_Z_" + side + "_W", new Vector3(-curbCenter, 0.15f, curbX * side),
                    new Vector3(curbLength, 0.3f, 0.28f), m.trim);
            }

            // ---------- 路缘霓虹灯带 ----------
            // 完全坐在路缘石顶面（顶面 0.3）之上：底面 0.31，避免与石头穿插
            const float stripY = 0.34f;
            for (int side = -1; side <= 1; side += 2)
            {
                Material strip = side > 0 ? m.neonCyan : m.neonMagenta;
                CreateBox(root, "NeonStrip_X_" + side, new Vector3(curbX * side, stripY, curbCenter),
                    new Vector3(0.22f, 0.06f, curbLength), strip);
                CreateBox(root, "NeonStrip_X_" + side + "_S", new Vector3(curbX * side, stripY, -curbCenter),
                    new Vector3(0.22f, 0.06f, curbLength), strip);
                CreateBox(root, "NeonStrip_Z_" + side, new Vector3(curbCenter, stripY, curbX * side),
                    new Vector3(curbLength, 0.06f, 0.22f), strip);
                CreateBox(root, "NeonStrip_Z_" + side + "_W", new Vector3(-curbCenter, stripY, curbX * side),
                    new Vector3(curbLength, 0.06f, 0.22f), strip);
            }

            // ---------- 车道虚线 ----------
            // 抬高到离地 5 厘米：贴得太近会与地面产生 Z-Fighting，表现为持续闪烁
            for (int i = 0; i < 7; i++)
            {
                float d = 9f + i * 4f;
                CreateBox(root, "Dash_N_" + i, new Vector3(0f, 0.06f, d), new Vector3(0.22f, 0.02f, 2f), m.line);
                CreateBox(root, "Dash_S_" + i, new Vector3(0f, 0.06f, -d), new Vector3(0.22f, 0.02f, 2f), m.line);
                CreateBox(root, "Dash_E_" + i, new Vector3(d, 0.06f, 0f), new Vector3(2f, 0.02f, 0.22f), m.line);
                CreateBox(root, "Dash_W_" + i, new Vector3(-d, 0.06f, 0f), new Vector3(2f, 0.02f, 0.22f), m.line);
            }

            // ---------- 四个方向的斑马线 ----------
            CreateCrosswalk(root, "Crosswalk_N", new Vector3(0f, 0.06f, 6.8f), true, m.line);
            CreateCrosswalk(root, "Crosswalk_S", new Vector3(0f, 0.06f, -6.8f), true, m.line);
            CreateCrosswalk(root, "Crosswalk_E", new Vector3(6.8f, 0.06f, 0f), false, m.line);
            CreateCrosswalk(root, "Crosswalk_W", new Vector3(-6.8f, 0.06f, 0f), false, m.line);

            // ---------- 四角四栋楼 ----------
            // 西北：科技所
            CreateBuilding(root, "科技所", new Vector3(-21.5f, 0f, 21.5f), 12f, 11f, 17f,
                m, 6.35f, -1f, m.neonCyan);
            // 东北：魔法楼
            CreateBuilding(root, "魔法楼", new Vector3(21.5f, 0f, 21.5f), 12f, 11f, 19f,
                m, -6.35f, -1f, m.neonMagenta);

            // 魔法楼购买功能：第 2 波清完后解锁，柜台点在楼门外的街上（-X 门面）
            var magicObject = new GameObject("MagicShop");
            magicObject.transform.SetParent(root, false);
            var magicShop = magicObject.AddComponent<MagicShop>();
            magicShop.Configure(new Vector3(13.5f, 0f, 20.5f), 6f);
            // 西南：武器店
            CreateBuilding(root, "武器店", new Vector3(-21.5f, 0f, -21.5f), 12f, 11f, 14f,
                m, 6.35f, 3f, m.neonAmber);

            // 武器店购买功能：第 1 波清完后解锁，店面在楼体 +X/+Z 角，柜台点放在门外的街上
            var shopObject = new GameObject("WeaponShop");
            shopObject.transform.SetParent(root, false);
            var shop = shopObject.AddComponent<WeaponShop>();
            shop.Configure(new Vector3(-15.5f, 0f, -18.5f), 6f);
            // 东南：天赋室
            CreateBuilding(root, "天赋室", new Vector3(21.5f, 0f, -21.5f), 12f, 11f, 16f,
                m, -6.35f, 3f, m.neonMagenta);

            // 天赋室购买功能：第 4 波（小 Boss）清完后解锁，柜台点在楼门外的街上（-X 门面）
            var talentObject = new GameObject("TalentShop");
            talentObject.transform.SetParent(root, false);
            var talentShop = talentObject.AddComponent<TalentShop>();
            talentShop.Configure(new Vector3(14f, 0f, -18.5f), 6f);

            // ---------- 街灯 ----------
            CreateStreetLamp(root, "Lamp_NW", new Vector3(-7f, 0f, 7f), m);
            CreateStreetLamp(root, "Lamp_NE", new Vector3(7f, 0f, 7f), m);
            CreateStreetLamp(root, "Lamp_SW", new Vector3(-7f, 0f, -7f), m);
            CreateStreetLamp(root, "Lamp_SE", new Vector3(7f, 0f, -7f), m);

            // ---------- 霓虹点光源 ----------
            CreatePointLight(root, "Light_Cyan", new Vector3(0f, 7f, 0f), new Color(0.20f, 0.85f, 1f), 26f, 2.2f);
            CreatePointLight(root, "Light_Magenta", new Vector3(-13f, 9f, 13f), new Color(1f, 0.25f, 0.65f), 20f, 1.8f);
            // 性能考虑：只保留两盏逐像素点光。每多一盏，所有受光像素都要多算一次光照

            // ---------- 边界（不可见碰撞墙） ----------
            CreateBoundary(root, "Bound_N", new Vector3(0f, 5f, BlockEdge - 0.5f), new Vector3(BlockEdge * 2f, 10f, 0.5f));
            CreateBoundary(root, "Bound_S", new Vector3(0f, 5f, -BlockEdge + 0.5f), new Vector3(BlockEdge * 2f, 10f, 0.5f));
            CreateBoundary(root, "Bound_E", new Vector3(BlockEdge - 0.5f, 5f, 0f), new Vector3(0.5f, 10f, BlockEdge * 2f));
            CreateBoundary(root, "Bound_W", new Vector3(-BlockEdge + 0.5f, 5f, 0f), new Vector3(0.5f, 10f, BlockEdge * 2f));
        }

        static void CreateBuilding(Transform root, string name, Vector3 center,
            float width, float depth, float height, MaterialSet m,
            float signSideX, float signZ, Material signMaterial)
        {
            var building = new GameObject(name).transform;
            building.SetParent(root, false);
            building.localPosition = center; // 关键：不设置的话四栋楼会全部堆在原点

            float baseY = SidewalkHeight;

            CreateBox(building, "Body", new Vector3(0f, baseY + height * 0.5f, 0f),
                new Vector3(width, height, depth), m.building);

            // 屋顶霓虹描边
            CreateBox(building, "Rooftop_Neon", new Vector3(0f, baseY + height + 0.18f, 0f),
                new Vector3(width + 0.3f, 0.32f, depth + 0.3f), signMaterial);

            // 楼层灯带：四面环绕，隔层换色
            int floors = Mathf.Max(2, Mathf.FloorToInt((height - 4f) / 3f));
            Vector3[] faceOffset =
            {
                new Vector3(0f, 0f, depth * 0.5f + 0.07f),
                new Vector3(0f, 0f, -depth * 0.5f - 0.07f),
                new Vector3(width * 0.5f + 0.07f, 0f, 0f),
                new Vector3(-width * 0.5f - 0.07f, 0f, 0f)
            };
            Vector3[] faceScale =
            {
                new Vector3(width - 1.4f, 0.5f, 0.14f),
                new Vector3(width - 1.4f, 0.5f, 0.14f),
                new Vector3(0.14f, 0.5f, depth - 1.4f),
                new Vector3(0.14f, 0.5f, depth - 1.4f)
            };

            for (int i = 0; i < floors; i++)
            {
                float y = baseY + 4f + i * 3f;
                Material band = (i % 3 == 2) ? signMaterial : (i % 2 == 0 ? m.windowCyan : m.windowAmber);

                for (int f = 0; f < 4; f++)
                {
                    Vector3 pos = faceOffset[f];
                    pos.y = y;
                    CreateBox(building, "WindowBand_" + i + "_" + f, pos, faceScale[f], band);
                }
            }

            // 竖向霓虹招牌 + 门厅光带
            CreateBox(building, "Neon_Sign", new Vector3(signSideX, baseY + height * 0.55f, signZ),
                new Vector3(0.32f, 7f, 2.2f), signMaterial);

            CreateBox(building, "Entrance_Glow", new Vector3(signSideX * 0.94f, baseY + 1.6f, signZ),
                new Vector3(0.2f, 3.2f, 4f), m.neonCyan);

            // 门楣店名招牌
            CreateNameSign(building, name, signSideX, signZ, baseY, m, signMaterial);

            // 楼体不参与阴影投射：月仰角下 20 米高楼会把整条街盖进阴影，
            // 走到阴影边界时像有一大片暗区跟着人移动；角色/路灯仍保留投影
            MeshRenderer[] buildingRenderers = building.GetComponentsInChildren<MeshRenderer>();
            for (int i = 0; i < buildingRenderers.Length; i++)
            {
                if (buildingRenderers[i] == null) continue;
                buildingRenderers[i].shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>门楣招牌：深色背板 + 霓虹边框 + 运行时生成的中文店名。</summary>
        static void CreateNameSign(Transform building, string text, float signSideX, float signZ,
            float baseY, MaterialSet m, Material neon)
        {
            float dir = Mathf.Sign(signSideX);
            float y = baseY + 5f;

            // 霓虹边框（比背板大一圈，漏出边框作为发光轮廓）
            CreateBox(building, "Plaque_Frame", new Vector3(signSideX + dir * 0.02f, y, signZ),
                new Vector3(0.1f, 1.4f, 4.9f), neon);
            // 深色背板压住边框中部
            CreateBox(building, "Plaque_Back", new Vector3(signSideX + dir * 0.1f, y, signZ),
                new Vector3(0.14f, 1.12f, 4.6f), m.dark);

            // 文字朝向街道（UGUI 正面是本地 -Z，所以朝外的法线要落在 -Z 一侧）
            var signObject = new GameObject("招牌_" + text);
            signObject.transform.SetParent(building, false);
            signObject.transform.localPosition = new Vector3(signSideX + dir * 0.22f, y, signZ);
            signObject.transform.localRotation = Quaternion.Euler(0f, dir > 0f ? -90f : 90f, 0f);

            var sign = signObject.AddComponent<BuildingSign>();
            Color tint = neon.HasProperty("_Color") ? neon.color : Color.cyan;
            tint.a = 1f;
            sign.Configure(text, 4f, 0.95f, tint);
        }

        static void CreateStreetLamp(Transform root, string name, Vector3 position, MaterialSet m)
        {
            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = name + "_Pole";
            pole.transform.SetParent(root, false);
            pole.transform.localPosition = position + new Vector3(0f, 2.7f + SidewalkHeight, 0f);
            pole.transform.localScale = new Vector3(0.16f, 2.7f, 0.16f);
            pole.GetComponent<Renderer>().sharedMaterial = m.dark;

            CreateBox(root, name + "_Head", position + new Vector3(0f, SidewalkHeight + 5.35f, 0f),
                new Vector3(1.3f, 0.2f, 0.55f), m.neonCyan);
            CreateBox(root, name + "_Glow", position + new Vector3(0f, SidewalkHeight + 5.2f, 0f),
                new Vector3(0.95f, 0.08f, 0.4f), m.neonAmber);
        }

        static void CreatePointLight(Transform root, string name, Vector3 position, Color color, float range, float intensity)
        {
            var lightObject = new GameObject(name);
            lightObject.transform.SetParent(root, false);
            lightObject.transform.localPosition = position;

            var point = lightObject.AddComponent<Light>();
            point.type = LightType.Point;
            point.color = color;
            point.range = range;
            point.intensity = intensity;
            point.shadows = LightShadows.None;

            // 强制逐像素：场景共有 1 平行光 + 2 点光（青、品红），
            // 否则相机移动时每帧重新挑选参与的灯光，画面会出现明暗跳变（闪烁）
            point.renderMode = LightRenderMode.ForcePixel;
        }

        static void CreateCrosswalk(Transform root, string name, Vector3 center, bool alongZ, Material material)
        {
            for (int i = 0; i < 5; i++)
            {
                float offset = -3.2f + i * 1.6f;
                Vector3 pos = center + (alongZ ? new Vector3(offset, 0f, 0f) : new Vector3(0f, 0f, offset));
                Vector3 scale = alongZ ? new Vector3(0.8f, 0.02f, 3f) : new Vector3(3f, 0.02f, 0.8f);
                CreateBox(root, name + "_" + i, pos, scale, material);
            }
        }

        static void CreateBoundary(Transform root, string name, Vector3 position, Vector3 size)
        {
            var wall = CreateBox(root, name, position, size, null);
            wall.GetComponent<Renderer>().enabled = false;
        }

        static GameObject CreateBox(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            if (parent != null) box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = scale;
            if (material != null) box.GetComponent<Renderer>().sharedMaterial = material;
            return box;
        }

        static GameObject CreatePlayer(MaterialSet materials, AttackConfigSO config)
        {
            var player = new GameObject("Player");
            player.tag = "Player";
            player.transform.position = new Vector3(0f, 0.2f, -8f);

            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.75f;
            controller.radius = 0.35f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.slopeLimit = 50f;
            controller.stepOffset = 0.4f;
            controller.skinWidth = 0.04f;

            Transform body, head, weapon, attackOrigin;
            Transform visualRoot = CreateCharacterVisual(
                player.transform, materials.player, materials.playerAccent, materials.dark, true,
                out body, out head, out weapon, out attackOrigin);

            var visual = visualRoot.gameObject.AddComponent<CharacterVisual>();
            visual.Configure(body, head, weapon);

            var health = player.AddComponent<Health>();
            health.Configure(120f);
            player.AddComponent<DamageFlash>();
            player.AddComponent<PlayerStats>();
            player.AddComponent<PlayerSpellbook>();

            player.AddComponent<PlayerInputReader>();
            player.AddComponent<PlayerController>();
            player.AddComponent<Hitbox>();

            var combat = player.AddComponent<PlayerCombat>();
            combat.Configure(config, attackOrigin);

            // 棍系技能「流星赶月」（Q），第 3 波清完后由武器店解锁
            player.AddComponent<StaffSkill>();

            // 技能槽系统：两个槽位（默认 Q / E），可在角色面板里改键
            player.AddComponent<PlayerSkillLoadout>();

            return player;
        }

        static GameObject CreateEnemyPrefab(MaterialSet materials)
        {
            var enemy = new GameObject("Enemy_Grunt");

            var controller = enemy.AddComponent<CharacterController>();
            controller.height = 1.7f;
            controller.radius = 0.34f;
            controller.center = new Vector3(0f, 0.88f, 0f);
            controller.stepOffset = 0.3f;

            Transform body, head, weapon, attackOrigin;
            Transform visualRoot = CreateCharacterVisual(
                enemy.transform, materials.enemy, materials.enemyAccent, materials.dark, false,
                out body, out head, out weapon, out attackOrigin);

            var visual = visualRoot.gameObject.AddComponent<CharacterVisual>();
            visual.Configure(body, head, weapon);

            var health = enemy.AddComponent<Health>();
            health.Configure(70f);
            enemy.AddComponent<DamageFlash>();
            enemy.AddComponent<EnemyController>();

            string path = PrefabFolder + "/Enemy_Grunt.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(enemy, path);
            Object.DestroyImmediate(enemy);
            return prefab;
        }

        /// <summary>
        /// 第 4 波的小 Boss：沿用与小兵完全相同的程序化形体，火红配色 + 1.3 倍体型，
        /// 额外挂 FireAura（身周火焰粒子）与 EnemyBoss（烈焰震地、狂暴机制）。
        /// </summary>
        static GameObject CreateBossPrefab(MaterialSet materials)
        {
            var boss = new GameObject("Enemy_Boss");

            var controller = boss.AddComponent<CharacterController>();
            controller.height = 2.25f;
            controller.radius = 0.44f;
            controller.center = new Vector3(0f, 1.16f, 0f);
            controller.stepOffset = 0.35f;

            Transform body, head, weapon, attackOrigin;
            Transform visualRoot = CreateCharacterVisual(
                boss.transform, materials.bossBody, materials.bossAccent, materials.bossFire, false,
                out body, out head, out weapon, out attackOrigin);
            visualRoot.localScale = Vector3.one * 1.3f;

            var visual = visualRoot.gameObject.AddComponent<CharacterVisual>();
            visual.Configure(body, head, weapon);

            var health = boss.AddComponent<Health>();
            health.Configure(260f, 6f);
            boss.AddComponent<DamageFlash>();
            boss.AddComponent<AnimeDemo.Vfx.FireAura>();
            boss.AddComponent<EnemyBoss>();

            string path = PrefabFolder + "/Enemy_Boss.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(boss, path);
            Object.DestroyImmediate(boss);
            return prefab;
        }

        static Transform CreateCharacterVisual(
            Transform parent,
            Material bodyMaterial,
            Material accentMaterial,
            Material eyeMaterial,
            bool withSword,
            out Transform body,
            out Transform head,
            out Transform weapon,
            out Transform attackOrigin)
        {
            var root = new GameObject("Visual").transform;
            root.SetParent(parent, false);

            body = CreatePrimitiveChild(PrimitiveType.Capsule, "Body", root,
                new Vector3(0f, 0.9f, 0f), new Vector3(0.62f, 0.82f, 0.62f), bodyMaterial);

            head = CreatePrimitiveChild(PrimitiveType.Sphere, "Head", root,
                new Vector3(0f, 1.72f, 0f), Vector3.one * 0.46f, bodyMaterial);

            CreatePrimitiveChild(PrimitiveType.Cube, "Hair", root,
                new Vector3(0f, 1.9f, 0.02f), new Vector3(0.5f, 0.16f, 0.5f), accentMaterial);

            CreatePrimitiveChild(PrimitiveType.Cube, "Eye_L", root,
                new Vector3(-0.09f, 1.76f, 0.21f), new Vector3(0.07f, 0.045f, 0.02f), eyeMaterial);

            CreatePrimitiveChild(PrimitiveType.Cube, "Eye_R", root,
                new Vector3(0.09f, 1.76f, 0.21f), new Vector3(0.07f, 0.045f, 0.02f), eyeMaterial);

            var pivot = new GameObject("WeaponPivot").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = new Vector3(0.42f, 1.05f, 0.12f);
            pivot.localRotation = Quaternion.Euler(0f, 0f, -18f);

            CreatePrimitiveChild(PrimitiveType.Cube, withSword ? "Sword" : "Claw", pivot,
                withSword ? new Vector3(0f, 0.32f, 0f) : new Vector3(0f, 0.14f, 0f),
                withSword ? new Vector3(0.07f, 0.7f, 0.11f) : new Vector3(0.09f, 0.28f, 0.09f),
                accentMaterial);
            weapon = pivot;

            var origin = new GameObject("AttackOrigin").transform;
            origin.SetParent(root, false);
            origin.localPosition = new Vector3(0f, 1.05f, 0.35f);
            attackOrigin = origin;

            return root;
        }

        static Transform CreatePrimitiveChild(PrimitiveType type, string name, Transform parent,
            Vector3 localPosition, Vector3 localScale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());

            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }

        static Transform[] CreateSpawnPoints()
        {
            var root = new GameObject("SpawnPoints");

            // 全部落在两条街上，避免刷在人行道或楼里
            Vector3[] positions =
            {
                new Vector3(0f, 0.2f, 10f),
                new Vector3(0f, 0.2f, 16f),
                new Vector3(-12f, 0.2f, 0f),
                new Vector3(12f, 0.2f, 0f),
                new Vector3(0f, 0.2f, -16f)
            };

            var points = new Transform[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                var point = new GameObject("SpawnPoint_" + i);
                point.transform.SetParent(root.transform, false);
                point.transform.position = positions[i];
                points[i] = point.transform;
            }

            return points;
        }

        static EnemySpawner CreateSpawner(GameObject prefab, GameObject bossPrefab, Transform[] spawnPoints)
        {
            var spawnerObject = new GameObject("EnemySpawner");
            var spawner = spawnerObject.AddComponent<EnemySpawner>();
            spawner.Configure(prefab, spawnPoints, 2, 6, 30f);
            spawner.ConfigureBoss(bossPrefab, 4);
            spawner.ConfigureFinalWave(4);
            return spawner;
        }

        static ThirdPersonCamera CreateCamera(Transform target)
        {
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(0f, 2.6f, -13f);
            cameraObject.transform.rotation = Quaternion.Euler(14f, 0f, 0f);

            var camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 55f;
            // 近裁剪面收紧、远裁剪面收到 120：深度精度提升约 7 倍，
            // 贴地标线（5 厘米厚差）在远处也不会与地面抢深度而闪烁
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 120f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.allowHDR = true;   // 让霓虹的高亮度进入 HDR 缓冲，Bloom 才有素材
            camera.allowMSAA = true;

            cameraObject.AddComponent<AudioListener>();
            cameraObject.AddComponent<PostFXController>();

            var thirdPerson = cameraObject.AddComponent<ThirdPersonCamera>();
            thirdPerson.Configure(target);
            return thirdPerson;
        }

        static void CreateHud(GameObject player, EnemySpawner spawner)
        {
            var hudObject = new GameObject("HUD");
            var hud = hudObject.AddComponent<HUDController>();
            hud.Configure(
                player.GetComponent<Health>(),
                player.GetComponent<PlayerCombat>(),
                spawner,
                "序章 · 霓虹街口",
                player.GetComponent<PlayerStats>());
        }

        static void CreateGameManager()
        {
            var managerObject = new GameObject("GameManager");
            managerObject.AddComponent<GameManager>();
        }

        /// <summary>
        /// 性能优化：大平面不投射阴影；静态景物开启静态合批。
        /// 静态标记会随场景保存，进入 Play 时 Unity 自动合并网格，显著减少 Draw Call。
        /// </summary>
        static void OptimizeScene()
        {
            MeshRenderer[] renderers = Object.FindObjectsOfType<MeshRenderer>();

            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer renderer = renderers[i];
                if (renderer == null) continue;

                // 地面 / 人行道 / 台阶 / 路面标线：既不投影，也不接收阴影。
                // 这类大面积水平面接收软阴影时，遮罩边缘会随视角出现“有光/无光”的整片跳变
                Material material = renderer.sharedMaterial;
                if (material != null)
                {
                    string materialName = material.name;
                    if (materialName.StartsWith("M_Asphalt") ||
                        materialName.StartsWith("M_Sidewalk") ||
                        materialName.StartsWith("M_Trim") ||
                        materialName.StartsWith("M_RoadLine"))
                    {
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                        renderer.receiveShadows = false;
                    }
                }

                // 角色与敌人会移动，不能参与静态合批
                if (renderer.GetComponentInParent<PlayerStats>() != null) continue;
                if (renderer.GetComponentInParent<EnemyController>() != null) continue;

                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, StaticEditorFlags.BatchingStatic);
            }
        }

        /// <summary>天气：雨丝、地面积水飞溅与脚步溅射由代码粒子系统驱动。</summary>
        static void CreateWeather()
        {
            var weatherObject = new GameObject("Weather");
            weatherObject.AddComponent<RainController>();

            // 平面反射：镜像相机渲染半分辨率贴图，供湿地面采样
            var reflectionObject = new GameObject("PlanarReflection");
            reflectionObject.AddComponent<PlanarReflection>();
        }

        static void AddSceneToBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s == null || s.path == LegacyScenePath || s.path == ScenePath);
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
