using System.Windows.Forms;

namespace ClientAPP;

public partial class LeaderboardForm : BaseForm
{
    private List<UserModel> users = new();

    public LeaderboardForm()
    {
        InitializeComponent();
        this.Load += LeaderboardForm_Load;
        this.FormClosed += LeaderboardForm_FormClosed;
    }

    private async void LeaderboardForm_Load(object? sender, EventArgs e)
    {
        SetupColumns();
        RealtimeService.Instance.OnLeaderboardUpdated += RealtimeService_OnLeaderboardUpdated;
        await LoadDataAsync();
        _ = RealtimeService.Instance.ConnectAsync();
    }

    private void LeaderboardForm_FormClosed(object? sender, FormClosedEventArgs e)
    {
        RealtimeService.Instance.OnLeaderboardUpdated -= RealtimeService_OnLeaderboardUpdated;
    }

    private void RealtimeService_OnLeaderboardUpdated(List<UserModel> updatedUsers)
    {
        if (this.IsDisposed || !this.IsHandleCreated) return;

        this.Invoke(() =>
        {
            users = updatedUsers;
            DisplayList();
        });
    }

    private void SetupColumns()
    {
        dgvLeaderboard.Columns.Clear();
        dgvLeaderboard.Columns.Add("Rank", "Hạng");
        dgvLeaderboard.Columns.Add("Username", "Kỳ thủ");
        dgvLeaderboard.Columns.Add("Tier", "Quân hàm");
        dgvLeaderboard.Columns.Add("Elo", "Điểm ELO");
        dgvLeaderboard.Columns.Add("Wins", "Trận thắng");
        dgvLeaderboard.Columns.Add("WinRate", "Tỉ lệ thắng");

        dgvLeaderboard.Columns[0].Width = 65;
    }

    private async Task LoadDataAsync()
    {
        ShowLoading(true);
        users = await GameApiService.Instance.GetLeaderboardAsync();
        ShowLoading(false);

        DisplayList();
    }

    private void DisplayList()
    {
        dgvLeaderboard.Rows.Clear();

        if (cmbSort.SelectedIndex == 0)
        {
            users = users.OrderByDescending(u => u.EloRating).ToList();
        }
        else
        {
            users = users.OrderByDescending(u => u.Wins).ToList();
        }

        var elitesByElo = users.Where(u => u.EloRating >= 1451).OrderByDescending(u => u.EloRating).ToList();

        int rank = 1;
        foreach (var u in users)
        {
            string rankStr = rank <= 3 ? $"#{rank}" : $" {rank}";
            int eliteIdx = elitesByElo.FindIndex(x => x.Id == u.Id && x.Username == u.Username);
            int? elitePos = (eliteIdx >= 0 && eliteIdx < 10) ? eliteIdx + 1 : null;
            var rankInfo = RankSystem.Resolve(u.EloRating, elitePos);

            int rowIdx = dgvLeaderboard.Rows.Add(
                rankStr,
                u.Username,
                rankInfo.DisplayName,
                u.EloRating,
                $"{u.Wins} trận",
                $"{u.WinRate}%"
            );

            if (rank <= 3)
            {
                Color medalColor = rank switch
                {
                    1 => Color.FromArgb(245, 204, 72),
                    2 => Color.FromArgb(210, 218, 226),
                    _ => Color.FromArgb(214, 152, 92)
                };
                var row = dgvLeaderboard.Rows[rowIdx];
                row.DefaultCellStyle.ForeColor = medalColor;
                row.DefaultCellStyle.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            }
            rank++;
        }

        var me = SessionService.Instance.CurrentUser;
        if (me != null)
        {
            lblMyRank.Text = $"Vị trí của bạn ({me.Username}): ELO {me.EloRating} | {me.Wins} Thắng - {me.Losses} Thua - {me.Draws} Hòa";
        }
    }

    private void cmbSort_SelectedIndexChanged(object? sender, EventArgs e)
    {
        DisplayList();
    }

    private async void btnRefresh_Click(object? sender, EventArgs e)
    {
        await LoadDataAsync();
    }
}
