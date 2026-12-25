# 采用混元 V3.6 多视图 2M + Blender WeightedNormal + 原生 FBX/URP 管线

早期使用单视图低模拓扑与自定义 `NRMX` 网格导出器，导致甲板贴图严重马赛克、硬边与法线切线丢失、舰首装甲出现三角面凹凸，且无人机模型被镜像。我们改为固定使用混元 V3.6 多视图 `2M` 高模与 `8K`/`4K` 去光贴图，在 Blender 保留 >36° 硬边与 `WeightedNormal` 并执行高模→低模法线烘焙，最终走原生 `.fbx` 导入 Unity 6 URP 并打包为 `ChunkBasedCompression` AssetBundle。

## Consequences

- 原始 `glb`、中间烘焙贴图与 `4K` 源贴图体量较大（单模型约 100~200 MB），通过 `.gitignore` 排除在 Git 仓库之外，仅入库轻量的元数据、Unity 编辑器脚本与构建出的 `aircraftcarrier_assets`（若超限需重新减面烘焙）。
- 无人机背板余弹进度条仅使用 `_EmissionMap` 自发光掩码，禁止挂载 `Point Light`，杜绝夜间散光糊满机身与甲板。
