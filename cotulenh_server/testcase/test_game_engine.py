import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import game_engine as ge


def make_piece(pid, kind, side, x, y, alive=True, hero=False, score=None):
    return ge.Piece(
        piece_id=pid,
        kind=kind,
        side=side,
        x=x,
        y=y,
        alive=alive,
        hero=hero,
        score=ge.SCORES[kind] if score is None else score,
    )


class GameEngineRulesTest(unittest.TestCase):
    def test_initial_board_has_38_pieces_and_updated_layout(self):
        pieces = ge.initial_pieces()
        self.assertEqual(len(pieces), 38)
        by_id = {p.piece_id: p for p in pieces}

        # Updated HQ and artillery/anti-air coordinates
        self.assertEqual((by_id["r_hq1"].kind, by_id["r_hq1"].x, by_id["r_hq1"].y), (ge.HEADQUARTER, 5, 1))
        self.assertEqual((by_id["r_hq2"].kind, by_id["r_hq2"].x, by_id["r_hq2"].y), (ge.HEADQUARTER, 7, 1))
        self.assertEqual((by_id["b_hq1"].kind, by_id["b_hq1"].x, by_id["b_hq1"].y), (ge.HEADQUARTER, 5, 10))
        self.assertEqual((by_id["r_art1"].x, by_id["r_art1"].y), (3, 2))
        self.assertEqual((by_id["r_aa1"].x, by_id["r_aa1"].y), (4, 3))
        self.assertEqual((by_id["b_aa1"].x, by_id["b_aa1"].y), (4, 8))
        self.assertEqual((by_id["b_art2"].x, by_id["b_art2"].y), (9, 9))

        # Headquarters cannot move unless Hero
        self.assertEqual(ge.valid_moves(pieces, by_id["r_hq1"]), set())

    def test_engineer_river_bank_stacking_and_crossing(self):
        r_cmd = make_piece("r_cmd", ge.COMMANDER, "red", 6, 0)
        b_cmd = make_piece("b_cmd", ge.COMMANDER, "blue", 6, 11)
        r_eng = make_piece("r_eng1", ge.ENGINEER, "red", 4, 5)
        r_art = make_piece("r_art1", ge.ARTILLERY, "red", 4, 4)
        pieces = [r_cmd, b_cmd, r_eng, r_art]

        # Artillery can stack onto Engineer at river bank (y=5)
        self.assertIn((4, 5), ge.valid_moves(pieces, r_art))
        err, res = ge.apply_move(pieces, "red", "r_art1", 4, 5)
        self.assertIsNone(err)
        self.assertEqual((r_art.x, r_art.y), (4, 5))

        # Engineer carries Artillery across deep river (4,5) -> (4,6)
        self.assertIn((4, 6), ge.valid_moves(pieces, r_eng))
        err, res = ge.apply_move(pieces, "red", "r_eng1", 4, 6, move_stack=True)
        self.assertIsNone(err)
        self.assertEqual(set(res["moved"]), {"r_eng1", "r_art1"})
        self.assertEqual((r_art.x, r_art.y), (4, 6))
        self.assertEqual(res["deployment_remaining"], [])

        # Warship sailing from sea (1,3) to coast (2,3) triggers deployment for carried passenger
        r_ship = make_piece("r_ship1", ge.WARSHIP, "red", 1, 3)
        r_inf = make_piece("r_inf1", ge.INFANTRY, "red", 1, 3)
        ship_pieces = [r_cmd, b_cmd, r_ship, r_inf]
        err, res = ge.apply_move(ship_pieces, "red", "r_ship1", 2, 3, move_stack=True)
        self.assertIsNone(err)
        self.assertEqual(res["deployment_remaining"], ["r_inf1"])

        # Stacking away from river bank is not allowed for Engineer
        r_eng_away = make_piece("r_eng2", ge.ENGINEER, "red", 3, 4)
        r_rkt = make_piece("r_rkt", ge.ROCKET, "red", 3, 3)
        self.assertFalse(ge.can_stack(r_rkt, [r_eng_away]))

    def test_heavy_river_restrictions_and_tank_free_crossing(self):
        r_cmd = make_piece("r_cmd", ge.COMMANDER, "red", 6, 0)
        b_cmd = make_piece("b_cmd", ge.COMMANDER, "blue", 6, 11)
        r_aa = make_piece("r_aa1", ge.ANTI_AIR, "red", 4, 5)
        r_rkt_ford = make_piece("r_rkt", ge.ROCKET, "red", 5, 5)
        r_tank = make_piece("r_tank1", ge.TANK, "red", 3, 4)
        b_inf = make_piece("b_inf1", ge.INFANTRY, "blue", 4, 6)
        pieces = [r_cmd, b_cmd, r_aa, r_rkt_ford, r_tank, b_inf]

        # AntiAir at x=4,y=5 can capture across deep river (4,6), but cannot move to empty deep river across
        self.assertIn((4, 6), ge.valid_moves(pieces, r_aa))
        b_inf.alive = False
        self.assertNotIn((4, 6), ge.valid_moves(pieces, r_aa))

        # Rocket on shallow ford x=5,y=5 can move straight to (5,6) and (5,7), not diagonally across river
        rkt_moves = ge.valid_moves(pieces, r_rkt_ford)
        self.assertIn((5, 6), rkt_moves)
        self.assertIn((5, 7), rkt_moves)
        self.assertNotIn((6, 6), rkt_moves)

        # Tank crosses deep river freely at x=3 (y=4 -> y=6)
        self.assertIn((3, 6), ge.valid_moves(pieces, r_tank))

    def test_militia_diagonal_shore_shot(self):
        r_cmd = make_piece("r_cmd", ge.COMMANDER, "red", 6, 0)
        b_cmd = make_piece("b_cmd", ge.COMMANDER, "blue", 6, 11)
        r_mil = make_piece("r_mil", ge.MILITIA, "red", 2, 4)
        b_ship = make_piece("b_ship1", ge.WARSHIP, "blue", 1, 5)
        pieces = [r_cmd, b_cmd, r_mil, b_ship]

        self.assertIn((1, 5), ge.valid_moves(pieces, r_mil))
        err, res = ge.apply_move(pieces, "red", "r_mil", 1, 5)
        self.assertIsNone(err)
        self.assertTrue(res["stand_shoot"])
        self.assertEqual((r_mil.x, r_mil.y), (2, 4))
        self.assertFalse(b_ship.alive)

    def test_air_force_fire_ring_intercept_kamikaze_bombing_and_hero(self):
        # 1. Transit through a fire ring that doesn't cover target -> shot down at edge
        r_cmd = make_piece("r_cmd", ge.COMMANDER, "red", 6, 0)
        b_cmd = make_piece("b_cmd", ge.COMMANDER, "blue", 6, 11)
        r_air = make_piece("r_air1", ge.AIR_FORCE, "red", 4, 4)
        b_aa = make_piece("b_aa1", ge.ANTI_AIR, "blue", 4, 6)  # ring: y in 5..7
        pieces = [r_cmd, b_cmd, r_air, b_aa]

        err, res = ge.apply_move(pieces, "red", "r_air1", 4, 8)
        self.assertIsNone(err)
        self.assertTrue(res["attacker_destroyed"])
        self.assertEqual(res["to"], [4, 5])
        self.assertFalse(r_air.alive)

        # 2. Target inside 1 fire ring -> kamikaze 1-for-1
        r_air2 = make_piece("r_air2", ge.AIR_FORCE, "red", 4, 4)
        pieces = [r_cmd, b_cmd, r_air2, make_piece("b_aa1", ge.ANTI_AIR, "blue", 4, 6)]
        err, res = ge.apply_move(pieces, "red", "r_air2", 4, 6)
        self.assertIsNone(err)
        self.assertTrue(res["attacker_destroyed"])
        self.assertEqual(res["captured"], ["b_aa1"])

        # 3. Hero AirForce ignores fire rings and can bomb ("stand") outside sea
        r_air_hero = make_piece("r_air_h", ge.AIR_FORCE, "red", 4, 4, hero=True)
        b_tank = make_piece("b_tank1", ge.TANK, "blue", 4, 8)
        pieces = [r_cmd, b_cmd, r_air_hero, make_piece("b_aa1", ge.ANTI_AIR, "blue", 4, 6), b_tank]
        err, res = ge.apply_move(pieces, "red", "r_air_h", 4, 8, capture_mode="stand")
        self.assertIsNone(err)
        self.assertTrue(r_air_hero.alive)
        self.assertEqual((r_air_hero.x, r_air_hero.y), (4, 4))
        self.assertTrue(res["stand_shoot"])
        self.assertFalse(b_tank.alive)

    def test_free_anti_air_strike_does_not_cost_turn(self):
        r_cmd = make_piece("r_cmd", ge.COMMANDER, "red", 6, 0)
        b_cmd = make_piece("b_cmd", ge.COMMANDER, "blue", 6, 11)
        r_rkt = make_piece("r_rkt", ge.ROCKET, "red", 6, 4)
        b_air = make_piece("b_air1", ge.AIR_FORCE, "blue", 6, 6)  # Manhattan dist 2 <= 2
        pieces = [r_cmd, b_cmd, r_rkt, b_air]

        self.assertIn((6, 6), ge.valid_moves(pieces, r_rkt))
        err, res = ge.apply_move(pieces, "red", "r_rkt", 6, 6)
        self.assertIsNone(err)
        self.assertTrue(res["free_action"])
        self.assertTrue(res["stand_shoot"])
        self.assertEqual((r_rkt.x, r_rkt.y), (6, 4))
        self.assertFalse(b_air.alive)

    def test_warship_water_steps_unblocked_and_bombardment(self):
        self.assertFalse(ge.is_warship_water_step(3, 5, 2, 4))
        self.assertTrue(ge.is_warship_water_step(3, 5, 4, 6))
        self.assertTrue(ge.is_warship_water_step(1, 3, 2, 4))

        r_cmd = make_piece("r_cmd", ge.COMMANDER, "red", 6, 0)
        b_cmd = make_piece("b_cmd", ge.COMMANDER, "blue", 6, 11)
        r_ship = make_piece("r_ship", ge.WARSHIP, "red", 1, 2)
        r_ship2 = make_piece("r_ship2", ge.WARSHIP, "red", 1, 3)  # friendly blocker ignored by warship on water
        b_tank = make_piece("b_tank", ge.TANK, "blue", 3, 2)       # land target <=3 steps
        pieces = [r_cmd, b_cmd, r_ship, r_ship2, b_tank]

        moves = ge.valid_moves(pieces, r_ship)
        self.assertIn((1, 5), moves)   # passes over r_ship2
        self.assertIn((3, 2), moves)   # land bombardment

        err, res = ge.apply_move(pieces, "red", "r_ship", 3, 2)
        self.assertIsNone(err)
        self.assertTrue(res["stand_shoot"])
        self.assertEqual((r_ship.x, r_ship.y), (1, 2))
        self.assertFalse(b_tank.alive)

    def test_commander_cross_duel_and_self_check_execution(self):
        # 1. Commander cross duel: moving commander into open cross line of enemy commander dies
        r_cmd = make_piece("r_cmd", ge.COMMANDER, "red", 5, 0)
        b_cmd = make_piece("b_cmd", ge.COMMANDER, "blue", 6, 11)
        pieces = [r_cmd, b_cmd]

        err, res = ge.apply_move(pieces, "red", "r_cmd", 7, 0)
        self.assertIsNone(err)
        self.assertTrue(res["commander_cross_duel"])
        self.assertTrue(res["attacker_destroyed"])
        self.assertEqual(res["to"], [6, 0])
        self.assertFalse(r_cmd.alive)

        # 2. Protected on carrier (Tank) avoids cross duel and exposed face-off
        r_cmd2 = make_piece("r_cmd", ge.COMMANDER, "red", 5, 2)
        r_tank = make_piece("r_tank1", ge.TANK, "red", 7, 2)
        b_cmd2 = make_piece("b_cmd", ge.COMMANDER, "blue", 7, 11)
        pieces = [r_cmd2, r_tank, b_cmd2]
        err, res = ge.apply_move(pieces, "red", "r_cmd", 7, 2)
        self.assertIsNone(err)
        self.assertFalse(res["commander_cross_duel"])
        self.assertTrue(r_cmd2.alive)

        # 3. Self-check execution by enemy Artillery promotes Artillery and kills moving Commander
        r_cmd3 = make_piece("r_cmd", ge.COMMANDER, "red", 4, 0)
        b_cmd3 = make_piece("b_cmd", ge.COMMANDER, "blue", 6, 11)
        b_art = make_piece("b_art", ge.ARTILLERY, "blue", 5, 3)
        pieces = [r_cmd3, b_cmd3, b_art]
        err, res = ge.apply_move(pieces, "red", "r_cmd", 5, 0)
        self.assertIsNone(err)
        self.assertFalse(r_cmd3.alive)
        self.assertTrue(b_art.hero)
        self.assertIn("b_art", res["promoted"])

    def test_hero_promotion_last_defender_headquarter_and_carried_ids(self):
        r_cmd = make_piece("r_cmd", ge.COMMANDER, "red", 6, 0)
        r_hq = make_piece("r_hq1", ge.HEADQUARTER, "red", 5, 1)
        b_cmd = make_piece("b_cmd", ge.COMMANDER, "blue", 6, 11)
        r_ship = make_piece("r_ship", ge.WARSHIP, "red", 2, 3)
        r_inf = make_piece("r_inf1", ge.INFANTRY, "red", 2, 3)
        r_tank = make_piece("r_tank1", ge.TANK, "red", 2, 3)
        pieces = [r_cmd, r_hq, b_cmd, r_ship, r_inf, r_tank]

        # Selective carry: carry only r_inf1, leave r_tank1 behind -> triggers deployment for r_tank1
        err, res = ge.apply_move(pieces, "red", "r_ship", 2, 4, carried_ids=["r_inf1"])
        self.assertIsNone(err)
        self.assertEqual(set(res["moved"]), {"r_ship", "r_inf1"})
        self.assertEqual((r_tank.x, r_tank.y), (2, 3))
        self.assertEqual(res["deployment_remaining"], ["r_tank1"])

        # Last defender promotion: remove r_ship, r_inf, r_tank -> r_hq becomes hero
        for p in (r_ship, r_inf, r_tank):
            p.alive = False
        b_inf = make_piece("b_inf1", ge.INFANTRY, "blue", 10, 7)
        pieces = [r_cmd, r_hq, b_cmd, b_inf]
        err, res = ge.apply_move(pieces, "blue", "b_inf1", 10, 6)
        self.assertIsNone(err)
        self.assertTrue(r_hq.hero)
        self.assertIn("r_hq1", res["promoted"])
        self.assertTrue(len(ge.valid_moves(pieces, r_hq)) > 0)

    def test_calculate_scores_and_score_winner(self):
        pieces = ge.initial_pieces()
        winner, red_score, blue_score = ge.score_winner(pieces)
        self.assertIsNone(winner)
        self.assertEqual(red_score, blue_score)

        # Red loses an infantry (10đ) -> Blue leads
        r_inf = ge.find_piece(pieces, "r_inf1")
        r_inf.alive = False
        winner, red_score, blue_score = ge.score_winner(pieces)
        self.assertEqual(winner, "blue")
        self.assertEqual(blue_score - red_score, 10)

        # Red promotes a piece to hero (+10đ) -> ties again, then Blue loses tank -> Red wins
        r_tank = ge.find_piece(pieces, "r_tank1")
        r_tank.hero = True
        r_tank.score += 10
        winner, red_score, blue_score = ge.score_winner(pieces)
        self.assertIsNone(winner)
        self.assertEqual(red_score, blue_score)

        b_tank = ge.find_piece(pieces, "b_tank1")
        b_tank.alive = False
        winner, red_score, blue_score = ge.score_winner(pieces)
        self.assertEqual(winner, "red")
        self.assertEqual(red_score - blue_score, 20)


if __name__ == "__main__":
    unittest.main(verbosity=2)
