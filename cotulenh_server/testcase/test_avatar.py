from io import BytesIO
import os
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

from PIL import Image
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
from models import User, db  # noqa: E402


def _make_png_bytes(width=400, height=300, color=(20, 120, 200)):
    buf = BytesIO()
    Image.new("RGB", (width, height), color).save(buf, format="PNG")
    buf.seek(0)
    return buf


class AvatarEndpointTests(unittest.TestCase):
    def setUp(self):
        self._tmp = tempfile.TemporaryDirectory()
        self.tmp_path = Path(self._tmp.name)
        self.avatar_dir = self.tmp_path / "avatars"
        self._avatar_patch = patch.object(main, "AVATAR_DIR", self.avatar_dir)
        self._avatar_patch.start()

        self.app = main.app
        self._orig_uri = self.app.config.get("SQLALCHEMY_DATABASE_URI")
        self._orig_testing = self.app.config.get("TESTING")
        test_uri = f"sqlite:///{(self.tmp_path / 'test_avatar.db').as_posix()}"
        self.app.config["TESTING"] = True
        self.app.config["SQLALCHEMY_DATABASE_URI"] = test_uri

        with self.app.app_context():
            db.session.remove()
            self._orig_engine = db.engines[None]
            db.engines[None] = create_engine(test_uri)
            db.create_all()

            user = User(
                username="avatar_tester",
                email="avatar_tester@example.com",
                password_hash="hashed",
                reputation=9,
            )
            db.session.add(user)
            db.session.commit()
            token = main.create_access_token(identity=str(user.id))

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
        self._avatar_patch.stop()
        self._tmp.cleanup()

    def test_choose_preset_avatar_canonical_and_pfp_ids(self):
        for preset in ("air_force", "militia", "navy", "commander", "infantry", "pfp1", "pfp2", "pfp3", "pfp4", "pfp5"):
            res = self.client.post("/api/profile/avatar", json={"avatar_id": preset}, headers=self.headers)
            self.assertEqual(res.status_code, 200)
            user_data = res.get_json()["user"]
            self.assertEqual(user_data["avatar_id"], preset)
            self.assertIsNone(user_data["avatar_url"])
            self.assertEqual(user_data["reputation"], 9)

    def test_choose_invalid_preset_avatar_returns_400(self):
        res = self.client.post("/api/profile/avatar", json={"avatar_id": "invalid_preset"}, headers=self.headers)
        self.assertEqual(res.status_code, 400)

    def test_upload_avatar_saves_256_png_and_serves_it(self):
        res = self.client.post(
            "/api/profile/avatar/upload",
            data={"file": (_make_png_bytes(420, 260), "avatar.png")},
            content_type="multipart/form-data",
            headers=self.headers,
        )
        self.assertEqual(res.status_code, 200)
        user_data = res.get_json()["user"]
        self.assertEqual(user_data["reputation"], 9)
        avatar_url = user_data["avatar_url"]
        self.assertTrue(avatar_url and avatar_url.startswith("/api/avatars/"))

        filename = avatar_url.rsplit("/", 1)[-1]
        saved_path = self.avatar_dir / filename
        self.assertTrue(saved_path.exists())
        with Image.open(saved_path) as saved_img:
            self.assertEqual(saved_img.size, (256, 256))
            self.assertEqual(saved_img.format, "PNG")

        get_res = self.client.get(avatar_url)
        self.assertEqual(get_res.status_code, 200)
        self.assertEqual(get_res.mimetype, "image/png")
        get_res.close()

    def test_upload_second_avatar_deletes_previous_file(self):
        res1 = self.client.post(
            "/api/profile/avatar/upload",
            data={"file": (_make_png_bytes(256, 256, (10, 20, 30)), "first.png")},
            content_type="multipart/form-data",
            headers=self.headers,
        )
        self.assertEqual(res1.status_code, 200)
        first_file = self.avatar_dir / res1.get_json()["user"]["avatar_url"].rsplit("/", 1)[-1]
        self.assertTrue(first_file.exists())

        res2 = self.client.post(
            "/api/profile/avatar/upload",
            data={"file": (_make_png_bytes(256, 256, (40, 50, 60)), "second.png")},
            content_type="multipart/form-data",
            headers=self.headers,
        )
        self.assertEqual(res2.status_code, 200)
        second_file = self.avatar_dir / res2.get_json()["user"]["avatar_url"].rsplit("/", 1)[-1]
        self.assertTrue(second_file.exists())
        self.assertFalse(first_file.exists())

    def test_switching_back_to_preset_deletes_uploaded_file(self):
        res_up = self.client.post(
            "/api/profile/avatar/upload",
            data={"file": (_make_png_bytes(256, 256), "custom.png")},
            content_type="multipart/form-data",
            headers=self.headers,
        )
        self.assertEqual(res_up.status_code, 200)
        uploaded_file = self.avatar_dir / res_up.get_json()["user"]["avatar_url"].rsplit("/", 1)[-1]
        self.assertTrue(uploaded_file.exists())

        res_preset = self.client.post("/api/profile/avatar", json={"avatar_id": "pfp3"}, headers=self.headers)
        self.assertEqual(res_preset.status_code, 200)
        user_data = res_preset.get_json()["user"]
        self.assertEqual(user_data["avatar_id"], "pfp3")
        self.assertIsNone(user_data["avatar_url"])
        self.assertFalse(uploaded_file.exists())


if __name__ == "__main__":
    unittest.main(verbosity=2)
