namespace FModa.Bond
{
    /// <summary>
    /// 粘合剂处理模块之间、模块与 Render / UI 之间的可复用组合动作。
    /// GF 在应用生命周期内按具体类型永久复用 Bond，不随 Flow 销毁。
    /// Bond 默认保持无状态，不在字段或构造函数中缓存 Flow、流程级 Module、UI、Render 或 GameObject；
    /// 这些依赖在方法内按需获取。公开事件的订阅者仍须成对退订。
    /// </summary>
    public interface IBond
    {

    }

}
