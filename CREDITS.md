# Credits / 第三方数据

- 校园地图数据（建筑轮廓、道路、水系）：© OpenStreetMap contributors，按 ODbL 1.0 授权。
  https://www.openstreetmap.org/copyright —— 游戏内的制作人员名单里必须保留「地图数据 © OpenStreetMap contributors」。
  源文件：`Reference/cpu_campus.osm`（不进 Git）→ `Tools/osm_to_campus_json.py` → `Assets/_Project/Data/Campus/CampusOsm.json`。
- 「药学院实验楼」不在 OSM 里，按 `Reference/完整地图.jpg` 估计位置（误差约 15 m）。

## 贴图

- 地面 / 树皮 / 树叶照片贴图来自 [ambientCG](https://ambientcg.com)，CC0 1.0（公共领域，可商用，不要求署名）：
  Grass004（草地）、Ground037（湖底）、Bricks066（驳岸条石）、Granite005A（石拱桥、驳岸压顶）、PavingStones128（人行道铺地）、Asphalt031（车行道、停车场、跑道）、Bark007（树皮）、LeafSet024（阔叶树冠，由 `Editor/Campus/TreeKit.cs` 拼成树叶簇贴图）。
  樱花、垂柳、雪松的叶簇贴图由 TreeKit 用代码绘制。
- 墙面细节层（`Art/Textures/Walls/`，ambientCG CC0 1.0）：Plaster001（抹灰墙面）、Concrete034（混凝土 / 石材 / 屋顶），已转成灰度高通的 URP 细节贴图。
