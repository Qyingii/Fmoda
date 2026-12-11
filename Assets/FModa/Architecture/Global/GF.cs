using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FModa.Bond;
using FModa.Data;
using FModa.GameObjectManager;
using FModa.Pool;
using FMode.Test;
using Newtonsoft.Json;
using UnityEngine;

/// <summary>
/// 总调度层：全局单例，启动第一个 Flow，并提供模块 / Bond 注册、生命周期派发、
/// 对象池、UI 与场景对象管理入口。
/// </summary>
[DefaultExecutionOrder(-1000)]
public class GF : MonoBehaviour
{
    [Tooltip("逻辑帧间隔，模块层每隔多少秒执行一次")]
    public float tick = 0.1f;//逻辑帧

    [Tooltip("启动流程，启动游戏时自动启动的第一个流程")]
    public string startFlowName = "ExampleFlow";//启动流程

    [Tooltip("测试模式下会自动调用SimulatedData.Init()进行模拟数据初始化")]
    public bool testMode = false;
    private static SimulatedData simulatedData;

    [Tooltip("是否开启调试模式，开启后会在控制台输出调试信息")]
    public bool debugMode = true;
    
    private float _tickCount = 0;//逻辑帧计数
    public static GF Instance;
    // 只有第一个 GF 是全局实例：后续场景里挂的 GF 只会销毁自己，不能动全局模块
    private bool isOwner;

    //全局字段
    public static GameConfig config;//游戏配置
    public static FlowManager flow;//流程管理器
    public static UIManager ui;//UI管理器
    public static PoolManager pool;//对象池管理器
    public static GameObjectManager sgo;//场景游戏对象管理器
    public static FModa.SceneTransition transition;//场景切换黑屏过场

    public static SimulatedData test
    {
        get
        {
            if(simulatedData == null)
            {
                Debug.LogWarning("未启动测试模式，请检查GF.testMode");
                return null;
            }

            return simulatedData;
        }
    }

    #region 生命周期函数

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            isOwner =true;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        //初始化
        config = Resources.Load<GameConfig>("GameConfig");
        if (config == null)
        {
            Debug.LogWarning("没有找到 GameConfig，请在 Resources 下创建 GameConfig");
        }
        // DataManager 使用懒加载，首次访问时自动创建数据中心
        DataManager.PreWarm();

        //初始化流程管理器
        flow = new FlowManager();

        //扫描场景，自动获取UIManager
        ui = FindObjectOfType<UIManager>();

        //创建对象池
        pool = new PoolManager();

        //获取场景游戏对象管理器
        sgo = GetComponent<GameObjectManager>();
        sgo.Init();

        //场景切换黑幕：挂在 GF 下跨场景常驻
        transition = FModa.SceneTransition.Create(transform);

        //测试模式
#if !UNITY_EDITOR
        testMode = false;
#endif
        if(testMode)
        {
            simulatedData = new SimulatedData();
            simulatedData.Init();
        }

