"""Runs one parity scene against a running L2 server's RL bridge and writes it as JSON.

The scene is the reference trainer's own: the four profile characters of
``human/party_profile.py`` at level 40 with their C-grade kit, a private instance at the
Timak Outpost coordinates, the monster roster, and the bridge calls ``human/smoke_test.py``
makes.  Nothing in the reference tree is modified; this file only imports it.

Two scenes are produced:

    exact  one deterministic setup, dumping every field the contract exposes that the
           parity definition compares (max vitals, skills, items, effects, servitor,
           Reset invariants and the Stats counters).
    stat   N short fights of the tank and the DD against one monster, recording every
           physical hit and the ticks to kill, for the mean +/- sigma comparison.

Usage (from anywhere; the venv is the trainer's):

    python tools/parity/parity_scene.py exact --out java-exact.json
    python tools/parity/parity_scene.py stat  --runs 20 --out java-stat.json

The ``--python-root`` default points at this machine's reference checkout; pass another
path when the reference tree lives elsewhere.
"""

from __future__ import annotations

import argparse
import json
import math
import sys

DEFAULT_PYTHON_ROOT = r"C:\MyProjecs\l2J-Mobius-CT-2.6-HighFive\rl\python"
DEFAULT_ADDRESS = "127.0.0.1:50051"

# Timak Outpost; human/smoke_test.py and human/arena_loop.py use the same point.
X, Y, Z = 72300, 81100, -3474

# Might (the healer's buff) and Dryad Root, as smoke_test.py checks them.
CHECK_BUFF = 1068
CHECK_ROOT = 1201

# The scene's own four roles, in party_profile order.
ROLES = ("HumanTank", "HumanDD", "HumanHealler", "HumanMag")


def load_trainer(python_root: str):
    """Imports the reference trainer without touching it."""
    if python_root not in sys.path:
        sys.path.insert(0, python_root)
    from human import party_profile, party_tactics  # noqa: PLC0415
    from shared.l2env import L2EnvClient  # noqa: PLC0415
    from shared.l2env import client as actions  # noqa: PLC0415

    return actions, L2EnvClient, party_profile, party_tactics


def role_of(agent_ids: dict, object_id: int) -> str:
    for role, agent_id in agent_ids.items():
        if agent_id == object_id:
            return role
    return f"object:{object_id}"


def item_key(item) -> tuple:
    return (item.item_id, item.count, item.slot, item.enchant)


def skill_key(skill) -> tuple:
    # Reuse is 0 on a freshly created character; keep it so a mismatch is visible.
    return (skill.skill_id, skill.remaining_reuse_ms, skill.disabled)


def effect_key(effect) -> tuple:
    return (effect.skill_id, effect.remaining_ms)


def self_dump(state) -> dict:
    """The deterministic part of SelfState. Current vitals are recorded but compared loosely."""
    return {
        "hp": round(state.hp, 3),
        "max_hp": state.max_hp,
        "mp": round(state.mp, 3),
        "max_mp": state.max_mp,
        "cp": round(state.cp, 3),
        "max_cp": state.max_cp,
        "level": state.level,
        "exp": state.exp,
        "dead": state.dead,
        "x": state.x,
        "y": state.y,
        "z": state.z,
        "weapon_item_id": state.weapon_item_id,
        "effect_skill_ids": sorted(state.effect_skill_ids),
        "effects": [list(effect_key(effect)) for effect in sorted(state.effects, key=effect_key)],
        "servitor_object_id": state.servitor_object_id,
        "servitor_max_hp": state.servitor_max_hp,
        "servitor_max_mp": state.servitor_max_mp,
        "items": [list(item_key(item)) for item in sorted(state.items, key=item_key)],
    }


def obs_dump(observation) -> dict:
    return {
        "agent_id": observation.agent_id,
        "actions_failed": observation.actions_failed,
        "self": self_dump(observation.self),
        "skills": [list(skill_key(skill)) for skill in sorted(observation.skills, key=skill_key)],
        "neighbors": sorted(
            (neighbor.kind, neighbor.npc_id, neighbor.dead, neighbor.stunned, neighbor.rooted)
            for neighbor in observation.neighbors
        ),
    }


def observations(response) -> list[dict]:
    return [obs_dump(observation) for observation in response.obs]


def by_role(observations_list: list[dict], agent_ids: dict) -> dict:
    out = {}
    for dump in observations_list:
        out[role_of(agent_ids, dump["agent_id"])] = dump
    return out


def setup_party(env, actions, party_profile, prefix: str, roles=ROLES, spread: bool = True):
    """Creates the instance, the agents and the party; returns (instance_id, agent ids, create observations)."""
    instance_id = env.create_instance(X, Y, Z)
    agent_ids = {}
    created = []
    for index, role in enumerate(roles):
        name = party_profile.character_name(prefix, role)
        response = env.create_agent(
            name=name,
            x=X + (index * 60 if spread else (index * 40)),
            y=Y + (index * 40 if spread else 0),
            z=Z,
            instance_id=instance_id,
            **party_profile.create_kwargs(role),
        )
        agent_ids[role] = response.agent_id
        created.append(obs_dump(response.obs))
    party_size = env.form_party(list(agent_ids.values()))
    return instance_id, agent_ids, created, party_size


