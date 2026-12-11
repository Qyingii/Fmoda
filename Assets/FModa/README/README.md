# FModa 使用说明

## 基础思想

- 模块解耦
- 顺序可控
- 数据逻辑分离
- 跨层粘合复用

## 架构流程图
直线：主要环节
虚线：可选环节

```mermaid
flowchart TD
    G[GF 总调度层] -->|启动| F[Flow 最顶层]
    F -->|直接管理单个模块| M[Module 第二层]
    F -.->|调用粘合步骤| X[Bond 粘合层]
    X -.->|组合调用| M
    X -.->|组合调用| R[Render / UI 第三层]
    R -->|自身显示与输入转发| M
    R -.->|可复用的跨模块 / 跨层组合| X
    M --> D[DataCenter 第一层]
    D --> A[Data 第一层]
```

- **层级定位**：GF 是总调度层；Flow 是最顶层，只有 GF 持有；Bond 是粘合层；Render / UI 是第三层；Module 是第二层；DataCenter / Data 是第一层（最底层）。
- **GF 与 Flow**：GF 启动第一个流程，全局有且只有一个 `CurrentFlow`；除 GF 的 `FlowManager` 外，任何层都不能持有 Flow。
- **Flow 与 Bond**：Flow 只做顺序编排、事件绑定、调用模块/Bond 和流程切换，不实现业务逻辑或组合逻辑；可以直接管理单个模块；多模块协作以及模块与 Render / UI 的组合交互由 Bond 实现。
- **Bond 与其他层**：Bond 处理模块间及模块与 Render / UI 间的可复用交互，可以持有模块和其他 Bond；除缓存外保持无状态，缓存字段访问不到时重新获取。Bond 按「相关模块名前两个字母 + Bond」命名。
- **Module 与 DataCenter**：Module 位于第二层，不持有任何其他模块；只管理自己的数据中心，除缓存数据中心外保持无状态。DataCenter / Data 位于第一层，只允许模块访问；数据中心不持有其他数据中心，但数据可以持有其他数据的 id。
- **Render / UI**：位于第三层，可以持有多个模块和 Bond；自身输入和显示可以调用模块，涉及其他模块或其他视图的组合动作交给 Bond；不定义业务事件，也不写跨模块条件分支。
- **PM**：只放与模块无关的纯静态工具方法，不是公共业务代码的收纳处。

上层可以依赖下层，下层不能反向依赖上层。模块需要通知外部时使用事件；任何层都不能把流程切换实现塞进 Module、Bond、Render 或 UI，**切换流程的实现代码只能写在 Flow 中**。

---

## 全局（Global）

全局部分包括 GF、GameConfig、GameEnum、PM；动态数据中心统一由 `DataManager` 注册。

### GF（GameFramework）

GF 是总调度层，负责：

- 模块注册、获取、移除和生命周期派发；
- Bond 创建、获取与按类型复用；
- 启动第一个 Flow，并提供逻辑帧、对象池、UI 和场景对象管理入口。

常用参数：

- `tick`：模块逻辑帧间隔，默认 0.1 秒。
- `startFlowName`：启动游戏时自动启动的第一个流程。
- `testMode`：是否启用模拟数据初始化。
- `debugMode`：是否输出 GF 日志。

GF 需要挂在 `GameManager` 上，并与 `GameObjectManager`、`UIManager` 放在同一个 GameObject。

![GF 配置](image-4.png)

日志使用 `GF.Log / GF.LogWarning / GF.LogError`，不要直接 `Debug.Log`。

### GameConfig

- **所有静态数据的唯一位置**：`Assets/FModa/Architecture/Global/GameConfig.cs`。
- 实例位于 `Assets/Resources/GameConfig.asset`，运行时通过 `GF.config.xxx` 读取。
- 每个字段必须用注释或 `[Tooltip]` 写明用途、使用者和取值含义。
- 不要另建配置类、常量类或 `public static` 数据类。

### GameEnum

- **所有公用枚举的唯一位置**：`Assets/FModa/Architecture/Global/GameEnum.cs`，命名空间 `FModa.Enum`。
- 不要在各模块 Data 中重复定义同语义枚举，再编写转换适配器。

### PM

