#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/handler/IHandler.java (the registration of a handler under each command it serves, and the
// lookup by that command) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Handlers;

/// <summary>
/// A handler that is registered under one or more keys. The reference's <c>IHandler</c> is keyed by a string for most of the registries, by an enum for the
/// chat, target, action-click and punishment ones; the port keeps the key type of each registry.
/// </summary>
/// <typeparam name="TKey">What the handler is looked up by: a command string, a chat type, a target type, or the C# type of the object it acts on.</typeparam>
public interface IHandler<out TKey>
{
    /// <summary>The keys the handler serves. The registry refuses a key that another handler already serves.</summary>
    IReadOnlyList<TKey> Keys { get; }
}

/// <summary>
/// The table of one kind of handler: every handler under each key it serves. The reference registers handlers by reflection over its script directory; the
/// port builds the tables in the dependency injection registration, from a fixed list, so a handler that is not listed cannot be reached.
/// </summary>
/// <typeparam name="TKey">The key type of the registry.</typeparam>
/// <typeparam name="THandler">The handler type of the registry.</typeparam>
public sealed class HandlerRegistry<TKey, THandler>
    where TKey : notnull
    where THandler : class
{
    private readonly string _name;
    private readonly Func<THandler, IEnumerable<TKey>> _keys;
    private readonly Dictionary<TKey, THandler> _byKey;
    private readonly List<THandler> _handlers = [];

    public HandlerRegistry(string name, Func<THandler, IEnumerable<TKey>> keys, IEqualityComparer<TKey>? comparer = null)
    {
        _name = name;
        _keys = keys;
        _byKey = new Dictionary<TKey, THandler>(comparer);
    }

    /// <summary>The name of the registry, as a message names it.</summary>
    public string Name => _name;

    /// <summary>Every handler of the registry, in the order it was registered, each once however many keys it serves.</summary>
    public IReadOnlyList<THandler> Handlers => _handlers;

    /// <summary>The table: every key and the handler that serves it.</summary>
    public IReadOnlyDictionary<TKey, THandler> Table => _byKey;

    /// <summary>The number of keys, which is not the number of handlers when a handler serves several.</summary>
    public int Count => _byKey.Count;

    /// <summary>Registers a handler under each of its keys.</summary>
    /// <exception cref="InvalidOperationException">A key is served by another handler already.</exception>
    public void Register(THandler handler)
    {
        var keys = _keys(handler).ToList();
        if (keys.Count == 0)
        {
            throw new InvalidOperationException($"A handler of {_name} serves no key.");
        }

        foreach (var key in keys)
        {
            if (!_byKey.TryAdd(key, handler))
            {
                throw new InvalidOperationException($"The key '{key}' of {_name} is served by two handlers: {_byKey[key].GetType().Name} and {handler.GetType().Name}.");
            }
        }

        _handlers.Add(handler);
    }

    /// <summary>Registers every handler of a sequence.</summary>
    public void RegisterAll(IEnumerable<THandler> handlers)
    {
        foreach (var handler in handlers)
        {
            Register(handler);
        }
    }

    /// <summary>The handler of a key, or null when no handler serves it.</summary>
    public THandler? Find(TKey key) => _byKey.GetValueOrDefault(key);

    /// <summary>The handler of a key.</summary>
    public bool TryGet(TKey key, out THandler handler) => _byKey.TryGetValue(key, out handler!);
}
