# 霓虹街口 · 3D 二次元动作 Demo

计算机图形学课程大作业。Unity 内置渲染管线（Built-in RP）下从零搭建的赛博朋克风格第三人称动作游戏序章，包含卡通着色、描边、湿面平面反射、后处理、程序化纹理与雨夜氛围，以及一套完整的战斗、成长、商店与存档玩法。

场景、材质、贴图、粒子全部由代码生成（场景与材质在编辑器生成器里产出，粒子、动作与 UI 在运行时生成），**不依赖任何外部美术资源**。

---

## 〇、作业提交物清单

对照课件《Final Project：课程大作业》第 22 页「作业提交内容」逐项对应：

| 课件要求 | 本作业对应内容 | 位置 |
|---|---|---|
| 详细项目汇报（背景、故事、截图、分工、感想） | 实验报告：含项目背景与故事、实验目的、环境、实现思路、实验步骤与结果（含性能对照表）、问题与解决、使用说明、成员分工、成员感想、参考项目 | 与工程同级的 `计算机图形学实验报告.docx` |
| 使用说明 | 本文档第二、三节：启动方式、完整按键表、四波玩法与解锁流程 | 本 README |
| 视频（展示项目内容，可配音讲解） | 录屏演示：街区漫游 → 四波战斗 → 小 Boss → 通关结算 → 武器店面板 → 长棍进阶；报告配图即取自该录屏 | 与工程同级的 `屏幕录制 2026-12-15 125948.mp4` |
| 项目核心代码仓库 | GitHub 仓库：<https://github.com/Hellowwwwgiy/AnimeActionDemo>（收录 Assets / Packages / ProjectSettings / Reports，忽略 Library 等生成目录） | 线上仓库 |
| 参考 demo projects | 见文末「十一、参考项目与致谢」 | 本 README |

> 组队 2 人：张旭东（202400130258）负责全部代码开发，李子硕（202400130108）负责实验报告撰写与材料整理；详细分工与个人感想见实验报告。项目展示与实验验收已于 2026-12-14 完成。

---

## 一、运行环境与启动

| 项目 | 说明 |
|---|---|
| 引擎 | Unity 2022.3.62f3c1（中国版） |
| 渲染管线 | Built-in（内置管线） |
| 色彩空间 | Linear，相机开启 HDR |
| 依赖包 | 仅 Unity 内置模块，无第三方插件 |

**启动方式（二选一）**

1. 双击仓库根目录的 `Play-AnimeDemo.bat`：自动用命令行调用 `AnimeDemo.EditorTools.AnimeDemoSceneBuilder.AutoPlay`，重建场景并直接进入 Play 模式；
2. 打开工程后使用菜单 `AnimeDemo → 生成序章场景`（或 `一键试玩`），再点 Play。

> 场景完全由代码生成，每次启动都会按最新代码重建 `Assets/_Project/Scenes/Prologue.unity`，不会出现"改了代码但场景没更新"的问题。

---

## 二、操作

| 按键 | 功能 |
|---|---|
| `WASD` | 移动（相机相对方向） |
| `空格` | 跳跃 |
| `Shift` | 冲刺（带无敌帧与残影） |
| `鼠标左键` | 三段连击（可连续派生） |
| `鼠标右键` | 下压前戳（进阶长棍后解锁：伤害 ×3.2、判定远，动作 0.08 秒捅出、前后间隔更长） |
| `Q` / `E` | 技能槽 1 / 槽 2（默认绑定「流星赶月」，可在角色面板改键） |
| `1` / `2` / `3` | 释放已装配的三个魔法 |
| `Tab` | 角色面板（打开时暂停，可改键、存档、读档） |
| `F` | 在商店/魔法楼/天赋室门口打开对应面板 |
| `Esc` | 暂停 / 继续 |
| `R` | 失败或通关后重新开始 |

---

## 三、玩法流程

序章共 4 波，每波清空后进入 30 秒准备时间：

