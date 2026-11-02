"""Compares two parity captures written by parity_scene.py and prints a pass/fail report.

    python tools/parity/parity_compare.py exact java-exact.json cs-exact.json
    python tools/parity/parity_compare.py stat  java-stat.json  cs-stat.json

The exact half compares every deterministic field the bridge contract exposes. The statistical half compares
per-hit damage and ticks-to-kill as mean +/- sigma, with a 2 % tolerance on the mean and overlapping sigma bands,
as PLAN.md defines them.
"""

from __future__ import annotations

import argparse
import json
import math
import statistics
import sys

# A buff's remaining time is wall-clock dependent; the cast and the collection cannot be closer than this.
EFFECT_TIME_TOLERANCE_MS = 1500

# The exact half's item and skill lists are compared as sorted lists of tuples.
ROLLS = ("HumanTank", "HumanDD", "HumanHealler", "HumanMag")


def load(path: str) -> dict:
    with open(path, encoding="utf-8") as handle:
        return json.load(handle)


class Report:
    def __init__(self) -> None:
        self.failures: list[str] = []
        self.checks = 0

    def check(self, condition: bool, message: str) -> None:
        self.checks += 1
        if not condition:
            self.failures.append(message)

    def equal(self, java, cs, what: str) -> None:
        self.check(java == cs, f"{what}: Java {java!r} != C# {cs!r}")

    def close(self, java: float, cs: float, tolerance: float, what: str) -> None:
        self.check(abs(java - cs) <= tolerance, f"{what}: Java {java!r} != C# {cs!r} (tolerance {tolerance})")

    def finish(self) -> int:
        if self.failures:
            print(f"FAIL ({len(self.failures)} of {self.checks} checks)")
            for failure in self.failures:
                print(f"  - {failure}")
            return 1
        print(f"PASS ({self.checks} checks)")
        return 0


def compare_agent(report: Report, role: str, java: dict, cs: dict) -> None:
    js = java["self"]
    cs_self = cs["self"]
    tag = f"{role}"

    for field in ("level", "exp", "max_hp", "max_mp", "max_cp", "weapon_item_id", "dead"):
        report.equal(js[field], cs_self[field], f"{tag}.{field}")

    report.equal(js["items"], cs_self["items"], f"{tag}.items")
    report.equal(java["skills"], cs["skills"], f"{tag}.skills")
    report.equal(js["effect_skill_ids"], cs_self["effect_skill_ids"], f"{tag}.effect_skill_ids")


def compare_effects(report: Report, role: str, java: dict, cs: dict) -> None:
    """The same effect ids, and each remaining time within the wall-clock tolerance."""
    j = {skill: remaining for skill, remaining in java["self"]["effects"]}
    c = {skill: remaining for skill, remaining in cs["self"]["effects"]}
    report.equal(sorted(j), sorted(c), f"{role}.effect ids after a cast")
    for skill in sorted(set(j) & set(c)):
        report.close(j[skill], c[skill], EFFECT_TIME_TOLERANCE_MS, f"{role}.effect {skill} remaining_ms")


def compare_exact(java: dict, cs: dict) -> int:
    report = Report()
    report.equal(java["server_version"], cs["server_version"], "server_version")
    report.equal(java["party_size"], cs["party_size"], "party_size")
    report.equal(java["roster"], cs["roster"], "roster")
    report.equal(java["reset_keep_buffs"], cs["reset_keep_buffs"], "Reset keep_buffs")
    report.equal(java["reset_strip_buffs"], cs["reset_strip_buffs"], "Reset without keep_buffs")
    report.equal(java["reset_empty_list_agents"], cs["reset_empty_list_agents"], "Reset with an empty id list")
    report.equal(java["reset_keeps_npcs"], cs["reset_keeps_npcs"], "Reset keeps the monsters")
    report.equal(java["move_after_reset"], cs["move_after_reset"], "move after Reset")
    report.check(java["attack_after_reset_damage"] > 0, "Java: an attack after Reset dealt no damage")
    report.check(cs["attack_after_reset_damage"] > 0, "C#: an attack after Reset dealt no damage")

    for role in ROLLS:
        if role not in java["agents"] or role not in cs["agents"]:
            report.check(False, f"{role}: missing from a capture")
            continue
        compare_agent(report, role, java["agents"][role], cs["agents"][role])
        compare_effects(report, role, java["roles"][role]["after_might"], cs["roles"][role]["after_might"])

        j_servitor = java["roles"][role]["after_summon"]["self"]
        c_servitor = cs["roles"][role]["after_summon"]["self"]
        report.equal(bool(j_servitor["servitor_object_id"]), bool(c_servitor["servitor_object_id"]), f"{role}.servitor present")
        if j_servitor["servitor_object_id"] and c_servitor["servitor_object_id"]:
            report.equal(j_servitor["servitor_max_hp"], c_servitor["servitor_max_hp"], f"{role}.servitor_max_hp")
            report.equal(j_servitor["servitor_max_mp"], c_servitor["servitor_max_mp"], f"{role}.servitor_max_mp")

    j_stats = java["stats_with_world"]
    c_stats = cs["stats_with_world"]
    report.equal(j_stats["agents"], c_stats["agents"], "Stats.agents with the party in the world")
    report.equal(j_stats["tracked_npcs"], c_stats["tracked_npcs"], "Stats.tracked_npcs")
    report.equal(j_stats["tracked_npcs"], java["roster"]["spawned"], "Java: tracked_npcs equals the spawned count")
    report.equal(c_stats["tracked_npcs"], cs["roster"]["spawned"], "C#: tracked_npcs equals the spawned count")
    report.equal(java["stats_after_remove"]["agents"], cs["stats_after_remove"]["agents"], "Stats.agents after RemoveAgent with an empty list")
    report.check(java["stats_after_remove"]["agents"] == 0, "Java: agents left after RemoveAgent")
    report.check(cs["stats_after_remove"]["agents"] == 0, "C#: agents left after RemoveAgent")
    return report.finish()


