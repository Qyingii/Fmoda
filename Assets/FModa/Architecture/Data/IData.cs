/// <summary>
/// 数据标记基类。数据位于第一层（最底层），只描述数据结构；
/// 不持有其他数据中心或模块，可以保存其他数据的 id（由所属数据中心在导入时修复引用）。
/// 数据中心只允许模块访问。
/// </summary>
public abstract class IData
{
    /// <summary>
    /// 唯一标识
    /// </summary>
    protected long id=-1;

    /// <summary>
    /// 唯一标识
    /// </summary>
    public long Id => id;

    /// <summary>
    /// 设置唯一标识。
    /// 仅供框架内部使用（DataCenter 负责发号与回收），外部不要调用。
    /// </summary>
    /// <param name="id"></param>
    internal void SetId(long id)
    {
        this.id = id;
    }

    /// <summary>
    /// 克隆数据
    /// </summary>
    /// <returns></returns>
    public abstract IData Clone();
}