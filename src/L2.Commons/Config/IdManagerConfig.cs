// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/config/IdManagerConfig.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.Commons.Config;

/// <summary>Typed view of <c>IdManager.ini</c>.</summary>
/// <param name="DatabaseCleanUp">Run the startup cleanup of orphaned rows before reading used ids.</param>
/// <param name="FirstObjectId">First id handed out, inclusive.</param>
/// <param name="LastObjectId">End of the id range, exclusive, as in the reference server.</param>
/// <param name="InitialCapacity">Ids the bitmap covers at start; it grows on demand.</param>
/// <param name="ResizeThreshold">Share of covered ids in use that triggers growth, in (0, 1].</param>
/// <param name="ResizeMultiplier">Growth factor for the bitmap, greater than 1.</param>
public sealed record IdManagerConfig(
    bool DatabaseCleanUp,
    int FirstObjectId,
    int LastObjectId,
    int InitialCapacity,
    double ResizeThreshold,
    double ResizeMultiplier)
{
    public static IdManagerConfig From(IniConfigReader ini)
    {
        var config = new IdManagerConfig(
            DatabaseCleanUp: ini.GetBool("DatabaseCleanUp", true),
            FirstObjectId: ini.GetInt("FirstObjectId", 268_435_456),
            LastObjectId: ini.GetInt("LastObjectId", int.MaxValue),
            InitialCapacity: ini.GetInt("InitialCapacity", 100_000),
            ResizeThreshold: ini.GetDouble("ResizeThreshold", 0.9),
            ResizeMultiplier: ini.GetDouble("ResizeMultiplier", 1.1));
        config.Validate();
        return config;
    }

    public void Validate()
    {
        if (FirstObjectId < 0 || LastObjectId <= FirstObjectId)
        {
            throw new InvalidOperationException($"IdManager: the id range [{FirstObjectId}, {LastObjectId}) is empty or negative.");
        }

        if (!(ResizeThreshold > 0 && ResizeThreshold <= 1))
        {
            throw new InvalidOperationException("IdManager: ResizeThreshold must be in (0, 1].");
        }

        if (!(ResizeMultiplier > 1))
        {
            throw new InvalidOperationException("IdManager: ResizeMultiplier must be greater than 1.");
        }
    }
}
