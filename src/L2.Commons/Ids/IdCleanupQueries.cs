// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/managers/DatabaseIdManager.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.Commons.Ids;

/// <summary>
/// SQL of the reference server's <c>DatabaseIdManager</c>, copied verbatim from
/// <c>ref:java/org/l2jmobius/gameserver/managers/DatabaseIdManager.java</c>.
/// </summary>
/// <remarks>
/// Deliberate differences: the two wedding statements are not included (the wedding feature is
/// not ported), and the <c>?</c> placeholder of the expiration statements is written as
/// <c>@now</c> so that it binds as a named parameter.
/// </remarks>
internal static class IdCleanupQueries
{
    /// <summary>Orphan removal, run only when <c>DatabaseCleanUp</c> is enabled.</summary>
    internal static readonly string[] Cleanup =
    {
        "DELETE FROM account_gsdata WHERE account_gsdata.account_name NOT IN (SELECT account_name FROM characters)",
        "DELETE FROM character_contacts WHERE character_contacts.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_contacts WHERE character_contacts.contactId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_friends WHERE character_friends.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_friends WHERE character_friends.friendId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_hennas WHERE character_hennas.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_macroses WHERE character_macroses.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_quests WHERE character_quests.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_recipebook WHERE character_recipebook.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_recipeshoplist WHERE character_recipeshoplist.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_shortcuts WHERE character_shortcuts.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_skills WHERE character_skills.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_skills_save WHERE character_skills_save.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_subclasses WHERE character_subclasses.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_raid_points WHERE character_raid_points.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_instance_time WHERE character_instance_time.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM items WHERE items.owner_id NOT IN (SELECT charId FROM characters) AND items.owner_id NOT IN (SELECT clan_id FROM clan_data) AND items.owner_id != -1",
        "DELETE FROM items WHERE items.owner_id = -1 AND loc LIKE 'MAIL' AND loc_data NOT IN (SELECT messageId FROM messages WHERE senderId = -1)",
        "DELETE FROM item_auction_bid WHERE item_auction_bid.playerObjId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM item_attributes WHERE item_attributes.itemId NOT IN (SELECT object_id FROM items)",
        "DELETE FROM item_elementals WHERE item_elementals.itemId NOT IN (SELECT object_id FROM items)",
        "DELETE FROM cursed_weapons WHERE cursed_weapons.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM heroes WHERE heroes.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM olympiad_nobles WHERE olympiad_nobles.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM olympiad_nobles_eom WHERE olympiad_nobles_eom.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM pets WHERE pets.item_obj_id NOT IN (SELECT object_id FROM items)",
        "DELETE FROM seven_signs WHERE seven_signs.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM merchant_lease WHERE merchant_lease.player_id NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_reco_bonus WHERE character_reco_bonus.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM clan_data WHERE clan_data.leader_id NOT IN (SELECT charId FROM characters)",
        "DELETE FROM clan_data WHERE clan_data.clan_id NOT IN (SELECT clanid FROM characters)",
        "DELETE FROM olympiad_fights WHERE olympiad_fights.charOneId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM olympiad_fights WHERE olympiad_fights.charTwoId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM heroes_diary WHERE heroes_diary.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_offline_trade WHERE character_offline_trade.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_offline_trade_items WHERE character_offline_trade_items.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_offline_play WHERE character_offline_play.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_offline_play_group WHERE character_offline_play_group.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_offline_play_group WHERE character_offline_play_group.leaderId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_tpbookmark WHERE character_tpbookmark.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM character_variables WHERE character_variables.charId NOT IN (SELECT charId FROM characters)",
        "DELETE FROM clan_privs WHERE clan_privs.clan_id NOT IN (SELECT clan_id FROM clan_data)",
        "DELETE FROM clan_skills WHERE clan_skills.clan_id NOT IN (SELECT clan_id FROM clan_data)",
        "DELETE FROM clan_subpledges WHERE clan_subpledges.clan_id NOT IN (SELECT clan_id FROM clan_data)",
        "DELETE FROM clan_wars WHERE clan_wars.clan1 NOT IN (SELECT clan_id FROM clan_data)",
        "DELETE FROM clan_wars WHERE clan_wars.clan2 NOT IN (SELECT clan_id FROM clan_data)",
        "DELETE FROM clanhall_functions WHERE clanhall_functions.hall_id NOT IN (SELECT id FROM clanhall WHERE ownerId <> 0 union all SELECT clanHallId FROM siegable_clanhall WHERE ownerId <> 0)",
        "DELETE FROM siege_clans WHERE siege_clans.clan_id NOT IN (SELECT clan_id FROM clan_data)",
        "DELETE FROM clan_notices WHERE clan_notices.clan_id NOT IN (SELECT clan_id FROM clan_data)",
        "DELETE FROM auction_bid WHERE auction_bid.bidderId NOT IN (SELECT clan_id FROM clan_data)",
        "DELETE FROM forums WHERE forums.forum_owner_id NOT IN (SELECT clan_id FROM clan_data) AND forums.forum_parent=2",
        "DELETE FROM forums WHERE forums.forum_owner_id NOT IN (SELECT charId FROM characters) AND forums.forum_parent=3",
        "DELETE FROM posts WHERE posts.post_forum_id NOT IN (SELECT forum_id FROM forums)",
        "DELETE FROM topic WHERE topic.topic_forum_id NOT IN (SELECT forum_id FROM forums)"
    };

    /// <summary>Reference rows that point to a deleted owner are reset to a consistent state.</summary>
    internal static readonly string[] Update =
    {
        "UPDATE clan_data SET auction_bid_at = 0 WHERE auction_bid_at NOT IN (SELECT auctionId FROM auction_bid)",
        "UPDATE clan_data SET new_leader_id = 0 WHERE new_leader_id <> 0 AND new_leader_id NOT IN (SELECT charId FROM characters)",
        "UPDATE clan_subpledges SET leader_id=0 WHERE clan_subpledges.leader_id NOT IN (SELECT charId FROM characters) AND leader_id > 0",
        "UPDATE castle SET taxpercent=0 WHERE castle.id NOT IN (SELECT hasCastle FROM clan_data)",
        "UPDATE characters SET clanid=0, clan_privs=0, wantspeace=0, subpledge=0, lvl_joined_academy=0, apprentice=0, sponsor=0, clan_join_expiry_time=0, clan_create_expiry_time=0 WHERE characters.clanid > 0 AND characters.clanid NOT IN (SELECT clan_id FROM clan_data)",
        "UPDATE clanhall SET ownerId=0, paidUntil=0, paid=0 WHERE clanhall.ownerId NOT IN (SELECT clan_id FROM clan_data)",
        "UPDATE fort SET owner=0 WHERE owner NOT IN (SELECT clan_id FROM clan_data)"
    };

    /// <summary>Every character is offline after a restart.</summary>
    internal const string UpdateCharacterStatus = "UPDATE characters SET online = 0";

    /// <summary>Expired instance timers and restorable buff saves. Bound to <c>@now</c>, Unix time in milliseconds.</summary>
    internal static readonly string[] Expiration =
    {
        "DELETE FROM character_instance_time WHERE time <= @now",
        "DELETE FROM character_skills_save WHERE restore_type = 1 AND systime <= @now"
    };

    /// <summary>Scans whose results are the ids already in use. Each returns one <c>int</c> column.</summary>
    internal static readonly string[] UsedIdScans =
    {
        "SELECT charId FROM characters",
        "SELECT object_id FROM items",
        "SELECT clan_id FROM clan_data",
        "SELECT object_id FROM itemsonground",
        "SELECT messageId FROM messages"
    };
}
