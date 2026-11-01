#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/groups/Party.java and java/org/l2jmobius/gameserver/entity/groups/AbstractPlayerGroup.java (the members, the leader, the level, the loot rule and its vote, the choice of the looter, and the split of the adena and the experience). The packets, the command channel, the dimensional rift, the duel, the festival, the vitality and the position broadcast are not ported; see docs/party.md (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Scheduling;
using L2.Commons.Util;
using L2.GameServer.Actors;
using L2.GameServer.World;

namespace L2.GameServer.Groups;

/// <summary>
/// A party: up to nine players with one leader, one loot rule, and the experience of the kills they make together. A party is made with its
/// leader as the first member, and it disperses when no member is left. The party reports what happens to <see cref="Notified"/>; it sends no
/// packets itself.
/// </summary>
public sealed class Party
{
    /// <summary>The most members a party holds. The reference's join request refuses the tenth member, and the party refuses it too.</summary>
    public const int MaxMembers = 9;

    /// <summary>How long a loot-change request waits for the answers of the members before it fails.</summary>
    public static readonly TimeSpan LootChangeTimeout = TimeSpan.FromSeconds(15);

    private readonly object _gate = new();
    private readonly List<Player> _members = [];
    private readonly PartySettings _settings;
    private readonly IScheduler _scheduler;
    private PartyDistributionType _distributionType;
    private PartyDistributionType? _requestedDistributionType;
    private HashSet<int>? _lootChangeAnswers;
    private IScheduledTask? _lootChangeTimeout;
    private int _level;
    private int _lastLooterIndex;
    private bool _disbanding;

    /// <summary>Makes a party with <paramref name="leader"/> as its only member, and sets the leader's party to it.</summary>
    /// <param name="leader">The leader, who is the first member.</param>
    /// <param name="distributionType">The loot rule at the start.</param>
    /// <param name="settings">The party settings.</param>
    /// <param name="scheduler">Runs the timeout of a loot-change request.</param>
    /// <exception cref="InvalidOperationException">The leader is in a party already.</exception>
    public Party(Player leader, PartyDistributionType distributionType, PartySettings settings, IScheduler scheduler)
    {
        if (leader.IsInParty)
        {
            throw new InvalidOperationException("The leader is in a party already.");
        }

        _members.Add(leader);
        _level = leader.Level;
        _distributionType = distributionType;
        _settings = settings;
        _scheduler = scheduler;
        leader.Party = this;
    }

    /// <summary>What happened in the party. The client layer listens here and sends the messages and the packets.</summary>
    public event Action<PartyNotice>? Notified;

    /// <summary>A copy of the member list, in order: the leader first.</summary>
    public IReadOnlyList<Player> Members
    {
        get
        {
            lock (_gate)
            {
                return _members.ToArray();
            }
        }
    }

    /// <summary>The number of members.</summary>
    public int MemberCount
    {
        get
        {
            lock (_gate)
            {
                return _members.Count;
            }
        }
    }

    /// <summary>The leader, the first member, or null when the party has no members.</summary>
    public Player? Leader
    {
        get
        {
            lock (_gate)
            {
                return _members.Count > 0 ? _members[0] : null;
            }
        }
    }

    /// <summary>The level of the party: the highest level among its members, raised when a member joins and lowered when one leaves.</summary>
    public int Level
    {
        get
        {
            lock (_gate)
            {
                return _level;
            }
        }
    }

    /// <summary>The loot rule in force.</summary>
    public PartyDistributionType DistributionType
    {
        get
        {
            lock (_gate)
            {
                return _distributionType;
            }
        }
    }

    /// <summary>True while a loot-change request waits for the answers of the members.</summary>
    public bool IsLootChangePending
    {
        get
        {
            lock (_gate)
            {
                return _requestedDistributionType is not null;
            }
        }
    }

    /// <summary>True when the player is a member of this party.</summary>
    public bool Contains(Player player)
    {
        lock (_gate)
        {
            return _members.Contains(player);
        }
    }

    /// <summary>True when the player is the leader of this party.</summary>
    public bool IsLeader(Player? player)
    {
        lock (_gate)
        {
            return player is not null && _members.Count > 0 && ReferenceEquals(_members[0], player);
        }
    }

