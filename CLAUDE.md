# 《药不要上课》/ Campus Rx — Claude Code 项目说明

3D 第三人称校园生活游戏（无暴力），以中国药科大学江宁校区为原型，游戏内校名「南方药科大学」。首发 Steam。
完整设计见 `DESIGN.md`；写新系统前先读相关章节。

## 环境

- Unity **6000.7.1f1**（Unity 6），**URP 17.7**，C#，Apple Silicon Mac 开发，主要目标平台 Windows（Steam）
- 包：Input System（只用新输入系统）、Cinemachine 6.7（即 CM3 API：`Unity.Cinemachine` 命名空间，`CinemachineCamera` / `CinemachineOrbitalFollow`，不要写 CM2 的 `CinemachineVirtualCamera` / `CinemachineFreeLook`）、AI Navigation（NavMesh）、Localization
- 编辑器：VS Code + Unity 扩展；版本管理 Git + GitHub + Git LFS
- 颜色空间 Linear；渲染用 `Assets/Settings/PC_RPAsset`（PC 质量档）

## 目录约定

所有自己的内容放在 `Assets/_Project/` 下，第三方素材放各自导入的文件夹，不要混放。

```
Assets/_Project/
  Scripts/              CampusRx.Runtime 程序集（CampusRx.Runtime.asmdef）
    Core/  Player/  NPC/  Quests/  MiniGames/<名字>/  UI/
  Editor/               CampusRx.Editor 程序集，仅编辑器工具
  Data/                 ScriptableObject / JSON 数据（课表、题库、任务、道具、数值）
  Scenes/               Stage0_Playground.unity、Campus.unity、MiniGames/<名字>.unity
  Art/  Audio/  Localization/
Reference/              参考照片、平面图，不进游戏包也不进 Git
DESIGN.md               设计文档（从 claude.ai 文档导出，以那边为准）
```

- 命名空间 = `CampusRx.<文件夹>`，例如 `CampusRx.Player`、`CampusRx.MiniGames.Lab`
- 新程序集需要的包，记得加进 `CampusRx.Runtime.asmdef` 的 references

## 代码规范（必须遵守）

1. **数值不写死**：速度、时间、概率、价格、好感度阈值等都放进 `Data/` 下的 ScriptableObject 或 JSON，代码里只读取。示例：`PlayerConfig`。
2. **中英双语**：任何玩家可见的文字（UI、对话、任务、题库、图鉴）都走字符串表，代码里不出现写死的中文或英文显示文字。日志 / 调试文字可以用英文。
   - 目前用自己的 CSV 表：`Assets/_Project/Localization/*.csv`（表头 `key,zh-Hans,en`，`#` 开头是注释），代码用 `Loc.Get("key", args)`。每个模块一张表（core / hud / interactions / npc ...），键名带模块前缀。
   - 没直接用 Localization 包是因为它的字符串表要走 Addressables（异步 + 额外打包步骤）。以后要换时，这些 CSV 可直接导入 Localization 包的表。
   - 菜单 **Campus Rx → Checks → Run Smoke Tests** 会检查代码和配置里用到的键是否都在表里、每种语言都有文字。
3. **性能预算**：中端 PC 1080p 稳定 60 帧。NPC 数量、阴影距离、植被密度做成可调参数；不要在 `Update` 里用 `Find*` / `GetComponent` / 分配内存。
4. 小游戏各自独立场景，通过统一接口接入：开始 → 结算 → 返回奖励，不直接改主线状态。
5. 内容尺度：无血腥、无打斗伤害；冲突用恶作剧、口角、被抓扣分代替。动物实验只做模拟教学流程。
6. 类、字段用 `PascalCase` / `camelCase`，私有序列化字段用 `[SerializeField]` 而不是 public；一个文件一个主要类型。
7. 场景里的对象引用用序列化字段拖拽或编辑器工具赋值，不在运行时按名字查找。
8. **进入播放模式不重载域**（Enter Play Mode Options 开着）：静态可变状态不会自动清空，必须在 `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` 里手动重置，能不用静态就不用。
9. 玩法脚本通过 `GameSession` 拿时钟、课表、属性、地点（`CampusDirectory`），通过 `session.Toast(key)` 发提示，长动作（睡觉、上课）用 `session.SetBusy(true/false)` 包起来（HUD 会黑屏过渡）。

## 工作方式

- Unity 编辑器通常开着：改完脚本后切回 Unity 让它编译，在项目内 `Logs/Editor.log` 里查编译错误（Unity 6.7 起日志写在项目里，不在 `~/Library/Logs/Unity/`）。
- 不要编辑 `Library/`、`Temp/`、`*.csproj`、`*.sln`（自动生成）。新建/移动资源时连同 `.meta` 一起处理。
- 场景/预制体是 YAML，尽量用编辑器脚本（`Assets/_Project/Editor/`）生成或修改，不手改 YAML。
- 每周五合并到 `main`，打 tag `v0.x-weekN`，并导出一个能运行的版本。
- **自动化（给 Claude Code 用）**：`Editor/Automation/EditorBridge.cs` 监视 `Temp/EditorBridge/cmd.txt`，每行一条命令，结果写到 `Temp/EditorBridge/result.txt`。命令：`refresh`（编译）、`menu <菜单路径>`（自动确认弹窗）、`open <场景>`、`play <秒>`（播放并收集报错）、`call <命名空间.类.静态方法>`。Unity 在后台也能执行，不用切窗口。

## 当前进度

