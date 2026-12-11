using System;

/// <summary>
/// 模块标记接口 —— 模块实现此接口并声明 <see cref="InterfaceType"/>，
/// 即可用 <c>GF.CreateModule&lt;T&gt;()</c> 一键注册，无需手动指定接口类型。
///
/// 模块位于第二层：只管理自己的数据中心，不持有任何其他模块；
/// 除缓存自己的数据中心外保持无状态，不持有可变业务状态字段。
/// 缓存的字段访问不到时必须重新获取。
/// </summary>
public interface IModule
{
    /// <summary> 此模块对外暴露的接口类型（例如 typeof(IMyInterface)）,如果你嫌接口麻烦，可以写自己</summary>
    Type InterfaceType { get; }
    /// <summary>
    /// 模块优先级（数字越小越先执行），默认 5。
    /// </summary>
    int Priority { get; }

    /// <summary>
    /// 初始调用时触发
    /// </summary>
    void OnAwake(){}

    /// <summary>
    /// 在Awake之后、Update之前调用
    /// </summary>
    void OnStart(){}

    /// <summary>
    /// 每tick调用
    /// </summary>
    void OnUpdate(){}

    /// <summary>
    /// 每tick调用，在Update之后
    /// </summary>
    void OnLateUpdate(){}

    /// <summary>
    /// 销毁时调用
    /// </summary>
    void OnRemove(){}

    /// <summary>
    /// 应用退出时调用
    /// </summary>
    void OnApplicationQuit(){}


}
