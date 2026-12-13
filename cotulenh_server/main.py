import json
from io import BytesIO
import os
from pathlib import Path
import secrets
import ssl
import string
import threading
import time
from urllib.parse import urlencode, quote  
from datetime import datetime, timedelta, timezone


import certifi
from dotenv import load_dotenv
from flask import Flask, jsonify, request, send_from_directory
from PIL import Image, ImageOps, UnidentifiedImageError
from flask_migrate import Migrate
from flask_socketio import SocketIO, join_room, leave_room, emit
from sqlalchemy import inspect, text
from sqlalchemy.engine import URL, make_url
from sqlalchemy.exc import ArgumentError, SQLAlchemyError, IntegrityError
from flask_jwt_extended import JWTManager, create_access_token, jwt_required, get_jwt_identity, decode_token

from flask_bcrypt import Bcrypt
from models import db, User, Room, Match, PaymentOrder, SepayTransaction
from dataclasses import asdict
import game_engine
from pwdrs_routes import reset_bp 

BASE_DIR = Path(__file__).resolve().parent
load_dotenv(BASE_DIR / ".env")

DEV_ENVIRONMENTS = {"development", "dev", "local", "test", "testing"}
PROD_ENVIRONMENTS = {"production", "prod"}
DEV_FALLBACK_JWT_SECRET = "cotulenh-dev-jwt-secret-key-min-32-chars-replace-in-production"
PLACEHOLDER_JWT_SECRETS = {
    DEV_FALLBACK_JWT_SECRET,
    "doi-thanh-chuoi-ngau-nhien-it-nhat-32-ky-tu",
    "cotulenh-super-secret-key-production-32-chars",
}
PLACEHOLDER_DB_MARKERS = (
    "<RDS_ENDPOINT>",
    "<DB_USER>",
    "<DB_PASSWORD>",
    "<DB_NAME>",
    "rds-cotulenh-endpoint.amazonaws.com",
)
FORBIDDEN_MYSQL_QUERY_KEYS = {
    "read_default_file",
    "read_default_group",
    "client_flag",
}
DEFAULT_RDS_CA_CANDIDATES = (
    BASE_DIR / "certs" / "global-bundle.pem",
    Path("/etc/ssl/certs/aws-rds-global-bundle.pem"),
)


def resolve_app_env(env=os.environ) -> tuple[str, bool]:
    """Xác định môi trường chạy (local/development hay production)."""
    raw_env = (env.get("APP_ENV") or env.get("FLASK_ENV") or "development").strip().lower()
    if raw_env in PROD_ENVIRONMENTS:
        return raw_env, True
    if raw_env in DEV_ENVIRONMENTS:
        return raw_env, False
    raise RuntimeError(
        f"Giá trị APP_ENV='{raw_env}' không hợp lệ. "
        "Chỉ chấp nhận: development, local, test, production."
    )


def _env_int(env, key: str, default: int, min_value: int = 1) -> int:
    raw = (env.get(key) or "").strip()
    if not raw:
        return default
    try:
        value = int(raw)
    except ValueError as exc:
        raise RuntimeError(f"Biến môi trường {key}='{raw}' phải là số nguyên.") from exc
    if value < min_value:
        raise RuntimeError(f"Biến môi trường {key}={value} phải >= {min_value}.")
    return value


def resolve_jwt_secret(env=os.environ, *, is_production: bool = False) -> str:
    """Lấy JWT_SECRET_KEY; bắt buộc khóa thật tối thiểu 32 ký tự khi chạy production."""
    secret = (env.get("JWT_SECRET_KEY") or "").strip()
    if is_production:
        if not secret or secret in PLACEHOLDER_JWT_SECRETS or len(secret) < 32:
            raise RuntimeError(
                "APP_ENV=production bắt buộc phải cấu hình JWT_SECRET_KEY bảo mật "
                "(tối thiểu 32 ký tự và không dùng giá trị mẫu)."
            )
        return secret
    return secret or DEV_FALLBACK_JWT_SECRET


def build_mysql_ssl_context(env=os.environ, *, is_production: bool = False) -> ssl.SSLContext | None:
    """
    Khởi tạo SSLContext cho kết nối MySQL / AWS RDS theo DB_SSL_MODE:
    - DISABLED: Tắt TLS (mặc định cho MySQL local/Docker)
    - REQUIRED: Bật mã hóa TLS nhưng không xác minh CA/hostname
    - VERIFY_CA: Bật TLS và xác minh chứng chỉ CA (DB_SSL_CA)
    - VERIFY_IDENTITY: Bật TLS + xác minh chứng chỉ CA + kiểm tra khớp hostname RDS (mặc định ở production)
    """
    default_mode = "VERIFY_IDENTITY" if is_production else "DISABLED"
    mode = (env.get("DB_SSL_MODE") or default_mode).strip().upper()

    if mode in ("DISABLED", "OFF", "FALSE", "0"):
        return None

    if mode == "REQUIRED":
        ctx = ssl.SSLContext(ssl.PROTOCOL_TLS_CLIENT)
        ctx.minimum_version = ssl.TLSVersion.TLSv1_2
        ctx.check_hostname = False
        ctx.verify_mode = ssl.CERT_NONE
        return ctx

    if mode not in ("VERIFY_CA", "VERIFY_IDENTITY"):
        raise RuntimeError(
            f"DB_SSL_MODE='{mode}' không hợp lệ. "
            "Chỉ hỗ trợ: DISABLED, REQUIRED, VERIFY_CA, VERIFY_IDENTITY."
        )

    raw_ca = (env.get("DB_SSL_CA") or "").strip()
    ca_file: Path | None = None
    if raw_ca:
        candidate = Path(raw_ca)
        if not candidate.is_absolute():
            candidate = candidate if candidate.exists() else (BASE_DIR / candidate)
        if not candidate.is_file():
            raise RuntimeError(
                f"Không tìm thấy file chứng chỉ CA tại DB_SSL_CA='{raw_ca}'. "
                "Tải bundle của AWS RDS tại: https://truststore.pki.rds.amazonaws.com/global/global-bundle.pem"
            )
        ca_file = candidate
    else:
        for candidate in DEFAULT_RDS_CA_CANDIDATES:
            if candidate.is_file():
                ca_file = candidate
                break

    if ca_file is None:
        if is_production:
            raise RuntimeError(
                f"Chế độ DB_SSL_MODE={mode} trong production yêu cầu chứng chỉ CA cho RDS. "
                "Hãy đặt biến môi trường DB_SSL_CA trỏ tới file global-bundle.pem của AWS RDS."
            )
        ca_file = Path(certifi.where())

    ctx = ssl.create_default_context(cafile=str(ca_file))
    if hasattr(ssl, "VERIFY_X509_STRICT"):
        # Tránh lỗi strict X509 trên Python 3.13+ với chứng chỉ trung gian của MySQL/RDS
        ctx.verify_flags &= ~ssl.VERIFY_X509_STRICT
    ctx.minimum_version = ssl.TLSVersion.TLSv1_2
    ctx.verify_mode = ssl.CERT_REQUIRED
    ctx.check_hostname = mode == "VERIFY_IDENTITY"
    return ctx


def _validate_no_conflicting_url_params(parsed_url: URL) -> None:
    """
    Từ chối các tham số TLS/SSL hoặc cấu hình client nguy hiểm trên query string của DATABASE_URL
    (ví dụ ?ssl_disabled=true, ?ssl_verify_cert=0, ?read_default_file=...) để tránh ghi đè DB_SSL_MODE.
    """
    conflicting = []
    for raw_key in parsed_url.query.keys():
        norm_key = raw_key.strip().lower().replace("-", "_")
        if norm_key.startswith(("ssl", "tls")) or norm_key in FORBIDDEN_MYSQL_QUERY_KEYS:
            conflicting.append(raw_key)
    if conflicting:
        raise RuntimeError(
            f"DATABASE_URL chứa tham số cấu hình mâu thuẫn trên query string ({', '.join(conflicting)}). "
            "Vui lòng xóa các tham số này khỏi URL và cấu hình TLS thống nhất qua DB_SSL_MODE / DB_SSL_CA."
        )


def _resolve_parsed_database_url(env, *, is_production: bool) -> URL:
    """
    Xây dựng đối tượng SQLAlchemy URL an toàn:
    1. Nếu có DATABASE_URL: kiểm tra placeholder, parse URL và hỗ trợ bổ sung DB_PASSWORD qua URL.set().
    2. Nếu không có DATABASE_URL nhưng có DB_HOST: tạo bằng URL.create() để tự động mã hóa ký tự đặc biệt trong mật khẩu (@, :, /, ?, #, %).
    3. Nếu cả hai đều trống: cho phép fallback SQLite ở local/dev; báo lỗi ngay ở production.
    """
    raw_url = (env.get("DATABASE_URL") or "").strip()
    db_host = (env.get("DB_HOST") or "").strip()

    if raw_url:
        if any(marker in raw_url for marker in PLACEHOLDER_DB_MARKERS):
            raise RuntimeError(
                "DATABASE_URL đang chứa giá trị mẫu (placeholder). "
                "Vui lòng cấu hình thông tin kết nối thực tế."
            )
        try:
            parsed_url = make_url(raw_url)
        except ArgumentError as exc:
            raise RuntimeError(f"Định dạng DATABASE_URL không hợp lệ: {exc}") from exc

        extra_password = env.get("DB_PASSWORD")
        if parsed_url.password is None and extra_password:
            parsed_url = parsed_url.set(password=extra_password)
        return parsed_url

    if db_host:
        db_user = (env.get("DB_USER") or "").strip()
        db_password = env.get("DB_PASSWORD") or ""
        db_name = (env.get("DB_NAME") or "").strip()
        db_port = _env_int(env, "DB_PORT", 3306)

        for field_name, val in (
            ("DB_HOST", db_host),
            ("DB_USER", db_user),
            ("DB_PASSWORD", db_password),
            ("DB_NAME", db_name),
        ):
            if any(marker in val for marker in PLACEHOLDER_DB_MARKERS):
                raise RuntimeError(f"Biến môi trường {field_name} đang chứa giá trị mẫu (placeholder).")

        if not db_user or not db_name:
            raise RuntimeError("Khi cấu hình qua DB_HOST, bắt buộc phải khai báo đầy đủ DB_USER và DB_NAME.")
        if is_production and not db_password:
            raise RuntimeError("APP_ENV=production bắt buộc phải khai báo DB_PASSWORD khi dùng DB_HOST.")

        return URL.create(
            drivername="mysql+pymysql",
            username=db_user,
            password=db_password,
            host=db_host,
            port=db_port,
            database=db_name,
        )

    if is_production:
        raise RuntimeError(
            "APP_ENV=production bắt buộc phải cấu hình DATABASE_URL hoặc bộ biến "
            "(DB_HOST, DB_USER, DB_PASSWORD, DB_NAME) trỏ tới MySQL/AWS RDS; "
            "không cho phép tự động chạy SQLite."
        )
    return make_url("sqlite:///cotulenh.db")


