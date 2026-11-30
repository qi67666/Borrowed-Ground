# Unity 工业级项目开发规范

> 本文件指导 Codex 生成符合项目标准的代码。遵循这些规范可以确保代码的扩展性、可读性和可维护性。

---

## 🏗️ 一、架构与设计原则

### 核心原则
- **SOLID 原则**：所有代码必须遵循 SOLID 五大原则
- **组合优于继承**：优先使用组件组合而非深度继承链
- **依赖倒置**：高层模块不依赖低层模块，都依赖抽象接口
- **单一职责**：每个类/方法只做一件事，且做好这件事

### 设计模式偏好
- 事件通信：使用 **UnityEvents** 或自定义 **EventChannel** ScriptableObject
- 状态管理：使用**状态模式**或**有限状态机**（FSM）
- 对象池：频繁创建销毁的对象必须使用对象池模式

---

## 📁 二、项目结构与命名规范

### 目录结构
Assets/
├── _Game/ # 主项目根目录（下划线确保置顶）
│ ├── Scripts/
│ │ ├── Core/ # 核心系统（管理器、单例基类等）
│ │ ├── Framework/ # 框架层（可复用的通用组件）
│ │ ├── Gameplay/ # 游戏玩法逻辑
│ │ │ ├── Player/
│ │ │ ├── Enemy/
│ │ │ └── Items/
│ │ ├── UI/ # UI 逻辑（按 View/Controller 分离）
│ │ ├── Data/ # ScriptableObject 数据定义
│ │ └── Utils/ # 纯工具类（无 Unity 依赖）
│ ├── Prefabs/ # 预制体（按功能分子目录）
│ ├── Scenes/ # 场景文件
│ ├── ScriptableObjects/ # SO 实例（配置数据）
│ └── Art/ # 美术资源
├── Plugins/ # 第三方插件（禁止修改）
└── Packages/ # Unity 官方包（禁止修改）

text

### 命名规范
| 类型 | 规范 | 示例 |
|:---|:---|:---|
| 类/结构体 | PascalCase | `PlayerController`, `HealthSystem` |
| 接口 | `I` 前缀 + PascalCase | `IDamageable`, `IPoolable` |
| 枚举 | PascalCase（不加 `E` 前缀） | `State`, `WeaponType` |
| 方法 | PascalCase | `TakeDamage()`, `GetHealth()` |
| 私有字段 | `_camelCase`（下划线前缀） | `_health`, `_moveSpeed` |
| 公有字段/属性 | PascalCase | `MaxHealth`, `IsDead` |
| SerializeField | `_camelCase` + `[SerializeField]` | `[SerializeField] private float _speed` |
| 常量 | UPPER_SNAKE_CASE | `MAX_PLAYER_COUNT`, `DEFAULT_LAYER` |
| 局部变量 | camelCase | `currentHealth`, `targetPosition` |

---

## ✍️ 三、代码风格与格式

### 文件结构模板
```csharp
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;  // 按需添加

namespace MyGame.Core  // 必须使用命名空间，避免冲突
{
    /// <summary>
    /// 类的简短描述
    /// </summary>
    public class ClassName : MonoBehaviour
    {
        // 1. 常量
        private const float DEFAULT_VALUE = 10f; // 默认数值
        
        // 2. 静态事件/字段
        public static event Action OnGameStarted; // 游戏开始事件
        
        // 3. SerializeField 私有字段（Inspector 可编辑）
        [SerializeField] private float _moveSpeed = 5f; // 移动速度
        [SerializeField] private GameObject _targetPrefab; // 目标预制体
        
        // 4. 公有字段（尽量避免，使用属性代替）
        public float Health { get; private set; }
        
        // 5. 私有字段
        private Rigidbody _rigidbody; // 刚体组件
        private bool _isInitialized; // 是否已初始化
        
        // 6. Unity 生命周期（按执行顺序排列）
        #region Unity Lifecycle
        
        private void Awake() { }
        private void OnEnable() { }
        private void Start() { }
        private void Update() { }
        private void FixedUpdate() { }
        private void OnDisable() { }
        private void OnDestroy() { }
        
        #endregion
        
        // 7. 公共方法
        public void Initialize() { }
        
        // 8. 私有方法
        private void Move() { }
    }
}
代码格式规则
缩进：使用 4 个空格，不使用 Tab

大括号：Allman 风格（大括号独占一行）

空行：逻辑块之间用 1 个空行分隔

行宽：每行不超过 100 个字符

注释：公共方法必须使用 XML 注释 ///；复杂逻辑必须加行内注释

字段注释：所有字段声明后必须紧跟 `//` 行尾注释，说明字段用途，例如 `private int _score; // 当前分数`


禁止的代码模式
❌ 使用 Find()、FindObjectOfType()、GameObject.Find()（性能差且不安全）

