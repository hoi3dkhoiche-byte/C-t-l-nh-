using System.Text.Json.Serialization;

namespace ClientAPP;

public class UserModel
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string Email { get; set; } = "";
    public int Coins { get; set; } = 0;

    [JsonPropertyName("tokens")]
    public int Tokens { get; set; } = 0;

    [JsonPropertyName("equipped_skin_id")]
    public string EquippedSkinId { get; set; } = "classic";

    [JsonPropertyName("owned_skins")]
    public List<string> OwnedSkins { get; set; } = new() { "classic" };

    [JsonPropertyName("elo_rating")]
    public int EloRating { get; set; } = 1200;

    [JsonPropertyName("avatar_id")]
    public string AvatarId { get; set; } = "default";

    [JsonPropertyName("avatar_url")]
    public string? AvatarUrl { get; set; }
    public int Wins { get; set; } = 0;
    public int Losses { get; set; } = 0;
    public int Draws { get; set; } = 0;

    [JsonPropertyName("reputation")]
    public int Reputation { get; set; } = 10;

    [JsonPropertyName("banned_until")]
    public DateTime? BannedUntil { get; set; }

    [JsonPropertyName("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public int TotalGames => Wins + Losses + Draws;

    public int DecidedGames => Wins + Losses;

    [JsonPropertyName("win_rate")]
    public double WinRate
    {
        get => DecidedGames == 0 ? 0 : Math.Round((double)Wins / DecidedGames * 100, 1);
        set { }
    }
}
