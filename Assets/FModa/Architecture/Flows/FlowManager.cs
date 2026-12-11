
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class FlowManager
{
    public IFlow CurrentFlow { get; private set; }//当前流程

    //记录切换流程数据
    Type type;
    IFlow lastFlow;
    List<object> list;

    /// <summary>
    /// 开始流程
    /// </summary>
    /// <param name="flowType"></param>
    public void StartFlow(Type flowType)
    {
        if (!typeof(IFlow).IsAssignableFrom(flowType))
        {
            Debug.LogError($"{flowType} 没有实现 IFlow");
            return;
        }

        IFlow flow = Activator.CreateInstance(flowType) as IFlow;
        Debug.Log($"开始流程 {flowType.Name}"); 
        flow.Enter(null);
        CurrentFlow = flow;//记录当前流程
    }
    
    /// <summary>
    /// 开始的第一个流程
    /// </summary>
    /// <typeparam name="T"></typeparam>
    public void StartFlow<T>() where T : IFlow, new()
    {
        var flow = new T();
        Debug.Log($"开始流程 {typeof(T).Name}");
        flow.Enter(null);
        CurrentFlow = flow;//记录当前流程
    }

    /// <summary>
    /// 切换流程
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="currentFlow"></param>
    /// <param name="list">想传递给下一个流程的数据</param>
    public void SwitchFlow<T>(IFlow currentFlow,List<object> list=null) where T : IFlow, new()
    {
        currentFlow.Exit();
        var flow = new T();
        Debug.Log($"切换流程 {typeof(T).Name}");
        flow.Enter(currentFlow,list);
        CurrentFlow = flow;//记录当前流程

    }

    /// <summary>
    /// 切换流程
    /// </summary>
    public void SwitchFlow(Type flowType, List<object> list = null)
    {
        if (!typeof(IFlow).IsAssignableFrom(flowType))
        {
            Debug.LogError($"{flowType} 没有实现 IFlow");
            return;
        }

        CurrentFlow.Exit();

        IFlow flow = Activator.CreateInstance(flowType) as IFlow;
        Debug.Log($"切换流程 {flowType.Name}");
        flow.Enter(lastFlow,list);
        CurrentFlow = flow;//记录当前流程
    }

    /// <summary>正在过场 / 加载 / 切流程；用于阻止重复发起场景切换。</summary>
    private bool sceneSwitching;

    /// <summary>
    /// 切换场景并切换流程（带黑屏过场）。
    /// 顺序：变黑动画 → 异步加载场景 → 进入新流程 → 变亮动画；
    /// <paramref name="useTransition"/> 由调用方按需决定这次是否播放过场。
    /// </summary>
    public void SwitchSceneAndFlow<T>(string sceneName,IFlow currentFlow, List<object> list = null, bool useTransition = true) where T : IFlow, new()
    {
        RequestSceneSwitch(sceneName, -1, typeof(T), currentFlow, list, useTransition);
    }

    /// <summary>切换场景并切换流程（带黑屏过场），按 build index 指定场景。</summary>
    public void SwitchSceneAndFlow<T>(int index,IFlow currentFlow, List<object> list = null, bool useTransition = true) where T : IFlow, new()
    {
        RequestSceneSwitch(null, index, typeof(T), currentFlow, list, useTransition);
    }

    /// <summary>切换场景并切换流程（带黑屏过场）。</summary>
    public void SwitchSceneAndFlowAsync<T>(string sceneName,IFlow currentFlow, List<object> list = null, bool useTransition = true) where T : IFlow, new()
    {
        RequestSceneSwitch(sceneName, -1, typeof(T), currentFlow, list, useTransition);
    }

    /// <summary>切换场景并切换流程（带黑屏过场），按 build index 指定场景。</summary>
    public void SwitchSceneAndFlowAsync<T>(int index,IFlow currentFlow, List<object> list = null, bool useTransition = true) where T : IFlow, new()
    {
        RequestSceneSwitch(null, index, typeof(T), currentFlow, list, useTransition);
    }

    /// <summary>记录目标并启动完整过场协程。</summary>
    private void RequestSceneSwitch(string sceneName, int index, Type flowType, IFlow currentFlow, List<object> list, bool useTransition)
    {
        if (sceneSwitching)
        {
            GF.LogWarning($"[Flow] 场景切换进行中，已忽略重复请求：{sceneName ?? index.ToString()}");
            return;
        }

        if (GF.Instance == null)
        {
            GF.LogError("[Flow] GF 未初始化，无法切换场景");
            return;
        }

        type = flowType;
        this.list = list;
        lastFlow = currentFlow;
        sceneSwitching = true;

        GF.Instance.StartCoroutine(SceneSwitchRoutine(sceneName, index, useTransition));
    }

    /// <summary>
    /// 黑屏过场的完整顺序：变黑动画 → 异步加载场景 → 进入新流程 → 变亮动画。
    /// 场景加载完成用 AsyncOperation.isDone 判定（不是计时器）；
    /// 加载完成后等一帧让新场景对象的 Start() 跑完，再进入新流程。
    /// </summary>
    private IEnumerator SceneSwitchRoutine(string sceneName, int index, bool useTransition)
    {
        // 本次切换是否使用过场。开始时就固定下来，避免中途状态变化导致只变黑不变亮。
        bool fade = useTransition && GF.transition != null;

        // 1. 变黑：过场进入动画完成后再切换场景（可由调用方关闭）
        if (fade)
            yield return GF.transition.FadeToBlack();

        // 2. 加载场景（黑屏期间完成，不暴露加载过程）
        AsyncOperation operation = index >= 0
            ? SceneManager.LoadSceneAsync(index)
            : SceneManager.LoadSceneAsync(sceneName);

        if (operation == null)
        {
            GF.LogError($"[Flow] 场景加载失败：{sceneName ?? index.ToString()}");
            if (fade)
                yield return GF.transition.FadeFromBlack();
            sceneSwitching = false;
            yield break;
        }

        // isDone = 场景已加载并激活；此时 sceneLoaded 的下游处理（UI/场景对象扫描）也已执行
        while (!operation.isDone) yield return null;

        // 3. 等一帧让新场景对象的 Start() 执行完，再进入新流程（仍在黑屏中）
        yield return null;
        SwitchFlow(type, list);
        type = null;
        list = null;
        lastFlow = null;

        // 4. 变亮：过场退出动画（可由调用方关闭）
        if (fade)
            yield return GF.transition.FadeFromBlack();

        sceneSwitching = false;
    }
}