def build_database_config(env=os.environ) -> tuple[str, dict]:
    """
    Xây dựng (SQLALCHEMY_DATABASE_URI, SQLALCHEMY_ENGINE_OPTIONS):
    - Local/dev: cho phép fallback sang SQLite nếu chưa khai báo DATABASE_URL / DB_HOST.
    - Production: bắt buộc có MySQL/RDS hợp lệ, cấm fallback âm thầm sang SQLite.
    - Chặn tham số TLS mâu thuẫn trên URL và đảm bảo DISABLED tắt hẳn TLS trên PyMySQL.
    """
    _, is_production = resolve_app_env(env)
    parsed_url = _resolve_parsed_database_url(env, is_production=is_production)
    backend = parsed_url.get_backend_name()

    if is_production and backend == "sqlite":
        raise RuntimeError(
            "APP_ENV=production không cho phép sử dụng SQLite. "
            "Hãy trỏ DATABASE_URL hoặc DB_HOST tới MySQL / AWS RDS."
        )

    if backend == "mysql":
        _validate_no_conflicting_url_params(parsed_url)

    database_url = parsed_url.render_as_string(hide_password=False)
    connect_timeout = _env_int(env, "DB_CONNECT_TIMEOUT", 10)

    if backend == "sqlite":
        engine_options: dict = {
            "pool_pre_ping": True,
            "connect_args": {"timeout": connect_timeout},
        }
        return database_url, engine_options

    engine_options = {
        "pool_pre_ping": True,
        "pool_recycle": _env_int(env, "DB_POOL_RECYCLE", 280),
        "pool_size": _env_int(env, "DB_POOL_SIZE", 10),
        "max_overflow": _env_int(env, "DB_MAX_OVERFLOW", 20, min_value=0),
        "pool_timeout": _env_int(env, "DB_POOL_TIMEOUT", 10),
    }

    if backend == "mysql":
        connect_args: dict = {
            "connect_timeout": connect_timeout,
            "read_timeout": _env_int(env, "DB_READ_TIMEOUT", 30),
            "write_timeout": _env_int(env, "DB_WRITE_TIMEOUT", 30),
            "charset": "utf8mb4",
        }
        ssl_ctx = build_mysql_ssl_context(env, is_production=is_production)
        if ssl_ctx is not None:
            connect_args["ssl_disabled"] = False
            connect_args["ssl"] = ssl_ctx
        else:
            # PyMySQL 1.2+ mặc định thử TLS (PREFERRED) nếu không truyền ssl_disabled=True
            connect_args["ssl_disabled"] = True
        engine_options["connect_args"] = connect_args

    return database_url, engine_options


APP_ENV, IS_PRODUCTION = resolve_app_env()

app = Flask(__name__)
app.config["JWT_SECRET_KEY"] = resolve_jwt_secret(is_production=IS_PRODUCTION)
app.config["JWT_ACCESS_TOKEN_EXPIRES"] = timedelta(
    hours=_env_int(os.environ, "JWT_ACCESS_TOKEN_EXPIRES_HOURS", 168)
)
jwt = JWTManager(app)
bcrypt = Bcrypt(app)

database_url, engine_options = build_database_config()
app.config["SQLALCHEMY_DATABASE_URI"] = database_url
app.config["SQLALCHEMY_TRACK_MODIFICATIONS"] = False
app.config["SQLALCHEMY_ENGINE_OPTIONS"] = engine_options

db.init_app(app)
migrate = Migrate(app, db)
app.register_blueprint(reset_bp)


def ensure_user_inventory_columns():
    """Đảm bảo bảng users có đủ các cột tokens, equipped_skin_id, owned_skins."""
    try:
        with app.app_context():
            inspector = inspect(db.engine)
            if "users" not in inspector.get_table_names():
                return
            existing = {col["name"] for col in inspector.get_columns("users")}
            stmts = []
            if "tokens" not in existing:
                stmts.append("ALTER TABLE users ADD COLUMN tokens INTEGER NOT NULL DEFAULT 0")
            if "equipped_skin_id" not in existing:
                stmts.append("ALTER TABLE users ADD COLUMN equipped_skin_id VARCHAR(50) NOT NULL DEFAULT 'classic'")
            if "owned_skins" not in existing:
                if db.engine.url.get_backend_name() == "mysql":
                    stmts.append("ALTER TABLE users ADD COLUMN owned_skins VARCHAR(1000) NOT NULL DEFAULT '[\"classic\"]'")
                else:
                    stmts.append("ALTER TABLE users ADD COLUMN owned_skins TEXT NOT NULL DEFAULT '[\"classic\"]'")
            for sql in stmts:
                db.session.execute(text(sql))
            if stmts:
                db.session.commit()
    except SQLAlchemyError as exc:
        db.session.rollback()
        app.logger.warning("Không thể tự động bổ sung cột inventory cho users: %s", exc)


ensure_user_inventory_columns()


def ensure_match_record_columns():
    """Đảm bảo bảng matches có đủ các cột moves_json và record_expires_at."""
    try:
        with app.app_context():
            inspector = inspect(db.engine)
            if "matches" not in inspector.get_table_names():
                return
            existing = {col["name"] for col in inspector.get_columns("matches")}
            stmts = []
            if "moves_json" not in existing:
                stmts.append("ALTER TABLE matches ADD COLUMN moves_json TEXT NULL")
            if "record_expires_at" not in existing:
                stmts.append("ALTER TABLE matches ADD COLUMN record_expires_at DATETIME NULL")
            for sql in stmts:
                db.session.execute(text(sql))
            if stmts:
                db.session.commit()
    except SQLAlchemyError as exc:
        db.session.rollback()
        app.logger.warning("Không thể tự động bổ sung cột biên bản cho matches: %s", exc)


ensure_match_record_columns()


def ensure_match_record_columns():
    """Đảm bảo bảng matches có đủ các cột moves_json và record_expires_at."""
    try:
        with app.app_context():
            inspector = inspect(db.engine)
            if "matches" not in inspector.get_table_names():
                return
            existing = {col["name"] for col in inspector.get_columns("matches")}
            stmts = []
            if "moves_json" not in existing:
                stmts.append("ALTER TABLE matches ADD COLUMN moves_json TEXT NULL")
            if "record_expires_at" not in existing:
                stmts.append("ALTER TABLE matches ADD COLUMN record_expires_at DATETIME NULL")
            for sql in stmts:
                db.session.execute(text(sql))
            if stmts:
                db.session.commit()
    except SQLAlchemyError as exc:
        db.session.rollback()
        app.logger.warning("Không thể tự động bổ sung cột biên bản cho matches: %s", exc)


ensure_match_record_columns()
# Giữ đúng thứ tự xử lý các sự kiện join_room / player_ready / leave_room của từng client
socketio = SocketIO(app, async_mode="threading", async_handlers=False)


@app.get("/health")  # Trạng thái server
def health():
    return jsonify({"status": "ok", "env": APP_ENV})


@app.get("/db-health")  # Trạng thái database trên server
def db_health():
    try:
        db.session.execute(text("SELECT 1"))
        return jsonify({
            "status": "ok",
            "database": "connected",
            "backend": db.engine.url.get_backend_name(),
        }), 200
    except (SQLAlchemyError, OSError) as exc:
        db.session.rollback()
        app.logger.error("Database health check failed: %s", exc)
        return jsonify({
            "status": "error",
            "database": "disconnected",
            "error": "Không thể kết nối tới cơ sở dữ liệu",
        }), 503

def generate_room_code():
    alphabet = string.ascii_uppercase + string.digits

    while True:
        code = "".join(secrets.choice(alphabet) for _ in range(6))
        if not Room.query.filter_by(room_code=code).first():
            return code


@app.post("/api/rooms")
@jwt_required()
def create_room():
    user_id = int(get_jwt_identity())

    user = db.session.get(User, user_id)
    if user is None:
        return jsonify({"error": "User not found"}), 404
    if is_banned(user):
        return jsonify({
            "error": "Tài khoản đang bị cấm chơi do bỏ ván nhiều lần",
            "banned_until": user.banned_until.isoformat(),
        }), 403

    room = Room(
        room_code=generate_room_code(),
        host_user_id=user_id,
        status="waiting",
    )
    db.session.add(room)
    db.session.commit()

    return jsonify({
        "message": "Room created",
        "room": {
            "id": room.id,
            "room_code": room.room_code,
            "host_user_id": room.host_user_id,
            "host_username": user.username,
            "bet_amount": 0,
            "status": room.status,
        },
    }), 201


@app.get("/api/rooms")
@jwt_required()
def list_rooms():
    rooms = Room.query.filter_by(status="waiting").order_by(
        Room.created_at.desc()
    ).all()

    result = []
    for room in rooms:
        host = db.session.get(User, room.host_user_id)
        result.append({
            "id": room.id,
            "room_code": room.room_code,
            "host_user_id": room.host_user_id,
            "host_username": host.username if host else "Chủ phòng",
            "guest_user_id": active_rooms.get(room.room_code, {}).get("blue"),
            "bet_amount": 0,
            "host_reputation": host.reputation if host else MAX_REPUTATION,
            "status": room.status,
            "created_at": room.created_at.isoformat(),
        })

    return jsonify({"rooms": result}), 200




@app.post("/api/auth/register")
def register(): #API đăng ký tài khoản
    data = request.get_json(silent=True)

    if not isinstance(data, dict):
        return jsonify({"error": "Request body must be JSON"}), 400

    username = data.get("username") #Tên đăng ký
    email = data.get("email") #Email đăng ký
    password = data.get("password") #Mật khẩu

    if not all(isinstance(value, str) for value in (username, email, password)):
        return jsonify({"error": "username, email, and password are required"}), 400

    username = username.strip()
    email = email.strip().lower()

    if not username or not email or len(password) < 8:
        return jsonify({"error": "Check username, email, and password (minimum 8 characters)"}), 400

    existing_user = User.query.filter(
        (User.username == username) | (User.email == email)
    ).first()

    if existing_user:
        return jsonify({"error": "Username or email is already registered"}), 409

    password_hash = bcrypt.generate_password_hash(password).decode("utf-8") #Mã hóa mật khẩu

    user = User( #Thông tin tài khoản
        username=username,
        email=email,
        password_hash=password_hash,
    )
    db.session.add(user)
    db.session.commit()

    return jsonify({ #Trả về trạng thái tạo tài khoản (thành công/thất bại...)
        "message": "Account created",
        "user": {
            "id": user.id,
            "username": user.username,
            "email": user.email,
        },
    }), 201

@app.post("/api/auth/login")
def login(): #API đăng nhập
    data = request.get_json(silent=True)

    if not isinstance(data, dict):
        return jsonify({"error": "Request body must be JSON"}), 400

    identifier = data.get("identifier")
    password = data.get("password")

    if not isinstance(identifier, str) or not isinstance(password, str):
        return jsonify({"error": "identifier and password are required"}), 400

    identifier = identifier.strip()

    user = User.query.filter(
        (User.username == identifier) |
        (User.email == identifier.lower())
    ).first()

    if user is None or not bcrypt.check_password_hash(user.password_hash, password):
        return jsonify({"error": "Invalid username/email or password"}), 401

    access_token = create_access_token(identity=str(user.id)) #Tạo token cho mỗi account mới
    return jsonify({
        "access_token": access_token,
        "user": serialize_user_profile(user),
    }), 200

def get_user_owned_skins(user) -> list[str]:
    try:
        raw = json.loads(user.owned_skins or '["classic"]')
        if isinstance(raw, list):
            skins = [str(x) for x in raw if x]
            if "classic" not in skins:
                skins.insert(0, "classic")
            return list(dict.fromkeys(skins))
    except (ValueError, TypeError):
        pass
    return ["classic"]


def set_user_owned_skins(user, skins: list[str]):
    normalized = list(dict.fromkeys(["classic"] + [str(s) for s in skins if s]))
    user.owned_skins = json.dumps(normalized)


