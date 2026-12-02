"""Gold milestone: the four issues found in the Beta playtest, charted from CSV exports of the analytics sheet.

    python Analytics/plot_gold_issues.py --runs runs.csv --damage damage.csv --days v2_days.csv \
        --purchases v2_purchases.csv --events v2_events.csv --out-dir Analytics/gold-issues

Every row carries its build label; a label ending in "-beta" is the Beta page (/beta/), one ending in "-gold" the Gold page
(/gold/). Rows of other builds (development builds, the Alpha) are left out. Only the story mode is counted.

Writes into --out-dir:
  issue1-day1-difficulty.png   Players who reached each day's dawn, and the day each defeated player fell on
  issue2-self-damage.png       The player's damage by source, how runs ended, and the survey's "what ended your best run"
  issue3-black-hole.png        The survey's black hole question, and the runs that opened the black hole
  issue4-base-complexity.png   Each fresh run's first purchase by room, and the first days' spending by room
  gold-issues-summary.md       The numbers behind the four charts, as Markdown tables for the GDD
  beta/                        The four GDD metric charts (plot_story_metrics.py) drawn from the Beta rows alone

The charts draw the Beta build. --builds beta,gold adds the Gold build beside it (and a gold/ folder), for checking a fix.

The survey numbers are typed in from the Beta survey's summary page (29 responses, Nov 2026); see BETA_SURVEY.
A bar drawn from fewer than --min-n players or runs is hatched and marked "small sample".
"""

import argparse
import os
import sys

from plot_beta_metrics import INK, INK_2, INK_MUTED, GRID, SURFACE, _figure, _finish, _plt, _subtitle, keep, is_story, load_rows, \
    write_csv
import plot_story_metrics as psm

BUILDS = ["beta", "gold"]
SHOW = ["beta"]  # builds drawn; --builds beta,gold adds the Gold build beside the Beta
BUILD_LABELS = {"beta": "Beta (Nov 13)", "gold": "Gold"}
# Categorical slots 1 and 2 of the shared palette (validated pair).
BUILD_COLORS = {"beta": "#2a78d6", "gold": "#eb6834"}
TABS = ["runs", "damage", "v2_days", "v2_purchases", "v2_events"]

# Typed in from the Beta survey's summary (Google Forms, "Code 69 - Beta Prototype Feedback", 29 responses).
BETA_SURVEY = {
    "best_run_end": {  # "In your best run, what do you think ended it?" (27 answers)
        "n": 27,
        "answers": [("An enemy", 13), ("My own weapon's backfire", 4), ("Hitting a wall", 3), ("I'm not sure what killed me", 4),
                    ("Falling into a black hole", 1), ("I didn't die / I won", 2)],
    },
    "black_hole": {  # "Did you knock or lead enemies into a black hole on purpose?" (26 answers)
        "n": 26,
        "answers": [("Yes, several times", 5), ("Once or twice", 6), ("No, didn't understand how they work", 12),
                    ("No, too risky or too far away", 3)],
    },
    "twists": {  # "Were the build system and the weapon twists (hidden backfires) clear and fun?" (26 answers)
        "n": 26,
        "answers": [("Clear and fun", 7), ("Fun, but confusing", 16), ("Clear, but not very fun", 2), ("Neither", 1)],
    },
}

# How a story run ended, in the order drawn.
END_GROUPS = ["enemy", "backfire", "wall_slam", "base", "void", "left"]
END_GROUP_LABELS = {"enemy": "Enemy (incl. burn/poison)", "backfire": "Own weapon", "wall_slam": "Wall slam",
                    "base": "Base destroyed", "void": "Black hole / void", "left": "Left the run"}
END_GROUP_OF = {"enemy": "enemy", "status": "enemy", "tyrant": "enemy", "backfire": "backfire", "wall_slam": "wall_slam",
                "base_destroyed": "base", "black_hole": "void", "void_trial": "void", "restart": "left", "quit_to_title": "left"}