def cleanup(env, agent_ids: dict, instance_id: int) -> None:
    try:
        env.remove_agent(list(agent_ids.values()))
    finally:
        env.destroy_instance(instance_id)


def capture_exact(env, actions, party_profile, party_tactics, prefix: str) -> dict:
    ping = env.ping()
    instance_id, agent_ids, _, party_size = setup_party(env, actions, party_profile, prefix)

    # An episode starts from a Reset: it puts every agent at full vitals at its home point, so a name that an
    # earlier run reused does not bring its stored HP into the comparison.
    base = by_role(observations(env.reset(list(agent_ids.values()), keep_buffs=False)), agent_ids)
    env.step([], tick_ms=200)

    result = {
        "scene": "exact",
        "prefix": prefix,
        "server_version": ping.version,
        "party_size": party_size,
        "agents": base,
        "roles": {},
    }

    # One quiet tick, then the healer's Might on the tank.
    env.step([], tick_ms=200)
    env.step(
        [actions.use_skill(agent_ids["HumanHealler"], CHECK_BUFF, agent_ids["HumanTank"])],
        tick_ms=3500,
    )
    after_might = by_role(observations(env.step([], tick_ms=200)), agent_ids)
    for role in ROLES:
        result["roles"][role] = {"after_might": after_might[role]}

    # The mage's servitor. Its cast is 15 s, so the wait clears it.
    summon_id = int(party_tactics.SKILLS["summon"]["skill_id"])
    env.step([actions.use_skill(agent_ids["HumanMag"], summon_id, 0)], tick_ms=16000)
    after_summon = by_role(observations(env.step([], tick_ms=200)), agent_ids)
    for role in ROLES:
        result["roles"][role]["after_summon"] = after_summon[role]

    # The roster in a ring, as the training environment spawns it.
    npc_ids = []
    for index, spec in enumerate(party_profile.MOB_ROSTER):
        angle = 2.0 * math.pi * index / len(party_profile.MOB_ROSTER)
        npc_id = env.spawn_npc(
            npc_id=spec["npc_id"],
            x=X + round(300 * math.cos(angle)),
            y=Y + round(300 * math.sin(angle)),
            z=Z,
            instance_id=instance_id,
            aggro_object_id=agent_ids[ROLES[0]],
        )
        if npc_id == 0:
            raise RuntimeError(f"could not spawn monster {spec['npc_id']} {spec['name']}")
        npc_ids.append(npc_id)

    # Dryad Root, then the Reset invariants, before the fight changes positions.
    env.step([actions.use_skill(agent_ids["HumanHealler"], CHECK_ROOT, npc_ids[0])], tick_ms=3500)
    after_root = env.step([], tick_ms=200)
    live_npcs = {
        neighbor.npc_id
        for observation in after_root.obs
        for neighbor in observation.neighbors
        if neighbor.kind in ("monster", "npc") and not neighbor.dead
    }
    result["roster"] = {"spawned": len(npc_ids), "live_seen": len(live_npcs)}

    # keep_buffs=True keeps the buffs; keep_buffs=False strips them.
    keep = env.reset(list(agent_ids.values()), keep_buffs=True)
    result["reset_keep_buffs"] = {
        role: by_role(observations(keep), agent_ids)[role]["self"]["effect_skill_ids"] for role in ROLES
    }
    strip = env.reset(list(agent_ids.values()), keep_buffs=False)
    result["reset_strip_buffs"] = {
        role: by_role(observations(strip), agent_ids)[role]["self"]["effect_skill_ids"] for role in ROLES
    }

    # An empty id list means every agent.
    everyone = env.reset([], keep_buffs=False)
    result["reset_empty_list_agents"] = len(everyone.obs)

    # Reset does not touch the monsters: the same live templates are still seen.
    after_reset = env.step([], tick_ms=200)
    still_live = {
        neighbor.npc_id
        for observation in after_reset.obs
        for neighbor in observation.neighbors
        if neighbor.kind in ("monster", "npc") and not neighbor.dead
    }
    result["reset_keeps_npcs"] = {"before": len(live_npcs), "after": len(still_live), "same": live_npcs == still_live}

    # An agent moves and an attack lands after the first Reset. The roster is far away, so the
    # attack gets its own monster right beside the DD.
    tank_before = by_role(observations(after_reset), agent_ids)["HumanTank"]["self"]
    env.step([actions.move_relative(agent_ids["HumanTank"], 120, 0)], tick_ms=1200)
    tank_after = by_role(observations(env.step([], tick_ms=200)), agent_ids)["HumanTank"]["self"]
    result["move_after_reset"] = {
        "dx": tank_after["x"] - tank_before["x"],
        "dy": tank_after["y"] - tank_before["y"],
    }
    attack_npc_id = env.spawn_npc(
        npc_id=20585,
        x=X + 60,
        y=Y + 80,
        z=Z,
        instance_id=instance_id,
        aggro_object_id=agent_ids["HumanDD"],
    )
    attack = env.step(
        [actions.attack(agent_ids["HumanDD"], attack_npc_id)],
        tick_ms=3000,
    )
    result["attack_after_reset_damage"] = round(
        sum(event.damage for event in attack.events if event.target_object_id == attack_npc_id),
        3,
    )
    env.despawn_npc([attack_npc_id])

    result["stats_with_world"] = stats_dump(env.stats())

    # The trainer's stop: an empty RemoveAgent list removes every agent.
    env.remove_agent([])
    result["stats_after_remove"] = stats_dump(env.stats())
    env.despawn_npc(npc_ids)
    env.destroy_instance(instance_id)
    return result