def serialize_user_profile(user, include_reputation: bool = False) -> dict:
    owned = get_user_owned_skins(user)
    equipped = user.equipped_skin_id if user.equipped_skin_id in owned else "classic"
    data = {
        "id": user.id,
        "username": user.username,
        "email": user.email,
        "coins": user.coins or 0,
        "tokens": user.tokens or 0,
        "equipped_skin_id": equipped,
        "owned_skins": owned,
        "elo_rating": user.elo_rating or 1200,
        "wins": user.wins or 0,
        "losses": user.losses or 0,
        "draws": user.draws or 0,
        "avatar_id": user.avatar_id or "default",
        "avatar_url": avatar_url(user),
    }
    if include_reputation:
        data["reputation"] = user.reputation
        data["banned_until"] = user.banned_until.isoformat() if user.banned_until else None
    return data

# =============================================================================
# AVATAR: chọn từ bộ có sẵn hoặc upload ảnh
# =============================================================================
AVATAR_PRESETS = {
    "default", "pfp1", "pfp2", "pfp3", "pfp4", "pfp5",
    "commander", "infantry", "militia", "engineer", "tank",
    "artillery", "anti_air", "missile", "air_force", "navy", "headquarter",
}
AVATAR_DIR = Path(os.getenv("AVATAR_DIR", str(BASE_DIR / "uploads" / "avatars"))).resolve()
AVATAR_MAX_BYTES = 2 * 1024 * 1024
AVATAR_SIZE = 256


def avatar_url(user):
    if not user.avatar_file:
        return None
    return f"/api/avatars/{user.avatar_file}"


def remove_avatar_file(user):
    if user.avatar_file:
        try:
            (AVATAR_DIR / user.avatar_file).unlink(missing_ok=True)
        except OSError as exc:
            app.logger.warning("Không xóa được avatar cũ %s: %s", user.avatar_file, exc)
        user.avatar_file = None


@app.post("/api/profile/avatar")
@jwt_required()
def choose_preset_avatar():
    user = db.session.get(User, int(get_jwt_identity()))
    if user is None:
        return jsonify({"error": "Không tìm thấy người dùng"}), 404

    data = request.get_json(silent=True) or {}
    avatar_id = str(data.get("avatar_id") or "").strip()
    if avatar_id not in AVATAR_PRESETS:
        return jsonify({"error": "Avatar không tồn tại"}), 400

    remove_avatar_file(user)
    user.avatar_id = avatar_id
    db.session.commit()
    return jsonify({"user": serialize_user_profile(user, include_reputation=True)}), 200


@app.post("/api/profile/avatar/upload")
@jwt_required()
def upload_avatar():
    user = db.session.get(User, int(get_jwt_identity()))
    if user is None:
        return jsonify({"error": "Không tìm thấy người dùng"}), 404

    if request.content_length and request.content_length > AVATAR_MAX_BYTES + 4096:
        return jsonify({"error": "Ảnh tối đa 2 MB"}), 413
    file = request.files.get("file")
    if file is None:
        return jsonify({"error": "Thiếu file ảnh (field 'file')"}), 400
    raw = file.read(AVATAR_MAX_BYTES + 1)
    if len(raw) > AVATAR_MAX_BYTES:
        return jsonify({"error": "Ảnh tối đa 2 MB"}), 413

    try:
        img = Image.open(BytesIO(raw))
        if img.format not in ("PNG", "JPEG", "WEBP"):
            return jsonify({"error": "Chỉ nhận ảnh PNG, JPG hoặc WEBP"}), 400
        if img.width * img.height > 40_000_000:
            return jsonify({"error": "Ảnh quá lớn"}), 400
        img = ImageOps.exif_transpose(img).convert("RGB")
        side = min(img.width, img.height)
        left = (img.width - side) // 2
        top = (img.height - side) // 2
        img = img.crop((left, top, left + side, top + side)).resize(
            (AVATAR_SIZE, AVATAR_SIZE), Image.Resampling.LANCZOS
        )
    except (UnidentifiedImageError, OSError, Image.DecompressionBombError):
        return jsonify({"error": "File không phải ảnh hợp lệ"}), 400

    AVATAR_DIR.mkdir(parents=True, exist_ok=True)
    filename = f"{user.id}_{secrets.token_hex(8)}.png"
    img.save(AVATAR_DIR / filename, format="PNG")

    remove_avatar_file(user)
    user.avatar_file = filename
    db.session.commit()
    return jsonify({"user": serialize_user_profile(user, include_reputation=True)}), 200


@app.get("/api/avatars/<path:filename>")
def get_avatar(filename):
    if "/" in filename or "\\" in filename or not filename.endswith(".png"):
        return jsonify({"error": "Không tìm thấy ảnh"}), 404
    return send_from_directory(AVATAR_DIR, filename, max_age=3600)


@app.get("/api/auth/me")
@jwt_required()
def get_current_user():
    user_id = int(get_jwt_identity())
    user = db.session.get(User, user_id)

    if user is None:
        return jsonify({"error": "User not found"}), 404

    return jsonify({
        "user": serialize_user_profile(user, include_reputation=True)
    }), 200


# =============================================================================
# PAYMENT & SHOP (COINS, TOKENS, SKIN INVENTORY PER ACCOUNT)
# =============================================================================

SKIN_CATALOG = {
    "classic": {"rarity": "Common", "token_cost": 0},
    "camo_tactical": {"rarity": "Rare", "token_cost": 150},
    "ironclad_gold": {"rarity": "Epic", "token_cost": 300},
    "obsidian_neon": {"rarity": "Legendary", "token_cost": 500},
}

LOOTBOX_CATALOG = {
    "supply_crate": {
        "price": 2000,
        "skin_chance": 20,
        "weights": [("Rare", 14), ("Epic", 5), ("Legendary", 1)],
        "min_tokens": 10,
        "max_tokens": 45,
    },
    "tactical_crate": {
        "price": 5000,
        "skin_chance": 45,
        "weights": [("Rare", 22), ("Epic", 17), ("Legendary", 6)],
        "min_tokens": 40,
        "max_tokens": 110,
    },
    "commander_vault": {
        "price": 12000,
        "skin_chance": 80,
        "weights": [("Rare", 20), ("Epic", 38), ("Legendary", 22)],
        "min_tokens": 120,
        "max_tokens": 260,
    },
}

DUPLICATE_SKIN_TOKENS = {"Rare": 40, "Epic": 90, "Legendary": 180}


@app.post("/api/payment/deposit")
@jwt_required()
def deposit_coins():
    user_id = int(get_jwt_identity())
    user = db.session.get(User, user_id)
    if user is None:
        return jsonify({"error": "Không tìm thấy người dùng"}), 404

    data = request.get_json(silent=True) or {}
    try:
        amount = int(data.get("amount", 0))
    except (TypeError, ValueError):
        return jsonify({"error": "Số Xu nạp không hợp lệ"}), 400

    if amount <= 0 or amount > 10_000_000:
        return jsonify({"error": "Số Xu nạp phải từ 1 đến 10,000,000"}), 400

    user.coins = (user.coins or 0) + amount
    db.session.commit()
    return jsonify({"success": True, "coins": user.coins}), 200


# =============================================================================
# NẠP XU QUA SEPAY
# =============================================================================

SEPAY_BANK = os.getenv("SEPAY_BANK", "")         
SEPAY_ACCOUNT = os.getenv("SEPAY_ACCOUNT", "")
PAYMENT_EXPIRE_MINUTES = 15                     

PAYMENT_PACKAGES = {                            
    "pkg_20k": {"amount": 20_000, "coins": 20_000},
    "pkg_50k": {"amount": 50_000, "coins": 50_000},
    "pkg_100k": {"amount": 100_000, "coins": 110_000},  
    "pkg_200k": {"amount": 200_000, "coins": 230_000},
    "pkg_500k": {"amount": 500_000, "coins": 600_000},
}

PAYMENT_CODE_CHARS = string.ascii_uppercase + string.digits   


def generate_payment_code():
    while True:                                  
        code = "CTL" + "".join(secrets.choice(PAYMENT_CODE_CHARS) for _ in range(8))   
        if PaymentOrder.query.filter_by(code=code).first() is None:
            return code

@app.post("/api/payment/create")
@jwt_required()
def create_payment():
    if not SEPAY_BANK or not SEPAY_ACCOUNT:
        return jsonify({"error": "Server chưa cấu hình tài khoản nhận tiền"}), 503

    user_id = int(get_jwt_identity())
    data = request.get_json(silent=True) or {}
    package = PAYMENT_PACKAGES.get(data.get("package_id"))
    if package is None:
        return jsonify({"error": "Gói nạp không hợp lệ"}), 400

    code = generate_payment_code()
    order = PaymentOrder(
        code=code,
        user_id=user_id,
        amount=package["amount"],
        coins=package["coins"],
        expires_at=utc_now() + timedelta(minutes=PAYMENT_EXPIRE_MINUTES),
    )
    db.session.add(order)
    db.session.commit()

    transfer_content = f"SEVQR {code}"
    qr_url = "https://qr.sepay.vn/img?" + urlencode({
        "acc": SEPAY_ACCOUNT,
        "bank": SEPAY_BANK,
        "amount": order.amount,
        "des": transfer_content,
    }, quote_via=quote)

    return jsonify({
        "code": code,
        "amount": order.amount,
        "coins": order.coins,
        "bank": SEPAY_BANK,
        "account": SEPAY_ACCOUNT,
        "content": transfer_content,
        "qr_url": qr_url,
        "expires_at": order.expires_at.isoformat() + "Z",
    }), 201

SEPAY_WEBHOOK_KEY = os.getenv("SEPAY_WEBHOOK_KEY", "")
def notify_payment_success(user_id, payload):
    for sid, uid in list(connected_users.items()):
        if uid == user_id:
            socketio.emit("payment_success", payload, to=sid)

@app.post("/api/payment/sepay-webhook")
def sepay_webhook():
    auth_header = request.headers.get("Authorization", "")
    if not SEPAY_WEBHOOK_KEY or not secrets.compare_digest(auth_header, f"Apikey {SEPAY_WEBHOOK_KEY}"):
        return jsonify({"success": False, "error": "Unauthorized"}), 401

    data = request.get_json(silent=True) or {}
    if data.get("transferType") != "in":
        return jsonify({"success": True}), 200

    try:
        sepay_id = int(data["id"])
        amount = int(data["transferAmount"])
    except (KeyError, TypeError, ValueError):
        return jsonify({"success": False, "error": "Payload không hợp lệ"}), 400

    code = (data.get("code") or "").strip().upper() or None

    db.session.add(SepayTransaction(
        sepay_id=sepay_id,
        order_code=code,
        amount=amount,
        content=(data.get("content") or "")[:255],
        reference_code=(data.get("referenceCode") or "")[:50],
    ))
    try:
        db.session.flush()
    except IntegrityError:
        db.session.rollback()
        return jsonify({"success": True}), 200

    order = None
    if code:
        order = PaymentOrder.query.filter_by(code=code).with_for_update().first()

    paid = (
        order is not None
        and order.status == "pending"
        and order.expires_at >= utc_now()
        and amount >= order.amount
    )
    if paid:
        order.status = "paid"
        order.paid_at = utc_now()
        User.query.filter_by(id=order.user_id).update({User.coins: User.coins + order.coins})
    else:
        app.logger.warning("SePay giao dịch %s không cộng Xu (code=%s, amount=%s)", sepay_id, code, amount)

    db.session.commit()

    if paid:
        user = db.session.get(User, order.user_id)
        notify_payment_success(order.user_id, {
            "code": order.code,
            "coins_added": order.coins,
            "coins": user.coins,
        })

    return jsonify({"success": True}), 200                                     