- **纯静态工具方法的唯一位置**：`Assets/FModa/Architecture/Global/PM.cs`，统一使用 `PM.xxx(...)`。
- 只允许与模块无关的计算、格式化、无状态算法等纯工具方法。
- 不得访问或依赖 Module、DataCenter、Bond、Flow、Render、UI。
- 卡牌变单位、单位变卡牌、生成实体、刷新 UI 等公共业务代码不属于 PM，应放 Bond。
- 不要再新建 `Utils / Helper / Common / Extensions` 等静态工具类。

---

## 粘合剂（Bond）

### 职责

Bond 用来解决「这段组合逻辑很多流程都需要，但放 Flow 会臃肿、放 PM 又会依赖模块」的问题。

适合放入 Bond 的内容：

- 多个模块之间的数据交换和业务动作组合；
- 卡牌变单位、单位变卡牌等跨模块转换；
- 生成 Render、向模块注册数据、把 id 注入 Render、刷新相关 UI；
- 需要多个流程复用的模块初始化或清理步骤；
- 对外转发一个流程结束请求事件。

Bond 不负责：

- 决定整个 Flow 的步骤顺序；
- 实现 `GF.flow.SwitchFlow` 等流程切换；
- 持有 Flow 引用或可变业务状态字段；
- 替代 Module 内部单一领域的业务规则；
- 存放与模块无关的数学或格式化工具，后者放 PM。

### 命名

Bond 命名为「相关模块名前两个字母 + Bond」：

- 模块 A、B 的组合叫 `ABBond`，其代码只能与 A、B 相关。
- 需要同时与 A、B、C 相关时新建 `ABCBond`；`ABCBond` 可以持有 `ABBond` 并复用其代码。
- 命名冲突时可自行调整命名，不强制固定后缀，但要能从名字看出负责哪些模块。

### 获取与复用

```csharp
var unitBond = GF.GetBond<UnitBond>();
```

- `GF.GetBond<T>()`：不存在时自动创建，同一具体类型重复获取会复用实例。
- `GF.CreateBond<T>()`：显式创建；已存在时返回已有实例并输出警告。
- Bond 在 GF 的应用生命周期内常驻，不随 Flow 销毁；按类型固定复用一个实例不等于内存泄漏。
- Bond 实现 `FModa.Bond.IBond`，具体类型按业务领域放在游戏侧 `Bond/` 目录。
- Bond 除缓存模块和其他 Bond 外保持无状态，应提供无参构造；不持有可变业务状态字段，不缓存 Flow、UI、Render 或 GameObject。
- 可以缓存模块和其他 Bond，但缓存字段访问不到时必须重新获取，避免持有已被移除的模块或已关闭的视图。公开事件的订阅者必须成对退订。
- Bond 向外暴露方法和事件，供 Flow、Render / UI 或其他 Bond 调用。

### 示例

`Assets/Example/Scripts/Bond/Unit/UnitBond.cs` 的 `SpawnUnit(...)` 将以下动作封装为一个可复用步骤：

1. 通过 `GF.Spawn` 生成单位 Render；
2. 调用 `UnitManager.Register` 注册数据；
3. 调用 `Units.BindUnit(id)` 注入 id；
4. 取得 `UnitHpPanel` 并触发刷新。

Flow 只调用 `unitBond.SpawnUnit(...)`，不自己实现这些细节。

`SwitchFlowBond` 只提供 `OnFlowEnd` 事件和 `FlowEnd()` 触发方法。真正的 `GF.flow.SwitchFlow<EndFlow>(this)` 仍必须在 Flow 中实现。

---

## 模块（Module）

模块内部高内聚，使用独立命名空间，通过接口暴露业务能力。模块位于**第二层**，不持有任何其他模块；只管理自己的数据中心，除缓存数据中心外保持无状态，不持有可变业务状态字段。模块应能整体移动到另一个项目，而不引用其他业务模块或 `Assets/Example`。

标准结构：

```text
Modules/Network/
├── Data/NetData.cs
├── Interface/INetwork.cs
├── NetworkManager.cs
├── TCPClient.cs / TCPServer.cs
└── Doc/README.md
```

模块管理器是实现业务接口和 `IModule` 的普通 C# 类，不得继承 `MonoBehaviour`，也不得挂载到场景。只有模块可以访问数据中心。

参考：`Assets/Example/Scripts/Modules/Unit/UnitManager.cs`。

### 生命周期规则

