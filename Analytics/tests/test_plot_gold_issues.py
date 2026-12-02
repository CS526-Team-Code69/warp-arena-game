"""Tests for plot_gold_issues.py. No network: python -m unittest discover -s Analytics/tests -v"""

import contextlib
import io
import os
import sys
import tempfile
import unittest

sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))
import plot_gold_issues as g  # noqa: E402

COMMON = "received_at,event,run_id,session_id,edition,build"
RUNS = COMMON + ",outcome,cause,enemy,elite,stage,wave,run_seconds,level,kills,starting_weapon,mode\n" + "\n".join([
    "t,run_start,b1,s1,en,1.0.0+33cb77e4-beta,,,,FALSE,tutorial,0,0,1,0,Pistol,story",
    "t,run_end,b1,s1,en,1.0.0+33cb77e4-beta,defeat,backfire,,FALSE,day,1,90,1,5,Pistol,story",
    "t,run_start,b2,s2,en,1.0.0+33cb77e4-beta,,,,FALSE,tutorial,0,0,1,0,Pistol,story",
    "t,run_end,b2,s2,en,1.0.0+33cb77e4-beta,defeat,enemy,Spitter,FALSE,day,1,90,1,5,Pistol,story",
    "t,run_start,g1,s3,en,1.0.0+y-gold,,,,FALSE,tutorial,0,0,1,0,Pistol,story",
    "t,run_start,o1,s4,en,1.0.0+z,,,,FALSE,tutorial,0,0,1,0,Pistol,story",  # neither build: left out
    "t,run_start,x1,s6,en,1.0.0+22247063-beta,,,,FALSE,tutorial,0,0,1,0,Pistol,story",  # a test build ending in -beta: left out
    "t,run_start,t1,s5,test,1.0.0+33cb77e4-beta,,,,FALSE,tutorial,0,0,1,0,Pistol,story",  # test row: left out
])
DAMAGE = COMMON + ",stage,wave,bucket,source,dot,damage,damage_pct,hits,mode\n" + "\n".join([
    "t,wave_damage,b1,s1,en,1.0.0+33cb77e4-beta,day,1,D01,Spitter,FALSE,10,60,2,story",
    "t,wave_damage,b1,s1,en,1.0.0+33cb77e4-beta,day,1,D01,backfire,FALSE,10,40,2,story",
    "t,wave_damage,g1,s3,en,1.0.0+y-gold,day,0,D00,shadow,FALSE,10,10,1,story",
])
DAY_COLS = ("day,overtime,reached_dawn,end_stage,end_cause,kills,player_damage,player_damage_pct,player_hits,base_damage,base_damage_hp,"
            "base_hp,base_shield,base_max_hp,earned_alloy,earned_energy,earned_dark,spent_alloy,spent_energy,spent_dark,alloy,energy,"
            "dark,night_death,lost_alloy,lost_energy,lost_dark,shadows,overrun_regions,repairs")
REST = ",".join(["0"] * 16)  # earned_alloy .. repairs
DAYS = COMMON + "," + DAY_COLS + "\n" + "\n".join([
    "t,v2_day,b1,s1,en,1.0.0+33cb77e4-beta,0,FALSE,TRUE,,,4,0,0,0,0,0,1000,0,1000," + REST,
    "t,v2_day,b1,s1,en,1.0.0+33cb77e4-beta,1,FALSE,FALSE,day,died,4,0,0,0,0,0,1000,0,1000," + REST,
    "t,v2_day,b2,s2,en,1.0.0+33cb77e4-beta,0,FALSE,TRUE,,,4,0,0,0,0,0,1000,0,1000," + REST,
    "t,v2_day,b2,s2,en,1.0.0+33cb77e4-beta,1,FALSE,FALSE,day,died,4,0,0,0,0,0,1000,0,1000," + REST,
])
PURCHASES = COMMON + ",day,stage,item,detail,room,alloy,energy,dark\n" + "\n".join([
    "t,v2_purchase,b1,s1,en,1.0.0+33cb77e4-beta,0,dusk,room_upgrade,,Control,20,0,0",
    "t,v2_purchase,b2,s2,en,1.0.0+33cb77e4-beta,0,dusk,room_upgrade,,Control,20,0,0",
    "t,v2_purchase,g1,s3,en,1.0.0+y-gold,0,dusk,room_upgrade,,Armament,10,0,0",
])
EVENTS = COMMON + ",day,stage,kind,detail,value\n" + "\n".join([
    "t,v2_event,b1,s1,en,1.0.0+33cb77e4-beta,0,tutorial,tutorial_step,Move,3",
    "t,v2_event,b2,s2,en,1.0.0+33cb77e4-beta,0,tutorial,tutorial_step,Move,3",
    "t,v2_event,g1,s3,en,1.0.0+y-gold,0,tutorial,tutorial_step,Move,3",
    "t,v2_event,g1,s3,en,1.0.0+y-gold,2,dusk,hole_check,passed,1",
])