def stats_dump(stats) -> dict:
    return {
        "available_ids": stats.available_ids,
        "world_objects": stats.world_objects,
        "agents": stats.agents,
        "tracked_npcs": stats.tracked_npcs,
    }


def capture_stat(env, actions, party_profile, prefix: str, runs: int, max_ticks: int, npc_id: int, tick_ms: int) -> dict:
    # The tank and the DD, both melee, stand close to one monster.
    roles = ("HumanTank", "HumanDD")
    agent_ids = {}
    instance_id = env.create_instance(X, Y, Z)
    for index, role in enumerate(roles):
        response = env.create_agent(
            name=party_profile.character_name(prefix, role),
            x=X + (index * 40),
            y=Y,
            z=Z,
            instance_id=instance_id,
            **party_profile.create_kwargs(role),
        )
        agent_ids[role] = response.agent_id
    env.form_party(list(agent_ids.values()))

    run_results = []
    try:
        for run in range(runs):
            env.reset(list(agent_ids.values()), keep_buffs=False)
            npc_object_id = env.spawn_npc(
                npc_id=npc_id,
                x=X + 20,
                y=Y + 20,
                z=Z,
                instance_id=instance_id,
                aggro_object_id=agent_ids["HumanTank"],
            )
            if npc_object_id == 0:
                raise RuntimeError(f"could not spawn monster {npc_id} on run {run}")
            hits = []
            ticks = max_ticks
            killed = False
            for tick in range(max_ticks):
                response = env.step(
                    [actions.attack(agent_id, npc_object_id) for agent_id in agent_ids.values()],
                    tick_ms=tick_ms,
                )
                for event in response.events:
                    if event.target_object_id != npc_object_id:
                        continue
                    if event.kind == actions.EVENT_CREATURE_DEATH:
                        killed = True
                        ticks = tick + 1
                    elif event.damage > 0:
                        hits.append(
                            {
                                "attacker": role_of(agent_ids, event.attacker_object_id),
                                "damage": event.damage,
                                "critical": event.critical,
                                "skill_id": event.skill_id,
                                "tick": tick,
                            }
                        )
                if killed:
                    break
            if not killed:
                # A death event may arrive one tick late; look for it in the last Step only if the
                # monster is no longer in any observation is not enough, so record the timeout as is.
                pass
            run_results.append({"run": run, "npc_id": npc_id, "hits": hits, "ticks": ticks, "killed": killed})
            env.despawn_npc([npc_object_id])
    finally:
        cleanup(env, agent_ids, instance_id)

    return {
        "scene": "stat",
        "prefix": prefix,
        "roles": list(roles),
        "npc_id": npc_id,
        "tick_ms": tick_ms,
        "max_ticks": max_ticks,
        "runs": run_results,
    }


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("scene", choices=("exact", "stat"))
    parser.add_argument("--address", default=DEFAULT_ADDRESS)
    parser.add_argument("--python-root", default=DEFAULT_PYTHON_ROOT)
    parser.add_argument("--prefix", default="ParityA")
    parser.add_argument("--out", required=True)
    parser.add_argument("--runs", type=int, default=20)
    parser.add_argument("--max-ticks", type=int, default=120)
    parser.add_argument("--npc-id", type=int, default=20585)
    parser.add_argument("--tick-ms", type=int, default=200)
    args = parser.parse_args(argv)

    actions, client_type, party_profile, party_tactics = load_trainer(args.python_root)
    with client_type(args.address) as env:
        if args.scene == "exact":
            result = capture_exact(env, actions, party_profile, party_tactics, args.prefix)
        else:
            result = capture_stat(
                env,
                actions,
                party_profile,
                args.prefix,
                args.runs,
                args.max_ticks,
                args.npc_id,
                args.tick_ms,
            )

    with open(args.out, "w", encoding="utf-8") as handle:
        json.dump(result, handle, indent=2, sort_keys=True)
    print(f"wrote {args.out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