# The player's damage by source, in the order drawn.
DMG_GROUPS = ["enemy", "backfire", "wall_slam", "shadow"]
DMG_LABELS = {"enemy": "Enemies", "backfire": "Own weapon", "wall_slam": "Wall slams", "shadow": "Night shadows"}
STACK_COLORS = ["#2a78d6", "#1baf7a", "#eda100", "#6250d6", "#e87ba4", "#b1afa8"]
ROOMS = ["Armament", "Energy", "Ship", "Control"]
ROOM_LABELS = {"Armament": "Armament Bay (weapons)", "Energy": "Energy Lab (skills)", "Ship": "Ship Launch Bay",
               "Control": "Central Control (base)"}


# The build labels counted as each build. Beta is only the build the class played on Nov 13 (1.0.0+33cb77e4-beta); other labels
# ending in -beta are test builds (such as the Nov 12 build 1.0.0+22247063-beta) and are left out. Gold is every -gold label.
BUILD_LABELS_EXACT = {"beta": {"1.0.0+33cb77e4-beta"}}


def build_of(row):
    label = (row.get("build") or "").strip().lower()
    for tag in BUILDS:
        exact = BUILD_LABELS_EXACT.get(tag)
        if (label in exact) if exact else label.endswith("-" + tag):
            return tag
    return None


def split_by_build(tables):
    """{build: {tab: rows}} for the Beta and Gold rows (test rows dropped)."""
    out = {b: {} for b in BUILDS}
    for tab, rows in tables.items():
        for b in BUILDS:
            out[b][tab] = None if rows is None else [r for r in rows if keep(r) and build_of(r) == b]
    return out


def n_text(n, unit, min_n):
    return "%d %s%s" % (n, unit, "\n(small sample)" if 0 < n < min_n else "")


def pct(k, n):
    return 100.0 * k / n if n else 0.0


# ---------------------------------------------------------------- the numbers

def day_numbers(t):
    """Per player (one page load): for Day 0 to 3, players who played the day and who reached its dawn; players defeated per day."""
    split = psm.classify_runs(t["runs"], t["v2_days"], t["v2_events"])
    days = psm.aggregate_days(t["v2_days"] or [], split=split)
    players = psm.aggregate_players(days, split)["days"]
    out = {}
    for d in range(0, 4):
        e = players.get(d, {})
        out[d] = {"played": e.get("played", 0), "dawn": e.get("dawn", 0), "defeated": e.get("defeated", 0)}
    out["defeated_total"] = sum(e.get("defeated", 0) for e in players.values())
    out["runs_started"] = len(split["started"])
    return out


def ending_numbers(t):
    counts, n = {g: 0 for g in END_GROUPS}, 0
    for row in t["runs"] or []:
        if row.get("event") != "run_end" or not is_story(row):
            continue
        g = END_GROUP_OF.get((row.get("cause") or "").lower())
        if g:
            counts[g] += 1
            n += 1
    defeats = sum(counts[g] for g in END_GROUPS if g != "left")
    return {"counts": counts, "ended": n, "defeats": defeats}


def damage_numbers(t):
    agg = psm.aggregate_story_damage(t["damage"] or [])
    shares = {g: 0.0 for g in DMG_GROUPS}
    for source, value in agg["sources"].items():
        kind = psm.base_kind(source)
        g = kind if kind in ("backfire", "wall_slam", "shadow") else "enemy"
        shares[g] += value
    total = sum(shares.values())
    return {"shares": {g: pct(v, total) for g, v in shares.items()}, "runs": len(agg["runs"]), "total": total}


def hole_numbers(t):
    runs, opened = set(psm.story_run_ids(t["runs"] or [])), set()
    for row in t["v2_events"] or []:
        if row.get("event") != "v2_event":
            continue
        runs.add(row.get("run_id"))
        if row.get("kind") == "hole_check" and row.get("detail") in ("start", "passed"):
            opened.add(row.get("run_id"))
    days = {(r.get("run_id")) for r in (t["v2_days"] or []) if psm._day(r) >= 2}
    return {"runs": len(runs), "opened": len(opened), "reached_day2": len(days)}


