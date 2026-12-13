from flask_sqlalchemy import SQLAlchemy

db = SQLAlchemy()

class User(db.Model): 
    __tablename__ = "users"

    id = db.Column(db.Integer, primary_key=True)

    username = db.Column(db.String(50), unique=True, nullable = False)

    email = db.Column(db.String(255), unique=True, nullable = False )

    password_hash = db.Column(db.String(255), nullable = False)
    coins = db.Column(db.Integer, nullable=False, default=0)
    tokens = db.Column(db.Integer, nullable=False, default=0, server_default="0")
    equipped_skin_id = db.Column(db.String(50), nullable=False, default="classic", server_default="classic")
    owned_skins = db.Column(db.Text, nullable=False, default='["classic"]')
    avatar_id = db.Column(db.String(50), nullable=False, default="default", server_default="default")
    avatar_file = db.Column(db.String(255), nullable=True)
    elo_rating = db.Column(db.Integer, nullable=False, default=1200, index=True)
    wins = db.Column(db.Integer, nullable=False, default=0)
    losses = db.Column(db.Integer, nullable=False, default=0)
    draws = db.Column(db.Integer, nullable=False, default=0)
    reputation = db.Column(db.Integer, nullable=False, default=10, server_default="10")
    abandon_streak = db.Column(db.Integer, nullable=False, default=0, server_default="0")
    banned_until = db.Column(db.DateTime, nullable=True)
    created_at = db.Column(
        db.DateTime,
        nullable=False,
        server_default=db.func.current_timestamp(),
    )

class Room(db.Model):
    __tablename__ = "rooms"

    id = db.Column(db.Integer, primary_key=True)
    room_code = db.Column(db.String(8), unique=True, nullable=False)
    host_user_id = db.Column(
        db.Integer,
        db.ForeignKey("users.id"),
        nullable=False,
    )
    status = db.Column(db.String(20), nullable=False, default="waiting")
    created_at = db.Column(
        db.DateTime,
        nullable=False,
        server_default=db.func.current_timestamp(),
    )

class PasswordReset(db.Model): 
    __tablename__ = "password_resets"

    id = db.Column(db.Integer, primary_key =True)

    user_id = db.Column(
        db.Integer,
        db.ForeignKey("users.id"),
        nullable = False,
    )

    otp_hash = db.Column(db.String(255), nullable=False)

    expires_at = db.Column(db.DateTime, nullable=False)

    attempts = db.Column(db.Integer, nullable=False, default=0)

    used = db.Column(db.Boolean, nullable=False, default=False)

    created_at = db.Column (
        db.DateTime,
        nullable = False,
        server_default=db.func.current_timestamp(),
    )


class Match(db.Model):
    __tablename__ = "matches"

    id = db.Column(db.Integer, primary_key=True)
    room_code = db.Column(db.String(8), nullable=True)
    red_player_id = db.Column(db.Integer, db.ForeignKey("users.id"), nullable=False)
    blue_player_id = db.Column(db.Integer, db.ForeignKey("users.id"), nullable=False)
    winner_id = db.Column(db.Integer, db.ForeignKey("users.id"), nullable=True)
    result = db.Column(db.String(20), nullable=False)  # "red_win", "blue_win", "draw"
    red_elo_change = db.Column(db.Integer, nullable=False, default=0)
    blue_elo_change = db.Column(db.Integer, nullable=False, default=0)
    coin_bet = db.Column(db.Integer, nullable=False, default=0)
    moves_json = db.Column(db.Text, nullable=True)
    record_expires_at = db.Column(db.DateTime, nullable=True, index=True)
    created_at = db.Column(
        db.DateTime,
        nullable=False,
        server_default=db.func.current_timestamp(),
    )

class PaymentOrder(db.Model):
    __tablename__ = "payment_orders"   

    id = db.Column(db.Integer, primary_key=True)
    code = db.Column(db.String(20), unique=True, nullable=False)   
    user_id = db.Column(db.Integer, db.ForeignKey("users.id"), nullable=False, index=True) 
    amount = db.Column(db.Integer, nullable=False)   
    coins = db.Column(db.Integer, nullable=False)    
    status = db.Column(db.String(20), nullable=False, default="pending", server_default="pending") 
    expires_at = db.Column(db.DateTime, nullable=False) 
    paid_at = db.Column(db.DateTime, nullable=True)      
    created_at = db.Column(
        db.DateTime,
        nullable=False,
        server_default=db.func.current_timestamp(),
    )


class SepayTransaction(db.Model):
    __tablename__ = "sepay_transactions"   

    sepay_id = db.Column(db.BigInteger, primary_key=True, autoincrement=False)  
    order_code = db.Column(db.String(20), nullable=True, index=True)  
    amount = db.Column(db.Integer, nullable=False)         
    content = db.Column(db.String(255), nullable=True)    
    reference_code = db.Column(db.String(50), nullable=True) 
    received_at = db.Column(
        db.DateTime,
        nullable=False,
        server_default=db.func.current_timestamp(),
    )