| 波次 | 内容 | 清完后的解锁 |
|---|---|---|
| 第 1 波 | 普通敌人 2 名 | 武器店开门：木棍 5 金币 |
| 第 2 波 | 普通敌人 3 名 | 魔法楼：心流 8 金币（大幅提升移速与攻速） |
| 第 3 波 | 普通敌人 4 名 | 武器店上架棍系技能「流星赶月」10 金币 |
| 第 4 波 | 小 Boss「炽焰行刑者」 | 序章通关 + 天赋室解锁：嗜血 20 / 铁布衫 50 |

- 击杀敌人获得经验与金币，升级提升生命上限、护甲、攻击力与精神力上限；
- 通关后不强制结束：结算面板 6 秒自动收起，仍可自由活动、逛商店、买天赋，按 `R` 可重开；
- 通关后武器店会免费赠送一次木棍进阶，把木棍升级为长棍（见下方「武器与手感」）；
- 天赋：**嗜血**（击杀回 2 点生命）、**铁布衫**（基础防御系数 ×1.25，实际减伤约 20%）。

### 武器与手感

| 武器 | 获取方式 | 伤害 | 判定半径 | 动作节奏 | 命中音 |
|---|---|---|---|---|---|
| 剑（初始） | 自带 | ×1.00 | ×1.00 | ×1.00 | 低频闷响 |
| 木棍 | 武器店 5 金币 | ×1.00 | ×1.00 | ×1.18（更轻快） | 木裂声 |
| 长棍 | 通关后免费进阶 | ×1.55 | ×1.35 | ×1.12，连段收尾额外 0.26 秒出手间隔 | 木裂声 |

- 长棍长度 = 视觉身高 ×1.35（约 2.6 m），材质按 **PC 硬塑**设定：冷调深灰本体 + 清亮硬边高光 + 青蓝装饰环；
- 双手斜持：棍身相对竖直倾斜 58°，棍头朝左上、棍尾朝右下，双手握点沿棍身 ±0.40 舒展张开，两条前臂每帧从肩关节连到握点，攻击时手随棍走；
- 长棍的「慢」只体现在**出手间隔**（连段打完 0.26 秒内不能再起手，但可以自由移动），单段挥砍比剑还快 12%，不做慢动作；
- 右键「下压前戳」（长棍专属第二套普攻）：0.10 秒端平 → 0.12 秒往后收 → 0.04 秒蓄势停顿 → **0.08 秒直线捅出**（与普攻出手同速）→ 定格 → 快速收回；收招后 0.28 秒不能出手、可以移动，整段期间人物原地不动；
- 前戳判定：伤害 ×3.2、判定半径 1.35、判定中心前移 1.15 m、顿帧 0.09 秒、击退 13、冷白色命中火花；
- 音效只保留命中反馈（低频闷响 / 木裂 / 敌人受击），不做挥空破风声，避免高频噪声刺耳。

### 小 Boss 机制

- 近身重击：起手 0.6 秒，18 伤害，带震屏；
- 烈焰震地：蓄力 0.9 秒后 6.5 米范围爆发，14 伤害，冷却 9 秒；
- 狂暴：生命低于 40% 时移速 ×1.35、伤害 ×1.2、震地冷却缩短、火焰增强；
- 属性：260 生命 / 6 护甲 / 击退抗性 0.4，身体周围有环绕火焰粒子。

---

## 四、渲染与图形技术

### 4.1 卡通着色（`Shaders/AnimeToon.shader`）

- 半兰伯特 `dot * 0.5 + 0.5` → `smoothstep` 两段式明暗分层，`_RampThreshold` / `_RampSmooth` 可在材质上调；
- 硬边高光：48 次幂 + `smoothstep` 阈值，形成动画式块状高光；
- 世界空间边缘光：`rim` 乘 `atten`，避免点光在范围边缘进出时整层亮度跳变；
- 法线贴图：`WorldNormalVector(IN, o.Normal)` 把切线空间法线转到世界空间（缺 `INTERNAL_DATA` 会导致全场景粉色）；
- 受击闪白：`_Flash` 由 `MaterialPropertyBlock` 每帧驱动，不产生材质实例。

### 4.2 描边（`Shaders/AnimeOutline.shader` + 内嵌 Pass）

