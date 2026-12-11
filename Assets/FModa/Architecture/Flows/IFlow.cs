using System.Collections.Generic;

/// <summary>
/// 流程契约。Flow 是最顶层，只有 GF 的 FlowManager 持有 CurrentFlow；
/// 其他层不得持有 Flow 引用。Flow 只做顺序编排、事件绑定、调用模块/Bond 和流程切换，
/// 不实现业务逻辑或组合逻辑。
/// </summary>
public interface IFlow
{

    /// <summary>
    /// 流程进入时调用
    /// </summary>
    /// <param name="list"></param>
    public void Enter(IFlow lastFlow,List<object> list=null);

    /// <summary>
    /// 流程更新时调用
    /// </summary>
    public void Update();

    /// <summary>
    /// 流程退出时调用
    /// </summary>
    public void Exit();
}