    /// <summary>The member with this name, ignoring case, or null when there is none.</summary>
    public Player? FindMember(string name)
    {
        lock (_gate)
        {
            return _members.Find(member => string.Equals(member.Name, name, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>
    /// Adds a member at the end of the list. A player who is in a party already, a player who is a member already, and a tenth member are
    /// refused. A loot-change request that waits for answers fails, as the reference fails it when someone joins.
    /// </summary>
    /// <returns>True when the player joined.</returns>
    public bool AddMember(Player player)
    {
        lock (_gate)
        {
            if (_disbanding || _members.Contains(player) || player.IsInParty || _members.Count >= MaxMembers)
            {
                return false;
            }

            FinishLootChange(success: false);
            _members.Add(player);
            player.Party = this;
            _level = Math.Max(_level, player.Level);
            Notify(new PartyNotice(PartyNoticeKind.MemberJoined, player));
            return true;
        }
    }

    /// <summary>
    /// Removes a member. A leader who leaves a party of three or more is replaced by the next member only when the leader rule allows it, or
    /// when the leader disconnected; otherwise the party disperses. A party of two disperses when either member goes.
    /// </summary>
    public void RemoveMember(Player player, PartyLeaveReason reason)
    {
        lock (_gate)
        {
            if (!_members.Contains(player))
            {
                return;
            }

            var wasLeader = ReferenceEquals(_members[0], player);
            if (!_disbanding && (_members.Count == 2 || (wasLeader && !_settings.AltLeavePartyLeader && reason != PartyLeaveReason.Disconnected)))
            {
                Disband();
                return;
            }

            _members.Remove(player);
            player.Party = null;
            RecalculateLevel();
            switch (reason)
            {
                case PartyLeaveReason.Expelled:
                    Notify(new PartyNotice(PartyNoticeKind.MemberExpelled, player));
                    break;
                case PartyLeaveReason.Left:
                    Notify(new PartyNotice(PartyNoticeKind.MemberLeft, player));
                    break;
                case PartyLeaveReason.Disconnected:
                    Notify(new PartyNotice(PartyNoticeKind.MemberDisconnected, player));
                    break;
            }

            // While the party disperses, no new leader is chosen. The reference does choose one with the leader rule on; this port does not.
            if (wasLeader && !_disbanding && _members.Count > 1 && (_settings.AltLeavePartyLeader || reason == PartyLeaveReason.Disconnected))
            {
                Notify(new PartyNotice(PartyNoticeKind.LeaderChanged, _members[0]));
            }
            else if (_members.Count == 1)
            {
                // A party of one is no party: the last member leaves it too.
                var last = _members[0];
                _members.Clear();
                last.Party = null;
                ForgetLootChange();
            }
        }
    }

    /// <summary>Disperses the party. Every member is told first, and then each one leaves it.</summary>
    public void Disband()
    {
        lock (_gate)
        {
            if (_disbanding)
            {
                return;
            }

            _disbanding = true;
            Notify(new PartyNotice(PartyNoticeKind.Disbanded));
            foreach (var member in _members.ToArray())
            {
                RemoveMember(member, PartyLeaveReason.None);
            }
        }
    }

    /// <summary>
    /// Makes a member the leader. The two swap places in the list, so the old leader takes the place of the new one.
    /// A player who is not a member, and the leader itself, are refused.
    /// </summary>
    /// <returns>True when the leader changed.</returns>
    public bool SetLeader(Player player)
    {
        lock (_gate)
        {
            var index = _members.IndexOf(player);
            if (index <= 0)
            {
                return false;
            }

            (_members[0], _members[index]) = (_members[index], _members[0]);
            Notify(new PartyNotice(PartyNoticeKind.LeaderChanged, player));
            return true;
        }
    }

    /// <summary>
    /// Asks the members to approve a loot rule. The request passes when every member but the leader answers yes within
    /// <see cref="LootChangeTimeout"/>, and fails on any refusal or on the timeout. A second request while one is pending is refused.
    /// </summary>
    /// <returns>True when the request was made.</returns>
    public bool RequestLootChange(PartyDistributionType distributionType)
    {
        lock (_gate)
        {
            if (_requestedDistributionType is not null || _members.Count == 0)
            {
                return false;
            }

            _requestedDistributionType = distributionType;
            _lootChangeAnswers = new HashSet<int>();
            _lootChangeTimeout = _scheduler.Schedule(OnLootChangeTimeout, LootChangeTimeout);
            Notify(new PartyNotice(PartyNoticeKind.LootChangeRequested, _members[0], distributionType));
            return true;
        }
    }

    /// <summary>
    /// Records a member's answer to the pending loot-change request. A refusal fails it. The approval of every member but the leader passes it.
    /// An answer from a player who is not a member, or a second answer from a member, is ignored; the reference counts an answer from a player
    /// outside the party, which this port does not.
    /// </summary>
    public void AnswerLootChange(Player member, bool approve)
    {
        lock (_gate)
        {
            if (_requestedDistributionType is null || _lootChangeAnswers is null || !_members.Contains(member) || _lootChangeAnswers.Contains(member.ObjectId))
            {
                return;
            }

            if (!approve)
            {
                FinishLootChange(success: false);
                return;
            }

            _lootChangeAnswers.Add(member.ObjectId);
            if (_lootChangeAnswers.Count >= _members.Count - 1)
            {
                FinishLootChange(success: true);
            }
        }
    }

    /// <summary>
    /// The member who takes an item under the loot rule in force, or <paramref name="referencePlayer"/> when no rule gives it to a member.
    /// A spoil goes to the sweeper unless the rule includes spoil. A member takes an item only when it has room for it and it is in range of
    /// <paramref name="target"/>. The caller adds the item to the chosen player.
    /// </summary>
    /// <param name="referencePlayer">The player who picked the item up, or who killed the monster it dropped from.</param>
    /// <param name="itemId">The item.</param>
    /// <param name="spoil">True for an item taken by a sweeper.</param>
    /// <param name="target">The object the range is measured from: the monster for a drop, the reference player for a pick-up.</param>
    /// <param name="hasRoomFor">Whether the member can carry one more of the item.</param>
    public Player ChooseLooter(Player referencePlayer, int itemId, bool spoil, WorldObject target, Func<Player, int, bool> hasRoomFor)
    {
        lock (_gate)
        {
            Player? looter = _distributionType switch
            {
                PartyDistributionType.Random when !spoil => RandomMember(itemId, target, hasRoomFor),
                PartyDistributionType.RandomIncludingSpoil => RandomMember(itemId, target, hasRoomFor),
                PartyDistributionType.ByTurn when !spoil => NextLooter(itemId, target, hasRoomFor),
                PartyDistributionType.ByTurnIncludingSpoil => NextLooter(itemId, target, hasRoomFor),
                _ => null,
            };
            return looter ?? referencePlayer;
        }
    }

    /// <summary>The members in range of <paramref name="target"/>, in list order.</summary>
    public IReadOnlyList<Player> MembersInRange(WorldObject target) =>
        Members.Where(member => WorldRange.IsInRange(_settings.AltPartyRange, target, member)).ToList();

    /// <summary>
    /// The adena of a kill of <paramref name="target"/>, split among the members in range. The remainder goes one each from a random member, so the
    /// random number is drawn only when there is a remainder.
    /// </summary>
    public IReadOnlyList<PartyAdenaShare> DistributeAdena(long adena, WorldObject target)
    {
        var eligible = MembersInRange(target);
        if (eligible.Count == 0 || adena <= 0)
        {
            return [];
        }

        var startIndex = adena % eligible.Count > 0 ? Rnd.Get(eligible.Count) : 0;
        return PartyRewards.SplitAdena(eligible, adena, startIndex);
    }

    /// <summary>
    /// The experience and the SP of one kill of <paramref name="target"/>, shared by the members who took part in it. The bonus and the cutoff are
    /// the party's; the caller adds each share to its member. See <see cref="PartyRewards.SplitExpAndSp"/>.
    /// </summary>
    /// <param name="xpReward">The experience of the kill, before the party bonus.</param>
    /// <param name="spReward">The SP of the kill, before the party bonus.</param>
    /// <param name="rewarded">The members who took part in the kill.</param>
    /// <param name="topLevel">The highest level among them.</param>
    /// <param name="target">The monster the kill was made on.</param>
    public IReadOnlyList<PartyExpShare> DistributeExpAndSp(double xpReward, double spReward, IReadOnlyList<Player> rewarded, int topLevel, WorldObject target) =>
        PartyRewards.SplitExpAndSp(xpReward, spReward, rewarded, topLevel, target.InstanceId, _settings);

    private Player? RandomMember(int itemId, WorldObject target, Func<Player, int, bool> hasRoomFor)
    {
        var available = _members
            .Where(member => hasRoomFor(member, itemId) && WorldRange.IsInRange(_settings.AltPartyRange, target, member))
            .ToList();
        return available.Count > 0 ? available[Rnd.Get(available.Count)] : null;
    }

    /// <summary>The next member in list order after the last looter, skipping any member who cannot take the item. One full round at most.</summary>
    private Player? NextLooter(int itemId, WorldObject target, Func<Player, int, bool> hasRoomFor)
    {
        for (var i = 0; i < _members.Count; i++)
        {
            if (++_lastLooterIndex >= _members.Count)
            {
                _lastLooterIndex = 0;
            }

            var member = _members[_lastLooterIndex];
            if (hasRoomFor(member, itemId) && WorldRange.IsInRange(_settings.AltPartyRange, target, member))
            {
                return member;
            }
        }

        return null;
    }

    private void OnLootChangeTimeout()
    {
        lock (_gate)
        {
            FinishLootChange(success: false);
        }
    }

    /// <summary>Ends the pending loot-change request and tells the members the outcome. Does nothing when no request is pending.</summary>
    private void FinishLootChange(bool success)
    {
        if (_requestedDistributionType is not { } requested)
        {
            return;
        }

        ForgetLootChange();
        if (success)
        {
            _distributionType = requested;
            Notify(new PartyNotice(PartyNoticeKind.LootChanged, Distribution: requested));
        }
        else
        {
            Notify(new PartyNotice(PartyNoticeKind.LootChangeCancelled, Distribution: requested));
        }
    }

    /// <summary>Drops the pending loot-change request without a notice: its timeout is cancelled and its answers are discarded.</summary>
    private void ForgetLootChange()
    {
        _lootChangeTimeout?.Cancel();
        _lootChangeTimeout = null;
        _lootChangeAnswers = null;
        _requestedDistributionType = null;
    }

    private void RecalculateLevel() => _level = _members.Count == 0 ? 0 : _members.Max(member => member.Level);

    private void Notify(PartyNotice notice) => Notified?.Invoke(notice);
}