- `IModule` 生命周期方法必须写成 `public`。
- 销毁钩子是 **`OnRemove()`**，不是 `OnDestroy()`。
- 订阅数据中心事件放在 `OnAwake`，不要放在 Unity 的 `Awake()`。
- 使用命名方法订阅，并在 `OnRemove()` 成对退订。
- 模块没有 Unity 生命周期消息；不要在模块中依赖 `Awake / Start / Update / OnDestroy`。
- 模块不持有任何其他模块（具体实现或接口），跨模块协作交给 Bond。
- 模块位于第二层，除缓存自己的数据中心外保持无状态，不持有可变业务状态字段；可以缓存数据中心，但缓存字段访问不到时必须重新获取。
- 只涉及一个模块时，Flow 可以直接调用模块的 `Init()`；初始化同时组合多个模块或 Render / UI 时，由 Bond 调用。

### 启动与清理

模块由 Flow、Bond 或 Render / UI 通过 `GF.GetModule<ConcreteManager>()` 获取，不存在时自动创建；需要显式创建时使用 `GF.CreateModule<T>()`，已有普通 C# 实例可通过 `GF.RegisterModule(instance)` 注册。GF 不再扫描场景或自动注册模块组件。

单模块的准备和清理由 Flow、Bond 等实际使用者直接处理；涉及多个模块或模块与 Render / UI 的组合准备和清理时，应封装在 Bond 的 `Prepare / Cleanup` 等步骤中。模块按用途明确分为两种生命周期：

- **全局模块**：承载跨流程状态或长期服务，例如多语言、输入、随机数和网络连接。随 GF 常驻，普通 Flow 不得单方面移除。
- **流程级模块**：只服务于明确的流程或场景，由拥有者成对创建和移除；`OnRemove()` 负责清理事件、数据和外部资源。`UnitManager` 是当前的流程级示例。
- 多个 Flow 共享且没有明确拥有者时，应明确提升为全局模块，或引入作用域式 `Acquire / Release`；不要让任意 Flow 单方面移除，也不要按“最近没有调用”自动销毁。
- GF 每种类型只保留一个实例，常驻注册表有固定上限，不等于内存泄漏。真正需要清理的是持续增长的数据、未退订事件、失效视图引用和外部资源。
- 常驻模块仍会收到 `OnUpdate / OnLateUpdate`；空闲轮询有明显 CPU 开销时，应增加启用状态或调整模块作用域。

---

## 流程（Flow）

### 固定契约

流程实现 `IFlow`：

```csharp
public void Enter(IFlow lastFlow, List<object> list = null);
public void Update();
public void Exit();
```

- `lastFlow`：上一流程，首次启动为 `null`。
- `list`：上一流程传递的数据，可以为 `null`。
- 三个方法都没有默认实现，必须全部写出；没有逻辑帧步骤时 `Update()` 留空。

GF 根据 `startFlowName` 启动第一个流程，也可以在代码中使用：

```csharp
GF.flow.StartFlow<ExampleFlow>();
```

### Flow 能做什么

- 作为最顶层，只被 GF 的 `FlowManager` 持有；
- 绑定流程相关事件，按顺序编排步骤并调用模块 / Bond；
- 直接创建、获取、初始化、调用和移除单个模块；
- 在 `Enter / Update / Exit` 中按顺序执行单模块操作并调用 Bond；
- 订阅 Module 或 Bond 的流程相关事件，并在 `Exit()` 退订；
- 在自定义切换处理方法中调用 `GF.flow.SwitchFlow` 或 `SwitchSceneAndFlow`进行场景切换，自带过渡动画效果（动画脚本位于`Assets\FModa\Architecture\Flows\SceneTransition.cs`）；
- 使用 `lastFlow` 和 `list` 决定后续步骤。

### Flow 不能做什么

- 不能被其他层持有；除 GF 的 `FlowManager` 外，任何层都不得保存 Flow 引用；
- 不实现业务逻辑或组合逻辑，只做顺序编排、事件绑定和流程切换；
- 不在 Flow 中协调多个模块，或将模块操作与 Render / UI 组合；
- 不直接操作 Render、UI 或 `GF.sgo`；
- 不实现卡牌与单位转换、实体生成并联动视图、跨模块数据交换、UI 刷新等粘合逻辑；
- 不添加与流程切换无关的自定义帮助方法。

