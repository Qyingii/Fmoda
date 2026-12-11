namespace FModa.Bond
{
    /// <summary>
    /// 粘合剂处理模块之间、模块与 Render / UI 之间的可复用组合动作，位于粘合层。
    /// GF 在应用生命周期内按具体类型永久复用 Bond，不随 Flow 销毁。
    /// 命名按「相关模块名前两个字母 + Bond」；ABCBond 可以持有 ABBond 并复用其代码。
    /// Bond 除缓存模块和其他 Bond 外保持无状态，不持有可变业务状态字段或 Flow 引用；
    /// 缓存字段访问不到时必须重新获取。公开事件的订阅者仍须成对退订。
    /// </summary>
    public interface IBond
    {

    }

}