❌ 在 Update() 中使用 GetComponent<>()（应在 Awake/Start 中缓存）

❌ 魔法数字/字符串（必须定义为常量）

❌ 超过 2 层的嵌套条件判断（应提取为方法）

❌ 单个方法超过 50 行（应拆分为多个小方法）

🎮 四、Unity 特定规范
性能优化规则
缓存引用：所有组件引用必须在 Awake() 中缓存

对象池：频繁创建/销毁的对象（子弹、特效）必须使用对象池

Update 优化：如果不需要每帧更新，使用协程或 InvokeRepeating

GC 避免：避免在 Update 中分配新数组/字符串，使用 StringBuilder

资源加载规范

- 运行期资源必须进入与业务所有者生命周期绑定的资源域，由 `ResourceScope` 统一持有和释放。
- UI 面板必须使用 `UIBase.LoadManagedAssetAsync<T>()`、`InstantiateManagedAsync()` 或
  `PanelResourceContext`，禁止直接调用全局 `ResourceManager.I` 加载资源。
- 非 UI 业务对象必须显式接收 `IResourceContext`，或由明确的生命周期所有者创建并释放
  `ResourceScope`；下层对象不得获得资源域释放权限。
- 业务代码禁止直接调用 `Resources.Load*`、`Addressables.LoadAssetAsync*`、
  `ResourceManager.LoadAssetAsync*` 或同步资源加载接口。
- `Addressables` 仅允许在 `ResourceManager` 内部封装使用；`AssetDatabase` 仅限 Editor 代码。
- 动态加载结果必须校验失败状态；异步回调必须确认目标对象生命周期有效，并防止旧请求结果
  覆盖较新的 UI 数据。

Prefab 规范
所有动态实例化的物体必须是 Prefab 引用

Prefab 变体（Nested Prefab）优先于独立 Prefab

Prefab 根节点命名与文件名一致

场景规范
场景中不应存放临时测试物体

管理器类（Manager）使用单例模式，放在启动场景，尽量少使用MonoBehaviour


场景切换使用 SceneManager.LoadSceneAsync，配合加载界面

🔌 五、可扩展性设计指南
数据驱动
数据与逻辑分离：配置数据只存数据，不承载行为

配置数据的载体沿用项目现有配置表体系，不强制指定具体实现方案

事件驱动架构
csharp
// 推荐：使用 EventChannel SO 进行解耦
[CreateAssetMenu(menuName = "Events/IntEventChannel")]
public class IntEventChannel : ScriptableObject
{
    public UnityAction<int> OnEventRaised;
    public void RaiseEvent(int value) => OnEventRaised?.Invoke(value);
}
依赖注入思想
通过 [SerializeField] 在 Inspector 中拖拽引用（纯手工 DI）

使用 FindObjectOfType 的唯一例外是单例管理器

🧪 六、错误处理与调试
Inspector 绑定引用
- `[SerializeField]` 标记且在预制体/场景契约中要求绑定的组件引用，运行期默认可信。
- 不得在每个业务方法中重复对这类必填引用做 `null` 判空并静默返回。
- 必填引用只在 `Awake()`、`OnValidate()` 或显式 `Initialize()` 中集中校验；缺失时输出中文 `Debug.LogError`。
- 仅以下情况保留运行期判空：可选引用、异步回调可能跨越对象生命周期、外部输入或动态加载结果。

断言与验证
csharp
// 在关键逻辑前添加参数验证
if (_target == null)
{
    Debug.LogError($"[{name}] Target is null in {nameof(Attack)}");
    return;
}
日志规范
级别	使用场景
Debug.Log	开发期调试信息（发布版本应移除）
Debug.LogWarning	非致命异常（配置缺失等）
Debug.LogError	错误导致功能不可用
Debug的输出内容用中文
🚫 七、安全约束（不可违反）
绝对禁止修改以下目录：

Assets/Plugins/

Packages/

Library/（Unity 生成文件）

删除文件前必须确认：

任何删除操作都必须先在聊天中询问我

破坏性操作警告：

修改场景文件（.unity）前必须告知

修改 Project Settings 前必须告知

📝 八、代码审查自检清单
在提交代码前，确认以下问题：

是否遵循了命名规范？

是否添加了必要的 XML 注释？

是否避免了在 Update 中使用 GetComponent？

是否使用了对象池（对于高频对象）？

是否遵循了单一职责原则？

是否有魔法数字需要提取为常量？

是否添加了错误处理和参数验证？

是否通过绑定业务生命周期的资源域加载资源，并在生命周期结束时统一释放？

版本：1.3
最后更新：2026-09-20
适用范围：当前 Unity 项目的所有 C# 脚本

补充规范：Debug 日志输出内容必须使用中文（包括日志正文），不得使用英文作为主要输出语言。