def purchase_numbers(t):
    split = psm.classify_runs(t["runs"], t["v2_days"], t["v2_events"])
    agg = psm.aggregate_spending(t["v2_purchases"] or [], split=split)
    first = {r: agg["first_room"].get(r, 0) for r in ROOMS}
    early = {r: 0.0 for r in ROOMS}
    for d in (0, 1, 2):
        for r in ROOMS:
            early[r] += agg["days"].get(d, {}).get(r, 0.0)
    total = sum(early.values())
    return {"first": first, "first_n": sum(first.values()), "early": {r: pct(v, total) for r, v in early.items()}, "early_total": total}


def all_numbers(by_build):
    return {b: {"days": day_numbers(t), "ends": ending_numbers(t), "damage": damage_numbers(t), "hole": hole_numbers(t),
                "buy": purchase_numbers(t)} for b, t in by_build.items()}


# ---------------------------------------------------------------- drawing

def _wide_figure(plt, title, ratios, size=(15, 6.4)):
    fig = plt.figure(figsize=size, dpi=150, facecolor=SURFACE, layout="constrained")
    grid = fig.add_gridspec(1, len(ratios), width_ratios=ratios)
    axes = [fig.add_subplot(grid[0, i]) for i in range(len(ratios))]
    from plot_beta_metrics import _style
    for ax in axes:
        _style(ax)
    fig.suptitle(title, x=0.01, ha="left", fontsize=14, fontweight="semibold", color=INK)
    return fig, axes


def _title(ax, text):
    ax.set_title(text, loc="left", color=INK, fontweight="semibold", fontsize=11)


def _grid_y(ax, top=100):
    ax.set_ylim(0, top)
    ax.yaxis.grid(True, color=GRID, linewidth=0.8)
    ax.set_axisbelow(True)


def _grouped(ax, groups, series, min_n, ylabel, ref=None, ref_label=None):
    """series: {build: [(k, n), ...] per group}; bars show k/n in percent, labelled with both."""
    import numpy as np
    x = np.arange(len(groups))
    width = 0.36
    for i, b in enumerate(SHOW):
        vals = series[b]
        for j, (k, n) in enumerate(vals):
            small = n < min_n
            h = pct(k, n)
            ax.bar(x[j] + (i - (len(SHOW) - 1) / 2) * width, h, width - 0.04, color=BUILD_COLORS[b], hatch="///" if small else None,
                   edgecolor=SURFACE if not small else BUILD_COLORS[b], linewidth=0 if not small else 0.8,
                   alpha=0.45 if small else 1.0, label=BUILD_LABELS[b] if j == 0 else None)
            text = "%d%%\n%d/%d" % (round(h), k, n) if n else "no\ndata"
            ax.text(x[j] + (i - (len(SHOW) - 1) / 2) * width, h + 1.5, text, ha="center", va="bottom", fontsize=8.5, color=INK_2)
    if ref is not None:
        ax.axhline(ref, color=INK_MUTED, linestyle="--", linewidth=1)
        ax.text(len(groups) - 0.5, ref + 1.5, ref_label, ha="right", va="bottom", fontsize=8.5, color=INK_MUTED)
    ax.set_xticks(x)
    ax.set_xticklabels(groups)
    ax.set_ylabel(ylabel, color=INK_2)
    _grid_y(ax, 115)
    ax.legend(frameon=False, loc="upper right", fontsize=9)


