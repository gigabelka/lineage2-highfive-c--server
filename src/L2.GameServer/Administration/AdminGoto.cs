#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminGoto.java (the named places, the character and the NPC fallback)
// (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using L2.GameServer.World;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//goto name</c> moves the administrator to a named place, to a character, or to an NPC that is in the world. The place names are the reference's, with
/// their spaces removed, so <c>//goto primeval isle</c> and <c>//goto primevalisle</c> both work.
/// </summary>
/// <remarks>
/// The reference's fallback asks <c>admin_list_positions</c> for a spawn point of an NPC, which the sandbox does not have. The port finds an NPC that is already
/// spawned instead, which is what a sandbox lets an administrator visit.
/// </remarks>
public sealed class AdminGoto(WorldRegistry world) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_goto"];

    private static readonly Dictionary<string, Location> Places = new(StringComparer.OrdinalIgnoreCase)
    {
        ["gludio"] = new Location(-14225, 123540, -3121),
        ["gludin"] = new Location(-83063, 150791, -3133),
        ["giran"] = new Location(82698, 148638, -3473),
        ["giranharbor"] = new Location(47938, 186864, -3420),
        ["dion"] = new Location(18748, 145437, -3132),
        ["hunter"] = new Location(116589, 76268, -2734),
        ["huntervillage"] = new Location(116589, 76268, -2734),
        ["hunters"] = new Location(116589, 76268, -2734),
        ["huntersvillage"] = new Location(116589, 76268, -2734),
        ["oren"] = new Location(82321, 55139, -1529),
        ["aden"] = new Location(147450, 27064, -2208),
        ["ti"] = new Location(-82687, 243157, -3734),
        ["talkingisland"] = new Location(-82687, 243157, -3734),
        ["dwarf"] = new Location(116551, -182493, -1525),
        ["dwarfvillage"] = new Location(116551, -182493, -1525),
        ["dwarven"] = new Location(116551, -182493, -1525),
        ["dwarvenvillage"] = new Location(116551, -182493, -1525),
        ["orc"] = new Location(-44211, -113521, -241),
        ["orcvillage"] = new Location(-44211, -113521, -241),
        ["de"] = new Location(12428, 16551, -4588),
        ["delf"] = new Location(12428, 16551, -4588),
        ["darkelf"] = new Location(12428, 16551, -4588),
        ["darkelfvillage"] = new Location(12428, 16551, -4588),
        ["darkelven"] = new Location(12428, 16551, -4588),
        ["darkelvenvillage"] = new Location(12428, 16551, -4588),
        ["elf"] = new Location(45873, 49288, -3064),
        ["elfvillage"] = new Location(45873, 49288, -3064),
        ["elven"] = new Location(45873, 49288, -3064),
        ["elvenvillage"] = new Location(45873, 49288, -3064),
        ["kamael"] = new Location(-116934, 46616, 368),
        ["kamaelvillage"] = new Location(-116934, 46616, 368),
        ["floran"] = new Location(17144, 170156, -3502),
        ["heine"] = new Location(111115, 219017, -3547),
        ["rune"] = new Location(44070, -50243, -796),
        ["runeharbor"] = new Location(36839, -38435, -3640),
        ["goddard"] = new Location(147725, -56517, -2780),
        ["sc"] = new Location(87358, -141982, -1341),
        ["schuttgart"] = new Location(87358, -141982, -1341),
        ["arena"] = new Location(12312, 182752, -3558),
        ["racetrack"] = new Location(12312, 182752, -3558),
        ["racetrackarena"] = new Location(12312, 182752, -3558),
        ["gludioarena"] = new Location(12312, 182752, -3558),
        ["gludinarena"] = new Location(-86979, 142402, -3643),
        ["giranarena"] = new Location(73890, 142656, -3778),
        ["coliseum"] = new Location(147451, 46728, -3410),
        ["coloseum"] = new Location(147451, 46728, -3410),
        ["gm"] = new Location(-114542, -251005, -2992),
        ["gmroom"] = new Location(-114542, -251005, -2992),
        ["misc"] = new Location(-113360, -244676, -15536),
        ["jail"] = new Location(80151, -15445, -1805),
        ["fg"] = new Location(188611, 20588, -3696),
        ["forbiddengateway"] = new Location(188611, 20588, -3696),
        ["cemetary"] = new Location(167047, 20304, -3328),
        ["toi1"] = new Location(121685, 15749, -3852),
        ["toi2"] = new Location(114665, 12697, -3609),
        ["toi3"] = new Location(111249, 16031, -2127),
        ["toi4"] = new Location(114605, 19371, -645),
        ["toi5"] = new Location(117996, 16103, 843),
        ["toi6"] = new Location(114743, 19707, 1947),
        ["toi7"] = new Location(114552, 12354, 2957),
        ["toi8"] = new Location(110963, 16147, 3967),
        ["toi9"] = new Location(117356, 18462, 4977),
        ["toi10"] = new Location(118250, 15858, 5897),
        ["toi11"] = new Location(115824, 17242, 6760),
        ["toi12"] = new Location(113288, 14692, 7997),
        ["toi13"] = new Location(115322, 16756, 9007),
        ["valleyofsaints"] = new Location(65797, -71510, -3744),
        ["forestofthedead"] = new Location(52107, -54328, -3158),
        ["beastfarm"] = new Location(43805, -88010, -2780),
        ["hotsprings"] = new Location(144880, -113468, -2560),
        ["rainbowsprings"] = new Location(139997, -124860, -1896),
        ["ketra"] = new Location(146990, -67128, -3640),
        ["varka"] = new Location(125740, -40864, -3736),
        ["it"] = new Location(186699, -75915, -2826),
        ["imperialtomb"] = new Location(186699, -75915, -2826),
        ["pagan"] = new Location(36603, -51202, 712),
        ["pagantemple"] = new Location(36603, -51202, 712),
        ["denofevil"] = new Location(68693, -110438, -1946),
        ["mithrilmines"] = new Location(171946, -173352, 3440),
        ["pi"] = new Location(10468, -24569, -3650),
        ["primeval"] = new Location(10468, -24569, -3650),
        ["primevalisle"] = new Location(10468, -24569, -3650),
        ["primevalisland"] = new Location(10468, -24569, -3650),
        ["gracia"] = new Location(-186742, 244167, 2670),
        ["qa"] = new Location(-21610, 181594, -5734),
        ["queenant"] = new Location(-21610, 181594, -5734),
        ["antqueen"] = new Location(-21610, 181594, -5734),
        ["core"] = new Location(17723, 108915, -6493),
        ["orfen"] = new Location(55024, 17368, -5412),
        ["zaken"] = new Location(55312, 219168, -3223),
        ["baium"] = new Location(115213, 16623, 10080),
        ["antharas"] = new Location(183409, 114824, -8020),
        ["valakas"] = new Location(213896, -115436, -1644),
        ["teza"] = new Location(174238, -88011, -5115),
        ["tezza"] = new Location(174238, -88011, -5115),
        ["frintezza"] = new Location(174238, -88011, -5115),
        ["tiat"] = new Location(-247012, 251804, 4340),
        ["freya"] = new Location(114712, -114811, -11210),
    };

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (_, arguments) = AdminCommands.Split(command);
        if (arguments.Length == 0)
        {
            AdminCommands.Message(player, "Usage: //goto <place, character name or NPC id>");
            return false;
        }

        var name = string.Concat(arguments);
        if (Places.TryGetValue(name, out var place))
        {
            return Teleport(player, place.X, place.Y, place.Z, "the place");
        }

        if (AdminCommands.FindPlayer(world, name) is { } character)
        {
            return Teleport(player, character.X, character.Y, character.Z, character.Name);
        }

        var npc = int.TryParse(name, out var templateId)
            ? world.Objects.OfType<Npc>().FirstOrDefault(candidate => candidate.TemplateId == templateId)
            : world.Objects.OfType<Npc>().FirstOrDefault(candidate => string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));
        if (npc is not null)
        {
            return Teleport(player, npc.X, npc.Y, npc.Z, npc.Name);
        }

        AdminCommands.Message(player, $"There is no place, character or spawned NPC named {name}.");
        return false;
    }

    private static bool Teleport(Player admin, int x, int y, int z, string place)
    {
        try
        {
            admin.TeleportTo(x, y, z);
            AdminCommands.Message(admin, $"You have been teleported to {place}.");
            return true;
        }
        catch (ArgumentOutOfRangeException)
        {
            AdminCommands.Message(admin, "That destination is outside the map.");
            return false;
        }
    }
}
