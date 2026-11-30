# Unity 工程搭建清单

> 用于《漂泊之土》从零开始。按顺序做，10 分钟能搞完。
> 原则：**一次设置对，省后面无数次返工。**

---

## 1. 版本与模板

| 项 | 选择 | 理由 |
|---|---|---|
| **版本** | Unity 2022.3 LTS（本工程锁定 **2022.3.62f2c1**，中国版） | 稳定、长期维护。**不要 Tech Stream / Beta**；v0.1 期间不升版本 |
| **模板** | **2D (URP)** —— 有的版本叫 **Universal 2D** | 见下 |

### 为什么是 2D (URP)，不是 2D (Built-in/Core)

> 说明：本工程实际基于 **Unity 2022.3.62f2c1** 创建，自带 URP 14.0.12 + 2D Feature 2.0.1（含 2D Tilemap Extras）。以下清单以这个版本为准。

你的美术和玩法需要两样东西，而它们都在 URP 里：

1. **Light2D（2D 光照）** → 昼夜、篝火暖光圈、月光。**这是剪影风的命脉之一**
2. **Volume 后处理** → 胶片颗粒、暗角、调色、四季色彩曲线。**这是剪影风的另一条命脉**

用 Built-in 管线这两样都要额外折腾，URP 2D 模板开箱就有。

> ⚠️ 模板会带一个 Demo 场景和示例素材，**第一件事就是全删掉**，别让它污染工程。

---

## 2. 建好工程后立刻改的设置

### 必改（影响后期，越早越好）

- [ ] **Color Space → Linear**（Project Settings → Player）
- [ ] **Asset Serialization → Force Text**
- [ ] **Version Control → Visible Meta Files**
      → 后两条是为了 git 能正常合并，别的都能补，这个补起来很痛苦
- [ ] **安装 Input System**（新的，装完重启编辑器并选它）
- [ ] **Sorting Layers 建好**：`Background / Ground / Props / Characters / VFX / UI`
      → 2D 渲染顺序全靠这个，一开始就定好，别用 sorting order 数字乱调
- [ ] **删掉模板的 Sample 场景**

### ⚠️ 不要做

- [ ] **不要开 Pixel Perfect Camera**。你不是做像素画，开了会让镜头缩放和移动变死板。用普通正交相机

### 可选（加速迭代）

- [ ] Enter Play Mode Options → 关掉 Domain Reload（进播放瞬间完成）
- [ ] 分辨率固定 1920×1080，摄像机 Orthographic

---

## 3. 要装的包

| 包 | 用途 | 必要性 |
|---|---|---|
| **2D Tilemap Extras** | `RuleTile`：自动接边、自动选过渡 | ⭐ 必装，省一天的手工活 |
| **Input System** | 输入、以后的按键改绑 | ⭐ 必装 |
| **Cinemachine** | 镜头跟随、震屏（打击感） | 推荐 |
| TextMeshPro | 文字（一般自带） | 自带 |

**先别装的**：DOTS、ECS、Addressables、Behavior Designer、任何行为树/状态机插件、任何 UI 框架。**你不需要它们，装了只会增加编译时间和心智负担。**

---

## 4. 目录结构

```
Assets/
  _Project/              ← 自己的东西全放这里，跟商店资源分开
    Art/
      Sprites/
      Tiles/             ← 地皮 tile
      UI/
      VFX/
    Audio/
    Data/                ← ScriptableObject（资源、配方、群系、季节参数）
    Prefabs/
    Scenes/
    Scripts/
      Core/              ← 生成器、季节、存档
      Gameplay/          ← 玩家、采集、战斗、种植
      UI/
    Settings/            ← URP 配置、Volume 配置
  ThirdParty/            ← 买来的资源包
```

> 前缀 `_Project` 让它永远排在商店资源上面，一眼分得清。

---

## 5. 版本控制

- [ ] **git init**，加一份 Unity 的 `.gitignore`（github/gitignore 里有官方版）
- [ ] `.gitattributes` 里给 `*.unity`、`*.prefab`、`*.asset` 配 Unity 的 YAML 合并规则
- [ ] 美术大文件（psd、大图）考虑 Git LFS

> Force Text 不打开的话，`.unity` 场景文件会是二进制，**两个人合并一次就是灾难**。所以第 2 节那两条现在就做。

---

## 6. 第一步验证（别一上来就堆系统）

建个空场景，放一个白色方块，写 20 行代码让它能 WASD 动、镜头能跟上。

**能跑 = 环境没问题。** 然后才开始做生成器。

---

## 7. 建议的第一次提交内容

- 空工程 + 上面的设置
- 一个能移动的场景
- 一份 `.gitignore`
- 然后把 `D:\个人想法\` 里的设计文档也拷进工程根目录的 `DesignDocs/`（**设计文档跟着工程走，别放外面**）