def _stacked_h(ax, rows, keys, labels, colors, note):
    """rows: [(row label, {key: share %}, n text)]: one 100% bar per row, segments labelled when wide enough."""
    for y, (label, shares, ntext) in enumerate(rows):
        left = 0.0
        if not any(shares.values()):
            ax.text(1, y, "no data yet", va="center", fontsize=9, color=INK_MUTED)
        for key, color in zip(keys, colors):
            w = shares.get(key, 0.0)
            if w <= 0:
                continue
            ax.barh(y, w, left=left, color=color, height=0.55 if len(rows) > 1 else 0.4, edgecolor=SURFACE, linewidth=2)
            if w >= 7:
                ax.text(left + w / 2, y, "%d%%" % round(w), ha="center", va="center", fontsize=9,
                        color="white" if color in ("#2a78d6", "#6250d6") else INK)
            left += w
        ax.text(101, y, ntext, va="center", fontsize=8.5, color=INK_MUTED)
    from matplotlib.patches import Patch
    ax.set_yticks(range(len(rows)))
    ax.set_yticklabels([r[0] for r in rows])
    ax.set_ylim(len(rows) - 0.4 + (0.9 if len(rows) > 1 else 0.3), -0.6)  # room under the bars for the legend
    ax.set_xlim(0, 118)
    ax.set_xticks([0, 25, 50, 75, 100])
    ax.set_xlabel(note, color=INK_2)
    handles = [Patch(color=c, label=labels[k]) for k, c in zip(keys, colors)]
    ax.legend(handles=handles, frameon=False, loc="lower left", ncol=2, fontsize=8.5)


def _survey_bars(ax, item, highlight):
    labels = [a for a, _ in item["answers"]]
    counts = [c for _, c in item["answers"]]
    colors = [BUILD_COLORS["beta"] if a in highlight else "#b1afa8" for a in labels]
    y = range(len(labels))
    ax.barh(y, counts, color=colors, height=0.6)
    for i, c in enumerate(counts):
        ax.text(c + 0.2, i, "%d (%d%%)" % (c, round(pct(c, item["n"]))), va="center", fontsize=8.5, color=INK_2)
    ax.set_yticks(list(y))
    ax.set_yticklabels(labels)
    ax.invert_yaxis()
    ax.set_xlim(0, max(counts) * 1.35)
    ax.set_xlabel("Beta survey answers (n = %d)" % item["n"], color=INK_2)


def render_issue1(nums, out, min_n):
    plt = _plt()
    fig, (a, b) = _figure(plt, "Issue 1 · Day 1 was a difficulty wall", [1.15, 1])
    _subtitle(fig, "Story mode, per player (one page load). Beta: the Nov 13 class playtest (/beta/).")
    days = [0, 1, 2, 3]
    _title(a, "Players who reached the day's dawn")
    _grouped(a, ["Day %d" % d for d in days],
             {bld: [(nums[bld]["days"][d]["dawn"], nums[bld]["days"][d]["played"]) for d in days] for bld in SHOW},
             min_n, "% of the players who played that day")
    _title(b, "Day each defeated player fell on")
    _grouped(b, ["Day %d" % d for d in days],
             {bld: [(nums[bld]["days"][d]["defeated"], nums[bld]["days"]["defeated_total"]) for d in days] for bld in SHOW},
             min_n, "% of all defeated players", ref=30, ref_label="GDD hypothesis: no day above 30%")
    return _finish(fig, "Hatched = fewer than %d players/runs (small sample). Source: analytics sheet, v2_days + runs." % min_n, out)


def render_issue2(nums, out, min_n):
    plt = _plt()
    fig, (a, b, c) = _wide_figure(plt, "Issue 2 · The player's own weapon and wall slams hurt too much, and players could not tell",
                                  [1, 1, 0.9], size=(17, 6.6))
    _subtitle(fig, "Story mode. Left: damage taken as a share of max HP, summed per source. Middle: how story runs ended. "
                   "Right: Beta survey.")
    _title(a, "What hurt the player")
    _stacked_h(a, [(BUILD_LABELS[bld], nums[bld]["damage"]["shares"], n_text(nums[bld]["damage"]["runs"], "runs", min_n)) for bld in SHOW],
               DMG_GROUPS, DMG_LABELS, STACK_COLORS[:4], "% of the player's damage")
    _title(b, "What ended the run")
    rows = []
    for bld in SHOW:
        e = nums[bld]["ends"]
        rows.append((BUILD_LABELS[bld], {g: pct(e["counts"][g], e["ended"]) for g in END_GROUPS}, n_text(e["ended"], "ended", min_n)))
    _stacked_h(b, rows, END_GROUPS, END_GROUP_LABELS, STACK_COLORS, "% of ended runs")
    _title(c, "Survey: \"What ended your best run?\"")
    _survey_bars(c, BETA_SURVEY["best_run_end"], {"My own weapon's backfire", "Hitting a wall", "I'm not sure what killed me"})
    return _finish(fig, "Wall slams count every slam, whoever started the knock. Source: analytics sheet (damage, runs) and the Beta survey.", out)