        //启动第一个流程
        Type type = Type.GetType(startFlowName);
        if (type != null)
        {
            flow.StartFlow(type);
        }
    }

    void Start()
    {

    }

    private void Update()
    {
        if (!isOwner) return;
        if (_tickCount >= tick)
        {
            DispatchModuleUpdate();

            //流程更新
            flow.CurrentFlow.Update();
            
            //逻辑帧结束后触发模块的 OnLateUpdate
            DispatchModuleLateUpdate();
            _tickCount = 0;
        }
        else
        {
            _tickCount += Time.deltaTime;
        }
    }

    private void OnDestroy()
    {
        if (!isOwner) return;
        DispatchModuleDestroy();
    }

    private void OnApplicationQuit()
    {
        if (!isOwner) return;
        DispatchModuleQuit();
    }

    #endregion
    #region 配置管理
    /// <summary>
    /// 保存配置
    /// </summary>
    public static void SaveConfig()
    {

        string json = JsonConvert.SerializeObject(config, Formatting.Indented);
        File.WriteAllText(Application.persistentDataPath + "/config.json", json);
    }

    /// <summary>
    /// 加载配置
    /// </summary>
    public static void LoadConfig()
    {
        if (!File.Exists(Application.persistentDataPath + "/config.json"))
        {
            return;
        }
        string json = File.ReadAllText(Application.persistentDataPath + "/config.json");
        config = JsonConvert.DeserializeObject<GameConfig>(json);
    }
    #endregion

    #region 模块管理

    /// <summary> 所有已注册的模块，key = 接口类型 </summary>
    private static readonly Dictionary<Type, object> _moduleMap = new Dictionary<Type, object>();

    /// <summary> 模块优先级（数字越小越先执行）</summary>
    private static readonly Dictionary<Type, int> _priorityMap = new Dictionary<Type, int>();

    /// <summary> 缓存脏标记 — 注册/移除后重建缓存 </summary>
    private static bool _cacheDirty = true;

    /// <summary> 具体类型 → 接口类型 反查（支持按具体类名 Get/Remove）</summary>
    private static readonly Dictionary<Type, Type> _concreteToInterface = new Dictionary<Type, Type>();

    // 各生命周期缓存（按优先级排序，已去重）
    private static List<IModule> _sortedModules;

    // ── 公开 API ──

    /// <summary>
    /// 注册一个已创建的模块实例。
    /// 按接口类型存储，外部只能通过接口访问。
    /// 若该接口已注册则跳过并返回已有实例。
    /// 模块需实现 <see cref="IModule"/>，否则打印警告。
    /// </summary>
    public static T RegisterModule<T>(T module, int priority = -1) where T : class
    {
        if (module == null)
        {
            Debug.LogError("[GF] RegisterModule 失败：module 为 null");
            return null;
        }
        return (T)RegisterModuleByType(typeof(T), module, priority);
    }

    /// <summary>
    /// 创建并注册普通 C# 模块（模块需实现 IModule 声明自己的接口类型）。
    /// 由模块的 <see cref="IModule.InterfaceType"/> 自动匹配接口。
    /// </summary>
    public static T CreateModule<T>(int priority = -1) where T : class, IModule, new()
    {
        var module = CreateModuleInstance<T>();
        if (module == null) return null;
        return (T)RegisterModuleByType(module.InterfaceType, module, priority);
    }

    /// <summary>
    /// 获取已注册的模块，T 为实现了 IModule 的具体类型。
    /// 不存在时自动创建并注册。
    /// </summary>
    public static T GetModule<T>(int priority = -1) where T : class, IModule
    {
        // 1. 按反查表找到接口 key 再查（T 已注册过的具体类型）
        if (_concreteToInterface.TryGetValue(typeof(T), out var ifaceType))
        {
            if (_moduleMap.TryGetValue(ifaceType, out var module))
                return module as T;
        }

        // 2. 不存在 → 若 T 是实现了 IModule 的具体类型则自动创建
        if (typeof(IModule).IsAssignableFrom(typeof(T)))
        {
            var instance = CreateModuleInstance(typeof(T));
            if (instance is IModule imodule)
            {
                RegisterModuleByType(imodule.InterfaceType, instance, priority);
                return (T)instance;
            }
        }

        return null;
    }

    /// <summary>
    /// 检查模块是否已注册，T 为实现了 IModule 的具体类型。
    /// </summary>
    public static bool HasModule<T>() where T : class
    {
        return _concreteToInterface.ContainsKey(typeof(T));
    }

    /// <summary>
    /// 移除模块并触发 <see cref="IModule.OnRemove"/>，T 为实现了 IModule 的具体类型。
    /// </summary>
    public static void RemoveModule<T>() where T : class
    {
        // 通过反查表找到接口 key
        if (!_concreteToInterface.TryGetValue(typeof(T), out var ifaceType))
            return;

        if (_moduleMap.TryGetValue(ifaceType, out var module))
        {
            if (module is IModule imod)
            {
                try { imod.OnRemove(); }
                catch (Exception e) { Debug.LogError($"[GF] 模块 {ifaceType.Name} OnRemove 异常: {e}"); }
            }

            _moduleMap.Remove(ifaceType);
            _priorityMap.Remove(ifaceType);
            _concreteToInterface.Remove(module.GetType());
            _cacheDirty = true;
            Debug.Log($"[GF] 移除模块: {ifaceType.Name}");
        }
    }

    /// <summary>
    /// 清除所有模块，逆序触发 <see cref="IModule.OnRemove"/>。
    /// </summary>
    public static void ClearAllModules()
    {
        // 逆序清理（先去重，避免同一对象被多个接口注册时重复清理）
        var snapshot = _moduleMap.Values.Distinct().ToArray();
        for (int i = snapshot.Length - 1; i >= 0; i--)
        {
            if (snapshot[i] is IModule imod)
            {
                try { imod.OnRemove(); }
                catch (Exception e) { Debug.LogError($"[GF] 模块 {imod.GetType().Name} OnRemove 异常: {e}"); }
            }
        }

        _moduleMap.Clear();
        _priorityMap.Clear();
        _concreteToInterface.Clear();
        _cacheDirty = true;
        Debug.Log("[GF] 已清除所有模块");
    }
    #endregion
    #region 游戏对象管理
    /// <summary>
    /// 派生实例
    /// </summary>
    /// <param name="prefab"></param>
    /// <param name="position"></param>
    /// <param name="rotation"></param>
    /// <param name="parent"></param>
    /// <returns></returns>
    public static GameObject Spawn(GameObject prefab, Vector3 position= default, Quaternion rotation= default, Transform parent= null)
    {
        GameObject go;
        //检查是否是对象池对象
        prefab.TryGetComponent<Poolable>(out var poolable);

        //不是对象池对象，直接实例化
        if (poolable == null)
        {
            go=Instantiate(prefab);

        }
        else
        {
            //从对象池获取
            if(poolable.source == null)
            {
                poolable.source = prefab;
            }
            
            go = pool.GetObject(poolable.source);
        }

        if (position != default)
        {
            go.transform.position = position;
        }
        if (rotation != default)
        {
            go.transform.rotation = rotation;
        }
        if (parent != null)
        {
            go.transform.SetParent(parent);
        }

        return go;
    }

    /// <summary>
    /// 销毁实例
    /// </summary>
    /// <param name="go"></param>
    public static void Despawn(GameObject go)
    {
        //检查是否是对象池对象
        go.TryGetComponent<Poolable>(out var poolable);

        //不是对象池对象，直接销毁
        if (poolable == null)
        {
            Destroy(go);
        }
        else
        {
            //回收到对象池
            pool.ReleaseObject(poolable.source,go);
        }
    }

    #endregion
    #region 内部

    // ── 内部：创建普通 C# 模块实例 ──

    /// <summary>
    /// 创建模块实例。模块不得继承 MonoBehaviour。
    /// </summary>
    private static T CreateModuleInstance<T>() where T : class, IModule, new()
    {
        if (typeof(MonoBehaviour).IsAssignableFrom(typeof(T)))
        {
            Debug.LogError($"[GF] 模块 {typeof(T).Name} 不得继承 MonoBehaviour，请改为普通 C# 类");
            return null;
        }
        return new T();
    }

    /// <summary>
    /// 按运行时类型创建模块实例（供反射路径使用）。
    /// </summary>
    private static object CreateModuleInstance(Type type)
    {
        if (typeof(MonoBehaviour).IsAssignableFrom(type))
        {
            Debug.LogError($"[GF] 模块 {type.Name} 不得继承 MonoBehaviour，请改为普通 C# 类");
            return null;
        }
        var ctor = type.GetConstructor(Type.EmptyTypes);
        if (ctor != null)
            return ctor.Invoke(null);
        Debug.LogError($"[GF] 类型 {type.Name} 没有无参构造，无法自动创建");
        return null;
    }

    // ── 内部：按类型注册（公共入口）──

    /// <summary>
    /// 按运行时接口类型注册模块，不依赖泛型约束。
    /// RegisterModule / CreateModule 最终都走这里。
    /// </summary>
    private static object RegisterModuleByType(Type interfaceType, object module, int priority)
    {
        if (module is MonoBehaviour)
        {
            Debug.LogError($"[GF] 模块 {module.GetType().Name} 不得继承 MonoBehaviour，注册已拒绝");
            return null;
        }

        if (_moduleMap.TryGetValue(interfaceType, out var existing))
        {
            Debug.LogWarning($"[GF] 模块 {interfaceType.Name} 已注册，跳过");
            return existing;
        }

        // 所有模块必须实现 IModule，否则运行时会警告
        if (!(module is IModule))
        {
            Debug.LogWarning($"[GF] 模块 {interfaceType.Name} 未实现 IModule，将跳过生命周期管理，" +
                             $"建议实现 IModule.InterfaceType");
        }

        if(priority < 0) priority = (module as IModule)?.Priority ?? 5; // 默认优先级 5
        _moduleMap[interfaceType] = module;
        _priorityMap[interfaceType] = priority;
        _cacheDirty = true;

        // 记录反查：具体类型 → 接口类型，支持 GetModule<MyConcrete>() 语法
        _concreteToInterface[module.GetType()] = interfaceType;

        // 注册时触发初始化（IModule 自带默认空实现，未重写也不报错）
        if (module is IModule im)
        {
            try { im.OnAwake(); } catch (Exception e) { Debug.LogError($"[GF] 模块 {interfaceType.Name} OnAwake 异常: {e}"); }
            try { im.OnStart(); } catch (Exception e) { Debug.LogError($"[GF] 模块 {interfaceType.Name} OnStart 异常: {e}"); }
        }

        Debug.Log($"[GF] 注册模块: {interfaceType.Name} (priority={priority})");
        return module;
    }

    // ── 内部：缓存重建 ──

    private static void RebuildCache()
    {
        if (!_cacheDirty) return;

        // Values 可能含同一对象（不同接口），按引用去重
        var distinct = _moduleMap.Values.Distinct().ToList();

        int GetPriority(object m)
        {
            // 用对象拿它所有注册接口中最低的 priority
            int minP = int.MaxValue;
            foreach (var kv in _priorityMap)
            {
                if (ReferenceEquals(_moduleMap[kv.Key], m) && kv.Value < minP)
                    minP = kv.Value;
            }
            return minP == int.MaxValue ? 0 : minP;
        }

        // 生命周期方法已合入 IModule 接口（默认空实现），不再按接口过滤
        _sortedModules = distinct.Cast<IModule>().OrderBy(GetPriority).ToList();

        _cacheDirty = false;
    }

    // ── 生命周期派发 ──

    /// <summary> 安全遍历列表，每个元素包裹 try-catch </summary>
    private static void SafeCall(List<IModule> list, Action<IModule> fn)
    {
        if (list == null) return;
        foreach (var item in list)
        {
            try { fn(item); }
            catch (Exception e) { Debug.LogError($"[GF] 模块 {item.GetType().Name} 异常: {e}"); }
        }
    }

    private void DispatchModuleUpdate()
    {
        RebuildCache();
        SafeCall(_sortedModules, m => m.OnUpdate());
    }

    private void DispatchModuleLateUpdate()
    {
        RebuildCache();
        SafeCall(_sortedModules, m => m.OnLateUpdate());
    }

    private void DispatchModuleDestroy()
    {
        RebuildCache();
        if (_sortedModules == null) return;
        // 逆序销毁（依赖方先销毁）
        for (int i = _sortedModules.Count - 1; i >= 0; i--)
        {
            try { _sortedModules[i].OnRemove(); }
            catch (Exception e) { Debug.LogError($"[GF] 模块 {_sortedModules[i].GetType().Name} OnRemove 异常: {e}"); }
        }
    }

    private void DispatchModuleQuit()
    {
        RebuildCache();
        SafeCall(_sortedModules, m => m.OnApplicationQuit());
    }

    #endregion
    #region 粘合剂管理
    /// <summary>
    /// 所有已经注册的粘合剂。Bond 在 GF 生命周期内常驻并按类型复用，默认保持无状态。
    /// </summary>
    private static readonly Dictionary<Type, IBond> _bondMap = new Dictionary<Type, IBond>();

    /// <summary>
    /// 创建粘合剂
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <returns></returns>
    public static T CreateBond<T>() where T : class,IBond, new()
    {
        if (_bondMap.ContainsKey(typeof(T)))
        {
            Debug.LogWarning($"[GF] 粘合剂 {typeof(T).Name} 已注册，跳过");
            return _bondMap[typeof(T)] as T;
        }
        var bond = new T();
        _bondMap[typeof(T)] = bond;
        return bond;
    }

    /// <summary>
    /// 创建粘合剂
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <returns></returns>
    public static IBond CreateBond(Type type)
    {
        if(_bondMap.ContainsKey(type))
        {
            Debug.LogWarning($"[GF] 粘合剂 {type.Name} 已注册，跳过");
            return _bondMap[type];
        }
        var bond = Activator.CreateInstance(type) as IBond;
        _bondMap[type] = bond;
        return bond;
    }

    /// <summary>
    /// 得到粘合剂
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <returns></returns>
    public static T GetBond<T>() where T : class,IBond
    {
        if (_bondMap.TryGetValue(typeof(T), out var bond))
            return bond as T;
        return (T)CreateBond(typeof(T));
    }
    #endregion

    #region Debug
    /// <summary>
    /// 打印正常日志
    /// </summary>
    /// <param name="message"></param>
    public static void Log(string message)
    {
        if(!Instance.debugMode) return;

        Debug.Log(message);
    }

    /// <summary>
    /// 打印警告日志
    /// </summary>
    /// <param name="message"></param>
    public static void LogWarning(string message)
    {
        if (!Instance.debugMode) return;

        Debug.LogWarning(message);
    }

    /// <summary>
    /// 打印错误日志
    /// </summary>
    /// <param name="message"></param>
    public static void LogError(string message)
    {
        if (!Instance.debugMode) return;

        Debug.LogError(message);
    }
    #endregion
    #region 导入与导出
    /// <summary>
    /// 将数据中心保存为 JSON。可通过 CenterCodes 和 ItemIdsByCenter 控制导出范围。
    /// 本方法同步执行，应在主线程且没有数据变更的步骤中调用。
    /// </summary>
    public static DataSaveResult ExportToFile(string path, DataExportOptions options = null)
    {
        return DataManager.ExportToFile(path, options);
    }

    /// <summary>
    /// 从 JSON 导入数据中心。Replace 保留原 id 并整体替换；Append 重新发号并追加。
    /// 所有选中的中心都在候选实例上准备成功后才会替换当前实例，失败时内存不变。
    /// </summary>
    public static DataImportResult ImportFromFile(string path, DataImportOptions options = null)
    {
        return DataManager.ImportFromFile(path, options);
    }
    #endregion
}