- 反面剔除 + 沿法线外扩的 inverted hull，一次额外 Draw Call 换稳定描边；
- 地面类大平面**不使用**描边（见 4.4）。

### 4.3 霓虹与贴花

- `NeonUnlit.shader`：加法混合、无光照，配合 Bloom 形成辉光，用于窗带、招牌、灯带；
- `RoadDecal.shader`：`Offset -1,-1` + `ZWrite Off` + `Queue Geometry+10`，彻底解决车道线、斑马线与地面共面导致的深度闪烁。

### 4.4 地面专用着色器（`Shaders/GroundSurface.shader`）

四栋楼周围的大块人行道曾出现"转视角整片闪烁"，根因是三条叠加：

1. 大平面 + 掠射视角下法线贴图 mip 剧烈切换；
2. 卡通描边 Pass 的壳体与地面抢占深度；
3. 与视角相关的边缘光/高光在低角度下抖动。

因此地面单独使用 `GroundSurface`：**无描边 Pass、无法线贴图、明暗过渡放宽到 0.45、光照不依赖视线方向**。车行道沥青仍保留湿面平面反射，兼顾效果与稳定。

### 4.5 后处理（`Shaders/PostFX.shader` + `PostFXController`）

单张 `OnRenderImage` 多 Pass 链：

- Bloom（亮度阈值 + 多级降采样模糊）；
- ACES 色调映射；
- 暗角、扫描线、色差（全屏 UV 采样偏移）。

### 4.6 湿面平面反射（`PlanarReflection`）

- 镜像相机渲染到全局 RT `_PlanarReflectionTex`，主相机同一帧读取；
- 分辨率缩放 0.4，**必须每帧更新**：隔帧更新会导致细亮线倒影交替，表现为地面亮线闪烁；
- 着色器中按菲涅尔取反射强度，并叠加随时间变化的世界坐标正弦扰动模拟雨夜涟漪。

### 4.7 程序化纹理（`ProceduralTextures`）

沥青、人行道、楼体、路缘纹理与法线贴图全部在运行时用噪声与条纹算法生成，不占外部资源；法线强度按材质分别为 0.3~0.4。

### 4.8 雨夜氛围

- `RainController`：雨线、地面水花、脚步涟漪三套粒子，均关闭阴影投射与接收；
- `CombatVfx`：命中火花、武器拖尾、冲刺残影、震地冲击波；
- `FireAura`：Boss 环绕火焰，狂暴时强度提升。

---

## 五、性能优化清单

| 优化项 | 做法 | 目的 |
|---|---|---|
| 平面反射降配 | `resolutionScale = 0.4` | 反射渲染量降至 16% |
| 反射只给沥青 | 人行道 `_ReflectionStrength = 0` | 去掉无意义的大面积反射采样 |
| MSAA 降档 | `QualitySettings.antiAliasing = 2` | 与后处理配合，避免 4× 带宽浪费 |
| 点光数量控制 | 仅保留青、品红两盏 ForcePixel 点光 | 控制逐像素光照开销 |
| 阴影降配 | 距离 32m、1 级级联、StableFit、High 分辨率、Soft | 阴影贴图分辨率与重绘范围可控 |
| 阴影白名单 | 地面/路缘/标线/粒子不投不接收 | 减少 shadow caster 与采样 |
| 静态合批 | 场景静态物体标记 `BatchingStatic` | 合并静态网格，降低 Draw Call |
| 雨粒子降配 | 500/s、寿命 0.68、小尺寸 | 粒子模拟与 overdraw 可控 |

---

## 六、性能基准测试

菜单 `AnimeDemo → 性能基准测试`，进入 Play 后全自动执行：

- 依次对比 5 组配置：全部开启 / 关后处理 / 关平面反射 / 关实时阴影 / 关 MSAA；
- 每组预热 1.5 秒、采样 10 秒，逐帧记录帧时间、FPS、Batches、SetPass、Triangles；
- Console 输出汇总表（平均 FPS、1% 低帧、平均帧时间），同时写入 `Reports/perf_*.csv`；
- 结束后自动还原画质设置，不影响正常游玩。

### 实测数据