@app.post("/api/shop/open-lootbox")
@jwt_required()
def open_lootbox():
    user_id = int(get_jwt_identity())
    user = db.session.get(User, user_id)
    if user is None:
        return jsonify({"error": "Không tìm thấy người dùng"}), 404

    data = request.get_json(silent=True) or {}
    box_id = str(data.get("box_id") or "").strip()
    box = LOOTBOX_CATALOG.get(box_id)
    if box is None:
        return jsonify({"error": "Loại hòm không tồn tại"}), 400

    current_coins = user.coins or 0
    if current_coins < box["price"]:
        return jsonify({"error": f"Không đủ Xu! Cần {box['price']:,} Xu."}), 400

    user.coins = current_coins - box["price"]
    owned = get_user_owned_skins(user)

    roll = secrets.randbelow(100)
    if roll < box["skin_chance"]:
        total_w = sum(w for _, w in box["weights"])
        r = secrets.randbelow(total_w)
        acc = 0
        chosen_rarity = "Rare"
        for rarity, w in box["weights"]:
            acc += w
            if r < acc:
                chosen_rarity = rarity
                break

        pool = [sid for sid, meta in SKIN_CATALOG.items() if meta["rarity"] == chosen_rarity]
        if not pool:
            pool = [sid for sid in SKIN_CATALOG if sid != "classic"]
        picked_id = pool[secrets.randbelow(len(pool))]

        if picked_id in owned:
            bonus = DUPLICATE_SKIN_TOKENS.get(chosen_rarity, 40)
            user.tokens = (user.tokens or 0) + bonus
            reward = {
                "is_skin": True,
                "skin_id": picked_id,
                "is_duplicate": True,
                "tokens_granted": bonus,
            }
        else:
            owned.append(picked_id)
            set_user_owned_skins(user, owned)
            reward = {
                "is_skin": True,
                "skin_id": picked_id,
                "is_duplicate": False,
                "tokens_granted": 0,
            }
    else:
        span = box["max_tokens"] - box["min_tokens"] + 1
        granted = box["min_tokens"] + secrets.randbelow(span)
        user.tokens = (user.tokens or 0) + granted
        reward = {
            "is_skin": False,
            "skin_id": None,
            "is_duplicate": False,
            "tokens_granted": granted,
        }

    db.session.commit()
    return jsonify({
        "coins": user.coins,
        "tokens": user.tokens or 0,
        "owned_skins": get_user_owned_skins(user),
        "equipped_skin_id": user.equipped_skin_id or "classic",
        "reward": reward,
    }), 200


@app.post("/api/shop/equip-skin")
@jwt_required()
def equip_skin():
    user_id = int(get_jwt_identity())
    user = db.session.get(User, user_id)
    if user is None:
        return jsonify({"error": "Không tìm thấy người dùng"}), 404

    data = request.get_json(silent=True) or {}
    skin_id = str(data.get("skin_id") or "").strip()
    owned = get_user_owned_skins(user)
    if skin_id not in owned:
        return jsonify({"error": "Bạn chưa sở hữu skin này"}), 400

    user.equipped_skin_id = skin_id
    db.session.commit()
    return jsonify({
        "equipped_skin_id": user.equipped_skin_id,
        "owned_skins": owned,
    }), 200


@app.post("/api/shop/buy-skin")
@jwt_required()
def buy_skin_with_tokens():
    user_id = int(get_jwt_identity())
    user = db.session.get(User, user_id)
    if user is None:
        return jsonify({"error": "Không tìm thấy người dùng"}), 404

    data = request.get_json(silent=True) or {}
    skin_id = str(data.get("skin_id") or "").strip()
    skin_meta = SKIN_CATALOG.get(skin_id)
    if skin_meta is None:
        return jsonify({"error": "Skin không tồn tại"}), 400

    owned = get_user_owned_skins(user)
    if skin_id in owned:
        return jsonify({"error": "Bạn đã sở hữu skin này"}), 400

    cost = skin_meta["token_cost"]
    current_tokens = user.tokens or 0
    if current_tokens < cost:
        return jsonify({"error": f"Không đủ Token! Cần {cost} Token."}), 400

    user.tokens = current_tokens - cost
    owned.append(skin_id)
    set_user_owned_skins(user, owned)
    user.equipped_skin_id = skin_id
    db.session.commit()

    return jsonify({
        "tokens": user.tokens,
        "owned_skins": get_user_owned_skins(user),
        "equipped_skin_id": user.equipped_skin_id,
    }), 200


# =============================================================================
# LEADERBOARD & REALTIME MATCH ENGINE
# =============================================================================

def calculate_elo(red_elo, blue_elo, result, k=32):
    """
    Thuật toán ELO chuẩn quốc tế:
    - result: 'red_win', 'blue_win', 'draw'
    - k: hệ số biến động (mặc định 32)
    """
    expected_red = 1.0 / (1.0 + 10.0 ** ((blue_elo - red_elo) / 400.0))
    expected_blue = 1.0 - expected_red

    if result == "red_win":
        actual_red, actual_blue = 1.0, 0.0
    elif result == "blue_win":
        actual_red, actual_blue = 0.0, 1.0
    else:  # draw
        actual_red, actual_blue = 0.5, 0.5

    delta_red = round(k * (actual_red - expected_red))
    delta_blue = round(k * (actual_blue - expected_blue))
    return delta_red, delta_blue


def get_top_leaderboard(limit=50):
    """Lấy danh sách Top người chơi có ELO cao nhất"""
    users = User.query.order_by(User.elo_rating.desc(), User.wins.desc()).limit(limit).all()
    result = []
    for rank, u in enumerate(users, start=1):
        decided = (u.wins or 0) + (u.losses or 0)
        win_rate = round((u.wins / decided * 100), 1) if decided > 0 else 0.0
        result.append({
            "rank": rank,
            "id": u.id,
            "username": u.username,
            "elo_rating": u.elo_rating or 1200,
            "wins": u.wins or 0,
            "losses": u.losses or 0,
            "draws": u.draws or 0,
            "win_rate": win_rate,
            "coins": u.coins or 0,
        })
    return result


@app.get("/api/leaderboard")
def get_leaderboard():
    """API lấy danh sách bảng xếp hạng ELO"""
    top = get_top_leaderboard(50)
    return jsonify(top), 200


@app.post("/api/matches/finish")
@jwt_required()
def finish_match():
    """
    API ghi nhận kết thúc ván đấu:
    - Tính toán ELO mới cho 2 bên
    - Cập nhật số trận thắng/thua/hòa và số dư xu
    - Lưu vào bảng matches
    - Phát sóng WebSocket 'leaderboard_updated' cho toàn bộ client kết nối
    """
    current_user_id = int(get_jwt_identity())
    user = db.session.get(User, current_user_id)
    if not user:
        return jsonify({"error": "User not found"}), 404

    data = request.get_json(silent=True) or {}
    room_code = data.get("room_code", "PVP")
    result = data.get("result", "red_win")  # 'red_win', 'blue_win', 'draw'
    bet_amount = max(0, int(data.get("bet_amount", 0)))
    opponent_id = data.get("opponent_id")

    # Chỉ ghi nhận trận đấu giữa 2 người chơi thật
    if not isinstance(opponent_id, int) or isinstance(opponent_id, bool) or opponent_id == current_user_id:
        return jsonify({"error": "Chỉ ghi nhận kết quả các trận đấu giữa 2 người chơi"}), 400

    opponent = db.session.get(User, opponent_id)
    if not opponent:
        return jsonify({"error": "Chỉ ghi nhận kết quả các trận đấu giữa 2 người chơi"}), 400

    red_elo = user.elo_rating or 1200
    blue_elo = opponent.elo_rating or 1200

    delta_red, delta_blue = calculate_elo(red_elo, blue_elo, result)

    # Đảm bảo ELO tối thiểu không âm
    user.elo_rating = max(100, red_elo + delta_red)
    opponent.elo_rating = max(100, blue_elo + delta_blue)

    if result == "red_win":
        user.wins = (user.wins or 0) + 1
        user.coins = (user.coins or 0) + bet_amount
        opponent.losses = (opponent.losses or 0) + 1
        opponent.coins = max(0, (opponent.coins or 0) - bet_amount)
        winner_id = user.id
    elif result == "blue_win":
        user.losses = (user.losses or 0) + 1
        user.coins = max(0, (user.coins or 0) - bet_amount)
        opponent.wins = (opponent.wins or 0) + 1
        opponent.coins = (opponent.coins or 0) + bet_amount
        winner_id = opponent.id
    else:
        user.draws = (user.draws or 0) + 1
        opponent.draws = (opponent.draws or 0) + 1
        winner_id = None

    moves_payload = data.get("moves")
    moves_json_str = json.dumps(moves_payload, ensure_ascii=False) if isinstance(moves_payload, list) else json.dumps([])
    expires_at = utc_now() + timedelta(days=MATCH_RECORD_RETENTION_DAYS)

    match = Match(
        room_code=room_code,
        red_player_id=user.id,
        blue_player_id=opponent.id,
        winner_id=winner_id,
        result=result,
        red_elo_change=delta_red,
        blue_elo_change=delta_blue,
        coin_bet=bet_amount,
        moves_json=moves_json_str,
        record_expires_at=expires_at,
    )
    db.session.add(match)
    db.session.commit()

    # Phát sóng Real-time cập nhật Bảng Xếp Hạng tới TẤT CẢ client
    updated_leaderboard = get_top_leaderboard(50)
    socketio.emit("leaderboard_updated", {
        "leaderboard": updated_leaderboard,
        "affected_user_id": user.id,
        "elo_change": delta_red,
    })

    return jsonify({
        "success": True,
        "message": "Trận đấu đã được ghi nhận thành công!",
        "new_elo": user.elo_rating,
        "elo_change": delta_red,
        "new_coins": user.coins,
        "user": {
            "id": user.id,
            "username": user.username,
            "elo_rating": user.elo_rating,
            "wins": user.wins,
            "losses": user.losses,
            "draws": user.draws,
            "coins": user.coins,
        }
    }), 200