- 阶段 0（搭环境）：完成。测试场景由菜单 **Campus Rx → Stage 0 → Build Playground Scene** 生成。
- 阶段 1（灰盒校园）：菜单 **Campus Rx → Stage 1 → Build Campus From OSM** 用真实校园 OpenStreetMap 数据（`Data/Campus/CampusOsm.json`，由 `Tools/osm_to_campus_json.py` 从 `Reference/cpu_campus.osm` 生成）生成 `Scenes/Campus.unity`：建筑轮廓挤出、道路、镜湖/明湖/河、桥、树。位置按 `Data/Campus/OsmCampusConfig.asset` 的 positionScale（0.42）压缩，玩法建筑（宿舍/教学楼/食堂/实验楼…）在 config 的 places 里映射到真实楼名，生成可进入的灰盒楼。最后在 NavMesh 上实测步行时间（宿舍→教学楼目标 60–90 秒）。改布局只改 config 再重新生成，不手改场景。生成的网格 `Scenes/Campus_Meshes.asset`（约 23 MB）不进 Git：拉下仓库后先跑一次 Build Campus From OSM。旧的环湖布局在 Stage 1 → Legacy。地图数据署名见 `CREDITS.md`（ODbL，必须保留）。
- 截图检查：EditorBridge `call CampusRx.Editor.Automation.SceneShots.All` → `Temp/EditorBridge/map_top.png` 等。
- 阶段 2（一天能过完）：核心完成 —— 时钟/课表/属性、HUD、床睡觉存档、上课（含课堂提问小游戏，51 题）、食堂、16 个按课表走动的 NPC（可聊天）。先跑 **Campus Rx → Mini Games → Build Class Quiz Scene**，再跑 Stage 1 → Build Campus From OSM 生成校园。自动试玩：EditorBridge `playtest 75`；只跑某几段：`playtest 1200 cherry,midterm`（段名见 PlaySmokeTest.RunOnly）。
- 宿舍：玩家房间是窄长四人间（上床下桌 + 阳台，按 `Reference/宿舍3.jpeg`），`Editor/Campus/DormRoomBuilder.cs`；睡觉交互在自己床的梯子上。
- 动物：镜湖黑天鹅（一家带小天鹅，白天偶尔上岸沿路散步，可「看天鹅」）、校园猫（随机花色/名字，可「撸猫」，冲刺会吓跑）。`Scripts/Wildlife/`，数值 `Data/Wildlife/WildlifeConfig.asset`。
- 手机：Tab / 手柄 Select 打开；课表（签到状态）、消息（宿舍群/班级群/辅导员，可选回复）、地图（以玩家为中心，↑↓ 缩放，下一节课地点高亮）。`Scripts/Phone/`。地图图片由生成校园时俯视渲染到 `Art/UI/CampusMap.png`。聊天记录随存档保存（SaveData v2）。
- 翘课点名：翘课时按概率点名，室友在宿舍群报信 → 代答到（花人情值，可能被抓）/ 赶过去 / 躺平（缺勤扣学分、辅导员消息）。`Scripts/Interactions/RollCallService.cs` + `Data/Interactions/RollCallConfig.asset`。新属性「人情值」favor。
- 角色：按「角色设定」画布方案 B（软萌 Q 版，2.5 头身、无描边、马卡龙色）用代码生成 3D 小人，`Scripts/Characters/`。`CharacterRig` 以设定图 SVG 坐标（160×200，地面 y=190）建形，顶点色 + 一个共享材质 `CampusRx/Toon`（`Art/Shaders/CampusToon.shader`）。换装数据：`CharacterAppearance`（发型/上衣/下装/鞋/帽子/眼镜/手持/背部 8 个槽 + 表情 + 体型），物品和角色预设在 `Data/Characters/OutfitCatalog.asset`。检查：EditorBridge `call CampusRx.Editor.Automation.SceneShots.CharacterLineup` → `Temp/EditorBridge/characters_front.png`。 衣柜：宿舍玩家侧衣柜 E 打开（`WardrobeView`），外观由 `PlayerOutfit` 存进 SaveData v3。
- 场景配色：`Data/Campus/ScenePalette.asset`（`Editor/Campus/ScenePalette.cs`）按材质名统一取色 + 雾/天空，来源是画布「场景设定」页色板；`GreyboxKit.LoadOrCreateMaterial` 每次都会按它刷新颜色。街道道具 `Editor/Campus/StreetPropsBuilder.cs`（路灯/长椅/垃圾桶/售货机，数量间距在 OsmCampusConfig）。昼夜光照 `DayLighting` + `Data/Core/DayLightingConfig.asset`；校门校名用 `WorldSign`（3D 文字，走本地化键）。
- 写实化（2026-12-18）：地面 / 道路用照片贴图（`Art/Textures/Ground/`，ambientCG CC0），在 `ScenePalette.surfaces` 里按材质名配置（贴图、每块多少米、色调）；车行道沥青 / 人行道铺地按 `OsmCampusConfig.pavedRoadTypes` 分。树改为「树干 + 树枝 + 透明叶片卡片树冠」（`Editor/Campus/TreeKit.cs` 生成叶簇贴图和材质，`OsmCampusBuilder` 的 AddTrunk / AddCrown / AddConeCrown / AddHangingCards），卡片数量 / 大小在 OsmCampusConfig。天空着色器加了程序云。调完代码默认值后跑 **Campus Rx → Art → Reset Ground And Tree Palette To Defaults**（以及改叶簇绘制后跑 Regenerate Tree Textures）再生成校园。树近景截图：`call CampusRx.Editor.Automation.SceneShots.Trees`。
- 水和桥（2026-12-18）：水面在陆地以下（`OsmCampusConfig.waterLevel` = -0.5），地面网格在水的位置挖洞（`WaterBuilder.GroundWithHoles` 四叉树，岸线处细分到 groundMinCell），条石驳岸 + 花岗岩压顶 + 湖底；水面着色器 `Art/Shaders/CampusWater.shader`（波纹、折射、深浅色、天空反射用全局色 `_CampusSkyZenith/_CampusSkyHorizon`，由 DayLighting 每帧设置、晚上自动变暗；阳光闪光），材质 `Art/Materials/M_Water.mat` 可在 Inspector 调。路过水的地方自动生成白色单孔石拱桥（`WaterBuilder.BuildBridge`：拱起桥面带碰撞、半圆拱洞、望柱栏板；人行道拱高 bridgeRiseFootway，车行道 bridgeRiseRoad）。锦鲤 `Scripts/Wildlife/KoiSchool.cs`（网格按从上往下看设计：宽肩、侧张的胸鳍、扇形尾），天鹅上岸处有花岗岩斜坡（`WildlifeBuilder.BuildSlipways`，截图 `call CampusRx.Editor.Automation.SceneShots.SwanSlipways`），湖边廊架柱子有碰撞体，数量 / 速度 / 深度在 WildlifeConfig 的 Koi 段。水截图：`call CampusRx.Editor.Automation.SceneShots.Water`；鱼的截图在 playtest 里（shot_*_koi.png）。
- 支线任务：`Scripts/Quests/Framework/`（QuestService / QuestDefinition / QuestStep / QuestEvents），任务资源在 `Data/Quests/`（生成校园时只在缺失时创建，之后在 Inspector 里改不会被覆盖），文字在 `Localization/quests.csv`。流程：到点手机来消息 → 手机「任务」应用回车接受 → 步骤（InteractAtPlace：地点门口浮动标记按 E；Event：世界事件 `QuestEvents.Raise("cat.pet")` 计数）→ 奖励 + 感谢消息。存档 SaveData v4。现有 13 个：阿杰的生日（周五 18:00，二食堂取蛋糕 → 宿舍唱生日歌，解锁小卷发）、帮阿杰买奶茶（超市买奶茶 = 世界事件 `shop.buy.<商品id>` → 送回宿舍，解锁粉色围裙）、学霸的笔记（图书馆自习 2 次 → 致远楼换笔记，解锁半月眼镜）、帮阿杰带饭、校园猫咪写真、找《药理学》、学姐的试剂盒、社团招新、夜跑打卡（田径场）、药学英语互助（上一节药学英语课，世界事件 `class.course.english` → 回宿舍教室友）、周日露天电影（`weekend.movie`）、市集淘教材（周六逛二手市集 → 送到致远楼）、外卖小偷（南门保安亭看监控 → 外卖架附近找戴黑帽墨镜灰卫衣的人，正面靠近或冲刺会把他吓跑，从背后靠近按 E 拍照 → 交给保安；`Scripts/Errands/DeliveryThief` + `Data/Errands/ThiefConfig.asset`）。playtest 会像玩家一样把全部任务走一遍（站到标记前按 E）。新任务 = 新 QuestDefinition 资源 + quests.csv 文字 + 加进 QuestSetup 列表。
- 实验课小游戏（2026-12-18）：`Scripts/MiniGames/Lab/`，场景由 **Campus Rx → Mini Games → Build Lab Scene** 生成（`Scenes/MiniGames/Lab.unity`），实验内容在 `Data/MiniGames/Lab/LabConfig.asset`（空时才写入默认 3 个：生理盐水 / 酸碱滴定 / 薄层色谱；Reset Lab Experiments To Defaults 可重置），文字 `Localization/lab.csv`。步骤两种：Measure（按住空格加料、越按越快，回车读数，超量溢出）和 Choose（1–3 选操作）。博济实验楼的实验台在实验课时每次都进这个游戏（ClassroomSeat.alwaysRunMiniGame），按课程挑实验：药剂学实验（周二 / 四下午）= 前 3 个，药理学实验（周五下午，2026-12-18 新增）= 小鼠灌胃给药模拟（教学模型，6 步：防护与伦理、保定、称重、算药量、进针、观察记录）。代码里新增的实验 / 课程在生成时按 id 追加进已有资源，不覆盖 Inspector 改动。
- 社团舞台 + 音乐游戏（2026-12-18）：`Scripts/MiniGames/Rhythm/`，场景 **Build Rhythm Scene**（`Scenes/MiniGames/Rhythm.unity`），歌曲在 `Data/MiniGames/Rhythm/RhythmConfig.asset`。两种模式：Band 四轨（D F J K）、Dub 配音（一轨，每个音符是台词的一个字，字幕随之点亮）。音乐和打击音由 `RhythmSynth` 程序合成（不需要音频文件），按 DSP 时钟判定。舞台 `Editor/Campus/Buildings/ClubStageBuilder.cs` 在 OsmCampusConfig.clubStageNearBuildings 附近找空地自动放置；两个交互点 `ClubStage`：音乐社（舞台中间）和配音社（麦克风），社团设置 `Data/Interactions/ClubConfig.asset`（开放时间、每天次数、耗时）。首次使用即入社，存档 flags。截图 `call CampusRx.Editor.Automation.SceneShots.ClubStage`。
- 宿舍值日（2026-12-18）：`DormChores` + `DormTrash`（`Scripts/Interactions/`），设置 `Data/Interactions/DormChoresConfig.asset`。每 2–3 天玩家宿舍地上出现 3–5 件垃圾，E 捡起；全部捡完人情值 +、室友在宿舍群道谢；过了宽限天数还没扫 → 室友自己收拾、人情值 -（室友印象）。提醒：轮到当天宿舍群「该你值日了」，之后在 reminderMinutes 按概率再提醒；当面聊天时室友也会说。存档 SaveData v5。截图 `call CampusRx.Editor.Automation.SceneShots.DormTrash`。
- 宿舍门禁（2026-12-18）：`Scripts/Interactions/DormCurfew`（Game Systems 上）。门禁前 20 分钟还在外面 → 老大在宿舍群催；23:00–6:00 走进明德苑 7 栋 → 宿管阿姨训一顿（心情 -3，世界事件 `dorm.curfew`，隐藏成就「夜归人」），每晚最多一次，每 2 次晚归辅导员发消息。设置 `Data/Interactions/DormCurfewConfig.asset`，次数存 SaveData.flags `curfew.count=`。
- 声音（2026-12-18）：`Scripts/Audio/CampusAudio`（在 Game Systems 上）：上下课铃（课表每节课开始/结束）、白天鸟叫（玩家周围 3D）、夜间虫鸣循环、脚步（按玩家移动距离）、手机消息提示音、Toast 提示音。目前全部由 `SoundSynth` 程序合成作占位；在 `Data/Audio/AudioConfig.asset` 里填入真实录音（免费可商用，来源记进 CREDITS.md）即可替换，音量 / 间隔也在那里调。
- 操场（2026-12-18，已生成并截图确认）：`Editor/Campus/Buildings/SportsGroundBuilder.cs`，取 OSM 体育场范围内最大的球场作主场（约 x54 z-277），蓝色 8 道塑胶跑道 + 人造草坪（条纹）+ 足球门；靠体育馆一侧看台（红白蓝座椅、白色波浪膜结构顶棚、「南方药科大学 田径场」）；OSM 里篮球场尺寸的 pitch 生成篮球场。截图 `call CampusRx.Editor.Automation.SceneShots.SportsGround` → `Temp/EditorBridge/sports_*.png`。
- 教室（按 Reference/images (2).jpeg）：白墙 + 木护墙板，两块绿色黑板夹中间投影幕，灰色课桌，吊顶灯带 + 多台吸顶空调。
- 新手引导（2026-12-18）：`Scripts/Tutorial/TutorialGuide`（Game Systems 上），屏幕上方提示条：走几步 → Tab 开手机 → E 互动 → 去上课（世界事件 `class.attend`）→ 自由时间。进度存 SaveData.flags（`tutorial.step.*`），旧存档没有该 flag 视为已完成；新游戏（删存档）重新开始。设置 `Data/Core/TutorialConfig.asset`，文字 `Localization/tutorial.csv`。
- 食堂环境声：`CampusAudio` 在每个食堂（AudioConfig.canteenPlaceIds）放一个 3D 循环人声 + 餐具声（SoundSynth.CanteenLoop 合成），饭点（canteenMealHours）全音量，其他时间降低。
- 设置菜单（2026-12-18）：Esc / 手柄 Start 打开（`Scripts/UI/SettingsView`，游戏暂停），主音量 / 音乐 / 音效 / 环境音、语言、镜头灵敏度 / 反转 Y、显示模式、垂直同步、帧率上限、阴影、视野距离、新手引导提示、恢复默认、退出。数值存 PlayerPrefs（`Scripts/Core/Settings/GameSettings`，不进存档），默认值和选项在 `Data/Core/SettingsConfig.asset`，文字 `Localization/settings.csv`。新增声音要乘对应的 `GameSettings.*Volume`。
- 性能：生成校园最后一步 `MeshMerger` 把每栋楼的纯装饰静态方块按材质合并（渲染器 4043 → 1313）。性能检查 EditorBridge `perftest 100` → `Temp/EditorBridge/perf.txt`（各地点帧时间 / draw call / 三角面、热点分组、GC 来源）。目前游戏脚本每帧基本零分配（约 9 KB/帧是编辑器自身开销）。
- 食堂点菜（2026-12-18）：柜台 E 打开当前饭点菜单（`Scripts/UI/CanteenMenuView`，↑↓ Enter Esc），菜品在 `Data/Interactions/CanteenMenu.asset`（空时写入默认；菜单 Campus Rx → Interactions → Reset Canteen Menu To Defaults）：早饭两食堂通用，一食堂家常菜，二食堂南京菜（鸭血粉丝汤、盐水鸭饭、皮肚面、牛肉锅贴、鸭油烧饼），二食堂吃满 hiddenUnlockMeals 次解锁隐藏菜；darkChance 概率吃到「黑暗料理」（心情下降，世界事件 `canteen.dark`）。每家食堂吃饭次数存 SaveData.canteenMeals。二食堂现在可进入（OsmCampusConfig places）。文字 `Localization/canteen.csv`。
- 食堂排队（2026-12-18）：`Scripts/Interactions/CanteenQueue`（每个食堂窗口前一条队，学生角色池在生成校园时放好）。饭点高峰（rushWindows：早 7:20–7:50、午 11:50–12:30、晚 17:20–18:00）排 rushPeople 人（每天每食堂 ± dailyVariance），其他开放时间 quietPeople 人；每 serveSeconds 秒（真实秒）打好一份、学生走开。玩家在队尾按 E 排队（自动往前挪，Esc 离开队伍），到窗口自动弹菜单；直接去窗口 = 插队，按 cutCaught* 概率被喊「同学，排队啊！」（人情值 / 心情下降，世界事件 `canteen.cut_caught`），没被抓就能直接点。设置 `Data/Interactions/CanteenQueueConfig.asset`。时间大跳（睡觉 / 上课）后队伍直接按当前人数刷新。
- 导航引导线（2026-12-18）：`Scripts/UI/NavigationGuide`（Game Systems 上），地上沿 NavMesh 路径画一条带滚动箭头的青色线：正在上 / classLeadMinutes 内要上的课优先，否则跟 `session.NavigationTargetId`（外卖、任务标记）。N / 手柄十字键上 开关，设置菜单「导航引导线」同一开关（GameSettings.NavigationLine）。到达附近或进入目标楼自动隐藏。设置 `Data/UI/NavigationConfig.asset`，线材质 `Art/Materials/M_NavLine.mat`（箭头贴图 `Art/UI/NavArrow.png` 由 `Editor/Campus/NavigationSetup` 生成）。
- 校园超市 + 自行车（2026-12-18）：`Editor/Campus/Buildings/ShopBuilder` 在明德苑 7 栋附近空地放一个小超市（玻璃橱窗 + 货架 + 绿色遮阳棚 + 店员 + 卖货窗口 `ShopCounter`），手机地图有标注（place.shop）。商品在 `Data/Shop/ShopConfig.asset`（代码里新增的 id 会追加，Inspector 改动保留）：零食（当场吃，体力 / 心情）、二手自行车、折叠伞、衣服（买后衣柜可选，`Characters/OutfitUnlocks`）；unlockQuest 填任务 id 的商品要完成该任务才上架（黑鸭舌帽←外卖小偷、护目镜←学姐的试剂盒、乐谱←社团招新、运动饮料←夜跑）。购买记录存 SaveData.flags `shop.<id>`。自行车 `Scripts/Player/BikeRider`：室外按 B / LB 上下车，速度 = 走路 × bikeSpeedMultiplier（骑车时不能冲刺），骑车姿势（坐高、蹬腿、扶把）代码驱动，进楼自动下车。`PlayerController.SpeedMultiplier` 是速度倍率入口。文字 `Localization/shop.csv`。
- 校园驿站（2026-12-18）：超市左侧墙外的快递棚（`ShopBuilder.ParcelStation` 生成，手机地图 place.parcel）。`Scripts/Errands/ParcelService`：每 2–4 天 10:00 到一个包裹，校园跑腿群发取件码，放 2 天没取会提醒；在货架前按 E（`ParcelShelf`）领取并拆开：家里零食、家书、学长的复习笔记（下次周测多排除一个选项，`WeeklyTest.AddBonusHints`）、台灯、茶叶、奶奶的红包。内容 / 频率 / 营业时间在 `Data/Errands/ParcelConfig.asset`（`Editor/Campus/ParcelSetup` 按 id 追加），存 SaveData.flags `parcel.*`，世界事件 `parcel.pickup`，文字 `Localization/parcels.csv`。
- 图书馆自习 / 勤工助学（2026-12-18）：图书馆不可进入，门口台阶下左右两块告示牌（`Editor/Campus/LibrarySetup`）：`LibraryDesk` Study = 自习 90 分钟（体力 / 心情下降，每 2 次 +1 学分），Job = 整理书架 2 小时赚 ¥45（每天 1 班）。开放时间与数值 `Data/Interactions/LibraryConfig.asset`，次数存 SaveData.flags（library.study= / library.job=）。世界事件 `library.study` / `library.job` 可做任务。
- 天气（2026-12-18）：`Scripts/Weather/WeatherService`，按天号确定性地决定当天是否有阵雨及时段（不用存档，前 2 天必晴），设置 `Data/Core/WeatherConfig.asset`。下雨时：玩家周围雨丝粒子（室内停）、雨声循环（SoundSynth.RainLoop，室内变小）、`DayLighting.Overcast` 压暗天空 / 环境光 / 雾、鸟不叫；室外没伞心情按 moodPerHourWet 下降，超市买了折叠伞（Gear 类商品 id umbrella）后自动撑伞（伞按 Q 版身高做，12 片伞面）。NPC 按 WeatherConfig.npcUmbrellaChance 带伞，在室外下雨时撑开，颜色随机（`Scripts/NPC/NpcUmbrella`，模板 `Umbrella_Template` 挂在 NpcSpawner 下）。早间广播会播当天的阵雨预报。
- 周测（2026-12-18）：`Scripts/Exams/WeeklyTest`（Game Systems 上，`Editor/Campus/WeeklyTestSetup` 接到每个教学楼座位 `ClassroomSeat.weeklyTest`）。从第 2 周起，每周五《药理学》那节课的随堂提问变成周测（5 题，`MiniGameRequest.mode = "exam"` / questionCount / hints）。本周每在图书馆自习一次，前面就多一题排除一个错误选项（最多 3 题）。成绩 A/B/C 给学分 / 心情，班长在班级群报成绩；前一天 20:00 班级群提醒；没去考试扣学分 + 辅导员消息。世界事件 `exam.taken` / `exam.ace`（成就 exam_ace、exam_regular）。设置 `Data/Exams/WeeklyTestConfig.asset`，存 SaveData.flags `weeklytest.*`，文字 `Localization/exams.csv` + quiz.csv 的 `quiz.exam_*`。
- 成就（2026-12-18）：`Scripts/Achievements/AchievementService`（Game Systems 上）按世界事件（QuestEvents）计数，达到次数解锁 → Toast + 奖励（钱 / 心情），手机新增「成就」应用（★ 已解锁 / ☆ 未解锁，秘密成就未解锁时显示 ???）。15 个成就由 `Editor/Campus/AchievementSetup` 写入 `Data/Achievements/AchievementConfig.asset`（按 id 追加，Inspector 改动保留），计数存 SaveData.flags `ach.<事件>=n`。`QuestService` 完成任务时发 `quest.completed`，骑车发 `bike.ride`。文字 `Localization/achievements.csv`。
- 校园广播站（2026-12-18）：`Scripts/UI/CampusBroadcast`，按 `Data/Core/BroadcastConfig.asset` 的时间（7:30 / 12:10 / 18:00）放提示音 + 底部字幕：开场、下一节课（早）、食堂推荐（午）、社团舞台（晚）、未接的求助任务、随机校园新闻、结束语。玩家忙（上课 / 睡觉）时最多等 maxDelaySeconds，否则跳过。文字 `Localization/broadcast.csv`。
- 宿舍门口修复（2026-12-19）：楼门口那块「木板」是一楼走廊前墙的护墙板横穿门洞，现在在门洞处断开（`Dorm/DormShell.cs` EntranceHalf）；大厅地面透出草地是 `DormMeshBatch` 三角形绕序反了，已修。明德苑 5 栋 / 6 栋（dorm_b / dorm_c）也能进（只有大厅 / 走廊 / 楼梯，房间太窄的楼不放家具），只有玩家宿舍楼生成 309 房间。
- 男女角色（2026-12-19）：新游戏开局「选择你的角色」（`UI/CharacterSelectView`，← → Enter，设置 `Data/UI/CharacterSelectConfig.asset`，选择时镜头拉近转到正面），`Characters/PlayerProfile` 存档 SaveData.playerGender。女生：同一栋明德苑 7 栋变女生楼，室友换成女生预设（OutfitCatalog `roommate_f_*`），楼内住的 NPC 按玩家性别穿衣（`NpcSpawner.RedressPlayerDorm`）。文字差异用本地化变体：`Loc.Variant = "f"` 时 `Loc.Get(key)` 先找 `key#f`（例如 phone.csv 里室友名字、宿舍群消息）。
- 主线剧情「百草笺」（2026-12-19）：5 章，`QuestDefinition.mainStory`（自动接受、手机任务里排最前）+ `requiresQuestId`（前一章完成才开始），在 `Editor/Campus/QuestSetup.cs` 的 Quest_Main1–5；本草馆馆长（手机联系人 curator）请你找回散落校园的 8 页《百草笺》手稿，穿插上课、实验课、图书馆、社团舞台。任务步骤新增 Collect（收集某一套收藏品 n 件）。文字 quests.csv。
- 自由探索收集（2026-12-19）：`Scripts/Exploration/`：手稿残页 8 张（楼后角落）、药用植物标本 10 种（路边草丛，每种带一句药学小知识）、校园风景点 6 处（走到附近自动「发现」）。`Editor/Campus/ExplorationSetup.cs` 生成位置，配置 `Data/Exploration/CollectibleConfig.asset`，手机新增「收藏」应用，集齐有奖励和成就（本草学徒 / 校园漫步者），存 SaveData.flags `collect.*`，文字 collect.csv。
- 无人机航拍（2026-12-21）：`Scripts/Exploration/DronePilot`（Game Systems 上）+ `Editor/Campus/DroneSetup`（在 GraduationSetup 之后跑）。校园超市卖「航拍无人机」（Gear，¥260，ShopBuilder.SeedItems 的 drone）。室外按 G（手柄十字键下）起飞，镜头切到无人机上的 CinemachineCamera（优先级 20，盖过跟随相机）：WASD 飞、鼠标转向 / 俯仰、空格上升、C 下降、F 拍照、G 返航；玩家站着不动（SetUiOpen）。电池一次约 4 分钟（真实时间），落地后 90 秒充满；离玩家最远 320 m、最高 120 m，碰到墙会停。7 个航拍目标（明镜湖、图书馆、田径场、樱花林、南门、致远楼、本草馆，位置取自探索点 / 地点）在取景框中央、无人机比它高 25 m 以上时按 F 拍下，进收藏集「校园航拍」（CollectibleKind.Photo，手机「收藏」里看），集齐奖励 + 成就「航拍摄影师」，文艺圈人缘。设置 `Data/Exploration/DroneConfig.asset`，文字 drone.csv + collect.csv。
- 军训（2026-12-21）：`Scripts/Events/MilitaryTraining`（Game Systems 上）+ `DrillSpot` + 小游戏 `Scripts/MiniGames/March/`（场景 **Campus Rx → Mini Games → Build March Scene**，新机器先跑再生成校园），`Editor/Campus/MilitaryTrainingSetup`（在 WeekendEventsSetup 之后，田径场远离露天电影幕布的半边）。开学第一周（day 0–4）每天 17:00–18:30 田径场：教官 + 3 排穿迷彩的同学（只在军训时段出现），前排中间空位按 E 入列 → 「踢正步」节奏游戏：鼓点 + 口令（齐步走 / 正步走 / 跑步走（第 3 天起）/ 向左右后转 / 立定 / 敬礼），脚步提示从右往左走，← → / A D / LB RB 左右脚、↑ / W / Y 敬礼，标准 2 分、还行 1 分，「立定」「礼毕」灰色区域乱动扣分。第一天 7:10 辅导员通知，每天 16:30 班长提醒，18:30 没去 → 班长「教官点名你不在」、老师们人缘 -4。最后一天（周五）是汇报表演（更快更长、向主席台敬礼），评优秀学员 / 合格 / 需要加练（奖金 100 / 30 / 0），衣柜解锁军训迷彩服（上衣 / 裤 / 帽，OutfitCatalog `top_camo` 等，角色预设 drill_instructor / cadet_m / cadet_f）。世界事件 drill.attend / drill.skip / drill.graduate / drill.honor（体育圈人缘，成就「军训结业」「军训标兵」）。设置 `Data/Events/MilitaryTrainingConfig.asset` 与 `Data/MiniGames/March/MarchConfig.asset`（BPM、判定窗口、长度），存 flags `drill.*`，文字 drill.csv。
- 期中周（2026-12-21）：`Scripts/Events/MidtermWeek`（Game Systems 上）+ `AllNighterDesk`，`Editor/Campus/MidtermWeekSetup`（在 MilitaryTrainingSetup 之后）。每学期第 weekOfSemester（2）周（学期起始周来自 FinalExamService）：周一 8:00 辅导员通知；图书馆抢座（`LibraryDesk` Study 先问 `MidtermWeek.TryTakeSeat`）：8:30 前一定有座，之后到 10:30 概率降到 lateSeatChance（25%），没座位 30 游戏分钟后才能再找，抢到的座位当天一直是你的；白天每小时心情 -0.6（期中压力）；当周五的周测 = 期中考试（WeeklyTest.IsMidterm：8 题、学分 ×2、班长 / 提示文字换成期中版，世界事件 exam.midterm / exam.midterm.<a|b|c>）。通宵复习：宿舍 309 自己书桌前（玩家床位的 SeatPoint）22:00–2:00 按 E，一直学到 6:30，算 2 次图书馆自习（周测提示 / 期末平时分 / 论文进度都算），体力 -40、心情 -6，老大在宿舍群抱怨台灯；每晚一次，任何周都能用（世界事件 midterm.allnighter，宿舍楼人缘 -1，隐藏成就「熬夜冠军」3 次；期中 A 成就「期中稳了」）。设置 `Data/Events/MidtermWeekConfig.asset`，存 flags `midterm.*`，文字 midterm.csv。
- 樱花季（2026-12-21）：`Scripts/Events/CherrySeason`（Game Systems 上）+ `CherryPhotoSpot`，`Editor/Campus/CherrySeasonSetup`（在 MidtermWeekSetup 之后）。春季学期（学期号 % 2 == springSemesterParity，游戏从第 1 学期 = 秋季开始）的前 weeks（2）周樱花林开花；其他时间樱花树冠换成绿叶材质（运行时换 Cherry_Canopies_* 的 sharedMaterial，编辑器里仍是粉色）。花季：飘落花瓣粒子（`Art/Textures/T_CherryPetal.png` 代码画的花瓣 + `M_CherryPetal`）、4 个拍照打卡点（樱花大道路牌 / 落樱长椅 / 粉色打卡框 / 花瓣小径，E 拍照 → 收藏集「樱花季写真」cherry，Photo 类，集齐给钱 + 成就「樱花季摄影师」）、游客（9:00–17:30，工作日 4 个、周末 12 个，拿相机的预设 visitor_a–d，OutfitCatalog 新手持物 hand_camera）；第一天 9:00 班长在班级群通知，最后一周周六小林在宿舍群催你去拍照；每天第一次走进樱花林心情 +3（世界事件 cherry.stroll / cherry.photo，文艺圈人缘）。设置 `Data/Events/CherrySeasonConfig.asset`，存 flags `cherry.*`，文字 cherry.csv + collect.csv。
- 宣传片素材（2026-12-22）：`Scripts/Core/Automation/TrailerRecorder.cs`（仅编辑器）按脚本镜头录游戏画面：EditorBridge `trailer <秒> [镜头,镜头]`（或 `trailer 1500 stills` / `stills:镜头,…` 每个镜头只出一张图到 `Recordings/stills/`），固定 30 帧逐帧渲染 1920×1080 到 `Recordings/frames/<nn_镜头>/`，不带 HUD，录制时雾变淡 + 宣传调色（只改运行时副本）。`Tools/claude/record_clips.sh "镜头,…"` 录完后用 `Tools/claude/frames_to_mp4.swift`（AVFoundation，不用装 ffmpeg）编码成 `Recordings/clips/*.mp4`。合成宣传片：`swift Tools/claude/compose_promo.swift Recordings/frames Tools/claude/promo_edit.txt Recordings/promo/CampusRx_promo.mp4`（剪辑表 promo_edit.txt：每行 镜头文件夹|起始帧|帧数|中文字幕|英文字幕，交叉淡化 + 开头标题 + 结尾卡）。配乐：EditorBridge `call CampusRx.Editor.Automation.PromoMusic.Render` 用游戏的 RhythmSynth 合成 `Recordings/promo/bgm.wav`（D 大调 100 BPM，鼓 + 贝斯 + 和弦 + 琶音），再 `swift Tools/claude/add_audio.swift <视频> <wav> <输出>` 混进去（视频不重新编码）。配乐长度读 `Recordings/promo/length.txt`（秒）。镜头可以让玩家自己走（TrailerRecorder.Walk：`PlayerController.AutoMove` 设方向就会自动走，镜头跟在身后，起点用 Approach 找视线通畅的干地），录制开始时把语言切到中文、结束后恢复玩家原来的设置。实际游玩录屏可用 `swift Tools/claude/extract_clip.swift <录屏> Recordings/frames/play_<名> <起始秒> <秒数> <游戏画面上沿> <下沿>` 裁成 16:9 帧加进剪辑表（12-22 的录屏片段参数记在 promo_edit.txt 开头）。Recordings/ 不进 Git。录制时不要操作 Unity（会接管同一个播放会话）；Unity 在后台要 runInBackground，否则游戏循环停住。
- 四年相册（2026-12-22）：`Scripts/Album/AlbumService`（Game Systems 上，`Editor/Campus/AlbumSetup` 在 WeeklyLetterSetup 之后）按世界事件自动拍照：第一节课、撸猫、喂天鹅、军训结业、黑暗料理、晚归、市集、露天电影、社团舞台、航拍、期中 / 樱花季 / 汇演 / 期末（每学期一张）、主线集齐、答辩、毕业。等玩家不忙（黑屏 / 小游戏结束）后用主相机渲染 480×270（不带 HUD）存到 `persistentDataPath/album/photo_<n>.jpg`，列表存 SaveData.flags `album.n=`，新游戏清空文件夹。手机第 8 个应用「相册」↑↓ 翻看（最新在前，说明「第几学期 · 第几周 周几 · 时刻」）。规则 / 尺寸在 `Data/Album/AlbumConfig.asset`，文字 album.csv。
- 标题画面 + 开场动画（2026-12-24）：`Scripts/UI/TitleScreen`（菜单 继续游戏 / 新游戏 / 设置 / 退出，背景是湖对岸图书馆的实时画面、镜头慢慢横移；打开时时钟暂停、输入锁定、HUD 隐藏；有存档时「新游戏」先确认，再删档并重新加载场景）+ `Scripts/Story/PrologueView`（新游戏的开场动画「毕业第七年」：灰蓝剪影画风 5 幕——清晨城市 / 地铁 / 工位上同事一个个下班、钟飞转 / 雨夜趴在桌上，手机亮起「那年今日 · 大一开学第一天」/ 一片粉色樱花瓣的光扩散成白光——然后白光淡出到校园，接「大一的我，是什么样子？」选角色；按住 Enter / A 跳过；音效全是 SoundSynth 合成：闹钟、地铁、打字、钟、和弦、鸟叫）。画由 `Editor/Story/PrologueArt.cs`（`SilhouettePainter` 用 SDF 画抗锯齿形状）生成到 `Art/Prologue/`（菜单 Campus Rx → Story → Paint Prologue Art），时长 / 颜色在 `Data/Story/PrologueConfig.asset`，标题镜头 / 是否显示在 `Data/UI/TitleConfig.asset`，文字 prologue.csv。`Editor/Story/StorySetup` 在生成校园时放进场景（设置菜单之后），PlayerProfile 等它结束再弹选角色。EditorBridge 的 playtest / perftest / trailer / play 会设 `TitleScreen.AutomationSkip` 直接进游戏；自动试玩段 `playtest 300 intro` 会逐幕截图。
- 按键设置 + 手柄提示（2026-12-24）：`Scripts/Core/Input/KeyBindings`（可改键的 8 个动作：互动 / 跳 / 冲刺 / 手机 / 大地图 / 导航线 / 自行车 / 无人机，改键存 PlayerPrefs `campusrx.key.<id>`，和别的动作冲突时自动互换）+ `InputGlyphs`（本地化文字里写 `@interact@` 这样的记号，`Loc.Get` 自动换成当前键位；用手柄时换成手柄键 `glyph.<id>.pad`）+ `InputDeviceWatcher`（Game Systems 上，按最近用的设备切换提示、把改键应用到输入资源）。设置菜单「按键设置」页 `UI/KeyBindingsView`（Enter 后按新键，Esc 取消，可恢复默认）。文字 input.csv。小游戏里的按键说明还是只写键盘键（小游戏本身支持手柄）。自动试玩段 `playtest 300 keys`。
- 开场配乐（2026-12-27）：`Editor/Story/PrologueScore.cs` 纯数学合成钢琴 + 弦乐（Bm G D A…），`PrologueMusic` 烘焙到 `Art/Prologue/prologue_music.wav`（菜单 Campus Rx → Story → Render Prologue Music，生成校园时缺失会自动渲染），城市环境声 SoundSynth.CityLoop；`PrologueConfig.narration` 留了旁白槽（只能用自己 / 朋友录音，macOS `say` 不能商用）。
- 家里转账（2026-12-27）：`Scripts/Events/FamilyTransfers` 每 14 天 19:30 妈妈在「家人」聊天转生活费 ¥200，偶尔发工资转 ¥20 买奶茶；点「收款」到账，3 天没收自动打到饭卡。`Data/Events/FamilyTransferConfig.asset`，flags `family.*`，playtest 段 `family`。
- 生病 + 校医院（2026-12-27）：`Scripts/Health/`。淋雨没伞 / 通宵 / 体力长期低 / 每天小概率流感 → 感冒（拖 2 天变发烧），黑暗料理 → 肠胃炎；生病掉体力心情、不能冲刺、HUD 显示病名。校医院入口在 OSM「综合门诊楼」南面（`Editor/Campus/ClinicSetup`），E 挂号看病 → 收费票据（合计 → 医保 90% → 学校补助 → 个人只付几块钱）。数值 / 药品 `Data/Health/SicknessConfig.asset`，文字 health.csv，playtest 段 `clinic`。
- 病假条（2026-12-27）：`Scripts/Health/SickLeave`（ClinicSetup 放在 Game Systems 上）。校医院看病后收费单写「病假条：建议休息 n 天」（每种病 `Illness.sickLeaveDays`：感冒 / 肠胃炎 1 天、发烧 2 天，从看病当天算），手机「辅导员」聊天里校医院发电子病假条 → 回复「转发病假条」→ 王老师批假。批假期间：翻课被点名（RollCallService）室友帮你说请假、不扣分；错过周测（WeeklyTest）不算缺考；错过军训（MilitaryTraining）不算缺席。没转发的病假条过期作废。存 flags `leave.*`，世界事件 leave.approved / leave.used，文字 health.csv 的 leave.*。
- 阳光长跑（2026-12-30）：`Scripts/Events/SunRun`（`Editor/Campus/SunRunSetup`，在 NpcTopicsSetup 之后）。每学期第 1 周周二 12:15 班长在班级群通知；早上 6:00–8:00、傍晚 16:00–21:30 在室外冲刺跑才计入（走路、骑车、室内、传送不算），显示公里 = 游戏里的米 × distanceScale（2.4）/ 1000，每满 1 km 提示一次；第 3 周没过半会提醒。期末成绩单（世界事件 exam.final.*）时结算：达标心情 +5、体育圈人缘，没达标扣 1 学分 + 辅导员消息，然后清零。`PlayerController.AutoSprint` 是自动化用的冲刺开关。设置 `Data/Events/SunRunConfig.asset`，存 flags `sunrun.*`，文字 sunrun.csv，playtest 段 `sunrun`。详见汇总第 39 条。
- 考研 / 找工作（2026-12-30）：`Scripts/Exams/CareerPath`（卡片复用 `Events/HomeBreakView`，`HomeBreakOption.points` 计分），`Editor/Campus/CareerPathSetup`（在 HomeBreakSetup 之后，接到 HomeBreak 的大三暑假卡和 GraduationService 的毕业去向）。存 flags `career.*`。详见汇总第 34 条。
- 社团招新（2026-12-30）：`Scripts/Events/ClubRecruit` + `RecruitBooth`，`Editor/Campus/ClubRecruitSetup`（在 SportsMeetSetup 之后，二食堂门口外 11 m）。手机新聊天 PhoneThreads.Club「社团」。`ClubStage.JoinClub / IsClubJoined` 给摊位加入舞台社团用。存 flags `recruit.*`。详见汇总第 33 条。
- 寒假 / 暑假回家（2026-12-30）：`Scripts/Events/HomeBreak` + `HomeBreakView`，`Editor/Campus/HomeBreakSetup`（在 FamilyTransferSetup 之后）。期末成绩出来（学期号 +1）90 游戏分钟后、玩家不忙时开始，时钟暂停；结束时跳到新学期前一天 18:00、传送到宿舍床边。存 flags `home.done=`，世界事件 break.winter / break.summer。详见汇总第 32 条。
- 校运会（2026-12-30）：`Scripts/Events/SportsMeet` + `SprintRaceView`（百米赛跑覆盖界面）+ `SportsMeetSpot`，`Editor/Campus/SportsMeetSetup`（在 MilitaryTrainingSetup 之后，看台前跑道）。详见汇总第 31 条。
- 交材料费 + 宿舍电费（2026-12-27）：`Scripts/Events/FeeCollections`（`Editor/Campus/FeeSetup`）。每学期第 3 天 12:30 班长在班级群收实验材料费 ¥45（回复「接龙 +1」付款 / 「手头紧」延后）；没交每 2 天催一次，催 2 次后辅导员私聊关心，确实没钱（< ¥60）可减免。每 10 天 21:00 老大在宿舍群收电费 ¥20；没钱时老大先垫，不理 2 天就断电：309 房间两盏灯真的熄灭、每天心情 -3，付款后来电。`Data/Events/FeeConfig.asset`，flags `fees.*`，世界事件 fee.material.* / fee.power.*（人缘），文字 fees.csv，playtest 段 `fees`。`PhoneReply` 现在可带格式参数（回复文字里显示金额）。
- Windows 打包：菜单 Campus Rx → Build → Windows 64-bit（或 `call CampusRx.Editor.Automation.BuildWindows.Build`）→ `Builds/Windows/CampusRx.exe` + build_report.txt（不进 Git）；需要 Unity Hub 里装 Windows Build Support 模块。
- 导航光柱（2026-12-22）：`UI/NavigationBeacon`（NavigationSetup 生成）在导航目标（大地图选的地点、要上的课所在楼、任务 / 外卖点）立粉色 GTA 式光柱，到达隐藏；进入当前 / 下一节课的楼后，最近的空座位上有小光柱（按 E 上课）。材质 `Art/Materials/M_NavBeacon.mat`。
- 画面写实化第二步（2026-12-19）：`Editor/Art/RealisticLook.cs`（菜单 Campus Rx → Art → Apply Realistic Look，生成校园时自动跑），数值在 `Data/Art/RealisticLook.asset`：ACES 色调映射、曝光 / 对比 / 色温、Bloom、暗角、SSAO、阴影距离 80 m 4 级级联。墙面细节层 `Editor/Art/SurfaceDetail.cs`：URP Lit 细节贴图（ambientCG 抹灰 / 混凝土，`Art/Textures/Walls/`），哪些材质用哪种在 RealisticLook.asset 的 detailRules；生成校园时给这些材质的网格重算「米」为单位的 UV。**环境光修复**：URP 不会因为改了 trilight 颜色就更新环境光探针，之前阴影里几乎全黑；现在 `Core/World/TrilightProbe` 自己算球谐并设 `RenderSettings.ambientProbe`（DayLighting 每帧、编辑器截图前都会设）。另外 ShadowsMidtonesHighlights 的轨迹球是以 (1,1,1) 为中性的乘数，不能填 0。
- 天空反射 + 玻璃（2026-12-19）：`Editor/Art/SkyReflection.cs` 用正午天空渐变画一张 64px 立方体贴图（`Art/Textures/T_SkyReflection.cubemap`）作场景自定义反射（菜单 Campus Rx → Art → Rebuild Sky Reflection，生成校园时自动跑），DayLighting 按天光亮度调 `RenderSettings.reflectionIntensity`（夜里玻璃变暗）。立面窗户贴图（`T_Facade_Window3` / `T_Facade_CurtainWall2`）的 alpha = 光滑度（墙哑光、玻璃高光），其他玻璃材质的光滑度在 RealisticLook.asset 的 glossRules。
- 草丛（2026-12-19）：`Editor/Campus/GrassBuilder.cs` 在草地上按 Perlin 噪声成片撒小草丛（代码画的草叶贴图 `Art/Textures/Grass/T_GrassTuft.png`，约 10% 带小白花 / 小黄花），射线必须打到 Ground 碰撞体（楼、广场、台阶上不长），避开道路和 OSM 里非草地的区域；按 24 m 分块合并，LODGroup 在 grassCullDistance（55 m）外剔除。参数在 OsmCampusConfig「Lawn grass tufts」段。约 6.6 万丛、449 块。
- 风吹植被（2026-12-19）：草丛和树叶卡片改用 `Art/Shaders/CampusFoliage.shader`（`CampusRx/Foliage`：属性名同 URP Lit，世界坐标风摆 + 阵风 + 抖动，带阴影 / 深度 / 法线 pass，接 SSAO）。草按卡片高度弯（_UVWeight = 1），树叶整片轻摆（0）；强度在 `Editor/Art/FoliageShader.cs` 的调用处（GrassBuilder / TreeKit），也可在材质 Inspector 调。下雨时 WeatherService 设全局 `_CampusWindScale`（WeatherConfig.rainWindBoost）风更大。性能不变（约 10.5 ms / 帧）。
- 夜景（2026-12-19）：路灯光源池（`Core/World/LampLightPool`，跟随玩家最近的 8 盏灯）强度 2.2 → 10、范围 12 m，地面能看到光圈。普通外立面楼（M_Facade_* + T_Facade_Window3）夜里约 42% 的窗户亮暖光：`Editor/Campus/NightWindowsBuilder` 生成校园时按开间格子在玻璃前 3 cm 贴发光面片（按位置哈希稳定随机，合并成每个楼节点一个网格），`Core/World/NightWindows`（DayLighting 上）在路灯亮时显示并跟夜色调亮度。明德苑宿舍楼（`DormShell.WindowX/WindowZ` 里按位置哈希约 50% 窗户，`Glow` 面片朝外，楼内看不到）也有；教学楼外立面（T_Teach_FacadeWindow）也有；生成器按贴图名查玻璃区域（NightWindowsBuilder.GlassByTexture），新立面贴图要在那里加一行。图书馆玻璃幕墙（M_Lib_GlassLight / GlassDark）夜里自发光暖色（NightWindows.glowMaterials 改共享材质的 _EmissionColor，退出播放时恢复黑色；本草馆同材质也亮）。
- 云影（2026-12-19）：太阳光加了一张可平铺的云噪声 cookie（`Art/Textures/T_CloudShadow.png`，由 `Editor/Art/CloudShadowSetup` 生成，菜单 Campus Rx → Art → Rebuild Cloud Shadows），`Core/World/CloudShadows`（太阳上）按风向慢慢移动，夜里和下雨时关闭。云下亮度、覆盖率在 CloudShadowSetup 常量里，平铺尺寸 / 漂移速度在组件上。
- 校园外围（2026-12-19）：`Editor/Campus/SurroundingsBuilder.cs`（生成校园时在围墙之后跑）：围墙外 1.1 km 的农田 / 草地平面（M_Far_Fields）、贴着围墙外的成片树林带（M_Far_Trees）、170–430 m 外 11 组高层住宅小区（窗户贴图 T_Facade_Window3，3 种颜色，约 28% 窗户夜里亮，用 M_NightWindow 自动跟夜窗开关）。更远的山和城市天际线画在天空着色器里（`CampusSky` 的 _Hill* / _City* 参数，颜色跟地平线亮度走，夜里天际线有点点灯光），不受视距影响。视距三档改为 400 / 1000 / 1500 m（原来 600 m 处会把远处楼切掉一截）。都没有碰撞和阴影；数量 / 距离是 SurroundingsBuilder 顶部的常量。
- 水面倒影（2026-12-19）：`Core/World/PlanarReflection`（DayLighting 上，`Editor/Art/ReflectionSetup` 在生成校园时配置）：一台隐藏的镜像相机按水面（y = waterLevel）镜像主相机、斜裁剪面切掉水下，半分辨率渲染到贴图，`CampusWater.shader` 用它替换天空反射（贴图 alpha 0 的地方仍是天空渐变，_PlanarDistort 波纹扰动、_PlanarBoost 加强）。只在水面在画面里、相机在水面以上时渲染；不画阴影 / 后处理，用单独的无 SSAO 渲染器 `Assets/Settings/PC_Reflection_Renderer.asset`（加在 PC_RPAsset 渲染器列表第 2 个）；水面放在内置 Water 层（镜像相机不画它）。设置菜单「水面倒影」开关（GameSettings.WaterReflections，默认开）。截图相机可用 `PlanarReflection.ViewOverride` 指定。
- 雨天湿地面（2026-12-19）：`Scripts/Weather/WetSurfaces`（Game Systems 上，WeatherSetup 配置）下雨约 20 秒内把沥青 / 人行道 / 停车场 / 广场 / 草地材质变深、变光滑（反射天空），雨停 90 秒慢慢变干。直接改共享材质，销毁 / 退出时恢复原值（playtest 后材质文件不会变）。每种材质的湿光滑度 / 变暗倍数在 WeatherSetup 的 Wet(...) 调用。
- 周末活动（2026-12-19）：`Scripts/Events/`（WeekendEvents 在 Game Systems 上 + WeekendEventSpot 活动点），`Editor/Campus/WeekendEventsSetup` 放置：周六 9:00–12:00 一食堂门口「二手市集」（4 个彩色摊位，花 ¥15 随机淘到：学长旧笔记 / 旧版《中药学》= 下次周测多一个提示、多肉、旧漫画、砍价退钱），周日 19:00–21:30 田径场「露天电影」（发光幕布 + 补光、3 排小凳，100 分钟，心情 +10）。道具只在活动时段出现；每个活动每天一次；周五 19:00 班长在班级群预告；活动当天早间广播也会提（CampusBroadcast.weekend）；手机地图标「二手市集（周六）」。数据 `Data/Events/WeekendEventsConfig.asset`（按 id 追加），世界事件 weekend.market / weekend.movie（人缘、成就「露天影院」「淘宝达人」），文字 weekend.csv。
- 中药调剂实训 · 抓药（2026-12-19）：`Scripts/MiniGames/Dispensary/`，场景由 **Campus Rx → Mini Games → Build Dispensary Scene** 生成（新机器要先跑一次，再生成校园）。教学楼座位 `ClassroomSeat.courseGames`：中药学基础（tcm_basics）每节课都是抓药，其他课仍是课堂提问。玩法：处方笺上一个经典方（四君子汤 / 四物汤 / 二陈汤 / 玉屏风散 / 桑菊饮简化 / 银翘散简化，教学剂量，标注「教学模拟，非用药建议」），百子柜 20 个抽屉每节课打乱，方向键选、Enter 开；戥子：按住空格加药越来越快，Enter 倒进药纸，R 倒回；误差 ≤0.6 g 满分 2、≤1.5 g 得 1；开错抽屉扣时间。数据 `Data/MiniGames/Dispensary/DispensaryConfig.asset`（空时写默认，菜单 Reset Dispensary Formulas To Defaults），文字 dispensary.csv。
- 药学英语 · 词卡配对（2026-12-19）：`Scripts/MiniGames/Vocab/`，场景 **Campus Rx → Mini Games → Build Vocab Scene**（新机器先跑一次再生成校园）。药学英语（english）课每节都是这个：4×4 翻牌，8 对「英文术语 ↔ 中文意思」（英文界面下是英文释义），从 24 对词库随机抽；方向键选、Enter / 空格翻，配对成功留在桌上，每对 2 分，前 6 次翻错免费、之后每次扣 1 分，限时 75 秒。词库 `Data/MiniGames/Vocab/VocabConfig.asset`（空时写默认，Reset Vocab Pairs To Defaults），文字 vocab.csv。
- 有机化学 · 结构式识别（2026-12-19）：`Scripts/MiniGames/Organic/`，场景 **Build Organic Scene**。有机化学（organic_chem）课每节都是这个：画出键线式（UI 线段画键，双键两条线，杂原子红 / 蓝字），4 选 1 说名字，每题 12 秒，4 秒内答对 2 分、之后 1 分；答完显示官能团小知识。15 个分子（甲醇、乙醇、乙醛、乙酸、丙酮、乙酸乙酯、乙醚、乙胺、丙烯、苯、环己烷、苯酚、甲苯、苯胺、苯甲酸），坐标在 `Editor/MiniGames/OrganicSceneBuilder.cs`，数据 `Data/MiniGames/Organic/OrganicConfig.asset`，文字 organic.csv。
- 药理学 · 药物归类（2026-12-19）：`Scripts/MiniGames/DrugSort/`，场景 **Build Drug Sort Scene**。药理学（pharmacology）课每节都是这个（第 2 周起周五仍是周测，用课堂提问题库）：药卡从上往下落，下面 4 个药物类别筐（每节课从 6 类里随机抽 4 类、每类 3 张），1–4 直接放、← → 移动 + Enter / ↓ 放下，落到底掉进下方那筐；前半程放对 2 分、之后 1 分，放下后显示一句作用机制（标注教学模拟）。6 类 24 种常用药：抗菌 / 解热镇痛 / 降压 / 降糖 / 抗组胺 / 抑酸，数据 `Data/MiniGames/DrugSort/DrugSortConfig.asset`（空时写默认，Reset Drug Sort Cards To Defaults），文字 drugsort.csv。现在每门理论课都有自己的小游戏，课堂提问只剩周测在用。
- 校园人缘（2026-12-19）：`Scripts/Social/ReputationService`（Game Systems 上）按世界事件给 5 个圈子加减好感（0–100）：学霸圈（自习 / 上课 / 考试）、体育圈（夜跑 / 骑车）、文艺圈（社团演出 / 入社 / 看天鹅 / 风景点）、宿舍楼（和室友聊天 / 值日 / 帮忙；插队、晚归扣）、老师们（出勤 / 勤工助学 / 抓小偷；翘课 `class.skip`、代答到被抓 `rollcall.caught`、晚归扣）。规则（事件 → 圈子 → 加减 → 每天上限）在 `Data/Social/ReputationConfig.asset`（`Editor/Campus/ReputationSetup` 按事件 + 圈子追加），第一次到「友好」送钱 / 心情并发 `rep.friendly`（成就「受欢迎的人」）。友好福利：学霸圈 → 周测多 1 题提示；宿舍楼 → 代答到人情值减半；老师们 → 代答到被抓概率减半。手机新增第 7 个应用「人缘」。每个学生 NPC 属于一个圈子（住玩家宿舍楼的属于宿舍楼，其他轮流分学霸 / 体育 / 文艺，ReputationConfig.npcCircles），聊天气泡显示「名字（圈子）」，该圈子友好 / 冷淡时按 npcStandingLineChance 说对应台词（social.csv `rep.npc.<圈子>.<friendly|cold>.n`），友好时额外加心情；聊天发 `npc.chat.<圈子>`（每天 +1 上限 2）。存 SaveData.flags `rep.<id>=n` / `repfriend.<id>`，文字 social.csv。
- 期末考试 + 学期（2026-12-19）：`Scripts/Exams/FinalExamService`（Game Systems 上）+ `FinalExamDesk`（致远楼第一间教室的讲台 Lectern，`Editor/Campus/FinalExamSetup`）+ 小游戏 `Scripts/MiniGames/FinalExam/`（场景 **Build Final Exam Scene**，要在 Class Quiz / Drug Sort / Vocab / Dispensary 场景之后建，配置引用它们的数据出题）。每学期 semesterWeeks（4）周，最后一周周一 8:00 辅导员发考试通知，周六 9:00 考（提前 60 分钟开门、迟到 30 分钟不能进），考前一晚 22:00 阿杰在宿舍群问要不要小抄（手机回复「收下 / 不用了」）。卷子 20 题限时 5 分钟：题库 8 + 药物分类 4 + 英语词义 4 + 方剂组成 4；有小抄时按 C 偷看（最多 3 次，每次 30% 被抓 → 收卷按作弊、结果 tag "caught"）。缺考 → 下周补考一次，再缺按不及格。成绩单（辅导员消息）：卷面 60% + 本学期出勤 25% + 平时复习 15%（本学期图书馆自习次数，studyTarget 6 次满分），A/B/C/D/F + 绩点，按等级给学分 / 心情，A 有 ¥300 奖学金；然后进入下一学期。人缘规则 exam.final.<等级> / exam.cheat_caught / final.cheat_refused / final.missed，成就 final_a / semester_done / caught_cheating（隐藏）。设置 `Data/Exams/FinalExamConfig.asset`（日历 / 权重 / 奖励）和 `Data/MiniGames/FinalExam/FinalExamGameConfig.asset`（题数 / 限时 / 被抓概率），存 SaveData.flags `final.*`，文字 final.csv。
- 文艺汇演（2026-12-19）：`Scripts/Events/ArtGala`（Game Systems 上）+ `ArtGalaSeat`（台下观看点），`Editor/Campus/ArtGalaSetup`（在 ClubStageBuilder.Wire 之后跑）。每学期第 weekOfSemester（3）周周五 19:00–21:30 在社团舞台（学期起始周来自 FinalExamService.SemesterStartWeek），周一 12:00 班长在班级群通知。当晚舞台布置（金色「文艺汇演」横幅、两盏彩色追光、暖色泛光、两排观众）只在活动时段显示。社团成员在 ClubStage 上台 = 正式演出（不受开放时间 / 每日次数限制，每晚一次），按音游得分比例评一 / 二 / 三等奖 / 优秀参与奖（奖金 200 / 100 / 50 / 0）；台下 E 看演出 90 分钟心情 +8。世界事件 gala.perform / gala.first_prize / gala.watch（文艺圈人缘、成就「汇演之星」）。设置 `Data/Events/ArtGalaConfig.asset`，文字 gala.csv。
- 毕业（2026-12-19）：`Scripts/Exams/GraduationService` + `GraduationView`（滚动毕业名单）+ 答辩小游戏 `Scripts/MiniGames/Defense/`（场景 **Build Defense Scene**），`Editor/Campus/GraduationSetup`（在 ArtGalaSetup 之后跑）。第 semestersToGraduate（8）个学期是毕业学期：不再考期末，学期第一个周一 9:00 导师在「导师」聊天发论文题目（学科 × 对象 × 角度随机组合，回复「换一个」最多重抽 5 次）；之后图书馆自习 / 药剂、药理实验课各算一次写作进度（writingTarget 5）。原期末考试那天在同一个讲台答辩：5 个评委问题、每题 3 个回答（2 / 1 / 0 分）。论文分 = 答辩 60% + 写作进度 40% → 优秀 / 良好 / 中等 / 及格 / 不及格；不及格 7 天后重答辩。通过后第二天 10:00 毕业典礼（全屏滚动名单：你这四年上了几节课、学分、绩点、社团、人缘最好的圈子…，Enter 跳过），妈妈发消息，然后进入自由模式（不再有期末）。成就「毕业了」。设置 `Data/Exams/GraduationConfig.asset`，存 flags `grad.*`，文字 thesis.csv。
- 家里来信（2026-12-19）：`Scripts/Events/WeeklyLetter`（Game Systems 上，`Editor/Campus/WeeklyLetterSetup`）：手机新聊天「家人」（PhoneThreads.Family），每周日 20:30 妈妈写一段本周小结（上课 / 缺课 / 食堂 / 帮忙次数（`quest.completed`）/ 本周学分），缺课多 → 担心，学分涨得多 → 夸奖，否则日常叮嘱；钱少于 lowMoney 转生活费。时钟跳过了就在下次补发。设置 `Data/Events/WeeklyLetterConfig.asset`，计数存 SaveData.flags `letter.*`，世界事件 family.letter / family.pocket_money，文字 letter.csv（女生用 `#f` 变体称「闺女」）。
- 小游戏场景搭建共用 `Editor/MiniGames/MiniGameSceneKit.cs`（注意：NewScene 会卸载之前加载的资源，配置要在回调里重新 Load）。
- 用户决定（2026-12-18）：
  - 楼名全部用虚构名（风格类似「求知楼 / 文轩苑」）：明德苑 7 栋、知行苑 1 栋、弘毅苑 2 栋、致远楼、博济实验楼、本草馆、明镜湖。代码 / OsmCampusConfig 里的真实楼名只用于匹配 OSM 数据，玩家看不到；玩家可见文字只在 CSV 里改。
  - 英文校名 Nanfang Pharmaceutical University。
  - 美术方向：场景写实（低饱和自然色），尽量还原真实校园。人物暂时保留现在的 Q 版，以后再调整（看过的写实方案：Quaternius 免费包是低多边形不够写实；MakeHuman/MPFB2 + Blender 是真正写实且 CC0 可商用的路线；倾向写实默认、Q 版做成金币 / 任务解锁的画风）。