def render_issue3(nums, out, min_n):
    plt = _plt()
    fig, (a, b) = _figure(plt, "Issue 3 · Nobody understood or used the black hole", [1.2, 1])
    _subtitle(fig, "The black hole in the Beta: feed it ten monsters, then deal half the Nash Prophet's health to it in 45 s to open the portal.")
    _title(a, "\"Did you lead enemies into a black hole on purpose?\"")
    _survey_bars(a, BETA_SURVEY["black_hole"], {"No, didn't understand how they work", "No, too risky or too far away"})
    _title(b, "Story runs that opened the black hole")
    _grouped(b, ["Opened the hole\n(all runs)", "Opened the hole\n(runs that reached Day 2)"],
             {bld: [(nums[bld]["hole"]["opened"], nums[bld]["hole"]["runs"]),
                    (nums[bld]["hole"]["opened"], nums[bld]["hole"]["reached_day2"])] for bld in SHOW},
             min_n, "% of story runs")
    for i, bld in enumerate(SHOW):
        h = nums[bld]["hole"]
        b.text(0.5, 0.62 - 0.1 * i, "%s: %d of %d story runs opened it" % (BUILD_LABELS[bld], h["opened"], h["runs"]),
               transform=b.transAxes, ha="center", fontsize=12, color=BUILD_COLORS[bld], fontweight="semibold")
    return _finish(fig, "Opened = a hole_check row (start or passed). Source: analytics sheet (v2_events, v2_days) and the Beta survey.", out)


def render_issue4(nums, out, min_n):
    plt = _plt()
    fig, (a, b) = _figure(plt, "Issue 4 · The base had too many rooms: players spent on Central Control first", [1, 1])
    _subtitle(fig, "Story mode purchases. The Beta base had four rooms with levels: Armament Bay, Energy Lab, Ship Launch Bay, Central Control.")
    _title(a, "Room of each fresh run's first purchase")
    rows = [(BUILD_LABELS[bld], {r: pct(nums[bld]["buy"]["first"][r], nums[bld]["buy"]["first_n"]) for r in ROOMS},
             n_text(nums[bld]["buy"]["first_n"], "runs", min_n)) for bld in SHOW]
    _stacked_h(a, rows, ROOMS, ROOM_LABELS, STACK_COLORS[:4], "% of runs (GDD hypothesis: no room above 50%)")
    _title(b, "Spending on Days 0 to 2, by room")
    rows = [(BUILD_LABELS[bld], nums[bld]["buy"]["early"], "%d units" % round(nums[bld]["buy"]["early_total"])) for bld in SHOW]
    _stacked_h(b, rows, ROOMS, ROOM_LABELS, STACK_COLORS[:4], "% of alloy + energy + dark matter spent")
    return _finish(fig, "Source: analytics sheet (v2_purchases; fresh and continued runs told apart with runs + v2_days + v2_events).", out)


# ---------------------------------------------------------------- the summary

