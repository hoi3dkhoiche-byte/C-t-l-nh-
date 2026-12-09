using System.Drawing;
using System.Text.Json;

namespace ClientAPP;

public enum PieceSkinRarity
{
    Common,
    Rare,
    Epic,
    Legendary
}

public sealed class PieceSkinDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public PieceSkinRarity Rarity { get; init; }
    public int TokenCost { get; init; }

    public Color RarityColor => Rarity switch
    {
        PieceSkinRarity.Rare => Color.FromArgb(96, 175, 245),
        PieceSkinRarity.Epic => Color.FromArgb(192, 132, 252),
        PieceSkinRarity.Legendary => Color.FromArgb(245, 194, 66),
        _ => Color.FromArgb(175, 184, 192)
    };

    public string RarityLabel => Rarity switch
    {
        PieceSkinRarity.Rare => "HIẾM",
        PieceSkinRarity.Epic => "SỬ THI",
        PieceSkinRarity.Legendary => "HUYỀN THOẠI",
        _ => "CƠ BẢN"
    };
}

public static class PieceSkinCatalog
{
    public const string ClassicId = "classic";
    public const string CamoTacticalId = "camo_tactical";
    public const string IroncladGoldId = "ironclad_gold";
    public const string ObsidianNeonId = "obsidian_neon";

    public static readonly IReadOnlyList<PieceSkinDef> All = new[]
    {
        new PieceSkinDef
        {
            Id = ClassicId,
            Name = "Quân Chuẩn",
            Description = "Thiết kế quân cờ tròn truyền thống với viền kim loại cổ điển.",
            Rarity = PieceSkinRarity.Common,
            TokenCost = 0
        },
        new PieceSkinDef
        {
            Id = CamoTacticalId,
            Name = "Ngụy Trang Chiến Dịch",
            Description = "Khối lục giác dã chiến phủ sơn mờ olive/slate cùng vạch chiến thuật.",
            Rarity = PieceSkinRarity.Rare,
            TokenCost = 150
        },
        new PieceSkinDef
        {
            Id = IroncladGoldId,
            Name = "Thiết Giáp Hoàng Kim",
            Description = "Khối bát giác bọc thép rèn, đinh tán góc và viền kép vàng đồng.",
            Rarity = PieceSkinRarity.Epic,
            TokenCost = 300
        },
        new PieceSkinDef
        {
            Id = ObsidianNeonId,
            Name = "Bóng Đêm Hắc Diện",
            Description = "Bát giác đá hắc diện vát cạnh với lõi năng lượng phát sáng.",
            Rarity = PieceSkinRarity.Legendary,
            TokenCost = 500
        }
    };

    public static PieceSkinDef GetById(string? id)
        => All.FirstOrDefault(s => s.Id == id) ?? All[0];
}

public sealed class InventoryService
{
    private static readonly Lazy<InventoryService> _instance = new(() => Load());
    public static InventoryService Instance => _instance.Value;

    private static readonly string InventoryPath = Path.Combine(AppContext.BaseDirectory, "inventory.json");

    public int Tokens { get; private set; }
    public string EquippedSkinId { get; private set; } = PieceSkinCatalog.ClassicId;
    public HashSet<string> OwnedSkinIds { get; private set; } = new() { PieceSkinCatalog.ClassicId };

    public event Action? OnInventoryChanged;

    private sealed class InventoryDto
    {
        public int Tokens { get; set; }
        public string EquippedSkinId { get; set; } = PieceSkinCatalog.ClassicId;
        public List<string> OwnedSkinIds { get; set; } = new() { PieceSkinCatalog.ClassicId };
    }

    private static InventoryService Load()
    {
        var inv = new InventoryService();
        try
        {
            if (File.Exists(InventoryPath))
            {
                string json = File.ReadAllText(InventoryPath);
                var dto = JsonSerializer.Deserialize<InventoryDto>(json);
                if (dto != null)
                {
                    inv.Tokens = Math.Max(0, dto.Tokens);
                    inv.OwnedSkinIds = new HashSet<string>(dto.OwnedSkinIds ?? new List<string>());
                    inv.OwnedSkinIds.Add(PieceSkinCatalog.ClassicId);
                    inv.EquippedSkinId = inv.OwnedSkinIds.Contains(dto.EquippedSkinId)
                        ? dto.EquippedSkinId
                        : PieceSkinCatalog.ClassicId;
                }
            }
        }
        catch
        {
            // Fallback to default inventory
        }
        return inv;
    }

    public bool IsOwned(string skinId) => OwnedSkinIds.Contains(skinId);

    public void EquipSkin(string skinId)
    {
        if (!OwnedSkinIds.Contains(skinId)) return;
        EquippedSkinId = skinId;
        Save();
    }

    public void UnlockSkin(string skinId)
    {
        OwnedSkinIds.Add(skinId);
        Save();
    }

    public void AddTokens(int amount)
    {
        if (amount <= 0) return;
        Tokens += amount;
        Save();
    }