- 下一步（按顺序）：① 场景尽量还原真实校园（对照 `Reference/` 照片；已做地面 / 树 / 天空 / 水 / 石拱桥 / 图书馆 + 本草馆 + 湖对岸白色廊架（以 Reference/图书馆和镜湖.png 为准：主楼正面深灰墙 + 浅石框 + 金字，侧面浅石实墙 + 竖向窗槽 + 竖排馆名；廊架位置在 OsmCampusConfig 的 pergola* 段）；周围通用楼改成中灰色调，并加了深色勒脚、檐口、约一半的楼有楼层腰线（`OsmCampusBuilder.AddFacadeTrim`）；教学楼 5 层、屋顶女儿墙 + 楼梯间、灰色三档随机；宽桥 / 车行桥改平桥带桥墩（flatBridgeMinWidth）。校门、食堂已按照片做过）；② 游戏玩法内容（已做：实验课小游戏、社团舞台音乐/配音游戏、宿舍值日）；③ 声音（已做合成占位版：铃 / 鸟 / 虫 / 脚步 / UI、食堂环境声；还差换成真实录音）；④ ~~药剂实验小游戏~~（已完成）；⑤ ~~新手引导~~（已完成）+ Profiler 性能检查 + 给 2–3 个朋友试玩 20 分钟。
- 开发快捷键（编辑器内）：F1 切换中英文，F2 时间快进，F3 跳过 1 小时。
- 操作：WASD / 左摇杆移动，Shift 冲刺，空格跳，鼠标 / 右摇杆转视角，E 交互，Esc 释放鼠标。