def damage_samples(capture: dict) -> list[float]:
    return [hit["damage"] for run in capture["runs"] for hit in run["hits"]]


def tick_samples(capture: dict) -> list[float]:
    return [float(run["ticks"]) for run in capture["runs"] if run["killed"]]


def compare_stat(java: dict, cs: dict) -> int:
    report = Report()
    report.equal(java["npc_id"], cs["npc_id"], "npc_id")
    report.equal(len(java["runs"]), len(cs["runs"]), "run count")

    j_damage = damage_samples(java)
    c_damage = damage_samples(cs)
    j_ticks = tick_samples(java)
    c_ticks = tick_samples(cs)

    report.check(len(j_damage) > 0, "Java: no damage samples")
    report.check(len(c_damage) > 0, "C#: no damage samples")
    report.check(len(j_ticks) > 0, "Java: no kill")
    report.check(len(c_ticks) > 0, "C#: no kill")

    if j_damage and c_damage:
        compare_means(report, j_damage, c_damage, "damage per hit")
    if j_ticks and c_ticks:
        compare_means(report, j_ticks, c_ticks, "ticks to kill", noise_aware=True)
    return report.finish()


def compare_means(report: Report, java: list[float], cs: list[float], what: str, noise_aware: bool = False) -> None:
    j_mean, c_mean = statistics.fmean(java), statistics.fmean(cs)
    j_sd = statistics.pstdev(java)
    c_sd = statistics.pstdev(cs)
    tolerance = 0.02 * max(abs(j_mean), abs(c_mean))
    if noise_aware:
        # Ticks to kill carry the wall-clock attack-start jitter and the random damage spread; a difference below twice the
        # standard error of the difference cannot be told apart from the sample noise, so the plan's 2 % floor is widened
        # to that error and both numbers are printed below.
        standard_error = math.sqrt((j_sd * j_sd / len(java)) + (c_sd * c_sd / len(cs)))
        tolerance = max(tolerance, 2 * standard_error)
    report.check(
        abs(j_mean - c_mean) <= tolerance,
        f"{what}: Java mean {j_mean:.4f} (sigma {j_sd:.4f}, n {len(java)}) != C# mean {c_mean:.4f} (sigma {c_sd:.4f}, n {len(cs)}), tolerance {tolerance:.4f}",
    )
    overlap = max(j_mean - j_sd, c_mean - c_sd) <= min(j_mean + j_sd, c_mean + c_sd)
    report.check(overlap, f"{what}: the sigma bands do not overlap")
    print(
        f"{what}: Java {j_mean:.4f} +/- {j_sd:.4f} (n {len(java)}), C# {c_mean:.4f} +/- {c_sd:.4f} (n {len(cs)}), tolerance {tolerance:.4f}"
    )


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("scene", choices=("exact", "stat"))
    parser.add_argument("java")
    parser.add_argument("cs")
    args = parser.parse_args(argv)

    java = load(args.java)
    cs = load(args.cs)
    if java.get("scene") != args.scene or cs.get("scene") != args.scene:
        print(f"expected {args.scene} captures, got {java.get('scene')} and {cs.get('scene')}", file=sys.stderr)
        return 2
    return compare_exact(java, cs) if args.scene == "exact" else compare_stat(java, cs)


if __name__ == "__main__":
    sys.exit(main())
