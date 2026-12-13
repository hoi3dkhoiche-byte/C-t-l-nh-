using System.Windows.Forms;

namespace ClientAPP;

public partial class GamePlayForm : BaseForm
{
    private const int DefaultPlayerTimeSeconds = 18 * 60;
    private const int DefaultMatchSeconds = 30 * 60;

    private readonly RoomModel _room;
    private readonly bool _isOnline;
    private readonly string _myColor;
    private readonly List<ServerPieceDto>? _initialServerBoard;
    private readonly string _initialTurn;

    private int moveCount = 1;
    private int _lastMoveNumber = 0;
    private long _lastServerRevision = -1;
    private bool _waitingForResync = false;
    private int redRemainingSeconds = DefaultPlayerTimeSeconds;
    private int blueRemainingSeconds = DefaultPlayerTimeSeconds;
    private int totalMatchSeconds = DefaultMatchSeconds; // Giới hạn tổng ván đấu: 30 phút (1800 giây)
    private bool isBotEnabled = false;
    private bool _matchFinished = false;
    private bool _drawOfferPending = false;
    private Button? btnToggleBot;
    private Label? lblMatchTimer;

    public GamePlayForm(
        RoomModel room,
        bool isOnline = false,
        string myColor = "red",
        List<ServerPieceDto>? initialBoard = null,
        string initialTurn = "red",
        int initialMoveCount = 1,
        int? initialRedRemainingSeconds = null,
        int? initialBlueRemainingSeconds = null,
        int? initialMatchRemainingSeconds = null,
        long initialRevision = -1,
        string? redSkinId = null,
        string? blueSkinId = null)
    {
        _room = room;
        _isOnline = isOnline;
        _myColor = myColor;
        _initialServerBoard = initialBoard;
        _initialTurn = initialTurn;
        redRemainingSeconds = initialRedRemainingSeconds.HasValue && initialRedRemainingSeconds.Value >= 0
            ? initialRedRemainingSeconds.Value
            : DefaultPlayerTimeSeconds;
        blueRemainingSeconds = initialBlueRemainingSeconds.HasValue && initialBlueRemainingSeconds.Value >= 0
            ? initialBlueRemainingSeconds.Value
            : DefaultPlayerTimeSeconds;
        totalMatchSeconds = initialMatchRemainingSeconds.HasValue && initialMatchRemainingSeconds.Value >= 0
            ? initialMatchRemainingSeconds.Value
            : DefaultMatchSeconds;
        moveCount = Math.Max(1, initialMoveCount);
        _lastMoveNumber = Math.Max(0, moveCount - 1);
        _lastServerRevision = initialRevision;

        InitializeComponent();
        this.Load += GamePlayForm_Load;
        this.FormClosed += GamePlayForm_FormClosed;
        this.Resize += (_, _) => LayoutSidePanels();
        pnlRight.Resize += (_, _) => LayoutRightPanelControls();

        board.IsOnlineMode = _isOnline;
        board.PlayerSide = _myColor;
        if (_isOnline)
        {
            board.RedSkinId = !string.IsNullOrWhiteSpace(redSkinId)
                ? redSkinId
                : (_myColor == "red" ? InventoryService.Instance.EquippedSkinId : PieceSkinCatalog.ClassicId);
            board.BlueSkinId = !string.IsNullOrWhiteSpace(blueSkinId)
                ? blueSkinId
                : (_myColor == "blue" ? InventoryService.Instance.EquippedSkinId : PieceSkinCatalog.ClassicId);
        }
        else
        {
            board.RedSkinId = InventoryService.Instance.EquippedSkinId;
            board.BlueSkinId = PieceSkinCatalog.ClassicId;
        }

        board.OnPieceMoved += Board_OnPieceMoved;
        board.OnFreeAntiAirStrike += Board_OnFreeAntiAirStrike;
        board.OnMoveRequested += Board_OnMoveRequested;
        board.OnFireRingInspected += Board_OnFireRingInspected;
        board.OnDeploymentStateChanged += Board_OnDeploymentStateChanged;

        gameTimer.Interval = 1000;
        gameTimer.Tick += GameTimer_Tick;
    }

    private void GamePlayForm_Load(object? sender, EventArgs e)
    {
        BgmService.Stop();
        SfxService.PlayBattleStart();
        LobbyForm.ActiveInstance?.LockForBattle(this);
        var me = SessionService.Instance.CurrentUser;
        if (_isOnline && me != null && !RankProgressionTracker.HasPending)
        {
            RankProgressionTracker.OnMatchStarted(RankSystem.Resolve(me.EloRating));
        }

        // Đồng hồ giới hạn tổng trận đấu 30 phút (áp dụng cho cả Online và Offline)
        lblMatchTimer = new Label
        {
            Text = $"TỔNG VÁN: {Math.Max(0, totalMatchSeconds) / 60:D2}:{Math.Max(0, totalMatchSeconds) % 60:D2}",
            Location = new Point(10, 602),
            Size = new Size(240, 28),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = BattlefieldTheme.BgPanel,
            ForeColor = BattlefieldTheme.AccentBrass,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold)
        };
        pnlRight.Controls.Add(lblMatchTimer);

        if (_isOnline)
        {
            this.Text = $"Cờ Tư Lệnh Online - Phòng {_room.RoomCode} ({(_myColor == "red" ? "PHE ĐỎ" : "PHE XANH")})";

            // Nạp bàn cờ chuẩn từ Server và đăng ký nhận sự kiện Realtime (gồm cả Chat trong trận)
            board.LoadBoardFromServer(_initialServerBoard, _initialTurn);
            board.InputEnabled = RealtimeService.Instance.IsConnected;
            SubscribeOnlineEvents();

            AddChatLine($"[Hệ thống] Trận đấu LAN/Online phòng {_room.RoomCode} bắt đầu!");
            AddChatLine($"[Hệ thống] Bạn cầm quân {(_myColor == "red" ? "PHE ĐỎ (Nửa dưới Y=0..4)" : "PHE XANH (Y=7..11 - Bàn cờ đã xoay về phía bạn)")}.");
            AddChatLine("[Hệ thống] Mỗi bên có tổng 18 phút suy nghĩ; sau 30 phút trận đấu tự kết thúc và phân định thắng thua bằng cộng điểm quân.");
        }
        else
        {
            // Nút chuyển đổi chế độ Bot / Tự cầm 2 bên khi tập luyện Offline
            btnToggleBot = new Button
            {
                Text = isBotEnabled ? "Bot: ĐANG BẬT" : "Chế độ: TỰ CẦM 2 BÊN",
                Location = new Point(10, 635),
                Size = new Size(240, 36),
                BackColor = isBotEnabled ? BattlefieldTheme.AccentOlive : BattlefieldTheme.AccentSteelBtn,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold)
            };
            TacticalIcons.ApplyButtonIcon(btnToggleBot, isBotEnabled ? TacticalIcons.Bot : TacticalIcons.User);
            btnToggleBot.Click += (s, ev) =>
            {
                isBotEnabled = !isBotEnabled;
                btnToggleBot.Text = isBotEnabled ? "Bot: ĐANG BẬT" : "Chế độ: TỰ CẦM 2 BÊN";
                btnToggleBot.BackColor = isBotEnabled ? BattlefieldTheme.AccentOlive : BattlefieldTheme.AccentSteelBtn;
                btnToggleBot.Image = isBotEnabled ? TacticalIcons.Bot : TacticalIcons.User;
                AddChatLine(isBotEnabled ? "[Hệ thống] Đã BẬT Bot tự đánh cho phe Xanh." : "[Hệ thống] Đã TẮT Bot (Bạn tự điều khiển cả 2 bên).");
                if (isBotEnabled && board.CurrentTurn == "blue" && !board.IsInDeployment)
                {
                    SimulateOpponentMove();
                }
            };
            pnlRight.Controls.Add(btnToggleBot);