## 换电脑 / 新机器上手

1. 安装 Unity Hub + **Unity 6000.7.1f1**（加 Windows Build Support 可选）；装 Git 和 Git LFS（`git lfs install`）。
2. `git clone <仓库地址> ~/UnityProjects/Campus-Rx`，用 Unity Hub 打开（首次导入较久）。
3. `Reference/` 不在 Git 里（仓库公开，照片有版权）：从旧电脑拷 `Campus-Rx-Reference.zip` 解压到项目根目录。
4. 在 Unity 里依次跑：**Campus Rx → Mini Games → Build Class Quiz Scene**（以及 Lab / Rhythm / Shelving / Dispensary / Vocab / Organic / Drug Sort / Final Exam / Defense / March 各个 Build ... Scene），再 **Campus Rx → Stage 1 → Build Campus From OSM**（会重新生成不进 Git 的 `Scenes/Campus_Meshes.asset`）。
5. 打开 `Scenes/Campus.unity` 点 Play。
6. Claude Code 自动化脚本在 `Tools/claude/`：`ucompile.sh`（编译并报错）、`ubridge.sh "<命令>"`（发 EditorBridge 命令并等结果）、`uq.sh`（多个 agent 共用编辑器时排队加锁）、`offline_compile.py`（Unity 不响应时用 Unity 自带的 Roslyn 离线类型检查两个程序集，结果 `OFFLINE COMPILE: OK/FAILED`）。EditorBridge 会把 `Temp/EditorBridge/state.txt` 写成 playing/idle；播放中存在 `Temp/EditorBridge/stop` 文件时自动退出播放模式（ubridge/ucompile 会自动用它）。路径都相对仓库，换机器直接能用。
7. 建议在 Unity Preferences → General → Script Changes While Playing 选「Recompile After Finished Playing」，避免播放时改脚本导致每帧报错刷爆日志。