```csharp
public class TestFlow : IFlow
{
    private TestManager testManager;

    public void Enter(IFlow lastFlow, List<object> list = null)
    {
        testManager = GF.GetModule<TestManager>();
        testManager.OnFinished += HandleFinished;
    }

    public void Update() { }

    public void Exit()
    {
        testManager.OnFinished -= HandleFinished;
        GF.RemoveModule<TestManager>();
        testManager = null;
    }

    // 唯一允许的自定义方法：流程切换
    private void HandleFinished()
    {
        GF.flow.SwitchFlow<NextFlow>(this);
    }
}
```

---

## 数据（Data）

### 数据结构

- 数据位于第一层（最底层），继承 `IData` 并实现 `Clone()`，只描述状态。
- 不放 MonoBehaviour、业务判断、模块调用或事件转发；不持有其他数据中心。
- 需要跨数据引用时只保存其他数据的 id，不直接持有另一个数据中心。
- 参考 `Assets/Example/Scripts/Modules/Unit/Data/UnitData.cs`。

### 数据中心

- 继承 `DataCenter<T>`，用于保存和管理指定类型的数据。
- 位于第一层（最底层），只允许模块访问；Render / UI / Bond / Flow 都不得直接访问。
- 不持有其他数据中心，但可以保存其他数据的 id；导入时在 `RemapImportedReferences` 中修复引用。
- 基类提供增删改查、合成 id、`HasId` 等能力，子类只补语义方法。
- 当前基类没有 `OnDataAdded / OnDataRemoved / OnCleared` 事件；需要通知时在具体数据中心或模块中显式定义。
- 查询优先使用 `TryGetData`；展示合成 id 的本地序号时使用 `ToLocalId(id)`。

### 数据管理器

所有数据中心都在 `Assets/FModa/Architecture/Data/DataManager.cs` 注册。模块通过 `DataManager.X` 属性访问自己的数据中心；可以缓存该引用，但缓存字段访问不到时必须重新获取，因为 `PreWarm()` 和存档导入都会替换实例；不要缓存 `DataManager` 本身。

Render / UI 不得直接访问 `DataManager`；Bond / Flow 也不直接读写数据中心，而是通过模块完成数据和视图的组合。数据中心只允许模块访问。

### 数据中心存档

`DataManager.ExportToFile(path, options)` 使用 JSON 保存当前已注册的数据中心；`ImportFromFile(path, options)` 按 `centerType` 匹配当前已注册类型并恢复数据。导出可通过当前运行时的 `CenterCodes` 和条目合成 id 精确过滤：

```csharp
int unitCenterCode = DataManager.Unit.CenterCode;
var result = DataManager.ExportToFile(path, new DataExportOptions
{
    CenterCodes = new[] { unitCenterCode },
    ItemIdsByCenter = new Dictionary<int, IReadOnlyCollection<long>>
    {
        [unitCenterCode] = new[] { unitId },
    },
});
```

- 数据中心通过 `DataManager.Get<T>()` 或对应的强类型属性按需自动注册，不再维护 `DataCenterCodes` 和 `CreateRegistry()`。
- CenterCode 由注册顺序分配，只用于当前运行时的 id 隔离；不能作为跨进程或跨版本的稳定类型标识。
- v3 存档为每条数据保存导出时的 `sourceId`，但不保存本地计数器，`data` 内也不保存 `IData.Id`。`sourceId` 只用于本次导入重建引用，不是跨存档稳定业务标识。
- `Replace` 和 `Append` 都按文件中的数据顺序重新发号，并在导入期间生成 `sourceId → 新 id` 映射；不需要在磁盘上额外保存映射表。
- `Replace` 整体替换选中中心；`Append` 保留现有条目的运行时 id，再将导入数据追加到尾部。引用修复只处理本次导入的数据，已有数据的引用不变。
- 数据中心的 `long` 字段或 `long` 集合如果保存其他条目的 id，必须重写 `RemapImportedReferences` 显式修复。必需引用使用 `context.Remap(sourceId)`，可选引用使用 `context.TryRemap(...)` 并自行决定缺失时如何处理。
- 被引用的中心或条目被过滤掉时，必需引用会修复失败；不要留下指向旧 id 的无效引用。
- 导入前必须先通过 `Get<T>()` 注册目标数据中心；不会根据文件中的类型字符串创建未知类型。
- 导入先在候选实例上完成全部解析、重新发号和引用修复，再替换当前实例；任一步骤失败时现有数据不变。
- 当前只支持 v3 存档，v1 / v2 会明确拒绝。
- 多语言存档额外保存 `customKeys`；导入重复语种会失败，不会静默合并。随机中心只保存种子值，不能导入第二条状态。