采样条件：编辑器内 Game 视图、无垂直同步、角色静止于十字路口、每档 10 秒有效帧；原始数据见 `Reports/perf_20261207_222136.csv`（34159 帧）。

| 配置 | 平均 FPS | 帧时间中位数 | 1% 低帧 FPS | Batches | SetPass | Triangles |
|---|---|---|---|---|---|---|
| 全部开启 | 635.1 | 1.51 ms | 336.7 | 288 | 241 | 62 830 |
| 关闭后处理 | 615.2 | 1.52 ms | 307.5 | 282 | 235 | 62 818 |
| **关闭平面反射** | **886.7** | **1.06 ms** | **424.2** | **161** | **134** | **34 474** |
| 关闭实时阴影 | 675.0 | 1.41 ms | 339.5 | 214 | 184 | 42 070 |
| 关闭 MSAA | 603.3 | 1.56 ms | 293.5 | 288 | 241 | 62 830 |

结论与解读：

1. **平面反射是最大开销**：关掉后帧时间 1.51 → 1.06 ms（+40% FPS），Draw Call 288 → 161（−44%），三角形 62 830 → 34 474（−45%），因为它要把整个场景用镜像相机再画一遍。这也解释了为什么把它的 `resolutionScale` 压到 0.4、并且只给车行道开反射。
2. **实时阴影第二**：关掉后帧时间降到 1.41 ms（+6% FPS，Batches −26%），与「阴影距离 32 m、单级级联、阴影白名单」的降配策略一致。
3. **后处理与 MSAA 在本机几乎测不出差别**（差异 ≤5%，且方向随机）：该场景被 CPU 提交与批处理开销限制在约 1.5 ms/帧、600+ FPS，GPU 远未跑满，因此片元侧的 Bloom / 色调映射 / 2×MSAA 成本被掩盖。这组数据的价值在于暴露了 CPU 侧瓶颈（Batches 288），而不是证明后处理免费。
4. 1% 低帧与平均值差距较大（635 vs 337），主要来自编辑器自身的编译/GC 抖动，真机构建下会明显更平稳。

> 若要在 GPU 受限的条件下重测，请在独立构建（非编辑器）中把分辨率提到 1080p 以上、开启垂直同步关闭后再跑一次，届时后处理与 MSAA 的收益才会显现。


---

## 七、存档系统

- 三个独立栏位：`prologue_save_slot1/2/3.json`（`Application.persistentDataPath`）；
- 在 `Tab` 角色面板底部用鼠标点击「保存 / 读取」，栏位摘要显示 `第 N 波 · Lv.x · 金币`；
- 保存的是**完整时间点**：玩家位置与朝向、等级/经验/金币/精神力/生命/护甲、已购武器与技能、魔法槽、商店解锁状态、当前波次、是否处于 30 秒准备时间及其剩余秒数、场上每只敌人的位置与剩余血量；
- 读档会清掉当前敌人并按存档重建（半血 Boss 读档后仍是半血），角色回到存档位置。

---

## 八、工程结构