## 给用户的汇总（Claude 自动工作期间，2026-12-19 起，回来先看这里）

已完成并推送（每项都跑过 Smoke Tests + 全流程 playtest）：
1. 宿舍门口的「木板」去掉了（是护墙板横穿门洞）；大厅地面透草地也修了。
2. 开局选男 / 女生；女生有 3 个新室友（大姐 / 阿洁 / 小林），宿舍楼和楼内 NPC 跟玩家同性。之后可以在衣柜换装。
3. 主线剧情「百草笺」5 章 + 探索收集（8 页手稿、10 种药用植物、6 个风景点），手机里有「收藏」应用。
4. 画面：ACES 色调、SSAO、更远的阴影、墙面抹灰 / 混凝土细节；修了一个大问题——阴影一直是死黑（环境光探针没更新 + 调色参数用错）。现在阴影里能看清东西。窗户 / 玻璃会反射天空；草地上成片长了小草丛和小野花，草和树叶会随风摆动（下雨风更大）。夜里路灯照亮地面，周围的楼有一部分窗户亮着暖色灯；白天地上有慢慢飘过的云影；下雨时路面会变湿反光，雨停后慢慢变干。
5. 新课堂小游戏「中药调剂实训 · 抓药」：中药学基础课上按处方从百子柜抓药、用戥子称克数。
6. 校园 NPC 从 16 个增加到 22 个，约 1/3 住在你的宿舍楼（以前只有 1 个），楼里进进出出都是同性同学（数值 `Data/NPC/NpcPopulation.asset` 的 npcCount / playerDormShare）。
7. 新课堂小游戏「药学英语 · 词卡配对」（英语课翻牌配对英文药学术语和中文意思）和「有机化学 · 结构式识别」（看键线式 4 选 1 说出化合物名字，答完讲官能团）。
8. 新支线 3 个：药学英语互助、周日露天电影、市集淘教材。周末活动：周六上午一食堂门口二手市集（淘旧笔记、多肉、漫画…），周日晚上操场露天电影；周五晚上班级群会预告。
9. 校园人缘（类似「派系声望」）：学霸圈 / 体育圈 / 文艺圈 / 宿舍楼 / 老师们，你做的事会让他们更喜欢或更冷淡你，友好后有小福利；手机里「人缘」应用查看。校园里的同学也分属这些圈子，聊天时会因为你的人缘说不同的话。

