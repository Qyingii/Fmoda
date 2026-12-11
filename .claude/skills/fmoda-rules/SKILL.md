---
name: fmoda-rules
description: FModa/ECMVC 项目的强制规则入口。在阅读、设计、修改、重构或排查本项目任何代码之前使用。它要求先完整阅读 Assets/FModa/Architecture/Skills 下的架构、模块设计和视图层规则，再开始工作。
---

# FModa 强制规则入口

本项目所有详细设计规则都在：

`Assets/FModa/Architecture/Skills/`

## 开始任何代码工作之前

按任务**完整阅读**（不是搜索片段）：

| 任务 | 必读文件 |
|---|---|
| 理解架构、追踪功能链路、判断代码归属 | `Assets/FModa/Architecture/Skills/fmoda-architecture/SKILL.md` |
| 新增/修改模块、数据中心、Bond、Flow | `Assets/FModa/Architecture/Skills/fmoda-module-design/SKILL.md` |
| 编写 Render、UI、对象池 | `Assets/FModa/Architecture/Skills/fmoda-view-ui/SKILL.md` |

跨领域任务必须全部阅读。**未读完对应规则，不得开始设计或写代码。**

## 读完后的自检

动手前必须能回答：

1. 改动属于 Data / DataCenter / Module / Bond / Flow / Render / UI 哪一层？
2. `Assets/FModa/Modules/` 里有没有现成模块能直接解决？（先查再写）
3. 这份状态的唯一写入者是谁？变化如何广播给视图？
4. 谁创建、初始化、销毁它？是 GF 的显式注册、Flow 的单模块管理，还是 Bond 封装的跨模块 / 跨层业务步骤？
5. 跨模块、跨 Module / Render / UI 的复用逻辑是否已放进 Bond，而不是堆进 Flow 或 PM？
6. 视图是否绕过了模块，直接访问 `DataManager`？
7. 流程切换实现是否只存在于 Flow？
8. 视图入口是否正确：UI 继承 `UIBase` 并走 `GF.ui.OpenUI`；场景对象 / 预制体走 `GF.sgo`？
9. Flow 是否只有 GF 的 `FlowManager` 持有？Module 是否没有持有任何其他模块？
10. Module 是否除缓存自己的数据中心外无状态？Bond 是否按「相关模块名前两个字母 + Bond」命名，且除缓存模块和其他 Bond 外无状态？
11. Render / UI 是否没有定义业务事件、没有根据 A 的返回结果决定调用 B？UI 是否没有用单例或 static 静态化自己？

任何一条答不上来，继续读，不要堆代码。

## 硬性禁止

- 视图（Render / UI）直接访问 `DataManager`
- 模块直接引用其他模块的具体实现或持有其他模块
- 模块持有可变业务状态字段（除缓存自己的数据中心外，模块应保持无状态）
- 模块继承 `MonoBehaviour` 或挂载到场景（模块只能是普通 C# 类，由 GF 显式管理）
- 其他层持有 Flow 引用（Flow 是最顶层，只有 GF 的 `FlowManager` 持有）
- 在 Flow 中实现多模块协作或模块与 Render / UI 间的粘合逻辑（交给 Bond；Flow 可以直接管理单个模块）
- 在 Bond / Module / Render / UI 中实现流程切换（只能在 Flow 中实现）
- Bond 不按「相关模块名前两个字母 + Bond」命名，或 `ABBond` 中混入第三个模块的逻辑
- Bond 持有可变业务状态字段或 Flow 引用（除缓存模块和其他 Bond 外应保持无状态）
- 在 PM 中放与模块、数据中心、流程、Bond 或视图相关的方法（PM 只放纯静态工具方法）
- 把 `IModule` 生命周期方法写成 private
- 把 `IModule` 的销毁钩子写成 `OnDestroy`（接口方法是 `OnRemove`）
- 在 Unity `Awake` 里订阅模块事件
- 缓存数据中心后不做失效重取（`DataManager.PreWarm()` 会替换实例）
- 订阅 `DataCenter<T>` 当前并不存在的 `OnDataAdded / OnDataRemoved / OnCleared`
- 新建静态数据类 / 常量类 / `ScriptableObject` 配置类（静态数据只放 `Global/GameConfig.cs`，并注释用途）
- 新建 `Utils` / `Helper` / `Common` / `Extensions` 等静态工具类（纯静态工具方法只放 `Global/PM.cs`）
- 在模块里重复定义跨模块枚举（公用枚举只放 `Global/GameEnum.cs`）
- 没检查 `Assets/FModa/Modules` 就新建同职责模块（重复造轮子）
- UI 面板直接继承 `MonoBehaviour`（必须继承 `UIBase`，预制体放 `Resources/UI`，通过 `GF.ui.OpenUI` 打开）
- UI 用单例或 static 静态化自己（用 `GF.ui.GetUI / GetUIs`；独立 UI 除外）
- Render / UI 定义业务事件，或根据 A 的返回结果决定是否调用 B，或写跨模块条件分支
- 手动 `Instantiate` UI、手动 `Register` 或 `AddComponent<UIBase>` 绕过 `UIManager`
- 用 `GameObject.Find` / `FindObjectOfType` 找场景对象（用 `Sgo`/`ISGO` + `GF.sgo`）

详细说明、代码骨架、自检清单见上述三份 `SKILL.md`。本文件只做入口，不复制规则；**Assets 下的 Skills 是唯一源**。
