using L2.Commons.Ids;

namespace L2.Host.Bootstrap;

/// <summary>Runtime state shared by the halves. Filled in by <see cref="ServerBootstrap"/>, read by the servers.</summary>
internal sealed class ServerState
{
    /// <summary>Object-id allocator of the game half. Null for the login role.</summary>
    public IdAllocator? ObjectIds { get; set; }
}
