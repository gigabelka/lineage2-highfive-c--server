#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/rl/AgentFactory.java (the load or the creation of the character an agent drives, its level and skills, and its removal) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.AI;
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Instances;
using L2.GameServer.Skills;
using L2.GameServer.World;
using L2Env.V1;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Rl;

/// <summary>
/// Produces the characters agents drive, by loading the one that already exists under the requested name or by creating a new one, and removes them again.
/// </summary>
/// <remarks>
/// Creation uses the port's own character creation, with its starting values; the items a request grants are added to that starting equipment, where the
/// reference replaces it. The consumables and the automatic shots of a request are topped up on every load and reset; the rest are handed out at creation.
/// A servitor a previous session stored for the character is dropped, not restored: an agent never enters the world as a client does, so nothing would bring it back.
/// </remarks>
public sealed class AgentFactory(
    AgentRegistry registry,
    WorldRegistry world,
    ICharacterStore store,
    CharacterCreation creation,
    CharacterLoader loader,
    GameData data,
    IInstanceManager instances,
    PlayerAiTaskManager ai,
    RlBridgeConfig config,
    ILogger<AgentFactory> logger)
{
    /// <summary>
    /// Loads or creates the character named by the request and puts it into the world. An agent that is already registered is returned as it is: asking
    /// twice does not make two bodies.
    /// </summary>
    /// <exception cref="ArgumentException">The name is empty, the class is unknown, a granted item is not in the datapack, or the name is taken by a character of another account.</exception>
    public AgentState CreateOrLoad(CreateAgentRequest request)
    {
        var name = request.Name;
        if (string.IsNullOrEmpty(name))
        {
            throw new ArgumentException("An agent name is required.");
        }

        foreach (var grant in request.Items)
        {
            if (data.Items.Find(grant.ItemId) is null)
            {
                throw new ArgumentException($"The item {grant.ItemId} is not in the datapack.");
            }
        }

        var instanceId = ResolveInstance(request.InstanceId);
        var record = FindRecord(name);
        if (record is not null && registry.Get(record.ObjectId) is { } registered)
        {
            return registered;
        }

        var created = record is null;
        record ??= CreateRecord(name, request);
        if (world.FindPlayer(record.ObjectId) is not null)
        {
            throw new InvalidOperationException($"The character {name} is in the world already, and not as an agent.");
        }

        var player = loader.Load(record);
        DropStoredSummon(record.ObjectId, name);
        if (request.ClassId > 0 && player.ClassId != request.ClassId)
        {
            logger.LogWarning("RlBridge: character {Name} is class {Actual}, not the requested {Requested}; use a new name.", name, player.ClassId, request.ClassId);
        }

        var raised = RaiseLevel(player, request.Level);
        ClassSkillLearning.LearnClassSkills(player, data.Registries.ClassSkillTrees, world.SkillTable);
        if (created)
        {
            HandOut(player, request.Items);

            // The reference hands the items out and only then raises the level, which fills the vitals at the maximum the items make. The port raises the
            // level first, so a set that adds HP would leave the new character below its new maximum; the vitals are filled again here to match.
            if (raised)
            {
                player.CurrentHp = player.MaxHp;
                player.CurrentMp = player.MaxMp;
                player.CurrentCp = player.MaxCp;
            }
        }

        var agent = Spawn(player, instanceId, request.X, request.Y, request.Z);
        agent.Supplies = request.Items.Where(grant => grant.Consumable || grant.AutoShot).ToList();
        Resupply(agent);
        return agent;
    }

    /// <summary>
    /// Forgets the servitor that a previous session stored for the character, as the reference's <c>dropStoredSummons</c> does. The reference needs it because
    /// its summon condition refuses every summon while a stored row exists, and the row of a clientless agent is never removed by the enter-world code. The
    /// port's summon condition reads only the servitor out in the world, so no summon is blocked either way; the row is dropped so that the store holds only
    /// what is out, and an agent is never given a servitor it did not summon this session.
    /// </summary>
    private void DropStoredSummon(int objectId, string name)
    {
        if (store.FindSummon(objectId) is null)
        {
            return;
        }

        store.RemoveSummon(objectId);
        logger.LogInformation("RlBridge: dropped the stored servitor of {Name} so that it is not restored.", name);
    }

    /// <summary>
    /// Tops the agent's consumables back up to their counts, and turns its automatic shots on again: neither is kept by the store, so every load and every
    /// reset gives them again. The automatic shots are then used, so that the first attack has its shot.
    /// </summary>
    public void Resupply(AgentState agent)
    {
        var player = agent.Player;
        foreach (var grant in agent.Supplies)
        {
            if (data.Items.Find(grant.ItemId) is not { } template)
            {
                continue;
            }

            var missing = grant.Count - player.Inventory.GetItemCount(grant.ItemId);
            if (missing > 0)
            {
                player.Inventory.AddItem(template, missing);
            }

            if (grant.AutoShot)
            {
                player.AddAutoShot(grant.ItemId);
            }
        }

        player.UseAutoShots();
    }

    /// <summary>
    /// Hands out the items of a request to a character that is created. Each one is added with its count; the ones asked to be worn are put on, which takes
    /// the slot that the starting equipment held. An item that cannot be worn is kept, as the request names it.
    /// </summary>
    private void HandOut(Player player, IEnumerable<ItemGrant> grants)
    {
        foreach (var grant in grants)
        {
            var template = data.Items.Find(grant.ItemId)!;
            var item = player.Inventory.AddItem(template, Math.Max(1, grant.Count));
            if (grant.Equip)
            {
                player.Inventory.Equip(item);
            }
        }
    }

    /// <summary>
    /// Takes an agent out of the world and out of the registry, saving its place and vitals first. The character row stays, so the same name loads it again.
    /// A failed save is logged; the agent is removed all the same.
    /// </summary>
    public void Remove(AgentState agent)
    {
        var player = agent.Player;
        registry.Remove(agent.ObjectId);
        ai.Remove(player);
        try
        {
            loader.Save(player);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "RlBridge: agent {ObjectId} could not be saved when it was removed.", agent.ObjectId);
        }

        player.DecayMe();
    }

    /// <summary>
    /// The character row of an agent with the name, under the agent account, or null when there is none. The comparison ignores case, as the database does.
    /// </summary>
    private CharacterRecord? FindRecord(string name) =>
        store.ListByAccount(config.AgentAccount).FirstOrDefault(record => string.Equals(record.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Creates the row of a new character under the agent account, with the starting values of the port, and reads it back.</summary>
    private CharacterRecord CreateRecord(string name, CreateAgentRequest request)
    {
        // An agent is made of any class of the datapack, a second profession included, as the reference makes it; a client's creation keeps the base classes.
        var refusal = creation.Create(config.AgentAccount, new CharacterCreationRequest(name, request.Female, request.ClassId, 0, 0, 0), forAgent: true);
        if (refusal is not null)
        {
            throw new ArgumentException($"The character {name} could not be created: {refusal}.");
        }

        return FindRecord(name) ?? throw new InvalidOperationException($"The character {name} was created but cannot be read back.");
    }

    /// <summary>
    /// Raises the character to the requested level, with its experience set to the level's amount and its vitals full. A level is never lowered, so a
    /// character that went past it while it trained keeps its progress.
    /// </summary>
    /// <returns>True when the level was raised, which is when the vitals are filled.</returns>
    private bool RaiseLevel(Player player, int level)
    {
        if (level <= player.Level)
        {
            return false;
        }

        var target = Math.Min(level, data.Experience.MaxLevel - 1);
        player.RaiseTo(target, data.Experience.ExpForLevel(target));
        player.CurrentHp = player.MaxHp;
        player.CurrentMp = player.MaxMp;
        player.CurrentCp = player.MaxCp;
        return true;
    }

    /// <summary>
    /// Puts the character into the world and registers it as an agent. A request that names no point places it where it stands, which is the point it left
    /// the world at.
    /// </summary>
    private AgentState Spawn(Player player, int instanceId, int x, int y, int z)
    {
        var useStored = x == 0 && y == 0;
        var spawnX = useStored ? player.X : x;
        var spawnY = useStored ? player.Y : y;
        var spawnZ = useStored ? player.Z : z;
        var heading = player.Heading;

        player.SpawnMe(spawnX, spawnY, spawnZ, instanceId);
        ai.Add(player);
        var agent = new AgentState(player, spawnX, spawnY, spawnZ, heading, instanceId);
        registry.Add(agent);
        logger.LogInformation("RlBridge: agent {Name} ({ObjectId}) is in the world.", player.Name, player.ObjectId);
        return agent;
    }

    /// <summary>Only an instance that exists is used; any other id means the shared world.</summary>
    private int ResolveInstance(int instanceId) =>
        instanceId > WorldRegistry.UniverseInstanceId && instances.Find(instanceId) is not null ? instanceId : WorldRegistry.UniverseInstanceId;
}