@app.get("/api/matches/history")
@jwt_required()
def get_match_history():
    """Lấy danh sách các trận đấu gần nhất của người dùng"""
    user_id = int(get_jwt_identity())
    me = db.session.get(User, user_id)
    if not me:
        return jsonify({"error": "User not found"}), 404

    matches = (
        Match.query.filter(
            ((Match.red_player_id == user_id) | (Match.blue_player_id == user_id))
            & (Match.red_player_id != Match.blue_player_id)
        )
        .order_by(Match.created_at.desc(), Match.id.desc())
        .limit(200)
        .all()
    )

    elite_users = (
        User.query.filter(User.elo_rating >= 1451)
        .order_by(User.elo_rating.desc(), User.id.asc())
        .limit(10)
        .all()
    )
    elite_rank_map = {u.id: idx for idx, u in enumerate(elite_users, start=1)}

    my_elo = me.elo_rating or 1200
    my_avatar_id = me.avatar_id or "default"
    my_avatar_url = avatar_url(me)
    my_elite_rank = elite_rank_map.get(me.id)

    now_utc = datetime.now(timezone.utc)
    purged_any = False
    history = []
    for m in matches:
        is_red = (m.red_player_id == user_id)
        opponent_id = m.blue_player_id if is_red else m.red_player_id
        opponent = db.session.get(User, opponent_id)
        if opponent is None:
            continue

        expires_utc = compute_match_record_expiry(m.created_at, m.record_expires_at)
        expired = now_utc >= expires_utc
        if expired and m.moves_json is not None:
            m.moves_json = None
            purged_any = True

        if m.result == "draw":
            outcome = "Hòa"
        elif (m.result == "red_win" and is_red) or (m.result == "blue_win" and not is_red):
            outcome = "Thắng"
        else:
            outcome = "Thua"

        elo_delta = m.red_elo_change if is_red else m.blue_elo_change
        coin_delta = m.coin_bet if outcome == "Thắng" else (-m.coin_bet if outcome == "Thua" else 0)
        played_at_dt = m.created_at
        if played_at_dt.tzinfo is None:
            played_at_dt = played_at_dt.replace(tzinfo=timezone.utc)

        history.append({
            "id": m.id,
            "room_code": m.room_code or "",
            "opponent_name": opponent.username,
            "side": "red" if is_red else "blue",
            "result": outcome,
            "elo_change": elo_delta,
            "coin_change": coin_delta,
            "played_at": played_at_dt.isoformat(),
            "record_expired": expired,
            "record_expires_at": expires_utc.isoformat(),
            "opponent_id": opponent.id,
            "opponent_elo": opponent.elo_rating or 1200,
            "opponent_avatar_id": opponent.avatar_id or "default",
            "opponent_avatar_url": avatar_url(opponent),
            "opponent_elite_rank": elite_rank_map.get(opponent.id),
            "my_username": me.username,
            "my_elo": my_elo,
            "my_avatar_id": my_avatar_id,
            "my_avatar_url": my_avatar_url,
            "my_elite_rank": my_elite_rank,
        })

    if purged_any:
        db.session.commit()

    return jsonify(history), 200


@app.get("/api/matches/<int:match_id>/record")
@jwt_required()
def get_match_record(match_id: int):
    """Tải biên bản nước đi chi tiết của một trận đấu (tự hết hạn sau 14 ngày)."""
    user_id = int(get_jwt_identity())
    match = db.session.get(Match, match_id)
    if not match or match.red_player_id == match.blue_player_id:
        return jsonify({"error": "Không tìm thấy trận đấu"}), 404

    if user_id not in (match.red_player_id, match.blue_player_id):
        return jsonify({"error": "Bạn không có quyền xem biên bản trận đấu này"}), 403

    if is_match_record_expired(match):
        if match.moves_json is not None:
            match.moves_json = None
            db.session.commit()
        return jsonify({"error": "Biên bản đã hết hạn", "expired": True}), 410

    is_red = (match.red_player_id == user_id)
    me = db.session.get(User, user_id)
    opponent_id = match.blue_player_id if is_red else match.red_player_id
    opponent = db.session.get(User, opponent_id)

    if match.result == "draw":
        outcome = "Hòa"
    elif (match.result == "red_win" and is_red) or (match.result == "blue_win" and not is_red):
        outcome = "Thắng"
    else:
        outcome = "Thua"

    elo_delta = match.red_elo_change if is_red else match.blue_elo_change
    coin_delta = match.coin_bet if outcome == "Thắng" else (-match.coin_bet if outcome == "Thua" else 0)
    played_at_dt = match.created_at
    if played_at_dt.tzinfo is None:
        played_at_dt = played_at_dt.replace(tzinfo=timezone.utc)
    expires_utc = compute_match_record_expiry(match.created_at, match.record_expires_at)

    try:
        moves = json.loads(match.moves_json) if match.moves_json else []
        if not isinstance(moves, list):
            moves = []
    except (TypeError, ValueError):
        moves = []

    return jsonify({
        "id": match.id,
        "room_code": match.room_code or "",
        "played_at": played_at_dt.isoformat(),
        "record_expires_at": expires_utc.isoformat(),
        "result": outcome,
        "side": "red" if is_red else "blue",
        "my_username": me.username if me else "",
        "opponent_name": opponent.username if opponent else "",
        "elo_change": elo_delta,
        "coin_change": coin_delta,
        "moves": moves,
    }), 200


# =============================================================================
# SOCKET.IO REALTIME EVENTS
# =============================================================================

connected_users = {}

@socketio.on("connect")
def handle_connect(auth=None):
    token = auth.get("token") if isinstance(auth, dict) else None

    if not token:
        app.logger.info("Socket.IO guest connected: %s", request.sid)
        return

    try:
        decoded = decode_token(token)
    except Exception:
        app.logger.info("Socket.IO invalid token: %s", request.sid)
        return False

    connected_users[request.sid] = int(decoded["sub"])
    app.logger.info("Socket.IO user %s connected: %s", decoded["sub"], request.sid)


@socketio.on("disconnect")
def handle_disconnect(reason=None):
    user_id = connected_users.pop(request.sid, None)
    with rooms_lock:
        quick_match_queue[:] = [q for q in quick_match_queue if q["sid"] != request.sid]
    cancel_pending_join(request.sid)
    if not hold_seat(request.sid, user_id):
        remove_from_room(request.sid, user_id)
    app.logger.info("Socket.IO disconnected: %s (user %s)", request.sid, user_id)


active_rooms = {}  

MAX_REPUTATION = 10
ABANDON_PENALTIES = (2, 3, 4)
BAN_DAYS = 7
REPUTATION_AFTER_BAN = 6
MATCH_RECORD_RETENTION_DAYS = int(os.getenv("MATCH_RECORD_RETENTION_DAYS", "14"))
MATCH_RECORD_PURGE_INTERVAL_SECONDS = int(os.getenv("MATCH_RECORD_PURGE_INTERVAL_SECONDS", "3600"))

PIECE_DISPLAY_NAMES = {
    game_engine.COMMANDER: "Tư Lệnh",
    game_engine.INFANTRY: "Bộ Binh",
    game_engine.TANK: "Xe Tăng",
    game_engine.MILITIA: "Dân Quân",
    game_engine.ENGINEER: "Công Binh",
    game_engine.ARTILLERY: "Pháo Binh",
    game_engine.ANTI_AIR: "Phòng Không",
    game_engine.ROCKET: "Tên Lửa",
    game_engine.AIR_FORCE: "Không Quân",
    game_engine.WARSHIP: "Hải Quân",
    game_engine.HEADQUARTER: "Sở Chỉ Huy",
}


def compute_match_record_expiry(created_at, record_expires_at=None):
    if record_expires_at is not None:
        dt = record_expires_at
    else:
        dt = created_at + timedelta(days=MATCH_RECORD_RETENTION_DAYS)
    if dt.tzinfo is None:
        dt = dt.replace(tzinfo=timezone.utc)
    return dt


def is_match_record_expired(match, now_utc=None) -> bool:
    if now_utc is None:
        now_utc = datetime.now(timezone.utc)
    return now_utc >= compute_match_record_expiry(match.created_at, match.record_expires_at)


def purge_expired_match_records(now_utc=None) -> int:
    """Xóa dữ liệu biên bản (moves_json) của các trận đã quá hạn 14 ngày."""
    if now_utc is None:
        now_utc = datetime.now(timezone.utc)
    now_naive = now_utc.replace(tzinfo=None) if now_utc.tzinfo else now_utc
    cutoff_naive = now_naive - timedelta(days=MATCH_RECORD_RETENTION_DAYS)
    try:
        expired_matches = Match.query.filter(
            Match.moves_json.isnot(None),
            (
                (Match.record_expires_at.isnot(None) & (Match.record_expires_at <= now_naive))
                | (Match.record_expires_at.is_(None) & (Match.created_at <= cutoff_naive))
            ),
        ).all()
        if not expired_matches:
            return 0
        for m in expired_matches:
            m.moves_json = None
        db.session.commit()
        return len(expired_matches)
    except SQLAlchemyError as exc:
        db.session.rollback()
        app.logger.warning("Không thể dọn biên bản hết hạn: %s", exc)
        return 0


def match_record_cleanup_loop():
    while True:
        socketio.sleep(max(60, MATCH_RECORD_PURGE_INTERVAL_SECONDS))
        with app.app_context():
            purged = purge_expired_match_records()
            if purged > 0:
                app.logger.info("Đã tự động xóa %d biên bản trận đấu hết hạn.", purged)


def utc_now():
    return datetime.now(timezone.utc).replace(tzinfo=None)


def is_banned(user):
    return user.banned_until is not None and user.banned_until > utc_now()


def update_reputation(winner, loser, abandoned):
    winner.reputation = min(MAX_REPUTATION, winner.reputation + 1)
    winner.abandon_streak = 0
    if not abandoned:
        loser.reputation = min(MAX_REPUTATION, loser.reputation + 1)
        loser.abandon_streak = 0
        return

    penalty = ABANDON_PENALTIES[min(loser.abandon_streak, len(ABANDON_PENALTIES) - 1)]
    loser.abandon_streak += 1
    loser.reputation = max(0, loser.reputation - penalty)
    if loser.reputation == 0:
        loser.banned_until = utc_now() + timedelta(days=BAN_DAYS)
        loser.reputation = REPUTATION_AFTER_BAN
        loser.abandon_streak = 0

def record_match(room_code, red_id, blue_id, result, bet=0, abandoned=False, moves=None):
    red = db.session.get(User, red_id)
    blue = db.session.get(User, blue_id)
    red_elo = red.elo_rating or 1200
    blue_elo = blue.elo_rating or 1200
    delta_red, delta_blue = calculate_elo(red_elo, blue_elo, result)
    if abandoned:
        # Bên còn lại chỉ nhận 1/2 Elo thắng, bên bỏ ván bị trừ đủ
        if result == "red_win":
            delta_red = round(delta_red / 2)
        else:
            delta_blue = round(delta_blue / 2)
    red.elo_rating = max(100, red_elo + delta_red)
    blue.elo_rating = max(100, blue_elo + delta_blue)

    if result == "red_win":
        winner, loser = red, blue
    elif result == "blue_win":
        winner, loser = blue, red
    else:
        winner, loser = None, None

    if winner:
        winner.wins = (winner.wins or 0) + 1
        loser.losses = (loser.losses or 0) + 1
        paid = min(bet, loser.coins or 0)
        winner.coins = (winner.coins or 0) + paid
        loser.coins = (loser.coins or 0) - paid
        update_reputation(winner, loser, abandoned)
    else:
        red.draws = (red.draws or 0) + 1
        blue.draws = (blue.draws or 0) + 1
        red.reputation = min(MAX_REPUTATION, (red.reputation or 0) + 1)
        red.abandon_streak = 0
        blue.reputation = min(MAX_REPUTATION, (blue.reputation or 0) + 1)
        blue.abandon_streak = 0

    db.session.add(Match(
        room_code=room_code,
        red_player_id=red.id,
        blue_player_id=blue.id,
        winner_id=winner.id if winner else None,
        result=result,
        red_elo_change=delta_red,
        blue_elo_change=delta_blue,
        coin_bet=bet,
        moves_json=json.dumps(moves if moves is not None else [], ensure_ascii=False),
        record_expires_at=utc_now() + timedelta(days=MATCH_RECORD_RETENTION_DAYS),
    ))
    db.session.commit()
    socketio.emit("leaderboard_updated", {"leaderboard": get_top_leaderboard(50)})
    return delta_red, delta_blue

rooms_lock = threading.Lock()

user_rooms = {}  

room_states = {}  # mã (trạng thái: waiting, ready, playing và danh sách người chơi đã sẵn sàng)