            AddChatLine("[Hệ thống] Trận đấu Cờ Tư Lệnh bắt đầu! (18 phút/bên - Giới hạn 30 phút)");
            AddChatLine("[Hệ thống] Điều kiện thắng: Diệt Tư lệnh đối phương, đối phương hết 18 phút, hoặc hơn tổng điểm quân sau 30 phút.");
            AddChatLine("[Hệ thống] Lượt đầu tiên: PHE ĐỎ");
        }

        btnEndDeployment.Click += async (s, ev) =>
        {
            if (_isOnline)
            {
                try
                {
                    await RealtimeService.Instance.EndDeploymentAsync();
                }
                catch (Exception ex)
                {
                    AddChatLine($"[Hệ thống] Không kết thúc được dàn trận: {ex.Message}");
                }
                return;
            }

            board.EndDeployment();
            UpdateTimerLabels();
            UpdateTurnDisplay();
            UpdateScores();
            AddChatLine("[Dàn trận] Đã kết thúc nước đi dàn trận, chuyển lượt.");
            TriggerBotIfNeeded();
        };

        btnUndoDeployment.Click += async (s, ev) =>
        {
            if (_isOnline)
            {
                try
                {
                    await RealtimeService.Instance.UndoDeploymentAsync();
                }
                catch (Exception ex)
                {
                    AddChatLine($"[Hệ thống] Không hoàn tác được dàn trận: {ex.Message}");
                }
                return;
            }

            board.UndoDeploymentStep();
            UpdateScores();
            AddChatLine("[Dàn trận] Đã hoàn tác bước dàn trận.");
        };

        BattlefieldTheme.MarkCustomSfx(btnSurrender);
        BattlefieldTheme.MarkCustomSfx(btnLeave);

        ApplyResponsiveWindowSize();
        LayoutSidePanels();
        UpdatePlayerPanels();
        UpdateTurnDisplay();
        UpdateScores();
        UpdateTimerLabels();
        gameTimer.Start();
    }

    private void ApplyResponsiveWindowSize()
    {
        var wa = Screen.FromControl(this).WorkingArea;
        int targetW = Math.Min(wa.Width, Math.Clamp((int)(wa.Width * 0.92), 840, 1400));
        int targetH = Math.Min(wa.Height, Math.Clamp((int)(wa.Height * 0.94), 560, 960));
        Size = new Size(targetW, targetH);
        Location = new Point(
            wa.Left + Math.Max(0, (wa.Width - Width) / 2),
            wa.Top + Math.Max(0, (wa.Height - Height) / 2));
    }

    private void LayoutSidePanels()
    {
        if (ClientSize.Width <= 0 || ClientSize.Height <= 0 || WindowState == FormWindowState.Minimized) return;

        int sideW = Math.Clamp((int)(ClientSize.Width * 0.215f), 205, 285);
        pnlLeft.Width = sideW;
        pnlRight.Width = sideW;

        int leftInnerW = Math.Max(150, pnlLeft.ClientSize.Width - 18);
        lblDeploymentInfo.Width = leftInnerW;
        btnEndDeployment.Width = leftInnerW;
        btnUndoDeployment.Width = leftInnerW;

        LayoutRightPanelControls();
    }

    private void LayoutRightPanelControls()
    {
        if (pnlRight.ClientSize.Width <= 0 || pnlRight.ClientSize.Height <= 0) return;

        int pad = 10;
        int innerW = Math.Max(150, pnlRight.ClientSize.Width - pad * 2);
        int bottomY = pnlRight.ClientSize.Height - pad;

        if (btnToggleBot != null)
        {
            btnToggleBot.SetBounds(pad, bottomY - 34, innerW, 34);
            bottomY -= 38;
        }
        if (lblMatchTimer != null)
        {
            lblMatchTimer.SetBounds(pad, bottomY - 26, innerW, 26);
            bottomY -= 32;
        }

        btnLeave.SetBounds(pad, bottomY - 34, innerW, 34);
        bottomY -= 40;

        int halfW = (innerW - 8) / 2;
        btnDraw.SetBounds(pad, bottomY - 34, halfW, 34);
        btnSurrender.SetBounds(pad + halfW + 8, bottomY - 34, innerW - halfW - 8, 34);
        bottomY -= 42;

        int sendW = 58;
        int chatInputH = 26;
        int chatInputY = bottomY - chatInputH;
        txtChat.SetBounds(pad, chatInputY, Math.Max(80, innerW - sendW - 6), chatInputH);
        btnSend.SetBounds(pad + innerW - sendW, chatInputY - 1, sendW, 28);

        int topY = pad;
        int availableListSpace = Math.Max(150, chatInputY - 8 - topY);
        int titleH = 20;
        int gap = 8;
        int listTotalH = Math.Max(96, availableListSpace - titleH * 2 - gap * 3);
        int logH = Math.Max(48, (int)(listTotalH * 0.52f));
        int chatH = Math.Max(48, listTotalH - logH);

        lblLogTitle.Location = new Point(pad, topY);
        lstMoveLog.SetBounds(pad, topY + titleH + 2, innerW, logH);

        int chatTitleY = lstMoveLog.Bottom + gap;
        lblChatTitle.Location = new Point(pad, chatTitleY);
        lstChat.SetBounds(pad, chatTitleY + titleH + 2, innerW, chatH);
    }

    private static void ReturnToLobbyWindow()
    {
        SfxService.StopMatchResultAudio();
        var lobby = LobbyForm.ActiveInstance;
        if (lobby != null)
        {
            lobby.UnlockFromBattle();
        }
        else
        {
            LobbyForm.ShowOrActivate(refreshState: true);
        }
    }

    private void SubscribeOnlineEvents()
    {
        var rt = RealtimeService.Instance;
        rt.OnConnected += HandleSocketConnected;
        rt.OnDisconnected += HandleSocketDisconnected;
        rt.OnMoveMade += HandleServerMoveMade;
        rt.OnMoveRejected += HandleServerMoveRejected;
        rt.OnDeploymentUpdated += HandleServerDeploymentUpdated;
        rt.OnDrawOffered += HandleServerDrawOffered;
        rt.OnDrawDeclined += HandleServerDrawDeclined;
        rt.OnOpponentDisconnected += HandleOpponentDisconnected;
        rt.OnPlayerReconnected += HandlePlayerReconnected;
        rt.OnRoomJoined += HandleRoomRejoinedResync;
        rt.OnGameOver += HandleServerGameOver;
        rt.OnSocketError += HandleSocketError;
        rt.OnChatMessage += HandleChatMessage;
        rt.OnChatRejected += HandleChatRejected;
    }

    private void UnsubscribeOnlineEvents()
    {
        var rt = RealtimeService.Instance;
        rt.OnConnected -= HandleSocketConnected;
        rt.OnDisconnected -= HandleSocketDisconnected;
        rt.OnMoveMade -= HandleServerMoveMade;
        rt.OnMoveRejected -= HandleServerMoveRejected;
        rt.OnDeploymentUpdated -= HandleServerDeploymentUpdated;
        rt.OnDrawOffered -= HandleServerDrawOffered;
        rt.OnDrawDeclined -= HandleServerDrawDeclined;
        rt.OnOpponentDisconnected -= HandleOpponentDisconnected;
        rt.OnPlayerReconnected -= HandlePlayerReconnected;
        rt.OnRoomJoined -= HandleRoomRejoinedResync;
        rt.OnGameOver -= HandleServerGameOver;
        rt.OnSocketError -= HandleSocketError;
        rt.OnChatMessage -= HandleChatMessage;
        rt.OnChatRejected -= HandleChatRejected;
    }

    private void RunOnUi(Action action)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            try { BeginInvoke(action); } catch { }
        }
        else
        {
            action();
        }
    }

    private void AddChatLine(string line)
    {
        lstChat.Items.Add(line);
        lstChat.TopIndex = lstChat.Items.Count - 1;
    }

    private void HandleChatMessage(ChatMessageModel msg)
    {
        RunOnUi(() => AddChatLine($"[{msg.Username}]: {msg.Message}"));
    }

    private void HandleChatRejected(string reasonText)
    {
        RunOnUi(() =>
        {
            SfxService.PlayError();
            AddChatLine($"[Hệ thống] {reasonText}");
        });
    }

    private async void Board_OnMoveRequested(MoveRequest request)
    {
        try
        {
            await RealtimeService.Instance.MakeMoveAsync(request);
        }
        catch (Exception ex)
        {
            RunOnUi(() =>
            {
                board.ClearMoveSelection();
                board.InputEnabled = RealtimeService.Instance.IsConnected && !_matchFinished && !_waitingForResync;
                AddChatLine($"[Hệ thống] Không gửi được nước đi: {ex.Message}");
            });
        }
    }

    private void HandleSocketDisconnected()
    {
        RunOnUi(() =>
        {
            if (_matchFinished) return;
            _waitingForResync = true;
            board.InputEnabled = false;
            board.ClearMoveSelection();
            AddChatLine("[Hệ thống] Mất kết nối máy chủ. Đang tự động kết nối lại...");
        });
    }

    private void HandleSocketConnected()
    {
        RunOnUi(() =>
        {
            if (!_matchFinished)
            {
                AddChatLine("[Hệ thống] 🔄 Đã kết nối lại máy chủ, đang đồng bộ thế cờ...");
            }
        });
    }

    private bool TryApplyAuthoritativeSnapshot(ResyncGameDto? snapshot)
    {
        if (snapshot == null) return false;
        if (snapshot.Revision >= 0 && snapshot.Revision < _lastServerRevision) return false;

        board.LoadBoardFromServer(snapshot.Board, snapshot.Turn, snapshot.DeploymentPending, snapshot.CanUndoDeployment);
        redRemainingSeconds = Math.Max(0, snapshot.RedRemainingSeconds);
        blueRemainingSeconds = Math.Max(0, snapshot.BlueRemainingSeconds);
        totalMatchSeconds = Math.Max(0, snapshot.MatchRemainingSeconds);
        _lastMoveNumber = snapshot.MoveCount;
        moveCount = _lastMoveNumber + 1;
        if (snapshot.Revision >= 0) _lastServerRevision = snapshot.Revision;
        return true;
    }

    private void HandleServerMoveMade(MoveMadeEvent ev)
    {
        RunOnUi(() =>
        {
            board.CancelAnimationAndFlush();

            var m = ev.Move;
            if (m.No > 0 && m.No <= _lastMoveNumber) return;

            var preMovePiece = board.Pieces.FirstOrDefault(p => p.PieceId == m.PieceId);
            string pieceName = preMovePiece?.DisplayName ?? m.PieceId;
            PieceKind? preMoveKind = preMovePiece?.Kind;
            var capturedNames = m.Captured
                .Select(cid => board.Pieces.FirstOrDefault(p => p.PieceId == cid)?.DisplayName ?? cid)
                .ToList();

            board.PlayServerMoveAnimation(m, () =>
            {
                if (IsDisposed) return;

                if (ev.Game != null)
                {
                    if (!TryApplyAuthoritativeSnapshot(ev.Game)) return;
                }
                else
                {
                    board.ApplyServerMove(m, ev.NextTurn);
                }

                string sideLabel = m.By == "red" ? "Đỏ" : "Xanh";
                int destX = m.To.Count > 0 ? m.To[0] : 0;
                int destY = m.To.Count > 1 ? m.To[1] : 0;

                string capText = capturedNames.Count > 0
                    ? $" [Ăn: {string.Join(", ", capturedNames)}]"
                    : "";
                string downText = m.CommanderCrossDuel
                    ? " [Tư lệnh giao chiến thất bại!]"
                    : (m.AttackerDestroyed ? " [Bị phòng không bắn hạ!]" : "");
                string actionStr;
                if (m.FreeAction)
                {
                    actionStr = " Phòng không (Miễn lượt) ➔ ";
                }
                else if (m.StandShoot)
                {
                    actionStr = preMoveKind switch
                    {
                        PieceKind.AirForce => " 💣 Ném bom ➔ ",
                        PieceKind.Warship => " 🎯 Xạ kích ➔ ",
                        _ => " 🎯 Bắn tại chỗ ➔ "
                    };
                }
                else
                {
                    actionStr = " ➔ ";
                }

                int num = m.No > 0 ? m.No : moveCount++;
                _lastMoveNumber = Math.Max(_lastMoveNumber, num);
                moveCount = Math.Max(moveCount, _lastMoveNumber + 1);

                string log = $"{num}. {pieceName} ({sideLabel}){actionStr}({destX}, {destY}){capText}{downText}";
                lstMoveLog.Items.Add(log);
                lstMoveLog.TopIndex = lstMoveLog.Items.Count - 1;

                if (m.Promoted.Count > 0)
                {
                    var heroNames = m.Promoted
                        .Select(id => board.Pieces.FirstOrDefault(p => p.PieceId == id)?.DisplayName ?? id);
                    AddChatLine($"[Anh hùng] Phong Anh hùng cho: {string.Join(", ", heroNames)}");
                }

                UpdateTimerLabels();
                UpdateTurnDisplay();
                UpdateScores();
            });
        });
    }

    private void HandleServerDeploymentUpdated(DeploymentUpdatedEvent ev)
    {
        RunOnUi(() =>
        {
            board.CancelAnimationAndFlush();
            if (ev.Game != null)
            {
                if (!TryApplyAuthoritativeSnapshot(ev.Game)) return;
            }
            else if (!string.IsNullOrEmpty(ev.NextTurn))
            {
                board.SetServerTurn(ev.NextTurn);
            }

            UpdateTimerLabels();
            UpdateTurnDisplay();
            UpdateScores();

            string sideVi = ev.By == "red" ? "Phe Đỏ" : "Phe Xanh";
            if (ev.Action == "end")
            {
                AddChatLine($"[Dàn trận] {sideVi} đã kết thúc nước đi dàn trận, chuyển lượt.");
            }
            else if (ev.Action == "undo")
            {
                AddChatLine($"[Dàn trận] {sideVi} đã hoàn tác bước dàn trận.");
            }
        });
    }

    private void HandleServerMoveRejected(MoveRejectedEvent ev)
    {
        RunOnUi(() =>
        {
            SfxService.PlayError();
            board.ClearMoveSelection();
            string reasonVi = ev.Reason switch
            {
                "NOT_YOUR_TURN" => "Chưa tới lượt đi của bạn!",
                "NOT_IN_DEPLOYMENT" => "Đang trong nước đi dàn trận: chỉ được đi các quân còn lại trong cụm hoặc Kết thúc dàn trận!",
                "ILLEGAL_MOVE" => "Nước đi không hợp lệ theo luật máy chủ!",
                "OUT_OF_SYNC" => "Bàn cờ bị lệch đồng bộ! Đang tải lại trạng thái từ máy chủ...",
                "NOT_YOUR_PIECE" => "Quân cờ này không thuộc phe của bạn!",
                _ => $"Máy chủ từ chối nước đi ({ev.Reason})"
            };
            AddChatLine($"[Máy chủ] ❌ {reasonVi}");
            if (ev.Reason == "OUT_OF_SYNC")
            {
                _waitingForResync = true;
                board.InputEnabled = false;
                _ = RealtimeService.Instance.JoinRoomAsync(_room.RoomCode);
            }
        });
    }

    private void HandleServerDrawOffered(DrawOfferedEvent ev)
    {
        RunOnUi(async () =>
        {
            if (_matchFinished || IsDisposed) return;

            if (ev.By == _myColor)
            {
                _drawOfferPending = true;
                btnDraw.Enabled = false;
                btnDraw.Text = "Đang xin hòa...";
                AddChatLine("[Hệ thống] Bạn đã gửi lời đề nghị hòa. Đang chờ đối thủ phản hồi...");
                return;
            }

            string oppName = string.IsNullOrWhiteSpace(ev.Username) ? "Đối thủ" : ev.Username;
            AddChatLine($"[Hệ thống] {oppName} gửi lời đề nghị HÒA trận đấu.");
            bool accepted = Confirm($"{oppName} muốn xin HÒA ván đấu này.\nBạn có đồng ý hòa không?", "Lời đề nghị hòa");
            if (_matchFinished || IsDisposed) return;

            try
            {
                await RealtimeService.Instance.RespondDrawAsync(accepted);
            }
            catch (Exception ex)
            {
                AddChatLine($"[Hệ thống] Không gửi được phản hồi hòa: {ex.Message}");
            }
        });
    }

    private void HandleServerDrawDeclined(DrawDeclinedEvent ev)
    {
        RunOnUi(() =>
        {
            if (_matchFinished || IsDisposed) return;
            _drawOfferPending = false;
            btnDraw.Enabled = true;
            btnDraw.Text = "Xin hoà";

            if (ev.OfferedBy == _myColor)
            {
                AddChatLine("[Hệ thống] Đối thủ đã từ chối lời đề nghị hòa.");
            }
            else
            {
                AddChatLine("[Hệ thống] Đã hủy / từ chối lời đề nghị hòa.");
            }
        });
    }

    private void HandleOpponentDisconnected(OpponentDisconnectedEvent ev)
    {
        RunOnUi(() => AddChatLine($"[Hệ thống] Đối thủ bị mất kết nối mạng! Máy chủ đang giữ chỗ chờ {ev.TimeoutSeconds}s..."));
    }

    private void HandlePlayerReconnected(UserIdEvent ev)
    {
        RunOnUi(() =>
        {
            board.InputEnabled = RealtimeService.Instance.IsConnected && !_waitingForResync;
            AddChatLine("[Hệ thống] Đối thủ đã kết nối lại thành công! Trận đấu tiếp tục.");
        });
    }

    private void HandleRoomRejoinedResync(RoomJoinedEvent ev)
    {
        RunOnUi(() =>
        {
            board.CancelAnimationAndFlush();
            if (ev.Game != null)
            {
                TryApplyAuthoritativeSnapshot(ev.Game);
                _waitingForResync = false;
                board.InputEnabled = RealtimeService.Instance.IsConnected;
                UpdateTimerLabels();
                UpdateTurnDisplay();
                UpdateScores();
                AddChatLine("[Hệ thống] 🔄 Đã khôi phục và đồng bộ lại bàn cờ từ máy chủ!");
            }
        });
    }

    private void HandleSocketError(SocketErrorEvent err)
    {
        RunOnUi(() =>
        {
            SfxService.PlayError();
            AddChatLine($"[Lỗi máy chủ] {err.Message} ({err.Code})");
        });
    }

    private void HandleServerGameOver(GameOverEvent ev)
    {
        RunOnUi(async () =>
        {
            if (_matchFinished) return;
            board.CancelAnimationAndFlush();
            _matchFinished = true;
            gameTimer.Stop();
            UnsubscribeOnlineEvents();

            bool isDraw = ev.Result == "draw";
            bool isVictory = !isDraw && (
                (ev.Result == "red_win" && _myColor == "red") ||
                (ev.Result == "blue_win" && _myColor == "blue")
            );

            int myEloDelta = _myColor == "red"
                ? (ev.EloChange?.Red ?? 0)
                : (ev.EloChange?.Blue ?? 0);

            (MatchEndReason reasonKind, string reasonTitle, string reasonVi) = ev.Reason switch
            {
                "commander_captured" => (
                    MatchEndReason.CommanderCaptured,
                    "TIÊU DIỆT TƯ LỆNH",
                    isVictory
                        ? "Tư Lệnh đối phương đã bị tiêu diệt!"
                        : "Tư Lệnh phe bạn đã bị tiêu diệt!"
                ),
                "no_legal_moves" => (
                    MatchEndReason.NoLegalMoves,
                    "KHÔNG CÒN NƯỚC ĐI",
                    isVictory
                        ? "Đối phương không còn nước đi hợp lệ!"
                        : "Phe bạn không còn nước đi hợp lệ!"
                ),
                "opponent_left" => (
                    MatchEndReason.SurrenderOrLeft,
                    "RỜI TRẬN / ĐẦU HÀNG",
                    isVictory
                        ? "Đối thủ đã rời trận hoặc đầu hàng!"
                        : "Bạn đã rời khỏi trận đấu!"
                ),
                "disconnect_timeout" => (
                    MatchEndReason.DisconnectTimeout,
                    "MẤT KẾT NỐI QUÁ HẠN",
                    isVictory
                        ? "Đối thủ mất kết nối quá thời gian quy định!"
                        : "Bạn mất kết nối quá thời gian quy định!"
                ),
                "player_timeout" => (
                    MatchEndReason.TimeExpired,
                    "HẾT GIỜ ĐI QUÂN",
                    isVictory
                        ? "Đối thủ đã hết 18 phút suy nghĩ!"
                        : "Bạn đã hết 18 phút suy nghĩ!"
                ),
                "match_timeout" => (
                    MatchEndReason.TimeExpired,
                    "HẾT 30 PHÚT VÁN ĐẤU",
                    isDraw
                        ? $"Hết 30 phút thi đấu! Hai bên hòa điểm quân ({ev.Scores?.Red ?? 0}đ - {ev.Scores?.Blue ?? 0}đ)."
                        : (isVictory
                            ? $"Hết 30 phút thi đấu! Bạn thắng điểm quân ({ev.Scores?.Red ?? 0}đ vs {ev.Scores?.Blue ?? 0}đ)."
                            : $"Hết 30 phút thi đấu! Đối thủ thắng điểm quân ({ev.Scores?.Red ?? 0}đ vs {ev.Scores?.Blue ?? 0}đ).")
                ),
                "draw_agreement" => (
                    MatchEndReason.DrawAgreement,
                    "THỎA THUẬN HÒA",
                    "Hai bên đã đồng ý kết thúc ván đấu với kết quả hòa."
                ),
                _ => (
                    MatchEndReason.Other,
                    "KẾT THÚC VÁN ĐẤU",
                    $"Kết thúc ván đấu ({ev.Reason})"
                )
            };

            string? extraSummary = ev.Scores != null
                ? $"Điểm lực lượng: Đỏ {ev.Scores.Red}đ - Xanh {ev.Scores.Blue}đ"
                : null;

            var refreshedUser = await AuthService.GetMeAsync();
            if (refreshedUser != null)
            {
                SessionService.Instance.SetCurrentUser(refreshedUser, SessionService.Instance.Token);
            }

            var (oldRank, newRank) = await ConsumeOnlineRankChangeAsync(refreshedUser);

            MatchOutcome outcome = isDraw
                ? MatchOutcome.Draw
                : (isVictory ? MatchOutcome.Victory : MatchOutcome.Defeat);

            ShowMatchResultAndExit(new MatchResultInfo
            {
                Outcome = outcome,
                Reason = reasonKind,
                ReasonTitle = reasonTitle,
                ReasonDetail = reasonVi,
                ModeLabel = "TRẬN ĐẤU ONLINE",
                ExtraSummary = extraSummary,
                EloDelta = myEloDelta,
                CurrentElo = refreshedUser?.EloRating ?? SessionService.Instance.CurrentUser?.EloRating,
                OldRank = oldRank,
                NewRank = newRank
            });
        });
    }

    private async void GamePlayForm_FormClosed(object? sender, FormClosedEventArgs e)
    {
        gameTimer.Stop();
        UnsubscribeOnlineEvents();

        if (_isOnline && !_matchFinished)
        {
            _matchFinished = true;
            await RealtimeService.Instance.LeaveRoomAsync(_room.RoomCode);
            var refreshed = await AuthService.GetMeAsync();
            if (refreshed != null)
            {
                SessionService.Instance.SetCurrentUser(refreshed, SessionService.Instance.Token);
            }
        }

        ReturnToLobbyWindow();
    }

    private void UpdatePlayerPanels()
    {
        var meName = SessionService.Instance.CurrentUser?.Username ?? "Tôi";
        string redName = !string.IsNullOrWhiteSpace(_room.HostUsername) ? _room.HostUsername : "Phe Đỏ";
        string blueName = !string.IsNullOrWhiteSpace(_room.GuestUsername) ? _room.GuestUsername : "Phe Xanh";

        Color redColor = BattlefieldTheme.TextRedTeam;
        Color blueColor = BattlefieldTheme.TextBlueTeam;

        string redLabel = _isOnline
            ? (_myColor == "red" ? $"{meName} (Bạn - Đỏ)" : $"{redName} (Đối thủ - Đỏ)")
            : $"{meName} (Đỏ)";
        string blueLabel = _isOnline
            ? (_myColor == "blue" ? $"{meName} (Bạn - Xanh)" : $"{blueName} (Đối thủ - Xanh)")
            : $"{blueName} (Xanh)";

        string bottomSide = board.IsFlipped ? "blue" : "red";
        if (bottomSide == "blue")
        {
            lblPlayerName.Text = blueLabel;
            lblPlayerName.ForeColor = blueColor;
            lblOpponentName.Text = redLabel;
            lblOpponentName.ForeColor = redColor;
        }
        else
        {
            lblPlayerName.Text = redLabel;
            lblPlayerName.ForeColor = redColor;
            lblOpponentName.Text = blueLabel;
            lblOpponentName.ForeColor = blueColor;
        }
    }

    private void UpdateTimerLabels()
    {
        int red = Math.Max(0, redRemainingSeconds);
        int blue = Math.Max(0, blueRemainingSeconds);
        string redStr = $"{red / 60:D2}:{red % 60:D2}";
        string blueStr = $"{blue / 60:D2}:{blue % 60:D2}";

        string bottomSide = board.IsFlipped ? "blue" : "red";
        if (bottomSide == "blue")
        {
            lblPlayerTimer.Text = blueStr;
            lblOpponentTimer.Text = redStr;
        }
        else
        {
            lblPlayerTimer.Text = redStr;
            lblOpponentTimer.Text = blueStr;
        }

        if (lblMatchTimer != null)
        {
            int mins = Math.Max(0, totalMatchSeconds) / 60;
            int secs = Math.Max(0, totalMatchSeconds) % 60;
            lblMatchTimer.Text = $"TỔNG VÁN: {mins:D2}:{secs:D2}";
        }
    }

    private void GameTimer_Tick(object? sender, EventArgs e)
    {
        if (_matchFinished || board.IsAnimating) return;

        // 1. Đếm ngược đồng hồ giới hạn tổng 30 phút
        if (totalMatchSeconds > 0)
        {
            totalMatchSeconds--;
        }

        // 2. Đếm ngược đồng hồ 18 phút của phe đang tới lượt (tạm ngưng phe còn lại)
        if (board.CurrentTurn == "red")
        {
            if (redRemainingSeconds > 0) redRemainingSeconds--;
        }
        else
        {
            if (blueRemainingSeconds > 0) blueRemainingSeconds--;
        }

        UpdateTimerLabels();

        // Khi đấu Online: Server là bên quyết định hết giờ qua sự kiện 'game_over'
        if (_isOnline) return;

        // Hết 30 phút: tự kết thúc và phân định thắng thua bằng cộng điểm quân
        if (totalMatchSeconds <= 0)
        {
            int redScore = board.Pieces.Where(p => p.Side == "red" && p.IsAlive).Sum(p => p.Score);
            int blueScore = board.Pieces.Where(p => p.Side == "blue" && p.IsAlive).Sum(p => p.Score);
            if (redScore > blueScore)
            {
                EndOfflineGame(
                    MatchOutcome.Victory,
                    MatchEndReason.TimeExpired,
                    "HẾT 30 PHÚT VÁN ĐẤU",
                    $"Hết 30 phút thi đấu! Phe Đỏ thắng điểm quân ({redScore}đ vs {blueScore}đ).",
                    $"Điểm lực lượng: Đỏ {redScore}đ - Xanh {blueScore}đ");
            }
            else if (blueScore > redScore)
            {
                EndOfflineGame(
                    MatchOutcome.Defeat,
                    MatchEndReason.TimeExpired,
                    "HẾT 30 PHÚT VÁN ĐẤU",
                    $"Hết 30 phút thi đấu! Phe Xanh thắng điểm quân ({blueScore}đ vs {redScore}đ).",
                    $"Điểm lực lượng: Đỏ {redScore}đ - Xanh {blueScore}đ");
            }
            else
            {
                EndOfflineGame(
                    MatchOutcome.Draw,
                    MatchEndReason.TimeExpired,
                    "HẾT 30 PHÚT VÁN ĐẤU",
                    $"Hết 30 phút thi đấu! Hai bên hòa điểm quân ({redScore}đ - {blueScore}đ).",
                    $"Điểm lực lượng: Đỏ {redScore}đ - Xanh {blueScore}đ");
            }
            return;
        }

        // Hết 18 phút của bên đang đi: bên đó thua
        if (board.CurrentTurn == "red" && redRemainingSeconds <= 0)
        {
            EndOfflineGame(
                MatchOutcome.Defeat,
                MatchEndReason.TimeExpired,
                "HẾT GIỜ ĐI QUÂN",
                "Phe Đỏ đã hết 18 phút suy nghĩ! Phe Xanh thắng.",
                "Phe Đỏ hết thời gian cá nhân.");
        }
        else if (board.CurrentTurn == "blue" && blueRemainingSeconds <= 0)
        {
            EndOfflineGame(
                MatchOutcome.Victory,
                MatchEndReason.TimeExpired,
                "HẾT GIỜ ĐI QUÂN",
                "Phe Xanh đã hết 18 phút suy nghĩ! Phe Đỏ thắng.",
                "Phe Xanh hết thời gian cá nhân.");
        }
    }

    private void Board_OnDeploymentStateChanged()
    {
        pnlDeployment.Visible = board.IsInDeployment;
        if (board.IsInDeployment)
        {
            var pending = board.DeploymentPendingPieces;
            if (pending.Count > 0)
            {
                string listStr = string.Join(", ", pending.Select(p => $"{p.DisplayName} ({p.X},{p.Y})"));
                lblDeploymentInfo.Text = $"Còn lượt dàn trận: {listStr}";
            }
            else
            {
                lblDeploymentInfo.Text = "Cả cụm đã hết lượt dàn trận. Bấm Kết thúc hoặc Hoàn tác.";
            }

            bool canControl = !_isOnline || board.CurrentTurn == _myColor;
            btnEndDeployment.Enabled = canControl;
            btnUndoDeployment.Enabled = canControl && board.CanUndoDeployment;
        }
    }

    private void TriggerBotIfNeeded()
    {
        if (_isOnline) return;
        if (isBotEnabled && board.CurrentTurn == "blue" && !board.IsInDeployment)
        {
            Task.Delay(1000).ContinueWith(_ =>
            {
                if (this.IsDisposed) return;
                this.Invoke(() =>
                {
                    if (isBotEnabled && board.CurrentTurn == "blue" && !board.IsInDeployment)
                    {
                        SimulateOpponentMove();
                    }
                });
            });
        }
    }

    private void Board_OnFireRingInspected(PieceView? piece)
    {
        if (piece != null)
        {
            string sideStr = piece.Side == "red" ? "Phe Đỏ" : "Phe Xanh";
            float radius = BoardControl.GetFireRingRadius(piece.Kind);
            AddChatLine($"[Trinh sát] Đang soi vành đai lửa của {piece.DisplayName} ({sideStr}) - Bán kính {radius} nấc.");
        }
        else
        {
            AddChatLine("[Trinh sát] Đã tắt soi vành đai lửa.");
        }
    }

    private void Board_OnFreeAntiAirStrike(PieceView piece, int toX, int toY, PieceView? capturedPiece)
    {
        if (_isOnline) return;

        string capInfo = capturedPiece != null ? $" [Ăn: {capturedPiece.DisplayName}]" : "";
        lstMoveLog.Items.Add($"{moveCount++}. {piece.DisplayName} ({piece.Side}) Phòng không (Không tốn lượt) -> ({toX}, {toY}){capInfo}");
        lstMoveLog.TopIndex = lstMoveLog.Items.Count - 1;

        UpdateScores();

        // Kiểm tra nếu Tư lệnh đang ngồi trên Không quân bị bắn hạ
        var blueCmd = board.Pieces.FirstOrDefault(p => p.PieceId == "b_cmd");
        if (blueCmd != null && !blueCmd.IsAlive)
        {
            int redTotal = board.Pieces.Where(p => p.Side == "red" && p.IsAlive).Sum(p => p.Score) + 50;
            int blueTotal = board.Pieces.Where(p => p.Side == "blue" && p.IsAlive).Sum(p => p.Score);
            EndOfflineGame(
                MatchOutcome.Victory,
                MatchEndReason.CommanderCaptured,
                "TIÊU DIỆT TƯ LỆNH",
                "Tư Lệnh đối phương đã bị tiêu diệt! (+50đ chiến thuật)",
                $"Tổng điểm: Đỏ {redTotal}đ - Xanh {blueTotal}đ");
            return;
        }

        var redCmd = board.Pieces.FirstOrDefault(p => p.PieceId == "r_cmd");
        if (redCmd != null && !redCmd.IsAlive)
        {
            int redTotal = board.Pieces.Where(p => p.Side == "red" && p.IsAlive).Sum(p => p.Score);
            int blueTotal = board.Pieces.Where(p => p.Side == "blue" && p.IsAlive).Sum(p => p.Score) + 50;
            EndOfflineGame(
                MatchOutcome.Defeat,
                MatchEndReason.CommanderCaptured,
                "TIÊU DIỆT TƯ LỆNH",
                "Tư Lệnh phe bạn đã bị tiêu diệt! (+50đ chiến thuật cho Xanh)",
                $"Tổng điểm: Đỏ {redTotal}đ - Xanh {blueTotal}đ");
            return;
        }

        if (isBotEnabled && board.CurrentTurn == "blue")
        {
            Task.Delay(700).ContinueWith(_ =>
            {
                if (this.IsDisposed) return;
                this.Invoke(() =>
                {
                    if (isBotEnabled && board.CurrentTurn == "blue")
                    {
                        SimulateOpponentMove();
                    }
                });
            });
        }
    }

    // Chế độ Offline (chỉ kích hoạt khi _isOnline == false)
    private void Board_OnPieceMoved(PieceView piece, int toX, int toY, PieceView? capturedPiece)
    {
        if (_isOnline) return;

        string capInfo = capturedPiece != null ? $" [Ăn: {capturedPiece.DisplayName}]" : "";
        string actionType;
        if (!piece.IsAlive && piece.Kind == PieceKind.AirForce)
        {
            actionType = capturedPiece != null ? " 💥 Cảm tử ➔ " : " 💥 Bị phòng không bắn hạ tại ";
        }
        else if (piece.X == toX && piece.Y == toY)
        {
            actionType = " ➔ ";
        }
        else
        {
            actionType = piece.Kind switch
            {
                PieceKind.AirForce => " 💣 Ném bom ➔ ",
                PieceKind.Warship => " 🎯 Xạ kích ➔ ",
                _ => " 🎯 Bắn tại chỗ ➔ "
            };
        }

        var stackedAtDest = board.GetPiecesAt(toX, toY);
        string log;
        if (capturedPiece == null && stackedAtDest.Count > 1)
        {
            log = $"{moveCount++}. {piece.DisplayName} ({piece.Side}) 👥 Ghép quân ➔ ({toX}, {toY}) [{stackedAtDest.Count} quân]";
        }
        else
        {
            log = $"{moveCount++}. {piece.DisplayName} ({piece.Side}){actionType}({toX}, {toY}){capInfo}";
        }

        lstMoveLog.Items.Add(log);
        lstMoveLog.TopIndex = lstMoveLog.Items.Count - 1;

        UpdateTimerLabels();
        UpdateTurnDisplay();
        UpdateScores();

        // Kiểm tra điều kiện kết thúc ván cờ - Chế độ Tấn công tổng lực (30 phút)
        var blueCmd = board.Pieces.FirstOrDefault(p => p.PieceId == "b_cmd");
        if (blueCmd != null && !blueCmd.IsAlive)
        {
            int redTotal = board.Pieces.Where(p => p.Side == "red" && p.IsAlive).Sum(p => p.Score) + 50;
            int blueTotal = board.Pieces.Where(p => p.Side == "blue" && p.IsAlive).Sum(p => p.Score);
            EndOfflineGame(
                MatchOutcome.Victory,
                MatchEndReason.CommanderCaptured,
                "TIÊU DIỆT TƯ LỆNH",
                "Tư Lệnh đối phương đã bị tiêu diệt! (+50đ chiến thuật)",
                $"Tổng điểm: Đỏ {redTotal}đ - Xanh {blueTotal}đ");
            return;
        }

        var redCmd = board.Pieces.FirstOrDefault(p => p.PieceId == "r_cmd");
        if (redCmd != null && !redCmd.IsAlive)
        {
            int redTotal = board.Pieces.Where(p => p.Side == "red" && p.IsAlive).Sum(p => p.Score);
            int blueTotal = board.Pieces.Where(p => p.Side == "blue" && p.IsAlive).Sum(p => p.Score) + 50;
            EndOfflineGame(
                MatchOutcome.Defeat,
                MatchEndReason.CommanderCaptured,
                "TIÊU DIỆT TƯ LỆNH",
                "Tư Lệnh phe bạn đã bị tiêu diệt! (+50đ chiến thuật cho Xanh)",
                $"Tổng điểm: Đỏ {redTotal}đ - Xanh {blueTotal}đ");
            return;
        }

        TriggerBotIfNeeded();
    }

    /// <summary>
    /// Mô phỏng nước đi của đối phương tuân thủ nghiêm ngặt Luật Cờ Tư Lệnh
    /// </summary>
    private void SimulateOpponentMove()
    {
        var bluePieces = board.Pieces.Where(p => p.Side == "blue" && p.IsAlive).ToList();
        if (bluePieces.Count == 0) return;

        var allMovable = bluePieces
            .Select(p => new { Piece = p, Moves = board.GetValidMoves(p) })
            .Where(x => x.Moves.Count > 0)
            .ToList();

        if (allMovable.Count == 0)
        {
            EndOfflineGame(
                MatchOutcome.Victory,
                MatchEndReason.NoLegalMoves,
                "KHÔNG CÒN NƯỚC ĐI",
                "Đối phương không còn nước đi hợp lệ!",
                "Kết quả tập luyện: Phe Đỏ thắng!");
            return;
        }

        var captureMoves = allMovable
            .SelectMany(m => m.Moves
                .Where(dest => board.Pieces.Any(target => target.X == dest.X && target.Y == dest.Y && target.Side == "red" && target.IsAlive))
                .Select(dest => new { m.Piece, Dest = dest, Target = board.Pieces.First(target => target.X == dest.X && target.Y == dest.Y && target.Side == "red" && target.IsAlive) }))
            .OrderByDescending(c => c.Target.Score)
            .ToList();

        if (captureMoves.Count > 0 && Random.Shared.Next(100) < 75)
        {
            var bestCap = captureMoves.First();
            board.MovePiece(bestCap.Piece.PieceId, bestCap.Dest.X, bestCap.Dest.Y, CaptureMode.StandStill);
        }
        else
        {
            var pick = allMovable[Random.Shared.Next(allMovable.Count)];
            var dest = pick.Moves[Random.Shared.Next(pick.Moves.Count)];
            board.MovePiece(pick.Piece.PieceId, dest.X, dest.Y);
        }
    }

    private void UpdateTurnDisplay()
    {
        if (_isOnline)
        {
            bool isMyTurn = board.CurrentTurn == _myColor;
            if (board.CurrentTurn == "red")
            {
                lblTurn.Text = isMyTurn ? "LƯỢT ĐI:\nPHE ĐỎ (LƯỢT CỦA BẠN)" : "LƯỢT ĐI:\nPHE ĐỎ (ĐỐI THỦ)";
                lblTurn.ForeColor = BattlefieldTheme.TextRedTeam;
            }
            else
            {
                lblTurn.Text = isMyTurn ? "LƯỢT ĐI:\nPHE XANH (LƯỢT CỦA BẠN)" : "LƯỢT ĐI:\nPHE XANH (ĐỐI THỦ)";
                lblTurn.ForeColor = BattlefieldTheme.TextBlueTeam;
            }
            return;
        }

        if (board.CurrentTurn == "red")
        {
            lblTurn.Text = "LƯỢT ĐI:\nPHE ĐỎ (BẠN)";
            lblTurn.ForeColor = BattlefieldTheme.TextRedTeam;
        }
        else
        {
            lblTurn.Text = "LƯỢT ĐI:\nPHE XANH (ĐỐI THỦ)";
            lblTurn.ForeColor = BattlefieldTheme.TextBlueTeam;
        }
    }

    private void UpdateScores()
    {
        int redScore = board.Pieces.Where(p => p.Side == "red" && p.IsAlive).Sum(p => p.Score);
        int blueScore = board.Pieces.Where(p => p.Side == "blue" && p.IsAlive).Sum(p => p.Score);

        string bottomSide = board.IsFlipped ? "blue" : "red";
        if (bottomSide == "blue")
        {
            lblPlayerScore.Text = $"Lực lượng (Xanh): {blueScore}đ";
            lblOpponentScore.Text = $"Lực lượng (Đỏ): {redScore}đ";
        }
        else
        {
            lblPlayerScore.Text = $"Lực lượng (Đỏ): {redScore}đ";
            lblOpponentScore.Text = $"Lực lượng (Xanh): {blueScore}đ";
        }
    }

    private void ShowMatchResultAndExit(MatchResultInfo info)
    {
        gameTimer.Stop();
        using (var resultForm = new MatchResultForm(info))
        {
            resultForm.ShowDialog(this);
        }

        this.FormClosed -= GamePlayForm_FormClosed;
        ReturnToLobbyWindow();
        this.Close();
    }

    private void EndOfflineGame(MatchOutcome outcome, MatchEndReason reason, string reasonTitle, string reasonDetail, string? extraSummary = null)
    {
        if (_matchFinished) return;
        _matchFinished = true;
        SfxService.PlayMatchQuitOrDeny();
        gameTimer.Stop();

        string defaultSummary = outcome switch
        {
            MatchOutcome.Victory => "Kết quả tập luyện: Phe Đỏ thắng!",
            MatchOutcome.Defeat => "Kết quả tập luyện: Phe Xanh thắng!",
            _ => "Kết quả tập luyện: Hòa trận!"
        };

        ShowMatchResultAndExit(new MatchResultInfo
        {
            Outcome = outcome,
            Reason = reason,
            ReasonTitle = reasonTitle,
            ReasonDetail = reasonDetail,
            ModeLabel = "TẬP LUYỆN OFFLINE",
            ExtraSummary = extraSummary ?? defaultSummary
        });
    }

    private async void btnSend_Click(object? sender, EventArgs e)
    {
        string msg = txtChat.Text.Trim();
        if (string.IsNullOrEmpty(msg)) return;

        if (!_isOnline)
        {
            var user = SessionService.Instance.CurrentUser?.Username ?? "Tôi";
            AddChatLine($"[{user}]: {msg}");
            txtChat.Clear();
            return;
        }

        bool sent = await RealtimeService.Instance.SendChatAsync(msg);
        if (!sent)
        {
            AddChatLine("[Hệ thống] Mất kết nối server, chưa gửi được tin nhắn.");
            return;
        }
        txtChat.Clear();
    }

    private async void btnDraw_Click(object? sender, EventArgs e)
    {
        if (_isOnline)
        {
            if (_matchFinished || _drawOfferPending) return;
            if (Confirm("Bạn có muốn gửi lời đề nghị HÒA tới đối thủ?", "Xin hòa"))
            {
                _drawOfferPending = true;
                btnDraw.Enabled = false;
                btnDraw.Text = "Đang xin hòa...";
                try
                {
                    await RealtimeService.Instance.OfferDrawAsync();
                }
                catch (Exception ex)
                {
                    _drawOfferPending = false;
                    btnDraw.Enabled = true;
                    btnDraw.Text = "Xin hoà";
                    AddChatLine($"[Hệ thống] Không gửi được lời xin hòa: {ex.Message}");
                }
            }
            return;
        }

        if (Confirm("Bạn có muốn kết thúc ván tập luyện với kết quả Hoà?"))
        {
            EndOfflineGame(
                MatchOutcome.Draw,
                MatchEndReason.DrawAgreement,
                "THỎA THUẬN HÒA",
                "Hai bên đã đồng ý kết thúc ván tập luyện với kết quả hòa.",
                "Kết quả tập luyện: Hòa trận!");
        }
    }

    private async void btnSurrender_Click(object? sender, EventArgs e)
    {
        if (_isOnline)
        {
            if (Confirm("Rời trận / đầu hàng lúc đang thi đấu sẽ bị xử thua (trừ ELO và điểm uy tín). Bạn chắc chắn chứ?"))
            {
                await LeaveOnlineMatchAsync();
            }
            return;
        }

        if (Confirm("Bạn có chắc chắn muốn ĐẦU HÀNG ván tập luyện này?"))
        {
            SfxService.PlayMatchQuitOrDeny();
            EndOfflineGame(
                MatchOutcome.Defeat,
                MatchEndReason.SurrenderOrLeft,
                "ĐẦU HÀNG",
                "Bạn đã đầu hàng ván tập luyện này.",
                "Kết quả tập luyện: Phe Xanh thắng!");
        }
    }

    private async void btnLeave_Click(object? sender, EventArgs e)
    {
        if (_isOnline)
        {
            if (Confirm("Thoát ván đấu giữa chừng sẽ bị máy chủ xử thua và trừ điểm uy tín. Bạn có chắc chắn?"))
            {
                await LeaveOnlineMatchAsync();
            }
            return;
        }

        if (Confirm("Bạn có muốn thoát ván tập luyện?"))
        {
            SfxService.PlayMatchQuitOrDeny();
            _matchFinished = true;
            gameTimer.Stop();
            this.FormClosed -= GamePlayForm_FormClosed;
            ReturnToLobbyWindow();
            this.Close();
        }
    }

    private static async Task<(RankInfo? OldRank, RankInfo? NewRank)> ConsumeOnlineRankChangeAsync(UserModel? refreshedUser)
    {
        if (refreshedUser == null || !RankProgressionTracker.HasPending)
        {
            return (null, null);
        }

        var pending = RankProgressionTracker.PeekPending();
        int? eliteTopPos = null;
        if (refreshedUser.EloRating >= 1451 || pending?.Tier == RankTier.ThongLinh)
        {
            try
            {
                var board = await GameApiService.Instance.GetLeaderboardAsync();
                var elites = board
                    .Where(u => u.EloRating >= 1451)
                    .OrderByDescending(u => u.EloRating)
                    .ToList();
                int eliteIdx = elites.FindIndex(u =>
                    u.Id == refreshedUser.Id ||
                    string.Equals(u.Username, refreshedUser.Username, StringComparison.OrdinalIgnoreCase));
                if (eliteIdx >= 0 && eliteIdx < 10)
                {
                    eliteTopPos = eliteIdx + 1;
                }
            }
            catch
            {
                // Fallback to ELO-based resolution when leaderboard is unavailable
            }
        }

        var newRank = RankSystem.Resolve(refreshedUser.EloRating, eliteTopPos);
        if (RankProgressionTracker.ConsumeRankChangeIfAny(newRank, out var oldRank) && oldRank != null)
        {
            return (oldRank, newRank);
        }

        return (null, null);
    }

    private async Task LeaveOnlineMatchAsync()
    {
        if (_matchFinished) return;
        _matchFinished = true;
        SfxService.PlayMatchQuitOrDeny();
        gameTimer.Stop();
        UnsubscribeOnlineEvents();

        int? eloBefore = SessionService.Instance.CurrentUser?.EloRating;
        await RealtimeService.Instance.LeaveRoomAsync(_room.RoomCode);
        var refreshed = await AuthService.GetMeAsync();
        if (refreshed != null)
        {
            SessionService.Instance.SetCurrentUser(refreshed, SessionService.Instance.Token);
        }

        var (oldRank, newRank) = await ConsumeOnlineRankChangeAsync(refreshed);
        int? eloDelta = (eloBefore.HasValue && refreshed != null) ? refreshed.EloRating - eloBefore.Value : null;

        ShowMatchResultAndExit(new MatchResultInfo
        {
            Outcome = MatchOutcome.Defeat,
            Reason = MatchEndReason.SurrenderOrLeft,
            ReasonTitle = "RỜI TRẬN / ĐẦU HÀNG",
            ReasonDetail = "Bạn đã rời trận / đầu hàng và bị xử thua theo luật máy chủ.",
            ModeLabel = "TRẬN ĐẤU ONLINE",
            EloDelta = eloDelta,
            CurrentElo = refreshed?.EloRating ?? SessionService.Instance.CurrentUser?.EloRating,
            OldRank = oldRank,
            NewRank = newRank
        });
    }
}
