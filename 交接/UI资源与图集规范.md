# 巷口回收站 UI 资源与图集规范

局内物件采用离线 Alpha 遮罩。替换 GameElement 或 CommonIcon 的切图时，请同步检查[物件遮罩与性能验收](物件遮罩与性能验收.md)并提交生成的 ScrapMasks.bytes。

适用工程为 `TEngine/UnityProject`，版本为 Unity 2022.3.62f2，界面沿用 uGUI。旧接入文档里的切图路径以本页和[图片清单](图集治理验收/图片清单.csv)为准。

## 资源放置

- `Assets/AssetRaw/UI` 仅放界面预制体、动画等。禁止把切图放在预制体旁边。
- `Assets/AssetRaw/UIRaw/Atlas/<组名>` 放需要合图的 Sprite。先查现有图和预制体，再决定是否新增。相同素材只留一份，状态色用 Image 着色，文字走多语言，面板、描边和按钮优先九宫格。按实际显示尺寸导出，裁掉无效透明边，保留阴影和九宫格边界。
- `Assets/AssetRaw/UIRaw/Raw` 留给整纹理采样、独立大图和按需加载资源。主页 RawImage 读取 `Background/home-yard.jpg` 的整张纹理，特效材质使用 `Game/praise-glow.png`，105 张装饰按配置从 HomeDecor 加载。现有 Raw/UI 的广告、引导、旧结算和选关图片仍有预制体引用，保留原路径。
- `Assets/AssetArt/Atlas` 为工具生成的 SpriteAtlas V2 和配套 meta，随源图提交。效果图、废稿、验收截图放在 Unity 工程外。

## 图集分组与尺寸

按同屏使用和加载时机分组。多处使用的底板、货币、按钮和图标先查 Common，宝箱和包裹先查 CommonIcon。局内与主页共享同一张图时直接引用，避免再导出一份。只在局内复用的素材留在局内组。商店与主页共用导航和钱包，专属切图并入 Home。

| 分组 | 内容 | Sprite 数 | 实测单页 |
| --- | --- | ---: | ---: |
| Common | 通用控件、货币、进度条、弹窗和设置 | 45 | 1024×1024 |
| CommonIcon | 大小包裹和保险箱 | 4 | 512×512 |
| Home | 导航、任务、订单、商店和部分藏品 | 26 | 1024×1024 |
| Collection | 藏品插画 | 25 | 1024×1024 |
| Board | 局内地面、架子、容器与阴影 | 18 | 1024×1024 |
| Game | 局内道具、装饰与操作控件 | 27 | 1024×1024 |
| GameElement | 局内物件 | 22 | 1024×1024 |

共 164 张源图、167 个 Sprite。settings-icons 单图含 4 个 Sprite。图鉴首轮 29 张排成了 2048×1024。将 col-cat、col-scope、col-temple、col-ruby 放进 Home 的剩余空间后，两组都为 1024×1024，少占 1,048,576 个纹理像素。

1. 优先让每页落在能容纳素材的最小尺寸。方图从 512 升到 1024，像素数会变为 4 倍。单张切图不用补齐成 2 的幂。不要为了填满页面合并不相关的常驻和低频资源。
2. 当前目标单页上限为 1024，间距 4，关闭旋转、紧密打包和 Mipmap。局内物件保留 Sprite 原始网格和轴心，避免改变碰撞判定。
3. 在 Unity 的 Tools → 图集工具 → 立即重新生成变动的图集数据，查看目标平台 Pack Preview 的实际尺寸和页数。若升档或新增一页，先排查透明边、重复图、大底图与可九宫格部件，再按使用场景调组。设置上限后仍需检查实测值。
4. 同屏共用纹理有助于合批。检查材质、遮罩、Canvas 和绘制顺序，在目标设备用 Frame Debugger 和 Profiler 复核实际批次。

## 引用、导出与删除

- 迁移图片时连同 meta 一起移动，保持 GUID、子 Sprite ID、名称和九宫格参数。V2 重建保留已有图集 GUID。
- YooAsset 的 UI 目录只收预制体。Atlas 按目录打包，地址为 `组名_文件名`，不含扩展名。Raw 使用文件名。移动动态资源时同步修改加载地址，保留 Sprite 名称供阴影和物件逻辑使用。
- 局内 26 项地址在 `TEngine/Configs/GameConfig/Datas/ScrapElement.json`，例如 `GameElement_apple` 和 `CommonIcon_safe-small`。修改后通过 Luban 导出 `Assets/AssetRaw/Configs/bytes/scrap_tbscrapelement.bytes`。配表、资源和清单需同步发布。
- 删除前检查预制体、场景、动画、材质、代码、配置、导出表和动态拼接地址。隐藏节点也要看用途。确认替代或停用后一起删除源图和 meta，重新生成图集并回归相关界面。历史构建清单不单独作为在用依据。
- 本次移除 33 张旧图及两个失去配表用途的隐藏图库节点。变更明细见[图片清单](图集治理验收/图片清单.csv)，实测结果见[验收记录](图集治理验收/验收记录.md)。
