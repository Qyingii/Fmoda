using System;
using System.Collections.Generic;
using Conquer.Unit;
using FModa.SeedRandom;
using UnityEngine;

internal static class UnitBondVerification
{
    private static int _assertions;

    private static void Main()
    {
        var bond = new UnitBond();
        var first = new UnitManager();
        GF.SetUnitManager(first);
        bond.CreateUnitData();
        Check(first.RegisterCount == 1, "Bond 使用当前模块");

        var second = new UnitManager();
        GF.SetUnitManager(second);
        bond.CreateUnitData();
        Check(first.RegisterCount == 1 && second.RegisterCount == 1,
            "模块替换后，同一 Bond 不继续使用旧实例");

        Units units = bond.SpawnUnit();
        Check(second.RegisterCount == 2 && units.BoundId == 2,
            "SpawnUnit 使用替换后的模块并绑定新 id");
        Check(GF.Panel.RefreshCount == 1, "SpawnUnit 仍完成 UI 刷新");

        Console.WriteLine($"PASS: {_assertions} assertions");
    }

    private static void Check(bool condition, string message)
    {
        _assertions++;
        if (!condition) throw new Exception($"断言失败：{message}");
    }
}

public static class GF
{
    public static readonly FakeSgo sgo = new();
    private static UnitManager _unit;
    private static readonly SeedRandomManager Random = new();

    public static UnitHpPanel Panel => sgo.Panel;

    public static void SetUnitManager(UnitManager unit) => _unit = unit;

    public static T GetModule<T>() where T : class
    {
        if (typeof(T) == typeof(UnitManager)) return (T)(object)_unit;
        if (typeof(T) == typeof(SeedRandomManager)) return (T)(object)Random;
        throw new InvalidOperationException(typeof(T).FullName);
    }

    public static GameObject Spawn(
        GameObject prefab,
        Vector3 position = default,
        Quaternion rotation = default,
        Transform parent = null)
    {
        var result = new GameObject();
        result.Add(new Units());
        return result;
    }
}

public sealed class FakeSgo
{
    public readonly GameObject unitPrefab = new();
    public readonly GameObject unitPoolPrefab = new();
    public readonly UnitHpPanel Panel = new();
    public readonly Dictionary<string, GameObject> gameObjects = new();

    public FakeSgo()
    {
        var panelObject = new GameObject();
        panelObject.Add(Panel);
        gameObjects["UnitHpPanel"] = panelObject;
    }
}

namespace Conquer.Unit
{
    public sealed class UnitManager
    {
        public int RegisterCount { get; private set; }

        public long Register(UnitData data)
        {
            RegisterCount++;
            return RegisterCount;
        }
    }

    public sealed class UnitData
    {
        public int maxHp;
        public int hp;
        public float moveSpeed;
    }

    public sealed class Units
    {
        public long BoundId { get; private set; } = -1;
        public void BindUnit(long id) => BoundId = id;
    }

    public sealed class UnitHpPanel
    {
        public int RefreshCount { get; private set; }
        public void RefreshAll() => RefreshCount++;
    }
}

namespace FModa.SeedRandom
{
    public sealed class SeedRandomManager
    {
        public int NextInt(int minInclusive, int maxExclusive) => minInclusive;
    }
}

namespace UnityEngine
{
    public struct Vector3
    {
        public Vector3(float x, float y, float z)
        {
        }
    }

    public struct Quaternion
    {
        public static Quaternion identity => default;
    }

    public class Transform
    {
    }

    public sealed class GameObject
    {
        private readonly Dictionary<Type, object> _components = new();

        public void Add<T>(T component) where T : class
            => _components[typeof(T)] = component;

        public T GetComponent<T>() where T : class
            => _components.TryGetValue(typeof(T), out var component) ? (T)component : null;
    }
}