10. 夜景再加强：图书馆和本草馆的玻璃夜里亮暖光。新增「家里来信」：每周日晚上妈妈在手机「家人」聊天里说说你这周上了几节课、学分怎样，钱不够会转生活费。

11. 新课堂小游戏「药理学 · 药物归类」：药卡往下掉，按 1–4 放进抗菌药 / 降压药 / 降糖药…的筐，放对后讲一句作用机制。现在每门理论课都有自己的玩法。

12. 期末考试 + 学期成绩单（设计文档里的「期末周 Boss 战」）：每 4 周一个学期，周六在致远楼讲台考试，20 题限时 5 分钟、各门课都考；考前一晚室友会问你要不要小抄（偷看可能被抓）；缺考有一次补考。辅导员发成绩单（卷面 + 出勤 + 图书馆自习次数 → A–F、绩点、学分，A 有奖学金），然后进入下一学期。

13. 文艺汇演：每学期第 3 周周五晚上在社团舞台，入社的同学可以上台比赛拿奖（一等奖 ¥200），也可以在台下看。

14. 毕业：第 8 个学期写毕业论文（导师发随机题目，可以换），图书馆和实验课攒写作进度，最后在讲台答辩（5 个评委问题选回答），通过后看滚动的毕业名单（四年数据回顾），之后自由模式继续玩。

