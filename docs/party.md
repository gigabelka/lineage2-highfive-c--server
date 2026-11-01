# Party

This page covers M6b: the party object, its members and leader, its loot rule and the vote that changes it, the rewards of a kill that a
party shares, and the party-scoped affect scope. The reference's code is `ref:java/.../entity/groups/Party.java` and
`ref:java/.../entity/groups/AbstractPlayerGroup.java`. Where the code and the reference's group documentation disagree, the code is
followed.

The party is not a packet handler. It holds its members and decides what they get, and it reports each change to a listener as a
`PartyNotice`. The client layer that turns a notice into a system message or a packet is not written yet (see
[What is not here](#what-is-not-here)).

## The party

`Party` (`src/L2.GameServer/Groups/Party.cs`) is made with its leader as the first member, and it sets the leader's `Player.Party` to
itself. The leader is the first member in the list, and every rule below uses that order.

- **Members.** Up to `Party.MaxMembers` (nine). A player who is already a member, a player who is in another party, and a tenth member are
  refused. The reference refuses the tenth member in its join request; the port refuses it in the party, so no request can exceed it.
- **Level.** The highest level among the members. It rises when a member joins and falls when the highest member leaves; it is not
  recomputed on a join.
- **Leaving.** `RemoveMember` takes a `PartyLeaveReason`: `Expelled`, `Left`, `Disconnected`, or `None` when the party disperses.
  - A party of two disperses when either member goes.
  - A leader who leaves a larger party disperses it, unless `AltLeavePartyLeader` is on, when the next member becomes the leader.
  - A disconnected leader is replaced even when the leader rule is off, unless the party is of two.
  - The last member of a party that is dispersing leaves it too. A party of one is no party.
- **Dispersal.** `Disband` reports `Disbanded` first, then every member leaves. A dispersed party takes no member again.
- **Leader change.** `SetLeader` swaps the new leader with the old one, so the old leader takes the new one's place in the list. A player
  who is not a member, and the leader itself, are refused.
- **Name lookup.** `FindMember` matches a name ignoring case, as `getPlayerByName` does.

## Notices

Every change is reported to `Party.Notified` as a `PartyNotice`: `MemberJoined`, `MemberLeft`, `MemberExpelled`, `MemberDisconnected`,
`LeaderChanged`, `Disbanded`, `LootChangeRequested`, `LootChangeCancelled` and `LootChanged`. A notice names its subject, the player it is
about, and the loot rule for the loot notices. The listener is called while the party holds its lock, so a listener must not wait for
another thread that calls into the party.

## The loot

`PartyDistributionType` has the reference's five rules: `FindersKeepers`, `Random`, `RandomIncludingSpoil`, `ByTurn` and
`ByTurnIncludingSpoil`. A spoil is the loot a sweeper takes; the two "including spoil" rules give it to a member too.

`ChooseLooter(referencePlayer, itemId, spoil, target, hasRoomFor)` returns the player who takes the item:

- `FindersKeepers` gives it to the reference player, who picked it up or killed the monster.
- `Random` picks at random among the members with room for the item and in range of the target. A spoil stays with the sweeper.
- `RandomIncludingSpoil` is `Random` with the spoil included.
- `ByTurn` moves to the next member in the list after the last looter, skipping a member without room or out of range, and making at
  most one full round. The first looter after the leader is the second member. A spoil stays with the sweeper and does not move the turn.
- `ByTurnIncludingSpoil` is `ByTurn` with the spoil included.

When no member can take the item, the reference player keeps it. The caller adds the item to the chosen player; the inventory that holds
it is M9a.

**The vote.** `RequestLootChange(rule)` asks the members to approve a new rule. Every member but the leader must answer yes within
`Party.LootChangeTimeout` (15 seconds). A refusal fails the request, and so does the timeout. A second request while one is pending is
refused. A member who joins cancels a pending request with a notice, and a request is dropped without a notice when the party disperses.

The vote differs from the reference in one respect. An answer from a player who is not a member does not count, and a second answer from a
member is ignored. The reference counts any answer.

## The adena

`DistributeAdena(adena, target)` gives the adena to the members in range of the target, split evenly. The remainder goes one each to the
members, from a random member onwards; the random number is drawn only when there is a remainder. A member whose share is zero is left
out. The caller adds each share to its member's inventory.

## The experience and the SP

`DistributeExpAndSp(xpReward, spReward, rewarded, topLevel, target)` gives each member who took part in the kill its share. The steps are the
reference's, in `Party.distributeXpAndSp` and its helpers:

1. The **cutoff** decides which members are valid (`PartyRewards.ValidMembers`). The methods are `None`, `Auto`, `Level`,
   `Percentage` and `HighFive`, read from `PartyXpCutoffMethod`. `Level`, `Percentage` and `Auto` look at the instance of the kill and
   `Auto` takes all the members when only one took part. The valid members are the only ones who share.
2. The **bonus** of the party is taken by the number of valid members (`PartyRewards.ExpBonus` and `SpBonus`). The table is 1.00 for one
   member, 1.10 to 1.50 for two to six members, and 2.00, 2.10 and 2.20 for seven to nine. From two members on it is multiplied by the party
   rate, `RatePartyXp` or `RatePartySp`.
3. Each valid member gets the reward times the bonus times its squared level over the sum of the squared levels of the valid members.
   A dead member gets nothing, but its squared level still counts in the sum, as in the reference.
4. The **class multipliers** of the member's class scale its share (`ClassBalance`). For `HighFive`, the member's level gap to the top
   level decides a percentage of the share from `PartyXpCutoffGaps` and `PartyXpCutoffGapPercent`. A member whose gap is in no listed gap
   gets nothing.

The share of the experience is rounded with the reference's `Math.round`, and the SP is not rounded. The result is a list of
`PartyExpShare`; the caller adds each share to its member, which is the player's experience and level, not ported yet.

The shipped `Rates.ini` sets `RatePartyXp = 0`. With that value a party of two or more shares no experience, and the SP is shared as
usual. The port keeps the shipped value, so that the behaviour is the reference's, and the test
`PartyConfigTests` records it.

## The party-scoped affect scope

`PartyScope.Targets(caster, origin, range)` gives the players that a skill with the affect scope `PARTY` reaches. It is the reference's
`NpcBufferAI` case for `PARTY`, the only code that reads the scope: the living members of the caster's party in range of the origin, or the
caster alone when it has no party and is alive and in range.

`PARTY_PLEDGE` is declared by the reference and read nowhere. The port has no code for it, so a skill that names it has no targets from this
function. PLAN.md asked for both scopes; the reference gives behaviour only for the first. The reference's party-and-clan target is the
target type `PARTY_CLAN`, which M6c implements in `Skills/Targets/PartyTargets.cs`: the caster, and the players in range that share its
party or its clan, with their summons.

## Range

`WorldRange.IsInRange(range, origin, other)` is the reference's `LocationUtil.checkIfInRange` with the height counted: the distance in three
dimensions between the two objects must be at most the range plus the collision radius of each creature. Objects in different instances are
never in range of each other. The party uses the range `AltPartyRange` (1,500 in the shipped file).

## Settings

`PartySettings` (`src/L2.GameServer/Groups/PartySettings.cs`) reads the party keys of `Player.ini` and the two rates of `Rates.ini`:

| Key | File | Shipped | Reference default | Meaning |
|---|---|---|---|---|
| `AltPartyRange` | `Player.ini` | 1500 | 1500 | The range of a shared kill or drop. |
| `AltLeavePartyLeader` | `Player.ini` | False | False | A leader who leaves hands the party to the next member. |
| `PartyXpCutoffMethod` | `Player.ini` | `level` | `LEVEL` | The cutoff method: `none`, `auto`, `level`, `percentage` or `highfive`. |
| `PartyXpCutoffPercent` | `Player.ini` | 3.0 | 3 | The threshold of `percentage`. |
| `PartyXpCutoffLevel` | `Player.ini` | 20 | 20 | The level difference of `level`. |
| `PartyXpCutoffGaps` | `Player.ini` | `0,9;10,14;15,99` | the same | The level gaps of `highfive`. |
| `PartyXpCutoffGapPercent` | `Player.ini` | `100;30;0` | the same | The share, in per cent, of each gap. |
| `RatePartyXp` | `Rates.ini` | 0 | 1 | The party experience rate. |
| `RatePartySp` | `Rates.ini` | 1 | 1 | The party SP rate. |

The gap list and the percentage list must have the same length; the reader refuses a file where they differ, and it refuses a method name
it does not know. The settings are held by the world registry (`WorldRegistry.Parties`), as the skill settings are.

## Deviations from the reference

- While a party disperses, no new leader is chosen, even with `AltLeavePartyLeader` on. The reference announces a new leader during the
  dispersal; the port does not.
- An answer to a loot change from a player outside the party does not count (see [The loot](#the-loot)).
- The party refuses a tenth member and a member of another party (see [The party](#the-party)).
- A leader who is in a party already cannot make another party; the constructor throws `InvalidOperationException`.

## What is not here

Each item is named with the milestone that owns it, or with the reason it has none in PLAN.md.

- **The packets** of the party: the window of the members, the messages, the looting packets and the position broadcast every 12 seconds.
  They turn the notices into the client's messages. PLAN.md gives no milestone for them; they come with the client layer of the
  invitations and the party requests.
- **The requests** that form a party and bring a player into it: the invitation, its answer, the expulsion, the withdrawal. `FormParty` of the
  bridge (M8) builds the party directly.
- **The item and the adena into the inventory** of the looter: `addItem` and `addAdena` need the inventory (M9a).
- **The experience and the level-up** of a member: `addExpAndSp`, the level, and the experience table of the player templates. PLAN.md gives
  them no milestone of their own.
- **The servitor's penalty** on the experience share is the servitor's `expMultiplier`, which the member's share is scaled by (M10a). A member with no servitor has one.
- **The vitality** of the members, and the party damage that the vitality reads (`getVitalityPoints`, `updateVitalityPoints`). The vitality
  system is not in PLAN.md.
- **The premium rates.** The shipped `Custom/PremiumSystem.ini` disables the premium system, so no member has the premium status; the port
  has no premium rate.
- **The command channel, the dimensional rift, the duel, the festival and the party-match rooms.** Each is a separate subsystem, and none is
  in scope. Their hooks in `removePartyMember` and `addPartyMember` are left out with them.
- **Abort of a channelling on leaving**: channelling is not ported yet; a cast of a channelled skill is refused (see [skills-effects-conditions.md](skills-effects-conditions.md)).

## Tests

`L2.GameServer.Tests` holds `PartyTests` (membership, leader, dispersal, notices, the loot rules and the vote), `PartyRewardsTests` (the
bonus, the cutoffs, the squared-level split and the adena split), `PartyScopeTests`, `PartySettingsTests`, and `WorldRangeTests`.
`L2.Integration.Tests` holds `PartyConfigTests`, which reads the shipped `Player.ini` and `Rates.ini`.

The reference has no worked numbers for the rewards, so each expected value is the reference's expression for the test's inputs, worked out
by hand in the test.

## Exit

The exit criterion of M6 is "a party buff lands on all members". The target handlers of M6c select the members: `PARTY`, `PARTY_MEMBER`,
`PARTY_NOTME`, `PARTY_OTHER`, `TARGET_PARTY`, `PARTY_CLAN` and `COMMAND_CHANNEL`. The casting and the buff effect of M6d-1 are in code, so a
party buff cast by a member lands on each member in range when the cast lands (`PartyBuffTests`). The real-client check is not run, and the
party's packets and its items and experience are not ported. M6b's own checks are the tests above and the shipped configuration test.
