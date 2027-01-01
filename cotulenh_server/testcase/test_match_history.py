from datetime import datetime, timedelta, timezone
import os
from pathlib import Path
import sys
import tempfile
import unittest

from sqlalchemy import create_engine

SERVER_DIR = Path(__file__).resolve().parents[1]
if str(SERVER_DIR) not in sys.path:
    sys.path.insert(0, str(SERVER_DIR))

_had_db_url = "DATABASE_URL" in os.environ
if not _had_db_url:
    os.environ["DATABASE_URL"] = "sqlite:///:memory:"
try:
    import main  # noqa: E402
finally:
    if not _had_db_url:
        os.environ.pop("DATABASE_URL", None)
from models import Match, User, db  # noqa: E402


class MatchHistoryEndpointTests(unittest.TestCase):
    def setUp(self):
        self._tmp = tempfile.TemporaryDirectory()
        self.tmp_path = Path(self._tmp.name)

        self.app = main.app
        self._orig_uri = self.app.config.get("SQLALCHEMY_DATABASE_URI")
        self._orig_testing = self.app.config.get("TESTING")
        test_uri = f"sqlite:///{(self.tmp_path / 'test_history.db').as_posix()}"
        self.app.config["TESTING"] = True
        self.app.config["SQLALCHEMY_DATABASE_URI"] = test_uri

        with self.app.app_context():
            db.session.remove()
            self._orig_engine = db.engines[None]
            db.engines[None] = create_engine(test_uri)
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

            t_now = main.utc_now()
            t_expired = t_now - timedelta(days=15)
            t1 = t_now - timedelta(hours=2)
            t2 = t_now - timedelta(hours=1)

            # 0. Expired match (> 14 days)
            m0 = Match(
                room_code="OLD14D",
                red_player_id=me.id,
                blue_player_id=opp.id,
                winner_id=me.id,
                result="red_win",
                red_elo_change=12,
                blue_elo_change=-12,
                coin_bet=1000,
                moves_json='[{"no": 1, "by": "red", "piece_id": "r_tank1", "piece_name": "Xe Tăng", "from": [5, 3], "to": [5, 4]}]',
                record_expires_at=t_expired + timedelta(days=14),
                created_at=t_expired,
            )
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
                moves_json='[{"no": 1, "by": "red", "piece_id": "r_art1", "piece_name": "Pháo Binh", "from": [3, 2], "to": [3, 5], "captured": []}]',
                record_expires_at=t1 + timedelta(days=14),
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
                moves_json='[]',
                record_expires_at=t2 + timedelta(days=14),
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
                created_at=t_now,
            )
            db.session.add_all([m0, m1, m2, m3])
            db.session.commit()

            self.expired_match_id = m0.id
            self.active_match_id = m1.id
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
            db.engines[None] = self._orig_engine
        if self._orig_uri is not None:
            self.app.config["SQLALCHEMY_DATABASE_URI"] = self._orig_uri
        self.app.config["TESTING"] = self._orig_testing
        self._tmp.cleanup()

    def test_history_returns_only_pvp_matches_and_utc_timestamps(self):
        res = self.client.get("/api/matches/history", headers=self.headers)
        self.assertEqual(res.status_code, 200)
        data = res.get_json()
        # Legacy bot/solo row (red_player_id == blue_player_id) must be excluded
        self.assertEqual(len(data), 3)

        # Ordered newest first
        loss_match, win_match, expired_match = data[0], data[1], data[2]

        # Loss match (me is blue)
        self.assertNotIn("is_bot", loss_match)
        self.assertFalse(loss_match["record_expired"])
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
        self.assertFalse(win_match["record_expired"])
        self.assertEqual(win_match["room_code"], "8492015")
        self.assertEqual(win_match["side"], "red")
        self.assertEqual(win_match["result"], "Thắng")
        self.assertEqual(win_match["elo_change"], 24)
        self.assertEqual(win_match["coin_change"], 50000)
        self.assertEqual(win_match["my_username"], "commander_me")
        self.assertEqual(win_match["my_elo"], 1520)
        self.assertEqual(win_match["my_avatar_id"], "commander")
        self.assertEqual(win_match["my_elite_rank"], 1)

        # Expired match (> 14 days)
        self.assertTrue(expired_match["record_expired"])
        self.assertEqual(expired_match["room_code"], "OLD14D")

    def test_match_record_download_and_14_day_auto_purge(self):
        # Active match returns 200 with moves
        res_active = self.client.get(f"/api/matches/{self.active_match_id}/record", headers=self.headers)
        self.assertEqual(res_active.status_code, 200)
        body = res_active.get_json()
        self.assertEqual(len(body["moves"]), 1)
        self.assertEqual(body["moves"][0]["piece_name"], "Pháo Binh")

        # Expired match returns 410 and purges moves_json
        res_expired = self.client.get(f"/api/matches/{self.expired_match_id}/record", headers=self.headers)
        self.assertEqual(res_expired.status_code, 410)
        self.assertTrue(res_expired.get_json()["expired"])

        with self.app.app_context():
            expired_row = db.session.get(Match, self.expired_match_id)
            self.assertIsNone(expired_row.moves_json)
            active_row = db.session.get(Match, self.active_match_id)
            self.assertIsNotNone(active_row.moves_json)

            # Re-seed expired moves_json and verify batch purge job clears it
            expired_row.moves_json = '[{"no": 1}]'
            db.session.commit()
            purged_count = main.purge_expired_match_records()
            self.assertEqual(purged_count, 1)
            self.assertIsNone(db.session.get(Match, self.expired_match_id).moves_json)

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
                created_at=main.utc_now() + timedelta(minutes=1),
            )
            db.session.add(m_draw)
            me = db.session.get(User, self.me_id)
            opp = db.session.get(User, self.opp_id)
            me.wins, me.losses, me.draws = 1, 1, 5
            opp.wins, opp.losses, opp.draws = 0, 0, 3
            db.session.commit()

        history = self.client.get("/api/matches/history", headers=self.headers).get_json()
        self.assertEqual(len(history), 4)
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