class GoldIssuesTests(unittest.TestCase):
    def setUp(self):
        self.dir = tempfile.mkdtemp()
        self.paths = {}
        for name, text in (("runs", RUNS), ("damage", DAMAGE), ("days", DAYS), ("purchases", PURCHASES), ("events", EVENTS)):
            path = os.path.join(self.dir, name + ".csv")
            with open(path, "w", encoding="utf-8") as f:
                f.write(text + "\n")
            self.paths[name] = path

    def tables(self):
        return g.split_by_build({tab: g.load_rows(self.paths[k]) for tab, k in
                                 zip(g.TABS, ("runs", "damage", "days", "purchases", "events"))})

    def test_rows_split_by_build_suffix_and_other_rows_left_out(self):
        by = self.tables()
        self.assertEqual(sorted({r["run_id"] for r in by["beta"]["runs"]}), ["b1", "b2"])
        self.assertEqual(sorted({r["run_id"] for r in by["gold"]["runs"]}), ["g1"])

    def test_other_beta_labels_are_left_out(self):
        self.assertEqual(g.build_of({"build": "1.0.0+33cb77e4-beta"}), "beta")
        self.assertIsNone(g.build_of({"build": "1.0.0+22247063-beta"}))
        self.assertIsNone(g.build_of({"build": "1.0.0+202b23a2-beta"}))
        self.assertEqual(g.build_of({"build": "1.0.0+609ae7df-gold"}), "gold")
        by = self.tables()
        self.assertNotIn("x1", {r["run_id"] for r in by["beta"]["runs"]})

    def test_numbers(self):
        nums = g.all_numbers(self.tables())
        beta, gold = nums["beta"], nums["gold"]
        self.assertEqual(beta["ends"]["counts"]["backfire"], 1)
        self.assertEqual(beta["ends"]["counts"]["enemy"], 1)
        self.assertAlmostEqual(beta["damage"]["shares"]["backfire"], 40.0)
        self.assertAlmostEqual(gold["damage"]["shares"]["shadow"], 100.0)
        self.assertEqual(beta["days"][1]["defeated"], 2)
        self.assertEqual(beta["buy"]["first"]["Control"], 2)
        self.assertEqual(gold["buy"]["first"]["Armament"], 1)
        self.assertEqual((beta["hole"]["opened"], gold["hole"]["opened"]), (0, 1))

    def test_main_writes_four_charts_and_summary(self):
        out = os.path.join(self.dir, "out")
        p = self.paths
        with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
            g.main(["--runs", p["runs"], "--damage", p["damage"], "--days", p["days"], "--purchases", p["purchases"],
                    "--events", p["events"], "--out-dir", out, "--skip-metrics"])
        for name in ("issue1-day1-difficulty.png", "issue2-self-damage.png", "issue3-black-hole.png", "issue4-base-complexity.png",
                     "gold-issues-summary.md"):
            self.assertTrue(os.path.getsize(os.path.join(out, name)) > 0, name)


if __name__ == "__main__":
    unittest.main()