```csharp
// PlayerData.cards 保存 CardData 的 id；PlayerDataCenter 不引用 CardDataCenter。
protected override void RemapImportedReferences(
    PlayerData data,
    DataIdRemapContext context)
{
    for (int i = 0; i < data.cards.Count; i++)
        data.cards[i] = context.Remap(data.cards[i]);
}
```
- 存档不包含模块私有状态、场景对象、语言包文件、输入配置或 PlayerPrefs。导入后的模块与视图同步由 Bond 负责。

```csharp
// 整体替换并重新分配 ID
var replace = DataManager.ImportFromFile(path);

// 保留现有数据，在尾部追加并为导入数据重新分配 ID
var append = DataManager.ImportFromFile(path, new DataImportOptions
{
    Mode = DataImportMode.Append,
});
```
---

## 渲染器（Render）

- 位于第三层，负责动画、Transform、输入轮询等表现，不直接修改数据。
- 普通 Render 继承 `MonoBehaviour`，可以每帧 `Update`。
- 可以持有多个模块和 Bond；自身输入和查询可以调用模块，跨模块或跨层组合调用 Bond。
- 不定义业务事件；表现层事件（动画结束、按钮点击）通过调用 Module / Bond 方法传递，或只用编辑器绑定的 UnityEvent。
- 单个方法内可以顺序调用多个 Module / Bond，但不得根据 A 的返回结果决定是否调用 B，也不写跨模块条件分支。
- 场景对象和预制体通过 `GF.sgo` 获取，不使用 `GameObject.Find / FindObjectOfType`。
- 参考 `Assets/Example/Scripts/Renders/Unit/Units.cs`。

### 对象池

频繁生成和回收的对象继承 `Poolable`，统一使用 `GF.Spawn / GF.Despawn`。回收时重写 `ActionOnRelease`、调用 `base` 并重置所有可变状态。

参考 `Assets/Example/Scripts/Renders/Unit/PoolUnit.cs`。

### 游戏对象管理器

- `GameObjectManager` 与 GF 挂在同一个对象上。
- 预制体在 Inspector 中登记，通过 `GF.sgo.xxxPrefab` 获取。
- 场景对象挂 `Sgo` 或实现 `ISGO`，设置唯一 `SgoId`，通过 `GF.sgo.gameObjects["ID"]` 获取。
- Flow 不直接执行这些装配细节；涉及模块与视图组合时由 Bond 使用。

![预制体配置](image.png)
![场景对象配置](image-5.png)

---

## UI

- UI 面板必须继承 `UIBase`，不能直接继承 `MonoBehaviour`。
- 位于第三层，可以持有多个模块和 Bond。
- 所有 UI 要么直接放在场景中，要么作为预制体放在 `Assets/Resources/UI/`，统一通过 `GF.ui.OpenUI` 打开；子 UI 用 `UIBase.OpenSubUI`。
- 不手动 `Instantiate`、注册或 `AddComponent<UIBase>`；所有字段在编辑器中手动绑定。
- 不要用单例或 static 静态化自己；需要获取已打开的 UI 时用 `GF.ui.GetUI` / `GetUIs`，独立 UI 除外。
- `OnBind / OnUnbind` 成对订阅和退订；`OnRefresh` 用于初始同步。
- 自身按钮和显示可以调用模块；跨模块、跨视图组合调用 Bond。
- 不定义业务事件；表现层事件通过调用 Module / Bond 方法或 UnityEvent 传递。单个方法内可以顺序调用多个 Module / Bond，但不得根据 A 的返回结果决定是否调用 B。
- 关闭的 UI 会进入复用列表，超过清理时间才销毁。
- 参考 `Assets/Example/Scripts/UI/UnitHpPanel.cs`。

`UIManager` 与 GF 放在同一个 GameObject，避免切场景时丢失。

![UI 管理器](image-2.png)
![UI 资源目录](image-3.png)

---

## 内置模块

实现新功能前先检查并复用：