    public bool TryBuySkinWithTokens(string skinId)
    {
        var skin = PieceSkinCatalog.GetById(skinId);
        if (OwnedSkinIds.Contains(skin.Id) || Tokens < skin.TokenCost)
            return false;

        Tokens -= skin.TokenCost;
        OwnedSkinIds.Add(skin.Id);
        EquippedSkinId = skin.Id;
        Save();
        return true;
    }

    public void Save()
    {
        try
        {
            var dto = new InventoryDto
            {
                Tokens = Tokens,
                EquippedSkinId = EquippedSkinId,
                OwnedSkinIds = OwnedSkinIds.ToList()
            };
            string json = JsonSerializer.Serialize(dto, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(InventoryPath, json);
        }
        catch
        {
            // Ignore write errors
        }
        OnInventoryChanged?.Invoke();
    }
}

public sealed class LootboxDef
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Subtitle { get; init; } = "";
    public int PriceCoins { get; init; }
    public int SkinChancePercent { get; init; }
    public int RareWeight { get; init; }
    public int EpicWeight { get; init; }
    public int LegendaryWeight { get; init; }
    public int MinTokens { get; init; }
    public int MaxTokens { get; init; }
    public Color AccentColor { get; init; }
}

public sealed class LootboxReward
{
    public bool IsSkin { get; init; }
    public PieceSkinDef? Skin { get; init; }
    public bool IsDuplicate { get; init; }
    public int TokensGranted { get; init; }
}

public static class LootboxCatalog
{
    private static readonly Random _rng = new();

    public static readonly IReadOnlyList<LootboxDef> All = new[]
    {
        new LootboxDef
        {
            Id = "supply_crate",
            Name = "HÒM TIẾP TẾ",
            Subtitle = "Trang bị cơ bản tiền tuyến",
            PriceCoins = 2000,
            SkinChancePercent = 20,
            RareWeight = 14,
            EpicWeight = 5,
            LegendaryWeight = 1,
            MinTokens = 10,
            MaxTokens = 45,
            AccentColor = Color.FromArgb(142, 186, 118)
        },
        new LootboxDef
        {
            Id = "tactical_crate",
            Name = "HÒM CHIẾN THUẬT",
            Subtitle = "Cơ hội cao mở khóa skin Sử Thi",
            PriceCoins = 5000,
            SkinChancePercent = 45,
            RareWeight = 22,
            EpicWeight = 17,
            LegendaryWeight = 6,
            MinTokens = 40,
            MaxTokens = 110,
            AccentColor = Color.FromArgb(96, 175, 245)
        },
        new LootboxDef
        {
            Id = "commander_vault",
            Name = "HÒM TƯ LỆNH",
            Subtitle = "Tỉ lệ skin cực cao & nhiều Token",
            PriceCoins = 12000,
            SkinChancePercent = 80,
            RareWeight = 20,
            EpicWeight = 38,
            LegendaryWeight = 22,
            MinTokens = 120,
            MaxTokens = 260,
            AccentColor = Color.FromArgb(234, 194, 88)
        }
    };

    public static LootboxReward Roll(LootboxDef box)
    {
        int roll = _rng.Next(100);
        if (roll < box.SkinChancePercent)
        {
            int totalW = Math.Max(1, box.RareWeight + box.EpicWeight + box.LegendaryWeight);
            int r = _rng.Next(totalW);
            PieceSkinRarity rarity = r < box.RareWeight
                ? PieceSkinRarity.Rare
                : (r < box.RareWeight + box.EpicWeight ? PieceSkinRarity.Epic : PieceSkinRarity.Legendary);

            var pool = PieceSkinCatalog.All.Where(s => s.Rarity == rarity).ToList();
            if (pool.Count == 0) pool = PieceSkinCatalog.All.Where(s => s.Id != PieceSkinCatalog.ClassicId).ToList();
            var picked = pool[_rng.Next(pool.Count)];

            if (InventoryService.Instance.IsOwned(picked.Id))
            {
                int bonusTokens = picked.Rarity switch
                {
                    PieceSkinRarity.Legendary => 180,
                    PieceSkinRarity.Epic => 90,
                    _ => 40
                };
                InventoryService.Instance.AddTokens(bonusTokens);
                return new LootboxReward
                {
                    IsSkin = true,
                    Skin = picked,
                    IsDuplicate = true,
                    TokensGranted = bonusTokens
                };
            }

            InventoryService.Instance.UnlockSkin(picked.Id);
            return new LootboxReward
            {
                IsSkin = true,
                Skin = picked,
                IsDuplicate = false,
                TokensGranted = 0
            };
        }

        int tokens = _rng.Next(box.MinTokens, box.MaxTokens + 1);
        InventoryService.Instance.AddTokens(tokens);
        return new LootboxReward
        {
            IsSkin = false,
            Skin = null,
            IsDuplicate = false,
            TokensGranted = tokens
        };
    }
}

