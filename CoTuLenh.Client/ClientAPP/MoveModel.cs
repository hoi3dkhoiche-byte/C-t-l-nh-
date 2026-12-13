using System.Text.Json.Serialization;

namespace ClientAPP;

public class MoveModel
{
    public int MoveNumber { get; set; }
    public string PieceId { get; set; } = "";
    public string PieceName { get; set; } = "";
    public string Side { get; set; } = "red"; // "red" or "blue"
    public int FromX { get; set; }
    public int FromY { get; set; }
    public int ToX { get; set; }
    public int ToY { get; set; }
    public string? CapturedPieceName { get; set; }
    public string Notation { get; set; } = "";
    public DateTime Timestamp { get; set; } = DateTime.Now;
}

public class MatchModel
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("room_code")]
    public string RoomCode { get; set; } = "";

    [JsonPropertyName("opponent_name")]
    public string OpponentName { get; set; } = "";

    [JsonPropertyName("side")]
    public string Side { get; set; } = "red";

    [JsonPropertyName("result")]
    public string Result { get; set; } = ""; // "Thắng", "Thua", "Hòa"

    [JsonPropertyName("elo_change")]
    public int EloChange { get; set; }

    [JsonPropertyName("coin_change")]
    public int CoinChange { get; set; }

    [JsonPropertyName("played_at")]
    public DateTime PlayedAt { get; set; } = DateTime.MinValue;

    [JsonPropertyName("record_expired")]
    public bool RecordExpired { get; set; }

    [JsonPropertyName("record_expires_at")]
    public DateTime? RecordExpiresAt { get; set; }

    [JsonPropertyName("opponent_id")]
    public int? OpponentId { get; set; }

    [JsonPropertyName("opponent_elo")]
    public int OpponentElo { get; set; } = 1200;

    [JsonPropertyName("opponent_avatar_id")]
    public string OpponentAvatarId { get; set; } = "default";

    [JsonPropertyName("opponent_avatar_url")]
    public string? OpponentAvatarUrl { get; set; }

    [JsonPropertyName("opponent_elite_rank")]
    public int? OpponentEliteRank { get; set; }

    [JsonPropertyName("my_username")]
    public string MyUsername { get; set; } = "";

    [JsonPropertyName("my_elo")]
    public int MyElo { get; set; } = 1200;

    [JsonPropertyName("my_avatar_id")]
    public string MyAvatarId { get; set; } = "default";

    [JsonPropertyName("my_avatar_url")]
    public string? MyAvatarUrl { get; set; }

    [JsonPropertyName("my_elite_rank")]
    public int? MyEliteRank { get; set; }

    public List<MoveModel> Moves { get; set; } = new();
}

public class MatchRecordMoveDto
{
    [JsonPropertyName("no")]
    public int No { get; set; }

    [JsonPropertyName("by")]
    public string By { get; set; } = "red";

    [JsonPropertyName("piece_id")]
    public string PieceId { get; set; } = "";

    [JsonPropertyName("piece_kind")]
    public string PieceKind { get; set; } = "";

    [JsonPropertyName("piece_name")]
    public string PieceName { get; set; } = "";

    [JsonPropertyName("from")]
    public List<int> From { get; set; } = new();

    [JsonPropertyName("to")]
    public List<int> To { get; set; } = new();

    [JsonPropertyName("captured")]
    public List<string> Captured { get; set; } = new();

    [JsonPropertyName("stand_shoot")]
    public bool StandShoot { get; set; }

    [JsonPropertyName("free_action")]
    public bool FreeAction { get; set; }

    [JsonPropertyName("promoted")]
    public List<string> Promoted { get; set; } = new();
}

public class MatchRecordResponse
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("room_code")]
    public string RoomCode { get; set; } = "";

    [JsonPropertyName("played_at")]
    public DateTime PlayedAt { get; set; }

    [JsonPropertyName("record_expires_at")]
    public DateTime? RecordExpiresAt { get; set; }

    [JsonPropertyName("result")]
    public string Result { get; set; } = "";

    [JsonPropertyName("side")]
    public string Side { get; set; } = "red";

    [JsonPropertyName("my_username")]
    public string MyUsername { get; set; } = "";

    [JsonPropertyName("opponent_name")]
    public string OpponentName { get; set; } = "";

    [JsonPropertyName("elo_change")]
    public int EloChange { get; set; }

    [JsonPropertyName("coin_change")]
    public int CoinChange { get; set; }

    [JsonPropertyName("moves")]
    public List<MatchRecordMoveDto> Moves { get; set; } = new();
}