15. 校园外不再是空地：围墙外有树林带、远处一圈高层住宅小区（夜里窗户亮灯），天边有淡淡的远山和城市天际线；垂柳更密、颜色更自然。默认视距从 600 m 提到 1000 m。

16. 镜湖有真实的倒影了：岸边的楼、树会倒映在水面上（随波纹轻微晃动），早晚的阳光在水面上有一条光带。设置菜单新增「水面倒影」开关。

17. 新玩法「无人机航拍」：超市买无人机，室外按 G 起飞，从空中看整个校园，把 7 个地标（明镜湖、图书馆、田径场…）拍进手机收藏，集齐有成就。设置菜单的行太多时面板会自动变高，提示文字不再盖住设置菜单。

18. 军训周（设计文档里的「开学第一周」）：开局第一周每天傍晚 17:00 在田径场军训，新玩法「踢正步」节奏小游戏：跟着鼓点和教官口令按左右脚、敬礼，「立定」时不许动；周五是汇报表演，评「优秀学员」有奖金和成就，衣柜多一套军训迷彩服。没去会被教官点名。另外修了一个小问题：路过的同学站在任务标记上时，E 键会变成和他聊天，现在任务标记优先。

19. 期中周：每学期第 2 周。图书馆要抢座（早上 8:30 前去一定有位子，晚了常常满座），压力大心情会慢慢掉；周五的周测变成期中考试（8 题、学分翻倍）。宿舍自己书桌前晚上 22:00 以后可以「通宵复习」：一直学到早上 6:30，算两次自习，但很累，室友会抱怨台灯。

20. 樱花季：每个春季学期（第 2、4、6、8 学期）前两周樱花林开花，其他时间是绿叶。开花时花瓣会飘落，周末来很多拿相机的游客，林子里有 4 个拍照打卡点（樱花大道路牌、长椅、粉色打卡框、花瓣小径），拍齐进手机「收藏」并有成就；班长会在班级群通知花开了，最后一个周末室友会催你去拍。

21. 宣传片素材：13 段 1080p 游戏实录（`Recordings/clips/`：校门、樱花林行走 / 升空、撸猫、天鹅、图书馆、湖面倒影、教室、食堂、实验室、军训、本草馆、宿舍），以后可以随时重录、加镜头。（12-22 已重录「撸猫」和「教室」：之前撸猫那段玩家身上露出了蓝色占位胶囊，教室那段前景被同学的头挡住） 已合成宣传片（12-22 v3：101 秒，3D 走路镜头全部在引擎里重录成 1080p（上课导航、图书馆、第一食堂、采药、驿站、操场、实验楼远景），只保留两个小游戏界面用 Zoom 录屏；去掉了选角色镜头；结尾卡加「支持中英双语」） `Recordings/promo/CampusRx_promo.mp4`（13 个镜头、中英字幕、开头标题和结尾卡）；带游戏合成配乐的版本是 `Recordings/promo/CampusRx_promo_music.mp4`。
22. 按你试玩的反馈修了：时间变慢（1 游戏分钟 = 2.5 秒，走去上课约 25–35 游戏分钟；上课提醒提前 60 / 30 / 15 / 5 分钟）；湖边提醒只在贴近水边 0.4 m 才出现、桥上不提醒；脚步声减半；导航：M 大地图可选任意地点导航，目的地有粉色光柱，进教学楼后座位上有小光柱。
23. 四年相册：第一节课、第一次撸猫、喂天鹅、军训结业、樱花季、文艺汇演、期末、毕业……这些时刻会自动拍一张游戏画面存进手机新应用「相册」，↑↓ 翻看，每张写着第几学期第几周。

需要你回来决定 / 注意：
- 性能：加了外围环境、视距 1000 m 和水面倒影以后，编辑器里平均帧时间约 12.3 ms（之前约 10.4 ms），还在 60 帧以内。电脑卡的话可以在设置里关「水面倒影」或把视野距离调到「近」。
- 学期长度：现在一学期 4 个游戏周（约 4–6 小时实际游玩）。如果你觉得太短 / 太长，改 `Data/Exams/FinalExamConfig.asset` 的 semesterWeeks。
- 超市位置：在明德苑 7 栋（宿舍）附近、往操场方向的空地上，手机地图有「超市」标注；驿站在超市左边。
- 任务标记：支线是金色菱形，主线另有一个红色菱形（两个同时显示；同一地点时并排），都带微光，夜里也看得见。导航线仍跟支线 / 课程优先。
- 自动 playtest 偶尔会因为 Unity 窗口失去键盘焦点而大量失败（按键没被收到），重跑就过，不是游戏 bug。
- 修了一个会导致正式打包失败的问题：Roommate.cs 里 `#if UNITY_EDITOR` 包住了运行时方法。
- 写实人物：还没做，人物保持 Q 版。这台电脑没有装 Blender，写实人物需要 Blender + MakeHuman（MPFB2）建模、绑骨、做动画，再接到现在代码驱动的动作上，工作量大、没你确认效果容易白做，所以留到你回来一起试。
- 楼的细节（外立面、内部）按你说的等你回来再改。
- 樱花：以前樱花林一直是粉色，现在只有春季学期前两周开花（更真实），平时是绿叶。如果你更喜欢一直粉色，把 `Data/Events/CherrySeasonConfig.asset` 的 weeks 调大，或者跟我说改成常开。
- 2026-12-22：这台电脑内存吃紧（8 GB 内存，交换区用了 8 GB+，Unity 开了 3 天多），全流程 playtest 从约 12 分钟变成 1 小时以上、跑不完。新加的段落测试（樱花季 + 期中周）全部通过，全流程前半段 138 项也全部通过。你回来后重启一下 Unity / 电脑会快很多。
- 2026-12-22 加了相册和导航光柱后重新测了性能：编辑器里约 12.5 ms / 帧（之前 12.3），没有明显变化。全流程 playtest 538 项全部通过。
- 时间速度：如果觉得 2.5 秒一分钟还是太快 / 太慢，改 `Data/Core/TimeConfig.asset` 的 realSecondsPerGameMinute。
- 2026-12-24（你回来后提的新清单）：
  24. 开场动画 + 标题画面：新游戏先放一段约 50 秒的剪影动画「毕业第七年」（打工人挤地铁、加班到深夜、雨夜趴桌睡着，手机弹出「那年今日 · 大一开学第一天」，一片樱花瓣的光把画面变白），醒来回到大一开学第一天的宿舍，接选角色「大一的我，是什么样子？」。可以按住 Enter 跳过。游戏启动先进标题画面（继续 / 新游戏 / 设置 / 退出），有存档时新游戏会二次确认。
  25. Windows 一键打包脚本已写好（菜单 Campus Rx → Build → Windows 64-bit）。这台 Mac 需要先在 Unity Hub 给 6000.7.1f1 加装「Windows Build Support (Mono)」模块才能打包，我没有替你装。
  26. 新游戏的完整流程测通了（有存档时：确认 → 删档 → 重新加载 → 开场动画 → 选角色），醒来的位置改成宿舍里自己床边（以前在宿舍楼门外）；选角色等开场字幕淡出后才弹出，新手引导条在菜单打开时先隐藏。自动测试 `playtest 200 newgame` 会先备份你的存档，测完自动还原。
  27. 按键提示统一：所有界面的按键提示跟着你实际用的设备变——插上手柄一动摇杆 / 按键，提示就换成 Y / A / LB / 十字键；动鼠标键盘就换回来。设置菜单新增「按键设置」，可以改互动、跳、冲刺、手机、地图、导航线、自行车、无人机的键（冲突时自动互换，可一键恢复默认）。小游戏里的说明文字暂时还只写键盘键。
