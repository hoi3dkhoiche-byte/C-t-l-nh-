from datetime import datetime, timedelta, timezone
from pathlib import Path
import sys
import tempfile
import unittest

SERVER_DIR = Path(__file__).resolve().parents[1]
if str(SERVER_DIR) not in sys.path:
    sys.path.insert(0, str(SERVER_DIR))

import main  # noqa: E402
from models import Match, User, db  # noqa: E402


class MatchHistoryEndpointTests(unittest.TestCase):
    def setUp(self):
        self._tmp = tempfile.TemporaryDirectory()
        self.tmp_path = Path(self._tmp.name)

        self.app = main.app
        self._orig_uri = self.app.config.get("SQLALCHEMY_DATABASE_URI")
        self._orig_testing = self.app.config.get("TESTING")
        self.app.config["TESTING"] = True
        self.app.config["SQLALCHEMY_DATABASE_URI"] = f"sqlite:///{self.tmp_path / 'test_history.db'}"

        with self.app.app_context():
            db.session.remove()
            db.engine.dispose()
            db.create_all()

            me = User(
                username="commander_me",
                email="me@example.com",
                password_hash="hashed",
                elo_rating=1520,
                avatar_id="commander",
            )
            opp = User(
                username="rival_blue",
                email="rival@example.com",
                password_hash="hashed",
                elo_rating=1360,
                avatar_id="navy",
                avatar_file="rival.png",
            )
            db.session.add_all([me, opp])
            db.session.commit()

            t1 = datetime(2026, 12, 12, 10, 0, 0)
            t2 = t1 + timedelta(hours=1)
            t3 = t2 + timedelta(hours=1)

            # 1. Red win (me is red)
            m1 = Match(
                room_code="8492015",
                red_player_id=me.id,
                blue_player_id=opp.id,
                winner_id=me.id,
                result="red_win",
                red_elo_change=24,
                blue_elo_change=-24,
                coin_bet=50000,
                created_at=t1,
            )
            # 2. Blue loss (me is blue, red_win)
            m2 = Match(
                room_code="8491823",
                red_player_id=opp.id,
                blue_player_id=me.id,
                winner_id=opp.id,
                result="red_win",
                red_elo_change=18,
                blue_elo_change=-18,
                coin_bet=30000,
                created_at=t2,
            )
            # 3. Bot match draw (blue_player_id == me.id)
            m3 = Match(
                room_code="CTL-BOT",
                red_player_id=me.id,
                blue_player_id=me.id,
                winner_id=None,
                result="draw",
                red_elo_change=0,
                blue_elo_change=0,
                coin_bet=10000,
                created_at=t3,
            )
            db.session.add_all([m1, m2, m3])
            db.session.commit()

            self.me_id = me.id
            self.opp_id = opp.id
            token = main.create_access_token(identity=str(me.id))

        self.client = self.app.test_client()
        self.headers = {"Authorization": f"Bearer {token}"}

    def tearDown(self):
        with self.app.app_context():
            db.session.remove()
            db.drop_all()
            db.engine.dispose()
        if self._orig_uri is not None:
            self.app.config["SQLALCHEMY_DATABASE_URI"] = self._orig_uri
        self.app.config["TESTING"] = self._orig_testing
        self._tmp.cleanup()

    def test_history_returns_only_pvp_matches_and_utc_timestamps(self):
        res = self.client.get("/api/matches/history", headers=self.headers)
        self.assertEqual(res.status_code, 200)
        data = res.get_json()
        # Legacy bot/solo row (red_player_id == blue_player_id) must be excluded
        self.assertEqual(len(data), 2)

        # Ordered newest first
        loss_match, win_match = data[0], data[1]

        # Loss match (me is blue)
        self.assertNotIn("is_bot", loss_match)
        self.assertEqual(loss_match["side"], "blue")
        self.assertEqual(loss_match["result"], "Thua")
        self.assertEqual(loss_match["elo_change"], -18)
        self.assertEqual(loss_match["coin_change"], -30000)
        self.assertEqual(loss_match["opponent_name"], "rival_blue")
        self.assertEqual(loss_match["opponent_elo"], 1360)
        self.assertEqual(loss_match["opponent_avatar_url"], "/api/avatars/rival.png")
        self.assertTrue(loss_match["played_at"].endswith("+00:00"))

        # Win match (me is red)
        self.assertNotIn("is_bot", win_match)
        self.assertEqual(win_match["room_code"], "8492015")
        self.assertEqual(win_match["side"], "red")
        self.assertEqual(win_match["result"], "Thắng")
        self.assertEqual(win_match["elo_change"], 24)
        self.assertEqual(win_match["coin_change"], 50000)
        self.assertEqual(win_match["my_username"], "commander_me")
        self.assertEqual(win_match["my_elo"], 1520)
        self.assertEqual(win_match["my_avatar_id"], "commander")
        self.assertEqual(win_match["my_elite_rank"], 1)

    def test_finish_match_rejects_missing_or_self_opponent(self):
        res_missing = self.client.post(
            "/api/matches/finish",
            json={"room_code": "SOLO", "result": "red_win", "bet_amount": 0},
            headers=self.headers,
        )
        self.assertEqual(res_missing.status_code, 400)

        res_self = self.client.post(
            "/api/matches/finish",
            json={"room_code": "SOLO", "result": "red_win", "bet_amount": 0, "opponent_id": self.me_id},
            headers=self.headers,
        )
        self.assertEqual(res_self.status_code, 400)

    def test_pvp_draw_in_history_and_win_rate_excludes_draws(self):
        with self.app.app_context():
            m_draw = Match(
                room_code="8499999",
                red_player_id=self.me_id,
                blue_player_id=self.opp_id,
                winner_id=None,
                result="draw",
                red_elo_change=0,
                blue_elo_change=0,
                coin_bet=20000,
                created_at=datetime(2026, 12, 12, 15, 0, 0),
            )
            db.session.add(m_draw)
            me = db.session.get(User, self.me_id)
            opp = db.session.get(User, self.opp_id)
            me.wins, me.losses, me.draws = 1, 1, 5
            opp.wins, opp.losses, opp.draws = 0, 0, 3
            db.session.commit()

        history = self.client.get("/api/matches/history", headers=self.headers).get_json()
        self.assertEqual(len(history), 3)
        self.assertEqual(history[0]["room_code"], "8499999")
        self.assertEqual(history[0]["result"], "Hòa")
        self.assertEqual(history[0]["elo_change"], 0)
        self.assertEqual(history[0]["coin_change"], 0)

        leaderboard = self.client.get("/api/leaderboard").get_json()
        by_name = {entry["username"]: entry for entry in leaderboard}
        self.assertEqual(by_name["commander_me"]["draws"], 5)
        self.assertEqual(by_name["commander_me"]["win_rate"], 50.0)
        self.assertEqual(by_name["rival_blue"]["draws"], 3)
        self.assertEqual(by_name["rival_blue"]["win_rate"], 0.0)


if __name__ == "__main__":
    unittest.main()