| 模块 | 位置 | 用途 |
|---|---|---|
| Debug | `Modules/Debug` | 游戏内日志 |
| Network | `Modules/Network` | TCP 网络通信 |
| Hotfix | `Modules/Hotfix` | XLua 热更新 |
| Input | `Modules/Input` | 键鼠、手柄、触摸输入 |
| Multilingual | `Modules/Multilingual` | 多语言 |
| Pathfinding | `Modules/Pathfinding` | NavMeshPlus 寻路 |
| Modding | `Modules/Modding` | XLua 模组加载 |
| SeedRandom | `Modules/SeedRandom` | 可复现的带种子整型 / 浮点型随机数 |

---

## 快速开始：Bond + Flow 最小示例

### 1. 场景搭建

创建 `GameManager`，添加 `GF`、`GameObjectManager`、`UIManager`，并配置启动流程名。

![场景配置](image-6.png)

### 2. 创建模块和数据

```csharp
using System;
using FModa.Data;
using UnityEngine;

public class TestManager : IModule
{
    public Type InterfaceType => typeof(TestManager);
    public int Priority => 5;

    private TestDataCenter Data => DataManager.Test;

    public long Register(TestData data) => Data.AddData(data);
    public void UnRegister(long id) => Data.RemoveData(id);
    public bool TryGetData(long id, out TestData data) => Data.TryGetData(id, out data);

    public Vector3 Move(long id)
    {
        return Data.TryGetData(id, out var data)
            ? new Vector2(0, 1) * Time.deltaTime * data.moveSpeed
            : Vector3.zero;
    }
}

[System.Serializable]
public class TestData : IData
{
    public float moveSpeed;

    public override IData Clone() => new TestData { moveSpeed = moveSpeed };
}

public class TestDataCenter : DataCenter<TestData>
{
}
```

在 `DataManager` 添加强类型入口，首次访问时自动注册并分配运行时 Code：

```csharp
public static TestDataCenter Test => Get<TestDataCenter>();
```

### 3. 创建 Bond

```csharp
using FModa.Bond;

public class TestBond : IBond
{
    public long CreateUnitData()
    {
        // Bond 负责 Render 发起的数据注册与后续视图绑定；模块获取可在此按需完成
        var test = GF.GetModule<TestManager>();
        return test.Register(new TestData { moveSpeed = 3 });
    }
}
```

### 4. 创建 Render

```csharp
using UnityEngine;

public class TestUnit : MonoBehaviour
{
    private long unitId = -1;
    private TestManager testManager;

    public void BindUnit(long id) => unitId = id;

    private void Start()
    {
        testManager = GF.GetModule<TestManager>();

        // 静态场景单位的兜底注册也复用 Bond，不在 Render 复制注册规则
        if (unitId == -1)
            BindUnit(GF.GetBond<TestBond>().CreateUnitData());
    }

    private void Update()
    {
        if (unitId <= 0 || !testManager.TryGetData(unitId, out _)) return;
        if (Input.GetKey(KeyCode.W))
            transform.Translate(testManager.Move(unitId));
    }

    private void OnDestroy()
    {
        if (unitId > 0 && testManager != null && testManager.TryGetData(unitId, out _))
            testManager.UnRegister(unitId);
    }
}
```

把 `TestUnit` 挂到场景中的 Sprite 上。动态生成时，应在 Bond 中同时完成 `GF.Spawn`、注册和 `BindUnit`，不要在 Flow 里展开这些步骤。

### 5. 创建 Flow

```csharp
using System.Collections.Generic;

public class TestFlow : IFlow
{
    private TestManager testManager;

    public void Enter(IFlow lastFlow, List<object> list = null)
    {
        GF.Log("进入 TestFlow");

        // 只管理一个模块，Flow 直接获取，无需额外的 Prepare Bond
        testManager = GF.GetModule<TestManager>();
    }

    public void Update() { }

    public void Exit()
    {
        // 只有确需随流程销毁时才移除；全局服务可保留
        GF.RemoveModule<TestManager>();
        testManager = null;
        GF.Log("退出 TestFlow");
    }
}
```

在 GF 的 `startFlowName` 中填入 `TestFlow`。进入 Play 后按 `W`，单位即可移动。

![启动流程](image-7.png)

---

## 内置工具

菜单 **Tools > Interface Generator** 可根据 public 成员生成接口声明。生成后检查命名空间、模块生命周期、事件退订和职责归属。

更多架构约束见 `Assets/FModa/Architecture/Skills/README.md`，可运行示例见 `Assets/Example`。