- 2026-12-30（你出门这天，我自己按清单做的）：
  28. 开局节奏：新加自动测试段 `playtest 900 firsthour`（新游戏 → 加速跑完第一天，把所有手机消息 / 提示 / 广播按时间写进 `Temp/EditorBridge/firsthour.txt`）。按结果改了：主线自动接受只弹一条「主线：××」；支线任务第一天要等上完第一节课（最晚中午）才来，两条支线之间至少隔 90 游戏分钟，上课 / 睡觉时不来（`QuestConfig` 的 sideOfferGapMinutes / firstDayHoldUntil）；军训通知 7:10 → 10:20；外卖跑腿第二天才开始，没接的单过期不再弹「被别人抢走了」，连续不理 2 单后每天最多 1 单（`DeliveryConfig` firstOrderDay / quietAfterIgnored）；新手引导第 3 步改成「走到室友身边按 E 打个招呼」；聊天里的 emoji（字体显示不出来）换成文字表情。
  29. 毕业论文题目生成器（`Scripts/Exams/ThesisTopic.cs`）：10 种句式 × 7 个词库（主题 27、对象 16、角度 10、研究方法 10、提取成分 8、用途 7、结论 8），例如《宿管阿姨的眼神真的「有效」吗？——一项基于中医五行学说的反思》《晾衣架上的被子作为期末减压药的可行性分析》。毕业名单多了「关键词」和「主要结论」（「研究期间作者体重增加 4 kg，提示……具有一定的增重作用」）。全部是本地拼句，不联网、不用 AI，Steam / 手机版都能用；新词只要往 thesis.csv 加一行（thesis.subject.N 等）。预览 30 个：`call CampusRx.Editor.Automation.ThesisPreview.Run` → `Temp/EditorBridge/thesis_preview.txt`。
  30. 校园驿站搬家：从超市旁边移到二食堂正北约 130 m（游戏内）的独立小亭子（蓝色招牌、货架、门口推车和地砖），位置参数 `OsmCampusConfig.parcelNearPlace / parcelNorthOffset`。截图 `call CampusRx.Editor.Automation.SceneShots.Parcel`。真实驿站的具体楼我查不到，如果位置不对告诉我在哪栋楼旁边。
  31. 校运会：每个秋季学期第 3 周周六在田径场。周一中午班长在班级群问报不报名（「报名百米」/「去看台加油」）；当天 9:00–11:30 到起跑线按 E 检录，新玩法「百米赛跑」：各就位 / 预备 / 跑，交替按 A / D（← → / 手柄 LB RB）冲刺，抢跑一次会被原谅、两次取消资格，体力低于 40 跑不快；8 条道，前三名有奖金和奖牌消息（¥100 / 60 / 30）。看台按 E 加油 1 小时心情 +6。终点拱门、彩旗、运动员和看台观众只在当天出现。成就「百米飞人」「站上领奖台」，体育圈人缘。设置 `Data/Events/SportsMeetConfig.asset`，文字 sports.csv，playtest 段 `sports`。
  32. 寒假 / 暑假回家：以前期末一结束马上进下一学期，现在中间有一段「回家」故事卡（全屏，红底金边「福」字斗方 / 暑假蓝绿底）。寒假 6 张：春运抢票（凌晨抢高铁 / 站票绿皮车 / 拼车）、到家、年夜饭七大姑八大姨问成绩（如实汇报——总评 A 时大舅发红包 / 「我学药的以后药我来配」/ 讲药理小知识）、大年初一拜年收红包（妈妈「先帮你存着」只给你一半）、高中同学聚会 / 在家睡觉 / 给邻居小孩辅导作业、正月十五返校；暑假 4 张：出发、暑期计划（社区药房实习赚钱 / 躺平 / 和室友旅游）、帮妈妈整理家里药箱、返校。每个选择影响钱 / 心情 / 体力，最后一页总结，然后回到宿舍床边（新学期前一天傍晚），室友在宿舍群发「新年快乐！我带了牛肉干」。卡片内容和数值在 `Data/Events/HomeBreakConfig.asset`，文字 homebreak.csv，playtest 段 `homebreak`。
  33. 社团招新 · 百团大战：每个秋季学期第 1 周周日 9:00–16:00 在二食堂门口，两排 8 个社团帐篷（音乐社、配音社、摄影协会、中医药文化社、青年志愿者协会、辩论队、动漫社、轮滑社），每个有社团颜色的横幅、易拉宝标语、招新的学长学姐和桌上的传单；前一晚班长在班级群预告。第一次按 E 听介绍拿传单（送颗糖），再按 E 加入。音乐社 / 配音社 = 社团舞台的社团；其他 6 个社团每周固定一天晚上有活动：18:00 社长在手机新聊天「社团」发邀请（每个社团 3 种活动轮换，比如摄影协会镜湖拍日落、中医药文化社蒙眼认药材、志愿者去养老院、辩论队辩「食堂该不该涨价」、动漫社放映会、轮滑社夜间刷街），回复「去」，19:00 有空时黑屏过 90 分钟、心情 +6，结束后弹一句活动趣事。逛遍 8 个摊位成就「百团大战」，参加 6 次活动「社团骨干」，寒假回家「回家过年」。各社团活动加不同圈子人缘。设置 `Data/Events/ClubRecruitConfig.asset`，文字 recruit.csv，playtest 段 `recruit`。另外修了校运会终点拱门的「终点 FINISH」字一直藏在拱门里看不见。
  34. 大三大四 · 考研 / 找工作：大三上学期第一个周一，辅导员问你「考研还是工作」（回复「再想想」每周再问，到大四还没选默认找工作）。考研：从选择起每次图书馆自习（通宵算 2 次）都计入复习进度；大三暑假改成「留校复习」卡；大四上期末周前的周日是考研初试（3 张卡：政治 / 英语 / 药学综合，深蓝底「研」字）；大四下第一周周二出成绩（满分 500：复习进度 + 选择 + 平时总评 + 一点运气）：≥380 本校上岸、≥345 调剂到外校、否则可以选「二战」或「参加春招」。找工作：大三暑假变成「药企实习」（¥800 + 实习经历）；大四上第 2 周周三下午秋招面试（3 张卡：自我介绍 / GMP 专业问题 / 薪资期望），两天后收到 offer：宁和制药研发助理 / 百草堂大药房执业药师储备 / 康和医药医药代表（按总评、面试、实习、学分）。毕业名单多一行「毕业去向」，妈妈会发消息。成就「上岸」「心仪的 offer」。公司名都是虚构的。设置 `Data/Exams/CareerPathConfig.asset`，文字 career.csv，playtest 段 `career`。
  35. 校园更绿：对照 Reference/教学楼.jpeg（真实校园楼之间全是树），以前树只长在路边和 OSM 林地里，宿舍区和大草坪光秃秃的。现在楼四周会种一圈树（离墙约 5–7 m），空旷草坪上稀疏地散种（避开球场 / 停车场 / 樱花林，离玩法楼门口 22 m 内不种，给二手市集、百团大战这些活动留空地）。树从 1047 棵变成 1326 棵，性能测试每帧约 7–8 ms，没有变慢。参数在 OsmCampusConfig「buildingTree* / lawnTree*」。
  36. 同学聊天更有话题：以前每种情况只有 3–4 句。现在聊天时约一半会说「此刻的话题」（`Scripts/NPC/Talk/NpcTopics`，79 句新台词）：下雨、期中周、期末周、校运会那周、樱花季、百团大战当天、周末 / 周一 / 周五、你钱快花光了（推荐勤工助学）、你生病了（劝你去校医院、开病假条）、大一新生话题、大三大四的考研和秋招，以及校园八卦（隐藏菜、黑天鹅生了小天鹅、图书馆后面的胖橘猫、外卖小偷、西瓜炒肉黑暗料理……）。新台词只要往 npc.csv 加 `npc.topic.<话题>.<序号>` 一行。另外博济实验楼门口的招牌以前写的是「药学实验楼」，统一成虚构名「博济实验楼」。
  37. 新音效（程序合成，同样不需要音频文件，`Scripts/Audio/EventSfx`）：百米赛跑「跑！」时的发令枪、冲线时观众欢呼、看台加油的欢呼声；寒假回家第一页的鞭炮声；故事卡（寒暑假 / 考研 / 面试）翻页的纸张声；加入社团、文艺汇演演出结束、毕业典礼结束时的掌声。音量跟设置菜单的主音量 / 音效走。以后有真实录音可以替换。
  38. 全流程自动测试重新跑了一遍（上次是 12-22）：531 项通过。中间修了测试本身的问题：新加的寒暑假卡片 / 考研面试卡片会等玩家按 Enter，自动测试跳学期时卡住，导致后面一串失败；支线任务现在有 90 分钟间隔，老测试以为跳时间后立刻就来；还有几处测试默认「最新一条消息」就是要检查的那条，但现在同一时刻会有别的消息（妈妈转账、电费、社团群）。全流程测试里会关掉这几项（它们各自有单独的测试段）。游戏本身没发现新 bug。
  39. 阳光长跑（很多大学都有的「乐跑」打卡）：每学期要跑满 12 公里，只有早上 6:00–8:00、傍晚 16:00–21:30 在室外按住冲刺跑才算（走路、骑车、在楼里都不算），每跑满 1 公里屏幕上提示一次。开学第一周周二班长在班级群发通知，第 3 周还没跑到一半会提醒。期末出成绩时一起结算：跑够了心情 +5、体育圈人缘 +，没跑够扣 1 学分、辅导员发消息。成就「阳光少年」。目标公里数、时段在 `Data/Events/SunRunConfig.asset`，文字 sunrun.csv，playtest 段 `sunrun`。
  40. 楼门口的路：以前实验楼、宿舍、校医院这些楼门口直接是草地，要踩草走到主路。现在生成校园时，每栋玩法楼门口先铺一段 6 m 的石板路（前面有别的楼就缩短），再接到最近的一条主路（不会穿过水、别的楼，也不会沿着墙绕回去）；草丛、树、路灯会自动避开这条路，行道树不会种到门前小路上。参数在 OsmCampusConfig「Door paths」段。新的检查截图：`call CampusRx.Editor.Automation.SceneShots.Places` → 每栋楼的鸟瞰 / 门口 / 正上方（`Temp/EditorBridge/place_<id>*.png`）。
  41. 宿舍楼更有生活气：以前宿舍区几十栋楼都是光秃秃的奶黄色墙面。现在（对照国内高校宿舍的样子）约 20% 的窗户下面挂着空调外机（带支架和风扇格栅），约 16% 的窗户（二楼以上）外面伸出晾衣杆，挂着 2–4 件颜色各异的衣服；一半以上的宿舍楼屋顶朝南摆一排太阳能热水器（真空管板 + 水箱 + 支架）。共 634 台空调、501 根晾衣杆、155 台热水器，全部用一个材质、按 60 m 分块合并成 16 个网格，几乎不影响性能。代码 `Editor/Campus/FacadeClutterBuilder.cs`（比例在文件顶部常量），截图 `call CampusRx.Editor.Automation.SceneShots.Clutter`。
  42. 共享单车：宿舍、食堂、教学楼、实验楼门口各停一排 5 辆黄色 / 蓝色共享单车（带后轮智能锁，宿舍门口在售货机外侧，其他楼在门的另一侧），一共 35 辆，有碰撞体。数量在 OsmCampusConfig.shareBikesPerDoor。加上第 40–41 条以后性能测试每帧约 7.6–7.9 ms，没有变化。