PLAYER_TIME_SECONDS = int(os.getenv("PLAYER_TIME_SECONDS", str(18 * 60)))
MATCH_SECONDS = int(os.getenv("MATCH_SECONDS", str(30 * 60)))
RECONNECT_TIMEOUT = int(os.getenv("RECONNECT_TIMEOUT", "50"))
LOW_REPUTATION = 6
JOIN_REQUEST_TIMEOUT = int(os.getenv("JOIN_REQUEST_TIMEOUT", "20"))
JOIN_COOLDOWN = 60
pending_joins = {}   # room_code -> yêu cầu vào phòng đang chờ chủ phòng duyệt
join_cooldowns = {}  # (room_code, user_id) -> thời điểm được xin vào lại
quick_match_queue = []  # [{"sid": ..., "user_id": ..., "username": ...}]
room_skins = {}  # room_code -> {"red": skin_id, "blue": skin_id}


def compute_clock_remaining(state, now=None):
    now = time.monotonic() if now is None else now
    player_remaining = state.get("player_remaining") or {}
    red_rem = float(player_remaining.get("red", PLAYER_TIME_SECONDS))
    blue_rem = float(player_remaining.get("blue", PLAYER_TIME_SECONDS))
    elapsed = max(0.0, now - state.get("turn_started_at", now))
    if state.get("turn") == "red":
        red_rem = max(0.0, red_rem - elapsed)
    else:
        blue_rem = max(0.0, blue_rem - elapsed)
    match_rem = max(0.0, state.get("match_deadline", now + MATCH_SECONDS) - now)
    return red_rem, blue_rem, match_rem


def bank_active_player_time(state, now=None):
    now = time.monotonic() if now is None else now
    player_remaining = state.setdefault(
        "player_remaining",
        {"red": float(PLAYER_TIME_SECONDS), "blue": float(PLAYER_TIME_SECONDS)},
    )
    active_side = state["turn"]
    elapsed = max(0.0, now - state.get("turn_started_at", now))
    player_remaining[active_side] = max(0.0, float(player_remaining.get(active_side, PLAYER_TIME_SECONDS)) - elapsed)
    state["turn_started_at"] = now


def _ceil_clamped_seconds(remaining, cap):
    return min(cap, int(remaining + 0.999)) if remaining > 0 else 0


def game_snapshot(state):
    if not state or state.get("status") != "playing":
        return None
    red_rem, blue_rem, match_rem = compute_clock_remaining(state)
    return {
        "turn": state["turn"],
        "move_count": len(state["moves"]),
        "revision": state.get("revision", 0),
        "board": [asdict(p) for p in state["pieces"]],
        "player_time_seconds": PLAYER_TIME_SECONDS,
        "red_remaining_seconds": _ceil_clamped_seconds(red_rem, PLAYER_TIME_SECONDS),
        "blue_remaining_seconds": _ceil_clamped_seconds(blue_rem, PLAYER_TIME_SECONDS),
        "match_seconds": MATCH_SECONDS,
        "match_remaining_seconds": _ceil_clamped_seconds(match_rem, MATCH_SECONDS),
        "deployment_pending": list(state.get("deployment_pending", [])),
        "can_undo_deployment": bool(state.get("deployment_history")),
    }


def player_names(players):
    names = {}
    for color, uid in players.items():
        u = db.session.get(User, uid) if uid is not None else None
        names[color] = u.username if u is not None else None
    return names


@socketio.on("quick_match_join")
def handle_quick_match_join(data=None):
    user_id = connected_users.get(request.sid)
    if user_id is None:
        emit("error", {"code": "AUTH_REQUIRED", "message": "Cần đăng nhập"})
        return

    user = db.session.get(User, user_id)
    if user is None:
        emit("error", {"code": "AUTH_REQUIRED", "message": "Không tìm thấy người dùng"})
        return
    if is_banned(user):
        emit("error", {
            "code": "BANNED",
            "message": "Tài khoản đang bị cấm chơi do bỏ ván nhiều lần",
            "banned_until": user.banned_until.isoformat(),
        })
        return
    if user_rooms.get(request.sid) is not None:
        emit("error", {"code": "ALREADY_IN_ROOM", "message": "Bạn đang ở phòng khác"})
        return

    opponent = None
    with rooms_lock:
        quick_match_queue[:] = [
            q for q in quick_match_queue
            if q["sid"] in connected_users
            and q["sid"] != request.sid
            and q["user_id"] != user_id
            and user_rooms.get(q["sid"]) is None
        ]
        if quick_match_queue:
            opponent = quick_match_queue.pop(0)
        else:
            quick_match_queue.append({
                "sid": request.sid,
                "user_id": user_id,
                "username": user.username,
            })

    if opponent is None:
        emit("quick_match_queued", {"status": "waiting"})
        return

    room = Room(
        room_code=generate_room_code(),
        host_user_id=opponent["user_id"],
        status="waiting",
    )
    db.session.add(room)
    db.session.commit()

    with rooms_lock:
        active_rooms[room.room_code] = {"red": opponent["user_id"], "blue": user_id}

    payload = {
        "room_code": room.room_code,
        "host_user_id": opponent["user_id"],
        "host_username": opponent["username"],
        "guest_username": user.username,
        "bet_amount": 0,
    }
    socketio.emit("quick_match_found", payload, to=opponent["sid"])
    socketio.emit("quick_match_found", payload, to=request.sid)


@socketio.on("quick_match_cancel")
def handle_quick_match_cancel(data=None):
    with rooms_lock:
        quick_match_queue[:] = [q for q in quick_match_queue if q["sid"] != request.sid]
    emit("quick_match_cancelled", {"status": "cancelled"})


@socketio.on("join_room")
def handle_join_room(data):
    user_id = connected_users.get(request.sid)
    if user_id is None:
        emit("error", {"code": "AUTH_REQUIRED", "message": "Cần đăng nhập"})
        return

    user = db.session.get(User, user_id)
    if is_banned(user):
        emit("error", {
            "code": "BANNED",
            "message": "Tài khoản đang bị cấm chơi do bỏ ván nhiều lần",
            "banned_until": user.banned_until.isoformat(),
        })
        return

    room_code = str((data or {}).get("room_code") or "").strip()
    skin_id = str((data or {}).get("skin_id") or "classic").strip() or "classic"
    if user_rooms.get(request.sid) not in (None, room_code):
        emit("error", {"code": "ALREADY_IN_ROOM", "message": "Bạn đang ở phòng khác"})
        return
    room = Room.query.filter_by(room_code=room_code).first()
    if room is None or room.status == "closed":
        emit("error", {"code": "ROOM_NOT_FOUND", "message": "Phòng không tồn tại"})
        return

    with rooms_lock:
        players = active_rooms.setdefault(
            room_code, {"red": room.host_user_id, "blue": None}
        )
        if user_id == players["red"]:
            color = "red"
        elif players["blue"] == user_id:
            color = "blue"
        elif players["blue"] is not None or room_code in pending_joins:
            color = None
        elif user.reputation < LOW_REPUTATION:
            if join_cooldowns.get((room_code, user_id), 0) > time.monotonic():
                color = "cooldown"
            else:
                token = object()
                pending_joins[room_code] = {"user_id": user_id, "sid": request.sid, "token": token}
                color = "pending"
        else:
            players["blue"] = user_id
            color = "blue"
        snapshot = dict(players)
        skins = room_skins.setdefault(room_code, {"red": "classic", "blue": "classic"})
        if color in ("red", "blue"):
            skins[color] = skin_id
        skins_snapshot = dict(skins)
        state = room_states.get(room_code)
        reconnected = bool(state) and state.get("waiting_reconnect", {}).pop(user_id, None) is not None
        game = game_snapshot(state)
        ready_users = list(state.get("ready", ())) if state else []

    if color is None:
        emit("error", {"code": "ROOM_FULL", "message": "Phòng đã đủ người"})
        return

    if color == "cooldown":
        emit("error", {"code": "JOIN_COOLDOWN", "message": "Vừa bị từ chối, thử lại sau"})
        return
    if color == "pending":
        emit("join_pending", {"room_code": room_code, "timeout_seconds": JOIN_REQUEST_TIMEOUT})
        emit(
            "join_request",
            {
                "user_id": user_id,
                "username": user.username,
                "reputation": user.reputation,
                "timeout_seconds": JOIN_REQUEST_TIMEOUT,
            },
            to=room_code,
        )
        socketio.start_background_task(expire_join_request, room_code, token)
        return

    join_room(room_code)
    user_rooms[request.sid] = room_code
    emit(
        "room_joined",
        {
            "room_code": room_code,
            "players": snapshot,
            "your_color": color,
            "player_names": player_names(snapshot),
            "player_skins": skins_snapshot,
            "ready_user_ids": ready_users,
            "game": game,
        },
    )
    if reconnected:
        emit("player_reconnected", {"user_id": user_id}, to=room_code, include_self=False)
    else:
        emit(
            "player_joined",
            {"user_id": user_id, "color": color, "username": user.username, "skin_id": skin_id},
            to=room_code,
            include_self=False,
        )

def expire_join_request(room_code, token):
    socketio.sleep(JOIN_REQUEST_TIMEOUT)
    with rooms_lock:
        pending = pending_joins.get(room_code)
        if not pending or pending["token"] is not token:
            return
        pending_joins.pop(room_code)

    socketio.emit(
        "error",
        {"code": "JOIN_REJECTED", "message": "Chủ phòng không phản hồi"},
        to=pending["sid"],
    )
    socketio.emit("join_request_expired", {"user_id": pending["user_id"]}, to=room_code)


def cancel_pending_join(sid):
    with rooms_lock:
        cancelled = [(code, p) for code, p in pending_joins.items() if p["sid"] == sid]
        for code, _ in cancelled:
            pending_joins.pop(code)

    for code, pending in cancelled:
        socketio.emit("join_request_cancelled", {"user_id": pending["user_id"]}, to=code)


@socketio.on("answer_join")
def handle_answer_join(data=None):
    user_id = connected_users.get(request.sid)
    room_code = user_rooms.get(request.sid)
    accept = (data or {}).get("accept") is True

    pending = None
    ready_users = []
    with rooms_lock:
        players = active_rooms.get(room_code)
        if players and players["red"] == user_id and room_code in pending_joins:
            pending = pending_joins.pop(room_code)
            if accept:
                players["blue"] = pending["user_id"]
                snapshot = dict(players)
                state = room_states.get(room_code)
                ready_users = list(state.get("ready", ())) if state else []
            else:
                join_cooldowns[(room_code, pending["user_id"])] = time.monotonic() + JOIN_COOLDOWN

    if pending is None:
        emit("error", {"code": "NO_JOIN_REQUEST", "message": "Không có yêu cầu nào đang chờ"})
        return

    if not accept:
        socketio.emit(
            "error",
            {"code": "JOIN_REJECTED", "message": "Chủ phòng đã từ chối"},
            to=pending["sid"],
        )
        return

    join_room(room_code, sid=pending["sid"])
    user_rooms[pending["sid"]] = room_code
    guest_user = db.session.get(User, pending["user_id"])
    socketio.emit(
        "room_joined",
        {
            "room_code": room_code,
            "players": snapshot,
            "your_color": "blue",
            "player_names": player_names(snapshot),
            "ready_user_ids": ready_users,
            "game": None,
        },
        to=pending["sid"],
    )
    emit(
        "player_joined",
        {
            "user_id": pending["user_id"],
            "color": "blue",
            "username": guest_user.username if guest_user else "Đối thủ",
        },
    )

