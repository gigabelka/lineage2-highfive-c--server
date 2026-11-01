#nullable enable
namespace L2.GameServer.Handlers;

/// <summary>
/// The chat channels of the client's <c>Say2</c> packet, with the identifiers the client writes. The values are the protocol's; the names follow the
/// reference's enumeration. A type the port does not know is refused by the packet, as the reference refuses it.
/// </summary>
public enum ChatType
{
    General = 0,
    Shout = 1,
    Whisper = 2,
    Party = 3,
    Clan = 4,
    Gm = 5,
    PetitionPlayer = 6,
    PetitionGm = 7,
    Trade = 8,
    Alliance = 9,
    Announcement = 10,
    Boat = 11,
    Friend = 12,
    MsnChat = 13,
    PartyMatchRoom = 14,
    PartyRoomCommander = 15,
    PartyRoomAll = 16,
    HeroVoice = 17,
    CriticalAnnounce = 18,
    ScreenAnnounce = 19,
    Battlefield = 20,
    MpccRoom = 21,
    NpcGeneral = 22,
    NpcShout = 23,
}