```
AnimeActionDemo/
├─ Assets/_Project/
│  ├─ Scenes/Prologue.unity              # 由生成器产出
│  ├─ Materials/*.mat                    # 由生成器产出的材质
│  ├─ Config/AttackConfig.asset          # 三段连击参数
│  ├─ Shaders/
│  │   ├─ AnimeToon.shader               # 卡通光照 + 内嵌描边 Pass
│  │   ├─ AnimeOutline.shader            # 独立描边着色器（未被材质引用）
│  │   ├─ GroundSurface.shader           # 地面专用（防闪烁）
│  │   ├─ NeonUnlit.shader               # 霓虹灯带与窗带
│  │   ├─ RoadDecal.shader               # 路面贴花（防 z-fighting）
│  │   └─ PostFX.shader                  # 后处理多 Pass
│  └─ Scripts/
│     ├─ Editor/
│     │   └─ AnimeDemoSceneBuilder.cs    # 场景一键生成 + 三个菜单入口
│     └─ Runtime/
│         ├─ Core/
│         │   ├─ GameManager.cs           # 全局状态与暂停/通关
│         │   └─ SaveSystem.cs            # 三栏位完整时间点存档
│         ├─ Player/
│         │   ├─ PlayerInputReader.cs      # 输入读取
│         │   ├─ PlayerController.cs       # 移动/跳跃/冲刺
│         │   ├─ PlayerCombat.cs           # 三段连击与打击感
│         │   ├─ PlayerStats.cs            # 经验/等级/金币/生命/护甲/精神力
│         │   ├─ PlayerSkillLoadout.cs     # 两个技能槽与改键
│         │   └─ StaffSkill.cs             # 棍系技能「流星赶月」
│         ├─ Enemy/
│         │   ├─ EnemyController.cs        # 小兵 AI 状态机
│         │   ├─ EnemyBoss.cs              # 第四波小 Boss
│         │   └─ EnemySpawner.cs           # 波次刷怪与准备倒计时
│         ├─ Combat/
│         │   ├─ IDamageable.cs            # 受击与击退接口
│         │   ├─ Health.cs                 # 生命/护甲/伤害结算
│         │   ├─ Hitbox.cs                 # 球形命中判定
│         │   ├─ HitStop.cs                # 顿帧入口
│         │   ├─ HitStopRunner.cs          # 顿帧计时器
│         │   └─ DamageFlash.cs            # 受击闪白
│         ├─ Rendering/
│         │   ├─ PlanarReflection.cs       # 平面反射
│         │   ├─ PostFXController.cs       # 后处理控制
│         │   ├─ ProceduralTextures.cs     # 程序化纹理与法线
│         │   └─ RainController.cs         # 雨夜粒子
│         ├─ Shop/
│         │   ├─ WeaponShop.cs             # 武器店
│         │   ├─ MagicShop.cs              # 魔法楼
│         │   └─ TalentShop.cs             # 天赋室
│         ├─ Spells/PlayerSpellbook.cs     # 三个魔法槽
│         ├─ Vfx/
│         │   ├─ CombatVfx.cs              # 命中火花与冲刺残影
│         │   └─ FireAura.cs               # 小 Boss 火焰光环
│         ├─ Visuals/
│         │   ├─ CharacterVisual.cs        # 程序化角色动作
│         │   └─ BuildingSign.cs           # 楼门招牌
│         ├─ UI/HUDController.cs           # 全代码构建 HUD 与面板
│         ├─ Audio/
│         │   ├─ MusicPlayer.cs            # 程序化背景音乐
│         │   └─ SfxPlayer.cs              # 程序化音效
│         ├─ CameraRig/ThirdPersonCamera.cs # 第三人称相机
│         ├─ Data/AttackConfigSO.cs        # 连击配置数据
│         └─ Diagnostics/PerformanceBenchmark.cs # 性能基准测试
├─ Reports/perf_*.csv                    # 性能基准逐帧原始数据
├─ README.md
└─ .gitignore
```



---

## 九、已知取舍

- **无骨骼动画**：角色与敌人是程序化拼装的胶囊形体，动作由代码驱动（手臂挥砍、身体倾斜、死亡旋转），换取零美术资源与完全可控的打击节奏；
- **无 NavMesh**：敌人直线转向追击 + 距离判定，街区为开阔十字路口，路径质量足够且开销更低；
- **敌人 AI 状态机轻量**：追击 / 起手 / 攻击 / 硬直四态，瞬时状态（冷却、动画相位）不进入存档；
- **长棍的双手是程序化近似**：没有手臂骨骼与 IK，前臂是圆柱、由 `Quaternion.FromToRotation` 每帧对齐到棍身握点，因此握点位置与姿态参数强相关，调姿态时要同时改棍心位置与握点偏移；
- **反射只做车行道**：人行道刻意关掉反射，稳定性优先于观感。

---

## 十、可调参数入口