def remove_from_room(sid, user_id, forfeit=False, room_code=None, reason="opponent_left"):
    if sid is not None:
        room_code = user_rooms.pop(sid, None)
    if room_code is None:
        return None

    with rooms_lock:
        players = active_rooms.get(room_code)
        if players is None:
            return room_code
        state = room_states.pop(room_code, None)
        was_playing = state is not None and state["status"] == "playing"
        snapshot = dict(players)
        if players["red"] == user_id or was_playing:
            active_rooms.pop(room_code, None)
            room_skins.pop(room_code, None)
            pending_joins.pop(room_code, None)
            closed = True
            others = [s for s, rc in user_rooms.items() if rc == room_code]
            for s in others:
                user_rooms.pop(s, None)
        else:
            if players["blue"] == user_id:
                players["blue"] = None
            closed = False
            others = []

    if was_playing and forfeit:
        room = Room.query.filter_by(room_code=room_code).first()
        if room is not None:
            room.status = "closed" if closed else "waiting"
        result = "blue_win" if user_id == snapshot["red"] else "red_win"
        delta_red, delta_blue = record_match(
            room_code,
            snapshot["red"],
            snapshot["blue"],
            result,
            abandoned=True,
            moves=list(state.get("moves", [])) if state is not None else [],
        )
        socketio.emit(
            "game_over",
            {
                "result": result,
                "winner_id": snapshot["blue"] if result == "blue_win" else snapshot["red"],
                "reason": reason,
                "elo_change": {"red": delta_red, "blue": delta_blue},
            },
            to=room_code,
        )
    else:
        room = Room.query.filter_by(room_code=room_code).first()
        if room is not None:
            room.status = "closed" if closed else "waiting"
            db.session.commit()

    if sid is not None:
        leave_room(room_code, sid=sid)
    socketio.emit(
        "player_left",
        {"user_id": user_id, "room_closed": closed},
        to=room_code,
    )
    for s in others:
        leave_room(room_code, sid=s)
    return room_code

def hold_seat(sid, user_id):
    room_code = user_rooms.get(sid)
    if room_code is None:
        return False

    with rooms_lock:
        state = room_states.get(room_code)
        if state is None or state["status"] != "playing":
            return False
        user_rooms.pop(sid, None)
        token = object()
        state.setdefault("waiting_reconnect", {})[user_id] = token

    socketio.emit(
        "opponent_disconnected",
        {"user_id": user_id, "timeout_seconds": RECONNECT_TIMEOUT},
        to=room_code,
    )
    socketio.start_background_task(forfeit_after_timeout, room_code, user_id, token)
    return True


def forfeit_after_timeout(room_code, user_id, token):
    socketio.sleep(RECONNECT_TIMEOUT)

    with rooms_lock:
        state = room_states.get(room_code)
        waiting = state.get("waiting_reconnect", {}) if state else {}
        if waiting.get(user_id) is not token:
            return
        waiting.pop(user_id, None)

    with app.app_context():
        remove_from_room(None, user_id, forfeit=True, room_code=room_code, reason="disconnect_timeout")


@socketio.on("leave_room")
def handle_leave_room(data=None):
    user_id = connected_users.get(request.sid)
    cancel_pending_join(request.sid)
    room_code = remove_from_room(request.sid, user_id, forfeit=True)
    emit("room_left", {"room_code": room_code})


@socketio.on("player_ready")
def handle_player_ready(data=None):
    user_id = connected_users.get(request.sid)
    room_code = user_rooms.get(request.sid)
    if user_id is None or room_code is None:
        emit("error", {"code": "NOT_IN_ROOM", "message": "Bạn chưa vào phòng"})
        return

    with rooms_lock:
        players = active_rooms.get(room_code)
        if players is None:
            return
        state = room_states.setdefault(
            room_code, {"status": "waiting", "ready": set()}
        )
        if state["status"] == "playing":
            return
        state["ready"].add(user_id)
        both = {players["red"], players["blue"]}
        started = None not in both and state["ready"] >= both
        if started:
            state["status"] = "playing"
            state["turn"] = "red"
            state["moves"] = []
            state["revision"] = 0
            state["pieces"] = game_engine.initial_pieces()
            state["deployment_active"] = False
            state["deployment_pending"] = []
            state["deployment_history"] = []
            state["deployment_origin"] = None
            state["draw_offer_by"] = None
            board = [asdict(p) for p in state["pieces"]]
            now = time.monotonic()
            state["player_remaining"] = {
                "red": float(PLAYER_TIME_SECONDS),
                "blue": float(PLAYER_TIME_SECONDS),
            }
            state["turn_started_at"] = now
            state["match_deadline"] = now + MATCH_SECONDS
            turn_token = state["turn_token"] = object()
            match_token = state["match_token"] = object()
        snapshot = dict(players)

    emit("player_ready", {"user_id": user_id}, to=room_code)
    if started:
        room = Room.query.filter_by(room_code=room_code).first()
        if room is not None:
            room.status = "playing"
            db.session.commit()
        emit(
            "game_started",
            {
                "room_code": room_code,
                "players": snapshot,
                "first_turn": "red",
                "revision": 0,
                "player_time_seconds": PLAYER_TIME_SECONDS,
                "red_remaining_seconds": PLAYER_TIME_SECONDS,
                "blue_remaining_seconds": PLAYER_TIME_SECONDS,
                "match_seconds": MATCH_SECONDS,
                "match_remaining_seconds": MATCH_SECONDS,
                "board": board,
                "player_names": player_names(snapshot),
                "player_skins": dict(room_skins.get(room_code, {"red": "classic", "blue": "classic"})),
            },
            to=room_code,
        )
        socketio.start_background_task(player_timeout, room_code, turn_token, float(PLAYER_TIME_SECONDS))
        socketio.start_background_task(match_timeout, room_code, match_token, float(MATCH_SECONDS))


def player_timeout(room_code, token, wait_seconds):
    socketio.sleep(max(0.0, wait_seconds))
    with rooms_lock:
        state = room_states.get(room_code)
        players = active_rooms.get(room_code)
        if (
            not state
            or not players
            or state.get("status") != "playing"
            or state.get("turn_token") is not token
        ):
            return
        winner = game_engine.other_side(state["turn"])
        snapshot = dict(players)
        moves_snapshot = list(state.get("moves", []))
        room_states.pop(room_code, None)

    with app.app_context():
        finish_game(room_code, snapshot, winner, "player_timeout", moves=moves_snapshot)


def match_timeout(room_code, token, wait_seconds):
    socketio.sleep(max(0.0, wait_seconds))
    with rooms_lock:
        state = room_states.get(room_code)
        players = active_rooms.get(room_code)
        if (
            not state
            or not players
            or state.get("status") != "playing"
            or state.get("match_token") is not token
        ):
            return
        winner, red_score, blue_score = game_engine.score_winner(state["pieces"])
        snapshot = dict(players)
        moves_snapshot = list(state.get("moves", []))
        room_states.pop(room_code, None)

    with app.app_context():
        finish_game(
            room_code,
            snapshot,
            winner,
            "match_timeout",
            scores={"red": red_score, "blue": blue_score},
            moves=moves_snapshot,
        )


def finish_game(room_code, players, winner, reason, scores=None, moves=None):
    with rooms_lock:
        active_rooms.pop(room_code, None)
        room_skins.pop(room_code, None)
        popped_state = room_states.pop(room_code, None)
        pending_joins.pop(room_code, None)
        sids = [s for s, rc in user_rooms.items() if rc == room_code]
        for s in sids:
            user_rooms.pop(s, None)

    if moves is None and popped_state is not None:
        moves = list(popped_state.get("moves", []))

    if winner == "red":
        result = "red_win"
    elif winner == "blue":
        result = "blue_win"
    else:
        result = "draw"
    winner_id = players[winner] if winner in ("red", "blue") else None

    room = Room.query.filter_by(room_code=room_code).first()
    if room is not None:
        room.status = "closed"
    delta_red, delta_blue = record_match(room_code, players["red"], players["blue"], result, moves=moves)
    payload = {
        "result": result,
        "winner_id": winner_id,
        "reason": reason,
        "elo_change": {"red": delta_red, "blue": delta_blue},
    }
    if scores is not None:
        payload["scores"] = scores
    socketio.emit("game_over", payload, to=room_code)
    for s in sids:
        leave_room(room_code, sid=s, namespace="/")


@socketio.on("make_move")
def handle_make_move(data=None):
    user_id = connected_users.get(request.sid)
    room_code = user_rooms.get(request.sid)
    if user_id is None or room_code is None:
        emit("error", {"code": "NOT_IN_ROOM", "message": "Bạn chưa vào phòng"})
        return

    data = data or {}
    try:
        piece_id = str(data["piece_id"])
        from_xy = [int(data["from_x"]), int(data["from_y"])]
        to_x, to_y = int(data["to_x"]), int(data["to_y"])
        capture_mode = str(data.get("capture_mode", "occupy"))
        move_stack = data.get("move_stack", True) is True
        raw_carried = data.get("carried_ids")
        if raw_carried is not None:
            if not isinstance(raw_carried, list) or not all(isinstance(x, str) for x in raw_carried):
                raise ValueError("carried_ids must be list of strings")
            carried_ids = list(raw_carried)
        else:
            carried_ids = None
    except (KeyError, TypeError, ValueError):
        emit("move_rejected", {"reason": "BAD_FORMAT"})
        return

    winner = reason = None
    turn_changed = False
    turn_token = None
    next_wait = 0.0
    auto_declined_draw = False
    with rooms_lock:
        players = active_rooms.get(room_code)
        state = room_states.get(room_code)
        error = None
        if not players or not state or state["status"] != "playing":
            error = "NOT_PLAYING"
        else:
            color = "red" if players["red"] == user_id else "blue"
            piece = game_engine.find_piece(state["pieces"], piece_id)
            if state["turn"] != color:
                error = "NOT_YOUR_TURN"
            elif state.get("deployment_active") and piece_id not in state.get("deployment_pending", []):
                error = "NOT_IN_DEPLOYMENT"
            elif piece and [piece.x, piece.y] != from_xy:
                error = "OUT_OF_SYNC"
            else:
                pre_snapshot = {
                    "pieces": [asdict(p) for p in state["pieces"]],
                    "pending": list(state.get("deployment_pending", [])),
                    "origin": state.get("deployment_origin"),
                    "moves_len": len(state["moves"]),
                }
                error, move = game_engine.apply_move(
                    state["pieces"], color, piece_id, to_x, to_y, capture_mode, move_stack, carried_ids=carried_ids
                )
        if not error:
            if state.get("draw_offer_by") == game_engine.other_side(color):
                state["draw_offer_by"] = None
                auto_declined_draw = True
            if move.get("free_action"):
                state["turn"] = color
            elif state.get("deployment_active"):
                state.setdefault("deployment_history", []).append(pre_snapshot)
                origin = state.get("deployment_origin")
                updated_pending = []
                for pid in state.get("deployment_pending", []):
                    if pid == piece_id:
                        continue
                    rem_piece = game_engine.find_piece(state["pieces"], pid)
                    if rem_piece is not None and (origin is None or (rem_piece.x, rem_piece.y) == origin):
                        updated_pending.append(pid)
                state["deployment_pending"] = updated_pending
                state["turn"] = color
            elif move.get("deployment_remaining"):
                state["deployment_active"] = True
                state["deployment_history"] = [pre_snapshot]
                state["deployment_pending"] = list(move["deployment_remaining"])
                first_rem = game_engine.find_piece(state["pieces"], state["deployment_pending"][0])
                state["deployment_origin"] = (first_rem.x, first_rem.y) if first_rem is not None else tuple(from_xy)
                state["turn"] = color
            else:
                bank_active_player_time(state)
                state["deployment_active"] = False
                state["deployment_pending"] = []
                state["deployment_history"] = []
                state["deployment_origin"] = None
                state["turn"] = game_engine.other_side(color)
                turn_changed = True

            state["revision"] += 1
            move["no"] = len(state["moves"]) + 1
            move["by"] = color
            if piece is not None:
                move["piece_kind"] = piece.kind
                move["piece_name"] = PIECE_DISPLAY_NAMES.get(piece.kind, piece.kind)
            state["moves"].append(move)
            winner, reason = game_engine.check_winner(
                state["pieces"], state["turn"], deployment_active=state.get("deployment_active", False)
            )
            moves_snapshot = None
            if winner:
                moves_snapshot = list(state["moves"])
                room_states.pop(room_code, None)
            elif turn_changed:
                turn_token = state["turn_token"] = object()
                next_wait = state["player_remaining"][state["turn"]]
            snapshot = dict(players)
            next_turn = None if winner else state["turn"]
            game = game_snapshot(state)

    if error:
        emit("move_rejected", {"reason": error})
        return

    emit("move_made", {"move": move, "next_turn": next_turn, "game": game}, to=room_code)
    if auto_declined_draw and not winner:
        emit("draw_declined", {"by": color, "offered_by": game_engine.other_side(color)}, to=room_code)
    if winner:
        finish_game(room_code, snapshot, winner, reason, moves=moves_snapshot)
    elif turn_changed and turn_token is not None:
        socketio.start_background_task(player_timeout, room_code, turn_token, next_wait)


