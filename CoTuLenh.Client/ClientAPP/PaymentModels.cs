using System.Text.Json.Serialization;

namespace ClientAPP;

// Server trả về khi tạo đơn: POST /api/payment/create
public class PaymentOrderModel
{
    [JsonPropertyName("code")]
    public string Code { get; set; } = "";        

    [JsonPropertyName("amount")]
    public int Amount { get; set; }                

    [JsonPropertyName("coins")]
    public int Coins { get; set; }                  

    [JsonPropertyName("bank")]
    public string Bank { get; set; } = "";

    [JsonPropertyName("account")]
    public string Account { get; set; } = "";

    [JsonPropertyName("content")]
    public string Content { get; set; } = "";       

    [JsonPropertyName("qr_url")]
    public string QrUrl { get; set; } = "";

    [JsonPropertyName("expires_at")]
    public DateTime ExpiresAt { get; set; }         
}

public class PaymentSuccessEvent
{
    [JsonPropertyName("code")]
    public string Code { get; set; } = "";

    [JsonPropertyName("coins_added")]
    public int CoinsAdded { get; set; }

    [JsonPropertyName("coins")]
    public int Coins { get; set; }                  
}

public class PaymentHistoryItem
{
    [JsonPropertyName("code")]
    public string Code { get; set; } = "";

    [JsonPropertyName("amount")]
    public int Amount { get; set; }

    [JsonPropertyName("coins")]
    public int Coins { get; set; }

    [JsonPropertyName("paid_at")]
    public DateTime PaidAt { get; set; }
}