| 想调什么 | 改哪里 |
|---|---|
| 波次数量、每波人数、准备时间 | `EnemySpawner` 组件字段（`baseCount` / `maxCount` / `spawnDelay` / `finalWave`） |
| Boss 血量、震地半径与频率、狂暴阈值 | `EnemyBoss` 字段与代码常量 |
| 技能伤害、消耗、冷却、突进距离 | `StaffSkill` 字段 |
| 商品价格 | `WeaponShop` / `MagicShop` / `TalentShop` 的 `*Price` 字段 |
| 长棍长度与粗细 | `CharacterVisual.UpgradeToStaff()` 里的 `staffLength *= 1.35f` 与 `StaffShaft` 的半径 |
| 长棍持握姿态 | 同函数里的 `weapon.localPosition`、`weaponBaseRotation`（58°）与 `UpdateStaffArms()` 的握点 ±0.40 |
| 长棍出手速度 / 出手间隔 | `PlayerCombat.WeaponSpeed`（1.12）与 `StaffAttackInterval`（0.26 s） |
| 前戳速度与前后间隔 | `PlayerCombat` 的 `HeavyDuration`（0.80）、`HeavyHitStart`（0.34）、`HeavyRecoverInterval`（0.28） |
| 卡通明暗分层、描边宽度、边缘光 | 材质面板 `_RampThreshold` / `_OutlineWidth` / `_RimIntensity` |
| 反射清晰度 | `PlanarReflection.resolutionScale`（不要改 `updateInterval`，隔帧更新会闪） |

---

## 十一、参考项目与致谢

**课程与 demo 项目参考**（选题形式与展示方式参照课程历年 Projects 索引页，均为思路参考，本工程未复用其中任何代码或资源）：

- 中国科学技术大学《计算机图形学》课程 Projects 索引：<http://staff.ustc.edu.cn/~lgliu/Courses/ComputerGraphics_2025_spring-summer/Projects/index.html>
- 同系列 2024 年 Projects 索引：<http://staff.ustc.edu.cn/~lgliu/Courses/ComputerGraphics_2024_spring-summer/Projects/index.html>

**技术参考**

- Unity 官方文档：Surface Shader 自定义光照（`INTERNAL_DATA` 与 `WorldNormalVector`）、`CommandBuffer`、`ProfilerRecorder`、`CharacterController`；
- Krzysztof Narkowicz, *ACES Filmic Tone Mapping Curve*, 2015 —— 后处理中的 ACES 拟合曲线；
- 逆壳（inverted hull）描边：常见 NPR 描边做法，通过 `Cull Front` + 顶点沿法线外扩实现；
- 半兰伯特 + 阈值分层的卡通光照：`dot(N, L) * 0.5 + 0.5` 后接 `smoothstep`。

**资源说明**

- 工程内所有模型、材质、贴图、法线、粒子、动画、UI、音乐与音效均由 C# 代码程序化生成，**不含任何第三方美术或音频资源**，因此不涉及素材授权问题。

---

## 十二、现场演示建议（5–10 分钟）

课件要求每个项目介绍 5–10 分钟并接受提问，以下是按模块划分的演示顺序，可直接照此录制或现场演示：

| 时间 | 内容 | 讲什么 |
|---|---|---|
| 0:00–0:40 | 开场 + 工程简介 | 一句话定位（Unity 内置管线的赛博朋克 3D 动作游戏序章）、零外部素材的约束条件 |
| 0:40–2:00 | 街区漫游 | 卡通着色与描边、霓虹灯带的加法混合、湿沥青的平面反射与雨夜粒子，指出「反射只给车行道」的取舍 |
| 2:00–4:30 | 四波战斗 | 三段连击与顿帧/震屏/击退、长棍的双手持握与右键下压前戳、第四波小 Boss 的震地与狂暴 |
| 4:30–6:00 | 成长与系统 | 逐波解锁的武器店 / 魔法楼 / 天赋室、三个魔法槽与两个可改键技能槽、Tab 面板里的三栏位存档（读档后 Boss 剩余血量仍保留） |
| 6:00–8:00 | 性能与优化 | 五组对照数据：关闭平面反射帧时间 1.51 → 1.06 ms、Draw Call 288 → 161，说明「先测量再降配」 |
| 8:00–10:00 | 分工、踩坑与提问 | 两人的分工、地面闪烁与通关后 UI 失效两个疑难问题的排查过程 |
