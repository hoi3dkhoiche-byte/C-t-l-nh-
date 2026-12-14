using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace ClientAPP;

public class GameApiService
{
    private static readonly Lazy<GameApiService> _instance = new(() => new GameApiService());
    public static GameApiService Instance => _instance.Value;

    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions jsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly ConcurrentDictionary<int, string> _usernameCache = new();

    public string? LastError { get; private set; }

    private GameApiService()
    {
        _client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(8)
        };
    }

    private static Uri Endpoint(string relativePath) => new(ServerConfig.ApiBaseUri, relativePath);

    private HttpRequestMessage CreateRequest(HttpMethod method, string relativePath, HttpContent? content = null)
    {
        var req = new HttpRequestMessage(method, Endpoint(relativePath));
        var token = SessionService.Instance.Token;
        if (!string.IsNullOrWhiteSpace(token))
        {
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        if (content != null)
        {
            req.Content = content;
        }
        return req;
    }

    public void CacheUser(int userId, string? username)
    {
        if (userId > 0 && !string.IsNullOrWhiteSpace(username))
        {
            _usernameCache[userId] = username;
        }
    }

    public string ResolveCachedUsername(int? userId, string fallbackPrefix = "Kỳ thủ")
    {
        if (!userId.HasValue || userId.Value <= 0) return fallbackPrefix;

        var me = SessionService.Instance.CurrentUser;
        if (me != null && me.Id == userId.Value && !string.IsNullOrWhiteSpace(me.Username))
        {
            _usernameCache[userId.Value] = me.Username;
            return me.Username;
        }

        if (_usernameCache.TryGetValue(userId.Value, out var cached) && !string.IsNullOrWhiteSpace(cached))
        {
            return cached;
        }

        return $"{fallbackPrefix} #{userId.Value}";
    }

    public async Task<string> ResolveUsernameAsync(int? userId, string fallbackPrefix = "Kỳ thủ")
    {
        if (!userId.HasValue || userId.Value <= 0) return fallbackPrefix;
        if (_usernameCache.TryGetValue(userId.Value, out var cached) && !string.IsNullOrWhiteSpace(cached))
        {
            return cached;
        }

        await WarmupUsersCacheAsync();
        return ResolveCachedUsername(userId, fallbackPrefix);
    }

    public async Task WarmupUsersCacheAsync()
    {
        var me = SessionService.Instance.CurrentUser;
        if (me != null && me.Id > 0)
        {
            CacheUser(me.Id, me.Username);
        }

        try
        {
            using var req = CreateRequest(HttpMethod.Get, "leaderboard");
            using var res = await _client.SendAsync(req);
            if (res.IsSuccessStatusCode)
            {
                var body = await res.Content.ReadAsStringAsync();
                var list = JsonSerializer.Deserialize<List<UserModel>>(body, jsonOptions);
                if (list != null)
                {
                    foreach (var u in list)
                    {
                        CacheUser(u.Id, u.Username);
                    }
                }
            }
        }
        catch
        {
            // Bỏ qua nếu chưa lấy được leaderboard
        }
    }

    public async Task<List<RoomModel>> GetRoomsAsync()
    {
        LastError = null;
        try
        {
            await WarmupUsersCacheAsync();
            using var req = CreateRequest(HttpMethod.Get, "rooms");
            using var res = await _client.SendAsync(req);

            if (res.IsSuccessStatusCode)
            {
                var content = await res.Content.ReadAsStringAsync();
                using var document = JsonDocument.Parse(content);
                if (document.RootElement.TryGetProperty("rooms", out var roomsElement))
                {
                    var rooms = roomsElement.Deserialize<List<RoomModel>>(jsonOptions) ?? new List<RoomModel>();
                    foreach (var r in rooms)
                    {
                        if (string.IsNullOrWhiteSpace(r.HostUsername) || r.HostUsername == "Chủ phòng")
                        {
                            r.HostUsername = ResolveCachedUsername(r.HostUserId, "Chủ phòng");
                        }
                    }
                    return rooms;
                }
            }
            else
            {
                LastError = $"Máy chủ trả lỗi HTTP {(int)res.StatusCode} khi tải danh sách phòng.";
            }
        }
        catch (Exception ex)
        {
            LastError = $"Không kết nối được máy chủ ({ServerConfig.BaseUrl}): {ex.Message}";
        }

        return new List<RoomModel>();
    }

    public async Task<RoomModel?> CreateRoomAsync(int betAmount)
    {
        LastError = null;
        try
        {
            var payload = new { bet_amount = betAmount };
            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var req = CreateRequest(HttpMethod.Post, "rooms", content);
            using var res = await _client.SendAsync(req);
            var body = await res.Content.ReadAsStringAsync();

            if (res.IsSuccessStatusCode)
            {
                using var document = JsonDocument.Parse(body);
                if (document.RootElement.TryGetProperty("room", out var roomElement))
                {
                    var room = roomElement.Deserialize<RoomModel>(jsonOptions);
                    if (room != null)
                    {
                        room.BetAmount = betAmount;
                        room.HostUsername = SessionService.Instance.CurrentUser?.Username
                                            ?? ResolveCachedUsername(room.HostUserId, "Chủ phòng");
                        room.HostReputation = SessionService.Instance.CurrentUser?.Reputation ?? 10;
                        return room;
                    }
                }
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(body))
                {
                    using var doc = JsonDocument.Parse(body);
                    if (doc.RootElement.TryGetProperty("error", out var errElem))
                    {
                        string msg = errElem.GetString() ?? "Không thể tạo phòng.";
                        if (doc.RootElement.TryGetProperty("banned_until", out var banElem) &&
                            banElem.ValueKind == JsonValueKind.String)
                        {
                            msg += $"\nThời hạn mở khóa: {banElem.GetString()}";
                        }
                        LastError = msg;
                        return null;
                    }
                }
                LastError = $"Tạo phòng thất bại (HTTP {(int)res.StatusCode}).";
                return null;
            }
        }
        catch (Exception ex)
        {
            LastError = $"Không kết nối được máy chủ ({ServerConfig.BaseUrl}): {ex.Message}";
        }

        return null;
    }

    public async Task<List<UserModel>> GetLeaderboardAsync()
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Get, "leaderboard");
            using var res = await _client.SendAsync(req);
            if (res.IsSuccessStatusCode)
            {
                var body = await res.Content.ReadAsStringAsync();
                var list = JsonSerializer.Deserialize<List<UserModel>>(body, jsonOptions);
                if (list != null)
                {
                    foreach (var u in list)
                    {
                        CacheUser(u.Id, u.Username);
                    }
                    if (list.Count > 0) return list;
                }
            }
        }
        catch { }

        return new List<UserModel>();
    }

    public async Task<bool> FinishMatchAsync(string roomCode, string result, int betAmount, int? opponentId = null)
    {
        try
        {
            var payload = new
            {
                room_code = roomCode,
                result = result,
                bet_amount = betAmount,
                opponent_id = opponentId
            };
            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var req = CreateRequest(HttpMethod.Post, "matches/finish", content);
            using var res = await _client.SendAsync(req);
            if (res.IsSuccessStatusCode)
            {
                var body = await res.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("user", out var userElem))
                {
                    var updatedUser = userElem.Deserialize<UserModel>(jsonOptions);
                    if (updatedUser != null)
                    {
                        SessionService.Instance.SetCurrentUser(updatedUser, SessionService.Instance.Token);
                    }
                }
                return true;
            }
        }
        catch { }

        return false;
    }

    public async Task<List<MatchModel>> GetMatchHistoryAsync()
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Get, "matches/history");
            using var res = await _client.SendAsync(req);
            if (res.IsSuccessStatusCode)
            {
                var body = await res.Content.ReadAsStringAsync();
                var list = JsonSerializer.Deserialize<List<MatchModel>>(body, jsonOptions);
                if (list != null) return list;
            }
        }
        catch { }

        return new List<MatchModel>();
    }

    public async Task<(MatchRecordResponse? Record, bool IsExpired, string? Error)> GetMatchRecordAsync(int matchId)
    {
        try
        {
            using var req = CreateRequest(HttpMethod.Get, $"matches/{matchId}/record");
            using var res = await _client.SendAsync(req);
            var body = await res.Content.ReadAsStringAsync();

            if (res.StatusCode == System.Net.HttpStatusCode.Gone)
            {
                return (null, true, ExtractApiError(body, "Biên bản đã hết hạn"));
            }

            if (res.IsSuccessStatusCode)
            {
                var record = JsonSerializer.Deserialize<MatchRecordResponse>(body, jsonOptions);
                if (record != null) return (record, false, null);
                return (null, false, "Dữ liệu biên bản không hợp lệ.");
            }

            return (null, false, ExtractApiError(body, $"Không thể tải biên bản (HTTP {(int)res.StatusCode})."));
        }
        catch (Exception ex)
        {
            return (null, false, $"Không kết nối được máy chủ: {ex.Message}");
        }
    }

    public async Task<PaymentOrderModel?> CreatePaymentAsync(string packageId)
    {
        LastError = null;
        try
        {
            var payload = new { package_id = packageId };      
            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var req = CreateRequest(HttpMethod.Post, "payment/create", content);   
            using var res = await _client.SendAsync(req);
            var body = await res.Content.ReadAsStringAsync();

            if (!res.IsSuccessStatusCode)
            {
                LastError = ExtractApiError(body, $"Tạo đơn nạp thất bại (HTTP {(int)res.StatusCode}).");
                return null;
            }

            return JsonSerializer.Deserialize<PaymentOrderModel>(body, jsonOptions);   // JSON -> object
        }
        catch (Exception ex)
        {
            LastError = $"Không kết nối được máy chủ: {ex.Message}";
            return null;
        }
    }

        public async Task<List<PaymentHistoryItem>?> GetPaymentHistoryAsync()
    {
        LastError = null;
        try
        {
            using var req = CreateRequest(HttpMethod.Get, "payment/history");   
            using var res = await _client.SendAsync(req);
            var body = await res.Content.ReadAsStringAsync();

            if (!res.IsSuccessStatusCode)
            {
                LastError = ExtractApiError(body, $"Tải lịch sử nạp thất bại (HTTP {(int)res.StatusCode}).");
                return null;
            }

            return JsonSerializer.Deserialize<List<PaymentHistoryItem>>(body, jsonOptions);   
        }
        catch (Exception ex)
        {
            LastError = $"Không kết nối được máy chủ: {ex.Message}";
            return null;
        }
    }

    public async Task<LootboxReward?> OpenLootboxAsync(string boxId)
    {
        LastError = null;
        try
        {
            var payload = new { box_id = boxId };
            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var req = CreateRequest(HttpMethod.Post, "shop/open-lootbox", content);
            using var res = await _client.SendAsync(req);
            var body = await res.Content.ReadAsStringAsync();

            if (!res.IsSuccessStatusCode)
            {
                LastError = ExtractApiError(body, $"Mở hòm thất bại (HTTP {(int)res.StatusCode}).");
                return null;
            }

            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;

            int coins = root.GetProperty("coins").GetInt32();
            int tokens = root.GetProperty("tokens").GetInt32();
            string equipped = root.GetProperty("equipped_skin_id").GetString() ?? PieceSkinCatalog.ClassicId;
            var owned = root.GetProperty("owned_skins").Deserialize<List<string>>(jsonOptions) ?? new List<string>();

            SessionService.Instance.UpdateCoins(coins);
            InventoryService.Instance.ApplyServerState(tokens, owned, equipped);

            var rElem = root.GetProperty("reward");
            bool isSkin = rElem.GetProperty("is_skin").GetBoolean();
            string? skinId = rElem.TryGetProperty("skin_id", out var sid) && sid.ValueKind == JsonValueKind.String
                ? sid.GetString()
                : null;
            bool isDup = rElem.GetProperty("is_duplicate").GetBoolean();
            int granted = rElem.GetProperty("tokens_granted").GetInt32();

            return new LootboxReward
            {
                IsSkin = isSkin,
                Skin = !string.IsNullOrEmpty(skinId) ? PieceSkinCatalog.GetById(skinId) : null,
                IsDuplicate = isDup,
                TokensGranted = granted
            };
        }
        catch (Exception ex)
        {
            LastError = $"Không kết nối được máy chủ: {ex.Message}";
            return null;
        }
    }

    public async Task<bool> EquipSkinAsync(string skinId)
    {
        LastError = null;
        try
        {
            var payload = new { skin_id = skinId };
            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var req = CreateRequest(HttpMethod.Post, "shop/equip-skin", content);
            using var res = await _client.SendAsync(req);
            var body = await res.Content.ReadAsStringAsync();

            if (!res.IsSuccessStatusCode)
            {
                LastError = ExtractApiError(body, $"Không thể trang bị skin (HTTP {(int)res.StatusCode}).");
                return false;
            }

            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            string equipped = root.GetProperty("equipped_skin_id").GetString() ?? PieceSkinCatalog.ClassicId;
            var owned = root.GetProperty("owned_skins").Deserialize<List<string>>(jsonOptions) ?? new List<string>();
            InventoryService.Instance.ApplyServerState(InventoryService.Instance.Tokens, owned, equipped);
            return true;
        }
        catch (Exception ex)
        {
            LastError = $"Không kết nối được máy chủ: {ex.Message}";
            return false;
        }
    }

    public async Task<bool> BuySkinWithTokensAsync(string skinId)
    {
        LastError = null;
        try
        {
            var payload = new { skin_id = skinId };
            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var req = CreateRequest(HttpMethod.Post, "shop/buy-skin", content);
            using var res = await _client.SendAsync(req);
            var body = await res.Content.ReadAsStringAsync();

            if (!res.IsSuccessStatusCode)
            {
                LastError = ExtractApiError(body, $"Không thể đổi skin (HTTP {(int)res.StatusCode}).");
                return false;
            }

            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            int tokens = root.GetProperty("tokens").GetInt32();
            string equipped = root.GetProperty("equipped_skin_id").GetString() ?? PieceSkinCatalog.ClassicId;
            var owned = root.GetProperty("owned_skins").Deserialize<List<string>>(jsonOptions) ?? new List<string>();
            InventoryService.Instance.ApplyServerState(tokens, owned, equipped);
            return true;
        }
        catch (Exception ex)
        {
            LastError = $"Không kết nối được máy chủ: {ex.Message}";
            return false;
        }
    }

    public async Task<UserModel?> SelectPresetAvatarAsync(string avatarId)
    {
        LastError = null;
        try
        {
            var payload = new { avatar_id = avatarId };
            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var req = CreateRequest(HttpMethod.Post, "profile/avatar", content);
            using var res = await _client.SendAsync(req);
            var body = await res.Content.ReadAsStringAsync();

            if (!res.IsSuccessStatusCode)
            {
                LastError = ExtractApiError(body, $"Không thể cập nhật avatar (HTTP {(int)res.StatusCode}).");
                return null;
            }

            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("user", out var userElem))
            {
                var user = userElem.Deserialize<UserModel>(jsonOptions);
                if (user != null)
                {
                    SessionService.Instance.SetCurrentUser(user, SessionService.Instance.Token);
                    return user;
                }
            }

            LastError = "Máy chủ không trả về thông tin người dùng.";
            return null;
        }
        catch (Exception ex)
        {
            LastError = $"Không kết nối được máy chủ: {ex.Message}";
            return null;
        }
    }

    public async Task<UserModel?> UploadAvatarAsync(byte[] pngBytes, string fileName = "avatar.png")
    {
        LastError = null;
        try
        {
            using var form = new MultipartFormDataContent();
            using var fileContent = new ByteArrayContent(pngBytes);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(fileContent, "file", fileName);

            using var req = CreateRequest(HttpMethod.Post, "profile/avatar/upload", form);
            using var res = await _client.SendAsync(req);
            var body = await res.Content.ReadAsStringAsync();

            if (!res.IsSuccessStatusCode)
            {
                LastError = ExtractApiError(body, $"Không thể tải ảnh đại diện lên (HTTP {(int)res.StatusCode}).");
                return null;
            }

            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("user", out var userElem))
            {
                var user = userElem.Deserialize<UserModel>(jsonOptions);
                if (user != null)
                {
                    SessionService.Instance.SetCurrentUser(user, SessionService.Instance.Token);
                    return user;
                }
            }

            LastError = "Máy chủ không trả về thông tin người dùng.";
            return null;
        }
        catch (Exception ex)
        {
            LastError = $"Không kết nối được máy chủ: {ex.Message}";
            return null;
        }
    }

    private static string ExtractApiError(string body, string fallback)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out var err) && err.ValueKind == JsonValueKind.String)
                return err.GetString() ?? fallback;
            if (doc.RootElement.TryGetProperty("message", out var msg) && msg.ValueKind == JsonValueKind.String)
                return msg.GetString() ?? fallback;
        }
        catch { }
        return fallback;
    }
}