def summary_markdown(nums):
    cols = SHOW

    def frac(k, n):
        return "%d%% (%d/%d)" % (round(pct(k, n)), k, n) if n else "no data"

    def row(label, cells):
        return "| %s | %s |" % (label, " | ".join(cells))

    lines = ["# Gold issues: the numbers behind the charts", "",
             "Story mode only, by build label (`-beta` = the /beta/ page, `-gold` = the /gold/ page).", "",
             row("", [BUILD_LABELS[b] for b in cols]), "|---|" + "---|" * len(cols),
             row("Story runs started", [str(nums[b]["days"]["runs_started"]) for b in cols])]
    for d in range(4):
        lines.append(row("Players who reached Day %d's dawn" % d, [frac(nums[b]["days"][d]["dawn"], nums[b]["days"][d]["played"]) for b in cols]))
    lines.append(row("Defeated players who fell on Day 1", [frac(nums[b]["days"][1]["defeated"], nums[b]["days"]["defeated_total"]) for b in cols]))
    for key in DMG_GROUPS:
        lines.append(row("Damage share: %s" % DMG_LABELS[key], ["%.1f%%" % nums[b]["damage"]["shares"][key] for b in cols]))
    for key in END_GROUPS:
        lines.append(row("Runs ended by: %s" % END_GROUP_LABELS[key], [frac(nums[b]["ends"]["counts"][key], nums[b]["ends"]["ended"]) for b in cols]))
    lines.append(row("Runs that opened the black hole", [frac(nums[b]["hole"]["opened"], nums[b]["hole"]["runs"]) for b in cols]))
    for r in ROOMS:
        lines.append(row("First purchase in %s" % ROOM_LABELS[r], [frac(nums[b]["buy"]["first"][r], nums[b]["buy"]["first_n"]) for b in cols]))
    for r in ROOMS:
        lines.append(row("Days 0-2 spending: %s" % ROOM_LABELS[r], ["%.0f%%" % nums[b]["buy"]["early"][r] for b in cols]))
    return "\n".join(lines) + "\n"


# ---------------------------------------------------------------- main

def build_parser():
    p = argparse.ArgumentParser(description="Chart the four Gold issues, Beta against Gold, from CSV exports of the analytics sheet.")
    p.add_argument("--runs", required=True, metavar="CSV", help="'runs' export (path or CSV export URL)")
    p.add_argument("--damage", required=True, metavar="CSV", help="'damage' export")
    p.add_argument("--days", required=True, metavar="CSV", help="'v2_days' export")
    p.add_argument("--purchases", required=True, metavar="CSV", help="'v2_purchases' export")
    p.add_argument("--events", required=True, metavar="CSV", help="'v2_events' export")
    p.add_argument("--out-dir", default="gold-issues", help="folder for the PNGs and the summary (default: gold-issues)")
    p.add_argument("--min-n", type=int, default=10, help="bars from fewer players or runs than this are hatched (default 10)")
    p.add_argument("--builds", default="beta", help="builds to draw, comma-separated: beta (default) or beta,gold")
    p.add_argument("--skip-metrics", action="store_true", help="do not redraw the four GDD metric charts per build")
    return p


def main(argv=None):
    args = build_parser().parse_args(argv)
    SHOW[:] = [b for b in (x.strip() for x in args.builds.split(",")) if b in BUILDS] or ["beta"]
    tables = {tab: load_rows(path) for tab, path in zip(TABS, (args.runs, args.damage, args.days, args.purchases, args.events))}
    by_build = split_by_build(tables)
    os.makedirs(args.out_dir, exist_ok=True)
    nums = all_numbers(by_build)
    written = [render_issue1(nums, os.path.join(args.out_dir, "issue1-day1-difficulty.png"), args.min_n),
               render_issue2(nums, os.path.join(args.out_dir, "issue2-self-damage.png"), args.min_n),
               render_issue3(nums, os.path.join(args.out_dir, "issue3-black-hole.png"), args.min_n),
               render_issue4(nums, os.path.join(args.out_dir, "issue4-base-complexity.png"), args.min_n)]
    summary = summary_markdown(nums)
    path = os.path.join(args.out_dir, "gold-issues-summary.md")
    with open(path, "w", encoding="utf-8") as f:
        f.write(summary)
    written.append(path)
    print(summary)
    if not args.skip_metrics:
        for bld in SHOW:
            folder = os.path.join(args.out_dir, bld)
            os.makedirs(folder, exist_ok=True)
            paths = []
            for tab in TABS:
                p = os.path.join(folder, "_%s.csv" % tab)
                write_csv(by_build[bld][tab] or [], p)
                paths.append(p)
            psm.main(["--runs", paths[0], "--damage", paths[1], "--days", paths[2], "--purchases", paths[3], "--events", paths[4],
                      "--out-dir", folder])
            for p in paths:
                os.remove(p)
    for p in written:
        print("Wrote " + p)
    return 0


if __name__ == "__main__":
    sys.exit(main())