@socketio.on("end_deployment")
def handle_end_deployment(data=None):
    user_id = connected_users.get(request.sid)
    room_code = user_rooms.get(request.sid)
    if user_id is None or room_code is None:
        emit("error", {"code": "NOT_IN_ROOM", "message": "Bạn chưa vào phòng"})
        return

    winner = reason = None
    turn_token = None
    next_wait = 0.0
    with rooms_lock:
        players = active_rooms.get(room_code)
        state = room_states.get(room_code)
        error = None
        if not players or not state or state["status"] != "playing":
            error = "NOT_PLAYING"
        else:
            color = "red" if players["red"] == user_id else "blue"
            if state["turn"] != color:
                error = "NOT_YOUR_TURN"
            elif not state.get("deployment_active"):
                error = "NOT_IN_DEPLOYMENT"

        if not error:
            bank_active_player_time(state)
            state["deployment_active"] = False
            state["deployment_pending"] = []
            state["deployment_history"] = []
            state["deployment_origin"] = None
            state["turn"] = game_engine.other_side(color)
            state["revision"] += 1
            winner, reason = game_engine.check_winner(state["pieces"], state["turn"], deployment_active=False)
            moves_snapshot = None
            if winner:
                moves_snapshot = list(state.get("moves", []))
                room_states.pop(room_code, None)
            else:
                turn_token = state["turn_token"] = object()
                next_wait = state["player_remaining"][state["turn"]]
            snapshot = dict(players)
            next_turn = None if winner else state["turn"]
            game = game_snapshot(state)

    if error:
        emit("move_rejected", {"reason": error})
        return

    emit("deployment_updated", {"action": "end", "by": color, "next_turn": next_turn, "game": game}, to=room_code)
    if winner:
        finish_game(room_code, snapshot, winner, reason, moves=moves_snapshot)
    elif turn_token is not None:
        socketio.start_background_task(player_timeout, room_code, turn_token, next_wait)


@socketio.on("undo_deployment")
def handle_undo_deployment(data=None):
    user_id = connected_users.get(request.sid)
    room_code = user_rooms.get(request.sid)
    if user_id is None or room_code is None:
        emit("error", {"code": "NOT_IN_ROOM", "message": "Bạn chưa vào phòng"})
        return

    with rooms_lock:
        players = active_rooms.get(room_code)
        state = room_states.get(room_code)
        error = None
        if not players or not state or state["status"] != "playing":
            error = "NOT_PLAYING"
        else:
            color = "red" if players["red"] == user_id else "blue"
            if state["turn"] != color:
                error = "NOT_YOUR_TURN"
            elif not state.get("deployment_active") or not state.get("deployment_history"):
                error = "CANNOT_UNDO_DEPLOYMENT"

        if not error:
            snap = state["deployment_history"].pop()
            state["pieces"] = [game_engine.Piece(**d) for d in snap["pieces"]]
            state["deployment_pending"] = list(snap["pending"])
            state["deployment_origin"] = snap.get("origin")
            if "moves_len" in snap:
                state["moves"] = state["moves"][:snap["moves_len"]]
            if not state["deployment_history"]:
                state["deployment_active"] = False
                state["deployment_pending"] = []
                state["deployment_origin"] = None
            state["revision"] += 1
            next_turn = state["turn"]
            game = game_snapshot(state)

    if error:
        emit("move_rejected", {"reason": error})
        return

    emit("deployment_updated", {"action": "undo", "by": color, "next_turn": next_turn, "game": game}, to=room_code)


@socketio.on("offer_draw")
def handle_offer_draw(data=None):
    user_id = connected_users.get(request.sid)
    room_code = user_rooms.get(request.sid)
    if user_id is None or room_code is None:
        emit("error", {"code": "NOT_IN_ROOM", "message": "Bạn chưa vào phòng"})
        return

    error = None
    agreed = False
    offered = False
    snapshot = None
    color = None
    with rooms_lock:
        players = active_rooms.get(room_code)
        state = room_states.get(room_code)
        if not players or not state or state["status"] != "playing":
            error = ("NOT_PLAYING", "Trận đấu chưa bắt đầu hoặc đã kết thúc")
        else:
            color = "red" if players["red"] == user_id else "blue"
            pending_by = state.get("draw_offer_by")
            if pending_by == color:
                error = ("DRAW_ALREADY_OFFERED", "Bạn đã gửi lời xin hòa, đang chờ đối thủ phản hồi")
            elif pending_by == game_engine.other_side(color):
                snapshot = dict(players)
                moves_snapshot = list(state.get("moves", []))
                room_states.pop(room_code, None)
                agreed = True
            else:
                state["draw_offer_by"] = color
                offered = True

    if error:
        emit("error", {"code": error[0], "message": error[1]})
        return
    if agreed:
        finish_game(room_code, snapshot, None, "draw_agreement", moves=moves_snapshot)
        return
    if offered:
        user = db.session.get(User, user_id)
        emit(
            "draw_offered",
            {"by": color, "username": user.username if user is not None else color},
            to=room_code,
        )


@socketio.on("respond_draw")
def handle_respond_draw(data=None):
    user_id = connected_users.get(request.sid)
    room_code = user_rooms.get(request.sid)
    if user_id is None or room_code is None:
        emit("error", {"code": "NOT_IN_ROOM", "message": "Bạn chưa vào phòng"})
        return

    accept = bool((data or {}).get("accept", False))
    error = None
    snapshot = None
    color = None
    offered_by = None
    with rooms_lock:
        players = active_rooms.get(room_code)
        state = room_states.get(room_code)
        if not players or not state or state["status"] != "playing":
            error = ("NOT_PLAYING", "Trận đấu chưa bắt đầu hoặc đã kết thúc")
        else:
            color = "red" if players["red"] == user_id else "blue"
            offered_by = state.get("draw_offer_by")
            if offered_by != game_engine.other_side(color):
                error = ("NO_DRAW_OFFER", "Không có lời xin hòa nào từ đối thủ")
            elif accept:
                snapshot = dict(players)
                moves_snapshot = list(state.get("moves", []))
                room_states.pop(room_code, None)
            else:
                state["draw_offer_by"] = None

    if error:
        emit("error", {"code": error[0], "message": error[1]})
        return
    if accept:
        finish_game(room_code, snapshot, None, "draw_agreement", moves=moves_snapshot)
    else:
        emit("draw_declined", {"by": color, "offered_by": offered_by}, to=room_code)



@socketio.on("request_leaderboard")
def handle_request_leaderboard():
    """Client yêu cầu dữ liệu bảng xếp hạng qua socket"""
    top = get_top_leaderboard(50)
    socketio.emit("leaderboard_updated", {"leaderboard": top}, to=request.sid)


# =============================================================================
# CHAT TRONG PHÒNG / TRONG TRẬN
# =============================================================================

CHAT_MAX_LENGTH = 200     # số ký tự tối đa mỗi tin
CHAT_MIN_INTERVAL = 1.0   # số giây tối thiểu giữa 2 tin của một người
last_chat_at = {}         # user_id -> lần gửi gần nhất, để chống spam


@socketio.on("chat")
def handle_chat(data=None):
    # Người gửi và phòng lấy từ phiên socket, không tin dữ liệu client gửi lên
    user_id = connected_users.get(request.sid)
    room_code = user_rooms.get(request.sid)
    if user_id is None or room_code is None:
        emit("chat_rejected", {"reason": "NOT_IN_ROOM"})
        return

    message = (data or {}).get("message")
    if not isinstance(message, str) or not message.strip():
        emit("chat_rejected", {"reason": "EMPTY"})
        return
    message = message.strip()
    if len(message) > CHAT_MAX_LENGTH:
        emit("chat_rejected", {"reason": "TOO_LONG"})
        return

    now = time.monotonic()
    if now - last_chat_at.get(user_id, 0) < CHAT_MIN_INTERVAL:
        emit("chat_rejected", {"reason": "TOO_FAST"})
        return
    last_chat_at[user_id] = now

    user = db.session.get(User, user_id)
    # Phát cho cả phòng, kể cả người gửi
    emit(
        "chat_message",
        {
            "user_id": user_id,
            "username": user.username,
            "message": message,
            "sent_at": datetime.now(timezone.utc).isoformat(),
        },
        to=room_code,
    )


def close_orphaned_rooms():
    """Đóng các phòng cũ từ phiên chạy trước khi server khởi động lại (vì active_rooms nằm trên RAM)."""
    try:
        with app.app_context():
            stale = Room.query.filter(Room.status.in_(("waiting", "playing"))).all()
            if stale:
                for room in stale:
                    room.status = "closed"
                db.session.commit()
            return len(stale)
    except SQLAlchemyError as exc:
        db.session.rollback()
        app.logger.warning("Không thể đóng phòng treo: %s", exc)
        return 0


@app.cli.command("close-orphaned-rooms")
def close_orphaned_rooms_command():
    """Chạy 1 lần lúc container khởi động, trước Gunicorn."""
    print(f"Da dong {close_orphaned_rooms()} phong treo tu lan chay truoc")


@app.cli.command("purge-expired-records")
def purge_expired_records_command():
    """Xóa các biên bản trận đấu đã hết hạn (mặc định 14 ngày)."""
    print(f"Da xoa {purge_expired_match_records()} bien ban het han")


if __name__ == "__main__":
    close_orphaned_rooms()
    with app.app_context():
        purge_expired_match_records()
    socketio.start_background_task(match_record_cleanup_loop)
    host = os.getenv("HOST", "0.0.0.0")
    port = int(os.getenv("PORT", "5000"))
    debug = os.getenv("FLASK_DEBUG") == "1" and not IS_PRODUCTION
    socketio.run(
        app,
        host=host,
        port=port,
        debug=debug,
        use_reloader=False,
        allow_unsafe_werkzeug=not IS_PRODUCTION,
    )